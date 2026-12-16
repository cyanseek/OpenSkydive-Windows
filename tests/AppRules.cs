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
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int cmd);

        static void AppRules()
        {
            foreach (var sample in new[]{"打开微信","请帮我恢复微信窗口","切换到 WeChat","Open Weixin","restore WeChat"})
                Assert(Parse(sample).text==AppCatalog.WeChat,"WeChat launch · "+sample);
            foreach (var sample in new[]{"打开QQ","打开 Q Q","调出腾讯 QQ","启动扣扣","switch to QQ"})
                Assert(Parse(sample).text==AppCatalog.QQ,"QQ launch · "+sample);
            foreach (var sample in new[]{"Don't open QQ","不要打开微信","open QQ.exe","open qq --url example",
                "Open WeChat and type hello","请解释打开微信","打开微信并发送消息","show me Excel","打开cmd","open powershell"})
                Assert(Commands.Parse(sample,false,false).All(x=>x.kind!="launch"),"No launch · "+sample);
            foreach (var key in AppCatalog.Names)
                Assert(AppCatalog.Key(AppCatalog.Name(key))==key,"App name maps to its key · "+key);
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
            Assert(LocalText.Clean("窗 口 文 字 45")=="窗口文字 45","Remove OCR spacing between Chinese characters");
            Assert(LocalText.GroupQuery("查看群名") && LocalText.Candidate("测试小组（23）") &&
                LocalText.Candidate("Project (7)") && !LocalText.Candidate("12:45") &&
                !LocalText.GroupQuery("read window text"),"Possible group labels stay separate from ordinary OCR");
            Assert(!Session.LocalProgram(@"\\server\share\example.exe") && !Session.LocalProgram(@"relative.exe") &&
                !Session.LocalProgram(System.IO.Path.Combine(Environment.SystemDirectory,"cmd.exe")),
                "Other app selection excludes network shares, relative names and the command shell");
            Assert(Ui.Load("Apps.xaml").FindName("Filter") is TextBox &&
                ((TextBox)Ui.Load("Text.xaml").FindName("Result")).IsReadOnly,"Load window list and local OCR viewer");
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
                    ShowWindowAsync(w,7);
                    await Task.Delay(320);
                    host.Bar.Activate();
                    Assert(Native.IsIconic(w),"Different process is minimized");
                    var pick=host.ShowApps();
                    Window panel=null;
                    for (int i=0;i<100 && !pick.IsCompleted && panel==null;i++) {
                        await Task.Delay(75);
                        panel=host.Bar.OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.IsVisible && x.FindName("Choices")!=null);
                    }
                    Assert(panel!=null,"Open Apps in the command bar");
                    var find=(TextBox)panel.FindName("Filter");
                    find.Text="PID "+fixture.Id;
                    var list=(ListBox)panel.FindName("Choices");
                    Assert(list.Items.Count==1 && list.SelectedIndex==0 && list.Items[0].ToString().Contains("test fixture"),
                        "Local filter narrows list by process ID");
                    ((Button)panel.FindName("Use")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    await pick;
                    var frame=host.target;
                    Assert(frame!=null && frame.Handle==w && !Native.IsIconic(w),"Menu restores the selected external window");
                    host.Bar.Activate();
                    await Task.Delay(150);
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
                    await host.StartApp(new[]{"--app","QQ","--pid",fixture.Id.ToString()});
                    Assert(host.target==null && host.active==null,"A mismatched process never opens a new instance");
                    Assert(Native.Title(w)=="OpenSkydive test fixture","No changes to the fixture");
                } finally {
                    host.Stop(false);
                    if (!fixture.HasExited) { fixture.CloseMainWindow(); fixture.WaitForExit(2000); }
                }
            }
        }
    }
}
