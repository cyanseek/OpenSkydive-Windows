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
            if (kind == "scroll" && text != "up" && text != "down") throw new InvalidOperationException(Ui.T("Scroll up or down.","请指定向上或向下滚动。"));
            if (text.Length > 1024 || text.Any(c => char.IsControl(c) || (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069')))
                throw new InvalidOperationException(Ui.T("Use a single line of plain text (max 1024).","请使用单行纯文本，最多 1024 个字符。"));
        }
    }

    internal static class Commands
    {
        internal static readonly Dictionary<string, int> Keys = new Dictionary<string, int> {
            {"enter",13},{"tab",9},{"escape",27},{"backspace",8},{"up",38},{"down",40},{"left",37},{"right",39},
            {"home",36},{"end",35},{"ctrl+a",65},{"ctrl+z",90}
        };
        internal static readonly string[] SpeechEn = {
            "stop", "clear", "open demo", "show me the legend", "circle dark mode", "turn on dark mode",
            "make it a bar chart", "switch to line chart", "move the legend to the right", "put the legend below",
            "click it", "open notepad", "open calculator", "scroll down", "scroll up", "open arm", "sort the blocks",
            "show me where dark mode is", "point to the bar chart", "switch to dark mode", "turn off dark mode",
            "where do I turn on dark mode", "how do I change the chart type", "can you turn it on for me",
            "actually put it on the right", "actually put it below", "cancel", "never mind", "hold on", "stop listening",
            "make it a column chart", "move the legend to the bottom", "put the legend on the right",
            "make it a column chart and move the legend to the right", "actually put it at the bottom"
        };
        internal static readonly string[] SpeechZh = {
            "停止", "清除", "打开演示", "指出图例", "圈出深色模式", "打开深色模式", "切换成柱状图",
            "切换成折线图", "图例移到右边", "图例放下面", "点击它", "打开记事本", "打开计算器", "向下滚动", "向上滚动", "打开机械臂", "全部分拣",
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

        static string PracticeGuide(string q)
        {
            if (!Regex.IsMatch(q,@"^(?:where\b|how\b|which\b|show me\b|point to\b|哪里|在哪|怎么|如何|指[出向]|教我)|在哪里|在哪儿|怎么|如何")) return null;
            if (Regex.IsMatch(q,@"dark|深色|暗黑")) return Ui.T("Dark mode","深色模式");
            if (Regex.IsMatch(q,@"light|浅色")) return Ui.T("Light mode","浅色模式");
            if (Regex.IsMatch(q,@"legend|图例")) return Ui.T("Legend","图例");
            if (Regex.IsMatch(q,@"line chart|折线图")) return Ui.T("Line chart","折线图");
            if (Regex.IsMatch(q,@"chart type|bar chart|柱状图|柱形图|图表类型|条形图")) return Ui.T("Bar chart","柱状图");
            if (Regex.IsMatch(q,@"reset|重置")) return Ui.T("Reset","重置");
            return null;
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
            else if (Regex.IsMatch(q, "^(open notepad|打开记事本)$")) steps.Add(new Step("launch", "notepad.exe"));
            else if (Regex.IsMatch(q, "^(open calculator|打开计算器)$")) steps.Add(new Step("launch", "calc.exe"));
            else if (Regex.IsMatch(q, "^(open paint|打开画图)$")) steps.Add(new Step("launch", "mspaint.exe"));
            else if ((arg = Tail(s, @"(?:(?:can you |could you |would you |please )?(?:type|write|insert) |(?:请帮我|请|帮我)?(?:输入|写入))")) != null) steps.Add(new Step("type", arg));
            else if ((arg = Tail(s, @"(?:note|annotate) |标注|备注")) != null) steps.Add(new Step("note", arg) { x = 500, y = 320 });
            else if ((arg = Tail(s, @"(?:arm|robot)(?:,\s*| )|机械臂[，, ]*")) != null) steps.Add(new Step("arm", arg));
            else if (Regex.IsMatch(q, "^(scroll down|向下滚动|下滚|往下翻)$")) steps.Add(new Step("scroll","down") { x=500, y=500 });
            else if (Regex.IsMatch(q, "^(scroll up|向上滚动|上滚|往上翻)$")) steps.Add(new Step("scroll","up") { x=500, y=500 });
            else if ((arg = Tail(q, "press |按下|按")) != null) steps.Add(new Step("key", arg == "回车" ? "enter" : arg));
            else if (demo && (arg=PracticeGuide(q))!=null) steps.Add(new Step("point",arg));
            else if (Regex.IsMatch(q,"^((?:do it|click it|click that|turn it on)(?: for me)?|点击它|点它|打开它|执行)$")) steps.Add(new Step("again"));
            else if ((arg = Tail(q, @"(?:point to|show me where|show me|where is|where's|find|highlight) (?:the )?|指出|找到|指向|帮我找|请问")) != null)
                steps.Add(new Step("point", Regex.Replace(arg, @" is$|在哪里$|在哪儿$|在哪$", "")));
            else if (Regex.IsMatch(q, @"^.+(?:在哪里|在哪儿|在哪)$"))
                steps.Add(new Step("point", Regex.Replace(q, @"在哪里$|在哪儿$|在哪$", "")));
            else if ((arg = Tail(q, @"(?:circle|mark) (?:the )?|圈出|圈一下")) != null) steps.Add(new Step("circle",arg));
            else if ((arg = Tail(q, @"(?:click|select|choose) (?:the )?|点击|点选")) != null) steps.Add(new Step("click",arg));
            else if (arm) steps.Add(new Step("arm", s));
            else if (demo) {
                if ((arg = Tail(s, "title it |set title to |标题改成|标题改为")) != null) steps.Add(new Step("chart", "title:" + arg));
                else {
                    if (Regex.IsMatch(q, @"\b(bar|bars|column) (graph|chart)\b|柱状图|柱形图|条形图")) steps.Add(new Step("chart","bars"));
                    if (Regex.IsMatch(q, @"\bline (graph|chart)\b|折线图")) steps.Add(new Step("chart","line"));
                    if (amendment!=null || Regex.IsMatch(q, "legend|图例|^再?改到|^放到|^put it|^move it")) {
                        if (Regex.IsMatch(q, @"\bright\b|右")) steps.Add(new Step("chart","right"));
                        else if (Regex.IsMatch(q, "below|bottom|under|下|底部")) steps.Add(new Step("chart","below"));
                    }
                    if (Regex.IsMatch(q, "light mode|light theme|turn off (the )?dark mode|disable dark mode|浅色模式|关闭深色")) steps.Add(new Step("chart","light"));
                    else if (Regex.IsMatch(q, "dark mode|dark theme|深色模式|暗黑模式")) steps.Add(new Step("chart","dark"));
                    if (q == "reset" || q == "重置") steps.Add(new Step("chart","reset"));
                }
            }
            return steps;
        }
    }
}
