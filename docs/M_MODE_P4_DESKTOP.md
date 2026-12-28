# M 模式 P4 · 桌面自由体验

**2026-12-24 12:56～12:58**　本人选择日常桌面、浮窗、最长 15 分钟。实际运行约 1 分 43 秒，收到浮窗「结束」操作后正常返回。日常接收器已恢复，小米真实移动和普通左键按下、松开均已通过。没有再次启动或改变正式设置。

**体验后补充**　[本人对首轮的最终反馈](M_MODE_P4_RESULTS.md#本人后续反馈)为两组仍抖、18 偏快、乙未感到明显拖手，主观同速操作均不如 C-Z1。该判断来自本人随后说明。下表仅说明各组何时真正生效。第二轮方向见 [P5 研究计划](M_MODE_P5_PLAN.md)。

## 实际体验

- [首轮短测](M_MODE_P4_RESULTS.md)后本人希望自由操作。临时 r5 保留甲组原版 M-R1、乙组 M5-L24，固定 18/18，自动切换关闭。去掉目标顺序、进圈停留、单块时限和投票。允许在同一交互桌面切换前台应用。浮窗上沿可拖动，点「甲」「乙」选择，已生效组高亮。点「结束」或满 15 分钟自动回日常版。计时从空白窗确认完成起算。
- 桌面体验没有记录窗口名称、应用路径、光标坐标或屏幕内容。独立运行诊断保留连接、接触起止及输出统计，浮窗记录切换和时间。乙生效仅约 6.7 秒，不能据此评价两组优劣、误触率或偏好。首轮的「差不多」只指先前目标测试。
- [原始事件](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/desktop.jsonl)中的 r5 日志字段 `group` 字母写反。界面、实际选择和 `request` 方向正确。保留原件，根据初始甲、请求目标、成功应用事件和实际状态检查重建[校正副本](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/desktop-reviewed.json)。毫秒按体验计时器计，包含空闲与等待。甲累计 96.447 秒，乙累计 6.692 秒。

| 相对时间 | 实际事件 |
|---|---|
| 0～76.657 秒 | 手动选择前默认甲 |
| 76.657、81.156 秒 | 两次请求乙，当前仍为甲 |
| 82.739 秒 | 乙生效，距第一次请求 6.082 秒 |
| 89.007 秒 | 请求甲 |
| 89.431 秒 | 甲生效，等待 0.424 秒 |
| 103.139 秒 | 浮窗结束，进程正常退出 |

首次切组有明显等待。[接收器诊断](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/diagnostics/flight-recorder.log)显示其间多次再次落指，空档普遍短于 350 ms。r5 需要接触、尾段和鼠标按键都释放，并连续空闲至少 350 ms。切组时间不能解释为滤波延迟。若以后继续，优先检查切组等待和反馈，避免把尚未生效的体验记给另一组。不得在拖动、按住或尾段仍活动时直接换算法。

## 保护与复核

- [r5 完整回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r5/evidence/windows-tests.log) 961 / 961，[专用回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r5/evidence/trial-tests.log)和[原临时版本备份](C:/rightpad-artifacts/test-results/20261224-mtrial-r5/recovery/trial-r4-before-update/)齐备。沿用独立的 r3 临时目录，[安装记录](C:/rightpad-artifacts/test-results/20261224-mtrial-r5/evidence/temporary-install.json)与[实际加载的 r5 DLL](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/loaded.json)对应。程序源码与工具分开，未修改正式接收器、手机、键位或防火墙。
- 第一次自由体验预检把不存在的正式开始标记当成已超时，[保留失败记录](C:/rightpad-artifacts/test-results/mtrial-20261224-125013-321/Reserve-error.json)。随后分离演练和正式时间。12:53 的首次切换在[入场复核](C:/rightpad-artifacts/test-results/mtrial-20261224-125230-243/input.json)时已收到移动和完整左键，但确认窗提前关闭，接着又发生触摸，4 秒内未观察到空闲，自动恢复到 24824，[真实回程通过](C:/rightpad-artifacts/test-results/mtrial-20261224-125230-243/post-input.json)。此轮未开计时。
- 修复后空白窗轻点成功时保持可见，显示「已收到，请抬指稍候」，同步核实同一发送会话、移动、普通左键按下与松开、无活动接触和健康状态。核实后才关闭。本人明确选择继续。[独立预检](C:/rightpad-artifacts/test-results/mtrial-20261224-125437-932/inspected.json)通过，使用[新备份](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/recovery/)和独立双进程保护。[入场](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/input.json) 21 个样本、123 次移动、125 次输出。临时版 PID 21168，甲乙均在同一实例内切换。
- [回程](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/post-input.json) 42 个样本、125 次移动、127 次鼠标输出，空白窗收到移动、普通左键按下与松开。[最终核验](C:/rightpad-artifacts/test-results/mtrial-20261224-125532-132/post-final.json)日常 PID 25232、守护 10788，UDP 50000 和 50001 归同一实例，原 DLL、设置及接收器身份一致，C-Z1 250 Hz、10/10，自动切换关闭，小米 Connected，输出零失败，临时保护任务为 0。编号是当时快照。
- r6 在[桌面浮窗](../tools/Rightpad.MTrial/DesktopTrial.cs)中统一记录字母映射，新增对实际选中状态的[模拟回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r6/evidence/trial-tests.log)。[完整回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r6/evidence/windows-tests.log) 961 / 961 通过，只进行了隔离构建验证，未更新临时安装或再次接管。后续若本人明确要求继续，先核对版本、备份与恢复条件，使用新受测包和新预检。已结束的授权、预检编号和旧时间上限不能直接沿用。
