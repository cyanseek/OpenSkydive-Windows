using System;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    // This grammar is intentionally narrower than Practice. Entire clauses
    // must match. Never turn a question, negation or partial match into an edit.
    internal sealed class ChartRequest
    {
        internal const int Column=51, Bar=57, Line=4, Right=-4152, Bottom=-4107;
        internal int Kind, Legend;
        internal bool RefersBack;

        internal static bool IsExcel(Target t)
        {
            return t!=null && String.Equals(t.App,"EXCEL",StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Supported(Target t)
        {
            return IsExcel(t) || t!=null && String.Equals(t.App,"POWERPNT",StringComparison.OrdinalIgnoreCase);
        }

        internal static ChartRequest Parse(string input)
        {
            string correction=Commands.Correction(input);
            string q=Commands.Normalize(correction ?? input);
            string[] clauses=Regex.Split(q,@"\s*[,，、]\s*(?:and |然后|再)?| and (?:then )?|然后|并且|并(?=把?图例)|(?<=图)(?=把?图例)");
            if (clauses.Length>2) return null;
            var request=new ChartRequest();
            foreach(string clause in clauses) {
                var kind=Regex.Match(clause,@"^(?:(?:make|change|switch|convert|turn) (?:(?:it|this|(?:the |this )?chart) )?(?:(?:in)?to )?(?:a )?)?(?:clustered )?(column|bar|line) (?:chart|graph)$");
                if (!kind.Success) kind=Regex.Match(clause,@"^(?:(?:把|将)?(?:这个|这张)?图表?)?(?:切换|转换|改|换|变|设置)?(?:成|为|到)?(柱状图|柱形图|条形图|折线图)$");
                if (kind.Success) {
                    if (request.Kind!=0) return null;
                    switch(kind.Groups[1].Value) {
                        case "bar": case "条形图": request.Kind=Bar; break;
                        case "line": case "折线图": request.Kind=Line; break;
                        default: request.Kind=Column; break;
                    }
                    continue;
                }
                var pos=Regex.Match(clause,@"^(?:(?:move|put|place|set|change) )?(?:(?:the )?(legend|it) )?(?:on |to |at )?(?:the )?(right(?: side)?|below|bottom|underneath)$");
                if (!pos.Success) pos=Regex.Match(clause,@"^(?:再)?(?:把|将)?(图例|它)?(?:位置)?(?:改|改放|移动|移|放|放置|放在|设|调整|换)?(?:到|在|成|为)?(?:图表)?(右边|右侧|最右边|下面|下方|底部|最下面)$");
                if (!pos.Success || request.Legend!=0) return null;
                string subject=pos.Groups[1].Value;
                request.RefersBack=subject!="legend" && subject!="图例";
                request.Legend=Regex.IsMatch(pos.Groups[2].Value,"right|右") ? Right : Bottom;
            }
            return request.RefersBack && clauses.Length>1 ? null : request;
        }

        internal static string ChartType(int value)
        {
            switch(value) {
                case Bar: return Ui.T("Clustered bar (horizontal)","簇状条形图（横向）");
                case Column: return Ui.T("Clustered column (vertical)","簇状柱形图（纵向）");
                case Line: return Ui.T("Line","折线图");
                default: return Ui.T("Other chart","其他图表");
            }
        }

        internal static string Position(int value)
        {
            switch(value) {
                case Right: return Ui.T("Right","右侧");
                case Bottom: return Ui.T("Bottom","底部");
                case -4131: return Ui.T("Left","左侧");
                case -4160: return Ui.T("Top","顶部");
                case 0: return Ui.T("Hidden","隐藏");
                default: return Ui.T("Custom","自定义");
            }
        }
    }
}
