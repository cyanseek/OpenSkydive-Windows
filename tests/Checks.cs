using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static int count;
        static void Assert(bool ok,string label)
        {
            if (!ok) throw new Exception("FAILED: "+label);
            Console.WriteLine("ok  "+label);
            count++;
        }
        static void Invalid(Step bad)
        {
            try { bad.Validate(true); } catch (InvalidOperationException) { Assert(true,"Reject "+bad.kind+" "+bad.text); return; }
            throw new Exception("accepted "+bad.kind);
        }
        static Step Parse(string text)
        {
            return Commands.Parse(text,false,false).Single();
        }
        static void Core()
        {
            Assert(Parse("Open Notepad").text=="notepad.exe","Open the system notepad");
            Assert(Parse("打开计算器").text=="calc.exe","Chinese app launch");
            Assert(Commands.Parse("open arbitrary.exe",false,false).Count==0,"Only launch listed apps");
            Assert(Parse("Type Hello THEN press Enter").text=="Hello THEN press Enter","Treat typed content as literal");
            Assert(Parse("输入世界").text=="世界","Unicode input");
            Assert(Parse("Circle the File").text=="file","Recognize control name");
            Assert(Parse("Show me where the legend is").text=="legend","Guidance by label");
            Assert(Parse("点击它").kind=="again","Follow-up");
            Assert(Commands.Parse("Make it a bar chart and put the legend on the right",true,false).Count==2,"Compound chart edit");
            Assert(Commands.Parse("改成柱状图，图例移到右边",true,false).Count==2,"Chinese chart edit");
            Assert(Parse("Arm sort the blocks").kind=="arm","Arm routing");
            Assert(Parse("停止").kind=="stop","Stop in Chinese");
            Invalid(new Step("shell","calc.exe"));
            Invalid(new Step("click"){x=-100});
            Invalid(new Step("key","ctrl+alt+delete"));
            Invalid(new Step("type","example\n"));
            Invalid(new Step("arm","reset"));
            Invalid(new Step("type","a\u202eb"));
            var b=new Native.Box{left=-1500,top=-500,right=-500,bottom=400};
            Assert(b.At(0,0).X==-1500 && b.At(1000,1000).Y==399,"Coordinates fit a monitor left of primary");
            Assert(b.Contains(b.At(1000,1000)) && b.RelX(-501)==1000,"Bottom-right round trip");
            Ui.Zh=false;
            var bar=Ui.Load("Bar.xaml");
            Assert(bar.FindName("Stop") is Button,"Load bar resource");
            var practice=new Practice();
            practice.Apply("bars"); practice.Apply("right");
            Assert(practice.Bars && practice.Right,"Chart updates");
            practice.Apply("reset");
            Assert(!practice.Bars && !practice.Right,"Chart reset");
            practice.Window.Close(); bar.Close();
        }

        static async Task Frame(Session host,string folder,string name)
        {
            if (String.IsNullOrEmpty(folder)) return;
            await Task.Delay(155);
            var p=host.practice.Window;
            host.Bar.UpdateLayout(); p.UpdateLayout();
            var visual=new DrawingVisual();
            var context=visual.RenderOpen();
            const int width=940, height=686;
            context.DrawRectangle(Ui.Color("#E2EAEE"),null,new Rect(0,0,width,height));
            Action<Window,double,double> draw=(w,x,y)=>{
                var brush=new VisualBrush(w) { Stretch=Stretch.Fill };
                context.DrawRectangle(brush,null,new Rect(x,y,w.ActualWidth,w.ActualHeight));
            };
            draw(host.Bar,(width-host.Bar.ActualWidth)/2,7);
            draw(p,(width-p.ActualWidth)/2,222);
            var overlay=Application.Current.Windows.Cast<Window>().FirstOrDefault(w=>w.Title=="OpenSkydive • Guide");
            if (name=="04-guide") Assert(overlay!=null,"Overlay remains while the selected window is active");
            if (overlay!=null) draw(overlay,(width-p.ActualWidth)/2,222);
            context.Close();
            var bitmap=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            Directory.CreateDirectory(folder);
            using (var f=File.Create(Path.Combine(folder,name+".png"))) encoder.Save(f);
        }
        static async Task Desktop(Session host,string folder)
        {
            host.ShowPractice();
            await Task.Delay(250);
            Assert(host.target!=null && host.target.Handle==Ui.Handle(host.practice.Window),"Select practice window");
            await Frame(host,folder,"01-start");
            var prompt=host.Get<TextBox>("Prompt");
            prompt.Text="Make it a bar chart and move the legend right";
            await Frame(host,folder,"02-prompt");
            var previous=host.Run(prompt.Text);
            prompt.Clear();
            await previous;
            Assert(host.practice.Bars && host.practice.Right,"Apply multi-step request");
            await Frame(host,folder,"03-bars");
            await host.Run("Circle dark mode");
            Assert(host.Status.Contains("Found"),"Draw topmost guide ["+host.Status+"]");
            await Frame(host,folder,"04-guide");
            await host.Run("Click it");
            Assert(host.practice.Dark,"Follow-up on selected control");
            await Frame(host,folder,"05-dark");
            await host.Run("图例放下面");
            Assert(!host.practice.Right,"Chinese steering");
            var longTask=host.Run("Make it a line chart and put the legend on the right");
            host.Stop(true); await longTask;
            Assert(host.practice.Bars && !host.practice.Right,"Stop pending steps");
            await host.Run("reset");
            var old=host.Run("Make it a bar chart and move the legend right");
            await host.Run("Turn on dark mode"); await old;
            Assert(host.practice.Dark && !host.practice.Right && !host.practice.Bars,"Replace a task while it runs");
            await host.Run("note Hello"); await host.Run("clear");
            Assert(!Application.Current.Windows.Cast<Window>().Any(w=>w.Title=="OpenSkydive • Guide"),"Clear annotation overlay");
            host.practice.Window.Close();
            Assert(host.target==null,"Forget a closed practice target");
        }
        [STAThread]
        public static int Main(string[] args)
        {
            try {
                if (args.Contains("--fixture")) return Fixture();
                if (args.Contains("--speech")) Speech();
                var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                Core();
                if (args.Contains("--desktop") || args.Contains("--render") || args.Contains("--external") || args.Contains("--arm") || args.Contains("--model")) {
                    int result=0;
                    var host=new Session(new Preferences {Speed=2},false);
                    app.MainWindow=host.Bar;
                    host.Bar.Loaded+=async (sender,e)=>{
                        try {
                            if (args.Contains("--desktop") || args.Contains("--render"))
                                await Desktop(host,args.Contains("--render") ? args[Array.IndexOf(args,"--render")+1] : null);
                            if (args.Contains("--external")) await External(host);
                            if (args.Contains("--arm")) await ArmBrowser(host);
#if VISION
                            if (args.Contains("--model")) await VisionLoop(host);
#else
                            if (args.Contains("--model")) throw new InvalidOperationException("Vision build required.");
#endif
                        } catch (Exception ex) { Console.Error.WriteLine(ex); result=1; }
                        finally { host.Bar.Close(); app.Shutdown(result); }
                    };
                    app.Run(host.Bar);
                    if (result!=0) return result;
                }
                Console.WriteLine(count+" checks passed.");
                return 0;
            } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        }
    }
}
