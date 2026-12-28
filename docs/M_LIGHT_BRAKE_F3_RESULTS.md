# M — 平滑轻刹 F3 参数与双频率

[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F2 推荐档](M_LIGHT_BRAKE_F2_RESULTS.md) · [交接首页](NEW_CHAT_HANDOFF.md)

**2026-12-24，F3 引擎离线通过。** 默认继续使用本人确认的 250 Hz、16 ms、轻刹 1.25。500 Hz 可在引擎中手动选择。下表中的极慢微移在 500 Hz 起步较迟，F6 需由本人体验。未改日常接收器、实际设置或手机，未开放页面，未进行桌面或游戏试用。下一步 [F4 旧设置迁移与切换](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f4-旧设置迁移与切换)。

## 同一输入的差异

[专项测试](../windows/Rightpad.Receiver.Tests/SmoothBrakeRateTests.cs)使用模拟时钟和内存输出。灵敏度 10/10，每 4 ms 送样。以落指为 0 ms，快速直线在 240 ms 到 1200 计数，随后分别保持、在 241 ms 抬指、或用同速折返至 480 ms。微移在 240 ms 到 18.75 计数后保持。时间单位 ms，位移单位为逻辑鼠标计数。首末时刻均按非零输出回调计算，包含重建等待和整数舍入，不包含手机网络和屏幕显示延迟。

|动作|Hz|首次|120 ms 位置|240 ms 位置|240 ms 后继续向前|首次向后|末次|最大输出间隔|最终位置|
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
|急停按住|250|16|402|1000|200|—|356|8|1200|
|急停按住|500|16|391|990|210|—|356|6|1200|
|抬指|250|16|402|1000|200|—|316|4|1200|
|抬指|500|16|391|990|210|—|314|4|1200|
|折返|250|16|402|1000|113|280|596|8|0|
|折返|500|16|391|990|120|280|596|8|0|
|微移|250|20|8|18|1|—|252|16|19|
|微移|500|38|6|15|4|—|300|30|19|

急停和抬指后的 200／210 计数来自当时尚未输出的真实位移，最终均未超过 1200。折返后两档均在 40 ms 后首次向后输出，随后没有再次转向。微移均分 19 次单计数输出。500 Hz 的低速停点保护会让持续细移更多地经过平滑计算，这条路径首步晚 18 ms，最后一步晚 48 ms。F6 优先试小目标微调和急停点击，保持 250 Hz 默认档。

## 生效范围与保护

