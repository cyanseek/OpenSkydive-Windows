# OpenSkydive for Windows — Gemini CLI & Antigravity Guide

When using the `openskydive-windows` MCP server on Windows 10/11:

1. **Start with read-only inspection.** Call `skydive_status` or `skydive_list_windows` to find an eligible non-excluded `hwnd` before acting.
2. **Use zero-content preflight for QQ / WeChat.** Call `skydive_preflight_chat` (`app: "qq"` or `"wechat"`) to detect hidden, minimized, or cloaked instances without reading titles or chat text. Never infer login status from visibility.
3. **Prefer Windows UI Automation (UIA) and on-device OCR before screenshots.**
   - Call `skydive_inspect_window` to read visible enabled controls on the `0..1000` coordinate grid without sending pixels.
   - Call `skydive_read_text` for local Windows OCR (`groups_only: true` for QQ/WeChat group filtering).
   - Call `skydive_observe_window` when visual context is genuinely needed (returns a scaled PNG image block plus optional UIA controls and OCR).
4. **Guide without taking over.** Use `skydive_guide_overlay` (`point`, `circle`, or `note`) to highlight a button or show instructions on screen without moving the user's mouse.
5. **Gate every desktop mutation.** Use `skydive_act` with `dry_run: true` first when target identity is uncertain. Live actions require explicit user approval in default `ask` mode, show a live click-through flashing black AI cursor and target-window takeover frame while active (distinct from the user's white Windows cursor), block terminals/shells/password managers/password fields, and yield immediately if physical mouse or keyboard input occurs. Pass `--no-visual-hud` only for headless setups.
6. **Native Office charts.** When an Excel or PowerPoint window has an editable embedded chart selected, use `skydive_act` with `action: "office_chart"` and a concise English or Chinese chart request (for example `"Make it a column chart and move the legend to the right"`).
