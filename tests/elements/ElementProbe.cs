// Opt-in integration test. Uses the actual stdio server, a WPF app containing
// only synthetic fields, and a separate desktop. No native input or screenshots.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Row = System.Collections.Generic.Dictionary<string, object>;

namespace DeskPilot
{
    internal static class ElementProbe
    {
        const int Count = 11;
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static int sequence, passed, left, right;
        static string hwnd;
        static Window form;
        static CheckBox receipt;
        static TextBox notes;

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 0) {
                int exit = PrivateDesktop.Run();
                if (exit == 0) Console.WriteLine("Private desktop UIA checks passed: " + Count);
                else Console.Error.WriteLine("Private desktop UIA probe failed at check " + exit + ". Run when idle.");
                return exit;
            }
            if (args.Length != 1 || !PrivateDesktop.IsTestDesktop(args[0])) return 101;
            var a = new Button { Content = "Apply", Width = 180 };
            var b = new Button { Content = "Apply", Width = 180 };
            a.Click += (s, e) => left++;
            b.Click += (s, e) => right++;
            receipt = new CheckBox { Content = "Receipt" };
            notes = new TextBox { Text = "Draft" };
            AutomationProperties.SetName(notes, "Notes");
            var panel = new StackPanel { Margin = new Thickness(15) };
            panel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { a, b } });
            panel.Children.Add(receipt);
            panel.Children.Add(notes);
            form = new Window {
                Title = "Local UIA fixture", ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = 32, Top = 32, Width = 430, Height = 200,
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Content = panel
            };
            int result = 102;
            var deadline = new DispatcherTimer { Interval = TimeSpan.FromSeconds(75) };
            deadline.Tick += (s, e) => form.Close();
            form.Loaded += (s, e) => {
                hwnd = new WindowInteropHelper(form).Handle.ToInt64().ToString();
                deadline.Start();
                Task.Run(() => {
                    try { Run(); result = passed == Count ? 0 : 103; }
                    catch (Exception) { result = passed + 1; }
                    finally { form.Dispatcher.BeginInvoke(new Action(form.Close)); }
                });
            };
            new Application().Run(form);
            return result;
        }

        static void Check(bool ok)
        {
            if (!ok) throw new InvalidOperationException();
            passed++;
        }

        static Row Rpc(Process p, string method, object args)
        {
            p.StandardInput.WriteLine(Json.Serialize(new { jsonrpc = "2.0", id = ++sequence, method, @params = args }));
            var response = (Row)Json.DeserializeObject(p.StandardOutput.ReadLine());
            return (Row)response["result"];
        }

        static Row Tool(Process p, string name, object arguments)
        {
            var result = Rpc(p, "tools/call", new { name, arguments });
            var text = ((object[])result["content"]).Cast<Row>().Single(r => (string)r["type"] == "text");
            return (Row)Json.DeserializeObject((string)text["text"]);
        }

        static Row[] Inspect(Process p)
        {
            var result = Tool(p, "skydive_inspect_window", new { hwnd });
            return ((object[])result["controls"]).Cast<Row>().ToArray();
        }

        static Row Act(Process p, Row control, string action, bool dry = false)
        {
            var args = new Row {
                { "hwnd", hwnd }, { "element_ref", control["element_ref"] },
                { "action", action }, { "mode", "background" }, { "dry_run", dry }
            };
            if (action == "set_value") args.Add("text", "Revised");
            return Tool(p, "skydive_act", args);
        }

        static void Run()
        {
            var start = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OpenSkydive.Mcp.exe"),
                "--stdio --approval auto --background --no-visual-hud") {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true
            };
            using (var p = Process.Start(start)) {
                try {
                    Rpc(p, "initialize", new { protocolVersion = "2025-06-18", capabilities = new { },
                        clientInfo = new { name = "local-element-probe", version = "1" } });
                    var buttons = Inspect(p).Where(c => (string)c["control_type"] == "Button" && (string)c["name"] == "Apply")
                        .OrderBy(c => (int)c["x"]).ToArray();
                    Check(buttons.Length == 2 && buttons.All(c => c["element_ref"] != null) &&
                        !Object.Equals(buttons[0]["element_ref"], buttons[1]["element_ref"]));
                    Check((string)Act(p, buttons[1], "invoke", true)["status"] == "dry_run" && left == 0 && right == 0);
                    var result = Act(p, buttons[1], "invoke");
                    Check((string)result["effect"] == "dispatched" && !(bool)result["effect_verified"]);
                    Check(SpinWait.SpinUntil(() => form.Dispatcher.Invoke(() => left == 0 && right == 1), 3000));
                    Check((string)Act(p, buttons[1], "invoke")["status"] == "stale_element");
                    Check((string)Act(p, buttons[0], "invoke")["status"] == "stale_element");
                    Func<Row> box = () => Inspect(p).Single(c => (string)c["control_type"] == "CheckBox");
                    Check((string)Act(p, box(), "check")["effect"] == "confirmed");
                    var checkedBox = box();
                    Check((string)checkedBox["toggle_state"] == "on");
                    Check((string)Act(p, checkedBox, "check")["effect"] == "already_satisfied" &&
                        form.Dispatcher.Invoke(() => receipt.IsChecked == true));
                    var field = Inspect(p).Single(c => (string)c["control_type"] == "Edit");
                    Check((bool)Act(p, field, "set_value")["effect_verified"] && form.Dispatcher.Invoke(() => notes.Text == "Revised"));
                    var old = box();
                    form.Dispatcher.Invoke(() => { form.Title += " changed"; });
                    Check((string)Act(p, old, "uncheck")["status"] == "stale_element" &&
                        form.Dispatcher.Invoke(() => receipt.IsChecked == true && left == 0 && right == 1));
                } finally {
                    p.StandardInput.Close();
                    if (!p.WaitForExit(5000) || p.ExitCode != 0) throw new InvalidOperationException();
                }
            }
        }
    }
}
