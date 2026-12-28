# P3 第七部分 · 个人动作观察与离线回放

**后续更新。** 本文为前四次观察的历史记录。此后 [P3k](T10_PERSONAL_SEGMENTS_P3K.md) 已改为分段独立采集，取代 750 毫秒整场停止和旧提示时间安排。

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3f 自然观看](T10_PERSONAL_CHECK_P3F.md)

## 本人观察

**第四次，r6，在 [P3h 诊断](T10_PERSONAL_LOCATION_P3H.md)之后。** 本人另选 A，允许修复短暂偏差、隔离验证及一次约 50 秒的独立观察。开场定位通过，在前 20 秒自然观看期间因 `LOCATION_STOP NoReturn` 停止，尚未显示任何动作提示。本人事后反馈 **A，一直正常看屏幕、照常眨眼，没明显改变姿势**。这次 A 只表示当时的情况，没有追加取景或保留授权。

[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-view.log)中 4K 视频 15.259 秒含预览和定位，915 帧，59.90 帧/秒，最长间隔 37.1 毫秒。模型返回 416 次，最大回包间隔 31.1 毫秒，CPU 推理中位 5.4 毫秒。采集和模型都正常应答、退出码 0，无强制停止。已查本场三个进程均退出，工作目录仅有零字节使用标记和字体缓存。`retained=False`，未进入保留步骤。

**这次的停止原因。** [官方模型工作端](../tools/Rightpad.Face.Worker/natural.py)未给出面部关键点时，[采集入口](../windows/Rightpad.Face.Natural/PersonalIngress.cs)传入无脸标记。从致停那一段的首个无脸帧取帧起，750 毫秒截止前没有收到有脸结果，因而未进入位置或眼宽比较。到达截止线的结果不再接纳。程序仍连续收到模型回包，不能据此认定摄像头或推理停了 750 毫秒。没有逐帧资料，无法查明漏检的画面原因、丢失的总时长、此前是否另有短暂恢复或再等多久能恢复。此场尚未验证 r6 对真人短暂位置偏差的改善。

**首次尝试，r1。** 本人选择 A，完成独立采集、标记、个人资料与离线回放程序及构造验证后，打开了一次观察窗口。预览及取景共 6.809 秒，收到 408 帧。点击开始后只得到一份无脸回包。本人确认 A，看到未检测到人脸、自动停止。没有进入动作提示、保留样本或训练。采集和官方模型均正常应答退出，已查无残留进程。[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r1/evidence/sample-view.log)。单帧无脸不足以确定构图、动作或光线原因。

**第二次，r2。** 本人另选 A，允许再试一次。新开场定位通过，视频采集持续 31.909 秒（含预览），技术日志仅记录统计和运行状态，1914 帧、1105 份回包。本人回报 A，在轻闭右眼附近看到了未检测到人脸。单次无脸仍会结束整场，没留下样本，无法确定具体丢失时长或因果关系。[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r2/evidence/sample-view.log)。采集与模型正常退出，已核实窗口和两个进程均无残留。

**第三次，r3。** 本人另选 A，同意先隔离测试短暂缺测再开一次观察。摄像头 29.030 秒（含预览），1741 帧、59.94 帧/秒，956 份模型回包。本人回报 B，轻闭左眼附近提示未检测到人脸。[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r3/evidence/sample-view.log)。采集、模型正常应答，独立窗口均已退出。三次日志均为 retained=False，工作目录仅有零字节使用标记及字体缓存。此次只询问反馈，未再取景。

**r4 只做隔离验证。** [官方模型工作端](../tools/Rightpad.Face.Worker/natural.py)的 interpret 在未返回脸部关键点时给出无脸标记。闭眼分数低不会自行置无脸。r3 出现无脸回包后，恢复超时或位置、眼宽不符均触发同一提示，不能据此断言人脸持续丢失了 750 ms。r4 分开记录开场未就绪、等待期内未重新检测到人脸、重新检测但未稳定、眼睛位置变化、测得眼宽变化。只记录停止类别，不记录动作方向、分数或坐标。未改变官方模型、观察时限或位置要求。旧记录没有这些类别，不能反推。

**结论。** 已验证采集和开场定位，未完成本人整场观察和本人数字的保存回放。四场均无本人逐帧资料。自然观看阶段也能发生中断，不能把无脸当作闭眼特征，不能把 r6 的原因套用到前三场。未验证轻闭是否可与正常眨眼区分。三套原算法的本人验收仍为 DEF。没有本人训练集、模型训练、接键、部署或日常输入改动。每场授权均已用完。