- [独立参数](../windows/Rightpad.Receiver/Settings/SmoothBrakeParameters.cs)采用[计划表](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#七项参数和频率)的全部闭区间。最大加速度 20000～320000、最大速度 100～30000、平滑 8～100 ms、阻尼比 0.25～2、制动 1～3、位置阈值 0.01～2、速度阈值 0.1～10。拒绝非有限值、越界和非法频率。按钮步长留给 F5。F4／F5 复用同一校验，旧 C 的读取规则未放宽。
- [调度](../windows/Rightpad.Receiver/Motion/ResampledMotion.cs)用 RequestSmoothBrake 一次提交七项和手动档位。CaptureSmoothBrakeState 区分选择值、生效值和待切换状态。仅复用原频率枚举与时间换算。按住、抬指待完成、收尾中再次落指均保留原快照。同模式空闲换档保留余量，切出清空。03／01 始终 250 Hz，返回 M 恢复原选择。新引擎默认 250 Hz，频率不随参数保存。进程内重建接收链时的选择传递留给 F4。
- [运动引擎](../windows/Rightpad.Receiver/Motion/SmoothBrakeDynamics.cs)固定重建 12 ms。250／500 Hz 单步 4／2 ms，按住等待 8／16 步，按住递减 20／40 步，抬指递减 16／32 步。已开始递减时继承剩余步数。低速停点在 250 Hz 沿用原判断，500 Hz 等目标不变 4 ms。低速贴合与不足半计数的收尾均检查二维单步速度上限。漏唤醒只计算一次。慢速上限可能延长收尾，64 ms 是名义权重长度。
- [边界矩阵](../windows/Rightpad.Receiver.Tests/SmoothBrakeMatrixTests.cs)分别验证推荐值、14 个单项端点、128 个组合角点、3 个追加组合，共 146 组。每组跑急停、慢推、折返和抬指，两档各 584 例通过。最长到达终点为落指后 4484／4476 ms，包含刻意把最大速度设到 100 的极端情况。覆盖指定样例，不能保证所有连续取值都适合日常使用。

## 失败与复测

1. [首次专项](C:/rightpad-artifacts/test-results/20261224-m-light-f3-a/evidence/windows-tests.log) 295/296。首版遇到提前失败还重复计入终点错误。[补日志构建](C:/rightpad-artifacts/test-results/20261224-m-light-f3-b/evidence/windows-build.log)测试文件多一个括号，已修正。[重新逐例记录](C:/rightpad-artifacts/test-results/20261224-m-light-f3-c/evidence/windows-tests.log)列出 250 Hz 的全部 20 例，500 Hz 零例。
2. 其中 16 例为真实慢推逆向。250 Hz、8 ms、阻尼 2，制动 1 的一例在 88 ms 时目标 1.1，连续位置从 0.749642 回到 0.745474。该例整数输出未倒退。显式阻尼一步可抵消超过原速度的量。现按选定参数预先计算固定比例 `1 / max(1, 2 × 阻尼比 × 步长 / 平滑时间)`，同时作用于追赶和阻尼项，再限制加速度。两项时间使用相同单位。推荐档两频率均为 1，全程不随输入或负载调节。
3. 另 4 例是测试误将横轴首次转向当作纵轴必须同时转向。现按每轴实际首次转向分别检查连续位置和整数输出，任一轴再次反转均失败。[修正后专项](C:/rightpad-artifacts/test-results/20261224-m-light-f3-d/evidence/windows-tests.log) 296/296，[扩充后专项](C:/rightpad-artifacts/test-results/20261224-m-light-f3-e/evidence/windows-tests.log) 300/300。
4. 复跑[旧 Tau10 饱和折返](C_Z1_TAU10_VALIDATION.md#failed-stationary-output-gate)的输入。加速度 20000、速度 30000、阻尼 0.25、阈值 0.01／0.1，480 ms 返回原点后静止按住至 42 秒。制动 1／1.25／3 的最后非零输出在 250 Hz 为 1900／1756／1412 ms，在 500 Hz 为 1912／1768／1420 ms。六条均回到零，无持续振荡，重新移动与抬指通过。该极端组合仍有明显追赶时间。

## 验证与复跑

最终候选 `20261224-m-light-f3-f`，[构建](C:/rightpad-artifacts/test-results/20261224-m-light-f3-f/evidence/windows-build.log)零警告零错误，[Windows 回归](C:/rightpad-artifacts/test-results/20261224-m-light-f3-f/evidence/windows-tests.log) 970/970。含两档双灵敏度与固定倍率输出对照。[候选 DLL 身份](C:/rightpad-artifacts/test-results/20261224-m-f3-check-f/evidence/passed.txt)由对照工具核验构建清单、测试程序集目录与实际加载文件。

- [历史回放](C:/rightpad-artifacts/test-results/20261224-m-light-f3-f/evidence/lake-replay.log) 63 次接触、43,410 步，03／01 各零错误。different 表示两个模式彼此输出不同的步数。
- [逐步对照](C:/rightpad-artifacts/test-results/20261224-m-f3-check-f/evidence/compare.log)中 03、01、新 M 250 Hz 合计 1076 例、775636 步、274624 次非零输出，与 F1 一致。沿用 F2 的首次落指前空重置核验。r14 仅保护档 30 条路径、3020 步一致。[原 F2 候选复跑](C:/rightpad-artifacts/test-results/20261224-m-f3-recheck-f2/evidence/compare.log)也通过。
- 另一层逐笔汇总手指实际位移，核对整数终点和小数余量。两频率分别跑 10/10、15/15，每档每种倍率 131 例，包含来自 99 笔小米手势的 120 个送达场景及 11 个合成场景。取消和更换发送会话会主动丢弃旧位移，排除在完整终点核对之外。500 Hz 两组各 166766／166918 步，迟醒各漏 143 周期，无集中补发。另核对[实际跟踪元数据](C:/rightpad-artifacts/test-results/20261224-m-f3-check-f/evidence/M500-10/diagnostics/metadata.json)。
- 使用项目 SDK 和 PowerShell 7 运行[候选对照脚本](../tools/Rightpad.MBaseline/CheckCandidate.ps1)。后续构建须更换候选名，并另建验证目录。

```powershell
$check = 'm-f3-recheck-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
& .\tools\Rightpad.MBaseline\CheckCandidate.ps1 -Candidate '20261224-m-light-f3-f' -Task $check
```
