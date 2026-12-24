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
| Motion | [模式与真实运行链](../windows/Rightpad.Receiver.Tests/ReceiverTouchModeTests.cs)、[迁移](../windows/Rightpad.Receiver.Tests/SmoothBrakeMigrationTests.cs)、[面板](../windows/Rightpad.Receiver.Tests/MotionPanelTests.cs)、[运动回归](../windows/Rightpad.Receiver.Tests/SmoothBrakeTests.cs) | 03／01 固定 250 Hz，M 两档，整数灵敏度和断线释放。追加 `--with-view-archive` 检查历史观察。旧 M-R1、C-Z1 仅作对照。真实操作和游戏评价另记 |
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

## 面部验证 T01

[独立构建和测试入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)使用虚构的左眼信号。核心只判定按住和释放，窗口只在内存中映射到模拟 Xbox A。预期按下一次、保持不重复、松开一次，迟到的闭眼消息不能改写结果。示例的 2 秒播放间隔和 500 毫秒消息有效期仅用于演示。

- [隔离测试](../windows/Rightpad.Face.Validation.Tests/Program.cs)检查程序集引用、原生导入、动作状态、中止和重开。用窗口内部的按钮事件走离屏操作，渲染该窗口内容。独立 EXE 的 `--verify-example` 只播放同一示例，离屏、不激活并自动退出。
- 查看任务 `evidence` 里的 `face-dependencies.json`、`face-targets.log`、`face-candidate.json`、两份 `*.types.txt`、`face-tests.log` 和 `face-app-modules.json`。模块清单只采样本次启动的候选进程。三个 PNG 只显示虚构窗口，不截取桌面。
- 本轮覆盖 W01 和 W02、S01、S02 中适用于 T01 的部分。未接入摄像头、识别、个人配置、手机通信或实际输出，不据此判断本人识别效果、桌面控制或游戏手感。

## 面部验证 T02

[原入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)继续运行窗口回归。[人工会话](../windows/Rightpad.Face.Core/ExampleSession.cs)按调用顺序处理，时间只能由 `AdvanceTo` 向前推进。先处理已到期的故障，再处理该时刻的消息。每次播放使用新的内存标识。采集版本变化允许帧号重新开始，单改判定版本保留帧号下限。两者都清空旧观测和模拟持有，等待重新确认及之后的新自然状态，原健康期限继续计算。

- T02 最初由脚本明确给出闭眼状态。T03 的[人工样本](../windows/Rightpad.Face.Core/ExampleObservation.cs)改用五项强度，继续执行会话校验。没有信号不能当作自然。全图人数未知、多人或只有框外一人都不能初次确认。确认只对当前新鲜的单人帧有效。已确认后遇旁人，须有同一跟踪号和明确连续性才可继续。
- [测试](../windows/Rightpad.Face.Validation.Tests/SessionTests.cs)覆盖 S06～S09、S15、S31～S33、W03～W05 中可用虚构消息核对的部分。分别停止心跳、采集和推理，检查到期前一刻及到期时的持有。到期或显式故障后只能另开会话。坏消息不得推进进度，合法无人帧可以证明推理仍在运行。用例中的时间仅用于验证边界。
- T02 采用最新帧，单独报告采集后只接受该帧或更新帧的结果。窗口脚本预先确认虚构目标，无实际身份确认。失去目标或左眼证据时保守撤回示例按住。独立调度、遮挡保护、多来源释放和真实识别另验。未验证界面阻塞时的实际计时能力。

## 面部验证 T03

用[独立入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)构建并运行 [T03 人工序列](../windows/Rightpad.Face.Validation.Tests/ActionTests.cs)。[动作判定规则](FACE_ACTIONS.md)覆盖当前五项，不沿用旧验收表中的冷却、释放延时。原窗口仍演示一次左眼按住 Xbox A，五项参数界面留到 T06。

- 每项分别跑按住、切换和单击。逐键核对符号与放松，LT/RT 只产生满按和零。检查禁用、单项和联合范围、非法绑定、版本更换、信号缺失、目标丢失和会话故障。
- 复现双眼错时闭合与重开。重点回归左眼 95 → 55 → 95、右眼 25 → 95 → 25 及反向序列，间隔 30 ms。等待触发期间另一眼闭合不能计入原单眼动作。用另一眼仅眯起的序列对照，允许正常波动。
- 验证同帧并列只记一次，旧锁定保留，先后达标不接管。验证单击从接纳时计时、到期无需新帧、同动作重叠不补发。T03 用人工时钟。局部缺失立即释放的旧用例按 0 ms 宽限回归。

