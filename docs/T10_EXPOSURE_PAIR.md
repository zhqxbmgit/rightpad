# Tail 2S 夜间自动与手动曝光对照

2026-12-27 · ExposurePair r2 · 主对话 · 开发与隔离验证

**暂时沿用自动曝光。** [上次三档](T10_NIGHT_WATCH.md)均处在自动模式，[逐帧快门和 ISO 缺失](T10_EXPOSURE_CHECK.md)不妨碍分别比较两眼画质。本人夜间关掉后变亮的反馈仍有效。本轮没有设备测量，无法确定实际哪档更好。

[离线演示](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/candidate/Exposure-Pair-Demo.cmd)仅生成图案和模拟参数。按「开始模拟对照」查看放大图，按「分侧明细」查看统计。「下个示例」替换本轮，不需要记数。「模拟交给助手并关闭」只在程序内部验证交付并丢弃。没有真实提交或取景入口。启动器依赖本机已有的便携 .NET 10.0.404。

[首页](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/home.png) · [放大对照](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/Lift.png) · [同组明细](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/counts-Lift.png) · [相反情况](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/Dim.png) · [反光](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/Glare.png) · [眼位不足](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/Lost.png) · [两档相同](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/patterns/Equal.png)

## 如何比较

1. [独立项目](../windows/Rightpad.Face.ExposurePair/Rightpad.Face.ExposurePair.csproj)链接 NightWatch 真实构建清单中同一版的 14 项纯计算源文件。没有链接真实采集或模型。用同一软件转正角度、相同位置、帧率、帧序和图案相位。曝光变化由不同构造图案模拟，没有推算传感器成像效果。
2. [两档流程](../windows/Rightpad.Face.ExposurePair/Compare.cs)先测原模式。确认结束与释放后切换一次，第二档结束后恢复。两档协商格式必须完全相同，均为 3840 × 2160 的 60 帧档。每档单独预热 1 秒、统计 4 秒，时间来自虚拟时钟。演示加速运行。真机是否能在此时间内稳定尚未验证。
3. [计时与核对](../windows/Rightpad.Face.ExposurePair/Interval.cs)按秒检查曝光控件，统计期四个时段都要确认。拒绝控件冲突、错档、跨秒、手动快门或固定 ISO 不符、异常中断。ISO 自动不能代替自动曝光标志。逐帧曝光时间和 ISO 按原字段独立汇总，缺失不填补。手动 16.67 毫秒和 ISO 6400 仅作虚拟示例，不能直接写入真机。
4. 左右眼共用同一张原图和有效眼位，复用 [Eyes](../windows/Rightpad.Face.JointStudy/Eyes.cs) 的四次重获、时效和断开规则。有效对至少 20、覆盖至少 70% 才发布。保留每眼亮度、P95 与 P5 之差、对比度、边缘、残差、黑白占比。沿用原暗带和 C 的全部判据，按[独立研究结论](T10_EYE_RELIABILITY_STUDY.md)分别显示左右次数、共同分母与同帧双眼次数。低覆盖隐藏该档眼图与明细，不记零分。
5. [放大页](../windows/Rightpad.Face.ExposurePair/Panel.cs)在统计中点后 100 毫秒内取同一时刻的两块 168 × 84 原图区域，按眼轴转正，固定倍率，无单侧补亮。取样与两种方法的成功无关。它是示意单帧，不能代替持续观察、证明眼睑位置或衡量运动拖影。真机接入前还需把裁图与主线眼位最终接纳的同帧票据绑定，复核实际眼宽与构图。真机若要保留四个局部图直到结果关闭，须先说明临时内存范围并获准。没有图片回传设计。
6. [模拟交付](../windows/Rightpad.Face.ExposurePair/Handoff.cs)仅允许主动点选一次，超时 5 分钟、失焦、最小化、关闭或重复都丢弃。仅固定字段，包括先后顺序、4K60 档、手动设置、送达率及有效帧数、逐帧曝光与 ISO 中位数和同帧配对数、眼位分母与覆盖及每侧画质和两方法次数。无图像、坐标、逐帧序列、自由文本或标识。窗口只做内存回环。单独的测试进程用构造摘要验证[接收脚本](../tools/ExposurePairSummary.ps1)，正常退出且恢复确认才接收一行。测试用前缀与真实 NightWatch 隔离。无剪贴板或摘要文件。

## 恢复设计及真机边界

[保护逻辑](../windows/Rightpad.Face.ExposurePair/Protection.cs)只操作虚拟对象。模拟保存自动开关、测光、补偿、自动 ISO 范围、备用手动快门、ISO 和固定状态。原模式可以是开或关。快照不完整、目标不符或不支持恢复则不切换。写后核对整个配置。正常、异常和取消均走同一恢复路径，恢复重试后连续两次核对原值。失败保留待恢复状态，阻止展示结果和交付，拒绝向身份不符的设备写入。

演示使用进程内虚拟保护。另起的虚拟保护进程在测试中独自持有模拟设备和快照，接收正常结束、控制管道断开或等待超时后恢复。测试超时仅用于构造。没有验证真机可写性、持久化、脱离终端存活、设备拔插恢复或实际控制器崩溃后的恢复。

真机下一步优先只读确认以下条件，不以历史寻影大师界面值作备份。

- 唯一目标和同一实例可确认。完整配置包括当前未启用模式的参数、厂商人脸测光以及可能联动的 ISO、EV 等字段。确认哪些字段可独立读回，哪些操作会隐式改值。只读能力不足时先报告具体缺项，保持原设置。
- 真机写入前另行获得授权。先保存与实例绑定的可恢复快照，核验恢复路径与权限，在独立于观察窗口和当前终端的保护进程中布防，由保护进程独占写入。失焦、退出、心跳丢失和超时都先停止观察和释放，再恢复并读回。恢复失败须保留原值和未完成标志，重新识别完全相同的实例再恢复，禁止误写其他设备。
- 后续观察需本人明确选择，沿用本人自行管理寻影大师预览、点击开始和确认方向。固定照明、机位、焦距和 4K60。核对两档分侧暗部边界、亮侧反光、自然动作时清晰度和亮度波动。读数多、亮度高不能单独选优。仍未取得任何真机观察、更改设置、保存资料或正式提交授权。

## 验证

[脚本](../tools/Test-FaceExposurePair.ps1) · [r1 检查](C:/rightpad-artifacts/test-results/20261227-face-aepair-r1/evidence/checks.log) · [r2 构建](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/build.log) · [主检查](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/checks.log) · [保护子进程](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/guard.log) · [接收验证](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/summary.log) · [输入清单](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/inputs.json) · [产物清单](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/outputs.json)

两轮通过。r2 缩小构造取样范围以去除图案边角空白，区分双眼次数和分母，补充控件时序检查与隔离进程摘要接收。最终零警告零错误。五组各两档，每档 300 个构造时点，统计期 240 帧。检查开关两种起点、左右变化相反、反光、定位不足、同图不同元数据、数据缺失、异常清理、拒绝和超时。24 个离屏状态、10 张构造界面图。31 项输入和 15 项产物复核一致。未进行交互桌面或本人体验验收。

需要独立复跑时，在 C:\rightpad 执行 `.\tools\Test-FaceExposurePair.ps1 -Task 20261227-face-aepair-r3`，已占用则递增。没有改动共享计算源码、原有单次标记、手机、日常 F7 或 Git。
