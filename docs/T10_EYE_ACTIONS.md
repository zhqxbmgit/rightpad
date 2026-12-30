# 双眼动作设置与 TCN 内存模拟

## 第 13.20 步正式 F7 本机备份与独立无输出预检

**2026-12-30 19:02 · [两路预检通过](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/pass.json)。** 本人补充同意仅在本机备份当前 F7 接收器、正式设置、接收器身份和必要依赖，并以这份备份做独立保护预检。F7 一直运行。没有置位计划退出事件、布防、切换、启动真实接收器候选、调用正式恢复或发送输入。未查看个人键位、读取面部资料、动作或模型，未取景，未操作手机、驱动、许可、Steam Input 或游戏。最近真人体验仍为第 13.11 步。

### 正式恢复包及边界

- [备份记录](C:/rightpad-artifacts/test-results/20261230-face-f7-r1/evidence/backup.json)对应[本机恢复包](C:/rightpad-artifacts/test-results/20261230-face-f7-r1/recovery/backup-20261230-185433-245/)。[备份入口](../tools/Rightpad.Face.Trial/Snapshot.ps1)先检查原 F7 九项发布文件和当前运行身份，再调用原有 New-RecoveryBackup.ps1。正式设置仅做本机复制和摘要比对，未解析绑定。单独保留 receiver-id.copy 和原启动器、ArtifactPaths.ps1、artifact-root.txt 三项依赖。整个 recovery 目录应一起保留，包旁的 receipt.json 固定身份、设置和清单。共 17 个文件逐项核对访问权限，仅当前用户和 SYSTEM。不要上传或提交。
- [恢复检查](../tools/Rightpad.Face.Trial/F7Package.ps1)比对文件、接收器身份、正式程序目录、设置路径和启动器目标。原 Recovery.ps1 仅运行 Preflight。其通用 Recover 不会恢复补充的身份和三个外部文件，也不具备本轮独立保护能力。以后若正式文件确有损坏，须在核准停机和正确恢复目标后单独核验这些项目。正常的临时体验保持 F7 原目录完整，结束时从原路径无参数启动 F7，避免改写正常文件。系统运行时、Broker 和设备只核验现状，未做系统镜像或驱动安装。
- [备份前](C:/rightpad-artifacts/test-results/20261230-face-f7-r1/evidence/before.json)和[桌面预检后](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/after.json)除时间外 22 项一致。PID 13304、守护 3544、创建时间、会话 1、Medium、Default、已加载 DLL、原生桥、UDP 50000 和 50001、产品守护及依赖均核对。只表示当时状态，切换时重新验明身份。

### 仅手机控制核验的受限候选

- [隔离构建](../tools/Rightpad.Face.Trial/BuildPhone.ps1)复用第 13.19 步 r20 原始接收器和 core-r1 的七份已核对编译副本。只在任务目录设定 TrialOnly 和 PhonesOnly。保留现有接收器、Mode、手机收发、日常运动设置和共享设备后端。[专用入口](../tools/Rightpad.Face.Trial/PhoneEntry.cs)限独立任务、一次性标识、两路保护进程及本次启动记录、心跳、停止信号、独占互斥量和隔离设置及身份副本。普通启动、预检计划及带面部出键许可的计划均拒绝。不会创建第二套产品守护。当前 F7 没有这些功能。
- r1 编译与[83 项检查](C:/rightpad-artifacts/test-results/20261230-face-phone-r1/evidence/checks.log)通过，打包因新生成的 EXE 摘要不同而中止。禁用源码管理查询后版本资源长度不同。核对五个非资源节与嵌入 DLL 目标，r2 起直接复用原 F7 apphost。另修正系统 Windows PowerShell 将 JSON 数组当作单一管道对象的兼容问题，增加受限目录权限复核，最终采用 r3。
- [r3 构建](C:/rightpad-artifacts/test-results/20261230-face-phone-r3/evidence/build.log)零警告、零错误，[28 项清单](C:/rightpad-artifacts/test-results/20261230-face-phone-r3/manifest.json)和[候选包八项文件](C:/rightpad-artifacts/test-results/20261230-face-phone-r3/evidence/candidate.json)复核一致。[83 项定向检查](C:/rightpad-artifacts/test-results/20261230-face-phone-r3/evidence/checks.log)通过。专用测试入口加载同一候选 DLL，虚拟 HID 调用为零。模拟 9.9 秒和 10 秒的 M 长按、抬手、租约过期、取消、断联、按来源释放、双手机与手柄合并。只观察停用信号，面部键盘准备和写入均被禁止。未运行候选 EXE，未做真实设备试用或全量 Windows 回归。

### 独立保护的证据

[预检入口](../tools/Rightpad.Face.Trial/Preflight.ps1)没有切换参数。[保护准备](../tools/Rightpad.Face.Trial/StageProtection.ps1)核对 MTrial 源码后只给预检进程加载只读身份核对和离线握手函数。实际回程函数保留为未启用的文本，未交给桌面进程执行。保留原有备用接管条件，另限候选运行 120 秒，手机移动和单击核验后观察 M 最多 30 秒，备用保护到 35 秒兜底。上述时间只用于临时手机核验，未改变首次面部试键 20 秒上限。

- [原有决策回归](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/original-checks.log)和[26 项专项检查](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/checks.log)通过。包含错误目标、过期依据、失联、超时、恢复卡住和端口仍被占用。模拟回程将进程重启和实际控制分开。只恢复程序、缺少普通左键松开、正式设置或身份发生变化时不会报告实际控制恢复。
- [主保护](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/Trial-ready.json)和[备用保护](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/Reserve-ready.json)由任务计划服务分别启动。进程 PID 24768、26440，父进程均为计划服务 8100。交互用户与 Explorer 会话、Medium、Default 和作业标志均核实。两者分别核准同一份真实恢复包、同一候选、正式恢复目标、运行实例和端口，握手后复核。主进程保持存活并停发演练心跳，备用进程在[约 9.12 秒](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/probe-timeout.json)识别失联。此值仅为演练超时观测，未测量真实恢复时长或按键释放延迟。
- [两项临时任务退出码均为 0 并已注销](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/cleanup.json)，另查任务与进程均已退出。独立保护未保持布防，日常产品守护仍正常。没有用户待交回项目。

**本轮到预检结束。** 本机备份含正式设置，后续无权自行读取或使用。若另行获准临时切换，先按[控制恢复流程](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)重新核对现场、备份和依赖，接好本次专用启动与回程入口、两路心跳和布防，验证实际控制验收路径，不复用本次任务、标记或旧许可。优先用面部出键锁定的候选验证双手机、M 和无条件回到原 F7。真实回滚、控制恢复、真人面部发键及真实松键回执均未验收。

## 第 13.19 步临时候选与独立回滚演练

**2026-12-30 · 已完成工程准备、只读核验和真实交互桌面无输出演练。** [四项演练通过](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/pass.json)，[两项临时任务退出码均为 0，已注销](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/cleanup.json)。正式程序和正式设置均未备份、替换或恢复。没有访问面部个人资料、读取正式设置或绑定、取景、监听按键、连接手机或操作真实输入设备。F7 保持原实例，未置位其计划退出事件。

### 日常版和依赖的只读核验

[演练前](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/before.json)和[演练后](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/after.json)记录除检查时间外一致。接收器 PID 13304，产品守护 PID 3544，均核对路径、创建时间、当前用户、与 Explorer 相同的会话 1、Medium、Default。产品守护对应当前实例且未解除。UDP 50000、50001 均归该接收器。PID 仅为当时观测，后续不得照用。

- [核验脚本](../tools/Rightpad.Face.Trial/Inspect.ps1)复用原部署的进程与文件检查。正式九项文件符合[原 F7 清单](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/candidate.json)，核准已加载的接收器 DLL 及原生桥路径和当前文件摘要。.NET 与桌面运行时均为 10.0.16。Broker 正在运行，虚拟 HID 控制设备和 Xbox 360 节点均为 OK，未探测虚拟键盘或申请许可。
- 驱动 2026.914.1218.10 的设备查询返回 IsSigned=false，两份 DLL 的单文件签名检查也未检出独立签名。安装的 oem57.inf 与驱动存储中的 INF 摘要相同。libvirtualhid.cat 的签名状态为 Valid，另用 Windows SDK 的 SignTool 按该目录文件逐项核验 INF 及两个 UMDF DLL，三项均通过。这些记录只描述本机现有文件，未修改驱动或验证新设备创建。

### 候选分两部分验证

1. [r20 离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r20/evidence/check.log)通过 4,912 次断言，构建零警告、零错误，[清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r20/manifest.json)213 项复核一致。[临时候选入口](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReceiver.cs)只在本轮独立候选目录接受临时票据和私有标准输入输出。运行实际 ReceiverRuntime，使用构造的 Android 报文及内存设备，限制为仅手机输入。验证移动、普通左键完整单击和 M，未创建键盘。失去控制管道、自身计时到期或收到对应的停止请求时退出。不启动日常接收器、正常 UDP、相机或空白窗口。
2. [核心编译](../tools/Rightpad.Face.Trial/Compile.ps1)用同一版接收器源文件和隔离编译副本，保留正常 UDP、发现、反馈和原生键盘声明，同时编入受限试用与 Mode 保护。[编译结果](C:/rightpad-artifacts/test-results/20261230-face-core-r1/evidence/build.log)零警告、零错误，[元数据核验](C:/rightpad-artifacts/test-results/20261230-face-core-r1/evidence/metadata.json)确认试用方法、四项键盘导入及无可执行入口，15 项产物与输入清单复核一致。没有加载这个 DLL，不附带原生桥。此项仅验证编译兼容性。

### 独立保护与构造目录恢复

[准备](../tools/Rightpad.Face.Trial/Prepare.ps1)和[演练](../tools/Rightpad.Face.Trial/Rehearse.ps1)复用 F7 的交互任务方式和[身份检查](../tools/Rightpad.MTrial/Safety/Identity.ps1)。最初直接使用系统 Windows PowerShell 启动准备脚本被执行策略拒绝，未创建该轮任务，随后改用本机 PowerShell 7 完成准备。保护任务只在自身进程中使用 RemoteSigned，未更改系统或用户策略。

[主保护](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/Trial-ready.json)和[备用保护](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/Reserve-ready.json)由任务计划服务分别启动，均在交互用户 Default 桌面、Medium、会话 1，父进程为计划服务，未继承随终端关闭而结束的作业。任务无周期触发器。两项启动和环境核验约用 19 秒。将来必须等待两项确实就绪并布防后才允许中断控制，不能按估计时间切换。

| 桌面演练 | 实际观察 |
|---|---|
| [控制管道中断](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/owner-lost-done.json) | 关闭候选的私有输入管道，约 59 毫秒后观察到候选自行退出 |
| [绝对超时](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/absolute-timeout-done.json) | 收到 17 次心跳更新仍按上限停止，约 2.129 秒 |
| [主保护活着但停止心跳](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/stale-heartbeat-done.json) | 主进程仍在，约 1.030 秒后备用保护判定超时并接管 |
| [主保护退出](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/peer-exit-done.json) | 主进程按演练安排提前退出，备用保护首次检查就发现该实例已退出，独立完成恢复 |

以上为缩短后的故障检测观察值，不代表小米实际恢复耗时。[备用保护](../tools/Rightpad.Face.Trial/Guard.ps1)持有本轮临时候选的独立控制管道，四次均等待对应候选退出，再运行[隔离恢复检查](../tools/Rightpad.Face.Trial/Fixture.ps1)。复用项目 New-RecoveryBackup.ps1 与 Recovery.ps1，在任务内对六个惰性占位文件、构造设置和只记步骤的假启动器执行预检及恢复。已拒绝错误目标、过期清单，四次恢复都核对了目标内容、文件摘要和停止／启动顺序。未执行日常启动器的任何停机或启动操作。

