using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Recognition;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    internal sealed partial class Voice
    {
        // These optional phrases only open a filtered local picker. Do not
        // turn an app name into a launch command or a path from speech.
        internal static IEnumerable<string> ProgramPhrases(IEnumerable<string> names,bool zh)
        {
            foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase)) {
                if (String.IsNullOrWhiteSpace(name) || name.Length>36 ||
                    !Regex.IsMatch(name,zh ? @"^[\u3400-\u9fff]{2,16}$" : @"^[a-zA-Z][a-zA-Z ]+[a-zA-Z]$"))
                    continue;
                var forms=zh ? new[]{"打开"+name,"打开一下"+name,"把"+name+"打开","恢复"+name+"窗口","恢复最小化的"+name+"窗口","读取"+name+"窗口文字"} :
                    new[]{"open "+name,"restore "+name+" window","restore the minimized "+name+" window","read "+name+" window text"};
                foreach (var phrase in forms) {
                    bool read;
                    var match=DesktopProgram.Search(phrase,out read);
                    if (String.Equals(match,name,StringComparison.OrdinalIgnoreCase) &&
                        Commands.Parse(phrase,true,false).Count==0 && !LocalText.Requested(phrase))
                        yield return phrase;
                }
            }
        }

        internal static Grammar ForPrograms(SpeechRecognitionEngine speech,IEnumerable<string> names,bool zh)
        {
            var phrases=ProgramPhrases(names,zh).ToArray();
            if (phrases.Length==0) return null;
            var builder=new GrammarBuilder { Culture=speech.RecognizerInfo.Culture };
            builder.Append(new Choices(phrases));
            return new Grammar(builder) { Name="Desktop application picker", Priority=1 };
        }

        // Start listening immediately. Add names between utterances. A slow
        // or unavailable Windows Shell must not delay the microphone button.
        async void AddProgramNames(SpeechRecognitionEngine speech,bool zh)
        {
            try {
                var programs=await DesktopProgram.List();
                if (engine!=speech) return;
                var grammar=ForPrograms(speech,programs.SelectMany(x=>x.Labels),zh);
                if (grammar==null || engine!=speech) return;
                speech.RecognizerUpdateReached+=(s,e)=>{
                    if (engine!=speech || e.UserToken!=grammar) return;
                    try { speech.LoadGrammar(grammar); }
                    catch (Exception) { } // Dictation and built-in commands remain available.
                };
                speech.RequestRecognizerUpdate(grammar);
            } catch (Exception) { } // Some desktop recognizers reject dynamic grammar changes.
        }
    }
}
