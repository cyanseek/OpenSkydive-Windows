using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace DeskPilot
{
    internal static class AppCatalog
    {
        internal const string WeChat="wechat.exe", QQ="qq.exe";
        static readonly string[] system={"notepad.exe","calc.exe","mspaint.exe"};
        internal static readonly string[] Names={WeChat, QQ, "notepad.exe", "calc.exe","mspaint.exe",
            "excel.exe","powerpnt.exe","winword.exe","msedge.exe","chrome.exe"};
        internal static string Name(string key)
        {
            switch(key) {
                case WeChat: return Ui.T("WeChat","微信");
                case QQ: return "QQ";
                case "notepad.exe": return Ui.T("Notepad","记事本");
                case "calc.exe": return Ui.T("Calculator","计算器");
                case "mspaint.exe": return Ui.T("Paint","画图");
                case "excel.exe": return "Excel";
                case "powerpnt.exe": return "PowerPoint";
                case "winword.exe": return "Word";
                case "msedge.exe": return "Microsoft Edge";
                case "chrome.exe": return "Google Chrome";
            }
            return null;
        }
        internal static string Key(string name)
        {
            switch (name.Trim().ToLowerInvariant()) {
                case "微信": case "微信电脑版": case "wechat": case "weixin": return WeChat;
                case "qq": case "q q": case "腾讯qq": case "腾讯 qq": case "扣扣": return QQ;
                case "notepad": case "记事本": return "notepad.exe";
                case "calc": case "calculator": case "计算器": return "calc.exe";
                case "paint": case "mspaint": case "画图": return "mspaint.exe";
                case "excel": case "microsoft excel": return "excel.exe";
                case "powerpoint": case "power point": case "ppt": case "microsoft powerpoint": return "powerpnt.exe";
                case "word": case "microsoft word": return "winword.exe";
                case "msedge": case "edge": case "microsoft edge": case "edge浏览器": return "msedge.exe";
                case "chrome": case "google chrome": case "谷歌浏览器": return "chrome.exe";
                default: return null;
            }
        }
        // Only strip state words around an explicit app request. Keep app keys,
        // command-line values and program paths exact.
        internal static string AppPhrase(string name,bool stripPrefix=true)
        {
            name=Regex.Replace(name.Trim(),stripPrefix ? @"^(?:应用\s*|app )" : @"^app ","");
            name=Regex.Replace(name,@"^(?:(?:已?最小化|隐藏|(?:收)?在托盘里|托盘里|托盘中|已关闭|还?没(?:有)?(?:打开|启动)|尚未启动)的\s*|(?:minimized|hidden|closed) )","");
            return Regex.Replace(name,@"(?:(?:的)?窗口| window)$","").Trim();
        }
        internal static string OpenSubject(string normalized)
        {
            var m=Regex.Match(normalized,@"^(?:(?:open|launch|restore|bring back|switch to|show) (?:the )?|(?:打开|启动|切换到|恢复|唤起|调出|呼出)(?:一下)?\s*)(.+?)$");
            if (!m.Success) m=Regex.Match(normalized,@"^把\s*(.+?)\s*(?:打开|恢复|唤起|调出|调出来)(?:一下)?$");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
        internal static string Request(string normalized)
        {
            var subject=OpenSubject(normalized);
            return subject==null ? null : Key(AppPhrase(subject));
        }
        internal static bool Matches(string key,string app)
        {
            string a=app.ToLowerInvariant();
            if (key==WeChat) return a=="wechat" || a=="weixin";
            if (key==QQ) return a=="qq" || a=="qqnt";
            if (key=="calc.exe") return a=="calc" || a=="calculatorapp" || a=="calculator";
            return Names.Contains(key) && key==a+".exe";
        }
        internal static bool IsChat(string app) { return Matches(WeChat,app) || Matches(QQ,app); }
        internal static bool ChatMain(WindowIdentity item,int style)
        {
            return ChatMain(item.App,item.Title,item.Class,style);
        }
        internal static bool ChatMain(string app,string title,string windowClass,int style)
        {
            if ((style & 0x20000)==0) return false;
            if (Matches(QQ,app))
                return (title=="QQ" || title=="腾讯QQ") &&
                       (windowClass=="Chrome_WidgetWin_1" || windowClass=="TXGuiFoundation");
            if (!Matches(WeChat,app)) return false;
            return (title=="微信" || title=="Weixin" || title=="WeChat") &&
                   (Regex.IsMatch(windowClass,@"^Qt\d+QWindowIcon$") ||
                    windowClass=="WeChatMainWndForPC" || windowClass=="WeChatLoginWndForPC");
        }
        internal static List<WindowIdentity> Windows()
        {
            var all=WindowIdentity.List();
            var frames=all.Where(w=>!IsChat(w.App) || !ChatMain(w,Native.GetWindowLong(w.Handle,-16))).ToList();
            frames.AddRange(MainFrames(all.Where(w=>IsChat(w.App) && ChatMain(w,Native.GetWindowLong(w.Handle,-16)))));
            return frames;
        }
        static List<WindowIdentity> MainFrames(IEnumerable<WindowIdentity> frames)
        {
            // Preserve separate accounts. Drop unused hidden frames when the
            // same process already has a visible or maximized main window.
            return frames.GroupBy(x=>x.Pid).SelectMany(group=>{
                var seen=group.Where(w=>Native.IsWindowVisible(w.Handle) ||
                    (Native.GetWindowLong(w.Handle,-16)&0x01000000)!=0).ToList();
                return seen.Count>0 ? seen : group.ToList();
            }).ToList();
        }
        internal static List<WindowIdentity> Find(string key,int pid)
        {
            var matches=WindowIdentity.List(key,pid,includeDisabled:true);
            return key==QQ || key==WeChat ? MainFrames(matches) : matches;
        }

        internal static string Candidate(string entry,string exe,bool directory)
        {
            if (String.IsNullOrWhiteSpace(entry)) return null;
            string path=Regex.Replace(entry.Trim(),@",\s*-?\d+$","").Trim().Trim('"');
            if (!Regex.IsMatch(path,@"^[a-zA-Z]:[\\/]") || path.IndexOfAny(new[]{'"','\r','\n'})>=0 ||
                path.IndexOf(':',2)>=0) return null;
            try {
                if (directory) path=Path.Combine(path,exe);
                if (!String.Equals(Path.GetFileName(path),exe,StringComparison.OrdinalIgnoreCase)) return null;
                return Path.GetFullPath(path);
            } catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (IOException) { return null; }
        }
        static string Value(RegistryKey root,string sub,string key)
        {
            try {
                using (var k=root.OpenSubKey(sub))
                    return k==null ? null : k.GetValue(key) as string;
            } catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
            catch (IOException) { return null; }
        }
        static IEnumerable<string> Registered(string key)
        {
            if (key!=QQ && key!=WeChat) {
                foreach (var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
                foreach (var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
                    using (var root=RegistryKey.OpenBaseKey(hive,view))
                        yield return Candidate(Value(root,@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\"+key,""),key,false);
                }
                yield break;
            }
            string[] products=key==QQ ? new[]{"QQ","QQNT"} : new[]{"Weixin","WeChat"};
            foreach (var product in products) {
                string exe=product+".exe";
                foreach (var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
                foreach (var view in new[]{RegistryView.Registry64,RegistryView.Registry32}) {
                    using (var root=RegistryKey.OpenBaseKey(hive,view)) {
                        const string prefix=@"SOFTWARE\Microsoft\Windows\CurrentVersion\";
                        string uninstall=prefix+@"Uninstall\"+product;
                        yield return Candidate(Value(root,prefix+@"App Paths\"+exe,""),exe,false);
                        yield return Candidate(Value(root,uninstall,"DisplayIcon"),exe,false);
                        yield return Candidate(Value(root,uninstall,"InstallLocation"),exe,true);
                        yield return Candidate(Value(root,@"SOFTWARE\Tencent\"+product,"InstallPath"),exe,true);
                    }
                }
                foreach (var folder in new[]{Environment.SpecialFolder.ProgramFiles,
                        Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.LocalApplicationData}) {
                    string dir=Environment.GetFolderPath(folder);
                    if (dir.Length>0) yield return Path.Combine(dir,"Tencent",product,exe);
                }
            }
        }
        internal static string RunningWeChat(WindowIdentity selected)
        {
            // Qt can leave a valid but empty HWND while the client lives in the tray.
            // Ask a single verified installation to show itself, then wait for this HWND.
            if (!Matches(WeChat,selected.App) || Native.IsWindowVisible(selected.Handle) ||
                !ChatMain(selected,Native.GetWindowLong(selected.Handle,-16))) return null;
            var frames=Find(WeChat,0);
            if (frames.Count!=1 || frames[0].Handle!=selected.Handle || !selected.Same(true)) return null;
            try {
                using (var p=Process.GetProcessById(selected.Pid)) {
                    string exe=p.MainModule.FileName;
                    string path=Installed(WeChat);
                    return String.Equals(path,exe,StringComparison.OrdinalIgnoreCase) ? path : null;
                }
            } catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception) { return null; }
        }

        internal static string Installed(string key)
        {
            if (!Names.Contains(key)) return null;
            if (system.Contains(key)) {
                var path=Path.Combine(Environment.SystemDirectory,key);
                return File.Exists(path) ? path : null;
            }
            return Registered(key).Where(p=>p!=null).Distinct(StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(p=>Verified(p,key));
        }
        internal static bool Verified(string path,string key)
        {
            if (!File.Exists(path) || !Matches(key,Path.GetFileNameWithoutExtension(path))) return false;
            if (system.Contains(key)) return String.Equals(path,Path.Combine(Environment.SystemDirectory,key),StringComparison.OrdinalIgnoreCase);
            try {
                if (new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed || !TrustedFile(path)) return false;
                using (var signer=new X509Certificate2(X509Certificate.CreateFromSignedFile(path))) {
                    var subject=signer.GetNameInfo(X509NameType.SimpleName,false);
                    if (key!=WeChat && key!=QQ) {
                        string expected=key=="chrome.exe" ? "Google LLC" : "Microsoft Corporation";
                        return subject==expected && String.Equals(FileVersionInfo.GetVersionInfo(path).OriginalFilename,
                            key,StringComparison.OrdinalIgnoreCase);
                    }
                    if (subject!="Tencent Technology (Shenzhen) Company Limited" &&
                        subject!="Shenzhen Tencent Computer Systems Company Limited") return false;
                }
                var product=FileVersionInfo.GetVersionInfo(path).ProductName;
                return !String.IsNullOrEmpty(product) && Key(product)==key;
            } catch (System.Security.Cryptography.CryptographicException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (IOException) { return false; }
        }

        // WinVerifyTrust checks the embedded signature against the local trust cache.
        [StructLayout(LayoutKind.Sequential)]
        struct FileInfo { internal uint size; internal IntPtr path, handle, subject; }
        [StructLayout(LayoutKind.Sequential)]
        struct Trust {
            internal uint size;
            internal IntPtr policy,client;
            internal uint ui,revocation,type;
            internal IntPtr file;
            internal uint state;
            internal IntPtr stateData,url;
            internal uint flags,context;
            internal IntPtr signature;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr parent,ref Guid policy,ref Trust data);
        internal static bool TrustedFile(string path)
        {
            var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            var file=new FileInfo { size=(uint)Marshal.SizeOf(typeof(FileInfo)) };
            var data=new Trust { size=(uint)Marshal.SizeOf(typeof(Trust)), ui=2, type=1, flags=0x1000 };
            try {
                file.path=Marshal.StringToCoTaskMemUni(path);
                data.file=Marshal.AllocHGlobal((int)file.size);
                Marshal.StructureToPtr(file,data.file,false);
                return WinVerifyTrust(new IntPtr(-1),ref action,ref data)==0;
            } finally {
                if (file.path!=IntPtr.Zero) Marshal.FreeCoTaskMem(file.path);
                if (data.file!=IntPtr.Zero) Marshal.FreeHGlobal(data.file);
            }
        }
    }
}
