// Test binary only. A new desktop without SWITCHDESKTOP access. Never switch or
// use the interactive desktop as a fallback if the test host denies creation.
using System;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace DeskPilot
{
    internal static class PrivateDesktop
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Startup
        {
            public int size;
            public string reserved, desktop, title;
            public int x, y, width, height, columns, rows, attributes, flags;
            public short show, count;
            public IntPtr data, input, output, error;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Child
        {
            public IntPtr process, thread;
            public int pid, tid;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr sa);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desk);
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetUserObjectInformation(IntPtr obj, int index, StringBuilder value, int size, out int used);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcess(string exe, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags,
            IntPtr env, string cwd, ref Startup si, out Child pi);
        [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr obj, uint ms);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out int code);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        internal static bool IsTestDesktop(string id)
        {
            Guid token;
            int bytes;
            var name = new StringBuilder(128);
            return Guid.TryParseExact(id, "N", out token) &&
                GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, name, 256, out bytes) &&
                name.ToString() == "OpenSkydiveTest" + id;
        }

        internal static int Run()
        {
            string id = Guid.NewGuid().ToString("N");
            var si = new Startup { size = Marshal.SizeOf(typeof(Startup)), desktop = "OpenSkydiveTest" + id };
            var desk = CreateDesktop(si.desktop, IntPtr.Zero, IntPtr.Zero, 0, 0xc7, IntPtr.Zero);
            if (desk == IntPtr.Zero) throw new Win32Exception();
            try {
                string exe = Assembly.GetEntryAssembly().Location;
                Child child;
                if (!CreateProcess(exe, new StringBuilder("\"" + exe + "\" " + id), IntPtr.Zero, IntPtr.Zero,
                        false, 0x08000000, IntPtr.Zero, null, ref si, out child)) throw new Win32Exception();
                try {
                    int exit;
                    if (WaitForSingleObject(child.process, 90000) != 0 || !GetExitCodeProcess(child.process, out exit))
                        throw new TimeoutException("The private desktop probe did not finish.");
                    return exit;
                } finally { CloseHandle(child.thread); CloseHandle(child.process); }
            } finally { CloseDesktop(desk); }
        }
    }
}
