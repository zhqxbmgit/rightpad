# M — 平滑轻刹 F4 设置迁移与模式切换

[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F3 参数与双频率](M_LIGHT_BRAKE_F3_RESULTS.md) · [交接首页](NEW_CHAT_HANDOFF.md)

**2026-12-24，F4 隔离验证通过。** Windows 候选支持新 M、03、01 三档设置。未替换日常程序，未写入本人正式设置，未切换手机、桌面或游戏。下一步 [F5 运动页与运行信息](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f5-运动页与运行信息)。

## 旧设置会发生什么

|磁盘输入|读取结果|参数处理|
|---|---|---|
|原 M_R1、C_Z1|SmoothBrake|全部使用新 M 推荐值，包括曾降级且带有遗留新参数的旧 M／C 文件。旧 cz1 独立保留，不参与新 M。|
|SteadyFollow、ReducedInertia|分别保留 03、01|无 smoothBrake 时补推荐值。有合法新参数时完整保留。|
|新装或旧版缺模式|新 M|推荐值。|
|新版 SmoothBrake|新 M|读取七项。缺失、类型错误、非有限或越界的字段逐项恢复并提示。|
|未知模式|新 M 并提示|已有合法新参数保留。无效整块使用推荐值。|

[加载器与原子保存](../windows/Rightpad.Receiver/Settings/SettingsFileStore.cs)严格识别模式字符串，保留旧标识供历史资料和对照使用。读文件只在内存转换。首次保存旧文件时在同目录保留原始字节，文件名为 `settings.json.before-smooth-brake-<唯一编号>.bak`。先写临时文件并复制原文件，再执行原子替换。备份或替换失败时不发布。正常重复保存不轮换旧备份。若恢复旧文件后再升级，使用独立备份名。

[新 M 参数](../windows/Rightpad.Receiver/Settings/SmoothBrakeParameters.cs)用独立的 `smoothBrake` 保存七项。手选频率、运行中的临时参数和未提交草稿不写入。合法旧 cz1 可保留供旧版参考。旧版回退应同时恢复原程序和对应旧设置，不能指望旧版识别新标识。

## 运行边界

- [设置发布](../windows/Rightpad.Receiver/Settings/RuntimeSettingsStore.cs)维护正式值与进程内请求。ApplySmoothBrake 只临时应用，RequestSmoothBrakeCadence 只请求频率。[SaveSmoothBrakeAsync](../windows/Rightpad.Receiver/ViewModels/SettingsViewModel.cs)只提交七项。明确保存与原正式值相同的参数也能结束临时覆盖。保存模式或灵敏度不取消临时参数，不保存其他草稿。
- [接收器订阅](../windows/Rightpad.Receiver/Runtime/ReceiverRuntime.cs)在同一次请求中传递完整模式、参数与频率。[运动引擎](../windows/Rightpad.Receiver/Motion/ResampledMotion.cs)在空闲时一次切换，按住、等抬指、递减和 03／01 收尾都用原快照。快速改选取最后一次有效请求。跨模式清除旧余量，下一笔与全新目标模式逐步对照。灵敏度继续走独立的原生效边界。
- 同一进程停止、重启接收链，保留 M 手动档位。全新设置存储默认 250 Hz。03、01 固定 250 Hz。实际频率读取 NativeOutputCadence。CaptureSmoothBrakeState 返回 M 已请求和引擎已接纳的配置，选中其他模式时不能将其当作当前输出频率。
- 为避免出现能点却无法切换的旧入口，本轮将 [运动页](../windows/Rightpad.Receiver/Views/MotionView.xaml)的选择按钮接到 M、03、01，隐藏旧 C 参数区，调整总览模式名称和启动日志。旧 C 控件仍在源码中供历史检查。F5 负责替换参数区、手动频率与恢复推荐值按钮、三种状态及全界面诊断，并验证实际控件与缩放。当前候选不用于日常部署。

## 本机副本和恢复检查

