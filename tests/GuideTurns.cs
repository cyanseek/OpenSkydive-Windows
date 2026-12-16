#if VISION
using System;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static async Task GuideTurns(Session host,TcpListener listener,FieldInfo profile,int port)
        {
            var dark=new Step("point","dark mode");
            host.practice.Locate(dark,host.target.Bounds());
            string pair=dark.x+", "+dark.y;
            string point="{\"kind\":\"point\",\"x\":"+dark.x+",\"y\":"+dark.y+",\"text\":\"Dark mode 42\"}";
            string click="{\"kind\":\"click\",\"x\":"+dark.x+",\"y\":"+dark.y+"}";
            string done="{\"kind\":\"done\",\"text\":\"finished\"}";
            var opt=host.Get<CheckBox>("ShareGuide");
            string question="Where is dark mode? private practice question";
            int requests=0;
            bool attached=false, leaked=false, secondGoal=false;
            var server=Serve(listener,new[]{point,click,done},(i,body)=>{
                requests++;
                if (i==0) return;
                if (i==1) {
                    attached=body.Contains("Dark mode 42") && body.Contains(pair);
                    secondGoal=body.Contains("帮我打开它");
                }
                leaked|=body.Contains("private practice question") || (i>1 && body.Contains("Dark mode 42"));
            });
            var first=host.Run(question);
            await Pending(host,first);
            Assert(opt.Visibility==Visibility.Collapsed,"No prior guide on the first question");
            host.Approve(true); await first;
            Assert(host.Status.Contains("Dark mode 42") && !host.practice.Dark,"First question points without clicking");
            var follow=host.Run("帮我打开它");
            await Pending(host,follow);
            Assert(opt.IsVisible && opt.IsChecked==true && host.Get<TextBlock>("GuideSummary").Text.Contains("Dark mode 42") && requests==1,
                "Show the prior label before sharing a Chinese follow-up");
            host.Approve(true); await Pending(host,follow);
            Assert(requests==2 && attached && secondGoal && !leaked,"Send the approved reference with the new request only");
            Assert(!host.practice.Dark && !opt.IsVisible,"A follow-up click still waits for separate approval");
            host.Approve(true);
            await follow;
            Assert(server.IsCompleted && host.practice.Dark && !leaked,"The fresh image loop activates the marked control");
            await server;

            Func<Task> issueGuide=async ()=>{
                var sender=Serve(listener,new[]{point},(i,body)=>{});
                var ask=host.Run(question);
                await Pending(host,ask);
                host.Approve(true); await ask;
                Assert(sender.IsCompleted && host.Status.Contains("Dark mode 42"),"A new guide is available");
                await sender;
            };
            Func<string,Task> expectCleared=async reason=>{
                var check=host.Run("Click it");
                await Pending(host,check);
                Assert(!opt.IsVisible && !listener.Pending(),"Clear the guide on "+reason);
                host.Approve(false); await check;
            };
            await issueGuide();
            bool included=true;
            var excluded=Serve(listener,new[]{done},(i,body)=>included=body.Contains("Dark mode 42"));
            var without=host.Run("Click it");
            await Pending(host,without); opt.IsChecked=false;
            host.Approve(true); await without;
            Assert(excluded.IsCompleted && !included,"Unchecking the guide omits it from the request");
            await excluded;

            await issueGuide();
            var declined=host.Run("Click it");
            await Pending(host,declined);
            host.Approve(false); await declined;
            await expectCleared("declined sharing");
            await issueGuide();
            var temporary=new Window {Width=260, Height=120, Title="Isolated focus check", ShowInTaskbar=false};
            try {
                temporary.Show(); temporary.Activate();
                await Task.Delay(390);
                Assert(Native.GetForegroundWindow()==Ui.Handle(temporary),"An unrelated test window received focus");
            } finally { temporary.Close(); }
            host.Bar.Activate();
            await expectCleared("window switch");
            await issueGuide();
            host.Stop(true);
            await expectCleared("Stop");
            await issueGuide();
            var waiting=host.Run("Click it");
            await Pending(host,waiting);
            string title=host.practice.Window.Title;
            host.practice.Window.Title="Changed test title";
            Assert(await Task.WhenAny(waiting,Task.Delay(1500))==waiting && !opt.IsVisible && !listener.Pending(),
                "Cancel unapproved context when the title changes");
            host.practice.Window.Title=title;
            await expectCleared("title change");
            await issueGuide();
            profile.SetValue(null,new Vision.Profile("Local","other-model","",port));
            await expectCleared("model switch");
            await issueGuide();
            profile.SetValue(null,null);
            await Task.Delay(350);
            profile.SetValue(null,new Vision.Profile("Local","other-model","",port));
            await expectCleared("disconnect");
        }
    }
}
#endif
