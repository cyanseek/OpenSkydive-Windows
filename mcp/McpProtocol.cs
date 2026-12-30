using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace DeskPilot
{
    internal sealed class McpImagePayload
    {
        internal byte[] Png;
        internal string MimeType;
    }

    internal sealed class McpToolOutput
    {
        internal bool IsError;
        internal object Data;
        internal McpImagePayload Image;
    }

    internal sealed class McpRegion
    {
        internal int Left, Top, Right, Bottom;
    }

    internal sealed class McpBatchStep
    {
        internal string Action;
        internal int ScrollSteps;
        internal string Control;
        internal string AutomationId;
        internal string ControlType;
        internal string OcrText;
        internal int MatchIndex;
        internal int? X, Y, X2, Y2;
        internal string Text;
        internal int WaitMs;
        internal int MinIdleMs;
        internal bool ClearFirst;
        internal bool Submit;
        internal string NewlineMode;
        internal string Stage;
    }

    internal sealed class McpActRequest
    {
        internal long Hwnd;
        internal string ElementRef;
        internal int ScrollSteps;
        internal string App;
        internal int Pid;
        internal string Action;
        internal string Control;
        internal string AutomationId;
        internal string ControlType;
        internal string OcrText;
        internal int MatchIndex;
        internal int? X, Y, X2, Y2;
        internal string Text;
        internal int WaitMs;
        internal int MinIdleMs;
        internal bool ClearFirst;
        internal bool Submit;
        internal string NewlineMode;
        internal bool Fast;
        internal string Mode; // "", "background", "foreground", "auto"
        internal bool AllowForegroundFallback;
        internal bool VerifyAfter;
        internal bool VerifyControls = true;
        internal bool VerifyOcr;
        internal bool VerifyGrid;
        internal McpRegion VerifyRegion;
        internal int UiaTimeoutMs = 1500;
        internal bool DryRun;
        internal int? Step;
        internal int? TotalSteps;
        internal int? Progress;
        internal string Stage;
        internal McpBatchStep[] Steps;
    }

    internal sealed class McpLaunchRequest
    {
        internal string App;
        internal bool ReuseExisting;
        internal string Dock;
        internal double DockRatio;
        internal bool Background;
        internal double? WindowOpacity;
        internal int WaitMs;
        internal bool DryRun;
    }

    internal sealed class McpSessionRequest
    {
        internal string Action; // "start", "thinking", "progress", "status", "end", "resume"
        internal long Hwnd;
        internal string App;
        internal int Pid;
        internal string Goal;
        internal string Stage;
        internal string Summary;
        internal int? Step;
        internal int? TotalSteps;
        internal int? Progress;
        internal double? HudOpacity;
        internal double? WindowOpacity;
        internal string Mode; // "", "background", "foreground"
        internal string Dock;
        internal double DockRatio;
        internal int IdleTimeoutMs;
    }

    internal sealed class McpDockRequest
    {
        internal string Action; // "dock", "opacity", "restore", "restore_all", "status"
        internal long Hwnd;
        internal string App;
        internal int Pid;
        internal string Zone;
        internal double Ratio;
        internal double? WindowOpacity;
        internal double? HudOpacity;
    }

    internal sealed class McpGuideRequest
    {
        internal long Hwnd;
        internal string App;
        internal int Pid;
        internal string Kind;
        internal string Control;
        internal string AutomationId;
        internal string ControlType;
        internal string OcrText;
        internal int MatchIndex;
        internal int? X, Y;
        internal string Text;
        internal int DurationMs;
    }

    internal interface IMcpBackend
    {
        string ApprovalMode { get; }
        McpToolOutput Status();
        McpToolOutput Session(McpSessionRequest req);
        McpToolOutput DockWindow(McpDockRequest req);
        McpToolOutput LaunchApp(McpLaunchRequest req);
        McpToolOutput PreflightChat(string app, int pid);
        McpToolOutput ListWindows(string app, int pid, string query, bool includeMinimized, bool includeDialogs);
        McpToolOutput ListApps(string query);
        McpToolOutput InspectWindow(long hwnd, string app, int pid, int maxControls, int uiaTimeoutMs);
        McpToolOutput ReadText(long hwnd, string app, int pid, bool groupsOnly, string query, bool includeBoxes);
        McpToolOutput ObserveWindow(long hwnd, string app, int pid, bool includeControls, bool includeOcr, bool grid, McpRegion region, int uiaTimeoutMs);
        McpToolOutput GuideOverlay(McpGuideRequest req);
        McpToolOutput Act(McpActRequest req);
    }

    internal static class McpProtocol
    {
        internal const string ServerName = "openskydive-windows";
        internal const string ServerVersion = "0.14.0";
        internal static readonly string[] ElementActions = { "invoke", "check", "uncheck", "select", "expand", "collapse", "set_value" };
        internal const int ReferenceLifetimeSeconds = 60;
        internal const string CapabilitiesSchema = "openskydive.mcp.v1";
        internal static readonly string[] SupportedProtocols = new[] {
            "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"
        };
        internal static readonly string[] ToolNames = new[] {
            "skydive_status",
            "skydive_session",
            "skydive_dock",
            "skydive_launch_app",
            "skydive_preflight_chat",
            "skydive_list_windows",
            "skydive_list_apps",
            "skydive_inspect_window",
            "skydive_read_text",
            "skydive_observe_window",
            "skydive_guide_overlay",
            "skydive_act"
        };

        internal static JavaScriptSerializer Json()
        {
            return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024, RecursionLimit = 64 };
        }

        internal static string CapabilitiesJson(string approvalMode, bool visualHud = true, bool backgroundDefault = false, double hudOpacity = -1.0)
        {
            double effectiveOpacity = hudOpacity > 0.0
                ? AgentHudStyle.ClampHudOpacity(hudOpacity)
                : (backgroundDefault ? AgentHudStyle.DefaultBackgroundHudOpacity : AgentHudStyle.MaxHudOpacity);
            return Json().Serialize(new {
                schema = CapabilitiesSchema,
                server = ServerName,
                version = ServerVersion,
                transport = new[] { "stdio-ndjson", "stdio-content-length" },
                protocols = SupportedProtocols,
                approval_mode = approvalMode,
                approval_modes = new[] { "ask", "auto" },
                default_interaction_mode = backgroundDefault ? "background" : "foreground",
                visual_hud = new {
                    enabled = visualHud,
                    black_ai_cursor = true,
                    window_status_frame = true,
                    click_through = true,
                    hud_opacity = effectiveOpacity,
                    hover_auto_fade = true,
                    live_progress_bar = true,
                    completion_toast = true,
                    smooth_breathing = true,
                    modes = new[] { "observing", "thinking", "background", "pending", "operating" }
                },
                autonomous_runtime = new {
                    session_hud = true,
                    global_double_esc_stop = true,
                    verify_after = true,
                    launch_verified_apps = true,
                    zero_mouse_background = true,
                    split_screen_docking = true,
                    window_ghost_opacity = true,
                    ocr_bounding_boxes = true,
                    ocr_text_targeting = true,
                    modal_dialog_discovery = true,
                    batch_actions = true,
                    screenshot_grid_overlay = true,
                    screenshot_region_crop = true,
                    multiline_type = true,
                    web_editor_focus = true,
                    bounded_uia_timeout = true,
                    user_idle_guard = true,
                    element_actions = ElementActions,
                    element_ref_lifetime_seconds = ReferenceLifetimeSeconds,
                    horizontal_scroll = true,
                    max_scroll_steps = 12,
                    dock_zones = WindowDock.ValidZones
                },
                clients = new[] { "gemini", "antigravity", "dsh", "codex", "claude" },
                tools = ToolNames,
                safety = new {
                    excludes_terminals_and_password_managers = true,
                    blocks_password_fields = true,
                    yields_on_user_input = true,
                    on_device_ocr_no_upload = true,
                    zero_content_chat_preflight = true
                }
            });
        }

        internal static string PrintConfig(string client, string executablePath, string approvalMode, bool backgroundDefault = false, double hudOpacity = -1.0)
        {
            string key = (client ?? "all").Trim().ToLowerInvariant();
            string exe = String.IsNullOrWhiteSpace(executablePath) ? "OpenSkydive.Mcp.exe" : executablePath;
            var argList = new List<string>();
            if (approvalMode == "auto") { argList.Add("--approval"); argList.Add("auto"); }
            if (backgroundDefault) argList.Add("--background");
            if (hudOpacity > 0.0) {
                argList.Add("--hud-opacity");
                argList.Add(AgentHudStyle.ClampHudOpacity(hudOpacity).ToString("0.##", CultureInfo.InvariantCulture));
            }
            string[] args = argList.ToArray();
            var j = Json();

            if (key == "gemini") {
                return j.Serialize(new {
                    mcpServers = new Dictionary<string, object> {
                        { ServerName, new { command = exe, args = args } }
                    }
                });
            }
            if (key == "antigravity") {
                return j.Serialize(new {
                    mcpServers = new Dictionary<string, object> {
                        { ServerName, new { command = exe, args = args } }
                    }
                });
            }
            if (key == "dsh" || key == "deepseek" || key == "deepseek-harness") {
                return j.Serialize(new {
                    install = "dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main",
                    plugin = "openskydive-windows/plugin",
                    config = new {
                        executablePath = exe,
                        approval = approvalMode,
                        background = backgroundDefault,
                        hudOpacity = hudOpacity > 0.0 ? AgentHudStyle.ClampHudOpacity(hudOpacity) : (backgroundDefault ? AgentHudStyle.DefaultBackgroundHudOpacity : AgentHudStyle.MaxHudOpacity),
                        language = "zh"
                    },
                    mcpServer = new { command = exe, args = args }
                });
            }
            if (key == "codex") {
                var sb = new StringBuilder();
                sb.AppendLine("[mcp_servers.openskydive-windows]");
                sb.AppendLine("command = " + j.Serialize(exe));
                sb.Append("args = " + j.Serialize(args));
                return sb.ToString();
            }
            if (key == "claude") {
                string extra = args.Length > 0 ? " " + String.Join(" ", args) : "";
                return "claude mcp add --transport stdio " + ServerName + " -- \"" + exe + "\"" + extra;
            }
            if (key == "all") {
                return j.Serialize(new {
                    executable = exe,
                    approval = approvalMode,
                    background = backgroundDefault,
                    hud_opacity = hudOpacity > 0.0 ? AgentHudStyle.ClampHudOpacity(hudOpacity) : (backgroundDefault ? AgentHudStyle.DefaultBackgroundHudOpacity : AgentHudStyle.MaxHudOpacity),
                    gemini_cli = new {
                        file = "~/.gemini/settings.json",
                        config = new { mcpServers = new Dictionary<string, object> { { ServerName, new { command = exe, args = args } } } }
                    },
                    antigravity = new {
                        plugin_dir = "~/.gemini/config/plugins/openskydive-windows",
                        mcp_config = new { mcpServers = new Dictionary<string, object> { { ServerName, new { command = exe, args = args } } } }
                    },
                    deepseek_harness = new {
                        install = "dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main",
                        plugin = "openskydive-windows/plugin",
                        config = new { executablePath = exe, approval = approvalMode, background = backgroundDefault, language = "zh" }
                    },
                    codex = new {
                        file = "~/.codex/config.toml",
                        toml = "[mcp_servers.openskydive-windows]\ncommand = " + j.Serialize(exe) + "\nargs = " + j.Serialize(args)
                    },
                    claude_code = new {
                        command = "claude mcp add --transport stdio " + ServerName + " -- \"" + exe + "\"" + (args.Length > 0 ? " " + String.Join(" ", args) : "")
                    }
                });
            }
            return null;
        }

        internal static object[] ToolDefinitions()
        {
            var ro = new { readOnlyHint = true, destructiveHint = false, idempotentHint = true, openWorldHint = false };
            var guideHint = new { readOnlyHint = false, destructiveHint = false, idempotentHint = false, openWorldHint = false };
            var actHint = new { readOnlyHint = false, destructiveHint = true, idempotentHint = false, openWorldHint = false };

            return new object[] {
                new {
                    name = "skydive_status",
                    description = "Check OpenSkydive for Windows runtime capabilities: OS, work area, user_idle_ms, active foreground_window (titles of excluded apps redacted), installed Windows OCR languages, desktop speech recognizers, autonomous session & Esc×2 kill-switch state, live progress & HUD opacity, approval policy, and safety guards.",
                    inputSchema = new { type = "object", properties = new Dictionary<string, object>(), additionalProperties = false },
                    annotations = ro
                },
                new {
                    name = "skydive_session",
                    description = "Manage a desktop session (start, thinking, progress, status, end, resume). Background actions avoid pointer input, though some apps may activate themselves. Optional docking, window and HUD opacity, progress indicators and completion summary.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "action", new { type = "string", @enum = new[] { "start", "thinking", "progress", "status", "end", "resume" }, description = "Session lifecycle or live progress update action." } },
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string (used for start/thinking/progress)." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID." } },
                            { "goal", new { type = "string", description = "Short human-readable task label shown in the live window status pill (e.g. 'Calculate 7x8')." } },
                            { "stage", new { type = "string", description = "Short current step/stage description shown in the progress pill (e.g. 'Clicking Multiply')." } },
                            { "step", new { type = "integer", minimum = 0, maximum = 1000, description = "Current completed/active step index (e.g. 3 of 5)." } },
                            { "total_steps", new { type = "integer", minimum = 1, maximum = 1000, description = "Total planned steps for a determinate progress bar." } },
                            { "progress", new { type = "integer", minimum = 0, maximum = 100, description = "Explicit completion percentage 0..100 (optional; auto-computed from step/total_steps if omitted)." } },
                            { "summary", new { type = "string", description = "Optional completion summary shown briefly in the green completion toast on action='end'." } },
                            { "hud_opacity", new { type = "number", minimum = 0.15, maximum = 1.0, description = "Adjust HUD border & black cursor opacity (0.15..1.0; background default 0.78)." } },
                            { "window_opacity", new { type = "number", minimum = 0.25, maximum = 1.0, description = "Optional semi-transparent ghost opacity for the AI target window itself (0.25..1.0; automatically restored on restore/restore_all)." } },
                            { "mode", new { type = "string", @enum = new[] { "background", "foreground" }, description = "Session interaction mode: 'background' uses window APIs. Apps may self-activate. 'foreground' uses physical input." } },
                            { "dock", new { type = "string", @enum = WindowDock.ValidZones, description = "Optional split-screen AI lane to dock the target window into without activating it (e.g. 'right', 'top_right')." } },
                            { "ratio", new { type = "number", minimum = 0.25, maximum = 0.75, description = "Screen slice fraction for dock (default 0.40, i.e. AI uses 40% and user keeps 60%)." } },
                            { "idle_timeout_ms", new { type = "integer", minimum = 5000, maximum = 120000, description = "Auto-release HUD timeout in ms if no tool call arrives (default 30000)." } }
                        },
                        required = new[] { "action" },
                        additionalProperties = false
                    },
                    annotations = guideHint
                },
                new {
                    name = "skydive_dock",
                    description = "Confine an AI target window to one slice of the screen (right, left, top_right, bottom_right, top_left, bottom_left, top, bottom) without stealing focus, adjust target window_opacity (0.25..1.0 ghost mode) or hud_opacity (0.15..1.0), or restore docked windows and opacity back to original state.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "action", new { type = "string", @enum = new[] { "dock", "opacity", "restore", "restore_all", "status" }, description = "Dock a window, adjust window/HUD opacity in place, restore one window, restore all docked/ghost windows, or check dock status." } },
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID." } },
                            { "zone", new { type = "string", @enum = WindowDock.ValidZones, description = "Screen zone for action='dock' (default 'right')." } },
                            { "ratio", new { type = "number", minimum = 0.25, maximum = 0.75, description = "Fraction of screen work area allocated to the AI lane (default 0.40)." } },
                            { "window_opacity", new { type = "number", minimum = 0.25, maximum = 1.0, description = "Optional semi-transparent opacity (0.25..1.0) applied to the target AI window; restored automatically by restore/restore_all." } },
                            { "hud_opacity", new { type = "number", minimum = 0.15, maximum = 1.0, description = "Optional HUD frame & cursor opacity (0.15..1.0)." } }
                        },
                        required = new[] { "action" },
                        additionalProperties = false
                    },
                    annotations = guideHint
                },
                new {
                    name = "skydive_launch_app",
                    description = "Launch or reuse a verified built-in Windows app (notepad, calc, mspaint, excel, powerpnt, winword, msedge, chrome, wechat, qq, or practice for OpenSkydive Practice window) and return its live HWND and bounds. Supports optional split-screen dock, background=true, and semi-transparent ghost window_opacity (0.25..1.0).",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "app", new { type = "string", description = "Verified app alias: notepad, calc, mspaint, excel, powerpnt, winword, msedge, chrome, wechat, qq, or practice." } },
                            { "reuse_existing", new { type = "boolean", description = "Reuse an already-open unique window of this app if present (default true)." } },
                            { "dock", new { type = "string", @enum = WindowDock.ValidZones, description = "Optional screen lane to snap the launched window into (e.g. 'right')." } },
                            { "ratio", new { type = "number", minimum = 0.25, maximum = 0.75, description = "Fraction of screen width/height for dock (default 0.40)." } },
                            { "background", new { type = "boolean", description = "Preserve user's foreground window after launching/docking (default follows server --background)." } },
                            { "window_opacity", new { type = "number", minimum = 0.25, maximum = 1.0, description = "Optional semi-transparent ghost opacity (0.25..1.0) applied to the launched AI window." } },
                            { "wait_ms", new { type = "integer", minimum = 500, maximum = 15000, description = "Max milliseconds to wait for the launched window to appear (default 5000)." } },
                            { "dry_run", new { type = "boolean", description = "Validate verified executable path and existing windows without launching (default false)." } }
                        },
                        required = new[] { "app" },
                        additionalProperties = false
                    },
                    annotations = actHint
                },
                new {
                    name = "skydive_preflight_chat",
                    description = "Read-only, zero-content preflight for QQ or WeChat windows. Reports PID, hidden, minimized, cloaked (other virtual desktop), and enabled metadata without reading window titles, chats, or login status.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "app", new { type = "string", @enum = new[] { "qq", "wechat" }, description = "Chat client to inspect: qq or wechat." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID to recheck." } }
                        },
                        required = new[] { "app" },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_list_windows",
                    description = "List eligible non-excluded top-level Windows frames AND visible modal/file dialogs (#32770 Open/Save/Folder pickers) with HWND, owner_hwnd, is_dialog, is_foreground, PID, app name, title, visibility, minimized/cloaked flags, and screen bounds. Excludes terminals, shells, and password managers.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "app", new { type = "string", description = "Optional app name or alias filter (also matches dialogs owned by that app)." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID filter (also matches dialogs owned by that PID)." } },
                            { "query", new { type = "string", description = "Optional case-insensitive substring filter matching app name or window title." } },
                            { "include_minimized", new { type = "boolean", description = "Include minimized, hidden, or cloaked windows (default true)." } },
                            { "include_dialogs", new { type = "boolean", description = "Include visible owned modal/file dialogs such as #32770 pickers (default true)." } }
                        },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_list_apps",
                    description = "List verified launchable Windows apps (built-in catalog, installed desktop programs, and registered Microsoft Store apps).",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "query", new { type = "string", description = "Optional case-insensitive substring filter on app names." } }
                        },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_inspect_window",
                    description = "Inspect a window without a screenshot. Returns its identity, bounds and visible enabled UIA controls with 0..1000 rectangles and available state. Prefer element_ref with one of the row's actions for repeated names. A new inspection replaces prior references. Password controls are excluded.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string from skydive_list_windows." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias (requires unique window match or pid)." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID when targeting by app." } },
                            { "max_controls", new { type = "integer", minimum = 1, maximum = 200, description = "Maximum interactive UIA controls to return (default 80)." } },
                            { "uia_timeout_ms", new { type = "integer", minimum = 200, maximum = 5000, description = "Hard wall-clock cap for UIA traversal in ms (default 2500)." } }
                        },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_read_text",
                    description = "Run on-device Windows OCR on one visible non-excluded window without uploading screenshots. With include_boxes=true, returns recognized lines and their normalized 0..1000 bounding boxes (items: text, x, y, left, top, right, bottom) for immediate clicking, plus QQ/WeChat group filtering and substring search.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string from skydive_list_windows." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID when targeting by app." } },
                            { "groups_only", new { type = "boolean", description = "Filter lines to likely QQ/WeChat group names only (default false)." } },
                            { "query", new { type = "string", description = "Optional substring filter applied to recognized lines." } },
                            { "include_boxes", new { type = "boolean", description = "Include normalized 0..1000 bounding boxes per matched line in 'items' (default true)." } }
                        },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_observe_window",
                    description = "Capture a visible non-excluded window or region as a PNG (up to 1440 px), with optional in-memory grid, UIA controls with actions and element_ref, and local OCR. Coordinates always refer to the full window. Check image_warning. A uniform_client can be blank. controls_only means no image.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string from skydive_list_windows." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID when targeting by app." } },
                            { "include_controls", new { type = "boolean", description = "Include UIA interactive controls alongside the screenshot (default true; set false to skip UIA)." } },
                            { "include_ocr", new { type = "boolean", description = "Include local Windows OCR lines and 0..1000 bounding boxes (default false)." } },
                            { "grid", new { type = "boolean", description = "Overlay a clean 0..1000 coordinate ruler grid onto the returned PNG in memory for first-try click precision (default false)." } },
                            { "region", new {
                                type = "object",
                                description = "Optional normalized 0..1000 crop box {left, top, right, bottom} cropped at full native resolution before scaling.",
                                properties = new Dictionary<string, object> {
                                    { "left", new { type = "integer", minimum = 0, maximum = 980 } },
                                    { "top", new { type = "integer", minimum = 0, maximum = 980 } },
                                    { "right", new { type = "integer", minimum = 20, maximum = 1000 } },
                                    { "bottom", new { type = "integer", minimum = 20, maximum = 1000 } }
                                },
                                required = new[] { "left", "top", "right", "bottom" },
                                additionalProperties = false
                            } },
                            { "uia_timeout_ms", new { type = "integer", minimum = 200, maximum = 5000, description = "Hard wall-clock cap for UIA collection in ms (default 1500)." } }
                        },
                        additionalProperties = false
                    },
                    annotations = ro
                },
                new {
                    name = "skydive_guide_overlay",
                    description = "Draw a non-destructive click-through visual guidance ring, pointer, or note over a target window. Locates targets by UIA control/automation_id, on-device ocr_text, or 0..1000 coordinates. Auto-dismisses after duration_ms.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID." } },
                            { "kind", new { type = "string", @enum = new[] { "point", "circle", "note" }, description = "Visual guide type: point, circle, or note." } },
                            { "control", new { type = "string", description = "Optional visible UIA control label to locate automatically." } },
                            { "automation_id", new { type = "string", description = "Optional exact UIA AutomationId." } },
                            { "control_type", new { type = "string", description = "Optional UIA ControlType filter (e.g. Button, Edit, ComboBox)." } },
                            { "ocr_text", new { type = "string", description = "Optional visible text to locate via on-device Windows OCR." } },
                            { "match_index", new { type = "integer", minimum = -50, maximum = 50, description = "Which OCR match to pick when ocr_text matches multiple lines (0=first, -1=last)." } },
                            { "x", new { type = "integer", minimum = 0, maximum = 1000, description = "Normalized horizontal coordinate 0..1000." } },
                            { "y", new { type = "integer", minimum = 0, maximum = 1000, description = "Normalized vertical coordinate 0..1000." } },
                            { "text", new { type = "string", description = "Short label or note text displayed next to the mark." } },
                            { "duration_ms", new { type = "integer", minimum = 500, maximum = 15000, description = "How long to keep the overlay visible in milliseconds (default 3500)." } }
                        },
                        required = new[] { "kind" },
                        additionalProperties = false
                    },
                    annotations = guideHint
                },
                new {
                    name = "skydive_act",
                    description = "Use hwnd and element_ref for one UIA action offered by the latest row. Check effect_verified for state changes. Invoke only reports dispatch. On stale_element inspect again. On outcome_unknown never replay blindly. Other actions can use a label, automation_id, ocr_text or 0..1000 x/y. Scroll up/down/left/right. Ordered batches stop on error without rollback. Use min_idle_ms and background mode when sharing the desktop. verify_after requests fresh evidence. A screenshot alone does not prove success.",
                    inputSchema = new {
                        type = "object",
                        properties = new Dictionary<string, object> {
                            { "hwnd", new { type = "string", description = "Target window handle as decimal string." } },
                            { "app", new { type = "string", description = "Alternative to hwnd: app name or alias." } },
                            { "pid", new { type = "integer", minimum = 1, description = "Optional exact process ID." } },
                            { "action", new { type = "string", @enum = new[] { "click", "doubleclick", "rightclick", "drag", "type", "key", "scroll", "wait", "wait_idle", "restore", "office_chart", "batch" }.Concat(ElementActions).ToArray(), description = "One action, or an ordered batch. For an element_ref use only an action offered by that control." } },
                            { "element_ref", new { type = "string", description = "Single-use reference from the latest controls or post_controls on this connection. Requires the same hwnd. UIA only, no foreground fallback. Expires after 60 seconds." } },
                            { "scroll_steps", new { type = "integer", minimum = 1, maximum = 12, description = "Scroll only. Small UIA increments or wheel notches. Omit for a large UIA increment or three notches." } },
                            { "control", new { type = "string", description = "Optional visible UIA control label (auto-disambiguates Edit/ComboBox for type and interactive controls for click)." } },
                            { "automation_id", new { type = "string", description = "Optional exact UIA AutomationId (e.g. '1148' in Windows file dialogs)." } },
                            { "control_type", new { type = "string", description = "Optional UIA ControlType filter (e.g. Edit, ComboBox, Button, TabItem)." } },
                            { "ocr_text", new { type = "string", description = "Optional visible text substring to locate via on-device Windows OCR (~220ms, ideal for Chrome/QQ/Electron/custom UI)." } },
                            { "match_index", new { type = "integer", minimum = -50, maximum = 50, description = "Which OCR match to target when ocr_text matches multiple spots (0=first, -1=last)." } },
                            { "x", new { type = "integer", minimum = 0, maximum = 1000, description = "Normalized horizontal coordinate 0..1000." } },
                            { "y", new { type = "integer", minimum = 0, maximum = 1000, description = "Normalized vertical coordinate 0..1000." } },
                            { "x2", new { type = "integer", minimum = 0, maximum = 1000, description = "Drag destination horizontal coordinate 0..1000." } },
                            { "y2", new { type = "integer", minimum = 0, maximum = 1000, description = "Drag destination vertical coordinate 0..1000." } },
                            { "text", new { type = "string", description = "Text for type or set_value (up to 8192 chars), allowed key name, scroll direction up/down/left/right, or chart command." } },
                            { "clear_first", new { type = "boolean", description = "For action='type': select all and clear existing field text before typing (default false)." } },
                            { "submit", new { type = "boolean", description = "For action='type': press Enter automatically after typing completes (default false)." } },
                            { "newline_mode", new { type = "string", @enum = new[] { "shift_enter", "enter", "space" }, description = "How '\\n' newlines inside 'type' text are dispatched in foreground mode (default 'shift_enter' to avoid premature form/chat submit; use 'enter' in Notepad)." } },
                            { "fast", new { type = "boolean", description = "Use snappier pointer glide (~160ms vs 360ms) while preserving visible black AI cursor and full user-input yield checks (default false)." } },
                            { "wait_ms", new { type = "integer", minimum = 100, maximum = 30000, description = "Duration in ms for action='wait' (default 500) or max wait timeout for action='wait_idle' (default 10000)." } },
                            { "min_idle_ms", new { type = "integer", minimum = 0, maximum = 60000, description = "Foreground politeness guard: require user mouse/keyboard idle >= min_idle_ms (for action='wait_idle', default 2000; for foreground actions, yields with user_active if user was active more recently)." } },
                            { "mode", new { type = "string", @enum = new[] { "background", "foreground", "auto" }, description = "Execution mode: 'background' avoids physical input. Apps may self-activate. 'foreground' uses physical input. 'auto' follows the session or server." } },
                            { "allow_foreground_fallback", new { type = "boolean", description = "When mode='background' cannot dispatch an action (e.g. drag or ctrl+/alt+/shift+ shortcut), allow falling back to foreground input (default false)." } },
                            { "verify_after", new { type = "boolean", description = "Return a fresh post-action screenshot (and optional controls/OCR/grid) directly in the response (default false)." } },
                            { "verify_controls", new { type = "boolean", description = "When verify_after=true, also collect bounded UIA controls (default true; set false for screenshot-only feedback)." } },
                            { "verify_ocr", new { type = "boolean", description = "When verify_after=true, also run on-device Windows OCR and return post_ocr_lines + post_ocr_items (default false)." } },
                            { "verify_grid", new { type = "boolean", description = "When verify_after=true, overlay a 0..1000 coordinate ruler grid onto the returned PNG in memory (default false)." } },
                            { "verify_region", new {
                                type = "object",
                                description = "Optional normalized 0..1000 crop box {left, top, right, bottom} for verify_after screenshot.",
                                properties = new Dictionary<string, object> {
                                    { "left", new { type = "integer", minimum = 0, maximum = 980 } },
                                    { "top", new { type = "integer", minimum = 0, maximum = 980 } },
                                    { "right", new { type = "integer", minimum = 20, maximum = 1000 } },
                                    { "bottom", new { type = "integer", minimum = 20, maximum = 1000 } }
                                },
                                required = new[] { "left", "top", "right", "bottom" },
                                additionalProperties = false
                            } },
                            { "uia_timeout_ms", new { type = "integer", minimum = 200, maximum = 5000, description = "UIA budget per phase in ms. Default 5000 for reference actions and 1500 otherwise. A dispatched action cannot be rolled back on timeout." } },
                            { "dry_run", new { type = "boolean", description = "Validate target, safety guards, and resolved coordinates/steps without executing OS input (default false)." } },
                            { "step", new { type = "integer", minimum = 0, maximum = 1000, description = "Optional inline step index to update the live HUD progress bar." } },
                            { "total_steps", new { type = "integer", minimum = 1, maximum = 1000, description = "Optional total step count for determinate HUD progress." } },
                            { "progress", new { type = "integer", minimum = 0, maximum = 100, description = "Optional explicit completion percentage (0..100)." } },
                            { "stage", new { type = "string", description = "Optional short live status label shown in the HUD pill for this action." } },
                            { "steps", new {
                                type = "array",
                                minItems = 1,
                                maxItems = 12,
                                description = "Required when action='batch': ordered list of 1..12 sub-steps executed sequentially on the target window with live HUD progress and immediate abort on user input or Esc×2.",
                                items = new {
                                    type = "object",
                                    properties = new Dictionary<string, object> {
                                        { "action", new { type = "string", @enum = new[] { "click", "doubleclick", "rightclick", "drag", "type", "key", "scroll", "wait", "wait_idle", "office_chart" } } },
                                        { "scroll_steps", new { type = "integer", minimum = 1, maximum = 12 } },
                                        { "control", new { type = "string" } },
                                        { "automation_id", new { type = "string" } },
                                        { "control_type", new { type = "string" } },
                                        { "ocr_text", new { type = "string" } },
                                        { "match_index", new { type = "integer", minimum = -50, maximum = 50 } },
                                        { "x", new { type = "integer", minimum = 0, maximum = 1000 } },
                                        { "y", new { type = "integer", minimum = 0, maximum = 1000 } },
                                        { "x2", new { type = "integer", minimum = 0, maximum = 1000 } },
                                        { "y2", new { type = "integer", minimum = 0, maximum = 1000 } },
                                        { "text", new { type = "string" } },
                                        { "clear_first", new { type = "boolean" } },
                                        { "submit", new { type = "boolean" } },
                                        { "newline_mode", new { type = "string", @enum = new[] { "shift_enter", "enter", "space" } } },
                                        { "wait_ms", new { type = "integer", minimum = 100, maximum = 30000 } },
                                        { "min_idle_ms", new { type = "integer", minimum = 0, maximum = 60000 } },
                                        { "stage", new { type = "string" } }
                                    },
                                    required = new[] { "action" },
                                    additionalProperties = false
                                }
                            } }
                        },
                        required = new[] { "action" },
                        additionalProperties = false
                    },
                    annotations = actHint
                }
            };
        }

        static string Str(Dictionary<string, object> args, string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            if (!(v is string)) throw new ArgumentException("Parameter '" + key + "' must be a string.");
            return (string)v;
        }

        static bool? Bool(Dictionary<string, object> args, string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            if (!(v is bool)) throw new ArgumentException("Parameter '" + key + "' must be a boolean.");
            return (bool)v;
        }

        static int? IntVal(Dictionary<string, object> args, string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            if (v is int) return (int)v;
            if (v is long) {
                long lv = (long)v;
                if (lv < Int32.MinValue || lv > Int32.MaxValue) throw new ArgumentException("Parameter '" + key + "' out of range.");
                return (int)lv;
            }
            throw new ArgumentException("Parameter '" + key + "' must be an integer.");
        }

        static double? DoubleVal(Dictionary<string, object> args, string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            if (v is double) return (double)v;
            if (v is float) return (float)v;
            if (v is decimal) return (double)(decimal)v;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            throw new ArgumentException("Parameter '" + key + "' must be a number.");
        }

        static long HwndVal(Dictionary<string, object> args)
        {
            object v;
            if (args == null || !args.TryGetValue("hwnd", out v) || v == null) return 0;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            var s = v as string;
            if (s != null) {
                s = s.Trim();
                if (s.Length == 0) return 0;
                long parsed;
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) {
                    if (Int64.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out parsed) && parsed > 0) return parsed;
                } else if (Int64.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed) && parsed > 0) {
                    return parsed;
                }
            }
            throw new ArgumentException("Parameter 'hwnd' must be a positive window handle integer or decimal string.");
        }

        static void RequireTarget(long hwnd, string app)
        {
            if (hwnd <= 0 && String.IsNullOrWhiteSpace(app))
                throw new ArgumentException("Provide either 'hwnd' or 'app' to select a window.");
        }

        static void CheckCoord(int? value, string name)
        {
            if (value.HasValue && (value.Value < 0 || value.Value > 1000))
                throw new ArgumentException("Parameter '" + name + "' must be between 0 and 1000.");
        }

        static McpRegion ParseRegion(Dictionary<string, object> args, string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            var d = v as Dictionary<string, object>;
            if (d == null) throw new ArgumentException("Parameter '" + key + "' must be an object with left, top, right, bottom.");
            int? l = IntVal(d, "left"), t = IntVal(d, "top"), r = IntVal(d, "right"), b = IntVal(d, "bottom");
            if (!l.HasValue || !t.HasValue || !r.HasValue || !b.HasValue)
                throw new ArgumentException("Parameter '" + key + "' requires integer left, top, right, and bottom (0..1000).");
            CheckCoord(l, key + ".left"); CheckCoord(t, key + ".top"); CheckCoord(r, key + ".right"); CheckCoord(b, key + ".bottom");
            if (r.Value - l.Value < 20 || b.Value - t.Value < 20)
                throw new ArgumentException("Parameter '" + key + "' width and height must be at least 20 in 0..1000 coordinates.");
            return new McpRegion { Left = l.Value, Top = t.Value, Right = r.Value, Bottom = b.Value };
        }

        static string ValidateNewlineMode(string raw)
        {
            string nl = (raw ?? "shift_enter").Trim().ToLowerInvariant();
            if (nl != "shift_enter" && nl != "enter" && nl != "space")
                throw new ArgumentException("Parameter 'newline_mode' must be 'shift_enter', 'enter', or 'space'.");
            return nl;
        }

        static int ScrollSteps(Dictionary<string, object> args, string action)
        {
            if (!args.ContainsKey("scroll_steps")) return 0;
            int n = IntVal(args, "scroll_steps") ?? 0;
            if (action != "scroll" || n < 1 || n > 12)
                throw new ArgumentException("scroll_steps requires action='scroll' and an integer from 1 to 12.");
            return n;
        }

        static McpBatchStep ParseBatchStep(Dictionary<string, object> d, int index)
        {
            if (d == null) throw new ArgumentException("Batch step #" + (index + 1) + " must be a JSON object.");
            if (d.ContainsKey("element_ref")) throw new ArgumentException("Element references require a fresh, single action.");
            string action = (Str(d, "action") ?? "").Trim().ToLowerInvariant();
            var allowed = new[] { "click", "doubleclick", "rightclick", "drag", "type", "key", "scroll", "wait", "wait_idle", "office_chart" };
            if (!allowed.Contains(action))
                throw new ArgumentException("Unsupported batch step action '" + action + "' at step #" + (index + 1) + ".");
            string control = Str(d, "control");
            string automationId = Str(d, "automation_id");
            string controlType = Str(d, "control_type");
            string ocrText = Str(d, "ocr_text");
            int matchIndex = IntVal(d, "match_index") ?? 0;
            if (matchIndex < -50 || matchIndex > 50)
                throw new ArgumentException("Parameter 'match_index' must be between -50 and 50.");
            int? x = IntVal(d, "x"), y = IntVal(d, "y"), x2 = IntVal(d, "x2"), y2 = IntVal(d, "y2");
            CheckCoord(x, "x"); CheckCoord(y, "y"); CheckCoord(x2, "x2"); CheckCoord(y2, "y2");
            string text = Str(d, "text") ?? "";
            if (action == "key") text = text.Trim().ToLowerInvariant();
            if (action == "scroll") text = text.Trim().ToLowerInvariant();
            bool clearFirst = Bool(d, "clear_first") ?? false;
            bool submit = Bool(d, "submit") ?? false;
            string nlMode = ValidateNewlineMode(Str(d, "newline_mode"));
            int waitMs = IntVal(d, "wait_ms") ?? (action == "wait_idle" ? 10000 : 500);
            if (waitMs < 100 || waitMs > 30000)
                throw new ArgumentException("Parameter 'wait_ms' must be between 100 and 30000.");
            int minIdleMs = IntVal(d, "min_idle_ms") ?? (action == "wait_idle" ? 2000 : 0);
            if (minIdleMs < 0 || minIdleMs > 60000)
                throw new ArgumentException("Parameter 'min_idle_ms' must be between 0 and 60000.");
            string stage = Str(d, "stage") ?? "";
            if (stage.Length > 80) stage = stage.Substring(0, 80);

            bool hasLocator = !String.IsNullOrWhiteSpace(control) || !String.IsNullOrWhiteSpace(automationId) ||
                !String.IsNullOrWhiteSpace(ocrText) || (x.HasValue && y.HasValue);
            if ((action == "click" || action == "doubleclick" || action == "rightclick") && !hasLocator)
                throw new ArgumentException("Batch step #" + (index + 1) + " (" + action + ") requires control, automation_id, ocr_text, or x/y.");
            if (action == "drag" && (!x.HasValue || !y.HasValue || !x2.HasValue || !y2.HasValue))
                throw new ArgumentException("Batch step #" + (index + 1) + " (drag) requires x, y, x2, and y2.");
            if (action == "type") {
                if (String.IsNullOrEmpty(text))
                    throw new ArgumentException("Batch step #" + (index + 1) + " (type) requires non-empty 'text'.");
                Commands.ValidateMcpText(text);
            }
            if (action == "key" && !Commands.Keys.ContainsKey(text))
                throw new ArgumentException("Unsupported key '" + text + "' at batch step #" + (index + 1) + ". Allowed keys: " + String.Join(", ", Commands.Keys.Keys) + ".");
            if (action == "scroll" && (!Step.ScrollDirection(text) || x.HasValue != y.HasValue))
                throw new ArgumentException("Scroll requires up, down, left or right and either both coordinates or neither.");
            if (action == "office_chart" && String.IsNullOrWhiteSpace(text))
                throw new ArgumentException("Batch step #" + (index + 1) + " (office_chart) requires a chart command in 'text'.");

            return new McpBatchStep {
                Action = action, ScrollSteps = ScrollSteps(d, action), Control = control, AutomationId = automationId, ControlType = controlType,
                OcrText = ocrText, MatchIndex = matchIndex, X = x, Y = y, X2 = x2, Y2 = y2,
                Text = text, WaitMs = waitMs, MinIdleMs = minIdleMs, ClearFirst = clearFirst,
                Submit = submit, NewlineMode = nlMode, Stage = stage
            };
        }

        static McpBatchStep[] ParseBatchSteps(Dictionary<string, object> args)
        {
            object v;
            if (args == null || !args.TryGetValue("steps", out v) || v == null)
                throw new ArgumentException("Action 'batch' requires a non-empty 'steps' array (1..12 items).");
            var arr = v as object[];
            if (arr == null) {
                var list = v as System.Collections.ArrayList;
                if (list != null) arr = list.ToArray();
            }
            if (arr == null || arr.Length < 1 || arr.Length > 12)
                throw new ArgumentException("Parameter 'steps' must contain between 1 and 12 step objects.");
            var parsed = new McpBatchStep[arr.Length];
            for (int i = 0; i < arr.Length; i++) {
                parsed[i] = ParseBatchStep(arr[i] as Dictionary<string, object>, i);
            }
            return parsed;
        }

        internal static McpToolOutput DispatchTool(IMcpBackend backend, string name, Dictionary<string, object> args)
        {
            args = args ?? new Dictionary<string, object>();
            try {
                switch (name) {
                    case "skydive_status":
                        return backend.Status();
                    case "skydive_session": {
                        string action = (Str(args, "action") ?? "").Trim().ToLowerInvariant();
                        var allowed = new[] { "start", "thinking", "progress", "status", "end", "resume" };
                        if (!allowed.Contains(action))
                            throw new ArgumentException("Parameter 'action' must be start, thinking, progress, status, end, or resume.");
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        if (action == "start") RequireTarget(hwnd, app);
                        string goal = Str(args, "goal") ?? "";
                        if (goal.Length > 120) goal = goal.Substring(0, 120);
                        string stage = Str(args, "stage") ?? "";
                        if (stage.Length > 80) stage = stage.Substring(0, 80);
                        string summary = Str(args, "summary") ?? "";
                        if (summary.Length > 120) summary = summary.Substring(0, 120);
                        int? stepVal = IntVal(args, "step");
                        if (stepVal.HasValue && (stepVal.Value < 0 || stepVal.Value > 1000))
                            throw new ArgumentException("Parameter 'step' must be between 0 and 1000.");
                        int? totalSteps = IntVal(args, "total_steps");
                        if (totalSteps.HasValue && (totalSteps.Value < 1 || totalSteps.Value > 1000))
                            throw new ArgumentException("Parameter 'total_steps' must be between 1 and 1000.");
                        int? progressVal = IntVal(args, "progress");
                        if (progressVal.HasValue && (progressVal.Value < 0 || progressVal.Value > 100))
                            throw new ArgumentException("Parameter 'progress' must be between 0 and 100.");
                        double? hudOpacity = DoubleVal(args, "hud_opacity");
                        if (hudOpacity.HasValue && (hudOpacity.Value < 0.15 || hudOpacity.Value > 1.0))
                            throw new ArgumentException("Parameter 'hud_opacity' must be between 0.15 and 1.0.");
                        double? winOpacity = DoubleVal(args, "window_opacity");
                        if (winOpacity.HasValue && (winOpacity.Value < 0.25 || winOpacity.Value > 1.0))
                            throw new ArgumentException("Parameter 'window_opacity' must be between 0.25 and 1.0.");
                        string mode = (Str(args, "mode") ?? "").Trim().ToLowerInvariant();
                        if (mode.Length > 0 && mode != "background" && mode != "foreground")
                            throw new ArgumentException("Parameter 'mode' must be 'background' or 'foreground'.");
                        string dock = (Str(args, "dock") ?? "").Trim().ToLowerInvariant();
                        if (dock.Length > 0 && !WindowDock.IsValidZone(dock))
                            throw new ArgumentException("Parameter 'dock' must be one of: " + String.Join(", ", WindowDock.ValidZones) + ".");
                        double ratio = DoubleVal(args, "ratio") ?? 0.40;
                        if (ratio < 0.25 || ratio > 0.75)
                            throw new ArgumentException("Parameter 'ratio' must be between 0.25 and 0.75.");
                        int idleMs = IntVal(args, "idle_timeout_ms") ?? 30000;
                        if (idleMs < 5000 || idleMs > 120000)
                            throw new ArgumentException("Parameter 'idle_timeout_ms' must be between 5000 and 120000.");
                        return backend.Session(new McpSessionRequest {
                            Action = action, Hwnd = hwnd, App = app, Pid = pid, Goal = goal,
                            Stage = stage, Summary = summary, Step = stepVal, TotalSteps = totalSteps, Progress = progressVal,
                            HudOpacity = hudOpacity, WindowOpacity = winOpacity,
                            Mode = mode, Dock = dock, DockRatio = ratio, IdleTimeoutMs = idleMs
                        });
                    }
                    case "skydive_dock": {
                        string action = (Str(args, "action") ?? "").Trim().ToLowerInvariant();
                        var allowed = new[] { "dock", "opacity", "restore", "restore_all", "status" };
                        if (!allowed.Contains(action))
                            throw new ArgumentException("Parameter 'action' must be dock, opacity, restore, restore_all, or status.");
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        double? winOpacity = DoubleVal(args, "window_opacity");
                        if (winOpacity.HasValue && (winOpacity.Value < 0.25 || winOpacity.Value > 1.0))
                            throw new ArgumentException("Parameter 'window_opacity' must be between 0.25 and 1.0.");
                        double? hudOpacity = DoubleVal(args, "hud_opacity");
                        if (hudOpacity.HasValue && (hudOpacity.Value < 0.15 || hudOpacity.Value > 1.0))
                            throw new ArgumentException("Parameter 'hud_opacity' must be between 0.15 and 1.0.");
                        if (action == "dock" || action == "restore" || (action == "opacity" && winOpacity.HasValue)) RequireTarget(hwnd, app);
                        if (action == "opacity" && !winOpacity.HasValue && !hudOpacity.HasValue)
                            throw new ArgumentException("Action 'opacity' requires 'window_opacity' and/or 'hud_opacity'.");
                        string zone = (Str(args, "zone") ?? "right").Trim().ToLowerInvariant();
                        if (action == "dock" && !WindowDock.IsValidZone(zone))
                            throw new ArgumentException("Parameter 'zone' must be one of: " + String.Join(", ", WindowDock.ValidZones) + ".");
                        double ratio = DoubleVal(args, "ratio") ?? 0.40;
                        if (ratio < 0.25 || ratio > 0.75)
                            throw new ArgumentException("Parameter 'ratio' must be between 0.25 and 0.75.");
                        return backend.DockWindow(new McpDockRequest {
                            Action = action, Hwnd = hwnd, App = app, Pid = pid, Zone = zone, Ratio = ratio,
                            WindowOpacity = winOpacity, HudOpacity = hudOpacity
                        });
                    }
                    case "skydive_launch_app": {
                        string app = (Str(args, "app") ?? "").Trim();
                        if (String.IsNullOrWhiteSpace(app))
                            throw new ArgumentException("Parameter 'app' is required.");
                        bool reuse = Bool(args, "reuse_existing") ?? true;
                        string dock = (Str(args, "dock") ?? "").Trim().ToLowerInvariant();
                        if (dock.Length > 0 && !WindowDock.IsValidZone(dock))
                            throw new ArgumentException("Parameter 'dock' must be one of: " + String.Join(", ", WindowDock.ValidZones) + ".");
                        double ratio = DoubleVal(args, "ratio") ?? 0.40;
                        if (ratio < 0.25 || ratio > 0.75)
                            throw new ArgumentException("Parameter 'ratio' must be between 0.25 and 0.75.");
                        bool bg = Bool(args, "background") ?? false;
                        double? winOpacity = DoubleVal(args, "window_opacity");
                        if (winOpacity.HasValue && (winOpacity.Value < 0.25 || winOpacity.Value > 1.0))
                            throw new ArgumentException("Parameter 'window_opacity' must be between 0.25 and 1.0.");
                        int waitMs = IntVal(args, "wait_ms") ?? 5000;
                        if (waitMs < 500 || waitMs > 15000)
                            throw new ArgumentException("Parameter 'wait_ms' must be between 500 and 15000.");
                        bool dryRun = Bool(args, "dry_run") ?? false;
                        return backend.LaunchApp(new McpLaunchRequest {
                            App = app, ReuseExisting = reuse, Dock = dock, DockRatio = ratio,
                            Background = bg, WindowOpacity = winOpacity, WaitMs = waitMs, DryRun = dryRun
                        });
                    }
                    case "skydive_preflight_chat": {
                        string app = (Str(args, "app") ?? "").Trim().ToLowerInvariant();
                        if (app != "qq" && app != "wechat")
                            throw new ArgumentException("Parameter 'app' must be 'qq' or 'wechat'.");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        return backend.PreflightChat(app, pid);
                    }
                    case "skydive_list_windows": {
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        string query = Str(args, "query");
                        bool incMin = Bool(args, "include_minimized") ?? true;
                        bool incDialogs = Bool(args, "include_dialogs") ?? true;
                        return backend.ListWindows(app, pid, query, incMin, incDialogs);
                    }
                    case "skydive_list_apps": {
                        string query = Str(args, "query");
                        return backend.ListApps(query);
                    }
                    case "skydive_inspect_window": {
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        RequireTarget(hwnd, app);
                        int max = IntVal(args, "max_controls") ?? 80;
                        if (max < 1 || max > 200) throw new ArgumentException("Parameter 'max_controls' must be between 1 and 200.");
                        int uiaTimeout = IntVal(args, "uia_timeout_ms") ?? 2500;
                        if (uiaTimeout < 200 || uiaTimeout > 5000) throw new ArgumentException("Parameter 'uia_timeout_ms' must be between 200 and 5000.");
                        return backend.InspectWindow(hwnd, app, pid, max, uiaTimeout);
                    }
                    case "skydive_read_text": {
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        RequireTarget(hwnd, app);
                        bool groups = Bool(args, "groups_only") ?? false;
                        string query = Str(args, "query");
                        bool includeBoxes = Bool(args, "include_boxes") ?? true;
                        return backend.ReadText(hwnd, app, pid, groups, query, includeBoxes);
                    }
                    case "skydive_observe_window": {
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        RequireTarget(hwnd, app);
                        bool incControls = Bool(args, "include_controls") ?? true;
                        bool incOcr = Bool(args, "include_ocr") ?? false;
                        bool grid = Bool(args, "grid") ?? false;
                        var region = ParseRegion(args, "region");
                        int uiaTimeout = IntVal(args, "uia_timeout_ms") ?? 1500;
                        if (uiaTimeout < 200 || uiaTimeout > 5000) throw new ArgumentException("Parameter 'uia_timeout_ms' must be between 200 and 5000.");
                        return backend.ObserveWindow(hwnd, app, pid, incControls, incOcr, grid, region, uiaTimeout);
                    }
                    case "skydive_guide_overlay": {
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        RequireTarget(hwnd, app);
                        string kind = (Str(args, "kind") ?? "").Trim().ToLowerInvariant();
                        if (kind != "point" && kind != "circle" && kind != "note")
                            throw new ArgumentException("Parameter 'kind' must be point, circle, or note.");
                        string control = Str(args, "control");
                        string automationId = Str(args, "automation_id");
                        string controlType = Str(args, "control_type");
                        string ocrText = Str(args, "ocr_text");
                        int matchIndex = IntVal(args, "match_index") ?? 0;
                        if (matchIndex < -50 || matchIndex > 50) throw new ArgumentException("Parameter 'match_index' must be between -50 and 50.");
                        int? x = IntVal(args, "x");
                        int? y = IntVal(args, "y");
                        CheckCoord(x, "x");
                        CheckCoord(y, "y");
                        bool hasGuideLoc = !String.IsNullOrWhiteSpace(control) || !String.IsNullOrWhiteSpace(automationId) ||
                            !String.IsNullOrWhiteSpace(ocrText) || (x.HasValue && y.HasValue);
                        if (kind != "note" && !hasGuideLoc)
                            throw new ArgumentException("Provide control, automation_id, ocr_text, or both x and y for point/circle.");
                        string text = Str(args, "text") ?? "";
                        if (kind == "note" && String.IsNullOrWhiteSpace(text))
                            throw new ArgumentException("Parameter 'text' is required for note overlays.");
                        int dur = IntVal(args, "duration_ms") ?? 3500;
                        if (dur < 500 || dur > 15000) throw new ArgumentException("Parameter 'duration_ms' must be between 500 and 15000.");
                        return backend.GuideOverlay(new McpGuideRequest {
                            Hwnd = hwnd, App = app, Pid = pid, Kind = kind, Control = control,
                            AutomationId = automationId, ControlType = controlType,
                            OcrText = ocrText, MatchIndex = matchIndex,
                            X = x, Y = y, Text = text, DurationMs = dur
                        });
                    }
                    case "skydive_act": {
                        long hwnd = HwndVal(args);
                        string app = Str(args, "app");
                        int pid = IntVal(args, "pid") ?? 0;
                        if (pid < 0) throw new ArgumentException("Parameter 'pid' must be positive.");
                        string action = (Str(args, "action") ?? "").Trim().ToLowerInvariant();
                        var allowed = new[] { "click", "doubleclick", "rightclick", "drag", "type", "key", "scroll", "wait", "wait_idle", "restore", "office_chart", "batch" };
                        bool elementAction = ElementActions.Contains(action);
                        if (!allowed.Contains(action) && !elementAction)
                            throw new ArgumentException("Unsupported action '" + action + "'.");
                        if (action != "wait_idle") RequireTarget(hwnd, app);
                        string control = Str(args, "control");
                        string automationId = Str(args, "automation_id");
                        string controlType = Str(args, "control_type");
                        string ocrText = Str(args, "ocr_text");
                        int matchIndex = IntVal(args, "match_index") ?? 0;
                        if (matchIndex < -50 || matchIndex > 50) throw new ArgumentException("Parameter 'match_index' must be between -50 and 50.");
                        int? x = IntVal(args, "x");
                        int? y = IntVal(args, "y");
                        int? x2 = IntVal(args, "x2");
                        int? y2 = IntVal(args, "y2");
                        CheckCoord(x, "x");
                        CheckCoord(y, "y");
                        CheckCoord(x2, "x2");
                        CheckCoord(y2, "y2");
                        string text = Str(args, "text") ?? "";
                        if (action == "key" || action == "scroll") text = text.Trim().ToLowerInvariant();
                        bool clearFirst = Bool(args, "clear_first") ?? false;
                        bool submit = Bool(args, "submit") ?? false;
                        string nlMode = ValidateNewlineMode(Str(args, "newline_mode"));
                        bool fast = Bool(args, "fast") ?? false;
                        int waitMs = IntVal(args, "wait_ms") ?? (action == "wait_idle" ? 10000 : 500);
                        if (waitMs < 100 || waitMs > 30000)
                            throw new ArgumentException("Parameter 'wait_ms' must be between 100 and 30000.");
                        int minIdleMs = IntVal(args, "min_idle_ms") ?? (action == "wait_idle" ? 2000 : 0);
                        if (minIdleMs < 0 || minIdleMs > 60000)
                            throw new ArgumentException("Parameter 'min_idle_ms' must be between 0 and 60000.");
                        string mode = (Str(args, "mode") ?? "").Trim().ToLowerInvariant();
                        if (mode.Length > 0 && mode != "background" && mode != "foreground" && mode != "auto")
                            throw new ArgumentException("Parameter 'mode' must be 'background', 'foreground', or 'auto'.");
                        bool allowFgFallback = Bool(args, "allow_foreground_fallback") ?? false;
                        bool verifyAfter = Bool(args, "verify_after") ?? false;
                        bool verifyControls = Bool(args, "verify_controls") ?? true;
                        bool verifyOcr = Bool(args, "verify_ocr") ?? false;
                        bool verifyGrid = Bool(args, "verify_grid") ?? false;
                        var verifyRegion = ParseRegion(args, "verify_region");
                        int uiaTimeout = IntVal(args, "uia_timeout_ms") ?? (elementAction ? 5000 : 1500);
                        if (uiaTimeout < 200 || uiaTimeout > 5000)
                            throw new ArgumentException("Parameter 'uia_timeout_ms' must be between 200 and 5000.");
                        bool dryRun = Bool(args, "dry_run") ?? false;
                        int? stepVal = IntVal(args, "step");
                        if (stepVal.HasValue && (stepVal.Value < 0 || stepVal.Value > 1000))
                            throw new ArgumentException("Parameter 'step' must be between 0 and 1000.");
                        int? totalSteps = IntVal(args, "total_steps");
                        if (totalSteps.HasValue && (totalSteps.Value < 1 || totalSteps.Value > 1000))
                            throw new ArgumentException("Parameter 'total_steps' must be between 1 and 1000.");
                        int? progressVal = IntVal(args, "progress");
                        if (progressVal.HasValue && (progressVal.Value < 0 || progressVal.Value > 100))
                            throw new ArgumentException("Parameter 'progress' must be between 0 and 100.");
                        string stage = Str(args, "stage") ?? "";
                        if (stage.Length > 80) stage = stage.Substring(0, 80);

                        McpBatchStep[] batchSteps = null;
                        string elementRef = Str(args, "element_ref");
                        if (elementAction) {
                            Guid parsed;
                            if (hwnd <= 0 || String.IsNullOrEmpty(elementRef) || !Guid.TryParseExact(elementRef, "N", out parsed))
                                throw new ArgumentException("Pass hwnd and element_ref from the latest UIA observation.");
                            if (new[] { "app", "control", "automation_id", "control_type", "ocr_text", "match_index", "x", "y", "x2", "y2",
                                        "steps", "submit", "clear_first", "newline_mode" }.Any(args.ContainsKey) || mode == "foreground" || allowFgFallback)
                                throw new ArgumentException("Element actions use only hwnd, optional pid and element_ref. No other locator, typing options, batch or foreground fallback.");
                            mode = "background";
                            if (action == "set_value") Commands.ValidateMcpText(text);
                            else if (args.ContainsKey("text")) throw new ArgumentException("Only set_value accepts text with element_ref.");
                        } else if (args.ContainsKey("element_ref"))
                            throw new ArgumentException("Choose an action advertised by the referenced control.");
                        if (action == "batch") {
                            batchSteps = ParseBatchSteps(args);
                        } else {
                            bool hasActLoc = !String.IsNullOrWhiteSpace(control) || !String.IsNullOrWhiteSpace(automationId) ||
                                !String.IsNullOrWhiteSpace(ocrText) || (x.HasValue && y.HasValue);
                            if ((action == "click" || action == "doubleclick" || action == "rightclick") && !hasActLoc)
                                throw new ArgumentException("Provide control, automation_id, ocr_text, or both x and y for " + action + ".");
                            if (action == "drag" && (!x.HasValue || !y.HasValue || !x2.HasValue || !y2.HasValue))
                                throw new ArgumentException("Drag requires x, y, x2, and y2 coordinates (0..1000).");
                            if (action == "type") {
                                if (String.IsNullOrEmpty(text))
                                    throw new ArgumentException("Action 'type' requires non-empty 'text'.");
                                Commands.ValidateMcpText(text);
                            }
                            if (action == "key" && !Commands.Keys.ContainsKey(text))
                                throw new ArgumentException("Unsupported key. Allowed keys: " + String.Join(", ", Commands.Keys.Keys) + ".");
                            if (action == "scroll" && (!Step.ScrollDirection(text) || x.HasValue != y.HasValue))
                                throw new ArgumentException("Scroll requires up, down, left or right and either both coordinates or neither.");
                            if (action == "office_chart" && String.IsNullOrWhiteSpace(text))
                                throw new ArgumentException("Action 'office_chart' requires a chart command in 'text'.");
                        }

                        return backend.Act(new McpActRequest {
                            ElementRef = elementRef, ScrollSteps = ScrollSteps(args, action),
                            Hwnd = hwnd, App = app, Pid = pid, Action = action, Control = control,
                            AutomationId = automationId, ControlType = controlType,
                            OcrText = ocrText, MatchIndex = matchIndex,
                            X = x, Y = y, X2 = x2, Y2 = y2, Text = text, WaitMs = waitMs, MinIdleMs = minIdleMs,
                            ClearFirst = clearFirst, Submit = submit, NewlineMode = nlMode, Fast = fast,
                            Mode = mode, AllowForegroundFallback = allowFgFallback,
                            VerifyAfter = verifyAfter, VerifyControls = verifyControls, VerifyOcr = verifyOcr,
                            VerifyGrid = verifyGrid, VerifyRegion = verifyRegion, UiaTimeoutMs = uiaTimeout,
                            DryRun = dryRun, Step = stepVal, TotalSteps = totalSteps, Progress = progressVal,
                            Stage = stage, Steps = batchSteps
                        });
                    }
                    default:
                        return new McpToolOutput {
                            IsError = true,
                            Data = new { status = "unknown_tool", error = "Unknown tool: " + name }
                        };
                }
            } catch (Exception ex) {
                return new McpToolOutput {
                    IsError = true,
                    Data = new { status = "error", error = ex.GetBaseException().Message }
                };
            }
        }

        internal static string HandleJsonRpc(IMcpBackend backend, string rawMessage)
        {
            var j = Json();
            object id = null;
            bool hasId = false;
            try {
                var msg = j.DeserializeObject(rawMessage) as Dictionary<string, object>;
                if (msg == null) return ErrorJson(j, null, -32600, "Invalid Request: expected JSON object.");
                hasId = msg.TryGetValue("id", out id);
                object methodObj;
                if (!msg.TryGetValue("method", out methodObj) || !(methodObj is string)) {
                    if (!hasId) return null;
                    return ErrorJson(j, id, -32600, "Invalid Request: missing method.");
                }
                string method = (string)methodObj;
                object paramsObj;
                Dictionary<string, object> p = null;
                if (msg.TryGetValue("params", out paramsObj) && paramsObj != null) {
                    p = paramsObj as Dictionary<string, object>;
                    if (p == null) {
                        if (!hasId) return null;
                        return ErrorJson(j, id, -32602, "Invalid params: expected JSON object.");
                    }
                }

                if (method == "notifications/initialized" || method == "notifications/cancelled")
                    return null;

                if (!hasId && method.StartsWith("notifications/", StringComparison.Ordinal))
                    return null;

                if (method == "initialize") {
                    string requested = p != null && p.ContainsKey("protocolVersion") ? p["protocolVersion"] as string : null;
                    string negotiated = (requested != null && SupportedProtocols.Contains(requested)) ? requested : "2025-03-26";
                    return ResultJson(j, id, new {
                        protocolVersion = negotiated,
                        capabilities = new {
                            tools = new { listChanged = false }
                        },
                        serverInfo = new { name = ServerName, version = ServerVersion },
                        instructions = "OpenSkydive for Windows MCP v" + ServerVersion + ". Check skydive_status and respect user activity. Choose the correct window or owned dialog with skydive_list_windows. Prefer skydive_inspect_window, then skydive_act with hwnd, element_ref and one action from that row. Use the latest controls or post_controls only. Verify an invoke via the resulting UI. On outcome_unknown do not repeat the action. Check image_warning before using coordinates. Use skydive_read_text with include_boxes or skydive_observe_window with grid and region for visual targets. Keep input in background unless foreground is authorized. Use min_idle_ms or wait_idle. Batch only independent, known steps. End sessions with skydive_session(action='end')."
                    });
                }
                if (method == "ping") {
                    return ResultJson(j, id, new Dictionary<string, object>());
                }
                if (method == "tools/list") {
                    return ResultJson(j, id, new { tools = ToolDefinitions() });
                }
                if (method == "resources/list") {
                    return ResultJson(j, id, new { resources = new object[0] });
                }
                if (method == "prompts/list") {
                    return ResultJson(j, id, new { prompts = new object[0] });
                }
                if (method == "tools/call") {
                    if (p == null || !p.ContainsKey("name") || !(p["name"] is string))
                        return ErrorJson(j, id, -32602, "Invalid params: tools/call requires string 'name'.");
                    string toolName = (string)p["name"];
                    Dictionary<string, object> toolArgs = null;
                    object argsObj;
                    if (p.TryGetValue("arguments", out argsObj) && argsObj != null) {
                        toolArgs = argsObj as Dictionary<string, object>;
                        if (toolArgs == null)
                            return ErrorJson(j, id, -32602, "Invalid params: 'arguments' must be an object.");
                    }
                    var output = DispatchTool(backend, toolName, toolArgs);
                    var content = new List<object>();
                    if (output.Image != null && output.Image.Png != null && output.Image.Png.Length > 0) {
                        content.Add(new {
                            type = "image",
                            data = Convert.ToBase64String(output.Image.Png),
                            mimeType = String.IsNullOrEmpty(output.Image.MimeType) ? "image/png" : output.Image.MimeType
                        });
                    }
                    string textPayload = output.Data != null ? j.Serialize(output.Data) : "{}";
                    content.Add(new { type = "text", text = textPayload });
                    return ResultJson(j, id, new {
                        content = content.ToArray(),
                        isError = output.IsError
                    });
                }
                if (!hasId) return null;
                return ErrorJson(j, id, -32601, "Method not found: " + method);
            } catch (ArgumentException) {
                return ErrorJson(j, hasId ? id : null, -32700, "Parse error: malformed JSON.");
            } catch (InvalidOperationException) {
                return ErrorJson(j, hasId ? id : null, -32700, "Parse error: invalid JSON payload.");
            } catch (Exception ex) {
                return ErrorJson(j, hasId ? id : null, -32603, "Internal error: " + ex.GetBaseException().Message);
            }
        }

        static string ResultJson(JavaScriptSerializer j, object id, object result)
        {
            return j.Serialize(new { jsonrpc = "2.0", id = id, result = result });
        }

        static string ErrorJson(JavaScriptSerializer j, object id, int code, string message)
        {
            return j.Serialize(new { jsonrpc = "2.0", id = id, error = new { code = code, message = message } });
        }

        static string ReadAsciiLine(Stream stream)
        {
            var buf = new List<byte>();
            while (true) {
                int b = stream.ReadByte();
                if (b < 0) return buf.Count == 0 ? null : Encoding.UTF8.GetString(buf.ToArray());
                if (b == '\n') {
                    if (buf.Count > 0 && buf[buf.Count - 1] == '\r') buf.RemoveAt(buf.Count - 1);
                    return Encoding.UTF8.GetString(buf.ToArray());
                }
                buf.Add((byte)b);
                if (buf.Count > 16 * 1024 * 1024) throw new InvalidDataException("Message line exceeds 16 MiB limit.");
            }
        }

        internal static string ReadFrame(Stream input, out bool contentLengthFramed)
        {
            contentLengthFramed = false;
            while (true) {
                string line = ReadAsciiLine(input);
                if (line == null) return null;
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;

                if (trimmed.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) {
                    contentLengthFramed = true;
                    int length;
                    if (!Int32.TryParse(trimmed.Substring(15).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out length) ||
                        length < 0 || length > 16 * 1024 * 1024)
                        throw new InvalidDataException("Invalid Content-Length header.");
                    while (true) {
                        string header = ReadAsciiLine(input);
                        if (header == null || header.Length == 0) break;
                    }
                    var payload = new byte[length];
                    int offset = 0;
                    while (offset < length) {
                        int n = input.Read(payload, offset, length - offset);
                        if (n <= 0) return null;
                        offset += n;
                    }
                    return Encoding.UTF8.GetString(payload);
                }
                return trimmed;
            }
        }

        internal static void WriteFrame(Stream output, string json, bool contentLengthFramed)
        {
            byte[] payload = Encoding.UTF8.GetBytes(json);
            if (contentLengthFramed) {
                byte[] header = Encoding.ASCII.GetBytes("Content-Length: " + payload.Length.ToString(CultureInfo.InvariantCulture) + "\r\n\r\n");
                output.Write(header, 0, header.Length);
                output.Write(payload, 0, payload.Length);
            } else {
                output.Write(payload, 0, payload.Length);
                output.WriteByte((byte)'\n');
            }
            output.Flush();
        }

        internal static void ServeLoop(IMcpBackend backend, Stream input, Stream output)
        {
            while (true) {
                bool framed;
                string msg;
                try {
                    msg = ReadFrame(input, out framed);
                } catch (Exception ex) {
                    WriteFrame(output, ErrorJson(Json(), null, -32700, ex.Message), false);
                    continue;
                }
                if (msg == null) break;
                string reply = HandleJsonRpc(backend, msg);
                if (reply != null) WriteFrame(output, reply, framed);
            }
        }
    }
}