## 观察流程

- [一次性窗口](../windows/Rightpad.Face.PersonalTail/SampleSession.cs)由本人点「开始预览」后才取景，沿用 3840×2160、60 帧、软件左转 22°、不额外镜像，原 4K 画面用于局部测量，1080p 转正送本机官方 Face Landmarker 1.4.0，CPU 推理。没有相机控制、音频、额外模型、模拟输出或正式发键。
- **r2 修正开场。** [输入检查](../windows/Rightpad.Face.Natural/PersonalIngress.cs)仍逐一核对回包、帧号、位置及共享内存租约。本人确认预览后，[采集桥接](../windows/Rightpad.Face.PersonalTail/TailLink.cs)允许前 5 秒内等首次定位，双眼闭合分数、暗带都可用、帧龄小于 100 ms、间隔不超过 65 ms，连续四次后开始。预览和定位期间不进样本或对照。r2 仍在计时后出现无脸时整场停止。
- **r3 仅调整独立观察。** 每份完整无脸回包即时中断当前动作，记为空值，丢失及等待恢复时不提供有效分数、眼宽或局部数据。重新定位相对中断前的双眼中心偏移各轴不超过其眼宽 45%，宽度变化不超过 25%，重新连续 4 次及时测到双眼分数及暗带才恢复。位置只在内存核对。750 ms 上限从首次缺测计，不因多次漏检延期。超时、位置不符、失焦、界面卡住、结束时仍未恢复或进程退出未确认都不允许保留。该保护不能确认人员身份，也不代表将来允许按键维持 750 ms。无脸不自动标为闭眼。
- **r6 现行恢复规则，取代 r3、r4 的单次位置或眼宽不符即停止。** [采集桥接](../windows/Rightpad.Face.PersonalTail/TailLink.cs)在重新定位期间固定中断前的双眼位置和眼宽。位置超过 45% 或宽度变化超过 25% 的回包留空、重新累计，不更新参照、最近有效时刻或截止时间。两侧位置、眼宽、分数、暗带都合格，帧龄小于 100 毫秒，连续四次且相邻取帧间隔不超过 65 毫秒，才从第四次开始新片段。期间所有空值都让三路算法重置，中断涉及的动作不标方向。收到首个无脸帧起的截止时间按该帧取帧时刻计算，达到 750 毫秒仍停止。NoReturn 表示此前始终无脸，Position 或 Scale 表示截止前最后一次仍有相应偏差，其他已返回但未达标的情况为 Unstable。正常追踪中的突跳保护、失焦停止及两次明确保留均未放宽。
- 0～3 秒开场参考，3～15 秒自然观看，15～20 秒独立无指令对照，再用 6 个约 5 秒的提示，左、右、自然观看各两次，打乱顺序。大字切换时记入相对时钟，未测实际屏幕发光时刻。一次轻闭就放松，另一只眼可以跟着眯。无须睁大、闭满 5 秒或主动演示正常眨眼。
- [动作标记与回放](../windows/Rightpad.Face.PersonalReplay/PersonalTrial.cs)使用预先固定的探索规则 opening-median-iqr/2。前 3 秒及时完整帧少于 20 个时，整场不产生明确候选。各眼分别取闭合分数、暗带的中位数，变化幅度以 3 倍四分位距为尺度，下限分别是 18 个分数点和眼宽的 3 个百分点。任一侧分数升高或暗带下降达一个尺度，标一次潜在变化。连续两帧完整且均回到半个尺度以内算恢复。缺分、迟到或超过 65 ms 的间隔标中断。暗带缺失不制造收窄，也不能用来确认恢复。该规则尚未通过本人单眼判定验收。
- [事后配对](../windows/Rightpad.Face.PersonalReplay/Pairing.cs)只在各算法运行及变化查找完成后使用提示与本人回答。仅当本人确认、整段唯一、起点在提示后 0.2～2 秒、此前放松且段内恢复时才列候选。多段、未找到、跨界、中断、越界分别记录。有跳过或不确定时整场主动动作不标方向。自然观看不自动标成眨眼。三套原算法依次为 A4、左 L3 右 A4、第五版，报告次数按送达时间汇总。无指令对照只计 15～20 秒和两段自然提示，合计约 15 秒。候选、报告均不能换算成准确率。

## 个人资料

