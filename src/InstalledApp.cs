using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        // The user picks a file or an Apps row. Text, model output and
        // shortcut arguments cannot supply the path.
        internal static bool LocalProgram(string path)
        {
            if (String.IsNullOrWhiteSpace(path) || path.Length<4 || path[1]!=':' || path[2]!='\\' ||
                path.IndexOf(':',2)>=0 || !String.Equals(Path.GetExtension(path),".exe",StringComparison.OrdinalIgnoreCase) ||
                new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed || !File.Exists(path)) return false;
            var names=new[]{Path.GetFileNameWithoutExtension(path),
                Path.GetFileNameWithoutExtension(FileVersionInfo.GetVersionInfo(path).OriginalFilename ?? "")};
            return !names.Any(x=>WindowIdentity.Excluded(x) || new[]{"OpenSkydive","mshta","rundll32",
                "regsvr32","cscript","wscript","msiexec","schtasks","wt"}.Contains(x,StringComparer.OrdinalIgnoreCase));
        }

        static List<WindowIdentity> FromPath(string path,int pid)
        {
            var result=new List<WindowIdentity>();
            var processName=Path.GetFileNameWithoutExtension(path);
            foreach (var w in WindowIdentity.List(null,pid,processName,includeDisabled:true)) {
                if (!String.Equals(w.App,processName,StringComparison.OrdinalIgnoreCase)) continue;
                try {
                    using (var p=Process.GetProcessById(w.Pid))
                        if (String.Equals(p.MainModule.FileName,path,StringComparison.OrdinalIgnoreCase)) result.Add(w);
                } catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
                catch (ArgumentException) { }
            }
            return result;
        }

        async Task BrowseInstalled(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var pick=new OpenFileDialog {
                Title=T("Choose a trusted installed app","选择已安装且信任的应用"),
                InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Filter=T("Desktop apps and shortcuts (*.exe, *.lnk)|*.exe;*.lnk","桌面应用和快捷方式 (*.exe, *.lnk)|*.exe;*.lnk"),
                CheckFileExists=true,CheckPathExists=true,Multiselect=false,
                AddExtension=false,DereferenceLinks=false,RestoreDirectory=true
            };
            if (pick.ShowDialog(Bar)!=true) throw new OperationCanceledException();
            token.ThrowIfCancellationRequested();
            if (pick.FileName.EndsWith(".lnk",StringComparison.OrdinalIgnoreCase)) {
                var file=pick.FileName;
                var app=await Task.Run(()=>LocalShortcut.Read(file),token);
                token.ThrowIfCancellationRequested();
                if (app==null) throw new InvalidOperationException(T(
                    "Choose a simple local shortcut with no arguments, or select the app itself.",
                    "请选择没有参数的本地普通快捷方式，或直接选择程序文件。"));
                await OpenInstalled(app.FilePath,app,token);
                return;
            }
            string path=Path.GetFullPath(pick.FileName);
            if (!LocalProgram(path)) throw new InvalidOperationException(T(
                "Choose an installed desktop app on a local drive.","请选择本机磁盘上已安装的普通桌面应用。"));
            await OpenInstalled(path,null,token);
        }

        async Task<bool> UseExisting(string path,CancellationToken token)
        {
            var matches=await Task.Run(()=>FromPath(path,0),token);
            token.ThrowIfCancellationRequested();
            if (matches.Count==0) return false;
            var item=matches.Count==1 ? matches[0] : (await PickWindow(matches,false,token)).Frame;
            await BindWindow(item,token);
            return true;
        }

        async Task OpenInstalled(string path,DesktopProgram app,CancellationToken token)
        {
            if (await UseExisting(path,token)) return;
            var selected=app ?? DesktopProgram.Picked(path);
            if (selected.FilePath!=path) throw new OperationCanceledException();
            Status=T("Checking the app…","正在核验应用…");
            var fingerprint=await Task.Run(()=>selected.Verify(app!=null),token);
            token.ThrowIfCancellationRequested();
            if (fingerprint==null) throw new InvalidOperationException(T(
                "Could not verify the app. If you trust it, select the file in Other app.",
                "未能核验应用。如信任该程序，请从“其他应用”手选文件。"));
            await Ask(T("Launch this program? Only approve an app you trust.","启动以下程序？请仅允许你信任的应用。")+
                (app==null ? "" : "\n"+app.Name+"  ·  "+app.Executable)+"\n"+path,token);
            token.ThrowIfCancellationRequested();
            if (await UseExisting(path,token)) return;
            if (!LocalProgram(path)) throw new OperationCanceledException();
            var child=await Task.Run(()=>selected.Start(fingerprint,token),token);
            using (child) {
                var clock=Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds<12000) {
                    await Task.Delay(200,token);
                    var options=await Task.Run(()=>FromPath(path,0),token);
                    token.ThrowIfCancellationRequested();
                    if (options.Count==0) continue;
                    await Task.Delay(260,token);
                    var fresh=await Task.Run(()=>FromPath(path,0),token);
                    token.ThrowIfCancellationRequested();
                    var stable=fresh.Where(f=>options.Any(w=>w.Handle==f.Handle && w.Pid==f.Pid &&
                        w.Same(true)) && (f.Usable || f.Sleeping)).ToList();
                    if (stable.Count==0) continue;
                    bool direct=fresh.Count==1 && child!=null && !child.HasExited && stable[0].Pid==child.Id;
                    await BindWindow(direct ? stable[0] : (await PickWindow(stable,false,token)).Frame,token);
                    return;
                }
            }
            Status=T("The app started. Select its window in Apps when it appears.",
                     "应用已启动。窗口出现后，可从“应用”选择。");
        }
    }
}
