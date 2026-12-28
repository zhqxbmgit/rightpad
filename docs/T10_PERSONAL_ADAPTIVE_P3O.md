# P3o 自适应个人动作观察

2026-12-26 · 本人选择 A，在 [P3n 动作分段](T10_PERSONAL_SEGMENT_REVIEW_P3N.md) 基础上改进独立观察。仅限本机数字对照。仍以本人日常轻闭为准，另一只眼可自然跟眯，不要求撑眼、抢时间、延长动作或补做。单眼正式体验仍为 DEF。

## 使用流程

[观察窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)默认仅本次。本人点开始预览才启动 Tail 2S 和本机官方 CPU 模型。沿用 4K60、软件左转 22°、转正的 1080p 模型输入及原始 4K 局部测量。本人确认预览后最多等 15 秒，连续四次有效才开始计时。预览与开场均排除。失焦或主动停止按原流程丢弃。没有云台或变焦指令，未使用麦克风，无训练或按键路径。

[提示与恢复](../windows/Rightpad.Face.PersonalReplay/AdaptivePace.cs)由计时和已送达的测量决定。先两段各 7 秒自然观看，再随机安排六段，左、右、自然观看各两段。后六段使用同一套时机选择，调度器看不到左右、本人回答或三套旧算法的判定。

- 每段独立使用前 3 秒的完整参考和 P3n 稳定参考。段内 3.3 秒开始等待。两眼四项测量都回到参考附近，连续至少 120 毫秒、至少 4 次、相邻间隔不超过 65 毫秒，最新取帧距当前小于 100 毫秒才给出提示。到段内 5.1 秒仍未等到就跳过。无效段按原规则清空测量。
- 动作文字出现 2.2 秒后恢复自然观看提示。提示后至少留出 3 秒。若恢复仍未稳定，等待到段内 8.84 秒起的首个界面计时点。逐段上限 9 秒，整场正式观察约 52 至 68 秒。开场和本人操作所需时间另计。等待恢复不等于要求本人保持闭眼。
- 两眼分数上升与暗带变薄的门槛沿用 P3n。稳定条件使用每只眼相对参考的四项变化上界，均不超过各自变化门槛的 65%。这是调度条件，不能证明睁眼意图、机械性闭合时刻或正确识别。定时上限到了不保证完全恢复。未恢复、多次变化和不确定场次不能强行贴标签。

## 资料与回放

[采集桥](../windows/Rightpad.Face.PersonalTail/TailLink.cs)在同一把锁内更新分段边界和接收测量，按取帧时间归段。提示时间采用界面更新决定时刻。定位中断沿用 [P3k 规则](T10_PERSONAL_SEGMENTS_P3K.md#分段规则)，不补帧，不跨段借用。完整段保留提示前后全段的数字供事后对照。已显示后受损和未显示而跳过分别处理。

[回放](../windows/Rightpad.Face.PersonalReplay/Segments.cs)保留旧版固定时钟读取路径。版本 3 新增九个相对边界，核对时限、提示窗口、提示当时可见的稳定依据、被排除段的清空情况及三路逐帧回放。原三路判定与原配对仍独立保留。新版观察结果中的「单段候选」来自 P3n，不代表真实成功率。

相机和模型正常退出后再问本人回答。只有观察前选择保留对照、观察后再次确认保留才允许 [本机加密保存](../windows/Rightpad.Face.PersonalWindow/EyeVault.cs)，当前 Windows 账户 DPAPI，7 天停用，可提前删除。保存前核对解密、动态边界、原帧、回答和回放。没有图像、声音、截图、训练或按键。技术日志不含本人时序、回答或分场回放统计。个人资料查看与删除使用本次任务 candidate 下的 My-Eye-Data.cmd，旧版管理工具无法理解新格式。

## 隔离验证

使用已有便携 SDK 及 TestFacePersonalSample 独立任务。[r1 构造验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-pattern.log)五个项目构建均为零警告、零错误。原 14 个分段流程、5 个开场场景、P3n 离线构造检查和 [8 个自适应流程](../windows/Rightpad.Face.PersonalTail/AdaptiveChecks.cs)通过。检查提示时刚好发生收窄、回睁推迟、连续超时、整段排除、时钟篡改、旧格式读取、逐帧回放、默认仅本次、拒绝、双重同意、失焦、取消及退出失败。构造满六段均等待到上限的场景共 67.04 秒。官方模型在 4K 构造画面上验证 15 秒始终无脸时不出提示，正常停止。

已查看构造界面 [开始选择](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-pattern/adaptive-home.png)、[延迟提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-pattern/adaptive-cue.png)、[自然恢复](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-pattern/adaptive-return.png)和[再次确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-pattern/adaptive-choice.png)。数字均为构造数据。

## 本人观察

2026-12-26 本人选择 A 的一次真实观察已结束。本场使用 [r1 凭据](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-ready.json) 和 ViewFacePersonalSample。[技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/evidence/sample-view.log)记录开场 142 毫秒即连续四次合格，含预览取景 63.111 秒、3786 帧、送达 59.97 帧/秒。官方 CPU 推理中位 5.3 毫秒。取景与模型工作端均正常应答，退出码 0，无强制停止。核对无本场进程残留，临时目录仅有空使用标记及字体缓存。本人双重选择保留，版本 3 加密回读与回放通过。未训练，未接键，未改动日常系统。

自适应流程能跳过不合适的提示时机及等待恢复，但仍会见到多次变化或部分回落再收窄。无法据此确定是哪一次有意动作，不能从旧算法报告挑选真值。跳过标志本身不细分参考不足和一直未稳定。具体回放数字、时序和回答不进入技术文档。本次授权已结束。后续建议如另获授权，先用已有数字评估整段提示和自然对照的差异，保留歧义，不继续重复同一场取景。
