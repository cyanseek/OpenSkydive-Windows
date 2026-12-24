using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace DeskPilot
{
    internal sealed class FrameInfo
    {
        internal string ProcessName, WindowClass;
        internal int Pid, Style, ExStyle, Width, Height;
        internal bool Owned, Visible, Minimized, Enabled;
        internal bool? Cloaked;

        internal bool Matches(string key,int pid)
        {
            return Pid>0 && (pid==0 || pid==Pid) && FrameRules.Matches(key,ProcessName) &&
                !Owned && FrameRules.TopLevel(Style,ExStyle,Visible) &&
                (Minimized || (Width>=32 && Height>=32)) &&
                FrameRules.ChatClass(key,WindowClass,Style);
        }
    }

    // No connection to the GUI. Only serialize the explicit projections below.
    internal static class Preflight
    {
        const string Schema="openskydive.check.v1", Tool="OpenSkydive.Check.exe";
        static readonly Dictionary<string,int> Codes=new Dictionary<string,int> {
            {"capabilities",0}, {"candidate",0}, {"invalid_arguments",2},
            {"selection_required",10}, {"no_candidate",11}, {"blocked",12}, {"unknown",13}
        };
        static int Write(TextWriter output,string status,object result)
        {
            int code=Codes[status];
            output.WriteLine(new JavaScriptSerializer().Serialize(new {
                schema=Schema, status, code, result
            }));
            return code;
        }
        static string[] CheckPid(string app,int pid)
        {
            return new[]{Tool,"--preflight",app,"--pid",pid.ToString(CultureInfo.InvariantCulture)};
        }
        internal static int Run(string[] args,Func<string,int,IEnumerable<FrameInfo>> inspect,TextWriter output)
        {
            if (args.Length==0 || (args.Length==1 && (args[0]=="--capabilities" || args[0]=="--help")))
                return Write(output,"capabilities",new {
                    apps=new[]{"qq","wechat"}, usage=Tool+" --preflight <qq|wechat> [--pid N]",
                    read_only=true, login="unknown", restoration="unverified", codes=Codes,
                    selection="Choose a known PID and recheck it. For shared PIDs use the interactive picker.",
                    picker=new[]{"OpenSkydive.exe","--apps"}, automatic_actions=false
                });

            int pid=0;
            string app=args.Length>=2 ? args[1].ToLowerInvariant() : "";
            if ((args.Length!=2 && args.Length!=4) || args[0]!="--preflight" ||
                (app!="qq" && app!="wechat") || (args.Length==4 &&
                (args[2]!="--pid" || args[3].Length>10 || args[3].Any(c=>c<'0' || c>'9') ||
                !Int32.TryParse(args[3],NumberStyles.None,CultureInfo.InvariantCulture,out pid) || pid<=0)))
                return Write(output,"invalid_arguments",new { next=new[]{Tool,"--capabilities"} });

            string key=app=="qq" ? FrameRules.QQ : FrameRules.WeChat;
            FrameInfo[] rows;
            bool complete=true;
            try {
                rows=inspect(key,pid).Where(w=>w.Matches(key,pid)).OrderBy(w=>w.Pid).ToArray();
            } catch (Exception) {
                // Never forward system messages or turn a partial sample into
                // an apparently unique choice.
                rows=new FrameInfo[0];
                complete=false;
            }
            string status=!complete ? "unknown" : rows.Length==0 ? "no_candidate" :
                rows.Length>1 ? "selection_required" : !rows[0].Enabled ? "blocked" :
                !rows[0].Cloaked.HasValue ? "unknown" : "candidate";

            // A PID can identify a process, never a window within that process.
            var counts=rows.ToLookup(w=>w.Pid);
            var candidates=rows.Select((w,i)=>new {
                id=i+1, pid=w.Pid, hidden=!w.Visible, minimized=w.Minimized,
                cloaked=w.Cloaked, enabled=w.Enabled,
                needs_restore=!w.Visible || w.Minimized ? (bool?)true : w.Cloaked,
                recheck=rows.Length>1 && counts[w.Pid].Count()==1 ? CheckPid(app,w.Pid) : null
            }).ToArray();
            string[] next=status=="candidate" ?
                new[]{"OpenSkydive.exe","--app",app,"--pid",rows[0].Pid.ToString(CultureInfo.InvariantCulture)} : null;
            return Write(output,status,new {
                app, login="unknown", restoration="unverified", candidates, next
            });
        }
    }
}
