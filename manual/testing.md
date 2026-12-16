# Build and test on Windows

[Command guide](windows.md) · [中文使用指南](windows.zh-CN.md)

Run these commands in PowerShell from the repository root. The compiler and libraries come from .NET Framework 4.8. No NuGet restore is required. Build output goes to `dist` by default.

```powershell
.\build.ps1 -Test
.\build.ps1 -OfflineOnly -OutputDirectory .\dist\local
```

The first command builds `OpenSkydive.exe` and a separate console test host, then runs the command, validation, coordinate, XAML and chart checks. The second excludes the optional vision provider. Neither command sends requests to a provider or types into a desktop app.

## Interactive checks

These optional tests create visible windows. Use an unlocked Windows session. Keep other apps out of the way and avoid typing or moving the mouse. Focus changes and new input can cancel the test, just as they can cancel an approved action in the app.

| Command | What it exercises |
| --- | --- |
| `.\dist\Checks.exe --desktop` | Opens the chart, changes it, marks a control, follows up, stops a task and replaces another task. |
| `.\dist\Checks.exe --render .\dist\frames` | Runs the same flow and renders the app's own WPF visuals into PNG files. This does not capture the rest of the desktop. |
| `.\dist\Checks.exe --external` | Starts a second test process with an editor and button. Checks a window capture, approval refusal, cancellation, Unicode input, an actual mouse click and password-field rejection. |
| `.\dist\Checks.exe --speech` | Generates a synthetic phrase in memory and passes it through an installed English or Chinese Windows recognizer. Requires a matching voice. Does not test the physical microphone. |
| `.\dist\Checks.exe --model` | Runs a two-turn HTTP stub on the loopback interface. Checks that the practice image and history reach the stub and that an approved click changes the chart. Requires a normal build. No hosted model is called. |
| `.\dist\Checks.exe --arm` | Opens the bundled simulation with an isolated Chrome profile, targets its accessible command field and checks a blue block reaches the correct tray. Requires Chrome in Program Files, WebGL 2 and the source tree. The test prints the temporary profile path. |

The test host approves actions only in its own fixtures. The desktop executable does not expose test switches that approve requests.

## Source map

- [Program.cs](../src/Program.cs) manages the bar, settings, shortcut and voice controls.
- [Commands.cs](../src/Commands.cs) parses local commands and validates the set of permitted actions.
- [Session.cs](../src/Session.cs) handles task replacement, consent, input dispatch and the bounded image loop.
- [Native.cs](../src/Native.cs) implements window selection, UI Automation, image capture and Windows input.
- [Vision.cs](../src/Vision.cs) builds provider requests and normalizes responses.
- [Voice.cs](../src/Voice.cs) uses the local System.Speech recognizer.
- [Ink.cs](../src/Ink.cs) places a click-through guide over the target.
- [Practice.cs](../src/Practice.cs) drives the sample chart.

Review desktop changes with a disposable test document. Include the Windows build, scale, active application and expected versus observed behavior in a bug report. Exclude private content and API keys.
