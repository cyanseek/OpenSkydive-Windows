using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

namespace DeskPilot
{
    internal sealed class BackgroundResult
    {
        internal bool Handled;
        internal string Dispatch;
        internal string Error;
        internal System.Drawing.Point TargetPoint;
        internal bool AppSelfActivated;
        internal bool FocusRestored;
    }

    /// Zero-mouse, zero-focus-steal background automation engine.
    /// Never calls SetCursorPos, SendInput, or SetForegroundWindow.
    /// Prefers Windows UI Automation semantic patterns (Invoke/Toggle/SelectionItem/ExpandCollapse/Value/Scroll)
    /// and falls back to Win32 PostMessage client-coordinate / WM_CHAR / WM_KEYDOWN / WM_MOUSEWHEEL messaging.
    internal static class BackgroundInput
    {
        const uint WM_KEYDOWN = 0x0100;
        const uint WM_KEYUP = 0x0101;
        const uint WM_CHAR = 0x0102;
        const uint EM_SETSEL = 0x00B1;
        const uint WM_CLEAR = 0x0303;
        const uint WM_LBUTTONDOWN = 0x0201;
        const uint WM_LBUTTONUP = 0x0202;
        const uint WM_LBUTTONDBLCLK = 0x0203;
        const uint WM_RBUTTONDOWN = 0x0204;
        const uint WM_RBUTTONUP = 0x0205;
        const uint WM_MOUSEWHEEL = 0x020A;
        const uint WM_MOUSEHWHEEL = 0x020E;
        const int ES_PASSWORD = 0x0020;

        delegate bool EnumChildProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hWnd, ref System.Drawing.Point pt);
        [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr hwndParent, System.Drawing.Point pt, uint flags);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        static bool SameProcess(IntPtr a, IntPtr b)
        {
            if (a == IntPtr.Zero || b == IntPtr.Zero) return false;
            if (a == b) return true;
            uint pa, pb;
            GetWindowThreadProcessId(a, out pa);
            GetWindowThreadProcessId(b, out pb);
            return pa != 0 && pa == pb;
        }

        internal static BackgroundResult GuardBackgroundFocus(IntPtr prevFg, IntPtr targetHwnd, uint inputBefore, BackgroundResult res)
        {
            if (res == null || !res.Handled || prevFg == IntPtr.Zero || prevFg == targetHwnd) return res;
            if (!Native.IsWindowVisible(prevFg)) return res;
            // Some UWP/WinUI controls (e.g. Windows 11 Calculator) self-activate asynchronously after InvokePattern.
            Thread.Sleep(40);
            // If the user actively moved mouse / clicked / typed during this step, NEVER fight the user's focus!
            if (Native.Last != inputBefore) return res;
            IntPtr curFg = Native.GetForegroundWindow();
            if (curFg != prevFg && (curFg == targetHwnd || SameProcess(curFg, targetHwnd))) {
                res.AppSelfActivated = true;
                Native.FocusWindow(prevFg);
                Thread.Sleep(25);
                if (Native.Last == inputBefore && Native.GetForegroundWindow() != prevFg) {
                    Native.FocusWindow(prevFg);
                    Thread.Sleep(20);
                }
                res.FocusRestored = Native.GetForegroundWindow() == prevFg;
            }
            return res;
        }

