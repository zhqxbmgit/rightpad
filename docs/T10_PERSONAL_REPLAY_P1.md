# P1　个人动作数字样本与离线回放

2026-12-26 · 仅构造数字 · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [最新交接](NEW_CHAT_HANDOFF.md)

**已完成 P1，停在三路原版判定的离线对照。** 3 场 925 帧、23 个构造段，直接输入、保存后重读两次的逐帧结果一致。可以复查哪一帧开始分歧、何时首次报告、何时中断或恢复。个人模型只有预留接口，未运行。上次本人 DEF 结论仍有效。构造例不能解释某一次本人漏判，也不能推算本人准确率。

## 能看出什么

参考 [r2 一页结果](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/synthetic/summary.md)。下表取第一场，帧号为场内序号。每帧相隔 20 ms 的示例另设送达耗时 12 ms，表内耗时从该段首帧取帧算到首次报告送达。

| 构造段 | 可复核的差异 |
|---|---|
| light-left | 第 218 帧只有中排产生左向候选。A4 未满足峰值或增幅，V5 未进入闭合变化。第 219 帧中排报告左，另两路无报告 |
| right-follow | 三路都判右，两条旧方法在第 235 帧报告，V5 在第 239 帧报告。相差 80 ms，方向一致 |
| right-no-band | 第 348 帧暗带缺失，V5 中断。分数仍可用，两条旧方法在 349 帧报告右 |
| only-motion-support / same-without-motion | 维持分数、暗带、时序和意图相同。提供两眼共同两区运动时 V5 在 389 帧报告右，撤去运动时三路均不报。这只证明该分支可用 |
| stagger-blink / same-start-blink | 另一眼 60 ms 后跟上时，旧两路报告右，V5 未报。把跟上推迟到 120 ms，前 100 ms 的读数与 same-start-right 相同，三路分别在 32、32、112 ms 报右。只看已经收到的相同信息，无法知道后面会怎样变化 |
| missing-eye | 第 433 帧开始变化，434 帧缺眼中断。三路当前尝试的最后证据都截止于 433，不能拿后面恢复的帧充数 |

上述时长仅指构造回放中的报告。没有使用灯保留时长、200 ms 的报告分组或事后标签充当动作、按住和释放证据。没有选定日常闭眼时长。

## 工程与隔离

[入口](../tools/Invoke-Development.ps1)使用新任务名，例如在仓库根目录、已配置本机 SDK 10.0.404 的 PowerShell 进程内执行以下独立验证。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-personal-p1'
.\tools\Invoke-Development.ps1 -Action TestFacePersonalReplay -Task $task
```

- [验证脚本](../tools/Test-FacePersonalReplay.ps1)只编译 [net10.0 控制台项目](../windows/Rightpad.Face.PersonalReplay/Rightpad.Face.PersonalReplay.csproj)，检查显式链接、空本地包源、框架依赖、构建产物和执行前后文件清单。任务目录禁止复用。该入口不提供外部样本导入、取景凭据或可见窗口。
- 编译符号 `PERSONAL_REPLAY` 在回放项目中隔离图像解码、像素取样、旧窗口和依赖观察会话的测试。链接原版 [TailTrio](../windows/Rightpad.Face.Natural/TailTrio.cs)、[SimpleComparison](../windows/Rightpad.Face.Natural/SimpleComparison.cs) 左试验第 0、3 行、[SensitiveBlink](../windows/Rightpad.Face.Natural/LightDiagnostics.cs)、[TailLamps](../windows/Rightpad.Face.Natural/TailLamps.cs) 持续混合模式。第 0 行两眼 A4，第 3 行左 L3、右 A4。三秒显示准备期保留各自参考，旧版只清显示计数。第五版准备不足继续等待。
- [回放适配](../windows/Rightpad.Face.PersonalReplay/Replay.cs)从 [TailMotion](../windows/Rightpad.Face.Natural/TailMotion.cs) 的内中外上下边缘数据开始，复用原有时间窗、共同区域、均值和方向计算。分数按 RFJ1 百分值输入，原版三排内部自行换单位。旧两路遇断序、取帧间隔超过 50 ms 或帧龄超过 100 ms 中断。第五版方向票间隔超过 50 ms 清票，帧间隔超过 65 ms 重新准备，帧龄达到 100 ms 失效。运动窗另按原微秒时钟判断。跳序本身不改变第五版计时。
- [构造器](../windows/Rightpad.Face.PersonalReplay/Fixtures.cs)生成三个独立场，按 [样本契约](../windows/Rightpad.Face.PersonalReplay/Samples.cs) 写入任务的 `evidence/synthetic`。index.json 说明版本、构造来源、用途、左右和方向约定、单位、时钟频率、数量和完整性摘要。frames.json 只存场号、序号、取帧、局部测量及送达时刻、每眼分数、宽度、暗带和区域。缺测为 null，掩码 1/2/4 依次表示内、中、外，掩码外占位值不参与计算。运动窗由回放重建。labels.json 单独保存构造段和意图，只在连续回放后使用。旧真人汇总未参与。
- [逐事件表](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/synthetic/events.csv)共 69 行，[逐帧表](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/synthetic/timeline.csv)共 2775 行。按场号、序号和方法关联。SignalSplit 比较可用性、重置与候选方向，Split 比较新增报告。FirstGate 是首次观察到的限制，可能稍后恢复。StopObserved 无法确定时为 Unknown。End 和 Rearmed 为内部变化结束和重新就绪，不能推断真实输出。共同可用只用于事后统计，不丢弃其他帧。
- [数值回归](../windows/Rightpad.Face.PersonalReplay/ReplayChecks.cs)调用已有 TailLampTests，另查左右镜像、原版分数用例、12/18 ms、50/65/100 ms 临界值及两侧。改变虚拟送达调度速度、逆序播放独立场次、隐藏或调换答案、截去或改变未来，已送达前缀保持一致。时钟和单位不兼容、文件截断、损坏、乱序、矛盾掩码等明确拒绝。

## 验证历史与停止位置

- [r1 回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r1/evidence/replay.log)构建和对照通过。复查发现无报告段的最后证据可能落在中断后的放松期，且只列首次报告分歧。保留该次记录，证据截止和分歧定位以 r2 为准。
- r2 [构建](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/replay-build.log)零警告、零错误。[回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/replay.log)通过 1 倍和 64 倍虚拟调度、60 个未来截断及改写位置、18 个无效输入拒绝检查，补验首次中断截止和标签仅影响事后评价。[清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/replay-files.json)核对 27 份文件。准备期后 475 个时点中，原两路各 428 个、V5 有 442 个、三路共同 420 个可用。按行复核两张表的首报和报告数一致。
- 本轮未加载模型、使用设备、联网传输、训练、发键或写入日常设置。没有运行真人观察程序或改动其默认记录行为。原始图像、真人跨场表现、游戏负载、按住和安全释放未验收。本人愿意在有实际价值时多次配合，取景、连续数字留存和训练仍分别决定。P2 尚未开始。
