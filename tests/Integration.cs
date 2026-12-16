using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using F=System.Windows.Forms;

namespace DeskPilot
{
    internal static partial class Checks
    {
        // This test creates its own desktop window. It never attaches to a user's
        // text editor, browser profile or document.
        static int Fixture()
        {
            F.Application.EnableVisualStyles();
            using (var form=new F.Form {
                Text="OpenSkydive test fixture",StartPosition=F.FormStartPosition.Manual,
                Left=210, Top=390,Width=500,Height=190,TopMost=false
            }) {
                var field=new F.TextBox { Left=32,Top=25,Width=380,AccessibleName="Draft" };
                var click=new F.Button { Left=30,Top=75,Width=152,Height=36,Text="Toggle chart", AccessibleName="Toggle chart" };
                var secret=new F.TextBox { Left=230,Top=80,Width=170,AccessibleName="Private",UseSystemPasswordChar=true };
                field.TextChanged+=(s,e)=>form.Text="OpenSkydive field "+field.Text;
                click.Click+=(s,e)=>{ form.Text="OpenSkydive action received"; secret.Focus(); };
                form.Controls.AddRange(new F.Control[]{field,click,secret});
                form.Shown+=(s,e)=>{ form.Activate(); field.Focus(); };
                var timeout=new F.Timer{Interval=60000};
                timeout.Tick+=(s,e)=>form.Close();
                timeout.Start();
                F.Application.Run(form);
            }
            return 0;
        }
        static void Speech(bool office=false)
        {
            var available=System.Speech.Recognition.SpeechRecognitionEngine.InstalledRecognizers();
            var lang=available.FirstOrDefault(i=>i.Culture.TwoLetterISOLanguageName=="zh" || i.Culture.TwoLetterISOLanguageName=="en");
            if (lang==null) throw new InvalidOperationException("Install a desktop speech recognizer first.");
            bool zh=lang.Culture.TwoLetterISOLanguageName=="zh";
            string[] phrases=office ? (zh ? new[]{"把图表改成柱状图","图例放右边","再改到底部"} :
                new[]{"make it a column chart","put the legend on the right","actually put it below"}) :
                new[]{zh ? "打开计算器" : "open calculator"};
            foreach (string phrase in phrases)
            using (var recognizer=Voice.Create(zh))
            using (var speaker=new SpeechSynthesizer())
            using (var wave=new MemoryStream()) {
                var voice=speaker.GetInstalledVoices(lang.Culture).First(v=>v.Enabled);
                speaker.SelectVoice(voice.VoiceInfo.Name);
                speaker.SetOutputToWaveStream(wave);
                speaker.Speak(phrase);
                speaker.SetOutputToNull();
                wave.Position=0;
                recognizer.SetInputToWaveStream(wave);
                var result=recognizer.Recognize(TimeSpan.FromSeconds(8));
                Assert(result!=null && String.Equals(result.Text.Replace(" ",""),phrase.Replace(" ",""),StringComparison.OrdinalIgnoreCase),
                    "Synthetic command “"+phrase+"” through "+lang.Culture.Name+" SAPI "+(result==null ? "(no recognition)" : "confidence "+result.Confidence.ToString("0.00",CultureInfo.InvariantCulture)));
                if (office) Assert(ChartRequest.Parse(result.Text)!=null,"Recognized Office command maps to a chart request");
            }
        }
        static async Task Pending(Session host, Task task)
        {
            var watch=Stopwatch.StartNew();
            while (host.review==null && !task.IsCompleted && watch.ElapsedMilliseconds<8000) await Task.Delay(25);
            Assert(host.review!=null && !task.IsCompleted, "Wait for approval ["+host.Status+"]");
        }
        static async Task External(Session host)
        {
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--fixture") { UseShellExecute=false, CreateNoWindow=true };
            using (var fixture=Process.Start(start)) {
                try {
                    for (int i=0;i<60;i++) {
                        fixture.Refresh();
                        if (fixture.MainWindowHandle!=IntPtr.Zero) break;
                        await Task.Delay(70);
                    }
                    await Task.Delay(180);
                    var w=fixture.MainWindowHandle;
                    Assert(w!=IntPtr.Zero && Native.Title(w)=="OpenSkydive test fixture","Own desktop fixture launched");
                    var owned=new Target(w);
                    var b=owned.Bounds();
                    var picker=host.ChooseWindow();
                    Native.SetForegroundWindow(w);
                    await Task.Delay(200);
                    // A short press in our fixture's text field. No movement.
                    await Native.Pointer(owned,b,new Step("drag"){ x=370,y=350,x2=370,y2=350 },240,CancellationToken.None);
                    await picker;
                    Assert(host.target!=null && host.target.Handle==w,"Pick a window with an explicit click");
                    var selected=host.target;
                    Native.SetForegroundWindow(w);
                    await Task.Delay(200);
                    selected.EnsureActive(b);
                    var frame=await Task.Run(()=>selected.Capture(b));
                    Assert(frame.Length>800 && frame[0]==137 && frame[1]==80,"Capture only the selected test window");
                    host.Bar.Activate(); await Task.Delay(140);
                    host.PreviewSpeech("Click Toggle chart");
                    await Task.Delay(360);
                    Assert(HasPreview() && host.review==null && Native.Title(w)=="OpenSkydive test fixture","Live preview over an external test control is read-only");
                    host.PreviewSpeech("Type text");
                    Assert(!HasPreview(),"Discard the mark when the spoken target changes");
                    await host.Run("Circle Toggle chart");
                    Assert(host.Status.StartsWith(Ui.T("Found","找到了")),"Find an external window control ["+host.Status+"]");
                    var denied=host.Run("Type Nobody");
                    await Pending(host,denied); host.Approve(false); await denied;
                    Assert(Native.Title(w)=="OpenSkydive test fixture","Decline prevents input");
                    var canceled=host.Run("Type Nobody");
                    await Pending(host,canceled); host.Stop(true); await canceled;
                    Assert(Native.Title(w)=="OpenSkydive test fixture" && host.review==null,"Stop cancels pending consent");
                    var first=host.Run("Type old request");
                    await Pending(host,first);
                    host.ReceiveSpeech("Actually, revised text",true);
                    await first;
                    Assert(host.review!=null && host.Get<TextBlock>("ReviewText").Text.Contains("revised text") &&
                        Native.Title(w)=="OpenSkydive test fixture","A correction needs a fresh approval");
                    host.PreviewSpeech("stop");
                    Assert(host.review==null && Native.Title(w)=="OpenSkydive test fixture","Stop during a voice correction");
                    var typing=host.Run("Type Hello世界");
                    await Pending(host,typing); host.Approve(true); await typing;
                    Assert(Native.Title(w)=="OpenSkydive field Hello世界","Unicode input to owned WinForms editor ["+host.Status+"]");
                    host.Bar.Activate(); await Task.Delay(140);
                    var click=host.Run("Click Toggle chart");
                    await Pending(host,click); host.Approve(true); await click;
                    Assert(Native.Title(w)=="OpenSkydive action received","Approved external click ["+host.Status+"]");
                    host.Bar.Activate(); await Task.Delay(140);
                    var password=host.Run("Type blocked");
                    await Pending(host,password); host.Approve(true); await password;
                    Assert(host.Status.Contains(Ui.T("password","密码框")),"Reject a password field ["+host.Status+"]");
                } finally {
                    if (!fixture.HasExited) {
                        fixture.CloseMainWindow();
                        fixture.WaitForExit(2000);
                    }
                }
            }
        }
    }
}
