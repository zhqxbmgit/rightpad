# P3 第十部分 · 30 秒自然观看与双眼跟踪对照

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [P3i 独立跟踪](T10_PERSONAL_TRACKING_P3I.md) · [P3g 中断](T10_PERSONAL_SAMPLE_P3G.md#本人观察) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md)

## 本人对照结果

后续 [P3k](T10_PERSONAL_SEGMENTS_P3K.md) 已改用独立短段核对，不以此处的跟踪结果填补缺测。

**第二次 r2 已完整结束。** 因第一次出现其他弹窗，本人明确要求再来。复用同一版本，在全新任务内重新通过隔离验证，再由本人点开始。未改动机位、变焦或设备设置。[本场技术汇总](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r2/evidence/tracking-view.log)中预备阶段 4 次回包，计时 30.031 秒。1254 份推理回包中 1249 份计入观察，约每秒 41.59 次。另 1 份未计入这两个范围，不能据此推断缺测。计时段官方双眼位置 1249 次均及时可用，真实无脸回包为 0，**未发生可检验的真实漏检，不能断言能挽救 P3g 的 NoReturn**。

| 统计项目 | r2 的结果 |
|---|---|
| 4K 采集 | 含准备 30.207 秒，1812 帧，接收 59.95 帧/秒，最大间隔 39.1 毫秒 |
| 官方模型 | CPU 推理中位 5.2 毫秒，P95 为 6.7 毫秒。回包间隔最大 40.4 毫秒 |
| 起点 | 131 次尝试均建立参照，包含定时刷新与跟踪中断后的重建。其余 1118 次跟踪不提供新坐标 |
| 1118 次独立尝试 | 1013 次给出估计。992 次双眼位置和眼宽均与官方结果相符，占全部尝试的 88.73%。另 21 次超出容差，105 次无估计，其中 94 次几何检查未过、11 次匹配点不足。不能从汇总细分几何检查子原因 |
| 连续性 | 本场累计 126 次未输出或冲突，原参照随即失效。最长独立跨度 987 毫秒。仅 64 次比较发生于同一参照已维持至少 750 毫秒时，这 64 次均在容差内，不能理解为 64 段独立恢复，或 64 次真实漏检 |
| 与官方坐标的差异 | 在 1013 份可比较估计中，双眼最大中心差的中位数为 4.5 像素，P95 为 18.1，最大 37.6。沿用各段起始位置时为 4.5、18.4、36.1。眼宽最大相对差的中位数为 1.8%，P95 为 6.6%，最大 15.5% |
| 实际跟踪开销 | 1118 次调用中位 0.5 毫秒，P95 为 1.4，最大 4.7。131 次初始化中位 0.1 毫秒。没有使用 GPU |
| 退出 | 相机和模型正常应答，退出码均为 0，无强制关闭。独立窗口与两个进程均已核实退出。工作目录仅有零字节使用标记和字体缓存 |

**判断。** 在本场自然观看的可比较帧中，跟踪相对沿用短段起点没有显示出明显的位置优势。只有返回估计的帧进入距离比较，又有频繁重建，不能把分位数推广到所有帧或其他姿势。未经真实漏检和主动动作验证，暂不替代官方定位，不延长采集或按键时限，不用缺测猜方向。本人单眼体验仍为 DEF。未获得个人逐帧样本，没有训练或接键，日常 F7、手机和 Steam Input 均未改动。两次取景授权均已结束。

**第一次 r1。** [技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-view.log)中摄像头共 13.124 秒，787 帧，模型返回 496 次。记录为 STOP check no summary lost=False。本人随后说明出现其他弹窗，并明确要求再来。符合窗口失焦提前停止的保护行为，日志没有单列停止来源，不能断言具体原因。没有可用于比较的定位汇总，lost=False 也不能证明全程都定位正常。已核实采集和模型正常应答、退出码 0，三个进程均已退出。工作目录仅留零字节使用标记和字体缓存。

**下次建议，尚未实施。** 优先让个人观察可以按完整短段独立核对，单段定位中断只剔除该段。分段后仍应有可靠参考和无指令对照，不跨段拼接、不按判定结果挑选样本，保留缺失计数。主动停止、失焦、退出未确认仍整场丢弃。只允许本人事前和结束后两次明确选择才在本机加密保留。先做构造验证，是否继续取景另行选择。

## 观察办法

- 本人选 A。开发并隔离验证后，只开一次独立观察窗口。点「开始检查」才开 Tail 2S 和官方模型。全程自然看屏幕，照常眨眼。没有轻闭指令，姿势、变焦及云台保持原样。主动停止、窗口失焦、采集卡住或退出未确认不发布对照汇总，不自动重开。
- [窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)不用预览图作样本，计时前允许约 5 秒定位。连续四次及时定位双眼、分数和暗带齐全才计时，不将开场统计并入计时结果。约 30 秒结束。计时期间连续约 3 秒没有取得及时、符合几何要求的官方双眼位置时提前结束。它只决定诊断窗口的时长。P3g 的 750 毫秒采集停止条件保持原样。
- [测量入口](../windows/Rightpad.Face.Natural/PersonalIngress.cs)复用同帧读槽。Tail 2S 原始 3840×2160、60 帧，软件向左 22°。本机官方 MediaPipe Face Landmarker 在转正的 1080p 画面上做 CPU 推理。独立跟踪器使用原始 4K BGRA，保留短时起始灰度模板。没有写入个人观察帧、动作标记、加密样本库、影像、轨迹或逐帧分数。检查结束即清空模板。
- [对照逻辑](../windows/Rightpad.Face.PersonalTail/TrackingStudy.cs)只持有当前参照、计数及直方图。第一份合适的双眼坐标作为起点，后续跟踪只传像素，在得出估计后比较同帧官方坐标。约每秒重新取一次参照。正在漏检及恢复首帧不做定时刷新。原模板最长 1.5 秒，任一侧不可靠立即作废。局部定位与官方位置冲突会中断，没有补帧、补分数、合并动作、模型训练或模拟及正式按键。

## 统计口径

| 日志项 | 如何解释 |
|---|---|
| TRACKING | 正式计时内的推理回包。freshSites 要求双眼区域有效、几何符合、结果年龄低于 100 毫秒。late 可能与缺失重合。rows=0 指个人观察记录为空。 |
| MISS | 官方没有人脸关键点的回包和连续段。tracked 只计当时确有独立估计的回包。longestMs 以取帧时刻计算，算到恢复第一帧，未结束时算到最后缺测帧。fullyTrackedReturned 要求该段全部无脸回包都跟上且随后重新检测到人脸。checkedClose 和 conflict 还要求恢复首帧双路都有可比较的位置，重新用官方位置初始化不算跟踪成功。 |
| BLIND | 官方位置可用但刻意不传给跟踪器的尝试。排除初始化和真实回脸首帧。compared 为拿到独立估计的次数，close 要求两侧中心距离不超过当侧估计眼宽 8%、眼宽差不超过 10%。after750 只计从参照开始至少 750 毫秒且有两份位置的比较。中途拒绝后需要重新建立参照。 |
| LOCAL_TRACK | 建立参照的尝试和成功数、后续跟踪调用和返回位置数、最久跟踪跨度、拒绝原因。此处包含多种场景，不能直接换算成真实漏检恢复率。 |
| pairErrorPx、frozenErrorPx、widthErrorPct | 在同一批 BLIND 比较上，每帧取两侧较大的差值。前两项为局部跟踪或一直沿用该段起点与官方中心的距离，单位为原图像素。第三项为以官方眼宽为分母的相对差。官方定位也有误差。 |
| trackingMs、seedMs | 真实流程中跟踪器每次调用及初始化的墙钟耗时，含拒绝，分位数按 0.1 毫秒分桶。未包含整条视频、推理、显示或操作的总延迟。 |

真实漏检期间没有同帧官方位置作参照，恢复首帧即使位置相符，也无法证明中间每帧都正确。人工暂不给坐标只能观察短时独立性。两者都不能当作闭眼准确率或按键成功率。

## 隔离验证

使用 [TestFacePersonalTrackCheck](../tools/Invoke-Development.ps1) 和[一次性检查脚本](../tools/Test-FacePersonalPreview.ps1)。前序构造回归从 P1 至 P3i。真实模型在隔离测试中只接触程序生成的 4K 图案，开场约 5 秒未定位时正常停止。[跟踪构造测试](../windows/Rightpad.Face.PersonalTail/TrackingChecks.cs)包括完整观察、完全无漏检、持续漏检、失焦、取消、工作进程异常。构造观察中有三段无脸，分别检查整段跟上且恢复时一致、缺测中跟踪失效、恢复后位置冲突，另设一帧眼区缺失。全程无动作提示、无个人样本，不把仅有启动和退出日志当作完整对照。

[首轮跟踪测试](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-check.log) · [首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-pattern/home.png) · [自然观看](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-pattern/running.png) · [正常结束](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-pattern/complete.png) · [提前结束](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r1/evidence/tracking-pattern/early.png)。四张均为离屏构造图，已核对。

两次均为五个项目零警告、零错误。复核两个任务 tail-files.json 中的源码哈希相同。[第二次隔离验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r2/evidence/tracking-check.log) · [跟踪器回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r2/evidence/tracking-pattern.log) · [启动前验证清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r2/evidence/tracking-ready.json)。
