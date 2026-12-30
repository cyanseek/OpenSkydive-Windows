using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace DeskPilot
{
    internal sealed partial class WindowsMcpBackend
    {
        // Keep exactly one observation on this stdio connection. References
        // are opaque capabilities for a UIA pattern, never saved coordinates.
        volatile Observation lastObservation;
        Task elementWork;

        sealed class Observation
        {
            internal readonly WindowIdentity Window;
            internal readonly Native.Box Box;
            internal readonly ObservedControl[] Rows;
            readonly Stopwatch age = Stopwatch.StartNew();

            internal Observation(WindowIdentity window, Native.Box box, ObservedControl[] rows)
            {
                Window = window; Box = box; Rows = rows;
            }

            internal bool Current()
            {
                Native.Box now;
                return age.Elapsed.TotalSeconds < McpProtocol.ReferenceLifetimeSeconds &&
                    !WindowIdentity.Excluded(Window.App) && Window.Same(true) && Window.Usable &&
                    Native.GetWindowRect(Window.Handle, out now) && now.Equals(Box);
            }
        }

        sealed class ObservedControl
        {
            internal readonly string Ref;
            internal readonly string Name;
            internal readonly string[] Actions;
            internal readonly System.Windows.Rect Rect;
            readonly AutomationElement element;
            readonly ControlType type;
            readonly string automationId;
            readonly int[] runtimeId;
            readonly bool? focused, selected;
            readonly string toggle, expansion;

            internal ObservedControl(AutomationElement el, ControlType ct, string name, string aid, System.Windows.Rect rect)
            {
                element = el; type = ct; Name = name; automationId = aid; Rect = rect;
                Actions = new string[0];
                try {
                    focused = el.Current.HasKeyboardFocus;
                    if (ct == ControlType.Text || ct == ControlType.ToolBar || ct == ControlType.Slider) return;
                    var actions = new List<string>();
                    object pattern;
                    if (ct == ControlType.Edit) {
                        if (el.TryGetCurrentPattern(ValuePattern.Pattern, out pattern) && !((ValuePattern)pattern).Current.IsReadOnly)
                            actions.Add("set_value");
                    } else {
                        if (el.TryGetCurrentPattern(TogglePattern.Pattern, out pattern)) {
                            toggle = ((TogglePattern)pattern).Current.ToggleState.ToString().ToLowerInvariant();
                            if (toggle != "indeterminate") actions.AddRange(new[] { "check", "uncheck" });
                        }
                        if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) {
                            selected = ((SelectionItemPattern)pattern).Current.IsSelected;
                            actions.Add("select");
                        }
                        if (el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pattern)) {
                            var state = ((ExpandCollapsePattern)pattern).Current.ExpandCollapseState;
                            expansion = state.ToString().ToLowerInvariant();
                            if (state == ExpandCollapseState.Expanded || state == ExpandCollapseState.Collapsed)
                                actions.AddRange(new[] { "expand", "collapse" });
                        }
                        if (el.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) actions.Add("invoke");
                    }
                    if (actions.Count == 0) return;
                    runtimeId = el.GetRuntimeId();
                    if (runtimeId == null || runtimeId.Length == 0) return;
                    Actions = actions.ToArray();
                    Ref = Guid.NewGuid().ToString("N");
                } catch (Exception) { } // A partially accessible row is still useful for inspection.
            }

            static int Clamp(int n) { return Math.Max(0, Math.Min(1000, n)); }

            internal object Describe(Native.Box box)
            {
                return new {
                    name = Name.Length > 140 ? Name.Substring(0, 140) : Name,
                    control_type = type.ProgrammaticName.Replace("ControlType.", ""),
                    automation_id = automationId, element_ref = Ref, actions = Actions,
                    focused, selected, toggle_state = toggle, expand_state = expansion,
                    x = Clamp(box.RelX(Rect.X + Rect.Width / 2)), y = Clamp(box.RelY(Rect.Y + Rect.Height / 2)),
                    left = Clamp(box.RelX(Rect.Left)), top = Clamp(box.RelY(Rect.Top)),
                    right = Clamp(box.RelX(Rect.Right)), bottom = Clamp(box.RelY(Rect.Bottom))
                };
            }

            // UIA runtime IDs can be reused. Require the original element, window,
            // geometry, metadata and a non-password ancestry all the way to this root.
            internal bool Current(Observation snapshot, bool allowReflow = false)
            {
                if (!snapshot.Current() || !runtimeId.SequenceEqual(element.GetRuntimeId())) return false;
                var root = AutomationElement.FromHandle(snapshot.Window.Handle);
                var parent = element;
                for (int depth = 0; depth < 64 && parent != null; depth++) {
                    var c = parent.Current;
                    if (c.IsPassword || BackgroundInput.IsPasswordHwnd(new IntPtr(c.NativeWindowHandle))) return false;
                    if (Automation.Compare(parent, root)) {
                        var cur = element.Current;
                        return !cur.IsOffscreen && cur.IsEnabled && cur.ControlType == type &&
                            (allowReflow || cur.BoundingRectangle == Rect) && (cur.Name ?? "").Trim() == Name &&
                            (cur.AutomationId ?? "") == automationId && snapshot.Current();
                    }
                    parent = TreeWalker.RawViewWalker.GetParent(parent);
                }
                return false;
            }

            internal Action Prepare(string action, string text, out Func<bool> satisfied)
            {
                satisfied = null;
                switch (action) {
                    case "invoke":
                        return ((InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern)).Invoke;
                    case "set_value":
                        var value = (ValuePattern)element.GetCurrentPattern(ValuePattern.Pattern);
                        if (value.Current.IsReadOnly) return null;
                        string desired = text.Replace("\r\n", "\n").Replace('\r', '\n');
                        // Compare locally. Never return field contents or treat SetValue as a submit.
                        satisfied = () => value.Current.Value.Replace("\r\n", "\n").Replace('\r', '\n') == desired;
                        return () => value.SetValue(desired.Replace("\n", Environment.NewLine));
                    case "check": case "uncheck":
                        var check = (TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern);
                        if (check.Current.ToggleState == ToggleState.Indeterminate) return null;
                        satisfied = () => check.Current.ToggleState == (action == "check" ? ToggleState.On : ToggleState.Off);
                        return check.Toggle;
                    case "select":
                        var item = (SelectionItemPattern)element.GetCurrentPattern(SelectionItemPattern.Pattern);
                        satisfied = () => item.Current.IsSelected;
                        return item.Select;
                    case "expand": case "collapse":
                        var group = (ExpandCollapsePattern)element.GetCurrentPattern(ExpandCollapsePattern.Pattern);
                        if (group.Current.ExpandCollapseState == ExpandCollapseState.LeafNode) return null;
                        satisfied = () => group.Current.ExpandCollapseState ==
                            (action == "expand" ? ExpandCollapseState.Expanded : ExpandCollapseState.Collapsed);
                        if (action == "expand") return group.Expand;
                        return group.Collapse;
                    default: return null;
                }
            }
        }

        static McpToolOutput ElementError(string status, string message)
        {
            return new McpToolOutput {
                IsError = true, Data = new { status, error = message, effect_verified = false,
                    next = "Inspect the window again. Do not replay an input whose outcome is unknown." }
            };
        }

        McpToolOutput ActOnElement(McpActRequest req, Observation snapshot)
        {
            const string stale = "The reference expired or the window or control changed. No input sent.";
            var row = snapshot == null ? null : snapshot.Rows.FirstOrDefault(r => r.Ref == req.ElementRef);
            if (row == null || snapshot.Window.Handle.ToInt64() != req.Hwnd ||
                (req.Pid > 0 && snapshot.Window.Pid != req.Pid) || !snapshot.Current())
                return ElementError("stale_element", stale);
            if (!row.Actions.Contains(req.Action))
                return ElementError("unsupported_pattern", "This control did not offer the requested action.");

            var w = snapshot.Window;
            var box = snapshot.Box;
            int x = box.RelX(row.Rect.X + row.Rect.Width / 2), y = box.RelY(row.Rect.Y + row.Rect.Height / 2);
            string label = McpActionLabel(req.Action);
            if (!req.DryRun && (Native.Held || Native.IdleMs < (uint)req.MinIdleMs))
                return ElementError("user_active", "Waiting for user input to stop. No input sent.");
            if (!req.DryRun && approvalMode != "auto") {
                string preview = req.Action == "set_value" ? "\n" + (req.Text.Length > 120 ? req.Text.Substring(0,120) + "…" : req.Text) : "";
                string detail = w.App + " · " + w.Title + "\n" + label + " · " + row.Name + " (" + x + ", " + y + ")" + preview;
                if (!OnUi(() => PromptApprovalOnUi(w.App, label, detail, box, new Step("click") { x=x, y=y })))
                    return new McpToolOutput { Data = new { status = "declined", action = req.Action } };
            }
            if (IsStoppedByUser()) return StoppedByUserOutput();

            // A timeout during lookup must not leave a delayed click behind.
            // 0 = preparing, 1 = dispatch claimed, 2 = cancelled before dispatch.
            int phase = 0;
            uint input = Native.Last;
            IntPtr foreground = Native.GetForegroundWindow();
            string result;
            using (var cts = new CancellationTokenSource()) {
                var token = cts.Token;
                lock (sessionLock) { activeOpCts = cts; }
                SetEscMonitor(true);
                try {
                    if (!req.DryRun) {
                        TouchSession(w.Handle, box, w.App);
                        hud.Show(box, AgentHudMode.Background, w.App, label, 0, false, BuildSessionProgress(label));
                    }
                    var timer = Stopwatch.StartNew();
                    var task = Task.Run(() => {
                        try {
                            if (!row.Current(snapshot)) return "stale_element";
                            Func<bool> satisfied;
                            var send = row.Prepare(req.Action, req.Text, out satisfied);
                            if (send == null) return "unsupported_pattern";
                            if (req.DryRun) return "dry_run";
                            if (!row.Current(snapshot)) return "stale_element";
                            if (satisfied != null && satisfied()) return "already_satisfied";
                            if (Native.Last != input || Native.Held) return "user_active";
                            if (!snapshot.Current()) return "stale_element";
                            if (token.IsCancellationRequested || timer.ElapsedMilliseconds >= req.UiaTimeoutMs ||
                                Interlocked.CompareExchange(ref phase, 1, 0) != 0) return "uia_timeout";
                            send();
                            if (satisfied == null) return "dispatched";
                            for (int i = 0; i < 6 && !token.IsCancellationRequested; i++) {
                                if (!row.Current(snapshot, true)) break;
                                if (satisfied()) return "confirmed";
                                Thread.Sleep(40);
                            }
                            return "outcome_unknown";
                        } catch (Exception) {
                            return Volatile.Read(ref phase) == 1 ? "outcome_unknown" : "stale_element";
                        }
                    });
                    elementWork = task;
                    if (Task.WhenAny(task, Task.Delay(req.UiaTimeoutMs, token)).GetAwaiter().GetResult() == task)
                        result = task.GetAwaiter().GetResult();
                    else {
                        result = Interlocked.CompareExchange(ref phase, 2, 0) == 0 ? "uia_timeout" : "outcome_unknown";
                        cts.Cancel();
                    }
                } finally {
                    lock (sessionLock) { if (activeOpCts == cts) activeOpCts = null; }
                    SetEscMonitor(false);
                    if (!req.DryRun && !IsStoppedByUser()) {
                        if (IsSessionActive()) ScheduleThinkingReturn(box, w.App, 450);
                        else hud.Hide();
                    }
                }
            }
            if (IsStoppedByUser()) return StoppedByUserOutput();
            if (result == "dry_run")
                return new McpToolOutput { Data = new { status = result, action = req.Action, mode = "background", x, y,
                    approval_required = approvalMode != "auto" } };
            if (result == "stale_element") return ElementError(result, stale);
            if (result == "uia_timeout") return ElementError(result, "UIA lookup timed out. No input sent.");
            if (result == "user_active") return ElementError(result, "User input changed. No input sent.");
            if (result == "unsupported_pattern") return ElementError(result, "The control no longer supports this action.");
            if (result == "outcome_unknown") return ElementError(result, "Dispatch may have taken effect. No automatic retry.");
            bool changed = result != "already_satisfied";
            var focus = BackgroundInput.GuardBackgroundFocus(foreground, w.Handle, input, new BackgroundResult { Handled = changed });
            if (changed) UpdateSessionProgress(req.Step, req.TotalSteps, req.Progress, label, true);
            return BuildActOutput(w, req.Action, x, y, req, CancellationToken.None, "background",
                changed ? "uia_" + req.Action : "none", focus.AppSelfActivated && !focus.FocusRestored, false,
                effect: result, status: changed ? "executed" : "no_change");
        }
    }
}
