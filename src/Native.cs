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
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr w, out Box rect);
        [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr w, ref Point point);
        [DllImport("user32.dll")] internal static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w, StringBuilder b, int n);
        [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr w, int idx);
        [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr w, int idx, int value);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w, uint flags);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] data, int size);
        [DllImport("user32.dll")] internal static extern bool PrintWindow(IntPtr w, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr w);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint attach, uint attachTo, bool enable);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

        /// Brings a verified target window to foreground without generating simulated keyboard/mouse input
        /// (so GetLastInputInfo / physical user-yield detection remains intact).
        internal static bool FocusWindow(IntPtr target)
        {
            if (target == IntPtr.Zero) return false;
            if (GetForegroundWindow() == target) return true;
            SetForegroundWindow(target);
            if (GetForegroundWindow() == target) return true;

            IntPtr fg = GetForegroundWindow();
            int unusedPid;
            uint fgTid = fg != IntPtr.Zero ? (uint)GetWindowThreadProcessId(fg, out unusedPid) : 0u;
            uint targetTid = (uint)GetWindowThreadProcessId(target, out unusedPid);
            uint curTid = GetCurrentThreadId();
            bool attachedFg = false, attachedTarget = false;
            try {
                if (fgTid != 0u && fgTid != curTid) attachedFg = AttachThreadInput(curTid, fgTid, true);
                if (targetTid != 0u && targetTid != curTid && targetTid != fgTid) attachedTarget = AttachThreadInput(curTid, targetTid, true);
                BringWindowToTop(target);
                SetForegroundWindow(target);
            } finally {
                if (attachedTarget) AttachThreadInput(curTid, targetTid, false);
                if (attachedFg) AttachThreadInput(curTid, fgTid, false);
            }
            return GetForegroundWindow() == target;
        }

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
                if (!GetLastInputInfo(ref i)) throw new InvalidOperationException(Ui.T("Input status unavailable.","无法读取键鼠状态，已停止。"));
                return i.time;
            }
        }
        public static uint IdleMs
        {
            get { return unchecked((uint)Environment.TickCount - Last); }
        }
        public static bool IsCovered(IntPtr handle, Point p)
        {
            var owner = GetAncestor(WindowFromPoint(p), 2);
            return owner != handle;
        }
        public static bool PointerOn(IntPtr handle)
        {
            Point p;
            return GetCursorPos(out p) && !IsCovered(handle,p);
        }
        public static bool Held { get { return Down(16)||Down(17)||Down(18)||Down(91)||Down(92)||Down(1)||Down(2); } }
        static void Send(params Input[] inputs)
        {
            if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input))) != inputs.Length)
                throw new InvalidOperationException(Ui.T("Windows declined input.","Windows 拒绝了输入，请使用普通权限窗口。"));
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
            if (name.StartsWith("ctrl+shift+",StringComparison.Ordinal)) {
                Send(Stroke(17,false,false),Stroke(16,false,false),Stroke(key,false,false),Stroke(key,true,false),Stroke(16,true,false),Stroke(17,true,false));
            } else if (name.StartsWith("ctrl+",StringComparison.Ordinal)) {
                Send(Stroke(17,false,false),Stroke(key,false,false),Stroke(key,true,false),Stroke(17,true,false));
            } else if (name.StartsWith("shift+",StringComparison.Ordinal)) {
                Send(Stroke(16,false,false),Stroke(key,false,false),Stroke(key,true,false),Stroke(16,true,false));
            } else if (name.StartsWith("alt+",StringComparison.Ordinal)) {
                Send(Stroke(18,false,false),Stroke(key,false,false),Stroke(key,true,false),Stroke(18,true,false));
            } else Send(Stroke(key,false,false),Stroke(key,true,false));
        }
        internal static void TypeText(string text)
        {
            if (String.IsNullOrEmpty(text)) return;
            Send(text.SelectMany(c => new[] { Stroke(c,false,true), Stroke(c,true,true) }).ToArray());
        }
        internal static void TypeTextChunked(string text, string newlineMode, CancellationToken token, Func<bool> shouldAbort)
        {
            if (String.IsNullOrEmpty(text)) return;
            string norm = text.Replace("\r\n", "\n").Replace("\r", "\n");
            string mode = (newlineMode ?? "shift_enter").Trim().ToLowerInvariant();
            string[] lines = norm.Split('\n');
            const int chunkSize = 48;
            for (int li = 0; li < lines.Length; li++) {
                token.ThrowIfCancellationRequested();
                if (shouldAbort != null && shouldAbort()) throw new OperationCanceledException();
                string line = lines[li];
                string[] tabParts = line.Split('\t');
                for (int ti = 0; ti < tabParts.Length; ti++) {
                    string seg = tabParts[ti];
                    for (int pos = 0; pos < seg.Length; pos += chunkSize) {
                        token.ThrowIfCancellationRequested();
                        if (shouldAbort != null && shouldAbort()) throw new OperationCanceledException();
                        int len = Math.Min(chunkSize, seg.Length - pos);
                        TypeText(seg.Substring(pos, len));
                        if (pos + len < seg.Length) Thread.Sleep(6);
                    }
                    if (ti + 1 < tabParts.Length) {
                        token.ThrowIfCancellationRequested();
                        if (shouldAbort != null && shouldAbort()) throw new OperationCanceledException();
                        Press("tab");
                        Thread.Sleep(6);
                    }
                }
                if (li + 1 < lines.Length) {
                    token.ThrowIfCancellationRequested();
                    if (shouldAbort != null && shouldAbort()) throw new OperationCanceledException();
                    if (mode == "enter") Press("enter");
                    else if (mode == "space") TypeText(" ");
                    else Press("shift+enter");
                    Thread.Sleep(12);
                }
            }
        }
        internal static async Task Pointer(Target target, Box b, Step step, int delay, CancellationToken token, Func<Task> beforeClick=null, Action<Point, bool> onCursor=null)
        {
            var start = b.At(step.x,step.y);
            var end = b.At(step.x2,step.y2);
            Point cursor;
            if (!GetCursorPos(out cursor)) throw new InvalidOperationException(Ui.T("Pointer unavailable.","鼠标指针不可用。"));
            if (IsCovered(target.Handle,start)) throw new InvalidOperationException(Ui.T("The control is covered. Move the bar and retry.","控件被遮挡，请移开悬浮条后重试。"));
            if (onCursor!=null) onCursor(cursor, false);
            int n = Math.Max(2,delay/30);
            uint tick = Last;
            for (int i=1; i<=n; i++) {
                await Task.Delay(15, token);
                target.EnsureActive(b);
                if (tick != Last || Held) throw new OperationCanceledException();
                int nx = cursor.X + (start.X-cursor.X)*i/n;
                int ny = cursor.Y + (start.Y-cursor.Y)*i/n;
                if (!SetCursorPos(nx, ny))
                    throw new InvalidOperationException(Ui.T("Windows blocked pointer movement.","Windows 阻止了移动鼠标。"));
                if (onCursor!=null) onCursor(new Point(nx, ny), false);
                tick=Last;
            }
            token.ThrowIfCancellationRequested();
            target.EnsureActive(b);
            if (beforeClick!=null) {
                if (step.kind!="click" || tick!=Last || !GetCursorPos(out cursor) || cursor!=start || Held || IsCovered(target.Handle,start))
                    throw new OperationCanceledException();
                await beforeClick();
                token.ThrowIfCancellationRequested();
                target.EnsureActive(b);
                if (tick!=Last) throw new OperationCanceledException();
            }
            if (!GetCursorPos(out cursor) || cursor!=start || Held || IsCovered(target.Handle,start))
                throw new OperationCanceledException();
            target.CheckTitle();
            if (onCursor!=null) onCursor(start, true);
            if (step.kind=="scroll") Send(MouseInput(step.Horizontal ? 0x1000 : 0x800, step.WheelDelta));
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
                        if (onCursor!=null) onCursor(p, false);
                        tick=Last;
                    }
                    if (onCursor!=null) onCursor(end, true);
                } finally { Send(MouseInput(4)); }
            }
        }
    }

    internal sealed class Target
    {
        internal readonly IntPtr Handle;
        internal readonly string App, Title;
        readonly int pid;
        internal readonly WindowIdentity Identity;
        internal string ReopenName;
        internal bool Arm { get { return Title.StartsWith("Arm Desk", StringComparison.OrdinalIgnoreCase) &&
            new [] {"chrome","msedge","firefox","brave","opera","vivaldi","thorium"}.Contains(App.ToLowerInvariant()); } }
        internal Target(IntPtr handle)
        {
            Handle = handle;
            Native.GetWindowThreadProcessId(handle, out pid);
            if (pid<=0) throw new InvalidOperationException(Ui.T("Choose an app first.","请先选择目标窗口。"));
            Identity=new WindowIdentity(handle);
            App=Identity.App;
            Title=Identity.Title;
            if (WindowIdentity.Excluded(App))
                throw new InvalidOperationException(Ui.T("Choose a regular app outside terminals and password tools.","请选择普通应用，不支持操作终端或密码工具。"));
            Bounds();
        }
        internal Native.Box Bounds()
        {
            Native.Box b;
            int id;
            // Keep this check passive. An old approval must never wake a window.
            if (!Identity.OnScreen ||
                Native.GetWindowThreadProcessId(Handle,out id)==0 || id!=pid ||
                !Native.GetWindowRect(Handle,out b) || b.Width<32 || b.Height<32 || b.Width>16384 || b.Height>16384)
                throw new InvalidOperationException(Ui.T("The window changed. Choose it again in Apps or retry.","窗口状态已变，请从“应用”重新选择或重试。"));
            return b;
        }
        internal void EnsureActive(Native.Box b)
        {
            if (Native.GetForegroundWindow()!=Handle || !WindowIdentity.IsWindowEnabled(Handle) ||
                !b.Equals(Bounds())) throw new OperationCanceledException();
        }
        internal void CheckTitle()
        {
            if (!Identity.Same(true)) throw new InvalidOperationException(Ui.T("Window changed. Select it again.","目标窗口已变化，请重新选择。"));
        }

        internal byte[] Capture(Native.Box box, bool originalSize=false)
        {
            if ((long)box.Width*box.Height > 24000000) throw new InvalidOperationException(Ui.T("Resize the window first.","请先缩小目标窗口。"));
            EnsureActive(box);
            using (var image = new Bitmap(box.Width,box.Height,PixelFormat.Format24bppRgb)) {
                using (var g=Graphics.FromImage(image)) {
                    var dc = g.GetHdc();
                    try {
                        if (!Native.PrintWindow(Handle,dc,2)) throw new InvalidOperationException(Ui.T("This window cannot be captured.","无法获取该窗口的图像。"));
                    } finally { g.ReleaseHdc(dc); }
                }
                EnsureActive(box);
                bool varied=false;
                var sample=image.GetPixel(0,0);
                for (int y=1;y<box.Height && !varied;y+=19)
                    for (int x=1;x<box.Width && !varied;x+=19) varied = image.GetPixel(x,y)!=sample;
                if (!varied) throw new InvalidOperationException(Ui.T("No image available from this window.","窗口没有提供可用的图像。"));
                // The region picker must crop original pixels before interpolation.
                if (originalSize) {
                    using (var source=new MemoryStream()) {
                        image.Save(source,ImageFormat.Png);
                        return source.ToArray();
                    }
                }
                double scale=Math.Min(1.0,1440.0/Math.Max(box.Width,box.Height));
                using (var small = new Bitmap(image,(int)(box.Width*scale),(int)(box.Height*scale)))
                using (var buffer = new MemoryStream()) {
                    small.Save(buffer,ImageFormat.Png);
                    return buffer.ToArray();
                }
            }
        }

        static string Normal(string label) { return label.Replace("&","").Trim().TrimEnd('…','.').ToLowerInvariant(); }

        static string ShortControlType(ControlType ct)
        {
            if (ct == null) return "";
            string p = ct.ProgrammaticName ?? "";
            return p.StartsWith("ControlType.", StringComparison.Ordinal) ? p.Substring(12) : p;
        }

        internal static int ActionControlPriority(ControlType ct, string preferredAction)
        {
            if (ct == null || String.IsNullOrEmpty(preferredAction)) return 0;
            if (preferredAction == "type") {
                if (ct == ControlType.Edit || ct == ControlType.Document) return 3;
                if (ct == ControlType.ComboBox || ct == ControlType.Spinner) return 2;
                return 0;
            }
            if (preferredAction == "click" || preferredAction == "doubleclick" || preferredAction == "rightclick") {
                if (ct == ControlType.Button || ct == ControlType.MenuItem || ct == ControlType.TabItem ||
                    ct == ControlType.Hyperlink || ct == ControlType.CheckBox || ct == ControlType.RadioButton ||
                    ct == ControlType.SplitButton || ct == ControlType.ListItem || ct == ControlType.TreeItem) return 2;
                if (ct == ControlType.ComboBox || ct == ControlType.Edit) return 1;
                return 0;
            }
            return 0;
        }

        internal AutomationElement Find(string query, Native.Box box, CancellationToken token, bool editOnly=false, string preferredAction=null, string automationId=null, string controlType=null)
        {
            string q=Normal(query ?? "");
            string aidFilter=(automationId ?? "").Trim();
            string ctFilter=(controlType ?? "").Trim();
            if (q.Length==0 && aidFilter.Length==0) throw new InvalidOperationException(Ui.T("Give a visible control name.","请输入可见的控件名称。"));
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
                throw new InvalidOperationException(Ui.T("Open Arm Desk and focus its command field first.","请先打开 Arm Desk 并点击指令输入框。"));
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
                        string aid=(current.Current.AutomationId ?? "").Trim();
                        string ctName=ShortControlType(current.Current.ControlType);
                        var r=current.Current.BoundingRectangle;
                        bool typeOk=ctFilter.Length==0 || String.Equals(ctName,ctFilter,StringComparison.OrdinalIgnoreCase);
                        bool aidOk=aidFilter.Length==0 || String.Equals(aid,aidFilter,StringComparison.OrdinalIgnoreCase);
                        if (typeOk && aidOk && !r.IsEmpty && r.Width>0 && r.Height>0 && box.Contains(new Point((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)))) {
                            if (q.Length==0) exact.Add(current);
                            else if (name==q) exact.Add(current);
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
            if (found.Count==0) throw new InvalidOperationException(Ui.T("No matching accessible control. Try its exact label.","未找到可访问控件，请输入界面上的完整名称。"));
            if (found.Count>1 && !String.IsNullOrEmpty(preferredAction)) {
                int bestPri=found.Max(e=>{ try { return ActionControlPriority(e.Current.ControlType,preferredAction); } catch (Exception) { return 0; } });
                if (bestPri>0) {
                    var narrowed=found.Where(e=>{ try { return ActionControlPriority(e.Current.ControlType,preferredAction)==bestPri; } catch (Exception) { return false; } }).ToList();
                    if (narrowed.Count>0) found=narrowed;
                }
            }
            if (found.Count>1) {
                var r=found[0].Current.BoundingRectangle;
                if (found.Skip(1).Any(e=>!r.IntersectsWith(e.Current.BoundingRectangle)))
                    throw new InvalidOperationException(Ui.T("More than one match. Use a more specific label.","匹配了多个控件，请用更完整的名称。"));
            }
            return found[0];
        }

        internal bool LocateExact(Step step, Native.Box box, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var name=new PropertyCondition(AutomationElement.NameProperty,step.text,PropertyConditionFlags.IgnoreCase);
            var visible=new AndCondition(name,new PropertyCondition(AutomationElement.IsOffscreenProperty,false),
                new PropertyCondition(AutomationElement.IsEnabledProperty,true),new PropertyCondition(AutomationElement.IsPasswordProperty,false));
            var items=AutomationElement.FromHandle(Handle).FindAll(TreeScope.Descendants,visible);
            token.ThrowIfCancellationRequested();
            if (items.Count!=1) return false;
            var r=items[0].Current.BoundingRectangle;
            if (r.IsEmpty || r.Width<=0 || r.Height<=0 || !box.Contains(new Point((int)(r.X+r.Width/2),(int)(r.Y+r.Height/2)))) return false;
            Position(step,box,r);
            return true;
        }
        static void Position(Step step,Native.Box b,System.Windows.Rect r)
        {
            step.x=Math.Min(1000,b.RelX(r.X+r.Width/2));
            step.y=Math.Min(1000,b.RelY(r.Y+r.Height/2));
            step.x2=Math.Min(1000,b.RelX(r.Right));
            step.y2=Math.Min(1000,b.RelY(r.Bottom));
        }
        internal void Locate(Step step, Native.Box b, CancellationToken token, string preferredAction=null, string automationId=null, string controlType=null)
        {
            if (String.IsNullOrWhiteSpace(automationId) && String.IsNullOrWhiteSpace(controlType) && LocateExact(step,b,token)) return;
            Position(step,b,Find(step.text,b,token,false,preferredAction,automationId,controlType).Current.BoundingRectangle);
        }

        static bool IsWebOrModernHostClass(string cls)
        {
            if (String.IsNullOrEmpty(cls)) return false;
            return cls.StartsWith("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("MozillaWindowClass", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("Qt5", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("Qt6", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsTypeableControl(ControlType type, bool allowWebFocus, string windowClass, bool hasTextOrValuePattern)
        {
            if (type == ControlType.Edit || type == ControlType.Document ||
                type == ControlType.ComboBox || type == ControlType.Spinner) return true;
            if (!allowWebFocus) return false;
            if (hasTextOrValuePattern) return true;
            if (type == ControlType.Group || type == ControlType.Pane || type == ControlType.Custom ||
                type == ControlType.Text || type == ControlType.DataItem || type == ControlType.ListItem) return true;
            if (type == ControlType.Window && IsWebOrModernHostClass(windowClass)) return true;
            return false;
        }

        internal void CheckFocus(bool typing, bool arm, bool allowWebFocus=false)
        {
            var focus=AutomationElement.FocusedElement;
            if (focus==null || focus.Current.IsPassword || !focus.Current.HasKeyboardFocus)
                throw new InvalidOperationException(Ui.T("Select a non-password field.","请选择普通输入框，不能使用密码框。"));
            var type=focus.Current.ControlType;
            int nativeFocusHwnd=0;
            try { nativeFocusHwnd=focus.Current.NativeWindowHandle; } catch (Exception) { }
            if (nativeFocusHwnd!=0 && (Native.GetWindowLong(new IntPtr(nativeFocusHwnd), -16) & 0x0020)!=0 && type==ControlType.Edit)
                throw new InvalidOperationException(Ui.T("Select a non-password field.","请选择普通输入框，不能使用密码框。"));
            bool hasTextOrValue=false;
            if (typing && allowWebFocus) {
                try {
                    object pat;
                    hasTextOrValue=focus.TryGetCurrentPattern(ValuePattern.Pattern, out pat) ||
                        focus.TryGetCurrentPattern(TextPattern.Pattern, out pat);
                } catch (Exception) { }
            }
            if (typing && !IsTypeableControl(type, allowWebFocus, Identity.Class, hasTextOrValue))
                throw new InvalidOperationException(Ui.T("Click a text field before invoking OpenSkydive.","请先点进文本框，再唤起 OpenSkydive。"));
            if (arm && (!Arm || focus.Current.Name!="Arm Desk command" || type!=ControlType.Edit))
                throw new InvalidOperationException(Ui.T("Select the Arm Desk command field.","请选中 Arm Desk 的指令输入框。"));
            var root=AutomationElement.FromHandle(Handle);
            var walker=TreeWalker.RawViewWalker;
            for (int i=0;i<60 && focus!=null;i++,focus=walker.GetParent(focus)) {
                try {
                    if (focus.Current.IsPassword)
                        throw new InvalidOperationException(Ui.T("Select a non-password field.","请选择普通输入框，不能使用密码框。"));
                } catch (ElementNotAvailableException) { }
                if (Automation.Compare(focus,root)) return;
            }
            throw new InvalidOperationException(Ui.T("Focus left the chosen window.","焦点已离开目标窗口。"));
        }
    }
}
