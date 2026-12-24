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
        readonly Thread uiThread;
        readonly ManualResetEventSlim uiReady = new ManualResetEventSlim(false);
        Dispatcher uiDispatcher;
        AgentOverlay hud;
        Window activeOverlay;
        DispatcherTimer overlayTimer;

        public string ApprovalMode { get { return approvalMode; } }

        internal WindowsMcpBackend(string mode, bool showVisualHud = true)
        {
            approvalMode = mode == "auto" ? "auto" : "ask";
            visualHud = showVisualHud;
            uiThread = new Thread(RunUiLoop);
            uiThread.IsBackground = true;
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.Start();
            uiReady.Wait(5000);
            hud = new AgentOverlay(uiDispatcher, visualHud);
        }

        void RunUiLoop()
        {
            uiDispatcher = Dispatcher.CurrentDispatcher;
            uiReady.Set();
            Dispatcher.Run();
        }

        public void Dispose()
        {
            if (hud != null) {
                try { hud.Dispose(); } catch (Exception) { }
            }
            var d = uiDispatcher;
            if (d != null && !d.HasShutdownStarted) {
                try {
                    d.Invoke(new Action(CloseOverlayOnUi));
                    d.InvokeShutdown();
                } catch (Exception) { }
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
            var workArea = SystemParameters.WorkArea;
            return new McpToolOutput {
                Data = new {
                    status = "ready",
                    server = McpProtocol.ServerName,
                    version = McpProtocol.ServerVersion,
                    os = Environment.OSVersion.VersionString,
                    is_64bit = Environment.Is64BitOperatingSystem,
                    approval_mode = approvalMode,
                    language = Ui.Zh ? "zh" : "en",
                    work_area = new { left = (int)workArea.Left, top = (int)workArea.Top, width = (int)workArea.Width, height = (int)workArea.Height },
                    ocr_languages = AvailableOcrLanguages(),
                    speech_recognizers = SpeechStatus(),
                    catalog_apps = AppCatalog.Names,
                    visual_hud = new {
                        enabled = visualHud,
                        black_ai_cursor = true,
                        window_status_frame = true,
                        click_through = true,
                        modes = new[] { "observing", "pending", "operating" }
                    },
                    safety = new {
                        excludes_terminals_and_password_managers = true,
                        blocks_password_fields = true,
                        yields_on_user_input = true
                    }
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
            hud.Show(box, AgentHudMode.Observing, w.App, Ui.T("Inspecting UIA", "UIA 控件读取"), 1800, true);
            try {
                controls = CollectUiaControls(w.Handle, box, maxControls, CancellationToken.None);
            } catch {
                hud.Hide();
                throw;
            }
            sw.Stop();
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
            hud.Show(box, AgentHudMode.Observing, w.App,
                groupsOnly ? Ui.T("Local OCR (groups)", "本机 OCR 群名") : Ui.T("Local OCR", "本机 OCR 读字"), 1800, true);
            try {
                png = CapturePassive(w, box, true);
                var lines = LocalText.Lines(png, CancellationToken.None).GetAwaiter().GetResult();
                sw.Stop();
                if (lines == null) {
                    hud.Hide();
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
                hud.Hide();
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
            hud.Show(box, AgentHudMode.Observing, w.App, Ui.T("Observing window", "正在查看窗口"), 2000, true);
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
                hud.Hide();
                throw;
            }
            sw.Stop();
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

        public McpToolOutput Act(McpActRequest req)
        {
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
                    return new McpToolOutput { Data = new { status = "already_visible", window = WindowRecord(w) } };
                }
                if (approvalMode != "auto") {
                    bool ok = OnUi(() => PromptApprovalOnUi(w.App, McpActionLabel("restore"), w.App + " · " + w.Title + "\nAction: restore window", null, null));
                    if (!ok) return new McpToolOutput { Data = new { status = "declined", action = "restore", window = WindowRecord(w) } };
                }
                w.Wake(CancellationToken.None).GetAwaiter().GetResult();
                Native.Box wokenBox;
                if (Native.GetWindowRect(w.Handle, out wokenBox) && wokenBox.Width >= 32 && wokenBox.Height >= 32) {
                    hud.Show(wokenBox, AgentHudMode.Operating, w.App, McpActionLabel("restore"), 900, false);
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
                try {
                    hud.Show(box, AgentHudMode.Operating, target.App, McpActionLabel("office_chart"));
                    OfficeChart.Inspect(target, guard, info, edit).GetAwaiter().GetResult();
                    chartDone = true;
                } finally {
                    if (chartDone) hud.AutoHide(650);
                    else hud.Hide();
                }
                return new McpToolOutput { Data = new { status = "executed", action = "office_chart", window = WindowRecord(w), applied = diff } };
            }

            var step = new Step(req.Action, req.Text ?? "");
            if (!String.IsNullOrWhiteSpace(req.Control) && (step.IsPointer || step.kind == "scroll")) {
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
                        window = WindowRecord(w),
                        control = req.Control,
                        x = step.x,
                        y = step.y,
                        x2 = step.x2,
                        y2 = step.y2,
                        text = step.text,
                        approval_required = approvalMode != "auto"
                    }
                };
            }

            if (Native.Held) {
                return new McpToolOutput {
                    Data = new { status = "user_active", error = "Physical mouse or keyboard input is active. Yielded to user." }
                };
            }

            string actionLabel = McpActionLabel(step.kind);
            if (approvalMode != "auto") {
                string detail = target.App + "  ·  " + target.Title + "\nAction: " + step.kind +
                    (String.IsNullOrEmpty(step.text) ? "" : "  " + step.text) +
                    (step.IsPointer || step.kind == "scroll" ? "  (" + step.x + ", " + step.y + ")" : "");
                bool ok = OnUi(() => PromptApprovalOnUi(target.App, actionLabel, detail, box, step));
                if (!ok) {
                    return new McpToolOutput { Data = new { status = "declined", action = step.kind, window = WindowRecord(w) } };
                }
            }

            bool completed = false;
            try {
                hud.Show(box, AgentHudMode.Operating, target.App, actionLabel);
                target.CheckTitle();
                if (!box.Equals(target.Bounds())) throw new InvalidOperationException("Target window moved or resized.");
                uint inputBefore = Native.Last;
                if (Native.GetForegroundWindow() != target.Handle) {
                    Native.SetForegroundWindow(target.Handle);
                    Thread.Sleep(140);
                }
                target.EnsureActive(box);
                if (Native.Last != inputBefore || Native.Held) {
                    return new McpToolOutput {
                        Data = new { status = "user_active", error = "User input detected before action dispatch. Yielded cleanly." }
                    };
                }

                if (step.IsPointer || step.kind == "scroll") {
                    Native.Pointer(target, box, step, 360, CancellationToken.None, null,
                        (pt, flash) => hud.MoveCursor(box, pt, actionLabel, flash)).GetAwaiter().GetResult();
                } else if (step.kind == "key" || step.kind == "type") {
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
            } finally {
                if (completed) hud.AutoHide(650);
                else hud.Hide();
            }

            return new McpToolOutput {
                Data = new {
                    status = "executed",
                    action = step.kind,
                    window = WindowRecord(w),
                    x = step.x,
                    y = step.y
                }
            };
        }
    }
}
