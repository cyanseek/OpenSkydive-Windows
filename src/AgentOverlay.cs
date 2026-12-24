using System;
using System.Collections.Generic;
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

    /// Pure styling, layout, and coordinate helpers for the click-through AI cursor and status HUD.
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
                        BadgeBackgroundHex = "#EB0D151D",
                        BorderThickness = 3.0,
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
                        BadgeBackgroundHex = "#EB0D1322",
                        BorderThickness = 3.0,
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
                        BadgeBackgroundHex = "#EB0B1B1D",
                        BorderThickness = 3.2,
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
            const int subSteps = 8;
            int total = 4 * subSteps;
            int step = ((phaseStep % total) + total) % total;
            int idx = step / subSteps;
            int next = (idx + 1) % 4;
            double t = (double)(step % subSteps) / subSteps;
            // Smoothstep easing for natural scanning motion.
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
    /// 1) A target-window status border + top status pill (Observing / Review / AI Active).
    /// 2) A distinct, flashing jet-black AI virtual cursor (#0B0F17 + crisp white outline + pulsing halo + click ripple)
    ///    so the user can immediately tell AI observation/takeover apart from their own white Windows cursor.
    internal sealed class AgentOverlay : IDisposable
    {
        readonly Dispatcher dispatcher;
        readonly bool enabled;
        bool disposed;

        // UI-thread-only state
        Window frameWindow;
        Canvas frameCanvas;
        Rectangle frameOuterBorder;
        Rectangle frameInnerBorder;
        Border statusPill;
        Ellipse statusDot;
        TextBlock statusLabel;
        TextBlock hintLabel;
        readonly List<Ellipse> trailDots = new List<Ellipse>();
        readonly List<System.Drawing.Point> trailPoints = new List<System.Drawing.Point>();
        Ellipse frameRipple;

        Window cursorWindow;
        Canvas cursorCanvas;
        Ellipse cursorPulseOuter;
        Ellipse cursorPulseInner;
        Ellipse cursorClickRing;
        Border cursorChip;
        TextBlock cursorChipText;

        DispatcherTimer pulseTimer;
        DispatcherTimer autoHideTimer;

        AgentHudMode currentMode = AgentHudMode.Idle;
        Native.Box currentBox;
        bool scanMotion;
        int pulseTick;
        int rippleFrames;
        double currentDpiX = 96.0, currentDpiY = 96.0;

        internal bool Enabled { get { return enabled; } }

        internal AgentOverlay(Dispatcher uiDispatcher, bool isEnabled = true)
        {
            dispatcher = uiDispatcher;
            enabled = isEnabled;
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

        internal void Show(Native.Box box, AgentHudMode mode, string app, string detail, int autoHideMs = 0, bool animateScan = false)
        {
            if (!enabled || mode == AgentHudMode.Idle) return;
            DispatchAsync(() => ShowOnUi(box, mode, app, detail, autoHideMs, animateScan));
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
            DispatchAsync(() => ShowStoppedNoticeOnUi(box, app));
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

        static void ApplyClickThrough(Window w)
        {
            IntPtr handle = Ui.Handle(w);
            if (handle == IntPtr.Zero) return;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | AgentHudStyle.ExStyleClickThrough);
        }

        void EnsureWindowsOnUi()
        {
            if (frameWindow == null) {
                frameCanvas = new Canvas { IsHitTestVisible = false };
                frameOuterBorder = new Rectangle {
                    Stroke = Ui.Color("#96080D14"),
                    StrokeThickness = 6.5,
                    RadiusX = 6,
                    RadiusY = 6,
                    IsHitTestVisible = false
                };
                frameInnerBorder = new Rectangle {
                    StrokeThickness = 3.5,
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

                var pillRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                statusDot = new Ellipse {
                    Width = 9,
                    Height = 9,
                    Margin = new Thickness(0, 0, 7, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                statusLabel = new TextBlock {
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center
                };
                hintLabel = new TextBlock {
                    Foreground = Ui.Color("#D2DFEA"),
                    FontSize = 11.5,
                    Margin = new Thickness(10, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                pillRow.Children.Add(statusDot);
                pillRow.Children.Add(statusLabel);
                pillRow.Children.Add(hintLabel);

                statusPill = new Border {
                    CornerRadius = new CornerRadius(13),
                    BorderThickness = new Thickness(1.5),
                    Padding = new Thickness(11, 4, 12, 5),
                    Child = pillRow,
                    IsHitTestVisible = false
                };
                frameCanvas.Children.Add(statusPill);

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
                frameWindow.SourceInitialized += (s, e) => ApplyClickThrough(frameWindow);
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
                    StrokeThickness = 3.2,
                    Visibility = Visibility.Collapsed,
                    IsHitTestVisible = false
                };
                cursorCanvas.Children.Add(cursorClickRing);

                cursorPulseOuter = new Ellipse {
                    Width = 34,
                    Height = 34,
                    Stroke = Ui.Color("#8C000000"),
                    StrokeThickness = 5.0,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorPulseOuter, AgentHudStyle.CursorHotspotX - 17);
                Canvas.SetTop(cursorPulseOuter, AgentHudStyle.CursorHotspotY - 17);
                cursorCanvas.Children.Add(cursorPulseOuter);

                cursorPulseInner = new Ellipse {
                    Width = 34,
                    Height = 34,
                    StrokeThickness = 2.6,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorPulseInner, AgentHudStyle.CursorHotspotX - 17);
                Canvas.SetTop(cursorPulseInner, AgentHudStyle.CursorHotspotY - 17);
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
                    FontSize = 11.5,
                    FontWeight = FontWeights.Bold
                };
                cursorChip = new Border {
                    Background = Ui.Color(AgentHudStyle.CursorFillHex),
                    BorderBrush = System.Windows.Media.Brushes.White,
                    BorderThickness = new Thickness(1.5),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 2, 7, 3),
                    Child = cursorChipText,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(cursorChip, AgentHudStyle.CursorHotspotX + 18);
                Canvas.SetTop(cursorChip, AgentHudStyle.CursorHotspotY + 18);
                cursorCanvas.Children.Add(cursorChip);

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
                cursorWindow.SourceInitialized += (s, e) => ApplyClickThrough(cursorWindow);
            }

            if (pulseTimer == null) {
                pulseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(95) };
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

        void ShowOnUi(Native.Box box, AgentHudMode mode, string app, string detail, int autoHideMs, bool animateScan)
        {
            if (disposed) return;
            EnsureWindowsOnUi();
            StopAutoHideOnUi();

            AgentHudStyle.SystemDpi(out currentDpiX, out currentDpiY);
            currentMode = mode;
            currentBox = box;
            scanMotion = animateScan;
            pulseTick = 0;

            var spec = AgentHudStyle.Describe(mode, app, detail, Ui.Zh);
            var accent = Ui.Color(spec.AccentHex);
            var dip = AgentHudStyle.ToDip(box, currentDpiX, currentDpiY);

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
            statusLabel.Text = spec.StatusText;
            hintLabel.Text = dip.Width >= 420 ? spec.HintText : "";
            hintLabel.Visibility = dip.Width >= 420 ? Visibility.Visible : Visibility.Collapsed;
            statusPill.Measure(new System.Windows.Size(Math.Max(80.0, dip.Width - 20.0), 48.0));
            double pillLeft = Math.Max(8.0, (dip.Width - statusPill.DesiredSize.Width) / 2.0);
            Canvas.SetLeft(statusPill, pillLeft);
            Canvas.SetTop(statusPill, 8.0);

            cursorPulseInner.Stroke = accent;
            cursorClickRing.Stroke = accent;
            frameRipple.Stroke = accent;
            cursorChip.BorderBrush = accent;
            cursorChipText.Text = spec.DefaultCursorTag;

            ClearTrailOnUi();

            if (!frameWindow.IsVisible) frameWindow.Show();
            ApplyClickThrough(frameWindow);

            if (animateScan) {
                var p = AgentHudStyle.ScanPoint(box, 0);
                PositionCursorWindowOnUi(p, spec.DefaultCursorTag, false);
            } else if (mode == AgentHudMode.Operating) {
                var anchor = box.At(780, 120);
                PositionCursorWindowOnUi(anchor, spec.DefaultCursorTag, false);
            }

            pulseTimer.Start();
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

            if (!cursorWindow.IsVisible) cursorWindow.Show();
            ApplyClickThrough(cursorWindow);

            if (flash) {
                rippleFrames = 6;
                UpdateRippleOnUi();
                if (frameWindow != null && frameWindow.IsVisible && currentBox.Contains(screenPoint)) {
                    var winDip = AgentHudStyle.ToDip(currentBox, currentDpiX, currentDpiY);
                    double lx = dipPt.X - winDip.Left;
                    double ly = dipPt.Y - winDip.Top;
                    frameRipple.Width = 28;
                    frameRipple.Height = 28;
                    frameRipple.Opacity = 0.95;
                    Canvas.SetLeft(frameRipple, lx - 14);
                    Canvas.SetTop(frameRipple, ly - 14);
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
                double size = 5.0 + frac * 5.0;
                var dot = new Ellipse {
                    Width = size,
                    Height = size,
                    Fill = Ui.Color(AgentHudStyle.CursorFillHex),
                    Stroke = accent,
                    StrokeThickness = 1.4,
                    Opacity = 0.22 + frac * 0.58,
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
            double progress = (6.0 - rippleFrames) / 5.0;
            double d = 22.0 + progress * 34.0;
            double alpha = Math.Max(0.15, 0.95 - progress * 0.78);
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

        void ShowStoppedNoticeOnUi(Native.Box box, string app)
        {
            if (disposed) return;
            EnsureWindowsOnUi();
            StopAutoHideOnUi();
            if (pulseTimer != null) pulseTimer.Stop();
            currentMode = AgentHudMode.Idle;
            scanMotion = false;
            ClearTrailOnUi();
            if (cursorWindow != null && cursorWindow.IsVisible) cursorWindow.Hide();

            if (box.Width < 32 || box.Height < 32) {
                if (frameWindow != null && frameWindow.IsVisible) frameWindow.Hide();
                return;
            }
            AgentHudStyle.SystemDpi(out currentDpiX, out currentDpiY);
            var dip = AgentHudStyle.ToDip(box, currentDpiX, currentDpiY);
            var okAccent = Ui.Color("#29D99B");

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
            frameInnerBorder.StrokeThickness = 2.5;
            frameInnerBorder.StrokeDashArray = null;
            frameInnerBorder.Opacity = 0.85;
            Canvas.SetLeft(frameInnerBorder, inset);
            Canvas.SetTop(frameInnerBorder, inset);

            string appLabel = String.IsNullOrWhiteSpace(app) ? "" : " · " + app.Trim();
            statusPill.Background = Ui.Color("#F00E1B17");
            statusPill.BorderBrush = okAccent;
            statusDot.Fill = okAccent;
            statusDot.Opacity = 1.0;
            statusLabel.Text = Ui.Zh ? "■ 已停止 AI 接管" + appLabel : "■ AI Control Stopped" + appLabel;
            hintLabel.Text = dip.Width >= 380 ? (Ui.Zh ? "你已恢复完全控制" : "You have full control") : "";
            hintLabel.Visibility = dip.Width >= 380 ? Visibility.Visible : Visibility.Collapsed;
            statusPill.Measure(new System.Windows.Size(Math.Max(80.0, dip.Width - 20.0), 48.0));
            Canvas.SetLeft(statusPill, Math.Max(8.0, (dip.Width - statusPill.DesiredSize.Width) / 2.0));
            Canvas.SetTop(statusPill, 8.0);

            if (!frameWindow.IsVisible) frameWindow.Show();
            ApplyClickThrough(frameWindow);
            ScheduleAutoHideOnUi(1400);
        }

        void OnPulseTick(object sender, EventArgs e)
        {
            pulseTick++;
            bool bright = (pulseTick % 4) < 2;
            double pulseSize = bright ? 38.0 : 24.0;
            double pulseAlpha = bright ? 0.96 : 0.32;

            if (statusDot != null) statusDot.Opacity = bright ? 1.0 : 0.35;
            if (frameInnerBorder != null) {
                frameInnerBorder.Opacity = currentMode == AgentHudMode.Operating
                    ? (bright ? 1.0 : 0.62)
                    : (bright ? 0.92 : 0.58);
            }
            if (cursorPulseOuter != null && cursorPulseInner != null) {
                cursorPulseOuter.Width = pulseSize;
                cursorPulseOuter.Height = pulseSize;
                cursorPulseOuter.Opacity = pulseAlpha * 0.75;
                Canvas.SetLeft(cursorPulseOuter, AgentHudStyle.CursorHotspotX - pulseSize / 2.0);
                Canvas.SetTop(cursorPulseOuter, AgentHudStyle.CursorHotspotY - pulseSize / 2.0);

                cursorPulseInner.Width = pulseSize;
                cursorPulseInner.Height = pulseSize;
                cursorPulseInner.Opacity = pulseAlpha;
                Canvas.SetLeft(cursorPulseInner, AgentHudStyle.CursorHotspotX - pulseSize / 2.0);
                Canvas.SetTop(cursorPulseInner, AgentHudStyle.CursorHotspotY - pulseSize / 2.0);
            }

            if (rippleFrames > 0) UpdateRippleOnUi();

            if (scanMotion && (currentMode == AgentHudMode.Observing || currentMode == AgentHudMode.Thinking || currentMode == AgentHudMode.Background) &&
                currentBox.Width >= 32 && currentBox.Height >= 32) {
                var nextPt = AgentHudStyle.ScanPoint(currentBox, currentMode == AgentHudMode.Thinking ? pulseTick / 2 : pulseTick);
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
            }
            if (frameWindow != null) {
                try { frameWindow.Close(); } catch (Exception) { }
                frameWindow = null;
            }
        }
    }
}
