# Tiny 3 约 40 厘米双眼同场对照

2026-12-16 晚。本人已移动 Tiny 3，目标约 40 厘米，程序不会测距、移动镜头或改变变焦。**本人选择 A 后已完成 r5 一次 15 路观察，并选择“都按提示做了”。** 此次授权已用完，不自行重开。未开启 3AE 或 T10-4。

## r5 实际结果

[近距离构造回归](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/near-offline.log)、[隔离接入](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/integration-offline.log)、[模型空目标](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/unprompted-model.log)、[采集模拟](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/camera-offline.log)、[模型收到的旋转色块及停止握手](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/observation-pipeline.log)均通过。[真人运行日志](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/observation-view.log)显示窗口 Complete，摄像头和模型均 ack=True、forced=False、code=0，运行前后文件清单通过。userStop=True 表示正常完成时上层发出停止信号。没有录像、训练、模拟或实际发键。

本人保留的[本机统计](C:/rightpad-artifacts/test-results/20261216-222013-371-face-near-r5/evidence/observation-01/observation-summary.txt)为 FEEDBACK Confirmed，SHA-256 为 `FA2D1AF3AC055394AA1100949FB0F78310A78375259FFE64C220A356DCE87D7D`。四次动作依次右、左、左、右。按预先约定的配对规则区分以下结果。

- Standard70 在四个约 5 秒的动作时段各报一次同侧，无错侧或重复，三个自然观察时段未报。两个自然时段存在中断或跨界，不足以推断长期误报率。
- 首次右眼提示时有之前的变化跨界，配对时间内又有两段变化。首段约在提示后 427 毫秒开始，持续 281 毫秒，Standard70 在重新睁眼时停止，后续右侧候选不能补算。其余三次首段同向，从变化起点到候选送达约 252、207、214 毫秒。其中左一和右二均有多段变化。**仅左二可唯一配对**，由 Standard70 报对。不能据此报告 100% 或 75% 准确率。
- 其余六路间距与联合方法两次左眼时段均无候选，两次右眼时段各报右一次。Geometry50、Geometry80 在首个有中断的自然时段各报右一次。四路模板与线性示例、四路早期策略均未报方向，未训练过个人模型。
- 对照[旧机位 3Q 第二场](C:/rightpad-artifacts/test-results/20261216-160111-791-face-t10-3q-r3/evidence/repeat-02/eyecompare-view.log)，同为 1080p60，变焦原始值 0。左右眼宽中位由 54.7、54.1 像素增至 104.8、114.2。眼区亮度差异增大，无法单独归因于距离。50.037 秒取景 3002 帧，2587 次模型回包均找到脸，平均约 51.7 次/秒，旧场为 59.36 次/秒。有效评估段的帧龄中位 29.5 毫秒，P95 为 39.4 毫秒。机位、光线、旋转处理和测试流程均有差别。

建议保留机位及 Standard70，下一步如获授权，先做独立左右指示灯，观察自然使用下的触发、重复与恢复。持续按住、松开和游戏体验尚未验证。无需改变自然跟眯动作。

## 闭眼持续时间同帧对照

2026-12-16 晚，本人反馈右眼仍稍难触发，希望闭眼保持一定时间再触发，选择 A。此次仅在隔离窗口亮灯计数。B1、B2、B3 分别等待 80、120、180 毫秒。没有准备倒计时，无提示动作。窗口里只显示三行，亮底表示当前满足保持条件，结束后数字短暂变色。清零只影响显示。本人点“保留统计并关闭”才写数字汇总，含隐藏的即时对照。无影像、逐帧轨迹、训练或按键。

### 判定和统计

- [方向](../windows/Rightpad.Face.Natural/LightDiagnostics.cs)统一取左右 L3，峰值至少 0.42、增幅至少 0.15、相比另一侧的增幅领先至少 0.05，连续 12 毫秒后确认方向。沿用 220 毫秒的初始判定窗口。即时对照记录每次确认。它和上一场 R2 的右眼条件不同。
- [持续时间](../windows/Rightpad.Face.Natural/BlinkDurationStudy.cs)从本次连续达标的第一帧取帧时刻算起，包含最初 12 毫秒。阶段二允许另一眼自然跟眯。到时仍须目标眼分数至少 0.42、增幅至少 0.15、增幅领先至少 0.01。信号暂落在触发与释放条件之间可以继续计时，须在新的有效帧再次达标才触发。单侧未恢复前不重复、不转交。每档仅计一次，三档共享同一方向和起点。
- 本轮体验参数由开发端选定。目标眼分数降到 0.33 或以下、增幅回落到 0.12 或以下，或原有恢复条件成立，结束本次保持。两眼分数都达到 0.90 时按双闭风险取消，另一侧增幅反超至少 0.05 时取消。缺脸、断序、取帧间隔超过 50 毫秒或交付时帧龄超过 100 毫秒均中断。到时恰好睁眼不补触发。上述信号是模型分数，不能直接解释为实际眼皮闭合百分比。
- 每档 filteredL、filteredR 是即时报告中没有达到该档触发条件的次数。停止原因按释放、双闭风险、反向、中断、结束分列。releasedBefore 仅为 Released 中在时限前已观察到释放的子集，不能重复相加。未报不等于消除误触，触发也不等于命中。首报耗时从同向首次达标取帧算到触发帧送达，含模型处理，不含实际按键或游戏。
- [构造测试](../windows/Rightpad.Face.Natural/BlinkDurationTests.cs)覆盖双侧、跟眯、边界、恢复、清零、双闭、反转、中断、帧龄、超时与收尾。初始判定窗口不截断已经确认方向的持续计时。保留[第一次检查](C:/rightpad-artifacts/test-results/20261216-233903-699-face-hold-check-r1/evidence/hold-check.log)及[补充提前释放统计后的复测](C:/rightpad-artifacts/test-results/20261216-233929-094-face-hold-check-r2/evidence/hold-check.log)。

