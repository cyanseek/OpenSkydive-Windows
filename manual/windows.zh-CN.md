# Windows 使用指南

[English](windows.md) · [项目首页](../README.zh-CN.md)

## 选择窗口

1. 运行 `OpenSkydive.exe`。输入 **读取计算器文字** 并按回车。计算器最小化时会先恢复，没打开时先启动。看清窗口后再允许这一次的本机识别。
2. 想用其他应用，按 **Ctrl + O** 选窗口或已安装的程序。需要读字就勾选 **打开后读字**，窗口出现后仍可以取消识别。[看两段实录，复制指令](https://cyanseek.github.io/OpenSkydive-Windows/zh/apps/)
3. 输入指令并按回车。点 **示例** 可填入一条指令，确认后再执行。输入框为空时，按 **↑** 调回上一条指令。
4. 确认框出现时，检查目标窗口、拟执行的动作和标记的位置。选择 **仅允许本次** 或 **取消**。等 Windows 把焦点切回目标应用。

也可以点 **图表练习** 体验示例。目标窗口已经在前台时，按 **Ctrl + Alt + Space** 可以直接选中。也可以点悬浮条顶部的 **选择窗口**，再在 10 秒内点进目标应用。点击仍会传给应用，请选无害的位置。核对顶部窗口名。悬浮条遮挡控件时，拖动 OpenSkydive 名称移开。

点击 **停止** 可取消桌面任务、关闭麦克风并清除标注。在悬浮条中按 **Esc** 也可以停止。其他窗口里请在一秒内按两次 **Esc**。已经完成的点击或输入仍然有效。提交新指令可以替换尚未完成的任务。

设置里可以切换快捷键、中文或英文、动作速度，以及编写视觉模型的自定义指令。设置文件位于 `%LOCALAPPDATA%\OpenSkydive\preferences.json`。请勿在指令中填写秘密。

## 打开或恢复应用

按 **Ctrl + O**，或点悬浮条上的 **应用**。可按窗口标题、应用名或进程号搜索。多个账号或文档同时打开时，请选中具体窗口。选择 **其他应用** 可指定信任的本机桌面程序或普通快捷方式，核对完整路径后才会启动。文字、语音和模型回复不能指定运行路径。

要精确匹配进程，输入 `PID 1234`，把 1234 换成完整进程号。标题中恰好出现这串数字的窗口不会混入。多个窗口共用同一进程时，仍需选择窗口。**打开后读字** 每次打开列表时默认不勾选。勾选后，核对是否允许启动和是否允许读字是两件独立的事。直接要求读字时，列表会省去勾选项。

- **选过的窗口最小化了**，直接发下一条指令。程序先恢复原窗口，再查找控件。审批时切走、窗口标题变化或窗口再次最小化，当前请求可能停止。“点击这里”需要重新指向按钮。原窗口关闭或标题改变后，再说 **读取窗口文字**，会按程序名打开选择框。重新选定后，再确认读取。
- **收进托盘了**，试试 `打开微信` 或 `打开QQ`。普通话可说“打开扣扣”。只有一个受支持的微信主窗口隐藏时，程序请经过核验的微信客户端唤起原窗口。有的客户端只剩后台服务或登录框，需自行登录。它无法跳过登录、查看未打开的对话或自动切换账号。
- **软件尚未启动**，可按名称打开微信、QQ、记事本、计算器、画图、Excel、PowerPoint、Word、Edge 和 Chrome。需要已安装对应程序。程序使用 Windows 系统路径，或核验已登记的安装文件和签名。如果启动器将窗口交给另一个进程，可在 **应用** 中选择最终出现的窗口。

在解压目录中打开 PowerShell，任选一行。最后一行请把 1234 换成实际进程号。带 `--pid` 时匹配失败不会新开实例。

```powershell
.\OpenSkydive.exe --apps
.\OpenSkydive.exe --app wechat
.\OpenSkydive.exe --app qq --pid 1234
```

### 不打开窗口预检 QQ 或微信

看到登录框时，其他实例可能还在托盘或别的桌面。无需先切到前台。在解压目录或构建输出目录打开 PowerShell，按需选一行。第一行只查工具能力，后面每次只查一种应用。1234 是示例，请换成刚确认的完整进程号。

```powershell
.\OpenSkydive.Check.exe --capabilities
.\OpenSkydive.Check.exe --preflight qq
.\OpenSkydive.Check.exe --preflight wechat
.\OpenSkydive.Check.exe --preflight qq --pid 1234
```

工具只在本机读取当前会话的进程和窗口状态。它不会打开或恢复应用、读取标题或聊天、截图、联网或判断登录状态。每次输出一行 JSON，`schema` 为 `openskydive.check.v1`，`code` 等于进程退出码。非零时也请读取 `status` 和 `result`。

| 退出码 | status | 怎么处理 |
| --- | --- | --- |
| 0 | `capabilities` | 查看支持范围和命令。此操作不查询窗口。 |
| 0 | `candidate` | 只有一个可尝试的候选。核对后可另行运行 `result.next` 所列的主程序命令。 |
| 10 | `selection_required` | 保留所有候选。按已知 PID 选一行，用该行的 `recheck` 复查。多窗共用 PID 时该值为空，可另开 `OpenSkydive.exe --apps` 手选。 |
| 11 | `no_candidate` | 没找到符合条件的窗口。无法据此判断应用是否运行或登录。指定 PID 后请勿自动去掉它重试。 |
| 12 | `blocked` | 窗口当前被禁用。等待对话框处理完再查。 |
| 13 | `unknown` | 查询不完整或状态不确定。稍后重查，保留不确定性。 |
| 2 | `invalid_arguments` | 参数不受支持。先查 `--capabilities`。 |

`result.candidates` 里的 `id` 仅在本次查询有效。`hidden`、`minimized`、`cloaked` 分别表示隐藏、最小化、Windows 暂不显示。最后一种可能与其他虚拟桌面有关。`needs_restore` 表示是否需要尝试恢复，`null` 表示未知。预检跳过标题核验，可能多列辅助窗，也可能漏掉不支持的窗口。即使只有一个候选，`login` 仍为 `unknown`，`restoration` 仍为 `unverified`。

命令是参数数组，仅供建议。请从同一可信目录选择对应的程序，逐项传参。请勿自动执行、选择第一项或保存 PID 供日后使用。运行主程序会切换到交互模式，可能显示标题。它会重新匹配窗口。读字仍需单独确认，停止和取消方式不变。

### 按名称找其他桌面应用

[看 11 秒实录，从没启动到读出标题](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/installed/)

1. 在悬浮条输入 **读取字符映射表窗口文字**。也可以用 **打开应用 字符映射表** 或 **恢复最小化的字符映射表窗口** 只选应用。名称以本机显示为准。按 **Ctrl + O** 或说 **打开应用列表** 可以手动搜索。
2. 选标题和进程号对应的窗口，或选择标有 **已安装** 的程序。后者先按程序路径找已有窗口。没找到时，会请你确认完整路径，再启动该程序。应用更新后，需重新核对。
3. 涉及读取时，还会请你确认窗口。即使刚才打开的是视觉模式，上面的明确读取指令也只用本机 OCR。

### 微软商店应用和桌面快捷方式

- **Windows 应用**。装有系统时钟时，可以说“把时钟打开”或“读取时钟窗口文字”，再选中匹配的注册项。如果时钟已最小化，程序会尝试恢复它。需要启动时，请核对名称、应用标识和发布者。如果已有对话框等待处理，请先处理对话框。
- **其他应用**。选择可信的本机 `.exe`，或选一个直接指向桌面程序的普通 `.lnk`。需要启动时核对实际程序的完整路径。OpenSkydive 仅读取链接目标，不执行快捷方式本身。带参数、自定义图标、网络目标或有多个可能目标的链接会被拒绝。核验失败时，请先在 Windows 中核实指向。
- **命令行**。试试 `OpenSkydive.exe --app "时钟" --read`。十个内置名称以外的应用会预填搜索框，仍由你选定。只切换窗口时去掉 `--read`。按显示名搜索不搭配 `--pid` 或 `--groups`。
- **本机语音**。开麦后，Windows 会用一些简单的中文名或英文名帮助识别。清单和路径留在本机。也可以说“打开一下字符映射表”“把字符映射表打开”。听不准时可以直接打字。

列表包括部分可直接启动的桌面程序和[已注册的 Windows 应用](https://cyanseek.github.io/OpenSkydive-Windows/zh/windows/#store)。核验注册入口需要 Windows 10 1709 或更新版本，并且能确认商店或系统签名。具体可用条目因电脑而异。依赖启动参数、需经其他启动器转交或还没有可用窗口时，可先手动打开，再选对应窗口。

### 读取可见文字

[看 9 秒实录，最小化后读出 1048](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/window/)

试试 **读取计算器文字**。即使计算器没启动，也可以在打开后直接确认。输入 **查看微信群名** 或 **查看 QQ 群名** 会先找对应窗口。说普通话可以试“看一下扣扣群名”或“查看一下微信群名”。如果同时有多个匹配的窗口，或程序通过启动器交给其他进程，先核对要打开的窗口。

指定实例可用 `OpenSkydive.exe --app qq --pid 1234 --groups`，把 1234 换成进程号。加 `--read` 读取可见文字，微信和 QQ 可用 `--groups` 筛选疑似群名。两者都需要确认一次。没有匹配行时，结果默认为空。取消勾选后可以看全部识别文字。

要读当前选中的窗口，输入 **读取窗口文字**。没选过窗口时，程序会打开窗口列表。核对应用与标题后，Windows OCR 在内存中识别这一个窗口的画面。离线版也可用。截图可能包含私人消息。可直接搜索文字，也能用 **查看群名** 按“群”字和末尾括号人数等线索筛选。匹配可能漏掉群名或混入消息。不会打开对话、翻页或导出联系人。

需要安装 Windows 文字识别语言。部分受保护、硬件渲染或自绘窗口可能提供空白画面。名称和数字请对照原文核实。关闭结果或按 **停止** 即可清除结果视图。

## 本地指令

请用目标应用实际显示的控件名称。切换界面语言会同步切换桌面语音识别器，其他应用的控件名保持原样。

| 任务 | 示例 | 效果 |
| --- | --- | --- |
| 启动应用 | `打开记事本`、`打开画图`、`打开计算器` | 启动对应应用。若悬浮条仍显示旧应用，请用快捷键重新选择。 |
| 找到控件 | `指出文件`、`圈出文件` | 通过目标窗口的辅助功能标签寻找控件。标注允许鼠标穿透。 |
| 操作控件 | `点击文件`，或标注后说 `点击它` | 经确认后重新核对目标再点击。 |
| 添加备注 | `标注从这里开始` | 在窗口上方标注文字。输入 `清除` 即可移除。 |
| 输入文字 | `输入你好，世界` | 确认后向当前有焦点的文本框发送单行文字。请先点进输入框再按快捷键。 |
| 导航 | `向下滚动`、`向上滚动`、`按下 tab` | 操作前需确认。滚动作用于窗口中心位置。 |
| 练习 | `打开演示` 后输入 `标题改为本周销售额` | 修改内置示例图表。可继续输入 `改成柱状图`、`图例移到右边`、`打开深色模式`、`重置`。 |

按键支持 `enter`、`tab`、`escape`、`backspace`、`up`、`down`、`left`、`right`、`home`、`end`、`ctrl+a`、`ctrl+z`。部分终端、密码输入框、管理员窗口和 Windows 无法识别的控件会拒绝输入。操作后果需要自行核对，尤其是回车。

在「图表练习」里，可以直接说 `改成柱状图` 或 `图例移到右边`。只想找按钮时，说 `不要改柱状图，只高亮图例`，图表会保留原样。练习窗口按有限的指令规则工作。结果不对时，点「重置」，换一句短指令再试。桌面版 Office 使用独立的识别规则，每次修改都要确认。

## 鼠标指到按钮上，再说“点击这里”

[看两个同名按钮的演示](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/cursor/)。视频里的报表是测试窗口。在程序里试用，可以打开「图表练习」，找到「深色模式」。

1. 选好目标窗口，确认悬浮条显示「本地」。按 **Ctrl + D** 开启语音，把鼠标停在可见按钮上，说“点击这里”。等标记出现再移动鼠标。如果识别结果只进了草稿，请核对文字，重新指向按钮再按回车。
2. 用键盘时可以选「示例 → 点击这里」或直接输入。让光标留在输入框，鼠标指向目标，按回车。用鼠标点发送箭头会把鼠标位置移到悬浮条上。
3. 核对应用、按钮名称和标记，再把鼠标移到「仅允许本次」上确认。点「取消」「停止」或修改草稿可以取消待确认请求。再次发出指令仍需重新确认。

这条指令使用 Windows UI 自动化接口，无需截图。程序在语音识别定稿或按回车时确定目标，只接受所选窗口里有名称、可用的按钮。执行前会再检查控件身份、名称、位置、尺寸和可用状态，不会按名字另找一个按钮。自绘画布、不可用控件和部分自定义界面无法命中。应用可能复用控件或在核对后改变界面，请先确认位置和后果。

“点击它”沿用上次按名称标出的控件。“点击这里”使用当下的鼠标位置。如需分享截图，请单独切换到视觉模式。

## PowerPoint 和 Excel 图表

下载带有可编辑图表的 [Excel 工作簿](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.zh-CN.xlsx) 或 [PowerPoint 幻灯片](https://cyanseek.github.io/OpenSkydive-Windows/samples/practice.zh-CN.pptx)，也可以直接[查看修改前后的对比](https://cyanseek.github.io/OpenSkydive-Windows/zh/office/)。

[一页指令速查表（PDF）](https://cyanseek.github.io/OpenSkydive-Windows/samples/commands.zh-CN.pdf)包含快捷键和可以直接照读的例句。先在练习副本中试用。

在 **本地** 模式下，点击 PowerPoint 幻灯片里一个可编辑的原生图表，或 Excel 工作表里一个嵌入式图表的边框。保持该窗口在前台，按 **Ctrl + Alt + Space**，可在 **示例** 中查看图表指令。这项功能直接使用本机 Windows 桌面版 Office，无需模型、截图、加载项或宏。

1. 说出或输入 **把图表改成柱状图，图例放右边**。核对文档、幻灯片或工作表、图表名称和拟修改内容，点击 **仅允许本次**。
2. 保持选中同一图表，继续说 **再改到底部**。核对新位置并再次确认。若第一条命令仍在等待确认，改口会替换它，界面只保留新提议。
3. 试试 **切换成折线图** 或 **改成条形图**。柱形图是纵向的，条形图是横向的。若图例原本已隐藏，修改位置时会提示重新显示它。

取消、停止或切换到其他窗口会撤销待确认的操作。更换图表、文档或手动调整图表类型和图例位置会使对应提议失效。若未识别到图表，重新点选图表边框并按快捷键。图表截图、独立图表工作表、受保护的文档和网页版编辑器不适用。

OpenSkydive 不会保存文档。Office 自带的自动保存、加载项或事件可能影响实际文件。建议先在副本上试用。中断后请检查结果，Office 已经执行的修改会保留。

## 语音和文字

点击麦克风，或在悬浮条内按 **Ctrl + D**。设置页会显示对应的 Windows 桌面语音识别器是否已安装。收音期间有绿色语言标记。

试试全程用语音完成以下操作，每句之间稍作停顿。

1. **打开演示。** 练习窗口打开，麦克风继续收音。
2. **改成柱状图。** 如果 Windows 提供了中间识别结果，程序能在你说话时用蓝色虚线圈出匹配的控件。预览期间不会点击、打字、启动应用或发送截图。
3. **图例移到右边。** 接着改口说 **改到下面。**
4. **圈出深色模式。** 绿色实线圈出确认匹配的位置。说 **点击它** 切换到深色模式。
5. **停止。** 麦克风随之关闭。

临时预览仅用于本地模式，支持练习窗口或具有完全匹配的辅助功能标签的控件，实际表现取决于语音识别器和目标应用。可在设置中关闭。置信度较高的本地指令会在识别完成后执行，向其他窗口输入仍需单独确认。如果把待确认的“输入周二”改口为“不对，周三”，需要审核并批准新的内容。说出停止指令可以提前打断识别。

开始打字会接管任务并静音。如果已有草稿，再开麦克风会将识别结果追加到草稿中等待核对。置信度低或处于视觉模式时，也需按回车提交。语音不能代替桌面操作授权。

缺少桌面识别器时，可以继续打字，或在输入框里按 **Win + H** 调用 Windows 语音输入。Windows 语音输入有独立设置，可能会使用云服务。浏览器中的仿真页面也有自己的可选语音服务。

## 视觉模型

点击 **本地** 切换模式，或进入 **设置 → 视觉模型设置**。选择服务（**OpenAI**、**Anthropic**、**Gemini**、**DeepSeek** 或 **Local**），填写支持图像的模型名称。使用托管 API 时还需要密钥。**DeepSeek** 使用 `https://api.deepseek.com/v1/chat/completions`（默认 `deepseek-flash`），默认关闭快速动作思考并直接采用 `0..1000` 归一化坐标。**Gemini** 自动为 Gemini 2/3/4 Flash 启用低延迟思考配置，遇到不支持思考参数的模型时自动回退重试。选择 **本地** 模型服务时，只需填写模型名和端口。服务应支持 `http://127.0.0.1:<port>/v1/chat/completions` 的 OpenAI 兼容图像请求。请核实服务来源和数据转发方式。

## 通过 MCP 接入 Gemini、DeepSeek Harness (DSH)、Codex 与 Claude

`OpenSkydive.Mcp.exe` 通过标准 JSON-RPC 2.0 MCP stdio 协议（同时兼容换行分隔 JSON 与 `Content-Length` 帧协议，支持 `2024-11-05` 至 `2025-11-25` 协议版本）对外提供 OpenSkydive 原生 Windows 能力，运行时不依赖 Python 或 Node.js。

```powershell
.\OpenSkydive.Mcp.exe --capabilities --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config codex --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config antigravity --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config gemini --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config dsh --approval auto --background --hud-opacity 0.65
.\OpenSkydive.Mcp.exe --print-config claude --approval auto --background --hud-opacity 0.65
```

### 各智能体接入方式

- **Codex CLI（推荐后台零鼠标模式）：** 运行 `.\OpenSkydive.Mcp.exe --print-config codex --approval auto --background`（或 `.\scripts\install-agent.ps1 -Target codex -Approval auto -Background -DryRun`），直接获得带后台零鼠标参数的 TOML 配置，避免 Codex 操作应用时和你抢鼠标、抢编辑器焦点。
- **Antigravity：** 运行 `.\scripts\install-agent.ps1 -Target antigravity -Approval auto -Background`（可先加 `-DryRun` 预演），将插件包（`plugin.json`、`mcp_config.json`、`SKILL.md`）安装到 `~/.gemini/config/plugins/openskydive-windows`。
- **Gemini CLI：** 运行 `.\scripts\install-agent.ps1 -Target gemini -Approval auto -Background` 将 `openskydive-windows` 写入 `~/.gemini/settings.json`，或直接通过仓库根目录的 `gemini-extension.json` 作为 Gemini CLI 扩展安装。
- **DeepSeek Harness (DSH)：** 执行 `dsh plugin --profile web add github:cyanseek/OpenSkydive-Windows#main` 安装原生 Cordis 插件（注册 12 个 `openskydive_*` 工具并通过持久 stdio 桥接 `OpenSkydive.Mcp.exe`；在插件配置中开启 `background: true` 即可默认走后台零鼠标模式，需 Windows 与 Node.js 22+）。若可执行文件不在 `dist\` 下，可设置环境变量 `OPENSKYDIVE_MCP_EXE` 或插件配置 `executablePath`。
- **Claude Code：** 运行 `.\OpenSkydive.Mcp.exe --print-config claude --approval auto --background` 并执行输出的 `claude mcp add` 命令。

### MCP 工具清单

| 工具名 | 用途 | 安全边界 |
| --- | --- | --- |
| `skydive_status` | 系统、工作区、`user_idle_ms` 用户空闲毫秒数、`foreground_window` 当前前台窗（排除应用标题脱敏）、本机 OCR 语言、语音识别器、默认模式、已停靠窗口数、会话与双按 Esc 状态、HUD 与审批策略 | 只读 |
| `skydive_session` | 管理 LLM 自主推进会话（`start` / `thinking` / `progress` / `status` / `end` / `resume`），支持 `mode`、`dock` + `ratio`、实时进度（`step`/`total_steps`/`progress`/`stage`）、`hud_opacity`（`0.15..1.0`）、`window_opacity`（`0.25..1.0`）与 `end(summary)` 完成轻提示 | 启用全局双按 `Esc` 急停锁与空闲自动释放 |
| `skydive_dock` | 不抢焦点的分屏 AI 专属区停靠（`dock` / `opacity` / `restore` / `restore_all` / `status`），支持 8 个区域（占比 `0.25..0.75`）以及半透明幽灵窗 `window_opacity`（`0.25..1.0`）与 `hud_opacity`（`0.15..1.0`）调节 | 使用 `SWP_NOACTIVATE`；自动识别并保护 `UpdateLayeredWindow` 窗口不卡重绘；还原位置与 100% 不透明度 |
| `skydive_launch_app` | 启动或复用核验内置应用（`notepad`、`calc`、`mspaint`、`excel`、`powerpnt`、`winword`、`msedge`、`chrome`、`wechat`、`qq`、`practice`），支持启动即停靠、幽灵透明并保持后台（`dock`、`ratio`、`window_opacity`、`background: true`） | 仅允许核验目录程序；`background: true` 时自动归还用户原前台焦点 |
| `skydive_preflight_chat` | QQ/微信多开与隐藏/跨桌面窗口预检 | 只读，不读标题与聊天，不弹 HUD |
| `skydive_list_windows` | 列出可操作的顶层窗口及可见 `#32770` 文件/目录模态对话框（`include_dialogs: true`，返回 `owner_hwnd`、`is_dialog`、`is_foreground`） | 排除终端与密码工具 |
| `skydive_list_apps` | 列出已核验内置/已安装/商店应用 | 只读 |
| `skydive_inspect_window` | 读取 UIA 控件、坐标、可用状态和 `actions` | 只读，跳过密码控件。可操作行提供 `element_ref`。 |
| `skydive_read_text` | 本机 Windows OCR 读字，同时返回 `lines[]` 与 `0..1000` 坐标框（`items[]`），支持 QQ/微信群名筛选 | 纯本机，零上传 |
| `skydive_observe_window` | 返回 PNG（最长边 1440 像素），可选 `grid`、`region`、UIA、OCR | 使用 `PrintWindow`。检查 `image_warning` 和 `controls_only`。 |
| `skydive_guide_overlay` | 在目标窗口上绘制鼠标穿透的指引圆环、黑色 AI 箭头或备注，支持 `control`/`automation_id`、`ocr_text` 或 `x`/`y` 定位 | 仅视觉指引，不接管键鼠 |
| `skydive_act` | 单个控件引用动作，或 `click`、`doubleclick`、`rightclick`、`drag`、`type`、`key`、`scroll`、`wait`、`wait_idle`、`restore`、`office_chart`、`batch`（顺序执行 1–12 步，已完成的步骤保持生效） | 支持 `dry_run`、`min_idle_ms`、`verify_after`。检查 `effect_verified`。`type` 不改剪贴板，禁止密码框和 `ctrl+v`。 |

<a name="element-actions"></a>

### 两个按钮同名，怎样操作指定的那个？

两个 **Apply** 按钮可以具有相同的名称、类型和自动化 ID。把目标窗口的 `hwnd` 交给 `skydive_inspect_window`，核对位置与周围标签。用户指定右边时，取右侧那一行的 `element_ref`，只使用该行 `actions` 提供的动作。如果仍有多个可能目标，请先确认。

下面是 `skydive_act` 的参数示例。把窗口句柄和引用都替换成同一条 MCP 连接上刚刚拿到的值。

```json
{"hwnd":"1234","element_ref":"<右侧按钮的引用>","action":"invoke","verify_after":true}
```

| 动作 | 如何验收 |
| --- | --- |
| `invoke` | `effect="dispatched"` 表明 UIA 已受理。检查后续界面再报告任务结果。 |
| `check`、`uncheck` | 读取 `toggle_state`。重复请求勾选会保持已勾选状态。状态不确定时不提供这两个动作。 |
| `select`、`expand`、`collapse` | 视控件支持情况读取 `selected` 或 `expand_state`。 |
| `set_value` 搭配 `text` | 把支持写入的 UIA Edit 输入框替换为 1–8192 个字符。本机比对结果，不按回车、不操作剪贴板。截图和 OCR 可能包含可见文字。 |

- 只用最新的 `controls` 或 `post_controls`。引用 60 秒后过期。重新检查、观察、读字或发起实际动作会替换或清空整组引用。改变会话也可能使引用失效。`dry_run` 可预演一次，实际操作仍按配置确认。
- 引用动作仅通过后台 UIA 执行，不能与批处理、第二种定位方式、打字选项或前台回退一起使用。没有可用动作时先查看其他途径，避免用旧坐标猜测。
- `effect_verified: true` 表示读回了目标状态（`confirmed`），或原本就满足要求（`already_satisfied`，状态为 `no_change`）。这只核实控件状态，文件是否落盘、订单是否完成还需另外查证。
- `stale_element` 表示要重新观察。`uia_timeout` 表示在发送前超时。`outcome_unknown` 表示动作可能已生效，不要自动重发。遇到 `uia_busy`，等待上一次 UIA 操作结束并检查结果。`uia_timeout_ms` 可为每个 UIA 阶段设置 200–5000 毫秒时限。引用动作默认 5000 毫秒，普通动作后的控件读取默认 1500 毫秒。
- `screenshot_returned` 和旧版动作字段 `verified` 都表示拿到了图片。`image_warning="uniform_client"` 表示裁剪、绘制标尺前，整个客户区的采样像素颜色相同。空白编辑器也可能触发。截图失败或整帧空白时，`controls_only` 仍可返回已请求的控件。设置 `include_controls: false` 时，截图不可用仍会报错。

横向查看宽表时，把定位点放在目标窗格内。即使截图经过裁剪，坐标也以完整窗口为准。

```json
{"hwnd":"1234","action":"scroll","text":"right","x":760,"y":650,"scroll_steps":2,"mode":"background","verify_after":true}
```

方向支持 `left`、`right`、`up`、`down`。`scroll_steps` 可指定 1–12 个 UIA 小步或滚轮刻度，批处理中也能使用。不传时沿用一个 UIA 大步或三个滚轮刻度。实际距离由应用决定，有些应用会忽略滚轮消息。

**在 Windows 上复验。** 电脑空闲时，在源码目录运行 `.\build.ps1 -TestElements`。可选的 [WPF 测试](../tests/elements/ElementProbe.cs) 会在独立 Windows 桌面上为合成表单启动一个自动批准的本地 MCP 进程，不切换用户桌面。创建独立桌面被拒绝时测试会失败。用户输入也可能中断测试。

### 后台操作与前台限制

启动 `OpenSkydive.Mcp.exe` 时加 `--background`，也可在 `skydive_session` 或 `skydive_act` 中传 `mode: "background"`。可用 `skydive_dock` 把目标窗口放到屏幕一侧。

- 后台操作使用 UIA、Win32 消息（如 `WM_MOUSEWHEEL` 和 `WM_MOUSEHWHEEL`）或 Office COM。自绘界面和游戏可能忽略这些消息。应用可能自行激活，助手会先检查用户输入再尝试恢复原窗口焦点。
- 拖动和组合键需要前台。除非显式选择前台或允许回退，否则会返回 `background_unsupported`。引用动作不允许回退。

需要由 LLM 连续自主推进时可传 `--approval auto`（可与 `--background` 组合）；无论何种模式，排除列表、禁止剪贴板粘贴、密码框拦截、用户物理键鼠让出、五态黑色 AI 光标提示层和全局双按 `Esc` 急停锁均保持生效。

### 防闪动毛玻璃进度 HUD、双重透明度与鼠标避让淡化

`OpenSkydive.exe` 与 `OpenSkydive.Mcp.exe` 显示完全鼠标穿透、不抢焦点的 WPF 状态层（`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`），并专门针对并发工作场景做防闪动优化：

- **平滑正弦呼吸与防闪动渲染**：用柔和正弦呼吸取代高频硬闪，缓存窗口穿透样式仅设置一次（避免 DWM 反复重绘抖动）；后台会话中读取 UIA 控件或本机 OCR 时稳定保持青绿 `AI 后台运行` 样式，不在翠绿与青绿之间来回闪色，也不重置虚拟黑光标位置。
- **双重透明度控制与鼠标避让淡化**：支持调节 HUD 透明度（`--hud-opacity 0.15..1.0`，后台默认 `0.78`，亦可通过 `skydive_dock(action="opacity", hud_opacity=...)` 实时微调），以及把常规 Win32/UWP AI 目标窗调成半透明幽灵窗（`window_opacity: 0.25..1.0`，结束 `restore`/`restore_all` 自动还原）。当你的白色鼠标靠近顶部状态条时，状态条自动淡化至 `0.26` 避让，移开后恢复。
- **实时进度条与完成轻提示**：顶部徽章支持确定进度（如 `2/4 · 50% · 00:01` + 实心进度条）或自动步数 + 耗时计时 + 平滑流动条；调用 `skydive_session(action="end", summary=...)` 时展示 1.7 秒绿色 **`✓ AI 后台任务已完成 · 100%`** 轻提示，与双按 `Esc` 急停提示一眼区分。
- **五态窗口状态框与静默预检**：`正在查看`（翠绿）、`AI 后台运行`（青绿）、`思考中`（湛蓝）、`等待确认`（琥珀虚线）、`前台接管`（橙红）。`OpenSkydive.Check.exe` 与 `skydive_preflight_chat` 始终静默不弹层；无人值守场景可传 `--no-visual-hud` 关闭视觉提示层。

### 框选区域后用中文语音提问

[看框选过程和指针落点](https://cyanseek.github.io/OpenSkydive-Windows/zh/watch/region/)。可以在「图表练习」里试试“指出图例”。

1. 在目标窗口按 **Ctrl + Alt + Space**。切换到「视觉」并配置模型。在悬浮条按 **Ctrl + R** 或点「选区」。程序会在本机内存里截取所选窗口的静态画面，供你预览。
2. 朝任意方向拖动鼠标，至少框选原图中的 8 × 8 像素。可以重新拖动来调整范围，按 **Esc** 取消，或点「使用选区」。把鼠标移到缩略图上可放大查看。
3. 直接打字，或按 **Ctrl + D** 说话后核对文字。按回车检查问题、裁剪图、尺寸和目标服务。点「仅允许本次」后，程序会发送一张 PNG 和这次提问。选区以外的画面、参考图、音频、自定义指令及历史操作都不会随请求发送。选区里的文字对模型可见，请先核对服务商的费用和数据政策。
4. 模型可以回答、追问或标记位置。如需单击一次，请用“点击”开头并指定可见按钮。程序会先复核选区，再请你单独确认点击，确认后还会重新比对像素。动画、鼠标悬停造成的画面变化、移动窗口或切换焦点都可能中断操作。

每个选区只用一次。停止、拒绝、重选窗口或切换模式都会移除选区。重试时请重新框选。程序不会自动改发整窗截图。下一次直接提问而没有框选，会进入整窗确认流程。已送出的内容无法撤回。图片先裁剪再缩放，长边最多 1440 像素。画面空白或尺寸超限时，请用可见的小窗口重试。

### 使用整个窗口

可从“在哪里修改图表类型？”等不含私人内容的问题开始。确认后，OpenSkydive 会将选定窗口的图像、任务、自定义指令和本次历史动作发给所示服务。每一步使用一张静态图像，每项任务最多八张。每次桌面输入需要单独确认。模型可以标记位置、回答问题，或请求单击、双击、右击、拖动、滚动、按键和单行输入。

模型提出的动作需要核对。网页和文档可能包含误导性指令。请移开私人信息、密码、消息和支付详情。即使程序拒绝向密码框输入文字，截图仍可能包含可见的敏感内容。模型预测期间，切换窗口或操作键鼠会取消待处理的请求，已经送出的数据无法撤回。托管服务可能收费。密钥仅保存在本次运行的内存中。选择 **视觉模型设置 → 断开并清除** 可断开连接。点击 **视觉** 可回到本地指令。

### 继续追问同一窗口

问“深色模式在哪里？”如果模型指向或圈出了控件，可以接着说“帮我打开它”。发送前，**附上上次指引** 会显示简短标签和坐标。“点击它”等直接指代的说法会默认勾选，你可以取消勾选或拒绝发送。确认后，这条指引只随本轮第一张新截图发送，不附带上次的截图或提问。实际操作仍要单独核对并确认。

内存中仅保留最近一次指引。清除标注、停止、拒绝发送、切换窗口或模型、断开连接、目标窗口标题或位置及大小发生变化时，指引会清除。

## RoboDive Sim

**机械臂仿真** 按钮会打开附带的 [Arm Desk 网页](../docs/arm/index.html)。便携版请将 `arm` 文件夹放在可执行文件旁。源码构建时程序也会检查可执行文件相对路径 `../docs/arm`。

1. 用支持 WebGL 2 的浏览器打开页面，点进指令输入框。
2. 按桌面快捷键，确认所选窗口名以 **Arm Desk** 开头。
3. 输入 `机械臂把蓝色方块放到右边` 并确认。成功放置后页面分数会变化。
4. 要暂停已经开始的仿真，请在网页里按 **Esc** 或点击网页内的 **停止**。桌面程序的停止按钮只取消桌面操作。已经送入仿真器的指令在网页内部执行。

浏览器未提供可访问控件时，可以直接在网页上输入指令。按 **/** 会选中上一条指令。此处不连接实体机器人。

## 常见问题

- **窗口有误或已发生变化**　重新点进目标窗口并按快捷键。输入文字时，请先选中目标字段。
- **控件被遮挡**　拖动悬浮条移开。保持窗口可见，批准后点击动作执行期间请勿移动鼠标。
- **没有匹配控件**　核对标签、滚动到目标可见的位置，或切换到视觉模式。部分自绘界面只提供少量可访问控件。
- **点击偏移**　停止当前任务，可尝试主显示器的常规缩放比例。反馈时请提供缩放比例和应用版本。混合 DPI 布局仍需更多验证。
- **无法获得图像**　部分受保护或硬件渲染的界面不支持 Windows 窗口截图，可优先使用本地标签指令。
- **快捷键已占用**　进入设置，选择其他快捷键。退出程序后释放绑定。

[构建与集成测试](testing.md)


## 不开麦克风试用语音

在图表练习中点 **语音演示**，程序会重置示例图表，把本机合成的声音送入 Windows 语音识别器。需要同语言的桌面识别器和合成音色。只接受四条练习指令，停止可中断。音量条显示可用的输入电平，白色听写可能在识别过程中变化。[观看实录](https://cyanseek.github.io/OpenSkydive-Windows/zh/#demo)

## 能让它照着参考图改吗？

选定窗口，切到视觉模式，附上 PNG 或 JPEG。说出或输入要参照的地方，核对缩略图再确认。参考图只随第一张窗口图发送，需要支持多张图片的模型。

限单张本机 PNG 或 JPEG，16 MB、2400 万像素以内。程序重新渲染为长边不超过 1440 像素的 PNG，压缩后过大的图片需裁小。发送的内容不含本地路径和原始文件元数据，图中可见的文字和人像仍然可见。停止、拒绝、换窗口或切换模式会清空参考图。下次需要时重新选择。
