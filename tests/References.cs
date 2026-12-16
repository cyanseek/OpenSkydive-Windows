#if VISION
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static ReferenceImage SampleImage()
        {
            // One opaque, one transparent column. Only the visible colors may travel.
            var data=new byte[]{17,37,244,255,10,34,45,0};
            var pixels=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,data,8);
            var encoder=new PngBitmapEncoder();
            var meta=new BitmapMetadata("png");
            const string marker="synthetic-private-comment";
            meta.SetQuery("/tEXt/{str=Comment}",marker);
            encoder.Frames.Add(BitmapFrame.Create(pixels,null,meta,null));
            using (var memory=new MemoryStream()) {
                encoder.Save(memory);
                Assert(Encoding.ASCII.GetString(memory.ToArray()).Contains(marker),"The fixture includes a private PNG tag");
                memory.Position=0;
                var example=ReferenceImage.Read(memory);
                Assert(!Encoding.ASCII.GetString(example.Png).Contains(marker) && example.Preview.IsFrozen,
                    "Re-encoded reference drops metadata and file binding");
                using (var file=new MemoryStream(example.Png))
                using (var bitmap=new System.Drawing.Bitmap(file)) {
                    var second=bitmap.GetPixel(1,0);
                    Assert(bitmap.Width==2 && bitmap.Height==1 && bitmap.GetPixel(0,0).R>230 &&
                        second.A==255 && second.R==255 && second.G==255 && second.B==255,
                        "Only visible pixels survive, including white behind transparency");
                }
                return example;
            }
        }

        static void ReferenceTests(Vision.Profile[] profiles)
        {
            RegionTests(profiles);
            var image=SampleImage();
            var pixels=BitmapSource.Create(1600,800,96,96,PixelFormats.Bgr32,null,new byte[1600*800*4],6400);
            var jpeg=new JpegBitmapEncoder();
            var tags=new BitmapMetadata("jpg");
            tags.SetQuery("/app1/ifd/{ushort=274}",(ushort)6);
            jpeg.Frames.Add(BitmapFrame.Create(pixels,null,tags,null));
            using (var buffer=new MemoryStream()) {
                jpeg.Save(buffer);
                buffer.Position=0;
                var rotated=ReferenceImage.Read(buffer);
                Assert(rotated.Preview.PixelWidth==720 && rotated.Preview.PixelHeight==1440,
                    "JPEG reference rotates using EXIF and fits a 1440-pixel box");
            }
            bool blocked=false;
            try { ReferenceImage.Read(new MemoryStream(new byte[3])); }
            catch (InvalidDataException) { blocked=true; }
            Assert(blocked,"Reject a truncated reference before decoding");
            string example=Convert.ToBase64String(image.Png);
            foreach (var profile in profiles) {
                using (var r=Vision.Request(profile,"follow this example","","",new byte[]{137,80,78,71},image.Png)) {
                    var text=r.Content.ReadAsStringAsync().Result;
                    Assert(text.IndexOf("iVBORw==",StringComparison.Ordinal)>=0 &&
                        text.IndexOf(example,StringComparison.Ordinal)>text.IndexOf("iVBORw==",StringComparison.Ordinal) &&
                        text.LastIndexOf(example,StringComparison.Ordinal)==text.IndexOf(example,StringComparison.Ordinal) &&
                        text.Contains("coordinates on image 1 only"),profile.Provider+" has current window then one reference");
                }
            }
        }

        static async Task ReferenceFlow(Session host)
        {
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start(2);
            var profile=typeof(Vision).GetField("profile",BindingFlags.Static|BindingFlags.NonPublic);
            try {
                host.ShowPractice();
                await Task.Delay(220);
                int port=((IPEndPoint)listener.LocalEndpoint).Port;
                profile.SetValue(null,new Vision.Profile("Local","test","",port));
                var mode=host.Get<Button>("Mode");
                var button=host.Get<Button>("AddImage");
                Assert(!button.IsVisible,"Local mode has no image control");
                mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var example=SampleImage();
                host.Attach(example);
                var row=host.Get<Border>("ImageRow");
                Assert(button.IsVisible && row.IsVisible,"Vision displays the reference thumbnail");
                host.Get<Button>("RemoveImage").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(!row.IsVisible && host.Get<Image>("ReferencePreview").Source==null,"Remove the reference before sending");
                host.Attach(example);
                host.Stop(false);
                Assert(!row.IsVisible && !listener.Pending(),"Stop forgets the image");
                host.Attach(example);
                host.Select(Ui.Handle(host.practice.Window));
                Assert(!row.IsVisible,"Selecting a new target forgets the image");
                host.Attach(example);
                mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(!row.IsVisible && !button.IsVisible,"Switching to Local forgets the image");
                mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                host.Attach(example);
                var review=host.Get<Image>("ReviewImage");
                const string goal="Match the reference";
                var denied=host.Run(goal);
                await Pending(host,denied);
                Assert(review.IsVisible && !row.IsVisible && host.Get<TextBlock>("ReviewText").Text.Contains(example.Size),
                    "Share review shows the extra image and dimensions");
                host.Approve(false); await denied;
                Assert(!row.IsVisible && review.Source==null && !listener.Pending(),"Decline sends no image and clears both previews");
                var retry=host.Run(goal);
                await Pending(host,retry);
                Assert(!review.IsVisible,"A retry never reuses the declined image");
                host.Approve(false); await retry;
                host.Attach(example);
                var server=Serve(listener,new[]{"{\"kind\":\"wait\"}","{\"kind\":\"done\",\"text\":\"reference-complete\"}"},(i,body)=>{
                    const string prefix="data:image/png;base64,";
                    var b=Convert.ToBase64String(example.Png);
                    Assert(body.Split(new[]{prefix},StringSplitOptions.None).Length==(i==0 ? 3 : 2) &&
                        body.Contains(b)==(i==0) && body.Contains(goal),
                        i==0 ? "Window and one reference in the first request" : "Only a fresh window in the next request");
                });
                var task=host.Run(goal);
                await Pending(host,task); host.Approve(true);
                if (await Task.WhenAny(task,Task.Delay(11000))!=task) host.Stop(true);
                await task;
                if (server.IsFaulted) await server;
                Assert(server.IsCompleted && host.Status=="reference-complete" && !row.IsVisible && review.Source==null,
                    "The one-shot attachment is gone after the task ["+host.Status+"]");
            } finally {
                listener.Stop();
                profile.SetValue(null,null);
                host.Stop(false);
                if (host.practice!=null) host.practice.Window.Close();
            }
        }
    }
}
#endif
