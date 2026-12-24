using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DeskPilot
{
    internal static class McpProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            Console.InputEncoding = new UTF8Encoding(false);
            Console.OutputEncoding = new UTF8Encoding(false);

            string approval = "ask";
            string printClient = null;
            bool showCapabilities = false;
            bool zh = false;
            bool visualHud = true;
            bool backgroundDefault = false;
            double hudOpacity = -1.0;

            for (int i = 0; i < args.Length; i++) {
                string a = args[i];
                if (a == "--capabilities" || a == "--help" || a == "-h") {
                    showCapabilities = true;
                } else if (a == "--zh") {
                    zh = true;
                } else if (a == "--en") {
                    zh = false;
                } else if (a == "--no-visual-hud") {
                    visualHud = false;
                } else if (a == "--visual-hud") {
                    visualHud = true;
                } else if (a == "--background") {
                    backgroundDefault = true;
                } else if (a == "--foreground") {
                    backgroundDefault = false;
                } else if (a == "--hud-opacity" && i + 1 < args.Length) {
                    double parsed;
                    if (!Double.TryParse(args[++i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ||
                        parsed < AgentHudStyle.MinHudOpacity || parsed > AgentHudStyle.MaxHudOpacity) {
                        Console.Error.WriteLine("Invalid --hud-opacity value. Use a number between 0.15 and 1.0.");
                        return 2;
                    }
                    hudOpacity = parsed;
                } else if (a == "--stdio") {
                    // Default mode.
                } else if (a == "--approval" && i + 1 < args.Length) {
                    approval = args[++i].Trim().ToLowerInvariant();
                    if (approval != "ask" && approval != "auto") {
                        Console.Error.WriteLine("Invalid --approval mode. Use 'ask' or 'auto'.");
                        return 2;
                    }
                } else if (a == "--print-config") {
                    printClient = (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        ? args[++i] : "all";
                } else {
                    Console.Error.WriteLine("Unknown argument: " + a);
                    return 2;
                }
            }

            Ui.Zh = zh;

            if (showCapabilities) {
                Console.Out.WriteLine(McpProtocol.CapabilitiesJson(approval, visualHud, backgroundDefault, hudOpacity));
                return 0;
            }

            if (printClient != null) {
                string exe = Assembly.GetExecutingAssembly().Location;
                string cfg = McpProtocol.PrintConfig(printClient, exe, approval, backgroundDefault, hudOpacity);
                if (cfg == null) {
                    Console.Error.WriteLine("Unknown client '" + printClient + "'. Use gemini, antigravity, dsh, codex, claude, or all.");
                    return 2;
                }
                Console.Out.WriteLine(cfg);
                return 0;
            }

            using (var backend = new WindowsMcpBackend(approval, visualHud, backgroundDefault, hudOpacity))
            using (var stdin = Console.OpenStandardInput())
            using (var stdout = Console.OpenStandardOutput()) {
                McpProtocol.ServeLoop(backend, stdin, stdout);
            }
            return 0;
        }
    }
}
