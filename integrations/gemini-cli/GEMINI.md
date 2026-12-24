# OpenSkydive for Windows — Gemini CLI & Antigravity Guide

When using the `openskydive-windows` MCP server on Windows 10/11:

1. **Start an autonomous session cleanly.** Call `skydive_status` or `skydive_list_windows`, use `skydive_launch_app` to open a verified catalog app (`calc`, `notepad`, `practice`, etc.) when needed, and call `skydive_session(action="start", hwnd=..., goal=...)` so the flashing black AI cursor, Thinking frame, and global `Esc×2` kill-switch remain active across turns. Always call `skydive_session(action="end")` when finished, and respect `stopped_by_user` if the user double-presses `Esc`.
2. **Use zero-content preflight for QQ / WeChat.** Call `skydive_preflight_chat` (`app: "qq"` or `"wechat"`) to detect hidden, minimized, or cloaked instances without reading titles or chat text. Never infer login status from visibility.
3. **Prefer Windows UI Automation (UIA) and on-device OCR before screenshots.**
   - Call `skydive_inspect_window` to read visible enabled controls on the `0..1000` coordinate grid without sending pixels.
   - Call `skydive_read_text` for local Windows OCR (`groups_only: true` for QQ/WeChat group filtering).
   - Call `skydive_observe_window` when visual context is genuinely needed (returns a scaled PNG image block plus optional UIA controls and OCR).
4. **Guide without taking over.** Use `skydive_guide_overlay` (`point`, `circle`, or `note`) to highlight a button or show instructions on screen without moving the user's mouse.
5. **Execute & verify every desktop mutation.** Use `skydive_act` with `verify_after: true` for single-turn post-action screenshots + UIA checks, or `dry_run: true` when target identity is uncertain. `type` accepts optional `control` or `(x, y)` to click-then-type atomically. Actions show the live flashing black AI cursor and coral takeover frame, block terminals/shells/password managers/password fields/clipboard paste (`ctrl+v`), and yield immediately on physical user input or global `Esc×2`. Pass `--no-visual-hud` only for headless setups.
6. **Native Office charts.** When an Excel or PowerPoint window has an editable embedded chart selected, use `skydive_act` with `action: "office_chart"` and a concise English or Chinese chart request (for example `"Make it a column chart and move the legend to the right"`).
