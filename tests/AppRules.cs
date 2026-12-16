using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        [DllImport("user32.dll")] static extern bool EnableWindow(IntPtr w,bool enable);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int cmd);

        static void AppRules()
        {
            ProgramRules();
            foreach (var sample in new[]{"打开微信","请帮我恢复微信窗口","把微信打开","恢复最小化的微信","打开微信的窗口","切换到 WeChat","Open Weixin","restore WeChat","restore the minimized WeChat window","把收在托盘里的微信调出来","打开应用微信"})
                Assert(Parse(sample).text==AppCatalog.WeChat,"WeChat launch · "+sample);
            foreach (var sample in new[]{"打开QQ","打开 Q Q","调出腾讯 QQ","启动扣扣","switch to QQ","打开还没启动的 QQ","open app QQ"})
                Assert(Parse(sample).text==AppCatalog.QQ,"QQ launch · "+sample);
            foreach (var sample in new[]{"Don't open QQ","不要打开微信","open QQ.exe","open qq --url example",
                "Open WeChat and type hello","请解释打开微信","打开微信并发送消息","把微信打开并提交","把别人的微信打开","打开QQ的窗口并发送","show me Excel","打开cmd","open powershell"})
                Assert(Commands.Parse(sample,false,false).All(x=>x.kind!="launch"),"No launch · "+sample);
            foreach (var key in AppCatalog.Names)
                Assert(AppCatalog.Key(AppCatalog.Name(key))==key,"App name maps to its key · "+key);
            Assert(Session.PickerPid("PID 123")==123 && Session.PickerPid("pid: 001234")==1234 &&
                Session.PickerPid("进程号：1234")==1234,"Explicit PID filters accept a complete number");
            Assert(Session.PickerPid("PID -1")==0 && Session.PickerPid("PID 0")==0 &&
                Session.PickerPid("PID 2147483648")==0,"An invalid numeric PID never becomes a name");
            Assert(Session.PickerPid("123")==null && Session.PickerPid("Editor PID 123")==null,
                "Ordinary numeric titles and application names keep text search");
            Assert(Session.StartupMatch(53,false,53,"mspaint.exe",false,1) &&
                Session.StartupMatch(53,true,111,"calc.exe",true,1),
                "A single launched process or the Calculator package can bind");
            Assert(!Session.StartupMatch(53,false,72,"mspaint.exe",false,1) &&
                !Session.StartupMatch(53,true,53,"notepad.exe",false,1) &&
                !Session.StartupMatch(53,false,53,"notepad.exe",false,2) &&
                !Session.StartupMatch(53,true,111,"calc.exe",false,1) &&
                !Session.StartupMatch(53,true,111,"calc.exe",true,2),
                "Ask when startup sees another instance, a hand-off or multiple frames");
            Assert(AppCatalog.Matches("calc.exe","CalculatorApp") && !AppCatalog.Matches("calc.exe","ApplicationFrameHost"),
                "Require a calculator identity behind a hosted window");
            Assert(AppCatalog.Matches("wechat.exe","Weixin") && AppCatalog.Matches("qq.exe","QQNT") &&
                !AppCatalog.Matches("qq.exe","QQMusic"),"Client aliases exclude similar processes");
            Assert(AppCatalog.ChatMain("Weixin","微信","Qt51514QWindowIcon",0x20000) &&
                AppCatalog.ChatMain("QQ","QQ","Chrome_WidgetWin_1",0x20000),"Recognize client frames");
            Assert(!AppCatalog.ChatMain("Weixin","微信","Qt51514WxTrayIconMessageWindowClass",0x20000) &&
                !AppCatalog.ChatMain("QQ","QQ","Chrome_WidgetWin_1",0) &&
                !AppCatalog.ChatMain("QQ","Other","Chrome_WidgetWin_1",0x20000),"Exclude helpers and unrelated captions");
            Assert(AppCatalog.Candidate(@"""C:\Apps\Weixin.exe"",0","Weixin.exe",false)==@"C:\Apps\Weixin.exe" &&
                AppCatalog.Candidate(@"C:\Apps","QQ.exe",true)==@"C:\Apps\QQ.exe","Read an icon entry or install folder");
            foreach (string path in new[]{@"QQ.exe",@"\\server\apps\QQ.exe",@"C:\bin\QQ.exe --data",
                     @"C:\bin\uninstall.exe",@"C:\bin\bad.exe:QQ.exe","C:\\bin\\QQ.exe\n--x"})
                Assert(AppCatalog.Candidate(path,"QQ.exe",false)==null,"Reject a command or non-local path");
            Assert(AppCatalog.Installed("cmd.exe")==null && WindowIdentity.Excluded("PowerShell"),"Terminal excluded");
            Assert(LocalText.Requested("读取窗口文字") && LocalText.Requested("Read visible text") &&
                LocalText.Requested("查看群名") && !LocalText.Requested("do not read window text") &&
                !LocalText.Requested("输入读取群名"),"Explicit local reading only");
            string app; bool group;
            foreach (var sample in new[]{"查看 QQ 群名","请帮我查看扣扣的群聊名称","读取腾讯 QQ 群名","打开QQ，然后查看群名",
                "Read QQ group names","Show QQ group chat names","Open QQ and then read group names"})
                Assert(LocalText.TryParse(sample,out app,out group) && app==AppCatalog.QQ && group,
                    "Read QQ groups locally · "+sample);
            foreach (var sample in new[]{"查看微信群名","识别微信的群聊名称","打开微信并查看群名","read WeChat group names","查看托盘里的微信群名","查看最小化的微信窗口的群名"})
                Assert(LocalText.TryParse(sample,out app,out group) && app==AppCatalog.WeChat && group,
                    "Read WeChat groups locally · "+sample);
            foreach (var sample in new[]{"读取计算器文字","打开计算器，读取窗口文字","Open Calculator and read window text",
                "Read Calculator text","Read text from calculator","Read the closed Calculator window text","读取最小化的计算器窗口文字"})
                Assert(LocalText.TryParse(sample,out app,out group) && app=="calc.exe" && !group,
                    "One named window · "+sample);
            foreach (var sample in new[]{"不要读取 QQ 群名","输入查看微信群名","打开微信并查看群名然后发送",
                "read text in PowerShell","打开微信并读取QQ文字","QQ.exe","打开陌生应用并读取窗口文字",
                "read QQ text and click it","open QQ and read WeChat group names","打开QQ，查看群名并复制",
                "查看计算器群名","打开Excel查看群名","查看微信\n群名","open cmd and read group names",
                "read group names from account 1","Read group names in powershell"})
                Assert(!LocalText.TryParse(sample,out app,out group) && app==null && !group,
                    "No app read · "+sample.Replace("\n"," "));
            Assert(LocalText.TryParse("Read group names",out app,out group) && app==null && group,
                "Unnamed local request keeps the selected window");
            Assert(LocalText.Clean("窗 口 文 字 45")=="窗口文字 45","Remove OCR spacing between Chinese characters");
            Assert(LocalText.GroupQuery("查看群名") && LocalText.Candidate("测试小组（23）") &&
                LocalText.Candidate("Project (7)") && !LocalText.Candidate("12:45") &&
                !LocalText.GroupQuery("read window text"),"Possible group labels stay separate from ordinary OCR");
            Assert(!Session.LocalProgram(@"\\server\share\example.exe") && !Session.LocalProgram(@"relative.exe") &&
                !Session.LocalProgram(System.IO.Path.Combine(Environment.SystemDirectory,"cmd.exe")),
                "Other app selection excludes network shares, relative names and the command shell");
            var option=(CheckBox)Ui.Load("Apps.xaml").FindName("ReadAfter");
            Assert(option.Visibility==Visibility.Collapsed && option.IsChecked==false,"Read option starts hidden and off");
            Assert(Ui.Load("Apps.xaml").FindName("Filter") is TextBox &&
                ((TextBox)Ui.Load("Text.xaml").FindName("Result")).IsReadOnly,"Load window list and local OCR viewer");
        }

        static async Task ReopenDuringRead(Session host,int pid)
        {
            var first=host.Run("Open apps");
            var panel=await AwaitApps(host,first);
            var check=(CheckBox)panel.FindName("ReadAfter");
            Assert(check.IsVisible && check.IsChecked==false,"Typed Apps command starts with a fresh choice");
            ((TextBox)panel.FindName("Filter")).Text="pid: "+pid;
            check.IsChecked=true;
            ((Button)panel.FindName("Use")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Pending(host,first);
            var next=host.ShowApps();
            panel=await AwaitApps(host,next);
            await first;
            Assert(host.review==null && host.textView==null && ((CheckBox)panel.FindName("ReadAfter")).IsChecked==false,
                "Reopening Apps cancels the old approval without requesting another read");
            ((Button)panel.FindName("Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await next;
        }

        static async Task<Window> AwaitApps(Session host,Task request)
        {
            Window panel=null;
            for (int i=0;i<100 && !request.IsCompleted && panel==null;i++) {
                await Task.Delay(75);
                panel=host.Bar.OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.IsVisible && x.FindName("Choices")!=null);
            }
            Assert(panel!=null,"Find the open Apps picker");
            return panel;
        }

        static async Task WindowMenu(Session host,bool read)
        {
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--fixture") {
                UseShellExecute=false,CreateNoWindow=true };
            using (var fixture=Process.Start(start)) {
                try {
                    for (int i=0;i<60 && fixture.MainWindowHandle==IntPtr.Zero;i++) {
                        await Task.Delay(80); fixture.Refresh();
                    }
                    var w=fixture.MainWindowHandle;
                    Assert(w!=IntPtr.Zero && Native.Title(w)=="OpenSkydive test fixture","Owned picker fixture");
                    // A modal owner is disabled, not closed. Only disable this
                    // suite's own fixture. It must block duplicate startup.
                    try {
                        EnableWindow(w,false);
                        Assert(!WindowIdentity.IsWindowEnabled(w) &&
                            WindowIdentity.List(pid:fixture.Id,includeDisabled:true).Any(x=>x.Handle==w) &&
                            !WindowIdentity.List(pid:fixture.Id).Any(x=>x.Handle==w),
                            "A blocked app is detectable when checking for duplicates");
                    } finally { EnableWindow(w,true); }
                    ShowWindowAsync(w,7);
                    await Task.Delay(320);
                    host.Bar.Activate();
                    Assert(Native.IsIconic(w),"Different process is minimized");
                    var pick=host.ShowApps();
                    Window panel=await AwaitApps(host,pick);
                    var readAfter=(CheckBox)panel.FindName("ReadAfter");
                    Assert(readAfter.IsVisible && readAfter.IsChecked==false &&
                        ((TextBlock)panel.FindName("ReadLabel")).Text.Contains(Ui.T("asks first","再确认")),
                        "Reading after opening is optional and requires its own confirmation");
                    var find=(TextBox)panel.FindName("Filter");
                    var list=(ListBox)panel.FindName("Choices");
                    find.Text="PID "+(fixture.Id/10);
                    Assert(!list.Items.Cast<object>().Any(row=>row.ToString().Contains("OpenSkydive test fixture")),
                        "A PID prefix never selects the test window");
                    find.Text="PID 9999999999999";
                    Assert(list.Items.Count==0 && !((Button)panel.FindName("Use")).IsEnabled,"An out-of-range PID leaves nothing to select");
                    find.Text="PID "+fixture.Id;
                    Assert(list.Items.Count==1 && list.SelectedIndex==0 && list.Items[0].ToString().Contains("test fixture"),
                        "Local filter narrows list by process ID");
                    ((Button)panel.FindName("Use")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await pick;
                    var frame=host.target;
                    Assert(frame!=null && frame.Handle==w && !Native.IsIconic(w),"Menu restores the selected external window");
                    Assert(host.review==null && host.textView==null,"Ordinary selection never reads");
                    await AppSearch(host);
                    host.Bar.Activate();
                    await Task.Delay(150);
                    var cancel=host.ShowApps();
                    panel=await AwaitApps(host,cancel);
                    ((CheckBox)panel.FindName("ReadAfter")).IsChecked=true;
                    ((Button)panel.FindName("Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await cancel;
                    Assert(host.target==frame && host.review==null,"Dismissing Apps keeps the original target");
                    ShowWindowAsync(w,7);
                    await Task.Delay(320);
                    Assert(Native.IsIconic(w),"Minimize before opening and reading");
                    var combined=host.ShowApps();
                    panel=await AwaitApps(host,combined);
                    readAfter=(CheckBox)panel.FindName("ReadAfter");
                    Assert(readAfter.IsChecked==false,"Cancelled read choice does not carry over");
                    ((TextBox)panel.FindName("Filter")).Text="PID "+fixture.Id;
                    readAfter.IsChecked=true;
                    Assert(host.review==null && host.textView==null && Native.IsIconic(w),"Checking the option has no side effects");
                    ((Button)panel.FindName("Use")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Pending(host,combined);
                    Assert(host.target!=null && host.target.Handle==w && !Native.IsIconic(w) && host.textView==null,
                        "Open and read restores only the chosen window before asking");
                    host.Approve(false);
                    await combined;
                    Assert(host.textView==null && host.review==null,"Declining a picker read has no output");
                    await ReopenDuringRead(host,fixture.Id);
                    host.Bar.Activate();
                    await Task.Delay(140);
                    var decline=host.Run("Read window text");
                    await Pending(host,decline);
                    host.Approve(false); await decline;
                    Assert(host.textView==null,"No OCR view after cancelling");
                    if (read) {
                        host.Bar.Activate();
                        await Task.Delay(150);
                        var ask=host.Run("读取窗口文字");
                        await Pending(host,ask);
                        Assert(host.textView==null && host.review!=null,"OCR waits for permission");
                        host.Approve(true); await ask;
                        Assert(host.textView!=null,"On-device read opens a local view");
                        var text=(TextBox)host.textView.FindName("Result");
                        Assert(text.IsReadOnly && text.Text.Length>0,"Read-only text is available");
                        ((TextBox)host.textView.FindName("Search")).Text="definitely absent in fixture";
                        Assert(text.Text=="","Filter recognized lines");
                        host.Stop(true);
                        Assert(host.textView==null && text.Text.Length==0,"Stop clears the result");
                    }
                    await host.StartApp(new[]{"--app","QQ","--pid",fixture.Id.ToString(),"--groups"});
                    Assert(host.review==null && host.textView==null && host.target==null,
                        "A failed group lookup never reads the last window");
                    await host.StartApp(new[]{"--app","QQ","--pid",fixture.Id.ToString()});
                    Assert(host.target==null && host.active==null,"A mismatched process never opens a new instance");
                    var chooseForRead=host.Run("Read window text");
                    panel=await AwaitApps(host,chooseForRead);
                    Assert(host.review==null,"Unbound read opens the picker before approval");
                    Assert(!((CheckBox)panel.FindName("ReadAfter")).IsVisible,"An explicit read has no second read option");
                    ((TextBox)panel.FindName("Filter")).Text="PID "+fixture.Id;
                    Assert(((ListBox)panel.FindName("Choices")).Items.Count==1,"Only the test fixture matches");
                    ((Button)panel.FindName("Use")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await Pending(host,chooseForRead);
                    Assert(host.target!=null && host.target.Handle==w && host.textView==null,
                        "Bind a specific window before reviewing a single read");
                    host.Approve(false);
                    await chooseForRead;
                    Assert(host.review==null && host.textView==null,"Decline one-step local read");
                    Assert(Native.Title(w)=="OpenSkydive test fixture","No changes to the fixture");
                    fixture.CloseMainWindow();
                    Assert(await Task.Run(()=>fixture.WaitForExit(2500)),"Close the owned target");
                    await ClosedWindowSearch(host);
                } finally {
                    host.Stop(false);
                    if (!fixture.HasExited) { fixture.CloseMainWindow(); fixture.WaitForExit(2000); }
                }
            }
        }
    }
}
