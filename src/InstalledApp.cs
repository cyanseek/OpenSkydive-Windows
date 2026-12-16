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
        // Only the local file picker can supply this pathname. Do not route typed
        // commands, model output, content from a window or shortcut arguments here.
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
            foreach (var w in WindowIdentity.List(null,pid)) {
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
                Filter=T("Desktop applications (*.exe)|*.exe","桌面应用 (*.exe)|*.exe"),
                CheckFileExists=true,CheckPathExists=true,Multiselect=false,
                AddExtension=false,DereferenceLinks=false,RestoreDirectory=true
            };
            if (pick.ShowDialog(Bar)!=true) throw new OperationCanceledException();
            token.ThrowIfCancellationRequested();
            string path=Path.GetFullPath(pick.FileName);
            if (!LocalProgram(path)) throw new InvalidOperationException(T(
                "Choose an installed desktop app on a local drive.","请选择本机磁盘上已安装的普通桌面应用。"));
            var matches=await Task.Run(()=>FromPath(path,0),token);
            token.ThrowIfCancellationRequested();
            if (matches.Count>0) {
                var item=matches.Count==1 ? matches[0] : (await PickWindow(matches,false,token)).Frame;
                await BindWindow(item,token);
                return;
            }
            await Ask(T("Launch this program? Only approve an app you trust.","启动以下程序？请仅允许你信任的应用。")+
                "\n"+path,token);
            token.ThrowIfCancellationRequested();
            if (!LocalProgram(path)) throw new OperationCanceledException();
            using (var app=Process.Start(new ProcessStartInfo(path) {
                UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)
            })) {
                var clock=Stopwatch.StartNew();
                while (!app.HasExited && clock.ElapsedMilliseconds<12000) {
                    await Task.Delay(250,token);
                    var options=await Task.Run(()=>FromPath(path,app.Id),token);
                    token.ThrowIfCancellationRequested();
                    if (options.Count==0) continue;
                    await Task.Delay(260,token);
                    if (options.Any(w=>!w.Same(true))) continue;
                    await BindWindow(options.Count==1 ? options[0] : (await PickWindow(options,false,token)).Frame,token);
                    return;
                }
            }
            Status=T("The app started. Select its window in Apps when it appears.",
                     "应用已启动。窗口出现后，可从“应用”选择。");
        }
    }
}
