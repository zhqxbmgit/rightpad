# 第五版暗带与单眼轻闭对照

2026-12-27。本人要求在等待夜间测试期间继续项目。独立开发和构造验证已结束。**保留原算法作为对照，同列法不合入。** 局部暗纹确实能在暗带一直有读数时掩盖收窄，甚至让同步眨眼报成另一侧。改用同列后部分案例改善，但动作中途可测区域变窄仍会漏报，错峰眨眼仍会误报，回睁后还可能更晚熄灯。无法从构造结果确定本人发生了哪一种情况。三排 DEF 仍有效。

## 只改一个测量环节

[独立工程](../windows/Rightpad.Face.BandStudy)和[验证脚本](../tools/Test-FaceBandStudy.ps1)用同一幅程序生成的 3840×2160 缓冲、同帧位置、构造模型分数、取帧及收到时间。直接编译第五版 [TailLamps](../windows/Rightpad.Face.Natural/TailLamps.cs) 和 [TailMotion](../windows/Rightpad.Face.Natural/TailMotion.cs)。核对 [Baseline](../windows/Rightpad.Face.LightStudy/Baseline.cs) 的测量主体与 [TailPixels](../windows/Rightpad.Face.Natural/TailPixels.cs) 一致，在独立 obj 中抽取原直方图和测量函数，额外取出聚合前的各列高度。逐眼检查额外读数没有改变原返回值。不经过预览、真实定位、个人回放、模型、训练或按键。

[比较代码](../windows/Rightpad.Face.BandStudy/Comparison.cs)在开场重复同一构造画面，三秒内每 30 毫秒一次，用于隔离开场后发生的变化。未模拟开场漂移或自然眨眼。两路分别运行原有运动、持续判向和恢复。原法取五列组中最大的受支持中位厚度。同列法按眼宽归一化，用同一只眼各列除以自己开场的上四分位，汇总相对厚度的中位数，再乘原有该眼参考。原暗带缺失仍中断，每列至少 30 个参考，当前至少 13 个对应列。相同列号只表示眼区内相同的相对位置，不能保证跟踪到同一块组织。

[预设规则](../windows/Rightpad.Face.BandStudy/Protocol.md)先比较原版 Original 和同列 Columns。[r1](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r1/evidence/synthetic/dev-events.csv) 的 192 段有 4 段开场只剩窄区，Columns 全部失去资格。因此补充 Fixed，仅在开场参考冻结时决定。任一眼少于 13 个参考列就整段沿用原法，否则用同列法，动作中不能临时换法。针对中途变窄另加反例。保留 r1 的全部场景，原两路 384 条结果与 r2 一致。

## 第二组结果

[图案](../windows/Rightpad.Face.BandStudy/Patterns.cs)有 64 段控制变量图案、132 段采用公开的 [MotionStudyNext](../windows/Rightpad.Face.MotionStudyNext/Surfaces.cs) 图案、78 段把后者极暗侧调亮一级的构造对照。旧图案复用生成器，时间与分数用本研究的规则。分数由各眼构造收窄幅度给出，未推理。测试包括双侧反转、跟眯、局部暗纹、动作中失测、时差、同像反例。开发组间隔 20 毫秒，第二组间隔 19／23／26 毫秒，另改眼宽、厚度、干扰位置、光照、收窄及回睁历时。这里的时间间隔模拟测量送达节奏，不代表摄像头帧率。

第二组每侧有 74 个目标动作。原版与 Fixed 每侧各有 42 个在收窄到回睁前至少一帧可判断，其余各 32 个全程缺少判断机会。126 个无意图场景中两路各有 77 段在统计窗内至少一帧可判断，其中 75 段全窗可判断。构造为了暴露错误而选取，包含完全相同输入不同标签的反例。下表只列事件数，不估计真人准确率。[逐事件](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r3/evidence/synthetic/check-events.csv) · [逐帧](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r3/evidence/synthetic/check-frames.csv)

| 观察项目 | Original | Columns | Fixed |
| --- | ---: | ---: | ---: |
| 左侧回睁前首次报对方向 | 32 | 28 | 32 |
| 右侧回睁前首次报对方向 | 30 | 28 | 32 |
| 无意图场景中有误报的段数 | 26 | 21 | 21 |
| 首次报对且维持到回睁，随后 50 毫秒内熄灭，无额外报告 | 3 | 0 | 0 |

- 原版对 Fixed，左右各补回 2 次局部干扰下的动作，另补回 2 次右侧弱动作。后两次均在开始后 206 毫秒报出，回睁后 92 毫秒熄灭。构造低分的 4 段均未报，同列无法解决分数本身不支持的问题。
- 开场已窄的 4 段，Fixed 和原版一样报对。动作中途才变窄的 4 段，Fixed 左右各漏 2 次。原版每段有 11 帧可判断，Fixed 仅前 2 帧。3 次原版能在回睁后 44 毫秒熄灭的动作，Fixed 都在 65 毫秒熄灭，晚一次更新。50 毫秒仅沿用旧研究的比较尺度。这里看的是第五版内部状态，三排窗口还有提示余灯，未定义键位按住或释放。
- 局部暗纹干扰同步眨眼的 4 段误报降为 0，另少 1 次旧图案调亮后的误报。两路对 4 段相差 67 毫秒的眨眼及 4 段另一眼更迟才动的眨眼都误报。4 段同像不同标签的输入得到完全相同的报告。结果不支持单凭加长等待解决误触。
- 再看误报起点。原版有 6 次、Fixed 有 5 次旧图案眨眼在回睁后才第一次报告，取帧时已进入回睁。Fixed 这 5 次目标侧暗带均较上帧增厚，但 64 次正确首报里也有 8 次增厚。仅凭单帧变厚否决会危及这些正确首报。未据此追加规则。后续若继续离线研究，优先核对回睁与保持阶段能否可靠区分，同时检查错峰追平前的误报。

## 复核与限制

[r2 开发组](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r2/evidence/checks.log)完成后冻结。[r3 构建](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r3/evidence/build.log)零警告零错误，[两组验证](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r3/evidence/checks.log)各 274 段，共 24,586 个开场后的测量时点，含每段一份开场图共 50,268 次单眼原值核对。两份开发组 CSV 逐字节复现，源码及生成探针一致。另从逐帧表独立重算 1,644 行事件的 24,660 个字段，全部一致。边界检查覆盖开场参考不足、12／13 列、缺原读数、过期熄灭、中断、开场定路和不可分前缀。留出已经公开。

在 C:\rightpad 以新任务重跑可用 `.\tools\Test-FaceBandStudy.ps1 -Task 20261227-face-bandstudy-r4 -Suite Full`，任务占用时另选编号。只在新产物目录运行。本人不用配合。未改变今晚的单次包、日常输入或设备设置。
