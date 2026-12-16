using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        internal Voice TestVoice { get { return voice; } }
        internal void RefreshMic() { UpdateVoice(); }
    }

    internal static partial class Checks
    {
        static bool HasPreview()
        {
            return Application.Current.Windows.Cast<Window>().Any(w=>w.Title=="OpenSkydive • Preview");
        }

        // Feed a deterministic waveform at approximately microphone pace. No
        // speaker, microphone, or external provider is opened by this test.
        sealed class PacedPcm : MemoryStream
        {
            readonly Stopwatch watch=new Stopwatch();
            public PacedPcm(byte[] pcm):base(pcm,false) { }
            public override int Read(byte[] buffer,int offset,int count)
            {
                if (!watch.IsRunning) watch.Start();
                int bytes=base.Read(buffer,offset,Math.Min(count,4096));
                int wait=(int)(Position/32-watch.ElapsedMilliseconds);
                if (wait>0) Thread.Sleep(Math.Min(wait,200));
                return bytes;
            }
        }

        static async Task Listen(Session host)
        {
            bool before=Ui.Zh;
            bool zh=Voice.Installed(true)!=null;
            var language=Voice.Installed(zh);
            if (language==null) throw new Exception("Requires a Chinese or English Windows recognizer.");
            string[] sentences=zh ? new[]{"打开演示","改成柱状图","图例移到右边","圈出深色模式","点击它","停止"} :
                new[]{"open demo","make it a bar chart","move the legend to the right","circle dark mode","click it","stop"};
            var format=new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono);
            var speech=host.TestVoice;
            var heard=speech.Heard;
            var partial=speech.Preview;
            int handoffs=0, previews=0;
            bool shown=false, stopHeard=false;
            try {
                Ui.Zh=zh;
                var buffer=new MemoryStream();
                using (var synth=new SpeechSynthesizer()) {
                    var voice=synth.GetInstalledVoices(language.Culture).First(v=>v.Enabled);
                    synth.SelectVoice(voice.VoiceInfo.Name);
                    synth.SetOutputToAudioStream(buffer,format);
                    var utterance=new PromptBuilder(language.Culture);
                    foreach (string text in sentences) {
                        utterance.AppendText(text);
                        utterance.AppendBreak(TimeSpan.FromMilliseconds(1100));
                    }
                    synth.Speak(utterance);
                    synth.SetOutputToNull();
                }
                speech.Heard=(s,c)=>{
                    Console.WriteLine("Final  "+s+"  "+(c?"recognized":"review"));
                    if (Commands.IsStop(s)) stopHeard=true;
                    // Restrict the fixture to the scripted practice utterances,
                    // even if a different recognizer returns an unrelated phrase.
                    if (!sentences.Contains(s,StringComparer.OrdinalIgnoreCase)) return;
                    handoffs++;
                    heard(s,c);
                };
                speech.Preview=s=>{
                    previews++;
                    if (Commands.IsStop(s)) stopHeard=true;
                    partial(s);
                };
                using (var stream=new PacedPcm(buffer.ToArray())) {
                    speech.Listen(host.Bar.Dispatcher,r=>r.SetInputToAudioStream(stream,format));
                    host.RefreshMic();
                    Assert(host.Get<TextBlock>("MicStatus").Visibility==Visibility.Visible,"Listening indicator is visible");
                    var watch=Stopwatch.StartNew();
                    while (watch.ElapsedMilliseconds<30000 && speech.Active) {
                        await Task.Delay(30);
                        shown|=HasPreview();
                    }
                    Console.WriteLine("Partial transcripts "+previews+", final transcripts "+handoffs+", transient guide "+shown);
                    Assert(handoffs>=5 && host.practice!=null && host.practice.Bars && host.practice.Right && host.practice.Dark,"Spoken chart edits, guidance and follow-up in one session");
                    Assert(stopHeard && !speech.Active && host.Get<TextBlock>("MicStatus").Visibility==Visibility.Collapsed,"Spoken stop mutes the stream");
                }
            } finally {
                host.Stop(false);
                if (host.practice!=null) host.practice.Window.Close();
                speech.Heard=heard; speech.Preview=partial;
                Ui.Zh=before;
            }
        }
    }
}
