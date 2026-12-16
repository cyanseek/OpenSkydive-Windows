#if VISION
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace DeskPilot
{
    // Only the isolated pixels go into ReferenceImage. The source bitmap is
    // never attached, resized or passed to a provider.
    internal sealed class ScreenRegion
    {
        internal readonly Target Selected;
        internal readonly Native.Box Window;
        internal readonly Int32Rect Pixels;
        readonly byte[] digest;
        internal readonly string Provider;

        ScreenRegion(Target target,Native.Box box,Int32Rect rect,byte[] hash,string provider)
        {
            Selected=target; Window=box; Pixels=rect; digest=hash; Provider=provider;
        }
        internal static BitmapSource Snapshot(byte[] png)
        {
            using (var stream=new MemoryStream(png,false)) {
                var image=new PngBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                var frame=new FormatConvertedBitmap(image.Frames[0],PixelFormats.Bgra32,null,0);
                frame.Freeze();
                return frame;
            }
        }
        internal static Int32Rect Inside(Point a,Point b,int width,int height)
        {
            // Round inwards so an edge partially outside the selection is not shared.
            int x=(int)Math.Ceiling(Math.Max(0,Math.Min(a.X,b.X)));
            int y=(int)Math.Ceiling(Math.Max(0,Math.Min(a.Y,b.Y)));
            int right=(int)Math.Floor(Math.Min(width,Math.Max(a.X,b.X)));
            int bottom=(int)Math.Floor(Math.Min(height,Math.Max(a.Y,b.Y)));
            if (right-x<8 || bottom-y<8) return Int32Rect.Empty;
            return new Int32Rect(x,y,right-x,bottom-y);
        }
        static byte[] Extract(BitmapSource image,Native.Box box,Int32Rect crop)
        {
            if (image.Format!=PixelFormats.Bgra32 || image.PixelWidth!=box.Width || image.PixelHeight!=box.Height ||
                crop.Width<8 || crop.Height<8 || crop.X<0 || crop.Y<0 ||
                crop.Width>box.Width-crop.X || crop.Height>box.Height-crop.Y ||
                (long)box.Width*box.Height>24000000) throw new InvalidDataException();
            var pixels=new byte[checked(crop.Width*crop.Height*4)];
            image.CopyPixels(crop,pixels,4*crop.Width,0);
            return pixels;
        }
        internal static ReferenceImage Cut(BitmapSource image,Target target,Native.Box box,Int32Rect crop,string provider)
        {
            byte[] raw=Extract(image,box,crop);
            using (var sha=SHA256.Create()) {
                var area=new ScreenRegion(target,box,crop,sha.ComputeHash(raw),provider);
                var isolated=BitmapSource.Create(crop.Width,crop.Height,96,96,PixelFormats.Bgra32,null,raw,crop.Width*4);
                isolated.Freeze();
                return ReferenceImage.Render(isolated,1,area);
            }
        }
        internal bool Matches(BitmapSource image)
        {
            using (var sha=SHA256.Create())
                return digest.SequenceEqual(sha.ComputeHash(Extract(image,Window,Pixels)));
        }
        internal void Map(Step step)
        {
            step.Validate(true);
            if (step.kind!="click" && step.kind!="point" && step.kind!="circle") throw new InvalidOperationException();
            // The input dispatcher uses a 1001-position grid. Constrain rounding
            // to grid points whose dispatched pixels are entirely inside the crop.
            if (step.kind=="circle" && step.x2>step.x && step.y2>step.y) {
                step.x2=Axis(step.x2,Pixels.X,Pixels.Width,Window.Width);
                step.y2=Axis(step.y2,Pixels.Y,Pixels.Height,Window.Height);
            } else step.x2=step.y2=0;
            step.x=Axis(step.x,Pixels.X,Pixels.Width,Window.Width);
            step.y=Axis(step.y,Pixels.Y,Pixels.Height,Window.Height);
        }
        internal static int Axis(int value,int start,int length,int span)
        {
            if (value<0 || value>1000 || start<0 || length<1 || span<2 || span>16384 || start>span-length)
                throw new InvalidDataException();
            int low=(start*1000+span-2)/(span-1);
            int high=Math.Min(1000,((start+length)*1000-1)/(span-1));
            if (low>high) throw new InvalidOperationException(Ui.T("Select a larger area.","请框选更大的区域。"));
            int nearest=(int)Math.Round((start*1000.0+(length-1)*value)/(span-1));
            return Math.Max(low,Math.Min(high,nearest));
        }
    }

    internal sealed class RegionPicker
    {
        readonly Window dialog=Ui.Load("Region.xaml");
        readonly Grid surface;
        readonly Button accept;
        readonly Rectangle outline;
        readonly System.Windows.Shapes.Path shade;
        readonly TextBlock size;
        readonly int width,height;
        Point origin;
        Int32Rect chosen;
        T Find<T>(string name) { return (T)dialog.FindName(name); }
        internal RegionPicker(Window owner,BitmapSource image)
        {
            dialog.Owner=owner;
            dialog.Title=Ui.T("OpenSkydive · Select a region","OpenSkydive · 框选区域");
            dialog.Width=Math.Min(SystemParameters.WorkArea.Width*.94,1080);
            dialog.Height=Math.Min(SystemParameters.WorkArea.Height*.91,800);
            dialog.MinWidth=Math.Min(460,dialog.Width);
            dialog.MinHeight=Math.Min(320,dialog.Height);
            surface=Find<Grid>("Surface");
            accept=Find<Button>("Use");
            outline=Find<Rectangle>("Outline");
            shade=Find<System.Windows.Shapes.Path>("Shade");
            size=Find<TextBlock>("Dimensions");
            surface.Width=width=image.PixelWidth; surface.Height=height=image.PixelHeight;
            Find<Image>("Snapshot").Source=image;
            Find<TextBlock>("Heading").Text=Ui.T("Drag around what you want to share","拖动鼠标，框选想分享的区域");
            Find<TextBlock>("Explanation").Text=Ui.T(
                "Local preview. Only your selection and your question can be shared, after approval.",
                "这张预览只在本机显示。之后确认发送时，仅分享选区图片和你的问题。");
            size.Text=Ui.T("Esc cancels","按 Esc 取消");
            accept.Content=Ui.T("Use region","使用选区");
            Find<Button>("Dismiss").Content=Ui.T("Cancel","取消");
            accept.Click+=(s,e)=>{ if (!chosen.IsEmpty && !surface.IsMouseCaptured) dialog.DialogResult=true; };
            surface.MouseLeftButtonDown+=(s,e)=>{
                origin=e.GetPosition(surface);
                Draw(origin);
                surface.CaptureMouse();
                e.Handled=true;
            };
            surface.MouseMove+=(s,e)=>{ if(surface.IsMouseCaptured) Draw(e.GetPosition(surface)); };
            surface.MouseLeftButtonUp+=(s,e)=>{
                if (!surface.IsMouseCaptured) return;
                Draw(e.GetPosition(surface));
                surface.ReleaseMouseCapture();
                e.Handled=true;
            };
        }
        void Draw(Point end)
        {
            chosen=ScreenRegion.Inside(origin,end,width,height);
            accept.IsEnabled=!chosen.IsEmpty;
            if (chosen.IsEmpty) {
                size.Text=Ui.T("Select at least 8 × 8 pixels.","请框选至少 8 × 8 像素。");
                outline.Visibility=Visibility.Hidden;
                shade.Data=null;
                return;
            }
            var r=new Rect(chosen.X,chosen.Y,chosen.Width,chosen.Height);
            shade.Data=new CombinedGeometry(GeometryCombineMode.Exclude,
                new RectangleGeometry(new Rect(0,0,width,height)),new RectangleGeometry(r));
            Canvas.SetLeft(outline,r.X); Canvas.SetTop(outline,r.Y);
            outline.Width=r.Width; outline.Height=r.Height;
            outline.StrokeThickness=Math.Max(1,Math.Max(width/dialog.ActualWidth,height/dialog.ActualHeight)*3);
            outline.Visibility=Visibility.Visible;
            size.Text=chosen.Width+" × "+chosen.Height+Ui.T(" px · Drag to redraw"," 像素 · 可重新框选");
        }
        internal Int32Rect Show(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            using (token.Register(()=>dialog.Dispatcher.BeginInvoke(new Action(()=>{
                if (dialog.IsVisible) dialog.Close();
            })))) {
                try { return dialog.ShowDialog()==true ? chosen : Int32Rect.Empty; }
                finally { Find<Image>("Snapshot").Source=null; }
            }
        }
    }
}
#endif
