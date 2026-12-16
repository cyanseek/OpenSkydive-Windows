# Why did the arm grab a block it had just released?

[Watch both outcomes in 8.4 seconds](https://cyanseek.github.io/OpenSkydive-Windows/timing/) · [All 1,344 runs](../../docs/timing/runs.tsv) · [简体中文](README.zh-CN.md)

At simulation tick **1,248**, the red block has just been released. For one tick the public status still says `lower`. The gripper is empty and close to the block. That also describes the last instant of an approach **before** a pickup.

The controller asks the gripper to close. Two ticks later that command replaces the pending placement check. The fingers touch, but the block center is about 16 mm away vertically at the end of the attempt. The limit is 8 mm. At tick 1,289 the grasp fails.

A controller that remembers holding red skips that command. It finishes the third placement at tick 1,331. Compare [the failure](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.6k-B2Y1R1.g8-GY1R1.yq-GR1) with [the completed run](https://cyanseek.github.io/OpenSkydive-Windows/arm/?lang=en&task=blue-rescue-v1#run=1.0-B1.6k-B2Y1R1.g8-GY1R1). The difference is the last command group. Choose **Play shared run** for the complete replay.

## Run the experiment

Use Node.js 18 or newer at the repository root. No package install, service or GPU is required. Use a new output directory for each reproduction. The original records used Node.js 24.11.1 on Windows.

~~~sh
mkdir timing-results
node experiments/blue-rescue/evaluate.cjs development timing-results/development.json
node experiments/blue-rescue/evaluate.cjs first timing-results/first.json
node experiments/blue-rescue/evaluate.cjs transfer timing-results/transfer.json
node experiments/blue-rescue/report.cjs timing-results
node experiments/blue-rescue/test.cjs
~~~

[The evaluator](evaluate.cjs) uses the published [simulation](../../docs/arm/simulation.js) at 120 Hz. The original [verifier](../../docs/arm/challenge.js) and the [placement audit](../../docs/arm/route.cjs) must both pass. A distinct command stream is replayed once per process. The table keeps every scenario even where several streams are identical. [The report](report.cjs) compares every row with the saved TSV. A mismatch stops the check.

## What changed

Each color only has to be moved once. While the task runs, remember each color the gripper has been observed holding. Skip an early close if the selected color is already in that set. This rule would need a reset in tasks that require picking up the same block twice or recovering from a real drop.

| Controller | First 60 | New 96 | Mean cm on new passes | Mean actions on new passes |
|---|---:|---:|---:|---:|
| 8 mm | 50/60 | 90/96 | 285.867 | 7.000 |
| AUTO | 60/60 | 96/96 | 287.000 | 3.000 |
| G | 59/60 | 94/96 | 286.511 | 5.489 |
| S | 59/60 | 90/96 | 286.400 | 6.600 |
| G + history | 60/60 | 96/96 | 286.521 | 5.438 |
| S + history | 60/60 | 96/96 | 286.438 | 6.417 |

- **8 mm** implements the [published controller](../../docs/arm/BASELINES.md) under observation error. Its original 284 cm result uses exact state and still stands.
- **AUTO** queues all three destinations when it redirects blue. It lets the simulator close the gripper. It uses the fewest actions of these rules.
- **G** uses a rule proposed independently by Gemini. Queue all remaining destinations and close early only when the measured vertical gap is greater than −3 mm and at most 3.8 mm.
- **S** is the rule selected in development. Queue the remaining destinations and close early over yellow and red at a measured gap of at most 4 mm. Every close command preserves the remaining delivery queue.
- **+ history** adds the single check described above. It was designed after inspecting the first 60 cases. Only the 96 new cases test this change on unseen configurations.

Across the new cases, the history check changes two G replays and six S replays. All eight changed outcomes go from failure to completion, and the remaining replays match within each pair. The failures occur on distinct configurations, some with identical action streams. All use the same scene. Compared with AUTO, S with history travels fewer rounded centimeters on 34 of 96 routes and ties on 62. It needs more actions on average. The score rounds each successful run to whole simulated centimeters before averaging.

## Fixed scenarios and selection

Opening action at tick zero is always `blue left`. At the first observed blue carry toward the left, redirect to the right. Policies observe only status, held color, selected color, destination and a noisy vertical gap on an unladen descent over the selected warm-colored block. The measured gap equals the true tool height minus the block center height, plus the stated error. These perturbations change observations and command scheduling only. No clocks, file names, case labels or simulator internals are passed to the policy. The error is constant for a run unless marked alternating, when it starts at +4 mm and changes sign at every sample.

| Split | Observation period in ticks | Command lag in ticks | First sample | Error in mm |
|---|---|---|---|---|
| Development · 12 | 1, 4 | 0, 3 | 0 | −4, 0, +4 |
| First · 60 | 1, 2, 6 | 0, 1, 2, 3 | 0 | −3.5, −1.5, +1.5, +3.5, alternating |
| Transfer · 96 | 3, 5, 7, 8 | 0, 2, 3 | 0, 1 | −4, +4, +3.5, alternating |

The three grids are disjoint. The development sweep tries AUTO, then integer thresholds from 0 to 10 mm over yellow only, red only or both. It keeps a candidate when it completes more cases, breaks ties by lower mean travel on passes, then by fewer actions on passes. Exact ties retain the earlier rule. The initial comparison froze four rules. The two history variants were added after the failure analysis. The snapshot contains 34 × 12 development runs, 6 × 60 comparisons and 6 × 96 transfer runs.

This is a deterministic sensitivity test in one simulated scene. A program executes every rule. There is no live language model, camera-based recognition, physical robot or measured microphone latency in the experiment. The side-by-side clip uses the original physics and command streams, a closer camera, slow motion and pauses.
