using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskPilot
{
    internal enum AgentHudMode
    {
        Idle = 0,
        Observing = 1,
        Pending = 2,
        Operating = 3,
        Thinking = 4,
        Background = 5
    }

    internal struct DipRect
    {
        internal double Left, Top, Width, Height;
    }

    internal sealed class AgentProgressInfo
    {
        internal int Step;
        internal int TotalSteps;
        internal int Percent = -1;
        internal int ActionCount;
        internal int ElapsedSec;
        internal string Stage;
    }

    internal sealed class AgentHudSpec
    {
        internal AgentHudMode Mode;
        internal string AccentHex;
        internal string BadgeBackgroundHex;
        internal double BorderThickness;
        internal bool DashedBorder;
        internal string StatusText;
        internal string HintText;
        internal string DefaultCursorTag;
    }

    /// Pure styling, layout, progress formatting, opacity clamping, and coordinate helpers
    /// for the click-through AI cursor and status HUD.
    internal static class AgentHudStyle
    {
        internal const string FrameTitle = "OpenSkydive • Agent";
        internal const string CursorTitle = "OpenSkydive • Cursor";
        internal const string CursorFillHex = "#0B0F17";
        internal const string CursorStrokeHex = "#FFFFFF";
        internal const string CursorGeometry = "M 0,0 L 0,25 L 6.5,19.5 L 11,29 L 15,27.2 L 10.5,17.8 L 19,17.8 Z";
        internal const int ExStyleClickThrough = 0x20 | 0x08000000 | 0x80; // WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
        internal const double CursorHotspotX = 34.0;
        internal const double CursorHotspotY = 34.0;
        internal const double CursorWindowWidth = 210.0;
        internal const double CursorWindowHeight = 104.0;
        internal const double MinHudOpacity = 0.15;
        internal const double MaxHudOpacity = 1.0;
        internal const double DefaultBackgroundHudOpacity = 0.78;

        internal static double ClampHudOpacity(double value)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return MaxHudOpacity;
            return Math.Max(MinHudOpacity, Math.Min(MaxHudOpacity, value));
        }

        internal static double EffectiveWindowOpacity(double configuredOpacity, AgentHudMode mode, bool hasExplicitOpacity)
        {
            double baseOpacity = hasExplicitOpacity
                ? ClampHudOpacity(configuredOpacity)
                : (mode == AgentHudMode.Background ? DefaultBackgroundHudOpacity : MaxHudOpacity);
            return ClampHudOpacity(baseOpacity);
        }

        internal static int ResolvePercent(AgentProgressInfo p)
        {
            if (p == null) return -1;
            if (p.Percent >= 0) return Math.Max(0, Math.Min(100, p.Percent));
            if (p.TotalSteps > 0 && p.Step >= 0) {
                int clamped = Math.Max(0, Math.Min(p.Step, p.TotalSteps));
                return (int)Math.Round(100.0 * clamped / p.TotalSteps);
            }
            return -1;
        }

        internal static string FormatElapsed(int seconds)
        {
            if (seconds < 0) seconds = 0;
            int mins = seconds / 60;
            int secs = seconds % 60;
            return String.Format("{0:D2}:{1:D2}", mins, secs);
        }

        internal static string FormatProgressBadge(AgentProgressInfo p, bool zh)
        {
            if (p == null) return "";
            var parts = new List<string>();
            int pct = ResolvePercent(p);
            if (p.TotalSteps > 0 && p.Step > 0) {
                parts.Add(Math.Min(p.Step, p.TotalSteps) + "/" + p.TotalSteps);
            } else if (p.ActionCount > 0) {
                parts.Add(zh ? ("第 " + p.ActionCount + " 步") : ("Step " + p.ActionCount));
            }
            if (pct >= 0) {
                parts.Add(pct + "%");
            }
            if (p.ElapsedSec > 0 || parts.Count > 0) {
                parts.Add(FormatElapsed(p.ElapsedSec));
            }
            return String.Join(" · ", parts.ToArray());
        }

        internal static double SmoothWave(int tick)
        {
            // ~2.2s gentle sinusoidal breathing at 50ms/tick (avoids harsh strobe flicker).
            return 0.5 + 0.5 * Math.Sin(tick * 0.14);
        }

        internal static AgentHudSpec Describe(AgentHudMode mode, string app, string detail, bool zh)
        {
            string appLabel = String.IsNullOrWhiteSpace(app) ? (zh ? "目标窗口" : "window") : app.Trim();
            string cleanDetail = String.IsNullOrWhiteSpace(detail) ? "" : detail.Trim();
            if (cleanDetail.Length > 48) cleanDetail = cleanDetail.Substring(0, 47) + "…";
            string suffix = cleanDetail.Length > 0 ? " · " + cleanDetail : "";

            switch (mode) {
                case AgentHudMode.Observing:
                    return new AgentHudSpec {
                        Mode = mode,
                        AccentHex = "#1FD69B",
                        BadgeBackgroundHex = "#E60D151D",
                        BorderThickness = 2.8,
                        DashedBorder = false,
                        StatusText = zh
                            ? "OpenSkydive · 正在查看 " + appLabel + suffix
                            : "OpenSkydive · Observing " + appLabel + suffix,
                        HintText = zh ? "仅读取画面，未接管键鼠" : "Read-only · mouse & keyboard free",
                        DefaultCursorTag = zh ? "AI · 查看" : "AI · Look"
                    };
                case AgentHudMode.Pending:
                    return new AgentHudSpec {
                        Mode = mode,
                        AccentHex = "#FFB84D",
                        BadgeBackgroundHex = "#EB17130C",
                        BorderThickness = 3.5,
                        DashedBorder = true,
                        StatusText = zh
                            ? "等待确认 · " + appLabel + suffix
                            : "Review required · " + appLabel + suffix,
                        HintText = zh ? "确认后才会执行动作" : "Waiting for your approval",
                        DefaultCursorTag = zh ? "AI · 待确认" : "AI · Ready"
                    };
                case AgentHudMode.Operating:
                    return new AgentHudSpec {
                        Mode = mode,
                        AccentHex = "#FF7A3D",
                        BadgeBackgroundHex = "#F01A100C",
                        BorderThickness = 4.0,
                        DashedBorder = false,
                        StatusText = zh
                            ? "AI 接管中 · " + appLabel + suffix
                            : "AI Active · " + appLabel + suffix,
                        HintText = zh ? "动鼠标或双按 Esc 立即接管" : "Move mouse or Esc×2 to take over",
                        DefaultCursorTag = zh ? "AI · 接管" : "AI · Act"
                    };
                case AgentHudMode.Thinking:
                    return new AgentHudSpec {
                        Mode = mode,
                        AccentHex = "#6EA8FF",
                        BadgeBackgroundHex = "#E60D1322",
                        BorderThickness = 2.8,
                        DashedBorder = false,
                        StatusText = zh
                            ? "AI 自主推进中 · " + appLabel + (suffix.Length > 0 ? suffix : " · 思考下一步…")
                            : "AI Autonomous · " + appLabel + (suffix.Length > 0 ? suffix : " · Thinking…"),
                        HintText = zh ? "双按 Esc 立即停止接管" : "Press Esc twice to stop",
                        DefaultCursorTag = zh ? "AI · 思考" : "AI · Think"
                    };
                case AgentHudMode.Background:
                    return new AgentHudSpec {
                        Mode = mode,
                        AccentHex = "#18D4C4",
                        BadgeBackgroundHex = "#E60B1B1D",
                        BorderThickness = 2.6,
                        DashedBorder = false,
                        StatusText = zh
                            ? "AI 后台运行 · " + appLabel + suffix
                            : "AI Background · " + appLabel + suffix,
                        HintText = zh ? "不抢鼠标与焦点 · 双按 Esc 停止" : "Mouse & focus free · Esc×2 to stop",
                        DefaultCursorTag = zh ? "AI · 后台" : "AI · BG"
                    };
                default:
                    return new AgentHudSpec {
                        Mode = AgentHudMode.Idle,
                        AccentHex = "#1FD69B",
                        BadgeBackgroundHex = "#EB0D151D",
                        BorderThickness = 2.0,
                        DashedBorder = false,
                        StatusText = "",
                        HintText = "",
                        DefaultCursorTag = "AI"
                    };
            }
        }

        internal static DipRect ToDip(Native.Box box, double dpiX, double dpiY)
        {
            double sx = dpiX > 0.0 ? dpiX / 96.0 : 1.0;
            double sy = dpiY > 0.0 ? dpiY / 96.0 : 1.0;
            return new DipRect {
                Left = box.left / sx,
                Top = box.top / sy,
                Width = Math.Max(32.0, box.Width / sx),
                Height = Math.Max(32.0, box.Height / sy)
            };
        }

        internal static System.Windows.Point PointToDip(System.Drawing.Point point, double dpiX, double dpiY)
        {
            double sx = dpiX > 0.0 ? dpiX / 96.0 : 1.0;
            double sy = dpiY > 0.0 ? dpiY / 96.0 : 1.0;
            return new System.Windows.Point(point.X / sx, point.Y / sy);
        }

        internal static System.Drawing.Point ScanPoint(Native.Box box, int phaseStep)
        {
            // Gentle 4-waypoint patrol inside the upper-center of the target window while observing.
            int[,] anchors = new int[,] {
                { 280, 220 },
                { 700, 230 },
                { 640, 440 },
                { 330, 390 }
            };
            const int subSteps = 14;
            int total = 4 * subSteps;
            int step = ((phaseStep % total) + total) % total;
            int idx = step / subSteps;
            int next = (idx + 1) % 4;
            double t = (double)(step % subSteps) / subSteps;
            double smooth = t * t * (3.0 - 2.0 * t);
            int rx = (int)Math.Round(anchors[idx, 0] + (anchors[next, 0] - anchors[idx, 0]) * smooth);
            int ry = (int)Math.Round(anchors[idx, 1] + (anchors[next, 1] - anchors[idx, 1]) * smooth);
            return box.At(rx, ry);
        }

        internal static void SystemDpi(out double dpiX, out double dpiY)
        {
            dpiX = 96.0;
            dpiY = 96.0;
            try {
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero)) {
                    if (g.DpiX > 0) dpiX = g.DpiX;
                    if (g.DpiY > 0) dpiY = g.DpiY;
                }
            } catch (Exception) {
                dpiX = 96.0;
                dpiY = 96.0;
            }
        }

        internal static Path CreateBlackPointer(double scale)
        {
            var path = new Path {
                Data = Geometry.Parse(CursorGeometry),
                Fill = Ui.Color(CursorFillHex),
                Stroke = Ui.Color(CursorStrokeHex),
                StrokeThickness = 2.4,
                StrokeLineJoin = PenLineJoin.Round,
                SnapsToDevicePixels = false
            };
            if (Math.Abs(scale - 1.0) > 0.01) {
                path.RenderTransform = new ScaleTransform(scale, scale);
            }
            return path;
        }
    }

    /// Click-through WPF overlay that renders:
    /// 1) A flicker-free, adjustable-opacity target-window status frame + live progress bar pill
    ///    (auto-fades gently when the user's physical mouse hovers near the pill).
    /// 2) A distinct jet-black AI virtual cursor (#0B0F17 + white outline + smooth breathing halo + click ripple)
    ///    so the user can immediately distinguish AI activity from their white Windows cursor.
    internal sealed class AgentOverlay : IDisposable
    {
        [DllImport("user32.dll")]
        static extern bool GetCursorPos(out System.Drawing.Point pt);

        readonly Dispatcher dispatcher;
        readonly bool enabled;
        bool disposed;

        double configuredOpacity = AgentHudStyle.MaxHudOpacity;
        bool hasExplicitOpacity;

        // UI-thread-only state
        Window frameWindow;
        Canvas frameCanvas;
        Rectangle frameOuterBorder;
        Rectangle frameInnerBorder;
        Border statusPill;
        Ellipse statusDot;
        TextBlock statusLabel;
        Border progressBadge;
        TextBlock progressBadgeText;
        TextBlock hintLabel;
        Canvas progressTrackCanvas;
        Rectangle progressTrackBg;
        Rectangle progressFill;
        readonly List<Ellipse> trailDots = new List<Ellipse>();
        readonly List<System.Drawing.Point> trailPoints = new List<System.Drawing.Point>();
        Ellipse frameRipple;
        bool frameClickThroughApplied;

        Window cursorWindow;
        Canvas cursorCanvas;
        Ellipse cursorPulseOuter;
        Ellipse cursorPulseInner;
        Ellipse cursorClickRing;
        Border cursorChip;
        TextBlock cursorChipText;
        bool cursorClickThroughApplied;

        DispatcherTimer pulseTimer;
        DispatcherTimer autoHideTimer;

        AgentHudMode currentMode = AgentHudMode.Idle;
        Native.Box currentBox;
        AgentProgressInfo currentProgress;
        DateTime progressBaseUtc = DateTime.UtcNow;
        int progressBaseElapsedSec;
        bool scanMotion;
        int pulseTick;
        int rippleFrames;
        double currentDpiX = 96.0, currentDpiY = 96.0;
        double pillDipLeft, pillDipTop, pillDipWidth, pillDipHeight;
        double currentPillHoverScale = 1.0;

        internal bool Enabled { get { return enabled; } }

        internal double HudOpacity
        {
            get { return configuredOpacity; }
        }

        internal AgentOverlay(Dispatcher uiDispatcher, bool isEnabled = true, double initialOpacity = -1.0)
        {
            dispatcher = uiDispatcher;
            enabled = isEnabled;
            if (initialOpacity > 0.0) {
                configuredOpacity = AgentHudStyle.ClampHudOpacity(initialOpacity);
                hasExplicitOpacity = true;
            }
        }

        internal void SetOpacity(double opacity)
        {
            if (opacity <= 0.0) return;
            double clamped = AgentHudStyle.ClampHudOpacity(opacity);
            configuredOpacity = clamped;
            hasExplicitOpacity = true;
            DispatchAsync(() => ApplyWindowOpacityOnUi());
        }

        internal IntPtr FrameHandle
        {
            get {
                if (dispatcher == null || dispatcher.HasShutdownStarted) return IntPtr.Zero;
                return dispatcher.Invoke(new Func<IntPtr>(() => frameWindow == null ? IntPtr.Zero : Ui.Handle(frameWindow)));
            }
        }

        internal IntPtr CursorHandle
        {
            get {
                if (dispatcher == null || dispatcher.HasShutdownStarted) return IntPtr.Zero;
                return dispatcher.Invoke(new Func<IntPtr>(() => cursorWindow == null ? IntPtr.Zero : Ui.Handle(cursorWindow)));
            }
        }

        internal bool IsVisible
        {
            get {
                if (dispatcher == null || dispatcher.HasShutdownStarted) return false;
                return dispatcher.Invoke(new Func<bool>(() => frameWindow != null && frameWindow.IsVisible));
            }
        }

        void DispatchAsync(Action action)
        {
            if (!enabled || disposed || dispatcher == null || dispatcher.HasShutdownStarted) return;
            try {
                if (dispatcher.CheckAccess()) action();
                else dispatcher.BeginInvoke(action);
            } catch (Exception) { }
        }

        internal void Show(Native.Box box, AgentHudMode mode, string app, string detail, int autoHideMs = 0, bool animateScan = false, AgentProgressInfo progress = null)
        {
            if (!enabled || mode == AgentHudMode.Idle) return;
            DispatchAsync(() => ShowOnUi(box, mode, app, detail, autoHideMs, animateScan, progress));
        }

        internal void MoveCursor(Native.Box box, System.Drawing.Point screenPoint, string tag, bool flash)
        {
            if (!enabled) return;
            DispatchAsync(() => MoveCursorOnUi(box, screenPoint, tag, flash));
        }

        internal void AutoHide(int delayMs)
        {
            if (!enabled) return;
            DispatchAsync(() => ScheduleAutoHideOnUi(delayMs));
        }

        internal void ShowStoppedNotice(Native.Box box, string app)
        {
            if (!enabled) return;
            DispatchAsync(() => ShowNoticeOnUi(box, app, "#29D99B",
                Ui.Zh ? "■ 已停止 AI 接管" : "■ AI Control Stopped",
                Ui.Zh ? "你已恢复完全控制" : "You have full control",
                null, 1500));
        }

        internal void ShowCompletedNotice(Native.Box box, string app, string summary, int completedSteps)
        {
            if (!enabled) return;
            string detail = String.IsNullOrWhiteSpace(summary)
                ? (completedSteps > 0 ? (Ui.Zh ? ("共完成 " + completedSteps + " 步") : (completedSteps + " steps done")) : "")
                : summary.Trim();
            if (detail.Length > 42) detail = detail.Substring(0, 41) + "…";
            string title = Ui.Zh ? "✓ AI 后台任务已完成" : "✓ AI Task Completed";
            string hint = detail.Length > 0 ? detail : (Ui.Zh ? "窗口已交还" : "Done");
            DispatchAsync(() => ShowNoticeOnUi(box, app, "#29D99B", title, hint, "100%", 1700));
        }

        internal void Hide()
        {
            if (disposed || dispatcher == null || dispatcher.HasShutdownStarted) return;
            try {
                if (dispatcher.CheckAccess()) HideOnUi();
                else dispatcher.BeginInvoke(new Action(HideOnUi));
            } catch (Exception) { }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (dispatcher == null || dispatcher.HasShutdownStarted) return;
            try {
                if (dispatcher.CheckAccess()) CloseWindowsOnUi();
                else dispatcher.Invoke(new Action(CloseWindowsOnUi));
            } catch (Exception) { }
        }

        static bool ApplyClickThroughOnce(Window w, ref bool applied)
        {
            if (applied || w == null) return applied;
            IntPtr handle = Ui.Handle(w);
            if (handle == IntPtr.Zero) return false;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | AgentHudStyle.ExStyleClickThrough);
            applied = true;
            return true;
        }

        void ApplyWindowOpacityOnUi()
        {
            double op = AgentHudStyle.EffectiveWindowOpacity(configuredOpacity, currentMode, hasExplicitOpacity);
            if (frameWindow != null) frameWindow.Opacity = op;
            if (cursorWindow != null) cursorWindow.Opacity = Math.Min(1.0, op + 0.12);
        }

        void EnsureWindowsOnUi()
        {
            if (frameWindow == null) {
                frameCanvas = new Canvas { IsHitTestVisible = false };
                frameOuterBorder = new Rectangle {
                    Stroke = Ui.Color("#88080D14"),
                    StrokeThickness = 5.5,
                    RadiusX = 6,
                    RadiusY = 6,
                    IsHitTestVisible = false
                };
                frameInnerBorder = new Rectangle {
                    StrokeThickness = 3.0,
                    RadiusX = 6,
                    RadiusY = 6,
                    IsHitTestVisible = false
                };
                frameCanvas.Children.Add(frameOuterBorder);
                frameCanvas.Children.Add(frameInnerBorder);

                frameRipple = new Ellipse {
                    Width = 24,
                    Height = 24,
                    StrokeThickness = 3.0,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                frameCanvas.Children.Add(frameRipple);

                var pillStack = new StackPanel { Orientation = Orientation.Vertical };
                var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                statusDot = new Ellipse {
                    Width = 8.5,
                    Height = 8.5,
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                statusLabel = new TextBlock {
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 12.2,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                progressBadgeText = new TextBlock {
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 11.0,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                progressBadge = new Border {
                    Background = Ui.Color("#29FFFFFF"),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(6, 1, 6, 2),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = Visibility.Collapsed,
                    Child = progressBadgeText
                };
                hintLabel = new TextBlock {
                    Foreground = Ui.Color("#D2DFEA"),
                    FontSize = 11.2,
                    Margin = new Thickness(9, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                pillRow.Children.Add(statusDot);
                pillRow.Children.Add(statusLabel);
                pillRow.Children.Add(progressBadge);
                pillRow.Children.Add(hintLabel);

                progressTrackCanvas = new Canvas {
                    Height = 3.5,
                    Margin = new Thickness(0, 4, 0, 0),
                    Visibility = Visibility.Collapsed,
                    ClipToBounds = true,
                    IsHitTestVisible = false
                };
                progressTrackBg = new Rectangle {
                    Height = 3.5,
                    RadiusX = 1.75,
                    RadiusY = 1.75,
                    Fill = Ui.Color("#2EFFFFFF"),
                    IsHitTestVisible = false
                };
                progressFill = new Rectangle {
                    Height = 3.5,
                    RadiusX = 1.75,
                    RadiusY = 1.75,
                    IsHitTestVisible = false
                };
                progressTrackCanvas.Children.Add(progressTrackBg);
                progressTrackCanvas.Children.Add(progressFill);

                pillStack.Children.Add(pillRow);
                pillStack.Children.Add(progressTrackCanvas);

                statusPill = new Border {
                    CornerRadius = new CornerRadius(12),
                    BorderThickness = new Thickness(1.4),
                    Padding = new Thickness(11, 4, 12, 5),
                    Child = pillStack,
                    IsHitTestVisible = false
                };
                frameCanvas.Children.Add(statusPill);

                frameClickThroughApplied = false;
                frameWindow = new Window {
                    Title = AgentHudStyle.FrameTitle,
                    Topmost = true,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Focusable = false,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    IsHitTestVisible = false,
                    Content = frameCanvas
                };
                frameWindow.SourceInitialized += (s, e) => ApplyClickThroughOnce(frameWindow, ref frameClickThroughApplied);
            }

            if (cursorWindow == null) {
                cursorCanvas = new Canvas {
                    Width = AgentHudStyle.CursorWindowWidth,
                    Height = AgentHudStyle.CursorWindowHeight,
                    IsHitTestVisible = false
                };

                cursorClickRing = new Ellipse {
                    Width = 20,
                    Height = 20,
                    StrokeThickness = 3.0,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                cursorCanvas.Children.Add(cursorClickRing);

                cursorPulseOuter = new Ellipse {
                    Width = 30,
                    Height = 30,
                    Stroke = Ui.Color("#7C000000"),
                    StrokeThickness = 4.5,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorPulseOuter, AgentHudStyle.CursorHotspotX - 15);
                Canvas.SetTop(cursorPulseOuter, AgentHudStyle.CursorHotspotY - 15);
                cursorCanvas.Children.Add(cursorPulseOuter);

                cursorPulseInner = new Ellipse {
                    Width = 30,
                    Height = 30,
                    StrokeThickness = 2.4,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorPulseInner, AgentHudStyle.CursorHotspotX - 15);
                Canvas.SetTop(cursorPulseInner, AgentHudStyle.CursorHotspotY - 15);
                cursorCanvas.Children.Add(cursorPulseInner);

                var shadowArrow = new Path {
                    Data = Geometry.Parse(AgentHudStyle.CursorGeometry),
                    Fill = Ui.Color("#70000000"),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(shadowArrow, AgentHudStyle.CursorHotspotX + 2.0);
                Canvas.SetTop(shadowArrow, AgentHudStyle.CursorHotspotY + 2.5);
                cursorCanvas.Children.Add(shadowArrow);

                var blackArrow = AgentHudStyle.CreateBlackPointer(1.0);
                blackArrow.IsHitTestVisible = false;
                Canvas.SetLeft(blackArrow, AgentHudStyle.CursorHotspotX);
                Canvas.SetTop(blackArrow, AgentHudStyle.CursorHotspotY);
                cursorCanvas.Children.Add(blackArrow);

                cursorChipText = new TextBlock {
                    Text = "AI",
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 11.2,
                    FontWeight = FontWeights.Bold
                };
                cursorChip = new Border {
                    Background = Ui.Color(AgentHudStyle.CursorFillHex),
                    BorderBrush = System.Windows.Media.Brushes.White,
                    BorderThickness = new Thickness(1.4),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 2, 7, 3),
                    Child = cursorChipText,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorChip, AgentHudStyle.CursorHotspotX + 18);
                Canvas.SetTop(cursorChip, AgentHudStyle.CursorHotspotY + 18);
                cursorCanvas.Children.Add(cursorChip);

                cursorClickThroughApplied = false;
                cursorWindow = new Window {
                    Title = AgentHudStyle.CursorTitle,
                    Topmost = true,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                    Focusable = false,
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    IsHitTestVisible = false,
                    Width = AgentHudStyle.CursorWindowWidth,
                    Height = AgentHudStyle.CursorWindowHeight,
                    Content = cursorCanvas
                };
                cursorWindow.SourceInitialized += (s, e) => ApplyClickThroughOnce(cursorWindow, ref cursorClickThroughApplied);
            }

            if (pulseTimer == null) {
                pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                pulseTimer.Tick += OnPulseTick;
            }
        }

        void ClearTrailOnUi()
        {
            foreach (var dot in trailDots) frameCanvas.Children.Remove(dot);
            trailDots.Clear();
            trailPoints.Clear();
            if (frameRipple != null) frameRipple.Visibility = Visibility.Collapsed;
            if (cursorClickRing != null) cursorClickRing.Visibility = Visibility.Collapsed;
            rippleFrames = 0;
        }

        void LayoutPillOnUi(DipRect dip, Brush accent, bool showProgressBar, int fixedPercent)
        {
            statusPill.Measure(new System.Windows.Size(Math.Max(120.0, dip.Width - 20.0), 64.0));
            double contentW = Math.Max(160.0, Math.Min(dip.Width - 24.0, statusPill.DesiredSize.Width - 24.0));
            if (showProgressBar) {
                progressTrackCanvas.Visibility = Visibility.Visible;
                progressTrackCanvas.Width = contentW;
                progressTrackBg.Width = contentW;
                progressFill.Fill = accent;
                UpdateProgressFillOnUi(contentW, fixedPercent);
            } else {
                progressTrackCanvas.Visibility = Visibility.Collapsed;
            }
            statusPill.Measure(new System.Windows.Size(Math.Max(120.0, dip.Width - 20.0), 64.0));
            pillDipWidth = statusPill.DesiredSize.Width;
            pillDipHeight = statusPill.DesiredSize.Height;
            pillDipLeft = Math.Max(8.0, (dip.Width - pillDipWidth) / 2.0);
            pillDipTop = 8.0;
            Canvas.SetLeft(statusPill, pillDipLeft);
            Canvas.SetTop(statusPill, pillDipTop);
        }

        void UpdateProgressFillOnUi(double trackW, int percent)
        {
            if (progressTrackCanvas == null || progressTrackCanvas.Visibility != Visibility.Visible || trackW <= 8.0) return;
            if (percent >= 0) {
                double fillW = Math.Max(percent > 0 ? 8.0 : 0.0, trackW * Math.Min(100, percent) / 100.0);
                Canvas.SetLeft(progressFill, 0.0);
                progressFill.Width = fillW;
            } else {
                // Smooth calm indeterminate glide across the track
                double segW = Math.Max(28.0, trackW * 0.28);
                double phase = (pulseTick % 44) / 44.0;
                double ease = 0.5 - 0.5 * Math.Cos(phase * Math.PI * 2.0);
                Canvas.SetLeft(progressFill, (trackW - segW) * ease);
                progressFill.Width = segW;
            }
        }

        void ShowOnUi(Native.Box box, AgentHudMode mode, string app, string detail, int autoHideMs, bool animateScan, AgentProgressInfo progress)
        {
            if (disposed) return;
            EnsureWindowsOnUi();
            StopAutoHideOnUi();

            bool sameFrame = frameWindow.IsVisible && currentMode == mode && currentBox.Equals(box);
            AgentHudStyle.SystemDpi(out currentDpiX, out currentDpiY);
            currentMode = mode;
            currentBox = box;
            currentProgress = progress;
            progressBaseUtc = DateTime.UtcNow;
            progressBaseElapsedSec = progress != null ? progress.ElapsedSec : 0;
            scanMotion = animateScan;
            if (!sameFrame) pulseTick = 0;

            string effectiveDetail = (progress != null && !String.IsNullOrWhiteSpace(progress.Stage))
                ? progress.Stage
                : detail;
            var spec = AgentHudStyle.Describe(mode, app, effectiveDetail, Ui.Zh);
            var accent = Ui.Color(spec.AccentHex);
            var dip = AgentHudStyle.ToDip(box, currentDpiX, currentDpiY);

            if (!sameFrame) {
                frameWindow.Left = dip.Left;
                frameWindow.Top = dip.Top;
                frameWindow.Width = dip.Width;
                frameWindow.Height = dip.Height;
                frameCanvas.Width = dip.Width;
                frameCanvas.Height = dip.Height;

                double inset = 2.0;
                double bw = Math.Max(8.0, dip.Width - inset * 2);
                double bh = Math.Max(8.0, dip.Height - inset * 2);
                frameOuterBorder.Width = bw;
                frameOuterBorder.Height = bh;
                Canvas.SetLeft(frameOuterBorder, inset);
                Canvas.SetTop(frameOuterBorder, inset);

                frameInnerBorder.Width = bw;
                frameInnerBorder.Height = bh;
                frameInnerBorder.Stroke = accent;
                frameInnerBorder.StrokeThickness = spec.BorderThickness;
                frameInnerBorder.StrokeDashArray = spec.DashedBorder ? new DoubleCollection { 4.5, 2.8 } : null;
                Canvas.SetLeft(frameInnerBorder, inset);
                Canvas.SetTop(frameInnerBorder, inset);

                statusPill.Background = Ui.Color(spec.BadgeBackgroundHex);
                statusPill.BorderBrush = accent;
                statusDot.Fill = accent;
                cursorPulseInner.Stroke = accent;
                cursorClickRing.Stroke = accent;
                frameRipple.Stroke = accent;
                cursorChip.BorderBrush = accent;
                ClearTrailOnUi();
            }

            statusLabel.Text = spec.StatusText;
            string badgeTxt = AgentHudStyle.FormatProgressBadge(progress, Ui.Zh);
            if (!String.IsNullOrEmpty(badgeTxt)) {
                progressBadgeText.Text = badgeTxt;
                progressBadge.Visibility = Visibility.Visible;
            } else {
                progressBadge.Visibility = Visibility.Collapsed;
            }

            bool showHint = dip.Width >= (String.IsNullOrEmpty(badgeTxt) ? 420 : 520);
            hintLabel.Text = showHint ? spec.HintText : "";
            hintLabel.Visibility = showHint ? Visibility.Visible : Visibility.Collapsed;

            bool showBar = progress != null || mode == AgentHudMode.Background || mode == AgentHudMode.Thinking;
            LayoutPillOnUi(dip, accent, showBar, AgentHudStyle.ResolvePercent(progress));

            if (!sameFrame || !cursorWindow.IsVisible) {
                cursorChipText.Text = spec.DefaultCursorTag;
            }

            ApplyWindowOpacityOnUi();
            if (!frameWindow.IsVisible) frameWindow.Show();
            ApplyClickThroughOnce(frameWindow, ref frameClickThroughApplied);

            if (!sameFrame) {
                if (animateScan) {
                    var p = AgentHudStyle.ScanPoint(box, 0);
                    PositionCursorWindowOnUi(p, spec.DefaultCursorTag, false);
                } else if (mode == AgentHudMode.Operating) {
                    var anchor = box.At(780, 120);
                    PositionCursorWindowOnUi(anchor, spec.DefaultCursorTag, false);
                }
            }

            if (!pulseTimer.IsEnabled) pulseTimer.Start();
            if (autoHideMs > 0) ScheduleAutoHideOnUi(autoHideMs);
        }

        void MoveCursorOnUi(Native.Box box, System.Drawing.Point screenPoint, string tag, bool flash)
        {
            if (disposed) return;
            EnsureWindowsOnUi();
            AgentHudStyle.SystemDpi(out currentDpiX, out currentDpiY);
            currentBox = box;
            scanMotion = false;

            string chip = String.IsNullOrWhiteSpace(tag)
                ? (currentMode == AgentHudMode.Pending ? Ui.T("AI · Ready", "AI · 待确认") : Ui.T("AI · Act", "AI · 接管"))
                : "AI · " + tag.Trim();

            PositionCursorWindowOnUi(screenPoint, chip, flash);
            AddTrailPointOnUi(box, screenPoint);

            if (!pulseTimer.IsEnabled) pulseTimer.Start();
        }

        void PositionCursorWindowOnUi(System.Drawing.Point screenPoint, string chipLabel, bool flash)
        {
            var dipPt = AgentHudStyle.PointToDip(screenPoint, currentDpiX, currentDpiY);
            cursorWindow.Left = dipPt.X - AgentHudStyle.CursorHotspotX;
            cursorWindow.Top = dipPt.Y - AgentHudStyle.CursorHotspotY;
            if (!String.IsNullOrWhiteSpace(chipLabel)) cursorChipText.Text = chipLabel;

            if (!cursorWindow.IsVisible) {
                ApplyWindowOpacityOnUi();
                cursorWindow.Show();
            }
            ApplyClickThroughOnce(cursorWindow, ref cursorClickThroughApplied);

            if (flash) {
                rippleFrames = 8;
                UpdateRippleOnUi();
                if (frameWindow != null && frameWindow.IsVisible && currentBox.Contains(screenPoint)) {
                    var winDip = AgentHudStyle.ToDip(currentBox, currentDpiX, currentDpiY);
                    double lx = dipPt.X - winDip.Left;
                    double ly = dipPt.Y - winDip.Top;
                    frameRipple.Width = 26;
                    frameRipple.Height = 26;
                    frameRipple.Opacity = 0.9;
                    Canvas.SetLeft(frameRipple, lx - 13);
                    Canvas.SetTop(frameRipple, ly - 13);
                    frameRipple.Visibility = Visibility.Visible;
                }
            }
        }

        void AddTrailPointOnUi(Native.Box box, System.Drawing.Point screenPoint)
        {
            if (frameWindow == null || !frameWindow.IsVisible || !box.Contains(screenPoint)) return;
            trailPoints.Add(screenPoint);
            while (trailPoints.Count > 5) trailPoints.RemoveAt(0);
            foreach (var old in trailDots) frameCanvas.Children.Remove(old);
            trailDots.Clear();

            var winDip = AgentHudStyle.ToDip(box, currentDpiX, currentDpiY);
            var accent = frameInnerBorder.Stroke ?? Ui.Color("#FF7A3D");
            for (int i = 0; i < trailPoints.Count; i++) {
                var p = AgentHudStyle.PointToDip(trailPoints[i], currentDpiX, currentDpiY);
                double frac = (double)(i + 1) / trailPoints.Count;
                double size = 4.5 + frac * 4.5;
                var dot = new Ellipse {
                    Width = size,
                    Height = size,
                    Fill = Ui.Color(AgentHudStyle.CursorFillHex),
                    Stroke = accent,
                    StrokeThickness = 1.3,
                    Opacity = 0.18 + frac * 0.52,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(dot, (p.X - winDip.Left) - size / 2.0);
                Canvas.SetTop(dot, (p.Y - winDip.Top) - size / 2.0);
                frameCanvas.Children.Insert(2, dot);
                trailDots.Add(dot);
            }
        }

        void UpdateRippleOnUi()
        {
            if (rippleFrames <= 0) {
                cursorClickRing.Visibility = Visibility.Collapsed;
                if (frameRipple != null) frameRipple.Visibility = Visibility.Collapsed;
                return;
            }
            double progress = (8.0 - rippleFrames) / 7.0;
            double d = 20.0 + progress * 32.0;
            double alpha = Math.Max(0.10, 0.90 - progress * 0.78);
            cursorClickRing.Width = d;
            cursorClickRing.Height = d;
            cursorClickRing.Opacity = alpha;
            Canvas.SetLeft(cursorClickRing, AgentHudStyle.CursorHotspotX - d / 2.0);
            Canvas.SetTop(cursorClickRing, AgentHudStyle.CursorHotspotY - d / 2.0);
            cursorClickRing.Visibility = Visibility.Visible;

            if (frameRipple != null && frameRipple.Visibility == Visibility.Visible) {
                double cx = Canvas.GetLeft(frameRipple) + frameRipple.Width / 2.0;
                double cy = Canvas.GetTop(frameRipple) + frameRipple.Height / 2.0;
                frameRipple.Width = d;
                frameRipple.Height = d;
                frameRipple.Opacity = alpha;
                Canvas.SetLeft(frameRipple, cx - d / 2.0);
                Canvas.SetTop(frameRipple, cy - d / 2.0);
            }
            rippleFrames--;
        }

        void ShowNoticeOnUi(Native.Box box, string app, string accentHex, string title, string hint, string badgeText, int durationMs)
        {
            if (disposed) return;
            EnsureWindowsOnUi();
            StopAutoHideOnUi();
            if (pulseTimer != null) pulseTimer.Stop();
            currentMode = AgentHudMode.Idle;
            currentProgress = null;
            scanMotion = false;
            ClearTrailOnUi();
            if (cursorWindow != null && cursorWindow.IsVisible) cursorWindow.Hide();

            if (box.Width < 32 || box.Height < 32) {
                if (frameWindow != null && frameWindow.IsVisible) frameWindow.Hide();
                return;
            }
            AgentHudStyle.SystemDpi(out currentDpiX, out currentDpiY);
            var dip = AgentHudStyle.ToDip(box, currentDpiX, currentDpiY);
            var okAccent = Ui.Color(accentHex);

            frameWindow.Left = dip.Left;
            frameWindow.Top = dip.Top;
            frameWindow.Width = dip.Width;
            frameWindow.Height = dip.Height;
            frameCanvas.Width = dip.Width;
            frameCanvas.Height = dip.Height;

            double inset = 2.0;
            double bw = Math.Max(8.0, dip.Width - inset * 2);
            double bh = Math.Max(8.0, dip.Height - inset * 2);
            frameOuterBorder.Width = bw;
            frameOuterBorder.Height = bh;
            Canvas.SetLeft(frameOuterBorder, inset);
            Canvas.SetTop(frameOuterBorder, inset);

            frameInnerBorder.Width = bw;
            frameInnerBorder.Height = bh;
            frameInnerBorder.Stroke = okAccent;
            frameInnerBorder.StrokeThickness = 2.4;
            frameInnerBorder.StrokeDashArray = null;
            frameInnerBorder.Opacity = 0.80;
            Canvas.SetLeft(frameInnerBorder, inset);
            Canvas.SetTop(frameInnerBorder, inset);

            string appLabel = String.IsNullOrWhiteSpace(app) ? "" : " · " + app.Trim();
            statusPill.Background = Ui.Color("#EB0E1B17");
            statusPill.BorderBrush = okAccent;
            statusPill.Opacity = 1.0;
            statusDot.Fill = okAccent;
            statusDot.Opacity = 1.0;
            statusLabel.Text = title + appLabel;
            if (!String.IsNullOrEmpty(badgeText)) {
                progressBadgeText.Text = badgeText;
                progressBadge.Visibility = Visibility.Visible;
            } else {
                progressBadge.Visibility = Visibility.Collapsed;
            }
            hintLabel.Text = dip.Width >= 380 ? hint : "";
            hintLabel.Visibility = dip.Width >= 380 ? Visibility.Visible : Visibility.Collapsed;
            LayoutPillOnUi(dip, okAccent, badgeText == "100%", 100);

            frameWindow.Opacity = AgentHudStyle.ClampHudOpacity(hasExplicitOpacity ? configuredOpacity : 0.88);
            if (!frameWindow.IsVisible) frameWindow.Show();
            ApplyClickThroughOnce(frameWindow, ref frameClickThroughApplied);
            ScheduleAutoHideOnUi(durationMs);
        }

        void UpdateHoverFadeOnUi()
        {
            if (statusPill == null || frameWindow == null || !frameWindow.IsVisible) return;
            double target = 1.0;
            System.Drawing.Point rawPt;
            if (GetCursorPos(out rawPt)) {
                var dipPt = AgentHudStyle.PointToDip(rawPt, currentDpiX, currentDpiY);
                double px = frameWindow.Left + pillDipLeft;
                double py = frameWindow.Top + pillDipTop;
                const double margin = 18.0;
                if (dipPt.X >= px - margin && dipPt.X <= px + pillDipWidth + margin &&
                    dipPt.Y >= py - margin && dipPt.Y <= py + pillDipHeight + margin) {
                    target = 0.26;
                }
            }
            // Smooth easing so there is zero abrupt pop when mouse passes over the pill.
            currentPillHoverScale += (target - currentPillHoverScale) * 0.28;
            if (Math.Abs(currentPillHoverScale - target) < 0.015) currentPillHoverScale = target;
            statusPill.Opacity = currentPillHoverScale;
        }

        void OnPulseTick(object sender, EventArgs e)
        {
            pulseTick++;
            double wave = AgentHudStyle.SmoothWave(pulseTick);
            double pulseSize = 25.0 + 11.0 * wave;
            double pulseAlpha = 0.36 + 0.48 * wave;

            if (statusDot != null) statusDot.Opacity = 0.45 + 0.55 * wave;
            if (frameInnerBorder != null) {
                if (currentMode == AgentHudMode.Operating)
                    frameInnerBorder.Opacity = 0.78 + 0.18 * wave;
                else if (currentMode == AgentHudMode.Background)
                    frameInnerBorder.Opacity = 0.72 + 0.10 * wave;
                else
                    frameInnerBorder.Opacity = 0.74 + 0.14 * wave;
            }
            if (cursorPulseOuter != null && cursorPulseInner != null) {
                cursorPulseOuter.Width = pulseSize;
                cursorPulseOuter.Height = pulseSize;
                cursorPulseOuter.Opacity = pulseAlpha * 0.65;
                Canvas.SetLeft(cursorPulseOuter, AgentHudStyle.CursorHotspotX - pulseSize / 2.0);
                Canvas.SetTop(cursorPulseOuter, AgentHudStyle.CursorHotspotY - pulseSize / 2.0);

                cursorPulseInner.Width = pulseSize;
                cursorPulseInner.Height = pulseSize;
                cursorPulseInner.Opacity = pulseAlpha;
                Canvas.SetLeft(cursorPulseInner, AgentHudStyle.CursorHotspotX - pulseSize / 2.0);
                Canvas.SetTop(cursorPulseInner, AgentHudStyle.CursorHotspotY - pulseSize / 2.0);
            }

            if (rippleFrames > 0) UpdateRippleOnUi();

            // Live elapsed clock + smooth indeterminate progress shimmer
            if (progressTrackCanvas != null && progressTrackCanvas.Visibility == Visibility.Visible) {
                int pct = AgentHudStyle.ResolvePercent(currentProgress);
                if (pct < 0) UpdateProgressFillOnUi(progressTrackCanvas.Width, -1);
                if (currentProgress != null && (pulseTick % 20) == 0) {
                    int liveElapsed = progressBaseElapsedSec + Math.Max(0, (int)(DateTime.UtcNow - progressBaseUtc).TotalSeconds);
                    var copy = new AgentProgressInfo {
                        Step = currentProgress.Step,
                        TotalSteps = currentProgress.TotalSteps,
                        Percent = currentProgress.Percent,
                        ActionCount = currentProgress.ActionCount,
                        ElapsedSec = liveElapsed,
                        Stage = currentProgress.Stage
                    };
                    string badgeTxt = AgentHudStyle.FormatProgressBadge(copy, Ui.Zh);
                    if (!String.IsNullOrEmpty(badgeTxt)) {
                        progressBadgeText.Text = badgeTxt;
                        progressBadge.Visibility = Visibility.Visible;
                    }
                }
            }

            UpdateHoverFadeOnUi();

            if (scanMotion && (currentMode == AgentHudMode.Observing || currentMode == AgentHudMode.Thinking || currentMode == AgentHudMode.Background) &&
                currentBox.Width >= 32 && currentBox.Height >= 32) {
                int speedDiv = currentMode == AgentHudMode.Background ? 2 : (currentMode == AgentHudMode.Thinking ? 2 : 1);
                var nextPt = AgentHudStyle.ScanPoint(currentBox, pulseTick / speedDiv);
                PositionCursorWindowOnUi(nextPt, null, false);
            }
        }

        void ScheduleAutoHideOnUi(int delayMs)
        {
            StopAutoHideOnUi();
            if (delayMs <= 0) {
                HideOnUi();
                return;
            }
            autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(delayMs) };
            autoHideTimer.Tick += (s, e) => HideOnUi();
            autoHideTimer.Start();
        }

        void StopAutoHideOnUi()
        {
            if (autoHideTimer != null) {
                autoHideTimer.Stop();
                autoHideTimer = null;
            }
        }

        void HideOnUi()
        {
            StopAutoHideOnUi();
            if (pulseTimer != null) pulseTimer.Stop();
            currentMode = AgentHudMode.Idle;
            currentProgress = null;
            scanMotion = false;
            ClearTrailOnUi();
            if (cursorWindow != null && cursorWindow.IsVisible) cursorWindow.Hide();
            if (frameWindow != null && frameWindow.IsVisible) frameWindow.Hide();
        }

        void CloseWindowsOnUi()
        {
            StopAutoHideOnUi();
            if (pulseTimer != null) { pulseTimer.Stop(); pulseTimer = null; }
            if (cursorWindow != null) {
                try { cursorWindow.Close(); } catch (Exception) { }
                cursorWindow = null;
                cursorClickThroughApplied = false;
            }
            if (frameWindow != null) {
                try { frameWindow.Close(); } catch (Exception) { }
                frameWindow = null;
                frameClickThroughApplied = false;
            }
        }
    }
}
