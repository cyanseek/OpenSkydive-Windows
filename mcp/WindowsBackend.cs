using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class WindowsMcpBackend : IMcpBackend, IDisposable
    {
        readonly string approvalMode;
        readonly bool visualHud;
        readonly bool defaultBackground;
        readonly WindowDock dock = new WindowDock();
        readonly Thread uiThread;
        readonly ManualResetEventSlim uiReady = new ManualResetEventSlim(false);
        readonly object sessionLock = new object();
        Dispatcher uiDispatcher;
        AgentOverlay hud;
        Window activeOverlay;
        DispatcherTimer overlayTimer;
        DispatcherTimer escPollTimer;
        DispatcherTimer postActionTimer;

        bool sessionActive;
        bool stoppedByUser;
        IntPtr sessionHwnd;
        Native.Box sessionBox;
        string sessionApp = "";
        string sessionGoal = "";
        string sessionStage = "";
        string sessionMode = "foreground";
        int sessionActionCount;
        int sessionStep;
        int sessionTotalSteps;
        int sessionPercent = -1;
        DateTime sessionStartedUtc = DateTime.UtcNow;
        int sessionIdleTimeoutMs = 30000;
        DateTime sessionLastTouchUtc = DateTime.UtcNow;
        CancellationTokenSource activeOpCts;
        bool prevEscDown;
        DateTime lastEscUtc = DateTime.MinValue;

        public string ApprovalMode { get { return approvalMode; } }

        internal WindowsMcpBackend(string mode, bool showVisualHud = true, bool backgroundDefault = false, double initialHudOpacity = -1.0)
        {
            approvalMode = mode == "auto" ? "auto" : "ask";
            visualHud = showVisualHud;
            defaultBackground = backgroundDefault;
            sessionMode = backgroundDefault ? "background" : "foreground";
            uiThread = new Thread(RunUiLoop);
            uiThread.IsBackground = true;
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.Start();
            uiReady.Wait(5000);
            hud = new AgentOverlay(uiDispatcher, visualHud, initialHudOpacity);
        }

        string CurrentSessionMode()
        {
            lock (sessionLock) { return sessionMode; }
        }

        AgentProgressInfo BuildSessionProgress(string stageOverride = null)
        {
            lock (sessionLock) {
                if (!sessionActive) return null;
                int elapsed = Math.Max(0, (int)(DateTime.UtcNow - sessionStartedUtc).TotalSeconds);
                string stage = !String.IsNullOrWhiteSpace(stageOverride)
                    ? stageOverride
                    : (!String.IsNullOrWhiteSpace(sessionStage) ? sessionStage : sessionGoal);
                return new AgentProgressInfo {
                    Step = sessionStep,
                    TotalSteps = sessionTotalSteps,
                    Percent = sessionPercent,
                    ActionCount = sessionActionCount,
                    ElapsedSec = elapsed,
                    Stage = stage
                };
            }
        }

        void UpdateSessionProgress(int? step, int? totalSteps, int? percent, string stage, bool incrementAction)
        {
            lock (sessionLock) {
                if (!sessionActive) return;
                if (incrementAction) sessionActionCount++;
                if (totalSteps.HasValue) sessionTotalSteps = totalSteps.Value;
                if (step.HasValue) sessionStep = step.Value;
                else if (incrementAction && sessionTotalSteps > 0 && sessionStep < sessionTotalSteps) sessionStep++;
                if (percent.HasValue) sessionPercent = percent.Value;
                else if (step.HasValue || totalSteps.HasValue) sessionPercent = -1;
                if (!String.IsNullOrWhiteSpace(stage)) sessionStage = stage;
                sessionLastTouchUtc = DateTime.UtcNow;
            }
        }

        void ShowPassiveHud(Native.Box box, string app, string detail)
        {
            bool inSession = IsSessionActive();
            if (inSession && CurrentSessionMode() == "background") {
                hud.Show(box, AgentHudMode.Background, app, detail, 0, true, BuildSessionProgress(detail));
            } else {
                hud.Show(box, AgentHudMode.Observing, app, detail, inSession ? 0 : 1800, true, inSession ? BuildSessionProgress(detail) : null);
            }
        }

        string EffectiveMode(string requested)
        {
            if (requested == "background") return "background";
            if (requested == "foreground") return "foreground";
            lock (sessionLock) {
                if (sessionActive) return sessionMode;
            }
            return defaultBackground ? "background" : "foreground";
        }

        void RunUiLoop()
        {
            uiDispatcher = Dispatcher.CurrentDispatcher;
            escPollTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(25), DispatcherPriority.Normal, OnEscPollTick, uiDispatcher);
            escPollTimer.Stop();
            uiReady.Set();
            Dispatcher.Run();
        }

        void OnEscPollTick(object sender, EventArgs e)
        {
            bool esc = Native.Down(27);
            if (esc && !prevEscDown) {
                var now = DateTime.UtcNow;
                if ((now - lastEscUtc).TotalMilliseconds <= 1000.0) {
                    TriggerEmergencyStopOnUi();
                }
                lastEscUtc = now;
            }
            prevEscDown = esc;

            bool timedOut = false;
            lock (sessionLock) {
                if (sessionActive && activeOpCts == null &&
                    (DateTime.UtcNow - sessionLastTouchUtc).TotalMilliseconds >= sessionIdleTimeoutMs) {
                    sessionActive = false;
                    timedOut = true;
                }
            }
            if (timedOut) {
                StopPostActionTimerOnUi();
                if (hud != null) hud.Hide();
                if (escPollTimer != null) escPollTimer.Stop();
            }
        }

        void TriggerEmergencyStopOnUi()
        {
            lastObservation = null;
            CancellationTokenSource toCancel = null;
            Native.Box box;
            string app;
            bool wasActive;
            lock (sessionLock) {
                wasActive = sessionActive || activeOpCts != null;
                stoppedByUser = true;
                sessionActive = false;
                toCancel = activeOpCts;
                box = sessionBox;
                app = sessionApp;
            }
            if (toCancel != null) {
                try { toCancel.Cancel(); } catch (Exception) { }
            }
            StopPostActionTimerOnUi();
            if (wasActive && hud != null) {
                hud.ShowStoppedNotice(box, app);
            }
            if (escPollTimer != null) escPollTimer.Stop();
        }

        void StopPostActionTimerOnUi()
        {
            if (postActionTimer != null) {
                postActionTimer.Stop();
                postActionTimer = null;
            }
        }

        void SetEscMonitor(bool enabled)
        {
            var d = uiDispatcher;
            if (d == null || d.HasShutdownStarted) return;
            try {
                d.BeginInvoke(new Action(() => {
                    if (escPollTimer == null) return;
                    if (enabled) {
                        prevEscDown = Native.Down(27);
                        if (!escPollTimer.IsEnabled) escPollTimer.Start();
                    } else {
                        bool keepRunning;
                        lock (sessionLock) { keepRunning = sessionActive || activeOpCts != null; }
                        if (!keepRunning && escPollTimer.IsEnabled) escPollTimer.Stop();
                    }
                }));
            } catch (Exception) { }
        }

        void ScheduleThinkingReturn(Native.Box box, string app, int delayMs)
        {
            var d = uiDispatcher;
            if (d == null || d.HasShutdownStarted) return;
            try {
                d.BeginInvoke(new Action(() => {
                    StopPostActionTimerOnUi();
                    Action apply = () => {
                        bool active;
                        string goal, mode;
                        int idleMs;
                        lock (sessionLock) {
                            active = sessionActive && !stoppedByUser;
                            goal = sessionGoal;
                            mode = sessionMode;
                            idleMs = sessionIdleTimeoutMs;
                            if (active) {
                                sessionBox = box;
                                sessionApp = app ?? sessionApp;
                                sessionLastTouchUtc = DateTime.UtcNow;
                            }
                        }
                        if (active && hud != null) {
                            var idleHudMode = mode == "background" ? AgentHudMode.Background : AgentHudMode.Thinking;
                            hud.Show(box, idleHudMode, app, goal, idleMs, true, BuildSessionProgress());
                        }
                    };
                    if (delayMs <= 0) {
                        apply();
                    } else {
                        postActionTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(delayMs), DispatcherPriority.Normal, (s, e) => {
                            StopPostActionTimerOnUi();
                            apply();
                        }, d);
                        postActionTimer.Start();
                    }
                }));
            } catch (Exception) { }
        }

        McpToolOutput StoppedByUserOutput()
        {
            return new McpToolOutput {
                IsError = true,
                Data = new {
                    status = "stopped_by_user",
                    stopped_by_user = true,
                    error = "User pressed Esc twice to stop autonomous control. Do not retry actions until the user instructs you to resume (skydive_session action='resume' or 'start')."
                }
            };
        }

        bool IsStoppedByUser()
        {
            lock (sessionLock) { return stoppedByUser; }
        }

        bool IsSessionActive()
        {
            lock (sessionLock) { return sessionActive && !stoppedByUser; }
        }

        void TouchSession(IntPtr hwnd, Native.Box box, string app)
        {
            lock (sessionLock) {
                sessionLastTouchUtc = DateTime.UtcNow;
                if (hwnd != IntPtr.Zero) sessionHwnd = hwnd;
                if (box.Width >= 32 && box.Height >= 32) sessionBox = box;
                if (!String.IsNullOrWhiteSpace(app)) sessionApp = app;
            }
        }

        public void Dispose()
        {
            lastObservation = null;
            var d = uiDispatcher;
            if (d != null && !d.HasShutdownStarted) {
                try {
                    d.Invoke(new Action(() => {
                        StopPostActionTimerOnUi();
                        if (escPollTimer != null) { escPollTimer.Stop(); escPollTimer = null; }
                        CloseOverlayOnUi();
                    }));
                } catch (Exception) { }
            }
            if (hud != null) {
                try { hud.Dispose(); } catch (Exception) { }
            }
            if (d != null && !d.HasShutdownStarted) {
                try { d.InvokeShutdown(); } catch (Exception) { }
            }
        }

        void CloseOverlayOnUi()
        {
            if (overlayTimer != null) { overlayTimer.Stop(); overlayTimer = null; }
            if (activeOverlay != null) {
                try { activeOverlay.Close(); } catch (Exception) { }
                activeOverlay = null;
            }
        }

        T OnUi<T>(Func<T> fn)
        {
            if (uiDispatcher == null) throw new InvalidOperationException("WPF dispatcher unavailable.");
            return uiDispatcher.Invoke(fn);
        }

        static string[] AvailableOcrLanguages()
        {
            try {
                var engineType = Type.GetType("Windows.Media.Ocr.OcrEngine, Windows.Media, ContentType=WindowsRuntime", false);
                var langType = Type.GetType("Windows.Globalization.Language, Windows.Globalization, ContentType=WindowsRuntime", false);
                if (engineType == null || langType == null) return new string[0];
                var langs = engineType.GetProperty("AvailableRecognizerLanguages").GetValue(null) as IEnumerable;
                var tag = langType.GetProperty("LanguageTag");
                if (langs == null || tag == null) return new string[0];
                return langs.Cast<object>().Select(x => (string)tag.GetValue(x)).Where(s => !String.IsNullOrEmpty(s)).ToArray();
            } catch (Exception) {
                return new string[0];
            }
        }

        static object SpeechStatus()
        {
            try {
                var en = Voice.Installed(false);
                var zh = Voice.Installed(true);
                return new {
                    en = en == null ? null : en.Culture.Name,
                    zh = zh == null ? null : zh.Culture.Name
                };
            } catch (Exception) {
                return new { en = (string)null, zh = (string)null };
            }
        }

        static object ForegroundWindowRecord()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return null;
            try {
                var w = new WindowIdentity(fg);
                bool excl = WindowIdentity.Excluded(w.App);
                return new {
                    hwnd = w.Handle.ToInt64().ToString(CultureInfo.InvariantCulture),
                    pid = w.Pid,
                    app = excl ? "<excluded>" : w.App,
                    title = excl ? "" : w.Title,
                    window_class = w.Class,
                    is_dialog = w.IsDialog,
                    excluded = excl
                };
            } catch (Exception) {
                return new {
                    hwnd = fg.ToInt64().ToString(CultureInfo.InvariantCulture),
                    pid = 0,
                    app = "",
                    title = "",
                    window_class = "",
                    is_dialog = false,
                    excluded = false
                };
            }
        }

        public McpToolOutput Status()
        {
            var workArea = WindowDock.PhysicalWorkArea();
            bool active, stopped;
            string sApp, sGoal, sMode;
            long sHwnd;
            lock (sessionLock) {
                active = sessionActive;
                stopped = stoppedByUser;
                sApp = sessionApp;
                sGoal = sessionGoal;
                sMode = sessionMode;
                sHwnd = sessionHwnd.ToInt64();
            }
            uint idleMs = 0;
            try { idleMs = Native.IdleMs; } catch (Exception) { }
            return new McpToolOutput {
                Data = new {
                    status = "ready",
                    server = McpProtocol.ServerName,
                    version = McpProtocol.ServerVersion,
                    os = Environment.OSVersion.VersionString,
                    is_64bit = Environment.Is64BitOperatingSystem,
                    approval_mode = approvalMode,
                    default_interaction_mode = defaultBackground ? "background" : "foreground",
                    language = Ui.Zh ? "zh" : "en",
                    user_idle_ms = idleMs,
                    foreground_window = ForegroundWindowRecord(),
                    work_area = new { left = workArea.left, top = workArea.top, width = workArea.Width, height = workArea.Height },
                    ocr_languages = AvailableOcrLanguages(),
                    speech_recognizers = SpeechStatus(),
                    catalog_apps = AppCatalog.Names,
                    docked_windows = dock.DockedCount,
                    visual_hud = new {
                        enabled = visualHud,
                        black_ai_cursor = true,
                        window_status_frame = true,
                        click_through = true,
                        hud_opacity = hud != null ? hud.HudOpacity : 1.0,
                        hover_auto_fade = true,
                        live_progress_bar = true,
                        modes = new[] { "observing", "thinking", "background", "pending", "operating" }
                    },
                    session = new {
                        active = active,
                        stopped_by_user = stopped,
                        mode = sMode,
                        hwnd = sHwnd > 0 ? sHwnd.ToString(CultureInfo.InvariantCulture) : null,
                        app = String.IsNullOrEmpty(sApp) ? null : sApp,
                        goal = String.IsNullOrEmpty(sGoal) ? null : sGoal,
                        dock_zone = sHwnd > 0 ? dock.GetZone(new IntPtr(sHwnd)) : null,
                        window_opacity = sHwnd > 0 ? dock.GetOpacity(new IntPtr(sHwnd)) : 1.0,
                        progress = BuildSessionProgress()
                    },
                    safety = new {
                        excludes_terminals_and_password_managers = true,
                        blocks_password_fields = true,
                        yields_on_user_input = true,
                        global_double_esc_stop = true,
                        zero_mouse_background_supported = true,
                        clipboard_untouched_on_type = true
                    }
                }
            };
        }

        public McpToolOutput DockWindow(McpDockRequest req)
        {
            if (req.Action != "status") lastObservation = null;
            if (req.Action == "status") {
                var area = WindowDock.PhysicalWorkArea();
                return new McpToolOutput {
                    Data = new {
                        status = "ok",
                        docked_count = dock.DockedCount,
                        hud_opacity = hud != null ? hud.HudOpacity : 1.0,
                        work_area = new { left = area.left, top = area.top, right = area.right, bottom = area.bottom, width = area.Width, height = area.Height },
                        valid_zones = WindowDock.ValidZones
                    }
                };
            }
            if (req.Action == "restore_all") {
                int restored = dock.RestoreAll();
                return new McpToolOutput { Data = new { status = "restored_all", restored_count = restored, stole_focus = false } };
            }
            if (req.Action == "opacity" && !req.WindowOpacity.HasValue && req.HudOpacity.HasValue) {
                hud.SetOpacity(req.HudOpacity.Value);
                return new McpToolOutput {
                    Data = new { status = "opacity_updated", hud_opacity = hud.HudOpacity, stole_focus = false, moved_mouse = false }
                };
            }

            McpToolOutput err;
            var w = ResolveWindow(req.Hwnd, req.App, req.Pid, out err);
            if (w == null) return err;

            if (req.Action == "opacity") {
                if (req.HudOpacity.HasValue) hud.SetOpacity(req.HudOpacity.Value);
                bool opOk = !req.WindowOpacity.HasValue || dock.SetWindowOpacity(w.Handle, req.WindowOpacity.Value);
                return new McpToolOutput {
                    Data = new {
                        status = "opacity_updated",
                        window_opacity = dock.GetOpacity(w.Handle),
                        window_opacity_applied = opOk,
                        hud_opacity = hud.HudOpacity,
                        stole_focus = false,
                        moved_mouse = false,
                        window = WindowRecord(w)
                    }
                };
            }

            if (req.Action == "restore") {
                Native.Box orig;
                bool restored = dock.Restore(w.Handle, out orig);
                return new McpToolOutput {
                    Data = new {
                        status = restored ? "restored" : "not_docked",
                        stole_focus = false,
                        window_opacity = dock.GetOpacity(w.Handle),
                        window = WindowRecord(w)
                    }
                };
            }

            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }
            var dockedBox = dock.Dock(w.Handle, req.Zone, req.Ratio);
            if (req.HudOpacity.HasValue) hud.SetOpacity(req.HudOpacity.Value);
            bool winOpApplied = !req.WindowOpacity.HasValue || dock.SetWindowOpacity(w.Handle, req.WindowOpacity.Value);
            TouchSession(w.Handle, dockedBox, w.App);
            if (IsSessionActive()) ScheduleThinkingReturn(dockedBox, w.App, 0);
            return new McpToolOutput {
                Data = new {
                    status = "docked",
                    zone = req.Zone,
                    ratio = req.Ratio,
                    window_opacity = dock.GetOpacity(w.Handle),
                    window_opacity_applied = winOpApplied,
                    hud_opacity = hud.HudOpacity,
                    stole_focus = false,
                    moved_mouse = false,
                    window = WindowRecord(w)
                }
            };
        }

        public McpToolOutput Session(McpSessionRequest req)
        {
            if (req.Action != "status") lastObservation = null;
            if (req.Action == "status") {
                bool active, stopped;
                string sApp, sGoal, sMode;
                long sHwnd;
                int idleMs;
                lock (sessionLock) {
                    active = sessionActive;
                    stopped = stoppedByUser;
                    sApp = sessionApp;
                    sGoal = sessionGoal;
                    sMode = sessionMode;
                    sHwnd = sessionHwnd.ToInt64();
                    idleMs = sessionIdleTimeoutMs;
                }
                var prog = BuildSessionProgress();
                return new McpToolOutput {
                    Data = new {
                        status = stopped ? "stopped_by_user" : (active ? "active" : "idle"),
                        active = active,
                        stopped_by_user = stopped,
                        mode = sMode,
                        hwnd = sHwnd > 0 ? sHwnd.ToString(CultureInfo.InvariantCulture) : null,
                        app = String.IsNullOrEmpty(sApp) ? null : sApp,
                        goal = String.IsNullOrEmpty(sGoal) ? null : sGoal,
                        dock_zone = sHwnd > 0 ? dock.GetZone(new IntPtr(sHwnd)) : null,
                        window_opacity = sHwnd > 0 ? dock.GetOpacity(new IntPtr(sHwnd)) : 1.0,
                        hud_opacity = hud.HudOpacity,
                        progress = prog == null ? null : new {
                            step = prog.Step,
                            total_steps = prog.TotalSteps,
                            percent = AgentHudStyle.ResolvePercent(prog),
                            action_count = prog.ActionCount,
                            elapsed_sec = prog.ElapsedSec,
                            stage = prog.Stage
                        },
                        idle_timeout_ms = idleMs
                    }
                };
            }

            if (req.Action == "end") {
                Native.Box endBox;
                string endApp;
                int endSteps;
                bool wasActive;
                lock (sessionLock) {
                    wasActive = sessionActive && !stoppedByUser;
                    endBox = sessionBox;
                    endApp = sessionApp;
                    endSteps = Math.Max(sessionActionCount, sessionStep);
                    sessionActive = false;
                    sessionGoal = "";
                    sessionStage = "";
                    sessionStep = 0;
                    sessionTotalSteps = 0;
                    sessionPercent = -1;
                    sessionActionCount = 0;
                }
                var d = uiDispatcher;
                if (d != null && !d.HasShutdownStarted) {
                    try { d.BeginInvoke(new Action(StopPostActionTimerOnUi)); } catch (Exception) { }
                }
                if (wasActive && endBox.Width >= 32 && endBox.Height >= 32) {
                    hud.ShowCompletedNotice(endBox, endApp, req.Summary, endSteps);
                } else {
                    hud.Hide();
                }
                SetEscMonitor(false);
                return new McpToolOutput { Data = new { status = "ended", active = false, completed_steps = endSteps, summary = req.Summary } };
            }

            if (req.Action == "resume") {
                lock (sessionLock) {
                    stoppedByUser = false;
                }
                return new McpToolOutput { Data = new { status = "resumed", stopped_by_user = false } };
            }

            // start, thinking, or progress
            McpToolOutput err;
            WindowIdentity w = null;
            if (req.Hwnd > 0 || !String.IsNullOrWhiteSpace(req.App)) {
                w = ResolveWindow(req.Hwnd, req.App, req.Pid, out err);
                if (w == null) return err;
            } else {
                long existingHwnd;
                lock (sessionLock) { existingHwnd = sessionHwnd.ToInt64(); }
                if (existingHwnd <= 0) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "no_session_window", error = "Provide 'hwnd' or 'app' when starting a session." }
                    };
                }
                w = ResolveWindow(existingHwnd, null, 0, out err);
                if (w == null) return err;
            }

            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }
            if (req.HudOpacity.HasValue) hud.SetOpacity(req.HudOpacity.Value);
            if (!String.IsNullOrWhiteSpace(req.Dock)) {
                dock.Dock(w.Handle, req.Dock, req.DockRatio);
            }
            if (req.WindowOpacity.HasValue) {
                dock.SetWindowOpacity(w.Handle, req.WindowOpacity.Value);
            }
            Native.Box box;
            if (!Native.GetWindowRect(w.Handle, out box) || box.Width < 32 || box.Height < 32) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "invalid_bounds", error = "Window bounds are unavailable or too small.", window = WindowRecord(w) }
                };
            }

            if ((req.Action == "thinking" || req.Action == "progress") && IsStoppedByUser()) return StoppedByUserOutput();

            string goalLabel = req.Goal ?? "";
            string resolvedMode;
            lock (sessionLock) {
                stoppedByUser = false;
                sessionActive = true;
                sessionHwnd = w.Handle;
                sessionBox = box;
                sessionApp = w.App;
                if (req.Action == "start") {
                    sessionStartedUtc = DateTime.UtcNow;
                    sessionActionCount = 0;
                    sessionStep = req.Step ?? 0;
                    sessionTotalSteps = req.TotalSteps ?? 0;
                    sessionPercent = req.Progress ?? -1;
                    sessionStage = req.Stage ?? "";
                    sessionMode = !String.IsNullOrWhiteSpace(req.Mode) ? req.Mode : (defaultBackground ? "background" : "foreground");
                } else {
                    if (!String.IsNullOrWhiteSpace(req.Mode)) sessionMode = req.Mode;
                    if (req.TotalSteps.HasValue) sessionTotalSteps = req.TotalSteps.Value;
                    if (req.Step.HasValue) sessionStep = req.Step.Value;
                    if (req.Progress.HasValue) sessionPercent = req.Progress.Value;
                    else if (req.Step.HasValue || req.TotalSteps.HasValue) sessionPercent = -1;
                    if (!String.IsNullOrWhiteSpace(req.Stage)) sessionStage = req.Stage;
                }
                resolvedMode = sessionMode;
                if (req.Action == "start" || !String.IsNullOrWhiteSpace(goalLabel)) sessionGoal = goalLabel;
                sessionIdleTimeoutMs = req.IdleTimeoutMs > 0 ? req.IdleTimeoutMs : 30000;
                sessionLastTouchUtc = DateTime.UtcNow;
                goalLabel = sessionGoal;
            }

            var progressInfo = BuildSessionProgress();
            SetEscMonitor(true);
            var hudMode = resolvedMode == "background" ? AgentHudMode.Background : AgentHudMode.Thinking;
            hud.Show(box, hudMode, w.App, goalLabel, req.IdleTimeoutMs > 0 ? req.IdleTimeoutMs : 30000, true, progressInfo);
            return new McpToolOutput {
                Data = new {
                    status = req.Action == "start" ? "session_started" : (req.Action == "progress" ? "progress_updated" : "thinking"),
                    active = true,
                    stopped_by_user = false,
                    mode = resolvedMode,
                    dock_zone = dock.GetZone(w.Handle),
                    hud_opacity = hud.HudOpacity,
                    window_opacity = dock.GetOpacity(w.Handle),
                    stole_focus = false,
                    window = WindowRecord(w),
                    goal = goalLabel,
                    progress = progressInfo == null ? null : new {
                        step = progressInfo.Step,
                        total_steps = progressInfo.TotalSteps,
                        percent = AgentHudStyle.ResolvePercent(progressInfo),
                        action_count = progressInfo.ActionCount,
                        elapsed_sec = progressInfo.ElapsedSec,
                        stage = progressInfo.Stage
                    },
                    idle_timeout_ms = sessionIdleTimeoutMs,
                    emergency_stop = "Press Esc twice within 1 second to stop immediately."
                }
            };
        }

        static List<WindowIdentity> FindPracticeWindows()
        {
            return AppCatalog.Windows().Where(w =>
                String.Equals(w.App, "OpenSkydive", StringComparison.OrdinalIgnoreCase) &&
                (w.Title.IndexOf("Studio", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 w.Title.IndexOf("Practice", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 w.Title.IndexOf("图表练习", StringComparison.OrdinalIgnoreCase) >= 0)
            ).ToList();
        }

        void FinishLaunchedWindow(WindowIdentity win, McpLaunchRequest req, IntPtr prevFg, uint inputBefore)
        {
            if (!String.IsNullOrWhiteSpace(req.Dock)) {
                dock.Dock(win.Handle, req.Dock, req.DockRatio);
            }
            if (req.WindowOpacity.HasValue) {
                dock.SetWindowOpacity(win.Handle, req.WindowOpacity.Value);
            }
            bool keepBg = req.Background || defaultBackground;
            if (keepBg && prevFg != IntPtr.Zero && prevFg != win.Handle && Native.IsWindowVisible(prevFg)) {
                // Only return focus to prevFg if the newly launched AI window took focus AND the user has not clicked elsewhere.
                if (Native.Last == inputBefore && Native.GetForegroundWindow() == win.Handle) {
                    Native.FocusWindow(prevFg);
                }
                Thread.Sleep(150);
                if (Native.Last == inputBefore && Native.GetForegroundWindow() == win.Handle && Native.IsWindowVisible(prevFg)) {
                    Native.FocusWindow(prevFg);
                }
            } else if (!keepBg) {
                Native.FocusWindow(win.Handle);
            }
            Native.Box b;
            if (Native.GetWindowRect(win.Handle, out b) && b.Width >= 32 && b.Height >= 32) {
                hud.Show(b, keepBg ? AgentHudMode.Background : AgentHudMode.Operating, win.App, Ui.T("Launched", "已启动"), 900, false);
            }
        }

        public McpToolOutput LaunchApp(McpLaunchRequest req)
        {
            lastObservation = null;
            if (!req.DryRun && IsStoppedByUser()) return StoppedByUserOutput();

            IntPtr prevFg = Native.GetForegroundWindow();
            uint inputBefore = Native.Last;
            string raw = (req.App ?? "").Trim();
            string lower = raw.ToLowerInvariant();
            bool isPractice = lower == "practice" || lower == "demo" || lower == "图表练习" || lower == "openskydive";

            if (isPractice) {
                var existing = FindPracticeWindows();
                if (req.ReuseExisting && existing.Count >= 1) {
                    var picked = existing.FirstOrDefault(x => x.OnScreen) ?? existing[0];
                    if (req.DryRun) {
                        return new McpToolOutput {
                            Data = new { status = "dry_run", action = "reuse", app = "practice", dock = req.Dock, window_opacity = req.WindowOpacity, window = WindowRecord(picked), approval_required = approvalMode != "auto" }
                        };
                    }
                    if (picked.Sleeping) picked.Wake(CancellationToken.None).GetAwaiter().GetResult();
                    FinishLaunchedWindow(picked, req, prevFg, inputBefore);
                    return new McpToolOutput { Data = new { status = "already_running", app = "practice", dock_zone = dock.GetZone(picked.Handle), window_opacity = dock.GetOpacity(picked.Handle), window = WindowRecord(picked) } };
                }
                string dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
                string exe = System.IO.Path.Combine(dir, "OpenSkydive.exe");
                if (!File.Exists(exe)) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "not_installed", error = "Sibling OpenSkydive.exe not found next to OpenSkydive.Mcp.exe.", app = "practice" }
                    };
                }
                if (req.DryRun) {
                    return new McpToolOutput {
                        Data = new { status = "dry_run", action = "launch", app = "practice", dock = req.Dock, window_opacity = req.WindowOpacity, executable = exe, approval_required = approvalMode != "auto" }
                    };
                }
                if (approvalMode != "auto") {
                    bool ok = OnUi(() => PromptApprovalOnUi("OpenSkydive", Ui.T("Launch", "启动应用"),
                        "OpenSkydive Practice\n" + exe + " --demo", null, null));
                    if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "launch", app = "practice" } };
                }
                var existingHandles = new HashSet<IntPtr>(FindPracticeWindows().Select(x => x.Handle));
                bool bgPractice = req.Background || defaultBackground;
                string practiceArgs = (bgPractice ? "--practice-only " : "--demo ") + (Ui.Zh ? "--zh" : "--en");
                Process.Start(new ProcessStartInfo(exe, practiceArgs) {
                    UseShellExecute = false,
                    WorkingDirectory = dir
                });
                var sw = Stopwatch.StartNew();
                WindowIdentity found = null;
                while (sw.ElapsedMilliseconds < req.WaitMs) {
                    Thread.Sleep(150);
                    var now = FindPracticeWindows().Where(x => x.OnScreen).ToList();
                    found = now.FirstOrDefault(x => !existingHandles.Contains(x.Handle)) ?? now.FirstOrDefault();
                    if (found != null) break;
                }
                if (found == null) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "launch_timeout", error = "OpenSkydive Practice window did not appear in time.", app = "practice" }
                    };
                }
                FinishLaunchedWindow(found, req, prevFg, inputBefore);
                return new McpToolOutput { Data = new { status = "launched", app = "practice", executable = exe, dock_zone = dock.GetZone(found.Handle), window_opacity = dock.GetOpacity(found.Handle), window = WindowRecord(found) } };
            }

            string key = AppCatalog.Key(raw);
            if (key == null) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new {
                        status = "unsupported_app",
                        error = "Only verified catalog apps are launchable: notepad, calc, mspaint, excel, powerpnt, winword, msedge, chrome, wechat, qq, or practice.",
                        app = raw
                    }
                };
            }

            var running = AppCatalog.Find(key, 0);
            if (req.ReuseExisting && running.Count == 1) {
                var win = running[0];
                if (req.DryRun) {
                    return new McpToolOutput {
                        Data = new { status = "dry_run", action = "reuse", app = key, dock = req.Dock, window = WindowRecord(win), needs_restore = win.Sleeping, approval_required = approvalMode != "auto" }
                    };
                }
                if (win.Sleeping) {
                    if (approvalMode != "auto") {
                        bool ok = OnUi(() => PromptApprovalOnUi(win.App, Ui.T("Restore", "恢复窗口"), win.App + " · " + win.Title + "\nAction: restore window", null, null));
                        if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "restore", app = key, window = WindowRecord(win) } };
                    }
                    win.Wake(CancellationToken.None).GetAwaiter().GetResult();
                }
                FinishLaunchedWindow(win, req, prevFg, inputBefore);
                return new McpToolOutput { Data = new { status = "already_running", app = key, dock_zone = dock.GetZone(win.Handle), window_opacity = dock.GetOpacity(win.Handle), window = WindowRecord(win) } };
            }

            string exePath = AppCatalog.Installed(key);
            if (String.IsNullOrEmpty(exePath)) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "not_installed", error = "Verified installation not found for '" + key + "'.", app = key }
                };
            }
            if (req.DryRun) {
                return new McpToolOutput {
                    Data = new { status = "dry_run", action = "launch", app = key, dock = req.Dock, executable = exePath, existing_count = running.Count, approval_required = approvalMode != "auto" }
                };
            }
            if (approvalMode != "auto") {
                bool ok = OnUi(() => PromptApprovalOnUi(AppCatalog.Name(key) ?? key, Ui.T("Launch", "启动应用"),
                    (AppCatalog.Name(key) ?? key) + "\n" + exePath, null, null));
                if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "launch", app = key, executable = exePath } };
            }

            var beforeHandles = new HashSet<IntPtr>(AppCatalog.Find(key, 0).Select(x => x.Handle));
            Process.Start(new ProcessStartInfo(exePath) {
                UseShellExecute = false,
                WorkingDirectory = System.IO.Path.GetDirectoryName(exePath)
            });

            var timer = Stopwatch.StartNew();
            WindowIdentity launched = null;
            while (timer.ElapsedMilliseconds < req.WaitMs) {
                Thread.Sleep(150);
                var current = AppCatalog.Find(key, 0).Where(x => x.OnScreen).ToList();
                launched = current.FirstOrDefault(x => !beforeHandles.Contains(x.Handle)) ?? current.FirstOrDefault();
                if (launched != null) break;
            }
            if (launched == null) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "launch_timeout", error = "Launched process did not produce an on-screen window within wait_ms.", app = key, executable = exePath }
                };
            }
            FinishLaunchedWindow(launched, req, prevFg, inputBefore);
            return new McpToolOutput {
                Data = new {
                    status = "launched",
                    app = key,
                    executable = exePath,
                    dock_zone = dock.GetZone(launched.Handle),
                    window_opacity = dock.GetOpacity(launched.Handle),
                    window = WindowRecord(launched)
                }
            };
        }

        public McpToolOutput PreflightChat(string app, int pid)
        {
            var args = pid > 0
                ? new[] { "--preflight", app, "--pid", pid.ToString(CultureInfo.InvariantCulture) }
                : new[] { "--preflight", app };
            var readMethod = typeof(Windows).GetMethod("Read", BindingFlags.Static | BindingFlags.NonPublic);
            if (readMethod == null) throw new InvalidOperationException("Preflight adapter unavailable.");
            Func<string, int, IEnumerable<FrameInfo>> inspect = (k, p) =>
                (IEnumerable<FrameInfo>)readMethod.Invoke(null, new object[] { k, p });
            using (var sw = new StringWriter(CultureInfo.InvariantCulture)) {
                Preflight.Run(args, inspect, sw);
                var parsed = McpProtocol.Json().DeserializeObject(sw.ToString().Trim());
                return new McpToolOutput { Data = parsed };
            }
        }

        static object WindowRecord(WindowIdentity w)
        {
            Native.Box box;
            bool hasBounds = Native.GetWindowRect(w.Handle, out box);
            bool visible = Native.IsWindowVisible(w.Handle);
            bool minimized = Native.IsIconic(w.Handle);
            bool cloaked = WindowIdentity.Cloaked(w.Handle);
            bool enabled = WindowIdentity.IsWindowEnabled(w.Handle);
            IntPtr owner = w.OwnerHandle;
            IntPtr fg = Native.GetForegroundWindow();
            return new {
                hwnd = w.Handle.ToInt64().ToString(CultureInfo.InvariantCulture),
                owner_hwnd = owner != IntPtr.Zero ? owner.ToInt64().ToString(CultureInfo.InvariantCulture) : null,
                is_dialog = w.IsDialog,
                is_foreground = fg == w.Handle,
                pid = w.Pid,
                app = w.App,
                title = w.Title,
                window_class = w.Class,
                visible = visible,
                minimized = minimized,
                cloaked = cloaked,
                enabled = enabled,
                sleeping = w.Sleeping,
                on_screen = w.OnScreen,
                bounds = hasBounds ? new { left = box.left, top = box.top, right = box.right, bottom = box.bottom, width = box.Width, height = box.Height } : null
            };
        }

        static bool MatchesAppFilter(WindowIdentity w, string appFilter)
        {
            if (String.IsNullOrWhiteSpace(appFilter)) return true;
            string key = AppCatalog.Key(appFilter);
            if (key != null) return AppCatalog.Matches(key, w.App);
            string norm = appFilter.Trim();
            if (norm.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) norm = norm.Substring(0, norm.Length - 4);
            return String.Equals(w.App, norm, StringComparison.OrdinalIgnoreCase) ||
                w.App.IndexOf(norm, StringComparison.OrdinalIgnoreCase) >= 0 ||
                w.Title.IndexOf(norm, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public McpToolOutput ListWindows(string app, int pid, string query, bool includeMinimized, bool includeDialogs)
        {
            var all = AppCatalog.Windows(includeDialogs);
            var matchedOwners = new HashSet<IntPtr>();
            foreach (var w in all) {
                if (WindowIdentity.Excluded(w.App)) continue;
                bool pidOk = pid <= 0 || w.Pid == pid;
                bool appOk = MatchesAppFilter(w, app);
                if (pidOk && appOk) matchedOwners.Add(w.Handle);
            }
            var filtered = all.Where(w => {
                if (WindowIdentity.Excluded(w.App)) return false;
                if (!includeMinimized && !w.OnScreen) return false;
                bool ownedByMatched = includeDialogs && w.IsDialog && w.OwnerHandle != IntPtr.Zero && matchedOwners.Contains(w.OwnerHandle);
                bool pidOk = pid <= 0 || w.Pid == pid || ownedByMatched;
                bool appOk = MatchesAppFilter(w, app) || ownedByMatched;
                bool queryOk = String.IsNullOrWhiteSpace(query) ||
                    w.App.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    w.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                return pidOk && appOk && queryOk;
            }).Select(WindowRecord).ToArray();
            return new McpToolOutput {
                Data = new {
                    status = "ok",
                    count = filtered.Length,
                    include_dialogs = includeDialogs,
                    windows = filtered
                }
            };
        }

        public McpToolOutput ListApps(string query)
        {
            var rows = new List<object>();
            foreach (var key in AppCatalog.Names) {
                string label = AppCatalog.Name(key) ?? key;
                if (!String.IsNullOrWhiteSpace(query) &&
                    label.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 &&
                    key.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                rows.Add(new { kind = "catalog", name = label, key = key });
            }
            var installed = DesktopProgram.List().GetAwaiter().GetResult();
            foreach (var prog in installed) {
                if (!String.IsNullOrWhiteSpace(query) && !prog.MatchesLabel(query)) continue;
                rows.Add(new {
                    kind = prog.AppId != null ? "store" : "installed",
                    name = prog.Name,
                    executable = prog.Executable,
                    app_id = prog.AppId
                });
            }
            return new McpToolOutput {
                Data = new {
                    status = "ok",
                    count = rows.Count,
                    apps = rows.ToArray()
                }
            };
        }

        WindowIdentity ResolveWindow(long hwnd, string app, int pid, out McpToolOutput errorOut)
        {
            errorOut = null;
            if (hwnd > 0) {
                IntPtr h = new IntPtr(hwnd);
                WindowIdentity w;
                try { w = new WindowIdentity(h); }
                catch (Exception) {
                    errorOut = new McpToolOutput {
                        IsError = true,
                        Data = new { status = "not_found", error = "Window handle is no longer valid or accessible.", hwnd = hwnd.ToString(CultureInfo.InvariantCulture) }
                    };
                    return null;
                }
                if (WindowIdentity.Excluded(w.App)) {
                    errorOut = new McpToolOutput {
                        IsError = true,
                        Data = new { status = "excluded", error = "Target app is excluded by safety policy (terminals, shells, and password managers are blocked).", app = w.App }
                    };
                    return null;
                }
                if (pid > 0 && w.Pid != pid) {
                    errorOut = new McpToolOutput {
                        IsError = true,
                        Data = new { status = "pid_mismatch", error = "Window PID does not match requested pid.", expected_pid = pid, actual_pid = w.Pid }
                    };
                    return null;
                }
                return w;
            }

            string key = AppCatalog.Key(app ?? "");
            List<WindowIdentity> matches;
            if (key != null) {
                matches = AppCatalog.Find(key, pid).Where(w => !WindowIdentity.Excluded(w.App)).ToList();
            } else {
                matches = AppCatalog.Windows()
                    .Where(w => !WindowIdentity.Excluded(w.App) && (pid <= 0 || w.Pid == pid) && MatchesAppFilter(w, app))
                    .ToList();
            }
            if (matches.Count == 0) {
                errorOut = new McpToolOutput {
                    IsError = true,
                    Data = new { status = "not_found", error = "No matching window found.", app = app, pid = pid }
                };
                return null;
            }
            if (matches.Count > 1) {
                errorOut = new McpToolOutput {
                    IsError = true,
                    Data = new {
                        status = "selection_required",
                        error = "Multiple matching windows found. Pass an explicit 'hwnd' or 'pid'.",
                        candidates = matches.Select(WindowRecord).ToArray()
                    }
                };
                return null;
            }
            return matches[0];
        }

        static bool SameSurface(WindowIdentity window, Native.Box box)
        {
            Native.Box now;
            return window.OnScreen && window.Same(false) && !WindowIdentity.Excluded(window.App) &&
                Native.GetWindowRect(window.Handle, out now) && now.Equals(box);
        }

        object[] CollectUiaControlsBounded(WindowIdentity window, Native.Box box, int maxControls, int timeoutMs, CancellationToken token, out bool timedOut)
        {
            if (!SameSurface(window, box)) throw new InvalidOperationException("Window changed before inspection.");
            timedOut = false;
            int budget = Math.Max(200, Math.Min(5000, timeoutMs > 0 ? timeoutMs : 1500));
            var gate = new object();
            var partial = new List<ObservedControl>();
            using (var innerCts = CancellationTokenSource.CreateLinkedTokenSource(token)) {
                var innerToken = innerCts.Token;
                var worker = Task.Run(() => CollectUiaControlsInto(window.Handle, box, maxControls, budget, innerToken, partial, gate));
                try {
                    var finished = Task.WhenAny(worker, Task.Delay(budget, token)).GetAwaiter().GetResult();
                    if (finished != worker) {
                        timedOut = true;
                        try { innerCts.Cancel(); } catch (Exception) { }
                    } else {
                        // Observe exceptions cleanly.
                        try { worker.GetAwaiter().GetResult(); } catch (Exception) { }
                    }
                } catch (OperationCanceledException) {
                    try { innerCts.Cancel(); } catch (Exception) { }
                    throw;
                }
                ObservedControl[] rows;
                lock (gate) { rows = partial.ToArray(); }
                if (!SameSurface(window, box)) throw new InvalidOperationException("Window changed during inspection.");
                lastObservation = new Observation(window, box, rows);
                return rows.Select(c => c.Describe(box)).ToArray();
            }
        }

        static void CollectUiaControlsInto(IntPtr handle, Native.Box box, int maxControls, int budgetMs, CancellationToken token, List<ObservedControl> results, object gate)
        {
            var interesting = new HashSet<ControlType>(new[] {
                ControlType.Button, ControlType.Edit, ControlType.Document, ControlType.ComboBox,
                ControlType.CheckBox, ControlType.RadioButton, ControlType.MenuItem, ControlType.TabItem,
                ControlType.ListItem, ControlType.Hyperlink, ControlType.TreeItem, ControlType.Slider,
                ControlType.SplitButton, ControlType.ToolBar, ControlType.Text, ControlType.DataItem, ControlType.Group
            });
            var root = AutomationElement.FromHandle(handle);
            if (root == null) return;
            var queue = new Queue<AutomationElement>();
            var walker = TreeWalker.ControlViewWalker;
            queue.Enqueue(root);
            int visited = 0;
            var sw = Stopwatch.StartNew();
            while (queue.Count > 0 && visited++ < 700 && sw.ElapsedMilliseconds < budgetMs) {
                if (token.IsCancellationRequested) break;
                lock (gate) { if (results.Count >= maxControls) break; }
                var el = queue.Dequeue();
                try {
                    var cur = el.Current;
                    // Exclude the subtree, including children of a password control.
                    if (cur.IsPassword || BackgroundInput.IsPasswordHwnd(new IntPtr(cur.NativeWindowHandle))) continue;
                    if (!cur.IsOffscreen && cur.IsEnabled) {
                        string name = (cur.Name ?? "").Trim();
                        var ct = cur.ControlType;
                        var r = cur.BoundingRectangle;
                        if (!r.IsEmpty && r.Width > 1 && r.Height > 1 && interesting.Contains(ct)) {
                            int cx = (int)(r.X + r.Width / 2);
                            int cy = (int)(r.Y + r.Height / 2);
                            if (box.Contains(new System.Drawing.Point(cx, cy)) &&
                                (name.Length > 0 || ct == ControlType.Edit || ct == ControlType.Document || ct == ControlType.ComboBox)) {
                                var rec = new ObservedControl(el, ct, name, cur.AutomationId ?? "", r);
                                lock (gate) {
                                    if (results.Count < maxControls) results.Add(rec);
                                }
                            }
                        }
                    }
                    for (var child = walker.GetFirstChild(el); child != null && queue.Count < 700 && sw.ElapsedMilliseconds < budgetMs; child = walker.GetNextSibling(child)) {
                        if (token.IsCancellationRequested) break;
                        queue.Enqueue(child);
                    }
                } catch (ElementNotAvailableException) { }
                catch (InvalidOperationException) { }
                catch (Exception) { }
            }
        }

        // Draws a clean 0..1000 coordinate ruler grid onto an in-memory screenshot copy only (never shown on desktop).
        internal static void DrawCoordinateGrid(Bitmap bmp, int normLeft, int normTop, int normRight, int normBottom)
        {
            int spanX = Math.Max(1, normRight - normLeft);
            int spanY = Math.Max(1, normBottom - normTop);
            int step = Math.Max(spanX, spanY) <= 450 ? 50 : 100;
            using (var g = Graphics.FromImage(bmp))
            using (var penMajor = new System.Drawing.Pen(System.Drawing.Color.FromArgb(115, 0, 229, 255), 1.0f))
            using (var penShadow = new System.Drawing.Pen(System.Drawing.Color.FromArgb(90, 0, 0, 0), 2.0f))
            using (var pillBg = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(195, 11, 15, 23)))
            using (var textBrush = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(245, 145, 249, 199)))
            using (var font = new System.Drawing.Font("Segoe UI", 9.5f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel)) {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int startX = ((normLeft + step - 1) / step) * step;
                if (startX <= normLeft) startX += step;
                for (int nx = startX; nx < normRight; nx += step) {
                    float px = (float)((nx - normLeft) * (bmp.Width - 1.0) / spanX);
                    g.DrawLine(penShadow, px, 0, px, bmp.Height);
                    g.DrawLine(penMajor, px, 0, px, bmp.Height);
                    string lbl = nx.ToString(CultureInfo.InvariantCulture);
                    var sz = g.MeasureString(lbl, font);
                    float lx = Math.Max(2, Math.Min(bmp.Width - sz.Width - 4, px - sz.Width / 2f));
                    g.FillRectangle(pillBg, lx - 2, 2, sz.Width + 4, sz.Height + 1);
                    g.DrawString(lbl, font, textBrush, lx, 2);
                }
                int startY = ((normTop + step - 1) / step) * step;
                if (startY <= normTop) startY += step;
                for (int ny = startY; ny < normBottom; ny += step) {
                    float py = (float)((ny - normTop) * (bmp.Height - 1.0) / spanY);
                    g.DrawLine(penShadow, 0, py, bmp.Width, py);
                    g.DrawLine(penMajor, 0, py, bmp.Width, py);
                    string lbl = ny.ToString(CultureInfo.InvariantCulture);
                    var sz = g.MeasureString(lbl, font);
                    float ly = Math.Max(18, Math.Min(bmp.Height - sz.Height - 4, py - sz.Height / 2f));
                    g.FillRectangle(pillBg, 2, ly - 1, sz.Width + 4, sz.Height + 1);
                    g.DrawString(lbl, font, textBrush, 4, ly);
                }
            }
        }

        // Capture a visible non-excluded window passively via PrintWindow without stealing foreground.
        sealed class MissingImageException : InvalidOperationException
        {
            internal readonly string Reason;
            internal MissingImageException(string reason, string message) : base(message) { Reason = reason; }
        }

        // A valid title bar can hide a blank client. Sampling is a hint only:
        // a real canvas may be empty. Ignore non-client chrome and the optional grid.
        static bool UniformClient(Bitmap image, IntPtr handle, Native.Box box)
        {
            Native.Box client;
            var origin = new System.Drawing.Point();
            if (!Native.GetClientRect(handle, out client) || !Native.ClientToScreen(handle, ref origin)) return false;
            var area = System.Drawing.Rectangle.Intersect(new System.Drawing.Rectangle(0, 0, image.Width, image.Height),
                new System.Drawing.Rectangle(origin.X - box.left, origin.Y - box.top, client.Width, client.Height));
            if (area.Width < 24 || area.Height < 24) return false;
            area.Inflate(-2, -2);
            var sample = image.GetPixel(area.Left, area.Top);
            int dx = Math.Max(1, area.Width / 64), dy = Math.Max(1, area.Height / 64);
            for (int y = area.Top; y < area.Bottom; y += dy)
                for (int x = area.Left; x < area.Right; x += dx)
                    if (image.GetPixel(x, y) != sample) return false;
            return true;
        }

        static byte[] CapturePassive(WindowIdentity identity, Native.Box box, bool originalSize)
        {
            string ignored;
            return CapturePassive(identity, box, originalSize, null, false, out ignored);
        }

        static byte[] CapturePassive(WindowIdentity identity, Native.Box box, bool originalSize, McpRegion region, bool drawGrid, out string warning)
        {
            warning = null;
            if ((long)box.Width * box.Height > 24000000)
                throw new InvalidOperationException("Window is too large to capture. Resize it first.");
            if (!SameSurface(identity, box))
                throw new InvalidOperationException("Window is not visible on screen.");
            using (var image = new Bitmap(box.Width, box.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
                using (var g = Graphics.FromImage(image)) {
                    var dc = g.GetHdc();
                    try {
                        if (!Native.PrintWindow(identity.Handle, dc, 2))
                            throw new MissingImageException("capture_failed", "Windows could not capture this window.");
                    } finally { g.ReleaseHdc(dc); }
                }
                if (!SameSurface(identity, box)) throw new InvalidOperationException("Window changed during capture.");
                bool varied = false;
                var sample = image.GetPixel(0, 0);
                for (int y = 1; y < box.Height && !varied; y += 19)
                    for (int x = 1; x < box.Width && !varied; x += 19)
                        varied = image.GetPixel(x, y) != sample;
                if (!varied)
                    throw new MissingImageException("blank_capture", "Window produced a blank image (protected or hardware-only surface).");
                if (!originalSize && UniformClient(image, identity.Handle, box)) warning = "uniform_client";

                int normL = 0, normT = 0, normR = 1000, normB = 1000;
                Bitmap working = image;
                Bitmap cropped = null;
                try {
                    if (region != null) {
                        normL = region.Left; normT = region.Top; normR = region.Right; normB = region.Bottom;
                        int cx = Math.Max(0, Math.Min(box.Width - 2, (int)Math.Round(box.Width * normL / 1000.0)));
                        int cy = Math.Max(0, Math.Min(box.Height - 2, (int)Math.Round(box.Height * normT / 1000.0)));
                        int cw = Math.Max(2, Math.Min(box.Width - cx, (int)Math.Round(box.Width * (normR - normL) / 1000.0)));
                        int ch = Math.Max(2, Math.Min(box.Height - cy, (int)Math.Round(box.Height * (normB - normT) / 1000.0)));
                        cropped = image.Clone(new System.Drawing.Rectangle(cx, cy, cw, ch), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                        working = cropped;
                    }
                    if (originalSize && !drawGrid) {
                        using (var ms = new MemoryStream()) {
                            working.Save(ms, ImageFormat.Png);
                            return ms.ToArray();
                        }
                    }
                    double scale = originalSize ? 1.0 : Math.Min(1.0, 1440.0 / Math.Max(working.Width, working.Height));
                    int outW = Math.Max(1, (int)Math.Round(working.Width * scale));
                    int outH = Math.Max(1, (int)Math.Round(working.Height * scale));
                    using (var outBmp = new Bitmap(working, outW, outH)) {
                        if (drawGrid) DrawCoordinateGrid(outBmp, normL, normT, normR, normB);
                        using (var ms = new MemoryStream()) {
                            outBmp.Save(ms, ImageFormat.Png);
                            return ms.ToArray();
                        }
                    }
                } finally {
                    if (cropped != null) cropped.Dispose();
                }
            }
        }

        static object[] FormatOcrItems(OcrTextItem[] items)
        {
            if (items == null) return null;
            return items.Select(it => (object)new {
                text = it.Text,
                x = it.X,
                y = it.Y,
                left = it.Left,
                top = it.Top,
                right = it.Right,
                bottom = it.Bottom
            }).ToArray();
        }

        static byte[] InvertPng(byte[] png)
        {
            using (var msIn = new MemoryStream(png, false))
            using (var src = new Bitmap(msIn))
            using (var dst = new Bitmap(src.Width, src.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            using (var g = Graphics.FromImage(dst))
            using (var ia = new ImageAttributes()) {
                var cm = new ColorMatrix(new float[][] {
                    new float[] { -1, 0, 0, 0, 0 },
                    new float[] { 0, -1, 0, 0, 0 },
                    new float[] { 0, 0, -1, 0, 0 },
                    new float[] { 0, 0, 0, 1, 0 },
                    new float[] { 1, 1, 1, 0, 1 }
                });
                ia.SetColorMatrix(cm);
                g.DrawImage(src, new System.Drawing.Rectangle(0, 0, src.Width, src.Height),
                    0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                using (var msOut = new MemoryStream()) {
                    dst.Save(msOut, ImageFormat.Png);
                    return msOut.ToArray();
                }
            }
        }

        static OcrTextItem ResolveOcrTarget(WindowIdentity w, Native.Box box, string ocrText, int matchIndex, CancellationToken token)
        {
            byte[] png = null;
            try {
                png = CapturePassive(w, box, true);
                var items = LocalText.LinesWithBoxes(png, token).GetAwaiter().GetResult();
                if (items == null)
                    throw new InvalidOperationException("On-device Windows OCR is unavailable (install a Windows OCR language pack).");
                var hit = LocalText.FindTextMatch(items, ocrText, matchIndex);
                if (hit == null) {
                    // Dark-mode fallback: invert light-on-dark surfaces once on miss so dark apps (web/Electron) match reliably.
                    byte[] inv = null;
                    try {
                        inv = InvertPng(png);
                        var invItems = LocalText.LinesWithBoxes(inv, token).GetAwaiter().GetResult();
                        hit = LocalText.FindTextMatch(invItems, ocrText, matchIndex);
                    } finally {
                        if (inv != null) Array.Clear(inv, 0, inv.Length);
                    }
                }
                if (hit == null)
                    throw new InvalidOperationException("OCR could not find visible text matching '" + ocrText + "' in target window.");
                return hit;
            } finally {
                if (png != null) Array.Clear(png, 0, png.Length);
            }
        }

        public McpToolOutput InspectWindow(long hwnd, string app, int pid, int maxControls, int uiaTimeoutMs)
        {
            lastObservation = null;
            McpToolOutput err;
            var w = ResolveWindow(hwnd, app, pid, out err);
            if (w == null) return err;
            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }
            Native.Box box;
            if (!Native.GetWindowRect(w.Handle, out box) || box.Width < 32 || box.Height < 32) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "invalid_bounds", error = "Window bounds are unavailable or too small.", window = WindowRecord(w) }
                };
            }
            var sw = Stopwatch.StartNew();
            object[] controls;
            bool uiaTimedOut;
            TouchSession(w.Handle, box, w.App);
            ShowPassiveHud(box, w.App, Ui.T("Inspecting UIA", "UIA 控件读取"));
            try {
                controls = CollectUiaControlsBounded(w, box, maxControls, uiaTimeoutMs, CancellationToken.None, out uiaTimedOut);
            } catch {
                if (!IsStoppedByUser()) hud.Hide();
                throw;
            }
            sw.Stop();
            if (IsSessionActive()) ScheduleThinkingReturn(box, w.App, 350);
            return new McpToolOutput {
                Data = new {
                    status = "ok",
                    window = WindowRecord(w),
                    coordinate_space = "norm1000",
                    elapsed_ms = sw.ElapsedMilliseconds,
                    uia_timed_out = uiaTimedOut,
                    control_count = controls.Length,
                    controls = controls
                }
            };
        }

        public McpToolOutput ReadText(long hwnd, string app, int pid, bool groupsOnly, string query, bool includeBoxes)
        {
            lastObservation = null;
            McpToolOutput err;
            var w = ResolveWindow(hwnd, app, pid, out err);
            if (w == null) return err;
            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }
            if (groupsOnly && !AppCatalog.IsChat(w.App)) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "invalid_arguments", error = "groups_only is supported only for QQ or WeChat windows.", app = w.App }
                };
            }
            Native.Box box;
            if (!Native.GetWindowRect(w.Handle, out box) || box.Width < 32 || box.Height < 32)
                throw new InvalidOperationException("Window bounds are unavailable.");

            byte[] png = null;
            var sw = Stopwatch.StartNew();
            TouchSession(w.Handle, box, w.App);
            ShowPassiveHud(box, w.App, groupsOnly ? Ui.T("Local OCR (groups)", "本机 OCR 群名") : Ui.T("Local OCR", "本机 OCR 读字"));
            try {
                png = CapturePassive(w, box, true);
                var allItems = LocalText.LinesWithBoxes(png, CancellationToken.None).GetAwaiter().GetResult();
                sw.Stop();
                if (allItems == null) {
                    if (!IsStoppedByUser()) hud.Hide();
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "ocr_unavailable", error = "No Windows OCR language pack is installed." }
                    };
                }
                IEnumerable<OcrTextItem> seq = allItems;
                if (groupsOnly) seq = seq.Where(it => LocalText.Candidate(it.Text));
                if (!String.IsNullOrWhiteSpace(query))
                    seq = seq.Where(it => it.Text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                var filteredItems = seq.ToArray();
                var filteredLines = filteredItems.Select(it => it.Text).ToArray();
                if (IsSessionActive()) ScheduleThinkingReturn(box, w.App, 450);
                return new McpToolOutput {
                    Data = new {
                        status = "ok",
                        on_device = true,
                        coordinate_space = "norm1000",
                        window = WindowRecord(w),
                        elapsed_ms = sw.ElapsedMilliseconds,
                        total_lines = allItems.Length,
                        matched_lines = filteredLines.Length,
                        groups_only = groupsOnly,
                        lines = filteredLines,
                        items = includeBoxes ? FormatOcrItems(filteredItems) : null
                    }
                };
            } catch {
                if (!IsStoppedByUser()) hud.Hide();
                throw;
            } finally {
                if (png != null) Array.Clear(png, 0, png.Length);
            }
        }

        public McpToolOutput ObserveWindow(long hwnd, string app, int pid, bool includeControls, bool includeOcr, bool grid, McpRegion region, int uiaTimeoutMs)
        {
            lastObservation = null;
            McpToolOutput err;
            var w = ResolveWindow(hwnd, app, pid, out err);
            if (w == null) return err;
            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }
            Native.Box box;
            if (!Native.GetWindowRect(w.Handle, out box) || box.Width < 32 || box.Height < 32)
                throw new InvalidOperationException("Window bounds are unavailable.");

            var sw = Stopwatch.StartNew();
            byte[] scaledPng = null;
            string imageWarning = null;
            object[] controls = null;
            bool uiaTimedOut = false;
            string[] ocrLines = null;
            object[] ocrItems = null;
            TouchSession(w.Handle, box, w.App);
            ShowPassiveHud(box, w.App, Ui.T("Observing window", "正在查看窗口"));
            try {
                try {
                    scaledPng = CapturePassive(w, box, false, region, grid, out imageWarning);
                } catch (MissingImageException ex) {
                    if (!includeControls) throw;
                    imageWarning = ex.Reason;
                }
                if (includeControls) {
                    controls = CollectUiaControlsBounded(w, box, 80, uiaTimeoutMs, CancellationToken.None, out uiaTimedOut);
                }
                if (scaledPng == null && (controls == null || controls.Length == 0))
                    throw new InvalidOperationException("No screenshot or usable UIA controls. Inspect the window again.");
                if (includeOcr && scaledPng != null) {
                    byte[] orig = null;
                    try {
                        orig = CapturePassive(w, box, true);
                        var items = LocalText.LinesWithBoxes(orig, CancellationToken.None).GetAwaiter().GetResult();
                        if (items != null) {
                            ocrLines = items.Select(it => it.Text).ToArray();
                            ocrItems = FormatOcrItems(items);
                        }
                    } finally {
                        if (orig != null) Array.Clear(orig, 0, orig.Length);
                    }
                }
            } catch {
                if (!IsStoppedByUser()) hud.Hide();
                throw;
            }
            sw.Stop();
            if (IsSessionActive()) ScheduleThinkingReturn(box, w.App, 450);
            return new McpToolOutput {
                Image = scaledPng == null ? null : new McpImagePayload { Png = scaledPng, MimeType = "image/png" },
                Data = new {
                    status = scaledPng == null ? "controls_only" : "ok",
                    screenshot_returned = scaledPng != null,
                    image_warning = imageWarning,
                    window = WindowRecord(w),
                    coordinate_space = "norm1000",
                    grid = scaledPng != null && grid,
                    region = region == null ? null : new { left = region.Left, top = region.Top, right = region.Right, bottom = region.Bottom },
                    image_bytes = scaledPng == null ? 0 : scaledPng.Length,
                    elapsed_ms = sw.ElapsedMilliseconds,
                    uia_timed_out = uiaTimedOut,
                    controls = controls,
                    ocr_lines = ocrLines,
                    ocr_items = ocrItems
                }
            };
        }

        void ShowOverlayOnUi(Native.Box b, Step step, string label, int durationMs)
        {
            CloseOverlayOnUi();
            double dpiX = 1.0, dpiY = 1.0;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) {
                dpiX = g.DpiX / 96.0;
                dpiY = g.DpiY / 96.0;
            }
            double left = b.left / dpiX;
            double top = b.top / dpiY;
            double width = b.Width / dpiX;
            double height = b.Height / dpiY;

            var canvas = new Canvas();
            var w = new Window {
                Title = "OpenSkydive • Guide",
                Topmost = true, ShowInTaskbar = false, ShowActivated = false,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = System.Windows.Media.Brushes.Transparent,
                IsHitTestVisible = false,
                Left = left, Top = top, Width = width, Height = height, Content = canvas
            };
            w.SourceInitialized += (s, e) => {
                IntPtr handle = Ui.Handle(w);
                Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x20 | 0x08000000 | 0x80);
            };
            double x = width * step.x / 1000.0;
            double y = height * step.y / 1000.0;
            var accent = Ui.Color(step.IsAction ? "#FFC963" : "#23E5A5");
            if (step.kind != "note") {
                bool ring = step.kind == "circle";
                double rx = ring ? 52 : 16, ry = ring ? 24 : 16;
                if (ring && step.x2 > step.x && step.y2 > step.y) {
                    rx = Math.Min(235, Math.Max(20, (step.x2 - step.x) * width / 1000.0 + 9));
                    ry = Math.Min(96, Math.Max(15, (step.y2 - step.y) * height / 1000.0 + 7));
                }
                foreach (bool back in new[] { true, false }) {
                    var outline = new Ellipse { Width = 2 * rx, Height = 2 * ry, Stroke = back ? Ui.Color("#98223138") : accent, StrokeThickness = back ? 6.5 : 3.5 };
                    Canvas.SetLeft(outline, x - rx); Canvas.SetTop(outline, y - ry); canvas.Children.Add(outline);
                }
                if (!ring) {
                    var pointer = AgentHudStyle.CreateBlackPointer(0.95);
                    Canvas.SetLeft(pointer, x); Canvas.SetTop(pointer, y); canvas.Children.Add(pointer);
                }
            }
            if (!String.IsNullOrWhiteSpace(label)) {
                var tag = new Border {
                    Background = Ui.Color("#16212B"), BorderBrush = accent, BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(9), Padding = new Thickness(10, 5, 10, 6),
                    Child = new TextBlock { Text = label, Foreground = System.Windows.Media.Brushes.White, TextWrapping = TextWrapping.Wrap, FontSize = 13, MaxWidth = Math.Max(40, Math.Min(280, width - 24)) }
                };
                tag.Measure(new System.Windows.Size(Double.PositiveInfinity, Double.PositiveInfinity));
                double tx = Math.Max(2, Math.Min(x - tag.DesiredSize.Width / 2, width - tag.DesiredSize.Width - 2));
                double ty = Math.Max(2, Math.Min(y + 28, height - tag.DesiredSize.Height - 2));
                Canvas.SetLeft(tag, tx); Canvas.SetTop(tag, ty); canvas.Children.Add(tag);
            }
            activeOverlay = w;
            w.Show();
            if (durationMs > 0) {
                overlayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(durationMs) };
                overlayTimer.Tick += (s, e) => CloseOverlayOnUi();
                overlayTimer.Start();
            }
        }

        public McpToolOutput GuideOverlay(McpGuideRequest req)
        {
            McpToolOutput err;
            var w = ResolveWindow(req.Hwnd, req.App, req.Pid, out err);
            if (w == null) return err;
            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new { status = "needs_restore", needs_restore = true, window = WindowRecord(w) }
                };
            }
            var target = new Target(w.Handle);
            var box = target.Bounds();
            var step = new Step(req.Kind, String.IsNullOrWhiteSpace(req.Text) ? (req.Control ?? req.OcrText ?? "") : req.Text);
            string ocrMatched = null;
            if (!String.IsNullOrWhiteSpace(req.OcrText) && req.Kind != "note") {
                var hit = ResolveOcrTarget(w, box, req.OcrText, req.MatchIndex, CancellationToken.None);
                step.x = hit.X; step.y = hit.Y; step.x2 = hit.Right; step.y2 = hit.Bottom;
                ocrMatched = hit.Text;
            } else if ((!String.IsNullOrWhiteSpace(req.Control) || !String.IsNullOrWhiteSpace(req.AutomationId)) && req.Kind != "note") {
                step.text = req.Control ?? "";
                target.Locate(step, box, CancellationToken.None, "click", req.AutomationId, req.ControlType);
            } else {
                step.x = req.X ?? 500;
                step.y = req.Y ?? (req.Kind == "note" ? 320 : 500);
            }
            step.Validate(true);
            string label = String.IsNullOrWhiteSpace(req.Text) ? (req.Control ?? ocrMatched ?? req.Kind) : req.Text;
            OnUi<bool>(() => { ShowOverlayOnUi(box, step, label, req.DurationMs); return true; });
            return new McpToolOutput {
                Data = new {
                    status = "shown",
                    window = WindowRecord(w),
                    kind = step.kind,
                    x = step.x,
                    y = step.y,
                    ocr_matched = ocrMatched,
                    label = label,
                    duration_ms = req.DurationMs
                }
            };
        }

        static string McpActionLabel(string action)
        {
            switch (action) {
                case "click": return Ui.T("Click", "点击");
                case "doubleclick": return Ui.T("Double-click", "双击");
                case "rightclick": return Ui.T("Right-click", "右击");
                case "invoke": return Ui.T("Invoke control", "触发控件");
                case "check": return Ui.T("Check", "勾选");
                case "uncheck": return Ui.T("Uncheck", "取消勾选");
                case "select": return Ui.T("Select item", "选择项目");
                case "expand": return Ui.T("Expand", "展开");
                case "collapse": return Ui.T("Collapse", "折叠");
                case "set_value": return Ui.T("Replace field contents", "替换输入框内容");
                case "drag": return Ui.T("Drag", "拖动");
                case "scroll": return Ui.T("Scroll", "滚动");
                case "type": return Ui.T("Type", "输入文字");
                case "key": return Ui.T("Press", "按键");
                case "office_chart": return Ui.T("Office chart", "修改图表");
                case "restore": return Ui.T("Restore", "恢复窗口");
                case "wait": return Ui.T("Wait", "等待");
                case "wait_idle": return Ui.T("Wait idle", "等待空闲");
                case "batch": return Ui.T("Batch", "批量操作");
                default: return action;
            }
        }

        bool PromptApprovalOnUi(string appName, string title, string detail, Native.Box? box, Step previewStep)
        {
            if (box.HasValue) {
                hud.Show(box.Value, AgentHudMode.Pending, appName, title, 0, false);
                if (previewStep != null && (previewStep.IsPointer || previewStep.kind == "scroll")) {
                    hud.MoveCursor(box.Value, box.Value.At(previewStep.x, previewStep.y), title, false);
                    ShowOverlayOnUi(box.Value, previewStep, title, 0);
                }
            }
            bool approved = false;
            var dlg = new Window {
                Title = "OpenSkydive MCP  ·  " + title,
                Width = 440, SizeToContent = SizeToContent.Height,
                Topmost = true, WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize, Background = Ui.Color("#141B24")
            };
            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock {
                Text = Ui.T("External agent requests one desktop action", "外部智能体请求执行一次桌面操作"),
                Foreground = Ui.Color("#91F9C7"), FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 8)
            });
            root.Children.Add(new TextBlock {
                Text = detail, Foreground = System.Windows.Media.Brushes.White,
                TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 0, 0, 14)
            });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancel = new Button { Content = Ui.T("Cancel", "取消"), Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
            var allow = new Button { Content = Ui.T("Allow once", "仅允许本次"), Padding = new Thickness(16, 6, 16, 6), Background = Ui.Color("#1E6F50"), Foreground = System.Windows.Media.Brushes.White };
            cancel.Click += (s, e) => { approved = false; dlg.Close(); };
            allow.Click += (s, e) => { approved = true; dlg.Close(); };
            row.Children.Add(cancel);
            row.Children.Add(allow);
            root.Children.Add(row);
            dlg.Content = root;
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
            timeout.Tick += (s, e) => { timeout.Stop(); approved = false; dlg.Close(); };
            timeout.Start();
            try {
                dlg.ShowDialog();
            } finally {
                timeout.Stop();
                CloseOverlayOnUi();
                if (!approved) hud.Hide();
            }
            return approved;
        }

        McpToolOutput BuildActOutput(
            WindowIdentity w, string action, int x, int y, McpActRequest req, CancellationToken token,
            string mode = "foreground", string dispatch = "foreground_input", bool stoleFocus = true, bool movedMouse = true,
            string ocrMatched = null, object[] stepResults = null, int? completedSteps = null,
            string effect = null, string status = "executed")
        {
            McpImagePayload postImage = null;
            string imageWarning = null;
            object[] postControls = null;
            string[] postOcrLines = null;
            object[] postOcrItems = null;
            bool uiaTimedOut = false;
            object postWindow = WindowRecord(w);

            if (req.VerifyAfter) {
                try {
                    Task.Delay(200, token).GetAwaiter().GetResult();
                    if (!w.Same(false)) throw new OperationCanceledException();
                    var fresh = new WindowIdentity(w.Handle);
                    if (fresh.Pid != w.Pid || WindowIdentity.Excluded(fresh.App)) throw new OperationCanceledException();
                    postWindow = WindowRecord(fresh);
                    Native.Box freshBox;
                    if (fresh.OnScreen && Native.GetWindowRect(fresh.Handle, out freshBox) && freshBox.Width >= 32 && freshBox.Height >= 32) {
                        try {
                            byte[] png = CapturePassive(fresh, freshBox, false, req.VerifyRegion, req.VerifyGrid, out imageWarning);
                            postImage = new McpImagePayload { Png = png, MimeType = "image/png" };
                        } catch (MissingImageException ex) { imageWarning = ex.Reason; }
                        if (req.VerifyControls) {
                            postControls = CollectUiaControlsBounded(fresh, freshBox, 60, req.UiaTimeoutMs, token, out uiaTimedOut);
                        }
                        if (req.VerifyOcr && postImage != null) {
                            byte[] orig = null;
                            try {
                                orig = CapturePassive(fresh, freshBox, true);
                                var items = LocalText.LinesWithBoxes(orig, token).GetAwaiter().GetResult();
                                if (items != null) {
                                    postOcrLines = items.Select(it => it.Text).ToArray();
                                    postOcrItems = FormatOcrItems(items);
                                }
                            } finally {
                                if (orig != null) Array.Clear(orig, 0, orig.Length);
                            }
                        }
                    }
                } catch (OperationCanceledException) {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                } catch (Exception) { }
            }

            return new McpToolOutput {
                Image = postImage,
                Data = new {
                    status = status,
                    effect = effect,
                    effect_verified = effect == "confirmed" || effect == "already_satisfied",
                    screenshot_returned = postImage != null,
                    image_warning = imageWarning,
                    action = action,
                    mode = mode,
                    dispatch = dispatch,
                    stole_focus = stoleFocus,
                    moved_mouse = movedMouse,
                    window = postWindow,
                    x = x,
                    y = y,
                    ocr_matched = ocrMatched,
                    completed_steps = completedSteps,
                    step_results = stepResults,
                    verified = req.VerifyAfter && postImage != null,
                    uia_timed_out = uiaTimedOut,
                    post_controls = postControls,
                    post_ocr_lines = postOcrLines,
                    post_ocr_items = postOcrItems
                }
            };
        }

        McpToolOutput WaitForUserIdle(McpActRequest req, WindowIdentity w)
        {
            int targetIdle = req.MinIdleMs > 0 ? req.MinIdleMs : 2000;
            int maxWait = req.WaitMs > 0 ? req.WaitMs : 10000;
            if (req.DryRun) {
                return new McpToolOutput {
                    Data = new { status = "dry_run", action = "wait_idle", min_idle_ms = targetIdle, wait_ms = maxWait, user_idle_ms = Native.IdleMs }
                };
            }
            using (var opCts = new CancellationTokenSource()) {
                lock (sessionLock) { activeOpCts = opCts; }
                SetEscMonitor(true);
                var sw = Stopwatch.StartNew();
                try {
                    while (true) {
                        if (IsStoppedByUser()) return StoppedByUserOutput();
                        uint idle = Native.IdleMs;
                        if (!Native.Held && idle >= (uint)targetIdle) {
                            return new McpToolOutput {
                                Data = new {
                                    status = "idle_ready",
                                    action = "wait_idle",
                                    user_idle_ms = idle,
                                    min_idle_ms = targetIdle,
                                    waited_ms = sw.ElapsedMilliseconds,
                                    window = w != null ? WindowRecord(w) : null
                                }
                            };
                        }
                        if (sw.ElapsedMilliseconds >= maxWait) {
                            return new McpToolOutput {
                                Data = new {
                                    status = "user_active",
                                    action = "wait_idle",
                                    user_idle_ms = idle,
                                    min_idle_ms = targetIdle,
                                    waited_ms = sw.ElapsedMilliseconds,
                                    error = "User remained active during wait_idle window. Yielded cleanly."
                                }
                            };
                        }
                        Task.Delay(100, opCts.Token).GetAwaiter().GetResult();
                    }
                } catch (OperationCanceledException) {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                    return new McpToolOutput { Data = new { status = "cancelled", action = "wait_idle" } };
                } finally {
                    lock (sessionLock) { if (activeOpCts == opCts) activeOpCts = null; }
                    SetEscMonitor(false);
                }
            }
        }

        public McpToolOutput Act(McpActRequest req)
        {
            var snapshot = lastObservation;
            if (!req.DryRun) lastObservation = null;
            if (!req.DryRun && IsStoppedByUser()) return StoppedByUserOutput();
            if (elementWork != null && !elementWork.IsCompleted)
                return ElementError("uia_busy", "A previous UIA request has not returned. Reinspect before deciding on another action.");
            if (req.ElementRef != null) return ActOnElement(req, snapshot);

            if (req.Action == "wait_idle") {
                WindowIdentity optW = null;
                if (req.Hwnd > 0 || !String.IsNullOrWhiteSpace(req.App)) {
                    McpToolOutput optErr;
                    optW = ResolveWindow(req.Hwnd, req.App, req.Pid, out optErr);
                    if (optW == null) return optErr;
                }
                return WaitForUserIdle(req, optW);
            }

            McpToolOutput err;
            var w = ResolveWindow(req.Hwnd, req.App, req.Pid, out err);
            if (w == null) return err;

            if (req.Action == "restore") {
                if (req.DryRun) {
                    return new McpToolOutput {
                        Data = new {
                            status = "dry_run",
                            action = "restore",
                            window = WindowRecord(w),
                            needs_restore = w.Sleeping,
                            approval_required = approvalMode != "auto"
                        }
                    };
                }
                if (!w.Sleeping) {
                    Native.FocusWindow(w.Handle);
                    return new McpToolOutput { Data = new { status = "already_visible", window = WindowRecord(w) } };
                }
                if (approvalMode != "auto") {
                    bool ok = OnUi(() => PromptApprovalOnUi(w.App, McpActionLabel("restore"), w.App + " · " + w.Title + "\nAction: restore window", null, null));
                    if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "restore", window = WindowRecord(w) } };
                }
                w.Wake(CancellationToken.None).GetAwaiter().GetResult();
                Native.Box wokenBox;
                if (Native.GetWindowRect(w.Handle, out wokenBox) && wokenBox.Width >= 32 && wokenBox.Height >= 32) {
                    TouchSession(w.Handle, wokenBox, w.App);
                    hud.Show(wokenBox, AgentHudMode.Operating, w.App, McpActionLabel("restore"), IsSessionActive() ? 0 : 900, false);
                    if (IsSessionActive()) ScheduleThinkingReturn(wokenBox, w.App, 550);
                }
                return new McpToolOutput { Data = new { status = "executed", action = "restore", window = WindowRecord(w) } };
            }

            if (w.Sleeping || !w.OnScreen) {
                return new McpToolOutput {
                    Data = new {
                        status = "needs_restore",
                        needs_restore = true,
                        window = WindowRecord(w),
                        hint = "Window is minimized, hidden, or cloaked. Call skydive_act with action='restore' first."
                    }
                };
            }

            if (req.Action == "batch") {
                return ExecuteBatch(w, req);
            }

            return ExecuteSingleAct(w, req, true);
        }

        McpToolOutput ExecuteBatch(WindowIdentity w, McpActRequest req)
        {
            var steps = req.Steps ?? new McpBatchStep[0];
            if (req.DryRun) {
                return new McpToolOutput {
                    Data = new {
                        status = "dry_run",
                        action = "batch",
                        mode = EffectiveMode(req.Mode),
                        total_steps = steps.Length,
                        steps = steps.Select((s, idx) => new {
                            index = idx + 1,
                            action = s.Action,
                            control = s.Control,
                            automation_id = s.AutomationId,
                            ocr_text = s.OcrText,
                            x = s.X,
                            y = s.Y
                        }).ToArray(),
                        window = WindowRecord(w),
                        approval_required = approvalMode != "auto"
                    }
                };
            }
            if (approvalMode != "auto") {
                string summary = w.App + " · " + w.Title + "\nBatch (" + steps.Length + " steps): " +
                    String.Join(" -> ", steps.Select(s => s.Action).ToArray());
                Native.Box b;
                Native.Box? bOpt = Native.GetWindowRect(w.Handle, out b) ? (Native.Box?)b : null;
                bool ok = OnUi(() => PromptApprovalOnUi(w.App, McpActionLabel("batch"), summary, bOpt, null));
                if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "batch", total_steps = steps.Length, window = WindowRecord(w) } };
            }

            var results = new List<object>();
            int completed = 0;
            int lastX = 500, lastY = 500;
            string lastMode = EffectiveMode(req.Mode);
            bool anyStoleFocus = false, anyMovedMouse = false;

            for (int i = 0; i < steps.Length; i++) {
                if (IsStoppedByUser()) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new {
                            status = "stopped_by_user",
                            stopped_by_user = true,
                            action = "batch",
                            completed_steps = completed,
                            total_steps = steps.Length,
                            step_results = results.ToArray(),
                            error = "User pressed Esc twice to stop batch execution."
                        }
                    };
                }
                var sub = steps[i];
                var sw = Stopwatch.StartNew();
                var subReq = new McpActRequest {
                    Hwnd = w.Handle.ToInt64(), App = req.App, Pid = req.Pid,
                    Action = sub.Action, Control = sub.Control, AutomationId = sub.AutomationId,
                    ControlType = sub.ControlType, OcrText = sub.OcrText, MatchIndex = sub.MatchIndex,
                    X = sub.X, Y = sub.Y, X2 = sub.X2, Y2 = sub.Y2,
                    Text = sub.Text, WaitMs = sub.WaitMs, ScrollSteps = sub.ScrollSteps,
                    MinIdleMs = sub.MinIdleMs > 0 ? sub.MinIdleMs : (i == 0 ? req.MinIdleMs : 0),
                    ClearFirst = sub.ClearFirst, Submit = sub.Submit, NewlineMode = sub.NewlineMode,
                    Fast = req.Fast, Mode = req.Mode, AllowForegroundFallback = req.AllowForegroundFallback,
                    VerifyAfter = false, DryRun = false,
                    Step = i + 1, TotalSteps = steps.Length,
                    Stage = !String.IsNullOrWhiteSpace(sub.Stage) ? sub.Stage : (McpActionLabel(sub.Action) + " (" + (i + 1) + "/" + steps.Length + ")")
                };
                McpToolOutput subOut;
                try {
                    if (sub.Action == "wait_idle") subOut = WaitForUserIdle(subReq, w);
                    else subOut = ExecuteSingleAct(w, subReq, false);
                } catch (Exception ex) {
                    sw.Stop();
                    results.Add(new { index = i + 1, action = sub.Action, status = "error", error = ex.GetBaseException().Message, elapsed_ms = sw.ElapsedMilliseconds });
                    return new McpToolOutput {
                        IsError = true,
                        Data = new {
                            status = "batch_failed",
                            action = "batch",
                            failed_step = i + 1,
                            completed_steps = completed,
                            total_steps = steps.Length,
                            error = ex.GetBaseException().Message,
                            step_results = results.ToArray(),
                            window = WindowRecord(w)
                        }
                    };
                }
                sw.Stop();
                var d = McpProtocol.Json().DeserializeObject(McpProtocol.Json().Serialize(subOut.Data)) as Dictionary<string, object>;
                string st = d != null && d.ContainsKey("status") ? Convert.ToString(d["status"]) : (subOut.IsError ? "error" : "executed");
                if (d != null) {
                    if (d.ContainsKey("x") && d["x"] != null) lastX = Convert.ToInt32(d["x"]);
                    if (d.ContainsKey("y") && d["y"] != null) lastY = Convert.ToInt32(d["y"]);
                    if (d.ContainsKey("mode") && d["mode"] != null) lastMode = Convert.ToString(d["mode"]);
                    if (d.ContainsKey("stole_focus") && d["stole_focus"] is bool && (bool)d["stole_focus"]) anyStoleFocus = true;
                    if (d.ContainsKey("moved_mouse") && d["moved_mouse"] is bool && (bool)d["moved_mouse"]) anyMovedMouse = true;
                }
                results.Add(new {
                    index = i + 1,
                    action = sub.Action,
                    status = st,
                    dispatch = d != null && d.ContainsKey("dispatch") ? d["dispatch"] : null,
                    x = d != null && d.ContainsKey("x") ? d["x"] : null,
                    y = d != null && d.ContainsKey("y") ? d["y"] : null,
                    ocr_matched = d != null && d.ContainsKey("ocr_matched") ? d["ocr_matched"] : null,
                    error = d != null && d.ContainsKey("error") ? d["error"] : null,
                    elapsed_ms = sw.ElapsedMilliseconds
                });
                bool stepOk = !subOut.IsError && (st == "executed" || st == "idle_ready" || st == "no_change");
                if (!stepOk) {
                    return new McpToolOutput {
                        IsError = subOut.IsError || st == "background_unsupported",
                        Data = new {
                            status = st == "user_active" || st == "stopped_by_user" ? st : "batch_stopped",
                            action = "batch",
                            failed_step = i + 1,
                            completed_steps = completed,
                            total_steps = steps.Length,
                            user_idle_ms = d != null && d.ContainsKey("user_idle_ms") ? d["user_idle_ms"] : null,
                            error = d != null && d.ContainsKey("error") ? d["error"] : ("Batch stopped at step #" + (i + 1) + " with status '" + st + "'."),
                            step_results = results.ToArray(),
                            window = WindowRecord(w)
                        }
                    };
                }
                completed++;
                if (i + 1 < steps.Length) Thread.Sleep(req.Fast ? 45 : 75);
            }

            return BuildActOutput(w, "batch", lastX, lastY, req, CancellationToken.None,
                lastMode, "batch", anyStoleFocus, anyMovedMouse, null, results.ToArray(), completed);
        }

        McpToolOutput ExecuteSingleAct(WindowIdentity w, McpActRequest req, bool promptApproval)
        {
            var target = new Target(w.Handle);
            var box = target.Bounds();
            TouchSession(w.Handle, box, target.App);

            if (req.Action == "wait") {
                int delay = req.WaitMs > 0 ? req.WaitMs : 500;
                if (req.DryRun) {
                    return new McpToolOutput { Data = new { status = "dry_run", action = "wait", wait_ms = delay, window = WindowRecord(w) } };
                }
                string waitMode = EffectiveMode(req.Mode);
                using (var opCts = new CancellationTokenSource()) {
                    lock (sessionLock) { activeOpCts = opCts; }
                    SetEscMonitor(true);
                    hud.Show(box, waitMode == "background" ? AgentHudMode.Background : AgentHudMode.Thinking,
                        target.App, Ui.T("Waiting " + delay + "ms", "等待 " + delay + "ms"), 0, true);
                    try {
                        Task.Delay(delay, opCts.Token).GetAwaiter().GetResult();
                    } catch (OperationCanceledException) {
                        if (IsStoppedByUser()) return StoppedByUserOutput();
                        return new McpToolOutput { Data = new { status = "cancelled", action = "wait" } };
                    } finally {
                        lock (sessionLock) { if (activeOpCts == opCts) activeOpCts = null; }
                        SetEscMonitor(false);
                        if (!IsStoppedByUser()) {
                            if (IsSessionActive()) ScheduleThinkingReturn(box, target.App, 0);
                            else hud.Hide();
                        }
                    }
                    return BuildActOutput(w, "wait", 500, 500, req, CancellationToken.None, waitMode, "wait", false, false);
                }
            }

            if (req.Action == "office_chart") {
                if (!ChartRequest.Supported(target)) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "unsupported_app", error = "office_chart requires an active desktop Excel or PowerPoint window.", app = target.App }
                    };
                }
                var edit = ChartRequest.Parse(req.Text);
                if (edit == null || (edit.Kind == 0 && edit.Legend == 0)) {
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "invalid_chart_command", error = "Unsupported or ambiguous chart command. Example: 'Make it a column chart and move the legend to the right'." }
                    };
                }
                Action guard = () => { target.CheckTitle(); if (!box.Equals(target.Bounds())) throw new OperationCanceledException(); };
                var info = OfficeChart.Inspect(target, guard).GetAwaiter().GetResult();
                string diff = info.Describe(edit);
                if (diff == null) {
                    return new McpToolOutput { Data = new { status = "no_change", window = WindowRecord(w), command = req.Text } };
                }
                if (req.DryRun) {
                    return new McpToolOutput {
                        Data = new { status = "dry_run", action = "office_chart", window = WindowRecord(w), proposal = diff, approval_required = approvalMode != "auto" }
                    };
                }
                if (promptApproval && approvalMode != "auto") {
                    bool ok = OnUi(() => PromptApprovalOnUi(target.App, McpActionLabel("office_chart"), diff, box, null));
                    if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "office_chart", proposal = diff } };
                }
                bool chartDone = false;
                string chartMode = EffectiveMode(req.Mode);
                try {
                    hud.Show(box, chartMode == "background" ? AgentHudMode.Background : AgentHudMode.Operating, target.App, McpActionLabel("office_chart"));
                    OfficeChart.Inspect(target, guard, info, edit).GetAwaiter().GetResult();
                    chartDone = true;
                } finally {
                    if (!IsStoppedByUser()) {
                        if (chartDone && IsSessionActive()) ScheduleThinkingReturn(box, target.App, 550);
                        else if (chartDone) hud.AutoHide(650);
                        else hud.Hide();
                    }
                }
                return new McpToolOutput {
                    Data = new {
                        status = "executed",
                        action = "office_chart",
                        mode = chartMode,
                        dispatch = "office_com",
                        stole_focus = false,
                        moved_mouse = false,
                        window = WindowRecord(w),
                        applied = diff
                    }
                };
            }

            string execMode = EffectiveMode(req.Mode);
            var step = new Step(req.Action, req.Text ?? "") { ScrollSteps = req.ScrollSteps };
            bool hasUiaLocator = !String.IsNullOrWhiteSpace(req.Control) || !String.IsNullOrWhiteSpace(req.AutomationId);
            bool hasOcrLocator = !String.IsNullOrWhiteSpace(req.OcrText);
            bool clickBeforeType = step.kind == "type" && (hasUiaLocator || hasOcrLocator || (req.X.HasValue && req.Y.HasValue));
            Step clickTarget = null;
            string ocrMatched = null;

            if (clickBeforeType) {
                clickTarget = new Step("click", req.Control ?? "");
                if (hasOcrLocator) {
                    var hit = ResolveOcrTarget(w, box, req.OcrText, req.MatchIndex, CancellationToken.None);
                    clickTarget.x = hit.X; clickTarget.y = hit.Y;
                    ocrMatched = hit.Text;
                } else if (hasUiaLocator) {
                    target.Locate(clickTarget, box, CancellationToken.None, "type", req.AutomationId, req.ControlType);
                } else {
                    clickTarget.x = req.X.Value;
                    clickTarget.y = req.Y.Value;
                }
                clickTarget.Validate(true);
                step.x = clickTarget.x;
                step.y = clickTarget.y;
            } else if (hasOcrLocator && (step.IsPointer || step.kind == "scroll")) {
                var hit = ResolveOcrTarget(w, box, req.OcrText, req.MatchIndex, CancellationToken.None);
                step.x = hit.X; step.y = hit.Y;
                ocrMatched = hit.Text;
            } else if (hasUiaLocator && (step.IsPointer || step.kind == "scroll")) {
                step.text = req.Control ?? "";
                target.Locate(step, box, CancellationToken.None, step.kind, req.AutomationId, req.ControlType);
                if (step.kind == "scroll") step.text = req.Text;
            } else {
                step.x = req.X ?? (step.kind == "scroll" ? 500 : 0);
                step.y = req.Y ?? (step.kind == "scroll" ? 500 : 0);
                step.x2 = req.X2 ?? 0;
                step.y2 = req.Y2 ?? 0;
            }
            if (step.kind == "type") Commands.ValidateMcpText(step.text);
            else step.Validate(true);

            if (req.DryRun) {
                return new McpToolOutput {
                    Data = new {
                        status = "dry_run",
                        action = step.kind,
                        mode = execMode,
                        window = WindowRecord(w),
                        control = req.Control,
                        automation_id = req.AutomationId,
                        ocr_matched = ocrMatched,
                        click_before_type = clickBeforeType,
                        clear_first = req.ClearFirst,
                        submit = req.Submit,
                        newline_mode = req.NewlineMode,
                        x = step.x,
                        y = step.y,
                        x2 = step.x2,
                        y2 = step.y2,
                        text = step.text,
                        verify_after = req.VerifyAfter,
                        scroll_steps = req.ScrollSteps,
                        approval_required = approvalMode != "auto"
                    }
                };
            }

            string actionLabel = McpActionLabel(step.kind);
            if (promptApproval && approvalMode != "auto") {
                string previewText = String.IsNullOrEmpty(step.text) ? "" : (step.text.Length > 120 ? step.text.Substring(0, 120) + "…" : step.text);
                string detail = target.App + "  ·  " + target.Title + "\nMode: " + execMode + "\nAction: " + step.kind +
                    (String.IsNullOrEmpty(previewText) ? "" : "  " + previewText) +
                    (step.IsPointer || step.kind == "scroll" || clickBeforeType ? "  (" + step.x + ", " + step.y + ")" : "");
                bool ok = OnUi(() => PromptApprovalOnUi(target.App, actionLabel, detail, box, clickTarget ?? step));
                if (!ok) {
                    return new McpToolOutput { Data = new { status = "declined", action = step.kind, mode = execMode, window = WindowRecord(w) } };
                }
            }

            // TRUE ZERO-MOUSE, ZERO-FOCUS-STEAL BACKGROUND PATH
            if (execMode == "background") {
                bool bgCompleted = false;
                BackgroundResult bgRes = null;
                string targetTag = !String.IsNullOrWhiteSpace(req.Control) ? req.Control : (ocrMatched ?? req.AutomationId);
                string bgStage = !String.IsNullOrWhiteSpace(req.Stage)
                    ? req.Stage
                    : (!String.IsNullOrWhiteSpace(targetTag) ? actionLabel + "「" + targetTag + "」" : actionLabel);
                UpdateSessionProgress(req.Step, req.TotalSteps, req.Progress, bgStage, false);
                using (var opCts = new CancellationTokenSource()) {
                    lock (sessionLock) { activeOpCts = opCts; }
                    SetEscMonitor(true);
                    try {
                        if (IsStoppedByUser()) return StoppedByUserOutput();
                        if (!w.OnScreen || !w.Same(false) || !box.Equals(target.Bounds()))
                            throw new InvalidOperationException("Target window moved, resized, or is no longer visible.");
                        hud.Show(box, AgentHudMode.Background, target.App, bgStage, 0, false, BuildSessionProgress(bgStage));
                        bgRes = BackgroundInput.Execute(target, box, step, req.Control, opCts.Token,
                            (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash),
                            req.AutomationId, req.ControlType, req.ClearFirst, req.Submit, req.NewlineMode, req.Fast);
                        bgCompleted = bgRes != null && bgRes.Handled;
                        if (bgCompleted) {
                            UpdateSessionProgress(req.Step, req.TotalSteps, req.Progress, bgStage, true);
                        }
                    } catch (OperationCanceledException) {
                        if (IsStoppedByUser()) return StoppedByUserOutput();
                        return new McpToolOutput { Data = new { status = "cancelled", action = step.kind, mode = "background" } };
                    } finally {
                        lock (sessionLock) { if (activeOpCts == opCts) activeOpCts = null; }
                        SetEscMonitor(false);
                        if (!IsStoppedByUser()) {
                            if (bgCompleted && IsSessionActive()) ScheduleThinkingReturn(box, target.App, req.Fast ? 220 : 480);
                            else if (bgCompleted) hud.AutoHide(650);
                            else hud.Hide();
                        }
                    }
                    if (bgCompleted) {
                        int rx = box.RelX(bgRes.TargetPoint.X);
                        int ry = box.RelY(bgRes.TargetPoint.Y);
                        bool stoleFocus = bgRes.AppSelfActivated && !bgRes.FocusRestored;
                        return BuildActOutput(w, step.kind, rx, ry, req, CancellationToken.None,
                            "background", bgRes.Dispatch, stoleFocus, false, ocrMatched);
                    }
                    if (!req.AllowForegroundFallback) {
                        return new McpToolOutput {
                            IsError = true,
                            Data = new {
                                status = "background_unsupported",
                                action = step.kind,
                                mode = "background",
                                stole_focus = false,
                                moved_mouse = false,
                                error = bgRes != null ? bgRes.Error : "Action could not be dispatched in zero-mouse background mode.",
                                hint = "Pass mode='foreground' or allow_foreground_fallback=true if foreground takeover is acceptable."
                            }
                        };
                    }
                }
            }

            uint curIdle = Native.IdleMs;
            if (Native.Held || (req.MinIdleMs > 0 && curIdle < (uint)req.MinIdleMs)) {
                return new McpToolOutput {
                    Data = new {
                        status = "user_active",
                        user_idle_ms = curIdle,
                        min_idle_ms = req.MinIdleMs,
                        error = Native.Held
                            ? "Physical mouse or keyboard input is active. Yielded to user."
                            : "User input was active " + curIdle + "ms ago (below min_idle_ms=" + req.MinIdleMs + "). Yielded cleanly."
                    }
                };
            }

            bool completed = false;
            string fgStage = !String.IsNullOrWhiteSpace(req.Stage) ? req.Stage : actionLabel;
            UpdateSessionProgress(req.Step, req.TotalSteps, req.Progress, fgStage, false);
            int glideMs = req.Fast ? 160 : 320;
            using (var opCts = new CancellationTokenSource()) {
                lock (sessionLock) { activeOpCts = opCts; }
                SetEscMonitor(true);
                try {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                    hud.Show(box, AgentHudMode.Operating, target.App, fgStage, 0, false, BuildSessionProgress(fgStage));
                    target.CheckTitle();
                    if (!box.Equals(target.Bounds())) throw new InvalidOperationException("Target window moved or resized.");
                    uint inputBefore = Native.Last;
                    if (Native.GetForegroundWindow() != target.Handle) {
                        Native.FocusWindow(target.Handle);
                        Task.Delay(req.Fast ? 90 : 130, opCts.Token).GetAwaiter().GetResult();
                    }
                    target.EnsureActive(box);
                    if (Native.Last != inputBefore || Native.Held) {
                        return new McpToolOutput {
                            Data = new { status = "user_active", user_idle_ms = Native.IdleMs, error = "User input detected before action dispatch. Yielded cleanly." }
                        };
                    }

                    if (step.IsPointer || step.kind == "scroll") {
                        Native.Pointer(target, box, step, glideMs, opCts.Token, null,
                            (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash)).GetAwaiter().GetResult();
                    } else if (step.kind == "key" || step.kind == "type") {
                        if (clickBeforeType && clickTarget != null) {
                            Native.Pointer(target, box, clickTarget, req.Fast ? 140 : 260, opCts.Token, null,
                                (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash)).GetAwaiter().GetResult();
                            Task.Delay(req.Fast ? 70 : 100, opCts.Token).GetAwaiter().GetResult();
                            inputBefore = Native.Last;
                        }
                        target.CheckFocus(step.kind == "type", false, true);
                        target.EnsureActive(box);
                        target.CheckTitle();
                        if (Native.Last != inputBefore || Native.Held) {
                            return new McpToolOutput { Data = new { status = "user_active", user_idle_ms = Native.IdleMs, error = "User input detected before typing. Yielded cleanly." } };
                        }
                        if (step.kind == "key") {
                            Native.Press(step.text);
                        } else {
                            if (req.ClearFirst) {
                                Native.Press("ctrl+a");
                                Thread.Sleep(15);
                                Native.Press("backspace");
                                Thread.Sleep(15);
                                inputBefore = Native.Last;
                            }
                            Native.TypeTextChunked(step.text, req.NewlineMode, opCts.Token, () => {
                                if (Native.Held || Native.GetForegroundWindow() != target.Handle) return true;
                                return false;
                            });
                            if (req.Submit) {
                                Thread.Sleep(15);
                                Native.Press("enter");
                            }
                        }
                    }
                    completed = true;
                    UpdateSessionProgress(req.Step, req.TotalSteps, req.Progress, fgStage, true);
                } catch (OperationCanceledException) {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                    return new McpToolOutput {
                        Data = new { status = "user_active", user_idle_ms = Native.IdleMs, error = "Physical user input or focus change detected during action. Yielded cleanly." }
                    };
                } finally {
                    lock (sessionLock) { if (activeOpCts == opCts) activeOpCts = null; }
                    SetEscMonitor(false);
                    if (!IsStoppedByUser()) {
                        if (completed && IsSessionActive()) ScheduleThinkingReturn(box, target.App, req.Fast ? 220 : 480);
                        else if (completed) hud.AutoHide(650);
                        else hud.Hide();
                    }
                }

                return BuildActOutput(w, step.kind, step.x, step.y, req, CancellationToken.None,
                    "foreground", step.IsPointer || step.kind == "scroll" ? "sendinput_pointer" : "sendinput_keyboard",
                    true, step.IsPointer || step.kind == "scroll" || clickBeforeType, ocrMatched);
            }
        }
    }
}
