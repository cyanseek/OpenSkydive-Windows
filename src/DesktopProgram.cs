using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPilot
{
    // Only a row chosen by the user in Apps can supply an executable.
    // Text (including speech) can prefill the search box, never a path or arguments.
    internal sealed class DesktopProgram
    {
        internal readonly string Name, FilePath, AppId;
        internal string Executable { get { return AppId ?? Path.GetFileName(FilePath); } }

        DesktopProgram(string name,string path,string appId=null) { Name=name; FilePath=path; AppId=appId; }

        internal static DesktopProgram FromPackage(string label,string id,string shellPath,string arguments)
        {
            return PackagedApp.Candidate(label,id,shellPath,arguments) ? new DesktopProgram(label,null,id) : null;
        }

        // These are alternative spellings of installed entries. A name
        // never creates a catalog row or substitutes a package identity.
        internal IEnumerable<string> Labels
        {
            get {
                yield return Name;
                if (AppId=="Microsoft.WindowsAlarms_8wekyb3d8bbwe!App") {
                    yield return "Clock"; yield return "Windows Clock";
                    yield return "时钟"; yield return "闹钟和时钟";
                } else if (AppId=="Microsoft.WindowsSoundRecorder_8wekyb3d8bbwe!App") {
                    yield return "Sound Recorder"; yield return "Voice Recorder"; yield return "录音机";
                } else if (AppId=="Microsoft.WindowsMaps_8wekyb3d8bbwe!App") {
                    yield return "Maps"; yield return "地图";
                } else if (AppId==null && String.Equals(FilePath,Path.Combine(Environment.SystemDirectory,"charmap.exe"),
                        StringComparison.OrdinalIgnoreCase)) {
                    yield return "Character Map"; yield return "字符映射表";
                }
            }
        }

        internal bool MatchesLabel(string query)
        {
            return Labels.Any(label=>label.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0);
        }

        internal static DesktopProgram Picked(string path)
        {
            return new DesktopProgram(Path.GetFileNameWithoutExtension(path),path);
        }

        internal static bool ExplicitApp(string goal)
        {
            return Regex.IsMatch(Commands.Normalize(goal),
                @"^(?:(?:restore|launch|open|switch to|bring back) (?:the )?app |(?:打开|启动|恢复|唤起|调出|呼出|切换到)(?:一下)?\s*应用\s*.+|(?:恢复|调出|切换到).+窗口$|(?:restore|bring back) .+ window$|把.+窗口(?:打开|恢复|唤起|调出|调出来)(?:一下)?$)");
        }

        internal static string Search(string goal,out bool read)
        {
            read=false;
            if (String.IsNullOrWhiteSpace(goal) || goal.Length>100 || goal.Any(Char.IsControl)) return null;
            string q=Commands.Normalize(goal);
            if (Regex.IsMatch(q,@"^(?:打开(?:一下)?应用列表|显示应用列表|应用列表|(?:open|show) (?:the )?apps(?: list)?)$"))
                return "";
            // Keep "show" in the pointing grammar. All other open/restore
            // forms share the built-in parser, including 把…打开 and 一下.
            var subject=q.StartsWith("show ") ? null : AppCatalog.OpenSubject(q);
            if (subject==null) {
                var m=Regex.Match(q,@"^(?:read (?:the )?(.+?) window text|(?:读取|识别|读出|查看)(?:一下)?\s*(.+?)\s*(?:的)?窗口(?:文字|文本))$");
                if (!m.Success) return null;
                subject=(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim();
                read=true;
            }
            // Normalize joins spaces between Chinese words. Only discard an
            // explicit separator once. A program's name may begin with 应用.
            bool prefix=(subject.Length>=4 && Regex.IsMatch(goal,@"应用\s+\S")) || subject.StartsWith("应用应用") ||
                Regex.IsMatch(subject,@"^应用(?:已?最小化|隐藏|托盘里|已关闭|还没启动)的");
            string name=AppCatalog.AppPhrase(subject,prefix);
            if (!Regex.IsMatch(name,@"^[\p{L}\p{Nd}][\p{L}\p{Nd} +_-]{0,59}$") ||
                Regex.IsMatch(name,@"--|\b(and|then|with|or|from|to)\b|并|然后|再|发送|读取|关闭|帮我|不要|打开|执行|窗口|群名") ||
                Reserved(name) || Reserved(AppCatalog.AppPhrase(subject)) || AppCatalog.Key(name)!=null || AppCatalog.Key(AppCatalog.AppPhrase(subject))!=null) {
                read=false;
                return null;
            }
            return name;
        }

        // "打开应用字符映射表" may mean a program literally starting with
        // 应用. Prefer that spelling, and only fall back to a full label.
        internal static string SearchLabel(string query,IEnumerable<string> labels)
        {
            if (String.IsNullOrEmpty(query) || !query.StartsWith("应用") || query.Length<4) return query;
            var names=new HashSet<string>(labels,StringComparer.OrdinalIgnoreCase);
            var shortName=query.Substring(2).Trim();
            return !names.Contains(query) && names.Contains(shortName) ? shortName : query;
        }

        // A shortcut may invoke a command host, an updater or a URI. Support
        // only direct desktop executables. The original shortcut is never run.
        static bool Reserved(string name)
        {
            return WindowIdentity.Excluded(name) || AppCatalog.Names.Any(k=>AppCatalog.Matches(k,name)) ||
                Regex.IsMatch(name,@"(?:uninst|setup|updat|repair|remove|installer|maintenance|crash|helper)|"+
                    @"^(?:openskydive|rundll32|mshta|wscript|cscript|regsvr32|msiexec|schtasks|wt|powershell_ise|"+
                    @"regedit|explorer|mmc|control|runas|pythonw?|node|javaw?|git-bash|putty|msys2|wslhost)$",
                    RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        }

        static bool Clean(string text)
        {
            return !String.IsNullOrWhiteSpace(text) &&
                !text.Any(c=>Char.IsControl(c) || Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format);
        }

        internal static bool Candidate(string label,string path,string arguments)
        {
            if (!Clean(label) || !Clean(path) || !String.IsNullOrEmpty(arguments) ||
                !Regex.IsMatch(path,@"^[A-Za-z]:\\") || path.Length>259 ||
                path.IndexOf(':',2)>=0 || path.IndexOfAny(new[]{'/', '"','*','?','<','>','|'})>=0 ||
                !path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
                path.Substring(3).Split('\\').Any(x=>x.Length==0 || x!=x.TrimEnd(' ','.')) ||
                AppCatalog.Key(label)!=null || Reserved(Path.GetFileNameWithoutExtension(path)) ||
                Regex.IsMatch(label,@"卸载|移除|更新程序|\b(uninstall|uninstaller|remove|setup|update)\b",
                              RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)) return false;
            return true;
        }

        // Do not follow links, mounted remote folders or cloud placeholders.
        static bool LocalFile(string path)
        {
            if (new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed) return false;
            string current=Path.GetPathRoot(path);
            foreach (var part in path.Substring(3).Split('\\')) {
                current=Path.Combine(current,part);
                if ((File.GetAttributes(current)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)
                    return false;
            }
            return true;
        }

        internal static bool Gui(Stream input)
        {
            // PE optional header, IMAGE_SUBSYSTEM_WINDOWS_GUI.
            if (!input.CanSeek || input.Length<128) return false;
            using (var r=new BinaryReader(input,System.Text.Encoding.UTF8,true)) {
                if (r.ReadUInt16()!=0x5A4D) return false;
                input.Seek(0x3c,SeekOrigin.Begin);
                int at=r.ReadInt32();
                if (at<64 || at>input.Length-94) return false;
                input.Seek(at,SeekOrigin.Begin);
                if (r.ReadUInt32()!=0x4550) return false;
                input.Seek(at+20L,SeekOrigin.Begin);
                if (r.ReadUInt16()<70 || (r.ReadUInt16()&0x2002)!=2) return false;
                int magic=r.ReadUInt16();
                input.Seek(at+24L+68L,SeekOrigin.Begin);
                return (magic==0x10b || magic==0x20b) && r.ReadUInt16()==2;
            }
        }

        internal static DesktopProgram Entry(string label,string path,string arguments)
        {
            if (!Candidate(label,path,arguments) || !LocalFile(path)) return null;
            using (var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,4096))
                if (!Gui(f)) return null;
            var original=FileVersionInfo.GetVersionInfo(path).OriginalFilename;
            if (!String.IsNullOrWhiteSpace(original) && Reserved(Path.GetFileNameWithoutExtension(original))) return null;
            return new DesktopProgram(label.Trim(),path);
        }

        internal byte[] Fingerprint(Stream input)
        {
            using (var algorithm=SHA256.Create()) return algorithm.ComputeHash(input);
        }
        internal byte[] Verify(bool requireSignature=true)
        {
            if (AppId!=null || !LocalFile(FilePath) || !Session.LocalProgram(FilePath)) return null;
            using (var input=File.OpenRead(FilePath)) {
                // Character Map is also available on installations using
                // a Windows catalog signature instead of an embedded signature.
                string charmap=Path.Combine(Environment.SystemDirectory,"charmap.exe");
                if (requireSignature && !FilePath.Equals(charmap,StringComparison.OrdinalIgnoreCase) && !AppCatalog.TrustedFile(FilePath))
                    return null;
                return Fingerprint(input);
            }
        }

        // A confirmation applies to this binary only. Recheck and keep a
        // read handle until Process.Start has opened it, even after an update.
        internal Process Start(byte[] expected,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (AppId!=null || expected==null || !LocalFile(FilePath)) throw new OperationCanceledException();
            using (var input=File.OpenRead(FilePath)) {
                if (!Fingerprint(input).SequenceEqual(expected)) throw new OperationCanceledException();
                token.ThrowIfCancellationRequested();
                return Process.Start(new ProcessStartInfo(FilePath) {
                    UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(FilePath)
                });
            }
        }

        static void Release(object item)
        {
            if (item!=null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item);
        }
        static List<DesktopProgram> Enumerate()
        {
            var results=new List<DesktopProgram>();
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            dynamic shell=null, root=null, items=null;
            try {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application",true));
                root=shell.NameSpace("shell:AppsFolder");
                items=root.Items();
                int count=items.Count;
                for (int i=0;i<count;i++) {
                    dynamic item=null;
                    try {
                        item=items.Item(i);
                        string path=item.ExtendedProperty("System.Link.TargetParsingPath") as string;
                        if (!String.IsNullOrEmpty(path) && seen.Contains(path)) continue;
                        object args=item.ExtendedProperty("System.Link.Arguments");
                        if (args!=null && !(args is string)) continue;
                        string label=item.Name;
                        if (String.IsNullOrEmpty(path)) {
                            if (!PackagedApp.Available) continue;
                            string id=item.ExtendedProperty("System.AppUserModel.ID") as string;
                            if (String.IsNullOrEmpty(id) || seen.Contains(id)) continue;
                            var store=FromPackage(label,id,item.Path as string,args as string);
                            if (store!=null && seen.Add(id)) results.Add(store);
                            continue;
                        }
                        var app=Entry(label,path,args as string);
                        if (app!=null && seen.Add(path)) results.Add(app);
                    } catch (Exception) {
                        // Ignore a stale or inaccessible entry. Never display
                        // private paths or Shell error details in the status bar.
                    } finally { Release((object)item); }
                }
            } finally {
                Release((object)items); Release((object)root); Release((object)shell);
            }
            return results.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static readonly object gate=new object();
        static Task<List<DesktopProgram>> pending;

        internal static Task<List<DesktopProgram>> List()
        {
            lock (gate) {
                if (pending!=null) return pending;
                var source=new TaskCompletionSource<List<DesktopProgram>>(TaskCreationOptions.RunContinuationsAsynchronously);
                var thread=new Thread(()=>{
                    try { source.TrySetResult(Enumerate()); }
                    catch (Exception) { source.TrySetResult(new List<DesktopProgram>()); }
                    finally { lock (gate) pending=null; }
                });
                thread.IsBackground=true;
                thread.SetApartmentState(ApartmentState.STA);
                pending=source.Task;
                try { thread.Start(); }
                catch (Exception) { pending=null; source.TrySetResult(new List<DesktopProgram>()); }
                return source.Task;
            }
        }
    }
}
