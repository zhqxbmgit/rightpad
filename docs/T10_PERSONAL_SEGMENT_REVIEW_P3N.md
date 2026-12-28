# P3n 个人动作分段与配对对照

2026-12-26 · 本人选择 A，开发离线分段工具并核对原有两场本机数字。此次未取景、未采集、未改动原资料或本人回答，未训练，未连接模拟或正式按键，未改动日常版。单眼验收结论仍为 DEF。

[上一步 P3m](T10_PERSONAL_CURVES_P3M.md) · [采集格式和边界](T10_PERSONAL_SEGMENTS_P3K.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md)

## 用法和范围

沿用 [P3m 曲线窗口](../windows/Rightpad.Face.PersonalWindow/CurveWindow.xaml.cs)。左上角为原配对与新分段的并列结果。紫色实条表示一段在窗口内恢复的单一变化。灰色虚条表示待复核区间，包括开始时还不能确认放松、变化未结束、再次收窄、跨界和缺测。只显示与本次对照窗口相交的区间。小旗仍标原三路算法的报告送达。紫条可以出现在自然观看段，不能当成确认动作。

复用 [TestFacePersonalCurves](../tools/Test-FacePersonalCurves.ps1) 构造验证。另设 ReadFacePersonalSegments 入口，沿用同一构建凭据、两个独立的历史时段、当前 Windows 账户 DPAPI、短时独占锁和只读入口。仍按原定 7 天期限，不清理或续期。仅本人选择查看时由 My-Eye-Curves.cmd 在内存绘图。此次离线对照后核对两份加密原件的文件名、长度、修改时间和内容散列均未改变。普通文档、截图及证据不包含本人动作时序、各场统计、序列、文件标识或回答详情。往后读取本人资料需对应授权。

## 方法

- [测量](../windows/Rightpad.Face.PersonalReplay/ChangeScan.cs)仅接收单个完整段的原始数字和段首时钟。每段独立重建参考，不接收提示、方向、答案、上个段的结果或三套算法的输出。旧版分段读取、原变化标记和三路历史算法均保留。
- **稳定参考**。只在前三秒已送达的完整测量中，找跨度至少 100 毫秒的双眼稳定小段。排除分数达到 60、暗带小于眼宽的 8%、相邻间隔超过 65 毫秒或不连续的情况。每侧分数极差不超过 12，暗带极差不超过眼宽的 3%。去重后要求至少 12 次且相邻覆盖累计 250 毫秒，按双眼较高的分数排序，取较低的一半。沿用原中位数及三倍四分位距，分数增量下限 18，暗带减量下限 3。任一门槛超出量程则拒绝建立参考。
- **收窄与恢复**。每帧须同一只眼同时满足分数升高与暗带变薄，左右任一侧可满足，不指定获胜侧。第一次越线即记起点。连续双信号至少 25 毫秒才有持续证据。两眼四项变化均降到各自门槛的 65% 以内，连续 80 毫秒才确认恢复。明显回落后再次收窄但未完整恢复的情况单列，不能直接合成单一动作。短尖峰、迟到、缺测、中断、开头未稳定和尾部未恢复不能产生明确配对。记录未恢复区间内的双信号变化供核查，不能据此解除歧义。所有时限均为离线分析条件，不是产品按键时长。
- **事后配对**。[SegmentReview](../windows/Rightpad.Face.PersonalReplay/SegmentReview.cs)只在分段结束后关联真实提示和本人回答。沿用 [Pairing.Join](../windows/Rightpad.Face.PersonalReplay/Pairing.cs) 的 0.2 至 2 秒起点范围及段内恢复要求。只有本人确认、窗口内唯一且已恢复、没有其他歧义时才列候选。其他变化即使在起点范围外，也可能使窗口不再唯一。确认动作与确定具体哪段变化对应动作是两件事。
- **自然对照**。独立核对无指令段能否碰巧满足唯一完整变化和相同起点时间条件。保留无指令属性，不指定方向，不推断具体眨眼。与第五版报告核对时按取帧时刻归段，窗口中的小旗按送达时刻绘制。分段不输出按键或意图分类。

## 验证与结果

[首轮构造检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r1/evidence/curves-check.log)错误地要求旧程序整个片段没有记录，包含了旧逻辑的开场等待恢复区间。修正检查为旧配对在提示窗口内确实找不到变化，未改原算法。[第二轮](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/curves-check.log)通过构造验证后做离线对照。[第三轮](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r3/evidence/curves-check.log)补充等待恢复期间的共同收窄证据和自然观看偶合检查，没有改配对门槛。两轮真实回放的配对结论一致。

最终仅构建数字回放与独立窗口，零警告、零错误。复测 P1、P2、P3a、P3b、P3m。新增[构造检查](../windows/Rightpad.Face.PersonalReplay/ChangeChecks.cs)覆盖原门槛不可达、稳定参考不足、左右互换、不同采样间隔、截去未来帧、配对时间上下边界、重复变化、部分与完整恢复、单帧波动、缺测、迟到、跨界、未确认和自然观看。检查提示与回答互换后测量分段完全一致。检查构造窗口[完整变化](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/sample-pattern/overview.png)、[中断](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/sample-pattern/edges.png)、[小尺寸](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/sample-pattern/gaps.png)、[未确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/sample-pattern/uncertain.png)、[自然观看](C:/rightpad-artifacts/test-results/20261226-face-personal-p3n-r2/evidence/sample-pattern/natural.png)。

本轮改进可以揭示原门槛漏掉的变化，但多段收窄、起点前未确认放松和末尾恢复不足仍使配对存在歧义。自然观看也能出现符合单段时间条件的变化。当前资料已用于开发，不能再作为独立验收场次。保留所有原始回答和不确定状态，未生成训练标签。

如本人另行选择，建议让程序在自然稳定时再提示，提示后为回睁留出观察余量。限定总时长，无法等到合适时机就跳过。本人仍按习惯轻闭，不必刻意睁眼或延长动作。保留整段提示级信息，避免强行给局部峰值贴方向标签。该流程尚未开发或授权。