**这些产物一律不得直接用于正式试用或回滚。** 演练恢复包只含构造数据，12 月 24 日的备份又早于当前 F7。以后须按当轮授权新建当时 F7 的正式恢复包、核准实际目标、准备有启动许可限制的临时试用版及正式保护任务，重新演练并布防。实际接收器切换、手机接管、真实驱动松键、窗口回执与正式回滚仍待验证。详见[首次试用及回滚方案](#首次真实按键试用方案)。

## 第 13.18 步键盘后端与首次试用准备

**2026-12-30 · r19 隔离候选完成。** [离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r19/evidence/check.log)通过 4,912 次断言，其中 259 次覆盖接收器运行时及首次试用。[构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r19/evidence/build.log)零警告、零错误。[清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r19/manifest.json)212 项 SHA-256 一致。只运行内存设备和隔离进程，没有显示桌面窗口、监听按键、查询真实键盘状态、读取个人资料或设置、打开摄像头、连接手机或操作 F7。

### 受限键盘路径

- [键盘后端](../windows/Rightpad.Receiver/NativeModeKeyboard.cs)沿用接收器单一设备和来源表。[模拟接收器](../windows/Rightpad.Face.SafetyCheck/Runtime/MemoryReceiver.cs)现在经过现有键盘封装的版本、句柄、虚拟键码、扫描码、返回状态和销毁逻辑。隔离编译下默认创建入口拒绝启动，键盘原生调用由内存实现代替。产物不带原生桥、接收器 EXE、日常守护或摄像头组件。原生日常后端不启用试用逻辑。没有实测 DLL、Broker、驱动或设备所有权。
- [修饰键及窗口回执](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReadback.cs)只核对左右 Shift、Ctrl、Alt、Win 和本次批准的一个字母。已按下、状态异常、无法取得所需证据或手机正在持有修饰键时不允许开始。进入设备前复查，等待时继续监测，修饰键介入撤销面部许可。松开不受这些按下条件限制。手机自己的松开仍按归属处理。
- [实际窗口消息适配器](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialWindowMessages.cs)已编译。将来只允许绑定本进程已核验的专用窗口。只处理该窗口的普通键、系统键和失焦关闭相关消息，不注册全局监听，不吞键，不保存文本。现有离屏和桌面演练入口均不创建该适配器。隔离验证直接传入构造消息和键状态，未向 Windows 发送消息。真实接收效果仍待授权核验。
- [受限提交](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectedOutput.cs)要同时满足按下与松开调用成功、同一专用窗口按顺序收到一对匹配消息、消息队列状态与按键方向一致、后续两次检查目标键已松开且无修饰键、独立保护批准本次提交。核对重复次数、时间、扫描码、上下文及按下和松开标记。等待回执发生在松开返回后，不延长原有独立保护的写入期限。保护进程检查同一轮次及序号的回执确认，窗口消息由窗口线程观察。单靠窗口消息无法辨别同键的硬件来源，单靠某次状态读取也无法证明已经松开。
- [设备清理](../windows/Rightpad.Receiver/ModeSession.TrialKeyboard.cs)与整次试用确认分开。设备已返回而回执缺失时，设备层可显示 Released，整次结果仍是 Unconfirmed。禁止新的键盘按下，不补发，允许清理原有持有。超时后收到松开也不能追认为成功。保留其他可用的手机鼠标和手柄路径。此隔离只存在于候选中。

### 独立恢复和证据

[独立保护](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputRecovery.cs)在把试用请求交给输出子进程前，先在外部登记键盘可能已按下。即使任何设备回报都没到达，旧进程退出、设备重新可用和鼠标恢复也无法单独解除这项隔离。与第 13.17 步相比，受限试用不再接受仅凭模拟设备恢复可用就清空旧键的做法。

| 离屏验证 | r19 结果 |
|---|---|
| [后端与窗口](../windows/Rightpad.Face.SafetyCheck/Runtime/KeyboardChecks.cs) | 拒绝错误版本、无身份、无效句柄、创建错误，销毁失败保留未确认。拒绝先到、过期、重复、系统键、错误扫描码、错误窗口或键位、八个修饰键及消息与键状态不符 |
| [完整单击](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeChecks.cs) | 正常一次通过。设备先完成、窗口稍后收到一对消息时，收到前未确认，原期限内完成全部检查后才确认 |
| 异常松开 | 漏收按下、漏收松开、无回执、键仍按下、修饰键介入、按下或松开返回错误都没有放行。模拟手机移动和完整普通单击仍可用。长按 M 约 10.058 秒停面部，保留原绑定到抬手 |
| [独立接管](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeLoss.cs) | 输出进程退出、卡住、卡住且没有任何按下回报三种情况均拒绝旧指令，只恢复手机。模拟新移动、普通左键、M、右 B、左手及共用手柄通过。旧键盘保持未确认 |
| 恢复验收失败 | 特意漏掉替代进程的鼠标左键松开，即使收到成功答复，保护仍不认可控制恢复，要求回滚并停止重复重启。只验证了回滚决策，没有执行正式回滚 |

保留 [r17](C:/rightpad-artifacts/test-results/20261230-face-safety-r17/evidence/check.log) 的 4,887 次断言及 [r18](C:/rightpad-artifacts/test-results/20261230-face-safety-r18/evidence/check.log) 的 4,902 次断言。r19 增加窗口队列键状态检查和延迟回执核验。第 13.17 步的真实桌面证据限于当时版本。**r19 不能直接用于真实试键或替换 F7。** 后续须按[首次试用及回滚方案](#首次真实按键试用方案)另行授权，真实设备、实际 M、控制恢复和独立回滚须分别验证。

## 第 13.17 步专用空白窗口与交互桌面演练

**2026-12-30 · [r16 桌面演练](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/desktop-1.log)首次运行通过 42 次断言。** 在实际控制台会话的 WinSta0／Default 桌面，普通 Medium 权限下，窗口从显示到关闭用时 3.387 秒，程序退出码为 0。窗口、前台切换、保护进程、输出子进程退出及重启均为本机实测。双手机报文、面部动作、修饰键状态、输出设备和按键回执均为模拟。没有读取个人资料、已保存的绑定或模型，没有摄像头、真实按键、手机连接或 F7 操作。

### 窗口和保护

- [专用窗口](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialPanel.xaml)只显示测试字母、当前状态、「仅模拟」和「结束演练」。沿用[回执检查](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReadback.cs)，由窗口线程处理两条内存消息。无文本框、真实按键监听或系统输入注入。Q 仅作构造样例，不代表本人的试用选键。
- [窗口核验](../windows/Rightpad.Face.SafetyCheck/Runtime/BlankIdentity.cs)在本轮窗口建立时绑定句柄、随机标记、线程、进程、创建时间和会话。候选输出端和[独立保护进程](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectionProcess.cs)各自检查所属程序、本机桌面、可见性和前台状态。核对前台只比较句柄，不查询外部窗口内容或标题。窗口关闭即撤销标记。失焦记录不会随重新激活而清除。
- 复用第 13.16 步的设备准备、提交和清理路径。桌面检查放在手机接触锁外，按下调用前再次检查。保护进程在请求和确认时核验，等待期间设定最长 10 毫秒的检查间隔。实际调度可能延后，前台检查与后续写入也不具备原子性。未主动切换 Windows 桌面。
- [桌面入口](../tools/Test-FaceDesktop.ps1)与[离屏回归](../tools/Test-FaceSafety.ps1)分开。桌面入口校验指定任务的候选目录、文件清单、启动脚本、构造报文和离屏结果。[演练程序](../windows/Rightpad.Face.SafetyCheck/Runtime/DesktopCheck.cs)自动结束，设有 16 秒取消计时，启动器在 22 秒时只对自己创建的测试进程兜底。测试子进程由专属 Windows 作业管理。未启动日常守护或正式回滚流程。

### 实测结果

| 场景 | 观测结果 |
|---|---|
| 身份与正常单击 | 错误的进程、创建时间、标记或会话均被拒绝。正确窗口收到一次模拟按下和一次松开，独立保护确认一次完成，不能再次触发 |
| 按下尚未返回时失焦 | 切到同一进程的同名第二个真实窗口。独立保护报告目标丢失，写入仍阻塞时保持释放未确认。返回后清理一次松开，整次操作未确认成功。关掉第二个窗口、原窗口回到前台后仍拒绝新按下 |
| 窗口关闭、保护进程退出、试用超时 | 分别取消，三项均无模拟按下。保护进程退出后验证了模拟手机控制。桌面超时场景缩短为 300 毫秒，候选试用上限仍为 20 秒 |
| [输出进程退出或停止响应](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeLoss.cs) | 模拟设备已接受按下但调用不返回。撤销旧写入，确认旧进程退出后，分别用 205.917、196.321 毫秒到达新进程就绪点。拒绝旧指令与面部重启，验证新移动、普通单击、M 接触、右 B、左手及共用模拟手柄 |

**恢复计时只从撤销旧写入算到替代进程就绪。** 未计入故障发现、用户松手、手机重连或实际桌面控制。两种故障下，旧键盘始终隔离，进程退出和新进程就绪都不能证明旧键已松开。最后仅由外部模拟设备提供恢复证据。真实设备松键、实际修饰键与窗口按键回执、双手机控制恢复、正式独立回滚仍未验证。[首次真实按键试用](#首次真实按键试用方案)没有放行。

[r16 构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/build.log)零警告、零错误，[离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/check.log)通过 4,768 次断言，[清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/manifest.json)210 项 SHA-256 一致。桌面日志单独留存并记录清单与启动器摘要。[r15 离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r15/evidence/check.log)也通过，首次预览发现浅色按钮文字对比度不足，r16 已改为深色大字。[最终离屏预览](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/blank-panel.png)由控件直接绘制，未截取桌面。

## 第 13.16 步候选接收器的受限键盘路径

**2026-12-30 · [r14 构造验证](C:/rightpad-artifacts/test-results/20261230-face-safety-r14/evidence/check.log)共 4,767 次断言通过。** [构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r14/evidence/build.log)零警告、零错误，[清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r14/manifest.json)205 项 SHA-256 复核一致。无真人、个人资料、手机连接、真实输入或 F7 操作。最近一次真人体验仍为第 13.11 步。

**本轮为隔离工程。** 第 13.15 步只读核对了现有键盘、libvirtualhid 鼠标、Xbox 360、驱动与 Broker。接收器拥有设备句柄。进程退出存在设备回收路径，进程存活但卡死时可能仍持有设备。外部保护没有直接撤销旧句柄中某个来源的接口，设备销毁也不能证明目标收到松开。继续由一个接收器合并来源，独立面部程序不持有设备。

### 调用路径

- [接收器运行时](../windows/Rightpad.Receiver/Runtime/ReceiverRuntime.cs)在 `FACE_OUTPUT_CHECK` 编译下要求专用内存收包函数、模拟鼠标、键盘、手柄和光标。模拟版不创建 UDP 套接字，不启动发现，不发手机反馈，不读取保存的接收器身份。实际执行 [UdpReceiver](../windows/Rightpad.Receiver/UdpReceiver.cs) 的收包循环、Mode、普通运动、手势、左右手与手柄合并。日常版不编入试用入口。构造程序不能用作正式接收器。
- [保护进程和提交](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectedOutput.cs)复用前几步的私有通道、进程核验、动作证据和写入期限，绑定当前运行的 Mode 会话。只同意本地批准的一只眼睛、一个未重复的普通字母、一次单击。设备准备限时 1 秒，准备阶段不发键，超时或目标失效不放行。等待新放松判定，最多 20 秒，按下前复查当前手机配置、M、目标及许可。一次提交包含按下与松开，缺少返回不确认。
- [共用键盘](../windows/Rightpad.Receiver/ModeSession.TrialKeyboard.cs)保留接收器的设备、代次和来源记录。面部调用前开始 25 毫秒单击计时，在 Mode 锁外等待设备。阻塞时同一键盘的新按下取消，手机已经持有的键若需松开则在设备返回后处理，不补发旧按下。已有按下结果不明时只清理和隔离，不重新触发。其他仍可用的鼠标、M 接触、手柄输入可以继续。不能据此推断手机自己的鼠标或手柄后端永久阻塞时仍然可用。
- [空白测试窗的内容和回执核对](../windows/Rightpad.Face.SafetyCheck/Runtime/TrialReadback.cs)仅作离屏构造。前台身份、桌面、修饰键及按键接收都是模拟值。失焦后切回不能续跑，重复按下、缺少松开或独立保护未确认均不能算试用成功。没有真实窗口监听或键盘注入。

### 双手机及异常恢复

[JVM 构造输入](../windows/Rightpad.Face.SafetyCheck/Runtime/PhoneFrames.java)调用现有 Android 的 GamepadSendState、GamepadProtocol、ModeContactStream 和 ProtocolV2Encoder。左手发送器仅在构建副本中移除收发线程和 Android 日志，固定测试轮次，取原队列及编码器的消息。M 的模拟协商代次替换成本轮接收端代次。没有安装手机 App，也没有实测局域网。

[进程失效验证](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeLoss.cs)在本轮测试作业内运行接收器。外部保护只保留已取得的发送轮次和序号边界。旧实例退出后只恢复手机，不重放动作、权限、拖动或切换。模拟键盘失去响应时保留释放未确认，恢复进程即使收到映射到键盘的 M 也不能重开该设备。测试中由外部模拟设备提供恢复证据。真实设备仍需另行核验，不能直接套用测试进程的终止条件。

- 左手由自己的空闲或有效松手恢复。M 重新同步代次。触控板沿用触摸序号和新接触条件。
- 右手 B 长按每 100 毫秒续报，松手后不周期发送空闲。异常恢复后只在收到该路有序的全松开报告后重新接受 B。右手心跳、静默、左手松开均不能代替它。若恢复时已空闲，首次 B 操作可能被略过，松手同步后再按生效。这项保守处理只在异常恢复候选中，普通启动不受影响。
- 保护只对已知的旧轮次和序号、已验证的接触边界生效。这里在故障注入前传递一次内存快照，尚无正式的持续跨进程记录。对从未到达过的延迟报文没有额外身份信息。

### 隔离证据和剩余边界

[验证入口](../tools/Test-FaceSafety.ps1)使用 PowerShell 7 和全新任务编号，沿用固定的 r8、r20 工程输入及本机离线 SDK。使用 Android Studio 自带 JBR 编译测试用 Java 源码。[发送数据](C:/rightpad-artifacts/test-results/20261230-face-safety-r14/evidence/phone-frames.txt)只含构造报文。

| 核验 | r14 结果 |
|---|---|
| 旧回归及序号时间边界 | 4,653 次断言。包含 145 个绑定、原有人工时钟 250／500 Hz 轨迹对照、通信和异常释放 |
| [运行时集成](../windows/Rightpad.Face.SafetyCheck/Runtime/RuntimeChecks.cs) | 114 次断言。冷启动失焦、超时和创建失败均未出键，变更绑定及 M 取消后拒绝旧动作 |
| 单击及失效 | 正常只收到一对模拟按下和松开。目标漏收松开、重复按下、失焦均未通过验收。按下或松开不返回均被独立写入超时识别。持续松开失败保持未确认，模拟恢复后只重试清理 |
| M 连续长按 | 接收器运行时接收 JVM 生成的 M 报文与续报。一次观测 10.005261 秒后停用面部，手机左键保持到 M 抬起。真实手机和局域网延迟未知 |
| 接收器测试进程退出或停滞 | 独立进程确认旧实例退出，重开手机专用测试实例。旧输入被拒绝，新移动、普通点击、M 接触、右 B、左手整屏及同一模拟手柄恢复。旧键盘释放未确认，单独的模拟设备恢复后才清理 |

保留中间结果。[r10 构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r10/evidence/build.log)反馈端口未使用的警告已消除。[r11](C:/rightpad-artifacts/test-results/20261230-face-safety-r11/evidence/check.log)通过 4,743 次，当时松开阻塞归为接收停滞。[r12](C:/rightpad-artifacts/test-results/20261230-face-safety-r12/evidence/check.log)通过 4,756 次，改为独立确认完整单击并加入运行时测试进程故障。[r13](C:/rightpad-artifacts/test-results/20261230-face-safety-r13/evidence/check.log)在旧的键盘独立恢复测试失败。该检查依赖相邻读时必然跨微秒。r14 改用人工时钟分别核验恢复前、同一微秒和后一微秒，仍拒绝时间相同的旧按下。实际多进程回归继续使用单调时钟。

**未放行真实按键。** 专用空白测试窗的实际前台身份、交互桌面、修饰键和真实事件回执待验证。驱动失效后松键、独立恢复保护在实际桌面的可用性、真实手机控制与回滚均未验证。后续依[首次试用设计](#首次真实按键试用方案)分别授权。日常版和 Android 均未部署，Steam Input 保持原状。

## 第 13.14 步最终输出进程失效与双手机恢复

**2026-12-30 · [安全候选 r9](C:/rightpad-artifacts/test-results/20261230-face-safety-r9/evidence/check.log)已通过隔离构造验证。** 当仅面部或接收控制进程失效时，沿用第 13.13 步的按来源清理，手机持有继续有效。本轮另外模拟了最后持有双手机会话和合并设备的输出进程也失效的情况。原进程失去控制后，它所持有的面部及手机状态都不再可信。保护先封住旧写入，清理失效进程的贡献，保留其他独立来源。确认旧进程退出后，自动重开一个只处理手机的候选进程。手机操作有短暂中断，两只手各自收到新的松手或空闲状态后才接受新操作，面部保持停用。

### 复用与保护范围

- [输出测试进程](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputWorker.cs)实际运行上一轮的模拟输出、接收控制和监护路径。新实例使用既有双手机会话、触摸、手势及按键合并代码。所有连接仅限本轮测试作业及私有管道。旧进程退出时，[外部内存设备](../windows/Rightpad.Face.SafetyCheck/Recovery/ExternalDevices.cs)仍然保留按下状态供核对，退出本身不会使检查自动通过。
- [外部保护](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputRecovery.cs)复用私有子进程身份核对、独立计时和[日常守护](../windows/Rightpad.Receiver/DailyReceiverRecovery.cs)的 `CanRestart` 判定，未运行日常守护程序。意外失效后允许重开一次。恢复实例未稳定运行满 60 秒又退出时停止重启，计划退出或系统结束会话时也不重启。仅在专属测试作业内模拟进程终止。卡死通过阻塞整个应用处理循环及全部输出、确认和清理通道构造，超时时检查进程仍然存活。
- 按轮次、顺序、采样时刻和原始动作证据期限检查写入。旧进程的消息、重复位移、恢复前排队的按下和松手、迟到的清理均不能控制新输入。保护不会重发上一轮的按住或切换，也不能自动恢复面部。恢复实例没有开启面部的入口。
- 设备已接受按下但失去响应时，该设备保持「释放未确认」。其他健康设备可以先恢复。模拟设备重新可用后，按原进程身份自动清理遗留状态，重新取得当前设备可用后的空闲证据才接收新操作。若鼠标本身不可用，不能承诺这段时间仍有鼠标控制。

### 构造验证与证据

[r8 初测](C:/rightpad-artifacts/test-results/20261230-face-safety-r8/evidence/check.log)通过 4,646 次断言，当时设备恢复后的清理由测试显式调用。r9 改为可用通知自动触发，同时补齐旧空闲消息、原证据到期时间和连续两轮单击拖动的检查。[构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r9/evidence/build.log)零警告、零错误，[验证](../windows/Rightpad.Face.SafetyCheck/Recovery/OutputRecoveryChecks.cs)共 4,652 次断言通过，包含上一轮的 4,550 次和本轮新增 102 次。[清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r9/manifest.json)187 项逐一复核。复测沿用[隔离入口](../tools/Test-FaceSafety.ps1)和新任务编号。

| r9 构造故障 | 首个模拟面部按下至撤销旧输出 | 撤销至手机专用进程就绪 | 就绪时仍未确认释放的设备 |
| --- | ---: | ---: | --- |
| 输出进程被终止 | 5.121 毫秒 | 143.750 毫秒 | 无 |
| 输出进程完全停止处理 | 81.079 毫秒 | 129.807 毫秒 | 无 |
| 键盘提交后不返回 | 80.578 毫秒 | 146.388 毫秒 | 键盘 |
| 鼠标提交后不返回 | 80.344 毫秒 | 134.595 毫秒 | 鼠标 |
| 手柄提交后不返回 | 80.845 毫秒 | 132.900 毫秒 | 手柄 |

时间为本机单次构造观察。第二列包含故障发生前的处理，第三列只计进程就绪，不含等待设备恢复、手机松手或第一次成功操作。五种情况另行核验了两部手机重新控制、W、同一手柄的 X、B 和扳机、独立来源保留、连续两轮鼠标单击与双击拖动、位移无重放及最终清理。另测了键盘和鼠标同时不可用再分批恢复、恢复实例再次崩溃、主动退出以及 60 秒重启判定边界。

**限制**　本轮只证明外部保护与内存设备都仍可运行时的候选行为。模拟设备支持按旧进程贡献清理和可用通知，真实驱动的所有权、失效后能否获取控制及松键确认尚未核验。未连接任何手机或正在运行的 F7，未启动真实输入、模型或摄像头，未访问个人资料和已保存的设置。未部署。首次真实试用仍需独立验证实际设备和交互桌面恢复能力并另行授权。

## 第 13.13 步接收器异常退出和独立保护

**2026-12-30 · [安全候选 r7](C:/rightpad-artifacts/test-results/20261230-face-safety-r7/evidence/check.log)已通过隔离构造验证。** 接收控制进程退出或完全停止处理时，独立保护可以撤销面部许可，模拟设备只移除本轮面部来源。若设备调用本身卡住，先撤销许可并清理其他可用设备，卡住的一路保持「释放未确认」。这时同一设备上的手机更新也会等待。设备返回、旧写入结束且清理核对通过后才记为已释放。实际驱动能否释放仍需单独验证。

### 这次分开了哪些工作

1. [接收控制与保护进程](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectionProcess.cs)分别在两个独立的测试子进程中运行。接收控制进程处理构造动作和原有许可检查。模拟崩溃仅结束测试创建并验证归属的专用作业。模拟卡死时让该进程的应用循环停止接收、计时、确认和清理，故障期间仍核验进程存活。
2. [独立保护](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectionProtocol.cs)核验私有管道对端、进程身份、创建时间、路径和会话，持有该接收进程的句柄。它只核对本轮序号、证据时间、写入前申请和返回后的确认，不能指定按键。写入等待最多 60 毫秒，正常进展期限从原证据到达算 80 毫秒，均受原有最长 100 毫秒证据期限约束。普通心跳、迟到的完成消息、重复证据和其他轮次不能续期。这些是候选判定阈值，调度与实际松键仍需时间。
3. [模拟输出进程](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectedOutput.cs)由本次检查主进程承担。它保留两部手机的会话处理、键鼠持有记录和同一只内存 Xbox 360 手柄的合并状态。控制进程退出不会销毁这些记录。独立保护断开时立即撤销，保护也停止处理时本地计时兜底，期限不超过原证据期限。写入前在设备锁内再核对许可。撤销后分设备清理，手柄恢复时按手机最新状态合并。旧工作未收尾时禁止重开，收尾后需明确新启动。旧消息无法替新一轮按键或松键。

### 隔离验证记录

[原入口](../tools/Test-FaceSafety.ps1)只在新任务目录编译候选和生成模拟适配，未替换 r8 或 r22。[r7 构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r7/evidence/build.log)零警告、零错误，4,550 次断言通过，含 4,201 次既有回归和 349 次新增检查。[文件清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r7/manifest.json)183 项逐一复核。下表为[进程故障检查](../windows/Rightpad.Face.SafetyCheck/Protection/ProtectionChecks.cs)的单次实测，统一从最后一份构造动作证据到达计时，设备可响应。时间包含故障注入前的通信和提交，不代表硬件性能或最坏上限。

| 构造情形 | 撤销面部许可 | 内存设备移除面部状态 |
| --- | ---: | ---: |
| 接收控制进程突然退出 | 10.779 毫秒 | 10.811 毫秒 |
| 接收控制进程停止处理 | 80.914 毫秒 | 80.948 毫秒 |
| 独立保护进程突然退出 | 7.610 毫秒 | 7.630 毫秒 |
| 接收控制和保护同时停止处理 | 95.268 毫秒 | 95.294 毫秒 |

- [阻塞测试](../windows/Rightpad.Face.SafetyCheck/Protection/BlockedDeviceChecks.cs)覆盖手柄按下提交前、已经写入但未返回、松开时卡住、键盘和鼠标写入后卡住，以及手柄卡住时接收控制进程退出。六种情形均检查到「释放未确认」，超过原证据期限仍不报成功。解除阻塞后核验最终松键，未补发已撤销的按下。手柄阻塞期间手机左键单击、双击拖动和移动可用。手柄恢复后排队的手机新状态生效，不再夹带已撤销的面部按键。
- 覆盖手机持有的 W、左键和手柄按键、扳机底值保留、两部手机重新按下和松开、错误创建时间拒绝及同一设备重新开始后拒绝旧消息。构造空白窗的单次字母按键在接收控制停顿期间只出现一对按下和松开，实测 25.492 毫秒。原有 M 长按 10 秒的回归仍通过。
- [r4 初测](C:/rightpad-artifacts/test-results/20261230-face-safety-r4/evidence/check.log)写入卡住时本地保护先触发，无法证明独立保护及时接管。改用进程退出通知、管道到达和独立计时唤醒。[r5 复测](C:/rightpad-artifacts/test-results/20261230-face-safety-r5/evidence/check.log)暴露阻塞等待影响手机左键单击计时。把可能阻塞的写入和分设备清理移出公共线程池，计时回调不等待被占用的设备锁。[r6 通过](C:/rightpad-artifacts/test-results/20261230-face-safety-r6/evidence/check.log)后，r7 加入收尾期间禁止重开、旧消息隔离、叠加故障和实际松键计时。

**适用范围**　本轮没有读取个人资料、动作设置或手机绑定，没有打开相机、运行模型、使用真实设备或连接日常 F7。三个进程的分工仅在隔离工程内实现，依赖模拟输出进程仍然可运行。整台机器、输出进程本身失效或真实驱动永久不返回时的释放与控制恢复没有得到证明。首次真实试用仍按下方方案单独授权，真实桌面、手机控制及恢复路径需另行核验。

## 第 13.12 步异常释放和长按 Mode 停用面部

**2026-12-30 · [安全候选 r3](C:/rightpad-artifacts/test-results/20261230-face-safety-r3/evidence/check.log)仅完成隔离构造验证。** 本人选择右手手机原有的 Mode（M）键，建议连续长按 10 秒。齿轮、另设手机按钮和电脑悬停区均不合适。未读个人资料、动作设置或手机绑定，未开摄像头、运行模型、接真实按键或接入日常 F7。未安装或改动手机 App。F7 当前没有这个停用功能。

### 如何解除

- 临时失锁由原有动作保护松键，允许在证据充分且自然放松后自动恢复。旧动作不补发。面部进程退出、通信中断或消息不完整时，接收端自行撤销面部输出。停发时沿用从原始画面到达起最长 100 毫秒的证据期限。普通心跳不能延长期限。
- 如仍在误触或持续执行不想要的动作，可连续按住右手 M 10 秒。以接收端收到同一次有效接触及其续报的时间为准，达到阈值后不需要等抬手。数次短按不累加。切换型按键在手指抬起后保持输出的时间也不计入。无需点击电脑左键、切出游戏或等待面部程序响应。接触到达有延迟，实际触发可能略晚于 10 秒。
- 为保留手机原有操作，候选让 M 同时照常执行原绑定。持续开火或攀爬等正常按住达到 10 秒也会停用面部。M 如绑定左键，按住 M 仍可产生手机自己的左键动作。此时解除面部不会替手机松键，M 的按住、切换或抬手提交按原用途处理。这个取舍尚未做真人游戏验收。
- 触发后本次面部输出权限失效。松开 M、恢复定位和旧进程继续发包都不能重新启用。重新开始需 M 已同步并释放，接收端明确建立新的连接和权限。M 控制失效时另行停用面部，包括取消、代次变化、断连或 600 毫秒租约到期。不会等满 10 秒。接收器继续按原有规则处理两部手机。

### 工程实现和验证

[Mode 接触观察](../windows/Rightpad.Receiver/ModeSession.FaceSafety.cs)仅在 `FACE_OUTPUT_CHECK` 下编译，复用接收器对来源、发送轮次、代次、顺序和接触身份的核验。覆盖 type 8、10、12，原有 Android 上报及 ACK 不变。手机接收路径只记录时间和置位停用信号，不在 Mode 锁内等待面部通信、界面或输出清理。[独立监控](../windows/Rightpad.Face.SafetyCheck/GuardedFace.cs)在接收端执行撤销。已经排队的动作在共享输出锁内还会核对许可。锁内拒绝的动作没有提交，仍要清理此前的持有。

[异常清理](../windows/Rightpad.Face.SafetyCheck/SafetyOutput.cs)只撤销本轮的面部来源。键盘保留当前代次和手机持有，鼠标保留其他来源，手柄按手机当前状态重新合并。出现写入结果不明时，在原有即时清理后再对相关输出进行有限重试。持续失败显示为未确认，保留恢复后重试清理的路径。清理成功也不自动解除输出故障隔离。真实驱动若阻塞、设备失效或接收器整进程退出，不能用这些内存结果证明真实按键已松开。

[隔离验证入口](../tools/Test-FaceSafety.ps1)只使用独立任务目录、离线 SDK、固定的 r8 模拟源码与 r20 动作源码。复测用 PowerShell 7 和全新编号。保留 [r1 初测](C:/rightpad-artifacts/test-results/20261230-face-safety-r1/evidence/check.log)，并发场景的构造按下时间早于帧到达 1 微秒，被旧保护拒绝。修正测试时间后 [r2 通过](C:/rightpad-artifacts/test-results/20261230-face-safety-r2/evidence/check.log)。r3 区分提交前撤销和写入结果不明，增加原动作会话贯通验证。[构建](C:/rightpad-artifacts/test-results/20261230-face-safety-r3/evidence/build.log)零警告、零错误。[文件清单](C:/rightpad-artifacts/test-results/20261230-face-safety-r3/manifest.json)178 项已复核。

- 4,201 次断言包含 r8 的 3,042 次回归和 1,159 次新增检查。包含 145 个绑定、两部手机的会话处理、定位丢失与恢复、异常断管和半包、模拟写入前后故障、并发撤销、共同持键、左键单击和双击拖动。人工时钟下 250／500 Hz 的运动轨迹和输出时刻与基线一致。
- [Mode 边界](../windows/Rightpad.Face.SafetyCheck/ModeChecks.cs)覆盖 9.999999 秒和 10 秒、抬手、重新按住、切换、固定区域、开火跟瞄、无效来源及控制失效。[双进程实测](../windows/Rightpad.Face.SafetyCheck/ConcurrentChecks.cs)中，面部测试子进程持续提交有效证据，模拟 M 从按下到面部键松开为 10.022933 秒，越过阈值的续报至松开为 18 微秒。计时使用本机时钟，没有真手机、局域网、硬件或游戏，不代表实时上限或异常发生率。

### 首次真实按键试用方案

**第 13.18 步制定的真实试用方案，尚未授权执行。** 第 13.19 步完成[构造目录演练](#第-1319-步临时候选与独立回滚演练)，第 13.20 步已做[正式 F7 本机备份和两路独立预检](#第-1320-步正式-f7-本机备份与独立无输出预检)，尚未切换。首次面部发键只安排一次，开始前和结束后都用原日常版。本人只需配合必要的实际控制核验、点击一次开始及自然轻闭一次。遇到故障不要求本人点击确认或自行重启。按下列次序准备，任何前置条件不满足就不发键。

1. **先准备独立回退。** 另行取得当次所需的备份、接收器切换、手机核验及真实输入授权。按[运行实例与控制恢复](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)新建本轮恢复包，核对原 F7 整包、DLL、设置、接收器身份、依赖及恢复目标。复用[原有主保护和备用保护](../tools/Rightpad.MTrial/Safety/Guard.ps1)的做法，重新核对当前版本和路径。在真实交互桌面演练失去同伴、超时和恢复包定位，确认两路独立就绪、备用心跳和布防成功。不得复用旧任务、旧布防标记或 12 月 24 日切换前的旧版备份。执行保护不能依赖本人操作、代理会话或待测进程。
2. **先保住手机控制。** F7 尚无长按 M 停面部入口。需另备默认禁止面部出键的临时候选，完成构建、回归和独立保护核验后，才可按项目流程切换。核实实例身份、日常守护、计划退出、两个端口释放及新实例归属，保留 Android 前台，不并开接收器或第二把同名虚拟键盘。先验双手机重连、小米真实移动和普通左键完整按下及松开。面部无输出时确认实际 M 同步、连续长按 10 秒停面部、松开不重启。驱动失效时的清理路径和控制回退条件必须事先明确，不能靠用户补救。
3. **只在专用窗口试一个字母。** 经单独授权后只读核对当时的手机键位、面部动作和当前 TCN 轻闭方案 B。临时选一只眼和一个未占用的普通字母，不改保存值。测试窗口要明确显示真实试用、所选字母、大号开始与停止按钮，不能沿用「仅模拟」提示。核验目标身份、前台、输入桌面、两路保护、键盘准备、无修饰键且目标字母已松开。无游戏，Steam Input 保持开启，面部不发鼠标、手柄、组合键、按住或切换操作。
4. **本人点一次开始，等新的放松判定。** 最长 20 秒，只接受一次新动作。按下调用前开始计时，目标宽度 25 毫秒，设备阻塞可能推迟实际释放。失焦、关闭、换桌面、修饰键、断联、长按 M、手动停止、保护失效或超时立即撤销许可，优先清理本次面部持有。切回不续跑，异常不补按，不全局松键。核对接收器返回、窗口的一对按下和松开、键状态以及保护确认，任一缺失都不算成功。
5. **无论成功、取消还是超时，均结束临时试用并自动恢复原 F7。** 先撤销写入、停止取景并清理本轮按键。若候选失去响应或手机控制失效，独立保护按已验证路径接管，不等待用户确认。核准旧实例退出、设备与端口归属后恢复整包和必要设置，复核 F7 的 DLL、守护、交互桌面、端口与手机会话。用小米真实移动和普通左键完整按下、松开验收，再确认左手可用，方可撤防。单独记录键盘释放证据，恢复鼠标或重启成功不消除「释放未确认」。若按键状态仍不明，保持面部停用，禁止再次试键，优先恢复本人控制。

## 第 13.11 步面部程序与候选接收器联合模拟

**2026-12-30 16:50 · r22 已通过隔离构造验证和短时真人无输出联测。** 本人提前点击「交给助手并关闭」，[取景、定位、面板和模拟接收器](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/scratch/release-ab27159a7fc4443fa5746a06b1a5d86a.log)均正常退出。本轮授权结束，单次包不可重开。未改日常 F7、手机或 Steam Input。

### 联合启动和设置核对

- [独立面板](../windows/Rightpad.Face.JointDesk/LinkedPanel.cs)与[模拟接收器](../windows/Rightpad.Face.JointReceiver/JointReceiver.cs)由[同一启动脚本](../tools/Invoke-FaceJointPair.ps1)分别创建。双方[核验进程](../windows/Rightpad.Face.JointDesk/JointPeer.cs)所在会话、PID、创建时间、任务路径及 EXE 和托管 DLL 哈希。本机管道限制为当前登录会话，核对两端实际进程、协议和本次连接标识。此方式依赖受控启动，不用于发现或附加任意已运行的接收器。
- 面部端只读载入已保存的动作设置，发送已启用的按键、动作方式、单击时长与鼠标保护时长。接收端回传相同内容后才显示面板。识别和动作延时留在面部端。真人界面禁用改绑与保存。接收端按本轮补充授权[只读解析手机绑定](../windows/Rightpad.Face.JointReceiver/BindingsOnly.cs)，在内存里核对自定义绑定与固定操作，不复制或改写设置文件。检查范围是启动时已保存的值，不读取运行中 F7 的状态。
- [只读接收窗口](../windows/Rightpad.Face.JointReceiver/JointWindow.cs)复用引力船坞顶栏和第 13.10 步的重复提示。按键重复可展开查看，不弹窗。键盘、鼠标和单个手柄均为内存模拟。没有手机网络接收、日常接收器控制、真实按键或原生输出桥。保留第 13.8 步的单人 CPU 定位、当前 TCN 轻闭方案 B、原触发保护及取景限时。本人点击「开始识别」后才加载模型并开始取景。

### 验证范围

[隔离脚本](../tools/Test-FaceJointDesk.ps1)按固定清单复用 r21 源码及 r8 模拟通道，在新任务中构建。两端的构造版和限时版共四次构建，均零警告、零错误。[启动身份反例](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/evidence/identity-refusal.log)中，双方在读取设置前拒绝错误创建时间。[构造联测](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/evidence/joined.log)使用插画、构造模型和虚构绑定，覆盖顶栏展开、两处重复、按住及单击、失锁释放、自动复核、人工确认、后台到期和主动交回。模拟按下与松开各两次。另核对回传校验和 32 组异常输入。[构建及构造证据](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/proof.json)及 304 项输入、35 项候选文件在交回后已复核。

真人联测中，面部方案和手机绑定同步核对成功。双眼均产生模拟动作，亮灯与动作逐次对应，接收端计数相符并全部松开。后台有判定，未发生定位中断、人工确认等待或失锁复核。动作对应不代表意图识别准确率。未写出真人图像、个人键位或统计，未训练或改模型。限时从取景准备开始，含暂停和后台。构造联测用缩短的定时器触发后台停止，另用原计时代码校验 120 秒前后各一微秒和两个取景时钟的截止条件。**本轮真人提前交回，未观察到联合版真人满两分钟自动停止。** 第 13.8 步有独立版到时自动停止的真人证据。

本轮没有试用真实按键、真实手柄、双手机同时输入或日常部署。实际硬件异常释放及独立于左键的紧急解除仍需在后续真实输出阶段单独处理。

## 第 13.10 步双手机与面部输入的隔离验证

**2026-12-30，候选 r8 已通过构造验证。** 第 13.9 步只读审查后，本人明确平时会让面部和手机使用不同的键，同时要求接收器提示重复。第 13.10 步授权范围为修改候选工程和隔离模拟。未读取个人资料、个人动作设置或模型，未开摄像头，未连接真实输入设备或运行中的接收器，未改手机、Steam Input 或 F7 部署。

### 如何查看重复按键

[候选顶栏](../windows/Rightpad.Face.OutputCheck/DockNotice.cs)在引力船坞原六页中共用。点「查看」可读到具体按键、左右眼、左右手操作、层和环形菜单方向。重复只提示，允许保存，不弹窗、不抢焦点。草稿和正式值分别计算，写盘失败保留原正式值与保存错误。面部未连接时仅报告双手机的检查范围。[构造界面图](C:/rightpad-artifacts/test-results/20261230-face-output-r8/evidence/dock-fixture.png)中的按键全部是示例。

[检查规则](../windows/Rightpad.Face.OutputCheck/BindingReview.cs)按设备类型与实际按键区分，同名的键盘 A 和 Xbox A 分开。固定输出包括触控板左键、B 的三个动作和开启 FN 后的对应操作。按用途展开 MOVE、M 单键、固定区域、二档打开的环形菜单、开火瞄准、左右环形菜单及可进入的驾驶、攀爬。只在不同层出现的重复另标「按模式复用」。隐藏的旧槽位不参与，未启用的眼睛不占键。此处只判断接收器输出，未解析游戏或 Steam 布局。

### 隔离范围与实现

- 使用 [Test-FaceOutput.ps1](../tools/Test-FaceOutput.ps1) 调用开发入口建立独立任务。复测用新的日期与编号，例如 `powershell.exe -NoProfile -File .\tools\Test-FaceOutput.ps1 -Task 20261230-face-output-r9`，已有任务会拒绝复用。依赖本机项目工具中的 SDK 10.0.404 和 r20 的四份固定源码。构建在任务内复制 Session 并在三个原有统计位置追加只写内存的动作观察，保留原统计、动作判定、连续性和复核代码，未改 r20 或限时版 r21。
- [构造工程](../windows/Rightpad.Face.OutputCheck/Rightpad.Face.OutputCheck.csproj)启用 `RightpadFaceSimulation`，仅把接收器构建为库，跳过原生桥接构建与复制。使用 [内存设备](../windows/Rightpad.Face.OutputCheck/SimulatedDesk.cs) 和实际的键盘来源记录、鼠标按钮合并与手柄状态合并代码。一个合并后的手柄状态，面部没有摇杆轴权限。没有日常 Receiver、Recovery 可执行文件及虚拟 HID 桥。普通构建不启用面部来源或本机管道。
- [面部端](../windows/Rightpad.Face.OutputCheck/FaceSource.cs)取受保护的左右眼动作持有记录，亮灯和诊断历史不驱动输出。[本机管道](../windows/Rightpad.Face.OutputCheck/LocalLink.cs)只连接当前登录会话内自行创建的构造子进程，核对进程、协议及每次连接的标识，按序处理有长度限制的消息。暂停时可报告绑定和草稿，草稿不能启用动作。队列满时放弃该连接。跨进程测试的启动和身份检查仅覆盖受控父子进程，两个独立日常应用的身份验证仍待实现。
- [接收端](../windows/Rightpad.Face.OutputCheck/FaceEndpoint.cs)在本地按模拟输出提交时间安排单击结束。有效期最迟为原始画面到达时间加 100 毫秒，普通心跳不延续动作。失锁、暂停、换绑、全部松开和故障都会撤销面部持有，恢复后必须有新动作。按键写入结果不明时按原来源清理，标记未确认并阻止直接重新启用。此结论限于模拟设备。实际驱动阻塞或共用设备损坏时的行为尚未验证。

### 本机证据

[r8 构建日志](C:/rightpad-artifacts/test-results/20261230-face-output-r8/evidence/build.log)零警告、零错误。[r8 检查日志](C:/rightpad-artifacts/test-results/20261230-face-output-r8/evidence/check.log)记录 3,042 次断言，含逐帧与逐键检查。覆盖 123 个键盘键、5 个鼠标键、17 个 Xbox 控件，双手机会话过期与重复包、同键持有、左右眼组合、按住与切换、延时撤销、失锁自动恢复与人工确认、模拟写入失败、停发和终止面部子进程。原有 M 在构造时钟下对照 250／500 Hz，315／629 次输出的时刻和位移逐项一致。离屏验证连接提示、最小宽度、跨页草稿、保存成功、失败及断开。[文件清单](C:/rightpad-artifacts/test-results/20261230-face-output-r8/manifest.json)共 31 条，已逐项复核。

本轮双进程 144 次构造按下，从判定时钟到内存提交的中位数 0.455 毫秒，P95 为 0.696 毫秒，P99 为 1.164 毫秒，最大 1.823 毫秒。一次 25 毫秒单击实测 25.648 毫秒，停发后独立释放比证据期限晚 0.375 毫秒。数据不含相机采集、模型推理、实际设备和游戏，不承诺系统实时上限。

保留 r1 到 r3 的工程构建问题及 [r4 保存完成时的跨线程刷新错误](C:/rightpad-artifacts/test-results/20261230-face-output-r4/evidence/check.log)。提示刷新已切回 WPF 界面线程，r5 到 r8 逐步扩大验证范围并通过。现阶段仅有构造验收。独立面部界面的真实绑定编辑联动、真人无输出联测、真实按键和日常部署需按各自授权进行。首次真实验证前仍需解决不依赖左键的紧急解除问题，暂不建议开放左键持续按住和切换。

## 第 13.8 步两分钟限时真人无输出体验

**2026-12-30 16:06 · 本人验收通过，独立面部程序的无输出体验收尾。** 本人确认双眼手感可接受，本轮后台使用未感到打断。保留现有判定和保护，后续有具体使用问题再处理。本次验收限于短时真人无输出体验，不涵盖长时间游戏、真人失锁后复核或真实按键输出。

**2026-12-30 · [TimedDesk r21](../windows/Rightpad.Face.TimedDesk/Rightpad.Face.TimedDesk.csproj) 是第 13.7 步的独立限时陪同构建。** 保留 r20 原始工程及证据，复用其双眼判定、自动复核、时长统计和内存动作。普通持续运行入口未改。r21 本机候选只接受[陪同入口](../tools/Start-FaceTimedDesk.ps1)，默认预检不取景。

- [限时适配](../tools/Prepare-FaceTimedDesk.ps1)在请求取景前起算，包含摄像头准备、暂停和后台时间。119.75 秒时识别线程的独立计时器请求正常停止，预留 250 毫秒给退出握手。采集循环及单独的摄像头进程各有 120 秒保护。程序释放动作并停止采集和定位，保留结果页，只有本人主动点击「交给助手并关闭」后才交回汇总。动作会话时间从就绪后开始，可能短于取景限额。
- [离线构建](../tools/Test-FaceTimedDesk.ps1)核对 r20 输入，构造版和本机版均为零警告零错误。[时限边界及原回归](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/evidence/discard.log)、[模拟后台缩时触发同一计时器](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/evidence/verify.log)、[构造停止页](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/evidence/12-timed.png)和 32 组错误返回检查通过。[r21 清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/proof.json) SHA-256 为 `9687C232E2B36890DC16F723B3C6675B2D98099DF558E9B758B9B989645FFF71`。
- **16:04 已收到本人主动交回。** 本人开始识别后按原路径只读加载当前 TCN 轻闭方案 B，原动作设置文件的内容及修改时间前后一致。双眼均有亮灯与模拟单击，逐次同帧对应并全部松开。后台持续有有效判定，本次短时体验没有出现等待确认或失锁。自动复核分支本轮未触发，仍只有构造证据。后台计数包含窗口最小化或失活，不能精确反推最小化时长，也不能证明长时游戏效果。个人统计只留对话。
- 取景自动结束后面板保留至本人交回。[退出回执](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/scratch/release-410118c561f74458bd2cf1a83bdfaccd.log)显示取景与定位进程正常应答，无强制终止，面板退出码 0。未留图、训练、改模型、接键、部署或操作 F7、手机和 Steam Input。本轮已结束，不重开。无需为触发复核刻意制造风险或重复体验。

## 第 13.7 步等待确认时自动复核

**2026-12-30 15:54 · [RecheckDesk r20](../windows/Rightpad.Face.RecheckDesk/Rightpad.Face.RecheckDesk.csproj) 工程及隔离构造验证通过，真人后台连续使用待验收。** 本人希望点击一次「开始识别」后最小化运行，尽量不用切出游戏。第 13.6 步已确定存在失锁后的位置连续性疑点，汇总无法还原具体点位、时刻和原因。本步确认 r17 进入人工等待后仍刷新位置，但不再产生双眼判定，后续可靠证据也没有自动恢复入口。下方的对照是独立构造，不能据此断定上轮一定能自动恢复。

### 允许自动复核的范围

- 沿用单人 CPU 定位、原面板与设置、TCN 轻闭方案 B 的加载和时序判定、左右眼动作参数。识别中失锁立即松开，保留 100 毫秒新鲜度、原快速恢复条件和 500 毫秒重新定位期限。普通启动无固定时限，陪同仍有 5 分钟上限。窗口失活和恢复前台均无权解锁。
- [隔离适配](../tools/Prepare-FaceRecheckDesk.ps1)只向[复核逻辑](../windows/Rightpad.Face.RecheckDesk/Recheck.cs)提供当前帧直接定位的双眼和四个非眼睑辅助点。只有已锁定后短暂丢脸、裁剪失败或过期，随后因位置连续性存疑转入等待，才有机会复核。参考固定在最后一次被锁定会话接纳的直接观测。眼间距比例至少 0.85，眼角偏移不超过较小眼间距的 30%，四点各自移动不超过 20%，相对鼻梁平移的残差分别不超过 4%（辅助点）和 12%（眼角）。这些界限只用于排除不安全的复核，不参与日常闭眼触发。
- 保留确认按钮和本人手动选择权。必须在最后可靠帧起算的 500 毫秒**以内**重获连续 3 帧原位置范围内的直接定位，双眼和四点相对首个匹配帧移动各不超过眼间距的 8%。之后才使用原有单路 CPU 时序模型检查放松。稳定定位须至少 6 帧且跨 200 毫秒，新的连续放松须至少 5 帧且跨 120 毫秒。持续闭眼、双眼阻断、运动或不确定判定清空放松计数。连续稳定定位后可继续等放松，不能借此延长失锁重定位期限。
- 等待时的判定只用于复核。重新锁定会清空旧手势和预测历史、作废旧请求，放行帧不触发，后续需新动作。本人主动确认和自动恢复只结算一次。旧候选漂移、明确跳变、目标变化、定位歧义、支持证据缺失或不一致、复核超时或出现危险帧时不靠等待自动解除。暂停、改绑、全部松开、失联和故障保留原保护。单人定位无法鉴别身份或证明画面没有第二人，仍限本人单独使用。

### 时长和交回

[统计](../windows/Rightpad.Face.RecheckDesk/Coverage.cs)在会话锁内使用同一单调时钟，按相邻状态间的实际时长累计。准备和主动暂停不计入运行时间。普通和陪同模式都在关闭识别后显示三项秒数，重新开始清零。只有陪同模式核对成功且本人主动交回才输出汇总。

| 项目 | 计算范围 |
| --- | --- |
| 有效判定覆盖时间 | 从实际进入动作判定的帧提交时起算，持续到失锁、到期、暂停或停止。新判定更新有效期，每帧最迟到到达后 100 毫秒，定时器迟到不补算。初次定位、重新锁定帧和复核预测都不算。 |
| 等待确认时间 | 从会话首次产生待确认请求算到自动恢复、本人确认、暂停或停止。候选更换不拆分，主动继续识别后的确认也计入。与面板是否重绘无关。 |
| 最长中断时间 | 从失锁或上一帧过期起直到首个新的有效判定。暂停和停止截断未恢复的一段，长时间停留在确认页也计入。初次定位不计入。等待可与中断重叠。 |

[陪同入口](../tools/Start-FaceRecheckDesk.ps1)默认仅离线预检。`RESULT` 时长仍为含暂停的毫秒数。`FLOW` 最后一组依次为运行、有效判定、等待确认、最长中断的微秒数及复核恢复次数。原自动恢复数包含复核成功，原转人工数仍统计进入等待路径的次数，同一事件核对时扣除重合。本人确认、内部请求、界面提示各自计数。没有新增逐帧日志、图像或个人统计文件。

### 第 13.7 步构造记录

[构造用例](../windows/Rightpad.Face.RecheckDesk/RecheckCases.cs)和[同输入对照](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/discard.log)使用插画定位、构造纹理和可控时钟。相同 1.54 秒内先模拟按住、短暂丢脸、返回位置存疑，再持续稳定放松。旧等待分支只在构造版可选。

| 同一段输入 | 有效判定 | 等待确认 | 最长中断 | 结果 |
| --- | ---: | ---: | ---: | --- |
| 保留旧等待 | 0.22 秒 | 1.16 秒 | 1.24 秒 | 截止时仍等待 |
| 开启复核 | 1.20 秒 | 0.16 秒 | 0.26 秒 | 自动恢复一次，无点击、无补发，后续新动作通过 |

- [脱离桌面的面板测试](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/verify.log)以失活事件模拟后台，实际执行插画 CPU 定位、插入一次位置疑点，使用构造模型与受控眼区输入。出现[复核提示](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/11-review.png)后持续闭眼不产生动作或覆盖，重新放松无需点击即可恢复。另测[必须确认](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/11-confirm.png)、旧按钮、主动暂停、交回及[结果显示](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/13-stopped.png)。没有操作真实桌面或最小化真人窗口。
- 通过 500 毫秒边界、闭眼和不确定阻断、迟到帧、顺序与身份标记、失锁重试、暂停、清空、改绑、确认竞态、未恢复即停止等断言。原动作回归、154 帧未改写插画眼区顺序对照、虚拟 8 小时、[面板三轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/cycles.log)及[故障释放](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/fault.log)通过。虚拟时钟不能证明真人使用时长或实际打断频率。
- r18 的统计读取方法与构造截图方法同名，静态隔离检查据此拦截。重命名统计方法，保留检查。[r19](C:/rightpad-artifacts/test-results/20261230-face-portable-r19/evidence/discard.log)发现先过期、再收到迟到结果时复核资格未取消，已补上否决并在 r20 通过全套复测。
- [离线构建](../tools/Test-FaceRecheckDesk.ps1)核对 r17 输入后在独立目录适配。[构造版](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/build-Check.log)和[本机候选](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/build-Local.log)均零警告零错误。[测试进程](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/processes.jsonl)按预期退出，9 次定位进程均正常应答，交回预检拒绝 31 组错误输入。[r20 证据清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/proof.json)含 36 项证据，关联 120 项输入及 23 个候选文件，SHA-256 为 `7813B0BB3E0EF8BF8DA91204C19C46D5FEC11C0074EA117652E62E5778DC50E6`。
- 本步只运行无设备构造版，动作仅内存模拟。本机候选及取景子程序仅编译和静态核对。未查看个人资料、本人设置或模型，未开摄像头、训练、接键、部署、操作 F7、手机或 Steam Input。下次如需短时真人复验，需另获明确授权，严格限时应先按本次允许时长落实自动关停。

## 第 13.6 步持续运行候选真人无输出体验

**2026-12-30 15:41 · 本人已主动交回。双眼有触发，后台有有效判定，最小化后无需人工介入的连续使用目标尚未通过。** 使用第 13.5 步 [ContinuousDesk r17](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/proof.json) 的[陪同入口](../tools/Start-FaceContinuousDesk.ps1)。原程序、参数和清单未改动。预检通过，读取原动作设置，本人开始后只读加载当前 TCN 轻闭方案 B，使用单人 CPU 定位和内存单击。动作设置文件在体验前后内容和修改时间一致。

- 亮灯与内存单击逐次同帧对应，动作全部松开。失锁起点为未返回人脸，位置连续性检查转人工，确认成功，真人没有进入自动恢复成功分支。不能将内部候选请求数当作界面提示次数。具体统计及体验反馈只留对话。
- [恢复会话](../windows/Rightpad.Face.Continuity/Continuity.cs)一旦进入人工等待，定位可继续刷新候选，但停止双眼时序判定，重新取得稳定候选也仍须确认。[动作会话](C:/rightpad-artifacts/builds/windows/20261230-face-portable-r17/DeskSources/Session.cs)在目标未锁定时只做跟踪。后台计数仅代表窗口失活或最小化时进入动作判定的帧，不能换算出等待时长。现有汇总未区分连续性否决的各个分支，无法反推具体触发时刻或将原因归于眨眼、姿势或最小化。未验证普通模式长时间连续使用。
- 本轮约定短时取景，陪同入口仍为原五分钟上限。临近约定终点由执行者仅调用本次窗口的「关闭识别」，执行耗时使实际运行略超约定时间。本人随后点击「交给助手并关闭」。[退出记录](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/scratch/release-e64e256e63ac4887952e738391b79abd.log)核对采集和定位正常应答，无强制终止，面板退出码 0。以后如需严格限时，应在取景端按本次许可时长自动停机，保留结果等待本人交回。
- 未留图、录制、训练、改模型、接键、部署或操作 F7、手机和 Steam Input。本轮已结束，无待交回项目。任何新一轮取景和个人资料访问均需另行授权。

## 第 13.5 步持续运行与减少人工确认

**2026-12-30 15:35 · [ContinuousDesk](../windows/Rightpad.Face.ContinuousDesk/Rightpad.Face.ContinuousDesk.csproj) 工程和隔离构造验证通过。** 本人希望普通使用只点一次「开始识别」，最小化后尽量不用切出游戏。r17 在独立目录中构建，沿用原面板、设置、单人 CPU 定位、TCN 轻闭方案 B 加载路径和双眼时序动作。只执行无设备构造版。本机候选和取景子程序仅编译与静态核对。没有访问本人设置、个人资料或摄像头，没有真人体验、训练、调节触发参数、真实输出、部署或操作 F7、手机及 Steam Input。

### 哪些情况可以自行恢复

第 13.4 步汇总只表明失锁后位置连续性检查转人工，无法还原当时的几何轨迹或判断是否与切窗有关。[新旧对照](../windows/Rightpad.Face.ContinuousDesk/ContinuousChecks.cs)复现了两种能产生这类打断的构造情形。两者均使用同一张程序插画的 CPU 定位结果，在测试中控制点位与时序阶段。移动位置测试使用构造纹理，避免移出插画眼区后失去纹理。未使用个人影像或个人权重。

- **缓慢改变坐姿。** 旧裁剪范围始终受首帧位置限制。人脸缓慢移动后，失锁前后的位置即使彼此接近，重新出现时仍可能越过首帧范围。新[位置参照](../windows/Rightpad.Face.ContinuousDesk/StableReference.cs)只在已锁定且已被会话接纳的历史帧中更新粗略范围。要求连续至少 3 帧、跨度至少 60 毫秒、眼角和四个辅助点相对同一段起点的偏移均不超过较小眼距的 8%。失锁、候选和等待确认的帧不能推动该范围。保留近期位置检查和相对最后可靠位置的严格检查。
- **小幅头动伴随眼角偏移。** 失锁后、重新定位期限内，鼻梁、额头和两侧点都有效、各自位移不超过较小眼距的 15%、与鼻梁移动量之差不超过 4% 时，再检查眼角。眼距比至少 0.85，眼角原始偏移不超过 30%，去除共同移动后的最大差异大于 8% 且不超过 20%，才将这类越界眼区作为不可用帧丢弃。它不送给 TCN，不更新可靠位置，不算稳定或放松证据。没有补图、移动输入眼区或自动点击确认。
- **保护继续生效。** 失效立即松开并清空时序，100 毫秒过期不变。重新锁定仍需通过原位置连续性检查，在最后可靠帧后 500 毫秒内重新取得 3 帧稳定位置，再满足连续放松至少 3 帧且跨度至少 60 毫秒。重新失效不能滚动延长期限。恢复帧不触发，不重放旧动作。明显换位、歧义、超期和主动暂停后的确认仍保留。单人定位不能验证身份，仍限本人单独使用和内存模拟。

### 普通启动与陪同体验

普通启动保持识别停止，点击开始后可最小化，用户仍可手动暂停、关闭识别或退出。[时长和停机保护](../windows/Rightpad.Face.ContinuousDesk/DeskLifetime.cs)及[隔离适配](../tools/Prepare-FaceContinuousDesk.ps1)同时处理面板、识别线程、采集端和子进程。普通启动不再按原 300、360、380 秒的固定时长结束。仅支持可取消的 Tail 2S 联合取景通路持续取景。子进程持续等待有效请求，约 15 秒没有新请求即自行退出。原工作进程归属、桌面、界面心跳、无进展、采集超时和故障释放保护保留。

[陪同启动器](../tools/Start-FaceContinuousDesk.ps1)默认仅做离线预检。明确陪同体验时仍有每轮 5 分钟上限，包含暂停，保留倒计时和本人主动交回。普通打开不交回统计。两种入口均未进行本次真人实测。

### 第 13.5 步构造记录

- [r16 首次验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r16/evidence/discard.log)的两组对照通过，边界断言错误地预期 500 毫秒时总是先报超时。实际此时若目标仍偏离，位置连续性会先否决。分开断言仍偏离和刚刚归位两种情况，均须人工确认。没有改动保护逻辑。
- [r17 完整回归](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/discard.log)中，两组对照均从需要人工确认变为先松开、再自动恢复。已覆盖直接跳变、返回时换位、辅助点缺失或不一致、持续偏移、候选漂移、暂停、超期和更新范围后的明显跳变。原单人双脸插画、确认防闪、手势、绑定及异常释放回归通过。另用未改写的插画眼区做构造模型顺序复算，154 帧阶段和双眼亮灯计数一致。
- 虚拟 8 小时以 20 毫秒间隔向动作会话提交 1,440,000 帧，960 次单击均松开，480 次预置短中断全部自动恢复，无人工请求。独立检查请求失联保护和陪同时限。[面板三轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/cycles.log)覆盖后台模拟、普通运行跨过旧时限、手动关闭与重开。[故障](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/fault.log)覆盖模拟桌面丢失、构造模型被占用、界面阻塞和启动时取消。虚拟时间验证不代表摄像头持续工作了 8 小时，也不能推断真人或游戏中的打断频率。
- [构建脚本](../tools/Test-FaceContinuousDesk.ps1)先核对 r15 源清单，适配只发生在新任务目录，旧 r15 不变。[构造版](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/build-Check.log)及[本机候选](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/build-Local.log)均零警告零错误。[测试进程](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/processes.jsonl)按预期退出，9 次定位进程均正常应答，无强制终止。预检通过，拒绝 22 组错误返回。构造界面见[普通启动](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/01-ready.png)、[持续运行](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/13-continuous.png)、[手动停止](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/13-stopped.png)和[陪同体验](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/09-compact.png)。
- [r17 证据清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/proof.json)含 35 项证据，关联 114 项输入和 23 个候选文件。清单 SHA-256 为 `C87268681D9BB7A27F9BBE3F1BD0090A6EF01956787C2D4D47A2D2B03ED65D55`。本机候选启动、个人设置与模型读取、取景、真实输入及部署均未授权。

## 第 13.4 步独立程序真人无输出体验

**2026-12-30 15:15 · 两轮均由本人主动交回，独立程序的双眼触发、后台有效判定和关闭后新进程重开均已实测。** 本次使用第 13.3 步的 [SingleDesk r15](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/proof.json) 和[陪同入口](../tools/Start-FaceSingleDesk.ps1)。未改代码或重建候选，未重开第 10.11 步单次包。

- 预检和两次启动均通过原清单核对。两次打开均先读原动作设置，由本人点「开始识别」后只读加载当前 TCN 轻闭方案 B，使用 Tail 2S 和单人 CPU 定位。开始前和最后退出后比对动作设置，文件内容及修改时间均未变。未将个人设置、模型编号、个人统计或具体反馈写入工程记录。
- 第一轮双眼均有触发，未记录到后台有效判定。本人点「交给助手并关闭」，[第一轮退出记录](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/scratch/release-8eef3d72bf0e42ed9f35695d04929195.log)于 15:14:03 完成。确认摄像头、定位及面板全部退出后才重新启动。第二轮是新的面板进程和新的采集、定位进程，双眼再次触发，窗口失活或最小化期间有进入动作判定的帧。本人再次交回，[第二轮退出记录](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/scratch/release-1d49de387948489badd7f00a6c60e014.log)于 15:15:15 完成。两轮工作进程均正常应答，无强制结束，面板退出码均为 0。
- 双眼亮灯均在同一帧对应内存单击，全部松开。第二轮失锁后位置连续性检查未通过，按原保护转人工并完成确认。内部候选刷新与可见提示分别计数。真人没有触发自动恢复，自动恢复仍看构造证据。汇总无法确定失锁是否与切换窗口有关，也不能推算本人意图识别准确率、后台持续时长或跨环境表现。
- 仅短时真人无输出体验。未留图、录制、采样、训练、改模型或调参，未接键、部署或操作 F7、手机和 Steam Input。本次授权随第二轮交回结束，无待交回项目。再次启动、读取设置或个人资料、取景及真实输出均需另行授权。

## 第 13.3 步独立程序整合与构造验证

**2026-12-30 14:16 · [SingleDesk](../windows/Rightpad.Face.SingleDesk/Rightpad.Face.SingleDesk.csproj) 的工程开发和隔离构造验证通过。** 仅内存模拟。本轮只运行无设备构造版。本机候选只编译和静态核对，未打开面板、读取本人动作设置、访问个人资料、枚举设备或取景。未接入真实输出、部署或操作 F7、手机和 Steam Input。最近一次真人体验仍是[第 10.11 步](#第-1011-步单人定位真人无输出体验)。新程序的真人手感、环境适应性和实际后台运行尚未验收。

### 启动与操作

- [独立入口](../windows/Rightpad.Face.SingleDesk/Program.cs)沿用单实例限制。本机候选在当前任务的 `candidate\Local` 中可无参数重复打开，依赖本机既有 CPU 运行环境。没有安装或创建快捷方式。每次打开先显示设置，识别停止，双眼均松开。重新开始不依赖已用过的单次包，旧包的领取限制不变。
- [双眼面板](../windows/Rightpad.Face.SingleDesk/Panel.Desk.cs)复用原左右分栏、右侧分页、时间与保护和[第 13.1 步设置文件](../windows/Rightpad.Face.Desk/ActionSettings.cs)。若没有文件，默认左眼 Xbox A、右眼 Xbox B，各单击 25 毫秒。改动绑定先暂停并松开。草稿需保存或撤销，保存成功也不会自行继续。写入失败保留原文件，读取失败可重读，不能用损坏的设置启动。结束一轮后可返回设置处理草稿，退出程序会放弃未保存的修改。
- 仅本机候选点「开始识别」后才核对唯一的 [Tail 2S](../windows/Rightpad.Face.SingleDesk/TailDevice.cs)，只读加载当前 onset 版 TCN 轻闭方案 B，失败即停，不换版。复用第 10.11 步[识别链路](../windows/Rightpad.Face.SingleTrial/Recognition.cs)、单人 CPU 定位、同帧裁剪、[自动恢复和确认保护](../windows/Rightpad.Face.SingleRecovery/SingleRecovery.cs)。保留 100 毫秒过期、500 毫秒重新定位期限、连续稳定和自然放松要求。短暂中断立即松开，恢复后等新动作。明显跳变或超期转人工，旧点击不能确认新目标。只限本人单独使用，无法排除第二人或辨认同位置换人。
- 延续第 13.2 步的后台运行与暂停方式。切窗或最小化可继续，暂停会松开动作并保留取景，继续时对原已锁定目标要求确认。「关闭识别」结束本轮，等工作进程退出后才可「返回设置」重新开始。沿用每轮从准备完成起最长 5 分钟，包含暂停时间。新一轮重建会话，清空动作、历史、待确认请求和计数。
- 普通打开只在窗口内显示本轮结果，不保存统计。另有[助手陪同入口](../tools/Start-FaceSingleDesk.ps1)，默认只预检。陪同期间本人主动点「交给助手并关闭」且退出核对通过才交回本轮汇总。「返回设置」清除上一轮结果，直接关闭或「仅退出」丢弃统计。启动本机候选、读取本人资料、取景及以后接键或部署须另获授权。

### 第 13.3 步构造证据

- [离线构建与验证](../tools/Test-FaceSingleDesk.ps1)按历史清单核对并复用五份非个人编译源文件，保留原时序模型及触发逻辑。构造版只用任务内设置、程序插画、通用 CPU 定位器和标记为 `constructed-only` 的构造权重。界面在未挂接窗口的 WPF 控件上验证。[r14](C:/rightpad-artifacts/test-results/20261230-face-portable-r14/evidence/discard.log) 因插画旋转对照目录缺失而中断。[构造检查](../windows/Rightpad.Face.SingleDesk/Checks.cs)改为单独创建该目录，r15 从头复测通过。
- r15 [构造版](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/build-Check.log)和[本机候选](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/build-Local.log)均零警告零错误。[进程清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/processes.jsonl)包括错误入口拒绝、互斥、两次独立进程及各项回归，均按预期退出。9 次构造定位进程均确认退出，无强制终止。预检通过构造汇总往返和多轮关闭检查，拒绝 22 组异常返回。
- [首次保存](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/first.log)覆盖七种尺寸和同时按住、锁定时退出。[新进程](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/reopen.log)核对保存值和未启动状态，覆盖文件被占用、重试、撤销、禁用、损坏及外部修改。[同一窗口三轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/cycles.log)覆盖运行时编辑、确认中关闭、旧按钮、后台切换、全部松开、模拟到时和草稿回退。[故障注入](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/fault.log)覆盖模拟桌面失效、故意锁住构造模型文件、界面心跳超时、启动中取消。
- [插画及动作回归](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/discard.log)核对 145 种绑定、双眼三种模式、294,912 组时序组合和虚拟时间恢复。四种插画缩图与旋转一致，未改写眼区的 154 帧阶段及双眼亮灯总数与顺序复算一致。[构造动作](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/verify.log)在定位裁剪后注入指定输入和失锁，4 次短中断均松开后自动恢复，无旧动作补发，人工确认期间按钮稳定，旧按下失效。虚拟时长和构造动作不能代替真人长测或游戏体验。
- 构造界面见[默认](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/01-ready.png)、[重开](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/04-reopen.png)、[写入失败](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/05-write-error.png)、[模拟按住](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/10-active.png)、[紧凑确认](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/11-confirm.png)和[结束本轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/13-timeout.png)。[r15 证据清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/proof.json)含 34 项，关联 104 项输入和 23 个候选文件。清单 SHA-256 为 `74DB01C11260B5F748A49D0F3235DD3EDC87A817FD97D9F4F6331CB03E459FF0`。

## 第 10.11 步单人定位真人无输出体验

**2026-12-30 13:27 · 本人主动交回，整体手感可接受。** 此次使用第 9.7 步已保存的 TCN 轻闭方案 B。真人短时体验中左右眼都能触发，亮灯与内存单击逐次对应，未再出现频繁确认。本场没有失锁，自动恢复在构造分支中触发并验证。不能据此推断各种光线下的准确率、误触率或第 13.2 步当晚没有亮灯的唯一原因。具体统计与体验反馈只留在对话。

- [SingleTrial](../windows/Rightpad.Face.SingleTrial/Rightpad.Face.SingleTrial.csproj)沿用第七阶段[紧凑动作面板](../windows/Rightpad.Face.SingleTrial/Panel.Live.cs)，默认两眼均为单击。本次设置仅在内存中，不读取或写入已保存设置。点「开始识别」后才只读打开当前 onset 版 TCN 流，检查类型、用途与版本关系，失败即停止，不回退、不并行加载候选。没有使用 Wide、既往单帧模型、原 TCN 或示范资料。
- [取景与识别](../windows/Rightpad.Face.SingleTrial/Recognition.cs)复用 Tail 2S、单人 CPU VIDEO、同帧裁剪、一个 CPU 推理流与原时序触发。启动稳定后由第 10.10 步 [SingleRecovery](../windows/Rightpad.Face.SingleRecovery/SingleRecovery.cs) 接管。取定位前记录会话版本，失效立即释放，稳定放松后自动恢复，明显换位或长时间失锁保留人工确认。提示常驻不代表点击授权，候选变化会废弃旧点击。单人上限无法排除另一人或识别同位置换人，仅限本人单独使用和内存模拟。
- 分别统计准备后定位请求、空结果与拒绝、已锁目标中断及原因、自动恢复、转人工、候选请求和界面提示次数。独立核对动作阶段、触发、亮灯、模拟动作与释放。主动「交给助手并关闭」才交回本轮汇总，窗口关闭和「仅退出」不交回。识别上限 5 分钟，停机后可交回。未保存真人画面、个人统计或特征。

### 第 10.11 步验证与交回

- [r11](C:/rightpad-artifacts/test-results/20261230-face-portable-r11/evidence/verify.log) 两次构造进程绘制插画时重用了同一文件名，已分开目录。[r12](C:/rightpad-artifacts/test-results/20261230-face-portable-r12/evidence/verify.log) 在切换布局前记录按钮，布局重建后错误报告按钮变化。[构造检查](../windows/Rightpad.Face.SingleTrial/Checks.cs)改为先固定布局再核对同一按钮。两次均未运行真人端。
- [独立构建](../tools/Test-FaceSingleTrial.ps1)核对第 10.10 步的会话、跟踪适配和原单人定位源码。r13 [构造版](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/build-Check.log)与[真人版](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/build-Live.log)均零警告零错误。[插画复核](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/discard.log)用构造模型对未改写的眼区输入顺序复算，154 帧阶段和两侧亮灯计数一致。另在[构造动作验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/verify.log)中注入缺失和不可靠回复，4 次短中断均自动恢复，无旧动作补发，人工确认期间候选暂失不重建按钮，旧按下无效。验证按住、单击、暂停、继续、后台、故障、交回和丢弃。构造界面见[默认](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/01-ready.png)、[识别](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/03-active.png)、[确认](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/04-confirm.png)和[结果](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/06-result.png)。
- [启动器](../tools/Start-FaceSingleTrial.ps1)默认仅预检，已核对构造回传并拒绝 19 项异常返回。[r13](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/proof.json) 13:26:28 领取，13:27:15 完成交回。[取景、定位与面板](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/release.log)均正常退出。复核 17 项构造证据、96 项输入和 23 个候选文件，单次包已用完。没有重新采样、训练、改模型、改参数或触发保护、接键、部署或操作 F7、手机及 Steam Input。

## 第 10.10 步单人定位与自动恢复

**2026-12-30 · 独立工程和构造验证通过，尚未接入真人端。** 第 10.9 步的同帧结果支持恢复单人定位。本次只在 [SingleRecovery](../windows/Rightpad.Face.SingleRecovery/Rightpad.Face.SingleRecovery.csproj) 中集成。旧真人包、已启用的 TCN 轻闭方案 B、原 TCN、单帧旧 B 均保持原状。无摄像头、个人资料库、个人推理、训练或真实按键入口。

### 单人定位的恢复条件

- [独立构建](../tools/Test-FaceSingleRecovery.ps1)核对历史定位源码哈希 `C0707DD1`，保持通用 CPU、VIDEO、`num_faces=1`，验证副本只禁用真人入口。第 10.7 步的恢复会话副本哈希 `C66B2D10` 一致。未修改原 [时序判定](../windows/Rightpad.Face.Tcn/State.cs)、[动作触发](../windows/Rightpad.Face.TcnActions/TemporalActions.cs)、[自动恢复](../windows/Rightpad.Face.Continuity/Continuity.cs)和[眼区保护](../windows/Rightpad.Face.Blink/BlinkGuard.cs)。
- [SingleRecovery](../windows/Rightpad.Face.SingleRecovery/SingleRecovery.cs)用同一个会话启用连续性检查、绑定 BlinkGuard 和 Tracking。首个失效即清空动作并中断时序。没有新帧时仍按 100 毫秒过期松开。从最后可靠位置起，必须在 500 毫秒内重新取得 3 帧稳定位置，并连续自然放松至少 3 帧、首尾不少于 60 毫秒才可自动恢复。再次失效会清除已积累的证据，不可滚动延长重新定位期限。恢复帧不触发动作、旧动作不补发。没有接入 10.7 的四次中断停止规则。
- 单人只限制返回数量，无法排除其他人或证明身份。为防止没有空帧的直接跳转，锁定期间依次通过原粗略范围与眼区异常检查后，在写入近期位置前也核对原 `Position.Continuous`。两侧外眼角位移不得超过较小间距的 20%，间距比不得低于 0.85。明显跳变时立即松开并转人工，不送入阶段判定。原规则允许暂弃的孤立眼角异常仍走失效与恢复路径。两人位置接近或原位换人无法仅凭位置可靠识别。当前限本人单独使用、内存模拟。
- 确认提示沿用第 10.6 步的显示和点击分离原则。一个人工等待期间候选暂失仍保持提示，候选变化立即作废旧按下和在途点击。只有当前候选的有效点击才可由后续新鲜画面完成确认。暂停、设备故障与关闭优先。本轮测试提示状态和点击逻辑，未改动或启动现有面板。

### 第 10.10 步验证记录

- [r21 初验](C:/rightpad-artifacts/test-results/20261230-face-continuity-r21/evidence/offline.log)通过后，补上暂停或旧屏障帧不进入裁剪的检查，以及两张插画入画和设备故障测试。以 [r22 构建](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/evidence/build.log)及[最终验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/evidence/offline.log)为准，零警告零错误。仅启动独立构造程序和一个通用 CPU 定位进程，已正常退出。
- [插画验证](../windows/Rightpad.Face.SingleRecovery/Illustrated.cs)使用真实定位回复、对应的 UHD 构造像素和原裁剪，时序阶段由构造输入提供。88 帧中 4 次空画面，4 次立即松开、4 次自动恢复、0 次确认。随后另用左右分开的两张人脸插画，单人设置每帧只返回一张，8 帧因明显位置跳变被拒绝，原位置回来仍需人工确认。这不是多人检测或身份识别。
- [独立接入检查](../windows/Rightpad.Face.SingleRecovery/SingleChecks.cs)复核单击、按住、切换，失效后无补发，直接跳变、失锁后换位、眼角局部异常、暂停和设备故障。65 个候选请求只产生一次提示，跨候选按下、过期和失效期间的点击无效。另复核 99,999／100,000、499,999／500,000 和 59,999／60,000 微秒边界。继承原动作、时序一致性和异常竞争回归。原恢复和眼区保护的两组虚拟 30 分钟回归各 90,000 帧，各 1,800 次中断均松开并自动恢复。虚拟时钟不代表真人长测。
- [清单](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/proof.json)、53 项输入、6 个候选文件和[进程记录](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/evidence/processes.jsonl)均已核对。建议下一步另获授权后才在原紧凑双眼面板中使用已保存的 TCN 轻闭方案 B 做短时真人无输出体验，不必重训 Wide。

## 第 10.9 步真人定位专项对照

**2026-12-30。** [独立面板](../windows/Rightpad.Face.LocatorPair/Panel.cs)由本人点「开始对照」后才打开 Tail 2S，准备好开始计时。先自然看屏幕 10 秒，再左右眼交替各两次。每次提示 3.5 秒，随后放松 1.5 秒。提示为操作时段，不能逐帧标定本人何时眨眼。自然眨眼期间不要求刻意动作。没有目标确认、识别灯或任何按键。定位失效继续计数，保留提前结束、仅退出、桌面异常与超时退出。取景和定位退出后由本人点「交给助手并关闭」，仅退出不交回。

- [取景](../windows/Rightpad.Face.LocatorPair/Session.cs)复用原封装、UHD 槽位、时间校验、缩小与旋转。[同帧对照](../tools/Rightpad.Face.LocatorPair/detect.py)只用一个通用 CPU 定位进程，同一套通用权重分别保持单人和双人两份 VIDEO 跟踪状态。每帧使用完全相同的图像和视频时间戳串行定位，奇偶帧对调计算顺序。没有个人资料、个人模型、TCN 推理、训练或输出依赖。
- [回复校验](../windows/Rightpad.Face.LocatorPair/PairCall.cs)检查票据、图像摘要、先后时间、上限和真实候选数。图像只在处理时暂存于内存，未保存帧或特征。[自动统计](../windows/Rightpad.Face.LocatorPair/Measure.cs)按取景时间归入提示段，分别统计原始眼角可用、空结果、多人、单脸不合格、连续失效段、位置超界、过期和耗时。过期回复只作对照记录。连续失效段以本段首次无可用位置起算，与原会话失锁次数不同。仅有汇总随主动交回传给助手。个人统计和具体判读只留对话。

### 第 10.9 步验证与交回

- [r18 首次构建](C:/rightpad-artifacts/test-results/20261230-face-continuity-r18/evidence/build-Check.log)发现共享 FrameBridge 仍需要单结果方法签名。仅在独立副本中提供拒绝旧调用的入口，双结果握手与旧协议分离。[r19](C:/rightpad-artifacts/test-results/20261230-face-continuity-r19/evidence/offline.log)实钟 30 秒跑完 1,240 对构造画面。调整结果页换行，增加专门的四段中断检查。r19 未启动真人程序，不复用。
- [构造脚本](../tools/Test-FaceLocatorPair.ps1)分离构造版和真人版。r20 [构造版](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/build-Check.log)与[真人版](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/build-Live.log)零警告零错误。[构造验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/offline.log)覆盖时序、同帧校验与错误回复拒绝、两张脸、主动结束和清理。实钟 30 秒共九个提示段、1,158 对插画画面，注入四段空画面仍完整结束。构造界面见[开始](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/01-ready.png)、[正常眨眼](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/02-natural.png)、[轻闭右眼](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/04-right.png)、[结果](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/06-result.png)。[启动器](../tools/Start-FaceLocatorPair.ps1)默认只预检，两种主动交回、两种丢弃和 14 个异常返回检查通过。
- 本次获准使用的 [r20](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/proof.json) 已用完。13:10:51 领取，已完成本人同帧对照，13:11:46 本人主动交回。[摄像头、定位进程和面板](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/release.log)均正常退出，清单已复核。无个人资料访问、留图、训练、按键、识别参数与触发保护变更、日常版操作或部署。
- 本次真人同帧对照显示单人定位连续性明显优于双人上限。仅凭第 10.8 步插画未能预见这一差异。优先考虑独立无输出工程中的单人定位回归。单人上限无法判定是否另有一张脸，不能直接继承双人模式的唯一候选假设。未修改现有真人识别端，单眼能力与恢复流程尚待另行验证。本次授权已结束。

## 第 10.8 步定位版本回溯与最小对照

**2026-12-30，独立工程与构造验证。** [LocatorStudy](../windows/Rightpad.Face.LocatorStudy/Rightpad.Face.LocatorStudy.csproj) 只包含构造画面和内存会话，未改真人程序。定位、重新确认和提前停止应分别判断。第 10.7 步中断起点为定位器空结果，不能从交回统计还原真人每次丢失的物理原因。

### 实际构建内容

[构建脚本](../tools/Test-FaceLocatorStudy.ps1)按技术清单逐份核对 [11 个历史包](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/history.json)的定位源码。未运行旧包。候选上限为 2 时仍只接受一个有效人脸，两张脸要拒绝。

| 历史版本 | 定位器 | 另有差异 |
| --- | --- | --- |
| 9.8、11、12.2、12.5、12.6、13.2 r67 与 r68、10.3 | 单人，`C0707DD1` | Python 文件相同。12.5、12.6 在接收端另记定位耗时。10.3 已出现需要人工确认的中断 |
| 13.2 r70 诊断版 | 单人，`F78E2489` | 定位完成后附加同一结果的眼睑坐标 |
| 10.5、10.7 | 最多两人，`8DFD07A9` | 与 r70 上述 Python 源码仅相差 `num_faces=1` 改为 `2`。10.5 和 10.7 使用相同恢复会话，10.7 增加眼区检查和提前停止 |

- 另核对第 10.4 步 [r5](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/inputs.json) 和第 10.6 步 [r13](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/inputs.json) 的构造包，均已采用两人上限。11 份构建记录的 FrameBridge、EyeAlignment 和 EyeCrop 输入哈希一致。10.3、10.5、10.7 用同一 PixelKernel。10.3 的 [SameFrame](../windows/Rightpad.Face.LoadStudy/FixtureBoundary.cs) 与后续 [TrackedCrop](../windows/Rightpad.Face.Continuity/Tracking.cs) 对首帧及近期位置沿用同一粗略范围。10.3 [旧失效计数](../windows/Rightpad.Face.TcnActionTrial/Comparison.cs)合并过期、无效帧、缺失和目标丢失，不能当作定位器空结果数。
- [定位器](../tools/Rightpad.Face.Demonstration/locator.py)仅在没有人脸关键点集合时返回状态 0。两张脸、点数或眼角不合格为状态 1。[接收](../windows/Rightpad.Face.Demonstration/Locator.cs)后区分原始缺失、歧义与后续裁剪失败。无脸发生在眼区保护和时序判定之前。未取得当帧位置时不能靠放松识别门槛、修改眼角保护或重训 Wide 补回。

### 同帧构造对照

- [插画序列](../windows/Rightpad.Face.LocatorStudy/Scenes.cs)只使用程序绘制的四种眼态。复用原始缩小和旋转。离线验证副本只接收构造角色，串行启动两个独立的通用 CPU 定位进程，各自从头开始。两次输入的像素哈希、顺序、20 毫秒视频时间步完全一致，传输时间仍用实际时钟。定位配置只改变返回人数上限。记录原始候选数量，能区分返回两张脸、单张眼角无效和未返回人脸。
- [逐帧比较](../windows/Rightpad.Face.LocatorStudy/LocatorStudy.cs)中“可用”表示定位器返回单张脸且原始眼角合格，尚未经过裁剪、时效、会话与动作判定。相邻帧位移和间距比用原 Position.Continuous 另算，不能把每次超界都计为实际失锁。相同输入下两种上限返回的坐标确实不同。例如 41 帧的横向阶跃中单人 4 对、双人 7 对超界，全部 41 帧均有合格眼角。固定正常比例的眨眼对照两种上限均未中断。
- [r14](C:/rightpad-artifacts/test-results/20261230-face-continuity-r14/evidence/offline.log)先单人后双人，510 对。[r15](C:/rightpad-artifacts/test-results/20261230-face-continuity-r15/evidence/offline.log)反序并加入全程睁眼对照，856 对。初始共同的 454 对画面、状态、眼角差异及超界标记一致。r15 极近画面直接切回正中时单人首帧空，后续显式加入空画面分隔，避免跨场景残留影响。[r16](C:/rightpad-artifacts/test-results/20261230-face-continuity-r16/evidence/offline.log)固定横向压缩比例，1,172 对。在两个明显变形的固定条件下，仅改变眼态就可重复出现闭眼时整张脸的关键点均未返回，睁眼恢复。比例依据前次构造边界选择，未拟合本人数据，不能映射到真人头部角度、坐姿、镜头或光线。

### 最终结果与解释范围

[r17 构建](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/build.log)零警告零错误。[逐帧表](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/paired.csv)和[离线记录](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/offline.log)共 1,256 对。以下均为程序插画，包含专门构造的极端情况，不能按占比估算真人可靠性。

| 画面 | 单人上限 | 双人上限 |
| --- | --- | --- |
| 1,176 帧单人插画 | 1,060 帧原始眼角合格 | 1,060 帧原始眼角合格 |
| 固定正常比例，含 4 次闭眼 | 54 帧均合格 | 54 帧均合格 |
| 分别压至原宽的 46% 与 42.4%，位置固定后每组 4 次闭眼 | 32 帧闭眼均未返回人脸，睁眼即恢复定位 | 相同 |
| 两组相同条件始终睁眼 | 均未丢失 | 均未丢失 |
| 12 帧并排两张脸 | 12 帧只报告一张合格脸 | 12 帧均检出两张，触发歧义否决 |
| 68 帧空白 | 全部无脸 | 全部无脸 |

- 单人插画中 1,059 帧两边均合格，各有 1 帧仅一边合格，115 帧均不合格。双人上限下另有 1 帧极端裁边返回两张脸，单人上限同帧眼角也无效。单人、双人定位调用的耗时中位数分别为 4.603、5.652 毫秒，P95 为 5.638、8.240 毫秒。仅计这次 CPU 定位调用。人数上限影响耗时、眼角坐标和多人否决能力，未显示改回单人能消除眨眼时的空结果。
- [会话回放](../windows/Rightpad.Face.LocatorStudy/StopStudy.cs)只把稳定造型的 54 帧原始外眼角或实际空结果送到原恢复会话，合格帧统一给构造放松阶段。跳过眼区裁剪与个人模型。直接复用[第 10.7 步计时器](../windows/Rightpad.Face.WideReview/Retest.cs)。两组变形插画各自均为 4 段无脸，前 3 段自动恢复，第 4 段触发滚动 10 秒内 4 段中断即停。无人工确认。单独让模拟会话继续处理余下放松帧后第 4 段也可恢复。正常比例和全程睁眼对照都没有中断。另注入 4 次单帧失效，原人工确认流程不点击就一直等待。自动恢复后可重新锁定，后续失效会成为新一段。提前停止只说明频率达到限制，不能判定真人最后一次恢复失败或成功。
- 保留多人否决与即时释放。下一步若另获授权，先用短时、无动作的通用 CPU 定位比较本人当前环境下的空结果，再决定是否改定位。无需为定位检查加载或重训个人模型。[进程记录](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/processes.jsonl)和[清单](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/proof.json)已复核。没有取景、访问个人资料、训练、接键、修改 TCN 识别与触发保护或部署。

## 第 10.7 步 Wide 真人连续性复验

**2026-12-30 12:47，本人已交回并正常退出，连续性未通过，右眼专项未进入。** 本人确认当时正常看屏幕，已经自然眨过眼。现场中断起点均为定位器未返回人脸。出现了自动恢复，没有进入人工确认，频繁中断触发提前停止。不能从这轮短体验判断每次中断是否由眨眼直接引起，也不能据此评价右眼轻闭。个人统计和具体分析仅留对话。

### 接入与流程

- [WideReview](../windows/Rightpad.Face.WideReview/Rightpad.Face.WideReview.csproj) 继续使用原 [Wide 离线重建](../windows/Rightpad.Face.WideTrial/Offline.cs)，只读第 9.1 步的同一场材料。前两轮用于唯一临时候选，第三轮独立复核。RTX 4080 SUPER 训练进程退出后在 CPU 复核，材料缓冲释放后打开面板。本人点「开始识别」才取景。CPU 实时定位和单一时序模型，双眼动作只在内存中模拟，沿用默认单击。
- [取景端](../windows/Rightpad.Face.WideReview/Recognition.cs) 给同一会话的裁剪器显式绑定 [BlinkGuard](../windows/Rightpad.Face.Blink/BlinkGuard.cs)。实际使用的 Tracking.cs 与第 10.6 步 r13 构建副本逐字节一致。唯一候选、多人否决、失效释放、恢复时限、稳定与放松要求、原 TCN 及触发保护均保留。无脸在进入眼区检查之前就已拒绝，不能用旧位置或空图继续推理。第 10.5 步的持续提示和跨候选点击作废保留。
- [面板](../windows/Rightpad.Face.WideReview/Panel.Wide.cs)先提示自然看屏幕、正常眨眼。前台累计有效 10 秒且最后连续稳定 2 秒，才开始右眼、放松、左眼、放松两轮，然后可自由试灯。提示只分段统计，不提供识别真值。[流程计时](../windows/Rightpad.Face.WideReview/Retest.cs)在滚动 10 秒内达到 4 段失锁或 2 次转人工、连续等恢复 4 秒、开场前台计时 20 秒仍未稳定时提前结束。准备阶段实际收到画面后 8 秒仍不能稳定起步也会结束。主动暂停不会推进开场或产生频繁失锁计数。上述条件只控制提示和停止，不改变识别参数。
- [统计](../windows/Rightpad.Face.WideReview/Trace.cs)区分从取景准备起的原始定位结果、可信辅助点、眼角异常暂弃、已锁目标中断、自动恢复、观察帧、确认请求、显示和实际确认、有效动作帧与各提示时段。一次中断可能有多个失败帧。达到提前停止条件会先释放动作和取景资源，结果面板仍等本人选择「交给助手并关闭」。仅退出丢弃结果。没有进入的专项不能计为漏识。未留图、未新增示范、未读写个人模型或动作设置。

### 验证与证据

- [r7 工程快照](C:/rightpad-artifacts/test-results/20261230-face-portable-r7/evidence/r6-sources)保留第 10.6 步复核过的防闪烁源码。[r8 构造检查](C:/rightpad-artifacts/test-results/20261230-face-portable-r8/evidence/verify.log)遇到一次自动恢复，旧的全程零中断假设未满足。现按真实会话版本切开顺序复核，逐帧比较全部有效输入的判定和两侧亮灯，另要求连续段、每次重置、失效和恢复计数相符。r9 在[构造运行前](C:/rightpad-artifacts/test-results/20261230-face-portable-r9/evidence/processes.jsonl)遇显卡忙保护。构造端只在原条件下短时重查，未提高使用上限。
- [r10 构造版](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/build-Check.log)及[真人版](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/build-Live.log)构建均零警告零错误。[构造验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/verify.log)包括 3,456 帧、64 种条件、一次主动注入失效、1,623 帧独立复核、连续 1,467 帧、另行验证等待超时与主动交回。启动前通过 8 组有效、23 组无效返回序列。构造截图包括[自然眨眼](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/03-running.png)、[右眼提示](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/07-right.png)与[提前停止](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/09-early.png)。
- [验证清单](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/proof.json)、输入和候选文件均已复核。[训练、摄像头、定位和面板退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/release.log)正常。单次包已使用，不得重开。临时 Wide 已释放，个人启用版仍为第 9.7 步轻闭方案 B。后续若另行获准，优先单独排查定位器未返回人脸的原因，避免为了检查定位反复重训 Wide。

## 第 10.6 步眨眼定位与识别连续性

**2026-12-30，独立构造端通过，尚未接真人端。** 本人反馈眨眼时会反复出现「确认当前目标」。第 10.5 步的防闪烁修正保留。本步处理的是短暂失效前后，个别眼角坐标跳动造成整段恢复失去资格的问题。原真人汇总未记录逐帧坐标，无法据此断定当时每次丢脸的物理原因或具体是哪条几何判断失败。

### 恢复条件

- [独立工程](../windows/Rightpad.Face.Blink/Rightpad.Face.Blink.csproj)复用第 10.4 步的会话、时序阶段和动作逻辑。[构建脚本](../tools/Test-FaceBlink.ps1)只在隔离副本的 `TrackedCrop` 中接入 [BlinkGuard](../windows/Rightpad.Face.Blink/BlinkGuard.cs)。接入点在既有票据、唯一候选、眼区有效性及明显跳变检查之后、写入近期位置之前。[双路构造对照](../windows/Rightpad.Face.Blink/BlinkStream.cs)用同一份 CPU 定位回复，修复组显式设置 `Guard = new BlinkGuard(S)` 并绑定到正在使用的会话，对照组不设置。以后若获准接入真人端要显式绑定，旧体验包不含此修正。
- 只有会话实际锁定的那一帧可成为参照。检查眼角和最后锁定位置、相邻候选是否连续。原检查通过就继续原流程。若眼角不连续，只有同一定位器的鼻梁、额头、左右两侧四点均有效，且相对参照的移动均不超过较小外眼角间距的 8%，才考虑丢弃异常眼区。眼角位移超过该间距的 30% 或两次间距比低于 0.75 不享受此处理。这些范围只用于判断能否暂时丢弃可疑帧，不能用来放行识别。无可靠辅助点、头部不一致或明显跳变均沿原保护处理。不能用几何连续性证明身份。
- 眼区可疑时按裁剪失效处理，清空该帧的输入，立即松开，清除时序与放松证据，不更新可靠位置，不送入 TCN。空画面仍按未定位到人脸处理。没有补图、外推、复用上一帧眼睛或增加第二个定位模型。只在新画面重新通过原位置检查（20% 位移及 0.85 间距比）、500 毫秒内重新稳定 3 帧，并连续自然放松至少 3 次且首尾不少于 60 毫秒后自动恢复。旧动作不重放。反复失效不得延长期限。多目标、换人风险、无效帧序、主动暂停、超时、故障和关闭保留原有保护。
- 分别计数失锁前异常、重新出现时异常、相邻位置不连续、缺少可靠辅助点、头部位置变化和大幅偏移。只保留当前参照及待核对的几何量，关闭时清空。不留人脸或眼部图像。后续若另行获准真人复验，宜先短时自然看屏幕、眨眼，单独核对未定位、眼区暂弃、转人工原因、实际提示和自动恢复，连续性可用后再安排右眼专项。不能以构造结果替代真人验收。

### 独立验证记录

- r6 [构造画面写入类型编译失败](C:/rightpad-artifacts/test-results/20261230-face-continuity-r6/evidence/build.log)，显式使用可写跨度后修正。[r7](C:/rightpad-artifacts/test-results/20261230-face-continuity-r7/evidence/offline.log) 同一组 294 帧的连续视频与逐帧定位都没有丢脸。[r8](C:/rightpad-artifacts/test-results/20261230-face-continuity-r8/evidence/offline.log) 侧光、眼镜、倾斜和 [r9](C:/rightpad-artifacts/test-results/20261230-face-continuity-r9/evidence/offline.log) 低对比度构造未显示统一提亮的必要性，保留原输入与定位器。[r10](C:/rightpad-artifacts/test-results/20261230-face-continuity-r10/evidence/offline.log) 极近且裁掉部分脸时出现歧义，保留否决。普通插画未自然复现上次真人丢脸，故另做可重复故障注入。
- [r11](C:/rightpad-artifacts/test-results/20261230-face-continuity-r11/evidence/offline.log) 通过构造时序，[r12](C:/rightpad-artifacts/test-results/20261230-face-continuity-r12/evidence/offline.log) 加入真实通用 CPU 定位、裁剪与新旧同帧对照。最终 [r13 构建](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/build.log) 零警告零错误，[离线验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/offline.log) 通过。210 帧程序插画含自然睁眼、双眼闭合和单眼动作，均返回单一可用候选和辅助点，各场景内未见眼角连续性超界。另在空画面后人为扰动返回帧的眼角，原组需要人工确认，修复组立即松开、在放松后自动恢复，另 40 帧有效裁剪逐项一致。时序阶段由构造输入提供，无个人 TCN 推理。
- [时序与安全对照](../windows/Rightpad.Face.Blink/BlinkCases.cs)覆盖辅助点缺失或冲突、前一帧受污染、左右摇摆、过期点击、重复帧、持续偏移、499,999 与 500,000 微秒边界及暂停。新增虚拟 30 分钟共 90,000 帧，1,800 次含眼角偏移的短中断，立即松开和自动恢复各 1,800 次，0 次确认请求，无补发。继承原有动作回归、计时器、多人、设备及关闭竞争检查。[进程记录](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/processes.jsonl)与[清单](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/proof.json)已复核。该时长是虚拟时钟。
- 面板另走 [WideReview 的 NoticeOnly 构造验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r6/evidence/notice.log)。同段 65 个内部请求保持一条持续提示，跨候选的点击无效，新风险可重新提示。[候选存在](C:/rightpad-artifacts/test-results/20261230-face-portable-r6/evidence/01-pending.png)与[候选暂失](C:/rightpad-artifacts/test-results/20261230-face-portable-r6/evidence/02-lost.png)截图一致。没有启动真人面板、取景、读取个人资料、训练、接键或部署。

## 第 10.5 步 Wide 自动恢复与右眼诊断

**2026-12-30。** [独立面板](../windows/Rightpad.Face.WideReview/Panel.Wide.cs)接入第 10.4 步的[恢复会话](../windows/Rightpad.Face.Continuity/Continuity.cs)和[定位适配](../windows/Rightpad.Face.Continuity/Tracking.cs)。构建副本保留定位器两张脸的返回上限，只以单一有效候选工作。使用[第 10.3 步的离线流程](../windows/Rightpad.Face.WideTrial/Offline.cs)重建临时 Wide，训练退出后由单一 CPU 实例复核，再打开双眼动作面板。点「开始识别」才启动定位和取景。最长 5 分钟，沿用内存单击、暂停、松开、关闭和主动交回。「仅退出」不交回。

- [取景](../windows/Rightpad.Face.WideReview/Recognition.cs)与[观察统计](../windows/Rightpad.Face.WideReview/Trace.cs)分开。约 22 秒的 9 段提示以放松开始和结束，左右交替各两次，再自由试灯。失锁、暂停或不在前台时提示不前进。提示不改变判定。仅从已经决定的结果统计眼区变化、判定、保护、亮灯、内存动作及中断。恢复观察帧单列，不能当有效动作帧。没有走到的提示不算漏识，放松时段亮灯也无法单凭提示确定意图。无图像或逐帧个人日志。
- [r3 构造验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/evidence/verify.log)覆盖构造材料、离线训练退出、64 种条件、CPU 重放、短时自动恢复、目标歧义转人工、主动交回和丢弃。1,246 帧插画的裁剪、判定和亮灯与顺序复核一致。构造插画不承担真人准入判断。另验 6 个有效、20 个无效的返回序列。[提示](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/evidence/07-right.png)和[自由试灯](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/evidence/08-free.png)均为构造截图。真人运行使用的是 [r3](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/proof.json)，[四个进程均正常退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/evidence/release.log)，单次包已消耗。本人报告眨眼时「确认当前目标」反复闪烁并打断识别，连续性未验收，右眼专项未完成。
- **中断与界面要分开看。** 失去已锁目标才开始一段中断。转人工后，定位暂失会通过 [Session.Fence](../windows/Rightpad.Face.EyeActions/Session.cs)撤销旧请求，候选重新稳定又生成新请求。原面板按请求有无增删按钮。一次等待可多次生成请求，不能用请求次数代替中断次数、实际显示次数或本人点击次数。位置连续性保护包含多种分支，不能从原汇总确定具体哪一个位置条件失败。
- 交回后已将 [r3 工程源码快照](C:/rightpad-artifacts/test-results/20261230-face-portable-r4/evidence/r3-sources)与原清单逐一核对。[面板显示修正](../windows/Rightpad.Face.WideReview/Panel.Wide.cs)让同一次人工等待保留同一按钮与提示。按下到松开期间请求有变或没有有效候选，点击无效并给出反馈。仍须核对点击后的新鲜同一候选，不能排队确认、绕过人工保护或补发动作。另计连续提示与内部请求。
- [Test-FaceWideReview](../tools/Test-FaceWideReview.ps1) 的 `-NoticeOnly` 仅构建验证端，不训练、不访问个人资料、不开摄像头、不制作真人包。脚本首次解析出错，修正字符串后 [r5 构造检查](C:/rightpad-artifacts/test-results/20261230-face-portable-r5/evidence/notice.log)通过。构造的 65 个请求按原显示规则会切换可见状态 129 次，修正后同段只显示一条，跨候选点击被拒绝，新的危险情况仍可再次提示。[候选稳定](C:/rightpad-artifacts/test-results/20261230-face-portable-r5/evidence/01-pending.png)和[候选暂失](C:/rightpad-artifacts/test-results/20261230-face-portable-r5/evidence/02-lost.png)两张构造截图字节一致。**仅验证了显示修正。** 未修改定位、恢复条件、TCN 或触发保护，未再次真人验证。眨眼后定位为何暂失和位置连续性为何被否决仍待排查。

## 第 10.4 步短暂中断自动恢复

**2026-12-30，独立构造验证完成。** [Continuity](../windows/Rightpad.Face.Continuity/Rightpad.Face.Continuity.csproj) 只构建离线验证端，不含摄像头、个人模型、训练、真实输入或部署入口。第 10.3 步的包已结束，不重开。后续需另行授权才能把恢复机制接入新真人端。

### 原因与诊断

- [原会话](../windows/Rightpad.Face.EyeActions/Session.cs)在失去已锁目标时松开动作，并将重新确认要求保持到确认成功。单个不可靠的眼区或两帧衔接达到 100 毫秒都可能触发。后续即使很快恢复稳定，仍要点「确认当前目标」。[原对照](../windows/Rightpad.Face.TcnActionTrial/Comparison.cs)按每次清空原因累计失效，不区分同一段内连续失效。第 10.3 步只交回合计，无法追溯当时每次具体原因和对应眼别。
- [跟踪适配](../windows/Rightpad.Face.Continuity/Tracking.cs)区分来源不连续、未定位到人脸、眼区裁剪不可靠、定位结果有歧义、位置跳变和过期。[恢复状态](../windows/Rightpad.Face.Continuity/Continuity.cs)按首次从已锁定转为丢失计算中断，分开计失效、自动恢复、转人工原因、确认请求与实际确认。沿用[第 12.4 步](T10_LOAD_STUDY.md#两帧衔接与等待确认)的相邻取得间隔加下一帧处理至提交的帧龄，记录中断边界和最大衔接耗时。只保留内存计数和间隔，不导出坐标或图像。

### 释放与恢复

1. **先释放。** 已锁定时一旦失效立即清空面部持有的单击、按住、切换、延时和触发状态。没有新画面时仍由独立的 100 毫秒计时器负责释放。主线程心跳、无进展、过期、来源顺序和版本隔离不变。预测在锁外进行，旧结果不能进入新一轮。中断前的网络历史在下一次判定前重置，恢复后的首次正式判定再次从空历史开始。
2. **短暂失效。** 从最后一帧已锁定的可信画面取得时算，须在 500 毫秒内重新得到连续 3 帧位置稳定的同一候选，500 毫秒整转人工。不能靠反复失效延长期限。两眼外角相对上次可信位置和相邻候选的移动不超过较小外角间距的 20%，外角间距比不小于 0.85。仍保留原首次及最近位置的范围检查。仅在位置已恢复连续后可继续等自然放松。若期间再次失效，以原始中断起点重新检查。
3. **只观察放松。** 恢复期间只观察时序阶段，不允许触发。至少连续 3 个放松判断，首尾跨度不小于 60 毫秒，任一非放松打断这段证据。稳定与放松可并行累计。达到条件后直接重新锁定，不生成确认请求。原 [TCN 判定及触发保护](../windows/Rightpad.Face.Tcn/State.cs)仍需全新的放松和闭合证据。上述时长仅用于恢复，不增加正常操作确认时间。
4. **有疑问时停住。** 多人、目标变化、异常位移、无效帧序或超时取消自动恢复资格，稳定候选仍需人工确认。主动暂停不会自行恢复，继续后沿用人工确认。新交付帧若只重复了上一张曝光，仍拒绝该帧、立即释放且不累计放松，后续新鲜帧可以重新证明连续性。重复交付编号、时间倒退不享受这个例外。设备故障、心跳中断和关闭优先，不补发或恢复旧动作。
5. **定位边界。** 旧定位器最多返回一张脸，固定的目标编号无法证明是同一人。本验证仅在构建副本将同一个 CPU 定位器的返回上限设为两张，用第二张脸否决恢复。构造分支额外核实双人插画确实检测到两张脸。没有第二套识别模型。位置连续性不等于身份认证，真人定位稳定性和开销另验。

### 构造证据

[Test-FaceContinuity](../tools/Test-FaceContinuity.ps1) 固定第 10.3 步的共享源码，在产物目录单独接入释放和重新锁定两个位置。原工程不动。[场景测试](../windows/Rightpad.Face.Continuity/Scenarios.cs)用构造的七类分数，另以[程序绘制插画](../windows/Rightpad.Face.Continuity/Illustrations.cs)经过 CPU 定位与裁剪。两者均未加载个人模型。

- r1 构造时钟参数类型不符，[编译未过](C:/rightpad-artifacts/test-results/20261230-face-continuity-r1/evidence/build.log)。r2 [对照组误走新入口](C:/rightpad-artifacts/test-results/20261230-face-continuity-r2/evidence/offline.log)，已改为原会话直接提交。r3 首轮通过。r4 加入 r52 时间线、实际定时器和竞争检查，r5 新增重复曝光与时钟倒退的区分。
- r5 [构建零警告零错误](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/build.log)，[离线验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/offline.log)通过。相同 23 个失效帧构成 4 段短中断，旧流程 4 次确认，新流程 4 次自动恢复、0 次请求，动作与释放一致。虚拟时钟 30 分钟、90,000 帧，注入 1,800 次可恢复短中断，全部自动恢复，无多余动作。另有 96 次自动恢复与暂停、设备故障、关闭的竞争测试。单人插画、空画面、单人恢复、双人插画、单人返回后等待确认均通过。[进程记录](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/processes.jsonl)和[证据清单](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/proof.json)仅包含工程验证。不要将虚拟时钟当作真人长测。

## 第 10.3 步 Wide 单次面板

[Wide 体验](../windows/Rightpad.Face.WideTrial/Panel.Wide.cs)复用紧凑双栏、分页编辑、目标确认、暂停、恢复、松开和原保护。只绑定本次[重建并复核的临时模型](T10_PERSONAL_MODEL_PLAN.md#第-103-步-wide-临时真人体验)。左右眼默认单击，每次有效触发模拟一次。修改只在本轮生效。未读取或写入独立程序的日常动作配置。

- 点「开始识别」才取景，定位稳定后最长 5 分钟。暂停时摄像头仍开。识别中可直接点「交给助手并关闭」，或先「关闭识别」再查看并选择是否交回。「仅退出」和窗口关闭丢弃结果。交回需先停止、释放全部动作并核对退出。
- 分侧记录触发、模拟动作及释放，另核对收到的时序判定、保护阻止和恢复。零灯也允许交回有效结果。自由试灯没有本人每次动作的真值，不能从灯与动作一致推断未漏识或无误触。
- 构造截图包括[默认](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/01-ready.png)、[紧凑](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/02-compact.png)、[运行](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/03-running.png)、[暂停](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/04-paused.png)、[确认](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/05-confirm.png)与[结果](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/06-result.png)，均不含本人图像与成绩。

## 第 13.2 步独立真人识别诊断

**2026-12-29 23:43 · 本次单独授权的诊断已完成，本人主动交回，真人动作仍待验收。** 此次同日条件有一些变化，具体因素未确定。定位、取景和模型结果分开核查。不要以动作数与灯数相等作为识别成功的证明。未授权再运行、读取本人示范、调参、训练或接键。

### 诊断边界

- [独立入口](../windows/Rightpad.Face.EyeProbe/Program.cs)只在本人点「开始诊断」后通过原可移植库只读打开当前 TCN 轻闭方案 B。沿用原 CPU 库、同一时序流、原动作状态机和保护。没有读取另一个模型、动作设置、个人教学场次，也没有启用真实输出。[诊断面板](../windows/Rightpad.Face.EyeProbe/DiagnosticPanel.cs)只显示提示和计数。九段提示约 22 秒，左右眼各两次，间隔自然放松。提示只用来划分统计时段，不传给模型。失去目标需重新确认。可提前结束，直接退出丢弃统计。
- [取景](../windows/Rightpad.Face.DeskTrial/Recognition.cs)在诊断编译分支中加入旁观统计。每次只对一个来源帧执行一次 CPU 定位。[定位附加字段](../tools/Rightpad.Face.EyeProbe/observe.py)取自该次定位已有的点，附在校验过的原回复后，用于核查眼区边界和相对变化。位置、间距、亮度均不参与推理或触发。保留原目标确认、丢失释放、100 毫秒过期和单击规则。
- [自动核查](../windows/Rightpad.Face.EyeProbe/ProbeTrace.cs)把旋转后取景中的对应眼区与真正送进模型的标准化输入逐眼比较，统计位置、图像相关性、亮度、对比度和剪切情况。仅在内存中以固定分组的有符号和比较眼区纹理变化。放松段跳过开头 700 毫秒，动作段跳过开头 180 毫秒，仅用于图像对照。分段模型计数覆盖整个提示。未分段的准备帧另计。不同窗口的分位数无法证明逐帧因果或另一眼是否同步眯起。
- 同一次推理已经返回图像分支的辅助分数与时序分类。程序分别统计无方向、左右方向、放松分数、原时序分类、原周期拒绝次数、灯及模拟单击。图像分支的辅助分数不直接控制时序判定，也不能当作动作成功概率。未新建识别模型、旧眼睑门槛或自动纠正逻辑。分眼灰度标准化可以抵消均匀亮度偏移，左右眼平均灰度不同本身无法证明具体成因。
- 不留图、原始坐标、逐帧结果或个人诊断文件。只在本人选择「交给助手并关闭」后通过受控进程交回汇总。实际个人统计和具体判读只留在对话中。

### 诊断验证与现场

- [Test-FaceEyeProbe](../tools/Test-FaceEyeProbe.ps1)离线编译独立检查版和真人版，核对 [92 项输入](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/inputs.json)和 [23 个程序文件](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/kits.json)，两版均零警告零错误。r70 [构造验证](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/verify.log)运行真实时钟、插画、CPU 定位及生成库，使用未替换的裁剪输入。覆盖九段提示、四段单眼变化、丢失及手动确认、提前结束、仅退出丢弃、错误模型拒绝。核对[启动](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/01-start.png)、[左眼](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/02-left.png)、[右眼](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/03-right.png)、[交回](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/04-result.png)、[手动确认](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/05-confirm.png)五张离屏图。验证日志及截图只来自构造版。
- [启动器](../tools/Start-FaceEyeProbe.ps1)无设备预检核对完整汇总、放弃、空窗退出和九组无效回传。r70 于 23:40:28 领取，23:41:02 本人交回并关闭。摄像头、定位、面板和启动器正常退出，[退出记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/release.log)和桌面 PID 复核通过。单次包已用，不重开。随后 r71 [原 DeskTrial 构造回归](C:/rightpad-artifacts/test-results/20261229-face-portable-r71/evidence/verify.log)通过，未开真人版。两任务的清单、证据和候选文件均已核验。

## 第 13.2 步独立程序真人体验

**2026-12-29 23:31 · 两轮独立程序真人体验已交回，桌面操作已有实测，双眼触发尚未通过。** 详见[现场与复核](#独立程序现场与复核)。不要因亮灯与模拟动作数量相等就通过验收，还需要真实有效的左右眼触发。未接键或部署。

[DeskTrial](../windows/Rightpad.Face.DeskTrial/Rightpad.Face.DeskTrial.csproj) 在单独的 WPF 面板中复用第 13.1 步的动作设置、已认可的双眼布局、原时序动作、独立计时和[亮灯对照](../windows/Rightpad.Face.TcnActionTrial/Comparison.cs)。本步只验证真人识别和内存动作。没有接键、手机、日常接收器或游戏追踪入口。

### 本人操作与运行边界

- [打开面板](../windows/Rightpad.Face.DeskTrial/Program.cs)先读取本机的独立动作设置，缺省双眼单击。点「保存设置」才写入，第 13.1 步的文件格式、校验和原子保存规则不变。编辑生效前暂停和松开。未保存时可以撤销，不能按草稿恢复识别。
- 点「开始识别」才只读打开可移植库当前 TCN。核对轻闭方案 B 的用途、上版引用与教学来源，不自动回退。使用单个 CPU 时序流、原 Tail 2S UHD 60 取景、CPU 定位及同帧裁剪。沿用第 12.6 步的发布通知、缩图、旋转和准备期连续稳定检查。没有保存图像、示范或个人统计，没有重新训练。
- [运行](../windows/Rightpad.Face.DeskTrial/Recognition.cs)和[界面](../windows/Rightpad.Face.DeskTrial/Panel.Live.cs)分开。普通切窗或最小化时继续识别，后台帧只统计窗口失活或最小化期间进入动作判定的帧。「后台运行 4 秒后自动暂停」主动最小化，恢复窗口并暂停。普通暂停立即松开动作，摄像头仍开，暂停期间不定位或推理。已锁定目标的恢复需要本人点击「确认当前目标」，只接受点击后、同一候选且仍在原期限内的新帧。保留 100 毫秒过期、500 毫秒界面心跳和 2.5 秒无进展保护。
- 本次体验每轮有效运行上限 5 分钟，包含暂停时间。「关闭识别」可提前结束，清空持有并等采集和定位退出后显示本轮对照。「返回设置」可在同一进程再次开始。「重开程序」经启动器等旧进程退出后再开新进程，核对设置摘要，不自动取景。重开后可以再体验，也可直接交回前面的结果。此处的重开只适用于本人主动操作的同一场体验。
- [启动器](../tools/Start-FaceDeskTrial.ps1)默认仅预检。真人入口另需本次授权和未用过的验证包。汇总在本场进程内存间传递，只有本人点「交给助手并关闭」并核对退出后才交回。右上角关闭及「仅退出」丢弃待交回统计，保留已保存的动作设置。实际退出日志只记工作进程和面板的退出信息。

### 独立程序现场与复核

- 首轮 r67 于 23:13:13 领取，23:24:35 主动交回。本人保存动作设置，使用当前轻闭方案 B，后台有有效判定，暂停、继续、本人确认和关闭均有记录。[退出记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/release.log)和桌面 PID 复核通过。本人明确试过两眼，触发未通过。原包已用。
- 本人另行同意排查后补验一次。r68 于 23:28:07 领取，23:28:54 主动交回。新进程成功读取已保存的本机设置并再次启动识别，[退出记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r68/evidence/release.log)和桌面 PID 复核通过。双眼动作仍未验收。两个面板都是直接交回，同场「重开并核对设置」的摘要比对仅通过构造验证。本人统计和具体判读只留在对话中。两轮授权均已用完，不重开体验包。
- r68 增加[分阶段计数](../windows/Rightpad.Face.DeskTrial/PhaseCounts.cs)。在构建副本中，原动作周期完成判定并设置灯后增加一个只计数的调用。统计八种时序判定、放松及左右方向最长连续帧、原保护拒绝原因与启动来源。交回前核对分类总帧、灯亮起次数和逐侧动作。没有另开识别模型或调整参数。[构造检查](C:/rightpad-artifacts/test-results/20261229-face-portable-r68/evidence/verify.log)覆盖未判出方向、连续帧不足、保护拒绝和两侧有效单击，四幅插画的缩图和旋转与第十一阶段逐字节一致。预检核对 4 组有效和 15 组无效输入。
- r69 只做追加构造回归，未运行真人版。普通动作构造在裁剪后注入生成库已知编码。新增[直接输入检查](../windows/Rightpad.Face.DeskTrial/Checks.cs)改用四种变化插画，保留实际定位和裁剪结果，逐项对照原裁剪路径，待构造流关闭后再顺序回放。双眼输入均变化，[154 帧判定及两侧亮灯次数](C:/rightpad-artifacts/test-results/20261229-face-portable-r69/evidence/verify.log)与参考路径一致。[构造证据](C:/rightpad-artifacts/test-results/20261229-face-portable-r69/proof.json)和预检通过。构造结果不能用于判断当时真人画面或个人模型的适应性。没有授权新的取景、调参、采样、训练、接键或部署。

### 独立程序构造验证

- [Test-FaceDeskTrial](../tools/Test-FaceDeskTrial.ps1)核对 r35、r59、r63 的来源，在独立构建目录提取原 OnsetModel，面板副本只替换确认回调。共享识别、触发和保护代码不改。构造版只用 r30 生成库和绘制的插画，走实际 UHD 槽、CPU 定位和裁剪，再给构造网络提供已知左右眼信号。真人版不包含插画、信号注入和构造截图入口。
- [r64](C:/rightpad-artifacts/test-results/20261229-face-portable-r64/evidence/build-Check.log) 后台计数方法与 WPF 背景属性重名，已改名。r65、r66 分别因曝光参数名 snapshot 和 Finder 的内存像素校验类型误中截图检查，已改为精确检查构造方法、编码器和测试入口。以上均未运行真人版。
- r67 两版构建均零警告、零错误。核对 [93 项输入](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/inputs.json)、[23 个候选文件](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/kits.json)和 [21 份构造证据](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/proof.json)。[首进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/first.log)覆盖首次保存、左眼按住、后台计数、暂停释放、继续和右眼单击。[新进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/reopen.log)读回设置，核对丢失、拒绝旧确认、改动暂停、同窗关闭再启动和主动交回。[异常验证](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/verify.log)覆盖错模型拒绝、桌面失效、界面停顿和活动中直接退出。构造进程均按预期退出，预检核对两次构造进程回传、4 组有效及 12 组无效输入。
- 复核 9 张离屏图，包括[默认面板](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/01-ready.png)、[暂停](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/04-paused.png)、[紧凑确认](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/05-confirm.png)、[结果和重开](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/06-result.png)、[重载设置](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/07-reopened.png)和[交回](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/08-share.png)。离屏验证模拟了窗口失活通知，实际桌面最小化另看真人体验。

## 第 13.1 步独立桌面程序

**2026-12-29 23:00 · 独立工程与无设备构造验证完成。** [Rightpad.Face.Desk](../windows/Rightpad.Face.Desk/Rightpad.Face.Desk.csproj) 可在退出后重复打开，同一程序只允许运行一个实例。复用原 [Panel](../windows/Rightpad.Face.EyeActions/Panel.xaml)、左右眼卡片、右侧分页、按键目录、时间与保护编辑、[动作会话](../windows/Rightpad.Face.EyeActions/Session.cs)和[时序动作](../windows/Rightpad.Face.TcnActions/TemporalActions.cs)。固定底栏提供开始、暂停、继续、全部松开、关闭模拟和退出。未改动共享面板、模型判定、触发或保护参数。

### 两个无摄像头候选

- [入口](../windows/Rightpad.Face.Desk/Program.cs)按编译选项区分两个版本。两个版本都有独立 EXE，不带摄像头、定位、训练、游戏追踪或真实键鼠手柄输出。打开时只读自身的动作设置，不自动加载模型、开始模拟或恢复上次按住状态。窗口软件渲染。演练和个人识别结果分开。
- `candidate\Verify` 是可重复打开的构造版。独立动作设置存放在本任务的 `scratch\desk`，自动验证仅用 `scratch\verification`。点「加载构造模型」只访问同一任务中复制的 r30 构造资料。选用构造模型时，按钮产生双眼数组，经过单个 CPU 时序流、原动作周期、亮灯和内存按键。未加载时使用构造的七类分数。构造库不含个人资料入口。
- `candidate\Local` 是本机候选，**仅编译和静态核对，未运行**。只有主动点「只读加载轻闭方案 B」才能从本机可移植库打开当前 TCN，通过原 CPU 加载校验，核对 onset 用途、上版引用及教学场次结构。加载失败会提示，禁止自动换版。当前没有取景源，按键演练使用示例分数，绝不将演练当作个人识别结果。未授权运行本机候选、访问本人资料或取景。

### 设置与运行

- [动作设置](../windows/Rightpad.Face.Desk/ActionSettings.cs)在本机候选中使用 `%LOCALAPPDATA%\Rightpad.Face.Desk\actions.json`。这份独立文件不进入个人模型库、迁移工具或 F7。只保存两眼绑定、启用、模式、动作延时、单击时长及共用鼠标保护时长。首次默认左 Xbox A、右 Xbox B，均单击 25 毫秒，额外延时 0。没有持有者、动作历史、识别参数、模型选择或图像。
- [编辑流程](../windows/Rightpad.Face.Desk/Panel.Desk.cs)实际改动前先暂停和松开。时间编辑先「应用」到草稿。点「保存设置」后才允许按新值启动或继续。先校验、写入同目录临时文件、刷盘和回读，再核对先前内容并替换。保存失败保留原文件和草稿，可重试或撤销。设置不可读时禁用启动，提示重新读取。未保存的修改随退出放弃。
- [后台模拟](../windows/Rightpad.Face.Desk/Simulation.cs)的示例信号由独立任务推进。切换窗口和最小化允许继续，锁屏、桌面不可用、心跳中断、输入异常等会停止并松开。保留 100 毫秒过期、500 毫秒心跳、2.5 秒无进展及稳定目标重新确认。暂停清空动作和时序历史，保留已加载模型。关闭模拟卸载模型并可在原窗口再开。退出清空整个会话。构造模拟的 25 毫秒周期仅用于示例，不设定真人采集速率。

### 桌面构造验证

[Test-FaceDesk.ps1](../tools/Test-FaceDesk.ps1)使用新建的 `20261229-face-portable-rN` 任务、离线 SDK 和本地 CPU 依赖。核对 r35、r59 的共享来源，编译 Check 和 Local。只执行构造版 EXE 的离屏检查，不打开可见窗口、不读取个人目录、不影响正在使用的输入。在本机候选上尚未验证桌面交互、实际设置落盘、本人模型加载或真实最小化。

- [r60](C:/rightpad-artifacts/test-results/20261229-face-portable-r60/evidence/reopen.log) 重试时测试仍选中右眼却断言左眼发生变化，已修正测试选眼。[r61](C:/rightpad-artifacts/test-results/20261229-face-portable-r61/evidence/verify.log) 桌面不可用时动作已同步松开，最终释放记录尚未更新。现于异常停止后让原会话完成一次核对。另修正小窗口确认按钮下沿裁切。[r62](C:/rightpad-artifacts/test-results/20261229-face-portable-r62/evidence/verify.log) 回归通过。
- [r63 首进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/first.log) 修改键盘和鼠标绑定、时间及模式并保存，同时有按住和锁定时退出。[另一进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/reopen.log) 读回原设置，启动处于停止状态。核对拒写后原件保留、重试、撤销及双侧停用。
- [r63 综合验证](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/verify.log) 包含九种设置异常、外部改写、错误及缺失模型、单击、按住、切换、改绑、暂停、重确认、四次关闭再开、鼠标保护、后台桌面失效、过期边界、输入停更、异常判定及实钟心跳停顿。[所有进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/processes.jsonl)按预期退出。两版编译均零警告、零错误，复核 55 项输入、20 个程序文件与 [22 份证据](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/proof.json)。
- 离屏核对七种尺寸和十二张构造图。见[默认界面](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/01-ready.png)、[小窗口分页](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/02-keys.png)、[保存前](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/03-draft.png)、[重开](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/04-reopen.png)、[写入失败](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/05-write-error.png)、[恢复确认](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/10-confirm.png)、[双眼混合](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/11-mixed.png)与[异常停止](C:/rightpad-artifacts/test-results/20261229-face-portable-r63/evidence/12-interrupted.png)。

## 短时序识别

**当前决定。** 保留本人已认可的紧凑左右分栏、右侧分页和左键操作。两眼默认都选[单击](#自然轻闭和双眼单击)，一次有效动作只点一次。按住、切换、保持、松开和异常释放都只做内存模拟。旧 r7 示例里的按住和切换仅供回看当时界面。

### 第十一阶段真人无输出体验

**本人已验收通过，第十一阶段收尾。** 保留当前轻闭方案 B、原判定和既有双眼动作界面。默认左右眼各单击一次，25 毫秒，无额外延时。此次结论限于无输出体验，不追加重复测试。切换上锁和解锁已通过构造验证，未单独做真人验收。后续见[第十二阶段验证准备](T10_LOAD_STUDY.md#第十二阶段验证准备)。

**2026-12-29 14:33 · 真人端 r2 已结束。** 本人完成双眼动作模拟，主动交回。单次领取时间 14:32:12。[摄像头、定位和主窗口](C:/rightpad-artifacts/test-results/20261229-face-onsetactions-r2/evidence/release.log)正常退出，采集与定位均应答、无强制结束，退出码均为 0。交回格式、两眼计数平衡与清空核验通过。个人结果与手感仅留在对话，不能从亮灯与按键的对应程度推断本人动作识别率。该包不可再开。

**2026-12-29 · [TcnActionTrial](../windows/Rightpad.Face.TcnActionTrial/Rightpad.Face.TcnActionTrial.csproj) 单次体验。** 本轮已授权只读加载默认目录中已保存的 TCN 轻闭方案 B、打开 Tail 2S、模拟两眼动作和主动交回汇总。原 TCN、旧 B、历史示范、训练和保存均不在本轮范围。未接入真实键鼠、手柄或 F7 输出。

**本次新手机测试例外。** r1 启动时未通过小米在线检查，尚未领取，已由 r2 取代。本人确认正在测试新手机，能够操作电脑，要求暂不考虑小米 14。[真人入口](../windows/Rightpad.Face.TcnActionTrial/Live.cs)仅在本次 r2 单次目录内不依赖接收器快照。普通交互桌面、单次领取、失焦、超时与松开保护仍然有效。共享保护和 F7 均未改。[构造端 r35](C:/rightpad-artifacts/test-results/20261229-face-portable-r35/evidence/verify.log)复测通过。

- [体验窗口](../windows/Rightpad.Face.TcnActionTrial/Panel.Trial.cs)沿用原双栏、分页和固定底栏。核对当前版用途、上版引用和训练来源后才显示首页。点「开始识别」开启取景，双眼稳定后自动开始。保持默认两眼各单击一次，也可临时切换模式。失焦或改绑先暂停、松开，暂停仍在取景。点「关闭识别」或满 5 分钟结束。主动点「交给助手并关闭」才交回数字，「仅关闭」不交回。不会保存图像、逐帧分数或本轮设置。
- [识别流程](../windows/Rightpad.Face.TcnActionTrial/Run.cs)与第 9.8 步共用同帧定位、对齐裁切和当前 TCN 的单实例 CPU 流。复用已通过构造验证的 Cycle、动作层和会话。目标未确认、暂停或过期的画面不参与动作判断。版本变化时清空时序历史，不跨中断续按。普通桌面保护始终生效，接收器快照检查仅本次新手机测试例外。
- [逐次比较](../windows/Rightpad.Face.TcnActionTrial/Comparison.cs)在会话锁内读取新亮灯和已发生的动作。切换解锁计一次，单击到时松开、紧急释放均不另计动作。按左右眼区分同帧匹配、设置延时后匹配、停用、重叠、延时中断、漏动作和额外动作。亮灯与动作一致只能说明衔接，无法判断本人意图或识别误触。
- 回传首组依次为体验毫秒数、已进入判定的帧数、丢失或失效次数、暂停次数（含正常停止时的暂停）。其后左右眼各一组，依次为起亮、同帧匹配、延后匹配、停用、重叠、延时中断、漏动作、额外动作、单击、按住、切换上锁、切换解锁、释放、最长持有毫秒数。最长持有包括所有模式。只在正常结束且本人主动交回时输出。
- [构造验证](../tools/Test-FaceTcnActionTrial.ps1)用已核验的构造模型和生成的双眼数组。r31 修正编译引用，r32 将默认配置断言限定到默认场景，r33 补计混合场景中第五次独立按住。[r34 回归](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/verify.log)通过原版拒绝、左右单击、按住、切换、重确认、清理、主动交回、取消、心跳及连接故障和虚拟 5 分钟。离屏图见[入口](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/01-ready.png)、[左灯](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/02-left.png)、[混合模式](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/06-held.png)、[交回页](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/04-summary.png)。
- [打包](../tools/Build-FaceTcnActionTrial.ps1)与[启动](../tools/Start-FaceTcnActionTrial.ps1)分开。真人端 [r1 构建](C:/rightpad-artifacts/test-results/20261229-face-onsetactions-r1/evidence/compile.log) 0 警告、0 错误，无设备预检通过 3 个合法与 8 个非法回传用例。启动前核对清单和通用 CPU 环境。单次标记建立后不可重开。启动端核实采集、定位按进程应答退出、窗口关闭和计数平衡后才交回汇总。技术证据只记退出情况，个人结果仅留在对话中。

### 第十一阶段构造端

**2026-12-29 · 独立工程和构造验证已完成。** [TcnActions](../windows/Rightpad.Face.TcnActions/Rightpad.Face.TcnActions.csproj)把[当前 TCN 轻闭方案 B 试灯](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯)所用的判定接到第七阶段的内存动作。这一步从构造的七类分数开始，未读本人模型或示范，未取景、训练、实际发键或部署。第 9.8 步的真人试灯只验证识别。下文 OriginalLamp、EyeTrial 等旧 B 对照均已结束。

### 第十一阶段动作整合

- [默认界面](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/13-ready.png)沿用原分栏和右侧分页。默认左眼 Xbox A、右眼 Xbox B，均为单击 25 毫秒、触发延时 0，启动时暂停。只在窗口内保留设置。「开始识别」仅推进构造示例。顶部显示当前亮灯，动作卡片和最近事件显示模拟按键状态。可对照[闭眼仍亮灯，单击已松开](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/14-lit.png)、[左按住与右锁定](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/09-hold.png)和[紧凑目录](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/11-compact.png)。
- [输入与判定](../windows/Rightpad.Face.TcnActions/TemporalActions.cs)直接链接原 [Classifier.Read 和 Cycle](../windows/Rightpad.Face.Tcn/State.cs)。按同一帧的采集时刻推进一次。只有 Start 能发起单击、按住或切换，Light 维持按住，灯灭就松开按住。切换只在下次有效开始时翻转。无旧 B 的 Signals、额外确认帧或阈值改动。
- [动作层](../windows/Rightpad.Face.EyeActions/Actions.cs)复用原有绑定、持有者、单击计时和释放。非零触发延时从连续同侧首帧并行计时，必须先获 Start 且有同侧新鲜亮灯证据才能执行。失去亮灯立即取消等待。单击到时独立松开。同眼新一轮闭合若始于上次单击结束前，即使结果迟到也不补发。另一眼独立。
- [会话](../windows/Rightpad.Face.EyeActions/Session.cs)按原规则隔离旧版本、重复帧和过期结果。首次稳定后才开始积累就绪证据。无可靠的同目标遮挡信号，未开放遮挡宽限。目标丢失或帧龄达到 100 毫秒时清空，重新稳定后需[确认示例目标](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/08-confirm.png)。失焦、暂停、实际改绑、全部松开、关闭与故障均撤回面部贡献，保留两部模拟手机仍持有的同键。

### 整合验证记录

[Test-FaceEyeActions.ps1](../tools/Test-FaceEyeActions.ps1) 用新的 `20261229-face-tcnactions-rN` 任务构建，核对原判定源码哈希、编译清单、依赖、错误参数拒绝和退出。仅使用本机 SDK、空依赖源和构造数据。复查时用新编号，保留已有证据。

- [r1](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r1/evidence/offline.log) 对持续无帧的断言有误。实际在 100 毫秒已撤回，心跳仍在且 2.5 秒无新帧才进入故障。改为分开检查且不重复撤回，[r2](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r2/evidence/offline.log) 通过。之后让离屏虚拟时钟在两次界面刷新间按期处理单击松开。
- [r3](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r3/evidence/offline.log) 新增迟到检查发现，单击设为 200 毫秒，下一次同眼闭合始于 180 毫秒，首帧晚到 30 毫秒，会误补一次单击。现按每眼的上一单击截止时刻与新动作首帧比较，另验恰好到期可单击、另一侧可同时单击。
- r4 [构建](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/build.log) 0 警告、0 错误。[构造回归](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/offline.log)逐帧对照原动作周期。固定左眼起亮后穷举五帧八种阶段，32,768 种后续序列 × 3 种帧间隔 × 3 种动作模式。另测左右连点、快速交替、眨眼否决、恢复、长闭、混合分数、145 键 × 两眼 × 三模式、计时与 128 次并发关闭。7 种窗口尺寸、14 张离屏构造图和真实调度计时均通过。[进程](C:/rightpad-artifacts/test-results/20261229-face-tcnactions-r4/evidence/processes.jsonl)已退出，未打开桌面窗口。
- 第七阶段原模拟工程也以新任务 [EyeActions r12](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r12/evidence/offline.log) 重新构建并通过回归。任务名前缀沿用原工程约定。没有重启任何真人体验包。下一步见[后续实施顺序](T10_PERSONAL_MODEL_PLAN.md#后续实施顺序)。

## 自然睁眼与动作恢复

**2026-12-28 19:22**　本人已确认预览，完成试灯并主动交回。启动脚本核对采集和定位进程均正常应答释放，无强制结束，主程序清空检查与三路汇总校验通过，退出码 0。此轮已结束，勿重开。体验和个人结果仅在对话内判读。相邻证据段可能来自同一次动作，不能用段数代替本人实际尝试次数。

**2026-12-28 19:20**　OriginalLamp r5 已通过构造验证并按本次授权打开一次，普通交互桌面、小米连接只读保护和窗口响应均正常。已领取的包不可再开，后续体验以本人为准。保留原版自由试灯界面，点预览才取景和只读加载旧 B。确认后试灯最多 60 秒，可提前点右下「结束试灯」。只在本人主动点「交给助手并关闭」且程序核验通过后交回汇总。未接键、未训练、未部署，个人结果只在对话分析。

- [预览和同帧识别](../windows/Rightpad.Face.OriginalLamp/FitFrames.cs)沿用旧 B 和 CPU。预览时用原分类为放松或不确定、无动作领先且自然分足够的帧估计[本次自然睁眼参考](../windows/Rightpad.Face.OriginalLamp/NaturalRecovery.cs)。只统计两个分数的直方图，预览中断重置。合格帧至少 5 张、跨度至少 80 毫秒、占预览有效帧至少三分之一才按有界中位数调整。确认时清空直方图，冻结参考，试灯后清除。参考不足时不放宽睁眼判定。预览不预先准备动作，跨越确认的推理结果丢弃。
- [三路对照](../windows/Rightpad.Face.OriginalLamp/SameView.cs)共用同帧一次推理。A 走原版 Signals，E 只把符合本次睁眼参考的不确定帧转为放松，再走独立的 Signals。F 用本次参考加动作恢复，只有 F 显示在双灯上。原版两帧放松仍可恢复，接近参考时要求至少三帧且跨度至少 40 毫秒。另一路要求持续至少四帧且跨度至少 65 毫秒，末帧须有原动作分下降、自然分回升且无动作领先等共同证据。仅方向一致的缓慢过渡允许延至 420 毫秒。保留明确否决、方向冲突、过期及中断保护。
- 重新准备好仍需同侧连续两帧达到旧 B 原动作标准才能亮灯。持续闭眼不靠计时重触发，同侧再次开始距上一段末尾不超过 120 毫秒时拦截，可能挡住极快的主动连点。没有额外校准页，不保存图像、个人参考或逐帧分数。本人意图未知，新增亮灯不直接视为正确触发。

### r5 汇总补充

沿用下方 r3 原版字段。starts 仍指 A，A 和 E 的刷新计数只表示同一刷新时刻可能看到的亮灯。quick 的末列在 r5 对同眼间隔至多 120 毫秒的双亮计数，不限中间是否有原版放松帧。

|字段|说明|
|---|---|
|adapt|预览有效帧、合格帧、是否启用参考、试灯中额外符合睁眼参考的帧数、F 从未准备到准备好的次数、其中按分数相对变化恢复的次数、F 延长过渡后亮灯次数|
|E、F|各 21 项，依次为左右起亮、左右刷新读到、相对 A 同段新增左右、相对 A 同段减少左右，左接左、右接右、左换右、右换左前后都亮的对数，紧邻同眼双亮总对数，以及新增起亮在 A 的 8 类拦截状态，顺序同 blocked。每侧起亮数应等于该侧 A 的起亮数加上新增数再扣除减少数|
|denied|F 至少两帧同侧仍未亮的段数，合计双眼，依次为初始未准备、未恢复、过渡超时、明确否决、方向冲突、定位间断、同侧过近、其他。其和加 F 起亮总数应等于两眼 pairs 总数|

**构造验证**　预检先发现清理语句并入了原版核对片段，已分开。r4 构造检查发现定位中断会清掉 E 此前的累计起亮数，该版未进入真人环节。r5 保留累计数，独立重置动作，补入连续中断回归。[构造记录](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/offline.log)覆盖原判定和三路各 375,000 帧、18,000 步混合时序、预览迟到、恢复、否决、持续闭合、切出与停止、非个人插画和构造 CPU 模型完整一分钟。另核对 AutoFit r3 的 29 项输入、采集程序、168 组原判定序列和 12 个异常汇总，双灯区域与原版构造图一致。可查看[入口](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/01-open.png)、[右亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/05-right.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/06-done.png)。

## 原版自由试灯复现

**2026-12-28 19:12**　本人已确认预览并试灯，主动点击交回后正常关闭。启动端确认采集和定位均按对应进程应答退出、无强制结束，主程序清空检查通过，退出码 0。回传仅在对话内分析。原版个人体验能否复现以本人实际感受为准。包已用完，不重启。

**2026-12-28 19:10**　OriginalLamp r3 已领取并在普通交互桌面打开一次，连接保护和窗口响应核对通过，初始等待本人点预览。启动后进度与本人体验按后续对话确认。该包不可再次启动。[最终构造验证](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/offline.log)通过，包含 375,000 帧观察统计检查、确认边界、失焦及停止保护、非个人插画和构造 CPU 模型实跑整分钟。29 项 r3 输入检查、原采集程序哈希、原版与本版检查 DLL 的 168 组亮灯序列、汇总结构和 7 个异常样例均通过。与 AutoFit r3 的[熄灭](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/03-rest.png)、[左亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/04-left.png)、[右亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/05-right.png)构造截图比较，952 × 287 双灯区域像素一致。其余离屏图为[入口](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/01-open.png)、[构造条纹预览](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/02-preview.png)及[构造结果](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/06-done.png)。

**2026-12-28**　四方案自由操作对照 r6 已由本人主动交回，取景、定位及主程序正常退出。本人指出，早先得到良好反馈的是 AutoFit r3 推荐旧 B 后的自由试灯。仅在动作版分类后接入相同的 Signals 不能复现当时从预览、取景到双灯的整个过程。本人本次授权在[独立工程](../windows/Rightpad.Face.OriginalLamp/Rightpad.Face.OriginalLamp.csproj)恢复试灯流程，构造通过后打开一次。勿重开当晚的 AutoFit 包。个人体验和比较数字只在对话里判读。

- 直接链接原来的 [WPF 布局](../windows/Rightpad.Face.AutoFit/FitWindow.xaml)、[双眼控件](../windows/Rightpad.Face.Binocular/EyeTile.cs)、同帧定位、眼区对齐裁切、CPU 模型和 [Signals](../windows/Rightpad.Face.PersonalFit/Signals.cs)。[接收流程](../windows/Rightpad.Face.OriginalLamp/FitFrames.cs)保留原有预览和取景检查，[试灯会话](../windows/Rightpad.Face.OriginalLamp/FitRun.cs)仅保留试灯分支。未加入动作模拟、训练、保存、重新选型或任何真实按键输出。没有修改原 AutoFit 工程和亮灭逻辑。
- 点「打开摄像头，先预览」才允许单次只读加载原已确认的旧 B 和取景。预览稳定至少 250 毫秒、至少三帧，点「看清了，开始试灯」后以最近位置为参考，重置对齐，清空预览。预览最多 60 秒，确认后另计 60 秒自由试灯。沿用 32 毫秒界面刷新、原判定和超时。只在识别之后做[计数](../windows/Rightpad.Face.OriginalLamp/LampStats.cs)。保留小米连接及交互桌面只读保护。正常结束用右下「结束试灯」或等到时，等摄像头和定位程序释放后可点「交给助手并关闭」。切出、最小化、「停止并清空」、「仅关闭」均不交回。启动程序核实进程退出、两项应答和格式之后才交付。
- 保留原窗口尺寸及双灯位置，首页、隐私说明和结果页针对单次只读用途调整。没有原场景的个人图像和逐帧分数，无法保证当时的光照、注视和定位条件相同。构造一致不代表本人体验已恢复。

### OriginalLamp 汇总字段

|字段|说明|
|---|---|
|lampMs、starts、seen|试灯毫秒数，左右原判定起亮次数，左右至少被界面刷新读到一次的起亮次数。持续亮只记一次，刷新读到不代表本人看见|
|losses|无效帧数，其中超龄帧数，以及当前帧有效但上一帧已过期的间断次数|
|classes|试灯有效帧中放松、不确定、明确否决、左、右的帧数，预览不计|
|unclear|不确定帧中仅无动作分数达到 0.75、仅自然分数达到 0.75、二者均未达且无动作最高或并列、左最高、右最高。第六项为两分均至少 0.55 的附加数量，可能重叠，仅做分析|
|runs、pairs|左右连续同侧证据段数及其中至少两帧的段数。和 r6 的原始段同类，不等于本人实际意图|
|blocked|左右至少两帧而未亮的段各 8 个入口状态，依次为初始未准备、触发后未恢复、仅一帧放松、过渡超时、明确否决、方向冲突、定位间断、其他。前一次拦截可延续多段。每侧起亮数加拦截段数等于该侧 pairs|
|quick|依次左接左、右接右、左换右、右换左。各含 5 项，前后两段间放松帧为 0、1、至少 2 的对数，前后都亮的对数，同眼间有放松且间隔不超过 120 毫秒的双亮对数。使用间隔不超过 600 毫秒的相邻至少两帧原始段，无 r6 的跨不确定帧合并。时间只用于汇总|

首版 r1 构建发现原首页文字颜色引用遗漏，已补回。r2 一分钟构造验证完成后额外解析发现回传脚本格式错误，未打开真人窗口。r3 构建检查已加入脚本解析、合法数字结构和拒绝多余字段的验证。

## 四方案自由操作同场对照

**2026-12-28 18:51**　r5 已由本人主动交回，取景和定位程序正常退出。固定提示有间隔，无法代表本人自然连续使用。本人另行授权开发自由对照并打开一次独立真人无输出窗口。r6 已领取，桌面窗口正常响应，初始待开始。后续按对话确认开始、停止及交回情况，不得重开已领取包。不留图，不发键，不训练、不更换或写入旧 B。个人结果只在对话里分析。

- [本次界面](../windows/Rightpad.Face.EyeTrial/Panel.Free.cs)在本人点「开始识别」后才只读加载旧 B、打开取景。目标稳定后自然看屏幕 3 秒，普通眨眼 3 秒，放松 1.2 秒，接着自由操作。本人决定速度、顺序、次数，随时点「关闭识别」结束，保留 5 分钟上限。失焦暂停，暂停时摄像头仍开。重新确认前不计入四路。定位中断、手动松开或暂停会切断序列，不跨中断配对。仍需本人点「交给助手并关闭」才交回固定格式的汇总。仅关闭不交回。
- [统计](../windows/Rightpad.Face.EyeTrial/FreeStudy.cs)复用 r5 四种判定，单次 CPU 推理，A 与实际的原版内存单击核对。B、C、D 只计数。保留 r4 全场原试灯和动作对照。自由期另计相邻同侧的连续帧段，区分仅有一帧和至少两帧。分组时，同侧两帧间仅有一帧不确定且前后相隔至多 80 毫秒，可归到同一组。只有至少两个同侧有效结果的组才参与连续性比较。单独一帧不改变上个有效组。每个组按有无起亮统计一次，未起亮先看首段原因，若首段只有单帧，优先记后续实际拦截。
- 从前一组最后一帧到后一组首帧相隔 600 毫秒以内，按同眼连续、左换右、右换左统计。同眼之间无放松帧的另计为碎片。结果表连续和换眼两列的分子为前后两组均起亮的对数，分母为识别到的相邻组对数。紧邻双触发指同眼两组之间检测到放松、相隔不超过 120 毫秒且两组都触发。这些时间只用于分析。紧邻可能来自主动连点，未起亮的信号也可能只是动作的一部分。无法从这些数字得出真实漏触率、误触率，也无法知道完全没出现单眼信号的尝试次数。
- 推荐只供考虑下一次试用。要求 A 与模拟一致、前两段检查各至少 12 帧、准备期间无中断、有自由帧、至少三对同眼连续或快速换眼。候选不能有准备期间触发、相对 A 新增的紧邻双触发、丢失 A 已触发的组或更多同眼碎片起亮。仅当前一组也起亮、后一组相较 A 补回且不属于紧邻双触发时，记为一次连续收益。至少两次才可优先试用，收益高者优先，同分依次 B、C、D。没有自动切换。

### r6 汇总字段

保留至 changed 的 r4 全场字段。其后 free 有 45 个整数，各方案各 99 个。下表使用从 1 开始的序号。

|字段|序号|内容|
|---|---|---|
|free|1–7|观看帧、眨眼帧、自由帧、中断次数、A 核对差异、观察完整标志、推荐编号（0 保留原方案，2 至 4 为 B 至 D）|
|free|8–17|左右原始段数、左右至少两帧的段数、六类有效组数。六类依次为独立、左接左、右接右、左换右、右换左、无放松同眼碎片|
|free|18–29|同眼含碎片、左换右、右换左各四项，组间放松帧依次为 0、1、2、至少 3|
|free|30–45|自由期放松、不确定、否决、左、右的帧数，六类仅单帧组数，原始单帧段被放松、不确定、否决、反侧、中断或结束切断的次数|
|A 至 D|1–11|自由期左、右起亮，观看、眨眼、准备及放松时起亮，跨波动起亮，起亮组数，相对 A 补回组、损失组、连续收益、新增紧邻双触发|
|A 至 D|12–27|六类起亮组、六类前后均起亮（独立项置零）、按放松帧数四档统计紧邻双触发|
|A 至 D|28–43|左、右未起亮的原始段，各 8 个原因|
|A 至 D|44–75|独立、同眼连续、快速换眼、同眼碎片未起亮的组，各 8 个原因|
|A 至 D|76–99|相对 A 补回时 A 的拦截原因、左和右至少两帧仍未起亮的原始段，各 8 个原因|

原因顺序沿用 r5，依次为无目标侧、单帧未确认、无放松准备、只有一帧放松、明确否决、过渡超时、方向冲突、上次起亮后尚未恢复。首项留作兼容，无法计数无信号的本人动作。全场汇总包含开始前检查，自由期分组仅使用已确认的自由操作帧。

[r6 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/offline.log)通过。[构造测试](../windows/Rightpad.Face.EyeTrial/FreeChecks.cs)覆盖双向交替、重复风险、短暂波动、单帧去向、中断、推荐、7 万步随机序列和非个人插画端到端自由操作。保留 r5 的 375,000 次原判定逐帧核对和 13 段虚拟时钟回归。另用 AutoFit r3 和本包各自的离线 DLL 核对 168 组构造序列，无差异。回传格式检查通过 2 个允许样例，拒绝 13 个无效样例。核对过[初始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/10-free-ready.png)、[自由操作](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/11-free-play.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/12-free-result.png)三张离屏构造图，图中计数均为构造输入。

## 四方案同场自动对照

**2026-12-28 18:38**　r4 已由本人交回并正常退出。此前自由体验未记录动作意图，不能从片段数推断本人漏触率。本人同意另开一次四方案对照，使用摄像头和只读旧 B，不留图、不发键，保留「交给助手并关闭」。r5 已打开，初始等待本人点「开始识别」。后续按对话核实启停和主动交回。包已领取，禁止重开。

- [四种判定](../windows/Rightpad.Face.EyeTrial/FourWays.cs)共用同一条取景、定位、CPU 推理和分类链。A 沿用原 Signals，只由它驱动左 A、右 B 两个内存模拟单击。A 的诊断逐帧对比实际亮灯与按下。B 将放松准备改成一帧。C 允许同侧的两个有效结果中间夹一帧不确定，前后有效结果相隔最多 80 毫秒。D 同时使用 B、C。四路都要求两个有效同侧结果，保留明确否决、反向冲突、超时和异常释放。B、C、D 没有绑定路径，不自动应用任何方案。A 到 D 只表示规则，不是重新训练的模型。
- [右侧提示](../windows/Rightpad.Face.EyeTrial/Panel.Guide.cs)待目标稳定后开始，准备 2.5 秒，左右各 4 次轻闭、普通眨眼 3 次、自然观看 2 段。每段 2.25 秒，间隔放松 1.2 秒，约 47 秒后自动结束取景。只做一次，不要求补做。失焦、暂停、手动松开或目标中断时取消当前未完成段，不计为本人漏触。暂停摄像头仍开，5 分钟上限不变。按下「关闭识别」可提前结束。
- 每路按提示统计左右命中、眨眼时触发、自然观看及间隔时触发、错侧和同段重复。按提示推断意图，不能保证每个动作确实发生。另计连续同侧证据段未起亮的首个原因。提示未命中与片段统计分开，每次提示最多记一次，多个原因时优先记录实际拦截，保留最近一个。仅当全部提示完整、A 核对通过、四类风险计数均为零、两侧各至少命中两次且均不低于 A 时可推荐。若 A 也无意外触发，替代方案需至少多命中两段。相同结果优先原版，其次顺序 B、C、D。建议仅供下一次选型。
- 保留 r4 的计数和时长汇总。新字段 cues 顺序为左、右、眨眼、观看的完整段数，中断段数、A 差异帧数、推荐编号（0 暂不推荐，1 至 4 对应 A 至 D）。每路 40 个整数，前 8 个依次为左右起亮、左右命中、眨眼、静息、错侧、重复。其后每 8 个为一组，依次为左侧未起亮片段、右侧未起亮片段、左侧未命中提示、右侧未命中提示。组内顺序为未出现目标侧、单帧未确认、无放松准备、只有一帧放松、明确否决、过渡超时、方向冲突、上次触发后尚未恢复。四路只统计已确认目标的判定。结果页只在主动点击后回传汇总，个人结果不写入文档。
- [r5 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/offline.log)通过，[构造测试](../windows/Rightpad.Face.EyeTrial/FourChecks.cs)包含原规则 375,000 次逐帧核对、四路差异、8 类原因、拒绝误触换命中、定时提示、中断和回传限制。另用非个人插画、构造模型及真实调度走完 13 段并自动结束。已核对[开始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/07-four-ready.png)、[提示](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/08-four-prompt.png)、[构造结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/09-four-result.png)，图中成绩全部来自构造信号。

## 原试灯与动作同场对照

**2026-12-28 18:27**　r3 已主动交回，采集和定位正常应答退出，不能再启动。本人仍觉得轻闭明显不如之前，当前真人体验未通过。不能依据总单击数反推本人意图、漏触率或是否在等确认。本人另行允许一次同场对照，只读旧 B，不留图、不接键，仅点击交回汇总。

- [r4 对照](../windows/Rightpad.Face.EyeTrial/Session.Compare.cs)在首次目标稳定后，使用同一批有效帧和同一次 CPU 分类结果。参考侧使用原 AutoFit 的 Signals 判定，动作侧继续执行原有目标确认、绑定及释放保护。定位中断或过期时撤销，恢复后参考灯可接受新放松证据，动作仍等本人确认。被拦住的情况只计数，禁止补按。手动暂停、失焦期间两路都停止判定，摄像头仍开。未改变识别阈值或添加模型。
- 这是分类结果之后的对照。相同帧、相同侧的参考灯起亮与模拟按下算一次匹配。两边一样仍可能都没认出本人的轻闭。不能重现上一次的光照、注视位置和上游定位。本人不必记次数、截图或回忆是否需要确认。
- 结果仅由本人主动交回，旧字段保留。lamps 表示左右参考起亮，matches 为同帧同侧匹配，gated 为寻找或等确认时的参考单独起亮，other 依次为其他仅参考和仅动作。losses 为已确认后丢失次数及其中证据过期次数。ms 为可触发、寻找（含首次等待稳定）、待确认、暂停时长，停止后等待进程退出不计入。frames 为参与比较的判定帧数。runs、pairs 分别是左右连续同侧判定段数及其中达到至少两帧的段数，均不能当作本人尝试次数。changed 标记使用过非默认设置。不传眼图、分数或逐帧记录。个人汇总仅在对话内判读。
- [r4 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/offline.log)通过，覆盖定位中断、100 毫秒过期、等待再确认、暂停、两路匹配、禁止回放、回传保护和构造插画。已核对[初始窗口](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/01-ready.png)、[等待确认](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/04-confirm.png)和[构造结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/06-result.png)。[独立模拟版 r11](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r11/evidence/offline.log)共享动作回归通过。

## 自然轻闭和双眼单击

**2026-12-28 18:16**　第一次真人体验 r2 已主动交回，摄像头和定位程序正常应答退出，原包不再使用。本人将两眼改为单击后反馈自然轻闭难以触发，需要更用力或重试。汇总里的单击时长不能表示闭眼时长，也不能还原哪次未识别。个人数据只在对话里判读。

本人同意恢复自由试灯的触发方式，并用新包再做一次真人无输出体验。真人版默认左眼 Xbox A、右眼 Xbox B，均已启用，单击 25 毫秒、额外延时 0。模拟版仍从空白未启用开始，载入示例时也使用双单击。按住和切换仍可手选。[真人版初始界面为离屏构造截图](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r3/evidence/01-ready.png)。

- 修复前，放松后刚出现一个单侧候选，再遇一帧不确定，动作层会重建识别状态，后续连续同侧也无法触发。[动作层](../windows/Rightpad.Face.EyeActions/Actions.cs)现在把已确认目标的每个有效判定交给[原版试灯](../windows/Rightpad.Face.PersonalFit/Signals.cs)。短暂不确定时由原规则决定是否仍可触发，仍需后面连续两次同侧确认。可选延时单独重新计时。单击不连发，已触发后仍需放松。明确否决、目标丢失、失焦和紧急释放的保护保留。未更改旧 B、分类阈值、定位或采集。
- [模拟版 r10](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r10/evidence/offline.log) 覆盖 15,625 组六帧序列的 93,750 次逐帧对照，另测按住、切换、单击、计时和异常释放。[体验版 r3](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r3/evidence/offline.log) 校验 AutoFit r3 的 Signals.cs 哈希，通过[两眼默认单击、六种帧间隔](../windows/Rightpad.Face.EyeTrial/TrialChecks.cs)、插画 CPU 流程和保护测试。另外用 AutoFit r3 与 EyeTrial r3 各自的离线检查 DLL 核对 28 种构造序列 × 6 种帧间隔，亮灯顺序和触发次数全部一致。这些结论限于构造输入，真人自然程度以本人体验为准。

## 首次真人无输出体验

**2026-12-28 18:04**　本人认可独立模拟版界面，允许本次使用摄像头和只读旧 B 做真人无输出体验。不留图、不接实际按键。下方 r7 是上一轮的纯示例版本，本次独立使用 [EyeTrial](../windows/Rightpad.Face.EyeTrial/Rightpad.Face.EyeTrial.csproj)。不改变日常输入，旧 B 不重训、不替换。构造验证通过与真人验收分别记录。

- [入口](../tools/Start-FaceEyeTrial.ps1)核对单次包、普通交互桌面、唯一 Tail 2S 和小米连接的既有状态快照。[面板](../windows/Rightpad.Face.EyeTrial/Panel.Live.cs)复用用户确认的左右分栏、按键目录及底栏。初始左眼 A 按住、右眼 B 切换，只在内存中使用。模拟操作按钮换成识别灯及本轮触发次数。首次稳定目标自动确认，放松后可做动作。目标丢失或证据过期立即撤回，重新稳定后点击「确认当前目标」。当前定位器没有可靠的同目标遮挡标记，因此不提供遮挡宽限调节。
- 仅在本人点「开始识别」后，[识别进程](../windows/Rightpad.Face.EyeTrial/Vision.cs)走原有[只读当前旧 B](../windows/Rightpad.Face.GamePair/CurrentB.cs)检查，沿用原版 TailUhd60、同帧眼区、CPU 推理和第七阶段动作会话。实际帧进入定位前记下会话版本，释放、改绑或重新确认之前的帧不可补按。单人连续性检查只依据当次连续位置，不是身份认证。无照片、录屏、事件文件或游戏追踪。
- 准备最长 25 秒。首个有效结果后最多 5 分钟，允许提前结束。改绑、失焦或暂停会松开动作并停止判定，摄像头仍开，计时继续。关闭识别、退出、到时、控制异常、锁屏或失去进度会结束本场。正常结果页在两个子进程应答退出后出现，仅点「交给助手并关闭」回传时长、分眼触发次数及最长保持、松开次数。个人汇总仅在对话内判读，不由统计推断准确率。
- [离线构造](../tools/Test-FaceEyeTrial.ps1)和真人包分别存放，构造包不含采集程序。[r1](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r1/evidence/offline.log) 检查早于按钮呈现，改为等界面确认按钮出现并增加旧按钮失效检查。[r2](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/offline.log) 构建无错误警告，核对 79 项输入和两包 21 个文件。构造分数覆盖保持、锁定、单击、失去目标、过期确认、手动松开、自愿交回限制。两轮非个人插画经过真实 CPU 定位和构造模型，复测失焦、确认、提前结束与调度中断，两次定位子进程均正常应答退出。共六张构造截图，包括[开始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/01-ready.png)、[动作](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/02-hold.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/06-result.png)。[独立模拟版 r9](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r9/evidence/offline.log) 共享界面回归通过。

## 独立模拟版

2026-12-28　本人选定左右分栏、右侧分页的紧凑界面。[独立候选 r7](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/candidate/simulation/)已构建并完成离屏构造验证。本人随后已认可这套界面，见[首次真人无输出体验](#首次真人无输出体验)。保持 F7、手机、Steam Input、驱动及个人旧 B 原样。

## 操作

以下只记录 r7 初版控件和示例。两眼初始触发方式后续已统一为单击。

- [启动页](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/01-empty.png)默认两眼未绑定、未启用。打开候选目录中的 `Rightpad.Face.EyeActions.exe` 只进入模拟界面。可点「载入示例」得到左眼 Xbox A 按住、右眼 Xbox B 切换。示例不会自行开始。所有设置只在本窗口有效。
- 点左侧动作名称选择要编辑的眼睛。点卡片下方的绑定行或右侧「选择按键」进入[按键目录](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/03-picker.png)。手柄沿用两页，[键盘](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/05-keyboard.png)按原来的 12 组直达，[鼠标](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/06-mouse.png)列出五键。再次打开直接定位到当前绑定所在页。浏览、返回和重选原键不改动会话。
- 选择可用键后返回[动作设置](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/02-editor.png)。首次选键须另点开关启用，改绑保留原开关状态。停用仍占键，解除绑定会停用且释放占用。改绑、切换触发方式和开关变化先暂停、松开原模拟贡献。另一眼的同名键以设备类型区分。
- 右侧直接点选按住、切换或单击。[时间与保护](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/07-timing.png)在原位展开，暂停后调节，点「应用」生效，取消或收起丢弃草稿。每眼延时默认 0 毫秒，单击默认 25 毫秒。共用遮挡宽限默认 300 毫秒，仅限已明确连续的同目标短暂遮挡。鼠标左、右键最长按住默认各 30 秒。
- 「开始识别」只运行示例。点闭左眼或闭右眼维持该示例，点放松结束。切换模式要放松后再做一次才解锁。左侧显示每眼状态及最近事件的按键和实际模拟时长。点「全部松开」立即清空本轮贡献及候选，不用退出目录。失焦暂停，目标丢失先松开，需确认时[在左侧点选](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/08-confirm.png)。关闭识别结束旧会话并保留本窗口的设置，退出清空。

## 工程范围

[界面](../windows/Rightpad.Face.EyeActions/Panel.xaml)和[会话控制](../windows/Rightpad.Face.EyeActions/Panel.cs)位于独立 EyeActions 工程。复用原验证窗的[按键目录](../windows/Rightpad.Face.Validation/KeyDirectory.cs)、Core 的键符号和保护参数。没有修改旧验证窗。只保留两眼，不重新引入五项调试、强度阈值或校准流程。

[示例源](../windows/Rightpad.Face.EyeActions/Program.cs)提供虚构分类分数，经过[个人双眼信号规则](../windows/Rightpad.Face.PersonalFit/Signals.cs)、[会话与超时](../windows/Rightpad.Face.EyeActions/Session.cs)及[动作持有与释放](../windows/Rightpad.Face.EyeActions/Actions.cs)。只有内存中的模拟状态。界面使用「示例数据」「无摄像头」，不宣称加载个人模型。无采集、存图、训练、个人库、实际输入或接收器通道。

## 验证

[Test-FaceEyeActions.ps1](../tools/Test-FaceEyeActions.ps1) 用独立的新任务、已有 SDK 和空依赖源构建。使用 EXE 的 `--verify` 执行[动作回归](../windows/Rightpad.Face.EyeActions/Checks.cs)与[离屏验证](../windows/Rightpad.Face.EyeActions/PanelChecks.cs)。核对文件清单、构建输入、两项工程依赖、错误参数拒绝、进程退出和候选文件哈希。不得复用旧任务写证据。

- [r3](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r3/evidence/build.log) 的线条连接枚举名已修复。[r4](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r4/evidence/offline.log) 的等距检查未通过。用 Grid 分配各列和各行的余量，[r5](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r5/evidence/offline.log) 复测通过。[r6](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r6/evidence/offline.log) 加入独立 EXE 和固定底栏。
- r7 [构建](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/build.log) 0 警告、0 错误。[验证日志](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/offline.log)覆盖 145 键 × 两眼 × 三种触发方式、15,625 组短序列、四小时虚拟时钟、独立计时和并发释放。另用真实 WPF 调度计时器离屏触发、翻页、松开并关闭，未在交互桌面打开窗口。
- 7 种客户区尺寸下检查完整目录、可用按钮中心命中、边界和底栏。左侧卡片和手柄首页按键间距均为 8 个 WPF 逻辑单位。生成 12 张构造截图。[验证进程](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/processes.jsonl)均正常结束。尚未验证本人操作或摄像头联动，后续真实输入与部署须分别决定。
