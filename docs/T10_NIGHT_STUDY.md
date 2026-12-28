# Tail 2S 夜间成像自动分析

2026-12-26，主对话选 A。[NightStudy](../windows/Rightpad.Face.NightStudy/Rightpad.Face.NightStudy.csproj) 已完成独立开发和隔离验证。演示只接受内置的人工光学图案、时间、眼位和读数。没有设备枚举、相机、模型、真人资料、按键、设置或外部图像入口。上一轮 [JointWatch 复测](T10_JOINT_WATCH.md#单次复测已完成)只确认本人见到两种方法对照、逐帧曝光和 ISO，本轮没有这些个人读数可用。

## 如何查看

[构造演示](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/candidate/Night-Demo.cmd)默认显示「自动分析」。用左键点「切换示例」循环查看固定侧光、读数缺失、亮度与细节三种情况，每次回到首页。可选看曝光与帧率、双眼画质、三种方法。所有页面均标记为构造演示。无需开关寻影大师或摄像头。

- [首页](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/overview.png) · [曝光与帧率](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/exposure.png) · [双眼画质](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/quality.png) · [三种方法](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/methods.png)
- [缺测保护](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/missing.png) · [变亮却损失对比度](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/tradeoff.png)

## 如何判读

1. [三档测量](../windows/Rightpad.Face.NightStudy/Survey.cs)复用 [ExposureStudy](T10_EXPOSURE_STUDY.md) 的 3840 × 2160 格式校验、时间、画质、覆盖和释放规则。按 60、50、30 顺序分别预热 1 秒、统计 4 秒。每档重新计时并核对实际格式分数。源时间缺失或重复只计送达，排除其曝光和画面，打断连续段。定位票据、原帧顺序、时间和结束状态不符时拒绝整组。构造的计算完成时刻也必须在原帧 100 毫秒以内且未到统计截止。回包或控件查询晚于声明的释放时刻会使整组无效。
2. [曝光判断](../windows/Rightpad.Face.NightStudy/Limits.cs)按协商帧周期的 90% 至周期加 0.1 毫秒计为接近，超过上界单列。ISO ≥ 6400 仅作高值比较。必须是同一张有效帧的曝光接近周期且 ISO 高才计入联合次数。各自的中位数、末次控件读数均不能代替。控件基础和扩展曝光标志分开核对，支持未知、冲突、更改。缺测不补值。
3. 同帧齐全数量须同时达到理论 4 秒帧数及实际送达数量的 70%，才概括该档。多数以所有时间有效帧为分母，须严格过半。曝光时长缺失足以改变结论时保留未知。以上和 ISO 参考值均为本次诊断规则，无法据此确定真实曝光上限、测光策略或自动比手动暗的原因。
4. [同帧方法比较](../windows/Rightpad.Face.NightStudy/Methods.cs)仅在双眼位置与测量区域都有效时，向原暗带、方法 C 和研究方法 F 提交同一原图与位置。可测次数分左、右、双眼，缺测留在共同分母中，绝不跨眼、跨帧或跨方法补齐。失测、异常源时钟、采集跳号、长间隔或两次测量相隔超过 50 毫秒都会中断连续计数。从第 4 对开始计终点，时长按首末间隔。至少 20 对且有效时间覆盖达到 70% 才展示该档眼区和方法对照。F 的[已知误收风险](T10_LIGHT_STUDY_NEXT.md)仍然有效，保留在本离线工程。
5. [自动分析](../windows/Rightpad.Face.NightStudy/Analysis.cs)在首页标出暗侧、曝光接近周期的情况和三种方法可测次数的相对关系。仅在三档暗侧一致时比较同侧亮度和对比度。额外提示变亮伴随的对比度下降和时间异常。亮度、对比度、边缘和可测性均不等价于动作识别准确率。没有选择最佳档、改设置或接入判向。

## 隔离验证

[验证脚本](../tools/Test-FaceNightStudy.ps1)使用独立任务、空包源、单节点 Release，核对 13 份已有纯源码与三份 r6 记录。构造检查只用受限的 --fixture 目录。没有启动可见窗口。--demo 只显示相同生成示例。解码后只保留分档汇总，原图缓冲用后清空。保存的图和日志均为程序生成的验证证据。

| 检查 | 观察到的结果 |
|---|---|
| [首轮 r1](C:/rightpad-artifacts/test-results/20261226-face-night-study-r1/evidence/night-check.log) | 构建和检查通过。逐图复查后，改进同帧覆盖不足的提示，明确 C 与原方法、F 与 C 的对照关系。 |
| [r2 构建](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/night-build.log) · [检查](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/night-check.log) | 零警告、零错误。3 组共 9 段。核对 12 个离屏页面状态、切换后复位、关闭与 6 张生成图。[38 项文件](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/night-files.json)和[演示入口及 6 图](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/generated-files.json)再次核对一致。 |
| [曝光边界](../windows/Rightpad.Face.NightStudy/LimitChecks.cs) | 相同单项分布重新错开后，近周期且高 ISO 的同帧次数由 100 变为 0。包含 70% 临界、精确半数、整数和分数帧率、控制标志冲突和读取缺失。 |
| [人工干扰](../windows/Rightpad.Face.NightStudy/MethodChecks.cs) | 人工投影条纹令三种方法连续 5 次都报告双眼可测。另有暗侧、单列反光、黑场、50 毫秒边界、错票和超时检查。 |
| [整段构造](../windows/Rightpad.Face.NightStudy/Checks.cs) | 缺测示例的 60 档曝光和 ISO 各 120 帧、同帧 0/240。50 档有 60 对位置但只覆盖 59%，不报告方法排名。另一示例 30 档变亮、对比度下降且出现 10 次重复源时间。三组都使用虚构规律，不得推断真实相机表现。 |

## 以后可选的数字汇总设计

本轮只设计，不提供个人数据写盘入口。默认仅在内存中显示，关闭、失焦或取消即丢弃。以后如需本人免记数字的分析，可在本人明确同意具体范围、保存位置、有效期与允许读取者后，单独实现一次性汇总。不从取景授权推导保存授权，不沿用旧资料的期限。

- 只考虑每档一行，包含档位与实际帧率、重复和缺失数量、曝光及 ISO 各自中位数与有效数量、同帧联合计数、曝光模式、定位覆盖、左右亮度与对比度、各批准方法的双眼可测分子分母及最长连续时长。未达到门槛的项只标未提供或不足。
- 排除原图、眼区裁切、视频、坐标、逐帧读数、曲线、设备标识和具体动作。只有完整结束且确认释放后才能产生候选摘要。本人可用左键查看范围并拒绝，默认不保存。个人汇总不得混入构造日志、界面图、通用交接或 Git。

下一步如要接入真人路径，需要独立处理真实取帧、换档、预热是否足够、回包时限和两端释放。实际测试、保存与读取均未授权。三排 DEF 和日常 F7 不变。
