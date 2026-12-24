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

            var bgZh = AgentHudStyle.Describe(AgentHudMode.Background, "CalculatorApp", "点击", true);
            Assert(bgZh.AccentHex == "#18D4C4" && !bgZh.DashedBorder && bgZh.StatusText.Contains("AI 后台运行") && bgZh.HintText.Contains("不抢鼠标"),
                "Background zero-mouse HUD spec (ZH)");
            var bgEn = AgentHudStyle.Describe(AgentHudMode.Background, "CalculatorApp", "Click", false);
            Assert(bgEn.StatusText.Contains("AI Background") && bgEn.HintText.Contains("Mouse & focus free"),
                "Background zero-mouse HUD spec (EN)");

            // Split-screen AI lane geometry tests (including negative monitor coords & ratio clamping)
            var work = new Native.Box { left = 0, top = 0, right = 1920, bottom = 1040 };
            var right40 = WindowDock.ComputeRect(work, "right", 0.40);
            Assert(right40.left == 1152 && right40.right == 1920 && right40.top == 0 && right40.bottom == 1040 && right40.Width == 768,
                "WindowDock right 40% reserves left 60% for user");
            var left35 = WindowDock.ComputeRect(work, "left", 0.35);
            Assert(left35.left == 0 && left35.Width == 672 && left35.Height == 1040,
                "WindowDock left 35% computes exact slice");
            var topRight = WindowDock.ComputeRect(work, "top_right", 0.40);
            Assert(topRight.left == 1152 && topRight.top == 0 && topRight.bottom == 520,
                "WindowDock top_right occupies upper right quadrant");
            var clampedSmall = WindowDock.ComputeRect(work, "right", 0.05);
            Assert(clampedSmall.Width == 480, "WindowDock clamps minimum ratio to 25%");
            var negWork = new Native.Box { left = -1920, top = 0, right = 0, bottom = 1040 };
            var negRight = WindowDock.ComputeRect(negWork, "right", 0.40);
            Assert(negRight.right == 0 && negRight.left == -768, "WindowDock handles negative-coordinate secondary monitor");
            Assert(WindowDock.IsValidZone("right") && WindowDock.IsValidZone("bottom_right") && !WindowDock.IsValidZone("center"),
                "WindowDock validates supported zones");
            Assert(Math.Abs(WindowDock.ClampWindowOpacity(0.10) - 0.25) < 0.001 &&
                Math.Abs(WindowDock.ClampWindowOpacity(1.50) - 1.0) < 0.001 &&
                WindowDock.ToAlphaByte(0.50) == 128 && WindowDock.ToAlphaByte(1.0) == 255,
                "WindowDock clamps ghost window opacity (0.25..1.0) and converts to alpha byte");

            // Smooth HUD opacity, progress formatting, and anti-flicker sinusoidal breathing checks
            Assert(Math.Abs(AgentHudStyle.ClampHudOpacity(0.05) - 0.15) < 0.001 &&
                Math.Abs(AgentHudStyle.ClampHudOpacity(1.2) - 1.0) < 0.001,
                "HUD opacity clamps cleanly to 0.15..1.0");
            Assert(Math.Abs(AgentHudStyle.EffectiveWindowOpacity(1.0, AgentHudMode.Background, false) - AgentHudStyle.DefaultBackgroundHudOpacity) < 0.001 &&
                Math.Abs(AgentHudStyle.EffectiveWindowOpacity(0.45, AgentHudMode.Background, true) - 0.45) < 0.001,
                "HUD applies soft background default opacity and honors explicit overrides");
            var progDet = new AgentProgressInfo { Step = 3, TotalSteps = 5, ElapsedSec = 8, Stage = "计算中" };
            Assert(AgentHudStyle.ResolvePercent(progDet) == 60 &&
                AgentHudStyle.FormatProgressBadge(progDet, true) == "3/5 · 60% · 00:08",
                "HUD progress formats determinate step, percent, and elapsed timer");
            var progIndet = new AgentProgressInfo { ActionCount = 4, ElapsedSec = 12 };
            Assert(AgentHudStyle.ResolvePercent(progIndet) == -1 &&
                AgentHudStyle.FormatProgressBadge(progIndet, true) == "第 4 步 · 00:12" &&
                AgentHudStyle.FormatProgressBadge(progIndet, false) == "Step 4 · 00:12",
                "HUD progress formats indeterminate action count and elapsed timer");
            double maxWaveJump = 0.0;
            for (int t = 1; t < 120; t++) {
                double jump = Math.Abs(AgentHudStyle.SmoothWave(t) - AgentHudStyle.SmoothWave(t - 1));
                if (jump > maxWaveJump) maxWaveJump = jump;
            }
            Assert(maxWaveJump < 0.08, "HUD breathing curve is smooth without square-wave flicker jumps");

            // Background keyboard honesty checks (single keys allowed, modifiers & clipboard blocked in background)
            Assert(BackgroundInput.SupportsKeyInBackground("enter") && BackgroundInput.SupportsKeyInBackground("tab") &&
                BackgroundInput.SupportsKeyInBackground("f5"),
                "BackgroundInput allows single keys");
            Assert(!BackgroundInput.SupportsKeyInBackground("ctrl+s") && !BackgroundInput.SupportsKeyInBackground("shift+tab") &&
                !BackgroundInput.SupportsKeyInBackground("ctrl+v"),
                "BackgroundInput honestly requires foreground for modifiers and blocks clipboard paste");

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

                hud.SetOpacity(0.55);
                hud.Show(sampleBox, AgentHudMode.Background, "CalculatorApp", "计算 7x8", 0, true, progDet);
                PumpDispatcher();
                Assert(hud.IsVisible && Math.Abs(hud.HudOpacity - 0.55) < 0.01,
                    "AgentOverlay renders background progress HUD with custom opacity");

                hud.ShowCompletedNotice(sampleBox, "CalculatorApp", "结果 56", 5);
                PumpDispatcher();
                Assert(hud.IsVisible, "Completed notice keeps green completion toast briefly visible");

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
