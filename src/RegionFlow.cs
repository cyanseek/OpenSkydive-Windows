#if VISION
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        async void StartRegionShortcut() { await ChooseRegion(true); }

        // Take a local screenshot only at the user's explicit request.
        internal async Task ChooseRegion(bool shortcut=false)
        {
            if (!model || target==null || referenceImage!=null || active!=null || review!=null) return;
            Stop(false);
            Options.Visibility=Visibility.Collapsed;
            var selected=target;
            int generation=referenceGeneration;
            var op=new CancellationTokenSource();
            var token=op.Token;
            active=op;
            try {
                if (shortcut) {
                    for (int i=0; i<60 && (Native.Down(17) || Native.Down(82)); i++) await Task.Delay(25,token);
                    if (Native.Held || Native.Down(17) || Native.Down(82)) throw new OperationCanceledException();
                    await Task.Delay(60,token);
                }
                var provider=Vision.Status;
                if (String.IsNullOrWhiteSpace(provider)) throw new OperationCanceledException();
                await RestoreSelected(selected,token);
                var box=selected.Bounds();
                selected.CheckTitle();
                Status=T("Preparing a local preview…","正在生成本地预览…");
                await Focus(selected,box,token);
                uint input=Native.Last;
                var image=await Task.Run(()=>ScreenRegion.Snapshot(selected.Capture(box,true)),token);
                token.ThrowIfCancellationRequested();
                selected.EnsureActive(box); selected.CheckTitle();
                if (selected!=target || input!=Native.Last || generation!=referenceGeneration) throw new OperationCanceledException();
                var rect=new RegionPicker(Bar,image).Show(token);
                token.ThrowIfCancellationRequested();
                if (rect.IsEmpty || target!=selected || !box.Equals(selected.Bounds()) || provider!=Vision.Status ||
                    generation!=referenceGeneration || !model) throw new OperationCanceledException();
                selected.CheckTitle();
                var patch=ScreenRegion.Cut(image,selected,box,rect,provider);
                active=null;
                Attach(patch);
                Bar.Activate();
                Prompt.Focus();
                Status=T("Region ready. Type or press Ctrl+D to speak. Check the crop before sending.",
                         "选区已就绪。打字或按 Ctrl+D 说话，发送前请核对选区。");
            } catch (OperationCanceledException) {
                if (active==op) Status=T("Region cancelled. Nothing sent.","已取消选区，未发送。");
            } catch (Exception) {
                if (active==op) Status=T("Could not select this region. Try a smaller area in a visible window.",
                    "无法获取选区。请在可见窗口中选择较小的区域。");
            } finally {
                if (active==op) active=null;
                op.Dispose();
            }
        }

        void CheckRegion(ScreenRegion area,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (!model || area.Selected!=target || Vision.Status!=area.Provider || !target.Bounds().Equals(area.Window))
                throw new OperationCanceledException();
            target.CheckTitle();
        }

        async Task Unchanged(ScreenRegion area,CancellationToken token)
        {
            CheckRegion(area,token);
            uint input=Native.Last;
            var fresh=await Task.Run(()=>ScreenRegion.Snapshot(area.Selected.Capture(area.Window,true)),token);
            CheckRegion(area,token);
            area.Selected.EnsureActive(area.Window);
            if (input!=Native.Last || !area.Matches(fresh))
                throw new InvalidOperationException(T("The selected area changed. Select it again.",
                    "选区内容已变化，请重新框选。"));
        }

        // A region is a separate one-shot request. Never enter the full window
        // loop, include another attachment or reuse a previous guide.
        async Task RegionRequest(string goal,ReferenceImage image,CancellationToken token)
        {
            var area=image.Area;
            ForgetGuide();
            lastMark=null;
            previousGoal="";
            CheckRegion(area,token);
            await AskWindow(area.Selected,area.Window,T("Share this region once with ","仅将此选区发送一次至 ")+area.Provider+
                "\n"+image.Size+T(" pixels and your request. No other window pixels or history. A click requires separate approval.",
                " 像素及本次问题。不发送选区外的画面或历史。点击操作需另行确认。")+"\n"+goal,token,null,false,image.Preview);
            CheckRegion(area,token);
            var selected=area.Selected;
            var box=area.Window;
            await Focus(selected,box,token);
            CheckRegion(area,token);
            uint input=Native.Last;
            Status=T("Looking at the selected region · 1/1","正在查看选区 · 1/1");
            hud.Show(box,AgentHudMode.Observing,selected.App,T("Region 1/1","选区查看 1/1"),0,true);
            Step step;
            try {
                step=await Predict(goal,"",image.Png,selected,input,token,null,true);
            } finally {
                hud.Hide();
            }
            CheckRegion(area,token);
            selected.EnsureActive(box);
            if (input!=Native.Last) throw new OperationCanceledException();
            if (step==null) throw new InvalidOperationException(T("No reply for the selection.","未收到选区回复。"));
            step.Validate(true);
            if (step.kind=="done" || step.kind=="ask") { Status=step.text; return; }
            if (step.kind!="point" && step.kind!="circle" && step.kind!="click") {
                Status=T("Region mode accepts an answer, a pointer or a single approved click.",
                         "选区模式仅支持回答、指引和单次确认点击。");
                return;
            }
            var normalized=Commands.Normalize(goal);
            if (step.kind=="click" && (Commands.DeclinesPracticeAction(normalized) ||
                !System.Text.RegularExpressions.Regex.IsMatch(normalized,@"^(?:click\s+|点击|单击|点一下)"))) {
                Status=T("No click sent. Start a new region request with Click to request one.",
                    "未点击。如需点击，请重新框选并以“点击”开头。");
                return;
            }
            area.Map(step);
            await Unchanged(area,token);
            if (step.kind=="click") {
                await RequestAction(step,box,true,token,()=>Unchanged(area,token));
                Status=T("Click sent. Region cleared.","已点击，选区已清除。");
            } else {
                ink.Draw(Bar,selected,box,step,step.text);
                Status=String.IsNullOrWhiteSpace(step.text)?T("Region marked.","已在选区内标记。"):step.text;
            }
        }
    }
}
#endif
