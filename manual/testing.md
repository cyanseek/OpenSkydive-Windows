# Build and test on Windows

[Command guide](windows.md) · [中文使用指南](windows.zh-CN.md)

Run these commands in PowerShell from the repository root. The compiler and libraries come from .NET Framework 4.8. No NuGet restore is required. Build output goes to `dist` by default.

```powershell
.\build.ps1 -Test
.\build.ps1 -OfflineOnly -OutputDirectory .\dist\local
```

The first command builds `OpenSkydive.exe` and a separate console test host, then runs the command, validation, coordinate, XAML and chart checks. The second excludes the optional vision provider. Neither command sends requests to a provider or types into a desktop app.

The Practice checks distinguish pointing, discussion, refusals and explicit edits. The desktop test also sends a final transcript about a meeting and a typed refusal to the sample chart. Both must leave the line chart unchanged. These are deterministic regression checks. The separate Office parser and desktop approval path have their own tests.

## Test the MCP server and DeepSeek Harness plugin

Run `.\build.ps1 -TestMcp` to build `OpenSkydive.Mcp.exe` and run 65 offline JSON-RPC protocol, framing, schema, zero-mouse background / split-screen ghost docking (`skydive_dock`), live progress & dual-opacity, autonomous session/launch/verify_after, 5-state visual HUD capability, clipboard-isolation, validation and `--print-config` checks via `McpTests.exe`. Run `node --test integrations/dsh-plugin/test/plugin.test.mjs` to test the DeepSeek Harness Cordis plugin (12 tools over mocked MCP server on all platforms, plus live Windows stdio E2E checks against `dist\OpenSkydive.Mcp.exe` when present). Run `.\scripts\install-agent.ps1 -Target all -Approval auto -Background -HudOpacity 0.65 -DryRun` to verify Antigravity, Gemini CLI, DSH, Codex and Claude configuration generation without modifying user settings.

## Test the console helper in isolation

