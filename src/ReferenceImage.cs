#if VISION
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DeskPilot
{
    // Only pixels are retained. There is no file name, URI, metadata or source
    // stream on the object that travels to the model or appears in the preview.
    internal sealed class ReferenceImage
    {
        internal readonly byte[] Png;
        internal readonly BitmapSource Preview;
        internal string Size { get { return Preview.PixelWidth+" × "+Preview.PixelHeight; } }
        internal readonly ScreenRegion Area;
        private ReferenceImage(BitmapSource pixels, byte[] png, ScreenRegion area) { Preview=pixels; Png=png; Area=area; }

        internal static ReferenceImage Read(Stream source)
        {
            if (!source.CanSeek || source.Length<8 || source.Length>16*1024*1024) throw new InvalidDataException();
            var decoder=BitmapDecoder.Create(source,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
            if (!(decoder is PngBitmapDecoder || decoder is JpegBitmapDecoder) || decoder.Frames.Count!=1)
                throw new InvalidDataException();
            var frame=decoder.Frames[0];
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if (w<1 || h<1 || w>16384 || h>16384 || (long)w*h>24000000) throw new InvalidDataException();
            int orientation=1;
            if (decoder is JpegBitmapDecoder) {
                var tags=frame.Metadata as BitmapMetadata;
                if (tags!=null) {
                    object value=tags.GetQuery("/app1/ifd/{ushort=274}");
                    if (value is ushort) orientation=(ushort)value;
                }
            }
            if (orientation<1 || orientation>8) throw new InvalidDataException();
            return Render(frame,orientation,null);
        }
        internal static ReferenceImage Render(BitmapSource frame,int orientation,ScreenRegion area)
        {
            int w=frame.PixelWidth,h=frame.PixelHeight;
            double scale=Math.Min(1.0,1440.0/Math.Max(w,h));
            int x=Math.Max(1,(int)Math.Round(w*scale)),y=Math.Max(1,(int)Math.Round(h*scale));
            int width=orientation>=5 ? y : x, height=orientation>=5 ? x : y;
            var pixels=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            var visual=new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
            using (var draw=visual.RenderOpen()) {
                // Flatten transparent regions so hidden RGB data cannot survive.
                draw.DrawRectangle(Brushes.White,null,new Rect(0,0,width,height));
                var matrices=new[] {Matrix.Identity,Matrix.Identity,new Matrix(-1,0,0,1,x,0),
                    new Matrix(-1,0,0,-1,x,y),new Matrix(1,0,0,-1,0,y),new Matrix(0,1,1,0,0,0),
                    new Matrix(0,1,-1,0,y,0),new Matrix(0,-1,-1,0,y,x),new Matrix(0,-1,1,0,0,x)};
                draw.PushTransform(new MatrixTransform(matrices[orientation]));
                draw.DrawImage(frame,new Rect(0,0,x,y));
                draw.Pop();
            }
            pixels.Render(visual);
            pixels.Freeze();
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(pixels,null,null,null));
            using (var buffer=new MemoryStream()) {
                encoder.Save(buffer);
                if (buffer.Length>3600000) throw new InvalidDataException();
                return new ReferenceImage(pixels,buffer.ToArray(),area);
            }
        }
    }

    internal sealed partial class Session
    {
        ReferenceImage referenceImage;
        int referenceGeneration;
        void UpdateImageButton()
        {
            var button=Button("AddImage");
            button.Visibility=model && target!=null ? Visibility.Visible : Visibility.Collapsed;
            var region=Button("SelectRegion");
            bool crop=referenceImage!=null && referenceImage.Area!=null;
            region.Visibility=button.Visibility;
            region.Content=T("Region","选区");
            region.IsEnabled=referenceImage==null;
            button.IsEnabled=!crop;
            Ui.Label(region,T("Select a screen region in this window (Ctrl+R)","框选窗口区域（Ctrl+R）"));
            Ui.Label(button,T("Attach a reference image · PNG or JPEG","附上参考图 · PNG 或 JPEG"));
            Ui.Label(Button("RemoveImage"),crop ? T("Remove the region","移除选区") : T("Remove the reference image","移除参考图"));
            Get<TextBlock>("ImageLabel").Text=referenceImage==null ? "" :
                (crop ? T("Region only · one request","仅选区 · 一次发送") :
                        T("Reference · first request only","参考图 · 仅随首张窗口图发送"))+"  ·  "+referenceImage.Size;
            Get<Border>("ImageRow").Visibility=referenceImage==null ? Visibility.Collapsed : Visibility.Visible;
            Get<Image>("ReferencePreview").Source=referenceImage==null ? null : referenceImage.Preview;
        }
        internal void Attach(ReferenceImage image)
        {
            if (!model || target==null || active!=null) throw new InvalidOperationException();
            referenceImage=image;
            UpdateImageButton();
            Prompt.Focus();
        }
        ReferenceImage TakeReference()
        {
            var image=referenceImage;
            referenceImage=null;
            referenceGeneration++;
            UpdateImageButton();
            return image;
        }
        void ChooseReference()
        {
            if (!model || target==null || (referenceImage!=null && referenceImage.Area!=null)) return;
            Stop(false);
            int id=referenceGeneration;
            var selected=target;
            try {
                var picker=new OpenFileDialog { Title=T("Attach a reference image","选择参考图"),
                    Filter=T("Pictures","图片")+" (*.png, *.jpg, *.jpeg)|*.png;*.jpg;*.jpeg",
                    CheckFileExists=true,Multiselect=false,RestoreDirectory=true };
                if (picker.ShowDialog(Bar)!=true || !model || selected!=target || id!=referenceGeneration) return;
                using (var file=File.OpenRead(picker.FileName)) Attach(ReferenceImage.Read(file));
                Status=T("Describe what to match. Check the image before allowing sharing.",
                    "说出或输入想参照的内容。允许发送前请核对图像。");
            } catch (Exception) {
                Status=T("Use a smaller PNG or JPEG, up to 16 MB and 24 megapixels.",
                         "请选择较小的 PNG 或 JPEG，限 16 MB 和 2400 万像素。");
            }
        }
    }
}
#endif
