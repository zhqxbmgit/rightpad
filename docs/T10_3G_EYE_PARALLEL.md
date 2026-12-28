# T10-3G · 四种单眼判断方案同帧对照

2026-12-16，已完成隔离开发、离线验证及[本人同帧观察](#本人同帧观察结果)。r2 准备阶段停止，r3 保持当前取景完成。四种方法均因自然参考不足无法比较方向表现。前次实际动作和反例见 [3E](T10_3E_EYE_JOINT.md#本人联合观察结果) 与 [3F](T10_3F_EARLY_STUDY.md#反例与测点选择)。

## 同一次动作如何比较

沿用 [3E 引导](../windows/Rightpad.Face.Natural/EyeStudy.cs)。准备 3 秒、自然参考 12 秒、独立自然观察 5 秒，然后左、右、左、右，每次先休息 3 秒、提示 4 秒，最后放松 2 秒。共约 50 秒，程序启动时间另计。本人按平时习惯每次轻闭一次就松开，允许另一眼跟眯。保留左键开始、立即停止、失焦停止和自动结束。窗口不增加参数或调节步骤。

[会话](../windows/Rightpad.Face.Natural/Session.cs)复用一次 RFJ1 采集和推理结果。[联合统计](../windows/Rightpad.Face.Natural/JointStudy.cs)向[对照程序](../windows/Rightpad.Face.Natural/ParallelStudy.cs)传入同帧的两眼闭眼分数、眯眼分数、眼宽及各三处有符号眼睑间距。四种方法在同一条观察线程依次计算，共用取帧时刻，各自保留判定状态。没有新增摄像头、模型进程或图像队列。只记录分段摘要，不保存图像、关键点或逐帧信号。

| 日志方法 | 依据 |
|---|---|
| Original | 复用原 [3D 个人几何判断](../windows/Rightpad.Face.EyeStudy/DirectionStudy.cs)在 3E 中已计算的候选，补充原因 |
| Gap | [3F 早段算法](../windows/Rightpad.Face.EyeStudy/EarlyStudy.cs)，按取帧时间累计早期收窄差异 |
| BlinkGuard | 在 Gap 上核对闭眼分数是否支持该方向 |
| SquintAssist | 在 BlinkGuard 上额外研究左眼跟眯明显时的眯眼差，不能仅凭眯眼给方向 |

新方法用流式累计替代批量输入，保留 3F 的数值与判定条件。准备段和自然参考段不产生对照候选，进入独立观察时冻结参考，动作和休息段不再学习。新方法建立参考需要完整眯眼分数，原几何方法无需该项。两档自然参考各需至少三次完整变化。先看 referenceOriginal 与 referenceEarly 的支持数量，避免把缺少参考误读成动作难以区分。每次提示单独创建判定状态，须重新观察到放松。

## 如何阅读日志

- PARALLEL_BLOCK 中 rowsEach 为四种方法各自处理的记录数，含因迟到、无人脸或闭眼分数不可用而送入的中断标记。votesOriginalGapBlinkSquint 按表中顺序分别统计，不投票、不合并候选。先看 watch，再看每次提示后的首个明显变化及后续自然变化。提示本身不是动作标签。
- ATTEMPT 从非放松读数或中断开始，直到重新可靠放松或窗口结束。它是四种方法共用的统计区间，可能包含干扰或连续多次变化。缺失仍在当前摘要中记录，所有算法均中断证据累计。结合 JOINT_PULSE 和本人的实际反馈判读，不把区间数直接当成眨眼次数。每段最多保留 64 个摘要，超出部分只累计总数并标明 overflow。
- first60Ms 为首次有效的较强眼收窄达到 60 的时刻。METHOD 中的 atMs 从窗口起点计算，from60Ms 从共同的 first60Ms 计算，不含实际设备、推理和按键延迟。longestMs 为截至首次候选或区间结束前的最长连续方向证据跨度。问号表示未取得，不能当成零。
- firstLossMs 与 loss 标明首次资料中断和原因，区分 age、face、blink、gap 或左右测量状态。firstStop 是首次使该方法需要等待重新放松的原因。gates 统计产生候选前及候选当帧的判定状态，未产生候选时覆盖整段。锁定状态可以连续计数。证据一直不足时即使 firstStop 为空也要看 Natural、NoReference、BlinkOverlap、MissingSquint、SquintOverlap 或 Accumulating。
- fallMs 为几何进入恢复的时刻，restMs 为重新放松的时刻。它们不是按键释放时间。观察程序不产生模拟或真实输入，不能验收按住、单击、切换、释放或游戏手感。

## 离线验证与证据

使用本机已有便携 .NET SDK 10.0.404，经[开发入口](../tools/Invoke-Development.ps1)和[观察脚本](../tools/Test-FaceNatural.ps1)执行 TestFaceEyeParallel。每次离线构建用新任务名。[r1 首测](C:/rightpad-artifacts/test-results/20261216-002520-747-face-t10-3g-r1/evidence/eyeparallel-offline.log)通过。r2 加入首次缺失来源、参考不足、冻结及摘要上限检查。

- [采集构建](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/camera-build.log)和[观察构建](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/natural-build.log)零警告、零错误。[采集 10 项](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/camera-files.json)、[观察 22 项](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/natural-files.json)哈希复核通过，原有运行环境 3206 项及候选副本 3207 项通过 SHA-256 检查。
- [合成采集测试](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/camera-offline.log)覆盖方向、超长图案拒绝、阻塞回收与重开。[对照测试](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/eyeparallel-offline.log)中官方 1.4.0 CPU VIDEO 模型只处理合成色块。第 8 个请求在途时停止，随后重开，完整轮有 64 个新鲜无脸结果。两次采集和模型进程均正常退出。合成源按 1080p60 配置，完整轮交付约 31.7 帧/秒，不能代表真实相机性能。
- 有脸的比较样例使用构造的信号和时钟。模拟右侧优势与闭眼分数矛盾时前两种方法给出右候选，后两种均拒绝。模拟左眼跟眯只有 SquintAssist 在提示后 300 毫秒给出左候选，距共同参考时刻 80 毫秒。另一组四种方法都在 440 毫秒给出右候选。连续证据只有 69 毫秒后双眼明显闭合的样例，四种均未判断。验证了 101 毫秒迟到、丢脸、眯眼缺失、51 毫秒采样中断和段间重置。没有测量本人命中率。
- [3D 与 3F 算法回归](C:/rightpad-artifacts/test-results/20261216-002410-960-face-t10-3g-study/evidence/study-offline.log)与 [3F r4](C:/rightpad-artifacts/test-results/20261215-232847-888-face-t10-3f-r4/evidence/study-offline.log)共 293 行逐行一致，包括延迟双眼闭合与共同偏移的反例。
- 共享入口复测通过，包括 [3E 联合观察](C:/rightpad-artifacts/test-results/20261216-002652-353-face-t10-3g-joint/evidence/eyejoint-offline.log)、[3C 动作观察](C:/rightpad-artifacts/test-results/20261216-002722-028-face-t10-3g-motion/evidence/eyemotion-offline.log)和[原双眼引导](C:/rightpad-artifacts/test-results/20261216-002751-154-face-t10-3g-eyes/evidence/eyes-offline.log)。未跑全仓其他历史测试。

## 本人同帧观察结果

2026-12-16 本人同意一次观察。[r2 准备阶段停止](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/eyeparallel-view.log)。第 60 帧读到变焦原始值 15，旧对照要求 0，动作窗口为 0。此次退出走强制回收，已核对两个子进程退出。没有写入变焦，读数的变化原因未知。

本人选择保留当前取景，修正只读检查、离线复测后由本人点击开始重试一次。[采集端](../windows/Rightpad.Face.Camera/Program.cs)仅为同帧对照的 60 帧路径接收当前取景，核对设备范围 0 到 100、有限值及上下界。旧固定对照仍要求 0。r3 [采集构建](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/camera-build.log)和[观察构建](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/natural-build.log)均零警告零错误。[只读检查](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/camera-offline.log)及[合成对照](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/eyeparallel-offline.log)通过。复核[采集清单](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/camera-files.json)和[观察清单](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/natural-files.json)合计 32 项一致。

[r3 现场日志](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/eyeparallel-view.log) SHA-256 为 `011863B96B951B624A93FFD1618CF0F43462E7DBCFAF0E80780AF10C57005C4B`。1080p60，180° 转正，不镜像。第 60 和 360 帧只读值均为 15。COMPARE 中 zoom=False 表示未做变焦试验。约 50 秒，6 个统计窗口完成，3003 个新鲜结果均有人脸，每秒 59.64 个。取帧到结果年龄中位 21.4 毫秒，P95 为 32.1 毫秒，最大结果间隔 84.8 毫秒。采集 14904 和模型 28652 均确认停止，退出码 0，无强制回收，已复查退出。没有记录画面或发键。

### 为什么没有方向候选

- 放松基线有 133 对有效测量。12 秒自然参考段的 709 帧中，648 帧双眼各有完整三处眼睑间距，经一致性检查保留完整三处的有 636 帧。判定时允许部分两点数据，学习时还需要每次变化从放松到恢复都可追踪。缺失或超过 50 毫秒的间隔会打断累计。几何统计的 12 段变化中有 9 段不完整，不能据此推算本人眨眼次数。
- 原方法和早段方法各自得到的两档参考计数都是 2、1。收窄程度 60 到 83、77 到 100 两档有重叠，同一次变化可能计入两档。判断所用的每档至少需要 3 次，两档均不足。3E 当时为 4、4。
- 独立自然观察和四次动作窗口中，每种方法处理 1210 条记录。20 个变化区间内，四种方法逐段的候选、时间、首个停止原因及各判定状态计数一致，均无候选。无法估计方向判定耗时、命中率、误触率或眯眼辅助的增益。5 秒独立自然观察也受参考不足限制。

本人确认左、右、左、右四次均各做一次，之后自然眨眼。下表只看提示后首段，时间从提示开始计，单位为毫秒。本人反馈能确认意图，无法给出逐帧动作起点。

| 提示 | 首次收窄达到 60 | 首段受阻情况 | 重新确认放松 |
|---|---:|---|---:|
| 左一 | 654 | 687 已触发双眼闭合保护，间隔 33，短于所需的 70。704 左眼测量不足 | 1320 |
| 右一 | 594 | 参考不足，727 右眼测量中断。不能据此推断参考足够时即可判对 | 1260 |
| 左二 | 603 | 153 首个统计时刻尚未确认放松，703 左眼测量不足 | 1352 |
| 右二 | 153 | 首帧已明显收窄，尚未确认放松，286 右眼测量不足。无法确定首帧是否属于主动动作 | 1435 |

每次提示重建判断状态，提示前 3 秒休息没有用于确认放松，提示后前 150 毫秒也未纳入统计。末两次首段均需等到重新放松。后续变化不补作主动动作。与 [3E](T10_3E_EYE_JOINT.md#本人联合观察结果) 比，眼宽中位数由约 55、61 像素增至 78、87 像素，但全程双眼完整间距比例从 2622/2993（87.6%）到 2635/3003（87.7%）。取景更大仍可能在闭眼时缺测，两次观察无法单独归因于变焦。

## 后续建议

以下为 3G 结束时的建议。其后已完成 [3H 隔离开发和离线验证](T10_3H_EYE_PREPARATION.md)。

建议 T10-3H 先做隔离离线验证，尚未实施。用构造信号检查参考准备状态，在参考不足时提前说明并结束，避免无效动作。比较严格完整周期与只取可信收窄早段、要求随后明确恢复的保守方案，单独检验两处测量一致时的适用性。缺测不能算放松，方向证据不能跨中断累计。验证提示前连续且临近的放松能否用于准备，禁止把提示前的方向证据带入动作。保留双眼闭合保护、延迟闭合反例及独立自然观察。现有分段摘要不能重放真实逐帧过程。本次重试已结束，后续现场观察另行确认。
