using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace DeskPilot
{
    // One requested client, in this session. Never enumerate the desktop,
    // child controls, titles, installed software or files.
    internal static class Windows
    {
        delegate bool Visit(IntPtr w,IntPtr data);
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { internal int Left, Top, Right, Bottom; }
        [DllImport("kernel32.dll")] static extern void SetLastError(uint error);
        [DllImport("user32.dll",SetLastError=true)] static extern bool EnumThreadWindows(int thread,Visit visit,IntPtr data);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr w,out int pid);
        [DllImport("user32.dll",SetLastError=true)] static extern IntPtr GetWindow(IntPtr w,int command);
        [DllImport("user32.dll",SetLastError=true)] static extern int GetWindowLong(IntPtr w,int index);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,StringBuilder name,int size);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out Rect rect);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr w);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int attribute,out int value,int size);

        static int Style(IntPtr w,int index)
        {
            SetLastError(0);
            int value=GetWindowLong(w,index);
            if (value==0 && Marshal.GetLastWin32Error()!=0) throw new InvalidOperationException();
            return value;
        }
        static void Verify(IntPtr w,int thread,int pid)
        {
            int owner;
            if (GetWindowThreadProcessId(w,out owner)!=thread || owner!=pid)
                throw new InvalidOperationException();
        }
        static FrameInfo Inspect(IntPtr w,int thread,int pid,string name)
        {
            Verify(w,thread,pid);
            SetLastError(0);
            bool owned=GetWindow(w,4)!=IntPtr.Zero; // GW_OWNER
            if (!owned && Marshal.GetLastWin32Error()!=0) throw new InvalidOperationException();
            var cls=new StringBuilder(256);
            Rect box;
            if (GetClassName(w,cls,cls.Capacity)==0 || !GetWindowRect(w,out box))
                throw new InvalidOperationException();
            int flags;
            var frame=new FrameInfo {
                ProcessName=name, Pid=pid, WindowClass=cls.ToString(), Owned=owned,
                Style=Style(w,-16), ExStyle=Style(w,-20), Width=box.Right-box.Left, Height=box.Bottom-box.Top,
                Visible=IsWindowVisible(w), Minimized=IsIconic(w), Enabled=IsWindowEnabled(w),
                Cloaked=DwmGetWindowAttribute(w,14,out flags,4)==0 ? (bool?)(flags!=0) : null
            };
            Verify(w,thread,pid);
            return frame;
        }

        static IEnumerable<Process> Targets(string key,int pid)
        {
            if (pid!=0) {
                Process target;
                try { target=Process.GetProcessById(pid); }
                catch (ArgumentException) { yield break; }
                using (target) yield return target;
                yield break;
            }
            foreach (var name in FrameRules.Processes(key)) {
                var matches=Process.GetProcessesByName(name);
                try {
                    foreach (var process in matches) yield return process;
                } finally { foreach (var process in matches) process.Dispose(); }
            }
        }
        static IEnumerable<FrameInfo> Read(string key,int pid)
        {
            int session;
            using (var current=Process.GetCurrentProcess()) session=current.SessionId;
            var frames=new List<FrameInfo>();
            int threads=0;
            foreach (var process in Targets(key,pid)) {
                if (process.SessionId!=session || !FrameRules.Matches(key,process.ProcessName)) continue;
                if (process.HasExited) throw new InvalidOperationException();
                foreach (ProcessThread thread in process.Threads) {
                    if (++threads>4096) throw new InvalidOperationException();
                    int id=thread.Id;
                    bool failed=false;
                    // A worker thread with no windows can return zero.
                    SetLastError(0);
                    bool ok=EnumThreadWindows(id,(w,unused)=>{
                        try {
                            if (frames.Count>=1024) throw new InvalidOperationException();
                            frames.Add(Inspect(w,id,process.Id,process.ProcessName));
                            return true;
                        } catch (Exception) { failed=true; return false; }
                    },IntPtr.Zero);
                    if (failed || (!ok && Marshal.GetLastWin32Error()!=0))
                        throw new InvalidOperationException();
                }
                if (process.HasExited) throw new InvalidOperationException();
            }
            return frames;
        }
        static int Main(string[] args)
        {
            return Preflight.Run(args,Read,Console.Out);
        }
    }
}