In this source build, `.\build.ps1 -TestPreflight` compiles the console helper and runs its synthetic metadata tests only. The test binary omits the Windows adapter. No windows, accounts or client installations are required. The regular `-Test` build runs these checks too. The helper has no fixture or approval switch. See the [JSON and exit codes](windows.md#check-qq-or-wechat-without-opening-a-window).

## Interactive checks

These optional tests create visible windows. Use an unlocked Windows session. Keep other apps out of the way and avoid typing or moving the mouse. Focus changes and new input can cancel the test, just as they can cancel an approved action in the app.

| Command | What it exercises |
| --- | --- |
| `.\dist\Checks.exe --windows` | Minimizes and hides an owned WPF window with a same-title sibling. Checks exact targeting, rejecting stale approvals, title changes and closure. |
| `.\dist\Checks.exe --apps` | Creates a separate test app and restores it by PID through the local window list. Cancels the OCR prompt. Existing window titles are visible in the picker. |
| `.\dist\Checks.exe --apps --ocr --zh` | Also reads an owned test form with an installed Windows OCR language, filters text and clears the view. Omit `--zh` for English. |
| `.\dist\Checks.exe --desktop` | Opens the chart, changes it, marks a control, follows up, stops a task and replaces another task. |
| `.\dist\Checks.exe --render .\dist\frames` | Runs the same flow and renders the app's own WPF visuals into PNG files. This does not capture the rest of the desktop. |
| `.\dist\Checks.exe --cursor` | Points to one of two identically named buttons. It tests keyboard input, consent, controls that disappear or move, a late approval and a single real click. It also clicks a button in a separate WinForms process and checks Practice. Use `--cursor --zh` for Mandarin. A missing voice or recognizer is reported and the test uses Enter. Both the normal and offline builds support this check. |
| `.\dist\Checks.exe --external` | Starts a second test process with an editor and button. Checks a window capture, approval refusal, cancellation, Unicode input, an actual mouse click and password-field rejection. |
| `.\dist\Checks.exe --speech` | Generates a synthetic phrase in memory and passes it through an installed English or Chinese Windows recognizer. Requires a matching voice. Does not test the physical microphone. |
| `.\dist\Checks.exe --listen` | Streams a synthesized six-utterance practice session to Windows speech at approximately microphone pace. Checks successive chart changes, guidance, a follow-up and mute. It reports partial transcripts and whether a transient hint appeared. Recognition varies by language pack and voice. |
| `.\dist\Checks.exe --model` | Runs a two-turn HTTP stub on the loopback interface. Checks that the practice image and history reach the stub and that an approved click changes the chart. Requires a normal build. No hosted model is called. |
| `.\dist\Checks.exe --arm` | Opens the bundled simulation with an isolated Chrome profile, targets its accessible command field and checks a blue block reaches the correct tray. Requires Chrome in Program Files, WebGL 2 and the source tree. The test prints the temporary profile path. |

The test host approves actions only in its own fixtures. The desktop executable does not expose test switches that approve requests.

### Reproduce the cursor example

Run `.\dist\Checks.exe --cursor --zh --cursor-export .\dist\cursor-zh` for Mandarin, or omit `--zh` and use another destination for English. Use a fresh output folder. All windows are test fixtures. The optional export renders just the WPF controls and the recorded cursor position on them. If speech is available, it also writes the synthetic test phrase. No microphone or desktop recording is used.

The [English clip](https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/) uses Enter. In the [Mandarin clip](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/), Windows recognized the synthesized command. The test driver moves the mouse over the other button, then clicks Allow once. It checks the two click counters independently. The clips cut between test frames and show a sample of the captured movement. Timing is edited. No private document is opened.

## Optional desktop Office checks

Run each test separately. The Office fixtures require the corresponding desktop app. They skip work with an error if either PowerPoint or Excel is already running. They create a new unsaved document with two charts, verify cancellation, changes of selection and document, a compound edit and a follow-up, then close their own temporary documents. Wait for Office to exit before starting the next fixture.

```powershell
.\dist\Checks.exe --office-speech
.\dist\Checks.exe --excel --office-export .\dist\charts
.\dist\Checks.exe --powerpoint --office-export .\dist\charts
```

The speech test passes three synthesized commands through Windows recognition in memory. The Office tests separately inject a final transcript and require a fresh approval. Omit `--office-export` for a run without files. When supplied, the path receives native Office PNG exports of the sample chart or slide before the change, with the legend at right and with it below. Existing files are left alone.

## Source map

- [Program.cs](../src/Program.cs) manages the bar, settings, shortcut and voice controls.
- [Commands.cs](../src/Commands.cs) parses local commands and validates the set of permitted actions.
- [Session.cs](../src/Session.cs) handles task replacement, consent, input dispatch and the bounded image loop.
- [Native.cs](../src/Native.cs) implements window selection, UI Automation, image capture and Windows input.
- [CursorButton.cs](../src/CursorButton.cs) checks the selected window and the identity of the named button at the pointer.
- [Vision.cs](../src/Vision.cs) builds provider requests and normalizes responses.
- [Voice.cs](../src/Voice.cs) uses the local System.Speech recognizer.
- [SpeechFlow.cs](../src/SpeechFlow.cs) separates temporary, read-only preview labels from final commands.
- [WindowPicker.cs](../src/WindowPicker.cs) lets the user select a window with a deliberate click.
- [Ink.cs](../src/Ink.cs) places a click-through guide over the target.
- [AgentOverlay.cs](../src/AgentOverlay.cs) renders the click-through 5-state target-window status frame (`Observing` / `Background` / `Thinking` / `Review` / `AI Active`) and flashing jet-black AI virtual cursor with click ripples across both GUI and MCP.
- [BackgroundInput.cs](../src/BackgroundInput.cs) and [WindowDock.cs](../src/WindowDock.cs) implement zero-mouse, zero-focus-steal UIA-pattern + Win32 `PostMessage` dispatch and non-activating split-screen AI lane docking (`skydive_dock`) with saved-bounds restore.
- [Practice.cs](../src/Practice.cs) drives the sample chart.
- [ChartRequest.cs](../src/ChartRequest.cs) recognizes English and Chinese chart commands.
- [OfficeFlow.cs](../src/OfficeFlow.cs) previews the change, waits for approval and checks focus.
- [OfficeChart.cs](../src/OfficeChart.cs) uses [the Windows native object model](https://learn.microsoft.com/en-us/windows/win32/api/oleacc/nf-oleacc-accessibleobjectfromwindow) to access the selected window. It checks the [active Excel chart](https://learn.microsoft.com/en-us/office/vba/api/excel.application.activechart) or [PowerPoint chart shape](https://learn.microsoft.com/en-us/office/vba/api/powerpoint.shape.haschart) again before applying a change.
- [McpProtocol.cs](../mcp/McpProtocol.cs), [WindowsBackend.cs](../mcp/WindowsBackend.cs), and [McpProgram.cs](../mcp/McpProgram.cs) build `OpenSkydive.Mcp.exe`, the zero-dependency Windows MCP stdio server for Gemini CLI, Antigravity, DeepSeek Harness, Codex and Claude.
- [integrations/dsh-plugin](../integrations/dsh-plugin/src/plugin.mjs) bridges DeepSeek Harness (`dsh`) Cordis plugins to `OpenSkydive.Mcp.exe` with multimodal image rendering and abort propagation.
- [scripts/install-agent.ps1](../scripts/install-agent.ps1) installs or prints MCP/plugin configuration for Antigravity, Gemini CLI, DSH, Codex and Claude.

Review desktop changes with a disposable test document. Include the Windows build, scale, active application and expected versus observed behavior in a bug report. Exclude private content and API keys.

## Package a committed revision

From a Git checkout, run `.\package.ps1` in PowerShell with Git and Node.js 18 or newer on PATH. This exports HEAD, builds and tests the exported sources, bundles the arm simulator, and verifies every file after extraction. Use `-Revision v0.2.0` to select a tag or `-OutputDirectory .\dist\package2` for a new destination. Choose a fresh directory each time. Compiler timestamps can change the binary hash between builds.

The provider tests check four request formats, response parsing and input limits offline. The loopback test uses synthetic provider responses and real clicks in the test fixture, including an optional reference to the preceding visual guide. These checks do not validate a paid API or the microphone.

## Speech, typing and images

Build with `.\build.ps1 -Test` on Windows and run the checks separately. The desktop tests need an idle, unlocked session. They use generated speech and the built-in practice window. No personal apps or microphone are needed.

```powershell
.\dist\Checks.exe --voice-demo
.\dist\Checks.exe --multimodal
.\dist\Checks.exe --reference
.\dist\Checks.exe --region
.\dist\Checks.exe --region --zh
```

- `--voice-demo` runs the in-app sample, including Stop during synthesis and playback. The harness turns speaker playback off. This check works in the offline build too.
- `--multimodal` requires a desktop voice and recognizer for the same supported language. It checks synthetic dictation, WPF input, intervening edits, task cancellation and the actual PNG colors over loopback. Each available language runs. If neither is available the test fails.
- `--reference` checks removal, decline, retry, Stop and a two-frame request. Only the initial request can carry a reference. The normal build checks provider payloads, image orientation, transparent pixels and metadata removal without credentials.

- `--region` moves the real mouse only over the test picker and Practice button. It checks local cancellation, destination changes, byte-for-byte PNG delivery, pointer placement, disallowed actions, separate click approval and a change between approvals. Use `--zh` to test Mandarin. It uses a synthetic voice and matching Windows recognizer when available, otherwise it reports the skip and tests typing. To export only the in-process test visuals, add `--region-export .\frames` and use a separate output directory for each language.
- The [English](https://cyanseek.github.io/OpenSkydive-Windows/watch/region/) and [Mandarin](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/region/) examples replay two fixed pointer responses. Gemini was separately given each [English crop](https://cyanseek.github.io/OpenSkydive-Windows/clips/region.en-crop.png) or [Chinese crop](https://cyanseek.github.io/OpenSkydive-Windows/clips/region.zh-crop.png) and asked to locate the center of the legend and read its labels. The test checks where the resulting WPF marker falls on the original chart. This does not measure model accuracy, online latency or a live API connection.

The loopback replies are scripted. These tests measure data flow and actions. For the [recorded example](https://cyanseek.github.io/OpenSkydive-Windows/voice.mp4), Mandarin speech synthesis drove the WPF practice chart through Windows speech recognition in real time. The two Office examples use separate unsaved desktop documents.
