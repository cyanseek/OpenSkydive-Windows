# RoboDive Sim · Blue Rescue v1

[Play](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1) · [Replay 321 cm](https://cyanseek.github.io/OpenSkydive-Windows/arm/?task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1) · [Free play](https://cyanseek.github.io/OpenSkydive-Windows/arm/) · [中文](#蓝块急转-v1)

**The arm is taking blue to the wrong tray. Can you turn it around and sort all three in under 321 cm?** Open the challenge or double-click `index.html` offline and select **Try Blue Rescue**. Shared runs wait for **Play shared run**.

1. Press **Start challenge**. Wait for blue to move left. Before the gripper releases it, tap **Blue to the right** or say “Actually, right”. You may pause with Esc.
2. Send both warm colors left in either order. Try “Yellow left, then red left”. Finish all three checks without a missed grip, extra drop or wrong placement.
3. Use **Share run** or **Export**. Submit the link or exported JSON with your input method (human, assisted or scripted) and version. Label edited replays. For a model claim, include its version, prompts and observation interface. Replays alone cannot identify the operator.

**Scoring.** One fixed scene. A pass needs 3/3 and exactly three checked placements, blue first. Shorter total 3D tool travel wins, rounded to the nearest simulated centimeter. Break ties by fewer recorded actions. The opening move counts toward distance. Up to 32 more actions and 60 simulated seconds are allowed. Chained commands count separately, including pause and resume. Idle time is compressed. This measures a simulated route, with idealized gripping and rule-based commands. It does not test physical hardware or speech latency.

## Verify offline

Open **Check replay JSON** in the challenge or use Node.js 18+ from the repository root. No installation of packages, microphone, network or GPU is required for the CLI.

```sh
node docs/arm/verify.cjs "1.0-B1.7s-B2Y1R1"
node docs/arm/verify.cjs robodive-sim.json
node docs/arm/test.cjs
```

The first command returns `{"task":"blue-rescue-v1","passed":true,"sorted":3,"travelCm":321,"actions":3}`. Change the ending to `B2R1Y1` and the same intervention takes 345 cm. A quoted replay URL works too. The CLI reads the fragment locally. Exit codes are 0 for pass, 1 for failed challenge and 2 for malformed input.

The verifier rebuilds the world at 120 Hz from the action stream. Supplied scores, poses and event logs are ignored. In the example, `0-B1` sends blue left at tick zero. At base-36 tick `7s` (280), `B2Y1R1` sends blue right, yellow left and red left. The first non-pause/resume action after the opening must redirect blue during lateral carry or descent, before release. Read [the verifier](challenge.js) and [the physics and replay code](simulation.js). Run the checker from a trusted copy of the project, using only a replay link or JSON from the submitter.

## 蓝块急转 v1

[开始挑战](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1) · [播放 321 厘米回放](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=zh&task=blue-rescue-v1#run=1.0-B1.7s-B2Y1R1)

点「开始挑战」，等蓝块开始向左平移，在松手前点「蓝色改到右边」或说「改到右边」。再选红、黄搬运顺序，把两块都放到左边。可用 Esc 暂停。固定场景，必须三次正确放置，不能失误或多放。夹爪走的仿真总路程按厘米四舍五入，越短越好，同分时动作少者优先。起始动作计入路程，之后最多 32 个动作，限 60 秒仿真时间。组合指令拆开计数，暂停和继续也算。空闲等待会压缩。

投稿请附挑战版本、分享链接或导出的 JSON，注明人工、辅助或脚本操作，改过回放也请说明。若主张模型能力，请附具体型号、提示和观察接口。可在本地打开 `index.html` 进入挑战，点「验证回放 JSON」或在仓库根目录运行上面的命令。复算只读取动作与时序，不能证明操作者身份、语音延迟或真机能力。

### Browser dependencies

The browser uses bundled Three.js and cannon-es under their [respective](vendor/THREE-LICENSE.txt) [MIT licenses](vendor/CANNON-LICENSE.txt). Voice input is optional and may send audio to the browser's speech service. To reproduce the bundles, copy [build.mjs](vendor/build.mjs) into a scratch directory, install `three@0.186.0 cannon-es@0.20.0 esbuild@0.28.2` there and run `node build.mjs`.


[284 cm scripted baseline, controller API and additional release checks · 脚本路线、控制器接口与放置校验](BASELINES.md)