### 持续时间第一场

2026-12-16 晚，face-hold-r1 [构建](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/integration-build.log)零警告零错误。[构造对照](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/near-offline.log)、[集成回归](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/integration-offline.log)、[官方模型与模拟采集组合检查](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/observation-pipeline.log)通过。[真人运行](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/observation-view.log)为 1080p60、顺时针 36°、不镜像。取景 65.298 秒，3919 帧，3629 次模型回包，窗口 Stopped。摄像头和模型均 ack=True、forced=False、code=0，确认进程消失，运行前后文件清单通过。

本人选择保留[数字汇总](C:/rightpad-artifacts/test-results/20261216-233938-567-face-hold-r1/evidence/observation-01/hold-summary.txt)，SHA-256 为 `F6B7EE538587CD2A061794D7B2132E49D7AE90A914F29D7970B545E3664F3D93`。3628 帧进入统计，3 帧无效，未清零。三档均无同段双侧或同侧重复。

| 判定 | 左眼 | 右眼 | 合计 | 较即时少报 | 时限前观察到释放 | 其余释放 | 反向 | 首报耗时中位数 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 即时对照 | 16 | 36 | 52 | — | — | — | — | 44.9 毫秒 |
| B1 80 毫秒 | 14 | 31 | 45 | 7 | 1 | 4 | 2 | 112.6 毫秒 |
| B2 120 毫秒 | 11 | 28 | 39 | 13 | 4 | 6 | 3 | 161.7 毫秒 |
| B3 180 毫秒 | 10 | 24 | 34 | 18 | 9 | 6 | 3 | 212.1 毫秒 |

三档在已经确认方向的动作中，均无因双闭风险、中断或窗口结束而未触发的记录。其余释放表示第一次观察到释放时已到时限或以后，不能据此证明在时限当刻仍有效闭眼。B2 相比 B1 少 6 次，B3 相比 B2 再少 5 次。即时对照与各档均无意图标签，不能把少报都算作过滤误触，不能按左右计数断言哪边更灵敏。是否选择某档待本人体验反馈，未接按键。

**持续时间第一场后本人反馈（2026-12-16 晚）。** “正常眨眼容易误触”。当前体验版的防误触表现未获认可。尚未指明哪一档或哪一眼，也无逐次意图标签，不能把总数变化当成误触改善。暂停将 B2 推荐为默认值，未接键。

当前两眼增幅差达到 0.05 并满足初始条件 12 毫秒即可确认方向。之后增幅差缩小不会直接停止计时，到时只需同侧再领先 0.01 并满足目标眼强度要求。双眼分数同帧均达到 0.90 才标记双闭风险。三档的 Both 取消数均为 0，不能据此推断没有正常眨眼。可能存在双眼同步变化中短暂的先后差被接受、重新睁开时补触发等情形，现有汇总无法定位具体过程。建议下一步先在隔离对照中排查这两类情况，允许另一眼自然跟眯，分别统计自然看屏幕和主动闭眼时段。尚未实施或授权新一场。

## L3 右眼灵敏度同帧对照

2026-12-16 晚，本人认可 L3 的左眼体验，右眼稍难触发，选择 A。沿用同一份官方模型的左右眼原始分数。三行左眼均用上场 L3（0.42、0.15、0.05、12 毫秒）。右眼最低峰值 0.46、最低增幅 0.18、确认时间 18 毫秒不变。仅调整右眼相对各自放松时的增幅要领先左眼多少，当前版 L3 为 0.08，R1 为 0.07，R2 为 0.06。

沿用左眼对照的分段和恢复方法。L3 对 R1、L3 对 R2、R1 对 R2 均逐段比较。addR 表示前一行未报、后一行报右，missL 表示前一行报左、后一行未报，LtoR 表示同段从左改报右。即使左眼参数完全相同，右眼先达到条件也可能阻止左眼报告。无逐次意图标注，新增触发不等于命中。

[首次构建](C:/rightpad-artifacts/test-results/20261216-232831-790-face-right-check-r1/evidence/integration-build.log)因新测试与原 RightComparisonTests.cs 同名而失败。新测试改为 [RightSensitivityTests.cs](../windows/Rightpad.Face.Natural/RightSensitivityTests.cs)，恢复原文件并核对与 face-left-r2 清单的 SHA-256 一致。[第二次检查](C:/rightpad-artifacts/test-results/20261216-233025-352-face-right-check-r2/evidence/right-check.log)将只有 R2 触发的情形误当成三套均已触发。改用三套均已触发的前提验证清零后单帧放松不能重新触发。[第三次构造回归](C:/rightpad-artifacts/test-results/20261216-233044-404-face-right-check-r3/evidence/right-check.log)通过，覆盖右眼差值边界、原 L3 逐帧一致性、双眼同步、方向反转、中断和恢复。

### 右眼对照第一场

2026-12-16 晚，face-right-r1 [构建](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/integration-build.log)零警告零错误。[构造对照](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/near-offline.log)、[集成回归](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/integration-offline.log)、[官方模型与模拟采集](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/observation-pipeline.log)通过。[真人运行](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/observation-view.log)为 1080p60、顺时针 36°、不镜像，取景 69.487 秒，4170 帧，3817 次模型回包，窗口 Stopped。摄像头和模型均 ack=True、forced=False、code=0，退出后已确认进程消失，文件清单核验通过。

本人选择保留[本机数字汇总](C:/rightpad-artifacts/test-results/20261216-233055-170-face-right-r1/evidence/observation-01/right-summary.txt)，SHA-256 为 `0B69B69021B4CE2A8D5ACA8E38351CA54580B94E4BE48F3D79825352699F1656`。3817 帧进入统计，2 帧无效，未清零。81 个分数段无截断，52 段均未报。

