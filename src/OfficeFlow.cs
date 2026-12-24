using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        OfficeChart legendContext;
        bool IsOffice { get { return ChartRequest.Supported(target); } }

        async Task ChangeOfficeChart(ChartRequest edit, OfficeChart previous, CancellationToken token)
        {
            var window=target;
            if (edit.RefersBack && (previous==null || previous.Window!=window)) {
                Status=T("Select a chart and say “Move the legend to the bottom”.",
                    "选中图表，试试“把图例移到底部”。");
                return;
            }
            var box=window.Bounds();
            var bar=Ui.Handle(Bar);
            Action check=()=>{
                token.ThrowIfCancellationRequested();
                var front=Native.GetForegroundWindow();
                if (front!=window.Handle && front!=bar || !window.Bounds().Equals(box))
                    throw new OperationCanceledException();
                window.CheckTitle();
            };
            var selected=await OfficeChart.Inspect(window,check);
            check();
            if (window!=target || edit.RefersBack && !selected.SameChart(previous)) throw OfficeChart.Changed();
            string detail=selected.Describe(edit);
            legendContext=edit.Legend!=0 ? selected : null;
            if (detail==null) {
                Status=T("The selected chart already matches.","选中的图表已经符合要求。");
                return;
            }

            // OpenSkydive or the chosen Office window must stay in front.
            var watch=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(95) };
            watch.Tick+=(s,e)=>{
                if (token.IsCancellationRequested) return;
                try { check(); }
                catch (OperationCanceledException) { Approve(false); }
                catch (InvalidOperationException) { Approve(false); }
            };
            watch.Start();
            hud.Show(box,AgentHudMode.Pending,window.App,T("Office chart","图表修改"));
            try { await Ask(detail,token); }
            catch {
                hud.Hide();
                // Keep a pending legend available only when the user is
                // replacing the request. Stop and explicit rejection forget it.
                if (!token.IsCancellationRequested) legendContext=null;
                throw;
            } finally { watch.Stop(); }
            legendContext=null;
            if (window!=target) { hud.Hide(); throw OfficeChart.Changed(); }
            OfficeChart changed;
            bool done=false;
            uint input=0;
            try {
                hud.Show(box,AgentHudMode.Operating,window.App,T("Office chart","图表修改"));
                await Focus(window,box,token);
                input=Native.Last;
                await Task.Delay(Delay/2,token);
                Action guard=()=>{
                    check();
                    window.EnsureActive(box);
                    if (Native.Last!=input || Native.Held) throw new OperationCanceledException();
                };
                changed=await OfficeChart.Inspect(window,guard,selected,edit);
                done=true;
            } finally {
                if (done) hud.AutoHide(650);
                else hud.Hide();
            }
            token.ThrowIfCancellationRequested();
            if (window!=target) return;
            legendContext=edit.Legend!=0 ? changed : null;
            Status=edit.Legend==ChartRequest.Bottom ? T("Chart updated. The legend is at the bottom.","已修改图表，图例在底部。") :
                edit.Legend==ChartRequest.Right ? T("Chart updated. Try “Actually, put it below”.","已修改图表。试试“再改到底部”。") :
                T("Chart updated. Try “Move the legend to the right”.","已修改图表。试试“图例放右边”。");
            if (Native.GetForegroundWindow()==window.Handle && Native.Last==input) {
                Bar.Activate(); Prompt.Focus();
            }
        }
    }
}
