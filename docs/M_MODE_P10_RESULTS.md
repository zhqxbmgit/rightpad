# M 模式 P10 · 第二轮桌面体验记录

**2026-12-24 15:18～15:25 · 本人点「结束」，日常版及真实输入已恢复。** 本次启动授权已经用完。未选定正式方案，不自动重开。见 [P8 选择依据](M_MODE_P8_RESULTS.md)、[P9 临时包](M_MODE_P9_PREP.md)和[阶段表](M_MODE_P5_PLAN.md#阶段与交付)。

## 实际切换

本轮三组统一普通灵敏度 15/15，自动切换关闭。浮窗计时共 437.494 秒，默认甲。12 次请求全部生效，从请求到实际切换 140～189 ms，中位数 158 ms。此处包括抬指、尾段、空闲检查与界面轮询，不能用作光标跟随延迟。

| 分组 | 算法 | 累计生效时间 | 特点来自 P8 离线比较 |
|---|---|---:|---|
| 甲 | M-C | 195.683 秒 | 更快跟随、反向和收尾 |
| 乙 | Z-16 | 118.443 秒 | 移动侧向偏移较小，快速抬手后的补移较多 |
| 对照 | 原版 C-Z1，250 Hz | 123.368 秒 | 保留原版平滑与滑行 |

按[浮窗事件](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/desktop.jsonl)的 start 至 applied、相邻 applied、最后一次 applied 至 user 统计，含休息和等待。核对字母、实际算法名、请求与生效记录均匹配。[运行诊断](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/diagnostics/flight-recorder.log)中临时 PID 24288 的 881 份快照覆盖三组，鼠标和手柄输出失败均为 0。本人在体验中询问过甲乙区别，结束后的两组答复见 [P11 本人反馈](M_MODE_P11_RESULTS.md#本人反馈)。使用时长、结束时的组别都不能说明哪款好用。没有目标点击成绩或真实端到端延迟测量。

## 保护与恢复

- 复核正式实例 25232、守护 10788、设置和两个端口。重新建立[恢复备份](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/recovery/backup-20261224-151714-865/manifest.json)。[备用进程](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/Reserve-ready.json)与[体验管理进程](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/Trial-ready.json)由系统任务计划服务独立启动，交互会话 1、Medium、Default 桌面，[保护就绪](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/guarding.json)后切换。
- [加载确认](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/loaded.json)为 r9 受测 DLL，使用已有网络放行的 r3 临时目录。自然重连并核对双端口。[入场空白窗](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/input.json)增加 28 个样本、237 次移动、239 次鼠标输出，真实移动和左键按下、松开均通过。[15:18:06 开始](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/go.json)。
- 15:25:23 本人结束，[退出码 0](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/trial-exit.json)，由体验管理进程正常恢复。[15:25:25 正式版就绪](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/restored.json)。备用保护未触发故障回滚。[回程空白窗](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/post-input.json)增加 104 个样本、349 次移动、351 次鼠标输出，真实移动、普通左键按下和松开再次通过。
- [最终核验](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/post-final.json)为正式 PID 10812、产品守护 23272，UDP 50000/50001 均归正式实例。C-Z1 250 Hz、10/10、自动切换关闭。正式 DLL、设置及接收器身份与备份一致，小米 Connected，输出零失败，独立临时任务 0，临时进程已退出。以上是本次结束时的快照。

后续已整理 [P11 第二轮结论](M_MODE_P11_RESULTS.md)和 [P12 第三轮计划](M_MODE_P12_PLAN.md)。若另行体验，需新授权、复核当前状态、重新预检、备份和独立布防。不能复用本轮启动许可或旧实例标识。
