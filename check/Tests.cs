using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace DeskPilot
{
    // Compiled without Windows.cs. All process and window data are synthetic.
    internal static class PreflightTests
    {
        static int checks;
        static void Assert(bool condition,string label)
        {
            if (!condition) throw new Exception(label);
            checks++;
        }
        static FrameInfo Frame(int pid,string app="QQNT",string cls="Chrome_WidgetWin_1")
        {
            return new FrameInfo {
                Pid=pid, ProcessName=app, WindowClass=cls, Style=0x20000, ExStyle=0x40000,
                Width=640, Height=480, Owned=false, Visible=true, Minimized=false, Enabled=true, Cloaked=false
            };
        }
        static bool Keys(Map row,params string[] keys)
        {
            return row.Count==keys.Length && keys.All(row.ContainsKey);
        }
        static bool Argv(object value,params string[] args)
        {
            return value!=null && ((object[])value).SequenceEqual(args);
        }
        static Map Run(string[] args,string status,int code,Func<string,int,IEnumerable<FrameInfo>> inspect)
        {
            int calls=0;
            var output=new StringWriter();
            int exit=Preflight.Run(args,(key,pid)=>{ calls++; return inspect(key,pid); },output);
            Assert(calls==(inspect==null ? 0 : 1),"Only a valid preflight can query metadata, once");
            string raw=output.ToString().TrimEnd();
            Assert(!raw.Contains("\n") && !raw.Contains("CANARY") && !raw.Contains("--groups") &&
                !raw.Contains("--read") && !raw.Contains("WindowIcon") && !raw.Contains("WndForPC") &&
                !raw.Contains("Chrome_WidgetWin_1"),"One line, no app content or read command");
            var doc=(Map)new JavaScriptSerializer().DeserializeObject(raw);
            Assert(Keys(doc,"schema","status","code","result") && (string)doc["schema"]=="openskydive.check.v1" &&
                exit==code && (int)doc["code"]==code && (string)doc["status"]==status,"Status and exit code: "+status);
            var result=(Map)doc["result"];
            if (inspect!=null) {
                Assert(Keys(result,"app","login","restoration","candidates","next") &&
                    (string)result["login"]=="unknown" && (string)result["restoration"]=="unverified",
                    "Only anonymous observations, never sign-in or restoration claims");
                Map[] rows=Rows(result);
                Assert(rows.All(r=>Keys(r,"id","pid","hidden","minimized","cloaked","enabled","needs_restore","recheck")),
                    "Candidate fields are allowlisted");
                Assert(status=="candidate" ? rows.Length==1 && Argv(result["next"],"OpenSkydive.exe",
                    "--app",(string)result["app"],"--pid",rows[0]["pid"].ToString()) : result["next"]==null,
                    "One complete, enabled candidate before proposing a PID-bound action");
            }
            return result;
        }
        static Map[] Rows(Map result) { return ((object[])result["candidates"]).Cast<Map>().ToArray(); }
        static Map Query(string app,string status,int code,params FrameInfo[] frames)
        {
            return Run(new[]{"--preflight",app},status,code,(key,pid)=>frames);
        }
        static IEnumerable<FrameInfo> Partial()
        {
            yield return Frame(1001);
            throw new InvalidOperationException(@"CANARY\private");
        }
        static void Cli()
        {
            foreach (var args in new[]{new string[0],new[]{"--help"},new[]{"--capabilities"}}) {
                var data=Run(args,"capabilities",0,null);
                Assert((bool)data["read_only"] && !(bool)data["automatic_actions"] &&
                    Argv(data["apps"],"qq","wechat") && Argv(data["picker"],"OpenSkydive.exe","--apps"),
                    "Static capabilities");
                var codes=(Map)data["codes"];
                Assert(codes.Count==7 && (int)codes["capabilities"]==0 && (int)codes["candidate"]==0 &&
                    (int)codes["invalid_arguments"]==2 && (int)codes["selection_required"]==10 &&
                    (int)codes["no_candidate"]==11 && (int)codes["blocked"]==12 && (int)codes["unknown"]==13,
                    "Frozen v1 exit codes");
            }
            foreach (var args in new[]{
                new[]{"--preflight"}, new[]{"--preflight","*"}, new[]{"--preflight","QQ.exe"},
                new[]{"--preflight",@"C:\CANARY.exe"}, new[]{"--preflight","qq","--pid"},
                new[]{"--preflight","qq","--pid","1","--pid","2"}, new[]{"--preflight","qq","--groups"},
                new[]{"--preflight","qq","--read"}, new[]{"--capabilities","--app","qq"},
                new[]{"--app","qq"}, new[]{"--apps"}, new[]{"--preflight","qq","--app","wechat"}
            }) Run(args,"invalid_arguments",2,null);
            foreach (var pid in new[]{"","0","-1","+1"," 1","1 ","１２３","1.0","2147483648","1\n","1\0","123;CANARY"})
                Run(new[]{"--preflight","qq","--pid",pid},"invalid_arguments",2,null);
        }
        static void Selection()
        {
            var front=Frame(1001,"QQ","TXGuiFoundation");
            var hidden=Frame(1002);
            hidden.Visible=false;
            var rows=Rows(Query("qq","selection_required",10,hidden,front));
            Assert(rows.Length==2 && (int)rows[0]["pid"]==1001 && !(bool)rows[0]["hidden"] &&
                (bool)rows[1]["hidden"] && Argv(rows[1]["recheck"],"OpenSkydive.Check.exe","--preflight","qq","--pid","1002"),
                "A visible window does not hide another instance");
            int requests=0;
            var single=Run(((object[])rows[1]["recheck"]).Skip(1).Cast<string>().ToArray(),"candidate",0,(key,pid)=>{
                if (key==FrameRules.QQ && pid==1002) requests++;
                return new[]{front,hidden};
            });
            Assert(requests==1 && (int)Rows(single).Single()["pid"]==1002 && (bool)Rows(single)[0]["needs_restore"],
                "Recheck passes the exact key and PID to the provider");
            front.Enabled=false;
            Query("qq","selection_required",10,front,hidden);
            front.Enabled=true;
            Run(new[]{"--preflight","qq","--pid","100"},"no_candidate",11,(key,pid)=>new[]{front,hidden});
            hidden.Pid=front.Pid;
            rows=Rows(Run(new[]{"--preflight","QQ","--pid","1001"},"selection_required",10,(key,pid)=>new[]{front,hidden}));
            Assert(rows.Length==2 && rows.All(r=>r["recheck"]==null) && (int)rows[0]["id"]!=(int)rows[1]["id"],
                "No PID shortcut when windows share a process");
            var other=Frame(1003);
            other.Cloaked=true;
            rows=Rows(Query("qq","selection_required",10,hidden,front,other));
            Assert(rows.Count(r=>r["recheck"]!=null)==1,"Only distinct processes can be narrowed");
            var wechat=Frame(2001,"weixin","Qt51514QWindowIcon");
            wechat.Visible=false;
            wechat.ExStyle=0x100;
            var otherChat=Frame(2002,"WeChat","WeChatLoginWndForPC");
            Query("wechat","selection_required",10,wechat,otherChat);
            Query("wechat","candidate",0,wechat,front);
            Query("wechat","candidate",0,otherChat);
            var cross=Run(new[]{"--preflight","qq","--pid","2002"},"no_candidate",11,(key,pid)=>new[]{otherChat});
            Assert(Rows(cross).Length==0,"A matching PID cannot override the requested client");
            Query("wechat","candidate",0,Frame(2003,"WeChat","WeChatMainWndForPC"));
            Assert(Rows(Run(new[]{"--preflight","qq"},"unknown",13,(key,pid)=>Partial())).Length==0,
                "Discard partial results without exception details");
        }
        static void States()
        {
            Query("qq","no_candidate",11);
            foreach (var change in new Action<FrameInfo>[] {
                w=>w.Owned=true, w=>w.ExStyle=0x80, w=>w.ExStyle=0x08000000, w=>w.Style|=0x40000000,
                w=>w.Style=0, w=>w.Width=31, w=>w.Height=31, w=>w.Pid=0, w=>w.ProcessName="QQMusic",
                w=>w.WindowClass="CANARY", w=>{w.Visible=false; w.ExStyle=0;}
            }) {
                var w=Frame(3001); change(w);
                Query("qq","no_candidate",11,w);
            }
            for (int bits=0;bits<16;bits++) {
                var w=Frame(3002);
                w.Visible=(bits&1)==0; w.Minimized=(bits&2)!=0; w.Cloaked=(bits&4)!=0; w.Enabled=(bits&8)==0;
                if (w.Minimized) w.Width=0;
                var row=Rows(Query("qq",w.Enabled ? "candidate" : "blocked",w.Enabled ? 0 : 12,w)).Single();
                Assert((bool)row["hidden"]==!w.Visible && (bool)row["minimized"]==w.Minimized &&
                    (bool)row["cloaked"]==w.Cloaked && (bool)row["enabled"]==w.Enabled &&
                    (bool)row["needs_restore"]==((bits&7)!=0),"Independent window flags");
            }
            var uncertain=Frame(3003); uncertain.Cloaked=null;
            var unknown=Rows(Query("qq","unknown",13,uncertain)).Single();
            Assert(unknown["cloaked"]==null && unknown["needs_restore"]==null,"Unknown stays unknown");
        }
        static void Main()
        {
            Cli(); Selection(); States();
            Console.WriteLine("Preflight: {0} assertions passed using synthetic metadata.",checks);
        }
    }
}