| 方案 | 右眼增幅领先要求 | 左眼 | 右眼 | 相对 L3 新增右眼段 | 首报耗时中位数 |
| --- | --- | --- | --- | --- | --- |
| L3 当前版 | 0.08 | 16 | 10 | — | 90.9 毫秒 |
| R1 轻微增强 | 0.07 | 16 | 10 | 0 | 90.9 毫秒 |
| R2 适度增强 | 0.06 | 16 | 13 | 3 | 99.4 毫秒 |

R1 与 L3 的逐段方向完全一致。R2 保留 L3 全部 26 段并多报右眼 3 段。三套均无同段双侧或同侧重复。首报耗时按各自触发段汇总，不能据此判断 R2 对同一动作是否更慢。优先结合本人对右眼轻松程度、正常眨眼和方向的反馈评估 R2。未将触发次数增幅当成成功率提升，未接键，不自动重开。

**右眼对照第一场后本人反馈（2026-12-16 晚）。** “触发还是有一点点困难，而且我希望闭眼持续一定时间再触发，不然有可能误触。”结合本场目标，优先改善右眼起始识别，保留已认可的左眼灵敏度。两眼的主动单眼动作均需考虑持续闭合后再触发。本人没有指定具体时间，也未确认 R2 新增三次属于主动动作或误触。

