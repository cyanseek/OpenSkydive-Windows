using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DeskPilot
{
    /// A click-through WPF overlay. Positions are derived from the selected HWND alone.
    internal sealed class Ink
    {
        internal Window Window;
        readonly DispatcherTimer timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(150) };
        Target owner;
        Native.Box bounds;

        public Ink()
        {
            timer.Tick+=(sender,e)=>{
                try {
                    var current=Native.GetForegroundWindow();
                    if (!owner.Bounds().Equals(bounds) ||
                        (current!=owner.Handle && current!=Ui.Handle(Application.Current.MainWindow))) Clear();
                } catch { Clear(); }
            };
        }
        public void Clear()
        {
            timer.Stop();
            if (Window!=null) Window.Close();
            Window=null;
            owner=null;
        }
        public void Draw(Window bar, Target target, Native.Box b, Step step, string label, bool preview=false)
        {
            Clear();
            owner=target;
            bounds=b;
            var scale=PresentationSource.FromVisual(bar).CompositionTarget.TransformFromDevice;
            var origin=scale.Transform(new Point(b.left,b.top));
            var size=scale.Transform(new Point(b.Width,b.Height));
            var canvas=new Canvas();
            var w=new Window {
                Title=preview ? "OpenSkydive • Preview" : "OpenSkydive • Guide", Topmost=true, ShowInTaskbar=false, ShowActivated=false,
                WindowStyle=WindowStyle.None, ResizeMode=ResizeMode.NoResize,
                AllowsTransparency=true,Background=Brushes.Transparent,IsHitTestVisible=false,
                Left=origin.X,Top=origin.Y,Width=size.X,Height=size.Y,Content=canvas
            };
            Window=w;
            w.SourceInitialized+=(s,e)=>{
                IntPtr handle=Ui.Handle(w);
                Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x20|0x08000000|0x80);
            };
            double x=size.X*step.x/1000,y=size.Y*step.y/1000;
            double radius=0;
            var accent=Ui.Color(preview ? "#8EC5FF" : step.IsAction ? "#FFC963" : "#23E5A5");
            if (step.kind!="note") {
                bool ring=step.kind=="circle";
                double rx=ring ? 61 : 16, ry=ring ? 24 : 16;
                if (ring && step.x2>step.x && step.y2>step.y) {
                    rx=Math.Min(235,Math.Max(20,(step.x2-step.x)*size.X/1000+9));
                    ry=Math.Min(96,Math.Max(15,(step.y2-step.y)*size.Y/1000+7));
                }
                radius=rx;
                foreach (bool back in new[]{true,false}) {
                    var outline=new Ellipse { Width=2*rx,Height=2*ry,Stroke=back ? Ui.Color("#98223138") : accent,StrokeThickness=back ? 6.5 : 3.5 };
                    if (preview) outline.StrokeDashArray=new DoubleCollection {10.5/outline.StrokeThickness,7.0/outline.StrokeThickness};
                    Canvas.SetLeft(outline,x-rx); Canvas.SetTop(outline,y-ry); canvas.Children.Add(outline);
                }
                if (!ring) {
                    var pointer=new Path { Data=Geometry.Parse("M0 0 L9 25 L13 16 L24 12 Z"), Fill=accent,Stroke=Ui.Color("#213442"),StrokeThickness=1.5 };
                    Canvas.SetLeft(pointer,x); Canvas.SetTop(pointer,y); canvas.Children.Add(pointer);
                }
            }
            if (step.kind=="drag") {
                canvas.Children.Add(new Line { X1=x, Y1=y, X2=size.X*step.x2/1000, Y2=size.Y*step.y2/1000, Stroke=accent, StrokeThickness=3, StrokeDashArray=new DoubleCollection {3,2} });
            }
            var tag=new Border { Background=Ui.Color("#16212B"),BorderBrush=accent, BorderThickness=new Thickness(1.5),CornerRadius=new CornerRadius(9), Padding=new Thickness(11,6,11,7),
                Child = new TextBlock { Text=label,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,FontSize=14,MaxWidth=Math.Max(20,Math.Min(288,size.X-30)), MaxHeight=96 } };
            tag.Measure(new Size(Double.PositiveInfinity,Double.PositiveInfinity));
            double offset=step.kind=="note" ? 0 : 36;
            var sizeTag=tag.DesiredSize;
            double left=x-sizeTag.Width/2, top=y+offset;
            if (top+sizeTag.Height>size.Y-16) {
                if (step.kind=="circle" && x+radius+sizeTag.Width+20<size.X) {
                    left=x+radius+12;
                    top=y-sizeTag.Height/2;
                } else top=y-sizeTag.Height-offset;
            }
            Canvas.SetLeft(tag,Math.Max(1,Math.Min(left,size.X-sizeTag.Width-1)));
            Canvas.SetTop(tag,Math.Max(1,Math.Min(top,size.Y-sizeTag.Height-1)));
            canvas.Children.Add(tag);
            w.Show();
            timer.Start();
        }
    }
}
