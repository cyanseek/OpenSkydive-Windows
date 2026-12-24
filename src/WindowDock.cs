using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DeskPilot
{
    /// Non-activating split-screen AI workspace docking & optional semi-transparent "ghost" window mode
    /// (confines AI target windows to a slice of the display and optionally adjusts target window opacity
    /// while leaving the rest of the screen free for the user; saves original bounds & ex-styles for one-call restore).
    internal sealed class WindowDock
    {
        const uint SPI_GETWORKAREA = 0x0030;
        const int SW_SHOWNOACTIVATE = 4;
        const uint SWP_NOZORDER = 0x0004;
        const uint SWP_NOACTIVATE = 0x0010;
        const int GWL_EXSTYLE = -20;
        const int WS_EX_LAYERED = 0x80000;
        const uint LWA_ALPHA = 0x00000002;

        internal const double MinWindowOpacity = 0.25;
        internal const double MaxWindowOpacity = 1.0;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out Native.Box pvParam, uint fWinIni);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool GetLayeredWindowAttributes(IntPtr hwnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);

        readonly object gate = new object();
        readonly Dictionary<long, Native.Box> savedBounds = new Dictionary<long, Native.Box>();
        readonly Dictionary<long, string> activeZones = new Dictionary<long, string>();
        readonly Dictionary<long, int> savedExStyles = new Dictionary<long, int>();
        readonly Dictionary<long, double> activeOpacities = new Dictionary<long, double>();

        internal static readonly string[] ValidZones = new[] {
            "right", "left", "top_right", "bottom_right", "top_left", "bottom_left", "top", "bottom"
        };

        internal static bool IsValidZone(string zone)
        {
            if (String.IsNullOrWhiteSpace(zone)) return false;
            string norm = zone.Trim().ToLowerInvariant();
            for (int i = 0; i < ValidZones.Length; i++) {
                if (ValidZones[i] == norm) return true;
            }
            return false;
        }

        internal static double ClampWindowOpacity(double value)
        {
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return MaxWindowOpacity;
            return Math.Max(MinWindowOpacity, Math.Min(MaxWindowOpacity, value));
        }

        internal static byte ToAlphaByte(double opacity)
        {
            double clamped = ClampWindowOpacity(opacity);
            return (byte)Math.Max(64, Math.Min(255, (int)Math.Round(clamped * 255.0)));
        }

        internal static Native.Box PhysicalWorkArea()
        {
            Native.Box area;
            if (SystemParametersInfo(SPI_GETWORKAREA, 0, out area, 0) && area.Width >= 320 && area.Height >= 240) {
                return area;
            }
            return new Native.Box { left = 0, top = 0, right = 1920, bottom = 1040 };
        }

        /// Pure, testable split-screen geometry calculator.
        internal static Native.Box ComputeRect(Native.Box workArea, string zone, double ratio)
        {
            double clamped = Math.Max(0.25, Math.Min(0.75, ratio <= 0.0 ? 0.40 : ratio));
            string z = (zone ?? "right").Trim().ToLowerInvariant();
            int w = Math.Max(320, workArea.Width);
            int h = Math.Max(240, workArea.Height);
            int sliceW = Math.Max(280, (int)Math.Round(w * clamped));
            int sliceH = Math.Max(200, (int)Math.Round(h * clamped));
            int halfH = Math.Max(200, h / 2);

            switch (z) {
                case "left":
                    return new Native.Box { left = workArea.left, top = workArea.top, right = workArea.left + sliceW, bottom = workArea.bottom };
                case "top_right":
                    return new Native.Box { left = workArea.right - sliceW, top = workArea.top, right = workArea.right, bottom = workArea.top + halfH };
                case "bottom_right":
                    return new Native.Box { left = workArea.right - sliceW, top = workArea.top + halfH, right = workArea.right, bottom = workArea.bottom };
                case "top_left":
                    return new Native.Box { left = workArea.left, top = workArea.top, right = workArea.left + sliceW, bottom = workArea.top + halfH };
                case "bottom_left":
                    return new Native.Box { left = workArea.left, top = workArea.top + halfH, right = workArea.left + sliceW, bottom = workArea.bottom };
                case "top":
                    return new Native.Box { left = workArea.left, top = workArea.top, right = workArea.right, bottom = workArea.top + sliceH };
                case "bottom":
                    return new Native.Box { left = workArea.left, top = workArea.bottom - sliceH, right = workArea.right, bottom = workArea.bottom };
                case "right":
                default:
                    return new Native.Box { left = workArea.right - sliceW, top = workArea.top, right = workArea.right, bottom = workArea.bottom };
            }
        }

        internal bool SetWindowOpacity(IntPtr hwnd, double opacity)
        {
            if (hwnd == IntPtr.Zero || !Native.IsWindowVisible(hwnd)) return false;
            double clamped = ClampWindowOpacity(opacity);
            if (clamped >= 0.995) {
                RestoreOpacity(hwnd);
                return true;
            }
            long key = hwnd.ToInt64();
            int ex = Native.GetWindowLong(hwnd, GWL_EXSTYLE);
            bool alreadyTracked;
            lock (gate) { alreadyTracked = savedExStyles.ContainsKey(key); }
            if (!alreadyTracked && (ex & WS_EX_LAYERED) != 0) {
                // Windows already using per-pixel UpdateLayeredWindow (e.g. WPF AllowsTransparency=True)
                // fail GetLayeredWindowAttributes; calling SetLayeredWindowAttributes on them breaks repainting.
                uint crKey, flags;
                byte curAlpha;
                if (!GetLayeredWindowAttributes(hwnd, out crKey, out curAlpha, out flags)) {
                    return false;
                }
            }
            lock (gate) {
                if (!savedExStyles.ContainsKey(key)) savedExStyles[key] = ex;
            }
            if ((ex & WS_EX_LAYERED) == 0) {
                Native.SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_LAYERED);
            }
            byte alpha = ToAlphaByte(clamped);
            bool ok = SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA);
            if (ok) {
                lock (gate) { activeOpacities[key] = clamped; }
            }
            return ok;
        }

        internal bool RestoreOpacity(IntPtr hwnd)
        {
            long key = hwnd.ToInt64();
            int origEx;
            bool had;
            lock (gate) {
                had = savedExStyles.TryGetValue(key, out origEx);
                savedExStyles.Remove(key);
                activeOpacities.Remove(key);
            }
            if (!had) return false;
            if (Native.IsWindowVisible(hwnd)) {
                SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
                if ((origEx & WS_EX_LAYERED) == 0) {
                    int curEx = Native.GetWindowLong(hwnd, GWL_EXSTYLE);
                    Native.SetWindowLong(hwnd, GWL_EXSTYLE, curEx & ~WS_EX_LAYERED);
                }
            }
            return true;
        }

        internal double GetOpacity(IntPtr hwnd)
        {
            lock (gate) {
                double op;
                return activeOpacities.TryGetValue(hwnd.ToInt64(), out op) ? op : 1.0;
            }
        }

        internal Native.Box Dock(IntPtr hwnd, string zone, double ratio)
        {
            if (hwnd == IntPtr.Zero) throw new ArgumentException("Invalid window handle.");
            if (!IsValidZone(zone)) throw new ArgumentException("Invalid dock zone: " + zone);
            long key = hwnd.ToInt64();
            Native.Box original;
            if (Native.GetWindowRect(hwnd, out original) && original.Width >= 32 && original.Height >= 32) {
                lock (gate) {
                    if (!savedBounds.ContainsKey(key)) savedBounds[key] = original;
                }
            }
            var targetRect = ComputeRect(PhysicalWorkArea(), zone, ratio);
            if (IsZoomed(hwnd)) {
                ShowWindowAsync(hwnd, SW_SHOWNOACTIVATE);
            }
            if (!SetWindowPos(hwnd, IntPtr.Zero, targetRect.left, targetRect.top, targetRect.Width, targetRect.Height, SWP_NOZORDER | SWP_NOACTIVATE)) {
                throw new InvalidOperationException("Windows declined moving/resizing this window (it may be elevated or fixed-size).");
            }
            lock (gate) {
                activeZones[key] = zone.Trim().ToLowerInvariant();
            }
            Native.Box actual;
            return Native.GetWindowRect(hwnd, out actual) ? actual : targetRect;
        }

        internal bool Restore(IntPtr hwnd, out Native.Box restoredBounds)
        {
            long key = hwnd.ToInt64();
            Native.Box orig;
            bool hasBounds;
            lock (gate) {
                hasBounds = savedBounds.TryGetValue(key, out orig);
                if (hasBounds) {
                    savedBounds.Remove(key);
                    activeZones.Remove(key);
                }
            }
            bool opRestored = RestoreOpacity(hwnd);
            if (hasBounds && Native.IsWindowVisible(hwnd)) {
                SetWindowPos(hwnd, IntPtr.Zero, orig.left, orig.top, orig.Width, orig.Height, SWP_NOZORDER | SWP_NOACTIVATE);
            }
            restoredBounds = hasBounds ? orig : default(Native.Box);
            return hasBounds || opRestored;
        }

        internal int RestoreAll()
        {
            KeyValuePair<long, Native.Box>[] boundEntries;
            KeyValuePair<long, int>[] styleEntries;
            lock (gate) {
                boundEntries = new List<KeyValuePair<long, Native.Box>>(savedBounds).ToArray();
                styleEntries = new List<KeyValuePair<long, int>>(savedExStyles).ToArray();
                savedBounds.Clear();
                activeZones.Clear();
                savedExStyles.Clear();
                activeOpacities.Clear();
            }
            var touched = new HashSet<long>();
            foreach (var kv in styleEntries) {
                IntPtr h = new IntPtr(kv.Key);
                if (Native.IsWindowVisible(h)) {
                    SetLayeredWindowAttributes(h, 0, 255, LWA_ALPHA);
                    if ((kv.Value & WS_EX_LAYERED) == 0) {
                        int curEx = Native.GetWindowLong(h, GWL_EXSTYLE);
                        Native.SetWindowLong(h, GWL_EXSTYLE, curEx & ~WS_EX_LAYERED);
                    }
                    touched.Add(kv.Key);
                }
            }
            foreach (var kv in boundEntries) {
                IntPtr h = new IntPtr(kv.Key);
                if (Native.IsWindowVisible(h)) {
                    SetWindowPos(h, IntPtr.Zero, kv.Value.left, kv.Value.top, kv.Value.Width, kv.Value.Height, SWP_NOZORDER | SWP_NOACTIVATE);
                    touched.Add(kv.Key);
                }
            }
            return touched.Count;
        }

        internal string GetZone(IntPtr hwnd)
        {
            lock (gate) {
                string z;
                return activeZones.TryGetValue(hwnd.ToInt64(), out z) ? z : null;
            }
        }

        internal int DockedCount
        {
            get { lock (gate) { return savedBounds.Count; } }
        }
    }
}
