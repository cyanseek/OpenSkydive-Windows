# OpenSkydive for Windows

[![CI](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml/badge.svg)](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml)
[![Release](https://img.shields.io/github/v/release/cyanseek/OpenSkydive-Windows)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest)
[![Platform: Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%204.8)-0078D4)](#quick-start)
[![MCP: Gemini · DSH · Codex · Claude](https://img.shields.io/badge/MCP-Gemini%20%C2%B7%20DSH%20%C2%B7%20Codex%20%C2%B7%20Claude-6E56CF)](#connect-gemini-deepseek-harness-dsh-and-other-mcp-agents)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[Download Portable ZIP (v0.11.0 · 3.2 MB)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)** · [Zero-Mouse Background & Split-Screen](#stop-ai-from-fighting-you-for-your-mouse-and-screen) · [Connect Codex / Gemini / DSH / MCP](#connect-gemini-deepseek-harness-dsh-and-other-mcp-agents) · [Why OpenSkydive](#why-openskydive-for-windows) · [Quick start](#quick-start) · [Watch five demos](https://cyanseek.github.io/OpenSkydive-Windows/?demo=cursor) · [简体中文](README.zh-CN.md)

**Let Gemini (Antigravity / Gemini CLI), DeepSeek (DeepSeek Harness `dsh` / `deepseek-flash`), Codex, Claude Code — or your own voice — operate Windows safely with zero Python or Node.js runtime required.**

OpenSkydive for Windows is an independent, native `.NET Framework 4.8` open-source alternative to OpenAI Skydive for Windows 10 and 11. Unzip one ~3.1 MB portable package to get the voice/text desktop bar (`OpenSkydive.exe`), a zero-dependency Windows MCP stdio server (`OpenSkydive.Mcp.exe`), a zero-content QQ/WeChat preflight CLI (`OpenSkydive.Check.exe`), and ready-to-use Antigravity, Gemini CLI, and DeepSeek Harness (`dsh`) integrations.

## Why OpenSkydive for Windows?

| Dimension | OpenSkydive for Windows (v0.11.0) | Typical Python / Electron / macOS-first Skydive clones |
| --- | --- | --- |
| **Runtime & footprint** | **~3.2 MB portable ZIP**, built with Windows’ built-in `.NET 4.8` compiler (`csc.exe`). Zero Python, Node.js, or Electron runtime needed for `OpenSkydive.exe`, `OpenSkydive.Mcp.exe`, and `OpenSkydive.Check.exe`. | Often requires Python venvs, Electron/Chromium bundles, or macOS-only Swift builds. |
| **Zero-mouse background & split-screen lane** | **No more fighting Codex/AI for your mouse or screen**: pass `--background` (or `mode="background"`) to drive target windows via UIA semantic patterns (`Invoke`/`Toggle`/`SelectionItem`/`ExpandCollapse`/`Value`/`Scroll`), Win32 `PostMessage`, and native Office COM — **never moving your physical mouse or stealing focus**, even behind your active window. Use `skydive_dock` (`right`, `bottom_right`, etc., default 40% slice) to confine AI apps to one side of the screen and `restore_all` when done. | Most GUI agents hijack the physical OS mouse and foreground window on every click, forcing you to stop working while the agent runs. |
| **Multi-agent & autonomous LLM runtime** | **Any agent can drive Windows autonomously**: 12-tool native MCP stdio server (`2024-11-05`–`2025-11-25`, NDJSON + `Content-Length`), Antigravity plugin, Gemini CLI extension, native DeepSeek Harness (`dsh`) Cordis plugin, plus Codex & Claude configs. Supports `skydive_dock`, `skydive_launch_app`, `skydive_session`, `click-before-type`, `wait`, single-turn `verify_after` screenshots, and `--approval auto --background` alongside built-in **Gemini** & **DeepSeek** (`deepseek-flash`) Vision. | Often locked to one subscription, missing native Gemini CLI / Antigravity / DSH Cordis plugins, or lacking persistent session tracking and single-turn verification. |
| **Semantic & local-first grounding** | **Windows UI Automation (`0..1000` grid) + on-device Windows OCR** before sending pixels (`~126–195 ms` UIA snapshot measured locally). No screenshot upload in Local mode. | Vision-only screenshot loops cost more latency and tokens even for simple labeled buttons or text reads. |
| **Windows-native workflows** | **QQ / WeChat zero-content multi-instance & cross-desktop preflight** (no title/chat leak), minimized/tray window restore by exact PID, **native Excel & PowerPoint COM chart editing** (no macros or screenshots), and hover-pinned **“Click here”**. | Rarely handles WeChat/QQ tray recovery, cloaked virtual desktops, or native Office COM chart objects. |
| **Live takeover visibility & safety** | **Flashing jet-black AI virtual cursor** (white outline + pulsing halo + trail + click ripple, unmistakable vs. your white Windows cursor) + **5-state click-through window status frame** (`Observing` emerald / `Thinking` electric blue / `AI Background` cyan-teal / `Review` dashed amber / `AI Active` pulsing coral) across GUI & MCP. Global **Esc×2 emergency kill-switch** (latches until resumed), hard exclusion of terminals/password tools/clipboard paste (`ctrl+v`), and **instant yield on physical mouse or keyboard input**. | Background automation can inspect or click windows silently without a persistent AI cursor or a latched global Esc×2 kill-switch. |

## Connect Gemini, DeepSeek Harness (DSH) and other MCP agents

`OpenSkydive.Mcp.exe` exposes 12 native Windows tools (`skydive_status`, `skydive_session`, `skydive_dock`, `skydive_launch_app`, `skydive_preflight_chat`, `skydive_list_windows`, `skydive_list_apps`, `skydive_inspect_window`, `skydive_read_text`, `skydive_observe_window`, `skydive_guide_overlay`, `skydive_act`) over standard MCP stdio. Pass `--approval auto --background` for autonomous multi-step LLM execution that never steals your mouse or foreground focus (protected by the persistent flashing black AI cursor, global `Esc×2` kill-switch, and split-screen docking), or keep `--approval ask` for per-action confirmation.

### 1. Codex CLI (recommended zero-mouse background setup)
```powershell
# Print ready-to-paste Codex TOML with autonomous zero-mouse background mode:
.\OpenSkydive.Mcp.exe --print-config codex --approval auto --background
# Or preview / install across agents with one script:
.\scripts\install-agent.ps1 -Target codex -Approval auto -Background -DryRun
```

### 2. Antigravity & Gemini CLI
```powershell
# From the extracted ZIP folder (or after .\build.ps1):
.\scripts\install-agent.ps1 -Target antigravity -Approval auto -Background   # Installs plugin into ~/.gemini/config/plugins/openskydive-windows
.\scripts\install-agent.ps1 -Target gemini -Approval auto -Background        # Registers MCP server in ~/.gemini/settings.json
# Add -DryRun to preview without modifying files. Repo root also ships gemini-extension.json.
```

### 3. DeepSeek Harness (`dsh`) & Claude Code
```bash
# DeepSeek Harness (registers 12 openskydive_* tools with multimodal image output and optional background: true):
dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main
```
```powershell
# Print config for Claude Code or every supported client at once:
.\OpenSkydive.Mcp.exe --print-config claude --approval auto --background
.\OpenSkydive.Mcp.exe --print-config all --approval auto --background
```

[Full MCP tool table, background limits and safety boundaries](manual/windows.md#operate-from-gemini-deepseek-harness-dsh-codex-and-claude-mcp) · [Gemini CLI context guide](integrations/gemini-cli/GEMINI.md) · [Agent skill](skills/openskydive-windows/SKILL.md)

### Stop AI from fighting you for your mouse and screen

Tired of Codex or desktop agents hijacking your pointer and foreground editor? Start `OpenSkydive.Mcp.exe` with `--background` (or pass `mode: "background"` to `skydive_session` / `skydive_act`):

- **Split-screen AI lane (`skydive_dock`):** Call `skydive_dock(action="dock", zone="right", ratio=0.40)` — or pass `dock: "right", ratio: 0.40` directly on `skydive_launch_app` or `skydive_session` — to confine AI target windows to the right 40% (or `left`, `top_right`, `bottom_right`, `top_left`, `bottom_left`, `top`, `bottom`) via `SWP_NOACTIVATE` without stealing focus. Call `skydive_dock(action="restore_all")` when done to return every window to its original bounds.
- **Zero-mouse, zero-focus-steal dispatch:** Background `click`, `doubleclick`, `rightclick`, `type`, single-key `key`, `scroll`, and `office_chart` run via UI Automation semantic patterns (`Invoke`/`Toggle`/`SelectionItem`/`ExpandCollapse`/`Value`/`Scroll` with automatic actionable-ancestor promotion for inner WPF/UWP text nodes), Win32 `PostMessage`, and native Office COM — **never calling `SetCursorPos`, `SendInput`, or `SetForegroundWindow`**. Verified on Windows 11 against Calculator (`7×8=56`), Practice (dark mode + bar chart + legend), and Notepad typing even while covered behind your active window.
- **Honest Win32 boundaries:** Pointer `drag` and modifier shortcuts (`ctrl+...`, `shift+...`) honestly return `background_unsupported` with `stole_focus: false` unless you explicitly opt into foreground (`mode: "foreground"` or `allow_foreground_fallback: true`). Some UWP controls may briefly self-activate (OpenSkydive detects and restores your prior foreground window), and games/DirectInput apps may ignore posted messages.

### Know at a glance when AI is watching, working in background, or taking over

Whenever OpenSkydive — whether driven by voice/text in `OpenSkydive.exe` or by Gemini, DeepSeek Harness (`dsh`), Codex, or Claude via `OpenSkydive.Mcp.exe` — observes or operates a window (such as QQ, WeChat, Excel, or a browser), a **100% click-through visual HUD** appears over that window without stealing focus or blocking your input:

- **Flashing black AI virtual cursor** (`#0B0F17` jet-black arrow with crisp white border, pulsing ring, motion trail, click ripple, and `AI` tag) so you can instantly distinguish AI activity from your own white Windows mouse cursor — animating solely as a virtual overlay in background mode while your physical mouse stays untouched.
- **5-state target window status frame & pill**: **emerald** (`Observing · Read-only`) during UIA inspection, local OCR, or window capture; **cyan-teal** (`AI Background · Mouse & focus free · Esc×2 to stop`) during zero-mouse background sessions and actions; **electric blue** (`AI Autonomous · Thinking… · Press Esc twice to stop`) across foreground LLM thinking gaps; **dashed amber** (`Review required`) while awaiting approval; **pulsing coral** (`AI Active · Move mouse or Esc×2 to take over`) during foreground pointer/keyboard actions.
- **Global Esc×2 kill-switch & zero-content preflight**: Pressing `Esc` twice within 1 second immediately cancels in-flight actions, hides the black AI cursor, displays a brief confirmation pill, and latches `stopped_by_user` so an autonomous LLM cannot fight you for control. `OpenSkydive.Check.exe` and `skydive_preflight_chat` never wake windows or show overlays. Pass `--no-visual-hud` for headless automation.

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
