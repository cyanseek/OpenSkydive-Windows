# GPT-6.3 Astra played seven rounds of Balatro on Windows

[中文记录](#中文记录) · [Windows build used](https://github.com/cyanseek/OpenSkydive-Windows/releases/tag/v0.3.0) · [Pointer implementation](../src/Native.cs)

**One card took a straight from 588 to 608. The boss required 600.** The 3 of clubs was debuffed. It still completed the straight but added zero chips. After discarding both jacks and a nine, Astra left out the 6 and played A–2–3–4–5. The ace added 11 chips instead of 6. At 4×, the difference was 20 points.

## What ran

GPT-6.3 Astra in Codex chose each action from game-window images. A separate local test host used the pointer routine in the [v0.3.0 executable](https://github.com/cyanseek/OpenSkydive-Windows/releases/tag/v0.3.0) to move, click and drag. The host checked the selected process, title, foreground window and input changes. It used no game memory, game modifications or hidden state. A separate recorder captured just that window.

The portable app does not include the test host or an automatic game mode. The ordinary desktop interface asks for approval. This exercise checks the pointer component in one game. It does not measure voice control, desktop latency or a model win rate.

## Seven clears, one unfinished run

Red deck, White Stake, no seed entered. Scores were read from the in-game counter. Times refer to the uncut local recording.

| Round / 回合 | Target / 目标 | Score / 得分 | Time / 时间 |
| --- | ---: | ---: | --- |
| 1 | 300 | 327 | 02:02 |
| 2 | 450 | 456 | 07:08 |
| 3 | 600 | 608 | 08:25 |
| 4 | 800 | 2,106 | 09:43 |
| 5 | 1,200 | 2,040 | 11:12 |
| 6 | 800 | 1,452 | 12:47 |
| 7 | 2,000 | 3,038 | 13:47 |

The action log recorded 151 clicks and two drags, including shop and menu actions. During round eight, the pointer operation cancelled and a subsequent check found the game out of focus. Recording ended at 15:13. There was no final win or loss. The footage, saves and raw logs are private.

## 中文记录

**第三关需要 600 分，手里的顺子只值 588 分。** 梅花 3 被削弱，能组成顺子但没有点数。弃掉两张 J 和一张 9，换来一张红桃 A。把 6 留在手里，改出 A、2、3、4、5，点数多了 5，乘 4 后正好多 20 分。

第六关「针」只能出一次牌。进关前，OpenSkydive 把一张小丑牌拖到学者左边，触发永久加 4 倍率的效果。三张 4 带一对 K，其中黑桃 4 再加 3 倍率。最终 132 × 11，拿下 1,452 分。

这是一次组件实测。Codex 里的 GPT-6.3 Astra 根据游戏窗口画面选牌，本地测试程序调用发布版的鼠标模块。录像工具单独运行，未读取游戏内存或修改游戏。下载包没有自动打牌模式，常规桌面操作仍需确认。

总计 151 次点击和 2 次拖拽，含菜单和商店。第八关操作取消，随后检测到窗口已失焦，录制结束。本局没有打完。上表按原始录像读数，时间从录像开头计算。游戏录像、存档和原始日志都留在本地。

This independent test has no affiliation with the game developer or publisher.
