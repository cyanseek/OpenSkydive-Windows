using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPilot
{
    // A short-lived, metadata-only description. No ranges, formulas,
    // cell contents, slide text, screenshots or Office objects are retained.
    internal sealed class OfficeChart
    {
        internal Target Window;
        internal int Kind, Legend;
        IntPtr pane;
        int id;
        string document, file, page, pageId, name;

        internal bool SameChart(OfficeChart other)
        {
            return other!=null && Window==other.Window && pane==other.pane &&
                document==other.document && file==other.file && page==other.page &&
                pageId==other.pageId && name==other.name && id==other.id;
        }

        static string Label(string value)
        {
            if (String.IsNullOrWhiteSpace(value) || value.Length>110)
                throw new InvalidOperationException(Ui.T("Use a short, explicit document and chart name.","请使用简短明确的文档名和图表名。"));
            new Step("note",value).Validate(false);
            return value;
        }

        internal string Describe(ChartRequest change)
        {
            var parts=new List<string>();
            if (change.Kind!=0 && change.Kind!=Kind)
                parts.Add(ChartRequest.ChartType(Kind)+" → "+ChartRequest.ChartType(change.Kind));
            if (change.Legend!=0 && change.Legend!=Legend)
                parts.Add(Ui.T("Legend","图例")+" · "+ChartRequest.Position(Legend)+" → "+ChartRequest.Position(change.Legend));
            if (parts.Count==0) return null;
            string app=ChartRequest.IsExcel(Window) ? "Excel" : "PowerPoint";
            return app+" · "+Label(document)+"\n"+Label(page)+" · "+Label(name)+"  #"+id+"\n"+
                String.Join("\n",parts)+"\n"+Ui.T("Only this chart. Office AutoSave may sync your edits.",
                "仅修改此图表。Office 的自动保存可能同步你的修改。");
        }

        internal static InvalidOperationException Changed()
        {
            return new InvalidOperationException(Ui.T("Chart or selection changed. Select the chart and ask again.",
                "图表或选区发生变化，请重新选中图表再试。"));
        }

        static InvalidOperationException SelectChart()
        {
            return new InvalidOperationException(Ui.T("Select one editable, embedded chart in the Office window and try again.",
                "请在 Office 窗口中选中一个可编辑的嵌入式图表后重试。"));
        }

        // Scope every COM reference to one short STA call. Bind through the
        // exact frame's child pane. Never use a global 'active' Office instance.
        sealed class Scope : IDisposable
        {
            delegate bool Visitor(IntPtr hwnd,IntPtr data);
            [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr frame,Visitor visit,IntPtr data);
            [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
            [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr hwnd,uint id,ref Guid iid,
                [MarshalAs(UnmanagedType.IDispatch)] out object result);

            readonly List<object> objects=new List<object>();
            internal dynamic Keep(object value)
            {
                if (value==null || !Marshal.IsComObject(value)) throw SelectChart();
                objects.Add(value);
                return value;
            }

            static string ClassName(IntPtr hwnd)
            {
                var b=new StringBuilder(64);
                GetClassName(hwnd,b,b.Capacity);
                return b.ToString();
            }

            internal dynamic Bind(Target selected,bool excel,out IntPtr pane)
            {
                if (ClassName(selected.Handle)!=(excel ? "XLMAIN" : "PPTFrameClass")) throw SelectChart();
                int process;
                Native.GetWindowThreadProcessId(selected.Handle,out process);
                IntPtr found=IntPtr.Zero, fallback=IntPtr.Zero;
                EnumChildWindows(selected.Handle,(child,ignored)=>{
                    int pid;
                    if (!Native.IsWindowVisible(child) || Native.GetWindowThreadProcessId(child,out pid)==0 || pid!=process) return true;
                    var name=ClassName(child);
                    if (name==(excel ? "EXCEL7" : "mdiClass")) { found=child; return false; }
                    if (!excel && name=="paneClassDC") fallback=child;
                    return true;
                },IntPtr.Zero);
                pane=found!=IntPtr.Zero ? found : fallback;
                if (pane==IntPtr.Zero) throw SelectChart();
                var dispatch=new Guid("00020400-0000-0000-C000-000000000046");
                object result;
                if (AccessibleObjectFromWindow(pane,0xFFFFFFF0,ref dispatch,out result)!=0) throw SelectChart();
                return Keep(result);
            }

            internal dynamic Read(OfficeChart info)
            {
                var selected=info.Window;
                bool excel=ChartRequest.IsExcel(selected);
                dynamic view=Bind(selected,excel,out info.pane);
                dynamic doc, chart, shape;
                if (excel) {
                    if (new IntPtr((int)view.Hwnd)!=selected.Handle) throw Changed();
                    dynamic app=Keep(view.Application);
                    dynamic current=Keep(app.ActiveWindow);
                    if (new IntPtr((int)current.Hwnd)!=selected.Handle) throw Changed();
                    dynamic sheet=Keep(view.ActiveSheet);
                    doc=Keep(sheet.Parent);
                    if ((bool)doc.ReadOnly || (bool)sheet.ProtectDrawingObjects) throw SelectChart();
                    chart=Keep(app.ActiveChart);
                    dynamic item=Keep(chart.Parent);
                    dynamic parent=Keep(item.Parent);
                    if ((string)parent.CodeName!=(string)sheet.CodeName) throw Changed();
                    dynamic range=Keep(item.ShapeRange);
                    shape=Keep(range.Item(1));
                    info.page=(string)sheet.Name;
                    info.pageId=(string)sheet.CodeName;
                } else {
                    if ((int)view.Active!=-1) throw Changed();
                    doc=Keep(view.Presentation);
                    if ((int)doc.ReadOnly!=0) throw SelectChart();
                    dynamic selection=Keep(view.Selection);
                    if ((int)selection.Type!=2) throw SelectChart();
                    dynamic shapes=Keep(selection.ShapeRange);
                    if ((int)shapes.Count!=1) throw SelectChart();
                    shape=Keep(shapes[1]);
                    if ((int)shape.HasChart!=-1) throw SelectChart();
                    dynamic slideView=Keep(view.View);
                    dynamic slide=Keep(slideView.Slide);
                    info.page=Ui.T("Slide ","幻灯片 ")+(int)slide.SlideIndex;
                    info.pageId=((int)slide.SlideID).ToString();
                    chart=Keep(shape.Chart);
                }
                info.document=(string)doc.Name;
                info.file=(string)doc.FullName;
                info.id=(int)shape.Id;
                info.name=(string)shape.Name;
                info.Kind=(int)chart.ChartType;
                if ((bool)chart.HasLegend) {
                    dynamic legend=Keep(chart.Legend);
                    info.Legend=(int)legend.Position;
                }
                return chart;
            }

            public void Dispose()
            {
                for (int i=objects.Count-1;i>=0;i--) {
                    try { Marshal.ReleaseComObject(objects[i]); }
                    catch (InvalidComObjectException) { }
                }
            }
        }

        internal static Task<OfficeChart> Inspect(Target selected,Action guard,OfficeChart approved=null,ChartRequest edit=null)
        {
            var result=new TaskCompletionSource<OfficeChart>();
            var worker=new Thread(()=>{
                bool sent=false;
                try {
                    var info=new OfficeChart { Window=selected };
                    using (var scope=new Scope()) {
                        guard();
                        dynamic chart=scope.Read(info);
                        guard();
                        if (approved!=null && edit!=null) {
                            if (!approved.SameChart(info) || info.Kind!=approved.Kind || info.Legend!=approved.Legend)
                                throw Changed();
                            if (edit.Kind!=0 && edit.Kind!=info.Kind) {
                                guard(); sent=true;
                                chart.ChartType=edit.Kind;
                                info.Kind=(int)chart.ChartType;
                                if (info.Kind!=edit.Kind) throw Changed();
                            }
                            if (edit.Legend!=0) {
                                if (!(bool)chart.HasLegend) {
                                    guard(); sent=true;
                                    chart.HasLegend=true;
                                }
                                dynamic legend=scope.Keep(chart.Legend);
                                if ((int)legend.Position!=edit.Legend) {
                                    guard(); sent=true;
                                    legend.Position=edit.Legend;
                                }
                                info.Legend=(int)legend.Position;
                                if (info.Legend!=edit.Legend) throw Changed();
                            }
                        }
                    }
                    result.TrySetResult(info);
                } catch (Exception ex) {
                    if (sent) result.TrySetException(new InvalidOperationException(Ui.T(
                        "Office interrupted the edit. Check the chart before retrying.",
                        "Office 修改中断，请先核对图表再重试。")));
                    else if (ex is OperationCanceledException) result.TrySetCanceled();
                    else result.TrySetException(ex is InvalidOperationException ? ex : SelectChart());
                }
            });
            worker.IsBackground=true;
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            return result.Task;
        }
    }
}
