using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        internal CancellationTokenSource active;
        internal TaskCompletionSource<bool> review;
        string previousGoal="";

        void Submit()
        {
            string text=Prompt.Text.Trim();
            if (text.Length==0) { Prompt.Focus(); return; }
            Prompt.Clear();
            Start(text);
        }
        internal void Stop(bool message)
        {
#if VISION
            TakeReference();
#endif
            legendContext=null;
            ForgetGuide();
            CancelTask();
            voice.Dispose(); UpdateVoice();
            ink.Clear(); hud.Hide(); lastMark=null; interruptedLocal=null;
            if (message) Status=T("Stopped. Microphone off.","已停止，麦克风已关闭。");
        }
        void CancelTask()
        {
            CloseText();
            CancelChoice();
            CancelPreview();
            var current=active;
            active=null;
            if (current!=null) current.Cancel();
            Approve(false);
        }
        internal void Approve(bool yes)
        {
            var source=review;
            review=null;
            Get<Image>("ReviewImage").Source=null;
            Get<Image>("ReviewImage").Visibility=Visibility.Collapsed;
            Get<Border>("Review").Visibility=Visibility.Collapsed;
            if (source!=null) source.TrySetResult(yes);
        }
        async Task<bool> Ask(string detail,CancellationToken token,string guide=null,bool followUp=false,System.Windows.Media.ImageSource preview=null)
        {
            token.ThrowIfCancellationRequested();
            var source=new TaskCompletionSource<bool>();
            review=source;
            Get<TextBlock>("ReviewText").Text=detail;
            Get<Image>("ReviewImage").Source=preview;
            Get<Image>("ReviewImage").Visibility=preview==null ? Visibility.Collapsed : Visibility.Visible;
            var include=Get<CheckBox>("ShareGuide");
            include.Visibility=guide==null ? Visibility.Collapsed : Visibility.Visible;
            include.IsChecked=guide!=null && followUp;
            Get<TextBlock>("GuideSummary").Text=guide==null ? "" : T("Include previous guide · ","附上上次指引 · ")+guide;
            Get<Border>("Review").Visibility=Visibility.Visible;
            Status=T("Review before running. You can stop or change the request.","执行前请确认。你可以停止或改口。");
            Button("Decline").Focus();
            try {
                bool yes=await source.Task;
                token.ThrowIfCancellationRequested();
                if (!yes) throw new OperationCanceledException();
                return guide!=null && include.IsChecked==true;
            } finally {
                if (review==null || review==source) {
                    include.Visibility=Visibility.Collapsed;
                    include.IsChecked=false;
                    Get<TextBlock>("GuideSummary").Text="";
                    Get<TextBlock>("ReviewText").Text="";
                }
            }
        }
        async Task<bool> AskWindow(Target selected,Native.Box box,string detail,CancellationToken token,
            string guide=null,bool followUp=false,System.Windows.Media.ImageSource preview=null)
        {
            // A window can disappear and return before someone presses Allow.
            // Invalidate the pending request as soon as that change is observed.
            var watch=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(90) };
            watch.Tick+=(s,e)=>{
                if (token.IsCancellationRequested || review==null) return;
                try {
                    if (target!=selected || !selected.Identity.Usable || !selected.Identity.Same(true) ||
                        !box.Equals(selected.Bounds())) Approve(false);
                } catch (InvalidOperationException) { Approve(false); }
            };
            try {
                selected.CheckTitle();
                if (target!=selected || !box.Equals(selected.Bounds())) throw new OperationCanceledException();
                watch.Start();
                bool include=await Ask(detail,token,guide,followUp,preview);
                token.ThrowIfCancellationRequested();
                selected.CheckTitle();
                if (target!=selected || !selected.Identity.Usable || !box.Equals(selected.Bounds()))
                    throw new OperationCanceledException();
                return include;
            } finally { watch.Stop(); }
        }

        internal async void Start(string goal) { await Run(goal); }
        internal async Task Run(string goal)
        {
#if VISION
            var attached=TakeReference();
#endif
            var legend=legendContext;
            legendContext=null;
            var previous=pendingLocal ?? interruptedLocal ?? lastMark;
            CancelTask();
            interruptedLocal=null;
            ink.Clear();
            Options.Visibility=Visibility.Collapsed;
            previousGoal=goal;
            var task=new CancellationTokenSource();
            var token=task.Token;
            active=task;
            try {
                Status=T("Working…","正在执行…");
                string readApp;
                bool groups;
                if (LocalText.TryParse(goal,out readApp,out groups)) {
                    // A new read can offer a fresh choice if the previous
                    // window is gone. Never carry a stale approval or action over.
                    string hint=null;
                    if (readApp==null && target!=null && !target.Identity.Same(true)) {
                        var key=AppCatalog.Names.FirstOrDefault(k=>AppCatalog.Matches(k,target.App));
                        hint=target.ReopenName ?? (key==null ? target.App : AppCatalog.Name(key));
                        target=null;
                        ShowTarget();
                    }
                    if (readApp!=null || target==null) {
                        await Launch(readApp,token,0,hint);
                        token.ThrowIfCancellationRequested();
                        if (target==null) return;
                        if (readApp!=null && !AppCatalog.Matches(readApp,target.App))
                            throw new OperationCanceledException();
                    }
                    await ReadText(groups,token);
                    return;
                }
                bool localRead;
                var search=DesktopProgram.Search(goal,out localRead);
                // An explicit local read stays on this PC even with a robot
                // target or an attached screenshot.
                if (search!=null && (localRead || search.Length==0 || DesktopProgram.ExplicitApp(goal))) {
                    await Launch(null,token,0,search,offerRead:!localRead);
                    token.ThrowIfCancellationRequested();
                    if (localRead && target!=null) await ReadText(false,token);
                    return;
                }
#if VISION
                if (attached!=null && attached.Area!=null) {
                    if (Commands.IsStop(goal)) { Stop(true); return; }
                    await RegionRequest(goal,attached,token);
                    return;
                }
#endif
                if (!model && CursorButton.Requested(goal)) {
                    if (target!=null && target.Identity.Sleeping) {
                        await RestoreSelected(target,token);
                        Status=T("Restored the window. Point at a button and say “Click here” again.",
                                 "窗口已恢复。请指向按钮，再说一次“点击这里”。");
                        return;
                    }
                    await ClickHere(token);
                    return;
                }
                CheckGuide();
                var actions=Commands.Parse(goal,IsDemo,target!=null && target.Arm);
                string correction=Commands.Correction(goal);
                if (!model && IsDemo && actions.Count==0 && Commands.DeclinesPracticeAction(Commands.Normalize(correction ?? goal))) {
                    lastMark=null;
                    Status=T("Practice unchanged. Point to a control to start again.","练习图表未改动。请重新指定控件。");
                    return;
                }
                if (!model && previous!=null && actions.Count==0 && correction!=null &&
                    (previous.kind=="point" || previous.kind=="circle" || previous.kind=="click" || previous.kind=="type"))
                    actions.Add(new Step(previous.kind,correction));
                if (actions.Count==1) {
                    var first=actions[0];
                    switch(first.kind) {
                        case "stop": Stop(true); return;
                        case "clear": ForgetGuide(); lastMark=null; Status=T("Cleared.","已清除。"); return;
                        case "demo": ForgetGuide(); ShowPractice(); return;
                        case "openarm": OpenArm(); return;
                        case "launch":
                            ForgetGuide();
                            await Launch(first.text,token);
                            return;
                    }
                }
                if (!model && search!=null && actions.Count==0 && (!IsOffice || ChartRequest.Parse(goal)==null)) {
                    await Launch(null,token,0,search,offerRead:!localRead);
                    return;
                }
                if (target==null) {
                    Status=T("Press Ctrl+O to open or restore an app, or use ","按 Ctrl+O 打开或恢复应用，也可以在窗口中按 ")+Shortcut+T(" in a window.","。");
                    return;
                }
                // A new request may restore the same window. Approvals, previews,
                // captured regions and model steps never perform a restore.
                if (model || actions.Count!=0 || (IsOffice && ChartRequest.Parse(goal)!=null))
                    await RestoreSelected(target,token);
                target.CheckTitle();
                if (model) {
#if VISION
                    await ModelLoop(goal,token,attached);
#endif
                    return;
                }
                if (actions.Count==0 && IsOffice) {
                    var edit=ChartRequest.Parse(goal);
                    if (edit!=null) {
                        lastMark=null;
                        await ChangeOfficeChart(edit,legend,token);
                        return;
                    }
                }
                if (actions.Count==0) {
                    Status=T("Try Examples for local commands, or switch Local → Vision.","点击“示例”查看本地指令，或将“本地”切到“视觉”。");
                    return;
                }
                foreach (var step in actions) {
                    token.ThrowIfCancellationRequested();
                    if (step.kind=="again") {
                        if (lastMark==null || lastMark.kind=="note") throw new InvalidOperationException(T("Point to a control first.","请先指出一个控件。"));
                        step.kind="click"; step.text=lastMark.text;
                    }
                    if (IsDemo && step.kind=="chart") {
                        await Task.Delay(Delay,token);
                        practice.Apply(step.text);
                        Status=T("Updated the practice chart. Try another instruction.","图表已更新，试试继续调整。");
                        continue;
                    }
                    step.Validate(false);
                    var b=target.Bounds();
                    if (step.IsMark && step.kind!="note" || step.kind=="click") {
                        if (IsDemo) {
                            string id=practice.Locate(step,b);
                            if (step.kind=="click") {
                                await Task.Delay(Delay,token);
                                practice.Apply(id);
                                lastMark=null;
                                Status=T("Updated the practice chart.","已更新图表。");
                                continue;
                            }
                        } else {
                            var selected=target;
                            await Task.Run(()=>selected.Locate(step,b,token),token);
                            token.ThrowIfCancellationRequested();
                        }
                    }
                    step.Validate(false);
                    if (step.IsMark) {
                        lastMark=step;
                        ink.Draw(Bar,target,b,step,step.text);
                        Status=step.kind=="note" ? T("Note added. Clear removes it.","已添加备注，点“清除标注”移除。") :
                            T("Found it. Say “Click it” to continue.","找到了。可以说“点击它”继续。");
                    } else {
                        if (IsDemo) throw new InvalidOperationException(T("Try a chart command from Examples.","请试试“示例”中的图表指令。"));
                        await RequestAction(step,b,false,token);
                        lastMark=null;
                        Status=T("Action sent to ","已向目标窗口发送动作 · ")+target.App;
                    }
                }
            } catch (OperationCanceledException) {
                if (active==task) {
                    ForgetGuide();
#if VISION
                    if (attached!=null && attached.Area!=null)
                        Status=T("Stopped. Select a new region to retry.","已停止，请重新框选后再试。");
                    else
#endif
                    if (!model && CursorButton.Requested(goal))
                        Status=T("Stopped. Point again to request a click.","已停止。如需点击，请重新指向按钮。");
                    else Status=T("Stopped. Check the window, then press ↑ to retry.","已停止。检查窗口后按 ↑ 可重试。");
                }
            } catch (Exception ex) {
                if (active==task) Status=ex.GetBaseException().Message;
            } finally {
                if (active==task) { active=null; Approve(false); }
                task.Dispose();
            }
        }

        void OpenArm()
        {
            Stop(false);
            model=false;
            ShowTarget();
            string root=AppDomain.CurrentDomain.BaseDirectory;
            string[] paths={ Path.Combine(root,"arm","index.html"), Path.Combine(root,"..","docs","arm","index.html") };
            string path=paths.FirstOrDefault(File.Exists);
            if (path==null) { Status=T("Include the arm folder next to OpenSkydive.exe.","请将 arm 文件夹放在 OpenSkydive.exe 旁。"); return; }
            try {
                Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute=true });
                target=null; ShowTarget();
                Status=T("In Arm Desk, press ","在 Arm Desk 页面按 ")+Shortcut+T(", then try “Arm sort the blocks”.","，再试试“机械臂全部分拣”。");
            } catch (Exception ex) { Status=ex.Message; }
        }

        async Task Focus(Target selected, Native.Box b, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!b.Equals(selected.Bounds())) throw new OperationCanceledException();
            if (Native.GetForegroundWindow()!=selected.Handle && Native.GetForegroundWindow()!=Ui.Handle(Bar))
                throw new OperationCanceledException();
            uint input=Native.Last;
            if (Native.GetForegroundWindow()!=selected.Handle) Native.SetForegroundWindow(selected.Handle);
            await Task.Delay(140,token);
            selected.EnsureActive(b);
            if (input!=Native.Last || Native.Held) throw new OperationCanceledException();
        }
        async Task RequestAction(Step step, Native.Box box, bool viaModel, CancellationToken token, Func<Task> recheck=null)
        {
            step.Validate(viaModel);
            var selected=target;
            if (step.kind=="arm" && !selected.Arm)
                throw new InvalidOperationException(T("Select the Arm Desk browser tab first.","请先选择 Arm Desk 浏览器窗口。"));
            var title=Native.Title(selected.Handle);
            string actionLabel=ActionName(step.kind);
            string detail=selected.App+"  ·  "+title+"\n"+Describe(step);
            if (step.IsPointer || step.kind=="scroll") {
                detail+="   ("+step.x+", "+step.y+")";
                if (step.kind=="drag") detail+=" → ("+step.x2+", "+step.y2+")";
                ink.Draw(Bar,selected,box,step,actionLabel);
            }
            hud.Show(box,AgentHudMode.Pending,selected.App,actionLabel);
            if (step.IsPointer || step.kind=="scroll") {
                hud.MoveCursor(box,box.At(step.x,step.y),actionLabel,false);
            }
            bool pinned=!viaModel && recheck!=null;
            if (!viaModel && !pinned) pendingLocal=step;
            try {
                string caution=step.kind=="key" && step.text=="enter" ?
                    T("Enter may submit the form or send a message. Check the target first.","回车可能提交表单或发出消息，请先核对目标。") :
                    T("Check the destination and any side effects before allowing.","请确认目标位置和执行后果。");
                if (pinned) caution=T("Check the marked button. Moving the mouse to approve does not change the target.",
                    "请核对标记的按钮。移开鼠标去确认不会更换目标。");
                await AskWindow(selected,box,detail+"\n"+caution,token);
            } catch {
                hud.Hide();
                throw;
            } finally {
                if (pendingLocal==step) pendingLocal=null;
                if (!token.IsCancellationRequested) ink.Clear();
            }
            bool completed=false;
            try {
                hud.Show(box,AgentHudMode.Operating,selected.App,actionLabel);
                await Focus(selected,box,token);
                if (title!=Native.Title(selected.Handle)) throw new OperationCanceledException();
                uint input=Native.Last;
                await Task.Delay(Delay/2,token);
                selected.EnsureActive(box);
                if (input!=Native.Last || Native.Held) throw new OperationCanceledException();
                if (step.IsPointer || step.kind=="scroll") {
                    if (!viaModel && !pinned && step.kind=="click") {
                        var fresh = new Step("click",step.text);
                        await Task.Run(()=>selected.Locate(fresh,box,token),token);
                        token.ThrowIfCancellationRequested();
                        if (fresh.x!=step.x || fresh.y!=step.y || Native.Last!=input) throw new OperationCanceledException();
                    }
                    if (recheck!=null) {
                        await recheck();
                        token.ThrowIfCancellationRequested();
                        selected.EnsureActive(box);
                        if (input!=Native.Last || Native.Held) throw new OperationCanceledException();
                    }
                    await Native.Pointer(selected,box,step,Delay,token,pinned ? recheck : null,(pt,flash)=>hud.MoveCursor(box,pt,actionLabel,flash));
                } else if (step.kind=="arm") {
                    await Arm(selected,box,step.text,input,token);
                } else {
                    await Task.Run(()=>selected.CheckFocus(step.kind=="type",false),token);
                    token.ThrowIfCancellationRequested();
                    selected.EnsureActive(box);
                    if (input!=Native.Last || Native.Held) throw new OperationCanceledException();
                    selected.CheckTitle();
                    if (step.kind=="key") Native.Press(step.text);
                    else if (step.kind=="type") Native.TypeText(step.text);
                }
                completed=true;
            } finally {
                if (completed) hud.AutoHide(650);
                else hud.Hide();
            }
            // A user can change tabs in the same HWND while the app settles.
            uint afterAction=viaModel ? Native.Last : 0;
            await Task.Delay(160,token);
            var front=Native.GetForegroundWindow();
            if (viaModel && (Native.Last!=afterAction || front!=selected.Handle)) throw new OperationCanceledException();
            if (front==selected.Handle) {
                target=new Target(selected.Handle);
                ShowTarget();
            }
        }

        static string ActionName(string kind)
        {
            switch (kind) {
                case "type": return T("Type","输入文字");
                case "key": return T("Press","按键");
                case "scroll": return T("Scroll","滚动");
                case "click": return T("Click","点击");
                case "doubleclick": return T("Double-click","双击");
                case "rightclick": return T("Right-click","右击");
                case "drag": return T("Drag","拖动");
                case "arm": return "RoboDive Sim";
                default: return kind;
            }
        }
        static string Describe(Step step)
        {
            string text=step.text;
            if (step.kind=="scroll" && Ui.Zh) text=text=="up" ? "向上" : text=="left" ? "向左" : text=="right" ? "向右" : "向下";
            return ActionName(step.kind)+(String.IsNullOrEmpty(text) ? "" : "   "+text);
        }

        static async Task Arm(Target selected, Native.Box box,string text,uint input,CancellationToken token)
        {
            if (text.Length<1 || text.Length>160) throw new InvalidOperationException(Ui.T("Use a short arm instruction.","机械臂指令请控制在 160 个字符以内。"));
            await Task.Run(()=>{
                var edit=selected.Find("Arm Desk command",box,token,true);
                token.ThrowIfCancellationRequested();
                selected.EnsureActive(box);
                if (Native.Last!=input) throw new OperationCanceledException();
                edit.SetFocus();
            },token);
            await Task.Delay(140,token);
            await Task.Run(()=>selected.CheckFocus(true,true),token);
            token.ThrowIfCancellationRequested();
            selected.EnsureActive(box); selected.CheckTitle();
            if (Native.Last!=input || Native.Held) throw new OperationCanceledException();
            Native.Press("ctrl+a");
            Native.TypeText(text);
            uint after=Native.Last;
            await Task.Delay(130,token);
            await Task.Run(()=>selected.CheckFocus(true,true),token);
            token.ThrowIfCancellationRequested();
            selected.EnsureActive(box); selected.CheckTitle();
            if (Native.Last!=after || Native.Held) throw new OperationCanceledException();
            Native.Press("enter");
        }

