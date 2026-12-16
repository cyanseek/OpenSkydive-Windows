# Windows command guide

[简体中文](windows.zh-CN.md) · [Project home](../README.md)

## Choose a window

1. Start `OpenSkydive.exe`. Type **Read Calculator text** and press Enter. OpenSkydive can restore a minimized window or start Calculator. Check the window before allowing a local read.
2. For another app press **Ctrl + O**. Pick a window or an installed app. To read it too, check **Read text after opening**. You can cancel the read after the window opens. [See both recordings and copy commands](https://cyanseek.github.io/OpenSkydive-Windows/apps/)
3. Type a command and press Enter. The **Examples** menu fills the box without running a command. **↑** in an empty box recalls the previous request.
4. When a review appears, check the destination, the proposed action and any highlighted point. Choose **Allow once** or **Cancel**. Give Windows a moment to return focus to the target.

For a sample chart, choose **Practice**. If your target is already in front, press **Ctrl + Alt + Space** to select it. Or click **Choose a window** in the bar and click inside the app within ten seconds. A normal click reaches the app, so choose a harmless spot. Check the window name. Drag the OpenSkydive name to move the bar away from the controls.

Press **Stop** to cancel a desktop task, mute the microphone and clear marks. **Esc** in the bar also stops it. Elsewhere, press **Esc twice within a second**. A completed click or text entry stays in the target app. To replace an unfinished request, submit a new one.

Settings let you pick a different shortcut, choose English or Chinese, change the pace of actions, and write instructions for Vision. The settings file is `%LOCALAPPDATA%\OpenSkydive\preferences.json`. Avoid including secrets in instructions.

## Open or restore an app

Press **Ctrl + O** or click **Apps**. Search by title, app name or PID. Select the exact window if several accounts or documents are open. **Other app** lets you choose a trusted local desktop program or a simple shortcut. Check its full path before allowing the launch. Text, speech and model replies cannot supply a program path.

For an exact process match, type `PID 1234` with the complete ID. This ignores titles that contain the number. If one process owns several windows, choose the right one. **Read text after opening** starts off each time. Approval to launch an app does not authorize a read. If you already asked to read text, the picker skips the checkbox.

- **Already selected**. Minimize the window and give a fresh command. The bar restores that window before locating the control. Moving to another window, changing the title or minimizing during a pending click can stop the request. A pointer reference needs a new point after restoration. If the original window has closed or its title has changed, **Read window text** offers a fresh selection filtered by program name. You choose the new window before the next approval.
- **In the tray**. Try `Open WeChat` or `Open QQ`. For a single supported hidden WeChat client, OpenSkydive asks its verified installation to show the same window. Some clients keep only a background service or a sign-in panel. Unlock the app yourself. The tool cannot bypass a login, look inside a closed conversation or switch accounts.
- **Closed**. Supported names include WeChat, QQ, Notepad, Calculator, Paint, Excel, PowerPoint, Word, Edge and Chrome. The app must already be installed. The launcher checks Windows system paths or an installed application and its signature. If a program opens through a launcher and hands off to a different process, select its window in **Apps**.

From the extracted directory in PowerShell, use one command. The last example uses a placeholder process ID. With `--pid`, a mismatch never starts a new instance.

```powershell
.\OpenSkydive.exe --apps
.\OpenSkydive.exe --app wechat
.\OpenSkydive.exe --app qq --pid 1234
```

### Find another installed desktop app

[Watch Character Map start and return its title in 11 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/installed/)

1. Enter **Read Character Map window text**. To choose the app without reading it, try **Open app Character Map** or **Restore the minimized Character Map window**. Use the name shown on this PC. Press **Ctrl + O** or say **Show apps** to search manually.
2. Pick a window by title and PID or choose an **Installed** entry. OpenSkydive looks for the same program path first. If it needs to start the app, check the full path and approve. Review it again if the app changes.
3. Reading text requires a separate approval for that window. The explicit read command above uses local OCR even when Vision is selected.

### Microsoft Store apps and Windows shortcuts

- **Windows app**. Try **Open Clock** or **Read Clock window text** with Windows Clock installed. Choose the registered entry. If its window is minimized, OpenSkydive can restore it. Otherwise check the name, Windows app ID and publisher before allowing a launch. A matching program may already be waiting for a dialog. Finish that dialog and try again.
- **Other app**. Choose a trusted local `.exe` or an ordinary Windows `.lnk` to a desktop app. If the program is closed, check the full executable path. OpenSkydive only reads the link’s target. It never runs the shortcut itself. Links with arguments, custom icons, network targets or multiple possible targets are excluded. If verification fails, check the destination in Windows.
- **Command line**. Try `OpenSkydive.exe --app "Clock" --read`. For a name outside the built-in list, this fills the search box. Choose the row yourself. Omit `--read` to switch without asking to capture anything. For a display-name search, leave out `--pid` and `--groups`.
- **Local speech**. Windows can use simple English or Chinese app names when you switch the mic on. The list and program paths stay on this PC. Type a name if Windows mishears it.

The app list includes some direct desktop programs and [registered Windows apps](https://cyanseek.github.io/OpenSkydive-Windows/windows/#store). Registration checks require Windows 10 version 1709 or later and a verifiable Store or system signature. App availability varies by installation. If the app requires arguments, uses a different launcher or has no usable window yet, open it manually and choose its window.

### Read visible text on this PC

[Watch a minimized chart come back in 9 seconds](https://cyanseek.github.io/OpenSkydive-Windows/watch/window/)

Try **Read Calculator text** even when Calculator is closed. For a client in the system tray, try **Read WeChat group names** or **Read QQ group names**. If several windows match, choose the right one. A launcher that opens another process may also require a selection.

With a specific instance, try `OpenSkydive.exe --app qq --pid 1234 --groups` and replace 1234 with its process ID. Use `--read` for all visible text or `--groups` for likely group names in QQ or WeChat. Both wait for your confirmation. A group search with no matches stays empty unless you turn off the filter.

To read the selected window, type **Read window text** in the bar. If nothing is selected, the window picker opens. Confirm the app and window title. Windows OCR reads one image of that window in memory, even in the offline build. It can include private messages. Filter lines locally or try **Read group names** to find possible labels. The filter relies on words and trailing counts. It can include message snippets and miss names. It does not open chats, scroll or export contacts.

Install a Windows OCR language if necessary. Some protected, hardware-rendered or custom windows return an empty image. Check numbers and names against the original. Close the result or press **Stop** to clear it.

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

In **Practice**, use a direct instruction such as `Make it a bar chart` or `Move the legend to the right`. You can also ask the app to mark a button. For example, `Ignore the line graph and just mark the bar chart` should leave the chart unchanged. Practice uses a limited command grammar. If the result is unexpected, choose **Reset** and try a shorter phrase. Desktop Office edits use a separate grammar and require approval.

## Point and speak with the mouse cursor

[Watch two buttons with the same name](https://cyanseek.github.io/OpenSkydive-Windows/watch/cursor/). The demo uses a test fixture. For a quick local example choose **Practice** and use the **Dark mode** button.

1. Select a window. Make sure the bar says **Local**. Press **Ctrl + D** to listen. Hover over a visible button and say **Click here**. Keep the pointer still until the mark appears. Recognition may leave a draft. Check it, point again and press Enter.
2. For typed input choose **Examples → Click here** or type the command. Leave the input field focused, move the mouse over the target and press Enter. Clicking the send arrow would move the pointer to the bar.
3. Check the app, button name and marker. Move to **Allow once** and approve. **Cancel**, **Stop** or a draft edit cancels the pending request. Repeating the command needs a fresh approval.

This command uses Windows UI Automation and takes no screenshot. It binds at final recognition or Enter. It needs a named, enabled button in the selected window. The app rechecks its runtime identity, label, bounds and availability before input. A different button with the same label cannot be substituted by a name search. Canvas pixels, unavailable controls and some custom apps cannot be targeted. Applications can reuse controls or change after a check. Always review the destination and the consequences.

Use **Click it** to refer to an earlier named mark. Use **Click here** to refer to the current pointer position. To share a screenshot, use Vision separately.

## PowerPoint and Excel charts

Try an editable [Excel workbook](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.xlsx) or [PowerPoint slide](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.pptx), or [compare the original and edited charts](https://cyanseek.github.io/OpenSkydive-Windows/office/).

Use a copy of the sample. The [one-page command sheet (PDF)](https://cyanseek.github.io/OpenSkydive-Windows/samples/commands.pdf) includes the shortcuts and exact phrases.

In **Local** mode, click the edge of one editable native chart in a slide or an embedded chart in an Excel worksheet. With that window active press **Ctrl + Alt + Space**. The bar offers chart commands in **Examples**. This feature uses the installed Windows desktop app. No model, screenshot, add-in or macro is needed.

1. Say or type **Make it a column chart and move the legend to the right**. Check the document, slide or sheet, chart and proposed changes, then choose **Allow once**.
2. Keep the chart selected. Say **Actually, put it below**. Approve the new legend position. If the first change was still pending, the new request replaces it and only the new proposal can run.
3. Try **Switch to line chart** or **Make it a bar chart**. Columns are vertical and bars are horizontal. A position request for a hidden legend also proposes showing it.

Cancel, stop or switch to another window to discard a pending approval. Changing the selection, document, chart type or legend position invalidates the corresponding proposal. If the bar cannot identify your chart, select the chart border and invoke the shortcut again. Pictures of charts, whole chart sheets, protected documents and browser editors are outside this command set.

OpenSkydive does not save the document. Office AutoSave, add-ins or events may still affect a live file. Try a disposable copy first. Check the result before continuing, especially after an interruption. A change that Office has already applied stays in the file.

## Voice and text

Click the microphone or press **Ctrl + D** in the bar. Settings lists the available Windows desktop recognizer for the chosen language. A green language indicator stays visible while the mic is on.

Try this sequence without touching the keyboard. Pause briefly between requests.

1. **Open demo.** The practice window opens and the microphone stays on.
2. **Make it a bar chart.** If Windows supplies a partial transcript, a dashed blue outline can show which control matches while you speak. It does not click, type, launch apps or send screenshots.
3. **Move the legend to the right.** Then change your mind with **Actually, put it below.**
4. **Circle dark mode.** The solid green ring shows the confirmed match. Say **Click it** to apply the change.
5. **Stop listening.** The microphone turns off.

The temporary preview works with practice controls and exact accessible names in Local mode. It depends on the installed recognizer and the app. Turn it off in Settings if you prefer. High-confidence local commands run only after final recognition. External inputs still need approval. If you correct a pending `Type Tuesday` with `Actually, Wednesday`, review the replacement before approving. Stop phrases can interrupt during recognition.

Typing takes over and mutes voice. With a draft already present, turning the mic back on appends a transcript for review. An uncertain transcript or a Vision request also waits for Enter. No spoken response can approve a desktop action.

If the desktop recognizer is missing, continue typing or use Windows voice typing with **Win + H** in the input box. Windows voice typing has separate settings and may use a cloud service. The browser simulator also has its own optional voice service.

## Vision

Click **Local** to configure a provider, or open **Settings → Vision settings**. Pick a provider, enter an image-capable model ID and supply a key for hosted APIs. For a local service, select **Local**, enter the model ID and choose its port. The endpoint must accept OpenAI-compatible image requests at `http://127.0.0.1:<port>/v1/chat/completions`. Check that the service is trusted and where it routes data.

### Ask about one screen region

[Watch the selection and the pointer](https://cyanseek.github.io/OpenSkydive-Windows/watch/region/). In the built-in Practice window, try “Show me the legend.”

1. Select a window with **Ctrl + Alt + Space**. Switch to **Vision** and configure a model. With the bar focused, press **Ctrl + R** or choose **Region**. The program takes a still image of that window in memory for a local preview.
2. Drag in either direction. The minimum size is 8 × 8 original pixels. Redraw to adjust, press **Esc** to cancel or choose **Use region**. Hover over the thumbnail to enlarge it.
3. Type or press **Ctrl + D** to speak. Check the transcript. Press Enter to see the question, crop, dimensions and destination. Choose **Allow once** to send one PNG and the question. The app omits the rest of the window, any reference, audio, custom instructions and previous steps. Visible text inside the crop is shared. Check the provider’s fees and data policy first.
4. The response can answer, ask for clarification or point to a location. To request a single click, begin with **Click** and name a visible button. The app checks the area again and asks separately before clicking. It checks the pixels again after approval. Animations, hover changes, moving the window or switching focus can interrupt this step.

Each selection covers one request. Stop, decline, changing windows or switching modes clears the attachment. Select a new region to try again. There is no automatic retry with a full-window image. A later request without a selection uses the regular window review. An approved upload cannot be recalled. The crop is taken before resizing, with a maximum output dimension of 1440 pixels. For blank or oversized previews, try a smaller, visible window.

### Use the whole window

Try a non-sensitive request such as “Where can I change the chart type?” With your approval OpenSkydive sends the selected window, request, custom instructions and prior actions from this task to the displayed service. It takes one still image per step, up to eight. Each desktop input needs a separate approval. Vision can return a label, mark a point, request a click, double-click, right-click, drag, scroll, key or one line of text, or ask a question.

Treat every proposed action as a suggestion. Pages and documents can contain misleading instructions. Keep private text, passwords, messages and payment details out of the target window. A screenshot can include visible sensitive content even if a password control refuses typing. Switching windows or using the mouse or keyboard during a prediction cancels the pending request. Cancellation cannot recall data already sent. Hosted providers may charge for requests. Keys are session-only. To disconnect, open **Vision settings → Disconnect**. To switch back to local commands, click **Vision**.

### Ask a follow-up about the whole window

Ask “Where is dark mode?” If the model points to or circles a control, try “Turn it on”. The next sharing prompt shows **Include previous guide** with the short label and position. It starts checked for direct references such as “Click it”. You can uncheck it or cancel. Only after you approve can that reference accompany the first new image. The previous screenshot and question stay out of the request. Check the new proposed action separately before approving it.

Only the latest guide is held in memory. Clear the mark, stop, decline sharing, switch windows or models, disconnect, or change the target title or bounds to discard it.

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


## Try a voice demo without a microphone

In Practice, **Voice demo** resets the sample chart and sends synthesized audio to the local Windows speech recognizer. A matching desktop voice and recognizer are required. Only the four practice phrases are accepted. Stop cancels playback. The green audio meter follows reported levels. Interim transcripts may change. [Watch the recorded example](https://cyanseek.github.io/OpenSkydive-Windows/#demo)

## Can I give it an example image?

Choose a window and switch to Vision. Attach a PNG or JPEG. Describe what should match and check the preview. Your optional reference is sent with the first window image only. Use a model that accepts multiple images.

Use a single local PNG or JPEG of at most 16 MB and 24 megapixels. A new PNG is rendered at up to 1440 pixels on its longest side. Some high-detail images can exceed the compressed limit. Visible content remains visible. File paths and original metadata are omitted. Stop, decline, changing window or switching mode drops the reference. Attach it again to include it in another request.
