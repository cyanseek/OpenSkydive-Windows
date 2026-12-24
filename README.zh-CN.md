# OpenSkydive for Windows

[![CI](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml/badge.svg)](https://github.com/cyanseek/OpenSkydive-Windows/actions/workflows/check.yml)
[![Release](https://img.shields.io/github/v/release/cyanseek/OpenSkydive-Windows)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest)
[![Platform: Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011%20(.NET%204.8)-0078D4)](#快速开始)
[![MCP: Gemini · DSH · Codex · Claude](https://img.shields.io/badge/MCP-Gemini%20%C2%B7%20DSH%20%C2%B7%20Codex%20%C2%B7%20Claude-6E56CF)](#30-秒接入-geminideepseek-harness-dsh-与其他-mcp-智能体)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**[下载免安装 ZIP (v0.10.0 · 3.2 MB)](https://github.com/cyanseek/OpenSkydive-Windows/releases/latest/download/OpenSkydive-Windows.zip)** · [接入 Gemini / DSH / MCP](#30-秒接入-geminideepseek-harness-dsh-与其他-mcp-智能体) · [核心优势](#为什么选择-openskydive-for-windows) · [快速开始](#快速开始) · [直接看五种操作](https://cyanseek.github.io/OpenSkydive-Windows/zh/?demo=cursor) · [English](README.md)

**让 Gemini（Antigravity / Gemini CLI）、DeepSeek（DeepSeek Harness `dsh` / `deepseek-flash`）、Codex、Claude Code——或你的中文语音——直接安全操作 Windows 电脑，零 Python / Node.js 运行时依赖。**

OpenSkydive for Windows 是基于 Windows 原生 `.NET Framework 4.8` 独立开发的开源 OpenAI Skydive 替代工具。解压一份约 3.1 MB 的便携压缩包，即可同时获得桌面语音/文字助手（`OpenSkydive.exe`）、零依赖 Windows MCP stdio 服务（`OpenSkydive.Mcp.exe`）、QQ/微信零内容多开预检工具（`OpenSkydive.Check.exe`），以及开箱即用的 Antigravity、Gemini CLI 与 DeepSeek Harness (`dsh`) 插件。

## 为什么选择 OpenSkydive for Windows？

| 维度 | OpenSkydive for Windows (v0.10.0) | 常见 Python / Electron / macOS 优先的 Skydive 替代方案 |
| --- | --- | --- |
| **零运行时与体量** | **约 3.2 MB 便携 ZIP**，直接用 Windows 自带 `.NET 4.8` 编译器（`csc.exe`）构建。运行 `OpenSkydive.exe`、`OpenSkydive.Mcp.exe`、`OpenSkydive.Check.exe` **不依赖 Python、Node.js 或 Electron**。 | 通常需要配置 Python 虚拟环境、下载数百 MB 运行时，或以 macOS Swift 为主、Windows 为次级适配。 |
| **面向 LLM 自主推进的 MCP 运行时** | **11 个原生 MCP 工具**：支持 `skydive_launch_app`（启动核验应用/练习窗）、`skydive_session`（多轮自主会话与持续状态）、`click-before-type` 一步点击并输入、`wait`、单轮 `verify_after` 动作后直出截图+控件复核，以及 `--approval auto` 自主推进模式。完整覆盖 Antigravity、Gemini CLI、**DeepSeek Harness (`dsh`) 原生 Cordis 插件**、Codex、Claude 与内置 **Gemini / DeepSeek** 视觉模型。 | 往往绑定单一订阅，缺少自主会话生命周期与单轮动作后核验，或缺少 Gemini CLI / Antigravity / DSH 原生插件。 |
| **UIA 优先 + 本机 OCR（低延迟、省 Token）** | 先通过 **Windows UI Automation (`0..1000` 归一化坐标)** 读取控件树、通过 **本机 Windows OCR** 读字，再按需截屏（本机实测 UIA 控件读取 `~126–195 ms`）。本地模式零截图上传。 | 纯视觉截图循环即便点一个具名按钮或读一行字也要反复传图推理，耗时和 Token 消耗高。 |
| **真实 Windows 高频工作流** | **QQ / 微信零内容多开与跨虚拟桌面预检**（不读标题与聊天）、按精确 PID 恢复最小化/托盘窗口、**Excel 与 PowerPoint 原生 COM 图表直编**（无需宏和截图）、鼠标悬停锁定 **“点击这里”**。 | 很少针对微信/QQ 托盘恢复、跨桌面遮蔽窗口或原生 Office COM 图表对象做工程适配。 |
| **接管可视提示与全局双按 Esc 急停** | **闪烁黑色 AI 虚拟光标**（纯黑箭头 + 亮白描边 + 脉冲光环 + 轨迹尾迹 + 点击波纹，一眼区分用户白色鼠标）+ **四态点击穿透窗口状态框**（翠绿`正在查看` / 湛蓝`AI 自主推进中·思考` / 琥珀虚线`等待确认` / 橙红脉冲`AI 接管中`），思考间隙也持续可见；内置**全局双按 `Esc` 急停锁**（立即中断动作并拒绝后续重试直到恢复）、拦截终端/密码框/剪贴板粘贴（`ctrl+v`），以及**用户动键鼠即让出**。 | 后台自主代理往往静默接管，LLM 思考间隙无状态提示，且缺少可锁存的全局双按 Esc 急停保护。 |

## 30 秒接入 Gemini、DeepSeek Harness (DSH) 与其他 MCP 智能体

`OpenSkydive.Mcp.exe` 通过标准 MCP stdio 对外暴露 11 个原生 Windows 工具：`skydive_status`、`skydive_session`、`skydive_launch_app`、`skydive_preflight_chat`、`skydive_list_windows`、`skydive_list_apps`、`skydive_inspect_window`、`skydive_read_text`、`skydive_observe_window`、`skydive_guide_overlay`、`skydive_act`。自主多步执行可传 `--approval auto`（配合持续闪烁黑色 AI 光标、全局双按 `Esc` 急停锁与物理键鼠让出），需要逐次人工弹窗确认时使用默认 `--approval ask`。

### 1. Antigravity 与 Gemini CLI
```powershell
# 在解压目录（或运行 .\build.ps1 后）执行：
.\scripts\install-agent.ps1 -Target antigravity   # 安装插件到 ~/.gemini/config/plugins/openskydive-windows
.\scripts\install-agent.ps1 -Target gemini        # 注册 MCP 服务到 ~/.gemini/settings.json
# 可先加 -DryRun 预演而不改动本机文件；仓库根目录另附 gemini-extension.json。
```

### 2. DeepSeek Harness (`dsh`)
```bash
# 一条命令安装原生 Cordis 插件（注册 9 个 openskydive_* 工具并原生透传多模态截图）：
dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main
```

### 3. Codex CLI、Claude Code 与任意 MCP 客户端
```powershell
.\OpenSkydive.Mcp.exe --print-config codex
.\OpenSkydive.Mcp.exe --print-config claude
.\OpenSkydive.Mcp.exe --print-config all
```

[完整 MCP 工具清单、审批模式与安全边界](manual/windows.zh-CN.md#通过-mcp-接入-geminideepseek-harness-dshcodex-与-claude) · [Gemini CLI 上下文说明](integrations/gemini-cli/GEMINI.md) · [智能体技能说明（英文）](skills/openskydive-windows/SKILL.md)

### 一眼看清 AI 正在查看还是接管窗口（闪烁黑色 AI 光标 + 状态框）

无论是通过 `OpenSkydive.exe` 本机操作，还是由 Gemini、DeepSeek Harness (`dsh`)、Codex、Claude 经由 `OpenSkydive.Mcp.exe` 查看或操作 QQ、微信、Excel、浏览器等任意非排除窗口，屏幕都会自动出现**完全鼠标穿透（不抢焦点、不遮挡点击）**的实时提示层：

- **闪烁黑色 AI 虚拟光标**：纯黑箭头（`#0B0F17`）+ 亮白高对比描边 + 脉冲闪烁光环 + 轨迹尾迹 + 点击波纹与 `AI` 标签，在浅色/深色应用上都能与你自己的白色 Windows 系统鼠标一眼区分。
- **四态目标窗口实时状态框与顶部徽章**：
  - **翠绿框（`正在查看 · 仅读取画面，未接管键鼠`）**：执行 UIA 控件读取、本机 OCR 读字或截屏观测时，黑色 AI 光标在目标窗口内巡检闪烁，你的真实鼠标完全自由。
  - **湛蓝框（`AI 自主推进中 · 思考下一步… · 双按 Esc 立即停止接管`）**：由 `skydive_session` 维持，LLM 多轮自主推理间隙黑色 AI 光标依然持续可见，不会时隐时现。
  - **琥珀虚线框（`等待确认`）**：等待你批准单次操作时，黑色 AI 光标提前锁定在待点位置。
  - **橙红脉冲框（`AI 接管中 · 动鼠标或双按 Esc 立即接管`）**：执行点击、拖动、滚动、打字、按键或 Office 图表修改时实时跟踪；一旦你动鼠标、按键、取消或点停止，黑色光标与状态框立即消失。
- **全局双按 `Esc` 急停锁与零内容预检**：1 秒内连按两次 `Esc` 立即打断当前操作、隐藏黑色 AI 光标、弹出短暂“已停止 AI 接管”提示并锁存 `stopped_by_user`，阻止自主 LLM 抢回焦点。`OpenSkydive.Check.exe` 与 `skydive_preflight_chat` 始终静默不弹层。无人值守场景可传 `--no-visual-hud` 关闭视觉提示层。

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
