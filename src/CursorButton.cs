using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Threading;
using Pixel=System.Drawing.Point;

namespace DeskPilot
{
    // A local pointer request binds one named UI Automation button. Never
    // search by label or fall back to a raw screen coordinate on failure.
    internal sealed class CursorButton
    {
        readonly int[] identity;
        readonly int pid;
        readonly string name;
        readonly System.Windows.Rect bounds;

        CursorButton(int[] id,int process,string label,System.Windows.Rect rect)
        {
            identity=id; pid=process; name=label; bounds=rect;
        }
        internal string Label { get { return name; } }

        internal static bool Requested(string command)
        {
            if (String.IsNullOrWhiteSpace(command)) return false;
            return Regex.IsMatch(command.Trim().TrimEnd('.','。','!','！'),
                @"^(?:(?:please +)?click +here|(?:请 *)?点 *(?:击 *)?这 *(?:里|儿))$",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }

        internal bool Same(CursorButton other)
        {
            return other!=null && pid==other.pid && bounds==other.bounds &&
                name==other.name && identity.SequenceEqual(other.identity);
        }

        static CursorButton Read(Target window,Pixel p,Pixel mapped,CancellationToken token)
        {
            // Only query the point after checking which window owns both pixels.
            token.ThrowIfCancellationRequested();
            if (Native.IsCovered(window.Handle,p) || Native.IsCovered(window.Handle,mapped)) return null;
            var point=new System.Windows.Point(p.X,p.Y);
            var element=AutomationElement.FromPoint(point);
            for (int depth=0;depth<8 && element!=null;depth++) {
                token.ThrowIfCancellationRequested();
                var state=element.Current;
                if (state.IsPassword || !state.IsEnabled || state.IsOffscreen) return null;
                if (state.ControlType==ControlType.Button) {
                    var label=state.Name;
                    var rect=state.BoundingRectangle;
                    var id=element.GetRuntimeId();
                    if (id==null || id.Length==0 || String.IsNullOrWhiteSpace(label) || label.Length>160 ||
                        rect.IsEmpty || !rect.Contains(point) || !rect.Contains(mapped.X,mapped.Y)) return null;
                    return new CursorButton(id,state.ProcessId,label,rect);
                }
                if (state.ControlType==ControlType.Window || state.ControlType==ControlType.Edit ||
                    new IntPtr(state.NativeWindowHandle)==window.Handle) return null;
                element=TreeWalker.ControlViewWalker.GetParent(element);
            }
            return null;
        }

        internal static async Task<CursorButton> Find(Target window,Pixel p,Pixel mapped,CancellationToken token)
        {
            // A slow or unavailable accessibility provider may block its own
            // read, never the UI or the dispatch of a later request.
            var task=Task.Run(()=>{
                try { return Read(window,p,mapped,token); }
                catch (Exception) { return null; }
            },token);
            if (await Task.WhenAny(task,Task.Delay(3000,token))!=task) throw new OperationCanceledException();
            token.ThrowIfCancellationRequested();
            var button=await task;
            if (button==null) throw new InvalidOperationException(Ui.T(
                "Point at a visible, named button in the selected window. No click sent.",
                "请指向所选窗口里有名称的可见按钮。未发送点击。"));
            return button;
        }
    }

    internal sealed partial class Session
    {
        async Task ClickHere(CancellationToken token)
        {
            ForgetGuide();
            lastMark=null;
            previousGoal="";
            var window=target;
            if (window==null || model) {
                Status=T("Choose a window in Local mode first.","请先在本地模式选择窗口。");
                return;
            }
            var box=window.Bounds();
            var bar=Ui.Handle(Bar);
            window.CheckTitle();
            Pixel cursor;
            if (!Native.GetCursorPos(out cursor) || !box.Contains(cursor) ||
                Native.IsCovered(window.Handle,cursor) || Native.Held) {
                Status=T("Hover over an app button and say “Click here” or press Enter. Keep the pointer off the bar.",
                    "请把鼠标停在应用按钮上，说“点击这里”或按回车。不要指向悬浮条。");
                return;
            }
            var click=new Step("click"){x=box.RelX(cursor.X),y=box.RelY(cursor.Y)};
            var destination=box.At(click.x,click.y);
            Func<bool> current=()=>{
                var focus=Native.GetForegroundWindow();
                return !model && target==window && (focus==bar || focus==window.Handle) &&
                    window.Bounds().Equals(box) && Native.Title(window.Handle)==window.Title;
            };
            if (!current()) throw new OperationCanceledException();
            var button=await CursorButton.Find(window,cursor,destination,token);
            Pixel seen;
            if (!current() || !Native.GetCursorPos(out seen) || seen!=cursor ||
                Native.IsCovered(window.Handle,cursor)) throw new OperationCanceledException();
            click.text=button.Label;
            click.Validate(false);

            Func<Task> verify=async ()=>{
                token.ThrowIfCancellationRequested();
                if (!current()) throw new OperationCanceledException();
                var fresh=await CursorButton.Find(window,destination,destination,token);
                token.ThrowIfCancellationRequested();
                if (!current() || !button.Same(fresh))
                    throw new InvalidOperationException(T("Button changed. No click sent.","按钮已变化，未点击。"));
            };
            var watch=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(90) };
            watch.Tick+=(s,e)=>{
                if (token.IsCancellationRequested || review==null) return;
                try {
                    if (!current() || (Native.IsCovered(window.Handle,destination) && Native.IsCovered(bar,destination)))
                        Approve(false);
                }
                catch (Exception) { Approve(false); }
            };
            try {
                watch.Start();
                await RequestAction(click,box,false,token,verify);
                Status=T("One click sent to ","已发送一次点击 · ")+button.Label;
            } finally { watch.Stop(); }
        }
    }
}
