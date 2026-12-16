using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DeskPilot
{
    // Late binding keeps the offline build usable on PCs without a Windows OCR language.
    internal static class LocalText
    {
        static readonly Regex request=new Regex(
            @"^(?:read (?:visible |window |on.screen )?text|read group names|(?:本地)?(?:读取|识别|读出)(?:窗口|画面|屏幕|可见)?(?:文字|文本)|(?:查看|读取|识别)群名)$");
        internal static bool Requested(string phrase) { return request.IsMatch(Commands.Normalize(phrase)); }
        internal static bool GroupQuery(string phrase)
        {
            return Commands.Normalize(phrase).EndsWith("群名",StringComparison.Ordinal) ||
                   Commands.Normalize(phrase)=="read group names";
        }
        internal static bool Candidate(string line)
        {
            return Regex.IsMatch(line,@"群|group chat|[^\s]\s*[\(（]\s*\d{1,5}\s*[\)）]$",RegexOptions.IgnoreCase);
        }
        internal static string Clean(string value)
        {
            return Regex.Replace(value.Trim(),@"(?<=[\u3400-\u9fff]) +(?=[\u3400-\u9fff])","");
        }

        static Type Win(string name)
        {
            return Type.GetType("Windows."+name+", Windows."+name.Split('.')[0]+", ContentType=WindowsRuntime",true);
        }
        static async Task<object> Result(Assembly runtime,object op,Type type)
        {
            MethodInfo asTask=runtime.GetType("System.WindowsRuntimeSystemExtensions",true).GetMethods()
                .Single(x=>x.Name=="AsTask" && x.IsGenericMethodDefinition && x.GetGenericArguments().Length==1 &&
                    x.GetParameters().Length==1 && x.GetParameters()[0].ParameterType.Name=="IAsyncOperation`1");
            var task=(Task)asTask.MakeGenericMethod(type).Invoke(null,new[]{op});
            await task.ConfigureAwait(false);
            return task.GetType().GetProperty("Result").GetValue(task);
        }
        internal static async Task<string[]> Lines(byte[] png,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var runtime=Assembly.Load("System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            var engineType=Win("Media.Ocr.OcrEngine");
            var create=engineType.GetMethod("TryCreateFromLanguage");
            var langs=(IEnumerable)engineType.GetProperty("AvailableRecognizerLanguages").GetValue(null);
            var tag=Win("Globalization.Language").GetProperty("LanguageTag");
            string wanted=Ui.Zh ? "zh" : "en";
            var language=langs.Cast<object>().FirstOrDefault(x=>((string)tag.GetValue(x)).StartsWith(wanted,StringComparison.OrdinalIgnoreCase));
            var engine=language==null ? null : create.Invoke(null,new[]{language});
            if (engine==null) engine=engineType.GetMethod("TryCreateFromUserProfileLanguages").Invoke(null,null);
            if (engine==null) {
                foreach (var installed in langs) {
                    engine=create.Invoke(null,new[]{installed});
                    if (engine!=null) break;
                }
            }
            if (engine==null) return null;
            var decoderType=Win("Graphics.Imaging.BitmapDecoder");
            var software=Win("Graphics.Imaging.SoftwareBitmap");
            using (var bytes=new MemoryStream(png,false))
            using (var stream=(IDisposable)runtime.GetType("System.IO.WindowsRuntimeStreamExtensions",true)
                    .GetMethod("AsRandomAccessStream").Invoke(null,new object[]{bytes})) {
                var decode=decoderType.GetMethods().Single(x=>x.Name=="CreateAsync" && x.GetParameters().Length==1);
                var decoder=await Result(runtime,decode.Invoke(null,new object[]{stream}),decoderType);
                var method=decoderType.GetMethods().Single(x=>x.Name=="GetSoftwareBitmapAsync" && x.GetParameters().Length==2);
                var format=Enum.Parse(Win("Graphics.Imaging.BitmapPixelFormat"),"Bgra8");
                var alpha=Enum.Parse(Win("Graphics.Imaging.BitmapAlphaMode"),"Ignore");
                token.ThrowIfCancellationRequested();
                using (var bitmap=(IDisposable)await Result(runtime,method.Invoke(decoder,new[]{format,alpha}),software)) {
                    var resultType=Win("Media.Ocr.OcrResult");
                    var task=engineType.GetMethod("RecognizeAsync").Invoke(engine,new object[]{bitmap});
                    var result=await Result(runtime,task,resultType);
                    token.ThrowIfCancellationRequested();
                    var lines=(IEnumerable)resultType.GetProperty("Lines").GetValue(result);
                    var text=Win("Media.Ocr.OcrLine").GetProperty("Text");
                    return lines.Cast<object>().Select(x=>Clean((string)text.GetValue(x))).Where(x=>x.Length!=0).ToArray();
                }
            }
        }
    }

    internal sealed partial class Session
    {
        readonly SemaphoreSlim reading=new SemaphoreSlim(1,1);
        internal Window textView;

        void CloseText()
        {
            if (textView!=null) textView.Close();
        }
        async Task ReadText(string goal,CancellationToken token)
        {
            var selected=target;
            if (selected==null) {
                Status=T("Select a window in Apps first.","请先在“应用”中选择窗口。");
                return;
            }
            ForgetGuide();
            lastMark=null;
            await RestoreSelected(selected,token);
            var bounds=selected.Bounds();
            await AskWindow(selected,bounds,T("Read the visible text in ","识别以下窗口中的可见文字 ")+selected.App+" · "+selected.Title+
                T("\nCapture one window and use Windows OCR on this PC. It can include private messages. No upload.",
                  "\n仅在本机截取这一个窗口，使用 Windows 文字识别。可能包含私人消息，不上传。"),token);
            selected.CheckTitle();
            await Focus(selected,bounds,token);
            if (!reading.Wait(0)) throw new InvalidOperationException(T("A read is still finishing.","上次识别尚未结束。"));
            Status=T("Reading on this PC…","正在本机识别…");
            using (var limit=CancellationTokenSource.CreateLinkedTokenSource(token)) {
                var local=limit.Token;
                uint input=Native.Last;
                var scan=Task.Run(async ()=>{
                    byte[] bytes=null;
                    try {
                        local.ThrowIfCancellationRequested();
                        selected.CheckTitle();
                        if (input!=Native.Last) throw new OperationCanceledException();
                        bytes=selected.Capture(bounds,true);
                        return await LocalText.Lines(bytes,local);
                    } finally {
                        if (bytes!=null) Array.Clear(bytes,0,bytes.Length);
                        reading.Release();
                    }
                });
                try {
                    var finished=await Task.WhenAny(scan,Task.Delay(12000,token));
                    if (finished!=scan) {
                        limit.Cancel();
                        IgnoreLateRead(scan);
                        token.ThrowIfCancellationRequested();
                        Status=T("Reading timed out. No text saved.","识别超时，未保存内容。");
                        return;
                    }
                    var lines=await scan;
                    token.ThrowIfCancellationRequested();
                    selected.EnsureActive(bounds);
                    selected.CheckTitle();
                    if (selected!=target || Native.Last!=input) throw new OperationCanceledException();
                    if (lines==null) {
                        Status=T("Install a Windows OCR language first.","请先安装 Windows 文字识别语言。");
                    } else if (lines.Length==0) {
                        Status=T("No readable text in this window.","该窗口中没有识别到文字。");
                    } else {
                        voice.Dispose(); UpdateVoice();
                        ShowText(lines,LocalText.GroupQuery(goal));
                        Status=T("Local text ready. Close it to clear the view.","已在本机识别，关闭窗口即可清除结果。");
                    }
                } catch (OperationCanceledException) { throw; }
                catch (Exception) {
                    Status=T("Windows could not read this window. Check the OCR language or try a smaller window.",
                             "Windows 未能读取此窗口。请检查文字识别语言或缩小窗口后再试。");
                }
            }
        }
        static async void IgnoreLateRead(Task scan) { try { await scan; } catch (Exception) { } }

        void ShowText(string[] lines,bool group)
        {
            CloseText();
            var panel=Ui.Load("Text.xaml");
            textView=panel;
            panel.Owner=Bar;
            panel.Title=T("Window text · OpenSkydive","窗口文字 · OpenSkydive");
            var result=(TextBox)panel.FindName("Result");
            var search=(TextBox)panel.FindName("Search");
            var count=(TextBlock)panel.FindName("Count");
            var hint=(TextBlock)panel.FindName("Hint");
            var close=(Button)panel.FindName("Dismiss");
            var candidates=(CheckBox)panel.FindName("Candidates");
            candidates.Content=T("Possible group names only","只看可能的群名");
            candidates.IsChecked=group && lines.Any(LocalText.Candidate);
            ((TextBlock)panel.FindName("Heading")).Text=T("Window text","窗口文字");
            ((TextBlock)panel.FindName("Info")).Text=T(
                "Windows OCR · On this PC only. Check the original before using names or numbers. Only visible text is included.",
                "Windows 本机识别。只读当前可见文字，姓名和数字请对照原文。无法据此区分所有群聊。");
            hint.Text=T("Filter lines","搜索文字");
            System.Windows.Automation.AutomationProperties.SetName(search,hint.Text);
            close.Content=T("Close","关闭");
            Action update=()=>{
                string q=search.Text.Trim();
                hint.Visibility=q.Length>0 ? Visibility.Collapsed : Visibility.Visible;
                var found=lines.Where(x=>(candidates.IsChecked!=true || LocalText.Candidate(x)) &&
                    x.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                count.Text=found.Length+T(" lines"," 行");
                result.Text=String.Join(Environment.NewLine,found);
            };
            search.TextChanged+=(s,e)=>update();
            candidates.Click+=(s,e)=>update();
            if (group) ((TextBlock)panel.FindName("Info")).Text=lines.Any(LocalText.Candidate) ?
                T("Possible matches contain a group label or a trailing count. Check them against the visible window.",
                  "仅依据“群”字或末尾括号人数等线索筛选，可能包括消息片段，需核对原窗口。") :
                T("No group label or count found. Showing all visible lines on this PC.",
                  "未识别到群名或人数线索。下方显示本机识别到的所有可见文字。");
            update();
            close.Click+=(s,e)=>panel.Close();
            panel.Loaded+=(s,e)=>search.Focus();
            panel.PreviewKeyDown+=(s,e)=>{ if(e.Key==Key.Escape) { e.Handled=true; panel.Close(); } };
            panel.Closed+=(s,e)=>{
                if (textView==panel) textView=null;
                Array.Clear(lines,0,lines.Length);
                result.Clear();
            };
            panel.Show();
            panel.Activate();
        }
    }
}
