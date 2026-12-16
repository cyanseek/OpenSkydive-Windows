using System;
using System.Linq;
using System.Speech.Recognition;
using System.Windows.Threading;

namespace DeskPilot
{
    internal sealed class Voice : IDisposable
    {
        SpeechRecognitionEngine engine;
        public bool Active { get { return engine!=null; } }
        public Action<string, bool> Heard;
        public Action<string> Failed;
        public Action<string> Preview;

        internal static SpeechRecognitionEngine Create(bool zh)
        {
            var available=SpeechRecognitionEngine.InstalledRecognizers();
            string language=zh ? "zh" : "en";
            var info=available.FirstOrDefault(r=>r.Culture.TwoLetterISOLanguageName==language);
            if (info==null) throw new InvalidOperationException(Ui.T("Install an English speech language or use Win+H inside the text box.","请安装中文语音包，或在输入框中按 Win+H。"));
            var speech=new SpeechRecognitionEngine(info);
            try {
                var choices=new Choices(zh ? Commands.SpeechZh : Commands.SpeechEn);
                var grammar=new GrammarBuilder { Culture=info.Culture };
                grammar.Append(choices);
                speech.LoadGrammar(new Grammar(grammar) { Name="Quick commands", Priority=1 });
                try { speech.LoadGrammar(new DictationGrammar()); }
                catch (InvalidOperationException) { }
                return speech;
            } catch { speech.Dispose(); throw; }
        }

        public void Start(Dispatcher dispatcher)
        {
            Dispose();
            var speech=Create(Ui.Zh);
            engine=speech;
            speech.SpeechHypothesized+=(s,e)=> {
                string t=e.Result.Text;
                dispatcher.BeginInvoke(new Action(()=>{ if (engine==speech) Preview(t); }));
            };
            speech.SpeechRecognized+=(s,e)=> {
                var t=e.Result.Text;
                bool confident=e.Result.Confidence>=0.65f;
                dispatcher.BeginInvoke(new Action(()=>{ if (engine==speech) Heard(t,confident); }));
            };
            speech.RecognizeCompleted+=(s,e)=>dispatcher.BeginInvoke(new Action(()=>{
                if (engine==speech) { Dispose(); Failed(Ui.T("Microphone stopped.","麦克风已停止。")); }
            }));
            try {
                speech.SetInputToDefaultAudioDevice();
                speech.RecognizeAsync(RecognizeMode.Multiple);
            } catch { Dispose(); throw; }
        }
        public void Dispose()
        {
            var speech=engine;
            engine=null;
            if (speech==null) return;
            try { speech.RecognizeAsyncCancel(); }
            catch (InvalidOperationException) { }
            speech.Dispose();
        }
    }
}
