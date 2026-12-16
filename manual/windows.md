# Windows command guide

[简体中文](windows.zh-CN.md) · [Project home](../README.md)

## Choose a window

1. Start `OpenSkydive.exe`. Click **Practice** for a sample chart or click inside another application.
2. With the intended application in front, press **Ctrl + Alt + Space**. Check the window name at the top. Drag the OpenSkydive name to move the bar away from the controls.
3. Type a command and press Enter. The **Examples** menu fills the box without running a command. **↑** in an empty box recalls the previous request.
4. When a review appears, check the destination, the proposed action and any highlighted point. Choose **Allow once** or **Cancel**. Give Windows a moment to return focus to the target.

Press **Stop** to cancel a desktop task, mute the microphone and clear marks. **Esc** in the bar also stops it. Elsewhere, press **Esc twice within a second**. A completed click or text entry stays in the target app. To replace an unfinished request, submit a new one.

Settings let you pick a different shortcut, choose English or Chinese, change the pace of actions, and write instructions for Vision. The settings file is `%LOCALAPPDATA%\OpenSkydive\preferences.json`. Avoid including secrets in instructions.

## Local commands

Use the exact wording visible in the target app for a control name. A language setting changes the bar and speech recognizer. It does not translate another app’s controls.

| Task | Example | What to expect |
| --- | --- | --- |
| Launch a built-in app | `Open Notepad`, `Open Paint`, `Open Calculator` | Opens the listed application. If the bar still shows the previous app, select the new one with the shortcut. |
| Find a control | `Point to File` or `Circle File` | Matches an accessible label in the selected window. The marker lets clicks pass through. |
| Use a control | `Click File` or `Click it` after a mark | Waits for approval and checks the control again. |
| Add a note | `Note Start here` | Displays a note over the selected window. Use `Clear` to remove it. |
| Enter text | `Type Hello, world` | Sends one line to a focused, accessible text field after approval. Click inside the intended field before invoking the bar. |
| Navigate | `Scroll down`, `Scroll up`, `Press tab` | Requests approval. Scrolling targets the middle of the window. |
| Practice | `Open demo` then `Title it Weekly sales` | Changes the built-in sample chart. Try `Make it a bar chart`, `Move the legend right`, `Turn on dark mode`, `Reset`. |

Supported keys are `enter`, `tab`, `escape`, `backspace`, `up`, `down`, `left`, `right`, `home`, `end`, `ctrl+a` and `ctrl+z`. OpenSkydive may decline inputs to terminals, password fields, elevated apps and controls that Windows cannot identify. Confirmations do not guarantee that a command is safe. Check the content yourself, especially before pressing Enter.

## Voice and text

Click the microphone or press **Ctrl + D** in the bar. Local voice uses a matching Windows desktop speech recognizer. Try **Open demo**, then **Make it a bar chart**. While the mic is on, the status line shows the developing transcript. High-confidence local commands run after recognition. Otherwise, edit the transcript and press Enter. In Vision, check the transcript before submitting. Click the mic again to mute.

If the desktop recognizer is missing, continue typing or use Windows voice typing with **Win + H** in the input box. Windows voice typing has separate settings and may use a cloud service. The browser simulator also has its own optional voice service.

## Vision

Click **Local** to configure a provider, or open **Settings → Vision settings**. Pick a provider, enter an image-capable model ID and supply a key for hosted APIs. For a local service, select **Local**, enter the model ID and choose its port. The endpoint must accept OpenAI-compatible image requests at `http://127.0.0.1:<port>/v1/chat/completions`. Check that the service is trusted and where it routes data.

Try a non-sensitive request such as “Where can I change the chart type?” With your approval OpenSkydive sends the selected window, request, custom instructions and prior actions from this task to the displayed service. It takes one still image per step, up to eight. Each desktop input needs a separate approval. Vision can return a label, mark a point, request a click, double-click, right-click, drag, scroll, key or one line of text, or ask a question.

Treat every proposed action as a suggestion. Pages and documents can contain misleading instructions. Keep private text, passwords, messages and payment details out of the target window. A screenshot can include visible sensitive content even if a password control refuses typing. Hosted providers may charge for requests. Keys are session-only. To disconnect, open **Vision settings → Disconnect**. To switch back to local commands, click **Vision**.

## RoboDive Sim

The **RoboDive Sim** button opens the bundled [Arm Desk page](../docs/arm/index.html). Keep the `arm` folder next to the portable executable. In a source build the application also checks `../docs/arm` relative to the executable.

1. Open the page in a WebGL 2 browser and click its command field.
2. Press the desktop shortcut. Check that the selected window starts with **Arm Desk**.
3. Try `Arm move blue to the right`. Approve to send the command to the simulator. A successful placement changes the score.
4. To pause a running simulation, press **Esc on the page** or click its **Stop** button. The desktop Stop button cancels desktop input. A movement already submitted runs inside the simulator.

If the browser hides its accessibility tree, enter the command directly on the page. Press **/** to select the previous command. No physical robot is connected.

## Troubleshooting

- **Wrong window or app changed** — Focus the intended window and press the shortcut again. For text, select the field first.
- **Control covered** — Drag the bar elsewhere. Keep the target visible and avoid moving the mouse while an approved click executes.
- **No match** — Check the accessible label, bring the control into view or choose Vision. A custom-drawn interface may expose few controls.
- **Wrong click position** — Stop the task. Try the primary display at its normal scale and report display scaling and the app version. Mixed-DPI layouts need additional testing.
- **No image** — Some protected or hardware-rendered surfaces cannot be captured by Windows. Use local labels when available.
- **Shortcut already used** — Open Settings and select a different shortcut. Closing OpenSkydive releases the binding.

[Build and integration tests](testing.md)
