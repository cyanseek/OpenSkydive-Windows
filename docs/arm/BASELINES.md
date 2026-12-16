# Blue Rescue v1 · Scripted routes

[Play 321 cm](https://cyanseek.github.io/OpenSkydive-Windows/arm/?task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1) · [Play 284 cm](https://cyanseek.github.io/OpenSkydive-Windows/arm/?task=blue-rescue-v1#run=1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1) · [Rules](README.md)

The simulated gripper travels 37 cm less in the second replay. It changes course as soon as blue starts travelling left, then closes a little earlier over yellow and red. Try **Play shared run** on either page. Both runs use a fixed scene and scripted input.

| Strategy | Travel | Actions | Physics ticks | Replay |
|---|---:|---:|---:|---|
| Correct blue at tick 280, red first | 345 cm | 3 | 1,447 | `1.0-B1.7s-B2R1Y1` |
| Correct blue at tick 280, yellow first | 321 cm | 3 | 1,402 | `1.0-B1.7s-B2Y1R1` |
| Correct blue at the first carry tick | 287 cm | 3 | 1,323 | `1.0-B1.6e-B2Y1R1` |
| Also close early on red | 285 cm | 5 | 1,312 | `1.0-B1.6e-B2Y1R1.ry-GR1` |
| Close early on both warm blocks | 284 cm | 7 | 1,301 | `1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1` |

Run these commands with Node.js 18+ from this directory. No GPU, account, network or package install is needed.

~~~sh
node baseline.cjs
node verify.cjs "1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1"
node route.cjs "1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1"
node strategy.test.cjs
~~~

**Try your own controller.** The exported `run(load(), policy())` in [baseline.cjs](baseline.cjs) gives a decision function one state observation per physics tick. Return a command string or nothing. Start with “blue left” at tick zero. The example waits for lateral carry, switches to “blue right then yellow left” and closes during the descent once the vertical gap to the cube center is at most 8 simulated millimeters. A successful grasp still needs both pad contacts.

**Compare like with like.** This controller reads exact simulated positions at 120 Hz. Label scripted, edited, voice and pointer input separately. For model runs, include the model version, prompts, observation channel and intervention policy. A replay demonstrates that an action stream works. It cannot identify the operator or establish speech speed, real-world robot ability or live completion time. The reported ticks run until the final command settles, including recorded waits. V1 ranks rounded tool travel, with fewer actions breaking a tie. Ticks are diagnostic only.

**Optional review.** The original `verify.cjs` defines the published score. [route.cjs](route.cjs) reports that same verdict under `v1` and a separate `checked` flag. This additional check pairs each release with its planned descent and checks that the original placement check survived. It takes a code, a quoted sharing URL or a local exported JSON file. Existing links and the browser stay unchanged.

## 蓝块急转 v1 · 脚本参考

[看 284 厘米回放](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1#run=1.0-B1.6e-B2Y1.fq-GY1R1.rn-GR1)。蓝块开始横移就改到右边，接着搬黄块、红块。下降时距离方块中心不超过 8 个仿真毫米就发出闭爪指令，仍需两侧都接触才算抓住。两次提前闭爪会多出四个动作，最终路程从 287 厘米减到 284 厘米。

上面的命令可以在本目录直接运行。脚本每个仿真步读取一次精确状态，和人工、语音、仅看画面的操作分开标注。1,301 步大约等于 10.84 秒仿真时间，与现实耗时不同。原版继续按整数厘米、动作数排序。可选工具另外检查每次松手是否出自计划中的下探动作，以及后续放置检查是否被替换，保留原版判定。