#if VISION
        async Task<Step> Predict(string goal, string history, byte[] png, Target selected, uint input, CancellationToken token, byte[] example, bool region=false)
        {
            // A reply may no longer match the desktop after a manual takeover.
            using (var pending=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                var check=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(75) };
                check.Tick+=(s,e)=>{
                    if (Native.GetForegroundWindow()!=selected.Handle || Native.Last!=input) pending.Cancel();
                };
                check.Start();
                try {
                    var step=await Vision.NextAsync(goal,prefs.Instructions,history,png,pending.Token,example,region);
                    pending.Token.ThrowIfCancellationRequested();
                    return step;
                } finally { check.Stop(); }
            }
        }

        async Task ModelLoop(string goal,CancellationToken token,ReferenceImage attached)
        {
            if (String.IsNullOrWhiteSpace(Vision.Status)) { model=false; ShowTarget(); throw new InvalidOperationException(Ui.T("Configure Vision first.","请先配置视觉服务。")); }
            string provider=Vision.Status;
            var guide=priorGuide;
            bool followUp=guide!=null && Commands.Parse(goal,false,false).Any(step=>step.kind=="again");
            string extra=attached==null ? "" : T("Plus one reference image, on the first request only","另附一张参考图，仅首个请求发送")+" · "+attached.Size+"\n";
            bool include=await AskWindow(target,target.Bounds(),extra+T("Share up to 8 images of this window with ","仅本次任务，最多发送 8 张窗口图像至 ")+provider+
                "\n"+target.App+"  ·  "+target.Title+"\n"+T("Also shared: task, custom instructions and step history. Keep private data out of view. Each action needs approval.",
                "同时发送任务、自定义指令和操作历史。请移开私人信息。每个操作另行确认。"),token,
                guide==null ? null : guide.Summary,followUp,attached==null ? null : attached.Preview);
            string history="", reference="";
            CheckGuide();
            if (include) {
                if (guide!=priorGuide) throw new OperationCanceledException();
                reference=guide.History;
            }
            ForgetGuide();
            guide=null;
            for (int i=1;i<=8;i++) {
                var selected=target;
                var box=selected.Bounds();
                selected.CheckTitle();
                await Focus(selected,box,token);
                Status=T("Looking at the selected window","正在观察所选窗口")+"  ·  "+i+"/8";
                hud.Show(box,AgentHudMode.Observing,selected.App,T("Vision "+i+"/8","视觉查看 "+i+"/8"),0,true);
                Step step;
                try {
                    uint input=Native.Last;
                    var png=await Task.Run(()=>selected.Capture(box),token);
                    token.ThrowIfCancellationRequested();
                    selected.EnsureActive(box); selected.CheckTitle();
                    if (Native.Last!=input || Vision.Status!=provider) throw new OperationCanceledException();
                    step=await Predict(goal,i==1 ? reference : history,png,selected,input,token,attached==null ? null : attached.Png);
                    attached=null;
                    reference="";
                    token.ThrowIfCancellationRequested();
                    selected.EnsureActive(box); selected.CheckTitle();
                    if (Native.Last!=input) throw new OperationCanceledException();
                    if (step==null) throw new InvalidOperationException(Ui.T("No model action.","视觉模型没有返回动作。"));
                    step.Validate(true);
                    if (step.kind=="done" || step.kind=="ask") { hud.Hide(); Status=step.text; return; }
                    if (step.IsMark) {
                        hud.Hide();
                        ink.Draw(Bar,selected,box,step,step.text);
                        if (step.kind=="point" || step.kind=="circle") RememberGuide(selected,box,provider,step);
                        else Status=step.text;
                        return;
                    }
                    if (step.kind=="wait") {
                        await Task.Delay(750,token);
                        if (Native.Last!=input) throw new OperationCanceledException();
                    }
                } catch {
                    hud.Hide();
                    throw;
                }
                if (step.kind!="wait") {
                    await RequestAction(step,box,true,token);
                } else {
                    hud.Hide();
                }
                history+="\n"+i+" "+step.kind+" "+step.x+","+step.y+" "+step.text;
            }
            Status=T("Eight steps reached. Review the window before continuing.","已达到 8 步，检查窗口后可继续。");
        }
#endif
    }
}
