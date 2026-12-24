using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static void PumpDispatcher()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new DispatcherOperationCallback(f => {
                ((DispatcherFrame)f).Continue = false;
                return null;
            }), frame);
            Dispatcher.PushFrame(frame);
        }

        static void OverlayTests()
        {
            // 1. High-contrast jet-black AI cursor distinct from white Windows OS cursor
            Assert(AgentHudStyle.CursorFillHex == "#0B0F17" && AgentHudStyle.CursorStrokeHex == "#FFFFFF",
                "Black AI cursor uses jet-black fill with crisp white outline");
            var arrow = AgentHudStyle.CreateBlackPointer(1.0);
            var fill = arrow.Fill as SolidColorBrush;
            var stroke = arrow.Stroke as SolidColorBrush;
            Assert(fill != null && fill.Color.R < 24 && fill.Color.G < 24 && fill.Color.B < 24,
                "Rendered AI cursor arrow fill is deep black");
            Assert(stroke != null && stroke.Color.R == 255 && stroke.Color.G == 255 && stroke.Color.B == 255 && arrow.StrokeThickness >= 2.0,
                "Rendered AI cursor arrow has bright white contrast outline");

            // 2. All three HUD modes in Chinese and English
            var obsZh = AgentHudStyle.Describe(AgentHudMode.Observing, "QQ", "本机 OCR", true);
            Assert(obsZh.AccentHex == "#1FD69B" && !obsZh.DashedBorder && obsZh.StatusText.Contains("正在查看 QQ") && obsZh.HintText.Contains("未接管"),
                "Observing HUD spec (ZH)");
            var obsEn = AgentHudStyle.Describe(AgentHudMode.Observing, "QQ", "Local OCR", false);
            Assert(obsEn.StatusText.Contains("Observing QQ") && obsEn.HintText.Contains("Read-only"),
                "Observing HUD spec (EN)");

            var penZh = AgentHudStyle.Describe(AgentHudMode.Pending, "QQ", "点击", true);
            Assert(penZh.AccentHex == "#FFB84D" && penZh.DashedBorder && penZh.StatusText.Contains("等待确认"),
                "Pending HUD spec (ZH)");
            var penEn = AgentHudStyle.Describe(AgentHudMode.Pending, "QQ", "Click", false);
            Assert(penEn.DashedBorder && penEn.StatusText.Contains("Review required"),
                "Pending HUD spec (EN)");

            var opZh = AgentHudStyle.Describe(AgentHudMode.Operating, "QQ", "点击", true);
            Assert(opZh.AccentHex == "#FF7A3D" && !opZh.DashedBorder && opZh.BorderThickness >= 4.0 &&
                opZh.StatusText.Contains("AI 接管中") && opZh.HintText.Contains("Esc"),
                "Operating HUD spec (ZH)");
            var opEn = AgentHudStyle.Describe(AgentHudMode.Operating, "QQ", "Click", false);
            Assert(opEn.StatusText.Contains("AI Active") && opEn.HintText.Contains("Esc"),
                "Operating HUD spec (EN)");

            var thZh = AgentHudStyle.Describe(AgentHudMode.Thinking, "QQ", "整理消息", true);
            Assert(thZh.AccentHex == "#6EA8FF" && !thZh.DashedBorder && thZh.StatusText.Contains("AI 自主推进中") && thZh.HintText.Contains("Esc"),
                "Thinking HUD spec (ZH)");
            var thEn = AgentHudStyle.Describe(AgentHudMode.Thinking, "Calculator", "Calculate 7x8", false);
            Assert(thEn.StatusText.Contains("AI Autonomous") && thEn.HintText.Contains("Esc"),
                "Thinking HUD spec (EN)");

            // 3. Multi-DPI and negative multi-monitor coordinate transforms
            var negBox = new Native.Box { left = -1440, top = -288, right = -480, bottom = 576 };
            var dip150 = AgentHudStyle.ToDip(negBox, 144.0, 144.0);
            Assert(Math.Abs(dip150.Left - (-960.0)) < 0.1 && Math.Abs(dip150.Top - (-192.0)) < 0.1 &&
                Math.Abs(dip150.Width - 640.0) < 0.1 && Math.Abs(dip150.Height - 576.0) < 0.1,
                "HUD DIP conversion handles 150% DPI and negative monitor coordinates");

            var ptDip = AgentHudStyle.PointToDip(new System.Drawing.Point(-720, 144), 144.0, 144.0);
            Assert(Math.Abs(ptDip.X - (-480.0)) < 0.1 && Math.Abs(ptDip.Y - 96.0) < 0.1,
                "Black AI cursor DIP conversion scales accurately at 150% DPI");

            // 4. Observing scan motion stays strictly inside window bounds and covers multiple waypoints
            var scanPts = new HashSet<string>();
            for (int step = 0; step < 32; step++) {
                var sp = AgentHudStyle.ScanPoint(negBox, step);
                Assert(negBox.Contains(sp), "Observing scan waypoint stays inside target bounds · " + step);
                scanPts.Add(sp.X + "," + sp.Y);
            }
            Assert(scanPts.Count >= 16, "Observing scan smoothly moves the black AI cursor across window");

            // 5. Native.Pointer keeps backward-compatible optional onCursor callback
            var pointerMethod = typeof(Native).GetMethod("Pointer", BindingFlags.Static | BindingFlags.NonPublic);
            var pars = pointerMethod != null ? pointerMethod.GetParameters() : new ParameterInfo[0];
            Assert(pars.Length == 7 && pars[6].Name == "onCursor" && pars[6].IsOptional,
                "Native.Pointer exposes optional onCursor telemetry hook");

            // 6. Disabled HUD never creates or displays overlay windows
            using (var hudOff = new AgentOverlay(Dispatcher.CurrentDispatcher, false)) {
                hudOff.Show(new Native.Box { left = 80, top = 80, right = 480, bottom = 360 }, AgentHudMode.Operating, "QQ", "Click");
                PumpDispatcher();
                Assert(!hudOff.Enabled && !hudOff.IsVisible && hudOff.FrameHandle == IntPtr.Zero && hudOff.CursorHandle == IntPtr.Zero,
                    "Disabled visual HUD stays completely inactive");
            }

            // 7. Live Win32 click-through, non-activating, and title-isolated verification
            var sampleBox = new Native.Box { left = 90, top = 90, right = 590, bottom = 430 };
            var center = sampleBox.At(500, 500);
            using (var hud = new AgentOverlay(Dispatcher.CurrentDispatcher, true)) {
                hud.Show(sampleBox, AgentHudMode.Operating, "QQ", "点击", 0, false);
                hud.MoveCursor(sampleBox, center, "点击", true);
                PumpDispatcher();

                IntPtr frameHwnd = hud.FrameHandle;
                IntPtr cursorHwnd = hud.CursorHandle;
                Assert(hud.IsVisible && frameHwnd != IntPtr.Zero && cursorHwnd != IntPtr.Zero,
                    "AgentOverlay displays both target status frame and black AI cursor window");

                const int requiredFlags = 0x20 | 0x08000000 | 0x80 | 0x80000; // TRANSPARENT | NOACTIVATE | TOOLWINDOW | LAYERED
                int frameEx = Native.GetWindowLong(frameHwnd, -20);
                int cursorEx = Native.GetWindowLong(cursorHwnd, -20);
                Assert((frameEx & requiredFlags) == requiredFlags,
                    "Target status frame applies layered click-through no-activate Win32 styles");
                Assert((cursorEx & requiredFlags) == requiredFlags,
                    "Black AI cursor window applies layered click-through no-activate Win32 styles");

                IntPtr hit = Native.WindowFromPoint(center);
                Assert(hit != frameHwnd && hit != cursorHwnd,
                    "Win32 WindowFromPoint passes cleanly through both HUD windows");

                IntPtr fg = Native.GetForegroundWindow();
                Assert(fg != frameHwnd && fg != cursorHwnd,
                    "HUD overlays never steal foreground focus");

                Assert(Native.Title(frameHwnd) == AgentHudStyle.FrameTitle && Native.Title(cursorHwnd) == AgentHudStyle.CursorTitle,
                    "HUD window titles stay distinct from Guide/Preview overlays");

                hud.ShowStoppedNotice(sampleBox, "QQ");
                PumpDispatcher();
                Assert(hud.IsVisible, "Stopped notice keeps non-intrusive status confirmation briefly visible");

                hud.Hide();
                PumpDispatcher();
                Assert(!hud.IsVisible, "AgentOverlay hides cleanly on stop or yield");
            }
        }
    }
}
