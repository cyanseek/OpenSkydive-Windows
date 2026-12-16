using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        readonly Ink previewInk=new Ink();
        readonly DispatcherTimer previewExpiry=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(2300) };
        readonly SemaphoreSlim previewLookup=new SemaphoreSlim(1,1);
        CancellationTokenSource previewSource;
        string previewLabel;
        Step pendingLocal, interruptedLocal;
        bool appendingVoice;

        void ConnectSpeech()
        {
            previewExpiry.Tick+=(s,e)=>CancelPreview();
            ConnectMeter();
            voice.Preview=PreviewSpeech;
            voice.Heard=ReceiveSpeech;
            voice.Failed=message=>{
                bool demo=sample!=null;
                UpdateVoice();
                if (active==null) Status=demo ? T("Voice demo ended. Ctrl+D opens the microphone.","演示结束。按 Ctrl+D 可以自己说。") : message;
            };
            voice.Rejected=()=>{
                DisplayWords("",false);
                CancelPreview();
                if (active==null) Status=T("I missed that. Try again or type the request.","没有听清，可以再说一次或直接输入。");
            };
        }

        void CancelPreview()
        {
            previewExpiry.Stop();
            var source=previewSource;
            previewSource=null;
            if (source!=null) source.Cancel();
            previewInk.Clear();
            previewLabel=null;
        }

        void InterruptForEdit()
        {
            if (active==null) return;
            interruptedLocal=pendingLocal;
            CancelTask();
            ink.Clear();
            Status=T("Previous request stopped. Enter submits your change.","上一条已停止，按回车提交修改。");
        }

        void Edited()
        {
            DisplayWords("",false);
            if (Prompt.Text.Length==0 || appendingVoice) return;
            if (preparing!=null) ReleaseSample();
            CancelChoice();
            InterruptForEdit();
            CancelPreview();
            if (voice.Active) {
                voice.Dispose(); UpdateVoice();
                Status=T("Typing · Microphone off. Ctrl+D to speak.","正在打字 · 已静音，按 Ctrl+D 切回语音。");
            }
        }

        internal void ReceiveSpeech(string phrase,bool confident)
        {
            CancelPreview();
            if (Commands.IsStop(phrase)) { Stop(true); return; }
            if (sample!=null && (!IsDemo || model || !confident || !sample.Accepts(phrase))) {
                Status=T("Sample command skipped. Try it by typing.","未听清这条演示指令，可以试试直接输入。");
                return;
            }
            if (String.IsNullOrWhiteSpace(phrase)) return;
            DisplayWords(phrase,true);
            bool draft=Prompt.Text.Length!=0;
            if (confident && !model && !draft && !Options.IsVisible) {
                Start(phrase);
                return;
            }
            InterruptForEdit();
            voice.Dispose();
            UpdateVoice();
            // A transcript may arrive after a user edited a draft. Never overwrite
            // those edits, and never dispatch unconfirmed dictated text.
            // Preserve English word boundaries even when the bar is in Chinese.
            char tail=draft ? Prompt.Text[Prompt.Text.Length-1] : ' ';
            bool words=tail<128 && phrase[0]<128 && Char.IsLetterOrDigit(tail) && Char.IsLetterOrDigit(phrase[0]);
            string separator=draft && (!Ui.Zh || words) && !Char.IsWhiteSpace(tail) &&
                !Char.IsWhiteSpace(phrase[0]) ? " " : "";
            string suffix=separator+phrase;
            if (Prompt.Text.Length+suffix.Length>Prompt.MaxLength) {
                Status=T("The transcript is too long. Your draft was kept.","识别结果过长，已保留原有草稿。");
                return;
            }
            appendingVoice=true;
            try {
                Prompt.AppendText(suffix);
                Prompt.CaretIndex=Prompt.Text.Length;
                Prompt.Focus();
            } finally { appendingVoice=false; }
            Status=T("Microphone off. Check the transcript and press Enter.","已静音。核对识别结果后按回车。");
        }

        internal async void PreviewSpeech(string text)
        {
            // Interrupting is safe on a partial phrase. Only the finalized
            // recognition event may dispatch a local command.
            if (Commands.IsStop(text)) { Stop(true); return; }
            if (sample!=null && (!IsDemo || model)) return;
            DisplayWords(text,false);
            if (active!=null && (Commands.Correction(text)!=null ||
                !model && IsOffice && ChartRequest.Parse(text)!=null)) InterruptForEdit();
            if (active!=null || Options.IsVisible || Prompt.Text.Length!=0) return;
            if (!voice.Active) Status="●  "+text;
            if (model || !prefs.LiveGuide || target==null || target.Arm) return;
            if (CursorButton.Requested(text)) { CancelPreview(); return; }
            string label=Commands.PreviewLabel(text,IsDemo);
            if (label==null) { CancelPreview(); return; }
            previewExpiry.Stop(); previewExpiry.Start();
            if (previewLabel==label) return;
            CancelPreview();
            previewExpiry.Start();
            previewLabel=label;
            var selected=target;
            var source=new CancellationTokenSource();
            var token=source.Token;
            previewSource=source;
            try {
                await Task.Delay(105,token);
                var foreground=Native.GetForegroundWindow();
                if (foreground!=selected.Handle && foreground!=Ui.Handle(Bar)) return;
                var box=selected.Bounds();
                selected.CheckTitle();
                var mark=new Step("circle",label);
                if (IsDemo) practice.Locate(mark,box);
                else {
                    // Serialize potentially slow UIA providers and drop stale hints.
                    await previewLookup.WaitAsync(token);
                    try {
                        if (!await Task.Run(()=>selected.LocateExact(mark,box,token),token)) return;
                    } finally { previewLookup.Release(); }
                }
                token.ThrowIfCancellationRequested();
                var front=Native.GetForegroundWindow();
                if (front!=selected.Handle && front!=Ui.Handle(Bar)) return;
                if (active!=null || target!=selected || !selected.Bounds().Equals(box) || model) return;
                selected.CheckTitle();
                mark.Validate(false);
                previewInk.Draw(Bar,selected,box,mark,T("Preview · ","预览 · ")+label,true);
            } catch (OperationCanceledException) { }
              catch (InvalidOperationException) { }
              catch (System.Windows.Automation.ElementNotAvailableException) { }
              catch (System.Runtime.InteropServices.COMException) { }
              catch (ArgumentException) { }
            finally {
                if (source==previewSource) previewSource=null;
                source.Dispose();
            }
        }
    }
}
