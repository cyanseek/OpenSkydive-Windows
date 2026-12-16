#if VISION
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static void RegionTests(Vision.Profile[] profiles)
        {
            var box=new Native.Box {left=-2100,top=-80,right=0,bottom=-16};
            var crop=ScreenRegion.Inside(new Point(2078.9,52.4),new Point(21.65,11.38),box.Width,box.Height);
            Assert(crop.Equals(new Int32Rect(22,12,2056,40)) &&
                   ScreenRegion.Inside(new Point(3,2),new Point(10,40),200,50).IsEmpty &&
                   ScreenRegion.Inside(new Point(-4,-3),new Point(80,30),60,22).Equals(new Int32Rect(0,0,60,22)),
                   "Region edges round inwards, drag either way and reject tiny areas");
            byte[] data=new byte[box.Width*box.Height*4];
            for (int y=0; y<box.Height; y++)
                for (int x=0; x<box.Width; x++) {
                    int offset=(box.Width*y+x)*4;
                    bool red=x>=22 && x<2078 && y>=12 && y<52;
                    data[offset+(red?2:0)]=255;
                    data[offset+3]=255;
                }
            Func<BitmapSource> source=()=>BitmapSource.Create(box.Width,box.Height,96,96,PixelFormats.Bgra32,null,data,box.Width*4);
            var patch=ScreenRegion.Cut(source(),null,box,crop,"test");
            var image=ScreenRegion.Snapshot(patch.Png);
            var bytes=new byte[image.PixelHeight*image.PixelWidth*4];
            image.CopyPixels(bytes,4*image.PixelWidth,0);
            bool allRed=true;
            for (int i=0;i<bytes.Length;i+=4)
                if (bytes[i]>5 || bytes[i+2]<240 || bytes[i+3]!=255) allRed=false;
            Assert(image.PixelWidth==1440 && allRed,"Crop before downsampling. No blue pixels from outside the red region");
            data[0]=0;
            Assert(patch.Area.Matches(source()),"Outside changes do not affect the region comparison");
            data[(12*box.Width+22)*4+2]=0;
            Assert(!patch.Area.Matches(source()),"Changing one edge pixel invalidates the selection");
            bool blocked=false;
            try { ScreenRegion.Cut(source(),null,box,new Int32Rect(2080,10,21,8),"test"); }
            catch (InvalidDataException) { blocked=true; }
            Assert(blocked,"Block an out-of-bounds region");
            blocked=false;
            try { ScreenRegion.Axis(0,4,8,16384); }
            catch (InvalidOperationException) { blocked=true; }
            Assert(blocked,"Block a click if the input grid cannot reach the region");
            bool inside=true;
            for (int v=0;v<=1000;v++) {
                var move=new Step("click"){x=v,y=1000-v};
                patch.Area.Map(move);
                var p=box.At(move.x,move.y);
                if (p.X<box.left+22 || p.X>=box.left+2078 || p.Y<box.top+12 || p.Y>=box.top+52) inside=false;
            }
            Assert(inside,"All 1001 mapped positions land inside the region on a negative-coordinate display");
            string encoded=Convert.ToBase64String(patch.Png);
            foreach (var profile in profiles)
                using (var r=Vision.Request(profile,"region-fixture","private-pref-123","private-prior-123",patch.Png,
                                             new byte[]{137,80,78,71},true)) {
                    var body=r.Content.ReadAsStringAsync().Result;
                    Assert(body.Contains("region-fixture") && body.Contains("cropped screen region") &&
                        !body.Contains("private-pref-123") && !body.Contains("private-prior-123") && !body.Contains("iVBORw==") &&
                        body.Contains(encoded) && body.IndexOf(encoded,StringComparison.Ordinal)==body.LastIndexOf(encoded,StringComparison.Ordinal),
                        profile.Provider+" gets exactly the crop without the reference, user preferences or prior actions");
                }
        }

        // Export only our in-process controls. No desktop, clipboard or third-party windows.
        static void RegionFrame(string folder,FrameworkElement element,string name)
        {
            if (String.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            element.UpdateLayout();
            int w=(int)Math.Ceiling(element.ActualWidth), h=(int)Math.Ceiling(element.ActualHeight);
            int pad=16;
            var visual=new DrawingVisual();
            using (var drawing=visual.RenderOpen()) {
                drawing.DrawRectangle(Ui.Color("#181D24"),null,new Rect(0,0,w+2*pad,h+2*pad));
                drawing.DrawRectangle(new VisualBrush(element) { Stretch=Stretch.Fill },null,new Rect(pad,pad,w,h));
            }
            var bitmap=new RenderTargetBitmap((w+2*pad)*2,(h+2*pad)*2,192,192,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file=File.Create(Path.Combine(folder,name+".png"))) encoder.Save(file);
        }

        static async Task<ReferenceImage> PickRegion(Session host,string folder,bool cancel,bool overview)
        {
            Task picking=host.ChooseRegion(cancel);
            Window picker=null;
            try {
                for (int i=0;i<180 && !picking.IsCompleted && picker==null;i++) {
                    await Task.Delay(25);
                    picker=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.IsVisible && w.FindName("Surface")!=null);
                }
                Assert(picker!=null,"Open the local region picker ["+host.Status+"]");
                await Task.Delay(180);
                var use=(Button)picker.FindName("Use");
                Assert(!use.IsEnabled,"Cannot accept an empty selection");
                var surface=(Grid)picker.FindName("Surface");
                var theme=(Button)host.practice.Window.FindName("Theme");
                var center=theme.PointToScreen(new Point(theme.ActualWidth/2,theme.ActualHeight/2));
                var box=host.target.Bounds();
                double x=center.X-box.left,y=center.Y-box.top;
                var from=overview ? new Point(.038*box.Width,.167*box.Height) : new Point(x-56,y-22);
                var to=overview ? new Point(.96*box.Width,.795*box.Height) : new Point(x+56,y+22);
                var a=surface.PointToScreen(from);
                var b=surface.PointToScreen(to);
                var target=new Target(Ui.Handle(picker));
                var bounds=target.Bounds();
                var drag=new Step("drag"){x=bounds.RelX(a.X),y=bounds.RelY(a.Y),x2=bounds.RelX(b.X),y2=bounds.RelY(b.Y)};
                bool record=overview && !String.IsNullOrEmpty(folder);
                if (record) {
                    var content=(FrameworkElement)picker.Content;
                    int i=0;
                    RegionFrame(folder,content,"00-picker");
                    surface.MouseMove+=(s,e)=>{
                        if (surface.IsMouseCaptured && use.IsEnabled && i<24) RegionFrame(folder,content,"drag-"+(++i).ToString("D2"));
                    };
                }
                await Native.Pointer(target,bounds,drag,record?450:195,CancellationToken.None);
                await Task.Delay(120);
                Assert(use.IsEnabled,"Real pointer drag selects a rectangle");
                if (overview) RegionFrame(folder,(FrameworkElement)picker.Content,"01-select");
                if (cancel) picker.Close();
                else use.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            } finally {
                if (picker!=null && picker.IsVisible) picker.Close();
                if (picker==null && !picking.IsCompleted) host.Stop(true);
            }
            await picking;
            var field=typeof(Session).GetField("referenceImage",BindingFlags.Instance|BindingFlags.NonPublic);
            var patch=(ReferenceImage)field.GetValue(host);
            Assert(cancel ? patch==null : patch!=null && patch.Area!=null && !host.Get<Button>("AddImage").IsEnabled,
                cancel ? "Cancel drops the local crop" : "Region and reference are mutually exclusive");
            return patch;
        }

        static async Task RegionExchange(Session host,TcpListener local,ReferenceImage patch,string goal,string answer,
                                         bool? confirm,Action change=null)
        {
            if (!host.Get<Border>("ImageRow").IsVisible) host.Attach(patch);
            var request=host.Run(goal);
            await Pending(host,request);
            Assert(host.Get<Image>("ReviewImage").Source==patch.Preview && !local.Pending(),"User sees the exact crop before any HTTP request");
            var server=Serve(local,new[]{answer},(i,body)=>CheckRegionBody(host,body,goal,patch));
            host.Approve(true);
            if (confirm.HasValue) {
                await Pending(host,request);
                Assert(host.Get<Image>("ReviewImage").Source==null,"Separate click review");
                if (change!=null) change();
                host.Approve(confirm.Value);
            }
            if (await Task.WhenAny(request,Task.Delay(6000))!=request) host.Stop(true);
            await request;
            if (server.IsFaulted) await server;
            Assert(server.IsCompleted && !local.Pending() && host.review==null && host.active==null &&
                   !host.Get<Border>("ImageRow").IsVisible,"Exactly one region request, then clear the image ["+host.Status+"]");
        }
        static void CheckRegionBody(Session host,string body,string goal,ReferenceImage patch)
        {
            CheckFrame(host,body,goal,0,patch.Png);
            Assert(body.Contains("cropped screen region"),"Region policy included");
        }
        static async Task RegionFlow(Session host,string folder)
        {
            var local=new TcpListener(IPAddress.Loopback,0);
            local.Start(2);
            var profile=typeof(Vision).GetField("profile",BindingFlags.Static|BindingFlags.NonPublic);
            bool original=Ui.Zh;
            try {
                host.ShowPractice();
                await Task.Delay(220);
                int port=((IPEndPoint)local.LocalEndpoint).Port;
                profile.SetValue(null,new Vision.Profile("Local","test","",port));
                var mode=host.Get<Button>("Mode");
                var region=host.Get<Button>("SelectRegion");
                Assert(!region.IsVisible,"Local mode does not expose the screen-region control");
                mode.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(region.IsVisible && region.IsEnabled,"Ready with a selected window and a configured provider");
                await PickRegion(host,null,true,true);
                Assert(!local.Pending(),"Drawing and cancelling stays local");
                var patch=await PickRegion(host,null,false,true);
                var preview=host.Get<Image>("ReferencePreview");
                var detail=(ToolTip)preview.ToolTip;
                detail.PlacementTarget=preview;
                detail.IsOpen=true;
                try {
                    await Task.Delay(80);
                    Assert(((Image)detail.Content).Source==patch.Preview,"Enlarged preview displays only the crop");
                } finally { detail.IsOpen=false; }
                host.Stop(false);
                Assert(region.IsEnabled && !local.Pending() && host.Get<Image>("ReferencePreview").Source==null,"Stop clears the region");
                host.Attach(patch);
                var changed=host.Run("Describe the chart");
                await Pending(host,changed);
                profile.SetValue(null,new Vision.Profile("Local","changed","",port));
                host.Approve(true);
                await changed;
                Assert(region.IsEnabled && !local.Pending(),"Cannot share with a replacement provider after approval");
                profile.SetValue(null,new Vision.Profile("Local","test","",port));
                host.Attach(patch);
                var title=host.practice.Window.Title;
                host.practice.Window.Title=title+" changed";
                await host.Run("Check title");
                Assert(region.IsEnabled && !local.Pending(),"A title change cancels the region before sending");
                host.practice.Window.Title=title;
                host.Attach(patch);
                host.Select(Ui.Handle(host.practice.Window));
                Assert(region.IsEnabled && !local.Pending(),"Selecting again drops the old region");
                var stale=host.Run("Describe the file");
                await Pending(host,stale);
                Assert(host.Get<Image>("ReviewImage").Source==null,"A fresh full-window request needs its own approval");
                host.Approve(false);
                await stale;
                host.Attach(patch);
                await host.Run("old target");
                Assert(host.active==null && !local.Pending(),"Cannot share a stale selection");
                patch=await PickRegion(host,null,false,true);
                var denied=host.Run("Open Notepad");
                await Pending(host,denied);
                Assert(host.Get<Image>("ReviewImage").Source==patch.Preview &&
                    host.Get<TextBlock>("ReviewText").Text.Contains(patch.Size) &&
                    host.target.Handle==Ui.Handle(host.practice.Window),"An app command in region mode stays a region request");
                host.Approve(false);
                await denied;
                Assert(!local.Pending() && host.Get<Image>("ReviewImage").Source==null,"Decline clears both previews and sends no data");
                foreach (bool cropped in new[]{false,true}) {
                    if (cropped) host.Attach(patch);
                    var wait=host.Run("Describe this window");
                    await Pending(host,wait);
                    Assert((host.Get<Image>("ReviewImage").Source!=null)==cropped,"Expected preview before minimizing");
                    host.practice.Window.WindowState=WindowState.Minimized;
                    await Task.Delay(400);
                    Assert(host.review==null && wait.IsCompleted && !local.Pending(),
                        (cropped?"Region":"Window")+" permission withdrawn on minimize");
                    host.practice.Window.WindowState=WindowState.Normal;
                    await Task.Delay(340);
                    host.Bar.Activate();
                    host.Approve(true);
                    await wait;
                    Assert(!local.Pending() && host.Get<Image>("ReviewImage").Source==null,
                        "No upload after restoring and approving a stale request");
                }
                const string done="{\"kind\":\"done\",\"text\":\"region-complete\"}";
                const string click="{\"kind\":\"click\",\"x\":500,\"y\":500}";
                patch=await PickRegion(host,folder,false,true);
                string goal=Ui.T("Show me the legend","指出图例");
                if (!String.IsNullOrEmpty(folder)) File.WriteAllBytes(Path.Combine(folder,"selection.png"),patch.Png);
                var prompt=host.Get<TextBox>("Prompt");
                using (var synth=new SpeechSynthesizer()) {
                    var engine=Voice.Installed(Ui.Zh);
                    var speaker=engine==null?null:synth.GetInstalledVoices(engine.Culture).FirstOrDefault(v=>v.Enabled);
                    if (speaker!=null) {
                        synth.SelectVoice(speaker.VoiceInfo.Name);
                        await Dictate(host,synth,Ui.T("show me the legend","指出图例"));
                        goal=prompt.Text;
                    } else {
                        Console.WriteLine("SKIP region speech: no matching desktop voice and recognizer. Testing typed draft.");
                        TypeDraft(prompt,goal);
                    }
                }
                await Task.Delay(160);
                RegionFrame(folder,(FrameworkElement)host.Bar.Content,"02-draft");
                EnterDraft(host,local,goal);
                Assert(host.Get<Image>("ReviewImage").Source==patch.Preview,"Region survives dictation or typing until approval");
                await Task.Delay(120);
                RegionFrame(folder,(FrameworkElement)host.Bar.Content,"03-consent");
                // Fixed replies recorded separately from the two example images.
                // This replay stays on loopback and needs no external provider.
                var label=Ui.T("New visitors, Returning","新访客、回访用户");
                var point=Ui.T("{\"kind\":\"point\",\"x\":477,\"y\":936,\"text\":\"New visitors, Returning\"}",
                               "{\"kind\":\"point\",\"x\":475,\"y\":935,\"text\":\"新访客、回访用户\"}");
                var server=Serve(local,new[]{point},(i,body)=>CheckRegionBody(host,body,goal,patch));
                host.Approve(true);
                if (await Task.WhenAny(server,Task.Delay(7000))!=server) host.Stop(true);
                Assert(server.IsCompleted,"One local provider reply");
                await server;
                for (int i=0;i<250 && host.active!=null;i++) await Task.Delay(20);
                Assert(host.Status==label && !local.Pending() && region.IsEnabled,"One reply for the draft, no follow-up screenshot ["+host.Status+"]");
                var guide=Application.Current.Windows.OfType<Window>().Single(w=>w.Title=="OpenSkydive • Guide");
                var pin=((Canvas)guide.Content).Children.OfType<System.Windows.Shapes.Path>().Single();
                await Task.Delay(80);
                var where=pin.PointToScreen(new Point(0,0));
                var plot=(Canvas)host.practice.Window.FindName("Plot");
                var position=plot.PointFromScreen(where);
                Assert(position.X>=231 && position.X<=450 && position.Y>=174 && position.Y<=194,
                    "The real pointer overlay lands on the chart legend");
                await Frame(host,folder,"04-result");
                await RegionExchange(host,local,patch,"Describe this chart",done,null);
                Assert(host.Status=="region-complete","Text-only answers also end the task");
                await RegionExchange(host,local,patch,"What is here?","{\"kind\":\"wait\"}",null);
                Assert(host.Status.Contains(Ui.T("Region mode","选区模式")),"Reject a request for another frame");
                await RegionExchange(host,local,patch,"Describe this chart",click,null);
                Assert(host.Status.Contains(Ui.T("No click","未点击")),"An answer cannot turn into a click");
                await RegionExchange(host,local,patch,"Click dark mode, wait, do not click",click,null);
                Assert(host.Status.Contains(Ui.T("No click","未点击")),"A withdrawn click does not reach approval");
                var control=await PickRegion(host,null,false,false);
                bool initial=host.practice.Dark;
                await RegionExchange(host,local,control,"Click dark mode",click,false);
                Assert(host.practice.Dark==initial,"Decline a separate click");
                await RegionExchange(host,local,control,"Click dark mode",click,true,()=>host.practice.Apply("theme"));
                Assert(host.Status.Contains(Ui.T("area changed","选区内容已变化")) && host.practice.Dark!=initial,
                    "A change between approvals cancels the click ["+host.Status+"]");
                host.practice.Apply("theme");
                await Task.Delay(230);
                control=await PickRegion(host,null,false,false);
                await RegionExchange(host,local,control,Ui.T("Click dark mode","点击深色模式"),click,true);
                await Task.Delay(180);
                Assert(host.practice.Dark!=initial && !local.Pending() && host.Status.Contains(Ui.T("Click sent","已点击")),
                    "One separately approved real click hits the practice button ["+host.Status+"]");
            } finally {
                Ui.Zh=original;
                local.Stop();
                profile.SetValue(null,null);
                host.Stop(false);
                if (host.practice!=null) host.practice.Window.Close();
            }
        }
    }
}
#endif
