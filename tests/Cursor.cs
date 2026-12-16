using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Threading;
using System.Linq;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DeskPilot
{
    internal static partial class Checks
    {
        // The buttons share their name, role and size. Only their identity,
        // position and the click counters distinguish them.
        sealed class Twins
        {
            internal readonly Window View;
            internal readonly Button[] Buttons=new Button[2];
            internal readonly int[] Clicks=new int[2];
            internal readonly TextBlock[] States=new TextBlock[2];
            internal readonly string Label=Ui.T("Preview","预览");
            internal Twins()
            {
                var work=SystemParameters.WorkArea;
                var root=new StackPanel { Margin=new Thickness(26,20,26,18) };
                View=new Window { WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                    Width=600,Height=286,Title=Ui.T("Sample reports","示例报表"),Content=root,
                    Background=Ui.Color("#EDF2F1"),Foreground=Ui.Color("#132D2B"),
                    FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI"),
                    Left=work.Left+(work.Width-600)/2,Top=work.Bottom-304,UseLayoutRounding=true };
                root.Children.Add(new TextBlock {Text=Ui.T("QUARTERLY REPORTS    /    SAMPLE DATA","季度报表    /    示例数据"),
                    FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=Ui.Color("#10674F")});
                root.Children.Add(new TextBlock {Text=Ui.T("Choose a report","选择一份报表"),
                    FontSize=25,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,15)});
                var row=new StackPanel {Orientation=Orientation.Horizontal};
                root.Children.Add(row);
                for (int i=0;i<2;i++) {
                    var body=new StackPanel{Margin=new Thickness(18,13,18,14)};
                    var tile=new Border{Width=266,Height=155,Background=Brushes.White,CornerRadius=new CornerRadius(10),
                        Child=body,Margin=new Thickness(i==0 ? 0 : 16,0,0,0)};
                    body.Children.Add(new TextBlock{Text=i==0 ? Ui.T("North","北区") : Ui.T("South","南区"),
                        FontSize=19,FontWeight=FontWeights.SemiBold});
                    States[i]=new TextBlock{Text=Ui.T("Ready","待查看"),FontSize=14,Margin=new Thickness(0,5,0,14),
                        Foreground=Ui.Color("#57706F")};
                    body.Children.Add(States[i]);
                    var button=new Button{Content=Label,FontSize=16,Height=42,BorderThickness=new Thickness(0),
                        FontWeight=FontWeights.SemiBold,Foreground=Ui.Color("#0D3931"),Background=Ui.Color("#C4F1DE")};
                    Buttons[i]=button;
                    int index=i;
                    button.Click+=(s,e)=>{
                        Clicks[index]++;
                        States[index].Text=Ui.T("Opened once","已打开一次");
                        States[index].Foreground=Ui.Color("#0D6D54");
                        tile.Background=Ui.Color("#ACF2D4");
                    };
                    body.Children.Add(button);
                    row.Children.Add(tile);
                }
            }
        }

        static async Task Hover(Window owner,FrameworkElement element,int duration=120)
        {
            owner.Activate();
            await Task.Delay(140);
            var target=new Target(Ui.Handle(owner));
            var box=target.Bounds();
            var p=element.PointToScreen(new Point(element.ActualWidth/2,element.ActualHeight/2));
            var move=new Step("point"){x=box.RelX(p.X),y=box.RelY(p.Y)};
            // Pointer movement only. No press or release.
            await Native.Pointer(target,box,move,duration,CancellationToken.None);
            await Task.Delay(120);
        }

        static async Task CursorFrame(Session host,Window fixture,string folder,string name,bool settle=true)
        {
            if (String.IsNullOrEmpty(folder)) return;
            if (settle) await Task.Delay(130);
            Directory.CreateDirectory(folder);
            const int width=660,height=672;
            var visual=new DrawingVisual();
            var guide=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.Title=="OpenSkydive • Guide");
            using (var draw=visual.RenderOpen()) {
                draw.DrawRectangle(Ui.Color("#172226"),null,new Rect(0,0,width,height));
                Action<Window,double> add=(w,top)=>{
                    w.UpdateLayout();
                    var bounds=new Rect((width-w.ActualWidth)/2,top,w.ActualWidth,w.ActualHeight);
                    draw.DrawRectangle(new VisualBrush(w),null,bounds);
                };
                add(host.Bar,12);
                add(fixture,362);
                if (guide!=null) add(guide,362);
                // Render the measured pointer position over our own windows only.
                System.Drawing.Point p;
                if (Native.GetCursorPos(out p)) {
                    foreach (var w in new[]{fixture,host.Bar}) {
                        var at=w.PointFromScreen(new Point(p.X,p.Y));
                        if (at.X<0 || at.Y<0 || at.X>=w.ActualWidth || at.Y>=w.ActualHeight) continue;
                        draw.PushTransform(new TranslateTransform((width-w.ActualWidth)/2+at.X,(w==fixture?362:12)+at.Y));
                        draw.DrawGeometry(Ui.Color("#122528"),new Pen(Brushes.White,1.7),
                            Geometry.Parse("M0 0 L2 24 L8 18 L13 29 L18 26 L13 16 L22 16 Z"));
                        draw.Pop();
                    }
                }
            }
            var bitmap=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream=File.Create(Path.Combine(folder,name+".png"))) encoder.Save(stream);
        }

        static async Task MovePastTwin(Session host,Window fixture,Button other,string folder)
        {
            if (String.IsNullOrEmpty(folder)) { await Hover(fixture,other); return; }
            var timer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(17) };
            var previous=new System.Drawing.Point();
            int i=0;
            timer.Tick+=(s,e)=>{
                System.Drawing.Point p;
                if (!Native.GetCursorPos(out p) || p==previous || i>=25) return;
                previous=p;
                CursorFrame(host,fixture,folder,"move-"+(++i).ToString("D2"),false).GetAwaiter().GetResult();
            };
            try { timer.Start(); await Hover(fixture,other,510); }
            finally { timer.Stop(); }
        }

        static async Task CursorSpeech(Session host,string command,string folder)
        {
            var engine=Voice.Installed(Ui.Zh);
            using (var synth=new SpeechSynthesizer())
            using (var wave=new MemoryStream()) {
                var speaker=engine==null?null:synth.GetInstalledVoices(engine.Culture).FirstOrDefault(v=>v.Enabled);
                if (speaker==null) {
                    Console.WriteLine("SKIP cursor speech: no matching desktop voice and recognizer. Testing Enter.");
                    CursorEnter(host,command);
                    return;
                }
                synth.SelectVoice(speaker.VoiceInfo.Name);
                synth.SetOutputToWaveStream(wave);
                var text=new PromptBuilder(engine.Culture);
                text.AppendText(command);
                text.AppendBreak(TimeSpan.FromSeconds(1.4));
                synth.Speak(text);
                synth.SetOutputToNull();
                if (!String.IsNullOrEmpty(folder)) File.WriteAllBytes(Path.Combine(folder,"synthetic.wav"),wave.ToArray());
                wave.Position=0;
                var voice=host.TestVoice;
                var original=voice.Heard;
                string transcript=null;
                voice.Heard=(value,confident)=>{
                    if (transcript!=null || !CursorButton.Requested(value)) return;
                    transcript=value;
                    Console.WriteLine("Cursor speech: "+value+" · "+(confident?"recognized":"draft"));
                    original(value,confident);
                };
                try {
                    voice.Listen(host.Bar.Dispatcher,r=>r.SetInputToWaveStream(wave));
                    host.RefreshMic();
                    for (int i=0;i<340 && transcript==null;i++) await Task.Delay(25);
                    Assert(transcript!=null,"Synthetic command passes through the Windows recognizer");
                    if (host.Get<TextBox>("Prompt").Text.Length>0) CursorEnter(host,transcript);
                } finally { voice.Heard=original; voice.Dispose(); host.RefreshMic(); }
            }
        }
        static void CursorEnter(Session host,string command)
        {
            var prompt=host.Get<TextBox>("Prompt");
            prompt.Text=command;
            var k=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(host.Bar),Environment.TickCount,Key.Enter);
            k.RoutedEvent=Keyboard.PreviewKeyDownEvent;
            prompt.RaiseEvent(k);
            Assert(k.Handled && String.IsNullOrEmpty(prompt.Text),"Enter submits the cursor request");
        }
        static async Task WaitCursor(Session host,bool pending)
        {
            for(int i=0;i<220;i++) {
                if (pending ? host.review!=null : host.active==null) return;
                if (pending && host.active==null) break;
                await Task.Delay(25);
            }
            Assert(false,"Cursor request state ["+host.Status+"]");
        }

        static async Task CursorExternal(Session host,string command)
        {
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--fixture") {
                UseShellExecute=false,CreateNoWindow=true
            };
            using (var process=Process.Start(start)) {
                try {
                    for (int i=0;i<80;i++) {
                        process.Refresh();
                        if (process.MainWindowHandle!=IntPtr.Zero) break;
                        await Task.Delay(60);
                    }
                    await Task.Delay(220);
                    var w=process.MainWindowHandle;
                    Assert(w!=IntPtr.Zero && Native.Title(w)=="OpenSkydive test fixture","External WinForms fixture ready");
                    host.Select(w);
                    var target=host.target;
                    var box=target.Bounds();
                    var point=new Step("point","Toggle chart");
                    await Task.Run(()=>target.Locate(point,box,CancellationToken.None));
                    Native.SetForegroundWindow(w);
                    await Task.Delay(200);
                    await Native.Pointer(target,box,point,160,CancellationToken.None);
                    host.Bar.Activate();
                    await Task.Delay(130);
                    var run=host.Run(command);
                    await Pending(host,run);
                    Assert(host.Get<TextBlock>("ReviewText").Text.Contains("Toggle chart") &&
                        Native.Title(w)=="OpenSkydive test fixture","Read button identity across process boundaries before input");
                    host.Approve(true);
                    await run;
                    Assert(Native.Title(w)=="OpenSkydive action received","Confirmed click reaches the owned WinForms process ["+host.Status+"]");
                } finally {
                    if (!process.HasExited) { process.CloseMainWindow(); process.WaitForExit(2000); }
                }
            }
        }

        static async Task CursorFlow(Session host,string folder)
        {
            var f=new Twins();
            var view=f.View;
            var other=f.Buttons[0];
            var chosen=f.Buttons[1];
            string here=Ui.T("Click here","点击这里");
            try {
                view.Show();
                view.Activate();
                await Task.Delay(250);
                host.Select(Ui.Handle(view));
                var prompt=host.Get<TextBox>("Prompt");
                var text=host.Get<TextBlock>("ReviewText");
                Func<Task> aim=async ()=>{
                    await Hover(view,chosen);
                    host.Bar.Activate();
                    prompt.Focus();
                    await Task.Delay(140);
                };
                Func<Task> propose=async ()=>{
                    await aim();
                    CursorEnter(host,here);
                    await WaitCursor(host,true);
                    Assert(text.Text.Contains(f.Label) && text.Text.Contains(view.Title),"Review names the selected button and window");
                };

                await Hover(view,f.States[0]);
                await host.Run(here);
                Assert(host.review==null && host.active==null && host.Status.Contains(Ui.T("named button","有名称")),
                    "No coordinate fallback on non-button text");
                await Hover(host.Bar,host.Get<Button>("Guide"));
                await host.Run(here);
                Assert(host.review==null && host.Status.Contains(Ui.T("Hover","停在")),"Never bind the command bar");
                await aim();
                host.PreviewSpeech(here); await Task.Delay(170);
                Assert(host.active==null && host.review==null && !HasPreview(),"Partial speech cannot bind a button");
                host.ReceiveSpeech(here,false);
                Assert(prompt.Text==here && host.review==null,"Low confidence leaves a draft only");
                prompt.Clear();
                chosen.Content="";
                await aim();
                await host.Run(here);
                Assert(host.review==null && f.Clicks.Sum()==0,"Do not bind an unnamed button");
                chosen.Content=f.Label;
                chosen.IsEnabled=false;
                await aim();
                await host.Run(here);
                Assert(host.review==null && f.Clicks.Sum()==0,"Do not bind a disabled button");
                chosen.IsEnabled=true;
                await propose();
                host.Approve(false);
                await WaitCursor(host,false);
                Assert(f.Clicks.Sum()==0,"Decline prevents both clicks");
                await propose();
                host.ReceiveSpeech(Ui.T("stop","停止"),true);
                Assert(host.review==null && host.active==null && f.Clicks.Sum()==0,"Spoken stop cancels a pending click");
                await propose();
                prompt.Text="change";
                Assert(host.review==null && host.active==null && f.Clicks.Sum()==0,"Editing cancels the old target");
                prompt.Clear();

                await propose();
                var parent=(Panel)chosen.Parent;
                int index=parent.Children.IndexOf(chosen);
                var twin=new Button {Content=f.Label,Height=chosen.Height};
                int replacements=0;
                twin.Click+=(s,e)=>replacements++;
                parent.Children.RemoveAt(index);
                parent.Children.Insert(index,twin);
                view.UpdateLayout();
                await Task.Delay(140);
                Assert(twin.ActualWidth==other.ActualWidth && twin.ActualHeight==other.ActualHeight,
                    "A different button occupies the same slot with the same name and size");
                host.Approve(true);
                await WaitCursor(host,false);
                Assert(f.Clicks.Sum()==0 && replacements==0 && host.Status.Contains(Ui.T("changed","变化")),
                    "Reject replacement by an identically named button ["+host.Status+"]");
                parent.Children.RemoveAt(index);
                parent.Children.Insert(index,chosen);
                view.UpdateLayout();

                await propose();
                chosen.IsEnabled=false;
                host.Approve(true);
                await WaitCursor(host,false);
                Assert(f.Clicks.Sum()==0,"Disabled after review");
                chosen.IsEnabled=true;
                await propose();
                host.Approve(true);
                chosen.Content=Ui.T("Different","已更名");
                await WaitCursor(host,false);
                Assert(f.Clicks.Sum()==0,"Name changed immediately after approval");
                chosen.Content=f.Label;
                await propose();
                chosen.RenderTransform=new TranslateTransform(12,0);
                host.Approve(true);
                await WaitCursor(host,false);
                Assert(f.Clicks.Sum()==0,"Reject the relocated button even with an unchanged label");
                chosen.RenderTransform=Transform.Identity;
                await propose();
                var cover=new Window {Title="Second test window",Left=view.Left,Top=view.Top,Width=view.Width,
                    Height=view.Height,ShowInTaskbar=false,Background=Brushes.White};
                try {
                    cover.Show(); cover.Activate();
                    await Task.Delay(390);
                    Assert(host.review==null && host.active==null,"Switching to another fixture dismisses the request");
                    host.Approve(true);
                    Assert(f.Clicks.Sum()==0,"Late approval has no effect");
                } finally { cover.Close(); }

                host.Select(Ui.Handle(view));
                await aim();
                await CursorFrame(host,view,folder,"01-point");
                await CursorSpeech(host,here,folder);
                await WaitCursor(host,true);
                await CursorFrame(host,view,folder,"02-review");
                Assert(f.Clicks.Sum()==0 && text.Text.Contains(f.Label),"No action on recognition alone");
                await MovePastTwin(host,view,other,folder);
                await CursorFrame(host,view,folder,"03-move");
                Assert(host.review!=null && f.Clicks.Sum()==0,"Moving over the other matching button leaves the original target");
                var accept=host.Get<Button>("Accept");
                await Hover(host.Bar,accept);
                await CursorFrame(host,view,folder,"04-approve");
                Assert(host.review!=null && accept.IsVisible,"Confirm on the command bar");
                var target=new Target(Ui.Handle(host.Bar));
                var b=target.Bounds();
                var at=accept.PointToScreen(new Point(accept.ActualWidth/2,accept.ActualHeight/2));
                await Native.Pointer(target,b,new Step("click"){x=b.RelX(at.X),y=b.RelY(at.Y)},120,CancellationToken.None);
                await WaitCursor(host,false);
                host.Approve(true);
                await Task.Delay(210);
                Assert(f.Clicks[0]==0 && f.Clicks[1]==1 && replacements==0,
                    "Exactly one real click reaches the second button ["+host.Status+"]");
                await CursorFrame(host,view,folder,"05-result");
            } finally {
                host.Stop(false);
                view.Close();
            }
            await CursorExternal(host,here);
            host.ShowPractice();
            try {
                await Task.Delay(220);
                var theme=(Button)host.practice.Window.FindName("Theme");
                await Hover(host.practice.Window,theme);
                host.Bar.Activate();
                await Task.Delay(140);
                var run=host.Run(here);
                await Pending(host,run);
                Assert(!host.practice.Dark,"Cursor clicks in Practice also wait for approval");
                host.Approve(true);
                await run;
                Assert(host.practice.Dark,"Approved cursor click switches the Practice theme");
            } finally {
                host.Stop(false);
                if (host.practice!=null) host.practice.Window.Close();
            }
        }
    }
}
