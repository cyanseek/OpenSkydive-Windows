# OpenSkydive for Windows

[![CI](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml/badge.svg)](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml)
[![Release](https://img.shields.io/github/v/release/cyanseek/OpenSkydive-Windows)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest)
[![Platform: Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%204.8)-0078D4)](#quick-start)
[![MCP: Gemini · DSH · Codex · Claude](https://img.shields.io/badge/MCP-Gemini%20%C2%B7%20DSH%20%C2%B7%20Codex%20%C2%B7%20Claude-6E56CF)](#connect-gemini-deepseek-harness-dsh-and-other-mcp-agents)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[Download Portable ZIP (v0.13.0 · 3.2 MB)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)** · [Watch Gemini Demo (14s HD)](https://cyanseek.github.io/OpenSkydive-Windows/watch/gemini/) · [Zero-Mouse Background & Split-Screen](#stop-ai-from-fighting-you-for-your-mouse-and-screen) · [Connect Codex / Gemini / DSH / MCP](#connect-gemini-deepseek-harness-dsh-and-other-mcp-agents) · [Why OpenSkydive](#why-openskydive-for-windows) · [Quick start](#quick-start) · [Watch five demos](https://cyanseek.github.io/OpenSkydive-Windows/?demo=cursor) · [简体中文](README.zh-CN.md)

**Let Gemini (Antigravity / Gemini CLI), DeepSeek (DeepSeek Harness `dsh` / `deepseek-flash`), Codex, Claude Code — or your own voice — operate Windows safely with zero Python or Node.js runtime required.**

OpenSkydive for Windows is an independent, native `.NET Framework 4.8` open-source alternative to OpenAI Skydive for Windows 10 and 11. Unzip one ~3.2 MB portable package to get the voice/text desktop bar (`OpenSkydive.exe`), a zero-dependency Windows MCP stdio server (`OpenSkydive.Mcp.exe`), a zero-content QQ/WeChat preflight CLI (`OpenSkydive.Check.exe`), and ready-to-use Antigravity, Gemini CLI, and DeepSeek Harness (`dsh`) integrations.

## Watch Gemini operate Windows — zero mouse hijack, 68% ghost lane

> **Prompt to Gemini:** *"Run Practice in the right AI lane: switch to Dark Mode, Bar Chart, and Legend Right in background, then write a summary in 68% ghost Notes — never touch my mouse or focus."*

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/gemini/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/gemini.en-cover.jpg"><img src="docs/clips/gemini.en.gif" alt="Gemini CLI driving OpenSkydive Practice and 68% ghost translucent Notes in the right AI lane while the user's white mouse stays untouched in the left code editor." width="760"></picture></a>

**[Watch the 14s HD video with interactive step timestamps ↗](https://cyanseek.github.io/OpenSkydive-Windows/watch/gemini/)** · [Chinese walkthrough (13s HD) ↗](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/gemini/)

**Same intent-to-action fluency as Skydive — taken further on Windows:**
- **Your white cursor vs. Gemini's jet-black AI cursor:** You keep typing undisturbed in the left lane (`0 px` mouse hijack · `0` focus steals) while Gemini drives real Windows apps in the right 44% AI lane.
- **0-screenshot UIA + 68% ghost opacity + local OCR:** Real `OpenSkydive.Mcp.exe` finds 30 controls in `192 ms` via UIA (`uia_invoke`), writes into a 68% semi-transparent Notes window via `win32_post_char` so the chart stays visible behind it, and verifies `272 chars` with on-device Windows OCR.
- **Calm progress visibility & strict privacy:** A flicker-free frosted-glass HUD tracks `1/5 -> 5/5 · 100%` and finishes with an emerald toast (`Esc×2` stops instantly). Recorded via isolated Win32 `PrintWindow` compositing — zero personal desktop pixels captured.

## Why OpenSkydive for Windows?

| Dimension | OpenSkydive for Windows (v0.13.0) | Typical Python / Electron / macOS-first Skydive clones |
| --- | --- | --- |
| **Runtime & footprint** | **~3.2 MB portable ZIP**, built with Windows’ built-in `.NET 4.8` compiler (`csc.exe`). Zero Python, Node.js, or Electron runtime needed for `OpenSkydive.exe`, `OpenSkydive.Mcp.exe`, and `OpenSkydive.Check.exe`. | Often requires Python venvs, Electron/Chromium bundles, or macOS-only Swift builds. |
| **Zero-mouse background & split-screen lane** | **No more fighting Codex/AI for your mouse or screen**: pass `--background` (or `mode="background"`) to drive target windows via UIA semantic patterns, Win32 `PostMessage`, and native Office COM — **never moving your physical mouse or stealing focus**. Use `skydive_dock` (`right`, `bottom_right`, etc., default 40%) + **ghost `window_opacity` (`0.25..1.0`)**, or check `user_idle_ms` / `min_idle_ms` / `wait_idle` before foreground steps. | Most GUI agents hijack the physical OS mouse and foreground window on every click, forcing you to stop working while the agent runs. |
| **Fast agent-first MCP runtime** | **12-tool native MCP stdio server** (`2024-11-05`–`2025-11-25`) for Antigravity, Gemini CLI, DeepSeek Harness (`dsh`), Codex & Claude: **`action="batch"` multi-step atomic execution** (up to 12 steps in one turn), **zero-clipboard multiline web/Electron typing** (up to 8192 chars, `shift_enter`, `clear_first`, `submit`), **automatic `#32770` Open/Save/Folder modal dialog discovery**, and **hard-bounded UIA timeouts** that never stall on Chromium/Electron trees. | Single-action turn loops burn 10–15 s per click, reject Chrome/React rich editors, miss `#32770` file dialogs, or hang on Electron UIA trees. |
| **OCR bounding boxes, text clicking & grid screenshots** | **Windows UI Automation (`0..1000` grid + `automation_id` / smart Edit/Button disambiguation) + on-device Windows OCR returning exact `0..1000` bounding boxes (`items[]`)**: click, type, or guide directly by **`ocr_text`** (~220 ms, zero screenshot upload — ideal for Chrome/QQ/WeChat/Electron), or request **`grid: true` + native-res `region` crop** screenshots for first-try click precision. | Vision-only screenshot loops guess coordinates by eye and miss small buttons or context menus repeatedly. |
| **Windows-native workflows** | **QQ / WeChat zero-content multi-instance & cross-desktop preflight** (no title/chat leak), minimized/tray window restore by exact PID, **native Excel & PowerPoint COM chart editing** (no macros or screenshots), and hover-pinned **“Click here”**. | Rarely handles WeChat/QQ tray recovery, cloaked virtual desktops, or native Office COM chart objects. |
| **Flicker-free progress HUD & dual opacity** | **Smooth breathing jet-black AI virtual cursor** + **5-state frosted-glass window HUD** with **live progress bar (`3/5 · 60% · 00:08`)**, **adjustable `hud_opacity` (`0.15..1.0`)**, **hover auto-fade**, and a **green completion toast** on `end`. Global **Esc×2 emergency kill-switch**, hard exclusion of terminals/password tools/clipboard paste (`ctrl+v`), and **zero focus-yank when you work concurrently**. | Background automation either runs silently with no progress visibility or flickers/hijacks focus while you type. |

## Connect Gemini, DeepSeek Harness (DSH) and other MCP agents

`OpenSkydive.Mcp.exe` exposes 12 native Windows tools (`skydive_status`, `skydive_session`, `skydive_dock`, `skydive_launch_app`, `skydive_preflight_chat`, `skydive_list_windows`, `skydive_list_apps`, `skydive_inspect_window`, `skydive_read_text`, `skydive_observe_window`, `skydive_guide_overlay`, `skydive_act`) over standard MCP stdio. Pass `--approval auto --background --hud-opacity 0.65` for calm, autonomous multi-step execution with a soft translucent progress HUD that never steals your mouse or focus, or keep `--approval ask` for per-action confirmation.

### 1. Codex CLI (recommended zero-mouse background setup)
```powershell
# Print ready-to-paste Codex TOML with autonomous zero-mouse background mode & soft translucent HUD:
.\OpenSkydive.Mcp.exe --print-config codex --approval auto --background --hud-opacity 0.65
# Or preview / install across agents with one script:
.\scripts\install-agent.ps1 -Target codex -Approval auto -Background -HudOpacity 0.65 -DryRun
```

### 2. Antigravity & Gemini CLI
```powershell
# From the extracted ZIP folder (or after .\build.ps1); -CopyToLocal stages binaries into %LOCALAPPDATA%\OpenSkydive\bin\v0.13.0 so rebuilds never hit file locks:
.\scripts\install-agent.ps1 -Target antigravity -Approval auto -Background -HudOpacity 0.65 -CopyToLocal
.\scripts\install-agent.ps1 -Target gemini -Approval auto -Background -HudOpacity 0.65 -CopyToLocal
# Add -DryRun to preview without modifying files. Repo root also ships gemini-extension.json.
```

### 3. DeepSeek Harness (`dsh`) & Claude Code
```bash
# DeepSeek Harness (registers 12 openskydive_* tools with multimodal image output, background: true & hudOpacity):
dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main
```
```powershell
# Print config for Claude Code or every supported client at once:
.\OpenSkydive.Mcp.exe --print-config claude --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config all --approval auto --background --hud-opacity 0.65
```

[Full MCP tool table, background limits and safety boundaries](manual/windows.md#operate-from-gemini-deepseek-harness-dsh-codex-and-claude-mcp) · [Gemini CLI context guide](integrations/gemini-cli/GEMINI.md) · [Agent skill](skills/openskydive-windows/SKILL.md)

### What’s new in v0.13.0 (built from real Chrome, QQ & desktop agent runs)

- **On-device OCR bounding boxes & direct `ocr_text` clicking/typing:** `skydive_read_text` now returns exact `0..1000` bounding boxes (`items[]`), and `skydive_act` / `skydive_guide_overlay` accept `ocr_text` (+ `match_index`, word-level narrowing inside multi-word lines) so agents click visible text in Chrome, QQ, WeChat, and Electron in ~220 ms without guessing pixels.
- **Multi-step atomic batch execution (`action="batch"`):** Run 1–12 steps (`click`, `type`, `key`, `scroll`, `wait`, `wait_idle`, `office_chart`) in ONE tool call with `fast: true`, live `1/N -> N/N` HUD progress, instant yield on user input or `Esc×2`, and a single optional `verify_after` snapshot.
- **Zero-hang bounded UIA + coordinate-grid & cropped screenshots:** UIA collection runs under a hard wall-clock `uia_timeout_ms` cap (never stalling 60 s on Chromium/Electron COM trees), `verify_controls: false` delivers ~250 ms post-action screenshots, and `grid: true` + `region: {left, top, right, bottom}` produce native-resolution crops with an in-memory `0..1000` ruler overlay.
- **Native `#32770` modal dialog discovery & smart control disambiguation:** `skydive_list_windows` automatically exposes owned Open/Save/Folder pickers (`is_dialog`, `owner_hwnd`, `is_foreground`), and `skydive_act` supports `automation_id` / `control_type` while preferring `Edit`/`ComboBox` for `type` and interactive controls for `click`.
- **Zero-clipboard multiline web/Electron typing & user-idle politeness:** `type` now works in Chrome/React/Electron rich editors (strictly blocking password fields), supports up to 8192 characters with `\n` (`newline_mode="shift_enter"`, `clear_first`, `submit`) without touching your clipboard, adds safe browser navigation keys (`ctrl+t`, `ctrl+r`, `ctrl+tab`, `ctrl+shift+tab`, `alt+left`, `alt+right`, `shift+enter`), and exposes `user_idle_ms`, `foreground_window`, `min_idle_ms`, and `action="wait_idle"`.

### Stop AI from fighting you for your mouse and screen

Tired of Codex or desktop agents hijacking your pointer and foreground editor? Start `OpenSkydive.Mcp.exe` with `--background` (or pass `mode: "background"` to `skydive_session` / `skydive_act`):

- **Split-screen AI lane & ghost window opacity (`skydive_dock`):** Call `skydive_dock(action="dock", zone="right", ratio=0.40, window_opacity=0.68)` — or pass `dock`, `ratio`, `window_opacity` directly on `skydive_launch_app` / `skydive_session`, or adjust transparency live via `skydive_dock(action="opacity", window_opacity=..., hud_opacity=...)` — to confine AI windows to a screen slice without stealing focus and optionally make standard Win32/UWP AI windows semi-transparent (`0.25..1.0`). Per-pixel `UpdateLayeredWindow` apps are detected automatically (`window_opacity_applied: false`) so repainting never stalls. Call `skydive_dock(action="restore_all")` to restore both original bounds and 100% opacity.
- **Zero-mouse, zero-focus-steal dispatch:** Background `click`, `doubleclick`, `rightclick`, `type`, single-key `key`, `scroll`, and `office_chart` run via UI Automation semantic patterns (`Invoke`/`Toggle`/`SelectionItem`/`ExpandCollapse`/`Value`/`Scroll` with automatic actionable-ancestor promotion for inner WPF/UWP text nodes), Win32 `PostMessage`, and native Office COM — **never calling `SetCursorPos`, `SendInput`, or `SetForegroundWindow`**. Background runs continue undisturbed while you move your mouse or type in your own window, and OpenSkydive checks `GetLastInputInfo` so it never yanks focus away from a window you just clicked.
- **Honest Win32 boundaries:** Pointer `drag` and modifier shortcuts (`ctrl+...`, `shift+...`) honestly return `background_unsupported` with `stole_focus: false` unless you explicitly opt into foreground (`mode: "foreground"` or `allow_foreground_fallback: true`). Games/DirectInput apps may ignore posted messages.

### Know at a glance how far background work has progressed (flicker-free glass HUD)

Whenever OpenSkydive observes or operates a window, a **100% click-through, flicker-free visual HUD** shows both *where* AI is working and *how far along it is* without distracting strobe flashes:

- **Smooth breathing black AI virtual cursor & adjustable HUD opacity (`--hud-opacity 0.15..1.0`):** Uses a calm sinusoidal breathing curve (default `0.78` in background mode) with cached click-through styles (zero DWM flicker) and **hover auto-fade** (`0.26` opacity when your physical mouse approaches the top pill so it never obscures text underneath).
- **Live progress bar, step counter & completion toast:** The top pill displays determinate progress (`2/4 · 50% · 00:01` + filled bar) when `step`/`total_steps`/`progress` are supplied (via `skydive_session(action="progress")` or inline on `skydive_act`), or an automatic action counter + elapsed clock + smooth gliding bar when total steps are unknown. Calling `skydive_session(action="end", summary=...)` shows a brief **green `100%` completion toast** so you can immediately distinguish normal completion from an emergency `Esc×2` stop.
- **5-state target window frame & Esc×2 kill-switch:** **emerald** (`Observing`), **cyan-teal** (`AI Background · Mouse & focus free`, kept steady during background UIA/OCR reads with zero color flashing), **electric blue** (`Thinking`), **dashed amber** (`Review required`), and **coral** (`AI Active`). Pressing `Esc` twice within 1 second immediately stops actions and latches `stopped_by_user`. `OpenSkydive.Check.exe` and `skydive_preflight_chat` stay silent; pass `--no-visual-hud` for headless runs.

---

**“Circle dark mode.” → “Click it.” → “Where is the bar chart?” → “Click it.”**

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/point/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/guide-cover.jpg"><img src="docs/clips/guide.gif" alt="The first click switches to dark mode. The second changes a line chart to bars." width="620"></picture></a>

“Click it” follows the last mark. “Click here” uses your mouse position. This silent demo uses scripted input in **Practice**. You approve clicks in other apps.

[Hear four Mandarin commands in 16 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/voice/) · [Point and speak](https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/) · [Ask about one screen region](https://cyanseek.github.io/OpenSkydive-Windows/watch/region/) · [See the Office edits](https://cyanseek.github.io/OpenSkydive-Windows/office/) · [Try RoboDive Sim](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en)

## Quick start

1. [Download the portable ZIP](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip) and extract it. Keep the **arm** folder next to **OpenSkydive.exe**. The executable is unsigned.
2. Open **OpenSkydive.exe** and choose **Practice**. Type **Circle dark mode**, then **Click it**. Choose **Reset** to start over.
3. Select **Voice demo** to hear four synthetic commands. This uses Windows speech recognition and a matching installed voice. The microphone stays off.

[Windows guide](manual/windows.md) · [Check voice support and verify the ZIP](https://cyanseek.github.io/OpenSkydive-Windows/windows/) · [Command cheat sheet (PDF)](https://cyanseek.github.io/OpenSkydive-Windows/samples/commands.pdf) · [Try a command](#try-a-command) · [Privacy](#what-leaves-my-pc)

### Build from source

Windows 10 or 11 with .NET Framework 4.8. Run in PowerShell. The build uses the Windows C# compiler. No package install, account or API key is needed for local commands.

```powershell
git clone https://github.com/cyanseek/OpenSkydive-Windows.git
cd OpenSkydive-Windows
.\build.ps1
.\dist\OpenSkydive.exe --demo --en
```

Type **Make it a bar chart and move the legend right**. The sample chart changes in place.

## Can it open a closed app or restore a minimized window?

[See both recordings and copy app commands](https://cyanseek.github.io/OpenSkydive-Windows/apps/) · [Calculator](https://cyanseek.github.io/OpenSkydive-Windows/apps/#calculator) · [WeChat](https://cyanseek.github.io/OpenSkydive-Windows/apps/#wechat) · [QQ](https://cyanseek.github.io/OpenSkydive-Windows/apps/#qq)

Press **Ctrl + O** in the bar. Pick a window by name or process ID. Or type **Open WeChat**, **Open QQ** or **Open Calculator**. OpenSkydive checks for a matching window before starting the app. Once selected, a minimized window comes back when you give the next command.

Prefer using the mouse? In **Apps**, check **Read text after opening**. Open the app, check the window and click **Allow once**. Enter `PID 1234` with the full process ID to find one instance.

**Multiple QQ or WeChat windows?** [Check for hidden candidates without reading titles](manual/windows.md#check-qq-or-wechat-without-opening-a-window) with `OpenSkydive.Check.exe` or the `skydive_preflight_chat` MCP tool.

Try **Read Character Map window text** with the app closed. Pick Character Map from **Installed**, check the path and allow launch. Approve one local read after the window appears. [Watch Character Map start and return its title in 11 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/installed/)

**Microsoft Store apps and shortcuts.** Say **Open Clock** or press **Ctrl + O**. Choose the matching **Windows app** and check the publisher if it needs to start. For a local shortcut, select **Other app** and check the underlying program path. [Supported entries and command line](https://cyanseek.github.io/OpenSkydive-Windows/windows/#store)

Try **Read Calculator text** with Calculator closed. Check the window and allow one capture. Windows OCR reads it on this PC. **Read QQ group names** and **Read WeChat group names** find possible matches in the visible text. No image goes to a model. [Watch a minimized chart come back in 9 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/window/) · [Supported apps, tray behavior and command line](manual/windows.md#open-or-restore-an-app)

## Can I use voice control without sharing a screenshot?

Yes. Use **Local** mode with an English or Mandarin Chinese Windows desktop speech recognizer. Select a window, press **Ctrl + D** in the bar and point at a named button. The desktop agent uses Windows accessibility information for local commands. No screenshot or API key is needed. Switch to **Vision** when you want a model to see part of the screen.

## Point and speak

**Two buttons say “Preview.” Which one gets the click?** Move your mouse cursor over the one you want and say “Click here.” OpenSkydive marks that button. Move away to approve and the target stays put.

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/cursor.en-cover.jpg"><img src="docs/clips/cursor.en.gif" alt="The pointer moves to North while the marker stays on South. Only South receives a click after approval." width="570"></picture></a>

[8-second desktop test](https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/) · Two identically named buttons in a test window. The English version uses typed input.

Try **Practice → Examples → Click here** in **Local** mode. Hover over **Dark mode**, then press Enter. Check the marker and choose **Allow once**. To use voice commands, press **Ctrl + D** in the bar before pointing. This works on named, enabled buttons exposed by Windows. It takes no screenshot. Each click requires approval, even in Practice.

## Edit an Excel or PowerPoint chart

Try an editable [Excel workbook](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.xlsx) or [PowerPoint slide](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.pptx), or [compare the original and edited charts](https://cyanseek.github.io/OpenSkydive-Windows/office/).

Select the border of an editable chart in desktop Excel or PowerPoint. Press **Ctrl + Alt + Space** and say “Make it a column chart and move the legend to the right.” Check the file and chart, then choose **Allow once**. Say “Actually, put it below” to move just the legend. This works with native charts in a worksheet or slide.

## Can I ask about one screen region by voice?

[Watch the 7.5-second demo](https://cyanseek.github.io/OpenSkydive-Windows/watch/region/) · [See the exact crop](https://cyanseek.github.io/OpenSkydive-Windows/clips/region.en-crop.png)

Select a window with **Ctrl + Alt + Space**. Switch to **Vision**, configure a model and press **Ctrl + R** in the bar. Drag around the chart and choose **Use region**. Press **Ctrl + D** to speak or type “Show me the legend.” Press Enter to review the crop and question, then choose **Allow once**.

For one click, start a new selection and type “Click dark mode.” Check where the pointer lands before approving the click separately.

## Use a reference image

Choose a window and switch to **Vision**. Attach a PNG or JPEG. Describe what should match and check the preview. Your optional reference is sent with the first window image only. Use a model that accepts multiple images.

## Try a command

Choose **Apps** or press **Ctrl + Alt + Space** inside an open window. Check the name in the bar. In the bar, type a request or press **Ctrl + D** to toggle Windows speech recognition.

| Say or type | What happens |
| --- | --- |
| `Show apps` | Find a window, desktop program or registered Windows app. |
| `Open Notepad` | Opens the Windows text editor. |
| `Open WeChat` | Restores a matching client or opens an installed copy. |
| `Read window text` | Shows searchable text from the selected window after approval. |
| `Read QQ group names` | Finds QQ, asks before reading and filters visible lines. Matches may include messages. |
| `Type Hello, world` | Shows the text for approval before typing in the focused field. |
| `Circle File` | Marks a visible control named File. Use the label shown in your app. |
| `Click here` | Marks the button under the mouse cursor and asks for approval. Use Enter to submit a typed request without moving the pointer. |
| `Click it` | Checks the control again and asks before clicking. |
| `Scroll down` | Asks before scrolling the selected window. |
| `Note Start here` | Leaves a note over the window. Choose **Clear** to remove it. |

Choose **Stop** or press **Esc twice within one second** to cancel the desktop task and mute the mic. Drag the bar by its name. Change the shortcut, language and action speed in Settings.

If Windows provides partial speech results, a blue dashed outline previews a match. Start typing to take over. In a full-window Vision task you can choose to include the last pointer location and label in a follow-up about the same window.

## Can I use ChatGPT Skydive on Windows?

[OpenAI currently lists Skydive for Mac](https://help.openai.com/en/articles/20001745-using-skydive-on-your-mac). OpenSkydive is an independent Windows app. It runs its own command, MCP and vision loop, with no connection to your ChatGPT subscription.

**Local** understands built-in commands and uses Windows accessibility labels. Apps with custom controls may expose few labels. For open-ended requests, choose **Vision** and configure **OpenAI**, **Anthropic**, **Gemini** (with low-latency thinking presets for Gemini 2/3/4 Flash), **DeepSeek** (`deepseek-flash` with thinking disabled for fast actions) or a local OpenAI-compatible vision server. Or connect your existing **Gemini CLI**, **Antigravity**, **DeepSeek Harness (`dsh`)**, **Codex** or **Claude Code** agent directly via `OpenSkydive.Mcp.exe`.

### Voice control, screen annotation and Office demos

| What you want | What to try | What the demo shows |
| --- | --- | --- |
| Voice control | [Change the chart](https://cyanseek.github.io/OpenSkydive-Windows/watch/voice/) | Four synthetic Mandarin commands recognized by Windows. [Time from speech end to screen change](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/docs/clips/voice-timing.tsv) was 1.08 to 1.49 seconds in this recording. |
| Point and click | [Circle a button, then say “Click it”](https://cyanseek.github.io/OpenSkydive-Windows/watch/point/) | Scripted text exercises the Practice controls. Desktop clicks require approval. |
| Mouse control | [Point and speak with two matching buttons](https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/) | A typed command and a single real click in an isolated test window. |
| Select a region | [Show me the legend](https://cyanseek.github.io/OpenSkydive-Windows/watch/region/) | Typed question. The app replays the point Gemini returned for the sample crop in a separate test. |
| Edit Office | [Compare native Excel and PowerPoint exports](https://cyanseek.github.io/OpenSkydive-Windows/office/) | Select an embedded chart, request a change and check the document before approving. |

Vision shares still images after approval. Choose a single crop or a full-window task. [Read the setup guide as plain text](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/manual/windows.md) · [Agent skill](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md)

## What leaves my PC?

- **Local** uses Windows UI Automation and the installed desktop speech recognizer. The microphone starts off. English and Mandarin voice commands need a matching recognizer.
- **Vision with Region** previews the window locally. On approval it sends one cropped image and the question to your chosen model. It leaves out other window pixels, speech audio, custom instructions, references and history. Select a new region for each question.
- **Apps** lists window titles, process IDs, desktop programs and Windows app names locally. When you turn on the mic, the Windows recognizer can use app names from this PC. **Read window text** uses a single approved image in memory. OpenSkydive does not save the recognized text or send it to a provider. Close the result to clear the view.
- **Full-window Vision** can send up to eight screenshots of the selected window, your request, custom instructions and action history after approval. One optional reference can accompany the first screenshot. Review each proposed action. Keep sensitive content out of view. Provider fees and data policies apply to both Vision modes.
- API keys stay in memory for the session. Saved preferences, including custom instructions, are kept on this PC.

## RoboDive Sim

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/robot/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/arm-view.png"><img src="docs/clips/blue-rescue.webp" alt="The arm turns back while holding blue, then puts yellow and red on the left." width="704"></picture></a>

[Replay this route at normal speed](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.93-B2Y1R1) · Browser simulation. The first five seconds run at 1× and the rest at 2.5×.

Open [`docs/arm/index.html`](docs/arm/index.html) locally in a WebGL 2 browser. Try **Pick up the red block**, **Put it on the left**, then **Actually, right**. Press **Esc** on the page to pause the simulation. Browser voice input is optional and may send audio to the browser provider. No robot hardware is connected.

**[Beat 321 cm](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1)** · [Watch a run](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1) · [Share a replay](https://github.com/cyanseek/OpenSkydive-Windows/issues/new?template=run.yml)

[Replay the 284 cm scripted run](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1) · [Run your own controller](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/BASELINES.md)

[Watch two routes diverge in 8.4 seconds](https://cyanseek.github.io/OpenSkydive-Windows/timing/). One extra close command changes the outcome. [Reproduce the timing experiment](https://github.com/cyanseek/OpenSkydive-Windows/tree/main/experiments/blue-rescue).

Blue is heading for the wrong tray. Redirect it before release and sort all three blocks with the shortest simulated path. [Scoring and replay checks](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/README.md)

[RoboShift](https://github.com/cyanseek/RoboShift) reuses the [local speech code](https://github.com/cyanseek/RoboShift/tree/main/integrations/windows_voice) in a robot simulation. Point to a kit and say “Send this to West.” The order changes only after you confirm. [Watch the same words select two orders](https://github.com/cyanseek/RoboShift/blob/main/docs/media/voice-en.mp4)

## Test and contribute

[Agent skill](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md) · [llms.txt](https://cyanseek.github.io/OpenSkydive-Windows/llms.txt) · [Build and tests](manual/testing.md) · [Balatro pointer test](manual/balatro.md)

Run `.\build.ps1 -Test` for offline checks. For a useful bug report, include the Windows version, app, display scale, command and where the pointer landed. Omit private screenshots and keys.

[MIT license](LICENSE) · [Report an issue](https://github.com/cyanseek/OpenSkydive-Windows/issues)
