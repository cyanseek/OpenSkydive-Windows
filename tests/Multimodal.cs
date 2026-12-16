#if VISION
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskPilot
{
    internal static partial class Checks
    {
        // Route input only to the WPF command box. No global keyboard or mouse events.
        static void TypeDraft(TextBox prompt,string text)
        {
            var input=new TextComposition(InputManager.Current,prompt,text);
            prompt.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice,input) {
                RoutedEvent=TextCompositionManager.TextInputEvent });
            Assert(prompt.Text==text,"WPF text input");
        }

        static async Task Dictate(Session host,SpeechSynthesizer synth,string phrase)
        {
            var voice=host.TestVoice;
            var culture=synth.Voice.Culture;
            using (var wave=new MemoryStream()) {
                synth.SetOutputToWaveStream(wave);
                var words=new PromptBuilder(culture);
                words.AppendText(phrase);
                words.AppendBreak(TimeSpan.FromSeconds(1));
                synth.Speak(words);
                synth.SetOutputToNull();
                wave.Position=0;
                voice.Listen(host.Bar.Dispatcher,r=>r.SetInputToWaveStream(wave));
                host.RefreshMic();
                var timer=Stopwatch.StartNew();
                while (voice.Active && timer.ElapsedMilliseconds<8000) await Task.Delay(20);
                string draft=host.Get<TextBox>("Prompt").Text;
                Assert(!voice.Active && host.active==null && host.review==null &&
                    String.Equals(draft,phrase,StringComparison.OrdinalIgnoreCase),
                    "Synthetic "+culture+" speech becomes a reviewable draft: "+phrase);
            }
        }

        static void EnterDraft(Session host,TcpListener local,string goal)
        {
            var prompt=host.Get<TextBox>("Prompt");
            Assert(prompt.Text==goal && host.active==null && !local.Pending(),"Draft stays local before Enter");
            var enter=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(host.Bar),Environment.TickCount,Key.Enter);
            enter.RoutedEvent=Keyboard.PreviewKeyDownEvent;
            prompt.RaiseEvent(enter);
            Assert(enter.Handled && prompt.Text=="" && host.review!=null && !local.Pending() &&
                host.target.Handle==Ui.Handle(host.practice.Window) && host.Get<TextBlock>("ReviewText").Text.Contains(Vision.Status),
                "Enter asks to share only the practice window");
        }

        static void CheckFrame(Session host,string body,string goal,int turn,byte[] region=null)
        {
            var json=new JavaScriptSerializer { MaxJsonLength=10*1024*1024 };
            var request=(Map)json.DeserializeObject(body);
            var messages=(object[])request["messages"];
            var content=(object[])((Map)messages[1])["content"];
            var prompt=(Map)json.DeserializeObject((string)((Map)content[0])["text"]);
            string url=(string)((Map)((Map)content[1])["image_url"])["url"];
            const string png="data:image/png;base64,";
            Assert(messages.Length==2 && (string)((Map)messages[1])["role"]=="user" && content.Length==2 &&
                url.StartsWith(png,StringComparison.Ordinal) && prompt.Count==3 &&
                body.IndexOf(png,StringComparison.Ordinal)==body.LastIndexOf(png,StringComparison.Ordinal) &&
                (string)prompt["user_goal"]==goal && (string)prompt["preferences"]=="" &&
                ((string)prompt["prior_actions"]).Trim()==(turn==0 ? "" : "1 wait 0,0"),
                "One PNG, exact goal and only this task's history");
            if (region!=null) {
                Assert(url==png+Convert.ToBase64String(region),"Loopback received the reviewed crop byte for byte");
                return;
            }
            // Match the decoded pixels to the current WPF theme, which changes between captures.
            var paper=(Border)host.practice.Window.FindName("Paper");
            var color=((SolidColorBrush)paper.Background).Color;
            using (var stream=new MemoryStream(Convert.FromBase64String(url.Substring(png.Length))))
            using (var image=new System.Drawing.Bitmap(stream)) {
                int matches=0;
                for (int y=1;y<10;y++) for (int x=1;x<10;x++) {
                    var pixel=image.GetPixel(x*image.Width/10,y*image.Height/10);
                    if (pixel.R==color.R && pixel.G==color.G && pixel.B==color.B) matches++;
                }
                Assert(image.RawFormat.Equals(System.Drawing.Imaging.ImageFormat.Png) && matches>40,
                    "Current practice pixels "+image.Width+"x"+image.Height+(host.practice.Dark?" dark":" light"));
            }
        }

        static async Task Exchange(Session host,TcpListener local,string goal,string[] answers,Action<int> afterImage=null)
        {
            EnterDraft(host,local,goal);
            var server=Serve(local,answers,(i,body)=>{
                CheckFrame(host,body,goal,i);
                if (afterImage!=null) afterImage(i);
            });
            host.Get<Button>("Accept").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var timer=Stopwatch.StartNew();
            while (!server.IsFaulted && (!server.IsCompleted || host.active!=null && host.review==null)
                && timer.ElapsedMilliseconds<8000) await Task.Delay(20);
            if (!server.IsCompleted) throw new Exception("Missing loopback request: "+host.Status);
            await server;
            if (host.active!=null && host.review==null) throw new Exception("Multimodal loop timed out: "+host.Status);
        }

        static async Task Multimodal(Session host)
        {
            var local=new TcpListener(IPAddress.Loopback,0);
            var profile=typeof(Vision).GetField("profile",BindingFlags.Static|BindingFlags.NonPublic);
            bool before=Ui.Zh;
            local.Start();
            try {
                host.ShowPractice();
                // An earlier --model test may have deliberately clicked Bars.
                host.practice.Apply("reset");
                Assert(!host.practice.Bars,"Begin the independent speech case with a line chart");
                int port=((IPEndPoint)local.LocalEndpoint).Port;
                profile.SetValue(null,new Vision.Profile("Local","test","",port));
                host.Get<Button>("Mode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var prompt=host.Get<TextBox>("Prompt");
                var theme=(Button)host.practice.Window.FindName("Theme");
                var decline=host.Get<Button>("Decline");
                var bars=new Step("click","bar chart");
                Func<string> click=()=>{
                    host.practice.Locate(bars,host.target.Bounds());
                    return "{\"kind\":\"click\",\"x\":"+bars.x+",\"y\":"+bars.y+"}";
                };
                const string done="{\"kind\":\"done\",\"text\":\"fresh-result\"}";
                const string typed="Check the chart 图表";
                TypeDraft(prompt,typed);
                EnterDraft(host,local,typed);
                decline.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(!local.Pending() && host.active==null,"Refusing image sharing sends no request");

                int languages=0;
                foreach (bool zh in new[]{true,false})
                using (var synth=new SpeechSynthesizer()) {
                    var engine=Voice.Installed(zh);
                    var speaker=engine==null ? null : synth.GetInstalledVoices(engine.Culture).FirstOrDefault(v=>v.Enabled);
                    if (speaker==null) {
                        Console.WriteLine("SKIP "+(zh?"zh":"en")+" speech: "+
                            (engine==null ? "no desktop recognizer." : "no matching voice."));
                        continue;
                    }
                    synth.SelectVoice(speaker.VoiceInfo.Name);
                    languages++;
                    Ui.Zh=zh;
                    bool dark=host.practice.Dark;
                    await Dictate(host,synth,zh ? "指出图例" : "show me the legend");
                    await Exchange(host,local,prompt.Text,new[]{"{\"kind\":\"wait\"}",done},i=>{
                        if (i==0) theme.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    });
                    Assert(host.Status=="fresh-result" && host.practice.Dark!=dark,"Speech and two successive chart images");

                    TypeDraft(prompt,typed);
                    await Exchange(host,local,typed,new[]{click()});
                    Assert(host.review!=null && !host.practice.Bars,"Typed request waits for separate action approval");
                    var previous=host.active.Token;
                    await Dictate(host,synth,zh ? "不，右边" : "actually put it on the right");
                    Assert(previous.IsCancellationRequested && !local.Pending(),"Spoken correction cancels the pending action");
                    await Exchange(host,local,prompt.Text,new[]{click()});
                    Assert(host.review!=null,"Corrected request asks again before acting");
                    decline.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(host.active==null && !host.practice.Bars && !local.Pending(),"Refusing the action ends the loop");

                    const string replacement="Only describe the new chart";
                    await Dictate(host,synth,zh ? "深色模式在哪里" : "show me where dark mode is");
                    bool oldTheme=host.practice.Dark;
                    bool cancelled=false;
                    try {
                        // Edit after the HTTP body arrives, before the stub replies.
                        await Exchange(host,local,prompt.Text,new[]{click()},i=>{
                            var token=host.active.Token;
                            TypeDraft(prompt,replacement);
                            cancelled=token.IsCancellationRequested;
                            theme.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        });
                    } catch (IOException) {
                        if (!cancelled) throw; // The old HTTP connection can close before the write.
                    }
                    Assert(cancelled && host.active==null && host.review==null && prompt.Text==replacement,
                        "Typing cancels an in-flight spoken request and keeps the replacement draft");
                    await Exchange(host,local,replacement,new[]{done});
                    Assert(host.Status=="fresh-result" && host.review==null && !host.practice.Bars &&
                        host.practice.Dark!=oldTheme && !local.Pending(),
                        "Fresh approval and image after takeover, no stale action");
                }
                Assert(languages>0,"At least one installed speech language");
            } finally {
                host.Stop(false);
                local.Stop();
                profile.SetValue(null,null);
                Ui.Zh=before;
            }
        }
    }
}
#endif
