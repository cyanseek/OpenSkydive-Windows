using System;
using System.Collections;
using System.Collections.Generic;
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
    internal sealed class OcrWordBox
    {
        internal string Text;
        internal int Left, Top, Right, Bottom;
        internal int X { get { return (Left + Right) / 2; } }
        internal int Y { get { return (Top + Bottom) / 2; } }
    }

    internal sealed class OcrTextItem
    {
        internal string Text;
        internal int Left, Top, Right, Bottom;
        internal int X { get { return (Left + Right) / 2; } }
        internal int Y { get { return (Top + Bottom) / 2; } }
        internal OcrWordBox[] Words;
    }

    // Late binding keeps the offline build usable on PCs without a Windows OCR language.
    internal static class LocalText
    {
        // Only an exact request with a known name can both open an app and
        // request a local read. This grammar does not execute general chains.
        static readonly Regex direct=new Regex(
            @"^(?:read (?:visible |window |on[- ]screen )?text|read (?<group>group (?:chat )?names)|(?:本地)?(?:读取|识别|读出)(?:窗口|画面|屏幕|可见)?(?:文字|文本)|(?:查看|读取|识别|看)(?:一下)?(?<group>群(?:聊)?名(?:称)?))$");
        static readonly Regex named=new Regex(
            @"^(?:(?:read|show) (?:the )?(?<name>.+?) (?:(?:visible |window )?text|(?<group>group (?:chat )?names))|read (?:window )?text (?:in|from) (?:the )?(?<name>.+?)|(?:查看|读取|识别|读出|看)(?:一下)?\s*(?<name>.+?)\s*(?:的)?(?:(?:窗口|画面|可见)?(?:文字|文本)|(?<group>群(?:聊)?名(?:称)?)))$");
        static readonly Regex pair=new Regex(
            @"^(?<open>.+?)(?:\s*[,，]\s*(?:然后|再|then )?|\s+and (?:then )?|(?:并|然后|再))(?<read>.+)$");
        internal static bool TryParse(string phrase,out string key,out bool group)
        {
            key=null;
            group=false;
            if (String.IsNullOrWhiteSpace(phrase) || phrase.Length>256 || phrase.Any(Char.IsControl)) return false;
            string q=Commands.Normalize(phrase);
            var m=direct.Match(q);
            if (!m.Success) {
                m=named.Match(q);
                if (m.Success) {
                    key=AppCatalog.Key(AppCatalog.AppPhrase(m.Groups["name"].Value));
                } else {
                    var p=pair.Match(q);
                    if (!p.Success) return false;
                    key=AppCatalog.Request(p.Groups["open"].Value);
                    m=direct.Match(p.Groups["read"].Value);
                }
                if (key==null || !m.Success || (m.Groups["group"].Success && key!=AppCatalog.QQ && key!=AppCatalog.WeChat)) {
                    key=null;
                    return false;
                }
            }
            group=m.Groups["group"].Success;
            return true;
        }
        internal static bool Requested(string phrase)
        {
            string key; bool group;
            return TryParse(phrase,out key,out group);
        }
        internal static bool GroupQuery(string phrase)
        {
            string key; bool group;
            return TryParse(phrase,out key,out group) && group;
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
        static int ClampNorm(double v)
        {
            int n = (int)Math.Round(v);
            return n < 0 ? 0 : (n > 1000 ? 1000 : n);
        }
        static double ReadRectNumber(Type rectType, object rectObj, string name)
        {
            var prop = rectType.GetProperty(name);
            if (prop != null) return Convert.ToDouble(prop.GetValue(rectObj));
            var field = rectType.GetField(name);
            if (field != null) return Convert.ToDouble(field.GetValue(rectObj));
            return 0.0;
        }

        internal static async Task<OcrTextItem[]> LinesWithBoxes(byte[] png, CancellationToken token)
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
                double imgW = Math.Max(1.0, Convert.ToDouble(decoderType.GetProperty("PixelWidth").GetValue(decoder)));
                double imgH = Math.Max(1.0, Convert.ToDouble(decoderType.GetProperty("PixelHeight").GetValue(decoder)));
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
                    var lineType=Win("Media.Ocr.OcrLine");
                    var textProp=lineType.GetProperty("Text");
                    var wordsProp=lineType.GetProperty("Words");
                    var wordType=Win("Media.Ocr.OcrWord");
                    var wordTextProp=wordType.GetProperty("Text");
                    var wordRectProp=wordType.GetProperty("BoundingRect");
                    var rectType=wordRectProp.PropertyType;

                    var output=new List<OcrTextItem>();
                    foreach (var lineObj in lines) {
                        string lineText=Clean((string)textProp.GetValue(lineObj));
                        if (lineText.Length==0) continue;
                        var wordList=new List<OcrWordBox>();
                        double minX=Double.MaxValue, minY=Double.MaxValue, maxX=0, maxY=0;
                        var wordsEnum=wordsProp != null ? (IEnumerable)wordsProp.GetValue(lineObj) : null;
                        if (wordsEnum != null) {
                            foreach (var wObj in wordsEnum) {
                                string wt=((string)wordTextProp.GetValue(wObj) ?? "").Trim();
                                if (wt.Length==0) continue;
                                var br=wordRectProp.GetValue(wObj);
                                var bt=br != null ? br.GetType() : rectType;
                                double wx=ReadRectNumber(bt, br, "X");
                                double wy=ReadRectNumber(bt, br, "Y");
                                double ww=ReadRectNumber(bt, br, "Width");
                                double wh=ReadRectNumber(bt, br, "Height");
                                if (wx<minX) minX=wx;
                                if (wy<minY) minY=wy;
                                if (wx+ww>maxX) maxX=wx+ww;
                                if (wy+wh>maxY) maxY=wy+wh;
                                wordList.Add(new OcrWordBox {
                                    Text = wt,
                                    Left = ClampNorm(1000.0 * wx / imgW),
                                    Top = ClampNorm(1000.0 * wy / imgH),
                                    Right = ClampNorm(1000.0 * (wx + ww) / imgW),
                                    Bottom = ClampNorm(1000.0 * (wy + wh) / imgH)
                                });
                            }
                        }
                        if (minX==Double.MaxValue) { minX=0; minY=0; maxX=imgW; maxY=imgH; }
                        output.Add(new OcrTextItem {
                            Text = lineText,
                            Left = ClampNorm(1000.0 * minX / imgW),
                            Top = ClampNorm(1000.0 * minY / imgH),
                            Right = ClampNorm(1000.0 * maxX / imgW),
                            Bottom = ClampNorm(1000.0 * maxY / imgH),
                            Words = wordList.ToArray()
                        });
                    }
                    return output.ToArray();
                }
            }
        }

        internal static async Task<string[]> Lines(byte[] png,CancellationToken token)
        {
            var items = await LinesWithBoxes(png, token).ConfigureAwait(false);
            return items == null ? null : items.Select(x => x.Text).ToArray();
        }

        static string CompactForMatch(string s)
        {
            if (String.IsNullOrWhiteSpace(s)) return "";
            return Regex.Replace(Clean(s), @"\s+", "").ToLowerInvariant();
        }

        /// Finds the tightest matching OCR item (word-span if inside a longer line, or full line)
        /// matching query case-insensitively. Negative matchIndex selects from the end (-1 = last).
        internal static OcrTextItem FindTextMatch(OcrTextItem[] items, string query, int matchIndex = 0)
        {
            if (items == null || items.Length == 0 || String.IsNullOrWhiteSpace(query)) return null;
            string qRaw = Clean(query).ToLowerInvariant();
            string qCompact = CompactForMatch(query);
            var matches = new List<OcrTextItem>();

            foreach (var item in items) {
                if (item == null || String.IsNullOrEmpty(item.Text)) continue;
                string tRaw = item.Text.ToLowerInvariant();
                string tCompact = CompactForMatch(item.Text);
                if (!tRaw.Contains(qRaw) && !tCompact.Contains(qCompact)) continue;

                // Try narrowing down to exact contiguous words within this line so "Cancel   OK" clicks "OK"!
                OcrTextItem tightened = null;
                if (item.Words != null && item.Words.Length > 1) {
                    int bestLen = Int32.MaxValue;
                    for (int i = 0; i < item.Words.Length; i++) {
                        string acc = "";
                        int l = 1000, t = 1000, r = 0, b = 0;
                        for (int j = i; j < item.Words.Length; j++) {
                            var w = item.Words[j];
                            acc += CompactForMatch(w.Text);
                            if (w.Left < l) l = w.Left;
                            if (w.Top < t) t = w.Top;
                            if (w.Right > r) r = w.Right;
                            if (w.Bottom > b) b = w.Bottom;
                            if (acc.Contains(qCompact)) {
                                if (acc.Length < bestLen) {
                                    bestLen = acc.Length;
                                    tightened = new OcrTextItem {
                                        Text = Clean(String.Join(" ", item.Words.Skip(i).Take(j - i + 1).Select(x => x.Text).ToArray())),
                                        Left = l, Top = t, Right = r, Bottom = b,
                                        Words = item.Words.Skip(i).Take(j - i + 1).ToArray()
                                    };
                                }
                                break;
                            }
                        }
                    }
                }
                matches.Add(tightened ?? item);
            }
            if (matches.Count == 0) return null;
            int idx = matchIndex < 0 ? matches.Count + matchIndex : matchIndex;
            if (idx < 0) idx = 0;
            if (idx >= matches.Count) idx = matches.Count - 1;
            return matches[idx];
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
        async Task ReadText(bool group,CancellationToken token)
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
            hud.Show(bounds,AgentHudMode.Observing,selected.App,T("Local OCR","本机 OCR 读取"),0,true);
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
                        hud.Hide();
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
                    hud.Hide();
                    if (lines==null) {
                        Status=T("Install a Windows OCR language first.","请先安装 Windows 文字识别语言。");
                    } else if (lines.Length==0) {
                        Status=T("No readable text in this window.","该窗口中没有识别到文字。");
                    } else {
                        voice.Dispose(); UpdateVoice();
                        ShowText(lines,group);
                        Status=T("Local text ready. Close it to clear the view.","已在本机识别，关闭窗口即可清除结果。");
                    }
                } catch (OperationCanceledException) { hud.Hide(); throw; }
                catch (Exception) {
                    hud.Hide();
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
            candidates.IsChecked=group;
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
                count.Text=found.Length+T(found.Length==1 ? " line" : " lines"," 行");
                result.Text=String.Join(Environment.NewLine,found);
            };
            search.TextChanged+=(s,e)=>update();
            candidates.Click+=(s,e)=>update();
            if (group) ((TextBlock)panel.FindName("Info")).Text=lines.Any(LocalText.Candidate) ?
                T("Possible matches contain a group label or a trailing count. Check them against the visible window.",
                  "仅依据“群”字或末尾括号人数等线索筛选，可能包括消息片段，需核对原窗口。") :
                T("No likely group names found. Uncheck the filter to show all visible lines.",
                  "未找到可能的群名。取消勾选后可查看全部可见文字。");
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
