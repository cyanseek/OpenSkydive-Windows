using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskPilot
{
    internal static class Ui
    {
        public static bool Zh = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
        public static string T(string en,string zh) { return Zh ? zh : en; }
        public static Window Load(string file)
        {
            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
                return (Window)XamlReader.Load(stream);
        }
        public static SolidColorBrush Color(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }
        public static IntPtr Handle(Window w) { return new WindowInteropHelper(w).Handle; }
        public static void Label(Button b,string text)
        {
            b.ToolTip=text;
            System.Windows.Automation.AutomationProperties.SetName(b,text);
        }
    }

    internal sealed class Practice
    {
        internal readonly Window Window = Ui.Load("Practice.xaml");
        internal bool Bars, Right, Dark;
        readonly Canvas canvas;
        readonly Dictionary<string,string> aliases=new Dictionary<string,string> {
            {"line chart","Line"},{"line","Line"},{"折线图","Line"},{"bar chart","Bars"},{"bars","Bars"},{"柱状图","Bars"},{"条形图","Bars"},
            {"legend","Legend"},{"图例","Legend"},{"dark mode","Theme"},{"light mode","Theme"},{"深色模式","Theme"},{"浅色模式","Theme"},
            {"reset","Reset"},{"重置","Reset"}
        };
        T Get<T>(string id) where T:FrameworkElement { return (T)Window.FindName(id); }
        internal Practice()
        {
            canvas=Get<Canvas>("Plot");
            Get<DockPanel>("Head").MouseLeftButtonDown+=(s,e)=>Window.DragMove();
            Get<Button>("Close").Click+=(s,e)=>Window.Close();
            foreach (string id in new[]{"Line","Bars","Legend","Theme","Reset"}) {
                string name=id;
                Get<Button>(id).Click+=(s,e)=> Apply(name.ToLowerInvariant());
            }
            Apply("reset");
        }
        internal bool Playing;
        internal void SampleActive(bool playing)
        {
            Playing=playing;
            var b=Get<Button>("Sample");
            b.Content=playing ? Ui.T("■  Stop demo","■  停止演示") : Ui.T("▶  Voice demo","▶  语音演示");
            Ui.Label(b,playing ? Ui.T("Stop the demo","停止演示") :
                Ui.T("Reset and try synthesized commands. Your microphone stays off.","重置图表并播放合成指令。不会打开麦克风。"));
        }
        internal void Apply(string op)
        {
            if (op=="reset") { Bars=false; Right=false; Dark=false; Get<TextBlock>("Headline").Text=Ui.T("Weekly visits","本周访问量"); }
            if (op=="bars") Bars=true;
            if (op=="line") Bars=false;
            if (op=="right") Right=true;
            if (op=="below") Right=false;
            if (op=="legend") Right=!Right;
            if (op=="dark") Dark=true;
            if (op=="light") Dark=false;
            if (op=="theme") Dark=!Dark;
            if (op.StartsWith("title:",StringComparison.Ordinal)) Get<TextBlock>("Headline").Text=op.Substring(6);
            Paint();
        }
        internal string Locate(Step command,Native.Box box)
        {
            string id;
            if (!aliases.TryGetValue(command.text.ToLowerInvariant(),out id))
                throw new InvalidOperationException(Ui.T("Try “Circle dark mode”.","试试“圈出深色模式”。"));
            var b=Get<Button>(id);
            var p=b.PointToScreen(new Point(b.ActualWidth/2,b.ActualHeight/2));
            var corner=b.PointToScreen(new Point(b.ActualWidth,b.ActualHeight));
            command.x=box.RelX(p.X); command.y=box.RelY(p.Y);
            command.x2=box.RelX(corner.X); command.y2=box.RelY(corner.Y);
            return id.ToLowerInvariant();
        }
        void Put(UIElement e,double x,double y) { Canvas.SetLeft(e,x); Canvas.SetTop(e,y); canvas.Children.Add(e); }
        void Label(string text,double x,double y,Brush color)
        {
            Put(new TextBlock {Text=text,Foreground=color,FontSize=12},x,y);
        }
        internal void Paint()
        {
            canvas.Children.Clear();
            var ink=Ui.Color(Dark ? "#F2F5FA" : "#172338");
            var soft=Ui.Color(Dark ? "#ADB8C9" : "#63758C");
            var green=Ui.Color(Dark ? "#75E9BA" : "#008B65");
            var violet=Ui.Color(Dark ? "#A69BFF" : "#7463E6");
            Window.Foreground=ink;
            Get<Border>("Paper").Background=Ui.Color(Dark ? "#192330" : "#FFFFFF");
            Get<Border>("Paper").BorderBrush=Ui.Color(Dark ? "#334155" : "#D4DFE7");
            Get<TextBlock>("Eyebrow").Foreground=green;
            Get<TextBlock>("Eyebrow").Text=Ui.T("OPENSKYDIVE    /    PRACTICE WORKSPACE","OPENSKYDIVE    /    练习窗口");
            Get<TextBlock>("Subtitle").Foreground=soft;
            Get<TextBlock>("Subtitle").Text=Ui.T("Monday to Sunday    ·    Sample data","周一至周日    ·    示例数据");
            SampleActive(Playing);
            Get<Button>("Reset").Content=Ui.T("Reset","重置");
            Get<Button>("Line").Content=Ui.T("Line chart","折线图");
            Get<Button>("Bars").Content=Ui.T("Bar chart","柱状图");
            Get<Button>("Legend").Content=Ui.T("Legend","图例") + (Right ? "   →" : "   ↓");
            Get<Button>("Theme").Content=Dark ? Ui.T("Light mode","浅色模式") : Ui.T("Dark mode","深色模式");
            foreach (string name in new[]{"Line","Bars","Legend","Theme","Reset","Sample","Close"}) {
                bool chosen=(Bars && name=="Bars") || (!Bars && name=="Line");
                var button=Get<Button>(name);
                button.Background=Ui.Color(chosen ? "#8AF5C5" : Dark ? "#2E3B4D" : "#EEF2F6");
                button.Foreground=chosen ? Ui.Color("#0F4231") : ink;
            }
            int width=Right ? 510 : 651;
            int height=Right ? 152 : 126;
            for (int i=0;i<=3;i++) {
                double y=10+height*i/3;
                Put(new Line {X2=width,Stroke=Ui.Color(Dark ? "#304053" : "#E2EAF2")},38,y);
                Label(((3-i)*200).ToString(),2,y-8,soft);
            }
            var days=Ui.Zh ? new[]{"一","二","三","四","五","六","日"} : new[]{"Mon","Tue","Wed","Thu","Fri","Sat","Sun"};
            for (int i=0;i<7;i++) Label(days[i], 38+width*(i+.5)/7-11, height+16, soft);
            int[][] data={ new[]{210,245,389,310,440,546,473}, new[]{135,181,155,260,220,315,340} };
            for (int k=0;k<2;k++) {
                Brush color=k==0 ? green : violet;
                var path=new Polyline { Stroke=color, StrokeThickness=3.3, StrokeLineJoin=PenLineJoin.Round };
                if (!Bars) Put(path,0,0);
                for (int i=0;i<7;i++) {
                    double x=38+width*(i+.5)/7;
                    double h=height*data[k][i]/600.0;
                    double y=height+10-h;
                    if (Bars) Put(new Rectangle { Width=19, Height=h, Fill=color, RadiusX=4, RadiusY=4 },x+(k==0 ? -21 : 2),y);
                    else {
                        path.Points.Add(new Point(x,y));
                        Put(new Ellipse { Width=9,Height=9,Fill=color },x-4.5,y-4.5);
                    }
                }
                double lx=Right ? 574 : 231+132*k;
                double ly=Right ? 54+33*k : 179;
                Put(new Ellipse {Width=10,Height=10,Fill=color},lx,ly);
                Label(k==0 ? Ui.T("New visitors","新访客") : Ui.T("Returning","回访用户"),lx+17,ly-4,ink);
            }
        }
    }
}
