using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace DeskPilot
{
    /// Non-activating split-screen AI workspace docking (confines AI target windows to a slice of the display
    /// while leaving the rest of the screen free for the user, and saves original geometry for one-call restore).
    internal sealed class WindowDock
    {
        const uint SPI_GETWORKAREA = 0x0030;
        const int SW_SHOWNOACTIVATE = 4;
        const uint SWP_NOZORDER = 0x0004;
        const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out Native.Box pvParam, uint fWinIni);

        [DllImport("user32.dll")]
        static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        readonly object gate = new object();
        readonly Dictionary<long, Native.Box> savedBounds = new Dictionary<long, Native.Box>();
        readonly Dictionary<long, string> activeZones = new Dictionary<long, string>();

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
            lock (gate) {
                if (!savedBounds.TryGetValue(key, out orig)) {
                    restoredBounds = default(Native.Box);
                    return false;
                }
                savedBounds.Remove(key);
                activeZones.Remove(key);
            }
            if (Native.IsWindowVisible(hwnd)) {
                SetWindowPos(hwnd, IntPtr.Zero, orig.left, orig.top, orig.Width, orig.Height, SWP_NOZORDER | SWP_NOACTIVATE);
            }
            restoredBounds = orig;
            return true;
        }

        internal int RestoreAll()
        {
            KeyValuePair<long, Native.Box>[] entries;
            lock (gate) {
                entries = new List<KeyValuePair<long, Native.Box>>(savedBounds).ToArray();
                savedBounds.Clear();
                activeZones.Clear();
            }
            int count = 0;
            foreach (var kv in entries) {
                IntPtr h = new IntPtr(kv.Key);
                if (Native.IsWindowVisible(h)) {
                    SetWindowPos(h, IntPtr.Zero, kv.Value.left, kv.Value.top, kv.Value.Width, kv.Value.Height, SWP_NOZORDER | SWP_NOACTIVATE);
                    count++;
                }
            }
            return count;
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