        static bool HasActionPattern(AutomationElement el)
        {
            if (el == null) return false;
            try {
                object pat;
                return el.TryGetCurrentPattern(InvokePattern.Pattern, out pat) ||
                    el.TryGetCurrentPattern(TogglePattern.Pattern, out pat) ||
                    el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pat) ||
                    el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pat);
            } catch (Exception) {
                return false;
            }
        }

        static bool IsInteractiveType(ControlType ct)
        {
            return ct == ControlType.Button || ct == ControlType.CheckBox ||
                ct == ControlType.RadioButton || ct == ControlType.MenuItem ||
                ct == ControlType.TabItem || ct == ControlType.ListItem ||
                ct == ControlType.Hyperlink || ct == ControlType.SplitButton ||
                ct == ControlType.TreeItem || ct == ControlType.ComboBox ||
                ct == ControlType.Edit || ct == ControlType.Document;
        }

        /// Promotes a non-actionable inner child (such as a WPF/UWP TextBlock inside a Button)
        /// up to its enclosing interactive ancestor so UIA semantic patterns execute cleanly.
        static AutomationElement PromoteToActionableAncestor(AutomationElement el, IntPtr rootHwnd)
        {
            if (el == null || HasActionPattern(el)) return el;
            var walker = TreeWalker.ControlViewWalker;
            var cur = el;
            for (int depth = 0; depth < 4 && cur != null; depth++) {
                AutomationElement parent;
                try { parent = walker.GetParent(cur); } catch (Exception) { break; }
                if (parent == null) break;
                try {
                    var p = parent.Current;
                    if (p.ControlType == ControlType.Window || new IntPtr(p.NativeWindowHandle) == rootHwnd) break;
                    if (p.IsPassword || !p.IsEnabled) break;
                    if (HasActionPattern(parent)) return parent;
                } catch (Exception) { break; }
                cur = parent;
            }
            return el;
        }

        static IntPtr MakeLParam(int lo, int hi)
        {
            return new IntPtr((hi << 16) | (lo & 0xFFFF));
        }

        static string ClassName(IntPtr hwnd)
        {
            var sb = new StringBuilder(128);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }

        static bool IsEditLikeHwnd(IntPtr hwnd)
        {
            string cls = ClassName(hwnd);
            return cls.IndexOf("Edit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cls.IndexOf("TextBox", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cls.IndexOf("Scintilla", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// Resolves the deepest visible, enabled child window inside rootHwnd at screenPoint
        /// without using screen-level WindowFromPoint (works even if another window overlaps rootHwnd).
        internal static IntPtr ResolveChildAt(IntPtr rootHwnd, System.Drawing.Point screenPoint)
        {
            IntPtr current = rootHwnd;
            for (int depth = 0; depth < 12; depth++) {
                var clientPt = screenPoint;
                if (!ScreenToClient(current, ref clientPt)) break;
                // CWP_SKIPINVISIBLE (0x1) | CWP_SKIPDISABLED (0x2) | CWP_SKIPTRANSPARENT (0x4)
                IntPtr child = ChildWindowFromPointEx(current, clientPt, 0x7u);
                if (child == IntPtr.Zero || child == current) break;
                current = child;
            }
            return current;
        }

        static IntPtr FindEditableChildHwnd(IntPtr rootHwnd, System.Drawing.Point fallbackScreenPt)
        {
            IntPtr best = IntPtr.Zero;
            int bestScore = 0;
            EnumChildWindows(rootHwnd, (child, unused) => {
                if (!Native.IsWindowVisible(child) || !WindowIdentity.IsWindowEnabled(child)) return true;
                string cls = ClassName(child);
                int score = 0;
                if (cls.IndexOf("RichEdit", StringComparison.OrdinalIgnoreCase) >= 0) score = 4;
                else if (String.Equals(cls, "Edit", StringComparison.OrdinalIgnoreCase)) score = 3;
                else if (cls.IndexOf("Scintilla", StringComparison.OrdinalIgnoreCase) >= 0) score = 3;
                else if (cls.IndexOf("TextBox", StringComparison.OrdinalIgnoreCase) >= 0) score = 2;
                if (score > bestScore) {
                    if (IsPasswordHwnd(child)) return true;
                    bestScore = score;
                    best = child;
                }
                return true;
            }, IntPtr.Zero);
            if (best != IntPtr.Zero) return best;
            return ResolveChildAt(rootHwnd, fallbackScreenPt);
        }

        internal static bool IsPasswordHwnd(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            return HasPasswordStyle(ClassName(hwnd), Native.GetWindowLong(hwnd, -16));
        }

        internal static bool HasPasswordStyle(string cls, int style)
        {
            if ((style & ES_PASSWORD) == 0 || String.IsNullOrEmpty(cls)) return false;
            if (cls.StartsWith("WindowsForms", StringComparison.OrdinalIgnoreCase)) {
                int dot = cls.IndexOf('.');
                if (dot >= 0) cls = cls.Substring(dot + 1).Split('.')[0];
            }
            return String.Equals(cls, "Edit", StringComparison.OrdinalIgnoreCase) ||
                cls.StartsWith("RichEdit", StringComparison.OrdinalIgnoreCase);
        }

        static string NormalizeLabel(string label)
        {
            return (label ?? "").Replace("&", "").Trim().TrimEnd('…', '.').ToLowerInvariant();
        }

        static string ShortTypeName(ControlType ct)
        {
            if (ct == null) return "";
            string p = ct.ProgrammaticName ?? "";
            return p.StartsWith("ControlType.", StringComparison.Ordinal) ? p.Substring(12) : p;
        }

        /// Finds an element strictly inside rootHwnd's UIA tree (never screen-level FromPoint)
        /// either by label/automationId/controlType or by smallest bounding box containing screenPoint.
        static AutomationElement FindElementInTree(IntPtr rootHwnd, Native.Box box, string controlLabel, System.Drawing.Point? screenPoint, bool editableOnly, CancellationToken token, string automationId = null, string controlType = null)
        {
            var root = AutomationElement.FromHandle(rootHwnd);
            if (root == null) return null;

            string query = NormalizeLabel(controlLabel);
            string aidFilter = (automationId ?? "").Trim().ToLowerInvariant();
            string ctFilter = (controlType ?? "").Trim();
            bool byLabel = query.Length > 0 || aidFilter.Length > 0;

            if (query.Length > 0 && aidFilter.Length == 0 && ctFilter.Length == 0 && !editableOnly) {
                try {
                    var exactCond = new AndCondition(
                        new PropertyCondition(AutomationElement.NameProperty, controlLabel, PropertyConditionFlags.IgnoreCase),
                        new PropertyCondition(AutomationElement.IsOffscreenProperty, false),
                        new PropertyCondition(AutomationElement.IsEnabledProperty, true),
                        new PropertyCondition(AutomationElement.IsPasswordProperty, false));
                    var exactHits = root.FindAll(TreeScope.Descendants, exactCond);
                    if (exactHits != null && exactHits.Count >= 1) {
                        AutomationElement bestFast = null;
                        int bestFastScore = 0;
                        int limit = Math.Min(exactHits.Count, 16);
                        for (int i = 0; i < limit; i++) {
                            var cand = exactHits[i];
                            var r = cand.Current.BoundingRectangle;
                            if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) continue;
                            if (!box.Contains(new System.Drawing.Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2)))) continue;
                            int score = HasActionPattern(cand) ? 3 : (IsInteractiveType(cand.Current.ControlType) ? 2 : 1);
                            if (score > bestFastScore) {
                                bestFastScore = score;
                                bestFast = cand;
                                if (score == 3) break;
                            }
                        }
                        if (bestFast != null) return PromoteToActionableAncestor(bestFast, rootHwnd);
                    }
                } catch (Exception) { }
            }

            var queue = new Queue<AutomationElement>();
            var walker = TreeWalker.ControlViewWalker;
            queue.Enqueue(root);

            AutomationElement bestLabelExact = null;
            int bestLabelExactScore = 0;
            AutomationElement bestLabelPartial = null;
            int bestLabelPartialScore = 0;
            AutomationElement bestHit = null;
            double bestHitArea = Double.MaxValue;
            AutomationElement firstEditable = null;

            int visited = 0;
            var sw = Stopwatch.StartNew();
            while (queue.Count > 0 && visited++ < 700 && sw.ElapsedMilliseconds < 2500) {
                token.ThrowIfCancellationRequested();
                var curEl = queue.Dequeue();
                try {
                    var cur = curEl.Current;
                    if (!cur.IsOffscreen && cur.IsEnabled) {
                        var ct = cur.ControlType;
                        var r = cur.BoundingRectangle;
                        bool validRect = !r.IsEmpty && r.Width > 1 && r.Height > 1;

                        if (cur.IsPassword) {
                            // Never target password elements; if user explicitly clicked inside one, reject later.
                            if (validRect && screenPoint.HasValue &&
                                screenPoint.Value.X >= r.Left && screenPoint.Value.X <= r.Right &&
                                screenPoint.Value.Y >= r.Top && screenPoint.Value.Y <= r.Bottom) {
                                throw new InvalidOperationException(Ui.T("Password fields are blocked.", "禁止操作密码输入框。"));
                            }
                            continue;
                        }

                        if (validRect) {
                            var center = new System.Drawing.Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
                            bool inBox = box.Contains(center);
                            bool isEditType = ct == ControlType.Edit || ct == ControlType.Document || ct == ControlType.ComboBox || ct == ControlType.Spinner;
                            bool ctOk = ctFilter.Length == 0 || String.Equals(ShortTypeName(ct), ctFilter, StringComparison.OrdinalIgnoreCase);

                            if (editableOnly && isEditType && inBox && ctOk && firstEditable == null) {
                                firstEditable = curEl;
                            }

                            if (byLabel && inBox && ctOk && (!editableOnly || isEditType)) {
                                string nm = NormalizeLabel(cur.Name);
                                string aid = (cur.AutomationId ?? "").Trim().ToLowerInvariant();
                                bool aidMatch = aidFilter.Length == 0 || aid == aidFilter;
                                if (aidMatch) {
                                    bool exactMatch = (query.Length == 0 && aidFilter.Length > 0) || nm == query || (query.Length > 0 && aid == query);
                                    bool partialMatch = query.Length > 0 && nm.Contains(query);
                                    if (exactMatch) {
                                        int score = (editableOnly && (ct == ControlType.Edit || ct == ControlType.Document)) ? 4
                                            : (HasActionPattern(curEl) ? 3 : (IsInteractiveType(ct) ? 2 : 1));
                                        if (score > bestLabelExactScore) {
                                            bestLabelExactScore = score;
                                            bestLabelExact = curEl;
                                        }
                                    } else if (partialMatch) {
                                        int score = (editableOnly && (ct == ControlType.Edit || ct == ControlType.Document)) ? 4
                                            : (HasActionPattern(curEl) ? 3 : (IsInteractiveType(ct) ? 2 : 1));
                                        if (score > bestLabelPartialScore) {
                                            bestLabelPartialScore = score;
                                            bestLabelPartial = curEl;
                                        }
                                    }
                                }
                            }

                            if (!byLabel && ctOk && screenPoint.HasValue &&
                                screenPoint.Value.X >= r.Left && screenPoint.Value.X <= r.Right &&
                                screenPoint.Value.Y >= r.Top && screenPoint.Value.Y <= r.Bottom &&
                                (!editableOnly || isEditType)) {
                                double area = r.Width * r.Height;
                                // Prefer leaf interactive controls over large container panes.
                                bool interactive = IsInteractiveType(ct);
                                double scoreArea = interactive ? area * 0.25 : area;
                                if (scoreArea < bestHitArea && ct != ControlType.Window) {
                                    bestHitArea = scoreArea;
                                    bestHit = curEl;
                                }
                            }
                        }
                    }

                    for (var child = walker.GetFirstChild(curEl); child != null && queue.Count < 700 && sw.ElapsedMilliseconds < 2500; child = walker.GetNextSibling(child)) {
                        token.ThrowIfCancellationRequested();
                        queue.Enqueue(child);
                    }
                } catch (InvalidOperationException) {
                    throw;
                } catch (ElementNotAvailableException) { }
                catch (Exception) { }
            }

            if (byLabel) {
                var picked = bestLabelExact ?? bestLabelPartial;
                return editableOnly ? picked : PromoteToActionableAncestor(picked, rootHwnd);
            }
            if (bestHit != null) return editableOnly ? bestHit : PromoteToActionableAncestor(bestHit, rootHwnd);
            return editableOnly ? firstEditable : null;
        }

        static System.Drawing.Point CenterOf(AutomationElement el, System.Drawing.Point fallback)
        {
            if (el == null) return fallback;
            try {
                var r = el.Current.BoundingRectangle;
                if (!r.IsEmpty && r.Width > 0 && r.Height > 0)
                    return new System.Drawing.Point((int)(r.X + r.Width / 2), (int)(r.Y + r.Height / 2));
            } catch (Exception) { }
            return fallback;
        }

        static ScrollPattern FindScrollableInTree(IntPtr rootHwnd, System.Drawing.Point screenPoint, bool horizontal, CancellationToken token)
        {
            var root = AutomationElement.FromHandle(rootHwnd);
            if (root == null) return null;
            var queue = new Queue<AutomationElement>();
            var walker = TreeWalker.ControlViewWalker;
            queue.Enqueue(root);
            ScrollPattern hitScroll = null;
            double smallest = Double.MaxValue;
            int visited = 0;
            var sw = Stopwatch.StartNew();
            while (queue.Count > 0 && visited++ < 500 && sw.ElapsedMilliseconds < 1800) {
                token.ThrowIfCancellationRequested();
                var el = queue.Dequeue();
                try {
                    var current = el.Current;
                    var r = current.BoundingRectangle;
                    bool contains = !r.IsEmpty && screenPoint.X >= r.Left && screenPoint.X < r.Right &&
                        screenPoint.Y >= r.Top && screenPoint.Y < r.Bottom;
                    if (current.IsPassword || IsPasswordHwnd(new IntPtr(current.NativeWindowHandle))) {
                        if (contains) throw new OperationCanceledException();
                        continue;
                    }
                    object pat;
                    if (contains && current.IsEnabled && !current.IsOffscreen && r.Width*r.Height <= smallest &&
                        el.TryGetCurrentPattern(ScrollPattern.Pattern, out pat)) {
                        var sp = (ScrollPattern)pat;
                        if (horizontal ? sp.Current.HorizontallyScrollable : sp.Current.VerticallyScrollable) {
                            smallest = r.Width*r.Height;
                            hitScroll = sp;
                        }
                    }
                    for (var c = walker.GetFirstChild(el); c != null && queue.Count < 500 && sw.ElapsedMilliseconds < 1800; c = walker.GetNextSibling(c)) {
                        token.ThrowIfCancellationRequested();
                        queue.Enqueue(c);
                    }
                } catch (OperationCanceledException) { throw; }
                catch (Exception) { }
            }
            return hitScroll;
        }

        internal static bool SupportsKeyInBackground(string keyName)
        {
            if (String.IsNullOrEmpty(keyName)) return false;
            return Commands.Keys.ContainsKey(keyName) &&
                !keyName.StartsWith("ctrl+", StringComparison.Ordinal) &&
                !keyName.StartsWith("shift+", StringComparison.Ordinal) &&
                !keyName.StartsWith("alt+", StringComparison.Ordinal);
        }

        internal static BackgroundResult Execute(
            Target target,
            Native.Box box,
            Step step,
            string controlLabel,
            CancellationToken token,
            Action<System.Drawing.Point, bool> onVirtualCursor = null,
            string automationId = null,
            string controlType = null,
            bool clearFirst = false,
            bool submit = false,
            string newlineMode = "enter",
            bool fast = false)
        {
            token.ThrowIfCancellationRequested();
            IntPtr prevFg = Native.GetForegroundWindow();
            uint inputBefore = Native.Last;
            var res = ExecuteCore(target, box, step, controlLabel, token, onVirtualCursor, automationId, controlType, clearFirst, submit, newlineMode, fast);
            return GuardBackgroundFocus(prevFg, target.Handle, inputBefore, res);
        }

        static BackgroundResult ExecuteCore(
            Target target,
            Native.Box box,
            Step step,
            string controlLabel,
            CancellationToken token,
            Action<System.Drawing.Point, bool> onVirtualCursor,
            string automationId,
            string controlType,
            bool clearFirst,
            bool submit,
            string newlineMode,
            bool fast)
        {
            var fallbackPt = (step.kind=="scroll" || step.x > 0 || step.y > 0) ? box.At(step.x, step.y) : box.At(500, 500);

            if (step.kind == "drag") {
                return new BackgroundResult {
                    Handled = false,
                    TargetPoint = fallbackPt,
                    Error = "Drag requires foreground pointer capture (use mode='foreground' or allow_foreground_fallback=true)."
                };
            }

            if (step.kind == "click") {
                var el = FindElementInTree(target.Handle, box, controlLabel, fallbackPt, false, token, automationId, controlType);
                var pt = CenterOf(el, fallbackPt);
                AnimateVirtualGlide(box, pt, true, onVirtualCursor, token, fast);

                if (el != null) {
                    object pat;
                    if (el.TryGetCurrentPattern(InvokePattern.Pattern, out pat)) {
                        ((InvokePattern)pat).Invoke();
                        return new BackgroundResult { Handled = true, Dispatch = "uia_invoke", TargetPoint = pt };
                    }
                    if (el.TryGetCurrentPattern(TogglePattern.Pattern, out pat)) {
                        ((TogglePattern)pat).Toggle();
                        return new BackgroundResult { Handled = true, Dispatch = "uia_toggle", TargetPoint = pt };
                    }
                    if (el.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pat)) {
                        ((SelectionItemPattern)pat).Select();
                        return new BackgroundResult { Handled = true, Dispatch = "uia_select", TargetPoint = pt };
                    }
                    if (el.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out pat)) {
                        var ep = (ExpandCollapsePattern)pat;
                        if (ep.Current.ExpandCollapseState == ExpandCollapseState.Collapsed) ep.Expand();
                        else ep.Collapse();
                        return new BackgroundResult { Handled = true, Dispatch = "uia_expand", TargetPoint = pt };
                    }
                }

                IntPtr child = ResolveChildAt(target.Handle, pt);
                var clientPt = pt;
                if (!ScreenToClient(child, ref clientPt)) {
                    return new BackgroundResult { Handled = false, TargetPoint = pt, Error = "Could not map target coordinates into window client space." };
                }
                IntPtr lParam = MakeLParam(clientPt.X, clientPt.Y);
                PostMessage(child, WM_LBUTTONDOWN, new IntPtr(1), lParam);
                Thread.Sleep(25);
                PostMessage(child, WM_LBUTTONUP, IntPtr.Zero, lParam);
                return new BackgroundResult { Handled = true, Dispatch = "win32_post_click", TargetPoint = pt };
            }

            if (step.kind == "doubleclick" || step.kind == "rightclick") {
                var el = (!String.IsNullOrWhiteSpace(controlLabel) || !String.IsNullOrWhiteSpace(automationId))
                    ? FindElementInTree(target.Handle, box, controlLabel, fallbackPt, false, token, automationId, controlType)
                    : null;
                var pt = CenterOf(el, fallbackPt);
                AnimateVirtualGlide(box, pt, true, onVirtualCursor, token, fast);

                IntPtr child = ResolveChildAt(target.Handle, pt);
                var clientPt = pt;
                if (!ScreenToClient(child, ref clientPt)) {
                    return new BackgroundResult { Handled = false, TargetPoint = pt, Error = "Could not map target coordinates into window client space." };
                }
                IntPtr lParam = MakeLParam(clientPt.X, clientPt.Y);
                if (step.kind == "rightclick") {
                    PostMessage(child, WM_RBUTTONDOWN, new IntPtr(2), lParam);
                    Thread.Sleep(25);
                    PostMessage(child, WM_RBUTTONUP, IntPtr.Zero, lParam);
                    return new BackgroundResult { Handled = true, Dispatch = "win32_post_rightclick", TargetPoint = pt };
                }
                PostMessage(child, WM_LBUTTONDOWN, new IntPtr(1), lParam);
                PostMessage(child, WM_LBUTTONUP, IntPtr.Zero, lParam);
                Thread.Sleep(25);
                PostMessage(child, WM_LBUTTONDBLCLK, new IntPtr(1), lParam);
                PostMessage(child, WM_LBUTTONUP, IntPtr.Zero, lParam);
                return new BackgroundResult { Handled = true, Dispatch = "win32_post_doubleclick", TargetPoint = pt };
            }

            if (step.kind == "type") {
                var el = FindElementInTree(target.Handle, box, controlLabel,
                    (step.x > 0 || step.y > 0) ? (System.Drawing.Point?)fallbackPt : null, true, token, automationId, controlType);
                var pt = CenterOf(el, fallbackPt);
                AnimateVirtualGlide(box, pt, true, onVirtualCursor, token, fast);

                string normText = (step.text ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
                string nlMode = (newlineMode ?? "enter").Trim().ToLowerInvariant();
                if (nlMode == "space") normText = normText.Replace('\n', ' ');

                if (el != null) {
                    if (el.Current.IsPassword) throw new InvalidOperationException(Ui.T("Password fields are blocked.", "禁止操作密码输入框。"));
                    object pat;
                    if (el.TryGetCurrentPattern(ValuePattern.Pattern, out pat)) {
                        var vp = (ValuePattern)pat;
                        if (!vp.Current.IsReadOnly) {
                            vp.SetValue(normText.Replace("\n", Environment.NewLine));
                            if (submit) {
                                IntPtr subHwnd = IntPtr.Zero;
                                try { int nh = el.Current.NativeWindowHandle; if (nh != 0) subHwnd = new IntPtr(nh); } catch (Exception) { }
                                if (subHwnd == IntPtr.Zero) subHwnd = FindEditableChildHwnd(target.Handle, pt);
                                if (subHwnd == IntPtr.Zero) subHwnd = target.Handle;
                                PostMessage(subHwnd, WM_KEYDOWN, new IntPtr(0x0D), new IntPtr(1));
                                PostMessage(subHwnd, WM_KEYUP, new IntPtr(0x0D), new IntPtr(unchecked((int)0xC0000001)));
                            }
                            return new BackgroundResult { Handled = true, Dispatch = "uia_value", TargetPoint = pt };
                        }
                    }
                }

                IntPtr editHwnd = IntPtr.Zero;
                if (el != null) {
                    try {
                        int nh = el.Current.NativeWindowHandle;
                        if (nh != 0) editHwnd = new IntPtr(nh);
                    } catch (Exception) { }
                }
                if (editHwnd == IntPtr.Zero) editHwnd = FindEditableChildHwnd(target.Handle, pt);
                if (editHwnd == IntPtr.Zero || IsPasswordHwnd(editHwnd)) {
                    throw new InvalidOperationException(Ui.T("No writable non-password text field found in target window.", "目标窗口中未找到可写入的非密码文本框。"));
                }
                if (clearFirst) {
                    PostMessage(editHwnd, EM_SETSEL, IntPtr.Zero, new IntPtr(-1));
                    PostMessage(editHwnd, WM_CLEAR, IntPtr.Zero, IntPtr.Zero);
                    Thread.Sleep(12);
                }
                foreach (char ch in normText) {
                    token.ThrowIfCancellationRequested();
                    if (ch == '\n') {
                        PostMessage(editHwnd, WM_KEYDOWN, new IntPtr(0x0D), new IntPtr(1));
                        if (IsEditLikeHwnd(editHwnd)) PostMessage(editHwnd, WM_CHAR, new IntPtr(0x0D), new IntPtr(1));
                        PostMessage(editHwnd, WM_KEYUP, new IntPtr(0x0D), new IntPtr(unchecked((int)0xC0000001)));
                    } else {
                        PostMessage(editHwnd, WM_CHAR, new IntPtr((int)ch), IntPtr.Zero);
                    }
                }
                if (submit) {
                    PostMessage(editHwnd, WM_KEYDOWN, new IntPtr(0x0D), new IntPtr(1));
                    if (IsEditLikeHwnd(editHwnd)) PostMessage(editHwnd, WM_CHAR, new IntPtr(0x0D), new IntPtr(1));
                    PostMessage(editHwnd, WM_KEYUP, new IntPtr(0x0D), new IntPtr(unchecked((int)0xC0000001)));
                }
                return new BackgroundResult { Handled = true, Dispatch = "win32_post_char", TargetPoint = pt };
            }

            if (step.kind == "key") {
                if (!SupportsKeyInBackground(step.text)) {
                    return new BackgroundResult {
                        Handled = false,
                        TargetPoint = fallbackPt,
                        Error = "Modifier shortcut '" + step.text + "' requires foreground mode; single keys, clicks, typing, and scrolling work in background."
                    };
                }
                int vk = Commands.Keys[step.text];
                IntPtr child = FindEditableChildHwnd(target.Handle, fallbackPt);
                if (child == IntPtr.Zero) child = target.Handle;
                if (IsPasswordHwnd(child)) throw new InvalidOperationException(Ui.T("Password fields are blocked.", "禁止操作密码输入框。"));
                AnimateVirtualGlide(box, fallbackPt, true, onVirtualCursor, token, fast);
                PostMessage(child, WM_KEYDOWN, new IntPtr(vk), new IntPtr(1));
                if (vk == 0x0D && IsEditLikeHwnd(child)) {
                    PostMessage(child, WM_CHAR, new IntPtr(0x0D), new IntPtr(1));
                }
                Thread.Sleep(20);
                PostMessage(child, WM_KEYUP, new IntPtr(vk), new IntPtr(unchecked((int)0xC0000001)));
                return new BackgroundResult { Handled = true, Dispatch = "win32_post_key", TargetPoint = fallbackPt };
            }

            if (step.kind == "scroll") {
                AnimateVirtualGlide(box, fallbackPt, true, onVirtualCursor, token, fast);
                var sp = FindScrollableInTree(target.Handle, fallbackPt, step.Horizontal, token);
                token.ThrowIfCancellationRequested();
                if (!box.Equals(target.Bounds())) throw new OperationCanceledException();
                if (sp != null) {
                    var amount = step.ScrollSteps == 0
                        ? (step.Decrement ? ScrollAmount.LargeDecrement : ScrollAmount.LargeIncrement)
                        : (step.Decrement ? ScrollAmount.SmallDecrement : ScrollAmount.SmallIncrement);
                    for (int i = 0; i < Math.Max(1,step.ScrollSteps); i++) {
                        token.ThrowIfCancellationRequested();
                        if (!box.Equals(target.Bounds())) throw new OperationCanceledException();
                        if (step.Horizontal) sp.ScrollHorizontal(amount);
                        else sp.ScrollVertical(amount);
                    }
                    return new BackgroundResult { Handled = true, Dispatch = "uia_scroll", TargetPoint = fallbackPt };
                }
                IntPtr child = ResolveChildAt(target.Handle, fallbackPt);
                if (IsPasswordHwnd(child)) throw new OperationCanceledException();
                IntPtr wParam = new IntPtr(step.WheelDelta << 16);
                IntPtr lParam = MakeLParam(fallbackPt.X, fallbackPt.Y);
                if (!PostMessage(child, step.Horizontal ? WM_MOUSEHWHEEL : WM_MOUSEWHEEL, wParam, lParam))
                    return new BackgroundResult { Handled = false, Error = "The target rejected the wheel message.", TargetPoint = fallbackPt };
                return new BackgroundResult { Handled = true, Dispatch = "win32_post_wheel", TargetPoint = fallbackPt };
            }

            return new BackgroundResult { Handled = false, TargetPoint = fallbackPt, Error = "Unsupported background action: " + step.kind };
        }

        /// Animates ONLY the click-through black AI virtual cursor overlay without moving the user's physical OS mouse.
        static void AnimateVirtualGlide(Native.Box box, System.Drawing.Point endPt, bool clickFlash, Action<System.Drawing.Point, bool> onVirtualCursor, CancellationToken token, bool fast = false)
        {
            if (onVirtualCursor == null) return;
            var startPt = box.At(500, 260);
            if (Math.Abs(startPt.X - endPt.X) < 12 && Math.Abs(startPt.Y - endPt.Y) < 12) {
                startPt = box.At(300, 300);
            }
            int steps = fast ? 3 : 5;
            int stepDelay = fast ? 14 : 22;
            for (int i = 1; i <= steps; i++) {
                token.ThrowIfCancellationRequested();
                int x = startPt.X + (endPt.X - startPt.X) * i / steps;
                int y = startPt.Y + (endPt.Y - startPt.Y) * i / steps;
                onVirtualCursor(new System.Drawing.Point(x, y), false);
                Thread.Sleep(stepDelay);
            }
            onVirtualCursor(endPt, clickFlash);
        }
    }
}
