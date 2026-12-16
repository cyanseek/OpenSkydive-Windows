using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DeskPilot
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Box
        {
            public int left, top, right, bottom;
            public int Width { get { return right-left; } }
            public int Height { get { return bottom-top; } }
            public Point At(int x, int y) { return new Point(left + (Width-1)*x/1000, top + (Height-1)*y/1000); }
            public bool Contains(Point p) { return p.X >= left && p.X < right && p.Y >= top && p.Y < bottom; }
            public int RelX(double x) { return (int)Math.Round(1000 * (x-left) / Math.Max(1,Width-1)); }
            public int RelY(double y) { return (int)Math.Round(1000 * (y-top) / Math.Max(1,Height-1)); }
        }
        [StructLayout(LayoutKind.Sequential)] struct Mouse { public int x, y, data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct Key { public ushort code, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct Payload { [FieldOffset(0)] public Mouse m; [FieldOffset(0)] public Key k; }
        [StructLayout(LayoutKind.Sequential)] struct Input { public int type; public Payload info; }
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint size, time; }
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr w, int id, uint mods, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr w, int id);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr w, out Box rect);
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w, StringBuilder b, int n);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr w, int idx);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr w, int idx, int value);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w, uint flags);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] data, int size);
        [DllImport("user32.dll")] internal static extern bool PrintWindow(IntPtr w, IntPtr dc, uint flags);

        public static string Title(IntPtr w)
        {
            var b = new StringBuilder(512);
            GetWindowText(w, b, b.Capacity);
            return b.ToString();
        }
        public static bool Down(int key) { return GetAsyncKeyState(key) < 0; }
        public static uint Last
        {
            get {
                var i = new LastInput {size=8};
                if (!GetLastInputInfo(ref i)) throw new InvalidOperationException("Input status unavailable.");
                return i.time;
            }
        }
        public static bool IsCovered(IntPtr handle, Point p)
        {
            var owner = GetAncestor(WindowFromPoint(p), 2);
            return owner != handle;
        }
        public static bool Held { get { return Down(16)||Down(17)||Down(18)||Down(91)||Down(92)||Down(1)||Down(2); } }
        static void Send(params Input[] inputs)
        {
            if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) != inputs.Length)
                throw new InvalidOperationException("Windows declined input.");
        }
        static Input Stroke(int code, bool up, bool unicode)
        {
            var k = new Key { flags = (up ? 2u : 0u) | (unicode ? 4u : 0u) };
            if (unicode) k.scan = (ushort)code;
            else k.code = (ushort)code;
            return new Input { type=1, info=new Payload { k=k } };
        }
        static Input MouseInput(int flags, int data = 0)
        {
            return new Input { type=0, info=new Payload { m = new Mouse { flags=flags, data=data } } };
        }
        internal static void Press(string name)
        {
            int key = Commands.Keys[name];
            if (name.StartsWith("ctrl+",StringComparison.Ordinal)) {
                Send(Stroke(17,false,false),Stroke(key,false,false),Stroke(key,true,false),Stroke(17,true,false));
            } else Send(Stroke(key,false,false),Stroke(key,true,false));
        }
        internal static void TypeText(string text)
        {
            Send(text.SelectMany(c => new[] { Stroke(c,false,true), Stroke(c,true,true) }).ToArray());
        }
        internal static async Task Pointer(Target target, Box b, Step step, int delay, CancellationToken token)
        {
            var start = b.At(step.x,step.y);
            var end = b.At(step.x2,step.y2);
            Point cursor;
            if (!GetCursorPos(out cursor)) throw new InvalidOperationException("Pointer unavailable.");
            if (IsCovered(target.Handle,start)) throw new InvalidOperationException("The control is covered. Move the bar and retry.");
            int n = Math.Max(2,delay/30);
            uint tick = Last;
            for (int i=1; i<=n; i++) {
                await Task.Delay(15, token);
                target.EnsureActive(b);
                if (tick != Last || Held) throw new OperationCanceledException();
                if (!SetCursorPos(cursor.X + (start.X-cursor.X)*i/n, cursor.Y + (start.Y-cursor.Y)*i/n))
                    throw new InvalidOperationException("Windows blocked pointer movement.");
                tick=Last;
            }
            token.ThrowIfCancellationRequested();
            target.EnsureActive(b);
            if (!GetCursorPos(out cursor) || cursor!=start || Held || IsCovered(target.Handle,start))
                throw new OperationCanceledException();
            if (step.kind=="scroll") Send(MouseInput(0x800, step.text=="up" ? 360 : -360));
            else if (step.kind=="rightclick") Send(MouseInput(8),MouseInput(16));
            else if (step.kind=="doubleclick") Send(MouseInput(2),MouseInput(4),MouseInput(2),MouseInput(4));
            else if (step.kind=="click") Send(MouseInput(2),MouseInput(4));
            else if (step.kind=="drag") {
                if (IsCovered(target.Handle,end)) throw new OperationCanceledException();
                Send(MouseInput(2));
                try {
                    tick=Last;
                    for (int i=1; i<=n; i++) {
                        await Task.Delay(18,token);
                        target.EnsureActive(b);
                        var p = new Point(start.X + (end.X-start.X)*i/n,start.Y + (end.Y-start.Y)*i/n);
                        if (tick!=Last || !Down(1) || IsCovered(target.Handle,p) || !SetCursorPos(p.X,p.Y))
                            throw new OperationCanceledException();
                        tick=Last;
                    }
                } finally { Send(MouseInput(4)); }
            }
        }
    }

    internal sealed class Target
    {
        internal readonly IntPtr Handle;
        internal readonly string App, Title;
        readonly int pid;
        internal bool Arm { get { return Title.StartsWith("Arm Desk", StringComparison.OrdinalIgnoreCase) &&
            new [] {"chrome","msedge","firefox","brave","opera","vivaldi","thorium"}.Contains(App.ToLowerInvariant()); } }
        internal Target(IntPtr handle)
        {
            Handle = handle;
            Native.GetWindowThreadProcessId(handle, out pid);
            if (pid<=0) throw new InvalidOperationException("Choose an app first.");
            using (var process=Process.GetProcessById(pid)) App=process.ProcessName;
            Title=Native.Title(handle);
            if (new [] { "cmd", "powershell", "pwsh", "windowsterminal", "conhost", "mintty", "consent",
                "credentialuibroker","logonui","keepass","keepassxc","1password","bitwarden","wsl","bash" }.Contains(App.ToLowerInvariant()))
                throw new InvalidOperationException("Choose a regular app outside terminals and password tools.");
            Bounds();
        }
        internal Native.Box Bounds()
        {
            Native.Box b;
            int id;
            if (!Native.IsWindowVisible(Handle) || Native.IsIconic(Handle) ||
                Native.GetWindowThreadProcessId(Handle,out id)==0 || id!=pid ||
                !Native.GetWindowRect(Handle,out b) || b.Width<32 || b.Height<32 || b.Width>16384 || b.Height>16384)
                throw new InvalidOperationException("Re-select a visible app with the shortcut.");
            return b;
        }
        internal void EnsureActive(Native.Box b)
        {
            if (Native.GetForegroundWindow()!=Handle || !b.Equals(Bounds())) throw new OperationCanceledException();
        }
        internal void CheckTitle()
        {
            if (Native.Title(Handle)!=Title) throw new InvalidOperationException("Window changed. Select it again.");
        }

        internal byte[] Capture(Native.Box box)
        {
            if ((long)box.Width*box.Height > 24000000) throw new InvalidOperationException("Resize the window first.");
            EnsureActive(box);
            using (var image = new Bitmap(box.Width,box.Height,PixelFormat.Format24bppRgb)) {
                using (var g=Graphics.FromImage(image)) {
                    var dc = g.GetHdc();
                    try {
                        if (!Native.PrintWindow(Handle,dc,2)) throw new InvalidOperationException("This window cannot be captured.");
                    } finally { g.ReleaseHdc(dc); }
                }
                EnsureActive(box);
                bool varied=false;
                var sample=image.GetPixel(0,0);
                for (int y=1;y<box.Height && !varied;y+=19)
                    for (int x=1;x<box.Width && !varied;x+=19) varied = image.GetPixel(x,y)!=sample;
                if (!varied) throw new InvalidOperationException("No image available from this window.");
                double scale=Math.Min(1.0,1440.0/Math.Max(box.Width,box.Height));
                using (var small = new Bitmap(image,(int)(box.Width*scale),(int)(box.Height*scale)))
                using (var buffer = new MemoryStream()) {
                    small.Save(buffer,ImageFormat.Png);
                    return buffer.ToArray();
                }
            }
        }

        static string Normal(string label) { return label.Replace("&","").Trim().TrimEnd('…','.').ToLowerInvariant(); }

        internal AutomationElement Find(string query, Native.Box box, CancellationToken token, bool editOnly=false)
        {
            string q=Normal(query);
            if (q.Length==0) throw new InvalidOperationException("Give a visible control name.");
            if (editOnly) {
                var root=AutomationElement.FromHandle(Handle);
                var label=new AndCondition(new PropertyCondition(AutomationElement.NameProperty,query),
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                // Chromium can populate the renderer's accessibility tree on demand.
                for (int i=0;i<5;i++) {
                    token.ThrowIfCancellationRequested();
                    var field=root.FindFirst(TreeScope.Descendants,label);
                    if (field!=null && field.Current.IsEnabled && !field.Current.IsPassword && !field.Current.IsOffscreen)
                        return field;
                    token.WaitHandle.WaitOne(100);
                }
                throw new InvalidOperationException("Open Arm Desk and focus its command field first.");
            }
            var nodes=new Queue<AutomationElement>();
            var walker=TreeWalker.ControlViewWalker;
            nodes.Enqueue(AutomationElement.FromHandle(Handle));
            var partial=new List<AutomationElement>();
            var exact=new List<AutomationElement>();
            int count=0;
            var time=Stopwatch.StartNew();
            while (nodes.Count>0 && count++<700 && time.ElapsedMilliseconds<3400) {
                token.ThrowIfCancellationRequested();
                var current=nodes.Dequeue();
                try {
                    if (!current.Current.IsOffscreen && !current.Current.IsPassword && current.Current.IsEnabled) {
                        string name=Normal(current.Current.Name ?? "");
                        var r=current.Current.BoundingRectangle;
                        if (!r.IsEmpty && r.Width>0 && r.Height>0 && box.Contains(new Point((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)))) {
                            if (name==q) exact.Add(current);
                            else if (name.Contains(q)) partial.Add(current);
                        }
                    }
                    for (var item=walker.GetFirstChild(current); item!=null && nodes.Count < 700 && time.ElapsedMilliseconds<3400; item=walker.GetNextSibling(item)) {
                        token.ThrowIfCancellationRequested();
                        nodes.Enqueue(item);
                    }
                } catch (ElementNotAvailableException) { }
            }
            var found=exact.Count>0 ? exact : partial;
            if (found.Count==0) throw new InvalidOperationException("No matching accessible control. Try its exact label.");
            if (found.Count>1) {
                var r=found[0].Current.BoundingRectangle;
                if (found.Skip(1).Any(e=>!r.IntersectsWith(e.Current.BoundingRectangle)))
                    throw new InvalidOperationException("More than one match. Use a more specific label.");
            }
            return found[0];
        }

        internal void Locate(Step step, Native.Box b, CancellationToken token)
        {
            var r=Find(step.text,b,token).Current.BoundingRectangle;
            step.x=b.RelX(r.X+r.Width/2);
            step.y=b.RelY(r.Y+r.Height/2);
            step.x2=Math.Min(1000,b.RelX(r.Right));
            step.y2=Math.Min(1000,b.RelY(r.Bottom));
        }

        internal void CheckFocus(bool typing, bool arm)
        {
            var focus=AutomationElement.FocusedElement;
            if (focus==null || focus.Current.IsPassword || !focus.Current.HasKeyboardFocus)
                throw new InvalidOperationException("Select a non-password field.");
            var type=focus.Current.ControlType;
            if (typing && type!=ControlType.Edit && type!=ControlType.Document)
                throw new InvalidOperationException("Click a text field before invoking OpenSkydive.");
            if (arm && (!Arm || focus.Current.Name!="Arm Desk command" || type!=ControlType.Edit))
                throw new InvalidOperationException("Select the Arm Desk command field.");
            var root=AutomationElement.FromHandle(Handle);
            var walker=TreeWalker.RawViewWalker;
            for (int i=0;i<60 && focus!=null;i++,focus=walker.GetParent(focus))
                if (Automation.Compare(focus,root)) return;
            throw new InvalidOperationException("Focus left the chosen window.");
        }
    }
}
