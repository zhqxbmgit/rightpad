# 新 M 和整数灵敏度正式部署

**2026-12-24 22:22，Windows 日常版已更新，真实桌面控制通过。** 本人认可 F6 的新 M 和界面，追加灵敏度步长 2 后明确要求直接部署。03 稳速跟手的实际游戏手感仍待本人确认。[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F6 体验](M_LIGHT_BRAKE_F6_PREP.md) · [运动页](RECEIVER_TOUCH_MODE.md)

## 当前使用方式

- 初始运行已核实 M — 平滑轻刹，12 ms 重建，16 ms 平滑，制动 1.25，阻尼比 1，250 Hz。切到 03 或 01 都固定 250 Hz。M 可手动选 500 Hz，重开默认 250 Hz。抬指后只完成已有位移。
- 普通鼠标 10/10，游戏视角 30/30，自动切换关。两个模式组的灵敏度按钮和分轴按钮均按 2 调整，编辑范围 1～30，点「保存设置」后生效。[合并界面](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/panel-preview/sensitivity.png) · [分轴测试草稿](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/panel-preview/sensitivity-split.png)
- 启动时旧 `C_Z1` 在内存映射为 `SmoothBrake`。核验时个人文件和接收器身份摘要与部署前相同。首次实际保存会按[迁移规则](M_LIGHT_BRAKE_F4_RESULTS.md)另存旧设置。无需本人手动迁移。

## 发布和控制证据

| 环节 | 核对结果 |
|---|---|
| 正式候选 | `20261224-m-gain-b`，[九项清单](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/candidate.json)，DLL SHA-256 为 `5F80C25EBF2699477F9696B22D53EC505C2E837FD80C82EC1AEC76D7A0DFF321`。仅替换 Receiver 的 EXE、DLL、PDB 和 Recovery EXE，沿用原生桥。未部署 r19 临时包。 |
| 回归 | [构建](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/windows-build.log)无警告或错误。[Windows 976/976](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/windows-tests.log)含历史观察归档。[03、01 原始回放](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/lake-replay.log)共 63 笔、43410 步均零差异。[逐步对照及双频率检查](C:/rightpad-artifacts/test-results/20261224-m-gain-check-b/evidence/compare.log)通过。[设置副本迁移及旧版回读](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/upgrade.log)通过。 |
| 备份与独立保护 | [恢复包清单](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/recovery/backup-20261224-221928-782/manifest.json)含旧日常版、设置及依赖核验，同目录有身份副本。独立任务在真实交互桌面[识别演练同伴退出](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/evidence/probe/probe-timeout.json)。核对[备用任务](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/Reserve-ready.json)、[主任务](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/Trial-ready.json)、布防标记和备用心跳后才切换。 |
| 单次切换 | 等手指与按钮空闲，核对进程身份后置位 PlannedExit。旧接收器 13868、守护 21516 [退出并释放端口](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/released.json)。新接收器 25840、守护 23804，[原发送会话自然重连](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/reconnected.json)。 |
| 本人输入 | [空白窗实测](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/input.json)真实光标移动、普通左键按下和松开通过。313 次移动输出，315 次鼠标成功输出。[确认放行](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/committed.json)后未触发回滚。 |
| 收尾 | [最终核验](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/evidence/final-audit.json)确认正式 DLL、全包、用户、会话 1、Medium、Default 桌面、守护、UDP 50000 和 50001、连接状态和七项实际参数。鼠标和手柄输出失败均为零，临时任务已清理。 |

本轮未修改手机、布局、驱动、防火墙或 Steam Input。未发布安装包，未提交或推送。PID 和状态均为交付时快照。

## 如需回退

保留[本轮原包与原设置](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/recovery/backup-20261224-221928-782/)。原 DLL 为 `37D45EC5A7F66E2444B24F561C694CD5C50F09A93FC8042E028DFBDE0A8D6216`。真实故障回退未触发。以后若需回退，先保存届时正在使用的配置，重新核对实例并独立布防，按[运行与恢复](OPERATIONS.md)使用配套包和设置，重新验证小米真实移动和完整左键。已结束任务及其布防标记不可复用。
