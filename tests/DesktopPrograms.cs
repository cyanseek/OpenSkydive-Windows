using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static void ProgramRules()
        {
            bool read;
            Assert(ShortcutRules.CheckParser()==55,"Check 55 local shortcut parser cases");
            Assert(Session.AppFilter(new[]{"--zh","--app","时钟","--read"})=="时钟" &&
                Session.AppFilter(new[]{"--app","Character Map"})=="Character Map",
                "Unknown names can only prefill the application picker");
            foreach (var args in new[]{new[]{"--app","Clock","--pid","10"},new[]{"--app","Clock","--groups"},
                    new[]{"--app","clock","--app","other"},new[]{"--app","clock","--read","--read"},
                    new[]{"--app","Example","--option"},new[]{"--app",@"C:\Windows\charmap.exe"},new[]{"--app","--read"},
                    new[]{"--app","cmd"},new[]{"--app","explorer"},new[]{"--app","https://example.org"}})
                Assert(Session.AppFilter(args)==null,"Invalid names, mixed options or paths must not create app actions");
            const string clock="Microsoft.WindowsAlarms_8wekyb3d8bbwe!App";
            var row=DesktopProgram.FromPackage("时钟",clock,clock,null);
            Assert(row!=null && row.AppId==clock && row.FilePath==null && row.Verify()==null,
                "A packaged entry cannot be started by the executable path");
            Assert(row.MatchesLabel("clock") && row.MatchesLabel("闹钟") && !row.MatchesLabel("地图"),
                "Match localized labels only on the corresponding application ID");
            foreach (var id in new[]{clock+"\n",clock+" a","https://example.org","WindowsClock","shell:AppsFolder",
                "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App","Microsoft.WindowsCalculator_8wekyb3d8bbwe!App","bad!App",
                "Microsoft.WindowsAlarms_8wekyb3d8bbwe!App!App"})
                Assert(DesktopProgram.FromPackage("Sample",id,id,"")==null,"Reject invalid or reserved Store entry");
            Assert(!PackagedApp.Candidate("Clock",clock,clock,"--option") &&
                   !PackagedApp.Candidate("Clock",clock,clock+"Widgets",null) &&
                   !PackagedApp.Candidate("Test\u202EClock",clock,clock,null) &&
                   !PackagedApp.Candidate("QQ",clock,clock,null),
                   "Require a matching Shell ID, safe label and no arguments");
            Assert(LocalText.GroupQuery("帮我看一下微信群名") && LocalText.GroupQuery("查看一下 QQ 群名") &&
                !LocalText.Requested("看一下微信然后发送") && !LocalText.Requested("看一下时钟群名"),
                "Keep conversational group name requests local");
            foreach (var q in new[]{"打开应用列表","Show apps","Open the apps list"})
                Assert(DesktopProgram.Search(q,out read)=="" && !read,"Open the on-device list · "+q);
            foreach (var q in new[]{"请打开字符映射表","恢复字符映射表窗口","恢复最小化的字符映射表","打开托盘里的字符映射表",
                    "请打开一下字符映射表","把字符映射表打开","把最小化的字符映射表窗口恢复一下","打开应用 字符映射表"})
                Assert(DesktopProgram.Search(q,out read)=="字符映射表" && !read,"Prefill a desktop name · "+q);
            foreach (var q in new[]{"打开应用宝","打开 应用 宝","打开应用 应用宝","请帮我把应用宝打开","把应用宝窗口调出来",
                    "打开应用应用宝","打开一下应用宝","恢复最小化的应用宝窗口"})
                Assert(DesktopProgram.Search(q,out read)=="应用宝" && !read,"Preserve the complete app name · "+q);
            foreach (var q in new[]{"读取应用宝窗口文字","识别应用宝的窗口文字","查看一下应用宝窗口文字"})
                Assert(DesktopProgram.Search(q,out read)=="应用宝" && read,"Read the full app name · "+q);
            Assert(DesktopProgram.SearchLabel("应用宝",new[]{"珠宝","宝"})=="应用宝" &&
                DesktopProgram.SearchLabel("应用中心",new[]{"中心","应用中心"})=="应用中心" &&
                DesktopProgram.SearchLabel("应用字符映射表",new[]{"字符映射表","珠宝"})=="字符映射表" &&
                DesktopProgram.SearchLabel("应用样例",new[]{"样例二"})=="应用样例",
                "Only a full label can disambiguate an app prefix");
            foreach (var q in new[]{"Read Character Map window text","read the Character Map window text"})
                Assert(DesktopProgram.Search(q,out read)=="character map" && read,"Local search and read · "+q);
            Assert(DesktopProgram.Search("识别字符映射表的窗口文字",out read)=="字符映射表" && read &&
                LocalText.Requested("Read the calculator window text"),"Read registered and built-in app names");
            foreach (var q in new[]{"Don't open Maps","打开QQ并发消息","open cmd","open powershell","open KeePass",
                    "read a.exe window text","launch foo --profile","打开程序\n输入","open a and close b","read QQ group names",
                    "打开微信","打开计算器","输入打开字符映射表","打开陌生应用并读取窗口文字","open https://example.org",
                    "read the C:\\Apps\\program.exe window text"})
                Assert(DesktopProgram.Search(q,out read)==null && !read,"No new program action · "+q.Replace("\n"," "));
            const string path=@"C:\Example\Desk.exe";
            Assert(DesktopProgram.Candidate("Sample",path,null) && !DesktopProgram.Candidate("Sample",path,"--file") &&
                !DesktopProgram.Candidate("Sample",path," ") && !DesktopProgram.Candidate("QQ",path,null),
                "Only plain desktop app entries can be considered");
            foreach (var x in new[]{@"\\host\app.exe",@"C:\bin\a.exe:other.exe",@"C:\bin\..\app.exe",@"C:\bin\app.cmd",
                @"C:\bin\Qq.exe",@"C:\bin\Weixin.exe",@"C:\bin\powershell.exe",@"C:\bin\uninstall.exe",@"C:\bin\mshta.exe",
                @"C:\bin\regedit.exe",@"C:\bin\maintenance.exe","C:\\bin\\evil\u202e.exe","D:\\ex\nample.exe"})
                Assert(!DesktopProgram.Candidate("Sample",x,""),"Refuse a non-desktop or ambiguous shortcut");
            using (var bin=File.OpenRead(Assembly.GetExecutingAssembly().Location))
                Assert(!DesktopProgram.Gui(bin),"A console executable is not a desktop entry");
            using (var bin=new MemoryStream(new byte[200]))
                Assert(!DesktopProgram.Gui(bin),"Invalid app metadata is ignored");
            using (var bin=new MemoryStream(new byte[6]))
                Assert(!DesktopProgram.Gui(bin),"Short files are ignored");
            var names=new[]{"Character Map","Test Reader","字符映射表","字符映射表","WeChat","QQ","计算器","powershell","模拟.exe"};
            var zh=Voice.ProgramPhrases(names,true).ToArray();
            var en=Voice.ProgramPhrases(names,false).ToArray();
            Assert(zh.SequenceEqual(new[]{"打开字符映射表","打开一下字符映射表","把字符映射表打开","恢复字符映射表窗口","恢复最小化的字符映射表窗口","读取字符映射表窗口文字"}) &&
                en.Length==8 && en.Contains("open Character Map") && en.Contains("read Test Reader window text"),
                "Local speech grammar excludes built-in actions, repeated names and executable paths");
            var spoken=Voice.ProgramPhrases(new[]{"应用宝"},true).ToArray();
            Assert(spoken.Contains("打开应用宝") && spoken.Contains("读取应用宝窗口文字") &&
                !spoken.Contains("打开宝"),"Do not trim the start of a spoken name");
            foreach (string example in new[]{"恢复字符映射表窗口","把字符映射表窗口调出来","打开一下应用 字符映射表","打开应用 字符映射表","restore Character Map window","open app Character Map"})
                Assert(DesktopProgram.ExplicitApp(example) && !String.IsNullOrWhiteSpace(DesktopProgram.Search(example,out read)),
                    "An explicit app switch stays local · "+example);
            Assert(!DesktopProgram.ExplicitApp("open gripper") && !DesktopProgram.ExplicitApp("打开文件"),
                "In-app commands keep their original context");
            string gui=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"OpenSkydive.exe");
            using (var bin=File.OpenRead(gui)) Assert(DesktopProgram.Gui(bin),"Recognize a Windows GUI executable");
        }

        static async Task ClosedWindowSearch(Session host)
        {
            var selected=host.target;
            Assert(selected!=null && !selected.Identity.Same(true),"Closed target is stale");
            var again=host.Run("Read window text");
            Window panel=null;
            for (int i=0;i<100 && !again.IsCompleted && panel==null;i++) {
                await Task.Delay(75);
                panel=host.Bar.OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.IsVisible && x.FindName("Choices")!=null);
            }
            Assert(panel!=null && host.review==null && host.textView==null && host.target==null &&
                ((TextBox)panel.FindName("Filter")).Text==selected.App,
                "A new read after closing a window offers a new selection with the prior program name");
            ((Button)panel.FindName("Cancel")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await again;
            Assert(host.target==null && host.review==null && host.textView==null,
                "Cancelling after closure leaves the target unbound");
        }

        static async Task AppSearch(Session host)
        {
            // The previous window must never receive the new read or a request
            // to share a screenshot. This test can only cancel a selection.
            var prior=host.target;
            var mode=typeof(Session).GetField("model",BindingFlags.Instance|BindingFlags.NonPublic);
            bool was=(bool)mode.GetValue(host);
            try {
                mode.SetValue(host,true);
                Task read=host.Run("读取样例程序窗口文字");
                Window dialog=null;
                for (int i=0;i<120 && !read.IsCompleted && host.review==null && dialog==null;i++) {
                    await Task.Delay(60);
                    dialog=host.Bar.OwnedWindows.Cast<Window>().FirstOrDefault(x=>x.IsVisible && x.FindName("Choices")!=null);
                }
                Assert(dialog!=null && host.review==null && host.textView==null,"A named local read gets the picker in Vision");
                Assert(!((CheckBox)dialog.FindName("ReadAfter")).IsVisible,"Do not offer duplicate reads for a named request");
                var filter=(TextBox)dialog.FindName("Filter");
                var choices=(ListBox)dialog.FindName("Choices");
                Assert(filter.Text=="样例程序","Filter contains only the application name");
                filter.Text="PID "+prior.Identity.Pid;
                Assert(choices.Items.Count==1 && choices.SelectedIndex==0,"Unique test process in Apps");
                filter.Text="";
                Assert(choices.Items.Count>=2 && choices.SelectedIndex<0 && !((Button)dialog.FindName("Use")).IsEnabled,
                    "An ambiguous list never inherits the only previous match");
                host.Stop(false);
                await read;
                Assert(!dialog.IsVisible && host.target==prior && host.textView==null && host.review==null,
                    "Cancel the picker without sharing or reading the previous target");
            } finally { mode.SetValue(host,was); }
        }
    }
}
