# OpenSkydive for Windows

[![CI](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml/badge.svg)](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml)
[![Release](https://img.shields.io/github/v/release/cyanseek/OpenSkydive-Windows)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest)
[![Platform: Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%204.8)-0078D4)](#快速开始)
[![MCP: Gemini · DSH · Codex · Claude](https://img.shields.io/badge/MCP-Gemini%20%C2%B7%20DSH%20%C2%B7%20Codex%20%C2%B7%20Claude-6E56CF)](#30-秒接入-geminideepseek-harness-dsh-与其他-mcp-智能体)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[下载免安装 ZIP (v0.13.0 · 3.2 MB)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)** · [看 Gemini 后台实操视频（13 秒高清）](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/gemini/) · [后台不抢鼠标 & 透明进度 HUD](#不再和-codex--ai-抢鼠标抢画面后台零鼠标运行--分屏隔离--双透明度进度条) · [接入 Codex / Gemini / DSH / MCP](#30-秒接入-geminideepseek-harness-dsh-与其他-mcp-智能体) · [核心优势](#为什么选择-openskydive-for-windows) · [快速开始](#快速开始) · [直接看五种操作](https://cyanseek.github.io/OpenSkydive-Windows/zh/?demo=cursor) · [English](README.md)

**让 Gemini（Antigravity / Gemini CLI）、DeepSeek（DeepSeek Harness `dsh` / `deepseek-flash`）、Codex、Claude Code——或你的中文语音——直接安全操作 Windows 电脑，零 Python / Node.js 运行时依赖。**

OpenSkydive for Windows 是基于 Windows 原生 `.NET Framework 4.8` 独立开发的开源 OpenAI Skydive 替代工具。解压一份约 3.2 MB 的便携压缩包，即可同时获得桌面语音/文字助手（`OpenSkydive.exe`）、零依赖 Windows MCP stdio 服务（`OpenSkydive.Mcp.exe`）、QQ/微信零内容多开预检工具（`OpenSkydive.Check.exe`），以及开箱即用的 Antigravity、Gemini CLI 与 DeepSeek Harness (`dsh`) 插件。

## 实录演示：Gemini 后台零鼠标操作 Windows（68% 幽灵分屏 + 进度 HUD）

> **发给 Gemini 的指令：** *“把图表练习放到右侧 AI 专属区，后台切深色模式、柱状图和右侧图例，再用 68% 半透明记事本写入总结——全程不要抢我的鼠标和焦点。”*

<a href="https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/gemini/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/gemini.zh-cover.jpg"><img src="docs/clips/gemini.zh.gif" alt="Gemini CLI 在右侧 44% AI 专属通道后台操作图表练习与 68% 幽灵半透明记事本，用户的白色鼠标全程留在左侧代码区未被抢占。" width="760"></picture></a>

**[观看 13 秒高清完整视频（含分步时间轴）↗](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/gemini/)** · [英文实录版（14 秒高清）↗](https://cyanseek.github.io/OpenSkydive-Windows/watch/gemini/)

**延续并超越 Mac 版 Skydive 的操作体验逻辑：**
- **白色鼠标归你，黑色 AI 光标归 Gemini**：你在左侧正常写代码（`抢鼠标 0 px` · `抢焦点 0 次`），Gemini 在右侧 44% 专属通道自主驱动真实 Windows 窗口，一眼分清谁在操作哪里。
- **零截图 UIA 定位 + 68% 幽灵半透明 + 本机 OCR**：真实 `OpenSkydive.Mcp.exe` 仅用 `168 ms` 通过 UIA 命中 30 个控件（`uia_invoke` 零截图），再通过 `win32_post_char` 在 68% 半透明记事本后台写入中文总结（背后柱状图依然清晰可见），并用本机 Windows OCR 复核 `169 字`（零云端截屏）。
- **防闪动毛玻璃进度 HUD & 严格隐私隔离**：进度条实时推进 `1/5 -> 5/5 · 100%`，结束自动弹出翠绿完成轻提示，双按 `Esc` 随时急停。演示全程基于 Win32 `PrintWindow` 内存隔离合成，零个人桌面与任务栏像素泄露。

## 为什么选择 OpenSkydive for Windows？

| 维度 | OpenSkydive for Windows (v0.13.0) | 常见 Python / Electron / macOS 优先的 Skydive 替代方案 |
| --- | --- | --- |
| **零运行时与体量** | **约 3.2 MB 便携 ZIP**，直接用 Windows 自带 `.NET 4.8` 编译器（`csc.exe`）构建。运行 `OpenSkydive.exe`、`OpenSkydive.Mcp.exe`、`OpenSkydive.Check.exe` **不依赖 Python、Node.js 或 Electron**。 | 通常需要配置 Python 虚拟环境、下载数百 MB 运行时，或以 macOS Swift 为主、Windows 为次级适配。 |
| **后台零鼠标模式 & 半透明分屏 AI 区** | **彻底解决 Codex / AI 和你抢鼠标、抢画面**：加 `--background`（或 `mode="background"`），通过 UIA 语义模式、Win32 `PostMessage` 与原生 Office COM 操作目标窗口，**全程不移动物理鼠标、不抢前台焦点**；搭配 `skydive_dock` 右侧分屏 + **半透明幽灵窗 `window_opacity`（`0.25..1.0`）**，前台操作前支持 `user_idle_ms` / `min_idle_ms` / `wait_idle` 礼让守卫。 | 绝大多数桌面代理每次点击都要接管系统物理鼠标并把窗口切到前台，运行期间人几乎无法同时工作。 |
| **高频实战优化的 MCP 运行时** | **12 个原生 MCP 工具**：支持 **`action="batch"` 单次原子批量执行**（一次最多 12 步，省去多轮推理往返）、**无剪贴板多行长文输入**（最高 8192 字、`shift_enter` 换行、`clear_first`、`submit`，原生兼容 Chrome/Electron/React 富文本编辑器）、**自动发现 `#32770` 文件/目录选择对话框**，以及**硬限时 UIA 防 60 秒卡死**。 | 每次点击要等一轮 LLM 往返、在 Chrome 自定义输入框报错、看不见系统文件弹窗，或在 Electron 窗口 UIA 遍历时卡死。 |
| **OCR 词级坐标直点 + 网格标尺截屏** | **UIA（支持 `automation_id` 与 Edit/Button 同名消歧）+ 本机 Windows OCR 直接返回 `0..1000` 坐标框（`items[]`）**：在 Chrome/QQ/微信/Electron 中可直接传 **`ocr_text`** 按文字精准点击（~220 ms 零截屏上传）；看图时可开 **`grid: true` 坐标网格**与原生分辨率 **`region` 局部放大**，一次命中不靠盲猜。 | 纯视觉截图循环肉眼估坐标容易点偏，面对右键菜单或小按钮需要反复试错。 |
| **真实 Windows 高频工作流** | **QQ / 微信零内容多开与跨虚拟桌面预检**（不读标题与聊天）、按精确 PID 恢复最小化/托盘窗口、**Excel 与 PowerPoint 原生 COM 图表直编**（无需宏和截图）、鼠标悬停锁定 **“点击这里”**。 | 很少针对微信/QQ 托盘恢复、跨桌面遮蔽窗口或原生 Office COM 图表对象做工程适配。 |
| **防闪动实时进度条 HUD & 双重透明度** | **丝滑呼吸的黑色 AI 虚拟光标** + **五态毛玻璃进度状态框**（内置 **`2/4 · 50% · 00:01` 实时进度条 + 耗时计时**、可调 **`hud_opacity`（`0.15..1.0`）**、**鼠标靠近自动淡化避让**、结束时绿色 **`✓ 已完成` 轻提示**）。内置全局双按 `Esc` 急停锁、拦截终端/密码框/剪贴板粘贴（`ctrl+v`），绝不反向拉扯焦点。 | 后台代理要么静默运行看不到进度，要么频闪边框或打断用户正在操作的前台窗口。 |

## 30 秒接入 Gemini、DeepSeek Harness (DSH) 与其他 MCP 智能体

`OpenSkydive.Mcp.exe` 通过标准 MCP stdio 对外暴露 12 个原生 Windows 工具：`skydive_status`、`skydive_session`、`skydive_dock`、`skydive_launch_app`、`skydive_preflight_chat`、`skydive_list_windows`、`skydive_list_apps`、`skydive_inspect_window`、`skydive_read_text`、`skydive_observe_window`、`skydive_guide_overlay`、`skydive_act`。推荐加 `--approval auto --background --hud-opacity 0.65` 让 Codex / Gemini / DSH 在右侧分屏或后台安静推进，带柔和半透明进度条而不抢你的鼠标和焦点；需要逐次人工弹窗确认时使用 `--approval ask`。

### 1. Codex CLI（推荐：后台零鼠标 + 柔和透明进度 HUD，不抢编辑器焦点）
```powershell
# 一键输出带 --approval auto --background --hud-opacity 0.65 的 Codex TOML 配置：
.\OpenSkydive.Mcp.exe --print-config codex --approval auto --background --hud-opacity 0.65
# 或用安装脚本先预演配置：
.\scripts\install-agent.ps1 -Target codex -Approval auto -Background -HudOpacity 0.65 -DryRun
```

### 2. Antigravity 与 Gemini CLI
```powershell
# 在解压目录（或运行 .\build.ps1 后）执行；加 -CopyToLocal 可将运行文件隔离复制到 %LOCALAPPDATA%\OpenSkydive\bin\v0.13.0，避免重编译被文件锁卡住：
.\scripts\install-agent.ps1 -Target antigravity -Approval auto -Background -HudOpacity 0.65 -CopyToLocal
.\scripts\install-agent.ps1 -Target gemini -Approval auto -Background -HudOpacity 0.65 -CopyToLocal
# 可先加 -DryRun 预演而不改动本机文件；仓库根目录另附 gemini-extension.json。
```

### 3. DeepSeek Harness (`dsh`) 与 Claude Code
```bash
# 一条命令安装原生 Cordis 插件（注册 12 个 openskydive_* 工具，支持 background: true 与 hudOpacity 配置）：
dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main
```
```powershell
# 输出 Claude Code 或全部客户端配置：
.\OpenSkydive.Mcp.exe --print-config claude --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config all --approval auto --background --hud-opacity 0.65
```

[完整 MCP 工具清单、后台边界与安全机制](manual/windows.zh-CN.md#通过-mcp-接入-geminideepseek-harness-dshcodex-与-claude) · [Gemini CLI 上下文说明](integrations/gemini-cli/GEMINI.md) · [智能体技能说明（英文）](skills/openskydive-windows/SKILL.md)

### v0.13.0 实战提速与智能体易用性升级

- **本机 OCR 词级坐标与 `ocr_text` 直点直输**：`skydive_read_text` 直接输出 `0..1000` 边界框（`items[]`），`skydive_act` / `skydive_guide_overlay` 支持传 `ocr_text`（及 `match_index`，自动从多词行内精确收敛到目标词坐标），在 Chrome、QQ、微信与 Electron 应用中 ~220 ms 精准点字，无需截屏盲猜像素。
- **单轮多步原子批量执行（`action="batch"`）**：一次工具调用顺序执行 1–12 步（`click`、`type`、`key`、`scroll`、`wait`、`wait_idle`、`office_chart`），支持 `fast: true` 疾速滑行、HUD 进度自动推进 `1/N -> N/N`、遇用户动键鼠或双按 `Esc` 立即中止，并在末尾统一 `verify_after` 一次。
- **硬限时 UIA 防卡死 + 坐标网格/局部裁剪截屏**：UIA 遍历加硬性墙钟限时 `uia_timeout_ms`（根治 Electron/Chromium 偶发 60 秒 COM 阻塞），`verify_controls: false` 实现 ~250 ms 极速验证截屏；`grid: true` 在内存截图上绘制 `0..1000` 坐标刻度线，`region` 先按原图 1:1 裁剪再缩放。
- **自动发现 `#32770` 文件/文件夹对话框 & 同名控件智能消歧**：`skydive_list_windows` 默认枚举可见模态弹窗（返回 `is_dialog`、`owner_hwnd`、`is_foreground`）；`skydive_act` 支持 `automation_id` / `control_type`，并在同名控件冲突（如对话框中同叫「文件名(N):」的标签与输入框）时按动作自动优先选 `Edit`/`ComboBox` 或可交互按钮。
- **无剪贴板多行长文输入（兼容网页/Electron 富文本）+ 内置用户空闲守卫**：`type` 支持最高 8192 字符与 `\n` 换行（默认 `shift_enter` 防止聊天框误发送，支持 `clear_first` 与 `submit`），全程不覆盖用户剪贴板，且兼容 Chrome/React 自定义编辑器（严格拦截密码框）；新增 `ctrl+t`、`ctrl+r`、`ctrl+tab`、`ctrl+shift+tab`、`alt+left`、`alt+right`、`shift+enter` 等安全导航键；`skydive_status` 返回 `user_idle_ms` 与 `foreground_window`，配合 `min_idle_ms` 和 `action="wait_idle"` 原生实现前台礼让。

### 不再和 Codex / AI 抢鼠标抢画面：后台零鼠标运行 + 分屏隔离 + 双透明度进度条

很多人在用 Codex 或桌面 Agent 时最大的痛点，就是 AI 一操作应用就抢走鼠标、弹到前台、画面闪动，或者压根不知道后台跑到第几步了。`v0.13.0` 延续并深化了低干扰双轨方案：

- **分屏 AI 专属区 + 半透明幽灵窗（`skydive_dock`）**：调用 `skydive_dock(action="dock", zone="right", ratio=0.40, window_opacity=0.68)`——或在 `skydive_launch_app` / `skydive_session` 中直接传 `dock`、`ratio`、`window_opacity`，或用 `skydive_dock(action="opacity", window_opacity=..., hud_opacity=...)` 实时微调透明度——即可通过 `SWP_NOACTIVATE` 不抢焦点地把 AI 窗口固定在右侧 40%，并将常规 Win32/UWP 目标窗调为半透明幽灵窗（`0.25..1.0`）；对依赖 `UpdateLayeredWindow` 的逐像素透明窗会自动识别跳过（返回 `window_opacity_applied: false`）绝不卡死画面重绘。结束后 `skydive_dock(action="restore_all")` 一键还原原尺寸与 100% 不透明度。
- **真正不碰物理鼠标、同步操作也不中断的后台引擎（`--background` / `mode="background"`）**：后台 `click`、`doubleclick`、`rightclick`、`type`、单键 `key`、`scroll`、`office_chart` 优先走 UIA 语义模式（自动将 WPF/UWP 按钮内部文本节点提升至父级可点击控件），回退至 Win32 `PostMessage` 与原生 Office COM——**全程绝不调用 `SetCursorPos`、`SendInput` 或 `SetForegroundWindow`**。你同步移动鼠标或切换其他窗口时，后台任务不会被误打断，且 OpenSkydive 结合 `GetLastInputInfo` 保护绝不反向拉扯你刚点开的窗口。
- **诚实说明 Win32 边界**：拖动（`drag`）和组合快捷键（`ctrl+...`、`shift+...`）需要前台输入状态，后台模式会诚实返回 `background_unsupported`（`stole_focus: false`）；确需前台执行时可显式传 `mode: "foreground"` 或 `allow_foreground_fallback: true`。少数游戏/DirectInput 界面也可能忽略后台消息。

### 一眼看清后台跑到第几步（防闪动毛玻璃进度 HUD + 鼠标避让淡化）

无论是本机操作还是 Codex / Gemini / DeepSeek Harness (`dsh`) / Claude 后台执行，屏幕都会呈现**完全鼠标穿透、防闪动**的实时进度提示层：

- **防闪动柔和呼吸 + 可调 HUD 透明度（`--hud-opacity 0.15..1.0`）**：将硬切闪烁改为平滑正弦呼吸，去除重复 `SetWindowLong` 重绘抖动；后台模式默认 `0.78` 柔和半透明，且当你的白色鼠标靠近顶部状态条时，状态条自动柔和淡化至 `0.26` 避让，绝不遮挡你正在看的内容。
- **内置实时进度条、步数计时与完成轻提示**：顶部徽章支持确定进度（如 `2/4 · 50% · 00:01` + 实心进度条，通过 `skydive_session(action="progress")` 或直接在 `skydive_act` 上附带 `step`/`total_steps`/`stage` 更新）与自动步数+耗时计时+平滑流动条；会话调用 `skydive_session(action="end", summary=...)` 时弹出 1.7 秒的绿色 **`✓ AI 后台任务已完成 · 100%`** 轻提示，让你一眼分清“仍在运行 / 已正常完成 / 已被双按 Esc 急停”。
- **五态窗口边框与全局双按 `Esc` 急停锁**：**翠绿**（`正在查看`）、**青绿**（`AI 后台运行 · 不抢鼠标与焦点`，后台查控件/OCR 时稳定保持青绿不再来回闪色）、**湛蓝**（`前台自主思考`）、**琥珀虚线**（`等待确认`）、**橙红**（`前台接管`）。1 秒内连按两次 `Esc` 立即急停并锁存 `stopped_by_user`。`OpenSkydive.Check.exe` 与 `skydive_preflight_chat` 保持静默；无人值守可传 `--no-visual-hud` 关闭。

---

**“圈出深色模式。” → “点击它。” → “柱状图在哪里？” → “点击它。”**

<a href="https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/point/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/guide.zh-cover.jpg"><img src="docs/clips/guide.zh.gif" alt="第一次点击切换到深色模式，第二次点击将折线图改成柱状图。" width="620"></picture></a>

“点击它”沿用上一次标记，“点击这里”看鼠标指向。上面的无声演示用脚本在内置的「图表练习」中输入文字。点击其他应用里的按钮前，程序会请你确认。

[听 16 秒中文语音改图表](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/voice/) · [指着按钮说“点击这里”](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/) · [框选区域，用语音提问](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/region/) · [看 Office 修改前后对比](https://cyanseek.github.io/OpenSkydive-Windows/zh/office/) · [在线玩 RoboDive Sim](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh)

## 快速开始

1. [下载免安装包](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)并全部解压。请保留 **OpenSkydive.exe** 旁边的 **arm** 文件夹。程序未签名。
2. 双击 **OpenSkydive.exe**，选择「图表练习」。输入“圈出深色模式”，再输入“点击它”。点「重置」即可重新开始。
3. 点「语音演示」，听四句合成指令，看图表随之变化。需要对应语言的 Windows 桌面语音识别器和合成音色，麦克风保持关闭。

[Windows 指南](manual/windows.zh-CN.md) · [检查中文语音和下载包](https://cyanseek.github.io/OpenSkydive-Windows/zh/windows/) · [一页指令速查表 (PDF)](https://cyanseek.github.io/OpenSkydive-Windows/samples/commands.zh-CN.pdf) · [试几条指令](#试几条指令) · [隐私](#哪些数据会离开电脑)

### 从源码构建

使用装有 .NET Framework 4.8 的 Windows 10 或 11，在 PowerShell 里运行以下命令。程序用 Windows 自带的 C# 编译器构建。本地指令无需安装额外依赖、注册账号或填写 API 密钥。

```powershell
git clone https://github.com/cyanseek/OpenSkydive-Windows.git
cd OpenSkydive-Windows
.\build.ps1
.\dist\OpenSkydive.exe --demo --zh
```

输入 **改成柱状图，图例移到右边**，示例图表会当场更新。

## 窗口最小化了，或者软件还没打开怎么办？

[看两段实录，复制窗口指令](https://cyanseek.github.io/OpenSkydive-Windows/zh/apps/) · [微信](https://cyanseek.github.io/OpenSkydive-Windows/zh/apps/#wechat) · [QQ](https://cyanseek.github.io/OpenSkydive-Windows/zh/apps/#qq) · [计算器](https://cyanseek.github.io/OpenSkydive-Windows/zh/apps/#calculator)

在悬浮条按 **Ctrl + O**，按窗口名或进程号选择。也可以直接输入 **打开微信**、**打开QQ** 或 **打开计算器**。有匹配窗口就恢复，没启动就打开。选过的窗口最小化后，直接说下一条指令即可。普通话可以试试“打开扣扣”。

不想打字时，点 **应用**，勾选 **打开后读字**，再打开目标。看清窗口后点 **仅允许本次**。多开时，输入 `PID 1234` 可按完整进程号筛选。

**QQ 或微信多开，只看到一个登录框？** [不读标题，先查有没有隐藏窗口](manual/windows.zh-CN.md#不打开窗口预检-qq-或微信)，可使用 `OpenSkydive.Check.exe` 或 MCP 工具 `skydive_preflight_chat`。

**软件没开，也能直接问。** 试试 **读取字符映射表窗口文字**。选中「已安装」的字符映射表，核对路径并允许启动。看到窗口后，再允许本机读取。[看 11 秒实录，从没启动到读出标题](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/installed/)

**从微软商店安装的应用也能找。** 说“把时钟打开”，选「Windows 应用」，确认启动时核对发布者。桌面上只有快捷方式？点「其他应用」，选中本机的 `.lnk`，核对它指向的程序路径。[支持范围和命令行用法](https://cyanseek.github.io/OpenSkydive-Windows/zh/windows/#store)

试试 **查看 QQ 群名** 或 **查看微信群名**。程序先找窗口，核对后点「仅允许本次」。Windows 在本机识别当前画面，只列出疑似群名的行，可能遗漏或混入消息。普通话可以说“查看扣扣群名”。[看 9 秒实录，最小化后读出 1048](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/window/) · [支持的应用、托盘恢复和命令行](manual/windows.zh-CN.md#打开或恢复应用)

## 可以用中文语音控制电脑，又不上传截图吗？

可以。在设置里选择中文，安装对应的 Windows 桌面语音识别器。选定窗口，在悬浮条按 **Ctrl + D**，用鼠标指向按钮说“点击这里”。「本地」模式通过 Windows 读取按钮名称，无需 API 密钥，也不截图。需要 AI 看截图时，切到「视觉」模式。

## 指着按钮说“点击这里”

**两个按钮都叫“预览”，到底点哪个？** 把鼠标停在南区的按钮上，说“点击这里”。悬浮条会标出目标。即使鼠标移到北区，再去点确认，最后也只有南区收到点击。

<a href="https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/clips/cursor.zh-cover.jpg"><img src="docs/clips/cursor.zh.gif" alt="鼠标移到北区，标记仍留在南区。确认后北区零次点击，南区一次。" width="570"></picture></a>

[听 8 秒中文演示](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/) · Windows 识别合成普通话，在独立测试窗口里完成一次真实点击。

切到「本地」，选「图表练习 → 示例 → 点击这里」。鼠标停在「深色模式」上，按回车，核对标记后点「仅允许本次」。用语音控制鼠标时，先在悬浮条按 **Ctrl + D**，再指向按钮说话。此功能只支持 Windows 能识别出名称的可用按钮，全程无需截图。即使在练习窗口里，这条指令也要单独确认。

## 编辑 Excel 或 PowerPoint 图表

下载带有可编辑图表的 [Excel 工作簿](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.zh-CN.xlsx) 或 [PowerPoint 幻灯片](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.zh-CN.pptx)，也可以直接[查看修改前后的对比](https://cyanseek.github.io/OpenSkydive-Windows/zh/office/)。

在桌面版 Excel 或 PowerPoint 里，选中工作表或幻灯片内可编辑的原生图表边框。按 **Ctrl + Alt + Space**，说“把图表改成柱状图，图例放右边”。核对文档和图表后确认。接着说“再改到底部”，只移动图例。

## 能只圈选一块屏幕，用语音提问吗？

[看 7.5 秒演示](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/region/) · [查看模型实际收到的截图](https://cyanseek.github.io/OpenSkydive-Windows/clips/region.zh-crop.png)

在目标窗口按 **Ctrl + Alt + Space**。切换到「视觉」，配置好模型后，在悬浮条按 **Ctrl + R**。拖动鼠标框选图表，点「使用选区」。按 **Ctrl + D** 说“指出图例”，也可以直接打字。按回车核对选区和问题，再点「仅允许本次」。

如果需要点击按钮，请重新框选，输入“点击深色模式”。检查指针落点后，单独确认这次点击。

## 使用参考图

选定窗口，切到「视觉」模式，附上 PNG 或 JPEG。说出或输入要参照的地方，核对缩略图再确认。参考图只随第一张窗口图发送，需要支持多张图片的模型。

## 试几条指令

点击 **应用**，或在目标窗口按 **Ctrl + Alt + Space**。核对悬浮条上的窗口名称。在悬浮条里可以直接打字，也可以按 **Ctrl + D** 开关 Windows 语音识别。

| 说出或输入 | 会发生什么 |
| --- | --- |
| `打开应用列表` | 搜索已有窗口、桌面程序和已注册的 Windows 应用。 |
| `打开记事本` | 打开 Windows 记事本。 |
| `打开微信` | 找回匹配的窗口，或启动已安装的微信。 |
| `读取窗口文字` | 经确认后在本机识别，可搜索文字。 |
| `读取计算器文字` | 计算器没打开也能试。启动或恢复后，先等你确认。 |
| `输入你好，世界` | 先显示待输入文字，确认后写入当前文本框。 |
| `圈出文件` | 标出名为“文件”的可见控件。请使用应用实际显示的名称。 |
| `点击这里` | 标出鼠标光标下的按钮，等待确认。打字后保持鼠标位置，按回车提交。 |
| `点击它` | 再次核对刚才的控件，确认后点击。 |
| `向下滚动` | 确认后向下滚动目标窗口。 |
| `标注从这里开始` | 在窗口上方留一条备注。点击 **清除标注** 即可移除。 |

点击 **停止** 或在 **1 秒内按两次 Esc** 可取消桌面任务并关闭麦克风。拖动应用名可移动悬浮条。设置里可以更改快捷键、语言和动作速度。

本地语音有中间识别结果时，蓝色虚线会提前圈出匹配的控件。开始打字即可接管。在整窗视觉任务中追问同一窗口时，可选择附带上轮标注的简短标签和坐标。

## Windows 能用 ChatGPT Skydive 吗？

[OpenAI 帮助中心目前只列出 Mac 版 Skydive](https://help.openai.com/en/articles/20001745-using-skydive-on-your-mac)。OpenSkydive 是独立的 Windows 应用，使用自己的指令、MCP 与视觉处理流程，不连接你的 ChatGPT 订阅。

**本地** 模式通过 Windows 辅助功能标签识别控件并执行内置指令。有些自绘界面提供的标签很少。要处理更开放的需求，可切换到 **视觉**，配置 **OpenAI**、**Anthropic**、**Gemini**（自动为 Gemini 2/3/4 Flash 启用低延迟思考配置）、**DeepSeek**（默认 `deepseek-flash`，快速动作关闭思考）或本机兼容 OpenAI 接口的视觉模型服务；也可以直接通过 `OpenSkydive.Mcp.exe` 让已有的 **Gemini CLI**、**Antigravity**、**DeepSeek Harness (`dsh`)**、**Codex** 或 **Claude Code** 来操作桌面。

### 中文语音控制、屏幕标注和 Office 演示

| 想做什么 | 直接看效果 | 演示范围 |
| --- | --- | --- |
| 语音控制电脑 | [四句话改图表](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/voice/) | Windows 本地识别合成普通话。本次录制从语音结束到画面变化为 [1.08 至 1.49 秒](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/docs/clips/voice-timing.tsv)。 |
| 点屏幕上的按钮 | [圈出深色模式，再说“点击它”](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/point/) | 脚本输入驱动内置练习控件。点击外部控件需要确认。 |
| 鼠标指向后说话 | [两个按钮都叫“预览”](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/) | Windows 识别合成普通话。独立测试窗口内的两个同名按钮，只有一个收到点击。 |
| 选区提问 | [指出图例](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/region/) | Windows 识别合成普通话。Gemini 在独立会话里查看裁剪图，程序回放它返回的坐标。 |
| 编辑 Office | [Excel 和 PowerPoint 原生导出对照](https://cyanseek.github.io/OpenSkydive-Windows/zh/office/) | 先选中嵌入图表，提出修改，核对文档再确认。 |

视觉模式在你确认后才会发送静态图片。可以只发一张选区图，也可以使用整窗模式。[纯文本指南](https://raw.githubusercontent.com/cyanseek/OpenSkydive-Windows/main/manual/windows.zh-CN.md) · [智能体技能说明（英文）](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md)

## 哪些数据会离开电脑？

- **本地** 模式使用 Windows UI Automation 和已安装的桌面语音识别器。麦克风默认关闭。使用普通话或英语语音需要对应的识别器。
- 点 **应用** 时，在本机列出窗口标题、进程号和可用的应用。开麦时，识别器会用部分本机应用名辅助识别。**读取窗口文字** 经确认后会在内存中截取一个窗口。程序不保存识别结果，也不发送给模型。关闭即可清除结果视图。
- **视觉选区** 在本机预览窗口。确认后，只向所选模型发送一张裁剪图和这次提问，不附带选区外画面、语音音频、自定义指令、参考图或历史记录。下次提问需重新框选。
- **整窗视觉** 经确认后，每项任务最多发送 8 张窗口截图，以及任务、自定义指令和动作历史。首张窗口图可随附一张参考图。每次操作都要单独确认。两种视觉模式都需避开敏感内容，留意服务商的收费和数据政策。
- API 密钥仅在本次运行期间保存在内存中。设置和自定义指令保存在本机。

## RoboDive Sim

<a href="https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/robot/"><picture><source media="(prefers-reduced-motion: reduce)" srcset="docs/arm-view.png"><img src="docs/clips/blue-rescue.webp" alt="机械臂夹着蓝块从左盘上方改向右盘，随后把黄块和红块放到左盘。" width="704"></picture></a>

[按原速回放这次操作](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1#run=1.0-B1.93-B2Y1R1) · 浏览器仿真，前 5 秒原速，其余部分为 2.5 倍速。

在支持 WebGL 2 的浏览器中打开本地 [`docs/arm/index.html`](docs/arm/index.html)。试试 **拿起红色方块**、**放到左边**，再改口 **不，改到右边**。在网页里按 **Esc** 暂停仿真。浏览器语音是可选功能，可能向浏览器服务商发送音频。仿真不连接实体机器人。

**[挑战 321 厘米](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1)** · [看示例回放](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1) · [提交回放](https://github.com/cyanseek/OpenSkydive-Windows/issues/new?template=run.yml)

[回放 284 厘米脚本路线](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1#run=1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1) · [运行自己的控制器](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/BASELINES.md)

[看 8.4 秒慢放](https://cyanseek.github.io/OpenSkydive-Windows/zh/timing/)，比较两条只差最后一组指令的仿真回放。[下载控制器实验和全部记录](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/experiments/blue-rescue/README.zh-CN.md)。

蓝块正被送往错误的托盘。在落下前改口，完成三次正确放置，比较仿真夹爪总路程。 [计分与离线复算](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/docs/arm/README.md#蓝块急转-v1)

[RoboShift](https://github.com/cyanseek/RoboShift/blob/main/README.zh-CN.md) 把这套[本地语音识别代码](https://github.com/cyanseek/RoboShift/blob/main/integrations/windows_voice/README.zh-CN.md)用在机器人仿真里。指向一件套件，说“把这个送到西站”，确认后才会改派。[看同一句话怎样选中两张不同的工单](https://github.com/cyanseek/RoboShift/blob/main/docs/media/voice-zh.mp4)

## 测试与贡献

[智能体技能说明（英文）](https://github.com/cyanseek/OpenSkydive-Windows/blob/main/skills/openskydive-windows/SKILL.md) · [智能体中文指南](https://cyanseek.github.io/OpenSkydive-Windows/zh/llms.txt) · [构建与测试（英文）](manual/testing.md) · [小丑牌鼠标实测](manual/balatro.md#中文记录)

运行 `.\build.ps1 -Test` 执行离线检查。反馈问题时，请附上 Windows 版本、应用、显示缩放比例、指令和实际点击位置。请勿上传私人截图或密钥。

[MIT 许可证](LICENSE) · [反馈问题](https://github.com/cyanseek/OpenSkydive-Windows/issues)