## 面部验证 T04

用[独立入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)运行[安全释放用例](../windows/Rightpad.Face.Validation.Tests/SafetyTests.cs)。所有按键只存在于内存，手机由两个独立的虚构来源代替。

- 人工时钟检查默认 300 ms 宽限前、恰好到期、短暂恢复和持续遮挡。切换缺失部位不能延长时间。清空后持续遮挡不能反复启动计时。换人、故障、暂停、校准、手动松开及旧版本分别验证。过期操作不得影响新按键。
- 从第 0 秒按住面部鼠标左键，第 20 秒再按右键。两键一直按住时第 30 秒全部面部键松开。若第 25 秒已松开左键，第 30 秒保持右键，第 50 秒才全部松开。左右互换再测。检查同键重叠、非左右键、手机仍在按和多个期限同时到达。
- [独立计时器](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs)使用本机单调时钟。测试线程停止处理窗口消息并停止送入新帧，分别观察单击、遮挡、鼠标上限和推理超时。快照只读，不推进会话。日志记录回调相对期限的偏差，单次观测不能保证实时性。另测清理后新锁定和关闭后旧回调。
- 五步窗口继续使用慢放示例。未接入正式接收器、真实识别、输入设备和游戏。此阶段不验证硬件延迟和手感。

## 面部验证 T05

用[独立入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)跑[设置与校准回归](../windows/Rightpad.Face.Validation.Tests/SettingsTests.cs)。T05 的“重新打开”指在同一进程中关闭一个[验证会话](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs)，用同一个[内存存储](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs)创建新会话。五步示例窗口不接入这些命令，T06 再提供操作界面。

| 场景 | 应检查的行为 |
|---|---|
| 普通草稿 | 左眼触发线从 65% 改为 55%，用 60% 虚构强度验证生效。放弃后恢复 65%。改变判定先撤键，单纯改变预览或保存已在试用的参数不重复撤键。 |
| 普通保存和校准 | 保留未保存的 55%，仅确认自然基准或下巴左移。重开仍为 65%，已确认的项目更新，其他校准不变。保存普通参数不带入未确认候选。 |
| 校准失败 | 开始前清键，完成或取消后保持暂停。写入失败保留旧版，会话仍有效时可重试同一份候选。手动恢复后先等新的自然状态。关闭、换代或故障后的旧结果不能恢复模拟。 |
| 退出 | 没有差异且无待完成写入时直接退出。有差异分别测试保存并退出、放弃并退出、返回。保存期间又编辑则留窗。等待选择时验证鼠标最长持有保护，等待写入时验证单击到期和故障清理。 |
| 并发和中断 | 写入开始时固定内容和草稿修订号，成功才替换基线。检查重复点击、版本冲突、旧回执、占用、空间不足、写入中断和重试。失败时保留旧版与新草稿。 |
| 兼容性 | 检查格式版本、绑定、阈值、时间、安全和采集参数。遇未知格式或损坏的普通参数，标出问题字段，保留原记录且禁止覆盖。只用另行提供的有效副本或全禁用初值。 |

[数据定义](../windows/Rightpad.Face.Validation/ValidationSettings.cs)只允许一套验证参数及带模型、算法和虚构采集条件的校准摘要。读取时区分缺失、不兼容、无效及与自然基准重叠的项目。只向当前试用提供兼容项，保留原记录以便逐项更新。强度为人工构造的 0～100 数值，不是个人测量结果。当前模拟直接使用已归一化的观测，不验证真实校准算法。

检查存储字段和程序集引用。重开不恢复目标、按键、期限、冲突、采样进度或模拟运行状态。无照片、轨迹或检查结果字段。故障由内存替身注入，未验证实际文件替换、进程重启恢复、实际设备、崩溃资料或个人数据处理。

## 交付记录

写明任务范围、源码版本与候选位置、验证入口与实际结果、运行实例及证据、设置与布局恢复、失败和复测、未验证内容、待用户验收项。区分“保护经正常观察放行”和“实际执行了恢复”。新证据按日期链接到[交接](NEW_CHAT_HANDOFF.md)，不要改写以前失败的结果。
