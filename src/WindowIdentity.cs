using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPilot
{
    // A process can have several windows. Keep the user's original choice.
    internal sealed class WindowIdentity
    {
        internal readonly IntPtr Handle;
        internal readonly int Pid, OwnerPid;
        internal readonly string App, Title, Class;
        readonly int thread;
        readonly long born;
        readonly string package;
        internal string PackageId { get { return package ?? ""; } }
        internal bool CalculatorFrame { get { return package=="Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"; } }
        internal bool Detached { get { return package!=null && Pid==OwnerPid; } }

        delegate bool Visit(IntPtr hwnd,IntPtr unused);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr w,Visit fn,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w,uint flags);
        [DllImport("user32.dll")] static extern bool EnumWindows(Visit fn,IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w,int cmd);
        [DllImport("user32.dll")] internal static extern bool IsWindowEnabled(IntPtr w);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int command);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w,StringBuilder name,int length);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w,int what,out int value,int size);

        internal static bool Cloaked(IntPtr w)
        {
            int flags;
            return DwmGetWindowAttribute(w,14,out flags,4)==0 && flags!=0;
        }
        static string ClassName(IntPtr w)
        {
            var s=new StringBuilder(256);
            GetClassName(w,s,s.Capacity);
            return s.ToString();
        }
        internal static bool Excluded(string app)
        {
            return new [] { "cmd","powershell","pwsh","windowsterminal","conhost","mintty","consent",
                "credentialuibroker","logonui","keepass","keepassxc","1password","bitwarden","wsl","bash" }
                .Contains(app.ToLowerInvariant());
        }

        // Packaged apps may transfer the start-up surface into an ApplicationFrameHost
        // window. Its child identifies the app. A title by itself proves nothing.
        static int Client(IntPtr frame,int owner)
        {
            int id=0;
            EnumChildWindows(frame,(child,data)=>{
                int candidate;
                if (Native.GetWindowThreadProcessId(child,out candidate)!=0 && candidate!=owner &&
                    ClassName(child)=="Windows.UI.Core.CoreWindow") {
                    if (id!=0 && candidate!=id) { id=-1; return false; }
                    id=candidate;
                }
                return true;
            },IntPtr.Zero);
            return id;
        }
        internal WindowIdentity(IntPtr handle)
        {
            Handle=handle;
            thread=Native.GetWindowThreadProcessId(Handle,out OwnerPid);
            Class=ClassName(Handle);
            if (thread==0 || OwnerPid<=0 || GetAncestor(Handle,2)!=Handle) throw new OperationCanceledException();
            Pid=OwnerPid;
            if (Class=="ApplicationFrameWindow") {
                package=FrameApp.AppId(Handle);
                int client=Client(Handle,OwnerPid);
                if (client>0) Pid=client;
                else if (client!=0 || package.Length==0 || !Native.IsIconic(Handle))
                    throw new OperationCanceledException();
            }
            using (var process=Process.GetProcessById(Pid)) {
                App=process.ProcessName;
                born=process.StartTime.ToUniversalTime().Ticks;
            }
            if (Detached && CalculatorFrame) App="CalculatorApp";
            Title=Native.Title(Handle);
        }
        internal bool Same(bool title)
        {
            int id;
            if (Native.GetWindowThreadProcessId(Handle,out id)!=thread || id!=OwnerPid ||
                GetAncestor(Handle,2)!=Handle ||
                Class!=ClassName(Handle) || (title && Title!=Native.Title(Handle))) return false;
            if (package!=null) {
                if (FrameApp.AppId(Handle)!=package) return false;
                int client=Client(Handle,OwnerPid);
                if (client<0 || (client==0 && package.Length==0) ||
                    (client>0 && !Detached && client!=Pid)) return false;
            }
            try {
                using (var p=Process.GetProcessById(Pid))
                    return p.StartTime.ToUniversalTime().Ticks==born && !p.HasExited;
            } catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }
        internal bool Sleeping {
            get { return Native.IsIconic(Handle) || !Native.IsWindowVisible(Handle) || Cloaked(Handle); }
        }
        // A modal picker can temporarily disable its owner. Geometry remains
        // readable there, but every input and restore still needs an enabled window.
        internal bool OnScreen {
            get { return !Sleeping && (package==null || Client(Handle,OwnerPid)>0); }
        }
        internal IntPtr OwnerHandle { get { return GetWindow(Handle, 4); } }
        internal bool IsDialog
        {
            get {
                if (Class == "#32770") return true;
                if (OwnerHandle == IntPtr.Zero) return false;
                int style = Native.GetWindowLong(Handle, -16);
                return (style & unchecked((int)0x80000000)) != 0 || (style & 0x00400000) != 0; // WS_POPUP or WS_DLGFRAME
            }
        }

        internal static bool IsEligibleModalDialog(IntPtr hwnd, string windowClass, int style, int exStyle, bool visible, int width, int height)
        {
            if (!visible || width < 100 || height < 60) return false;
            if (windowClass == "#32770") return true;
            if ((exStyle & 0x80) != 0) return false; // skip WS_EX_TOOLWINDOW
            bool hasFrame = (style & 0x00C00000) != 0 || (style & 0x00400000) != 0 || (style & 0x00040000) != 0;
            return hasFrame && width >= 180 && height >= 100;
        }
        internal void Verify()
        {
            if (!Same(true) || !IsWindowEnabled(Handle)) throw new InvalidOperationException(
                Ui.T("The window changed or closed. Choose it in Apps.","原窗口已变化或关闭，请在“应用”中重新选择。"));
        }
        internal async Task Wake(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Verify();
            if (!Sleeping) return;
            if (!Native.IsWindowVisible(Handle) && AppCatalog.Matches(AppCatalog.WeChat,App)) {
                var path=await Task.Run(()=>AppCatalog.RunningWeChat(this),token);
                token.ThrowIfCancellationRequested();
                Verify();
                if (path!=null && !Native.IsWindowVisible(Handle)) {
                    using (var launch=Process.Start(new ProcessStartInfo(path) {
                        UseShellExecute=false, WorkingDirectory=System.IO.Path.GetDirectoryName(path) })) {
                        for (int i=0;i<35 && !Native.IsWindowVisible(Handle);i++) {
                            await Task.Delay(100,token);
                            Verify();
                        }
                    }
                    if (!Native.IsWindowVisible(Handle)) throw new InvalidOperationException(Ui.T(
                        "WeChat did not restore the selected window. Check the client before retrying.",
                        "微信未恢复所选窗口，请检查客户端后再试。"));
                }
            }
            // WPF's Visibility can remain Hidden after a native SW_SHOW. For
            // our own windows restore the managed visual tree as well.
            var source=System.Windows.Interop.HwndSource.FromHwnd(Handle);
            var own=source==null ? null : source.RootVisual as System.Windows.Window;
            if (own!=null && !own.IsVisible) own.Show();
            if (Native.IsIconic(Handle)) ShowWindowAsync(Handle,9); // SW_RESTORE
            else if (!Native.IsWindowVisible(Handle)) ShowWindowAsync(Handle,5); // SW_SHOW
            Native.SetForegroundWindow(Handle);
            Native.Box last=default(Native.Box);
            int stable=0;
            for (int i=0;i<45;i++) {
                await Task.Delay(45,token);
                Verify();
                Native.Box box;
                if (!Usable || !Native.GetWindowRect(Handle,out box) || box.Width<32 || box.Height<32) {
                    stable=0;
                    continue;
                }
                if (last.Equals(box)) stable++;
                else { last=box; stable=0; }
                if (stable>=3) return;
            }
            throw new InvalidOperationException(Ui.T(
                "The app is still hidden. Check its desktop or sign-in window, then retry. No input sent.",
                "窗口仍不可用。请检查所在桌面或登录窗口，未发送输入。"));
        }

        internal bool Usable { get { return OnScreen && IsWindowEnabled(Handle); } }
        // Called only after Apps or a named application request.
        internal static List<WindowIdentity> List(string key=null,int pid=0,string executable=null,PackagedApp store=null,bool includeDisabled=false,bool includeDialogs=false)
        {
            var result=new List<WindowIdentity>();
            int own;
            using (var current=Process.GetCurrentProcess()) own=current.Id;
            var processes=new Dictionary<int,string>();
            foreach (var p in Process.GetProcesses()) {
                using (p) {
                    try {
                        string name=p.ProcessName;
                        if (store!=null && !String.Equals(name,"ApplicationFrameHost",StringComparison.OrdinalIgnoreCase) &&
                            ((pid!=0 && p.Id!=pid) || !store.Owns(p.Id))) continue;
                        if (executable!=null && !String.Equals(name,executable,StringComparison.OrdinalIgnoreCase)) continue;
                        if ((pid==0 || pid==p.Id) && (key==null || AppCatalog.Matches(key,name))
                            || String.Equals(name,"ApplicationFrameHost",StringComparison.OrdinalIgnoreCase))
                            processes[p.Id]=name;
                    } catch (InvalidOperationException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                }
            }
            EnumWindows((w,unused)=>{
                int id;
                try {
                    if (Native.GetWindowThreadProcessId(w,out id)==0 || id==own || !processes.ContainsKey(id)) return true;
                    IntPtr owner=GetWindow(w,4);
                    bool isOwned=owner!=IntPtr.Zero;
                    if (isOwned && !includeDialogs) return true;
                    if (!includeDisabled && !IsWindowEnabled(w)) return true;
                    int ex=Native.GetWindowLong(w,-20),style=Native.GetWindowLong(w,-16);
                    bool visible=Native.IsWindowVisible(w);
                    string cls=ClassName(w);
                    Native.Box b;
                    if (!Native.GetWindowRect(w,out b) || (!Native.IsIconic(w) && (b.Width<32 || b.Height<32))) return true;
                    if (isOwned) {
                        if (!IsEligibleModalDialog(w,cls,style,ex,visible,b.Width,b.Height)) return true;
                    } else {
                        if (!FrameRules.TopLevel(style,ex,visible)) return true;
                    }
                    string app;
                    if (!processes.TryGetValue(id,out app)) return true;
                    if (Excluded(app)) return true;
                    if (!visible && !AppCatalog.IsChat(app)) return true;
                    var item=new WindowIdentity(w);
                    if (store!=null && (item.Class=="Windows.UI.Core.CoreWindow" ||
                        !store.Matches(item,pid==0))) return true;
                    if (item.OwnerPid!=id || (pid!=0 && item.Pid!=pid) || Excluded(item.App) ||
                        (key!=null && !AppCatalog.Matches(key,item.App)) ||
                        String.IsNullOrWhiteSpace(item.Title)) return true;
                    if (item.Class=="Windows.UI.Core.CoreWindow" &&
                        AppCatalog.Matches("calc.exe",item.App)) return true;
                    bool main=AppCatalog.ChatMain(item,style);
                    if (!isOwned && (!visible || (key!=null && AppCatalog.IsChat(app))) && !main) return true;
                    if (item.Class=="Progman" || item.Class=="WorkerW" || item.Class=="Shell_TrayWnd") return true;
                    if (!isOwned && store==null && key==null && executable==null && visible && Cloaked(w) && !main && !Native.IsIconic(w)) return true;
                    result.Add(item);
                } catch (ArgumentException) { }
                catch (OperationCanceledException) { }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                return true;
            },IntPtr.Zero);
            return result;
        }
    }
}
