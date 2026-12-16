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
                throw new InvalidOperationException("Unsupported action.");
            if (model && kind == "arm") throw new InvalidOperationException("Use local mode for Arm Desk.");
            if (x < 0 || x > 1000 || y < 0 || y > 1000 || x2 < 0 || x2 > 1000 || y2 < 0 || y2 > 1000)
                throw new InvalidOperationException("Point outside the window.");
            if (kind == "key" && !Commands.Keys.ContainsKey(text)) throw new InvalidOperationException("Unsupported key.");
            if (kind == "scroll" && text != "up" && text != "down") throw new InvalidOperationException("Scroll up or down.");
            if (text.Length > 1024 || text.Any(c => char.IsControl(c) || (c >= '\u202a' && c <= '\u202e') || (c >= '\u2066' && c <= '\u2069')))
                throw new InvalidOperationException("Use a single line of plain text (max 1024).");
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
            "click it", "open notepad", "open calculator", "scroll down", "scroll up", "open arm", "sort the blocks"
        };
        internal static readonly string[] SpeechZh = {
            "停止", "清除", "打开演示", "指出图例", "圈出深色模式", "打开深色模式", "切换成柱状图",
            "切换成折线图", "图例移到右边", "图例放下面", "点击它", "打开记事本", "打开计算器", "向下滚动", "向上滚动", "打开机械臂", "全部分拣"
        };

        static string Tail(string input, string pattern)
        {
            var m = Regex.Match(input, @"^(?:" + pattern + @")\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value.Trim().Trim('"','“','”') : null;
        }

        internal static List<Step> Parse(string input, bool demo, bool arm)
        {
            string s = input.Trim();
            string q = Regex.Replace(s.ToLowerInvariant().TrimEnd('?', '？', '。', '!', '！','.'), @"\s+", " ");
            q = Regex.Replace(q, @"^(?:please |can you |could you |请帮我|请|帮我)", "");
            var steps = new List<Step>();
            string arg;
            if (Regex.IsMatch(q, "^(stop|cancel|pause|停止|停下|暂停|取消)$")) steps.Add(new Step("stop"));
            else if (Regex.IsMatch(q, "^(clear|clear (the )?(drawing|pointer|note|marks|annotations)|清除|清除标注|清空标注)$")) steps.Add(new Step("clear"));
            else if (Regex.IsMatch(q, "^(demo|open demo|try demo|open practice|打开演示|演示|打开练习|练习)$")) steps.Add(new Step("demo"));
            else if (Regex.IsMatch(q, "^(open (the )?(robot|arm|arm desk)|打开机械臂|打开仿真)$")) steps.Add(new Step("openarm"));
            else if (Regex.IsMatch(q, "^(open notepad|打开记事本)$")) steps.Add(new Step("launch", "notepad.exe"));
            else if (Regex.IsMatch(q, "^(open calculator|打开计算器)$")) steps.Add(new Step("launch", "calc.exe"));
            else if (Regex.IsMatch(q, "^(open paint|打开画图)$")) steps.Add(new Step("launch", "mspaint.exe"));
            else if ((arg = Tail(s, @"(?:type|write|insert) |输入|写入")) != null) steps.Add(new Step("type", arg));
            else if ((arg = Tail(s, @"(?:note|annotate) |标注|备注")) != null) steps.Add(new Step("note", arg) { x = 500, y = 320 });
            else if ((arg = Tail(s, @"(?:arm|robot) |机械臂")) != null) steps.Add(new Step("arm", arg));
            else if (Regex.IsMatch(q, "^(scroll down|向下滚动|下滚|往下翻)$")) steps.Add(new Step("scroll","down") { x=500, y=500 });
            else if (Regex.IsMatch(q, "^(scroll up|向上滚动|上滚|往上翻)$")) steps.Add(new Step("scroll","up") { x=500, y=500 });
            else if ((arg = Tail(q, "press |按下|按")) != null) steps.Add(new Step("key", arg == "回车" ? "enter" : arg));
            else if (Regex.IsMatch(q,"^(do it|click it|click that|turn it on|点击它|点它|执行)$")) steps.Add(new Step("again"));
            else if ((arg = Tail(q, @"(?:point to|show me where|show me|where is|find|highlight) (?:the )?|指出|找到|指向|帮我找")) != null)
                steps.Add(new Step("point", Regex.Replace(arg, " is$", "")));
            else if ((arg = Tail(q, @"(?:circle|mark) (?:the )?|圈出|圈一下")) != null) steps.Add(new Step("circle",arg));
            else if ((arg = Tail(q, @"(?:click|select|choose) (?:the )?|点击|点选")) != null) steps.Add(new Step("click",arg));
            else if (arm) steps.Add(new Step("arm", s));
            else if (demo) {
                if ((arg = Tail(s, "title it |set title to |标题改成|标题改为")) != null) steps.Add(new Step("chart", "title:" + arg));
                else {
                    if (Regex.IsMatch(q, @"\b(bar|bars|column) (graph|chart)\b|柱状图|柱形图|条形图")) steps.Add(new Step("chart","bars"));
                    if (Regex.IsMatch(q, @"\bline (graph|chart)\b|折线图")) steps.Add(new Step("chart","line"));
                    if (Regex.IsMatch(q, "legend|图例|^actually|^不，|^改到")) {
                        if (Regex.IsMatch(q, @"\bright\b|右")) steps.Add(new Step("chart","right"));
                        else if (Regex.IsMatch(q, "below|bottom|under|下")) steps.Add(new Step("chart","below"));
                    }
                    if (Regex.IsMatch(q, "light mode|light theme|浅色模式|关闭深色")) steps.Add(new Step("chart","light"));
                    else if (Regex.IsMatch(q, "dark mode|dark theme|深色模式|暗黑模式")) steps.Add(new Step("chart","dark"));
                    if (q == "reset" || q == "重置") steps.Add(new Step("chart","reset"));
                }
            }
            return steps;
        }
    }
}
