using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static void ChartCommands()
        {
            foreach (var q in new[]{"Make it a column chart and move the legend to the right",
                    "请帮我把图表改成柱状图，图例放右边","改成柱状图图例放右边"}) {
                var edit=ChartRequest.Parse(q);
                Assert(edit!=null && edit.Kind==51 && edit.Legend==-4152 && !edit.RefersBack,"Chart and legend · "+q);
            }
            Assert(ChartRequest.Parse("Make it a bar chart").Kind==57 &&
                   ChartRequest.Parse("切换成折线图").Kind==4,"Distinguish horizontal bars, columns and a line");
            foreach (var q in new[]{"Actually, put it below","再改到底部","改到下面"}) {
                var edit=ChartRequest.Parse(q);
                Assert(edit!=null && edit.Legend==-4107 && edit.RefersBack,"Require legend context · "+q);
            }
            foreach(var q in new[]{"Where is the bar chart?", "Don't make it a column chart", "怎样改成柱状图", "改成柱状图然后保存",
                    "图例放右边，图例放下面","move the legend to the bottom and send it","type make it a column chart"})
                Assert(ChartRequest.Parse(q)==null,"Avoid unintended Office edits · "+q);
            Invalid(new Step("office","chart"));
        }

        static async Task WaitOffice(Session host,bool review)
        {
            var watch=Stopwatch.StartNew();
            while ((review ? host.review==null : host.active!=null) && watch.ElapsedMilliseconds<6500)
                await Task.Delay(35);
            Assert(review ? host.review!=null : host.active==null,"Voice request settled ["+host.Status+"]");
        }

        static async Task BackToOffice(Session host)
        {
            host.Bar.Activate();
            for (int i=0;i<12;i++) {
                await Task.Delay(150);
                var front=Native.GetForegroundWindow();
                if (front==Ui.Handle(host.Bar) || front==host.target.Handle) return;
            }
            throw new InvalidOperationException("Office fixture lost foreground focus. Try again in an idle session.");
        }

        static void ExportChart(dynamic doc,dynamic chart,bool excel,string folder,string suffix)
        {
            if (folder==null) return;
            var path=Path.GetFullPath(Path.Combine(folder,(excel ? "excel" : "powerpoint")+"-"+suffix+".png"));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path)) throw new IOException("Choose an empty export directory.");
            if (excel) chart.Export(path,"PNG");
            else doc.Slides[1].Export(path,"PNG",1280,720);
            Assert(File.Exists(path) && new FileInfo(path).Length>2000,"Native chart export · "+Path.GetFileName(path));
        }

        // Explicit opt-in only. No existing Office instance or file is opened.
        // All assertions use the blank document created by this fixture.
        static async Task Office(Session host,bool excel,string folder)
        {
            var started=DateTime.Now.AddSeconds(-1);
            if (new[]{"EXCEL","POWERPNT"}.Any(n=>Process.GetProcessesByName(n).Any()))
                throw new InvalidOperationException("Office already running. Skipping this isolated fixture.");
            string appId=excel ? "Excel.Application" : "PowerPoint.Application";
            dynamic app=Activator.CreateInstance(Type.GetTypeFromProgID(appId,true));
            dynamic doc=null;
            try {
                dynamic first,other;
                if (excel) {
                    if (app.Workbooks.Count!=0 || app.ProtectedViewWindows.Count!=0) throw new InvalidOperationException("Excel is busy.");
                    doc=app.Workbooks.Add(-4167);
                    app.Visible=true;
                    dynamic sheet=doc.Worksheets[1];
                    sheet.Range["A1","C5"].Value2=new object[,] {
                        {"Quarter","Orchid","Cedar"},{"Q1",28,19},{"Q2",36,21},{"Q3",39,34},{"Q4",48,41}
                    };
                    first=sheet.ChartObjects().Add(40,50,780,390);
                    other=sheet.ChartObjects().Add(40,480,340,170);
                    foreach(dynamic item in new object[]{first,other}) {
                        item.Chart.SetSourceData(sheet.Range["A1","C5"],2);
                        item.Chart.ChartType=4;
                        item.Chart.HasTitle=true;
                        item.Chart.ChartTitle.Text="Quarterly visits (thousands)";
                    }
                } else {
                    if (app.Presentations.Count!=0 || app.ProtectedViewWindows.Count!=0) throw new InvalidOperationException("PowerPoint is busy.");
                    doc=app.Presentations.Add(-1);
                    dynamic slide=doc.Slides.Add(1,12);
                    await Task.Delay(350);
                    first=slide.Shapes.AddChart2(-1,4,52,44,(float)doc.PageSetup.SlideWidth-104,(float)doc.PageSetup.SlideHeight-88,0);
                    await Task.Delay(350);
                    other=first.Duplicate()[1];
                    other.Left=(float)doc.PageSetup.SlideWidth+42;
                    doc.Windows[1].Activate();
                }
                doc.Windows[1].Activate();
                first.Name="Quarterly comparison";
                other.Name="Control chart";
                dynamic chart=first.Chart;
                chart.HasLegend=true;
                chart.Legend.Position=-4160;
                other.Chart.HasLegend=true;
                other.Chart.Legend.Position=-4160;
                Action main=()=>{ if (excel) first.Activate(); else first.Select(); };
                Action second=()=>{ if (excel) other.Activate(); else other.Select(); };
                main();
                await Task.Delay(850);
                var appProcess=Process.GetProcessesByName(excel?"EXCEL":"POWERPNT")
                    .Single(p=>p.StartTime>=started && p.MainWindowHandle!=IntPtr.Zero);
                var ownedWindow=excel ? new IntPtr((int)doc.Windows[1].Hwnd) : appProcess.MainWindowHandle;
                int pid;
                if (Native.GetWindowThreadProcessId(ownedWindow,out pid)==0 || pid!=appProcess.Id)
                    throw new InvalidOperationException("The new fixture has no matching window.");
                host.Select(ownedWindow);
                await BackToOffice(host);
                Assert(ChartRequest.Supported(host.target),"Selected fresh "+appId+" frame");
                Func<bool> unchanged=()=>chart.ChartType==4 && chart.Legend.Position==-4160 &&
                    other.Chart.ChartType==4 && other.Chart.Legend.Position==-4160;
                Func<string> details=()=>host.Get<TextBlock>("ReviewText").Text;
                Action approve=()=>{
                    // Even when testing a changed selection, never approve a
                    // proposal originating in some other document or chart.
                    if (host.review==null || host.target==null || host.target.Handle!=ownedWindow ||
                        (excel ? app.Workbooks.Count!=1 : app.Presentations.Count!=1) ||
                        !Object.ReferenceEquals((object)doc,(object)(excel ? app.ActiveWorkbook : app.ActivePresentation)) ||
                        (excel ? new IntPtr((int)app.ActiveWindow.Hwnd)!=ownedWindow :
                         !Object.ReferenceEquals((object)doc.Windows[1],(object)app.ActiveWindow)) ||
                        !details().Contains("Quarterly comparison") || !String.IsNullOrEmpty((string)doc.Path))
                        throw new InvalidOperationException("Approval is restricted to the unsaved test fixture.");
                    host.Approve(true);
                };
                const string command="把图表改成柱状图，图例放右边";
                ExportChart(doc,chart,excel,folder,"before");
                if (excel) doc.Worksheets[1].Range["A1"].Select();
                else doc.Windows[1].Selection.Unselect();
                var empty=host.Run(command);
                Assert(await Task.WhenAny(empty,Task.Delay(5000))==empty && host.review==null &&
                    host.Status.Contains("Select one") && unchanged(),"An unselected chart cannot be edited ["+host.Status+"]");
                main(); await BackToOffice(host);
                var decline=host.Run(command);
                await Pending(host,decline);
                Assert(details().Contains("Quarterly comparison") && details().Contains("Clustered column") &&
                    details().Contains("Right") && unchanged(),"Review identifies chart and both proposed changes");
                host.Approve(false); await decline;
                Assert(unchanged(),"Declining preserves both charts");
                var revise=host.Run(command);
                await Pending(host,revise);
                host.PreviewSpeech("再改到底部");
                await revise;
                Assert(host.review==null && unchanged(),"An interim chart correction can stop a review but never edit");
                var replacement=host.Run("Actually, put it below");
                await Pending(host,replacement);
                Assert(details().Contains("Bottom") && !details().Contains("Clustered column") && unchanged(),
                    "A correction replaces a pending edit without running it");
                host.Stop(true); await replacement;
                Assert(unchanged(),"Stop cancels both requests");

                var stale=host.Run(command);
                await Pending(host,stale); second();
                approve(); await stale;
                Assert(unchanged(),"A different selection blocks the approved edit ["+host.Status+"]");
                main(); await BackToOffice(host);
                var switched=host.Run(command);
                await Pending(host,switched);
                dynamic temporary=excel ? app.Workbooks.Add(-4167) : app.Presentations.Add(-1);
                try {
                    temporary.Windows[1].Activate();
                    Assert(Native.GetForegroundWindow()!=host.target.Handle && Native.GetForegroundWindow()!=Ui.Handle(host.Bar),
                        "Another temporary Office document is in front");
                    await Task.Delay(460);
                    Assert(switched.IsCompleted && host.review==null && unchanged(),
                        "Leaving the target and bar cancels a pending approval ["+host.Status+"]");
                } finally {
                    if (excel) temporary.Close(false);
                    else { temporary.Saved=-1; temporary.Close(); }
                }
                doc.Windows[1].Activate(); main(); await BackToOffice(host);
                var edited=host.Run(command);
                await Pending(host,edited); chart.Legend.Position=-4131;
                approve(); await edited;
                Assert(chart.ChartType==4 && chart.Legend.Position==-4131,"A manual chart edit invalidates the proposal");
                chart.Legend.Position=-4160;
                main(); await BackToOffice(host);
                var stop=host.Run(command);
                await Pending(host,stop); approve(); host.Stop(true); await stop;
                Assert(unchanged(),"Stop during focus transfer prevents changes");
                await BackToOffice(host);
                var apply=host.Run(command);
                await Pending(host,apply); approve(); await apply;
                Assert(chart.ChartType==51 && chart.Legend.Position==-4152,"Real column chart and legend on right ["+host.Status+"]");
                await Task.Delay(160);
                ExportChart(doc,chart,excel,folder,"right");
                host.ReceiveSpeech("再改到底部",true);
                await WaitOffice(host,true);
                Assert(details().Contains("Bottom") && chart.Legend.Position==-4152,"A spoken amendment still requires approval");
                approve();
                await WaitOffice(host,false);
                Assert(chart.ChartType==51 && chart.Legend.Position==-4107,"Confirmed follow-up moves just the legend");
                await Task.Delay(180);
                ExportChart(doc,chart,excel,folder,"bottom");
                second(); await BackToOffice(host);
                var detached=host.Run("Actually, put it on the right");
                if (await Task.WhenAny(detached,Task.Delay(5000))!=detached) host.Stop(true);
                await detached;
                Assert(host.Status.Contains("selection changed") && other.Chart.ChartType==4 && other.Chart.Legend.Position==-4160,
                    "A follow-up never switches charts ["+host.Status+"]");
                main(); await BackToOffice(host);
                chart.HasLegend=false;
                var hidden=host.Run("Put the legend on the right");
                await Pending(host,hidden);
                Assert(details().Contains("Hidden") && !(bool)chart.HasLegend,"Restoring a hidden legend requires approval");
                approve(); await hidden;
                Assert((bool)chart.HasLegend && chart.Legend.Position==-4152,"Restore the selected chart's legend");
                Assert(String.IsNullOrEmpty((string)doc.Path),"The temporary document remains unsaved");
            } finally {
                host.Stop(false);
                if (doc!=null) {
                    if (excel) {
                        doc.Close(false);
                        if (app.Workbooks.Count==0 && app.ProtectedViewWindows.Count==0) app.Quit();
                    } else {
                        doc.Saved=-1;
                        doc.Close();
                        if (app.Presentations.Count==0 && app.ProtectedViewWindows.Count==0) app.Quit();
                    }
                }
            }
        }
    }
}
