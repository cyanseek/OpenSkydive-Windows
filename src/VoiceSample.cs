using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace DeskPilot
{
    // The same in-memory samples go to Windows speech recognition and playback.
    // No microphone, recorded speech or downloaded voice is required.
    internal sealed class VoiceSample : MemoryStream
    {
        static readonly string[] Zh={"把图表改成柱状图","图例放右边","图例放到底部","打开深色模式"};
        static readonly string[] En={"make it a bar chart","move the legend to the right","put the legend below","turn on dark mode"};
        internal static readonly SpeechAudioFormatInfo Format=new SpeechAudioFormatInfo(16000,AudioBitsPerSample.Sixteen,AudioChannel.Mono);
        readonly Stopwatch clock=new Stopwatch();
        SoundPlayer player;
        MemoryStream wave;
        readonly string[] phrases;
        internal bool Accepts(string s) { return phrases.Contains(s,StringComparer.OrdinalIgnoreCase); }

        internal VoiceSample(bool zh)
        {
            phrases=zh ? Zh : En;
            var engine=Voice.Installed(zh);
            if (engine==null) throw new InvalidOperationException();
            using (var synth=new SpeechSynthesizer()) {
                var speaker=synth.GetInstalledVoices(engine.Culture).FirstOrDefault(v=>v.Enabled);
                if (speaker==null) throw new InvalidOperationException();
                synth.SelectVoice(speaker.VoiceInfo.Name);
                Silence(800);
                foreach (var line in phrases) {
                    using (var part=new MemoryStream()) {
                        synth.SetOutputToAudioStream(part,Format);
                        synth.Speak(line);
                        synth.SetOutputToNull();
                        part.WriteTo(this);
                    }
                    Silence(1250);
                }
                Silence(1150);
            }
            Position=0;
        }
        void Silence(int ms) { Write(new byte[ms*32],0,ms*32); }
        internal void Play()
        {
            wave=new MemoryStream();
            using (var w=new BinaryWriter(wave,Encoding.ASCII,true)) {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write((int)Length+36);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
                w.Write((short)1); w.Write((short)1); w.Write(16000); w.Write(32000);
                w.Write((short)2); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write((int)Length); w.Write(ToArray());
            }
            wave.Position=0;
            player=new SoundPlayer(wave);
            player.Load();
        }
        public override int Read(byte[] buffer,int offset,int count)
        {
            if (!clock.IsRunning) {
                clock.Start();
                if (player!=null) player.Play();
            }
            int bytes=base.Read(buffer,offset,Math.Min(4096,count));
            int wait=(int)(Position/32-clock.ElapsedMilliseconds);
            if (wait>0) Thread.Sleep(Math.Min(wait,200));
            return bytes;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && player!=null) {
                player.Stop();
                player.Dispose();
                player=null;
            }
            if (disposing && wave!=null) { wave.Dispose(); wave=null; }
            base.Dispose(disposing);
        }
    }

    internal sealed partial class Session
    {
        VoiceSample sample;
        CancellationTokenSource preparing;
        void ReleaseSample()
        {
            if (preparing!=null) { preparing.Cancel(); preparing=null; }
            if (sample!=null) { sample.Dispose(); sample=null; }
            if (practice!=null) practice.SampleActive(false);
        }

        internal async Task PlaySample(bool audible)
        {
            bool cancelOnly=sample!=null || preparing!=null;
            Stop(false);
            if (cancelOnly) { Status=T("Sample stopped.","演示已停止。"); return; }
            if (Prompt.Text.Length>0) { Status=T("Finish your draft first.","请先处理输入框里的草稿。"); return; }
            ShowPractice();
            var window=practice;
            var cancel=new CancellationTokenSource();
            preparing=cancel;
            var token=cancel.Token;
            bool zh=Ui.Zh;
            window.SampleActive(true);
            Status=T("Preparing synthetic speech on your PC…","正在本机合成演示语音…");
            try {
                var audio=await Task.Run(()=>new VoiceSample(zh));
                if (token.IsCancellationRequested || !IsDemo || model || window!=practice || Prompt.Text.Length!=0 || Ui.Zh!=zh) {
                    audio.Dispose();
                    return;
                }
                preparing=null;
                sample=audio;
                if (audible) sample.Play();
                practice.Apply("reset");
                voice.Listen(Bar.Dispatcher,r=>r.SetInputToAudioStream(voice.Metered(Bar.Dispatcher,audio),VoiceSample.Format));
                UpdateVoice();
                Status=T("Synthetic voice · Practice only. Microphone off.","合成语音演示 · 仅控制练习图表，麦克风关闭。");
            } catch (Exception) {
                if (token.IsCancellationRequested) return;
                Stop(false);
                Status=T("Use a matching Windows desktop recognizer, voice and audio output. Or type a command.",
                         "请检查同语言的桌面识别器、语音包和音频输出，也可直接打字。");
            } finally {
                if (preparing==cancel) {
                    preparing=null;
                    window.SampleActive(false);
                }
                cancel.Dispose();
            }
        }
    }
}
