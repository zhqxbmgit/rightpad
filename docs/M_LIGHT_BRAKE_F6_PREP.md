# M — 平滑轻刹 F6 体验准备

[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f6-整体验证与本人体验) · [交接](NEW_CHAT_HANDOFF.md) · [F5 运动页](M_LIGHT_BRAKE_F5_RESULTS.md)

## 本次体验记录

**体验后本人反馈为 A、C、A。** 本人确认新 M 与之前的 16 ms 轻刹体验一致，界面满意。03 未充分体验游戏，仍待本人验收。本人追加灵敏度每步调整 2、取消小数点，处理见[双灵敏度界面](RECEIVER_UI.md#普通鼠标和游戏视角双灵敏度)。此调整在本场 r19 结束后完成，未在 r19 中体验。后续实机复验须重建含新改动的体验包，重新核对独立保护与备份。

**2026-12-24 22:10，已按本人「开始」执行并恢复日常版。** 本场授权已用完。以下 20:32 的预检号随日常实例变更失效。若需再试，须重新预检和获得授权。

- [本场备份](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/recovery/backup-20261224-220610-559/manifest.json)和[备用保护](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/guarding.json)就绪后切换。[实际加载](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/loaded.json)确认 r19、PID 23336、双端口、重连和 M 16 ms、1.25、250 Hz。起始灵敏度 10/10。
- [进场](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/input.json)记录 179 次移动输出和完整普通左键。[开始](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/go.json) 22:06:53.67，[正常退出](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/trial-exit.json) 22:10:16.66，约 203 秒。[半秒快照](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/diagnostics/flight-recorder.log)中体验时段 406 条均 Connected，鼠标和手柄输出失败均为零。M 250 Hz 368 条、03 22 条、01 和 M 500 Hz 各 8 条。03／01 均为 250 Hz。停留含操作界面和空闲时间，不能据此推断游戏体验或偏好。
- [回程](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/post-input.json)验证 103 次移动输出和左键按下、松开。[核验](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/evidence/final-audit.json)确认日常版 PID 13868，守护 21516，Medium、Default、会话 1，DLL、设置、身份和端口正常。临时任务已清理。正常恢复，未触发备用故障接管。本人手感评价和 F7 部署待定。

## 体验前准备记录

2026-12-24 20:32，隔离验证和独立预检完成。日常 C-Z1，10/10，游戏 30/30，自动切换关。

## 给体验者

开始后先在空白窗用小米普通触控板滑动、抬指、轻点一次，再抬指。起始为新 M，10/10，16 ms，轻刹 1.25，250 Hz。浮窗出现才开始 15 分钟自由体验。打开「运动」页直接选择模式。建议先试 03，再试 M，最后看 01。游戏保持 Steam Input 启用。M 可选 500 Hz，注意极慢微移起步。两种保存都只写本场副本。浮窗标题可拖动，点「结束并恢复日常版」可提前结束。关闭接收器主窗会收回托盘。回程空白窗重复滑动、抬指、轻点、抬指。

[浮窗预览](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/f6-window.png) · [运动页](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/panel-preview/recommended.png) · [03](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/panel-preview/steady.png)

## 隔离验证

通过开发入口构建 Release，复用日常版原生桥。本轮只在工具中加入[临时入口](../tools/Rightpad.MTrialF6/F6Entry.cs)、[构建包含规则](../tools/Rightpad.MTrialF6/Trial.targets)、[专项](../tools/Rightpad.MTrialF6/F6Checks.cs)和[独立保护准备](../tools/Rightpad.MTrialF6/Prepare-Guard.ps1)。复用产品主窗、设置、运动与输出。需要本场启动许可、独立保护、进程专属停止事件和设置副本。临时入口不写开机启动项，诊断写入当场目录。

- [完整产品候选 r17](C:/rightpad-artifacts/test-results/20261224-mtrial-r17/evidence/windows-tests.log)和[首次临时包 r18](C:/rightpad-artifacts/test-results/20261224-mtrial-r18/evidence/windows-tests.log)各 976/976。r18 预览中黄色按钮白字对比不足。最终 r19 改为黑字并锁定进场确认前的主窗操作。
- r19 [构建](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/windows-build.log)零警告零错误。[完整回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/windows-tests.log)976/976，含十段历史观察归档、GUI、手势、静止保活、断线与会话替换、取消、故障释放和左右手共享输出。[专项](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/trial-tests.log)覆盖无许可拒绝、绑定、禁用注册表写入、浮窗结束按钮、计时、改变 M 参数和 500 Hz 后往返 03／01、从两档保存值分别新建运行实例。03／01 始终 250 Hz，新建后 M 也回到 250 Hz。
- [轨迹](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/lake-replay.log)共 63 笔、43410 步，03 和 01 各零差异。[F1 对照](C:/rightpad-artifacts/test-results/20261224-m-f6-check-r19/evidence/compare.log)18 组匹配，03／01／M 250 Hz 共 1076 例、775636 步。500 Hz 的 10/10 和 15/15 各 131 例终点及余量通过。[个人副本迁移和旧版读取](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/upgrade.log)通过。
- [最终候选身份](C:/rightpad-artifacts/test-results/20261224-m-f6-check-r19/evidence/passed.txt)为 `20B2BEA074FC95FC3291C5D33487B185AAB537B78BB0483BB6ABE92705F20312`。沿用原临时目录 r3，已[备份 r16 并只替换 DLL 和 PDB](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/evidence/temporary-install.json)，全包九项摘要相符。日常包未替换。

## 独立恢复保护

- 本轮[预检](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/inspected.json)为 `mtrial-20261224-203132-000`。[备份清单](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/recovery/backup-20261224-203132-622/manifest.json)包括日常版、依赖、设置及恢复脚本，另有接收器身份副本。确认目标路径、摘要、运行 DLL、用户、Explorer、Medium、Default 桌面、产品守护和双端口。
- [保护判断模拟](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/evidence/guard-tests.log)与真实桌面[备用任务](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/Reserve-ready.json)、[主任务](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/Trial-ready.json)均通过。两进程脱离当前终端，在第 9.13 秒[识别模拟失联](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/probe-timeout.json)。演练只验证接管判断，没有执行恢复动作。
- [收尾核验](C:/rightpad-artifacts/test-results/mtrial-20261224-203132-000/evidence/after-inspection.json)确认日常接收器 24628、守护 26080、设置及身份未变，UDP 50000／50001 属于日常接收器，Connected，鼠标和手柄输出失败均为零。演练任务已清理，无保护常驻。

## 后续执行者

**只有本人明确说「开始」后**才可进行本场切换。保持当前手机前台，在 PowerShell 7 交互用户环境按[启动器](C:/rightpad-artifacts/test-results/20261224-mtrial-r19/guard/Start.ps1)复核。普通预检参数为 `-Candidate 20261224-mtrial-r19 -TrialInstall 20261224-mtrial-r3 -FreeDesktop`，不带 Live。若日常实例、包、设置、身份或保护文件变化，重做预检。实际启动仅在授权后追加 `-Live -Verified <有效预检号>`。启动器会另建当场目录，重新备份并核验，独立备用保护确认布防后才允许主任务等待空闲、安全退出及切换。切勿直接运行临时 EXE。

实际开始后跟踪新目录的进场、加载、连接、空白窗、计时、结束和回程标记。需要提前停止可在本场目录创建 stop 文件。中止不自动重开。回程核对日常 DLL、守护、设置、身份、连接、双端口、临时任务清理和真实移动、左键按下松开。未通过时按项目恢复流程处理。本人手感、真实输入、实际回滚仍待确认。F7 部署另行授权。