[副本试验记录](C:/rightpad-artifacts/test-results/20261224-m-light-f4-d/evidence/upgrade.log)使用当轮只读的设置复制件。普通 10/10、游戏 30/30、自动切换关闭、原选 C_Z1。原文件有 26 个顶层字段，首次和再次保存均仅将 touchMode 改为 SmoothBrake 并增加七项 smoothBrake。其余 25 个字段逐层相等，包括点击、两手操作、按键、旧 cz1 等。外部身份和个人布局文件未参与读写。

|对象|SHA-256|
|---|---|
|原件、首次保存的备份、隔离还原文件|`413DCA2E1C921950D2CB9A02162AB13D9B192C74EAF7FA4393C19BA3C53B193F`|
|第二次保存后的新设置副本|`4F607568BCFC8F9DA374F414239A590D698FD49F0C0143234E14508C19E63D9C`|
|F1 封存的旧版 Receiver DLL，仅读取恢复副本|`37D45EC5A7F66E2444B24F561C694CD5C50F09A93FC8042E028DFBDE0A8D6216`|

原版读取恢复副本得到 C_Z1，无警告。没有执行实际接收器回滚或验证交互桌面控制。上线前仍须使用现场最新设置和独立保护。

## 回归与失败记录

- [最终构建](C:/rightpad-artifacts/test-results/20261224-m-light-f4-d/evidence/windows-build.log)零警告零错误。[候选身份](C:/rightpad-artifacts/test-results/20261224-m-f4-check-d/evidence/passed.txt)对应 `20261224-m-light-f4-d`。[完整 Windows 回归](C:/rightpad-artifacts/test-results/20261224-m-light-f4-d/evidence/windows-tests.log) 974/974。
- [迁移与发布测试](../windows/Rightpad.Receiver.Tests/SmoothBrakeMigrationTests.cs)覆盖旧四种模式、缺字段、损坏字段、非法模式、未知扩展、不同横纵值、自动开关、写盘失败、退出不重试、备份、连续保存和临时值。三模式六个切换方向分别比较当前笔收尾和下一笔首步。回环与假设备覆盖连续改选、发送会话替换、接收链重启、双灵敏度和输出。没有调用真实输入设备。
- [历史回放](C:/rightpad-artifacts/test-results/20261224-m-light-f4-d/evidence/lake-replay.log) 63 次接触、43410 步，03／01 各零差异。[F1 对照](C:/rightpad-artifacts/test-results/20261224-m-f4-check-d/evidence/compare.log)中 03、01 与 250 Hz 推荐 M 共 1076 例、775636 步一致，M 500 Hz 两种倍率各 131 例终点和小数余量通过。微移体验差异仍按 F3 记录待验收。
- [初次回归](C:/rightpad-artifacts/test-results/20261224-m-light-f4-a/evidence/windows-tests.log) 967/970。两项仍按 26 个顶层字段检查，现明确要求 27 个及新块七项。另一项要求已隐藏的 C 面板可点击。[专项](C:/rightpad-artifacts/test-results/20261224-m-light-f4-b/evidence/windows-tests.log) 17/17。[第二次完整回归](C:/rightpad-artifacts/test-results/20261224-m-light-f4-c/evidence/windows-tests.log) 973/974，旧面板在布局前无法按数据上下文定位。改用名称定位，先核验产品界面隐藏，再仅在离屏实例展开做旧布局回归。最终通过。新 M 参数控件验收留到 F5。
- 后续用 [开发入口](../tools/Invoke-Development.ps1) 为新任务构建。TestWindows 参数 `--receiver-touch-mode` 跑专项，`--smooth-upgrade <原版设置样本> <F1封存日常版DLL>` 在新任务证据目录生成副本并验证旧版读取，原版样本需为本轮 C_Z1 同类完整设置。随后执行完整回归及 [F3 对照方法](M_LIGHT_BRAKE_F3_RESULTS.md#验证与复跑)。每次运行单独保留日志。
