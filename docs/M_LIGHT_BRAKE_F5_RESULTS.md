# M — 平滑轻刹 F5 运动页与运行信息

[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F4 迁移](M_LIGHT_BRAKE_F4_RESULTS.md) · [引力船坞](RECEIVER_UI.md) · [交接首页](NEW_CHAT_HANDOFF.md)

**2026-12-24，F5 隔离验证通过。** Windows 候选 `20261224-m-light-f5-b` 已接通运动页。日常版仍为原四模式。没有替换正式程序、写入本人设置、切换手机、进行真实桌面或游戏试用。下一步 [F6 整体验证与本人体验](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f6-整体验证与本人体验)。

## 页面和使用方法

[默认窗口](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/workspace.png) · [推荐值整页](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/recommended.png) · [按住时等待切换](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/pending.png) · [03 页面](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/steady.png) · [模拟保存失败](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/blocked.png) · [小窗口展开与非法输入](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/expanded-860.png)

- [运动页](../windows/Rightpad.Receiver/Views/MotionView.xaml)保留三个大按钮，依次为 M — 平滑轻刹、03 — 稳速跟手、01 — 适度减惯性原版。金色描边显示已选项，绿色文字显示实际模式和频率，等待生效时另列请求。选择模式自动保存。03 和 01 固定 250 Hz，隐藏 M 参数区，切回 M 保留草稿。
- M 默认 250 Hz，手动选择 500 Hz 只作用于本进程。手指按住或收尾时，页面同时显示实际和待切换频率。已选频率不会替代实际频率。重开程序默认 250 Hz。
- [参数编辑](../windows/Rightpad.Receiver/Controls/MotionParameterEditor.xaml)按列展示草稿、正在使用、已保存。前五项为最大加速度、最大速度、平滑时间、阻尼比和制动力度，加减步长分别为 10000、500、1 ms、0.05、0.05。展开高级设置可调位置和速度停止阈值，步长 0.01 和 0.1。每行有范围、单位和大号加减键。错误值标记输入框并在操作区给出字段和范围，整组应用和保存均禁用。
- [参数状态](../windows/Rightpad.Receiver/ViewModels/SmoothBrakeSettingsViewModel.cs)中「恢复推荐值」只填入七项草稿。「临时应用」不写盘。「保存 M 参数」只提交七项，成功后发布。底部「保存设置」负责灵敏度和其他常规设置。两类草稿独立，页脚提示 M 参数需要单独保存。频率独立于上述操作。
- 普通鼠标、游戏视角两组灵敏度保留分轴与自动切换。空闲时显示下一笔选择，按住时显示当前值。总览和诊断页同步显示模式、待切换项及灵敏度。旧 C 编辑区、旧预设与滑行选项已退出界面。旧设置读取和旧算法对照仍保留。

## 证据

[最终构建](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/windows-build.log)零警告零错误。[Windows 回归](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/windows-tests.log) 975/975。[候选身份](C:/rightpad-artifacts/test-results/20261224-m-f5-check-b/evidence/passed.txt)核对实际候选与测试加载的 Receiver DLL。

|检查|结果与边界|
|---|---|
|[真实 WPF 控件测试](../windows/Rightpad.Receiver.Tests/MotionPanelTests.cs)|本机 3840 × 2160、200% 缩放。验证 860 × 600、1100 × 720 和 1920 × 1080 逻辑尺寸。检查 7 组加减、频率、折叠项、草稿、保存、失败、三档切换、分轴和自动切换、停机及滚动到底。离屏窗口使用实际按钮事件、回环和模拟设备。截图中 15／17 ms、10.5 等为测试草稿或临时值。|
|状态纠正|[首版 53 项专项](C:/rightpad-artifacts/test-results/20261224-m-light-f5-a/evidence/windows-tests.log)通过后，在[等待截图](C:/rightpad-artifacts/test-results/20261224-m-light-f5-a/evidence/panel-preview/pending.png)看到操作区过早显示已临时应用。已按实际参数区分等待与生效，并增加复测。接收器未运行时，实际参数列显示空值。|
|[运行与导出测试](../windows/Rightpad.Receiver.Tests/SmoothBrakeDiagnosticsTests.cs)|在首条跟踪记录前设置本地模式，避免 M-R1 初始化假段。[启动日志](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/smooth-diagnostics/runtime.log)、[运行快照](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/smooth-diagnostics/flight-recorder.log)、[运动元数据](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/smooth-diagnostics/metadata.json)和[卡顿导出](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/smooth-diagnostics/20261224-121914-953-ab9f7fe8/summary.txt)显示 M 500 → M 250 → 03 250 → 01 250 → M 500。首段有模拟触控，后四段为空闲切换。另有逐步回放验证实际输出。|
|[设置副本](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/upgrade.log)|原 26 个字段中只改变模式标识，另加七项 smoothBrake。旧版读取还原副本成功。|
|[历史回放](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/lake-replay.log)和 [F1 逐步对照](C:/rightpad-artifacts/test-results/20261224-m-f5-check-b/evidence/compare.log)|03、01 各 63 次接触、43410 步无差异。03、01 和新 M 250 Hz 推荐档合计 1076 例、775636 步一致。M 500 Hz 在 10/10 和 15/15 各 131 例终点和余量通过。|

后续按[开发入口](../tools/Invoke-Development.ps1)使用独立任务目录。历史筛选参数 `--cz1-parameters` 包含新面板渲染与旧 C 对照，`--receiver-touch-mode` 包含本地切换与混合频率导出。新候选继续执行全量 Windows 回归与 [F3 复核](M_LIGHT_BRAKE_F3_RESULTS.md#验证与复跑)。

F6 仍需核对当前正式程序和本人最新设置，独立准备并验证恢复保护，按本人授权切换。优先验收 03 原有游戏手感、M 推荐档急停与点击，再比较 500 Hz 极慢微移。尚未验证真实小米左键操作、实际游戏、独立保护放行或真实回滚。
