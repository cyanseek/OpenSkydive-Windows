using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace DeskPilot
{
    internal static partial class Checks
    {
        static async Task ArmBrowser(Session host)
        {
            string program=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Google","Chrome","Application","chrome.exe");
            if (!File.Exists(program)) throw new FileNotFoundException("This optional UI test uses Chrome.");
            string local=Path.GetFullPath(Path.Combine("docs","arm","index.html"));
            if (!File.Exists(local)) throw new FileNotFoundException("Run --arm from the OpenSkydive source directory.");
            string profile=Path.Combine(Path.GetTempPath(),"OpenSkydive-Arm-"+Guid.NewGuid().ToString("N"));
            var uri=new Uri(local).AbsoluteUri+"?lang=en";
            var args="--app=\""+uri+"\" --user-data-dir=\""+profile+"\" --disable-background-networking --no-first-run --no-default-browser-check --window-size=1010,735";
            var start=new ProcessStartInfo(program,args) { UseShellExecute=false,CreateNoWindow=true };
            using (var browser=Process.Start(start)) {
                try {
                    for (int i=0;i<100;i++) {
                        browser.Refresh();
                        if (browser.MainWindowHandle!=IntPtr.Zero && Native.Title(browser.MainWindowHandle).StartsWith("Arm Desk")) break;
                        await Task.Delay(150);
                    }
                    var w=browser.MainWindowHandle;
                    int pid;
                    Assert(w!=IntPtr.Zero && Native.GetWindowThreadProcessId(w,out pid)!=0 && pid==browser.Id &&
                        Native.Title(w).StartsWith("Arm Desk"),"Isolated Chrome profile with bundled Arm Desk");
                    await Task.Delay(1200);
                    host.Select(w);
                    var selected=host.target;
                    Assert(selected!=null && selected.Arm,"Detect simulator tab");
                    Native.SetForegroundWindow(w);
                    await Task.Delay(300);
                    await Task.Run(()=>selected.Find("Arm Desk command",selected.Bounds(),CancellationToken.None,true));
                    host.Bar.Activate();
                    await Task.Delay(250);
                    var send=host.Run("Arm move blue to the right");
                    await Pending(host,send);
                    host.Approve(true);
                    await send;
                    Assert(host.Status.StartsWith("Action sent"),"Approved send to Arm Desk command field ["+host.Status+"]");
                    bool placed=false;
                    for (int i=0;i<5 && !placed;i++) {
                        await Task.Delay(1600);
                        try {
                            var score=await Task.Run(()=>selected.Find("1 / 3",selected.Bounds(),CancellationToken.None));
                            placed=score.Current.Name.Contains("1 / 3");
                        } catch (InvalidOperationException) { }
                    }
                    Assert(placed,"Arm Desk reports first object sorted");
                } finally {
                    if (!browser.HasExited) { browser.CloseMainWindow(); browser.WaitForExit(3000); }
                    Console.WriteLine("Temporary test browser profile: "+profile);
                }
            }
        }
    }
}
