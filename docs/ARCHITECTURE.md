# rightpad 系统架构

[文档目录](README.md) · [操作说明](RECEIVER_UI.md) · [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [故障排查](OPERATIONS.md)

日常输入架构以 2026-12-12 交付为基础，运动模式和灵敏度更新至 2026-12-24。版本验收见[交接首页](NEW_CHAT_HANDOFF.md)。代码链接指向实际文件，图中的节点表示职责，多个节点可以在同一类、线程或进程中。

## 一张图读懂输入路径

两部手机安装同一款 App。手机按本机角色采集输入，Windows 11 接收器把各来源的动作合并到同一组虚拟设备。普通鼠标移动和点击在 Windows 处理。B 的手势识别、M 的接触上报和三星整屏接触各有独立规则。

```mermaid
flowchart TB
  subgraph Phones["Android · 同一 App"]
    R["小米 · TouchCaptureView"] --> T["普通触控板 · 原始样本"]
    R --> B["B · 手势和按钮状态"]
    R --> M["M · 接触、区域或原始样本"]
    T --> S["UdpTouchSender"]
    B --> S
    M --> S
    L["三星 · LeftHandScreen"] --> LS["LeftHandSender"]
  end
  subgraph PC["Windows · 一个 ReceiverRuntime"]
    U["UdpReceiver · 验证和分发"]
    U --> G["GamepadSessionProcessor · B 与 FN"]
    U --> MS["ModeSession · M、菜单、驾驶、攀爬"]
    U --> LH["LeftHandSession · 三星接触和 MOVE"]
    LH --> MS
    MS --> GE["GestureProcessor · 单击和拖动"]
    MS --> MO["Motion · M、03 或 01"]
    GE --> MB["MouseButtonMerge"]
    MS --> MB
    G --> MX["GamepadStateMerger · 合并 Xbox 状态"]
    MS --> MX
    LH --> MX
    MS --> KB["共享键盘按键"]
    MB --> VM["虚拟鼠标"]
    MO --> VM
    MX --> VX["一只 Xbox 360"]
    KB --> VK["虚拟键盘"]
  end
  S -->|UDP 50000| U
  LS -->|UDP 50000| U
```

图中省略了发现、配置、反馈和设置发布。游戏可以继续通过已启用的 Steam Input 映射手柄。新功能在 rightpad 内实现，旧 LeftPad 只作行为参考。

## 跟踪一次输入

### 小米普通触控板

1. [TouchCaptureView](../android/app/src/main/java/com/rightpad/capture/TouchCaptureView.java) 在 DOWN 时交给 [ScreenControlRouter](../android/app/src/main/java/com/rightpad/capture/ScreenControlRouter.java) 命中测试。普通区域单指落下后，划过 B 或 M 仍由原接触处理。Android 采集 View 坐标、原始纳秒时间戳和 MOVE 历史样本。
2. [ProtocolV2Encoder](../android/app/src/main/java/com/rightpad/capture/ProtocolV2Encoder.java) 编码，[UdpTouchSender](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java) 在当前路由发送。Windows 的 [PacketDecoder](../windows/Rightpad.Receiver/PacketDecoder.cs) 和 [PacketStatistics](../windows/Rightpad.Receiver/PacketStatistics.cs) 处理格式、序号和重复。新发送会话接管时清理旧接触。
3. [UdpReceiver.ProcessValid](../windows/Rightpad.Receiver/UdpReceiver.cs) 对每个接纳的普通触摸包读取一次设置，把报文、接收时刻和设置快照一起交给 [ModeSession.RouteTouch](../windows/Rightpad.Receiver/ModeSession.cs)。Mode 在锁内同步调用可复用的回调。普通状态先移动再处理手势。右 Ring 保留移动，点按由菜单处理。驾驶时普通触摸用于转向。
4. [ResampledMotion](../windows/Rightpad.Receiver/Motion/ResampledMotion.cs) 按相邻样本差累计相对位移。[MotionClock](../windows/Rightpad.Receiver/Motion/MotionClock.cs) 提供输出时机。[GestureProcessor](../windows/Rightpad.Receiver/GestureProcessor.cs) 独立判断点按和拖动，[LeftButtonController](../windows/Rightpad.Receiver/LeftButtonController.cs) 负责实际按住和释放。
5. 位移和合并后的鼠标按键共用 [LibVirtualHidMouseOutput](../windows/Rightpad.Receiver/LibVirtualHidMouseOutput.cs)。所有鼠标按键通过 [IMouseOutput.SetButton](../windows/Rightpad.Receiver/IMouseOutput.cs) 输出。左键沿用原生桥原有的按下和释放入口。

普通 UP 入队即结束采样。发送器单独保留待释放身份，防止暂停清队列时丢失释放。若本地三次发送全部失败且该 UP 仍是最新输入，走[明确取消和确认](TOUCH_CANCELLATION_PROTOCOL.md#android-入口重试和失败收尾)。取消不产生普通点击。静止按住期间没有 MOVE 仍属正常。

### 小米 B 与 M

| 起点 | 手机上的决定 | 接收器的决定 |
|---|---|---|
| B | [ScreenControls](../android/app/src/main/java/com/rightpad/capture/ScreenControls.java) 在 DOWN 读取参数快照。[SlideControlGesture](../android/app/src/main/java/com/rightpad/capture/SlideControlGesture.java) 识别点按、长按、上滑、下滑。[GamepadAggregator](../android/app/src/main/java/com/rightpad/capture/GamepadAggregator.java) 按控件 ID 保存按键和最短保持时间，合并按键并取仍有效的最长保持时间 | [GamepadSessionProcessor](../windows/Rightpad.Receiver/GamepadSessionProcessor.cs) 校验来源、序列、保持时间与租约，在第一次有效动作时锁定 FN 层 |
| M 单键、固定区域、右 Ring | [ModeContactStream](../android/app/src/main/java/com/rightpad/capture/ModeContactStream.java) 同步代次、矩形、接触边沿和区域选择 | [ModeSession](../windows/Rightpad.Receiver/ModeSession.cs) 在接触开始时确定层及绑定。固定区域在正常 UP 提交，菜单由 [ModeMenu](../windows/Rightpad.Receiver/ModeMenu.cs) 选槽 |
| M 开火跟瞄、攀爬 | 使用带原始采样的 type 12，原 M 矩形内落指，滑出后沿用原接触 | [原始 M 分流](../windows/Rightpad.Receiver/ModeSession.FireAndAim.cs) 将跟瞄送入同一 Motion 路径，或由[攀爬逻辑](../windows/Rightpad.Receiver/ModeSession.Climb.cs) 处理左移和上滑退出。两者共用线上用途值 3 |

[攀爬层](RECEIVER_UI.md#攀爬层)沿用手机协议。切入时接收器撤销旧 MOVE 和 FN，M 的同步代次更新。B 仍由手机识别，Windows 把 type 5 的 B、Y、A 映射为左摇杆右、上、下，切层时阻止旧动作续报。三星新接触独立持有跳跃键，普通 M 抬手不释放它。退出时同时撤销三个来源的攀爬输出，保留保存的普通绑定。

手机上的 **M 键**与接收器「运动」页的 **M／03／01 选择**互相独立。原独立 X 区归普通触控板，Xbox X 仍可绑定。具体动作见[屏幕控件](SCREEN_CONTROLS.md)。

### 三星整屏与双手协作

[LeftHandScreen](../android/app/src/main/java/com/rightpad/capture/LeftHandScreen.java) 和 [LeftHandSender](../android/app/src/main/java/com/rightpad/capture/LeftHandSender.java) 只报告接触事实。[LeftHandSession](../windows/Rightpad.Receiver/LeftHandSession.cs) 独立维护左手身份、接触编号和超时，决定本次接触属于攀爬键、菜单确认、MOVE、面键或自定义键。

以 MOVE 为例，三星按下时 [LeftMove](../windows/Rightpad.Receiver/LeftMove.cs) 记录起点。小米仍照常控制鼠标。接收器按已保存选项读取系统光标位置或累计提交的相对位移，按住时采样，确认 UP 时再取一次。选出方向后松手锁向，原地点按停车。左手不需要滑动。

[左手双击与 Ring](../windows/Rightpad.Receiver/ModeSession.LeftRing.cs)、[驾驶](../windows/Rightpad.Receiver/ModeSession.Driving.cs)、[攀爬](../windows/Rightpad.Receiver/ModeSession.Climb.cs)、[键盘共享](../windows/Rightpad.Receiver/ModeSession.Keyboard.cs) 与主文件同属一个 `partial class ModeSession`，共用状态与锁。[ModeSession.Reset](../windows/Rightpad.Receiver/ModeSession.Reset.cs) 按 `ResetReason` 的明确策略决定是否保留驾驶和攀爬模式。日志名仅供诊断。排查切换时要连同 `TickLocked`、`RouteTouch` 及 UdpReceiver 注册的清理回调一起看。

## 会话与通信

| 目的端口 | 方向 | 职责 |
|---|---|---|
| UDP 50001 | 两部手机向 Windows 发现服务请求，服务向请求端回复 | [发现和接收器身份](DISCOVERY_PROTOCOL.md)、电量与左手标签。发现成功只说明找到接收器 |
| UDP 50000 | 两部手机 → Windows | 普通 Touch、心跳、手柄、Mode、左手接触、配置请求、布局快照、驾驶报告 |
| UDP 50002 | Windows → 右手手机 | [共享反馈监听](../android/app/src/main/java/com/rightpad/capture/HapticFeedbackListener.java) 接收点击确认、状态、配置、布局命令、Mode 同步、取消确认和驾驶查询 |

[协议速查](README.md#协议速查)列出各报文、方向和专题。使用范围为个人可信局域网。来源、序号、代次和长度校验用于输入一致性，不能据此推断存在身份认证或加密。

| 标识 | 作用域 | 调试时注意 |
|---|---|---|
| PID、创建时间、EXE 路径、已加载 DLL | Windows 进程 | apphost 文件相同也可能加载不同受管代码 |
| Runtime RunId | 进程内某一次接收器运行 | 不同进程可以都从 1 开始 |
| Sender RunId、来源地址 | 每部手机自己的发送路由 | 左右手独立。新路由可能仍使用原 IP |
| 触摸 sessionId、sequence | 右手接触及顺序 | 普通触摸和原始 M 共用原始序号空间，手柄另有序号 |
| Mode generation、revision、geometry | M 同步 | 旧代次或旧几何的操作不能套用到新接触 |
| 布局 epoch、revision、geometry、transaction | 手机布局事务 | 与按键配置的版本分开，确认、超时和重连见[布局协议](REMOTE_LAYOUT_PROTOCOL.md) |

## 共享输出与手感

- **鼠标**由 [MouseButtonMerge](../windows/Rightpad.Receiver/MouseButtonMerge.cs) 合并不同按键来源。普通拖动结束只撤回其自身贡献。生产设备使用 libvirtualhid，SendInput 只供显式开发或诊断覆盖。
- **键盘**按键记录持有来源。最后一个来源释放才发送松开。[NativeModeKeyboard](../windows/Rightpad.Receiver/NativeModeKeyboard.cs) 按需创建，共享设备出错时还要检查设备代次。
- **Xbox** 每轮运行各有一个 [GamepadStateMerger](../windows/Rightpad.Receiver/GamepadStateMerger.cs)，保留四路完整状态并叠加驾驶横轴。[ReceiverRuntime.SetMergedGamepadState](../windows/Rightpad.Receiver/Runtime/ReceiverRuntime.cs) 在同一把 `GamepadGate` 锁内检查设备、更新合并状态并提交。设备关闭时清空各来源。[优先级和例子](INPUT_STATE_TRANSITIONS.md#共享输出)
- **原生边界**由 [C++ 桥接](../windows/native/Rightpad.VirtualHid/bridge.cpp) 连接虚拟设备。驱动、Broker 和机器许可属于运行依赖，见[安装说明](WINDOWS_INSTALLER.md)。

| 运动模式 | 核心行为 | 生效边界 |
|---|---|---|
| M — 平滑轻刹，新设置默认 | 12 ms 重建，[轻刹动力学](../windows/Rightpad.Receiver/Motion/SmoothBrakeDynamics.cs)，平滑推荐 16 ms | 250／500 Hz 手动选择，空闲切换，抬指仅完成已有位移 |
| 03 稳速跟手、01 适度减惯性原版 | 12 ms 重建，原有有限收尾 | 固定 250 Hz，各档保持原有算法 |

灵敏度按已提交的 X/Y 对读取，影响后续样本，已累计位移不重算。网络、报点率、游戏帧率、移动速度和系统负载都不能自动改变参数或模式。详见[运动契约](MOTION_ENGINE.md)。

## 设置与持久化

| 数据 | 维护者和位置 | 发布规则 |
|---|---|---|
| 点击、绑定、MOVE、菜单、驾驶、触控模式、M 参数等 | Windows `%LOCALAPPDATA%\rightpad\settings.json` | [SettingsViewModel](../windows/Rightpad.Receiver/ViewModels/SettingsViewModel.cs) 维护草稿，[SettingsFileStore](../windows/Rightpad.Receiver/Settings/SettingsFileStore.cs) 先替换文件，再由 [RuntimeSettingsStore](../windows/Rightpad.Receiver/Settings/RuntimeSettingsStore.cs) 发布。写入失败保留原正式值 |
| M／03／01 选择 | 接收器「运动」页 | 单独保存此字段，保持其他草稿。区分已选、待切换和实际生效 |
| M 参数与频率 | [M 参数面板](../windows/Rightpad.Receiver/ViewModels/SmoothBrakeSettingsViewModel.cs) | 参数可临时应用或保存。频率只在当前进程有效，重开默认 250 Hz |
| 手机角色及 B、M 矩形 | 手机本地。矩形存于 `files/screen-controls.properties` | [布局存储](../android/app/src/main/java/com/rightpad/capture/ScreenControlLayoutStore.java) 按稳定 ID 保留比例和旧字段。电脑编辑草稿，手机负责试用期限和最终写盘 |
| 发现身份 | Windows `%LOCALAPPDATA%\rightpad\receiver-id` | [ReceiverIdentityStore](../windows/Rightpad.Receiver/Discovery/ReceiverIdentityStore.cs) 维护，独立于虚拟设备许可 |

[设置模型](../windows/Rightpad.Receiver/Settings/RuntimeSettings.cs)定义默认值与数值范围。文件读取、编辑器和正式设置校验共用 `SettingRange`，各入口保留自己的输入规则。例如旧文件中的灵敏度 6.95 可原样读取，编辑器新输入为 1～30 的整数，步长 2。读取时缺少可选字段沿用默认值，非法字段单独回退并提示，读取过程不改写文件。开发命令行的取值范围与日常编辑器有区别。

保存正式值和改变在途接触是两个时间点。C 参数保存时，运行时设置仓库负责发布变化的参数。如果临时应用过其他值，保存与磁盘相同的参数仍会恢复运行时选择。具体快照规则、已知边界与回归场景见[输入状态](INPUT_STATE_TRANSITIONS.md)。

## 线程与生命周期

[MainActivity](../android/app/src/main/java/com/rightpad/capture/MainActivity.java) 按 [HandRole](../android/app/src/main/java/com/rightpad/capture/HandRole.java) 选择界面。选择页没有发送器。两手在恢复时注册电量监听，在暂停时注销。三个界面都只在恢复期间请求屏幕常亮。

右手在 UI 线程区分暂停、搜索中、已连接和已关闭。暂停保留接收器身份，关闭输入和反馈。恢复后由[发现客户端](../android/app/src/main/java/com/rightpad/capture/ReceiverDiscoveryClient.java)在当前网络和前台周期内确认 OFFER。只有已连接状态允许开启反馈监听和输入健康显示。即使触摸取消超时更新了发送会话，也要遵守这一条件。左手暂停时结束旧路由，恢复后重新发现。详见[发现协议](DISCOVERY_PROTOCOL.md)。

[设置发布](../windows/Rightpad.Receiver/Settings/RuntimeSettingsStore.cs)先替换 `Current`，再通知订阅方。
[驾驶](../windows/Rightpad.Receiver/ModeSession.Driving.cs)在 Mode 锁内统一接收输出方式、直行区和满舵距离，避免旧 Xbox 会话按新 A/D 规则解释最后一帧位移。[发布边界测试](../windows/Rightpad.Receiver.Tests/DrivingTests.cs)在替换与通知 Mode 之间插入一帧 MOVE。

| 执行位置 | 主要工作 | 修改时保留的边界 |
|---|---|---|
| Android UI、发现和发送线程 | UI 采样与命中，发现线程选择目标，发送线程处理队列、心跳和重试 | 不用网络确认阻塞普通移动。暂停、重连、角色切换需隔离旧路由 |
| Windows WPF | 「引力船坞」编辑、显示运行快照、呈现菜单和 MOVE | 页面导航与输入处理分离，普通关闭收至托盘 |
| UDP 接收循环 | 串行分发、检查接触和超时，调用 Mode 与 Gesture | 留意设置发布也能触发清理。不能靠无 MOVE 判断抬手 |
| Motion 时钟、点击计时器、手柄维护任务 | 分别负责位移输出、点击松开、最短保持与租约 | 停机先结束相关写入者，释放持有状态后再关闭设备 |
| 诊断与反馈 | [飞行记录](../windows/Rightpad.Receiver/Diagnostics/FlightRecorder.cs) 通过有界队列交给后台写入，[反馈发送器](../windows/Rightpad.Receiver/Haptics/HapticFeedbackSender.cs) 处理回传 | 记录器工作期间，事件调用方仍负责序列化。队列满时不等待，停用或关闭后跳过记录构造 |
| 日常守护进程 | [DailyReceiverRecovery](../windows/Rightpad.Receiver/DailyReceiverRecovery.cs) 监视日常进程退出 | 进程存活不能证明输入可用。正式切换仍需独立保护 |

[Program](../windows/Rightpad.Receiver/Program.cs) 区分日常、守护和开发入口。[ReceiverRuntime](../windows/Rightpad.Receiver/Runtime/ReceiverRuntime.cs) 建立设备、Motion、输入和发现服务。触摸或发现任务退出时会协调停止同一轮运行。排查时先区分进程、运行任务和实际设备输出。

手柄输出回调绑定创建它的运行实例。每轮运行集中订阅 C 参数、档位和适用的本地触摸模式，释放运动对象前取消订阅并等待已进入的回调完成。[UdpReceiver](../windows/Rightpad.Receiver/UdpReceiver.cs) 构造成功后接管 Mode 与输入清理。接收循环退出和外部释放共用一次清理，未进入接收循环也会释放端口。若构造接收器前已经创建 Mode，绑定端口失败时由运行实例释放它。

[运行与恢复](OPERATIONS.md) · [验证入口](VERIFICATION.md) · [重整前架构文档](history/ARCHITECTURE_BEFORE_20261212.md)
