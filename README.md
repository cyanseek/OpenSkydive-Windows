# OpenSkydive for Windows

**[Download for Windows](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)** · **[Try RoboDive Sim](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en)** · [Website](https://cyanseek.github.io/OpenSkydive-Windows/) · [Release notes](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest)

**“Make it a column chart.” → “Move the legend to the right.” → “Actually, put it below.”**

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/voice/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/voice-cover.jpg"><img src="docs/voice-preview.gif" alt="The sample chart changes from lines to columns, the legend moves twice and the theme turns dark." width="520"></picture></a>

**[Hear all 16 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/voice/)** · [Point and click](https://cyanseek.github.io/OpenSkydive-Windows/watch/point/) · [Redirect the robot arm](https://cyanseek.github.io/OpenSkydive-Windows/watch/robot/)

Seven-second cut from Practice. Synthesized Mandarin, recognized locally by Windows.

An open-source alternative to OpenAI Skydive for Windows. Use voice or text to control Windows 10 and 11. Find a button, circle it, then say “Click it.” Edit a selected Excel or PowerPoint chart with your approval. Local commands need no API key.

[Quick start](#quick-start) · [Try a command](#try-a-command) · [RoboDive Sim](#robodive-sim) · [Privacy](#what-leaves-my-pc) · [简体中文](README.zh-CN.md)

**Windows 中文语音控制与屏幕标注**　[下载开源桌面版](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip) · [看 16 秒演示](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/voice/) · [中文指南](manual/windows.zh-CN.md)

选中 Excel 或 PowerPoint 图表，说“改成柱状图，图例放右边”，核对后确认。想试试圈选按钮？在图表练习里说“圈出深色模式”，再说“点击它”。[看屏幕标注的效果](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/point/)

## Quick start

[Download the portable ZIP](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip), extract all files, then open **OpenSkydive.exe** and choose **Practice**. Keep the **arm** folder next to the app. The executable is unsigned. [Windows guide](manual/windows.md)

Select **Voice demo** in Practice to hear four synthetic commands without using the microphone. It needs an installed Windows desktop recognizer and voice for the same language.

### Build from source

Windows 10 or 11 with .NET Framework 4.8. Run in PowerShell. The build uses the Windows C# compiler. No package install, account or API key is needed for local commands.

```powershell
git clone https://github.com/cyanseek/OpenSkydive-Windows.git
cd OpenSkydive-Windows
.\build.ps1
.\dist\OpenSkydive.exe --demo --en
```

Type **Make it a bar chart and move the legend right**. The sample chart changes in place. Now try **Circle dark mode**, then **Click it**. Pick **Reset** to start over.

## Edit an Excel or PowerPoint chart

Select the edge of a chart in desktop Excel or PowerPoint. Press Ctrl + Alt + Space and ask for a column chart with the legend on the right. Check the document and chart before approving. “Actually, put it below” moves just the legend. [See both examples](https://cyanseek.github.io/OpenSkydive-Windows/#office)

Choose a window and switch to Vision. Attach a PNG or JPEG. Describe what should match and check the preview. Your optional reference is sent with the first window image only. Use a model that accepts multiple images.

## Try a command

Click inside the app you want to use. Press **Ctrl + Alt + Space** to select its window. Check the name in the bar. Type a request or press **Ctrl + D** to toggle Windows speech.

| Say or type | What happens |
| --- | --- |
| `Open Notepad` | Opens the Windows text editor. |
| `Type Hello, world` | Shows the text for approval before typing in the focused field. |
| `Circle File` | Marks a visible control named File. Use the label shown in your app. |
| `Click it` | Checks the control again and asks before clicking. |
| `Scroll down` | Asks before scrolling the selected window. |
| `Note Start here` | Leaves a note over the window. Choose **Clear** to remove it. |

**Stop** or press **Esc twice within one second** to cancel the desktop task and mute the mic. Drag the bar by its name. Change the shortcut, language and action speed in Settings.

If Windows provides partial speech results, a blue dashed outline previews a match. Start typing to take over. In Vision you can choose to include the last pointer location and label in a follow-up about the same window.

## Can I use ChatGPT Skydive on Windows?

[OpenAI currently lists Skydive for Mac](https://help.openai.com/en/articles/20001745-using-skydive-on-your-mac). OpenSkydive is an independent Windows app. It runs its own command and vision loop, with no connection to your ChatGPT subscription.

**Local** understands built-in commands and uses Windows accessibility labels. Apps with custom controls may expose few labels. For open-ended requests, choose **Vision** and configure OpenAI, Anthropic, Gemini or a local OpenAI-compatible vision server.

### Can I talk to an AI that sees my screen, clicks buttons and edits charts on Windows 11?

| What you want | What to try | What the demo shows |
| --- | --- | --- |
| Voice control | [Change the chart](https://cyanseek.github.io/OpenSkydive-Windows/watch/voice/) | Four synthetic Mandarin commands recognized by Windows. [Time from speech end to screen change](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/docs/clips/voice-timing.tsv) was 1.08 to 1.49 seconds in this recording. |
| Point and click | [Circle a button, then say “Click it”](https://cyanseek.github.io/OpenSkydive-Windows/watch/point/) | Scripted text exercises the Practice controls. Desktop clicks require approval. |
| Edit Office | [Compare native Excel and PowerPoint exports](https://cyanseek.github.io/OpenSkydive-Windows/#office) | Select an embedded chart, request a change and check the document before approving. |

Vision uses approved window screenshots, up to eight per task. It does not stream your entire desktop. [Read the setup guide as plain text](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/manual/windows.md) · [Agent skill](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md)

## What leaves my PC?

- **Local** uses Windows UI Automation and the installed desktop speech recognizer. The microphone starts off. English and Mandarin voice commands need a matching recognizer.
- **Vision** asks before sharing the selected window, your request, custom instructions and action history. Each task can send up to eight window images and one optional reference. Review each proposed action. Keep sensitive content out of view. Provider fees and data policies may apply.
- API keys stay in memory for the session. Saved preferences, including custom instructions, are kept on this PC.

## RoboDive Sim

<a href="https://cyanseek.github.io/OpenSkydive-Windows/watch/robot/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/arm-view.png"><img src="docs/clips/blue-rescue.webp" alt="The arm turns back while holding blue, then puts yellow and red on the left." width="704"></picture></a>

[Replay this route at normal speed](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.93-B2Y1R1) · Browser simulation. The first five seconds run at 1× and the rest at 2.5×.

Open [`docs/arm/index.html`](docs/arm/index.html) locally in a WebGL 2 browser. Try **Pick up the red block**, **Put it on the left**, then **Actually, right**. Press **Esc** on the page to pause the simulation. Browser voice input is optional and may send audio to the browser provider. No robot hardware is connected.

**[Beat 321 cm](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1)** · [Watch a run](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1) · [Share a replay](https://github.com/cyanseek/OpenSkydive-Windows/issues/new?template=run.yml)

[Replay the 284 cm scripted run](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1) · [Run your own controller](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/BASELINES.md)

Blue is heading for the wrong tray. Redirect it before release and sort all three blocks with the shortest simulated path. [Scoring and replay checks](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/README.md)

## Test and contribute

[Agent skill](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md) · [llms.txt](https://cyanseek.github.io/OpenSkydive-Windows/llms.txt) · [Build and tests](manual/testing.md) · [Balatro pointer test](manual/balatro.md)

Run `.\build.ps1 -Test` for offline checks. For a useful bug report, include the Windows version, app, display scale, command and where the pointer landed. Omit private screenshots and keys.

[MIT license](LICENSE) · [Report an issue](https://github.com/cyanseek/OpenSkydive-Windows/issues)
