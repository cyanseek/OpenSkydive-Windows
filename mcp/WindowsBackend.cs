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
    internal sealed class WindowsMcpBackend : IMcpBackend, IDisposable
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
                        zero_mouse_background_supported = true
                    }
                }
            };
        }

        public McpToolOutput DockWindow(McpDockRequest req)
        {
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
            return new {
                hwnd = w.Handle.ToInt64().ToString(CultureInfo.InvariantCulture),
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

        public McpToolOutput ListWindows(string app, int pid, string query, bool includeMinimized)
        {
            var all = AppCatalog.Windows();
            var filtered = all.Where(w =>
                !WindowIdentity.Excluded(w.App) &&
                (pid <= 0 || w.Pid == pid) &&
                MatchesAppFilter(w, app) &&
                (includeMinimized || w.OnScreen) &&
                (String.IsNullOrWhiteSpace(query) ||
                    w.App.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    w.Title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            ).Select(WindowRecord).ToArray();
            return new McpToolOutput {
                Data = new {
                    status = "ok",
                    count = filtered.Length,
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

        static object[] CollectUiaControls(IntPtr handle, Native.Box box, int maxControls, CancellationToken token)
        {
            var results = new List<object>();
            var interesting = new HashSet<ControlType>(new[] {
                ControlType.Button, ControlType.Edit, ControlType.Document, ControlType.ComboBox,
                ControlType.CheckBox, ControlType.RadioButton, ControlType.MenuItem, ControlType.TabItem,
                ControlType.ListItem, ControlType.Hyperlink, ControlType.TreeItem, ControlType.Slider,
                ControlType.SplitButton, ControlType.ToolBar, ControlType.Text
            });
            var queue = new Queue<AutomationElement>();
            var walker = TreeWalker.ControlViewWalker;
            queue.Enqueue(AutomationElement.FromHandle(handle));
            int visited = 0;
            var sw = Stopwatch.StartNew();
            while (queue.Count > 0 && visited++ < 700 && results.Count < maxControls && sw.ElapsedMilliseconds < 2500) {
                token.ThrowIfCancellationRequested();
                var el = queue.Dequeue();
                try {
                    var cur = el.Current;
                    if (!cur.IsOffscreen && !cur.IsPassword && cur.IsEnabled) {
                        string name = (cur.Name ?? "").Trim();
                        var ct = cur.ControlType;
                        var r = cur.BoundingRectangle;
                        if (!r.IsEmpty && r.Width > 1 && r.Height > 1 && interesting.Contains(ct)) {
                            int cx = (int)(r.X + r.Width / 2);
                            int cy = (int)(r.Y + r.Height / 2);
                            if (box.Contains(new System.Drawing.Point(cx, cy)) &&
                                (name.Length > 0 || ct == ControlType.Edit || ct == ControlType.Document || ct == ControlType.ComboBox)) {
                                string typeName = ct.ProgrammaticName ?? "";
                                if (typeName.StartsWith("ControlType.", StringComparison.Ordinal))
                                    typeName = typeName.Substring(12);
                                results.Add(new {
                                    name = name.Length > 140 ? name.Substring(0, 140) : name,
                                    control_type = typeName,
                                    automation_id = cur.AutomationId ?? "",
                                    x = Math.Max(0, Math.Min(1000, box.RelX(r.X + r.Width / 2))),
                                    y = Math.Max(0, Math.Min(1000, box.RelY(r.Y + r.Height / 2))),
                                    left = Math.Max(0, Math.Min(1000, box.RelX(r.Left))),
                                    top = Math.Max(0, Math.Min(1000, box.RelY(r.Top))),
                                    right = Math.Max(0, Math.Min(1000, box.RelX(r.Right))),
                                    bottom = Math.Max(0, Math.Min(1000, box.RelY(r.Bottom)))
                                });
                            }
                        }
                    }
                    for (var child = walker.GetFirstChild(el); child != null && queue.Count < 700 && sw.ElapsedMilliseconds < 2500; child = walker.GetNextSibling(child)) {
                        token.ThrowIfCancellationRequested();
                        queue.Enqueue(child);
                    }
                } catch (ElementNotAvailableException) { }
                catch (InvalidOperationException) { }
            }
            return results.ToArray();
        }

        // Capture a visible non-excluded window passively via PrintWindow without stealing foreground.
        static byte[] CapturePassive(WindowIdentity identity, Native.Box box, bool originalSize)
        {
            if ((long)box.Width * box.Height > 24000000)
                throw new InvalidOperationException("Window is too large to capture. Resize it first.");
            if (!identity.OnScreen || !identity.Same(false))
                throw new InvalidOperationException("Window is not visible on screen.");
            using (var image = new Bitmap(box.Width, box.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb)) {
                using (var g = Graphics.FromImage(image)) {
                    var dc = g.GetHdc();
                    try {
                        if (!Native.PrintWindow(identity.Handle, dc, 2))
                            throw new InvalidOperationException("Windows could not capture this window.");
                    } finally { g.ReleaseHdc(dc); }
                }
                bool varied = false;
                var sample = image.GetPixel(0, 0);
                for (int y = 1; y < box.Height && !varied; y += 19)
                    for (int x = 1; x < box.Width && !varied; x += 19)
                        varied = image.GetPixel(x, y) != sample;
                if (!varied)
                    throw new InvalidOperationException("Window produced a blank image (protected or hardware-only surface).");
                if (originalSize) {
                    using (var ms = new MemoryStream()) {
                        image.Save(ms, ImageFormat.Png);
                        return ms.ToArray();
                    }
                }
                double scale = Math.Min(1.0, 1440.0 / Math.Max(box.Width, box.Height));
                using (var small = new Bitmap(image, Math.Max(1, (int)(box.Width * scale)), Math.Max(1, (int)(box.Height * scale))))
                using (var ms = new MemoryStream()) {
                    small.Save(ms, ImageFormat.Png);
                    return ms.ToArray();
                }
            }
        }

        public McpToolOutput InspectWindow(long hwnd, string app, int pid, int maxControls)
        {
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
            TouchSession(w.Handle, box, w.App);
            ShowPassiveHud(box, w.App, Ui.T("Inspecting UIA", "UIA 控件读取"));
            try {
                controls = CollectUiaControls(w.Handle, box, maxControls, CancellationToken.None);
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
                    control_count = controls.Length,
                    controls = controls
                }
            };
        }

        public McpToolOutput ReadText(long hwnd, string app, int pid, bool groupsOnly, string query)
        {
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
                var lines = LocalText.Lines(png, CancellationToken.None).GetAwaiter().GetResult();
                sw.Stop();
                if (lines == null) {
                    if (!IsStoppedByUser()) hud.Hide();
                    return new McpToolOutput {
                        IsError = true,
                        Data = new { status = "ocr_unavailable", error = "No Windows OCR language pack is installed." }
                    };
                }
                IEnumerable<string> seq = lines;
                if (groupsOnly) seq = seq.Where(LocalText.Candidate);
                if (!String.IsNullOrWhiteSpace(query))
                    seq = seq.Where(l => l.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                var filtered = seq.ToArray();
                if (IsSessionActive()) ScheduleThinkingReturn(box, w.App, 450);
                return new McpToolOutput {
                    Data = new {
                        status = "ok",
                        on_device = true,
                        window = WindowRecord(w),
                        elapsed_ms = sw.ElapsedMilliseconds,
                        total_lines = lines.Length,
                        matched_lines = filtered.Length,
                        groups_only = groupsOnly,
                        lines = filtered
                    }
                };
            } catch {
                if (!IsStoppedByUser()) hud.Hide();
                throw;
            } finally {
                if (png != null) Array.Clear(png, 0, png.Length);
            }
        }

        public McpToolOutput ObserveWindow(long hwnd, string app, int pid, bool includeControls, bool includeOcr)
        {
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
            byte[] scaledPng;
            object[] controls;
            string[] ocrLines = null;
            TouchSession(w.Handle, box, w.App);
            ShowPassiveHud(box, w.App, Ui.T("Observing window", "正在查看窗口"));
            try {
                scaledPng = CapturePassive(w, box, false);
                controls = includeControls ? CollectUiaControls(w.Handle, box, 80, CancellationToken.None) : null;
                if (includeOcr) {
                    byte[] orig = null;
                    try {
                        orig = CapturePassive(w, box, true);
                        ocrLines = LocalText.Lines(orig, CancellationToken.None).GetAwaiter().GetResult();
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
                Image = new McpImagePayload { Png = scaledPng, MimeType = "image/png" },
                Data = new {
                    status = "ok",
                    window = WindowRecord(w),
                    coordinate_space = "norm1000",
                    image_bytes = scaledPng.Length,
                    elapsed_ms = sw.ElapsedMilliseconds,
                    controls = controls,
                    ocr_lines = ocrLines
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
            var step = new Step(req.Kind, String.IsNullOrWhiteSpace(req.Text) ? (req.Control ?? "") : req.Text);
            if (!String.IsNullOrWhiteSpace(req.Control) && req.Kind != "note") {
                step.text = req.Control;
                target.Locate(step, box, CancellationToken.None);
            } else {
                step.x = req.X ?? 500;
                step.y = req.Y ?? (req.Kind == "note" ? 320 : 500);
            }
            step.Validate(true);
            string label = String.IsNullOrWhiteSpace(req.Text) ? (req.Control ?? req.Kind) : req.Text;
            OnUi<bool>(() => { ShowOverlayOnUi(box, step, label, req.DurationMs); return true; });
            return new McpToolOutput {
                Data = new {
                    status = "shown",
                    window = WindowRecord(w),
                    kind = step.kind,
                    x = step.x,
                    y = step.y,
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
                case "drag": return Ui.T("Drag", "拖动");
                case "scroll": return Ui.T("Scroll", "滚动");
                case "type": return Ui.T("Type", "输入文字");
                case "key": return Ui.T("Press", "按键");
                case "office_chart": return Ui.T("Office chart", "修改图表");
                case "restore": return Ui.T("Restore", "恢复窗口");
                case "wait": return Ui.T("Wait", "等待");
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

        McpToolOutput BuildActOutput(WindowIdentity w, string action, int x, int y, bool verifyAfter, CancellationToken token, string mode = "foreground", string dispatch = "foreground_input", bool stoleFocus = true, bool movedMouse = true)
        {
            McpImagePayload postImage = null;
            object[] postControls = null;
            object postWindow = WindowRecord(w);

            if (verifyAfter) {
                try {
                    Task.Delay(220, token).GetAwaiter().GetResult();
                    var fresh = new WindowIdentity(w.Handle);
                    postWindow = WindowRecord(fresh);
                    Native.Box freshBox;
                    if (fresh.OnScreen && Native.GetWindowRect(fresh.Handle, out freshBox) && freshBox.Width >= 32 && freshBox.Height >= 32) {
                        byte[] png = CapturePassive(fresh, freshBox, false);
                        postImage = new McpImagePayload { Png = png, MimeType = "image/png" };
                        postControls = CollectUiaControls(fresh.Handle, freshBox, 60, token);
                    }
                } catch (OperationCanceledException) {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                } catch (Exception) { }
            }

            return new McpToolOutput {
                Image = postImage,
                Data = new {
                    status = "executed",
                    action = action,
                    mode = mode,
                    dispatch = dispatch,
                    stole_focus = stoleFocus,
                    moved_mouse = movedMouse,
                    window = postWindow,
                    x = x,
                    y = y,
                    verified = verifyAfter && postImage != null,
                    post_controls = postControls
                }
            };
        }

        public McpToolOutput Act(McpActRequest req)
        {
            if (!req.DryRun && IsStoppedByUser()) return StoppedByUserOutput();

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
                    return BuildActOutput(w, "wait", 500, 500, req.VerifyAfter, CancellationToken.None, waitMode, "wait", false, false);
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
                if (approvalMode != "auto") {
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
            var step = new Step(req.Action, req.Text ?? "");
            bool clickBeforeType = step.kind == "type" && (!String.IsNullOrWhiteSpace(req.Control) || (req.X.HasValue && req.Y.HasValue));
            Step clickTarget = null;
            if (clickBeforeType) {
                clickTarget = new Step("click", req.Control ?? "");
                if (!String.IsNullOrWhiteSpace(req.Control)) {
                    target.Locate(clickTarget, box, CancellationToken.None);
                } else {
                    clickTarget.x = req.X.Value;
                    clickTarget.y = req.Y.Value;
                }
                clickTarget.Validate(true);
                step.x = clickTarget.x;
                step.y = clickTarget.y;
            } else if (!String.IsNullOrWhiteSpace(req.Control) && (step.IsPointer || step.kind == "scroll")) {
                step.text = req.Control;
                target.Locate(step, box, CancellationToken.None);
            } else {
                step.x = req.X ?? (step.kind == "scroll" ? 500 : 0);
                step.y = req.Y ?? (step.kind == "scroll" ? 500 : 0);
                step.x2 = req.X2 ?? 0;
                step.y2 = req.Y2 ?? 0;
            }
            step.Validate(true);

            if (req.DryRun) {
                return new McpToolOutput {
                    Data = new {
                        status = "dry_run",
                        action = step.kind,
                        mode = execMode,
                        window = WindowRecord(w),
                        control = req.Control,
                        click_before_type = clickBeforeType,
                        x = step.x,
                        y = step.y,
                        x2 = step.x2,
                        y2 = step.y2,
                        text = step.text,
                        verify_after = req.VerifyAfter,
                        approval_required = approvalMode != "auto"
                    }
                };
            }

            string actionLabel = McpActionLabel(step.kind);
            if (approvalMode != "auto") {
                string detail = target.App + "  ·  " + target.Title + "\nMode: " + execMode + "\nAction: " + step.kind +
                    (String.IsNullOrEmpty(step.text) ? "" : "  " + step.text) +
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
                string bgStage = !String.IsNullOrWhiteSpace(req.Stage)
                    ? req.Stage
                    : (!String.IsNullOrWhiteSpace(req.Control) ? actionLabel + "「" + req.Control + "」" : actionLabel);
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
                            (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash));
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
                            if (bgCompleted && IsSessionActive()) ScheduleThinkingReturn(box, target.App, 480);
                            else if (bgCompleted) hud.AutoHide(650);
                            else hud.Hide();
                        }
                    }
                    if (bgCompleted) {
                        int rx = box.RelX(bgRes.TargetPoint.X);
                        int ry = box.RelY(bgRes.TargetPoint.Y);
                        bool stoleFocus = bgRes.AppSelfActivated && !bgRes.FocusRestored;
                        return BuildActOutput(w, step.kind, rx, ry, req.VerifyAfter, CancellationToken.None,
                            "background", bgRes.Dispatch, stoleFocus, false);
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

            if (Native.Held) {
                return new McpToolOutput {
                    Data = new { status = "user_active", error = "Physical mouse or keyboard input is active. Yielded to user." }
                };
            }

            bool completed = false;
            using (var opCts = new CancellationTokenSource()) {
                lock (sessionLock) { activeOpCts = opCts; }
                SetEscMonitor(true);
                try {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                    hud.Show(box, AgentHudMode.Operating, target.App, actionLabel);
                    target.CheckTitle();
                    if (!box.Equals(target.Bounds())) throw new InvalidOperationException("Target window moved or resized.");
                    uint inputBefore = Native.Last;
                    if (Native.GetForegroundWindow() != target.Handle) {
                        Native.FocusWindow(target.Handle);
                        Task.Delay(140, opCts.Token).GetAwaiter().GetResult();
                    }
                    target.EnsureActive(box);
                    if (Native.Last != inputBefore || Native.Held) {
                        return new McpToolOutput {
                            Data = new { status = "user_active", error = "User input detected before action dispatch. Yielded cleanly." }
                        };
                    }

                    if (step.IsPointer || step.kind == "scroll") {
                        Native.Pointer(target, box, step, 360, opCts.Token, null,
                            (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash)).GetAwaiter().GetResult();
                    } else if (step.kind == "key" || step.kind == "type") {
                        if (clickBeforeType && clickTarget != null) {
                            Native.Pointer(target, box, clickTarget, 300, opCts.Token, null,
                                (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash)).GetAwaiter().GetResult();
                            Task.Delay(110, opCts.Token).GetAwaiter().GetResult();
                            inputBefore = Native.Last;
                        }
                        target.CheckFocus(step.kind == "type", false);
                        target.EnsureActive(box);
                        target.CheckTitle();
                        if (Native.Last != inputBefore || Native.Held) {
                            return new McpToolOutput { Data = new { status = "user_active", error = "User input detected before typing. Yielded cleanly." } };
                        }
                        if (step.kind == "key") Native.Press(step.text);
                        else Native.TypeText(step.text);
                    }
                    completed = true;
                } catch (OperationCanceledException) {
                    if (IsStoppedByUser()) return StoppedByUserOutput();
                    return new McpToolOutput {
                        Data = new { status = "user_active", error = "Physical user input or focus change detected during action. Yielded cleanly." }
                    };
                } finally {
                    lock (sessionLock) { if (activeOpCts == opCts) activeOpCts = null; }
                    SetEscMonitor(false);
                    if (!IsStoppedByUser()) {
                        if (completed && IsSessionActive()) ScheduleThinkingReturn(box, target.App, 550);
                        else if (completed) hud.AutoHide(650);
                        else hud.Hide();
                    }
                }

                return BuildActOutput(w, step.kind, step.x, step.y, req.VerifyAfter, CancellationToken.None,
                    "foreground", step.IsPointer || step.kind == "scroll" ? "sendinput_pointer" : "sendinput_keyboard",
                    true, step.IsPointer || step.kind == "scroll" || clickBeforeType);
            }
        }
    }
}