[窗口](../windows/Rightpad.Face.PersonalWindow/GuidedObservation.cs)默认仅本次，回答动作问题不会保存。仅开始前选「保留数字用于对照」且正常结束后再点「确认保留数字」，才在本机写入一场。位置为 `%LOCALAPPDATA%\Rightpad.Face.Personal\Personal-v1`。不保存照片、视频、声音、原图坐标或设备序列号。只保留整场相对时间、分数、眼宽、暗带、局部边缘及掩码、眯眼分数、三处有符号间距、提示与回答和格式、用途、到期等说明。负间距保留符号，缺测保留为空，不能把负值当成解剖结论。

[资料管理](../windows/Rightpad.Face.PersonalWindow/EyeVault.cs)限制本机固定盘、当前账户目录及独占访问。每场最多 4096 帧，单个文件上限 8 MB，使用 Windows DPAPI 当前用户保护，无法隔离同一账户下运行的其他程序。只写加密临时文件，经解密、校验及完整回放一致后同目录更名，旧场次不覆盖。7 天后拒绝使用，下次打开资料或保存时清理，不设后台任务。资料损坏或无法解密时不可用，可手动删除。没有训练许可、模型、图像备份或额外导出。删除为文件系统常规删除。

## 隔离验证

[r5 构建](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r5/evidence/replay-build.log)未找到指定 SDK，未运行任何观察。r6 仅为当前进程选用已有便携 SDK 10.0.404，在全新任务运行 TestFacePersonalLocation，包含 TestFacePersonalSample 全套。五个托管项目均零警告、零错误。[十种构造窗口流程](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-pattern.log)及[九种定位诊断](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/location-pattern.log)通过。构造序列在连续三次匹配后分别加入超限位置、超限眼宽和缺失暗带，每次从头累计。2500 帧加密回读后有 3 帧无脸、17 帧恢复中，中断的动作无方向，后续完整候选仍能配对。另测第 4 次在 749 毫秒送达可恢复，恰好 750 毫秒拒绝。持续无脸、偏移或眼宽变化仍停止。验证[保留选项](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-pattern/compare.png)、[动作回答](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-pattern/review.png)、[第二次确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-pattern/choice.png)和[构造回放](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-pattern/detail.png)。这些数字和截图全部来自构造数据。

[开发入口](../tools/Invoke-Development.ps1)使用 TestFacePersonalSample 从空任务复测 P1 至 P3f，P3g 构造数据与真实目录分开。检查仅本次、拒绝保留、失焦、观察中断、退出失败、确认保留、加密读回、损坏、到期、删除与残留临时文件清理。用保留负间距、缺测和两区边缘的 2500 帧构造序列核对实时及离线三路轨迹一致，r3、r4 的四个构造主动提示中一个含两段变化、一个发生缺测，验证只留下两个候选。另用官方模型处理视频进程生成的 4K 图案验证无脸停止。ViewFacePersonalSample 仅在当次授权下凭同任务验证结果运行一次。普通证据只含技术状态，不写个人序列。

r4 五个托管项目零警告零错误。[构造检查日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-pattern.log)中十种窗口路径及五类停止原因通过。构造 4K 图案走真实模型，开场约 5 秒无人脸退出。核对[检查凭据](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-ready.json)及以下构造界面，未在 r4 打开摄像头。

- [未重新定位](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-pattern/long-loss.png) · [双眼未稳定](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-pattern/unstable.png) · [位置变化](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-pattern/moved.png) · [眼宽变化](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r4/evidence/sample-pattern/scale.png)
- [r3 缺测提示与保留选择](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r3/evidence/sample-pattern/choice.png) · [r3 本机回放](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r3/evidence/sample-pattern/detail.png)

## 下次建议

先处理自然观看时的定位连续性，暂不原样重复 50 秒或延长允许拼接的时间。建议独立验证当官方全脸定位失效时，能否在同一帧原始 4K 中根据眼周稳定纹理重新找到双眼。先用构造画面检验位移、尺度、遮挡、画面切换、拒绝错误匹配和恢复后的一致性。局部结果只供对照，缺测仍立即切断动作。不可照抄旧坐标、补造分数或自动拿来训练。[P3i](T10_PERSONAL_TRACKING_P3I.md)已完成上述离线验证，[P3j](T10_PERSONAL_TRACKING_P3J.md)已完成真人自然观看对照，未遇到真实漏检。P3g 采集保护保持不变。
