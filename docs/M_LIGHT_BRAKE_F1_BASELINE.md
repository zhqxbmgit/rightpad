# M — 平滑轻刹 F1 改造前基准

[正式计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [交接首页](NEW_CHAT_HANDOFF.md) · [文档目录](README.md)

**2026-12-24，F1 通过。** 已封存 03 稳速跟手、01 适度减惯性原版和两套 16 ms 轻刹参照。两次完整离线回放的 20 份对照文件逐字节一致。下一步是计划中的 F2。当前 Windows 日常版仍提供原四模式。没有切换接收器、改设置、重新采样或启动游戏。

## 封存位置

主任务 `20261224-m-light-f1` 在本机 `C:\rightpad-artifacts\test-results` 下。[封存清单](C:/rightpad-artifacts/test-results/20261224-m-light-f1/manifest.json)列出 70 个文件及 SHA-256，已逐一复核。清单本身的 SHA-256 为 `426BC782A33257C0458C34928B923ABB3E7BDA52B62F9AED4987166B99DC5B1D`。目录内的 `inputs` 是原始参考与归一化输入，`sealed` 是归档程序集和符号，`baseline` 是 F2 预期，`tools` 是本轮工具副本，`evidence` 保存日志和统计。以后使用独立任务输出，禁止用新算法覆盖这些参照。

| 参考来源 | 确认方式 |
|---|---|
| 12 月 22 日 01／03 交付版 `20261222-daily-0103d` | [历史算法复跑](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/20261222-daily-0103d-lake.txt)与[源文件校验](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/20261222-daily-0103d.log)。只作为算法层历史对照。 |
| 改造前日常版 `20261223-dualgain-04` | [正式路径 DLL](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/daily.json)与归档候选、测试目录中的 Receiver DLL 哈希相同。PDB 标识与程序集匹配，当前工作区的 LakeMotion、LakeWeights、ResampledMotion、ZhqTrackpadDynamics 四个文件都与[日常版编译记录](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/20261223-dualgain-04.log)一致。03 和 01 调度层取此版。 |
| r15 的 A 档 `20261224-mtrial-r15` | [归档核对](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/20261224-mtrial-r15.log)。明确从默认 20 ms 选到 Light16，按 15/15 回放。独立调用归档测试程序集的 `TrialSuite.Compare` 核对。 |
| r16 的 A 档 `20261224-mtrial-r16` | [归档核对](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/20261224-mtrial-r16.log)。Light16，10/10。另用 `TrialSuite.AtGain(...,10)` 核对，避开仍按 15 倍执行的通用入口。 |

[四对程序集哈希](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/pins.txt)每行依次为任务、Receiver DLL 和原测试 DLL。四版的 LakeMotion、LakeWeights 编译源摘要均相同。12 月 22 日的 ResampledMotion 与当前有差异。两份轻刹版的 ResampledMotion、ZhqTrackpadDynamics 均与各自临时源码相符，同日常版有预期差异。新工具使用独立测试进程和程序集目录，未调用接收器应用入口。

## 第一层　03 和 01 算法逐步对照

找回 [ReceiverPair 原始 reference.bin](C:/Users/zhq/.codex/visualizations/2026/12/21/01a296c5-af29-76d3-b13f-8d091c8c9973/ReceiverPair/reference.bin)，已按字节[另存一份](C:/rightpad-artifacts/test-results/20261224-m-light-f1/inputs/reference.bin)，共 1,128,660 字节。每步含接触开始标记、二维增量、是否按住及 01、03 的预期整数输出。按原始顺序逐条调用 [LakeReplay](../windows/Rightpad.Receiver.Tests/LakeReplay.cs) 和独立余量检查。

- 每个版本均为 **63 次接触，43,410 步，03 错误 0，01 错误 0**。两档之间有 26,131 步输出不同，与历史记录一致，足以区分两个模式。
- 原文件只含整数预期。新增 [layer.csv](C:/rightpad-artifacts/test-results/20261224-m-light-f1/baseline/20261223-dualgain-04/layer.csv) 记录两轴整数及两轴小数余量，四版结果逐字节一致。四版调用同一组输入，不累计成更多独立样本。

## 第二层　从触摸包到输出回调

[输入集](C:/rightpad-artifacts/test-results/20261224-m-light-f1/inputs/cases.jsonl)由 [Cases.cs](../tools/Rightpad.MBaseline/Cases.cs) 生成。六批小米 14 旧存档分别核对摘要、来源、屏幕、接触数和报告数。共 60 项、99 笔、5,425 条报告。保留每项内抬指与再次落指间隔，以手机时间差模拟即时送达及 16 ms 批量送达，两种各 60 项。第二次从原始存档重新导入后与封存输入按字节一致。两种送达方式来自同一批手势。没有将最近的浮窗体验日志当成逐点手势。

另有 13 个共同合成场景，覆盖二维倍率、慢推、匀速、反向、斜折、长按、快抬、再点、再落指续动、迟醒、长停顿、取消和发送会话更换。03／01 另加按住期间和收尾期间互换模式两个场景。轻刹参照固定在 A 档。所有组均为 12 ms 重建、250 Hz、固定横纵倍率，30 是显式倍率，未触发真实游戏识别。

| 参考组 | 每轮场景 | 逻辑步数 | 非零输出回调 |
|---|---:|---:|---:|
| 03，10/10 | 135 | 101,231 | 31,963 |
| 03，15/15 | 135 | 101,231 | 35,449 |
| 03，30/30 | 135 | 101,231 | 41,406 |
| 01，10/10 | 135 | 101,231 | 32,002 |
| 01，15/15 | 135 | 101,231 | 35,492 |
| 01，30/30 | 135 | 101,231 | 41,203 |
| r15，15/15 | 133 | 84,160 | 29,965 |
| r16，10/10 | 133 | 84,090 | 27,144 |
| **合计** | **1,076** | **775,636** | **274,624** |

见[每组日志](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/coverage.txt)和[逐场景汇总](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/cases.csv)。每轮都以模拟时钟执行，以下时间仅适用于指定输入。

- 各组 `scale` 输入为 (+11, −7)。10 倍输出 (+110, −70)，15 倍 (+165, −105)，30 倍 (+330, −210)。两档轻刹各有 120 个手机回放用例与原测试程序集的输出时刻和两轴增量逐一相同。
- 03／01 共 12 个切换场景，分别在第 321 或 980 ms 请求切换，均在第 1,380 ms 原动作结束时生效，下一笔已使用目标模式。这一时间取决于脚本中的抬指时刻。
- 每组日志的 `missed=71` 来自两段人为跳过唤醒，分别 4 和 67 个周期。其他场景为零。保留超过现有 03／01 补算上限时的中止清理行为。
- 模拟时钟频率 1 MHz，以 1 ms 为唤醒检查步长，同一时刻先交付输入再执行到期的计算。[Program.cs](../tools/Rightpad.MBaseline/Program.cs) 直接调用触摸包处理、调度和输出回调，使用内存接收位移。未经过 Android、真实网络、手势分类、HID 驱动、显示器或游戏，不能据此判断端到端延迟或命中率。

## 复跑与首次差异

[运行脚本](../tools/Rightpad.MBaseline/Replay.ps1) 使用项目 NewTask 隔离产物，在仓库根目录以 PowerShell 7 和项目指定的 .NET SDK 10.0.404 运行。以下复核只读取已封存的输入和程序集。每次创建新任务，无需再次访问手机存档。

```powershell
$source = '20261224-m-light-f1'
$task = 'm-f1-review-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
& .\tools\Rightpad.MBaseline\Replay.ps1 -SourceTask $source -Task $task
$matchesF1 = @(& .\tools\Rightpad.MBaseline\Compare.ps1 -ExpectedTask $source -ActualTask $task)
if ($matchesF1.Count -ne 20) { throw 'Incomplete F1 comparison' }
```

[比较器](../tools/Rightpad.MBaseline/Compare.ps1)检查四份算法层文件和八组各两份运动链文件。主任务的[逐文件摘要](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/matches.json)已与完整回放 `-c` 和 `-d` 分别复核。为验证差异定位，在独立 `-negative` 副本中让第 2 步的 03 横向值增加 1，工具准确拒绝第 3 行并打印[预期与实际](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/detected.txt)。初次依赖装载和单参数传递失败分别保留在 `-a`、`-b`，见[修正记录](C:/rightpad-artifacts/test-results/20261224-m-light-f1/evidence/attempts.txt)。

### F2 接续要求

1. F1 脚本只复跑历史程序集。F2 要用独立候选适配器读取同一份封存输入，调用正式新 M 入口及 03／01 入口。在新的任务中导出候选文件，不能把再次运行旧版计作新算法通过。候选来源、哈希、运行参数单独记录。
2. 比较 03 和 01 时以日常版目录为准。新 M 的 10 倍对 r16，15 倍对 r15。每组 `模式-倍率.csv` 包含案例、模拟微秒、按下／抬起／输出／空闲／切档事件、接触编号、模式、dx、dy、自然余量和漏周期。检查每次非零回调时间及首步、最后一步、释放和重置顺序。
3. `模式-倍率-steps.csv` 保留逻辑时间的 Position、Logical 和 Reset。Logical 的 x、y 为位移，a、b 为当步两轴余量，包含零输出步。迟醒时区分计划时间和实际唤醒时间。内部诊断结构如有变化，单列解释，严禁用总位移相同掩盖输出、时间、余量或生命周期差异。
4. 每种模式遇到差异先报告输入名、时间、预期与实际。坚持用旧版作预期，F2 只处理推荐档移植，500 Hz 和可调范围属于 F3。
