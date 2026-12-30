using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    internal sealed class Step
    {
        public string kind, text;
        public int x, y, x2, y2;
        internal int ScrollSteps=0;

        internal static bool ScrollDirection(string value)
        {
            return value=="up" || value=="down" || value=="left" || value=="right";
        }
        internal bool Horizontal { get { return text=="left" || text=="right"; } }
        internal bool Decrement { get { return text=="left" || text=="up"; } }
        internal int WheelDelta {
            get { return (text=="up" || text=="right" ? 120 : -120) * (ScrollSteps==0 ? 3 : ScrollSteps); }
        }

        public Step() { }
        public Step(string op, string arg = "") { kind = op; text = arg; }

        public bool IsMark { get { return kind == "point" || kind == "circle" || kind == "note"; } }
        public bool IsPointer { get { return kind == "click" || kind == "doubleclick" || kind == "rightclick" || kind == "drag"; } }
        public bool IsAction { get { return IsPointer || kind == "scroll" || kind == "key" || kind == "type" || kind == "arm"; } }

        public void Validate(bool model)
        {
            if (text == null) text = "";
            if (!IsMark && !IsAction && kind != "wait" && kind != "ask" && kind != "done")
                throw new InvalidOperationException(Ui.T("Unsupported action.","暂不支持该动作。"));
            if (model && kind == "arm") throw new InvalidOperationException(Ui.T("Use local mode for Arm Desk.","请使用本地模式操作 Arm Desk。"));
            if (x < 0 || x > 1000 || y < 0 || y > 1000 || x2 < 0 || x2 > 1000 || y2 < 0 || y2 > 1000)
                throw new InvalidOperationException(Ui.T("Point outside the window.","目标位置在窗口以外。"));
            if (kind == "key" && !Commands.Keys.ContainsKey(text)) throw new InvalidOperationException(Ui.T("Unsupported key.","暂不支持该按键。"));
            if (kind == "scroll" && (!ScrollDirection(text) || ScrollSteps<0 || ScrollSteps>12))
                throw new InvalidOperationException(Ui.T("Choose a scroll direction and 1 to 12 steps.","请选择滚动方向和 1 到 12 步。"));
            if (text.Length > 1024 || text.Any(c => char.IsControl(c) || (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069')))
                throw new InvalidOperationException(Ui.T("Use a single line of plain text (max 1024).","请使用单行纯文本，最多 1024 个字符。"));
        }
    }

    internal static class Commands
    {
        internal static readonly Dictionary<string, int> Keys = new Dictionary<string, int> {
            {"enter",13},{"tab",9},{"escape",27},{"backspace",8},{"space",32},{"delete",46},
            {"up",38},{"down",40},{"left",37},{"right",39},{"home",36},{"end",35},{"pageup",33},{"pagedown",34},
            {"f2",113},{"f5",116},
            {"ctrl+a",65},{"ctrl+z",90},{"ctrl+y",89},{"ctrl+s",83},{"ctrl+f",70},{"ctrl+l",76},
            {"ctrl+t",84},{"ctrl+r",82},{"ctrl+tab",9},{"ctrl+shift+tab",9},
            {"alt+left",37},{"alt+right",39},
            {"ctrl+enter",13},{"shift+enter",13},{"shift+tab",9}
        };

        internal static void ValidateMcpText(string text)
        {
            if (text == null || text.Length == 0)
                throw new InvalidOperationException(Ui.T("Text cannot be empty.", "输入文字不能为空。"));
            if (text.Length > 8192)
                throw new InvalidOperationException(Ui.T("Text exceeds the 8192-character limit.", "输入文字超过 8192 个字符上限。"));
            foreach (char c in text) {
                bool allowedWhitespace = c == '\n' || c == '\r' || c == '\t';
                if ((!allowedWhitespace && char.IsControl(c)) ||
                    (c >= '\u202a' && c <= '\u202e') ||
                    (c >= '\u2066' && c <= '\u2069')) {
                    throw new InvalidOperationException(Ui.T("Text contains disallowed control or bidi override characters.", "输入文字包含禁止的控制字符或双向覆盖字符。"));
                }
            }
        }
        internal static readonly string[] SpeechEn = {
            "stop", "clear", "open demo", "show me the legend", "circle dark mode", "turn on dark mode",
            "make it a bar chart", "switch to line chart", "move the legend to the right", "put the legend below",
            "click it", "show apps", "open apps", "read window text", "read group names", "read QQ group names", "read WeChat group names",
            "read calculator text", "read notepad text", "open WeChat", "open QQ", "restore WeChat", "restore QQ", "restore calculator", "restore notepad",
            "open Excel", "open PowerPoint", "open Word", "open Edge", "open Chrome", "open notepad", "open calculator", "scroll down", "scroll up", "scroll left", "scroll right", "open arm", "sort the blocks",
            "show me where dark mode is", "point to the bar chart", "switch to dark mode", "turn off dark mode",
            "where do I turn on dark mode", "how do I change the chart type", "can you turn it on for me",
            "actually put it on the right", "actually put it below", "cancel", "never mind", "hold on", "stop listening",
            "make it a column chart", "move the legend to the bottom", "put the legend on the right",
            "make it a column chart and move the legend to the right", "actually put it at the bottom"
        };
        internal static readonly string[] SpeechZh = {
            "停止", "清除", "打开演示", "指出图例", "圈出深色模式", "打开深色模式", "切换成柱状图",
            "切换成折线图", "图例移到右边", "图例放下面", "点击它", "打开应用列表", "显示应用列表", "读取窗口文字", "查看群名", "查看微信群名", "查看扣扣群名",
            "看一下微信群名", "看一下扣扣群名", "查看一下微信群名", "查看一下扣扣群名",
            "读取微信窗口文字", "读取扣扣窗口文字", "读取计算器文字", "读取记事本窗口文字", "打开微信", "打开QQ", "恢复微信", "恢复QQ", "打开 Q Q", "恢复 Q Q", "打开扣扣", "恢复扣扣",
            "打开腾讯QQ", "打开 Excel", "打开 PowerPoint", "打开 Word", "打开谷歌浏览器", "恢复计算器", "恢复记事本", "打开记事本", "打开计算器", "向下滚动", "向上滚动", "向左滚动", "向右滚动", "打开机械臂", "全部分拣",
            "深色模式在哪里", "改成柱状图", "改成折线图", "圈出柱状图", "关闭深色模式", "不，右边", "改到下面", "停一下", "停下", "取消", "关闭麦克风",
            "在哪里打开深色模式", "怎么改图表类型", "帮我打开它",
            "把图表改成柱状图", "图例放右边", "图例放到底部", "再改到底部", "改到底部",
            "把图表改成柱状图图例放右边", "把图例移到底部", "改成条形图"
        };

        static string Tail(string input, string pattern)
        {
            var m = Regex.Match(input, @"^(?:" + pattern + @")\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value.Trim().Trim('"','“','”') : null;
        }

        internal static string Normalize(string input)
        {
            string q=Regex.Replace(input.Trim().ToLowerInvariant().TrimEnd('?', '？', '。', '!', '！','.'), @"\s+", " ");
            q=Regex.Replace(q, @"(?<=[\u3400-\u9FFF]) (?=[\u3400-\u9FFF])", "");
            return Regex.Replace(q, @"^(?:please |can you |could you |would you |请帮我|请|帮我)", "");
        }

        internal static bool IsStop(string input)
        {
            return Regex.IsMatch(Normalize(input),@"^(?:stop(?: now| listening)?|cancel|pause|hold on|never mind|nevermind|停止|停下|停一下|先停一下|暂停|取消|算了|别动|停止聆听|关闭麦克风)$");
        }

        internal static string Correction(string input)
        {
            var match=Regex.Match(input.Trim(),@"^(?:(?:no|actually|instead|wait)[,， ]+|(?:不对|不|等等|改口)[,， ]+)(.+)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        const string LegendLabel=@"\b(legend|(chart|colou?r) key)\b|图例|颜色说明";
        const string BarLabel=@"\b(bars?|column) (graph|chart|plot)s?\b|柱[状形]?图|条形(统计)?图|竖条图";
        const string LineLabel=@"\bline (chart|graph|plot)s?\b|折线图";
        const string DarkLabel=@"\b(dark|night) (mode|theme)\b|(深色|暗黑|暗色|夜间)(模式|主题)";

        const string DarkOff=@"(?:关(?:闭|掉)?(?:一下)?(?:这个|那个|当前的?)?(?:深色|夜间|暗黑|暗色)(?:模式|主题)|"
            + @"(?:深色|夜间|暗黑|暗色)(?:模式|主题)(?:给我)?关(?:闭|掉)?(?:一下)?(?:吧|呗|了)?$)";

        // Resolve the named Practice control before considering an edit.
        // Word boundaries keep "highlight" from matching "light".
        static string PracticeGuide(string q)
        {
            if (!Regex.IsMatch(q,@"\b(where|whereabouts|which|how|find|locate|location|show me|point\w*|highlight\w*|circle|mark|outline|frame|box|ring|looking for)\b|"
                + @"在哪|哪里|哪儿|哪个|哪一|什么地方|什么位置|怎么|如何|指[出向一给]|教我|找(?:一下|[找到不下])|圈|框|标[出一亮明]|高亮|定位")) return null;
            if (Regex.IsMatch(q,@"\b(don['’]t|do not|never) (point|mark|highlight|circle|show)\b|(?:不要|别|勿|不准|不许|不得|不允许)(?:指|圈|标|高亮)")) return null;
            // A request can mention a different control before the mark.
            // Resolve the positive instruction first, e.g. "leave the line
            // chart alone and just mark the bar chart".
            var focus=Regex.Match(q,@"\b(?:mark|circle|highlight|point (?:out|to)|show me)\b|圈出|标[出亮明]|高亮|指出");
            if (focus.Success && focus.Index>0) {
                string requested=PracticeLabel(q.Substring(focus.Index));
                if (requested!=null) return requested;
            }
            return PracticeLabel(q);
        }

        static string PracticeLabel(string q)
        {
            if (Regex.IsMatch(q,@"\b(dark|night)\b|深色|暗黑|暗色|夜间")) return Ui.T("Dark mode","深色模式");
            if (Regex.IsMatch(q,@"\blight\b|浅色")) return Ui.T("Light mode","浅色模式");
            if (Regex.IsMatch(q,LegendLabel)) return Ui.T("Legend","图例");
            if (Regex.IsMatch(q,LineLabel)) return Ui.T("Line chart","折线图");
            if (Regex.IsMatch(q,BarLabel+"|chart type|图表类型")) return Ui.T("Bar chart","柱状图");
            if (Regex.IsMatch(q,@"\breset\b|重置")) return Ui.T("Reset","重置");
            return null;
        }

        internal static bool DeclinesPracticeAction(string q)
        {
            return Regex.IsMatch(q,@"\b(no|not|never|without|avoid|cancel|stop|wait|abort|ignore|skip|hold on|hands off|quot\w*|example|whether|what|why|does|did|should|question|mention\w*|discuss\w*|describ\w*|forbid\w*)\b|n['’]t\b|"
                + @"^(is|are|would)\b|[“”""「」]|别|不要|不用|先不|不必|不能|不想|不打算|不希望|不需要|不让|不准|不许|不得|不允许|不可|不该|不应|保持原样|维持原状|保持不变|没(?:有)?(?:打算|想|要|准备)|禁止|勿|取消|停止|等等|等一下|引用|引述|转述|提到|提及|讨论|谈论|谈到|听说|描述|举例|示例|是否|要不要|什么|是不是|多少|为何");
        }

        // A control name in a sentence is not sufficient to change the chart.
        // Keep standalone command names, compound edits and short corrections.
        static bool RequestsPracticeEdit(string q)
        {
            return Regex.IsMatch(q,@"\b(turn|switch|set|put|place|show|move|relocate|shift|make|change|convert|swap|activate|enable|disable|use|apply|toggle|flip|display|dock|want)\b|"
                // A single character like 开 (also in 开会) or 调 (调查)
                // is too weak. Require a verb, direction or adjacent control.
                + @"打开|开启|开起来|关闭|启用|切换|使用|想要|"
                + @"(?:改|调|放|移|挪|换|切|设|转|变)(?:整|动|换|放|置)?(?:一下)?(?:为|成|到|在|向|右|下|底)|"
                + @"(?:往|向)(?:右|下)(?:边|侧|方)?(?:挪|移)|"
                + @"(?:改|调|换|切|开)(?:一下)?(?=柱|条形|竖条|折线|深色|浅色|暗黑|暗色|夜间|图例)|"
                + @"(?:模式|主题)(?:给我)?开(?:一下)?(?:吧|呗)?$")
                || Regex.IsMatch(q,DarkOff)
                || Regex.IsMatch(q,@"^(?:"+BarLabel+"|"+LineLabel+@") (?:in)?to ")
                || Regex.IsMatch(q,@"^(?:(?:dark|night|light) mode (?:on|off)|legend (?:to |on )?(?:the )?(?:right|bottom|below))\b")
                || Regex.IsMatch(q,@"^((dark|light) (mode|theme)|(bar|column|line) (chart|graph)|reset|"
                + @"重置|柱状图|柱形图|条形图|折线图|深色模式|浅色模式|图例(右边|下面|底部))$");
        }

        // An incomplete transcript is only allowed to return a label. It never
        // creates an executable desktop action or uploads an image.
        internal static string PreviewLabel(string input,bool demo)
        {
            var steps=Parse(input,demo,false);
            if (steps.Count==0) return null;
            var s=steps[steps.Count-1];
            if (s.kind=="circle" || s.kind=="point" || s.kind=="click")
                return s.text.Length>0 && s.text.Length<=96 ? s.text : null;
            if (demo && s.kind=="chart") {
                switch(s.text) {
                    case "bars": return Ui.T("Bar chart","柱状图");
                    case "line": return Ui.T("Line chart","折线图");
                    case "dark": return Ui.T("Dark mode","深色模式");
                    case "light": return Ui.T("Light mode","浅色模式");
                    case "right": case "below": return Ui.T("Legend","图例");
                }
            }
            return null;
        }

        internal static List<Step> Parse(string input, bool demo, bool arm)
        {
            string s = input.Trim();
            string amendment=Correction(s);
            if (!arm && amendment!=null) s=amendment;
            string q = Normalize(s);
            var steps = new List<Step>();
            string arg;
            if (IsStop(s)) steps.Add(new Step("stop"));
            else if (Regex.IsMatch(q, "^(clear|clear (the )?(drawing|pointer|note|marks|annotations)|清除|清除标注|清空标注)$")) steps.Add(new Step("clear"));
            else if (Regex.IsMatch(q, "^(demo|open demo|try demo|open practice|打开演示|演示|打开练习|练习)$")) steps.Add(new Step("demo"));
            else if (Regex.IsMatch(q, "^(open (the )?(robot|arm|arm desk)|打开机械臂|打开仿真)$")) steps.Add(new Step("openarm"));
            else if ((arg=AppCatalog.Request(q))!=null) steps.Add(new Step("launch",arg));
            else if ((arg = Tail(s, @"(?:(?:can you |could you |would you |please )?(?:type|write|insert) |(?:请帮我|请|帮我)?(?:输入|写入))")) != null) steps.Add(new Step("type", arg));
            else if ((arg = Tail(s, @"(?:note|annotate) |标注|备注")) != null) steps.Add(new Step("note", arg) { x = 500, y = 320 });
            else if ((arg = Tail(s, @"(?:arm|robot)(?:,\s*| )|机械臂[，, ]*")) != null) steps.Add(new Step("arm", arg));
            else if (Regex.IsMatch(q, "^(scroll down|向下滚动|下滚|往下翻)$")) steps.Add(new Step("scroll","down") { x=500, y=500 });
            else if (Regex.IsMatch(q, "^(scroll up|向上滚动|上滚|往上翻)$")) steps.Add(new Step("scroll","up") { x=500, y=500 });
            else if (Regex.IsMatch(q, "^(scroll left|向左滚动|左滚)$")) steps.Add(new Step("scroll","left") { x=500, y=500 });
            else if (Regex.IsMatch(q, "^(scroll right|向右滚动|右滚)$")) steps.Add(new Step("scroll","right") { x=500, y=500 });
            else if ((arg = Tail(q, "press |按下|按")) != null) steps.Add(new Step("key", arg == "回车" ? "enter" : arg));
            else if (demo && (arg=Tail(s, "title it |set title to |标题改成|标题改为"))!=null) steps.Add(new Step("chart","title:" + arg));
            else if (demo && (arg=PracticeGuide(q))!=null)
                steps.Add(new Step(Regex.IsMatch(q,@"\b(circle|mark)\b|圈|框") ? "circle" : "point",arg));
            else if (demo && DeclinesPracticeAction(q)) return steps;
            else if (Regex.IsMatch(q,"^((?:do it|click it|click that|turn it on)(?: for me)?|点击它|点它|打开它|执行)$")) steps.Add(new Step("again"));
            else if ((arg = Tail(q, @"(?:point to|show me where|show me|where is|where's|find|highlight) (?:the )?|指出|找到|指向|帮我找|请问")) != null)
                steps.Add(new Step("point", Regex.Replace(arg, @" is$|在哪里$|在哪儿$|在哪$", "")));
            else if (Regex.IsMatch(q, @"^.+(?:在哪里|在哪儿|在哪)$"))
                steps.Add(new Step("point", Regex.Replace(q, @"在哪里$|在哪儿$|在哪$", "")));
            else if ((arg = Tail(q, @"(?:circle|mark) (?:the )?|圈出|圈一下")) != null) steps.Add(new Step("circle",arg));
            else if ((arg = Tail(q, @"(?:click|select|choose) (?:the )?|点击|点选")) != null) steps.Add(new Step("click",arg));
            else if (arm) steps.Add(new Step("arm", s));
            else if (demo && (amendment!=null || RequestsPracticeEdit(q))) {
                // A conversion has a source and a destination. Never run both edits.
                bool bars=Regex.IsMatch(q,BarLabel), line=Regex.IsMatch(q,LineLabel);
                if (bars && line) {
                    if (Regex.IsMatch(q,@"\b(or|versus|vs)\b|或|还是")) return steps;
                    string destination=@"(?:\b(?:in)?to (?:a |the )?|(?:改|换|变|转|设)(?:成|为|到))";
                    bars=Regex.IsMatch(q,destination+"(?:"+BarLabel+")");
                    line=Regex.IsMatch(q,destination+"(?:"+LineLabel+")");
                    if (bars==line) return steps;
                }
                if (bars) steps.Add(new Step("chart","bars"));
                else if (line) steps.Add(new Step("chart","line"));
                if (amendment!=null || Regex.IsMatch(q,LegendLabel+"|^再?改到|^放到|^put it|^move it")) {
                    if (Regex.IsMatch(q, @"\bright\b(?! now)|右")) steps.Add(new Step("chart","right"));
                    else if (Regex.IsMatch(q, "below|bottom|under|下面|下方|到底|底部|下$")) steps.Add(new Step("chart","below"));
                }
                if (Regex.IsMatch(q, "light mode|light theme|turn off (the )?(dark|night) (mode|theme)|disable (dark|night) mode|(dark|night) mode off|浅色模式") || Regex.IsMatch(q,DarkOff)) steps.Add(new Step("chart","light"));
                else if (Regex.IsMatch(q,DarkLabel)) steps.Add(new Step("chart","dark"));
                if (q == "reset" || q == "重置") steps.Add(new Step("chart","reset"));
            }
            return steps;
        }
    }
}
