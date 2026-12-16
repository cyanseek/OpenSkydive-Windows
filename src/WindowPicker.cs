using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace DeskPilot
{
    internal sealed partial class Session
    {
        CancellationTokenSource choosing;

        void CancelChoice()
        {
            var choice=choosing;
            choosing=null;
            if (choice==null) return;
            choice.Cancel();
            Button("Choose").Background=Ui.Color("#242A34");
            ShowTarget();
        }

        // Wait for a deliberate click. Never enumerate windows or look at their
        // contents to populate a chooser. The shortcut remains keyboard-only.
        internal async Task ChooseWindow()
        {
            bool wasPicking=choosing!=null;
            Stop(false);
            if (wasPicking) { Ready(); return; }
            Options.Visibility=Visibility.Collapsed;
            var choice=new CancellationTokenSource();
            var token=choice.Token;
            choosing=choice;
            Button("Choose").Background=Ui.Color("#305047");
            Get<TextBlock>("Target").Text=T("Click a window…","点击目标窗口…");
            Status=T("Click a window within 10s. Minimized or closed? Press Ctrl+O. Esc cancels.","10 秒内点进目标窗口。最小化或还没打开？按 Ctrl+O。按 Esc 取消。");
            try {
                var watch=Stopwatch.StartNew();
                IntPtr clicked=IntPtr.Zero;
                while (watch.ElapsedMilliseconds<10000) {
                    await Task.Delay(16,token);
                    if (Native.Down(27)) break;
                    var current=Native.GetForegroundWindow();
                    if (Native.Down(1)) {
                        clicked=current!=IntPtr.Zero && current!=Ui.Handle(Bar) && Native.PointerOn(current) ? current : IntPtr.Zero;
                        continue;
                    }
                    if (clicked==IntPtr.Zero || clicked!=current || !Native.PointerOn(current)) {
                        clicked=IntPtr.Zero;
                        continue;
                    }
                    await Task.Delay(90,token);
                    if (Native.GetForegroundWindow()!=clicked || !Native.PointerOn(clicked)) { clicked=IntPtr.Zero; continue; }
                    Select(clicked);
                    Bar.Activate(); Prompt.Focus();
                    return;
                }
                Ready();
            } catch (OperationCanceledException) { }
            finally {
                if (choosing==choice) CancelChoice();
                choice.Dispose();
            }
        }
    }
}
