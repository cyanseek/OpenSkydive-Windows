using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DeskPilot
{
    internal static class McpTests
    {
        static int passed;

        static void Assert(bool ok, string label)
        {
            if (!ok) throw new Exception("FAILED: " + label);
            Console.WriteLine("ok  " + label);
            passed++;
        }

        sealed class FakeBackend : IMcpBackend
        {
            public string ApprovalMode { get { return "ask"; } }
            public McpActRequest LastAct;
            public McpGuideRequest LastGuide;
            public McpLaunchRequest LastLaunch;
            public McpSessionRequest LastSession;
            public McpDockRequest LastDock;

            public McpToolOutput Status()
            {
                return new McpToolOutput {
                    Data = new { status = "ready", version = McpProtocol.ServerVersion, approval_mode = ApprovalMode, ocr_languages = new[] { "zh-Hans-CN", "en-US" } }
                };
            }
            public McpToolOutput Session(McpSessionRequest req)
            {
                LastSession = req;
                return new McpToolOutput { Data = new { status = req.Action == "start" ? "session_started" : req.Action, active = req.Action == "start" || req.Action == "thinking", mode = req.Mode, dock = req.Dock, goal = req.Goal } };
            }
            public McpToolOutput DockWindow(McpDockRequest req)
            {
                LastDock = req;
                return new McpToolOutput { Data = new { status = req.Action == "dock" ? "docked" : req.Action, zone = req.Zone, ratio = req.Ratio, stole_focus = false } };
            }
            public McpToolOutput LaunchApp(McpLaunchRequest req)
            {
                LastLaunch = req;
                return new McpToolOutput { Data = new { status = req.DryRun ? "dry_run" : "launched", app = req.App, reuse_existing = req.ReuseExisting } };
            }
            public McpToolOutput PreflightChat(string app, int pid)
            {
                return new McpToolOutput {
                    Data = new { schema = "openskydive.check.v1", status = "candidate", code = 0, result = new { app = app, pid = pid, login = "unknown" } }
                };
            }
            public McpToolOutput ListWindows(string app, int pid, string query, bool includeMinimized, bool includeDialogs)
            {
                return new McpToolOutput {
                    Data = new { status = "ok", count = 1, include_dialogs = includeDialogs, windows = new[] { new { hwnd = "1024", pid = 42, app = app ?? "notepad", title = "Notes", is_dialog = false, include_minimized = includeMinimized, query = query } } }
                };
            }
            public McpToolOutput ListApps(string query)
            {
                return new McpToolOutput {
                    Data = new { status = "ok", count = 1, apps = new[] { new { kind = "catalog", name = "Calculator", query = query } } }
                };
            }
            public McpToolOutput InspectWindow(long hwnd, string app, int pid, int maxControls, int uiaTimeoutMs)
            {
                return new McpToolOutput {
                    Data = new { status = "ok", hwnd = hwnd, app = app, max_controls = maxControls, uia_timeout_ms = uiaTimeoutMs, controls = new[] { new { name = "Dark mode", control_type = "Button", x = 211, y = 864 } } }
                };
            }
            public McpToolOutput ReadText(long hwnd, string app, int pid, bool groupsOnly, string query, bool includeBoxes)
            {
                return new McpToolOutput {
                    Data = new {
                        status = "ok", on_device = true, groups_only = groupsOnly, query = query,
                        lines = new[] { "Sample line" },
                        items = includeBoxes ? new[] { new { text = "Sample line", x = 200, y = 120, left = 100, top = 100, right = 300, bottom = 140 } } : null
                    }
                };
            }
            public McpToolOutput ObserveWindow(long hwnd, string app, int pid, bool includeControls, bool includeOcr, bool grid, McpRegion region, int uiaTimeoutMs)
            {
                return new McpToolOutput {
                    Image = new McpImagePayload { Png = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, MimeType = "image/png" },
                    Data = new { status = "ok", hwnd = hwnd, include_controls = includeControls, include_ocr = includeOcr, grid = grid, uia_timeout_ms = uiaTimeoutMs }
                };
            }
            public McpToolOutput GuideOverlay(McpGuideRequest req)
            {
                LastGuide = req;
                return new McpToolOutput { Data = new { status = "shown", kind = req.Kind, x = req.X ?? 500, y = req.Y ?? 500, ocr_text = req.OcrText, duration_ms = req.DurationMs } };
            }
            public McpToolOutput Act(McpActRequest req)
            {
                LastAct = req;
                return new McpToolOutput {
                    Data = new {
                        status = req.DryRun ? "dry_run" : (req.Action == "wait_idle" ? "idle_ready" : "executed"),
                        action = req.Action, control = req.Control, automation_id = req.AutomationId,
                        ocr_text = req.OcrText, x = req.X, y = req.Y,
                        batch_count = req.Steps != null ? req.Steps.Length : 0
                    }
                };
            }
        }

        static Dictionary<string, object> Parse(string json)
        {
            return (Dictionary<string, object>)McpProtocol.Json().DeserializeObject(json);
        }

        static Dictionary<string, object> CallTool(IMcpBackend backend, int id, string name, object arguments)
        {
            var req = McpProtocol.Json().Serialize(new {
                jsonrpc = "2.0", id = id, method = "tools/call",
                @params = new { name = name, arguments = arguments }
            });
            return Parse(McpProtocol.HandleJsonRpc(backend, req));
        }

        static void Main()
        {
            var j = McpProtocol.Json();
            var backend = new FakeBackend();

            // 1. Capabilities and --print-config for all 5 agent clients
            var caps = Parse(McpProtocol.CapabilitiesJson("ask", true, true, 0.55));
            Assert((string)caps["schema"] == "openskydive.mcp.v1" && (string)caps["version"] == "0.14.0", "Capabilities schema and version");
            Assert((string)caps["default_interaction_mode"] == "background", "Capabilities reflect --background default interaction mode");
            var hudCaps = (Dictionary<string, object>)caps["visual_hud"];
            Assert((bool)hudCaps["enabled"] && (bool)hudCaps["black_ai_cursor"] && (bool)hudCaps["window_status_frame"] &&
                (bool)hudCaps["click_through"] && (bool)hudCaps["hover_auto_fade"] && (bool)hudCaps["live_progress_bar"] &&
                (bool)hudCaps["completion_toast"] && (bool)hudCaps["smooth_breathing"] &&
                Math.Abs(Convert.ToDouble(hudCaps["hud_opacity"]) - 0.55) < 0.01 &&
                ((object[])hudCaps["modes"]).Length == 5,
                "Capabilities advertise click-through black AI cursor, smooth breathing, progress bar, hover auto-fade, and hud_opacity");
            var autoCaps = (Dictionary<string, object>)caps["autonomous_runtime"];
            Assert((bool)autoCaps["session_hud"] && (bool)autoCaps["global_double_esc_stop"] &&
                (bool)autoCaps["verify_after"] && (bool)autoCaps["launch_verified_apps"] &&
                (bool)autoCaps["zero_mouse_background"] && (bool)autoCaps["split_screen_docking"] &&
                (bool)autoCaps["window_ghost_opacity"] && (bool)autoCaps["ocr_bounding_boxes"] &&
                (bool)autoCaps["ocr_text_targeting"] && (bool)autoCaps["modal_dialog_discovery"] &&
                (bool)autoCaps["batch_actions"] && (bool)autoCaps["screenshot_grid_overlay"] &&
                (bool)autoCaps["screenshot_region_crop"] && (bool)autoCaps["multiline_type"] &&
                (bool)autoCaps["web_editor_focus"] && (bool)autoCaps["bounded_uia_timeout"] &&
                (bool)autoCaps["user_idle_guard"],
                "Capabilities advertise OCR boxes/targeting, modal dialogs, batch actions, grid/crop, multiline web type, bounded UIA, and idle guard");
            Assert((bool)autoCaps["horizontal_scroll"] && (int)autoCaps["max_scroll_steps"] == 12 &&
                (int)autoCaps["element_ref_lifetime_seconds"] == 60 && ((object[])autoCaps["element_actions"]).Contains("set_value"),
                "Capabilities expose reference actions, lifetime and four-way scrolling");
            var capsNoHud = Parse(McpProtocol.CapabilitiesJson("ask", false));
            Assert(!(bool)((Dictionary<string, object>)capsNoHud["visual_hud"])["enabled"],
                "Capabilities reflect --no-visual-hud override");
            Assert(((object[])caps["tools"]).Length == 12, "Twelve MCP tools advertised");
            foreach (var client in new[] { "gemini", "antigravity", "dsh", "codex", "claude", "all" }) {
                string cfg = McpProtocol.PrintConfig(client, @"D:\Apps\OpenSkydive.Mcp.exe", "ask");
                Assert(!String.IsNullOrWhiteSpace(cfg) && cfg.Contains("OpenSkydive.Mcp.exe"), "PrintConfig supports " + client);
            }
            Assert(McpProtocol.PrintConfig("dsh", "OpenSkydive.Mcp.exe", "ask").Contains("dsh plugin --profile web add"), "DSH config includes plugin install command");
            Assert(McpProtocol.PrintConfig("codex", "OpenSkydive.Mcp.exe", "auto", true, 0.55).Contains("\"--approval\",\"auto\",\"--background\",\"--hud-opacity\",\"0.55\""), "Codex config forwards auto + background + hud-opacity args");
            Assert(McpProtocol.PrintConfig("unknown-client", "OpenSkydive.Mcp.exe", "ask") == null, "Reject unknown print-config client");

            // 2. Protocol version negotiation across supported versions + fallback
            foreach (var ver in McpProtocol.SupportedProtocols) {
                var init = Parse(McpProtocol.HandleJsonRpc(backend, j.Serialize(new {
                    jsonrpc = "2.0", id = 1, method = "initialize",
                    @params = new { protocolVersion = ver, capabilities = new Dictionary<string, object>(), clientInfo = new { name = "test", version = "1.0" } }
                })));
                var r = (Dictionary<string, object>)init["result"];
                Assert((string)r["protocolVersion"] == ver, "Negotiates MCP protocol " + ver);
            }
            var fallback = Parse(McpProtocol.HandleJsonRpc(backend, j.Serialize(new {
                jsonrpc = "2.0", id = 2, method = "initialize", @params = new { protocolVersion = "2099-01-01" }
            })));
            Assert((string)((Dictionary<string, object>)fallback["result"])["protocolVersion"] == "2025-03-26", "Falls back cleanly on unknown protocol version");

            // 3. Notifications return null (no response frame)
            Assert(McpProtocol.HandleJsonRpc(backend, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}") == null, "notifications/initialized emits no response");
            Assert(McpProtocol.HandleJsonRpc(backend, "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/cancelled\"}") == null, "notifications/cancelled emits no response");

            // 4. ping, tools/list, resources/list, prompts/list, unknown method
            var ping = Parse(McpProtocol.HandleJsonRpc(backend, "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"ping\"}"));
            Assert(ping.ContainsKey("result"), "Ping returns result");
            var list = Parse(McpProtocol.HandleJsonRpc(backend, "{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/list\"}"));
            var tools = (object[])((Dictionary<string, object>)list["result"])["tools"];
            Assert(tools.Length == 12, "tools/list returns 12 tools");
            var unknown = Parse(McpProtocol.HandleJsonRpc(backend, "{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"nonexistent/method\"}"));
            Assert((int)((Dictionary<string, object>)unknown["error"])["code"] == -32601, "Unknown method returns -32601");
            var malformed = Parse(McpProtocol.HandleJsonRpc(backend, "{not valid json"));
            Assert((int)((Dictionary<string, object>)malformed["error"])["code"] == -32700, "Malformed JSON returns -32700");

            // 5. All 9 tools happy paths + validation errors
            var st = CallTool(backend, 10, "skydive_status", new Dictionary<string, object>());
            Assert(!(bool)((Dictionary<string, object>)st["result"])["isError"], "skydive_status succeeds");

            var sesStart = CallTool(backend, 101, "skydive_session", new { action = "start", hwnd = "1024", goal = "Compute 7x8", mode = "background", dock = "right", ratio = 0.4, total_steps = 5, hud_opacity = 0.6, window_opacity = 0.7, idle_timeout_ms = 20000 });
            Assert(!(bool)((Dictionary<string, object>)sesStart["result"])["isError"] && backend.LastSession.Goal == "Compute 7x8" && backend.LastSession.Mode == "background" && backend.LastSession.Dock == "right" && backend.LastSession.TotalSteps == 5 && Math.Abs((backend.LastSession.HudOpacity ?? 0) - 0.6) < 0.01 && Math.Abs((backend.LastSession.WindowOpacity ?? 0) - 0.7) < 0.01, "skydive_session start with background + dock + progress + opacity succeeds");
            var sesProg = CallTool(backend, 1011, "skydive_session", new { action = "progress", step = 3, total_steps = 5, stage = "Clicking Multiply", hud_opacity = 0.5 });
            Assert(!(bool)((Dictionary<string, object>)sesProg["result"])["isError"] && backend.LastSession.Action == "progress" && backend.LastSession.Step == 3 && backend.LastSession.Stage == "Clicking Multiply", "skydive_session progress action succeeds");
            var sesEnd = CallTool(backend, 102, "skydive_session", new { action = "end", summary = "Result 56" });
            Assert(!(bool)((Dictionary<string, object>)sesEnd["result"])["isError"] && backend.LastSession.Summary == "Result 56", "skydive_session end with summary succeeds");
            var badSes = CallTool(backend, 103, "skydive_session", new { action = "start" });
            Assert((bool)((Dictionary<string, object>)badSes["result"])["isError"], "skydive_session start requires hwnd or app");
            var badSesOp = CallTool(backend, 1031, "skydive_session", new { action = "progress", hud_opacity = 0.05 });
            Assert((bool)((Dictionary<string, object>)badSesOp["result"])["isError"], "skydive_session rejects out-of-range hud_opacity");

            var dockOk = CallTool(backend, 106, "skydive_dock", new { action = "dock", hwnd = "1024", zone = "right", ratio = 0.35, window_opacity = 0.65, hud_opacity = 0.55 });
            Assert(!(bool)((Dictionary<string, object>)dockOk["result"])["isError"] && backend.LastDock.Zone == "right" && Math.Abs(backend.LastDock.Ratio - 0.35) < 0.01 && Math.Abs((backend.LastDock.WindowOpacity ?? 0) - 0.65) < 0.01, "skydive_dock right zone with ghost window opacity succeeds");
            var dockOpacity = CallTool(backend, 1061, "skydive_dock", new { action = "opacity", hwnd = "1024", window_opacity = 0.5, hud_opacity = 0.4 });
            Assert(!(bool)((Dictionary<string, object>)dockOpacity["result"])["isError"] && backend.LastDock.Action == "opacity", "skydive_dock opacity action succeeds");
            var dockRestore = CallTool(backend, 107, "skydive_dock", new { action = "restore_all" });
            Assert(!(bool)((Dictionary<string, object>)dockRestore["result"])["isError"], "skydive_dock restore_all succeeds");
            var badDock = CallTool(backend, 108, "skydive_dock", new { action = "dock", hwnd = "1024", zone = "center" });
            Assert((bool)((Dictionary<string, object>)badDock["result"])["isError"], "skydive_dock rejects invalid zone");
            var badDockOp = CallTool(backend, 1081, "skydive_dock", new { action = "opacity", hwnd = "1024", window_opacity = 0.1 });
            Assert((bool)((Dictionary<string, object>)badDockOp["result"])["isError"], "skydive_dock rejects out-of-range window_opacity");

            var launch = CallTool(backend, 104, "skydive_launch_app", new { app = "calc", dock = "right", background = true, reuse_existing = true, dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)launch["result"])["isError"] && backend.LastLaunch.App == "calc" && backend.LastLaunch.Dock == "right" && backend.LastLaunch.Background && backend.LastLaunch.DryRun, "skydive_launch_app dry_run with dock+background succeeds");
            var badLaunch = CallTool(backend, 105, "skydive_launch_app", new { app = "" });
            Assert((bool)((Dictionary<string, object>)badLaunch["result"])["isError"], "skydive_launch_app requires non-empty app");

            var pre = CallTool(backend, 11, "skydive_preflight_chat", new { app = "qq", pid = 1234 });
            Assert(!(bool)((Dictionary<string, object>)pre["result"])["isError"], "skydive_preflight_chat accepts qq + pid");
            var badPre = CallTool(backend, 12, "skydive_preflight_chat", new { app = "chrome" });
            Assert((bool)((Dictionary<string, object>)badPre["result"])["isError"], "skydive_preflight_chat rejects non-chat apps");

            var wins = CallTool(backend, 13, "skydive_list_windows", new { app = "notepad", include_minimized = false, include_dialogs = true });
            Assert(!(bool)((Dictionary<string, object>)wins["result"])["isError"], "skydive_list_windows with include_dialogs succeeds");

            var apps = CallTool(backend, 14, "skydive_list_apps", new { query = "calc" });
            Assert(!(bool)((Dictionary<string, object>)apps["result"])["isError"], "skydive_list_apps succeeds");

            var insp = CallTool(backend, 15, "skydive_inspect_window", new { hwnd = "1024", max_controls = 50, uia_timeout_ms = 1200 });
            Assert(!(bool)((Dictionary<string, object>)insp["result"])["isError"], "skydive_inspect_window with uia_timeout_ms succeeds");
            var badInspTimeout = CallTool(backend, 151, "skydive_inspect_window", new { hwnd = "1024", uia_timeout_ms = 50 });
            Assert((bool)((Dictionary<string, object>)badInspTimeout["result"])["isError"], "skydive_inspect_window rejects out-of-range uia_timeout_ms");
            var badInsp = CallTool(backend, 16, "skydive_inspect_window", new { max_controls = 50 });
            Assert((bool)((Dictionary<string, object>)badInsp["result"])["isError"], "skydive_inspect_window requires hwnd or app");

            var read = CallTool(backend, 17, "skydive_read_text", new { app = "qq", groups_only = true, include_boxes = true });
            Assert(!(bool)((Dictionary<string, object>)read["result"])["isError"], "skydive_read_text with include_boxes succeeds");

            var obs = CallTool(backend, 18, "skydive_observe_window", new { hwnd = "0x400", include_controls = true, include_ocr = true, grid = true, region = new { left = 100, top = 100, right = 600, bottom = 500 }, uia_timeout_ms = 800 });
            var obsContent = (object[])((Dictionary<string, object>)obs["result"])["content"];
            Assert(obsContent.Length == 2 && (string)((Dictionary<string, object>)obsContent[0])["type"] == "image" &&
                (string)((Dictionary<string, object>)obsContent[0])["mimeType"] == "image/png",
                "skydive_observe_window with grid + region crop returns MCP image block plus JSON metadata");
            var badRegion = CallTool(backend, 181, "skydive_observe_window", new { hwnd = "1024", region = new { left = 500, top = 100, right = 505, bottom = 500 } });
            Assert((bool)((Dictionary<string, object>)badRegion["result"])["isError"], "skydive_observe_window rejects too-narrow region crop");

            var guide = CallTool(backend, 19, "skydive_guide_overlay", new { hwnd = "1024", kind = "circle", ocr_text = "Submit", match_index = -1, text = "Click here", duration_ms = 2000 });
            Assert(!(bool)((Dictionary<string, object>)guide["result"])["isError"] && backend.LastGuide.DurationMs == 2000 && backend.LastGuide.OcrText == "Submit" && backend.LastGuide.MatchIndex == -1, "skydive_guide_overlay supports ocr_text + match_index");
            var badGuide = CallTool(backend, 20, "skydive_guide_overlay", new { hwnd = "1024", kind = "point" });
            Assert((bool)((Dictionary<string, object>)badGuide["result"])["isError"], "skydive_guide_overlay requires control, automation_id, ocr_text, or x/y");

            var actDry = CallTool(backend, 21, "skydive_act", new { hwnd = "1024", action = "click", control = "Bar chart", mode = "background", verify_after = true, verify_controls = false, verify_ocr = true, verify_grid = true, fast = true, min_idle_ms = 1500, dry_run = true, step = 2, total_steps = 5, stage = "Switching to bar chart" });
            Assert(!(bool)((Dictionary<string, object>)actDry["result"])["isError"] && backend.LastAct.DryRun && backend.LastAct.Mode == "background" && backend.LastAct.VerifyAfter && !backend.LastAct.VerifyControls && backend.LastAct.VerifyOcr && backend.LastAct.VerifyGrid && backend.LastAct.Fast && backend.LastAct.MinIdleMs == 1500 && backend.LastAct.Control == "Bar chart",
                "skydive_act supports background + fast + min_idle_ms + verify_controls/verify_ocr/verify_grid + inline progress");
            var actOcr = CallTool(backend, 210, "skydive_act", new { hwnd = "1024", action = "click", ocr_text = "First frame", match_index = 0, dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actOcr["result"])["isError"] && backend.LastAct.OcrText == "First frame",
                "skydive_act supports ocr_text targeting");
            var actAid = CallTool(backend, 2101, "skydive_act", new { hwnd = "1024", action = "type", automation_id = "1148", control_type = "Edit", text = "Line 1\nLine 2", clear_first = true, submit = true, newline_mode = "shift_enter", dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actAid["result"])["isError"] && backend.LastAct.AutomationId == "1148" && backend.LastAct.ControlType == "Edit" && backend.LastAct.ClearFirst && backend.LastAct.Submit && backend.LastAct.NewlineMode == "shift_enter" && backend.LastAct.Text == "Line 1\nLine 2",
                "skydive_act supports automation_id, control_type, multiline type, clear_first, submit, and newline_mode");
            var actTypeClick = CallTool(backend, 211, "skydive_act", new { hwnd = "1024", action = "type", control = "Search", text = "hello", dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actTypeClick["result"])["isError"] && backend.LastAct.Control == "Search" && backend.LastAct.Text == "hello",
                "skydive_act supports click-before-type");
            var actWait = CallTool(backend, 212, "skydive_act", new { hwnd = "1024", action = "wait", wait_ms = 250, dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actWait["result"])["isError"] && backend.LastAct.WaitMs == 250,
                "skydive_act supports wait action");
            var actWaitIdle = CallTool(backend, 2121, "skydive_act", new { action = "wait_idle", min_idle_ms = 2500, wait_ms = 12000, dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actWaitIdle["result"])["isError"] && backend.LastAct.Action == "wait_idle" && backend.LastAct.MinIdleMs == 2500 && backend.LastAct.WaitMs == 12000,
                "skydive_act supports wait_idle without requiring hwnd");
            var actBatch = CallTool(backend, 2122, "skydive_act", new {
                hwnd = "1024", action = "batch", fast = true, verify_after = true, verify_controls = false, dry_run = true,
                steps = new object[] {
                    new { action = "click", ocr_text = "Address" },
                    new { action = "type", text = "https://example.com", clear_first = true, submit = true },
                    new { action = "wait", wait_ms = 300 }
                }
            });
            Assert(!(bool)((Dictionary<string, object>)actBatch["result"])["isError"] && backend.LastAct.Steps != null && backend.LastAct.Steps.Length == 3 && backend.LastAct.Steps[0].OcrText == "Address" && backend.LastAct.Steps[1].ClearFirst && backend.LastAct.Steps[1].Submit,
                "skydive_act supports ordered batch execution");
            var badBatchPaste = CallTool(backend, 2123, "skydive_act", new {
                hwnd = "1024", action = "batch", dry_run = true,
                steps = new object[] { new { action = "key", text = "Ctrl+V" } }
            });
            Assert((bool)((Dictionary<string, object>)badBatchPaste["result"])["isError"], "skydive_act batch keeps ctrl+v blocked");
            var badBatchEmpty = CallTool(backend, 2124, "skydive_act", new { hwnd = "1024", action = "batch", steps = new object[0] });
            Assert((bool)((Dictionary<string, object>)badBatchEmpty["result"])["isError"], "skydive_act batch rejects empty steps");

            foreach (var k in new[] { "ctrl+f", "Ctrl+T", "ctrl+r", "ctrl+tab", "ctrl+shift+tab", "alt+left", "alt+right", "shift+enter", "shift+tab" }) {
                var rKey = CallTool(backend, 213, "skydive_act", new { hwnd = "1024", action = "key", text = k, dry_run = true });
                Assert(!(bool)((Dictionary<string, object>)rKey["result"])["isError"], "skydive_act supports safe navigation key " + k);
            }
            var badPaste = CallTool(backend, 215, "skydive_act", new { hwnd = "1024", action = "key", text = "ctrl+v", dry_run = true });
            Assert((bool)((Dictionary<string, object>)badPaste["result"])["isError"], "skydive_act keeps clipboard paste (ctrl+v) blocked");
            var badBidiType = CallTool(backend, 2151, "skydive_act", new { hwnd = "1024", action = "type", text = "hello\u202eworld", dry_run = true });
            Assert((bool)((Dictionary<string, object>)badBidiType["result"])["isError"], "skydive_act multiline type still blocks bidi override chars");
            var actOffice = CallTool(backend, 22, "skydive_act", new { app = "excel", action = "office_chart", text = "Make it a column chart", dry_run = true });
            Assert(!(bool)((Dictionary<string, object>)actOffice["result"])["isError"], "skydive_act supports office_chart");

            var reference = Guid.NewGuid().ToString("N");
            foreach (var verb in new[] { "invoke", "check", "uncheck", "select", "expand", "collapse" }) {
                var request = CallTool(backend, 230, "skydive_act", new { hwnd = "1024", pid = 42, action = verb, element_ref = reference, dry_run = true });
                Assert(!(bool)((Dictionary<string, object>)request["result"])["isError"] && backend.LastAct.Action == verb &&
                    backend.LastAct.ElementRef == reference && backend.LastAct.Mode == "background" && backend.LastAct.DryRun,
                    "Reference action uses only UIA · " + verb);
            }
            var setValue = CallTool(backend, 231, "skydive_act", new { hwnd = "1024", element_ref = reference, action = "set_value", text = "A\n乙" });
            Assert(!(bool)((Dictionary<string, object>)setValue["result"])["isError"] && backend.LastAct.Text == "A\n乙" &&
                !backend.LastAct.Submit && backend.LastAct.UiaTimeoutMs == 5000, "Replace a value without submitting");
            foreach (var direction in new[] { "up", "down", "left", "right" }) {
                var scroll = CallTool(backend, 232, "skydive_act", new { hwnd = "1024", action = "scroll", text = direction, scroll_steps = 12, x = 0, y = 0 });
                Assert(!(bool)((Dictionary<string, object>)scroll["result"])["isError"] && backend.LastAct.Text == direction &&
                    backend.LastAct.ScrollSteps == 12 && backend.LastAct.X == 0, "Bounded scroll · " + direction);
            }
            var scrollBatch = CallTool(backend, 233, "skydive_act", new { hwnd = "1024", action = "batch",
                steps = new object[] { new { action = "scroll", text = "left", scroll_steps = 1 }, new { action = "scroll", text = "down" } } });
            Assert(!(bool)((Dictionary<string, object>)scrollBatch["result"])["isError"] &&
                backend.LastAct.Steps[0].ScrollSteps == 1 && backend.LastAct.Steps[1].ScrollSteps == 0, "Independent scroll amounts in batch");

            // Reject invalid act arguments
            foreach (var bad in new object[] {
                new { hwnd = "1024", action = "shell", text = "calc" },
                new { hwnd = "1024", action = "click", x = 1001, y = 500 },
                new { hwnd = "1024", action = "drag", x = 10, y = 10 },
                new { hwnd = "1024", action = "key", text = "ctrl+alt+delete" },
                new { hwnd = "1024", action = "scroll", text = "diagonal" },
                new { hwnd = "1024", action = "scroll", text = "up", scroll_steps = 0 },
                new { hwnd = "1024", action = "scroll", text = "left", x = 10 },
                new { hwnd = "1024", action = "scroll", text = "left", scroll_steps = 13 },
                new { hwnd = "1024", action = "scroll", text = "down", scroll_steps = 1.5 },
                new { hwnd = "1024", action = "click", control = "Save", scroll_steps = 2 },
                new { hwnd = "1024", action = "invoke" },
                new { hwnd = "1024", action = "invoke", element_ref = "invalid" },
                new { app = "notepad", action = "invoke", element_ref = reference },
                new { hwnd = "1024", action = "invoke", element_ref = reference, control = "Save" },
                new { hwnd = "1024", action = "invoke", element_ref = reference, x = 100, y = 100 },
                new { hwnd = "1024", action = "invoke", element_ref = reference, mode = "foreground" },
                new { hwnd = "1024", action = "invoke", element_ref = reference, allow_foreground_fallback = true },
                new { hwnd = "1024", action = "click", element_ref = reference, control = "Save" },
                new { hwnd = "1024", action = "set_value", element_ref = reference, text = "A", submit = true },
                new { hwnd = "1024", action = "set_value", element_ref = reference, text = "A\u202e" },
                new { hwnd = "1024", action = "set_value", element_ref = reference, text = new string('a',8193) },
                new { hwnd = "1024", action = "set_value", element_ref = reference },
                new { hwnd = "1024", action = "batch", steps = new[] { new { action = "click", control = "Save", element_ref = reference } } },
                new { hwnd = "1024", action = "batch", steps = new[] { new { action = "check", element_ref = reference } } },
                new { hwnd = "1024", action = "batch", steps = new[] { new { action = "scroll", text = "right", scroll_steps = -1 } } },
                new { hwnd = "1024", action = "type", text = "" },
                new { action = "restore" }
            }) {
                var r = CallTool(backend, 23, "skydive_act", bad);
                Assert((bool)((Dictionary<string, object>)r["result"])["isError"], "skydive_act rejects invalid payload");
            }

            // 6. Both stdio transports: newline-delimited AND Content-Length framed
            string pingReq = "{\"jsonrpc\":\"2.0\",\"id\":99,\"method\":\"ping\"}";
            string ndStream = pingReq + "\n";
            using (var inp = new MemoryStream(Encoding.UTF8.GetBytes(ndStream)))
            using (var outp = new MemoryStream()) {
                McpProtocol.ServeLoop(backend, inp, outp);
                string txt = Encoding.UTF8.GetString(outp.ToArray());
                Assert(!txt.StartsWith("Content-Length:") && txt.Contains("\"id\":99"), "ServeLoop replies in NDJSON for NDJSON input");
            }

            byte[] pingBytes = Encoding.UTF8.GetBytes(pingReq);
            string framedStream = "Content-Length: " + pingBytes.Length + "\r\n\r\n" + pingReq;
            using (var inp = new MemoryStream(Encoding.UTF8.GetBytes(framedStream)))
            using (var outp = new MemoryStream()) {
                McpProtocol.ServeLoop(backend, inp, outp);
                string txt = Encoding.UTF8.GetString(outp.ToArray());
                Assert(txt.StartsWith("Content-Length:") && txt.Contains("\"id\":99"), "ServeLoop replies with Content-Length framing for framed input");
            }

            Console.WriteLine("Passed " + passed + " MCP protocol checks.");
        }
    }
}
