using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        // Use ordinary WPF windows so Run must use its normal UI Automation,
        // approval and input paths. Both have the same PID, title and button.
        static Window RestoreFixture(double left,Action clicked)
        {
            var button=new Button { Content="Count",Margin=new Thickness(20) };
            button.Click+=(s,e)=>clicked();
            return new Window {
                Title="Window selection test",Content=button,Width=246,Height=158,
                Left=left,Top=SystemParameters.WorkArea.Bottom-180,
                WindowStartupLocation=WindowStartupLocation.Manual
            };
        }

        // A regression that asks for an unexpected second approval must fail
        // this test rather than leave the runner waiting indefinitely.
        static async Task RestoreState(Session host,Task run,string label,bool review=false)
        {
            var watch=Stopwatch.StartNew();
            while (!run.IsCompleted && host.review==null && watch.ElapsedMilliseconds<8000)
                await Task.Delay(25);
            if (run.IsCompleted) await run;
            bool reached=review ? !run.IsCompleted && host.review!=null && host.active!=null :
                run.IsCompleted && host.review==null && host.active==null;
            Assert(reached,label+" ["+host.Status+"]");
        }

        static async Task WindowRestore(Session host)
        {
            Assert(host.active==null && host.review==null &&
                Equals(host.Get<Button>("Mode").Content,Ui.T("Local","本地")),"Start idle in Local mode");
            int hits=0, otherHits=0, restores=0;
            var area=SystemParameters.WorkArea;
            var other=RestoreFixture(area.Right-258,()=>otherHits++);
            var view=RestoreFixture(area.Left+12,()=>hits++);
            var bar=Ui.Handle(host.Bar);
            try {
                other.Show();
                view.Show();
                await Task.Delay(200);
                var w=Ui.Handle(view);
                var title=view.Title;
                int pid,otherPid;
                using (var process=Process.GetCurrentProcess())
                    Assert(Native.GetWindowThreadProcessId(w,out pid)!=0 && pid==process.Id &&
                        Ui.Handle(other)!=w && Native.GetWindowThreadProcessId(Ui.Handle(other),out otherPid)!=0 &&
                        otherPid==pid && Native.Title(w)==title && Native.Title(Ui.Handle(other))==title,
                        "Two distinct owned windows with identical titles");
                host.Select(w);
                Assert(host.target!=null && host.target.Handle==w,"Select the first window once");
                view.StateChanged+=(s,e)=>{ if (view.WindowState!=WindowState.Minimized) restores++; };
                Func<Task> focusBar=async ()=>{
                    host.Bar.Activate();
                    await Task.Delay(150);
                    Assert(Native.GetForegroundWindow()==bar,"Command bar has focus");
                };
                Func<bool> original=()=>{
                    int current;
                    return host.target!=null && host.target.Handle==w && Ui.Handle(view)==w &&
                        Native.GetWindowThreadProcessId(w,out current)!=0 && current==pid &&
                        Native.Title(w)==title && Native.IsWindowVisible(w) && !Native.IsIconic(w);
                };
                const string goal="Click Count";
                for (int i=0;i<2;i++) {
                    string state=i==0 ? "minimized" : "hidden";
                    await focusBar();
                    if (i==0) view.WindowState=WindowState.Minimized;
                    else view.Hide();
                    await Task.Delay(180);
                    Assert(i==0 ? Native.IsIconic(w) : !Native.IsWindowVisible(w),"Target is "+state);
                    var run=host.Run(goal);
                    await RestoreState(host,run,"Review the "+state+" request",true);
                    var detail=host.Get<TextBlock>("ReviewText").Text;
                    Assert(original() && hits==i && otherHits==0 && detail.Contains(title) &&
                        detail.IndexOf("Count",StringComparison.OrdinalIgnoreCase)>=0,
                        "Restore the "+state+" target and wait for a fresh approval");
                    host.Approve(true);
                    await RestoreState(host,run,"Finish the approved "+state+" request");
                    host.Approve(true);
                    await Task.Delay(160);
                    Assert(original() && hits==i+1 && otherHits==0,
                        "Exactly one click reaches the original window after "+state+" restore ["+host.Status+"]");
                }

                await focusBar();
                var pending=host.Run(goal);
                await RestoreState(host,pending,"Review a new request before minimizing",true);
                Assert(original() && hits==2 && otherHits==0,"Third request has no inherited approval");
                int before=restores;
                view.WindowState=WindowState.Minimized;
                // Let the guide timer run before a late approval.
                await Task.Delay(380);
                Assert(Native.IsIconic(w) && restores==before,"No restore while waiting for approval");
                Assert(host.target==null || host.target.Handle==w,"No fallback to a different target");
                host.Approve(true);
                await RestoreState(host,pending,"End stale approval without retrying");
                await Task.Delay(180);
                Assert(Native.IsIconic(w) && restores==before && hits==2 && otherHits==0,
                    "Late approval neither restores nor clicks");

                foreach (bool minimize in new[]{false,true}) {
                    view.WindowState=WindowState.Normal;
                    view.Title=title;
                    await focusBar();
                    host.Select(w);
                    Assert(original(),"Re-select the original window");
                    view.Title=title+" changed";
                    if (minimize) view.WindowState=WindowState.Minimized;
                    await Task.Delay(180);
                    before=restores;
                    Assert(Native.IsIconic(w)==minimize && Native.Title(w)==view.Title,
                        "Title changed after selection on a "+(minimize ? "minimized" : "visible")+" window");
                    await RestoreState(host,host.Run(goal),"Reject changed title before review");
                    await Task.Delay(180);
                    Assert((host.target==null || host.target.Handle==w) && restores==before &&
                        Native.IsIconic(w)==minimize && hits==2 && otherHits==0,
                        "Changed title blocks restoration, retargeting and input");
                }

                view.WindowState=WindowState.Normal;
                view.Title=title;
                await focusBar();
                host.Select(w);
                Assert(original(),"Re-select before closing");
                view.Close();
                await Task.Delay(150);
                int closed;
                Assert(Native.GetWindowThreadProcessId(w,out closed)==0 && Native.IsWindowVisible(Ui.Handle(other)),
                    "The original closed while its same-title sibling stayed open");
                await RestoreState(host,host.Run(goal),"Reject closed target before review");
                await Task.Delay(180);
                Assert((host.target==null || host.target.Handle==w) && hits==2 && otherHits==0,
                    "Never retarget a closed selection by name");
            } finally {
                host.Stop(false);
                if (Ui.Handle(view)!=IntPtr.Zero) view.Close();
                other.Close();
                host.Select(bar); // Selecting the bar clears the selection and its display.
            }
        }
    }
}
