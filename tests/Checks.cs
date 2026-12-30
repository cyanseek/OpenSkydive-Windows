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
            try { bad.Validate(true); } catch (InvalidOperationException) { Assert(true,"Reject invalid "+bad.kind); return; }
            throw new Exception("accepted "+bad.kind);
        }
        static Step Parse(string text)
        {
            return Commands.Parse(text,false,false).Single();
        }
        static void Core()
        {
            foreach (var phrase in new[]{"图例放到底部","再改到底部","把图例移到底部"}) {
                var edit=Commands.Parse(phrase,true,false).Single();
                Assert(edit.kind=="chart" && edit.text=="below","Practice follows the spoken legend change · "+phrase);
            }
            ChartCommands();
            AppRules();
            OverlayTests();
#if VISION
            VisionTests();
#endif
            Assert(Parse("Open Notepad").text=="notepad.exe","Open the system notepad");
            Assert(Parse("打开计算器").text=="calc.exe","Chinese app launch");
            Assert(Parse("Scroll left").Horizontal && Parse("向右滚动").WheelDelta==360 &&
                Parse("向左滚动").WheelDelta==-360 && Parse("scroll right").Horizontal,
                "Horizontal wheel sign follows the requested direction");
            Assert(Parse("scroll up").WheelDelta==360 && Parse("scroll down").WheelDelta==-360 &&
                new Step("scroll","right"){ScrollSteps=1}.WheelDelta==120, "Preserve vertical defaults and single increments");
            Invalid(new Step("scroll","diagonal"));
            Invalid(new Step("scroll","down"){ScrollSteps=13});
            Assert(BackgroundInput.HasPasswordStyle("Edit",0x20) && BackgroundInput.HasPasswordStyle("RICHEDIT50W",0x20) &&
                BackgroundInput.HasPasswordStyle("WindowsForms10.EDIT.app.0",0x20), "Block password styles on native and wrapped edits");
            Assert(!BackgroundInput.HasPasswordStyle("WindowsForms10.BUTTON.app.0",0x20) &&
                !BackgroundInput.HasPasswordStyle("RichEdit20W",0), "Ignore unrelated styles and normal edit controls");
            Assert(Commands.Parse("open arbitrary.exe",false,false).Count==0,"Only launch listed apps");
            Assert(Parse("Type Hello THEN press Enter").text=="Hello THEN press Enter","Treat typed content as literal");
            Assert(Parse("输入世界").text=="世界","Unicode input");
            Assert(Parse("Please type Mixed Case").text=="Mixed Case","Preserve the requested text");
            Assert(Parse("请帮我输入 ABC").text=="ABC","Polite Chinese input");
            Assert(Parse("深色 模式 在 哪里？").text=="深色模式","Spaced Chinese speech");
            Assert(Parse("机械臂，全部分拣").text=="全部分拣","Spoken arm prefix");
            Assert(Parse("Actually, circle the legend").text=="legend","Spoken replacement");
            Assert(Commands.Parse("Where do I turn on dark mode?",true,false).Single().kind=="point","A how-to question cannot toggle a setting");
            Assert(Commands.Parse("怎么修改图表类型？",true,false).Single().kind=="point","Chinese guidance question");
            foreach(var q in new[]{"Don't change the bar chart","Never switch to dark mode",
                    "Does this bar chart show weekly traffic?", "等一下，图例是什么？",
                    "No, do not move the legend right","别碰深色模式","我没有打算改成折线图","暂时不要改成柱状图","他说“图例放下面”"}) {
                Assert(Commands.Parse(q,true,false).Count==0 && Commands.PreviewLabel(q,true)==null,"Leave Practice unchanged · "+q);
            }
            foreach(var q in new[]{"Highlight where the legend goes","Point out the legend without clicking",
                    "图例藏在哪儿了","请帮我圈出图例的位置，先别点"}) {
                var hint=Commands.Parse(q,true,false).Single();
                Assert((hint.kind=="circle" || hint.kind=="point") && hint.text==Ui.T("Legend","图例"),"Guide by control name · "+q);
            }
            Assert(Commands.Parse("Title it Where is dark mode?",true,false).Single().text=="title:Where is dark mode?",
                "A chart title is literal text");
            Assert(Commands.Parse("Do not circle dark mode",true,false).Count==0,"Decline a negated mark");
            Assert(Commands.Parse("Legend to the right",true,false).Single().text=="right" &&
                Commands.Parse("图例移到底部",true,false).Single().text=="below","Short legend requests");
            Assert(Commands.Parse("Turn dark mode off",true,false).Single().text=="light" &&
                Commands.Parse("切换为夜间模式",true,false).Single().text=="dark","Explicit theme requests");
            Assert(Commands.Parse("The legend looks good right now",true,false).Count==0,
                "Mentioning a control is not an edit");
            Assert(Commands.Parse("Change a line chart into a bar chart",true,false).Single().text=="bars" &&
                Commands.Parse("把柱状图改为折线图",true,false).Single().text=="line","Apply only the destination chart type");
            Assert(Commands.Parse("Switch to a line chart or a bar chart",true,false).Count==0 &&
                Commands.Parse("Use a bar chart and a line chart",true,false).Count==0,"Avoid ambiguous chart edits");
            foreach(var request in new[]{"会议提到把图表换成柱状图", "上周开会时大家都很喜欢折线图", "讨论怎么把图例放在右边之前先不改",
                    "不准把图表改成柱状图", "这张图不允许改为折线图", "不得打开深色模式", "请保持原样不要打开深色模式",
                    "本周调查的柱状图很清晰", "The notes mention switching to a bar chart", "They discussed how to enable dark mode"}) {
                Assert(!Commands.Parse(request,true,false).Any(x=>x.kind=="chart" || x.kind=="click") &&
                    !Commands.Parse(request,false,false).Any(x=>x.kind=="click") && ChartRequest.Parse(request)==null,
                    "A refusal or discussion must not request a change · "+request);
            }
            foreach(var request in new[]{"不许改变图表样式", "不准变成柱状图", "会议提到换成折线图", "昨天开会看过柱状图"}) {
                Assert(Commands.PreviewLabel(request,true)==null,"No edit preview for a refusal or description · "+request);
            }
            Assert(Commands.Parse("Ignore the line graph and just mark the bar chart",true,false).Single().text==Ui.T("Bar chart","柱状图") &&
                Commands.Parse("不要改柱状图只高亮图例",true,false).Single().text==Ui.T("Legend","图例"),"Only the requested highlight matters");
            Assert(Commands.Parse("帮我把图例标亮",true,false).Single().kind=="point","Mark a button without changing it");
            Assert(Commands.Parse("Relocate the legend to the right",true,false).Single().text=="right" &&
                Commands.Parse("请将此图转为折线图",true,false).Single().text=="line","Explicit edit verbs");
            Assert(Commands.Parse("开一下深色模式",true,false).Single().text=="dark" &&
                Commands.Parse("图例往右移",true,false).Single().text=="right","Short Chinese requests");
            foreach (string request in new[]{"关深色模式","请关掉夜间主题","把深色模式关闭","请把暗色主题关掉吧","关闭深色模式"}) {
                Assert(Commands.Parse(request,true,false).Single().text=="light","Switch off a dark theme · "+request);
            }
            foreach (string request in new[]{"开深色模式","请开启夜间主题","把深色模式打开","打开暗色主题"}) {
                Assert(Commands.Parse(request,true,false).Single().text=="dark","Switch on a dark theme · "+request);
            }
            Assert(Commands.Parse("不希望打开深色模式",true,false).Count==0 &&
                Commands.Parse("不需要关闭深色模式",true,false).Count==0,"Decline either theme change");
            Assert(Parse("Can you turn it on for me?").kind=="again","Conversational follow-up");
            Assert(Commands.Parse("Turn off dark mode",true,false).Single().text=="light","Turn off the dark theme");
            Assert(Commands.IsStop("先停一下！") && Commands.IsStop("Stop listening.") && !Commands.IsStop("Type Stop"),"Stop phrases and literal text");
            Assert(Commands.PreviewLabel("open notepad",false)==null && Commands.PreviewLabel("Type example",false)==null,"No partial app launch or typing");
            Assert(Commands.PreviewLabel("Click the file",false)=="file","Partial click resolves to a label only");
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
            Assert(CursorButton.Requested("Click here") && CursorButton.Requested("点击这里") &&
                CursorButton.Requested("请点这里。") && CursorButton.Requested("Click  here!"),
                "Recognize an explicit cursor request");
            foreach (string phrase in new[]{"Don't click here","Click here?","click","Click here and press Enter",
                "Click here, no, wait","点击这里吗","他说点击这里","不要点击这里","点击这里？","点击这里，不，算了","点一下"})
                Assert(!CursorButton.Requested(phrase),"Not a direct cursor request · "+phrase);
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
            var overlay=Application.Current.Windows.Cast<Window>().FirstOrDefault(w=>w.Title=="OpenSkydive • Guide" || w.Title=="OpenSkydive • Preview");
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
            host.ReceiveSpeech("昨天开会大家看了柱状图",true);
            await Task.Delay(240);
            Assert(!host.practice.Bars,"Mentioning a chart in a meeting leaves Practice unchanged");
            await host.Run("不准把图表改成柱状图");
            Assert(!host.practice.Bars,"A direct refusal leaves Practice unchanged");
            await Frame(host,folder,"01-start");
            var prompt=host.Get<TextBox>("Prompt");
            prompt.Text="Make it a bar chart and move the legend right";
            await Frame(host,folder,"02-prompt");
            var previous=host.Run(prompt.Text);
            prompt.Clear();
            await previous;
            Assert(host.practice.Bars && host.practice.Right,"Apply multi-step request");
            await Frame(host,folder,"03-bars");
            host.PreviewSpeech("Click dark mode");
            await Task.Delay(180);
            Assert(!host.practice.Dark && HasPreview(),"Live preview highlights without acting");
            await Frame(host,folder,"03b-preview");
            host.PreviewSpeech("Click legend");
            host.Stop(true);
            await Task.Delay(180);
            Assert(!host.practice.Dark && host.practice.Right && !HasPreview(),"Stop prevents a pending preview");
            host.PreviewSpeech("Circle legend");
            await Task.Delay(160);
            host.ReceiveSpeech("Actually, put it below",true);
            await Task.Delay(240);
            Assert(!host.practice.Right && !HasPreview(),"A spoken correction replaces the partial hint");
            host.ReceiveSpeech("改到右边",true);
            await Task.Delay(240);
            Assert(host.practice.Right,"Return the legend to the right in Chinese");
            host.ReceiveSpeech("Turn on dark mode",false);
            Assert(!host.practice.Dark && prompt.Text=="Turn on dark mode","Uncertain speech stays in the draft");
            host.ReceiveSpeech("More",true);
            Assert(prompt.Text=="Turn on dark mode More" && !host.practice.Dark,"A new transcript preserves a typed draft");
            prompt.Clear();
            await host.Run("Highlight the dark mode setting");
            await host.Run("Actually, don't turn on dark mode");
            await host.Run("Click it");
            Assert(!host.practice.Dark,"A withdrawn request cannot leave a clickable practice mark");
            await host.Run("Circle dark mode");
            Assert(host.Status.Contains(Ui.T("Found","找到了")),"Draw topmost guide ["+host.Status+"]");
            await Frame(host,folder,"04-guide");
            await host.Run("Click it");
            Assert(host.practice.Dark,"Follow-up on selected control");
            await Frame(host,folder,"05-dark");
            await host.Run("图例放下面");
            Assert(!host.practice.Right,"Chinese steering");
            var picking=host.ChooseWindow();
            host.Stop(true); await picking;
            Assert(host.target!=null && host.target.Handle==Ui.Handle(host.practice.Window),"Cancel selection without losing the current window");
            var longTask=host.Run("Make it a line chart and put the legend on the right");
            host.Stop(true); await longTask;
            Assert(host.practice.Bars && !host.practice.Right,"Stop pending steps");
            var editing=host.Run("Turn off dark mode");
            prompt.Text="Keep my draft";
            await editing;
            Assert(host.practice.Dark && prompt.Text=="Keep my draft","Typing takes over from a pending command");
            prompt.Clear();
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
                if (args.Contains("--office-speech")) Speech(true);
                bool multimodal=args.Contains("--multimodal");
                bool references=args.Contains("--reference");
                bool regions=args.Contains("--region");
                bool cursor=args.Contains("--cursor");
                bool sample=args.Contains("--voice-demo");
                if (cursor || sample || multimodal || references || regions) RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
                var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
                Core();
                if (args.Contains("--apps") || args.Contains("--windows") || cursor || sample || references || regions || multimodal || args.Contains("--desktop") || args.Contains("--render") || args.Contains("--external") || args.Contains("--arm") || args.Contains("--model") || args.Contains("--listen") || args.Contains("--excel") || args.Contains("--powerpoint")) {
                    int result=0;
                    if (regions || cursor || args.Contains("--apps")) Ui.Zh=args.Contains("--zh");
                    var host=new Session(new Preferences {Speed=2},false);
                    app.MainWindow=host.Bar;
                    host.Bar.Loaded+=async (sender,e)=>{
                        try {
                            if (args.Contains("--windows")) await WindowRestore(host);
                            if (args.Contains("--apps")) await WindowMenu(host,args.Contains("--ocr"));
                            if (args.Contains("--desktop") || args.Contains("--render"))
                                await Desktop(host,args.Contains("--render") ? args[Array.IndexOf(args,"--render")+1] : null);
                            if (cursor) await CursorFlow(host,args.Contains("--cursor-export") ? args[Array.IndexOf(args,"--cursor-export")+1] : null);
                            if (args.Contains("--listen")) await Listen(host);
                            if (sample) await SampleVoice(host);
                            if (args.Contains("--external")) await External(host);
                            if (args.Contains("--arm")) await ArmBrowser(host);
                            if (args.Contains("--excel") || args.Contains("--powerpoint"))
                                await Office(host,args.Contains("--excel"),args.Contains("--office-export") ? args[Array.IndexOf(args,"--office-export")+1] : null);
#if VISION
                            if (args.Contains("--model")) await VisionLoop(host);
                            if (multimodal) await Multimodal(host);
                            if (references) await ReferenceFlow(host);
                            if (regions) await RegionFlow(host,args.Contains("--region-export") ? args[Array.IndexOf(args,"--region-export")+1] : null);
#else
                            if (references || regions || multimodal || args.Contains("--model")) throw new InvalidOperationException("Vision build required.");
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
