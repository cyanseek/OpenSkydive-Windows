using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    // Shared by the picker and the read-only check. Only the picker tests
    // captions and verifies the selected window before restoring it.
    internal static class FrameRules
    {
        internal const string WeChat="wechat.exe", QQ="qq.exe";
        static readonly string[] wechat={"wechat","weixin"}, qq={"qq","qqnt"};
        internal static IEnumerable<string> Processes(string key)
        {
            if (key==WeChat) return wechat;
            if (key==QQ) return qq;
            throw new ArgumentException();
        }
        internal static bool Matches(string key,string app)
        {
            return Processes(key).Contains(app.ToLowerInvariant());
        }

        internal static bool TopLevel(int style,int ex,bool visible)
        {
            // Ignore tool, no-activate and child windows. Hidden frames need
            // a minimize box and an app-window or window-edge style.
            return (ex & 0x08000080)==0 && (style & 0x40000000)==0 &&
                (visible || ((style & 0x20000)!=0 && (ex & 0x40100)!=0));
        }
        internal static bool ChatClass(string key,string windowClass,int style)
        {
            if ((style & 0x20000)==0) return false;
            if (key==QQ) return windowClass=="Chrome_WidgetWin_1" || windowClass=="TXGuiFoundation";
            return key==WeChat && (Regex.IsMatch(windowClass,@"^Qt\d+QWindowIcon$") ||
                windowClass=="WeChatMainWndForPC" || windowClass=="WeChatLoginWndForPC");
        }
    }
}
