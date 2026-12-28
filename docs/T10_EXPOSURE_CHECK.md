# Tail 2S 自动曝光检查

2026-12-27 · 主对话 · ExposureCheck r2 · 隔离构造验证完成

**面部辅助输入暂时保留自动曝光。** [NightWatch 三档观察](T10_NIGHT_WATCH.md)时，4K60、4K50、4K30 均读到自动模式，逐帧曝光时间和 ISO 均缺失。这个记录只说明当时控件报告的模式。本次没有查询设备当前状态。本人在夜间关闭自动曝光后画面变亮的[反馈](T10_IMAGING_P3U.md)保留。没有同灯光、机位和帧率下的开关对照，尚不能判定哪种设置对眼部输入更好，也未查明真机缺值位置和自动偏暗原因。

[离线演示入口](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/candidate/Exposure-Check-Demo.cmd)仅用程序生成的数据。左键点「下个示例」切换，点「诊断明细」看分段计数。没有摄像头、模型或回传入口。以下图中数字均为模拟。

[开，缺逐帧数据](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/AutoEmpty.png) · [关，有逐帧数据](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/Manual.png) · [后段才出现](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/Late.png) · [控件冲突](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/Conflict.png) · [未知](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/Unknown.png) · [分段明细](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/patterns/detail.png)

## 如何判读

- [开关判定](../windows/Rightpad.Face.ExposureCheck/Diagnosis.cs)只看基础和扩展曝光控件的自动标记。每秒至多查询一次，跨时段的查询单列。两控件同次矛盾优先报冲突，同一控件先后相反报变化，只有不同控件分次给出相反结果也报冲突。没有有效标记报未知。始终显示有标记的次数和查询总数。结论只覆盖读到的状态，ISO 自动、快门数值和逐帧信息均不参与。
- [单条模拟 4K60 流](../windows/Rightpad.Face.ExposureCheck/ExposureRun.cs)从确认开始分为预热 1 秒、前 4 秒和后 11 秒。总览只合并后两段，便于核对[此前两种统计时长](T10_FRAME_METADATA_STUDY.md)。控制和帧信息分别在内存中用原有格式封包、解包并逐项核对。缺源时间或源时间重复的帧计入送达，不计入有效帧，跨段继续去重。流不连续、封包不符、取消或未确认正常结束时不出完整报告。
- [属性检查](../windows/Rightpad.Face.ExposureCheck/FrameProbe.cs)区分帧属性、采集子表、曝光时间与 ISO 字段。每个可达的原始字段只查一次，分别记录缺失、读取异常、类型不符和数值无效，复用原读数校验。核对封包前、接收后、时间筛选后三层，分开统计单项及同帧配对。未模拟传感器、驱动或真实像素格式转换。

## 复核与下一步

[独立工程](../windows/Rightpad.Face.ExposureCheck) · [验证脚本](../tools/Test-FaceExposureCheck.ps1) · [r1 检查](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r1/evidence/checks.log) · [r2 构建](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/build.log) · [原生属性表](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/probe-check.log) · [离线检查](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/checks.log) · [输入清单](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/inputs.json) · [产物清单](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/outputs.json)

两轮通过。r2 改善未知和冲突提示，两个检查日志分别与 r1 一致。12 组原生 WinRT 构造表与原读取器一致。另测 90 种标量组合、自动曝光与自动 ISO 取值相反、稀疏读数、时间边界和故障退出。8 个示例各 960 个模拟帧，两个尺寸共 32 个离屏页面，检查翻页、重置与关闭。复核 29 项输入、16 项产物哈希无变化。没有在交互桌面开窗验收。复跑时在 C:\rightpad 使用 `.\tools\Test-FaceExposureCheck.ps1 -Task 20261227-face-aecheck-r3`，编号已占用则递增。

主对话采纳[眼区独立研究](T10_EYE_RELIABILITY_STUDY.md)的分侧解释原则。读数稳定也可能量错眼睑位置，维持两路判据。若下一步要选开关，优先在同一 4K60、同机位和灯光下进行一次自动与手动对照，分别看两眼尤其是较暗侧的眼睑边界、自然动作时的拖影与亮度稳定性。只追查元数据不能回答画质问题。真实对照、改设置及恢复、主动回传范围须另行确定。本轮未操作设备、读取个人样本、训练、接键、修改日常输入或操作 Git。
