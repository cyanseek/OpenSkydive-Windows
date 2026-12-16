using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        async Task RestoreSelected(Target selected,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (target!=selected || selected==null) throw new OperationCanceledException();
            selected.CheckTitle();
            if (!selected.Identity.Sleeping) return;
            ForgetGuide();
            Status=T("Restoring ","正在恢复 ")+selected.App;
            await selected.Identity.Wake(token);
            token.ThrowIfCancellationRequested();
            if (target!=selected) throw new OperationCanceledException();
            selected.CheckTitle();
            selected.Bounds();
            // Keep approvals and drafts on the bar. Never follow an unrelated foreground window.
            var front=Native.GetForegroundWindow();
            if (front==selected.Handle) await FocusBar(selected.Handle,token);
        }
        async Task FocusBar(IntPtr w,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var bar=Ui.Handle(Bar);
            if (WindowIdentity.Cloaked(bar)) {
                if (!DesktopFollow.Align(bar,w)) throw new OperationCanceledException();
                for (int i=0;i<16 && WindowIdentity.Cloaked(bar);i++) await Task.Delay(50,token);
                if (WindowIdentity.Cloaked(bar)) throw new OperationCanceledException();
            }
            if (Native.GetForegroundWindow()==w || Native.GetForegroundWindow()==bar) {
                Bar.Activate(); Prompt.Focus();
            }
        }

        async void OpenMenu() { await ShowApps(); }

        // --app with a display name may prefill Apps. Only a selection in
        // the picker can supply an executable or a package ID.
        internal static string AppFilter(string[] args)
        {
            int index=Array.IndexOf(args,"--app");
            if (index<0 || index+1>=args.Length || args.Count(x=>x=="--read")>1) return null;
            for (int i=0;i<args.Length;i++) {
                if (i==index || i==index+1) continue;
                if (args[i]!="--zh" && args[i]!="--en" && args[i]!="--read") return null;
            }
            string label=args[index+1];
            if (String.IsNullOrWhiteSpace(label)) return null;
            bool read;
            string parsed=DesktopProgram.Search("open app "+label,out read);
            return !read && String.Equals(label,parsed,StringComparison.OrdinalIgnoreCase) ? label : null;
        }

        internal Task StartApp(string[] args)
        {
            int index=Array.IndexOf(args,"--app"), at=Array.IndexOf(args,"--pid"), pid=0;
            string key=index>=0 && index+1<args.Length ? AppCatalog.Key(args[index+1]) : null;
            bool read=args.Contains("--read"), group=args.Contains("--groups");
            if (args.Count(x=>x=="--read" || x=="--groups")>1 ||
                (group && key!=AppCatalog.QQ && key!=AppCatalog.WeChat)) {
                Status=T("Use --read or --groups. Group names require WeChat or QQ.",
                         "请选择 --read 或 --groups。群名筛选仅支持微信或 QQ。");
                return Task.FromResult(false);
            }
            var filter=key==null ? AppFilter(args) : null;
            if (filter!=null) return ShowApps(null,0,read,false,filter);
            if (key==null || args.Count(x=>x=="--app")!=1 || args.Count(x=>x=="--pid")>1 ||
                (at>=0 && (at+1>=args.Length || !Int32.TryParse(args[at+1],out pid) || pid<=0))) {
                Status=T("Choose an app in Apps. Use a positive process ID with --pid.",
                         "请在“应用”中选择。--pid 只接受正整数进程号。");
                return Task.FromResult(false);
            }
            return ShowApps(key,pid,read || group,group);
        }

        internal async Task ShowApps(string key=null,int pid=0,bool read=false,bool groups=false,string filter=null)
        {
            Stop(false);
            Options.Visibility=Visibility.Collapsed;
            var op=new CancellationTokenSource();
            var token=op.Token;
            active=op;
            try {
                await Launch(key,token,pid,filter,offerRead:key==null && pid==0 && !read && !groups);
                token.ThrowIfCancellationRequested();
                if (read && target!=null && (filter!=null || (key!=null && AppCatalog.Matches(key,target.App))) &&
                    (pid==0 || target.Identity.Pid==pid)) await ReadText(groups,token);
            } catch (OperationCanceledException) {
                if (active==op) {
                    if (target==null) Ready();
                    else Status=T("Cancelled. Check the selected window.","已取消，请核对当前窗口。");
                }
            } catch (Exception ex) {
                if (active==op) Status=ex.GetBaseException().Message;
            } finally {
                if (active==op) active=null;
                op.Dispose();
            }
        }
        async Task BindWindow(WindowIdentity w,CancellationToken token,PackagedApp store=null,int activated=0)
        {
            token.ThrowIfCancellationRequested();
            if (!WindowIdentity.IsWindowEnabled(w.Handle) && w.Same(true))
                throw new InvalidOperationException(T(
                    "This app is waiting for a dialog. Finish it before switching. No new window was opened.",
                    "应用正在等待处理对话框，请先处理后再切换。没有另开窗口。"));
            Status=T("Switching to ","正在打开 ")+w.App;
            await w.Wake(token);
            token.ThrowIfCancellationRequested();
            w.Verify();
            if (!w.Usable || WindowIdentity.Excluded(w.App)) throw new OperationCanceledException();
            bool reattached=w.Detached;
            if (store!=null || reattached) {
                // A sleeping ApplicationFrameHost may only acquire a client
                // after restore. Never authorize it by window title alone.
                var original=w;
                w=new WindowIdentity(original.Handle);
                if (!original.Same(true) || w.Detached || WindowIdentity.Excluded(w.App) ||
                    (reattached && (w.PackageId!=original.PackageId || !PackagedApp.ClientMatches(w.Pid,original.PackageId))) ||
                    (store!=null && !store.Matches(w,false)) || (activated!=0 && w.Pid!=activated))
                    throw new OperationCanceledException();
            }
            Native.SetForegroundWindow(w.Handle);
            await Task.Delay(140,token);
            w.Verify();
            if (!w.Usable || (store!=null && !store.Matches(w,false)) ||
                ((store!=null || reattached) && Native.GetForegroundWindow()!=w.Handle))
                throw new OperationCanceledException();
            Select(w.Handle);
            if (target==null) return;
            if ((store!=null && !store.Matches(target.Identity,false)) ||
                (!w.Detached && target.Identity.Pid!=w.Pid) || !w.Same(true) || !w.Usable) {
                target=null;
                ShowTarget();
                throw new OperationCanceledException();
            }
            if (store!=null) target.ReopenName=store.Name;
            await FocusBar(w.Handle,token);
        }

        async Task Launch(string key,CancellationToken token,int pid=0,string search=null,bool offerRead=false)
        {
            if (key!=null && !AppCatalog.Names.Contains(key)) throw new InvalidOperationException(T("Unknown app.","不支持的应用名称。"));
            var preferred=target;
            ForgetGuide(); CancelPreview();
            legendContext=null; lastMark=null; interruptedLocal=null;
            Status=T("Looking for the window…","正在查找窗口…");
            AppRow choice=null;
            if (key==null) {
                // Cancel keeps a valid selection, never a previous approval.
                try {
                    var programs=DesktopProgram.List();
                    var options=await Task.Run(()=>AppCatalog.Windows(),token);
                    choice=await PickWindow(options,true,token,search,programs,offerRead);
                    token.ThrowIfCancellationRequested();
                } catch (OperationCanceledException) {
                    if (!token.IsCancellationRequested && target==preferred && preferred!=null &&
                        !preferred.Identity.Same(true)) {
                        target=null;
                        ShowTarget();
                    }
                    throw;
                }
            }
            target=null;
            ShowTarget();
            if (choice==null) {
                await OpenNamed(key,pid,preferred,token);
                return;
            }
            if (choice.Frame!=null) await BindWindow(choice.Frame,token);
            else if (choice.Browse) await BrowseInstalled(token);
            else if (choice.Installed==null) await OpenNamed(choice.Key,pid,preferred,token);
            else if (choice.Installed.AppId!=null) await OpenPackage(choice.Installed,token);
            else await OpenInstalled(choice.Installed.FilePath,choice.Installed,token);

            // This option belongs to exactly one selection. Never carry it
            // over to another picker or treat a launch approval as a read.
            token.ThrowIfCancellationRequested();
            if (offerRead && choice.RequestRead && target!=null) await ReadText(false,token);
        }
        async Task OpenNamed(string key,int pid,Target preferred,CancellationToken token)
        {
            var frames=await Task.Run(()=>AppCatalog.Find(key,pid),token);
            token.ThrowIfCancellationRequested();
            if (frames.Count>0) {
                WindowIdentity w=preferred==null ? null : frames.FirstOrDefault(x=>
                    x.Handle==preferred.Handle && preferred.Identity.Same(true));
                if (w==null) w=frames.Count==1 ? frames[0] : (await PickWindow(frames,false,token)).Frame;
                await BindWindow(w,token);
                return;
            }
            if (pid!=0) throw new InvalidOperationException(T(
                "No matching window in this process. No new instance was started.",
                "该进程没有匹配的窗口，未启动新实例。"));
            string path=await Task.Run(()=>AppCatalog.Installed(key),token);
            token.ThrowIfCancellationRequested();
            if (path==null) throw new InvalidOperationException(T(
                "No verified installation found. Open the app once and select its window.",
                "未找到能核验的安装。可先启动应用，再点选其窗口。"));
            // Recheck after reading the installation. Avoid a duplicate during startup.
            var late=await Task.Run(()=>AppCatalog.Find(key,0),token);
            token.ThrowIfCancellationRequested();
            if (late.Count>0) {
                await BindWindow(late.Count==1 ? late[0] : (await PickWindow(late,false,token)).Frame,token);
                return;
            }
            Status=T("Starting ","正在启动 ")+AppCatalog.Name(key);
            using (var child=Process.Start(new ProcessStartInfo(path) { UseShellExecute=false,
                        WorkingDirectory=System.IO.Path.GetDirectoryName(path) })) {
                var started=Stopwatch.StartNew();
                while (started.ElapsedMilliseconds<12000) {
                    await Task.Delay(175,token);
                    var windows=await Task.Run(()=>AppCatalog.Find(key,0),token);
                    token.ThrowIfCancellationRequested();
                    if (windows.Count==0) continue;
                    await Task.Delay(260,token);
                    var fresh=await Task.Run(()=>AppCatalog.Find(key,0),token);
                    token.ThrowIfCancellationRequested();
                    // Startup windows can disappear, change title or hand off
                    // to another process. Never pick the first arrival.
                    var stable=fresh.Where(f=>windows.Any(w=>w.Handle==f.Handle && w.Pid==f.Pid &&
                        w.Same(true)) && (f.Usable || f.Sleeping)).ToList();
                    if (stable.Count==0) continue;
                    var first=stable[0];
                    bool direct=StartupMatch(child.Id,child.HasExited,first.Pid,key,first.CalculatorFrame,
                        fresh.Count);
                    if (!direct && started.ElapsedMilliseconds<1400 && !child.HasExited) continue;
                    var selected=direct ? first : (await PickWindow(stable,false,token)).Frame;
                    await BindWindow(selected,token);
                    return;
                }
            }
            Status=T("Started the app. Its window is not ready. Select it in Apps.",
                     "应用已启动，窗口尚未就绪。稍后可以从“应用”选择。");
        }

        internal static bool StartupMatch(int child,bool exited,int pid,string key,bool calculatorFrame,int count)
        {
            // calc.exe activates a packaged app hosted by Windows. For any
            // other hand-off, ask the user to identify the final window.
            return count==1 && ((!exited && child==pid) || (key=="calc.exe" && calculatorFrame));
        }

        // PID is an explicit selector. Never compare it to a title or treat it
        // as a prefix. A malformed numeric selector cannot start an app.
        internal static int? PickerPid(string query)
        {
            var m=Regex.Match(query.Trim(),@"^(?:PID|进程号)(?:\s*[:：]\s*|\s+)([+-]?[0-9]+)$",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if (!m.Success) return null;
            int pid;
            return Int32.TryParse(m.Groups[1].Value,System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture,out pid) && pid>0 ? pid : 0;
        }

        sealed class AppRow
        {
            internal WindowIdentity Frame;
            internal string Key;
            internal bool Browse;
            internal bool RequestRead;
            internal DesktopProgram Installed;
            public string Label { get;set; }
            public string Detail { get;set; }
            public string State { get;set; }
            public override string ToString() { return Label+" "+Detail+" "+State; }
        }
        async Task<AppRow> PickWindow(List<WindowIdentity> frames,bool includeApps,CancellationToken token,string initial=null,
            Task<List<DesktopProgram>> programs=null,bool offerRead=false)
        {
            token.ThrowIfCancellationRequested();
            var panel=Ui.Load("Apps.xaml");
            panel.Owner=Bar;
            panel.Title=T("Apps · OpenSkydive","应用 · OpenSkydive");
            var accept=(Button)panel.FindName("Use");
            var cancel=(Button)panel.FindName("Cancel");
            var browse=(Button)panel.FindName("Browse");
            browse.Visibility=includeApps ? Visibility.Visible : Visibility.Collapsed;
            browse.Content=T("Other app…","其他应用…");
            browse.ToolTip=T("Choose a trusted local program or a shortcut (.exe or .lnk)",
                "选择信任的本机程序或快捷方式（.exe 或 .lnk）");
            var readAfter=(CheckBox)panel.FindName("ReadAfter");
            bool canRequestRead=includeApps && offerRead;
            if (canRequestRead) {
                var label=T("Read text after opening (asks first)","打开后读字（识别前会再确认）");
                ((TextBlock)panel.FindName("ReadLabel")).Text=label;
                System.Windows.Automation.AutomationProperties.SetName(readAfter,label);
                readAfter.Visibility=Visibility.Visible;
            }
            var choices=(ListBox)panel.FindName("Choices");
            var filter=(TextBox)panel.FindName("Filter");
            var hint=(TextBlock)panel.FindName("Hint");
            var count=(TextBlock)panel.FindName("Count");
            ((TextBlock)panel.FindName("Heading")).Text=includeApps ? T("Open an app or window","打开应用或窗口") :
                T("Which window?","选择一个窗口");
            ((TextBlock)panel.FindName("Caption")).Text=includeApps ?
                T("Restore a window or open an installed app. Check its path or publisher. This list stays on this PC.",
                  "恢复窗口，或搜索还没启动的应用。请核对程序路径或发布者。列表只在本机显示。") :
                frames.Count>1 ? T("Several windows match. Select by title and process ID.","找到多个窗口，请按窗口标题和进程号选择。") :
                T("Confirm the window opened by the launcher. Check the title and process ID.",
                  "请确认启动器打开的窗口，核对标题和进程号。");
            hint.Text=T("Search by name, title or PID 1234","搜索应用名、窗口标题或 PID 1234");
            System.Windows.Automation.AutomationProperties.SetName(filter,hint.Text);
            accept.Content=T("Open","打开");
            cancel.Content=T("Cancel","取消");
            var rows=new List<AppRow>();
            foreach (var f in frames.OrderByDescending(x=>x.Sleeping)) {
                Native.Box box;
                Native.GetWindowRect(f.Handle,out box);
                bool minimized=Native.IsIconic(f.Handle);
                string size=minimized ? "" : "  ·  "+box.Width+" × "+box.Height;
                rows.Add(new AppRow { Frame=f, Label=f.Title, Detail=f.App+(f.Detached ? T("  ·  Sleeping","  ·  已挂起") : "  ·  PID "+f.Pid)+size,
                    State=minimized ? T("Minimized","最小化") :
                        !Native.IsWindowVisible(f.Handle) ? T("Hidden","已隐藏") :
                        WindowIdentity.Cloaked(f.Handle) ? T("Other desktop","其他桌面") : T("Window","窗口") });
            }
            if (includeApps) {
                int offset=0;
                foreach (string key in AppCatalog.Names) {
                    if (frames.Any(x=>AppCatalog.Matches(key,x.App) && (!AppCatalog.IsChat(x.App) ||
                        AppCatalog.ChatMain(x,Native.GetWindowLong(x.Handle,-16))))) continue;
                    rows.Insert(offset++,new AppRow { Key=key,Label=AppCatalog.Name(key),
                        Detail=(key==AppCatalog.WeChat ? "WeChat  ·  Weixin" : key),
                        State=T("Open app","打开应用") });
                }
            }
            bool loading=includeApps, updating=false, edited=false;
            AppRow explicitChoice=null;
            filter.Text=initial ?? "";
            Action refresh=()=>{
                string query=filter.Text.Trim();
                var pid=PickerPid(query);
                var items=rows.Where(x=>pid.HasValue
                    ? x.Frame!=null && !x.Frame.Detached && x.Frame.Pid==pid.Value
                    : x.ToString().IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
                      (x.Installed!=null && x.Installed.MatchesLabel(query))).ToList();
                updating=true;
                choices.ItemsSource=items;
                choices.SelectedIndex=-1;
                if (explicitChoice!=null && items.Contains(explicitChoice))
                    choices.SelectedItem=explicitChoice;
                // A title match can precede an installed program of the same
                // name. Enter must not act on an ambiguous or partial list.
                if (items.Count==1 && (!loading || pid.HasValue))
                    choices.SelectedIndex=0;
                updating=false;
                hint.Visibility=filter.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
                count.Text=items.Count+T(items.Count==1 ? " match" : " matches"," 项")+(loading ? "  …" : "");
                accept.IsEnabled=choices.SelectedItem!=null;
            };
            choices.SelectionChanged+=(s,e)=>{
                if (!updating) explicitChoice=choices.SelectedItem as AppRow;
                accept.IsEnabled=choices.SelectedItem!=null;
            };
            filter.TextChanged+=(s,e)=>{ edited=true; explicitChoice=null; refresh(); };
            refresh();
            AppRow pick=null;
            Action choose=()=>{
                if (choices.SelectedItem==null) return;
                pick=(AppRow)choices.SelectedItem;
                pick.RequestRead=canRequestRead && readAfter.IsChecked==true;
                panel.Close();
            };
            choices.MouseDoubleClick+=(s,e)=>{
                if (e.OriginalSource is DependencyObject &&
                    ItemsControl.ContainerFromElement(choices,(DependencyObject)e.OriginalSource) is ListBoxItem) choose();
            };
            accept.Click+=(s,e)=>choose();
            browse.Click+=(s,e)=>{
                pick=new AppRow { Browse=true, RequestRead=canRequestRead && readAfter.IsChecked==true };
                panel.Close();
            };
            panel.PreviewKeyDown+=(s,e)=>{ if (e.Key==Key.Escape) { e.Handled=true; panel.Close(); } };
            cancel.Click+=(s,e)=>panel.Close();
            filter.PreviewKeyDown+=(s,e)=>{
                if (e.Key!=Key.Down || choices.Items.Count==0) return;
                e.Handled=true;
                choices.SelectedIndex=0;
                choices.Focus();
                var row=choices.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                if (row!=null) row.Focus();
            };
            panel.Loaded+=(s,e)=>filter.Focus();
            var done=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            panel.Closed+=(s,e)=>done.TrySetResult(true);
            using (token.Register(()=>panel.Dispatcher.BeginInvoke(new Action(()=>{ if (panel.IsVisible) panel.Close(); })))) {
                panel.Show();
                if (includeApps) {
                    // Never block window selection, even when Explorer is busy.
                    var installed=programs ?? DesktopProgram.List();
                    if (await Task.WhenAny(done.Task,installed)==installed && panel.IsVisible &&
                        !token.IsCancellationRequested) {
                        foreach (var entry in await installed) {
                            rows.Add(new AppRow { Installed=entry, Label=entry.Name,
                                Detail=entry.Executable, State=entry.AppId==null ? T("Installed","已安装") : T("Windows app","Windows 应用") });
                        }
                        loading=false;
                        if (!edited && explicitChoice==null && !String.IsNullOrEmpty(initial))
                            filter.Text=DesktopProgram.SearchLabel(initial,rows.Select(r=>r.Label)
                                .Concat(rows.Where(r=>r.Installed!=null).SelectMany(r=>r.Installed.Labels)));
                        refresh();
                    }
                }
                await done.Task;
            }
            token.ThrowIfCancellationRequested();
            if (pick==null) throw new OperationCanceledException();
            return pick;
        }
    }
}
