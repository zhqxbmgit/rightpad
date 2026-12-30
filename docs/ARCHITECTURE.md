# rightpad 系统架构

## 双眼辅助输入与日常接收器的边界

**2026-12-30 · [第 13.20 步正式 F7 本机备份与独立无输出预检](T10_EYE_ACTIONS.md#第-1320-步正式-f7-本机备份与独立无输出预检)。** [仅手机核验的临时候选](../tools/Rightpad.Face.Trial/PhoneEntry.cs)保留既有接收器和共享设备路径，限独立启动与隔离设置，禁止面部出键。原 F7 未改变。[正式备份](../tools/Rightpad.Face.Trial/Snapshot.ps1)在本机单独保留身份和启动依赖。[独立保护预检](../tools/Rightpad.Face.Trial/Preflight.ps1)在真实桌面由两项任务分别核验备份、恢复目标、运行实例和端口，模拟心跳丢失。实际回程逻辑只做模拟验证。没有切换、真实输入、持续布防或正式回滚。

**2026-12-30 · [第 13.19 步临时候选与独立回滚演练](T10_EYE_ACTIONS.md#第-1319-步临时候选与独立回滚演练)。** [无输出候选](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReceiver.cs)使用内存收发和模拟设备，仅接受构造手机输入。[另行编译的接收器核心](../tools/Rightpad.Face.Trial/Compile.ps1)保留正常收包及原生键盘声明，没有可执行入口，未运行。真实交互桌面的主保护和备用保护由任务计划服务分别启动，模拟控制管道中断、心跳停发、总超时及主保护退出。备用保护确认候选退出后仅对专属构造目录调用原有恢复流程。未备份正式设置、切换 F7 或实际回滚，临时任务已注销。

**2026-12-30 · [第 13.18 步键盘后端与首次试用准备](T10_EYE_ACTIONS.md#第-1318-步键盘后端与首次试用准备)。** 候选收包循环沿用接收器的 [NativeModeKeyboard](../windows/Rightpad.Receiver/NativeModeKeyboard.cs) 封装，隔离构建将原生调用替换为内存设备。单击先检查修饰键、目标键及手机持有，设备返回后还需[窗口回执](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReadback.cs)、键状态及保护确认。实际窗口适配器已编译，演练入口不挂接。独立保护在交出试用请求前就登记可能的按下，旧键盘未确认时保持隔离。替代进程必须通过新移动和完整普通左键验收，失败转入模拟回滚决策。没有真实设备或 F7 切换。

**2026-12-30 · [第 13.17 步专用空白窗口与交互桌面演练](T10_EYE_ACTIONS.md#第-1317-步专用空白窗口与交互桌面演练)。** [桌面入口](../tools/Test-FaceDesktop.ps1)仅运行通过离屏回归的候选。[专用窗口身份](../windows/Rightpad.Face.SafetyCheck/Runtime/BlankIdentity.cs)与本轮句柄、进程、创建时间、线程、会话和窗口标记绑定。输出端和独立保护分别检查实际交互桌面与前台，失焦或关闭后许可失效。窗口回执和设备仍在内存中。已在实际桌面演练保护进程退出、输出子进程退出或停止响应后恢复模拟手机控制。键盘结果不明时继续隔离。未接真实按键，未切换日常接收器或演练正式回滚。

**2026-12-30 · [第 13.16 步候选接收器的受限键盘路径](T10_EYE_ACTIONS.md#第-1316-步候选接收器的受限键盘路径)。** 隔离编译的 ReceiverRuntime 运行原有收包循环、Mode、普通触摸、手势和手柄合并。收发与设备均在内存中。[单击路径](../windows/Rightpad.Receiver/ModeSession.TrialKeyboard.cs)由接收器准备和持有同一键盘，面部提交在 Mode 锁外执行，按下前启动计时，独立保护核对完整按下和松开。[异常恢复](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeLoss.cs)在测试作业中交接已知序号边界，新实例仅处理手机，旧键盘未确认时继续隔离。触控板与 M 可先恢复，B 等待本路有序松开，左手等自己的空闲或有效松开。日常版无此入口，未连接真实设备。

**2026-12-30 · [第 13.14 步最终输出进程失效与双手机恢复](T10_EYE_ACTIONS.md#第-1314-步最终输出进程失效与双手机恢复)。** [隔离输出进程](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputWorker.cs)持有第 13.13 步的合并输出和手机会话。[外部保护](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputRecovery.cs)及[内存设备](../windows/Rightpad.Face.SafetyCheck/Recovery/ExternalDevices.cs)在测试主进程中独立于该输出进程存活。旧写入先失效，再按设备清理。确认旧进程退出后，沿用日常守护的重启判定，仅恢复手机输入，等待各手新的空闲证据。不可用的设备隔离至恢复并清理，其他来源和可用路径保留。本轮没有更改日常进程结构或设备后端，真实驱动和实际交互控制恢复仍需单独验证。

**2026-12-30 · [第 13.13 步接收器异常退出和独立保护](T10_EYE_ACTIONS.md#第-1313-步接收器异常退出和独立保护)。** 隔离工程把[接收控制和独立保护](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectionProcess.cs)放在两个测试子进程中。[模拟输出进程](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectedOutput.cs)保留双手机会话和共用设备的合并状态。保护进程检查控制进程存活、动作证据和实际写入进展。输出端在设备锁内复核许可，独立计时兜底，各设备分开清理，旧工作未结束时禁止重新获得面部权限。设备阻塞时该路释放保持未确认，同一设备上的手机更新仍可能等待。仅有内存验证，依赖输出进程可运行。未改变 F7 进程结构、手机通信或真实设备后端。

**2026-12-30 · [第 13.12 步安全候选](T10_EYE_ACTIONS.md#第-1312-步异常释放和长按-mode-停用面部)。** [接收端监控](../windows/Rightpad.Face.SafetyCheck/GuardedFace.cs)根据本轮许可、动作证据、[右手 Mode 接触](../windows/Rightpad.Receiver/ModeSession.FaceSafety.cs)及首次试用的构造前台状态决定是否接受动作。连续按住 M 10 秒撤销面部权限，保护性断开和到期独立处理。只撤销面部来源，保留手机持有。第 13.11 步验证过两个独立进程、只读绑定同步、重复提示和真人内存模拟。第 13.12 步新增保护仅有构造验证。两者均未接入日常 F7 或真实输出。

**2026-12-30 · [第 13.7 步等待确认时自动复核](T10_EYE_ACTIONS.md#第-137-步等待确认时自动复核)。** [RecheckDesk](../windows/Rightpad.Face.RecheckDesk/Rightpad.Face.RecheckDesk.csproj)在独立构建目录适配 r17。[复核](../windows/Rightpad.Face.RecheckDesk/Recheck.cs)只在短暂失锁后的特定位置疑点中开放，固定失锁前最后可靠参照，重获一致定位后复用单路 CPU 时序判定验证放松。复核预测不进入动作循环，重新锁定清空历史。窗口前后台不参与放行。[时长统计](../windows/Rightpad.Face.RecheckDesk/Coverage.cs)在会话锁内按单调时钟累计，界面只读取汇总。仅通过构造验证，无真实输入链路。

**2026-12-30 · [第 13.5 步持续运行与减少人工确认](T10_EYE_ACTIONS.md#第-135-步持续运行与减少人工确认)。** [独立候选](../windows/Rightpad.Face.ContinuousDesk/Rightpad.Face.ContinuousDesk.csproj)复用第 13.4 步 SingleDesk 的动作设置、双眼面板、单人定位和只读识别入口。[位置参照](../windows/Rightpad.Face.ContinuousDesk/StableReference.cs)只随已锁定且稳定的几何更新，失锁后可疑帧只能丢弃。[运行期限](../windows/Rightpad.Face.ContinuousDesk/DeskLifetime.cs)区分普通持续运行与限时陪同。仅验证构造版，未接真实输出或 F7。

**2026-12-30 · [第 10.11 步单人定位真人无输出体验](T10_EYE_ACTIONS.md#第-1011-步单人定位真人无输出体验)。** [独立体验端](../windows/Rightpad.Face.SingleTrial/Recognition.cs)将第 10.10 步的单人跟踪、位置连续性检查和恢复逻辑接入只读的当前 TCN 轻闭方案 B。复用紧凑动作面板、CPU 推理与现有保护，单独计数定位失败、中断、恢复、亮灯和模拟动作。单次启动、设置仅在内存中，未接入真实输出、日常接收器或常驻程序。

**2026-12-30 · [第 10.10 步单人定位与自动恢复](T10_EYE_ACTIONS.md#第-1010-步单人定位与自动恢复)。** 独立构造端 [SingleRecovery](../windows/Rightpad.Face.SingleRecovery/SingleRecovery.cs) 绑定单个通用 CPU 定位流、现有裁剪与眼区保护、恢复会话和内存动作。单人上限不能判断是否另有一人。原位置连续性条件也用于锁定中的突然换位，确认提示持续显示与候选令牌有效性分别处理。未改真人端或接收器。

**2026-12-30 · [第 10.9 步真人定位专项对照](T10_EYE_ACTIONS.md#第-109-步真人定位专项对照)。** [LocatorPair](../windows/Rightpad.Face.LocatorPair/Rightpad.Face.LocatorPair.csproj)用同一通用 CPU 定位器的两份独立 VIDEO 状态串行处理同帧。仅比较定位，按提示时段汇总，明确交回才传出统计。单次使用已结束。没有个人模型、训练和动作输出依赖。

**2026-12-30 · [第 10.8 步定位版本回溯与最小对照](T10_EYE_ACTIONS.md#第-108-步定位版本回溯与最小对照)。** 独立的 [LocatorStudy](../windows/Rightpad.Face.LocatorStudy/Rightpad.Face.LocatorStudy.csproj) 串行比较同一通用 CPU 定位器的两种人数上限。原始空结果、歧义、几何超界、恢复会话和面板提前停止分开核对。无真人入口，未接入日常输入。

**2026-12-30 · [第 10.7 步 Wide 真人连续性复验](T10_EYE_ACTIONS.md#第-107-步-wide-真人连续性复验)。** [WideReview](../windows/Rightpad.Face.WideReview/Recognition.cs) 为同一个动作会话绑定第 10.6 步的眼区检查。无脸发生在眼角与 TCN 之前。独立[体验计时](../windows/Rightpad.Face.WideReview/Retest.cs)只决定是否进入专项或提前结束。持续确认提示和原安全保护保留。已交回退出，连续性未验收。

**2026-12-30 · [第 10.6 步眨眼定位与识别连续性](T10_EYE_ACTIONS.md#第-106-步眨眼定位与识别连续性)。** [BlinkGuard](../windows/Rightpad.Face.Blink/BlinkGuard.cs) 仅在独立构造端对照使用。原检查之后、提交眼区之前，将短时眼角异常与同一 CPU 定位器返回的额头、鼻梁和脸部两侧作交叉检查。它只能丢弃不可靠的眼区，不能给出眼部判定或重新锁定。继续由原会话负责立即释放、身份歧义处理、限时恢复和自然放松判断。防闪烁面板保留并单独回归。真人效果待验。

**2026-12-30 · [第 10.5 步](T10_EYE_ACTIONS.md#第-105-步-wide-自动恢复与右眼诊断)。** [WideReview](../windows/Rightpad.Face.WideReview/Rightpad.Face.WideReview.csproj) 单次接入临时 Wide、CPU 定位和识别、第 10.4 步恢复会话与原内存动作面板。诊断只读已经产生的结果。真人交回后，独立构造端分开持续的人工提示与短期有效的目标确认请求。请求失效仍拒绝点击。自动恢复条件未放宽，真人连续性未验收。

**2026-12-30 · [第 10.4 步短暂中断自动恢复](T10_EYE_ACTIONS.md#第-104-步短暂中断自动恢复)。** [Continuity](../windows/Rightpad.Face.Continuity/Continuity.cs)在原会话的隔离构建中分开动作释放和重新锁定。先执行原释放与时序重置，只有短时间内重新取得稳定的单一候选、连续位置与自然放松证据后才自动恢复，不能补发。多人或连续性不明需人工确认。原判定、触发和独立计时器保留。仅构造端，未接真人程序或日常输入。

**2026-12-30 · [第 10.3 步 Wide 单次体验](T10_PERSONAL_MODEL_PLAN.md#第-103-步-wide-临时真人体验)。** [WideTrial](../windows/Rightpad.Face.WideTrial/Rightpad.Face.WideTrial.csproj) 在同一独立进程内先完成第 9.1 步单场材料的只读加载、临时训练与离线复核。训练子进程退出后再建 CPU 会话。清空示范与时序状态后，原双眼动作面板接收这一个 CPU 实例，点「开始识别」才取景。现场与教学之间无数据回流，动作仅在内存模拟。没有读取或保存个人模型、读写动作配置及接入日常接收器的流程。

**2026-12-30 · [第 10.2 步离线增强训练](T10_PERSONAL_MODEL_PLAN.md#第-102-步环境增强训练与比较)。** [Augment](../windows/Rightpad.Face.Augment/Rightpad.Face.Augment.csproj) 在训练管道内加上同帧灰度，仅对原 onset 已接纳的前两轮段落构造变化。保持原网络、实时输入和判定。当前版与候选串行进行 CPU 回放，GPU 只用于单个离线训练工作进程。没有真实输入、部署或版本保存入口。

**2026-12-29 · [第 10.1 步单场适应性分析](T10_PERSONAL_MODEL_PLAN.md#第-101-步单场适应性分析)。** [Adapt](../windows/Rightpad.Face.Adapt/Rightpad.Face.Adapt.csproj) 是独立离线进程，分析入口只读打开当前轻闭方案 B 及其引用的首次留存材料。沿用 Portable 的单个 CPU 模型和原动作周期，原始重放与构造变化串行进行。没有摄像头、训练、按键输出或接收器入口。个人汇总只在退出时通过标准输出交回。

**2026-12-29 · 第 13.2 步独立诊断。** [EyeProbe](../windows/Rightpad.Face.EyeProbe/Rightpad.Face.EyeProbe.csproj)在独立编译分支复用原取景和动作会话。每帧只定位一次，原裁剪数据经单个 CPU 时序流判定后，再做[分段统计](T10_EYE_ACTIONS.md#诊断边界)。提示、额外定位点和对照数值均不影响识别、动作或模型。只使用内存中的默认单击，无动作设置和真实输出接口。

**2026-12-29 · 第 13.2 步。** [DeskTrial](T10_EYE_ACTIONS.md#第-132-步独立程序真人体验)接入第 12.6 步的 CPU 取景和定位方式，复用独立动作设置、原时序和内存动作。窗口与取景分别控制。每次开始才只读核验当前轻闭方案 B，停止先释放动作再等待工作进程退出。本人可在同场体验中主动重开独立进程，核对保存的动作设置。统计只留在内存，退出时按本人选择交回或丢弃。F7 与真实输出保持独立。

**2026-12-29 · 第 13.1 步。** [Desk](../windows/Rightpad.Face.Desk/Rightpad.Face.Desk.csproj) 将第七阶段的面板、时序动作、独立计时和统计链接为可重复启动的 WPF 程序。[本机候选与构造版](T10_EYE_ACTIONS.md#两个无摄像头候选)分别编译，仅构造版执行了离屏检查。动作设置独立存放。后台运行只做内存模拟，未加入摄像头或日常输入接口。

**2026-12-29 · 第十一阶段。** [第 9.8 步试灯](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯)仍只显示双灯。[TcnActions](T10_EYE_ACTIONS.md#第十一阶段动作整合)使用构造分数。[TcnActionTrial](T10_EYE_ACTIONS.md#第十一阶段真人无输出体验)在独立单次窗口内接入轻闭方案 B 的 CPU 识别和动作模拟。三者均无 F7、真实键鼠或手柄输出通道。

| 部件 | 已实现的职责 |
|---|---|
| [TcnLive](../windows/Rightpad.Face.TcnLive/Live.cs) | 真人端管理单次用途。训练场由本人开始预览、示范和试灯。只读场加载同一版并用 CPU 试运行，取景仍需本人点击。运行不依赖旧 B |
| [TcnLibrary](../windows/Rightpad.Face.TcnLibrary/LocalSession.cs) | 训练、只读和管理分开。前两轮交给本机训练端，第三轮独立检查。训练端退出后 CPU 核验。试灯后经本人确认才另存。保存和回传各自决定 |
| [双网络与版本](../windows/Rightpad.Face.TcnLibrary/Network.cs) | 图像网络和时序网络按版本成对校验。[原机本地库](../windows/Rightpad.Face.TcnLibrary/Vault.cs)保护当前选择和各版本。与[旧 B](T10_PERSONAL_LIBRARY.md)分开，均使用 Windows 当前用户保护 |
| [r4 时序算法](T10_TEMPORAL.md#范围与结构) | 双眼 CNN 每帧编码一次，TCN 使用含当前帧在内最近 15 个观测的特征、时间差与有效标记，再由动作周期和保护控制亮灭。早期 TcnTrial 只在本场内存训练，可做只读旧 B 对照，不落库 |
| [Portable 本机资料](../windows/Rightpad.Face.Portable/Rightpad.Face.Portable.csproj) | 原机加密库只读导出。两个模型系列独立选版、核对和回退，示范、评估与备份清单分开。目录可独立加载模型，正常推理不读取历史示范 |
| [Archive 试灯和示范](../windows/Rightpad.Face.Archive/Rightpad.Face.Archive.csproj) | 一次只进入一种用途。Lamps 只读加载 TCN，沿用原双灯、Session 和动作周期。[OnsetLamps](../windows/Rightpad.Face.Archive/ReadOnlyLamps.cs) 只读默认目录的当前 TCN，核对轻闭方案 B 的用途、上版和训练来源，不打开引用的旧版或示范。Lesson 从原 r4 同帧提取双眼小图，先释放取景，再由本人确认留存和可选检查结果。没有训练或真实按键 |
| [Ease 离线比较](../windows/Rightpad.Face.Ease/Rightpad.Face.Ease.csproj) | 在获准场次中只读调用 Portable。前两轮用于训练和筛选，选定一个候选后才重放第三轮。复用原 r4 的训练管道、CPU 推理和动作周期。无取景、版本写入、按键输出或日常输入依赖 |
| [Onset 内存试灯](../windows/Rightpad.Face.Onset/Rightpad.Face.Onset.csproj) | 第 9.6 步只从已授权场次读取两轮教学片段。固定使用轻闭方案 B，训练进程退出并通过 CPU 核验后，才进入原有双灯。本人点击后取景，不加载旧 B、原 TCN 或独立检查画面，不留新眼图、不切换版本。复用小米控制状态的只读检查 |
| [Keep 另存与启用](../windows/Rightpad.Face.Keep/Rightpad.Face.Keep.csproj) | 第 9.7 步使用同一训练方案。复用 Portable 的成对保存、不可变版本和选版确认。训练后重放既有资料，保存前后逐帧核对。另存与启用分别由本人点击。新进程只用模型验证当前选择、上版引用和 CPU 输出。无摄像头、真实按键或日常输入依赖 |
| [TcnActions 双眼内存动作](../windows/Rightpad.Face.TcnActions/Rightpad.Face.TcnActions.csproj) | 构造七类分数经原 Classifier 和 Cycle 判定。[动作衔接](../windows/Rightpad.Face.TcnActions/TemporalActions.cs)用 Start 启动动作，按住随 Light 释放。复用原面板、绑定、会话和独立计时器。编译时排除旧 B 判定，无采集、推理、个人库或实际发键依赖 |

**2026-12-29 · 第八阶段。** [两套当前模型](T10_PERSONAL_DATA.md#本人两套当前版已导出)均已在原机导出并独立重载。本人另行备份，GitHub 只存项目。[新入口](T10_PERSONAL_DATA.md#工程入口与复核)已完成构造验证，后续第 9.1 步使用 Lesson 入口完成真人示范留存。历史材料只供获准的离线学习。游戏期间单模型、全链路 CPU，禁止 GPU 计算、并行候选和训练。

## 早期独立工程与验证记录

**2026-12-28 · [旧 B 真实游戏双段对照](T10_LOAD_STUDY.md#真实游戏双段对照)。** 独立 GamePair 复用 GameCheck 的逐帧预检和游戏前台确认，先关闭识别，通过释放和交接检查才进入第二段。摄像头、定位、只读个人模型在普通权限一侧。独立追踪助手只处理本次临时会话和提交事件。接收器诊断快照仅作只读停止保护。无键鼠、手柄输出及配置通道。

**2026-12-28 · [仅游戏端的逐帧权限预检](T10_LOAD_STUDY.md#逐帧权限与现场入口)。** Rightpad.Face.GameCheck 将普通权限控制页、普通权限隐藏绘图窗口和单次 Windows 追踪助手分开。追踪由本人主动申请，限定来源和期限，另有独立停止进程。没有摄像头、个人模型或日常输入依赖。

**2026-12-28 · [游戏事件与自动连测构造验证](T10_LOAD_STUDY.md#游戏帧事件构造验证)。** Rightpad.Face.GameProbe 只链接 LoadStudy 的计时、统计、控制流程和必要的内存类型。C++ 构造库与独立编译的 Windows 绑定共用事件解码、光标状态分类与停止保护逻辑。运行包仅含构造库，不链接 Windows 绑定。两段各自完成事件配对、清理和有效性核对，再由原流程决定是否切换与比较。

**2026-12-28 · [第六阶段无输出负载验证](T10_LOAD_STUDY.md#工程边界)。** Rightpad.Face.LoadStudy 只接入程序绘制的 4K 源、三槽同帧定位、双眼裁切和一个固定构造 CNN。分别测量关闭、定位含裁切、完整 CPU 判定和持续运行。另一条独立路径用虚构目标和呈现时间检查游戏帧统计、焦点交接、停止及手感优先规则。没有真实游戏追踪、采集设备、个人版本库、训练、输入或日常接收器依赖。此前 AutoFit、Compare 和 Library 各自保留原有授权边界。

**2026-12-27 23:51 · [自动选图和已保存模型对照](T10_PERSONAL_AUTOFIT.md#怎样比较)。** Rightpad.Face.AutoFit 独立于 F7 和 Compare。获准后固定本机当前版，同一批新动作自动选主帧，按整次动作留出，依次训练单帧与精选多帧。两版共用主帧、自然段及检查集。另取一组新动作，用 CPU 重放三版。推荐接近时保留合格的当前版。只试一个版本。保存前复核原库未变，获准且本人两步确认后才可新增并切换，原记录保留。后续条目按各自版本理解。

**2026-12-27 23:21 · [当场选图和三版自动比较](T10_PERSONAL_COMPARE.md#比较依据)。** Rightpad.Face.Compare 独立于 F7 和旧版 Library，链接已核对的定位、裁切、CPU 识别、试灯、版本存取与回退代码。一次单眼动作立即选一张，最多六轮。三组使用相同事件和留出划分，在独显上依次训练。另取一组检查动作，关闭采集后由 CPU 在同一时间线上比较，只给通过的推荐版提供试灯入口。本人明确允许保存并再次点击确认后才能写入本机。此前版本见下。

**2026-12-27 · [本机个人模型版本和多轮训练](T10_PERSONAL_LIBRARY.md#实现与复核入口)。** Rightpad.Face.Library 将同一场一至三轮已确认的动作和自然观看按轮与事件分组，一次 RTX 4080 SUPER 训练后由 CPU 校验。独立试灯只加载当前版。获准保存后仍需本人点击确认，只有训练、定位和取景均已退出才允许加密落盘。版本管理不取景，选回旧版前复核，失败时不切换。不引入日常接收器和手机依赖。

**2026-12-27 · [个人训练与独立双灯](T10_PERSONAL_FIT.md#工程边界)。** Rightpad.Face.PersonalFit 复用同帧定位和人工选图。首次取景退出后分段确认，整段留出，经本机管道交给独立 Python 进程在 RTX 4080 SUPER 上训练。内存导出 ONNX，训练端退出后由 C# 单线程 CPU 复核。数字对照不参与亮灯。另有试灯许可且本人主动点击才启动第二次预览和自由试灯，结束清空。[首次本人内存训练和试灯](T10_PERSONAL_FIT.md#首次本人体验)已结束，个人模型未留存。依赖与双手机接收器隔离，不发送按键、鼠标或手柄事件。

**2026-12-27 · [个人双眼识别架构](T10_PERSONAL_MODEL_PLAN.md#实时识别算法)已完成[阶段 1、2 构造验证](T10_BINOCULAR_SYNTHETIC.md)和[阶段 3 的无设备准备](T10_GUIDED_DEMONSTRATION.md#实现)。** 独立 Python 进程在独显训练并导出合成 ONNX，退出后由 Rightpad.Face.Binocular 在 CPU 单线程推理。独立的 Rightpad.Face.Demonstration 只接官方 CPU 眼角定位和短示范，核对槽与来源后从同一张 4K 原图裁切，在内存配对。没有加载合成分类器或接入输出。首次真实取景已核对采集和定位的启动与退出。当时尚未开始个人训练和新版亮灯验收。接收器与手机不引入训练依赖。

**2026-12-27 · [NightWatch 4K 三档自动对照](T10_NIGHT_WATCH.md)。** 独立任务复用 JointWatch 的三槽接收、异步同帧定位和 NightStudy 的曝光分析，三档握手分别绑定 60、50 和 30。单次会话内每档单独启动和关闭采集及模型，全部验证完成才展示内存报告。本人主动提交时才生成固定字段摘要，启动脚本单独接收并核对完整退出后返回，摘要不写入项目技术日志，可能保留在聊天及工具记录中。无 F、训练或按键。旧版已使用单次入口，未开始预览。新版已通过构造验证和官方模型彩条联调，单次真实三档和主动摘要回传已完成，标记已占用。

**2026-12-26 · [独立夜间成像自动分析](T10_NIGHT_STUDY.md)。** NightStudy 复用 ExposureStudy 的离线三档计时、时间戳和眼区画质统计。三个方法只比较同一帧、同一对有效眼位的可测性与连续时长。首页分别报告同帧曝光、画质和方法差异。只接受内部生成图案和虚构读数，没有真实取景、模型、个人存储或按键路径。F 仍是离线研究方法。

**2026-12-26 · [独立曝光与帧率对照](T10_EXPOSURE_STUDY.md)。** ExposureStudy 的 Windows 适配器只读取调用者持有的帧与控件。独立构造程序按同帧序号、单调时钟和分段释放状态处理 4K60、50、30 的曝光与眼区质量，不引用真实采集、定位、个人资料或输入程序。两种运行环境只在离线构造数据上验证过。

**2026-12-26 · [P3v 双眼成像检查](T10_IMAGING_P3V.md)。** PersonalTail 链接 ImagingRun，PersonalIngress 的单场成像分支直接使用已核验的同帧转正图和光学数据。只在确认、计时和两个工作端正常释放后显示当前设置的结果。未接入个人样本或按键。独立 P3u 仍仅构造。

**2026-12-26 · [P3u 独立成像诊断](T10_IMAGING_P3U.md#同帧判读和分组)。** Rightpad.Face.Imaging 只链接现有读取类型、光学数据和双眼裁切代码。按同帧眼区在内存中累计亮度差、覆盖、波动和细节分布，切组清除画面，退出失败不交付汇总。当前只连接构造来源，设备、寻影大师、个人样本与输入链路均独立。

**2026-12-26 · [P3o 自适应观察](T10_PERSONAL_ADAPTIVE_P3O.md#资料与回放)。** 个人观察改为前两段自然对照和六段动态时长。依据 P3n 稳定参考和最近已送达的双眼测量决定何时提示、何时结束等待，与提示方向和判定输出隔离。版本 3 保存相对时钟边界，按取帧时间归段。原有版本 1、2 按旧时钟读取。没有改变日常输入。

**2026-12-26 · [P3n 离线分段](T10_PERSONAL_SEGMENT_REVIEW_P3N.md#方法)。** 在 P3m 数字回放旁独立测量稳定参考、共同收窄、恢复与歧义。分段完成后才检查提示、确认与自然对照。曲线并列展示两版结果。原存储格式、采集、原始判定、日常输入不变。

**2026-12-26 · [P3m 离线曲线](T10_PERSONAL_CURVES_P3M.md#核对方法)。** 在原数字回放和独立窗口内重放指定的完整段，核对三路逐帧状态，分别展示原变化标记、测量与报告送达时间。进入既有资料目录时禁用清理和写入，加载后释放独占锁。没有相机、模型工作端或输入输出依赖。

**2026-12-26 · [P3l 个人观察开场](T10_PERSONAL_SEGMENTS_P3K.md#p3l-开场检查)。** 确认预览后，窗口与采集桥共用 15 秒截止时间，连续四次合格即开始计时。开场复用 P3h 测量分类计数，和八段个人数字分开。未改官方模型、摄像头设置及分段回放。

**2026-12-26 · [P3k 分段个人观察](T10_PERSONAL_SEGMENTS_P3K.md#分段规则)。** 仅独立观察改为两段自然观看加六段混合提示，逐段重建参照、重置三路原算法、核对完整性。取代 P3g 计时后漏检满 750 毫秒整场停止。失效段不保留眼部数值，不跨段还原动作。完整段经两次同意才可在本机加密保存。无训练及输入输出接入。

**2026-12-26 · [P3j 眼周跟踪对照](T10_PERSONAL_TRACKING_P3J.md#观察办法)。** 独立检查模式在 UHD 读槽释放前同步调用 TrackingStudy。每个短段仅在起点传入外部坐标，后续帧先用局部纹理估计位置再核对官方结果。真实无脸段、官方坐标暂不提供给跟踪器的对照分别计数，不填充个人观察记录。结束时销毁模板，未经正常释放不发布汇总。

**2026-12-26 · [P3i 独立 4K 眼周跟踪](T10_PERSONAL_TRACKING_P3I.md)。** P3i 阶段仅构造入口使用。TailEyeTracker 同步读取当前持有的 UHD 帧。外部提供同帧初始位置，固定眼周纹理匹配及双眼几何核对独立产生位置估计，后续外部位置仅作对照。拒绝时清空模板。后续 P3j 仅在专用对照模式接入 PersonalIngress，未接入个人资料或按键。

**2026-12-26 · [P3h 双眼定位诊断](T10_PERSONAL_LOCATION_P3H.md#定位和恢复)。** 独立短检查只做在线技术汇总。按自然观看、右眼提示、左眼提示时段分别累计。复用 P3g 位置、眼宽和测量条件，记录原规则首先会在哪里停止，继续计时观察恢复。未改变样本准入、动作判定或日常输入。

**2026-12-26 · [P3g 个人动作观察](T10_PERSONAL_SAMPLE_P3G.md#观察流程)。** 丢失时中断原动作、记录空值。按 P3h 诊断修订后，恢复期固定中断前的位置和眼宽，任一侧偏差超限就重新累计。首次无脸取帧后不到 750 毫秒内连续四次合格才能开始新片段。P3h 的对照仍描述修订前的规则。数字回放只读测量，之后按实际提示和本人回答配对。保留另经前后两次选择，EyeVault 只在本机保存加密资料。独立资料查看器不依赖相机。

**2026-12-26 · [P3f 真实联合检查](T10_PERSONAL_CHECK_P3F.md)。** 本人点击后，复用 Session、官方模型和原始 4K 双眼测量。独立检查只累计计数和直方图，不保留帧序列、不运行按键判定，正常完成和释放后才发布整场测量汇总。

**2026-12-26 · [P3e 真机预览](T10_PERSONAL_PREVIEW_P3E.md)。** PreviewFeed 只连接视频进程、共享内存、旋转与独立预览窗口。预览确认即停止，不能进入模型、动作提示或样本保存。窗口和采集端均有限时保护。

**2026-12-26 · [P3d 官方模型通信](T10_PERSONAL_WORKER_P3D.md)。** PersonalPattern 只在独立测试入口向 UhdSlots 写入构造图，复用 Session 的 RFE1 管道和 CPU 工作端。无脸时停止并丢弃，收到 DONE 后核对进程退出，窗口线程更新状态。未启用真人取景。

**2026-12-26 · [P3c Tail 2S 接入](T10_PERSONAL_TAIL_P3C.md)。** Rightpad.Face.PersonalTail 连接 Natural、PersonalReplay 和 PersonalWindow。模型定位与 4K 局部测量共用同一读槽，P1 三路复用数字。实际接口仅在内存处理，未接通本人资料保留或按键。P3c 入口只运行无设备、无模型的构造验证。

**2026-12-26 · [P3b 独立模拟窗口](T10_PERSONAL_WINDOW_P3B.md)。** Rightpad.Face.PersonalWindow 只引用数字回放项目，复用 P3a 观察会话和构造事务。模拟目录与预留个人目录分开，验证本机用户权限、独占和中断恢复。无取景、模型或接键路径。

**2026-12-26 · [P3a 假来源样本管理](T10_PERSONAL_MANAGEMENT_P3A.md)。** 数字控制台内的观察会话共用测量，按时序独立判定，最后与提示配对。构造样本按场校验后发布，取消、失败和删除独立验证。未给真人观察端增加记录路径。

**2026-12-26 · [P2 自然参考与环境适应](T10_PERSONAL_REFERENCE_P2.md#试验设计与保护)。** P1 数字控制台内另建两份离线第五版副本，比较同样质量保护下的固定与小幅更新。几何、亮度、视线和跟踪代次只用构造来源。原第五版并行运行。未改变真人端、接收器或输入路径。

**2026-12-26 · [P1 个人动作离线回放](T10_PERSONAL_REPLAY_P1.md#工程与隔离)。** 独立控制台链接原三排判定和运动窗，用构造的每眼数字及上下边缘代替视频。标签只在运行后配对。无模型工作端、采集程序、窗口、按键或接收器依赖。真人仍停在独立观察，未接键。

**Tiny 3 近距离双眼同场对照（2026-12-16，仅编译）。** [独立观察分支](T10_NEAR_EYE_COMPARISON.md)已接入 15 路比较及 3AA、3AD 诊断。单次 RFJ1 测量连续处理，提示在事后匹配。无按键。等待本人调整后再测。

**T10-3AD 眼睑中间与两端（2026-12-16）。** [离线测量](T10_3AD_LID_PROFILE.md)复用已对齐的分点差，逐路冻结停止前读数。只在 EyeStudy 中使用，未连接观察或输入。

**T10-3AC 个人动作可分性（2026-12-16，仅设计）。** [测量方案](T10_3AC_PERSONAL_SEPARABILITY.md)拟复用 RFJ1 现有分点间距，独立统计中间相对两端的变化。实时测量与提示配对分开，保护后才出现的区别不能补判。没有新增运行路径或个人模型。

**T10-3AB 四种组合策略（2026-12-16）。** [离线比较](T10_3AB_EARLY_STRATEGIES.md) 只在原打分帧计算四种研究候选。它们不改变原判定或触发输入。保持 3AA 的诊断用途，未接观察端。

**T10-3AA 早期补充统计（2026-12-16）。** [独立诊断](T10_3AA_EARLY_DIAGNOSTICS.md) 在原判定返回后读取同一帧，冻结原 80 毫秒结果，另统计原打分时已收到的早期证据。保留首因交叉计数，只有 EyeStudy 离线使用。

**T10-3Z 早期可用性（2026-12-16）。** [EyeStudy 离线对照](T10_3Z_EARLY_COVERAGE.md) 分开采集跨度、送达时限和打分条件。其他送达时限只在构造数据上比较，没有改动实时判断或观察端。

**T10-3Y 无指令自然观察（2026-12-16）。** [独立观察入口](T10_3Y_UNPROMPTED_OBSERVATION.md) 通过离线组合验证后按当次授权打开等待窗口。本人点击开始后才启用视频和模型。完整结束、两个进程均正常退出后单独写入一次统计汇总，不向日常输入发布。

**T10-3X 无摄像头官方模型验证（2026-12-16）。** [非人脸图案入口](T10_3X_UNPROMPTED_MODEL.md)在内存填充 1080p 色条，交给原单帧缓冲、独立官方 VIDEO 工作进程和 3W 会话。此分支不调用采集程序，不开放真人取景。工作进程使用 joint-offline 协议。

**T10-3W 同场参考与无提示观察（2026-12-16，离线接入）。** [观察分支](T10_3W_UNPROMPTED_INTEGRATION.md)由 Natural 接收原 RFJ1 回包，先建立本场静止与自然参考，再把连续测量交给 3V。无提示分支不走预览、动作指令或按键。完成且工作任务成功退出后只返回一次内存汇总。仅开放构造数据测试入口。

**T10-3V 无指令眼部变化（2026-12-16，仅构造数字）。** [连续统计](T10_3V_UNPROMPTED_STUDY.md#怎样统计)复用 EyeStudy 的 3T 逐帧判断，在事后核对早期局部信息、原示例分数、逐路候选与可用时长。没有提示开窗。逐段导出只用于合成回归。尚未适配真实参考或连接观察端。

**T10-3U 局部测量可靠性（2026-12-16，纯数值）。** [EyeStudy 离线压力测试](T10_3U_LOCAL_RELIABILITY.md#怎样复算)按工作端的间距投影公式构造坐标误差，分别比较局部变化是否保留、无顺序时是否出现相似读数及 3T 原示例是否报告方向。不改测量、打分、正式输入或观察程序。

**T10-3T 个人动作模型对照（2026-12-16，仅构造数字）。** [EyeStudy 独立对照](T10_3T_PERSONAL_STUDY.md#相同输入和时钟)在原有四条规则旁比较整体和局部的模板、线性示例。逐帧方法只接收数字和时序，提示、标签与事件分段在运行后核对。新增类未链接到观察端、动作核心或日常接收器。没有训练、推理进程和按键贡献。

**T10-3S 个人模型选型（2026-12-16，仅研究）。** [方案比较](T10_3S_PERSONAL_MODEL.md#路线比较)建议沿用一次定位，以个人模型判断局部动作证据。[接入边界](T10_3S_PERSONAL_MODEL.md#如何接到已有系统)保留强度校准、目标确认、贡献和释放职责。个人分类分数不能直接发键。尚无个人模型、训练集或新增运行依赖。

**T10-3R 双眼评审（2026-12-16）。** 3Q 已完成[两场本人观察](T10_3Q_STREAM_COMPARISON.md#第二场完整观察)。[离线评审](T10_3R_EYE_REVIEW.md#从方向到实际使用)核对观察端和动作核心的区别。间距候选没有按键保持、释放或目标确认语义，不能直接代替校准强度或触发按键。未变更实现、个人设置或日常输入。下文 3Q 仅离线为当时状态。

**T10-3Q 逐帧同场对照（2026-12-16）。** [隔离观察端](T10_3Q_STREAM_COMPARISON.md)在 EyeCompare 模式下给同一份 RFJ1 读数增加连续比较。准备期建立间距基准，独立自然段建立参考，冻结后各方法逐帧运行，提示只为连续结果作事后标记。原 3K 分段路径保留。只链接 3P 的数值类，沿用单个 MediaPipe 工作进程，无输入输出接口或个人模型训练。仅完成离线验证。

**T10-3P 双眼早段研究（2026-12-16）。** [独立数值对照](T10_3P_EARLY_JOINT.md)按取帧时间计算双眼相对收窄，区分方向线索与候选，用同场自然变化核对闭眼和眯眼。TestFaceEyeStudy 保持纯合成，TestFaceEyeEvidence 另核对固定数值资料。旧本人均值不进入逐帧路径。未链接到观察端、接收器或输出。

**T10-3O r4（2026-12-16）。** [回放失焦修复及本人观察](T10_3O_R4_OBSERVATION.md)。进入关停采集阶段后，普通失焦和最小化不再取消分析。采集时的保护及主动取消、关闭和故障处理保留。已获得首份完整本人同帧摘要，尚未接入动作或按键。

**T10-3O r3 首次本人观察（2026-12-16）。** [现场记录](T10_3O_EYE_GUIDE.md#首次本人观察)显示原窗口的失焦停止范围包含取景结束后的内存回放。本人取景已结束，分析被取消，无模型比较结果。尚未改变退出逻辑。

**T10-3O 同帧引导（2026-12-16）。** [观察窗口与进程边界](T10_3O_EYE_GUIDE.md)复用 3K 引导和 3N 回放。工作端独立缓存眼区，采集进程退出后才按实际提示时间分段比较，清理后返回有限摘要。完成无设备验证。未启用本人取景或按键。

**T10-3N 同帧对照（2026-12-16）。** [离线回放](T10_3N_EYE_REPLAY.md)复用 3K 的单人定位与原始间距、3M 的眼部模型。按原时间轴保存有界眼区，封存后顺序回放，独立记录间距可用性和各路变化。限合成输入，未接入真实取景或按键。

**T10-3M 眼部模型离线筛选（2026-12-16）。** [独立验证入口](T10_3M_EYE_SCREEN.md)使用 T08 基线副本和固定 CPU 运行库。MediaPipe 在合成静态图上定位，BlinkCNN 和 Intel 分别读取眼区，不接入 3K 工作端、设备、设置或按键。已验证模型方向、耗时、取消与重开，尚未验证本人动作。

**T10-3L 双眼模型选型研究（2026-12-16，尚未实施）。** [选型结论](T10_3L_MODEL_SELECTION.md)建议沿用现有单人定位，从同一帧裁剪左右眼，独立比较眼部图像和现有几何测量。[离线筛选与后续验证设计](T10_3L_EVALUATION_PLAN.md)分别评估测量、动作、时延和误报。尚未引入新依赖、图像缓存、协议、设置或输出。最新真人观察仍为 3K r4。

**T10-3K 右眼同帧对照（2026-12-16）。** [隔离观察端](T10_3K_RIGHT_PARALLEL.md)复用 3I 冻结的个人参考和 RFJ1 测量，同步运行 3J 四种右眼方法。逐帧核对原 70 毫秒路径，分别汇总缺测前证据、缺测后核对、左眼跟眯与候选后双眼变化。不新增取景、模型、设置或输出。离线验证通过。首次本人观察因自然参考不足提前结束，第二次完成四次提示，见[现场结果](T10_3K_RIGHT_PARALLEL.md#第二次本人观察)。

**T10-3J 右眼早段研究（2026-12-16）。** [独立 EyeStudy 对照](T10_3J_RIGHT_STUDY.md)复用冻结的合成参考和原 70 毫秒方法，比较缩短等待、联合早判与右眼负投影后的分数核对。几何证据和后续核对分别计时。仅独立离线程序使用新增类，3I 观察端与正式输入保持原状。

**T10-3I 自然闭眼变化（2026-12-16）。** [隔离观察端](T10_3I_BLINK_REFERENCE.md)在自然参考阶段并行运行两套计数。3H 仅供对照。3I 按闭眼分数划分变化，按通过质量检查的眼睑几何分档，冻结后仅 3I 参考供四种方法使用。每段保留有限摘要，无新增模型、取景或输出链路。已离线验证。

**T10-3H 自然参考与提示前准备（2026-12-16）。** [四方案隔离观察](T10_3H_EYE_PREPARATION.md)沿用 RFJ1。在自然段并行检查严格计数和有完整早段、短暂负投影、已确认恢复的变化。参考冻结后两套算法各两档均达标才继续。提示前只将连续放松标志传给新建的判定状态。无新协议、图像缓存、设置或按键输出。已离线验证。

**T10-3G 四方案同帧对照（2026-12-16）。** [隔离观察端](T10_3G_EYE_PARALLEL.md)复用 RFJ1，连接 3F 计算类，同步分发至四种方法。参考段只累计统计，独立观察前冻结。原几何结果只计算一次，各方法的方向和原因仅供对照。没有输出依赖或新增取景进程。

**T10-3F 单眼早期判断（2026-12-15）。** [独立合成研究](T10_3F_EARLY_STUDY.md)使用 EyeStudy 中的额外离线类。与原几何方法在同一输入上比较，按取帧时间记录候选和未判原因。未链接新算法到观察端或正式输入。

**T10-3E 双眼联合观察（2026-12-15）。** [RFJ1 隔离模式](T10_3E_EYE_JOINT.md)在 1080p60 观察中增加带同帧凭证的眯眼分数及有符号眼睑间距。链接 T10-3D 两个计算源文件，改用定长直方图和分阶段统计。原观察模式保留原握手及数据格式。尚未接入产品判定或输出。

**T10-3D 眼睑离线研究（2026-12-15）。** [独立算术验证](T10_3D_EYE_STUDY.md)从合成眼宽及三处有符号间距开始，按有效位置组合归一化，用独立的完整自然变化建立固定参考。只报告方向候选，不接取景、模型、产品判定或输出。

**T10-3C 双眼动作观察（2026-12-15）。** [隔离引导](T10_3C_EYE_MOTION.md)复用 RFR1 1080p60，原模型分数与同帧眼睑间距并行汇总。准备段按眼计算参考值，有效期仅限本轮。几何缺失打断相应统计，原分数仍独立汇总。不接产品动作判定、按键或设置。

**T10-3B-2 三档帧率观察（2026-12-15）。** [只读调查与实测](T10_3B2_RATES.md)分开启动。前者只初始化视频设备并读取标准属性。后者用 1080p 的 30、60、120 档，独立 RFR1 握手增加两侧高频残差，区分采集、交付、推理及结果到达时间。沿用最新帧覆盖、180° 转正和限时回收。未更改原有产品输出路径。

**T10-3B 对照观察（2026-12-15）。** [分辨率与临时变焦](T10_3B_COMPARE.md)仅用于隔离诊断。RCO1 区分三种允许的输入尺寸，完整图像交给工作端，预览独立缩至 640 × 360。变焦试验单独进入，记录原值和设备标识摘要，等待稳定，退出恢复并核查。普通观察与分辨率对照不写变焦。

**T10-3A 成像诊断（2026-12-15）。** [相机参数与局部成像](T10_3A_OPTICS.md)沿用独立观察程序。仅成像诊断会话查询驱动的只读参数，工作端在原尺寸图像上计算局部指标，接收端按同一帧验收并分项汇总。未接动作与输出。

**T10-3 双眼观察（2026-12-15）。** 在 T10-2 的隔离程序内增加[本人启动的引导与分段统计](T10_3_EYES.md)。按取帧时刻匹配提示，计算同帧两眼差值、同时高分和连续跨度。无按键或参数写入路径。已连接的模型在停止时允许当前请求限时返回，保留异常回收。

**T10-2 真实自然观察（2026-12-15）。** [独立 WPF 程序](T10_2_NATURAL.md#本机实现)管理本机取景与原版单人模型两个子进程。沿用 T10-1 取景代码，转正一次后以最新帧运行 VIDEO，按同帧凭证显示五项读数。下巴只作观察。未引用 T09 判定、模拟或日常输入程序集。现阶段未把这条限时取景通路用于日常输入。

**T10-1 独立取景（2026-12-15）。** [实际相机与本机窗口](T10_1_CAMERA.md)单独编译，沿用本机管道和子进程回收机制。TinyVideo 只向取景程序提供最新彩色帧，未接到下述 T09 观察或按键路径。后续使用真实非空结果需另外适配并验证。

**面部单人模型只观察组合验证（2026-12-15）。** [新入口及边界](T09_OBSERVATION.md)采用独立的 v4 结果类型。原版单人 VIDEO 用程序合成的无脸图，构造动作单列来源。工作端只在收到请求后从同一份已推理的图生成缩略图。[观察快照](../windows/Rightpad.Face.Manager/ObservationSource.cs)独立于模拟，沿用进程时钟和回收机制，没有动作判定器。离屏组件只绘制与该帧关联的读数。T09-4、T09-5 的 v3 数值替身继续用于隔离模拟回归。未接入相机或真实按键。

**独立预览 T09-5（2026-12-15）。** [数值替身的画面线程](../tools/Rightpad.Face.Worker/preview.py)通过第二条[本机管道](../windows/Rightpad.Face.Manager/PreviewPipe.cs)响应指定帧的请求。[预览状态](../windows/Rightpad.Face.Manager/Preview.cs)只保留一张待取画面，[WPF 组件](../windows/Rightpad.Face.Preview/PreviewSurface.cs)等待通知后读取。显示、镜像和限速都不参与动作判定，确认须同时满足界面与当前目标的约束。详见 [T09-5 隔离验收](T09_5_PREVIEW.md)。

**面部辅助输入 T09-4（2026-12-15）。** [单人方案与验证范围](T09_4_SINGLE.md)采用独立数值替身 → [管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs) → [单人观测](../windows/Rightpad.Face.Stream/SingleTracking.cs) → [共享判定](../windows/Rightpad.Face.Core/FaceEvaluator.cs) → [内存贡献](../windows/Rightpad.Face.Stream/SingleActions.cs)。管理端持有时钟与撤销权。人工验证窗继续使用自身观测来源，两路复用动作与保护逻辑。新路径没有连接日常接收器、真实相机或设备输出。

[文档目录](README.md) · [操作说明](RECEIVER_UI.md) · [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [故障排查](OPERATIONS.md)

日常输入架构以 2026-12-12 交付为基础，运动模式和灵敏度更新至 2026-12-24。版本验收见[交接首页](NEW_CHAT_HANDOFF.md)。代码链接指向实际文件，图中的节点表示职责，多个节点可以在同一类、线程或进程中。

**面部辅助输入独立验证（2026-12-14）。** [WPF 验证窗](../windows/Rightpad.Face.Validation/ValidationWindow.xaml)提供虚构观测，[独立计时器](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs)驱动[会话及安全释放](../windows/Rightpad.Face.Core/ExampleSession.Safety.cs)，[工作区](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs)维护进程内设置与校准。该程序未接入下图中的手机、接收器与实际输出。详见 [T01～T06 架构和安全边界](FACE_REVIEW_T01_T06.md#架构和安全边界)。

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