当前体验版的 12／18 毫秒是同向证据确认时间，220 毫秒是最初的判定窗口。后续方案应区分方向判定与闭合保持，参考[既有触发延时规则](FACE_ACTIONS.md#参数)，从首次有效达标的取帧时间起算。允许另一眼自然跟眯，避免要求全程维持最初的两眼差值。到时仍需有效、同侧达标，提前放松不补触发。避免重叠累加多次延时。具体参数及真人效果待验证，未改代码或设置。

## A4 左眼灵敏度同帧对照

2026-12-16 晚，依据本人对 A1 误触和 A4 右眼更易触发的反馈，选择 A。一次取景共用官方模型输出的两个闭眼分数。第一行是现有 A4，后三行仅在左眼相对放松时的增幅领先时调整判定条件。四路右眼都沿用 A4。其他判定共用[原逻辑](../windows/Rightpad.Face.Natural/LightDiagnostics.cs)，包括每侧独立的放松参考、220 毫秒窗口、方向反转保护和连续两帧放松后恢复。

| 窗口行 | 两眼较高分至少 | 最大增幅至少 | 增幅领先至少 | 连续满足至少 |
| --- | --- | --- | --- | --- |
| A4 当前版 | 0.46 | 0.18 | 0.08 | 18 毫秒 |
| L1 小差值 | 0.46 | 0.18 | 0.06 | 18 毫秒 |
| L2 轻闭眼 | 0.42 | 0.15 | 0.06 | 18 毫秒 |
| L3 快速轻闭 | 0.42 | 0.15 | 0.05 | 12 毫秒 |

[同帧统计](../windows/Rightpad.Face.Natural/SimpleComparison.cs)从最高分达到 0.42 开始，连续两帧低于 0.41 结束。中断或结束时未完的段计入 cut。分段只为比较，不参与判定。旧 A1～A4 统计从 0.46 起算，不能直接横比两场耗时。清零只清显示。和 A4 对照时 sameL、sameR 表示同侧，add 表示 A4 没报而新方案报了，miss 反之。RtoL 指 A4 报右而其他方案报左，LtoR 反之，任一方同段两侧都报则记 mixed。无逐次意图标签，新增左眼触发可能包含自然眨眼。

[构造测试](../windows/Rightpad.Face.Natural/LeftComparisonTests.cs)覆盖左右互换、短暂领先、轻闭、两眼同步、恢复、断帧、超时和清零。右眼门槛不变，仍可能因左眼较早占用一次动作或发生方向反转而少报右眼。用两种构造动作分别验证 RtoL 和 missR 能被记录。仍只亮灯计数，无录像、训练或按键。

### 左眼对照第一场

2026-12-16 晚，face-left-r1 的[构建](C:/rightpad-artifacts/test-results/20261216-231545-082-face-left-r1/evidence/integration-build.log)零警告零错误，[四路构造测试](C:/rightpad-artifacts/test-results/20261216-231545-082-face-left-r1/evidence/near-offline.log)、[官方模型和模拟采集组合检查](C:/rightpad-artifacts/test-results/20261216-231545-082-face-left-r1/evidence/observation-pipeline.log)通过。[真人运行](C:/rightpad-artifacts/test-results/20261216-231545-082-face-left-r1/evidence/observation-view.log)为 1080p60、原始画面顺时针 36°、不镜像。取景 78.122 秒、4690 帧，4242 次模型回包。窗口 Stopped，摄像头和模型都 ack=True、forced=False、code=0，退出后核对两个进程均已消失，文件清单通过。

本人选择保留[数字汇总](C:/rightpad-artifacts/test-results/20261216-231545-082-face-left-r1/evidence/observation-01/left-summary.txt)，SHA-256 为 `831BFCF303ED69B7810229ACA856AF275765ADB2E9F02108F3F6F6D7872DB94F`。4241 帧进入统计，2 帧无效，未清零。98 个分数变化段中含 1 个截断段，62 段四路均未报。

| 方案 | 左眼 | 右眼 | 相对 A4 新增左眼段 | 相对 A4 少报右眼段 | 首报耗时中位数 |
| --- | --- | --- | --- | --- | --- |
| A4 | 10 | 18 | — | — | 90.5 毫秒 |
| L1 | 14 | 18 | 4 | 0 | 89.1 毫秒 |
| L2 | 14 | 18 | 4 | 0 | 89.1 毫秒 |
| L3 | 18 | 18 | 8 | 0 | 86.7 毫秒 |

三套均保留 A4 左 10 段、右 18 段，方向一致。没有同段双侧触发或同侧重复。L3 覆盖全部 36 个至少一路触发的段。各行耗时基于各自有报告的段，无法据此断言同一动作快了多少。L1 只调一项就多报 4 次，L2 继续放宽未增加总数。L3 的领先要求和确认时间同时变化，不能单独归因。左、右各 18 次不代表识别率相等。先结合本场本人自然眨眼时的体验，在 L1 与 L3 之间取舍。不自动开下一场或发键。

### 左眼对照第二场

2026-12-16 晚，本人要求再来一次。face-left-r2 的[构建清单](C:/rightpad-artifacts/test-results/20261216-232109-979-face-left-r2/evidence/unprompted-integration-files.json)与第一场在项目内的 51 个文件路径、SHA-256 全部一致。[四路构造测试](C:/rightpad-artifacts/test-results/20261216-232109-979-face-left-r2/evidence/near-offline.log)和[官方模型组合检查](C:/rightpad-artifacts/test-results/20261216-232109-979-face-left-r2/evidence/observation-pipeline.log)通过。[真人运行](C:/rightpad-artifacts/test-results/20261216-232109-979-face-left-r2/evidence/observation-view.log)保持 1080p60、顺时针 36°、不镜像。取景 102.189 秒，6136 帧，5610 次模型回包。窗口 Stopped，摄像头与模型均 ack=True、forced=False、code=0，退出后两进程已消失，文件清单通过。

本人选择保留[数字汇总](C:/rightpad-artifacts/test-results/20261216-232109-979-face-left-r2/evidence/observation-01/left-summary.txt)，SHA-256 为 `2B46B9632C686CC85FE6A1F5F8A0E24A9817CCC39871970C1A561314185683B0`。5610 帧进入统计，2 帧无效，未清零。121 段中无截断，69 段均未报。

| 方案 | 左眼 | 右眼 | 相对 A4 新增左眼段 | 首报耗时中位数 |
| --- | --- | --- | --- | --- |
| A4 | 25 | 11 | — | 138.7 毫秒 |
| L1 | 32 | 11 | 7 | 121.8 毫秒 |
| L2 | 32 | 11 | 7 | 121.8 毫秒 |
| L3 | 41 | 11 | 16 | 104.6 毫秒 |

两场合计，A4 左 35、右 29。三套增强方案均保留这 64 段的原方向，没有同段双侧或同侧重复。L1、L2 均新增左眼 11 段，L3 新增 24 段。L2 继续降低分数和增幅要求，两场触发总数都与 L1 一致。各自的首报耗时分布包含不同的动作段。自由体验没有逐次意图标注，不能据此换算成功率或判定 L3 新增触发中有多少属于自然眨眼。未接键，不自行重开。

**第二场后本人反馈（2026-12-16 晚）。** 本人选择 A，认可 L3，未感到明显误触。本人补充“右眼触发有一点点困难 左眼比较灵敏”。此前右眼较容易触发是原 A4 的体验。L3 只放宽了左眼，右眼仍用 A4 的条件。两场中 L3 均保留了 A4 的全部右眼报告，但两套都漏掉的动作无法从汇总识别。此反馈不代表已测得零误触。

建议以 L3 为体验基准，保持左眼不变，若本人选择继续，先只小幅放宽右眼相对放松状态的增幅领先要求，并与现有 L3 同帧比较。未变更判定参数，未开启新一场。

## A1～A4 简化判定同帧对照

2026-12-16 晚，本人要求再来一次。第二场 face-simple-r3 保持第一场源码、模型和参数，使用新任务通过[构造对照](C:/rightpad-artifacts/test-results/20261216-230657-495-face-simple-r3/evidence/near-offline.log)和[组合检查](C:/rightpad-artifacts/test-results/20261216-230657-495-face-simple-r3/evidence/observation-pipeline.log)。[取景](C:/rightpad-artifacts/test-results/20261216-230657-495-face-simple-r3/evidence/observation-view.log) 84.085 秒，5048 帧，4634 次模型回包，窗口 Stopped，两进程均正常退出。本人选择保留[第二场汇总](C:/rightpad-artifacts/test-results/20261216-230657-495-face-simple-r3/evidence/observation-01/simple-summary.txt)，SHA-256 为 `D78881461E4207EE5D3A98D40CB94DDFD6EA811312B13FC7819C254D0DFB09A4`。80 段分数变化，7 段均未报，未清零。A1 左 84、右 92，71 个报告段中 67 段双侧，38 次同侧重复。A2 左 11、右 18，A3 左 9、右 15，A4 左 9、右 18。后三套均无同段双侧或同侧重复。各自首报耗时中位数依次为 59.8、144.2、170.8、79.7 毫秒。

第二场 A2 和 A4 同向 21 段，独有各 8、6 段。两场合计 A2 报 46 次、A4 报 45 次，共同 32 段均同向，独有各 14、13 段。A3 两场 31 段均有 A2 同向报告。没有逐次意图标注，不能以触发数判断命中率。两场 A4 首报中位数均更低，未测同一动作的配对时间差。

**第二场后本人反馈。** A1 正常眨眼就触发，基本都是误触。本人明确认为 A4 体验更好，右眼明显更容易触发。以 A4 为后续比较基准，排除单独采用 A1。A4 第一场左 9 右 9，第二场左 9 右 18。两侧分别更新放松参考，使用同一组判定门槛。汇总没有分侧尝试数，无法计算左右成功率或判定具体原因。建议优先保留右眼手感，评估左眼跟眯时的两侧变化差和持续时间，不默认降低两侧门槛。未改算法，不自动重开。

2026-12-16 晚，face-simple-r2 [构建](C:/rightpad-artifacts/test-results/20261216-230145-498-face-simple-r2/evidence/integration-build.log)及[构造对照](C:/rightpad-artifacts/test-results/20261216-230145-498-face-simple-r2/evidence/near-offline.log)、[官方模型与模拟采集](C:/rightpad-artifacts/test-results/20261216-230145-498-face-simple-r2/evidence/observation-pipeline.log)通过。[真人体验](C:/rightpad-artifacts/test-results/20261216-230145-498-face-simple-r2/evidence/observation-view.log)取景 60.156 秒，3610 帧，3308 次回包。状态 Stopped，两个进程均确认释放，未强制结束。本人选择保留[本机汇总](C:/rightpad-artifacts/test-results/20261216-230145-498-face-simple-r2/evidence/observation-01/simple-summary.txt)，SHA-256 为 `2B1ACE5B9EF0224FCB235C703ECB4A83C1DB7317F30D14F208A07CF8E7A2838A`。3307 帧进入比较，2 帧无效。82 段分数变化含 1 段截断，9 段四路未报。没有清零。

| 方案 | 左 / 右次数 | 有报告的段数 | 双侧段数 | 同侧重复数 | 首报耗时中位数 |
| --- | --- | --- | --- | --- | --- |
| A1 | 91 / 97 | 71 | 68 | 49 | 49.7 ms |
| A2 | 9 / 8 | 17 | 0 | 0 | 176.0 ms |
| A3 | 2 / 5 | 7 | 0 | 0 | 191.0 ms |
| A4 | 9 / 9 | 18 | 0 | 0 | 110.5 ms |

A2 和 A4 同向 11 段，无相反方向，各自独有 6 段和 7 段。A3 的 7 段均与 A2 同向。耗时样本集合不同，不能把中位数之差作为同一动作提速。A2 最长 1390.5 ms，分位数直方图在 1000 ms 封顶。可能包含连续动作未被分开，缺少逐次意图标签。A1 不宜直接用于区分左右眼。保留 A2 作为最简候选和 A4 作为体验基准，待本人反馈。未发键，不自行追加测试。

本人看过官方原始分数后反馈，主动闭眼时两眼分数都会升高，主动一侧明显更高。本人选择 B，希望简化算法。用同一对官方原始分数同时运行[四种方法](../windows/Rightpad.Face.Natural/SimpleComparison.cs)。不需要准备动作或手工调参。按本人左右眼显示次数，亮灯保留 1.2 秒，因此相邻动作可能在屏幕上同时亮。只有本人选择保留才在本场独立目录保存 simple-summary.txt，包含清零显示前的统计。未接入按键。

| 方法 | 本次实验规则 |
| --- | --- |
| A1 单眼阈值 | 每眼独立从低于 0.60 到达到 0.60 计一次，两眼均可报告 |
| A2 两眼差值 | 较高侧至少 0.60，较低侧至少低 0.10。报告后等两侧都低于 0.60 才能再次报告 |
| A3 短暂确认 | A2 的分数要求，同向连续满足至少 25 毫秒，双眼连续两帧低于 0.45 后可再次报告 |
| A4 高灵敏度 | 复用 r3 的 SensitiveBlink，使用同帧官方分数乘 100。取消与旧版并行时的阶段切换，持续运行。没有额外眼睑或眯眼几何检查 |

帧间隔超过 50 毫秒、缺帧、无有效目标或读数超过 100 毫秒时中断连续判定。比较汇总独立按两眼峰值达到 0.46 开始、连续两帧低于 0.41 结束分段。cut 含中断及结束时未恢复，none 为四路都未报告。both 为同段出现两侧，repeated 为段内同侧额外次数。firstDeliveryMs 从公共分段开始帧采集到首报帧送达判定端，未计界面刷新或按键时延。相同段内的两方法按同侧、反向、含双侧和各自独有统计。变化包含自然眨眼。方向是否符合主观意图、自然误触以及漏报不能仅凭报告次数认定。

首轮[离线失败](C:/rightpad-artifacts/test-results/20261216-230048-220-face-simple-r1/evidence/near-offline.log)。[定位记录](C:/rightpad-artifacts/test-results/20261216-230122-215-face-simple-check-r1/evidence/simple-check.log)表明测试少计间隔异常后仍处于高分的未完成段，四路均未再报。改为要求五段含一段截断、一段未报，[专项复测](C:/rightpad-artifacts/test-results/20261216-230136-269-face-simple-check-r2/evidence/simple-check.log)通过，未改判定条件。

## MediaPipe 原始分数体验

2026-12-16 晚，face-official-r1 已完成[原值传递检查](C:/rightpad-artifacts/test-results/20261216-225330-083-face-official-r1/evidence/near-offline.log)、[官方模型色块验证](C:/rightpad-artifacts/test-results/20261216-225330-083-face-official-r1/evidence/observation-pipeline.log)和[一次本人体验](C:/rightpad-artifacts/test-results/20261216-225330-083-face-official-r1/evidence/observation-view.log)。确认 DIRECT RFB1，取景 21.011 秒，1258 帧，1109 次回包。窗口提前停止，采集和模型均正常退出。官方运行环境清单前后核验通过。未保留个人读数，不据此推断动作是否可分。未执行 H1～H4。

本人要求直接体验未修改的官方 MediaPipe。使用已核验的 T08-3 MediaPipe 1.4.0 与 face_landmarker.task，单人、VIDEO、CPU，启用官方表情系数输出。保留 Tiny 3 1080p60、顺时针 36°、不镜像和输入 RGB 格式转换。使用项目自建的[取数适配器](../tools/Rightpad.Face.Worker/natural.py)及[显示窗口](../windows/Rightpad.Face.Natural/OfficialScores.cs)，不更改官方包、DLL 或模型。

RFB1 按名称取 face_blendshapes 中 eyeBlinkLeft、eyeBlinkRight 的 score。实时窗口按 0～1 显示四位小数，不经过 rightpad 眼睑几何、校准、阈值、左右比较、平滑、计时判定或触发逻辑。最高值各自独立，供睁眼后查看，可清空。未检测到时显示横线，分数不代表眼睑闭合百分比或按键意图。仅留运行与退出状态日志，不保存个人分数、最高值、图像或轨迹。不训练、不发键。沿用三分钟上限、失焦停止及目标丢失保护。

## 自由闭眼体验

### r3 高灵敏度和原版同帧对照

2026-12-16 晚，已完成一次 r3 隔离体验。本人选择保留统计。实际取景 63.884 秒后停止，未跑满三分钟。[独立构建](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/integration-build.log)零警告零错误，[两路构造回归](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/near-offline.log)、[原接入回归](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/integration-offline.log)、[模型色块对照](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/observation-pipeline.log)通过。[运行日志](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/observation-view.log)显示 3834 帧、3366 次回包，两个进程均正常退出。未接按键，不自动重开。

本场[诊断汇总](C:/rightpad-artifacts/test-results/20261216-223823-986-face-lights-r3/evidence/observation-01/lights-summary.txt)的 SHA-256 为 `7A8094F9638748FF8084EE260E4D11ED1087D72A809143568E274080480F9B5B`。未清零。原版发布 3 次，均右眼。高灵敏度版发布 25 次，左 15、右 10。两排控件均应用全部报告。两阶段不能混淆。

- 即时识别阶段约 20.9 秒，原版无报告，上排左 8、右 5。分数变化 26 段，存在两次间断。
- Standard70 阶段约 42.9 秒，下排右 3、上排左 7 右 5。40 段变化均恢复，3 段两路同向、9 段仅上排、28 段均未报。下排无报告的 37 段中代表状态为超出判定时间 19 段、检测到重新睁开 16 段、缺少几何读数 2 段。仅 2 段开始时未见新的 Standard70 放松状态。上排未报的 28 段中，14 段方向优势持续不足，14 段未看到足够的左右差异。不能由此分辨哪些是自然眨眼。

本场较支持原版在判定阶段拒绝大量变化。没有证据表明界面大量丢失报告或长时间一直未恢复。

**本人体验反馈 B，误触追问选 A。** 上排高灵敏度版明显改善，大部分闭眼能正确识别，仍有部分闭眼没有反应。本人在本场正常眨眼和自然看屏幕时完全没有发现上排误触发。建议保留 r3 高灵敏度版作为后续比较基准。自由体验没有逐次动作标签，25 次触发不能直接算作 25 次命中。本场主观体验无法确定长期误触率，剩余漏报原因和左右差异仍待核实。此次反馈没有授权改参数、重开摄像头或接入按键。

本人选 D。沿用三分钟、无准备倒计时和本人点击开始。左右两列各显示 MediaPipe 闭眼系数乘 100 后的分数，不是眼皮闭合百分比。上排高灵敏度，下排 r2 原有即时识别及参考充分后的 Standard70。两排独立亮灯 1.2 秒，按本人左右眼标识。清零显示不重置判定状态。只点“保留统计并关闭”才另存本场汇总，含清零前统计。提前点停止后也可选择保留。直接关窗、放弃或确认超时均不保存汇总。

[高灵敏度判定与统计](../windows/Rightpad.Face.Natural/LightDiagnostics.cs)在相同输入上独立运行。放松时逐眼更新参考，峰值至少 46、相对放松上升至少 18、两侧上升差至少 8，连续同侧至少 18 毫秒，限变化开始 220 毫秒内。两帧放松后才可再触发。未要求另一眼睁大。参数为体验性选择，正常眨眼也可能触发。无按键、录像、训练或逐帧落盘。

IMMEDIATE 和 STANDARD70 各列可用期间的原版与高灵敏度次数，分支切换处终止旧分段并重新等待放松。CHANGES 按分数变化与恢复划段，包含自然眨眼，未标注意图。agree/disagree、originalOnly、sensitiveOnly、neither 比较每段首次方向。oldOutside 另列原版在高灵敏度分段外的报告。old_ 开头的项目是该段原版无方向时观察到的代表性判定状态，不能据此确定真实漏报原因。FRAMES 是各状态帧数，不是动作次数。Published 表示发布给窗口，Applied 表示窗口更新了相应控件，无法证明使用者看到。激活次数不能直接换算为命中率。

### r2 延长体验，取消准备倒计时

2026-12-16 晚，本人反馈 r1 太短且不需要准备时间。r2 的自由体验上限设为 180 秒，从首次看到双眼开始，不再要求静止等待。只有 Rate60Lights 跳过 2.2 秒的帧率预检，并将采集端兜底时限单独延长。正常启动相机和模型仍需要时间。两种判定共用计数，亮灯 1.2 秒。没有正式或模拟按键。

因未持久保存个人参考，先用 [ImmediateBlink](../windows/Rightpad.Face.Natural/LightsWindow.cs) 直接检查左右闭眼分数。双眼分数低于 35 后才允许新动作。较高分至少 60、较低分至多 65，差至少 18，同向持续至少 70 毫秒才报告一次。双眼接近、反转、缺帧或过期时阻断，等待放松。此为仅供亮灯的临时规则，可能漏判跟眯或误判自然动作。后台用 45 个合格睁眼读数及满足原门槛的自然眨眼建立本场参考，排除即时分支已标出的单侧动作，无法保证所有主动动作都被排除。条件满足后切换 Standard70，未满足则继续即时识别。界面显示分支名称。两种判定的体验应分开理解。

[离线回归](C:/rightpad-artifacts/test-results/20261216-223134-680-face-lights-r2/evidence/near-offline.log)覆盖立即触发、自动切换、失效保护及模拟三分钟。通过[模型与色块组合检查](C:/rightpad-artifacts/test-results/20261216-223134-680-face-lights-r2/evidence/observation-pipeline.log)。[真人体验](C:/rightpad-artifacts/test-results/20261216-223134-680-face-lights-r2/evidence/observation-view.log)先进入即时识别，后进入 Standard70。取景 65.590 秒，3937 帧，3446 次回包，结束状态 Stopped，未实际跑满三分钟。停止按钮、窗口失焦或最小化、界面超时等可产生此状态，日志未区分。采集和模型均确认释放、无强制终止、退出码 0。本人反馈见下方。未保存计数，不自动重开。

**本人验收未通过。** 本人反馈闭眼几十次，只有 3 次得到识别反馈，其余没有反应。属于严重漏识别。3 次来自本人观察，未确认方向是否正确，也没有确切动作总数。两个分支共用计数，运行日志无法定位漏报发生在哪一支，或区分眼部变化未测到、方向不明确、未恢复到可再次触发、报告未显示。此前 r5 的四个提示时段不代表自由使用。暂停直接接键与重复同版体验。下一次如获授权，优先在隔离程序内区分这些环节，保留自然跟眯和无需准备的要求。

### r1 历史版本

2026-12-16 晚，face-lights-r1 已完成一次本人自由体验，等待本人评价。独立[构建](C:/rightpad-artifacts/test-results/20261216-222655-558-face-lights-r1/evidence/integration-build.log)零警告、零错误。[亮灯回归](C:/rightpad-artifacts/test-results/20261216-222655-558-face-lights-r1/evidence/near-offline.log)覆盖左右方向、闭眼持续时单次触发、清零与迟到报告、恢复再触发、熄灯、参考不足与延后就绪、目标丢失及无个人汇总。另通过[原接入回归](C:/rightpad-artifacts/test-results/20261216-222655-558-face-lights-r1/evidence/integration-offline.log)和[旋转色块组合验证](C:/rightpad-artifacts/test-results/20261216-222655-558-face-lights-r1/evidence/observation-pipeline.log)。

[真实运行日志](C:/rightpad-artifacts/test-results/20261216-222655-558-face-lights-r1/evidence/observation-view.log)确认本人点击开始，Standard70 就绪，取景 50.021 秒，3001 帧，2623 次模型回包。采集与模型均确认释放、无强制终止、退出码 0。窗口记录 Complete。工作目录仅有字体缓存。未记录左右计数、动作或个人汇总，无法由本场日志判断命中、错侧、误触或体验延迟。本次授权已用完。

本人选择 A，在 [独立窗口](../windows/Rightpad.Face.Natural/LightsWindow.cs) 自由体验 Standard70。取景与 r5 相同。只在本人点击“开始体验”后启动。没有语音、预览、录像、按键输出或训练，不接入接收器。左右按本人左右眼标记。一次判定亮灯 1.2 秒，同一时间只突出最近一次，有新动作就更新。亮灯时长只为方便睁眼查看。计数只显示在窗口中，关闭后清除。

沿用前三秒静止参考和后续十二秒自然眨眼参考。若自然眨眼参考不足，最多再等十秒，保持原有门槛。总时长约五十秒，包含准备。准备结束后随意体验，不给动作提示。复用 [PersonalComparison](../windows/Rightpad.Face.EyeStudy/PersonalComparison.cs) 的 Standard70 判定，只有新鲜、连续、可用的该路方向报告能亮灯。清零不重置判定，不接纳清零前采集的迟到报告。停止、失焦、最小化或持续丢失目标后结束，等待采集和模型退出。没有自动重启。开始前和结束后各有两分钟窗口等待上限。

## 新机位方向

仅本机位用原始画面顺时针 36°、不镜像。执行者查看 1280×720 预览时双眼大致水平，额头和下巴都在画面内，黑角没有遮住双眼。原先的 180° 属于旧机位。近距离观察端与校正预览使用[同一个旋转实现](../windows/Rightpad.Face.Camera/VideoRotation.cs)，原始帧绕中心旋转一次，双线性插值，超出边界的区域填黑。近距离取最新帧后、发给模型前完成旋转，15 路共享结果。实际 1080p60 结果见上方 r5。插值对眼睑细节的独立影响和长期可靠性仍待验证。

首次[校正日志](C:/rightpad-artifacts/test-results/20261216-221534-810-face-align-r1/evidence/camera-align.log)显示 ack=False forced=True code=0 和 unexpected message。校正窗口 75 秒超过 TinyVideo 的 60 秒上限，采集端提前发出结束消息，进程已退出。36° 来自现场目视，未写入 ORIENTATION 确认行。校正窗口已缩至 45 秒，不延长采集上限。[r2 离线检查](C:/rightpad-artifacts/test-results/20261216-221810-039-face-align-r2/evidence/camera-offline.log)通过 720p、1080p 旋转、1080p 原始色块方向及提前停止握手。校正阶段未再打开相机。[近距离 r4 编译](C:/rightpad-artifacts/test-results/20261216-221837-386-face-near-r4/evidence/integration-build.log)零警告、零错误。随后 r5 的 TestFaceNear 已用空目标色块核对模型实际接收的方向和两端退出。

## 本人操作

本场由执行者先完成无设备检查，再打开一次独立窗口并提醒。等待点击时不启动采集或模型。本人只需用小米左键点“开始观察”，平时照常看屏幕。从首次有效取景开始约 50 秒，启动和退出另计。

- 前 3 秒建立本场各点静止参考，随后 12 秒独立建立眨眼和自然变化参考，接着 5 秒只观察自然变化。基础参考失败就结束。某一路参考不足单独标明，不延时凑次数。
- 其后六段各 5 秒，左右眼各两次、只看屏幕两次，顺序打乱。看当前大字即可，轻闭一次后自然放松。允许另一眼自然跟眯和后续正常眨眼。无需刻意撑开、加力、延长或操作两部手机。
- 可点“立即停止”。切换窗口、最小化、超时或持续失去目标按 [3W](T10_3W_UNPROMPTED_INTEGRATION.md) 停止，丢弃结果，不自行重试。单人、1080p60、原始画面顺时针 36°、不镜像、当前变焦。没有麦克风、录像、训练或按键输出。
- 摄像头和模型正常退出后，仅问一次“都按提示做了”“有跳过或不确定”“不保留这次结果”。前两项保留该场独立数字汇总，第二项整场不作主动动作成绩。第三项、关窗或确认超时不写个人汇总。常规构建和运行状态日志另存。

## 一次取景怎样比较

[会话](../windows/Rightpad.Face.Natural/UnpromptedSession.cs)复用同一份官方模型 RFJ1 读数。[观察窗口](../windows/Rightpad.Face.Natural/UnpromptedWindow.cs)记录提示更新时的程序时钟，无法表示显示器物理亮起的准确时刻。[同场比较](../windows/Rightpad.Face.Natural/NearStudy.cs)只在收尾时根据采集时间配对，算法看不到提示和正确答案，跨提示不重置。

| 观察项 | 处理 |
| --- | --- |
| 取景 | [Optics](../windows/Rightpad.Face.Natural/Optics.cs)汇总全场脸框、四边余量、双眼宽度、间距、亮度、对比度、边缘和残差。与 [3B](T10_3B_COMPARE.md) 的规格及 [3Q](T10_3Q_STREAM_COMPARISON.md) 的实际取景分开核对。脸框仅是轮廓估算，不能确认头发、整个面罩等都在框内 |
| 7 路原对照 | 连续 Standard70 和间距 Geometry、联合 Joint 各 50、80、100 毫秒。80 为主比较，50 和 100 看时机。未就绪的方法不能算零误报 |
| 4 路 [3T](T10_3T_PERSONAL_STUDY.md) | 整体和局部各有模板与受限线性示例。手写参数，无个人训练权重 |
| 4 路 [3AB](T10_3AB_EARLY_STRATEGIES.md) | Live、Fill、Veto、Supported 仅在旧打分帧做旁路对照 |
| [3AA](T10_3AA_EARLY_DIAGNOSTICS.md) 和 [3AD](T10_3AD_LID_PROFILE.md) | 记录早期、补充、方向冲突及 C、E，八路原方法另列停止前的 C 和有效点数。C、E 不是候选方向 |
| 范围 | 不加载旧 Intel、BlinkCNN 替代模型，不增加新的眼部原图算法。保留已有光学读数和模型几何的区别 |

## 避免误读结果

只在确认保留后写入本场 observation-01/observation-summary.txt。包含本次反馈、连续统计、各时间段及每次提示后首段的数值摘要。无原图、逐帧轨迹或训练材料。只在内存保留有上限的变化摘要，超限作废。W_SUMMARY 的统计含主动和自然时段，不能当作全程自然误报率。

- BLOCK 0 和目标为 None 的两段是独立自然观察。按起点分段，分别读 L、R 和可用情况。其余段的 L、R 含提示后的自然变化，不能全部算成命中或误触。仅第一组八路另列重复次数。
- 对每次动作以提示后 0.2～2.0 秒内的起点配对。仅 FEEDBACK Confirmed 且 Unique 时才作为明确配对。Multiple、跨界、缺测和未恢复等留作解释。FIRST 仅取首段近似，后续同向不能补命中。NoOnset 记未观测到，不能臆造测量。分侧统计候选、错侧、重复、未报、参考缺失和恢复。交付耗时由起点至候选所在帧送达计算，不含按键或游戏延迟。
- 区分更大、更清晰、测得更及时和意图更可分。四次动作不能证明长期可靠或按住能力。保留本人自然动作，不默认再做一场。

## 早期构建和执行流程

[项目入口](../tools/Invoke-Development.ps1) 的 BuildFaceNear 只编译观察端，使用空包源和独立产物。[r1](C:/rightpad-artifacts/test-results/20261216-192430-943-face-near-r1/evidence/integration-build.log) 因可空诊断值访问错误未通过，显式解包后 [r2](C:/rightpad-artifacts/test-results/20261216-192444-314-face-near-r2/evidence/integration-build.log) 通过。补齐三个计时对照后 [r3](C:/rightpad-artifacts/test-results/20261216-192527-214-face-near-r3/evidence/integration-build.log) 零警告、零错误，[文件清单](C:/rightpad-artifacts/test-results/20261216-192527-214-face-near-r3/evidence/unprompted-integration-files.json)。该目录没有采集程序、模型运行副本或运行许可，不能当作已测试的真人包。

本人明确开始后，由执行者用新任务运行 TestFaceNear。依次跑 [纯数字回归](../tools/Test-FaceEyeStudy.ps1)、[近距离构造用例和原无指令接入回归](../tools/Test-FaceUnpromptedIntegration.ps1)、已有官方模型空目标图案、采集程序模拟来源和无摄像头组合检查。任何一步失败先处理，不让本人补做。通过后使用同一任务的 ViewFaceNear，按[清单和一次性工作目录](../tools/Test-FaceUnpromptedObservation.ps1)核验。不得把 BuildFaceNear 当成测试入口，不使用旧 3Y 的工作目录。
