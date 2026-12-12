# 如何选择验证

[文档目录](README.md) · [构建命令与输出路径](DEVELOPMENT_ARTIFACTS.md) · [控制恢复](OPERATIONS.md)

先按改动选择证据。查资料或整理文档时只核对文件、链接、源码和差异。任何可能操作实际桌面、手机或正式实例的验证都按当轮授权和恢复要求进行。

## 从改动找测试

| 变动 | 主机或隔离测试入口 | 还要区分的情况 |
|---|---|---|
| UDP 分发和断线 | [接收循环](../windows/Rightpad.Receiver.Tests/UdpReceiverTests.cs)、[发送会话](../windows/Rightpad.Receiver.Tests/PresenceTests.cs)、[取消确认](../windows/Rightpad.Receiver.Tests/TouchCancellationTests.cs) | 旧包不续期，超时后相同来源仍可重试取消。对比相同 Release 环境中 `udp_move_dispatch` 的线程分配量，每组预热 128 包再连续分发 10,000 个单样本 MOVE。复用输入缓冲区，不计网络收包或真实输出 |
| 点击、拖动、消失的 UP | [手势集成](../windows/Rightpad.Receiver.Tests/GestureIntegrationTests.cs)、[取消](../windows/Rightpad.Receiver.Tests/TouchCancellationTests.cs)、[发送可靠性](../android/tests/InputReliabilityTests.java) | 静止按住、普通 UP、入队和出队后暂停再恢复、首份或全部本地发送失败、下一次 DOWN 先到。网络中丢失全部副本需另测 |
| B、FN、共享手柄 | [多来源合并](../windows/Rightpad.Receiver.Tests/GamepadStateMergerTests.cs)、[手柄状态](../windows/Rightpad.Receiver.Tests/GamepadSessionTests.cs)、[最短保持](../windows/Rightpad.Receiver.Tests/GamepadDwellTests.cs)、[左手和 FN](../windows/Rightpad.Receiver.Tests/LeftRingTests.cs) | 组合按键、锁向、逐来源释放、模式切层 |
| M、Ring、驾驶、攀爬 | [手势](../windows/Rightpad.Receiver.Tests/ModeGestureTests.cs)、[原始 M](../windows/Rightpad.Receiver.Tests/ModeFireAndAimTests.cs)、[右 Ring](../windows/Rightpad.Receiver.Tests/ModeMenuTests.cs)、[驾驶](../windows/Rightpad.Receiver.Tests/DrivingTests.cs) | [切换与保存的交叉场景](INPUT_STATE_TRANSITIONS.md#待验证边界) |
| 攀爬层切换 | [双机模拟](../windows/Rightpad.Receiver.Tests/GamepadSessionTests.cs)搭配[Android 回环端](../android/tests/SharedPhoneLoopback.java)，另查[提示音](../windows/Rightpad.Receiver.Tests/LeftRingTests.cs) | 持续跳跃换四向、连跳、M 上滑、旧包隔离、恢复 B 和 FN。相邻两个 M 单键用途相同，等待手机确认新代次后再按。真机另验 18 dp 退出距离、左移时长和双声辨识 |
| Motion | [M-R1](../windows/Rightpad.Receiver.Tests/Mr1MotionTests.cs)、[C-Z1 切档](../windows/Rightpad.Receiver.Tests/Cz1CadenceSwitchTests.cs)、[M/C](../windows/Rightpad.Receiver.Tests/ReceiverTouchModeTests.cs) | 待释放、滑行、反向、保存灵敏度。手感留给用户 |
| 手机布局 | [Windows 草稿和事务](../windows/Rightpad.Receiver.Tests/RemoteLayoutTests.cs)、[Android 事务与像素覆盖](../android/tests/RemoteLayoutTests.java)、[本地保存](../android/tests/ScreenControlsTest.java)、[主机桥接](../android/tests/fixtures/layout/RemoteLayoutBridgeTests.java)、[真实 View](../android/app/src/androidTest/java/com/rightpad/capture/RemoteLayoutSmoke.java) | 主机桥接使用独立类路径、模拟 View 与时钟，覆盖持有中试用、恢复、到期和重复保留。实际触摸归属和设备文件写入另验 |
| 设置、界面与启动 | [工作区](../windows/Rightpad.Receiver.Tests/DockWorkspaceTests.cs)、[设置](../windows/Rightpad.Receiver.Tests/SettingsTests.cs)、[鼠标启动](../windows/Rightpad.Receiver.Tests/MouseStartupRecoveryTests.cs)、[手柄启动](../windows/Rightpad.Receiver.Tests/GamepadStartupRecoveryTests.cs)、[守护](../windows/Rightpad.Receiver.Tests/DailyRecoveryTests.cs) | 普通关闭、主动退出、意外退出、手柄恢复后的新按键 |
| 保存提示与参数发布 | [布局拒绝与恢复](../windows/Rightpad.Receiver.Tests/ModeGestureTests.cs)、[运动模式写盘失败](../windows/Rightpad.Receiver.Tests/ReceiverTouchModeTests.cs)、[C 参数](../windows/Rightpad.Receiver.Tests/Cz1ParameterTests.cs) | 定时刷新后提示仍可见，两类错误同时出现，单次发布，临时应用后重新保存磁盘值，状态不变时跳过 C 面板重复通知 |
| 原生桥接、安装版 | [原生测试](../windows/native/Rightpad.VirtualHid/bridge_tests.cpp)、[安装策略](../windows/installer/Test-InstallerPolicy.ps1) | 原生测试、受管 fake、真实设备、安装与升级分别报告 |

## 各入口实际覆盖什么

- [飞行记录测试](../windows/Rightpad.Receiver.Tests/FlightRecorderTests.cs)在 Windows 默认回归中使用临时目录和模拟存储，覆盖重启后首次轮换、完整换行、写盘失败后跳过采集、队列满和关闭前后的回调。[MotionTrace 元数据测试](../windows/Rightpad.Receiver.Tests/Cz1CadenceSwitchTests.cs)核对导出摘要与最后一个档位分段一致。
- [离线采样校验](../android/tests/Verify-SenderE2e.ps1)用 `-CsvPath`、`-LogcatPath`、`-ReceiverLogPath` 指定同一轮完整的逐样本日志。默认只接受 Touch v2。复核 [2026-09-08 的 v1 测量](../measurements/20260908-real-finger-udp-retry/REPORT.md)时显式加 `-HistoricalV1`。脚本不自动推断版本，不接触设备。回放只能验证所给日志的内容、顺序和重复包统计。

- [运行时生命周期](../windows/Rightpad.Receiver.Tests/RuntimeTests.cs)在 Windows 默认回归中分别占用隔离的输入端口和发现端口，检查失败后的设置订阅、再次启动、重复停止、迟到回调、设备释放次数与端口复用。[手柄启动恢复](../windows/Rightpad.Receiver.Tests/GamepadStartupRecoveryTests.cs)用模拟手柄和可控重试时钟检查 M 的旧按键不会补发，恢复后的新接触可以按下与释放，实际提交失败仍保持保护。
- `TestWindows -TestArguments @('--ui-settings')` 包含[窗口刷新与诊断测试](../windows/Rightpad.Receiver.Tests/RuntimeTests.cs)。每组预热后连续调用 100 次刷新，记录主窗口模型的属性通知次数及当前线程的托管分配字节数。通知次数有断言，分配量仅用于对照。测试通过回环、模拟输出和 WPF 定时器验证切页、隐藏与恢复逻辑，未操作真实托盘，也不计入完整界面绘制成本。
- [Invoke-Development.ps1](../tools/Invoke-Development.ps1) 的 `BuildWindows` 生成当前任务候选，`TestWindows` 使用相同任务和配置的测试 DLL。无筛选调用默认测试集合。`BuildNative` 和真实设备验证单列。
- [Windows 测试入口](../windows/Rightpad.Receiver.Tests/Program.cs) 的 `--gamepad` 覆盖虚拟手柄、启动恢复和多来源合并。手柄传输、FN 与驾驶切换还要跑默认集合。`--mode-menu` 包含左右 Ring，`--mode-gesture` 包含原始 M 的同一 partial 测试类。`--cz1-parameters` 包含参数和档位。`--normal-gui-startup` 包括启动恢复与守护。具体集合按源码核对。
- `TestAndroidJvm` 调用[主机脚本](../android/tests/Test-ProtocolV2Encoder.ps1)，使用 Java 17 编译并运行脚本列出的用例。主机夹具、APK 编译和 Android 设备执行是不同验证。
- [主界面生命周期测试](../android/tests/fixtures/activity/ActivityLifecycleTests.java)在独立类路径编译实际 MainActivity 和 HandRole，去掉 Android 导入和包名前缀，接入[模拟对象](../android/tests/fixtures/activity/ActivityFakes.java)。覆盖角色选择、常亮标志、电量注册、迟到的取消重同步、同址换接收器、编辑器销毁和电源退出。发现应答和 UI 回调由测试按指定顺序触发。真机的系统调度、亮屏、Wi-Fi 重连及返回手势仍需设备验收。
- [触摸分发测试](../android/tests/ModePressFeedbackTests.java)把实际 View 的分发、采样和清理方法放入[模拟环境](../android/tests/fixtures/ModePressViewFixture.java.txt)。它能验证工具按钮的命中顺序、历史移动、暂停中断，以及复用指针编号时迟到的 M 事件。模拟事件只能证明处理逻辑，无法判断真机产生此类事件的频率。
- [Mode 发送器生命周期回环](../android/tests/ModeSenderLifecycleTests.java)覆盖空闲和按住 M 时暂停、取消丢包后恢复、切换目标和关闭。常规回归检查取消包数量、手柄安全归零和下一次唤醒时间。对比后台流量时，可在该任务的 `jvm-tests` 类路径运行 `com.rightpad.capture.ModeSenderLifecycleTests --measure`，分别记录两种场景在第 1、5、30 秒的累计发包量。测量模式允许旧版本重复发包，便于对照。
- 使用同一任务的 `BuildWindows` 和 `TestAndroidJvm` 产物执行 [TestProtocolsJava](DEVELOPMENT_ARTIFACTS.md)，依次运行双向编解码、布局事务和双手机模拟回环。仅编译 JVM 夹具不会启动跨端联测。
- [Windows 编解码联测](../windows/Rightpad.Receiver.Tests/ProtocolJavaTests.cs)与 [Java 端](../windows/Rightpad.Receiver.Tests/Fixtures/ProtocolPeer.java)通过进程管道交换实际报文字节，核对发现、状态、反馈、触摸取消、配置、控件 ID、手柄、Motion 档位、驾驶、旧版 Mode 及攀爬原始 M 接触。测试还比较 Mode 租约及心跳、手柄、状态刷新间隔与各自超时的关系。Windows 单端回归用 [PhonePackets](../windows/Rightpad.Receiver.Tests/PhonePackets.cs) 模拟手机，保留固定字节样本以识别两端同时偏离协议的情况。
- 仅运行[双手机模拟回环](../android/tests/SharedPhoneLoopback.java)时可调用 Windows 测试程序的 `--shared-phone-loopback <java> <jvm-tests-dir>`。使用同一任务的 JVM 输出。
- Windows 布局专项使用 `TestWindows -TestArguments @('--remote-layout')`，覆盖[草稿与请求](../windows/Rightpad.Receiver.Tests/RemoteLayoutTests.cs)和[离屏窗口](../windows/Rightpad.Receiver.Tests/RemoteLayoutWindowTests.cs)。检查换发送会话后旧草稿是否冻结，以及两次界面刷新之间更换试用时，旧点击是否被拒绝。
- [布局跨语言联测](../windows/Rightpad.Receiver.Tests/RemoteLayoutJavaTests.cs)使用同一任务的 `BuildWindows` 和 `TestAndroidJvm` 产物。后者编译仓库中的 [LayoutPeer.java](../windows/Rightpad.Receiver.Tests/Fixtures/LayoutPeer.java)。再运行 [TestRemoteLayoutJava](DEVELOPMENT_ARTIFACTS.md)，通过进程管道让 Windows 客户端与 Android 布局事务代码交换报文。时钟、空闲状态和写盘结果由夹具控制，真实触摸和手机文件另验。
- 真实设备操作、空白窗口、游戏和故障恢复要有各自证据。任何历史测试总数都只代表对应版本和入口。

## 交付记录

写明任务范围、源码版本与候选位置、验证入口与实际结果、运行实例及证据、设置与布局恢复、失败和复测、未验证内容、待用户验收项。区分“保护经正常观察放行”和“实际执行了恢复”。新证据按日期链接到[交接](NEW_CHAT_HANDOFF.md)，不要改写以前失败的结果。
