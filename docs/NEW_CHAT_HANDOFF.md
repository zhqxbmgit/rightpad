# rightpad 新对话交接

文档导航更新于 **2026-12-30**，最近一次 Windows 日常版交付记录为 **2026-12-24**。新对话先读到「新对话提示词」。本文保留完整历史，按当轮任务选择专题。

[文档目录](README.md) · [系统架构](ARCHITECTURE.md) · [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [运行与恢复](OPERATIONS.md) · [验证选择](VERIFICATION.md) · [历史资料](HISTORY.md) · [旧证据路径](HISTORY.md#旧路径与可用性)

## 当前接手状态

**2026-12-30 19:02 · [第 13.20 步正式 F7 本机备份与独立无输出预检](T10_EYE_ACTIONS.md#第-1320-步正式-f7-本机备份与独立无输出预检)完成。** 经本人补充授权，[本机恢复包](C:/rightpad-artifacts/test-results/20261230-face-f7-r1/recovery/backup-20261230-185433-245/)已核准正式程序九项、设置、接收器身份和三项启动依赖。保留上级 recovery 目录的 receipt.json，勿上传。仅手机控制核验候选 r3 [83 项定向检查通过](C:/rightpad-artifacts/test-results/20261230-face-phone-r3/evidence/checks.log)，普通启动和面部出键均被禁止。主保护及备用保护在真实桌面分别[预检通过](C:/rightpad-artifacts/test-results/20261230-face-preflight-r1/evidence/pass.json)，约 9.12 秒识别演练心跳停发。两项临时任务已注销。备份前后 F7 PID 13304、产品守护 3544、创建时间、已加载 DLL、端口和依赖一致。

**仍在使用原 F7，没有切换、真实按键或正式回滚。** 未访问面部资料、动作设置或摄像头，未启动真实候选 EXE。回程逻辑仅作模拟，两路保护现已退出，未布防。本轮授权到此结束。后续若另行获准临时切换，须复核现场与恢复包，接好独立启动与回程入口，重新演练、布防后再切换。先验双手机实际控制、M 和回到原 F7，面部出键另行授权。最近真人体验仍为第 13.11 步。以下为各步当时的记录。

**2026-12-30 · [第 13.19 步临时候选与独立回滚演练](T10_EYE_ACTIONS.md#第-1319-步临时候选与独立回滚演练)已完成工程准备及无输出验证。** [r20 离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r20/evidence/check.log)通过 4,912 次断言。真实交互桌面由任务计划服务独立启动主保护和备用保护，[四项演练通过](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/pass.json)。控制管道断开、持续心跳下总超时、心跳停发、主保护退出，均验证临时候选退出及构造目录恢复。[两个临时任务已注销](C:/rightpad-artifacts/test-results/20261230-face-guard-r1/evidence/cleanup.json)。演练前后 F7 及守护仍为相同实例，正式九项文件、已加载 DLL、端口和依赖核验一致。

**没有正式备份、停机、切换、真实输入或正式回滚。** 本轮未读面部资料、正式设置或绑定，未开摄像头。演练候选只处理内存手机报文，另编译的正常收包与键盘接口核心没有可执行入口。演练恢复包仅含构造文件，12 月 24 日的备份也不是当前 F7。后续须另行授权，重新核对当时实例和正式备份、准备受限临时试用版及正式独立保护。真实手机控制、实际 M、键盘松开及窗口回执仍未验收。最近真人体验仍为第 13.11 步。以下为各步当时的记录。

**2026-12-30 · [第 13.18 步键盘后端与首次试用准备](T10_EYE_ACTIONS.md#第-1318-步键盘后端与首次试用准备)已完成候选开发和隔离验证。** [r19 通过 4,912 次离屏断言](C:/rightpad-artifacts/test-results/20261230-face-safety-r19/evidence/check.log)，零警告、零错误，212 项清单核对一致。复用接收器键盘封装，底层调用全部模拟。修饰键和窗口消息使用构造数据，真实窗口回执适配器已编译但未挂接。设备已返回也须核对专用窗口的一对消息、键状态和独立保护。旧输出进程没有报回按下就卡死时仍隔离键盘。模拟手机控制须通过新移动和完整普通单击，漏收左键松开会要求回滚。仅设备重新可用不再解除试用键盘隔离。

**真实按键尚未放行。** 本轮未访问个人资料、动作或手机设置，未开摄像头、读取真实键盘状态、显示桌面窗口、连接手机或操作 F7。r19 是隔离工程，不能直接部署。最近真人体验仍为第 13.11 步。已更新[首次试用及回滚方案](T10_EYE_ACTIONS.md#首次真实按键试用方案)，临时试用后无论结果均恢复原 F7。方案尚未执行。真实窗口按键回执、驱动松键、实际长按 M、双手机控制和独立回滚均待另行授权核验。以下为各步当时的记录。

**2026-12-30 · [第 13.17 步专用空白窗口与交互桌面演练](T10_EYE_ACTIONS.md#第-1317-步专用空白窗口与交互桌面演练)已完成。** r16 [离屏回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/check.log)通过 4,768 次断言，[实际 Windows 桌面](C:/rightpad-artifacts/test-results/20261230-face-safety-r16/evidence/desktop-1.log)通过 42 次断言，3.387 秒后窗口自动关闭。同进程同名窗口取得前台时，独立保护撤销原许可，切回不补发。关闭窗口、超时和保护进程退出均未按下。输出子进程退出或停止响应后，替代进程只恢复模拟手机输入，旧键盘保持「释放未确认」，直至模拟设备另行确认恢复。

**真实输出未放行，F7 未连接或切换。** 本轮只用专用测试窗口、候选进程及内存设备。未访问个人资料、保存的设置或绑定，未开摄像头、加载模型、连接手机或监听真实按键。实际修饰键、真实按键回执和设备松键、小米控制恢复及正式独立回滚均未实测。最近真人体验仍为第 13.11 步，后续真实输入与日常切换须另行授权。以下为各步当时的记录。

**2026-12-30 · [第 13.16 步候选接收器的受限键盘路径](T10_EYE_ACTIONS.md#第-1316-步候选接收器的受限键盘路径)已完成隔离开发及构造验证。** [r14 共 4,767 次断言通过](C:/rightpad-artifacts/test-results/20261230-face-safety-r14/evidence/check.log)，零警告、零错误。现有 Android 发送逻辑生成的构造报文进入候选 ReceiverRuntime 的实际处理循环，收发和设备均为内存模拟。单字母试用先准备设备，按下前开始计时，按下和松开都返回后才确认。模拟 M 按满 10 秒只停面部，原绑定保留至抬手。真实进程故障限于本轮测试子进程。恢复后先处理手机，键盘未确认时保持隔离，旧动作不补发。右手 B 等自己的松开，若重启时已空闲，首次 B 可能仅用于同步，不拖住鼠标。

第 13.16 步只做离屏构造，目标身份和回执均为模拟。第 13.15 步为只读审查，结论记在第 13.16 步专题开头。

**2026-12-30 · [第 13.14 步最终输出进程失效与双手机恢复](T10_EYE_ACTIONS.md#第-1314-步最终输出进程失效与双手机恢复)已完成候选开发及隔离构造验证。** [r9 共 4,652 次断言通过](C:/rightpad-artifacts/test-results/20261230-face-safety-r9/evidence/check.log)。当最终输出进程也退出或完全停止处理时，外部保护禁止旧写入，清理该进程的遗留状态，确认旧实例退出后只恢复手机输入。两部手机短暂中断，各自松手后可重新操作。旧指令不重放，面部保持停用。设备失效时该路保持「释放未确认」，其余可用路径先恢复。模拟设备重新可用后自动清理，要求新的空闲状态。计划退出和恢复后短时间内再次退出不循环重启。

本轮仅用测试作业和内存设备。未访问个人资料、保存的动作或手机绑定，未开摄像头、运行模型、接真实按键、连接或切换日常 F7。**F7 未部署上述候选功能。** 最近真人体验仍为第 13.11 步。真实设备所有权、驱动失效后的松键和实际桌面控制恢复仍未核验。[首次真实按键方案](T10_EYE_ACTIONS.md#首次真实按键试用方案)未执行，后续真人体验、真实输入和日常部署须另行授权。

**2026-12-30 · [第 13.13 步接收器异常退出和独立保护](T10_EYE_ACTIONS.md#第-1313-步接收器异常退出和独立保护)已完成候选开发及隔离构造验证。** [r7 共 4,550 次断言通过](C:/rightpad-artifacts/test-results/20261230-face-safety-r7/evidence/check.log)。候选把接收控制、独立保护和模拟输出分到三个进程。控制进程退出或停止处理时，自动撤销面部权限并保留手机输入。保护进程失效时输出端另有计时保护。设备卡住时分开清理，卡住的一路保持「释放未确认」，同一设备上的手机更新须等它恢复。旧消息不能重新按键或干扰新一轮。

本轮只用构造数据和内存设备，未读取个人资料、保存的动作或手机绑定，未开相机、加载模型、接真实按键、连接或切换 F7。**日常 F7 没有这些候选功能。** 最新真人体验仍是第 13.11 步。第 13.13 步以模拟输出进程存活为前提，真实设备阻塞、输出进程自身故障、实际桌面与手机控制的恢复仍需核验。[首次真实按键方案](T10_EYE_ACTIONS.md#首次真实按键试用方案)仍未执行。真实输入、真人试用及日常部署须另行授权。

**2026-12-30 · [第 13.12 步异常释放和长按 Mode 停用面部](T10_EYE_ACTIONS.md#第-1312-步异常释放和长按-mode-停用面部)已完成候选开发及隔离构造验证。** 本人选用右手手机原有 M 键，建议连续长按 10 秒。候选保留 M 原绑定，按满时只停面部输出，松手不自动恢复。正常长按到 10 秒也会触发。断联、失锁和证据过期不需要等 10 秒。两部手机各自仍持有的键保留。写入结果不明时隔离面部，清理失败不得报告已松开。

[r3 构造回归](C:/rightpad-artifacts/test-results/20261230-face-safety-r3/evidence/check.log)共 4,201 次断言，覆盖原动作会话、真实计时的模拟 M 长按、输出竞争和写入失败、双手机模拟输入及首次试用限制。未读个人资料和保存的设置，未开相机、接键、联网、连接或切换 F7。**F7 还没有长按 M 停面部功能。** [首次真实按键方案](T10_EYE_ACTIONS.md#首次真实按键试用方案)只做了设计和模拟。真实控制与前台核验、接收器崩溃或真实设备阻塞时的独立释放保护仍需验证。真人试用、真实按键和日常部署须另行授权。最近的真人结果仍为第 13.11 步。

**2026-12-30 16:50 · [第 13.11 步面部程序与候选接收器联合模拟](T10_EYE_ACTIONS.md#第-1311-步面部程序与候选接收器联合模拟)已由本人主动交回。** [r22](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/proof.json) 先通过构造验证，再用原动作设置和当前 TCN 轻闭方案 B 完成短时真人无输出联测。两个独立进程核验身份并同步动作设置。本人补充授权只读已保存的手机绑定，候选顶栏核对实际重复项，未复制或改写设置。双眼均触发，后台有有效判定，模拟接收端计数相符并全部松开。具体键位和个人统计只留对话。

本人在两分钟截止前交回，[取景、定位、面板和模拟接收器](C:/rightpad-artifacts/test-results/20261230-face-portable-r22/scratch/release-ab27159a7fc4443fa5746a06b1a5d86a.log)均已正常退出。联合版到时停止及失锁复核有构造证据，真人本轮未触发。第 13.8 步独立版已有真人到时停止证据。本轮未留图、训练、改模型、接入真实输出或连接正在运行的 F7。重复提示只在候选中。未改日常输入、手机或 Steam Input。单次授权已结束，不自动重开。后续接入真实输出或部署需另行明确授权，仍要先解决独立于左键的紧急解除。

**2026-12-30 · [第 13.10 步双手机与面部输入隔离候选](T10_EYE_ACTIONS.md#第-1310-步双手机与面部输入的隔离验证)构造验证完成。** 本人会把面部和手机分配给不同按键，要求接收器提示重复。候选在引力船坞顶栏列出按键和来源，区分草稿、已保存值与不同模式的复用，不拦截保存。r8 的本机双进程、145 个绑定、共用手柄状态、按来源释放、故障和离屏界面[检查通过](C:/rightpad-artifacts/test-results/20261230-face-output-r8/evidence/check.log)。只用了构造输入和内存设备。未读个人资料或动作设置，未启动相机、模型、真实输出或日常接收器。F7 仍为原日常版本，没有此提示。第 13.8 步仍是最近的真人验收。下一阶段需另行明确范围。

**2026-12-30 16:06 · 本人已验收[第 13.8 步](T10_EYE_ACTIONS.md#第-138-步两分钟限时真人无输出体验)，独立面部程序的无输出体验收尾。** 双眼手感可接受，本轮最小化使用未感到打断。保留当前 TCN 轻闭方案 B、原动作设置方式、单人定位、自动复核和触发保护。无需为制造失锁重复体验。真实按键、与日常接收器联动及部署均未授权，F7 保持不动。

**2026-12-30 16:04 · [第 13.8 步两分钟限时真人无输出体验](T10_EYE_ACTIONS.md#第-138-步两分钟限时真人无输出体验)已自动停止并由本人主动交回。** [TimedDesk r21](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/proof.json) 基于 r20 独立限时构建。本轮后台持续有有效判定，未出现失锁或确认等待，双眼均有模拟单击并全部释放。**短时后台连续使用有真人证据，失锁后自动复核本轮未触发，仍只有构造证据。** 不据此推断长期游戏表现，个人统计只留对话。

- 原动作设置未变，只读使用当前 TCN 轻闭方案 B。[取景、定位和面板](C:/rightpad-artifacts/test-results/20261230-face-portable-r21/scratch/release-410118c561f74458bd2cf1a83bdfaccd.log)均已正常退出，无待交回项目。未留图、训练、改模型、接键、部署或操作 F7、手机及 Steam Input。本轮授权结束，不自动重开。保留原手感和必要保护，无需为制造失锁安排重复测试。

**2026-12-30 15:54 · [第 13.7 步等待确认时自动复核](T10_EYE_ACTIONS.md#第-137-步等待确认时自动复核)工程和隔离构造验证通过。** [RecheckDesk r20](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/proof.json) 保留原双眼判定和快速恢复。在短暂失锁后因位置存疑而等待时，若原位置、头部辅助点和新放松判定重新连续可靠，可自行恢复，最小化时无需点击。失锁立即松开，不补发，明确换位、超时等风险仍须人工处理。单人定位不能证明身份。

- [同输入构造对照](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/discard.log)和[面板后台模拟](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/verify.log)均通过。[停止页](C:/rightpad-artifacts/test-results/20261230-face-portable-r20/evidence/13-stopped.png)显示有效判定覆盖时间、等待确认时间和最长中断时间，陪同模式仍只在本人主动交回时返回汇总。第 13.6 步的具体触发轨迹未知，**真人最小化后的连续性仍待验收**。
- 本步只运行无设备构造版，动作仍仅内存模拟。未启动本机候选，未查个人资料、动作设置和模型，未取景、训练、接键、部署或操作 F7、手机和 Steam Input。后续本人体验另行授权，[陪同入口](../tools/Start-FaceRecheckDesk.ps1)目前保留 5 分钟上限，更短的严格时限应先按本轮许可落实自动关停。

**2026-12-30 15:41 · [第 13.6 步持续运行候选真人无输出体验](T10_EYE_ACTIONS.md#第-136-步持续运行候选真人无输出体验)结束，本人已主动交回。** ContinuousDesk r17 陪同模式只读使用当前 TCN 轻闭方案 B 和原设置。双眼均有触发，亮灯与模拟单击逐次对应并全部松开。最小化期间仍会遇到待确认状态，**后台无需人工介入的目标尚未通过**。个人统计和具体反馈只留对话。

- 人脸定位丢失后，位置连续性保护转人工，已完成确认，未自动恢复。等待时仍能定位，动作判定停止。后台有有效帧不能证明整段持续可用。无法由汇总确定眨眼、姿势或切窗与中断的因果关系。后续建议先独立排查转人工后持续等待的问题，保留原手感和必要保护。
- 执行者仅调用「关闭识别」停止取景，本人主动交回。[采集、定位和面板](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/scratch/release-e64e256e63ac4887952e738391b79abd.log)均已正常退出。设置未变，未留图、训练、改模型、接键、部署或操作 F7、手机和 Steam Input。**无待交回项目，本轮授权已结束。** 不自动重开。

**2026-12-30 15:35 · [第 13.5 步持续运行与减少人工确认](T10_EYE_ACTIONS.md#第-135-步持续运行与减少人工确认)工程与隔离构造验证通过。** [ContinuousDesk r17](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/proof.json) 普通启动仍需本人点击「开始识别」，最小化后可持续运行，不再按固定时长停止。短时陪同体验仍限 5 分钟。保留单人 CPU、当前双眼判定与动作手感、失锁立即松开、明显跳变转人工和原超时保护。仅本人单独使用，动作仍仅内存模拟。

- [同输入对照](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/discard.log)中，缓慢换位后超出首帧范围、小幅头动伴随眼角异常两种情况都从转人工变为安全恢复。仍然要求新画面稳定及自然放松。虚拟 8 小时会话、[面板多轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/cycles.log)及[故障释放](C:/rightpad-artifacts/test-results/20261230-face-portable-r17/evidence/fault.log)通过。不能据此确定第 13.4 步的具体诱因，不能保证游戏中不会出现确认。
- 第 13.5 步只运行无设备构造版。未访问本人资料、动作设置或摄像头，未训练、调参、接键、部署或操作 F7、手机和 Steam Input。后续另获授权的短时真人体验见第 13.6 步。

**2026-12-30 15:15 · [第 13.4 步独立程序真人无输出体验](T10_EYE_ACTIONS.md#第-134-步独立程序真人无输出体验)已完成，两轮均由本人主动交回。** 使用可重复启动的 SingleDesk r15、原动作设置及当前 TCN 轻闭方案 B。两次进程均有左右眼触发，亮灯与内存单击在同一帧逐次对应，全部松开。重开后也已记录到后台有效判定。双眼触发通过，人工确认对连续使用的打断仍需处理。本人具体反馈与统计只留对话。

- [首轮退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/scratch/release-8eef3d72bf0e42ed9f35695d04929195.log)后才开启新进程。[重开后退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/scratch/release-1d49de387948489badd7f00a6c60e014.log)已核对。两轮摄像头、定位和面板均正常结束，设置文件未改变。未留图、训练、换版、接键、部署或操作 F7、手机和 Steam Input。
- 失锁后位置连续性检查转人工，已完成确认，未在本次真人中自动恢复。无法由汇总确定诱因。两轮均已结束，无待交回项目。随后另获授权的独立排查与构造验证见第 13.5 步。

**2026-12-30 14:16 · [第 13.3 步独立程序整合与构造验证](T10_EYE_ACTIONS.md#第-133-步独立程序整合与构造验证)通过。** [SingleDesk](../windows/Rightpad.Face.SingleDesk/Rightpad.Face.SingleDesk.csproj) 合并第 13.1 步动作设置、第 13.2 步后台与暂停流程、第 10.11 步的 TCN 轻闭方案 B 加载方式、单人 CPU 定位、自动恢复和确认提示防闪烁。原双眼面板、触发保护与手感参数不变。独立入口可重复启动，重开只恢复设置，不自动识别。每轮仍限 5 分钟，关闭识别后可返回设置再次开始。仅限本人单独使用，动作只在内存模拟。

- [r15 构造证据](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/proof.json)覆盖[新进程恢复设置](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/reopen.log)、[同一窗口三轮](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/cycles.log)、[失锁与确认](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/verify.log)和[故障释放](C:/rightpad-artifacts/test-results/20261230-face-portable-r15/evidence/fault.log)。本机候选仅构建和静态核对，未打开。未访问本人资料、动作设置或摄像头，未接键、部署或操作 F7、手机和 Steam Input。
- 第 13.3 步只做隔离构造验证，当时的最近一次真人验收为第 10.11 步。后续获授权的真人体验见第 13.4 步。不得据此认定第 13.2 步当晚的环境适应问题已解决。

**2026-12-30 13:27 · [第 10.11 步单人定位真人无输出体验](T10_EYE_ACTIONS.md#第-1011-步单人定位真人无输出体验)完成，本人主动交回，整体手感可接受。** 第 10.10 步单人定位和自动恢复已接入原紧凑双眼面板，使用已保存的第 9.7 步 TCN 轻闭方案 B。此次真人体验没有中断或确认提示，双眼均有触发，亮灯与内存单击逐次对应，全部松开。真人没有发生需要恢复的中断，恢复分支由构造验证覆盖。本次表现不能说明第 13.2 步当晚的环境适应问题已经解决。仅限本人单独使用，不具备身份识别能力。

- [r13](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/proof.json) 已用完，[摄像头、定位程序和面板](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/release.log)正常退出。个人数字与具体反馈只留对话。仅只读加载当前轻闭方案 B，全程 CPU，不读写个人动作设置，不留图、不重采样、不训练、不改模型、识别参数或触发保护。未接键、部署或操作 F7、手机和 Steam Input。
- 当时建议暂停识别调参并回到第十三阶段。其后获准的工程整合和隔离构造验证见上方第 13.3 步。

**2026-12-30 13:18 · [第 10.10 步单人定位与自动恢复](T10_EYE_ACTIONS.md#第-1010-步单人定位与自动恢复)已通过独立工程和构造验证。** 复用历史单人 CPU 定位、原有立即松开、重新稳定并放松后自动恢复、眼区保护及确认提示防闪烁。锁定期间明显换位也会转人工。单人上限不能排除第二张脸或识别同位置换人，仅限本人单独使用与内存模拟。未接入真人程序。建议下一步再用原紧凑面板与已保存的 TCN 轻闭方案 B 做短时真人无输出体验。**尚未授权下一步。**

- [r22 构造验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/evidence/offline.log)使用程序插画、通用 CPU 定位和构造时序阶段，4 次短中断均即时释放并自动恢复，无人工提示。明显跳变和超时保留人工确认，旧点击无效。没有取景、读取个人资料或模型、训练、改动识别参数或触发保护、接键、部署、操作手机、F7 或 Steam Input。当前启用版仍为 TCN 轻闭方案 B。

**2026-12-30 13:11 · [第 10.9 步真人定位专项对照](T10_EYE_ACTIONS.md#第-109-步真人定位专项对照)已完成，本人主动交回，单人定位在本次真人同帧对照中明显更稳定。** 第 10.8 步插画未显示同等差异，以此次真实环境为准。下一步建议先独立验证单人定位与现有恢复机制的配合，不接真实按键。单人上限无法排除第二张脸，不能把单一返回当作身份或唯一目标证明。尚未改动日常识别、切换模型或授权下一步。

- [r20](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/proof.json)只打开通用 CPU 定位器和 Tail 2S。两种上限在同一进程中串行处理同一帧并交替先后顺序，自动汇总自然眨眼、左右轻闭和放松提示时段。[取景、定位和面板正常退出](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/release.log)。单次包不可重开。个人统计与具体判读仅留对话。未留图、访问个人资料、加载个人模型、训练、修改 TCN 参数或触发保护、接键、部署或操作 F7、Steam Input、手机。当前已启用的模型仍为 TCN 轻闭方案 B。

**2026-12-30 13:01 · [第 10.8 步定位版本回溯与最小对照](T10_EYE_ACTIONS.md#第-108-步定位版本回溯与最小对照)已完成独立构造验证。** 核对 11 份历史包，10.3 及之前所查版本最多返回一张脸，10.4 构造端起改为最多两张以否决多人。两种设置在正常比例插画上均能连续定位，在特意压窄的插画上均可复现闭眼时未返回人脸、睁眼后恢复。10.7 的提前停止按中断次数触发，前三次已自动恢复仍会在第四次停下。尚不能确定真人每次丢脸的原因，没有证据支持直接撤销多人保护。

- [r17 离线对照](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/offline.log)共 1,256 对相同输入。保留已启用的 TCN 轻闭方案 B、原 TCN、旧 B 和现有保护。未改真人程序、取景、读取个人资料、训练、接键、部署或操作 F7、手机、Steam Input。建议下一步只做短时通用定位核对，无需重训 Wide。**尚未授权下一步。**

**2026-12-30 12:47 · [第 10.7 步 Wide 真人连续性复验](T10_EYE_ACTIONS.md#第-107-步-wide-真人连续性复验)已提前结束，本人已主动交回。连续性未通过，未进入右眼专项。** 本人确认正常看屏幕，已经自然眨过眼。本轮有自动恢复，没有出现人工确认。中断均始于定位器未返回人脸，未取得可交给眼区检查的有效位置。不能据此断定每次都是眨眼造成，也不能推断右眼轻闭能力。建议下一步优先单独排查定位连续性，避免同条件下重复训练或把空白时段算作漏识。未授权下一步。

- [r10](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/proof.json)读取第 9.1 步留存材料，RTX 4080 SUPER 仅重建一个临时 Wide。训练退出后 CPU 复核，接入第 10.6 步定位修正及防闪烁机制，原双眼面板仅内存模拟。本人点开始后取景。[各进程退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/release.log)及清单已核对，临时模型已释放。单次包不可重开。个人统计与具体分析仅留在对话。没有留图、重新采样、访问或替换个人模型、改变识别参数或触发保护、接键、部署、操作手机、F7 或 Steam Input。当前启用版仍为第 9.7 步 TCN 轻闭方案 B。

**2026-12-30 12:34 · [第 10.6 步眨眼定位与识别连续性](T10_EYE_ACTIONS.md#第-106-步眨眼定位与识别连续性)独立工程与构造验证通过，尚未真人验收。** 针对上次眨眼后反复要求确认，新增对眼角异常的检查。只有同一定位器报告的四个面部参照点稳定时，才允许暂弃有限范围内异常的眼区，立即松开并等待新画面。原时间限制、稳定与放松条件、多人及明显跳变保护仍生效。没有补帧、续按或代替本人确认。[r13 对照](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/offline.log)已复现空画面后首批眼角位置异常造成的转人工，并验证该构造情形可自行恢复。[提示防闪烁](C:/rightpad-artifacts/test-results/20261230-face-portable-r6/evidence/notice.log)单独复查通过。

- 真实通用 CPU 定位器只处理程序绘制图案。普通插画未自然复现上次本人眨眼时的丢脸，不能认定真人问题已解决。没有开摄像头、读取个人资料、训练、改动 TCN 判定和触发保护、接键、部署、切换 F7、Steam Input 或手机。当前个人启用版仍为第 9.7 步 TCN 轻闭方案 B。过往单次包不可重开。后续建议另行授权短时真人确认自然眨眼连续性，先核对失效与恢复，再补验右眼。未授权下一步。

**2026-12-30 12:19 · [第 10.5 步 Wide 自动恢复与右眼诊断](T10_EYE_ACTIONS.md#第-105-步-wide-自动恢复与右眼诊断)真人单次体验已主动交回，连续性未通过，右眼专项未完成。** 本人反馈眨眼时「确认当前目标」反复闪烁并打断识别。已确认等待期间旧目标请求作废后又重建会反复增删按钮。交回后的 [r5 构造检查](C:/rightpad-artifacts/test-results/20261230-face-portable-r5/evidence/notice.log)已验证同段保持提示、旧点击失效。显示修正没有放宽定位或恢复条件，不能视为已解决眨眼中断。建议先独立排查定位暂失与重新取得时的位置连续性，再考虑补验右眼。未授权下一步。

- [r3](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/proof.json) 只读第 9.1 步留存材料，RTX 4080 SUPER 离线重建一个内存 Wide，训练进程退出并通过 CPU 复核后打开原双眼动作面板。本人启动取景并主动交回。[训练、摄像头、定位和面板正常退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r3/evidence/release.log)。临时模型已释放，单次包不可重开。未重新采样或留图，个人统计与分析仅留在对话中。
- 未读取个人模型或动作设置，未保存或替换个人模型。旧 B、原 TCN、仍启用的第 9.7 步 TCN 轻闭方案 B 保持原状。无实际按键输出，未改识别参数、触发保护、F7、Steam Input 或手机。无部署。

**2026-12-30 12:01 · 调整后的[第 10.4 步短暂中断自动恢复](T10_EYE_ACTIONS.md#第-104-步短暂中断自动恢复)已完成独立开发和构造验证。** 本人反馈「确认当前目标」频繁打断识别，先处理连续性。原会话任一不可靠画面或两帧衔接超时均可清空目标并要求点击。新工程立即释放动作，只在短暂失效后重新稳定、位置连续且自然放松时自动恢复。多人、明显跳变、长时间丢失和主动暂停保留保护。[r5 离线检查](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/offline.log)已过。尚未接入真人版或实际验收。

- 本轮仅用构造时序和程序绘制的插画。未启动摄像头、读取个人资料、训练、修改 TCN 参数和触发保护、接键、部署或操作 F7、Steam Input 与手机。当前仍启用第 9.7 步轻闭方案 B。第 10.3 步 Wide 临时模型已释放，不可重开，旧汇总无法还原逐次中断原因。后续建议另行授权新包验证自动恢复和右眼自然轻闭。未授权下一步。

**2026-12-30 11:46 · [第 10.3 步 Wide 临时真人无输出体验](T10_PERSONAL_MODEL_PLAN.md#第-103-步-wide-临时真人体验)已结束，本人已交回并反馈。** `20261230-face-portable-r2` 只读第 9.1 步单场材料，RTX 4080 SUPER 重建一个内存 Wide，训练进程退出、CPU 复核通过后打开面板。本人启动取景并主动交回。已核对[训练、摄像头、定位与主程序正常退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r2/evidence/release.log)及工程清单。临时模型已释放，单次包已用，不可重开。真人体验已完成，尚未验收为可用版本。

- [原紧凑双眼动作面板](T10_EYE_ACTIONS.md#第-103-步-wide-单次面板)仅在本轮内存中模拟。没有读取旧 B、原 TCN、当前启用的第 9.7 步 TCN 轻闭方案 B 或个人动作设置。没有重新采样、保存或切换模型、改动识别参数与触发保护、接键、部署或操作 F7、Steam Input 和手机。第 13.2 步保存版的真人触发问题仍待处理。个人统计与判读只留在对话中，后续使用或开发另行授权。

**2026-12-30 00:12 · [第 10.2 步环境增强训练与比较](T10_PERSONAL_MODEL_PLAN.md#第-102-步环境增强训练与比较)已完成。** `20261230-face-portable-r1` 用当前轻闭方案 B 及其引用的第 9.1 步留存材料进行了离线比较。原版与三套临时候选分别在 CPU 重放，三次 RTX 4080 SUPER 训练依次[正常退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r1/evidence/workers.log)。[主程序退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r1/evidence/release.log)和技术清单已复核。个人成绩、选择结果与建议仅留在对话中。

- 仍为同一场材料的原始回归及构造变化。跨过午夜不等于取得第二天的真人材料。未开摄像头、重新采样、写回个人资料、另存或切换模型，未接键、部署或操作 F7、Steam Input 与手机。保留原识别参数和触发保护。**当前启用版仍是第 9.7 步 TCN 轻闭方案 B。** 原 TCN 和旧 B 未读取。新候选均已释放，不存在可重开的增强模型。第 13.2 步真人触发仍未验收。单次包已使用，后续重建、重新访问或真人体验另行授权。

**2026-12-29 23:55 · [第 10.1 步单场适应性分析](T10_PERSONAL_MODEL_PLAN.md#第-101-步单场适应性分析)已完成。** r73 仅在本次授权下只读使用第 9.1 步已保存的单场示范和第 9.7 步当前 TCN 轻闭方案 B，完成原始重放、同帧构造变化及自动比较。仅 CPU，23:55:03 [正常退出](C:/rightpad-artifacts/test-results/20261229-face-portable-r73/evidence/release.log)。个人数字、判读和推荐仅留在对话中。构造变化只能说明模型的敏感性，不能倒推第 13.2 步当晚的具体光影、视角或动作，也不能代替跨天验证。

- 保留轻闭方案 B、原 TCN、旧 B 和现行保护。没有重新取景、采样、训练、写回个人资料、修改识别与动作设置、接键或部署。F7、Steam Input 及手机均未操作。第 13.2 步真人触发仍未通过。r72 仅做构造验证，r73 已用完，不复用。第 10.2 步及后续访问、开发或试验尚未授权。

**2026-12-29 23:43 · [第 13.2 步独立真人识别诊断](T10_EYE_ACTIONS.md#第-132-步独立真人识别诊断)已完成，本人交回。** 本次针对两轮体验中的双眼触发问题，使用单个当前 TCN 轻闭方案 B 检查眼部取景、裁剪、图像变化、模型图像分支和时序判定。不改变识别和触发保护，双眼真人动作仍未通过。本人表示与此前顺手时相比「有一些变化」，尚不能确定具体因素。后续优先研究现有模型对不同条件的适应性。不要把当晚条件变化当成跨天试验或直接认定某一种光线是原因。

- r70 只在本人开始后只读加载当前模型，CPU 取景识别和内存模拟已结束。本人于 23:41:02 交回，摄像头、定位和面板[正常退出](C:/rightpad-artifacts/test-results/20261229-face-portable-r70/evidence/release.log)，已复核。个人统计与具体判读只留在对话中。r70 不可重开。r71 只运行原程序的[无设备构造回归](C:/rightpad-artifacts/test-results/20261229-face-portable-r71/evidence/verify.log)。没有访问个人示范、留图、重新采样、训练、修改个人模型和动作设置、接键、部署或操作 F7、Steam Input 和手机。本次授权已用完。新的检查或实施按后续明确授权安排。

**2026-12-29 23:31 · [第 13.2 步独立程序真人体验](T10_EYE_ACTIONS.md#独立程序现场与复核)已两次主动交回，双眼真人触发仍未通过。** [DeskTrial](../windows/Rightpad.Face.DeskTrial/Rightpad.Face.DeskTrial.csproj)复用紧凑动作面板和原触发保护，按本人点击只读加载当前 TCN 轻闭方案 B，Tail 2S 取景、CPU 定位和单个 CPU 时序流，只模拟内存动作。已验证实际保存、后台判定、暂停、继续、本人确认、关闭，以及新进程再次读取设置和启动。同场重开按钮及设置摘要自动比对只通过构造验证。

- [r67](C:/rightpad-artifacts/test-results/20261229-face-portable-r67/evidence/release.log) 和另获授权的 [r68](C:/rightpad-artifacts/test-results/20261229-face-portable-r68/evidence/release.log) 采集、定位及面板均正常退出，不可重开。r68 增加只读分阶段计数。[r69](C:/rightpad-artifacts/test-results/20261229-face-portable-r69/evidence/verify.log) 仅追加变化插画和构造库的顺序回放核对，未再取景。个人统计与具体判读只留在对话中。第十一阶段的体验结论不能替代本轮本人验收。
- 当前优先排查单眼意图为何没有形成有效亮灯，避免重复无诊断价值的体验。保留原判定、保护、模型和已保存的动作设置。没有留图、留示范、训练、接入真实按键、部署或改变 F7、Steam Input 和手机。两次授权均已用完，后续真人诊断、再加载、重新采样、训练、接键与部署尚未授权。

**2026-12-29 23:00 · [第 13.1 步独立桌面程序](T10_EYE_ACTIONS.md#第-131-步独立桌面程序)已完成独立工程和构造验证。** 第十二阶段已收尾。新增 Rightpad.Face.Desk 复用本人认可的双眼动作设置界面。可重复启动、显式保存或撤销双眼设置、模拟后台动作、暂停、恢复、关闭再开和异常释放。仍为内存模拟。原识别及触发保护未改。

- [r63 构造验证](T10_EYE_ACTIONS.md#桌面构造验证)只运行 Verify 版离屏 EXE 和构造 CPU 模型，设置在隔离任务内。Local 版具备主动只读加载当前 TCN 轻闭方案 B 入口，仅构建和静态检查，未运行。两版均不含摄像头或真实输入输出。按钮演练不能用于判读本人识别效果。本轮未读取个人资料、修改本人设置、取景、训练、接键、部署或操作 F7、Steam Input、手机。没有打开可见体验窗口。尚未授权下一步。

**2026-12-29 22:46 · [第 12.6 步后台真人连续性复测](T10_LOAD_STUDY.md#复测验证与现场)已完成，本人主动交回。** r59 已通过独立构造和无设备预检。本人点开始后只读加载当前 TCN 轻闭方案 B，使用 Tail 2S、CPU 定位、单个 CPU 时序流和原双眼内存单击。22:03:41 至 22:33:41 完成六个五分钟时段，收到完整汇总。采集和定位到点正常应答退出，22:46:10 本人交回并关闭面板。[释放记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r59/evidence/release.log)和桌面复核通过。个人统计与判读只留在对话中。

- 长测现已沿用短测的分段耗时、准备期等待和正式计时中断诊断。保留原识别参数、触发与过期保护和本人确认。未采集教学材料、留图、训练、切换模型、接键、启动游戏、部署或改变 F7 与 Steam Input。r59 不可重开。本轮授权已用完，后续跨天验证、实用化及真实输出均未启动。

**2026-12-29 19:39 · [第 12.5 步三分钟后台真人验证](T10_LOAD_STUDY.md#短测验证与现场)已经完成，本人主动交回。** r58 单次面板于 19:35:52 领取。本人点开始后只读加载当前 TCN 轻闭方案 B，使用 Tail 2S、CPU 定位和单个 CPU 时序流、原双眼动作模拟。19:36:22 起完成 180 秒正式窗口，收到全部分段检查点及完整汇总，19:39:33 面板关闭。采集、定位、面板和启动器正常退出，[释放记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r58/evidence/release.log)与交互桌面复核通过。个人统计与判读只留在对话中。未留图、训练、改参数或触发保护、接键、启动游戏、改 F7 或 Steam Input。不得重开 r58。短测只涵盖此次三分钟，个人 TCN 的 30 分钟连续性仍待验证。未授权复测或其他下一步。

**2026-12-29 19:22 · [第 12.4 步后台连续性排查](T10_LOAD_STUDY.md#第-124-步后台识别连续性)完成独立开发和构造验证。** 原会话对上一张有效画面的 100 毫秒期限先做检查，下一张即使本身很新也可能接续超时。已复现过期，并查明旧长测等待确认时只在最后核算覆盖。新长测沿用同一标准，正式窗口有效判定空档达到 2.5 秒或一个五分钟段覆盖已不足就提前收尾。[中断摘要](T10_LOAD_STUDY.md#长测提前结束)需本人主动交回。保留过期释放、本人确认、原识别及触发参数。未实现自动恢复。

- [r56 实钟 30 分钟插画](C:/rightpad-artifacts/test-results/20261229-face-portable-r56/evidence/study.log)无自然过期或模拟确认。[r57 离线回归](C:/rightpad-artifacts/test-results/20261229-face-portable-r57/evidence/verify.log)和[强制过期提前结束](C:/rightpad-artifacts/test-results/20261229-face-portable-r57/evidence/cutoff.log)通过。r57 真人分支仅构建、无设备预检，未领取或启动。本步未访问个人资料、未取景、未启动游戏或追踪、未接键、未动 F7 和 Steam Input。没有复现 r53 当时的具体慢点，当前 TCN 真人连续性仍待验证。若后续获准，建议先短测分段耗时，再决定是否重做长测。未授权下一步或任何现场操作。

**2026-12-29 18:23 · [第 12.3 步后台长测 r53](T10_LOAD_STUDY.md#长测现场)已结束，本人主动交回。当前 TCN 轻闭方案 B 的 30 分钟连续识别尚未通过验收。** 17:53:22 至 18:23:22 计时和资源记录完整。过期保护触发后必须本人确认，等待期间继续计时、取景和定位，不能计为有效识别。采集与定位正常应答，面板和启动器正常退出，[释放记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r53/evidence/release.log)与交互桌面复核通过。具体统计仅留在对话中。r50 和 r53 均已使用，不得重开。未授权下一轮。

**2026-12-29 17:41 · [第 12.3 步 TCN 后台长测](T10_LOAD_STUDY.md#第-123-步-tcn-后台长测)首个单次包 r50 已结束。** 准备期间出现待确认，25 秒未取得首个可计时的有效判定，摄像头与定位均已应答退出，面板正常关闭。没有进入 30 分钟计时，没有交回统计。[技术记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r50/evidence/release.log)。本人随后单独授权的修正版 r53 已用。

**2026-12-29 17:26 · [第 12.2 步《赛博朋克 2077》固定视角真人对照](T10_LOAD_STUDY.md#授权复测)已完成，本人确认场景并主动交回。** r48 经七项边界验证、主动失焦、完整双段构造和无设备预检后，按本人另行同意只复测一次。先关闭识别 60 秒，再开当前 TCN 轻闭方案 B、CPU 定位和双眼内存动作 60 秒。已收到完整汇总与关闭信号。采集、定位、逐帧助手、普通面板和启动器均已正常退出，[释放记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r48/evidence/release.log)及交互桌面复核通过。个人数据及其判断只在对话中。固定视角没有评价操作手感、识别准确率或长时稳定性。不要重开 r45 或 r48，不自动追加对照。

**2026-12-29 · [第 12.2 步固定视角对照](T10_LOAD_STUDY.md#第-122-步固定视角对照)真人 r45 两段计时结束，汇总未通过。** 17:04:40 领取。本人完成 Windows 权限确认后，程序验证停止保护和 120 次提交，实际进入关闭、开启各 60 秒。已到 `closing`，随后返回 `STOP closing 0`。没有场景确认和主动交回，没有可信的性能结论。逐帧助手退出码 0，采集和定位均正常应答退出，面板已关闭。[退出记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r45/evidence/release.log)仅含阶段和退出状态。该包已用，不得重开。

**2026-12-29 16:40 · 第 12.1 步独立构造验证完成。** [第十一阶段真人无输出体验](T10_EYE_ACTIONS.md#第十一阶段真人无输出体验)已由本人验收通过。 保留当前轻闭方案 B、识别参数、触发保护和双眼动作面板，不为这次验收重复取景或调参。Steam Input 始终开启，双手机日常输入保持 [F7](M_LIGHT_BRAKE_F7_DELIVERY.md)。面部项目独立，无真实键鼠或手柄输出，未部署。

- **[第 12.1 步无设备验证](T10_LOAD_STUDY.md#第十二阶段验证准备)已通过。** TcnLoadStudy [构造 r42](C:/rightpad-artifacts/test-results/20261229-face-portable-r42/evidence/pair.log)使用本机插画与构造专用 onset 时序流，实钟关闭、开启各 60 秒。另用虚拟时钟跑完 30 分钟，72,000 帧经过 CPU 推理，左右各 900 次模拟单击均释放，14 项异常退出通过。开启段句柄增幅触发[三分钟实钟复查](T10_LOAD_STUDY.md#三分钟实钟复查)。定位端句柄首分钟增加，随后回落，真人长测仍要观察私有内存和句柄。没有访问本人资料、取景、启动游戏或追踪。第六阶段真人数据仍只对应旧 B。

- **第 12.2 和 12.3 步现场授权均已结束。** 沿用新手机试用期间本人可操作电脑的条件，不依赖小米 14 在线。只读加载当前轻闭方案 B，未留图、训练、改参数、调触发保护、接键、部署或变更 F7、Steam Input。再做长测、跨天验证、取景、游戏追踪和真实输出均需另行授权。

- **真人端 r2 已结束。** 14:32:12 领取本次单次包。只读使用当前 TCN 轻闭方案 B，Tail 2S 与 CPU 单实例识别，复用原双眼面板和内存模拟。本人点「交给助手并关闭」。[摄像头、定位、主窗口](C:/rightpad-artifacts/test-results/20261229-face-onsetactions-r2/evidence/release.log)均于 14:33:00 前正常退出，无强制结束，主动交回与释放核对通过。未重新采样、训练、改识别或触发保护、接键、部署。个人计数与体验只在对话中判断。不要重启，未授权下一场。

- **本次临时例外。** 本人正在测试新手机，明确表示能操作电脑，暂时不考虑小米 14。本次独立体验 r2 无需小米在线，不读取接收器快照，保留普通桌面、失焦、超时与异常释放保护。[构造 r35](C:/rightpad-artifacts/test-results/20261229-face-portable-r35/evidence/verify.log)和[打包 r2](C:/rightpad-artifacts/test-results/20261229-face-onsetactions-r2/evidence/compile.log)已通过。r1 已由 r2 取代，不再使用。未改双手机系统和公共保护。

- **当前 TCN 为轻闭方案 B。** 本人已在 `C:\rightpad-personal\face` 中确认另存并启用。今后从这个可移植目录加载，无需再采样或训练。原 TCN 在同一目录保留为可回退版本，单帧旧 B 独立保留。原机加密库仍选原版，不自动同步。新增资料后可直接[一键备份](T10_PERSONAL_DATA.md#原机导出和换机恢复)，程序为新副本写入清单。
- **第十一阶段真人端。** 本人本次授权只读当前轻闭方案 B，取景做内存模拟，自动比较亮灯和动作并由本人主动交回。无重新采样、训练、接键或部署授权。[构造端 r34](C:/rightpad-artifacts/test-results/20261229-face-portable-r34/evidence/verify.log)、[真人端 r1 构建](C:/rightpad-artifacts/test-results/20261229-face-onsetactions-r1/evidence/compile.log)和无设备预检通过。14:27 首次启动时接收器在运行，但小米快照为 Disconnected，保护在单次领取、加载模型及开启摄像头前退出。未操作 F7。
- **第十一阶段纯模拟已完成。** [TcnActions r4](T10_EYE_ACTIONS.md#整合验证记录) 从构造七类分数开始，复用第 9.8 步的原 TCN 判定和第七阶段的动作设置、计时、释放。默认左眼 A、右眼 B 各单击一次，25 毫秒，无额外延时。按住、切换、恢复、连点、换眼、异常释放和同键来源检查通过。修复首帧迟到可能补发重叠单击的问题。原模拟工程也已回归。未改识别参数和触发保护。

- **已经完成。** [TcnLive r105](T10_TCN_LIBRARY.md)沿用 r4 完成三轮示范、训练、检查和自由试灯，本人确认保存并启用。r106 在原电脑新进程加载同一版并通过 CPU 试运行，在预览前关闭。可直接加载，无需为重开再训练。更早的 [TcnTrial r4](T10_TEMPORAL.md#首次完成个人训练和试灯)仅内存，已清除。旧 B 独立保留。已用场次不得重开。
- **本机资料。** 12 月 29 日 00:37:46，按本人授权已将旧 B、r105 TCN 各一份当前版导出到 `C:\rightpad-personal\face`。两份原机加密库只读，前后内容不变。[四个进程核对通过](C:/rightpad-artifacts/test-results/20261229-face-portable-r10/evidence/ExportCurrent-20261228163746202.json)，另有[只读副本复查](C:/rightpad-artifacts/test-results/20261229-face-portable-r12/evidence/CheckCopy-20261228165600128.json)。版本、成对权重、CPU 构造输入和清单均已检查。不要重复导出或为接手打开个人目录。原库与副本互不覆盖，也不自动同步。未复制历史版本、示范或评估。两次个人 TCN 训练均未保留可补学的眼图。
- **12 月 29 日 12:37 · 一键备份与恢复已交付。** [个人资料迁移.exe](../个人资料迁移.exe) 固定放在项目根目录，现用 r29 单文件版。[本人只选择目录](T10_PERSONAL_DATA.md#原机导出和换机恢复)，程序负责复制、核对、保留历次备份和恢复前资料。用上级目录恢复时取最新一份，发现损坏就停。已用构造资料测试，[实机首页七个按钮](C:/rightpad-artifacts/test-results/20261229-face-viewer-r4/evidence/home.log)核对通过。未代本人操作个人资料，未换电脑或新账户实测。副本不依赖旧账户密钥，由本人妥善保管。
- **12 月 29 日 12:27 · 迁移程序启动已修复。** 根目录初版曾解包失败，另有首页空白问题。[r25 单文件版修复记录](T10_PERSONAL_DATA.md#验收与回退)供后续交付参考。更新后须核对根目录无参数启动、默认解包位置及完整首页。
- **第 9.1 步已完成。** 本人已使用 archive r3 的 Lesson 入口完成三轮示范、确认本机保存并主动交回。摄像头、定位和面板均[正常退出](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/release.log)。该包已用，不可重开。未训练、换版、接键或部署。Lamps 分支未做真人试灯。个人内容及统计不写入工程文档。
- **第 9.2 至 9.5 步已完成。** [Ease](T10_PERSONAL_MODEL_PLAN.md#轻闭离线比较)在授权范围内只读复用第 9.1 步这一场、原独立检查和可移植当前 TCN。前两轮用于离线训练和同帧筛选，锁定候选后才用第三轮独立核对一次。r7 完成比较，r8 在前两轮复核小幅偏移的风险分类。[构造验证](C:/rightpad-artifacts/test-results/20261229-face-ease-r8/evidence/generated.log)和个人结论分开，具体推荐及个人统计留在对话。训练进程均已退出，内存候选未保存，原模型及回退保留。未取景或接键。第三轮已使用，后续不得当作全新的留出材料。
- **第 9.6 步已完成。** [Onset r1](T10_PERSONAL_MODEL_PLAN.md#轻闭方案真人试灯)用已留存的前两轮重新训练 TCN 轻闭方案 B，与单帧旧 B 分开。本人自由试灯、主动交回，[训练、摄像头、定位和面板均正常退出](C:/rightpad-artifacts/test-results/20261229-face-onset-r1/evidence/release.log)。单次包已用，不得重开。内存候选已释放，未保存或启用，不可直接加载。计数与本人手感留在对话中。
- **第 9.7 步已完成。** [Keep r23](T10_PERSONAL_MODEL_PLAN.md#轻闭方案保存与启用)沿用同一配方，从留存的前两轮重建。第三轮只做回归。本人先确认另存，24 段 CPU 输出、阶段和灯态与保存前逐帧一致，再确认启用。[训练、确认和独立重载均已退出](C:/rightpad-artifacts/test-results/20261229-face-portable-r23/evidence/release.log)。新进程核对当前配对、原 TCN 和 CPU 输出通过。只用构造模型测试来回切换。未重新试灯，不能与上次已清除的临时权重做字节比对。已用包不得重开。
- **第 9.8 步同日重开验收通过。** [Archive r4](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯) 于 12:46:56 领取 OnsetLamps 用途。按第 9.7 步的已保存版本标记核对当前 TCN，CPU 只读自由试灯。本人主动交回，[摄像头、定位和面板](C:/rightpad-artifacts/test-results/20261229-face-archive-r4/evidence/release.log)于 12:47:37 前全部正常退出。没有读取历史示范、留样、训练、写入模型、切换版本或接键。单次包已用，不可重开。12:49 本人已完成评价。个人计数与手感留在对话。同日重开和跨天适应分开判断。
- **后续边界。** 沿用[省力与眨眼取舍](T10_PERSONAL_MODEL_PLAN.md#多天联合训练与针对性补学)，暂停调参，不因偶发误触加大门槛或让本人重复测试。后续有明确收益再离线积累对照。保留防误触、防重复、保持和恢复。复用[已认可的双眼动作界面](T10_EYE_ACTIONS.md)，左右默认单击一次。新的取景、个人资料访问、训练、真实接键、部署和 Git 交付均按当轮授权。
- **运行边界。** 仅非游戏时用 RTX 4080 SUPER 离线训练。游戏中只运行一套轻量 CPU 识别，全链路不使用 GPU 计算，不训练、不并跑候选、不自动改模型。第六阶段的[游戏对照与长时运行](T10_LOAD_STUDY.md)使用旧 B。TCN 的跨天、游戏负载、长期效果及真实输入均未验收。
- **授权边界。** 项目交付只含工程资料。个人模型、示范与个人评估不得随项目推送。本人自行备份。任何历史授权均不得作为新会话的访问或执行许可。后续按当轮任务执行。[历次面部交接](#面部输入历次交接)只供查证，不作待办。
- **Git 交付边界。** 此前已将项目推送到 main 的 [`51b7abf`](https://github.com/zhqxbmgit/rightpad/commit/51b7abf46ddc1012807f6503ce77fe9e2f90f062)。随后完成的本机管理入口、原库当前版导出工具、独立试灯及留存接入、第九阶段工程、第十一阶段内存模拟和文档更新仍是本地改动。未再次提交或推送。GitHub 只存项目，个人资料仅在本机。

**2026-12-24 22:30 · F7 部署后已推送 [`f64db5e`](https://github.com/zhqxbmgit/rightpad/commit/f64db5e8eda0be443630bd38204c40d2781042a0)。** [本地、跟踪分支与远端 main 一致](C:/rightpad-artifacts/test-results/20261224-m-git-release-a/evidence/push.json)。从暂存区独立导出的交付副本构建成功，[Windows 回归 976/976](C:/rightpad-artifacts/test-results/20261224-m-git-release-a/evidence/windows-tests.log)。公开范围为已交付的接收器、相关测试、规则和技术说明。在途研究和个人资料留在本机。此次 Git 交付没有重新部署。

12 月 24 日 F7 历史资料包括[当时的开场提示词](C:/Users/zhq/.codex/visualizations/2026/12/23/01a2a37f-4c0e-7310-811a-a551e515219f/rightpad-start-20261224-F7.txt)和[当时的完整交接 66 章](C:/Users/zhq/.codex/visualizations/2026/12/23/01a2a37f-4c0e-7310-811a-a551e515219f/rightpad-handoff-20261224-F7.txt)。两份文件保存在仓库外。第 57～66 章记录 F7 交付时的决定与验收，不含随后双眼项目的进展。新会话以[当前接手状态](#当前接手状态)为准。

**2026-12-24 22:22 · [F7 Windows 正式部署完成](M_LIGHT_BRAKE_F7_DELIVERY.md)。** 本人要求直接部署，已将 `20261224-m-gain-b` 作为日常版，取代旧四模式。运行 M — 平滑轻刹，16 ms、制动 1.25、阻尼 1、250 Hz。03 稳速跟手与 01 适度减惯性原版固定 250 Hz。普通 10/10、游戏 30/30、自动切换关，灵敏度整数步长 2。旧 C_Z1 读取时内存迁移，首次正式保存前原文件保留。本人已认可 M 和界面，03 的游戏手感待本人确认。

[实际控制与收尾](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/evidence/final-audit.json)确认接收器 25840、守护 23804、双端口、原发送会话重连，小米真实移动、完整普通左键通过。独立保护演练通过，实际未回滚，任务已清理。[原版恢复包](C:/rightpad-artifacts/test-results/20261224-m-f7-daily-01/recovery/backup-20261224-221928-782/)。未修改手机、Steam Input 或驱动。以下为先前各阶段记录。

**2026-12-24 22:17 · 本人已认可新 M 16 ms 轻刹手感和界面，03 还未充分体验游戏。** 体验后按要求将[双灵敏度](RECEIVER_UI.md#普通鼠标和游戏视角双灵敏度)改为整数编辑、加减步长 2。[合并](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/panel-preview/sensitivity.png)和[分轴](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/panel-preview/sensitivity-split.png)均已验证。候选 `20261224-m-gain-b` [完整回归](C:/rightpad-artifacts/test-results/20261224-m-gain-b/evidence/windows-tests.log) 976/976，[03、01、M 对照](C:/rightpad-artifacts/test-results/20261224-m-gain-check-b/evidence/compare.log)通过。未部署，个人设置未改，r19 不含此调整。后续如需试用，另建含调整的体验版，重新预检及布防。

**2026-12-24 22:10 · [F6 体验结束并恢复日常版](M_LIGHT_BRAKE_F6_PREP.md#本次体验记录)。** 本场授权已用完，旧预检失效。小米进场和回程真实移动、左键按下和松开均通过。[核验](C:/rightpad-artifacts/test-results/mtrial-20261224-220609-981/evidence/final-audit.json)确认日常接收器 13868、守护 21516，C-Z1 20 ms 250 Hz、10/10、自动切换关。设置及身份未变，端口、连接和输出正常，临时任务清零。M 250／500、03 和 01 均实际生效。不自动重开，F7 未授权。

**2026-12-24 · [F5 运动页与运行信息](M_LIGHT_BRAKE_F5_RESULTS.md)隔离验证通过。下一步 [F6 整体验证与本人体验](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f6-整体验证与本人体验)。** 候选 `20261224-m-light-f5-b`，Windows 975/975。[新版运动页](C:/rightpad-artifacts/test-results/20261224-m-light-f5-b/evidence/panel-preview/recommended.png)已提供三模式、双频率、七项左键调节、临时应用、独立保存与恢复推荐值。4K 200% 缩放和两种小窗口离屏验证通过。[对照结果](C:/rightpad-artifacts/test-results/20261224-m-f5-check-b/evidence/compare.log)确认 03、01、M 250 Hz 推荐档逐步一致，500 Hz 两倍率终点与余量通过。未写本人设置、未开始实际试用、未部署。日常版仍为原四模式。

F5 的运动页和隔离结果见上。后续 F6 优先验收 03，再看新 M 与 01，留意 500 Hz 极慢微移。

**2026-12-24 · [F4 设置迁移与切换](M_LIGHT_BRAKE_F4_RESULTS.md)隔离验证通过。** 候选 `20261224-m-light-f4-d`，Windows 974/974。[本人设置副本](C:/rightpad-artifacts/test-results/20261224-m-light-f4-d/evidence/upgrade.log)只有模式转为 SmoothBrake 和新增 smoothBrake 七项，旧版可读取备份。[对照结果](C:/rightpad-artifacts/test-results/20261224-m-f4-check-d/evidence/compare.log)确认 03、01、250 Hz 推荐档逐步一致。未写本人设置、未实测桌面或游戏、未部署。日常版仍为原四模式。

**2026-12-24 · [F3 参数与双频率](M_LIGHT_BRAKE_F3_RESULTS.md)引擎离线通过。** 独立候选 `20261224-m-light-f3-f`，Windows 970/970。[对照结果](C:/rightpad-artifacts/test-results/20261224-m-f3-check-f/evidence/compare.log)确认 250 Hz 推荐档、03、01 逐步一致。两频率各 584 个边界场景通过，10/10、15/15 各 131 个完整场景终点与余量通过。极慢微移样例中 500 Hz 首步比 250 Hz 晚 18 ms，F6 交本人试用。

**2026-12-24 · [F2 推荐档移植](M_LIGHT_BRAKE_F2_RESULTS.md)离线通过。** 新 M 已编入独立候选 `20261224-m-light-f2-a` 的正式运动引擎，通过本地 `MotionProfile.SmoothBrake` 测试。

[对照结果](C:/rightpad-artifacts/test-results/20261224-m-f2-check-a/evidence/compare.log)确认新 M 250 Hz 下 10/10、15/15 与 r16、r15 输出一致，03／01 两层回归均通过。仅旧体验版首次落指前的选档空重置单列核对。Windows 965/965。F3 必须保持 250 Hz 推荐档对齐，500 Hz 单独适配。03、01 继续固定 250 Hz。

**2026-12-24 · [F1 改造前基准](M_LIGHT_BRAKE_F1_BASELINE.md)已完成。** 已找回 03／01 原始输入，四个归档版本各 63 次接触、43,410 步均零错误。已封存[基准清单](C:/rightpad-artifacts/test-results/20261224-m-light-f1/manifest.json)，后续候选单独输出，勿覆盖基准。

**2026-12-24 · [M — 平滑轻刹正式改造计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md)。** 以下为已确定的产品目标，早期只针对可见光标和保留旧 C-Z1 的研究范围已结束。

目标顺序为 **M — 平滑轻刹、03 — 稳速跟手、01 — 适度减惯性原版**。03 是本人最重要的游戏模式，长期保留，优先锁定改造前输出。01 暂时保留，两档均维持原算法和固定 250 Hz。原 M-R1、C-Z1 迁移为新 M 推荐参数，旧模式不再提供入口。原选 03／01 的继续保留选择。保留个人灵敏度、双灵敏度开关及其他设置，不改手机 M。

新 M 对照 r15 的 A 档和 r16 单档，16 ms、轻刹 1.25、阻尼比 1、12 ms 重建，桌面和游戏均无额外滑行。完整高级调节，只设一个「恢复推荐值」。默认 250 Hz，保留手动 500 Hz、进程重启复位。500 Hz 和高级参数已完成指定离线检查，尚待本人验收。实际体验、独立恢复保护和日常部署分别按当轮授权执行。

**2026-12-24 19:22 · 轻刹 16 ms、灵敏度 10/10 单档 r16 体验已结束，日常版已恢复。** 本人点「结束」，[浮窗记录](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/desktop.jsonl)约 11.6 秒，[运行日志](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/diagnostics/flight-recorder.log)确认轻刹 1.25、16 ms、250 Hz、10/10，自动切换关闭。本人随后确定 16 ms 轻刹作为新 M 的推荐手感。未授权重开或部署。

[进场](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/input.json)和[回程](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/post-input.json)小米真实移动、左键按下和松开通过，分别 121、144 次移动输出。[日常核验](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/evidence/final-audit.json)确认 C-Z1、20 ms、250 Hz、10/10，设置及身份不变。接收器 24628、守护 26080、双端口、连接正常，鼠标和手柄输出失败为零，临时计划任务已清理。

沿用 r15 运动实现，单独生成[单档入口](C:/rightpad-artifacts/test-results/20261224-mtrial-r16/overlay/TrialEntry.cs)和[浮窗](C:/rightpad-artifacts/test-results/20261224-mtrial-r16/evidence/desktop-1.png)。系统默认 SDK 不匹配，改用项目便携 SDK 10.0.404 完成构建。[专项回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r16/evidence/trial-tests.log)含 10/10 下 112 条路径及假输出 11 → 110 计数，[Windows 961 项通过](C:/rightpad-artifacts/test-results/20261224-mtrial-r16/evidence/windows-tests.log)。[上一轮临时包备份](C:/rightpad-artifacts/test-results/20261224-mtrial-r16/evidence/temporary-install.json) · [独立保护失联演练](C:/rightpad-artifacts/test-results/mtrial-20261224-192047-579/probe-timeout.json) · [切换与恢复备份记录](C:/rightpad-artifacts/test-results/mtrial-20261224-192152-894/plan.json)。临时目录 r3 现为 r16，原预检已随日常实例变更失效。

**2026-12-24 19:05～19:06 · 轻刹四档平滑体验 r15 已结束，日常版已恢复。** 本人主动结束，本轮开始授权已用完，不自动重开。本人反馈 15/15 时 16 和 20 ms 接近，略偏 16 ms，20 ms 也基本满意。8 和 12 ms 横向抖动、过敏、微调困难。偏好快速减速且收尾略柔和。

[浮窗切档记录](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/desktop.jsonl)与[临时运行日志](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/diagnostics/flight-recorder.log)确认 89 秒内按 20 → 8 → 12 → 16 → 8 ms 体验了全部四档。下列时长含停留和操作浮窗，不能推断偏好。20 ms 约 40 秒，8 ms 两次合计约 21 秒，12 ms 约 14 秒，16 ms 约 13.5 秒。

[进入确认](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/input.json)和[回程确认](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/post-input.json)均通过小米真实移动、普通左键按下和松开，分别记录 156、98 次移动输出。[恢复核验](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/evidence/final-audit.json)确认原日常版 C-Z1、250 Hz、10/10 设置及身份一致，接收器 28632、守护 20312、双端口和连接正常，鼠标与手柄输出失败为零，临时计划任务为零。未部署四档到日常版。

[临时构建](../tools/Rightpad.MTrialLightTau/Build.ps1)及[浮窗](C:/rightpad-artifacts/test-results/20261224-mtrial-r15/evidence/desktop-1-0.png)沿用 r14 轻刹，四档只改[平滑时间](../tools/Rightpad.MTrialLightTau/LightTau.cs)，从左到右为 20、16、12、8 ms。四档均为轻刹 1.25、阻尼比 1、12 ms 重建、250 Hz、临时灵敏度 15/15，关闭自动切换和额外滑行，共用剩余距离限制、逐轴停点保护和静止递减收尾。日常版 C-Z1 的参数范围和个人设置未变。进入时核对 20 ms 轻刹，回程核对原日常版。

[专项记录](C:/rightpad-artifacts/test-results/20261224-mtrial-r15/evidence/trial-tests.log)确认 20 ms 与 r14 轻刹在 112 条模拟输入上逐次输出一致。四档合计 448 条急停与抬指、384 条不同速度和起始时刻的急停与折返、240 组衔接边界均通过，Windows 961/961 通过。

[上一轮三档包备份及更新](C:/rightpad-artifacts/test-results/20261224-mtrial-r15/evidence/temporary-install.json) · [预检](C:/rightpad-artifacts/test-results/mtrial-20261224-190145-866/inspected.json) · [独立保护演练](C:/rightpad-artifacts/test-results/mtrial-20261224-190145-866/probe-timeout.json) · [本轮切换与备份记录](C:/rightpad-artifacts/test-results/mtrial-20261224-190435-404/plan.json)。本次使用候选 `20261224-mtrial-r15` 和临时目录 `20261224-mtrial-r3`。原预检已随日常实例变更失效。

**2026-12-24 18:48～18:49 · 三档体验 r14 已结束，日常版已恢复。** 本轮开始授权已用完，不自动重开。本人感觉轻刹似乎更好，肉眼难分。

[仅保护与轻刹离线对照](C:/rightpad-artifacts/test-results/20261224-mtrial-r14-compare-1/evidence/comparison.md)使用相同 r14 程序和 12 月 18 日小米 14 存档。刚才的 34 秒记录没有逐点触摸坐标。及时送达时，99 笔最终位移均相同，82 笔同时结束，17 笔轻刹晚 4 ms。20 组高速合成折返中轻刹 18 组少向前走，20 组直线急停两档均无越界或回拉。建议保留 1.25 轻刹为首选候选，未认定点击率更高，未授权正式部署。

[本轮体验](C:/rightpad-artifacts/test-results/mtrial-20261224-184746-694/desktop.jsonl)约 34 秒，本人点「结束」。原版、仅保护、轻刹依次生效，两次切档等待 172 和 174 ms。[运行记录](C:/rightpad-artifacts/test-results/mtrial-20261224-184746-694/diagnostics/flight-recorder.log)确认三档都使用 20 ms 平滑。[进场](C:/rightpad-artifacts/test-results/mtrial-20261224-184746-694/input.json)和[回程](C:/rightpad-artifacts/test-results/mtrial-20261224-184746-694/post-input.json)空白窗均通过小米真实移动、左键按下和松开。[恢复核验](C:/rightpad-artifacts/test-results/mtrial-20261224-184746-694/evidence/final-audit.json)确认日常 C-Z1 250 Hz、10/10、自动切换关闭，PID 27240、守护 20040，双端口、发送会话、程序、设置和身份正常，临时任务 0。

[本轮临时构建](../tools/Rightpad.MTrialProtection/Build.ps1)只包含[原版、仅保护、轻刹](C:/rightpad-artifacts/test-results/20261224-mtrial-r14/evidence/desktop-1-0.png)。三档均为 20 ms 平滑、阻尼比 1、12 ms 重建、250 Hz，体验时固定灵敏度 15/15、关闭自动切换。原版 C-Z1 保留滑行。仅保护和轻刹共用剩余距离限制、逐轴终点保护、静止递减收尾，抬指只补足已有位移。两者唯一的运动参数差异为制动力度 1.00 和 1.25。请本人判断加 25% 刹车的实际价值，暂不改日常版。

[专项验证](C:/rightpad-artifacts/test-results/20261224-mtrial-r14/evidence/trial-tests.log)直接对照 r13 的轻刹，112 条模拟轨迹的逐次输出时间及两轴位移完全一致。两个保护档合计 224 条合成急停轨迹未越过终点或回拉。真实手感待本人确认。Windows 回归 961/961 通过。

[上一轮临时包已备份](C:/rightpad-artifacts/test-results/20261224-mtrial-r14/evidence/temporary-install.json)。[恢复预检](C:/rightpad-artifacts/test-results/mtrial-20261224-184530-691/inspected.json)、[双进程失联演练](C:/rightpad-artifacts/test-results/mtrial-20261224-184530-691/probe-timeout.json)和[日常版核验](C:/rightpad-artifacts/test-results/mtrial-20261224-184530-691/evidence/final-audit.json)均通过，未实际切换或回滚，预检任务已清理。

**2026-12-24 18:34～18:36 · 四档制动体验 r13 已结束，日常版已恢复。** 本轮开始授权已用完，不自动重开。本人反馈轻刹力度刚好，没有明显副作用，轻、中、强刹之间区别很小，但都明显区别于原版。保留 r13 轻刹作为已认可的对照。

[本轮体验](C:/rightpad-artifacts/test-results/mtrial-20261224-183338-634/desktop.jsonl)约 2 分 07 秒，本人点「结束」。9 次切换全部生效，等空闲耗时 127～189 ms。[运行记录](C:/rightpad-artifacts/test-results/mtrial-20261224-183338-634/diagnostics/flight-recorder.log)确认四档均为 20 ms 平滑。[进场](C:/rightpad-artifacts/test-results/mtrial-20261224-183338-634/input.json)和[回程](C:/rightpad-artifacts/test-results/mtrial-20261224-183338-634/post-input.json)空白窗均通过小米真实移动、左键按下和松开。回到日常版时接纳新发送会话，随后通过回程实测。[恢复核验](C:/rightpad-artifacts/test-results/mtrial-20261224-183338-634/evidence/final-audit.json)确认日常 C-Z1 250 Hz、10/10、自动切换关闭，PID 23248、守护 27084，双端口、程序和设置正常，临时任务 0。

[临时构建](../tools/Rightpad.MTrialBrake/Build.ps1)的[浮窗](C:/rightpad-artifacts/test-results/20261224-mtrial-r13/evidence/desktop-1-0.png)为原版、轻刹、中刹、强刹。四档都用原版 20 ms 平滑、12 ms 重建、250 Hz、阻尼比 1、追赶加速度上限 16 万、速度上限 15000，临时 15/15、关闭自动切换。原版 C-Z1 保留滑行。[新三档](../tools/Rightpad.MTrialBrake/Brake.cs)对原速度方向的减速分量分别用 1.25、1.75、2.40 倍，附加制动最多减到零。另共用剩余距离限制和逐轴终点保护。抬指只完成已产生的位移。均只在临时包内生效。

[首版 r12](C:/rightpad-artifacts/test-results/20261224-mtrial-r12/evidence/windows-tests.log)极快斜划后按住 600 ms 仍未走完，未使用。r13 在重建目标不变满 8 个周期且朝向终点的速度足够时，用最多 20 步递减收尾。新移动即回到正常追赶，同点抬指接着收尾，保持接触有效。[专项检查](C:/rightpad-artifacts/test-results/20261224-mtrial-r13/evidence/trial-tests.log)逐次核对三档共 336 条合成急停轨迹，未越过终点或回拉，位移合计正确。折返、抬指和再次接触等检查通过，Windows 961/961 通过。仍需本人判断有无拖尾或刹车过重。

[旧临时包备份和更新记录](C:/rightpad-artifacts/test-results/20261224-mtrial-r13/evidence/temporary-install.json)。[独立预检](C:/rightpad-artifacts/test-results/mtrial-20261224-183120-638/inspected.json)、[双进程失联演练](C:/rightpad-artifacts/test-results/mtrial-20261224-183120-638/probe-timeout.json)和[日常版核验](C:/rightpad-artifacts/test-results/mtrial-20261224-183120-638/evidence/final-audit.json)通过。

**2026-12-24 18:17～18:21 · 四档减惯性临时版 r11 已结束，日常版已恢复。** 本轮开始授权已用完，不自动重开。本人明确反馈 8 ms 强力档惯性反而最大，有弹簧感且严重冲过头。已核对运行记录，档位映射正确。下一轮按本人要求保留 20 ms 平滑，直接测试刹车。

[本轮临时构建](../tools/Rightpad.MTrialInertia/Build.ps1)和[四档实现](../tools/Rightpad.MTrialInertia/TrialMotion.cs)只在独立目录生效。[浮窗](C:/rightpad-artifacts/test-results/20261224-mtrial-r11/evidence/desktop-1-0.png)从左到右为原版 C-Z1、轻度、中度、强力，平滑时间分别为 20、16、12、8 ms。原版保留滑行，其余只补完已有位移。四档都用 12 ms 重建、250 Hz、加速度上限 16 万、速度上限 15000、阻尼比 1，临时灵敏度 15/15，自动切换关闭。正式参数范围和设置未改。[专项](C:/rightpad-artifacts/test-results/20261224-mtrial-r11/evidence/trial-tests.log)与 Windows 961/961 通过。[旧临时包已备份](C:/rightpad-artifacts/test-results/20261224-mtrial-r11/evidence/temporary-install.json)，原临时目录当时更新至 r11。

[独立预检](C:/rightpad-artifacts/test-results/mtrial-20261224-181510-433/inspected.json)通过，已核对恢复包和目标，[双进程失联演练](C:/rightpad-artifacts/test-results/mtrial-20261224-181510-433/probe-timeout.json)约 9.15 秒识别到超时，未触发实际恢复。正式体验另做备份并布防。[桌面记录](C:/rightpad-artifacts/test-results/mtrial-20261224-181712-030/desktop.jsonl)共约 3 分 43 秒，四档均生效，7 次切换均完成，本人点「结束」。[进场](C:/rightpad-artifacts/test-results/mtrial-20261224-181712-030/input.json)和[回程](C:/rightpad-artifacts/test-results/mtrial-20261224-181712-030/post-input.json)空白窗均通过小米真实移动、左键按下和松开。[恢复核验](C:/rightpad-artifacts/test-results/mtrial-20261224-181712-030/evidence/final-audit.json)确认日常 C-Z1 250 Hz、10/10、自动切换关闭，PID 23952、守护 3268，两个端口和原发送会话正常，设置与身份一致，临时任务 0。

**2026-12-24 18:04～18:09 · 四档桌面自由体验已结束，日常版已恢复。本人反馈「差别不明显」。** 本人希望直接减少惯性，用实际操作选手感。停止理论研究、细微调参和长问卷。未经新的开始指令不重开，不按最后停留的档位推断偏好。

[临时版 r10](../tools/Rightpad.MTrialA/Build.ps1)使用小米 14、灵敏度 15/15、关闭自动切换。[原版 C-Z1](../tools/Rightpad.MTrialA/TrialMotion.cs)保留滑行，8 ms／16 万、12 ms／24 万、12 ms／32 万只完成已产生的位移。三款共用临时抬指收尾，按 4 ms 更新，用 16 个递减权重分配余量，大位移受原速度上限约束。手感差异不明显，未选定正式方案。专项与 Windows 961/961 通过。本轮只更新已备份的临时目录，正式包、设置和手机未改。

[桌面记录](C:/rightpad-artifacts/test-results/mtrial-20261224-180336-630/desktop.jsonl)共约 4 分 57 秒，四档均实际生效，9 次切换，最久等空闲约 7.5 秒。本人点「结束」。[回程检查](C:/rightpad-artifacts/test-results/mtrial-20261224-180336-630/evidence/final-audit.json)确认日常 C-Z1 250 Hz、10/10、自动切换关闭，PID 28016、守护 20200、两个端口和原发送会话、设置及身份一致，空白窗真实移动和一次完整左键通过，临时任务 0。此前预检及本轮启动授权已用完。

**此前记录 · [M 模式第四轮 A-P6 高速追随、急停、折返与微调](M_MODE_A_P6_RESULTS.md)已完成，零款晋级。A-P7、P17 当时暂缓。** [本人最新三组取舍](M_MODE_A_P1_PLAN.md#本人最新取舍)优先于早期延迟目标。可见光标固定 15/15，原 C-Z1 整体延迟基本满意。保留移动平滑和柔和停感，可接受起步稍直接。优先解决高速落后、停后前冲越过小目标又回收、轻微摆动和反向微调。三种定位动作都要保留，减少额外修正和落指。无需重复问卷。

**A-P6 离线结果，后续自由体验见上。** [A-P3 归因](M_MODE_A_P3_ATTRIBUTION.md)及 [A-P5 等价验证](M_MODE_A_P5_IMPLEMENTATION.md)继续适用。[8 ms 等待](M_MODE_A_P6_RESULTS.md#等待缩短到-8-ms)在 300／400 及时急停时落后配对中位减少约 18／24 计数，微调首步提前 4 ms，批送下 88 个高速转向条件回摆或侧漂超限。[24 万加速度上限](M_MODE_A_P6_RESULTS.md#加速度上限提高到-24-万)在 600 及时折返反向提前 18 ms，但三档送达共 96/96 对切角超限，直线急停 48 ms 后余程也退步。按[事先登记的条件](M_MODE_A_P4_PROTOCOL.md#首轮矩阵)不测 20 万或组合，不继续扩参数。[证据用 r3/m2/s1](M_MODE_A_P6_RESULTS.md#原始证据与复现)。该阶段仅隔离合成按住诊断，未给新方案做完整收尾、个人回放或体验，未改日常输入或 Git 交付。

**第三轮 [P16 独立复核](M_MODE_P16_RESULTS.md)已完成，[选零款](M_MODE_P16_SELECTION.json)。** [P15 冻结](M_MODE_P15_FREEZE.json)的 B2-20-80 只作研究对照。及时送达跟随 38 ms，C 为 50 ms。0.25 回调 480 对首步均晚于 C，中位差 +30 ms，立即折回的 240 个斜向条件中有 96 个无可见反向。模拟点按重叠 36/96，不能推算误点率。[P14 边界](M_MODE_P14_IMPLEMENTATION.md) · [P15 按住诊断](M_MODE_P15_RESULTS.md#a-按住诊断) · [P16 复算证据](M_MODE_P16_RESULTS.md#证据与复现)。旧 A1 等没有完整抬指契约，不能直接试用。

**[P11 本人反馈](M_MODE_P11_RESULTS.md) · [P12 第三轮计划](M_MODE_P12_PLAN.md) · [P13 C-Z1 机制分析](M_MODE_P13_ANALYSIS.md)**　第二轮甲 M-C、乙 Z-16 几乎感觉不到差别，均不如同档原版 C-Z1。本人确认 **15/15 刚刚好**。当时对 C 的稳定性基本满意，仍觉延迟和惯性明显。希望兼顾精准定位和 C 的稳定感，重点解决接近目标时左右晃、往回修正又过头。本人可接受的离线持续跟随范围为 30～45 ms，前提是稳定性达到 C 的水平。两组答复已记录，无需重问。

P10 中 C 使用 τ20、250 Hz。D8、τ20、4 ms 步长下匀速浮点滞后约 44 ms 是方程推算，原版 C 的 P7 整数过线中位数为 50 ms，两者口径不同。不能直接推断收益。

**2026-12-24 15:25 · [M 模式 P10 第二轮桌面体验](M_MODE_P10_RESULTS.md)由本人点「结束」，已回日常版，小米真实移动和左键按下、松开均通过。** 统一 15/15 的甲 M-C、乙 Z-16、原版 C-Z1 共体验约 7 分 17 秒，12 次切换均生效。当场没有目标命中率或真实桌面同速配对。

**[P5 第二轮平滑与稳定性研究计划](M_MODE_P5_PLAN.md)**　[本人补充](M_MODE_P4_RESULTS.md#本人后续反馈)首轮「差不多」指两组仍抖、难控制，18 偏快、容易过头，乙没感到明显拖手。本人认为同速均不如 C-Z1，现场未做同速配对。看重轨迹稳定、起步柔和、停稳和反向干净，允许削弱极短细碎往返，保护主动微调。选项已确认，无需重问。

**[P10 回程核验](C:/rightpad-artifacts/test-results/mtrial-20261224-151714-225/post-final.json)**　恢复当时正式 PID 10812、守护 23272，双端口和新实例已核实。日常 C-Z1 250 Hz、10/10、自动切换关闭，程序、设置和身份一致，临时任务 0。保留 [P9 受测包与预检记录](M_MODE_P9_PREP.md)。本轮已结束，旧预检号不能用于恢复后的新实例。

[P8 独立复核](M_MODE_P8_RESULTS.md)与[第二轮名单](M_MODE_P8_SELECTION.json)　甲跟随较早、快速抬指后更早收尾。乙移动侧偏更小。两者低频摆动仍不及 C，抬手补移多于首轮乙。99 笔离线终点与原版 M0 一致，不能推断点击准确性。两轮甲乙指代不同。

**2026-12-24 12:58 [P4 桌面自由体验](M_MODE_P4_DESKTOP.md)由浮窗结束，恢复日常版并通过小米真实移动和左键检查。** 时限 15 分钟，实际约 103 秒。甲原版 M-R1、乙 M5-L24 都是 18/18，乙实际生效约 6.7 秒，首次切组等待约 6.1 秒。r5 原日志当前组字母写反，已另存校正副本。r6 修复日志并通过隔离回归，未再接管。恢复时为 C-Z1 250 Hz、普通 10/10、自动切换关闭。未授权再次启动。

**2026-12-24 [P4 首轮同档短测](M_MODE_P4_RESULTS.md)现场投票「差不多」。** 甲乙各完成 5 项。甲 9.17 秒、乙 14.29 秒，乙的两次出圈再进入集中在右上宽带和右下移动。单轮、起点不同，未定最终灵敏度。已恢复日常版并通过小米真实移动与左键复测，临时任务已清理。

[P3 离线筛选与复核](M_MODE_P3_RESULTS.md)只有 M5-L24 入围。M8 后每 1 ms 取一点，24 ms 跨度共 25 点等权平均，保留 Q0-C。18/18 下 192 对可比合成路线侧偏降幅中位数 24.83%，5 Hz 仅 2.58%，30 Hz 达 69.92%。未达到整体 50%～70% 的探索目标。96 对未限幅主场景的起步半程、跟随、持续换向中位数 45 / 21 / 17 ms，C-Z1 250 Hz、Tau 20 为 70 / 50 / 39 ms。均为模拟时序。

[P1 动作与分组](M_MODE_P1_ANALYSIS.md) · [P2 回放](M_MODE_P2_ALGORITHMS.md) · [评价约定](M_MODE_P3_PROTOCOL.md) · [冻结记录](M_MODE_P3_FREEZE.json)。先分析 26 项，冻结后复核另 34 项。及时送达、18/18 下，99 笔最终整数位移和两轴极值与原版 M 一致。保留组 32 项可量局部偏移，29 项变小。**末次抬手后仍有输出的任务从 3/34 增至 8/34**，4-04 第三笔在抬手后又用 22.63 ms 走了 45.59 计数。极短折返也会被压缩。尚不能确认真实命中率、省力程度或最佳增益。P4 同档短测已完成，精确点击和长期体验仍未验证。

研究对象是接收器「运动」页的 M 直接模式，仅用于可见光标。早期探索 15～20，现按本人反馈固定 **15/15** 做研究，日常设置保持原值。重点减少慢移微调和快移时的侧向晃动，响应延迟须低于本人使用的 C-Z1。保留向右下移动时先往右上滑、再向左下折回的[日常走法](USER_PREFERENCES_AND_WORKFLOW.md#右手单指的舒适活动范围)。静止与点击保持现状，不依赖双灵敏度自动切换，不改手机 M、C-Z1、01 或 03。

**2026-12-23 23:08 [普通鼠标和游戏视角双灵敏度](RECEIVER_UI.md#普通鼠标和游戏视角双灵敏度)已更新 Windows 日常版。** 按本人要求直接部署已通过回归的 04 版。交付时自动切换保持关闭，普通值继承 10.0 / 10.0，游戏预填 30.0 / 30.0，C-Z1 250 Hz。保留原有滑行和残余运动。开启并保存后，确认菜单即让同笔新位移回普通，确认视角后只允许下一笔升档。无需指定游戏。完全自绘且没有可观测变化的菜单仍有误判风险。未启动游戏，自动切换开启后的现场识别和本人手感待验收。见[运动契约](MOTION_ENGINE.md#双灵敏度的输入边界)。

交付快照见[最终核验](C:/rightpad-artifacts/test-results/daily-dualgain-20261223-2306-a/final-audit.json)、[小米实测](C:/rightpad-artifacts/test-results/daily-dualgain-20261223-2306-a/input.json)和[恢复包](C:/rightpad-artifacts/test-results/daily-dualgain-20261223-2306-a/recovery/backup-20261223-230636-135/)。独立交互检查和备用保护通过后，旧进程 19544 与守护退出，双端口释放。新实例 19132、守护 29524、正式 DLL 与端口已核对。小米原会话先连上，随即同地址新发送会话获接纳，空白窗移动、左键按下与松开通过。设置和接收器标识未变，未改手机、Steam Input 或游戏。临时保护已清理。未触发实际回滚。

本机产物根下 `test-results/20261223-dualgain-04/evidence` 保存构建、离屏界面、模拟输出和日志。最终 962 项全过，含默认回归 961 项和 1 项额外归档回放。早期 02 的两项旧字段数量断言失败已保留，03 修正并复测，04 增加 GUI 保存至模拟 HID 的回环。十段《地平线 西之绝境》历史观察共 142,225 条，首次坐标变化前视角 11/11、菜单 8/8，返回 12/12，留在菜单 10/10，详见 `view-replay.txt`。这些标注不等于真实 DOWN 或游戏兼容保证。

**2026-12-22 [运动页增加 01 和 03](RECEIVER_TOUCH_MODE.md)。** 按本人要求，Windows 日常接收器加入临时版已试过的 **01 适度减惯性原版** 和 **03 稳速跟手**。保留 M-R1 和原版 C-Z1，交付时仍选中 C-Z1 250 Hz。未改两部手机、灵敏度或 Steam 右摇杆死区。原版 C-Z1 下本人报告的慢推偶发停顿仍待研究，本次未调整算法消除停顿。

本机产物根的 test-results 下，20261222-daily-0103d 保存构建和验证（953 项全过，63 次接触、43,410 步两档参考输出逐步一致）。daily-0103-20261222-185624-204 保存独立布防、切换、真实移动和左键按下松开、final-audit.json 以及 recovery 下的旧版恢复包。切换时已核对正式 DLL、守护、双端口和小米原发送会话自然重连。两档在正式版本的实际游戏体验待本人验收。

**2026-12-21 [普通触控板低速连续运镜](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#原始触点湖景体验与柔和阻尼取舍)。** 本人确认修复后的湖景正常，在 17 项原始触点手感中「最喜欢柔和阻尼 最接近我的目标」。保留柔和阻尼原版作研究参照（时间常数 28 ms、重建 12 ms、250 Hz、整数输出）。**日常版仍为 C-Z1，未批准替换或部署。**

**[柔和阻尼之后想改善什么](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#柔和阻尼之后想改善什么)。** 本人先选「BCEI」，再补「加上A」。希望 A 更有重量感、B 起步变速与收停自然、C 放松后容易持续匀速、E 更接近专业云台、I 用不同手感亲自比较。五项为多选，未排序。已核对[与 C-Z1 的区别和同笔回放](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#柔和阻尼与-c-z1-的区别)。短时起伏可缓和，持续稳速仍待解决。尚未单独验证时间常数的作用，[不同重量和运动过渡](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#尚未试过的动力学建议)仅为建议。

**[柔和阻尼三组对照](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#柔和阻尼三组对照暂停)暂停。** 本人反馈「我没感觉到区别 先不研究这个」。8 段自由运镜覆盖 5 种不同配置，均为整数输出，不能推断本人比较过小数输出。先放下重建时间、计算方式和输出精度，不补测、不自动推进其他小节。电影云台感、低速与极低速连续运镜及游戏主动控制仍是目标。[同笔控速 C ＞ D ＞ B ＞ A](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#85-后确认的控速偏好)与此前各组优先级按各自题意保留。Xbox 右摇杆专题继续暂停。

**[本轮已恢复日常输入](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md#试用收尾与恢复)。** 临时接收器已退出，日常接收器、产品守护、两个 UDP 端口及小米 14 移动和左键按下松开复测通过，临时任务已清理。本人要求先准备好，说「开始」再打开。既往试用、切换及采集授权不延续。

[2026-12-21 普通触控板完整接手提示词](C:/Users/zhq/.codex/visualizations/2026/12/20/01a2931c-2d26-73e0-8a50-ef678120edca/rightpad-touchpad-handoff-20261221.txt)包含项目背景、个人操作条件、历次优先级、湖景版本与证据。8.5.7 已有讨论，后续按本人当轮指示接续。

**2026-12-18 18:51 已结束 [V3-A 标准右摇杆](FINGER_STUDY.md#v3-a-标准右摇杆独立体验版)临时体验，恢复日常原版。** [最终核验](C:/rightpad-artifacts/test-results/20261218-v3a-standard-live01/final.json) · [小米空白窗实测](C:/rightpad-artifacts/test-results/20261218-v3a-standard-live01/verify-5f16d679/input-smoke.json)。已核实正式程序与加载的 DLL、产品守护、两个 UDP 端口、设置及小米布局。C-Z1 250 Hz，普通 M 为 LSUp。小米光标移动 338 像素，左键按下和松开正常，鼠标和手柄输出失败均为 0。两项临时任务和本次 V3-A 窗口登记已清理，备份及证据保留。本次游戏手感尚未收到反馈。以后试用须重新核实现场并独立布防。

**2026-12-18 [V2-A 首次实机体验反馈](FINGER_STUDY.md#v2-a-首次实机体验反馈)。** 在《地平线 西之绝境》中本人感觉「难以控制，过于灵敏」，最明显的是「已经在转了，稍微动一下就忽快忽慢」。优先关注持续运镜中的速度变化。模拟器小幅停圈成绩不能代表游戏内稳速能力。尚未修改参数。

**2026-12-18 18:28 已结束 V2-A 标准右摇杆临时体验，恢复日常原版。** [本轮恢复核验](C:/rightpad-artifacts/test-results/20261218-v2a-standard-live01/final.json) · [小米空白窗实测](C:/rightpad-artifacts/test-results/20261218-v2a-standard-live01/verify-5fb57753/input-smoke.json)。已核对实际加载的日常 DLL、产品守护、两个 UDP 端口、个人设置和小米布局。恢复 C-Z1 250 Hz，普通 M 为 LSUp。小米移动 338 像素，左键按下与松开正常，鼠标及手柄输出失败均为 0。两项临时任务和本次游戏窗口登记已清理，备份与证据保留。以上为本次恢复时的快照。以后试用须重新核实现场并建立独立保护。

**无障碍开发目标。** 用户因瘫痪长期卧床，所有软件开发都是为了让自己能无障碍地操作电脑、玩游戏。用户平时佩戴呼吸机口鼻面罩，头部只能轻微抬起，面部运动基本正常。

**小米 14 是用户控制这台 Windows 电脑的唯一方式。** 右手在竖屏小米上用一根手指，在很小的舒适范围内移动光标、单击和转视角。左手用三星，只能在同一块整屏触控区单击、双击和原地按住，无法滑动。开始前看一眼手机连接状态，使用时只看电脑。设置要能只用鼠标左键完成；玩游戏依靠 Steam Input 映射，须保持启用。[长期操作条件](#21-实际操作方式)

**右手最轻松的滑动方向是左下 ↔ 右上。** 以竖屏小米 14 为准，舒适活动范围近似沿这个方向倾斜的狭长椭圆。**向左上和右下都非常困难，只能刻意挪一点点。** 需要移动较远时通常要反复抬指。测量中这两个方向的位移不能当作日常舒适行程。水平和垂直滑动也比较困难。想水平向右时，手指容易向右上偏，需要刻意纠正。**用户不太能适应旋转坐标系。** 右摇杆优先保留原有方向对应关系，有意向右上推时仍对应右上。设计手势和评估摇杆手感时，先看[各方向的实际操作条件](USER_PREFERENCES_AND_WORKFLOW.md#右手单指的舒适活动范围)。

**2026-12-18 右手单指测量。** [独立工具与实测记录](FINGER_STUDY.md)已完成第一阶段三轮六项和第二阶段五轮八方向。第五轮用户明确「不刻意费劲」，左上、右下分别仅移动约 3.50、2.72 个估算手机像素，右下实际向下约 0.39 像素。每项仅一次，不能作为稳定行程或校准值。尝试水平向右时，滑动中已出现上偏。第三至五轮右与右上首次达到约 40 像素时分别仅差 0.34°、1.51°、1.05°。第四轮左与左下起步时也比前三轮更接近。用户不确定第三轮行程变化的原因，记录显示落点接近时行程也能明显不同。未据此调整摇杆或日常输入。

**2026-12-18 日常鼠标移动测量。** [前三轮实测及回放](FINGER_STUDY.md#三轮日常移动结果)和[第四轮左上与右下](FINGER_STUDY.md#第四轮左上与右下)合计 32 个目标、62 次落指。独立工具 r4 的 `--targets-diagonal` 交替显示左上和右下，另保留 `--targets` 与 `--targets-b`。用户确认平时移向右下会先向右上再向左下折回，有时特意靠屏幕边缘折回。折返可能出现在后续接触。四轮左上、右下共 14 项，第一笔首次离落点至少 10 个手机像素时均在右上或左下，第一次抬指时上下净位移方向均符合目标。不能只凭起步方向锁定意图或把反向移动视为误操作。未调整日常输入或摇杆。

**2026-12-18 [不同距离首轮](FINGER_STUDY.md#第五轮不同距离)。** 桌面第五轮使用独立工具 r7 的 `--targets-distance`，左上、右下各测 50、100、200、400、600 个桌面像素，半径统一为 22 像素。近三档六项均一次落指完成，用户表示近目标「比较自然，不怎么费力」。远两档四项均需 2 至 3 次落指。短距离可在同一笔内转向，不应把长距离折返规律用于全部微调。每种组合仅一次，未确定能力上限、距离阈值或摇杆参数。

**2026-12-18 [短距离重复精度](FINGER_STUDY.md#第六轮短距离重复精度)。** 独立工具 r8 的 `--targets-precision` 模式，左上和右下 50、100、200 桌面像素各三次，圈半径 16。本人确认最后微调和松手带偏费劲。18 项第一笔均完成约 1 秒圈内保持，14 项一次落指完成，4 项在提示可以抬手后出圈又补滑。首次保持前有 5 项进圈又出圈，和前述 4 项重叠 3 项。需要分开评估进圈、保持、抬指。未改日常输入。

**2026-12-18 [独立标准摇杆模拟](FINGER_STUDY.md#两轮标准摇杆结果)。** `--stick` 两轮各 12 项。八方向 40% 均完成。第一轮右上连续换圈未看清提示，第二轮右上、左上、右、右下均单笔完成 20% → 80% → 20%。用户明确左上圈太远会费劲。38 段完整观察各约 2 秒，全程在半径为满行程 10% 的圈内。23 次提示抬手中有 4 次在抬指前出圈。12.5 个估算手机像素满行程只用于模拟，尚未验证游戏镜头与长期舒适性。没有输出实际摇杆或改动日常输入。

**2026-12-18 [标准摇杆第三轮](FINGER_STUDY.md#第三轮标准摇杆不费力测量)。** 用户指定「完全不费力，挪不动我就松手」。同样行程，八方向中圈全部完成。先停近圈再推远圈，右上完成，左上和右下最高推幅分别为 29.7% 和 70.6%，均在远圈阶段松手。向右本人确认未看清换圈或习惯性松手，不能据此判断向右能力。一次操作不能确定长期舒适行程，需分开看直接推、停后再推和途中绕行。未改日常输入。

**2026-12-18 [标准摇杆第四轮舒适行程](FINGER_STUDY.md#第四轮舒适行程测量)。** 独立工具 r2 的 `--stick-comfort` 比较直接推与先停两秒再推，每方向每种动作各两次。黄圈 2.5 估算手机像素全过，绿圈 10 像素左上 0/4、右下 1/4、向右及右上各 4/4。用户确认第 10 项左上挪不动，松手带偏，第 4 项右下虽到圈但有点费力。方向差异明显，停顿的影响尚未确定。未改日常输入。

**2026-12-18 [标准摇杆第五轮短行程](FINGER_STUDY.md#第五轮困难方向短行程测量)。** 独立工具 r3 的 `--stick-short`，左上 3、4、5 及右下 4、5.5、7 个估算手机像素各三次。18 项均进圈，17 项完成两秒保持。本人反馈左上 5 有时要用劲，右下 7 能推到但不容易对准或停住。第 6 项右下 7 两次短暂进圈后提前抬指。半径 1.25，圈有重叠，应结合实际停点，不能将目标距离直接用作正式满行程。未改日常输入。

**2026-12-18 [标准摇杆第六轮四方向](FINGER_STUDY.md#第六轮四方向舒适行程测量)。** 独立工具 r4 的 `--stick-four`，上、下、左各 4、7、10，左下 5、8、11 个估算手机像素，每档两次。23/24 完成两秒圈内保持。本人确认垂直上、下 10 反复推费力，向上两次均完成，向下第二次距圈边约 0.13 时再推就要用劲。另 6 项在提示抬手后、松手前约 8～17 毫秒才出圈。第四至六轮八方向单圈停点图见测量记录，各档完成率不足以推定长期舒适上限。未改日常输入。

**2026-12-18 [个性化标准摇杆模拟器](FINGER_STUDY.md#个性化标准摇杆模拟器)。** 独立工具 r7 的 `--stick-personal` 已通过 676 项离线检查及前述 50 次单圈轨迹回放，已进入自由练习并完成首轮分档测量。候选满推行程为左上 4、上和下 7、左 9、右和右上及左下 10、右下 5.5 个估算手机像素。按真实方向连续插值，不旋转。自由练习可看网格运镜，不保存触点。分档测量共 24 个单圈，八方向分别测 20%、50%、80%。重点验证左上小幅停点和转向时的速度变化。无真实手柄输出，未改日常输入。

**2026-12-18 [第一轮个性化分档测量](FINGER_STUDY.md#第一轮个性化分档测量)。** 24 项中 23 项进过圈，17 项完成计时，16 项两秒全程在圈内。向右、右上、左下各 3/3，左上 0/3，右下 1/3。本人反馈左上方向易偏，右下能推到但难对准或停住，向左中幅很快松手可能是习惯或没看清。第 6、14 项短时入圈约 185、211 毫秒未触发计时，界面检查和触点时间有差异，不能据此判断两秒稳定性。每档仅一次，未改参数。

**2026-12-18 [第二轮个性化分档测量](FINGER_STUDY.md#第二轮个性化分档测量)。** 工具 r8 的 `--stick-personal-b` 仅改变目标顺序，原顺序保留。两轮全程在圈内均为 16/24，12 项两轮均做到。第二轮 20% 小幅只有 3/8 全程在圈内，计时后出圈的 4 项均在这一档。本人反馈想停住但轻微动作也容易推过头。左上 50% 和右下 80% 虽然本轮全程在圈内，本人确认两个都费劲。第 16 项左下 50% 是习惯性滑动或没看清。未调整参数。

**2026-12-18 [个性化标准摇杆 V2-A](FINGER_STUDY.md#v2-a-个性化摇杆推幅响应)。** 独立工具 r9 的 `--stick-personal-v2a` 只改推幅曲线，沿用第二轮顺序 B、八方向行程和计时。[第一轮本人实测](FINGER_STUDY.md#第一轮-v2-a-个性化分档测量)已完成。20%、50%、80% 三档全程在圈内分别为 8/8、5/8、6/8，合计 19/24，同顺序 V1 第二轮为 3/8、6/8、7/8。本人反馈轻推「感觉差不多」，左上 50%「往左上挪动本身就费劲」，右下 50% 提前松手是「习惯性松手或没看清」。不能据此确认更省力或中幅过敏。窗口已关闭，未改参数或日常输入。

**2026-12-18 [V2-A 第二轮与四轮对照](FINGER_STUDY.md#第二轮-v2-a-个性化分档测量)。** 独立工具 r10 使用 `--stick-personal-v2a-order-a`，复用 V1 第一轮顺序 A，手感与计时不变。本轮全程在圈内 20/24，所有未完成项都发生在两秒计时前。两种顺序合计，V1 与 V2-A 三档分别为 20% 的 9/16 与 16/16、50% 的 11/16 与 10/16、80% 的 12/16 与 13/16。本人仍觉得小幅费力程度差不多，右下和向上 50% 挪动费劲、难控制力度，左上 50% 有多种困难。两轮 V2-A 都未完成上述三个中幅及左上 80%。尚未证明主观更省力，未改参数或日常输入。

**2026-12-18 [V2-A 标准右摇杆体验版](FINGER_STUDY.md#标准右摇杆体验版)。** 已在独立 Windows 接收器副本接入同一虚拟 Xbox 360 右摇杆，保留模拟器行程和推幅曲线。普通层 M 切换，静止保持，松手回中，失焦回鼠标。用户希望按实际游戏体验评估，无需继续停圈。隔离回归 974/974，四轮旧记录 96 笔均回中。未部署、未登记游戏、未实机验收，日常输入不变。日后如获准试用，执行者先按本轮现场准备并验证独立恢复保护，再按[体验说明](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/v2a-stick-01/V2A.md)核对本次接收器和游戏窗口。

**全项目设计原则（2026-12-14）。** [尽量降低使用者的学习成本](USER_PREFERENCES_AND_WORKFLOW.md#功能设计)。常用功能容易上手，操作方式前后一致，精细调节按需提供。

### 2.4 统一接收器与新版左手方案

两部手机运行同一个 rightpad App，共用 Windows「引力船坞」接收器和一只虚拟 Xbox 360 手柄。下表为 12 月 12 日晚升级时的日常版快照，实际键位以现场为准。

| 操作 | 日常行为 |
|---|---|
| 三星 MOVE | 按住三星，以 Windows 光标选向，输出 Xbox 左摇杆；松手锁住方向。停车时先停住小米光标，再原地轻点三星。当前外观为 17 号「极光双弧舵」，可选 13／16／17。 |
| 三星双击 | 300 毫秒内双击切换 FN。左手环形菜单采用「烟晶透镜」，菜单槽位由用户决定。 |
| 小米普通层与 FN | 普通层 M 为左摇杆向上，按住生效。B 为 Xbox B。FN 层 M 发 LB，B 发 RB，B 上滑／下滑发十字键上／下。与三星共用摇杆时见[优先级](INPUT_STATE_TRANSITIONS.md#共享输出) |
| 攀爬 | [新攀爬层](RECEIVER_UI.md#攀爬层)已部署，升级时未绑定切换入口。进入后 M 左移，B 右移，B 上滑前进、下滑后退，三星独立跳跃 Xbox A。M 上滑退出，按下至退出前会短暂向左 |
| 摇杆方向绑定 | 「输出按键 → Xbox 360 手柄」在 RT 后提供左右摇杆各自的上、下、左、右，共八项，可选按住生效或按下切换。[日常版下拉框实测](C:/rightpad-artifacts/test-results/20261209-stick-bindings-daily-r3/evidence/daily-picker.json) |

**日常版验收（12 月 9 日）**：Windows 回归 914/914 通过。升级前后，小米各移动光标 406 像素并完成一次左键按下和松开；保存的设置逐字节一致。待按需真人验收的项目有 Steam 重启后的布局载入、《地平线：西之绝境》的跳跃与转视角、该游戏和《瑞奇与叮当：时空跳转》的八向 WASD，以及 M 开火跟瞄手感。[升级记录](C:/rightpad-artifacts/test-results/20261209-stick-bindings-daily-r3/final.json)

**12 月 12 日 23:22 三端日常版升级通过。** Windows 与两部手机使用提交 [ecf6ca1](https://github.com/zhqxbmgit/rightpad/commit/ecf6ca10383205ebe21fc5caf30fc97191c3c7b4) 的接收器 DLL 和应用 APK。保留原生桥、启动方式、C-Z1 250 Hz、正式设置与手机布局。已验证小米真实光标移动和左键、三星 MOVE 按住与释放。攀爬开关位置由用户决定，未临时改绑，真机攀爬及游戏手感待验收。[本轮验收](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/final.json) · [七项边界](INPUT_STATE_TRANSITIONS.md#待验证边界)

## 4. 可能中断输入时的恢复要求

升级前备份正式程序、设置及涉及的手机资料，在真实交互桌面验证独立恢复保护已经就绪。切换时确认旧实例退出、端口释放，再核对新实例、桌面、权限和端口。结束前必须用小米在空白测试窗移动真实光标，完成一次普通左键按下和松开。发生故障时，恢复流程须能在用户无法操作电脑的情况下执行。[具体恢复操作](#43-运行实例与控制恢复)

## 项目在本机和 GitHub 的位置

| 项目 | 本机位置 | 用途 |
|---|---|---|
| [rightpad 仓库](https://github.com/zhqxbmgit/rightpad) | `C:\rightpad` | 当前项目，主分支 `main`。手机端在 `android\app`，接收器和回归测试在 `windows`。 |
| [旧 LeftPad 仓库](https://github.com/zhqxbmgit/leftpad) | `C:\leftpad` | 对照旧版左手摇杆、锁向和停车手感。 |
| 开发产物 | `C:\rightpad-artifacts` | 候选包、测试记录和每轮恢复包。[构建与测试入口](DEVELOPMENT_ARTIFACTS.md) |

### 日常接收器所在电脑

电脑配置于 **2026-12-09** 从 Windows 和 NVIDIA 显卡驱动读取，摄像头型号由用户提供。

| 项目 | 配置 |
|---|---|
| 处理器 | AMD Ryzen 7 9800X3D，8 核 16 线程 |
| 显卡 | NVIDIA GeForce RTX 4080 SUPER 独显（约 16 GB 显存），另有 AMD Radeon Graphics 核显 |
| 显示输出 | 采集时由 RTX 4080 SUPER 输出 **3840 × 2160（4K），120 Hz**。 |
| 内存 | 64 GB（32 GB × 2），采集时配置为 4800 MT/s |
| 主板 | 微星 MPG B850 EDGE TI WIFI（MS-7E62） |
| 存储 | 致态 TiPro9000 2 TB NVMe SSD |
| 操作系统 | Windows 11 专业版，内部版本 26300 |
| 摄像头 | 双眼识别现用 OBSBOT Tail 2S，12 月 9 日硬件快照当时为 Tiny 3 |

### 8.2 Git 与项目备份

12 月 12 日升级前已将 [rightpad-20261212-230412.zip](C:/RightpadBackups/rightpad-20261212-230412.zip) 保存到电脑及三星、小米的「内部存储 → Download → Rightpad备份」。[三处核验](C:/rightpad-artifacts/test-results/20261212-230340-full-backup/evidence/backup-verification.json)通过。Git 历史覆盖提交 `ecf6ca1`，包内接收器与两部手机 APK 为升级前版本。12 月 4 日备份仍保留。[本轮升级恢复包](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/recovery/)

## 开发历史

| 时间 | 延续到今天的决定 |
|---|---|
| 9 月至 10 月初 | 从单手机相对触控板起步，接入 Virtual HID 和 Xbox 输出，形成 M-R1 和 C-Z1 两条固定手感路径。[Motion 契约](MOTION_ENGINE.md) |
| 10 月 | 小米 M 支持电脑配键、固定区域和六槽菜单，设置由接收器保存。[右手菜单](MODE_SHORTCUT_MENU.md) |
| 11 月中下旬 | 验证三星移动、小米转视角可以同时进行，两部手机合用一个接收器和一只手柄。接收器定为「引力船坞」，随后加入双手 FN 层。[双机实测](#历史记录-24-统一接收器与新版左手方案) |
| 12 月 1–3 日 | 加入驾驶、攀爬和「烟晶透镜」菜单，用户可自行决定攀爬开关的位置。[攀爬交付](#2026-12-03-通用攀爬切换键日常版) |
| 12 月 4–9 日 | MOVE 支持 Windows 光标选向和三款透明外观；随后输出列表加入八个可绑定的摇杆方向。[MOVE 交付](#2026-12-04-左手-move-三款去掉箭头背后的圆形光晕) · [方向绑定说明](RECEIVER_UI.md) |

### 3.3 桌面倒计时游戏对照

用户启动游戏并验收手感。明确发起对照后，先核对手机、游戏焦点及分工，再按约定倒计时、按住、松开和停车。失焦或断连时结束该轮并释放测试按键。[倒计时实例](#历史记录-33-桌面倒计时游戏对照)

## 工程与资料入口

面部辅助输入的[现行方案](T10_PERSONAL_MODEL_PLAN.md)、[本机保存与换机](T10_PERSONAL_DATA.md)、[TCN 工程验证](T10_TCN_LIBRARY.md)和[早期研究](HISTORY.md#面部识别历史记录)分开维护。旧版操作、证据和阶段状态见[历次面部交接](#面部输入历次交接)。

**2026-12-12 第 21 项三端部署，第 22 项 Git 与完整备份均已完成。** 下方各轮的「未部署」仅描述当时状态。独立保护在交互桌面核对备份并[布防](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/armed.json)。原接收器 PID 18384 退出，释放两个端口。新进程 PID 26352、守护 PID 21212，接收器只切换一次，旧小米会话自然重连。先升级三星，再升级小米，Windows Runtime RunId 保持 1。[小米新会话](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/new-run.json)和[三星按住与释放](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/left-run.json)均已确认。通过 ADB 在小米触发滑动和点按，空白窗口在切换前、切换后、两机更新后分别测得 336、338、338 像素和一次完整左键。观察 64.5 秒共 58 个快照，鼠标和手柄失败均为零。[保护放行](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/committed.json)后已核对临时任务退出，未触发实际回滚。

**2026-12-12 第 19 项全局复查完成，已隔离验证，未部署。** [收尾报告](CLEANUP_REVIEW.md)汇总了本轮改动、复测和交付边界。普通 UP 在发出前被暂停打断或本地全部发送失败时，按接触身份走既有取消流程。[旧实现六例中四例失败](C:/rightpad-artifacts/test-results/20261212-221738-review/evidence/release-baseline.log)，[候选重复 180 次通过](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/release-post.log)。Windows [949/949](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/windows-tests.log)，Android [主机复测](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/android-jvm.log)与[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/shared-phone-loopback.log)通过。本次 Git 交付包含复查发现的 4 个新增正式源码、12 个测试文件和 13 份文档，见[提交前的文件清单](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/file-status.json)。

**2026-12-12 第 18 项诊断、日志和工具整理完成，已隔离验证，未部署。** [原版加新测试](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics-baseline/evidence/windows-tests.log)原有 945 项通过，新增 4 项复现重启首次追加漏轮换、Windows 换行少算一字节、停用后继续采集及关闭后回调异常。[飞行记录](OPERATIONS.md#日志怎么看)已修复这四处问题。MotionTrace 导出摘要复用活动分段。Android 在诊断工作线程内创建逐样本记录器，普通界面保留中断日志。历史实验、恢复脚本及原始资料保留。[Windows 构建](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/windows-build.log)零警告零错误，[回归](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/windows-tests.log) 949/949。[Android 主机](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/android-jvm.log)含诊断 8/8，[APK 构建](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/android-build.log)、[编解码](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/protocols-java.log)、[布局事务](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/remote-layout-java.log)通过，[双手机模拟](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。默认 v2 校验拒绝仓库旧 v1 日志，新增仅供离线的 `-HistoricalV1` 后[历史样本](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/historical-sender.log) 7657 条通过。[合成 v2 和双向版本拒绝](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/offline-sender-checks.log)通过。未做本轮真机或游戏验收。

**2026-12-12 第 17 项协议与跨端重复实现整理完成，已隔离验证，未部署。** [原实现加新用例](C:/rightpad-artifacts/test-results/20261212-215510-wire-baseline/evidence/android-jvm.log)复现 Android 接受损坏的 UTF-8 试用标签。现与 Windows 一致拒绝整包，中文与空标签继续可用。输入分发复用各解码器的类型常量，Windows 模拟手机的四个方法移入[测试项目](../windows/Rightpad.Receiver.Tests/PhonePackets.cs)。保留旧 X、旧版 Mode 和攀爬原始 M 接触，未改有效报文格式、默认值和时序。[Windows 构建](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/windows-build.log)零警告零错误，[默认回归](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/windows-tests.log) 945/945，[Android 主机回归](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/android-jvm.log)和[两个 APK 构建](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/android-build.log)通过。新增 [TestProtocolsJava](DEVELOPMENT_ARTIFACTS.md)，同一任务的[双向编解码](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/protocols-java.log)从 Windows 发出 12 份样本、Java 回传 15 份，[布局事务](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/remote-layout-java.log)通过，[双手机模拟](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。未做真机或游戏验收。

**2026-12-12 第 16 项 Android 主界面与生命周期整理完成，已隔离验证，未部署。** [首次夹具编译](C:/rightpad-artifacts/test-results/20261212-213558-activity-baseline/evidence/android-jvm.log)发现脚本匹配类名时忽略了大小写，修正后在[原实现](C:/rightpad-artifacts/test-results/20261212-213558-activity-original/evidence/android-jvm.log)复现右手恢复前台时，触摸取消超时回调在新 OFFER 前提前开启反馈和输入健康显示。现由[主界面状态](ARCHITECTURE.md#线程与生命周期)统一限制，确认前保留搜索中。普通触摸发送原本就等待确认。同步整理电量监听、常亮标志、重复应答、左手路由切换、编辑器返回回调和电源退出。[主机回归](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/android-jvm.log)通过，含 36 个启动组合和 296 项发现检查。[调试包及设备测试包构建](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/android-build.log)成功。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/shared-phone-loopback.log)复用第 15 项 Windows 测试程序，C-Z1、M-R1 各 9/9。未连接手机，未做真机或游戏验收。

**2026-12-12 第 15 项 Mode、左右 Ring 和驾驶整理完成，已隔离验证，未部署。** [原实现加新增测试](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup-baseline/evidence/windows-tests.log)复现三处问题。三星按住 W 时改绑驾驶开关，松手遗漏释放。[修复](INPUT_STATE_TRANSITIONS.md#待验证边界)覆盖键盘、鼠标侧键和手柄改绑为驾驶或攀爬。驾驶从 Xbox 改为 A/D，模拟在发布设置与 Mode 收到通知之间插入 MOVE，旧会话半舵误输出 1，现按同一份驾驶配置输出 16384 再结束。右环合格 UP 的光标读取从两次减为一次，[按键与空槽](MODE_SHORTCUT_MENU.md#代码位置)共用一次选择和确认逻辑。保留上一轮攀爬层的左摇杆方向和独立跳跃。[构建](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/windows-build.log)零警告、零错误，[Windows 回归](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/windows-tests.log) 945/945，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。未做真实设备或游戏验收。

**2026-12-12 攀爬层已按用户确认的方案实施并隔离验证，未部署。** [操作说明](RECEIVER_UI.md#攀爬层)保留原开关入口。M 按下立即左移，允许上滑退出前短暂向左，候选取向上至少 18 dp 且超过横向位移。B 沿用已保存的手势和 400 ms 长按设置，输出右、前、后，滑动选向后锁至抬手。三星独立跳跃，双击连跳，按住换方向不打断。进出各用两声青轴提示。恢复普通层时释放方向和跳跃，未改个人配置或手机产品代码。[构建](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/windows-build.log)零警告、零错误，[Windows 回归](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/windows-tests.log) 942/942。[首次回环](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer/evidence/shared-phone-loopback.log)在攀爬通过后切换驾驶超时，模拟端增加 M 代次确认后，[双机回环](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/shared-phone-loopback.log)及[重复验证](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/shared-phone-loopback-repeat.log)每次均为 C-Z1、M-R1 各 9/9。[一次主机测试](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r2/evidence/android-jvm.log)的无目标线程等待断言失败，未改该测试或发送器，[完整复测](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/android-jvm.log)通过。真机的上滑距离、左移时长、提示音和游戏手感待验收。第 15 项其余 Mode、Ring、驾驶清理未在本次展开。

**2026-12-12 第 14 项 Windows UDP 接收与协议分发，已隔离验证，未部署。** [触摸分发](ARCHITECTURE.md#小米普通触控板)复用回调，按报文传入接收时间和设置快照。相同 Release 环境下每组预热 128 包，再分发 10,000 个单样本 MOVE。对比[修改前](C:/rightpad-artifacts/test-results/20261212-185952-udp-baseline/evidence/windows-tests.log)与[候选回归](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/windows-tests.log)，接入 Mode 时当前线程分配量从 3,200,000 降到 1,440,000 字节，未接入时从 1,920,000 降到 1,440,000 字节。测试不计网络收包和真实输出。统一发送会话与来源校验，保留断线后同来源重试取消确认且不续期的行为。[输入协议](INPUT_PROTOCOL.md#statistics-and-gui)已注明收包统计例外，保留此前暂缓的 Mode 入口超时与计数行为。[构建](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/windows-build.log)零警告、零错误，前后回归均 938/938，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/shared-phone-loopback.log)两档各 8 组通过。未测真实输入延迟或游戏手感。下一项是 Mode、Ring、驾驶与攀爬。

**2026-12-12 第 13 项 Windows 接收器生命周期，已隔离验证，未部署。** [旧版回归](C:/rightpad-artifacts/test-results/20261212-185148-runtime-baseline/evidence/windows-tests.log)复现两项问题。Xbox 创建重试期间触发过绑定 LB 的 M，恢复后新按键仍报输出失败。接收循环结束后连续两次释放，输入清理执行了三次。现在[M 的 Xbox 输出](MODE_CONTROL.md)在创建设备的重试窗口内跳过未能提交的按下，恢复后不补发，须重新按下。已尝试提交的输出故障仍受保护。[生命周期](ARCHITECTURE.md#线程与生命周期)按运行实例隔离手柄回调并统一解除设置订阅，输入清理只执行一次。[构建](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/windows-build.log)通过，[全量回归](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/windows-tests.log) 936/936，覆盖绑定端口失败、重复启停与迟到回调。模拟手柄专项[第一轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-1.log)、[第二轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-2.log)、[第三轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-3.log)均 42/42。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/shared-phone-loopback.log)两档各 8 组通过。未在正式设备上制造启动失败，未做真实桌面或游戏验收。下一项是 Windows UDP 接收与协议分发。

**2026-12-12 第 12 项 Windows 窗口与诊断刷新，已隔离验证，未部署。** [主窗口模型](../windows/Rightpad.Receiver/ViewModels/MainViewModel.cs)按变化通知，进入右手页才读取 M 状态。[诊断模型](../windows/Rightpad.Receiver/ViewModels/RuntimeStatsViewModel.cs)保留跨页速率历史，按需格式化。最小化或隐藏后暂停主窗口定时刷新，[恢复显示](RECEIVER_UI.md)立即更新并重置速率窗口。[旧版专项](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh-baseline/evidence/windows-tests.log)在停止、运行和诊断页三组稳定状态下每 100 次刷新均发出 1,500 次主窗口属性通知。[新版专项](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/ui-settings.log) 9/9，三组均降为 0。[构建](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/windows-build.log)及[全量回归](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/windows-tests.log) 933/933 通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/shared-phone-loopback.log)两档各 8 组通过。未实测日常托盘、手机输入、CPU 或游戏表现。按当前清理顺序，下一项是 Windows 接收器运行时与生命周期。

**2026-12-12 Windows 设置清理，已隔离验证，未部署。** [修改前的回归](C:/rightpad-artifacts/test-results/20261212-180306-settings-baseline/evidence/windows-tests.log)复现三项问题。定时刷新会清空 M 手势保存失败的原因，保存新 C 参数会重复提交，运行状态未变时 C 面板每轮仍发出 15 次属性通知。现保留[保存提示](RECEIVER_UI.md)，遇到独立写盘错误时同时显示，直接保存新 C 参数只提交一次，运行状态未变时跳过重复通知。数值范围及默认值见[设置与持久化](ARCHITECTURE.md#设置与持久化)。[最终构建](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/windows-build.log)通过，[Windows 全量](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/windows-tests.log) 930/930，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/shared-phone-loopback.log)两档各 8 组通过。[新旧设置读取对照](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/settings-parity.log)使用[合成样本脚本](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/settings-parity.ps1)检查 45 个字段、1,485 组输入，结果和警告一致，未改写样本。未改个人设置，未做真实桌面或手机输入验收。

**2026-12-12 Windows 布局与设置，已隔离验证，未部署。** 旧版[两项测试失败](C:/rightpad-artifacts/test-results/20261212-174151-layout-client-baseline/evidence/windows-tests.log)涉及发送 Run 切换后仍引用旧草稿，以及旧的保留操作误指向新试用。现在未编辑的草稿跟随新会话，有修改的草稿保留并冻结。保留和恢复只针对界面显示的试用。布局预览改用字段比较，设置存储合并延迟保存的取消逻辑并复用 JSON 选项。[首次构建](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-build-size-error.log)遇到 Size 类型歧义，指定 WPF 类型后[重建](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-build.log)通过。[Windows 全量](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-tests.log) 927/927，含[布局专项](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/remote-layout-tests.log) 19/19。仓库已有 LayoutPeer [原联测](C:/rightpad-artifacts/test-results/20261212-174151-layout-client-baseline/evidence/original-java.log) 5 项通过，现由[主机脚本](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/android-jvm.log)编译，新增 [TestRemoteLayoutJava](DEVELOPMENT_ARTIFACTS.md) 入口，[跨语言联测](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/remote-layout-java.log) 7/7。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/shared-phone-loopback.log)两档各 8 组通过。未做真机切换、实际文件保存或桌面输入验收。

**2026-12-12 Android 布局与绘制，已隔离验证，未部署。** [原桥接](C:/rightpad-artifacts/test-results/20261212-173331-layout-baseline/evidence/old-bridge.log)在模拟按住 B 时收到试用请求会停止采集两次。[原本地编辑器](C:/rightpad-artifacts/test-results/20261212-173331-layout-baseline/evidence/old-local.log)允许保存覆盖整屏的草稿。现改为等实际空闲再试用，本地与远程共用[剩余鼠标区检查](../android/app/src/main/java/com/rightpad/capture/LayoutCoverage.java)。[主机回归](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/android-jvm.log)通过，模拟按住 B 时保留原归属，停止采集 0 次。[布局补测](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/coverage-grid.log)覆盖 625 组矩形与逐像素对照。分离[背景绘制](../android/app/src/main/java/com/rightpad/capture/CaptureBackground.java)，统一八个缩放手柄的绘制与命中计算。[APK 构建](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/android-build.log)和[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/shared-phone-loopback.log)通过。回环未覆盖跨语言布局事务，未做真机触摸或界面验收。

**2026-12-12 Android 控件清理，已隔离验证，未部署。** [旧 X 左右滑动](SCREEN_CONTROLS.md)移至测试源码，保留协议校验、旧布局和 Xbox X 绑定。手柄聚合器按来源一起保存按钮和最短保持时间。[聚合基线](C:/rightpad-artifacts/test-results/20261212-172611-controls-baseline/evidence/GamepadAggregatorTests.log)与[主机回归](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/android-jvm.log)均通过 20 项聚合检查。[构建](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/android-build.log)通过。直接对 APK 使用 dexdump 失败，解压后[核对 DEX](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/apk-comparison.log)确认应用调试包内旧 X 手势相关类从 11 个降到 0 个，测试包仍含历史实现。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未做真机或游戏验收。

**2026-12-12 Android 触摸采集，已隔离验证，未部署。** [右手触摸分发](INPUT_STATE_TRANSITIONS.md#接触归属)复用一次控件命中结果，三个工具按钮共用一个手势跟踪器。模拟两次普通 M 接触复用指针编号，[修改前](C:/rightpad-artifacts/test-results/20261212-171650-capture-baseline/evidence/old-view.log)迟到的 MOVE 多触发一次提示，旧 UP 提前结束新接触。[修复后](C:/rightpad-artifacts/test-results/20261212-171650-capture-baseline/evidence/late-mode-fixed.log)新接触等自己的 UP 才结束。未在真机复现。[首次完整回归](C:/rightpad-artifacts/test-results/20261212-171650-capture/evidence/android-jvm.log)因三处测试仍用旧路由接口而未编译通过。更新后[主机全套](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/android-jvm.log)通过，其中触摸分发与反馈 531 项检查。[两种 APK 构建](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/android-build.log)通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。

**2026-12-12 Android 发送器，已隔离验证，未部署。** [发送循环](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java)按职责拆分，保留原线程、发送顺序和锁。右手 App 暂停后不再为 [Mode 取消](MODE_CONTACT_PROTOCOL.md)定时重试，恢复时仍要求新代次就绪。本机回环中，空闲和按住 M 两种场景暂停 30 秒的累计取消包均从 [967 个](C:/rightpad-artifacts/test-results/20261212-170732-sender-baseline/evidence/mode-pause.log)降至 [1 个](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/mode-pause.log)，手柄安全归零仍各发 3 份。[主机回归](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/android-jvm.log)和 [APK 构建](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/android-build.log)通过。复用上一轮 Windows 测试程序集，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未测真机耗电或实际桌面输入。

**2026-12-12 Windows 架构重构，已隔离验证，未部署。** [Mode 重置](../windows/Rightpad.Receiver/ModeSession.Reset.cs)按显式策略保留驾驶或攀爬，原日志名不变。[手柄合并](../windows/Rightpad.Receiver/GamepadStateMerger.cs)按运行实例独立维护，驾驶回正与退出分别使用 0 和空值。新增 3 组模式切换用例后，[重构前基线](C:/rightpad-artifacts/test-results/20261212-140655-mode-baseline/evidence/windows-tests.log) 918/918。重构后增加 5 组手柄用例，[完整回归](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/windows-tests.log) 923/923，[手柄筛选](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/gamepad-filter.log) 41/41。[Android 主机测试](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/android-jvm.log)通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。原生依赖沿用正式版，未做真机、桌面或游戏验收。

**2026-12-12 源码清理，已隔离验证，未部署。** 移除无调用的手势校验、运动跟踪状态属性和 Android 无参 M 入口。合并发送会话 ID 读取、旧路由释放报文准备、固定区域布局校验和运动模式分类。未调整手感参数。Windows 复用已部署的原生桥接，[默认回归](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/windows-tests.log) 915/915 通过。[Android 主机测试](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/android-jvm.log)与[调试及测试 APK 构建](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/android-build.log)通过。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未做真机、桌面输入或游戏验收。

按本轮要求确定操作范围。[工程约束](../AGENTS.md) · [长期协作约定](USER_PREFERENCES_AND_WORKFLOW.md) · [正式程序与依赖路径](#5-主要路径与运行依赖) · [历次版本与现场快照](#8-当前正式版本与现场快照) · [安装与迁移](WINDOWS_INSTALLER.md)

## 新对话提示词

全面了解项目时可复制[新 AI 接手指南](AI_ONBOARDING.md)开头的提示词。日常接手用下面的简短版本。

> 请先只读 `C:\rightpad\docs\NEW_CHAT_HANDOFF.md` 的首页摘要，读到「新对话提示词」为止。简短确认项目位置、GitHub 仓库、我的双手操作条件和小米输入保护约定，然后等我给任务。双眼项目以本页当前状态为准，区分已保存的 TCN 轻闭方案 B、原 TCN 和单帧旧 B。第 13.11 步已完成短时真人无输出联合体验。第 13.12～13.18 步完成候选安全机制、长按 M 10 秒停面部、真实桌面窗口身份和受限单击等验证，键盘和手机输入仍为模拟。第 13.19 步只恢复过构造目录，第 13.20 步已备份正式 F7 到本机并完成两个独立进程的无输出预检。临时任务已注销，未布防、切换或实际回滚。手机核验候选禁止面部出键。实际回执、松键、手机控制与正式回滚仍待验证。重复提示和紧急解除仅在候选中。接手时不查看本人资料、动作设置、手机绑定或备份内容，不启动本机候选，不重开单次包。

---

## 面部输入历次交接

**以下均为已结束的历史记录。** 原日期的“现在”、选项、下一步、许可、保存范围和待启动状态只对应当时。后续执行以[当前接手状态](#当前接手状态)、[现行方案](T10_PERSONAL_MODEL_PLAN.md)和[资料归属](T10_PERSONAL_DATA.md)为准。单次包和历史命令不得直接复用。

### 12 月 25 至 28 日的个人模型与试灯记录

**2026-12-28 22:52 · [个人 TCN 首次确认保存和跨进程加载](T10_TCN_LIBRARY.md)已完成。** 本人授权一次真人流程，沿用 TcnTrial r4 的识别和触发保护。新开发的 TcnLive 经构造验证，r105 完成三轮示范、本机训练、CPU 核验、独立检查和自由试灯。本人选择确认保存并启用，主动交回后正常关闭。r106 另起只读进程，核对刚保存的同一版本并通过 CPU 试运行，窗口在预览前关闭，未做重载后的第二次真人试灯。两个单次包均已用完，7 个进程均已退出。**现在有可直接重载的个人 TCN，旧 B 独立保留。** 不需要为重载重新训练。个人结果和手感留在对话。未接真实输入，F7、手机和 Steam Input 不动，未部署。后续若本人同意再次试灯，应另开全新只读场次，不能复用本轮授权或单次包。

**2026-12-28 22:41 · [个人 TCN 独立保存、加载和版本回退](T10_TCN_LIBRARY.md)完成工程开发与构造验证。** 新任务 `20261228-face-tcnlibrary-r6` 只用构造图与构造模型。双网络成对另存，试灯后须本人主动确认，结果交回单独选择。两版分别跨进程重载，回退后重新加载，CPU 输出与原版逐位一致。版本损坏停用、手动恢复、Windows 拒绝替换及取消保护通过。复用原双灯界面和版本管理窗口，未访问本人样本或已保存模型库，旧 B 独立保留。新工程为类库和构造程序，未接入真人取景，未生成或启动真人包。此前 r4 的个人 TCN 已清除，当时仍无个人 TCN 可重载，22:52 已保存新版本。真人取景、重新示范训练、可选保存和重载等本人另行明确授权。未接键、未部署，日常 F7 不动。

**2026-12-28 21:53 · [首次个人 TCN 内存训练和无输出同场试灯](T10_TEMPORAL.md#首次完成个人训练和试灯)在 r4 完成。** 本人主动交回，训练进程、两次取景和定位均正常应答释放，面板和启动器正常退出。已完成内存训练、CPU 核对、只读旧 B 同帧留出检查及自由试灯。未留图或保存个人 TCN，旧 B 未替换。个人汇总、采用的标注方式及本人评价均仅看对话。r2、r3、r4 均已用完，不得重开。未接真实输入、未部署、未改日常控制。这一次没有留下可重载的个人 TCN。下一场取景、训练、另存或接键各按本人当轮决定。

**2026-12-28 21:51 · 本人同意另开一次 [TCN r4](T10_TEMPORAL.md#r4-整段学习不触发)。** 普通桌面已启动，响应正常。只读控制检查通过，本人点预览后开始示范。只限本场内存训练和成功后只读旧 B 同场比较，无模型或画面保存，不接键。r4 也已领取，不能再次使用。示范、训练和试灯状态按最新交回确认。

**2026-12-28 21:49 · [个人 TCN r4 整段学习不触发](T10_TEMPORAL.md#r4-整段学习不触发)完成独立构造验证及不启动预检，未领取。** r2 和 r3 两次均由本人主动交回并正常结束，眨眼示范没通过精确筛选，未实际训练个人模型、读取旧 B 或进入试灯。两场示范均已清空，两包都不能再开。r4 在有完整有效眨眼提示、找不到精确时刻时从整段学习不触发，增加训练期的双侧特征组合用于否决。独立检查与实时防护保留。该路径的构造检查 6／8，右保持及右换左有漏亮。构造结论不外推，个人汇总限定在对话中。下一场真人取景、示范、内存训练和只读旧 B 等本人另行同意。无留图、模型保存、替换、接键或日常输入变更。

**2026-12-28 20:01 · [个人 TCN 修正版 r3](T10_TEMPORAL.md#r3-示范整理和验证)经本人另行同意打开一次。** r2 已主动交回并正常退出，眨眼示范没通过筛选，未进入实际训练、未读旧 B。r3 增加仅用于眨眼教学片段的独立双侧检查，并修正类别计数顺序。构造训练、试灯、拒绝无效示范和退出保护通过。已在普通交互桌面打开，控制保护通过，进入示范。训练成功才只读旧 B，个人数据只在本场内存，汇总须本人主动交回。未接键、未部署，r2 和 r3 已领取，不能重开。真人结果以后续记录和对话为准。

**2026-12-28 19:54 · [第一次个人 TCN 训练和自由试灯](T10_TEMPORAL.md#第一次个人体验)已打开一次，初始等待本人点预览。** 本人此前批准本次单独取景、示范和内存训练，旧 B 只读同场对照，不保存图像和新模型、不替换旧 B、不接键。TcnTrial r2 普通交互桌面响应正常，控制保护只读检查通过。三轮约 86 秒，训练前关闭取景。训练成功后自动打开第二次预览，由本人确认试灯。只有本人主动交回且正常退出才能提供汇总。示范不足可交回原因。本次包已领取，不能再开。实际进展核对后续记录和对话，不从构造成绩推断本人体验。

**2026-12-28 19:43 · [短时序视觉 AI 独立构造 r16](T10_TEMPORAL.md)通过，尚未真人验收。** 自然连续操作仍需改善，本人允许建立独立 TCN 工程并仅用非个人构造数据验证。沿用自由试灯界面，RTX 4080 SUPER 构造训练、单线程 CPU 判定、按整段提示自动整理示范的演练以及异常保护均已检查。最终独立构造集 119／120，左换右漏一次。短示范演练 9／10，右保持漏一次。均不能代表本人。旧 B 只预留同帧比较接口，未读取本人文件。本轮没有摄像头、本人训练、真实键鼠手柄、部署、日常输入调整或 Git 操作。下一步待本人另行同意后才可做真人端接入、短示范和内存训练以及只读旧 B 的同场比较。构造文件禁止作本人模型，原先所有已领取的真人包均不重开。

**2026-12-28 19:22 · [OriginalLamp r5](T10_EYE_ACTIONS.md#自然睁眼与动作恢复)已由本人主动交回，正常关闭。** 采集、定位均应答释放，主程序清空和三路计数核验通过，退出码 0。已用完本次授权，不重开。个人比较和实际手感在对话中确认。保留旧 B，未部署，未接键，日常输入未改。

**2026-12-28 19:20 · [自然睁眼与动作恢复 OriginalLamp r5](T10_EYE_ACTIONS.md#自然睁眼与动作恢复)已按授权打开一次，初始等待本人点预览。** 保持自由试灯界面，预览估计本次睁眼参考，试灯时原版、仅睁眼适应、适应加动作恢复共用一次旧 B 推理。只有恢复版显示在双灯上。构造验证与小米连接只读保护通过。本人可提前结束，仅主动交回且退出正常才返回汇总，真实进度与体验按后续对话确认。只读旧 B、不训练、不留图、不接键，日常输入未变更。r5 已领取，不可重开。

**2026-12-28 19:12 · [OriginalLamp r3](T10_EYE_ACTIONS.md#原版自由试灯复现)本次体验已结束。** 本人打开预览、确认开始并主动交回。采集和定位均按进程身份正常应答释放，主程序完成清空，正常关闭，退出码 0。本次授权用完，不重开。个人计数、体验与比较保留在对话，不能从信号片段数反推本人尝试次数。未修改识别规则、个人模型或日常输入。

**2026-12-28 19:10 · [原版自由试灯复现 OriginalLamp r3](T10_EYE_ACTIONS.md#原版自由试灯复现)已打开一次，初始等待本人点预览。** EyeTrial r6 已主动交回，正常退出。本人本轮允许独立恢复当时 AutoFit r3 的试灯界面和识别流程，构造通过后打开一次真人版。保持旧 B 只读、CPU 识别、不留图、不接键。本人确认预览后自由试灯最多一分钟，右下「结束试灯」可提前结束。只在本人主动点「交给助手并关闭」并正常退出时交回计数，后续进度和本人感受按对话核对。构造流程和小米连接只读检查通过，无日常输入变更。原 AutoFit、EyeTrial 和本次 OriginalLamp 已领取的包均不可再开。

**2026-12-28 18:51 · [四方案自由操作同场对照 r6](T10_EYE_ACTIONS.md#四方案自由操作同场对照)窗口已打开并确认响应，初始待开始。** r5 已由本人主动交回并正常退出。本人另行允许开发自由对照，构造通过后打开一次真人无输出体验，只读旧 B、不留图、不接键。r6 已通过构造回归和小米连接只读检查。本人点击开始后先做短暂自然观看和眨眼检查，随后自由操作，同场对比同眼连续、快速换眼、受阻原因和紧邻双触发。只有 A 驱动内存模拟，不应用其他方案。点「关闭识别」看结果，最长 5 分钟，仅本人点「交给助手并关闭」才回传汇总。真实进度按后续对话核对，个人结果不落文档。r2 至 r6 包均已领取，不得重开。未部署，未修改旧 B、F7 和日常输入。

**2026-12-28 18:38 · [四方案同场自动对照 r5](T10_EYE_ACTIONS.md#四方案同场自动对照)窗口已打开，初始等待本人开始。** r4 已主动交回、正常退出。本人另行允许 r5 单次取景、只读旧 B、不留图、不接真实按键。四种方案共用一次推理，A 是原版，B 放宽放松准备，C 允许短暂波动，D 合并两项。13 段自动提示并统计未触发原因、意外触发和建议，完成后自动停止取景。仅本人点击「交给助手并关闭」才回传汇总。构造验证和小米连接只读检查通过，实际体验按后续对话核对。r2 至 r5 均已领取，不得重复启动。未部署、未接键，未变更旧 B 和日常输入。

**2026-12-28 18:27 · [原试灯和动作同场对照 r4](T10_EYE_ACTIONS.md#原试灯与动作同场对照)窗口已打开，初始待开始。** r3 已主动交回，采集、定位都正常退出。本人仍反馈自然轻闭明显不如之前，不能按离线一致性判定真人通过。另获本场同意，只读旧 B、零留图、不发键。r4 以同一帧的分类判定统计参考起亮和模拟按下，同时统计寻找、等确认和暂停时长。原有安全释放及再次确认不变。构造验证和小米连接只读检查通过。本人主动交回时才判读汇总，个人结果仅在对话内。r2、r3、r4 均已领取，不可重开。未改日常输入、未部署。

**2026-12-28 18:16 · [第七阶段自然轻闭和双眼单击](T10_EYE_ACTIONS.md#自然轻闭和双眼单击) r3 已在交互桌面打开，初始待开始。** r2 已主动交回并正常退出，本人反馈自然轻闭难触发。已修复动作层在短暂不确定时额外清空原试灯状态的问题。默认左眼 A、右眼 B 都单击 25 毫秒，额外延时 0。模拟版 r10、体验版 r3 离线验证通过，已与原试灯组件另做构造对照。本人本次允许单次取景和只读旧 B，无留图、无按键输出。小米连接只读检查通过，窗口响应正常，等待本人体验反馈，不按构造结果判定真人验收。r2、r3 均已领取，不可重启。未改日常输入、未部署。

**2026-12-28 18:06 · [第七阶段首次真人无输出体验](T10_EYE_ACTIONS.md#首次真人无输出体验) r2 已打开。** 本人已试用并认可 r7 界面，本次允许打开摄像头、只读旧 B 做真人体验，不留图、不接真实按键。独立构造验证和小米连接只读检查通过，单次入口已使用，窗口初始等待本人点「开始识别」。左眼 A 按住、右眼 B 切换均为内存状态。最多 5 分钟，可点「关闭识别」提前结束。暂停或切出窗口会松开动作，取景仍开。仅本人点「交给助手并关闭」才回传个人汇总。此条只记录开放体验，真人结果按后续对话确认。不可再启动该包，未改日常输入、未部署。

**2026-12-28 17:49 · [第七阶段双眼动作设置](T10_EYE_ACTIONS.md)独立候选 r7 已构建，构造验证通过。** 本人确认使用原风格左右分栏、右侧分页、紧凑间距。保留个人视觉 AI 路线和旧 B，放弃旧校准界面。当前 [WPF 界面](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/03-picker.png)只使用示例数据并显示内存模拟状态，默认不启用，退出不保存。复用旧版选键目录，无摄像头、个人资料、实际键鼠或手柄输出。未在交互桌面启动、未部署，待本人决定是否体验。此前各场授权不沿用。

**2026-12-28 16:31 · [第六阶段后台真人验证 endurance-r1](T10_LOAD_STUDY.md#长时间后台真人验证)完成，收到本人主动交回。** 已完整运行 30 分钟，采集与定位按本次身份正常应答退出，面板和包装进程已关闭。单次机会已用完，不重启。个人汇总只在对话中。旧 B 保留。本轮不含游戏追踪、动作准确率或接键后的手感验收，不能外推整日稳定性。未启用轻量版，未接键、未部署。后续由本人另行决定。

**2026-12-28 16:01 · [endurance-r1](T10_LOAD_STUDY.md#长时间后台真人验证)本人已点开始。** 已确认 Tail 2S 和 CPU 定位就绪，预热后进入正式计时。不可启动第二场。

**2026-12-28 16:00 · [第六阶段后台真人验证 endurance-r1](T10_LOAD_STUDY.md#长时间后台真人验证)构造通过，单次面板已领取。** 本人单独同意摄像头、只读旧 B、后台 CPU 识别，不留图、不接键。本轮工程默认 30 分钟，点击后开始，允许最小化和正常切换窗口。到时自动停，结果仍由本人点选交回。不启用游戏追踪，不重开已领取的包，不添加输入映射或部署。构造验证与真人结果分开记录。

**2026-12-28 15:53 · [固定视角复测 gamepair-r3](T10_LOAD_STUDY.md#固定视角复测)已完成，收到本人确认及主动回传。** 两段各 60 秒，第二段沿用原版旧 B。采集、定位正常应答退出，追踪助手已退出，面板正常关闭。个人结果只在对话中，判读要区分平均提交速率和慢帧。固定视角不测操作手感，不能由两组数据归因全部差异。轻量版仍未在游戏中使用。本次机会已用完，不重开、不自动追加测试。

**2026-12-28 15:49 · [固定视角复测 gamepair-r3](T10_LOAD_STUDY.md#固定视角复测)构造验证完成，已打开单次面板。** 只改变提示与场景确认流程，计时、原版图像处理、CPU 旧 B 均沿用上轮。不要重复打开本包，不把构造结果当作本人复测。

**2026-12-28 15:46 · 本人要求[固定视角复测](T10_LOAD_STUDY.md#固定视角复测)。** 上次移动可能影响帧率。原版旧 B、先关后开各 60 秒和全部保护保持一致，仅改变本轮游戏操作要求及反馈页。要求角色与视角固定，并非要求本人身体静止。不评手感，不混入轻量候选。本轮授权仅限重新测一次，不重用旧包。

**2026-12-28 15:39 · [六次启停内存诊断](T10_LOAD_STUDY.md#内存专项)完成。** r12 为 LoadStudy 构造诊断，未重新启动任何现场包。六次回收后托管内存均约 127 MiB，句柄未持续增长。下面 r11 的轻量候选仍只在构造工程，尚未用于本人游戏。后续若本人希望验证，优先同场景比较关闭与轻量候选，不以构造结果承诺游戏帧率。不重训、不重问既有手感、不自动开下一场。

**2026-12-28 15:37 · [降低图像处理开销的非个人构造比较](T10_LOAD_STUDY.md#缩图与旋转的构造比较)。** 独立 LoadStudy r11 用 15 例核对逐字节相同，六轮构造验证中单线程 AVX2 且最多每秒处理 40 次的候选平均 CPU 核当量比原版低约 23%。此结果不含采集和游戏，未替换现场程序。现行旧 B、F7 和日常输入保持不变。本人已完成本轮真实游戏对照并主动回传，不重复要求配合。后续现场验证须重新取得授权。

**2026-12-28 15:33 · [gamepair-r2 已完成两段真实对照并收到主动回传](T10_LOAD_STUDY.md#真实游戏双段对照)。** 逐帧预检通过，两段完整，第二段已运行 Tail 2S 和只读旧 B，采集和定位正常应答退出，核对无采集和追踪助手残留。个人性能和手感结果只在对话中判读。现场单次授权已用完，不能再启动此包。没有接键、留图、切换版本或改动日常输入。后续只在隔离工程中分析可降低的计算开销。

**2026-12-28 15:25 · [gamepair-r2 双段构造验证已通过](T10_LOAD_STUDY.md#真实游戏双段对照)。** 本人明确授权本次真实对照。已在普通权限桌面打开单次入口，连接状态检查通过。不能重开本包。现场申请、测量、释放和自愿回传按后续状态处理。

**2026-12-28 15:16 · 本人明确同意一次[《赛博朋克 2077》真实双段对照](T10_LOAD_STUDY.md#真实游戏双段对照)。** 先关闭识别 60 秒，程序自动切换，第二段才打开 Tail 2S、只读使用现有旧 B 进行 CPU 识别 60 秒。仍有 3 分钟切回游戏，回到前台后等 30 秒。光标无法可靠判断菜单，由本人结束后确认全程在玩且场景接近，其他情况不作对照结论。结果自愿交回，不留图、不接键、不操作日常输入。此授权不延伸到重跑、长时取景、改模型、部署或接键。

**2026-12-28 15:15 · [游戏端短检查已收到本人主动回传并正常关闭](T10_LOAD_STUDY.md#逐帧权限与现场入口)。** 确认取得游戏窗口的逐帧提交时间，未观察到可靠的菜单到游玩光标变化。个人汇总只留对话，不能从本次短检查推断是否处于菜单、实际显示帧率或开启识别后的差异。不要求本人重新做短检查。

**2026-12-28 15:13 · [《赛博朋克 2077》前台窗口 10 秒真实逐帧检查通过](T10_LOAD_STUDY.md#逐帧权限与现场入口)。** gamecheck-r13 在目标回到前台后自动计时，报告预热、检查、读取完毕、正常释放和完整性通过。已核对权限助手和测试窗口进程全部退出。仅证明该游戏窗口的逐帧提交时间可取得。光标线索不能证明已从菜单进入游玩。本人自愿回传的数字仅留在对话中。未运行识别，未比较对游戏的影响。下一步须按本人新指令决定。

**2026-12-28 15:12 · [游戏端单次逐帧重试](T10_LOAD_STUDY.md#逐帧权限与现场入口)。** 本人反馈 r12 点击开始回到游戏后一直未计时，旧程序只报告关闭，不能确定具体原因。本人批准仅这一次 10 秒检查在回到游戏前台后倒数 30 秒，不依赖光标判断菜单。点击开始后仍有独立的 3 分钟切回游戏。r13 已完成构造验证，本人再次确认后真实预检通过，程序确认游戏已回前台。仅检查提交时间，不作正式游玩评分。旧包和本次包均已领用，不重复启动。未授权识别对照、取景、接键或日常输入变更。

**2026-12-28 14:57 · [游戏端真实逐帧预检已通过](T10_LOAD_STUDY.md#逐帧权限与现场入口)。** 本人已主动点击并确认管理员权限。gamecheck-r12 回报 `READY guard=closed frames=120`，界面同时显示可以打开游戏。独立停止保护和隐藏窗口 120 次 Present 时间逐帧匹配均通过，预检追踪已停止。已通知本人可开《赛博朋克 2077》。仅预检通过，尚未收到真实游戏检查的回传。助手准备态最多 15 分钟，过期后不沿用之前的授权实例，原包不能重复启动。

**2026-12-28 13:35 · 本人批准[仅游戏端的逐帧验证](T10_LOAD_STUDY.md#逐帧权限与现场入口)，要求先解决权限再开游戏。** 普通权限创建空 ETW 会话返回错误 5。累计计数无法满足逐帧要求，已移除。本人表示进入游戏前可点击，已打开 gamecheck-r12 的普通权限预检界面，需本人主动点击才请求 Windows 确认。安全桌面可能无法使用小米，不得代点、自动提权、更改用户组或系统策略。准备时只跑过模拟追踪和自建隐藏绘图窗口。必须验证空会话清理、120 次提交逐帧匹配及释放后才能开游戏。一次标记已领取，不重复启动该包。没有授权真人采集、个人版、实际识别对照、接键或日常输入变更。以下均为此前记录。

**2026-12-28 13:20 · [进入游戏的准备时间](T10_LOAD_STUDY.md#离屏操作和停止)已从 15 秒延长到最多 3 分钟。** 本人需要更多时间，具体时长由工程先取 3 分钟。从一次确认起，回到游戏和停在菜单共用准备期。确认游玩后自动预热，两段各 60 秒不变。提前就绪不必等满，超时取消，不自动重试。中途无需切回桌面。LoadStudy r10 和 GameProbe r8 通过虚拟时钟及离屏构造验证。未启动真实游戏、追踪或取景，未读取个人库，未接键。现场仍需单独授权。

**2026-12-28 13:09 · 《赛博朋克 2077》[自动对照默认每段一分钟](T10_LOAD_STUDY.md#离屏操作和停止)。** 本人反馈 20 秒太短，未指定具体时长。开发中先改为关闭识别 60 秒、自动开启识别 60 秒，预热和切换单独计算，全程约 2 分 10 秒。只开始一次，中途不用切出，结束自动停止。LoadStudy r9 用非个人绘图跑满两段。GameProbe r7 完成 70 个构造场景、544 项断言，含第二段第 50 秒遇菜单中止。仅游戏端的 10 秒信号检查仍是单独的建议，未运行。未获新现场授权，未接键，个人版和日常输入保持不变。下方 20 秒连测仅为历史记录。

**2026-12-28 13:04 · 《赛博朋克 2077》[游戏帧事件和自动切换构造验证](T10_LOAD_STUDY.md#游戏帧事件构造验证)完成，停在现场授权前。** 仍为一次开始、两段自动切换、自动停止，正常流程不用切出。GameProbe r6 共 69 个场景、502 项断言通过，含 17 组两段流程和 3 组独立子进程模拟清理。LoadStudy r8 自动连测回归通过。切换超时的原因误报已修正。真实 Windows 绑定只编译，测试包只使用构造数据。未启动游戏、追踪、摄像头，未读取个人库，未接键，未改动日常输入。

下一步建议另获授权后，先做[仅游戏端短检查](T10_LOAD_STUDY.md#现场前还缺什么)，先验独立保护再核对实际菜单与焦点、DXGI 成功提交间隔、停止和清理。能否区分菜单与游玩尚不确定。没有真实显示帧、显存或手感结论。不能默认本人同意开始真实对照或使用个人版。以下为此前记录。

**2026-12-28 12:39 · 首款游戏已定《赛博朋克 2077》，[连续两段自动切换](T10_LOAD_STUDY.md#离屏操作和停止)已通过独立构造验证。** 本人切出不便，正常流程只开始一次，留在游戏中，关闭识别 20 秒 → 自动开启识别 20 秒 → 自动停止并释放。切换与预热不计入两段。结果等本人方便时再看，仍只由本人主动回传。不得再要求中途切回控制页确认。需要提前结束时，本人能打开游戏菜单再点游戏外。切出、控制异常或状态不可靠即停，不自动重启。

`20261228-face-load-r7` 验证的是程序绘图、虚构游戏状态和合成帧时间。原地自然转视角是建议场景。真实游戏、焦点与菜单状态、帧时间和显存均未接入，不能从本次构造推断真实影响。未获准启动游戏、真实追踪、取景、读取本人模型、接键或改动日常输入。后续先按另行授权核对游戏端测量与停止途径。下面是此前记录。

**2026-12-28 12:24 · [第六阶段无输出负载验证](T10_LOAD_STUDY.md)独立工程与构造验证完成，停在现场前。** 上次试灯反馈已收到，本人另选 A 授权独立开发和非个人构造验证。无需重问手感、重做模型对照、重采样或重训。`20261228-face-load-r3` 完成三段计时、五分钟实时时钟 4K 绘图、八小时虚拟统计与离屏流程。完整持续段 38.73 次有效判定/秒，帧龄 P95 为 43.1 ms，未见 ≥100 ms 的判定停顿。`20261228-face-load-r5` 另验[内存变化](T10_LOAD_STUDY.md#内存专项)。游戏帧时间只用构造数据，未测真实游戏、显存或手感。未接键、未取景、未访问个人样本或已保存模型，未改日常输入。

下一步先由本人指定游戏和可重复场景，再确定可信的帧时间来源及左键停止方式。现有构造工程没有现场入口。真实游戏测量、Tail 2S、只读加载本人当前版、长时取景及回传范围须另行明确。保留小米 14 唯一控制、Steam Input 启用和 F7 正式版。下面是按当时进度记录的历史，不重开已使用的场次。

**2026-12-28 00:03 · [首次本人自动选图对照](T10_PERSONAL_AUTOFIT.md#首次本人自动选图对照已结束)已完成。** 本人另选 A，AutoFit r3 场次 `20261227-004` 已使用。已重新加载本机当前版，六轮自动示范后完成新 B 和 D 的训练、CPU 复核、一次独立检查和一次推荐试灯。八次采集、八次定位、两次训练均正常退出，交互桌面复核无残留。本人交回的比较结论只在对话判读，本场不另查模型库。不要根据技术记录推断手感、个人准确率或是否保存。优先听本人自由试灯反馈，暂不追加采样。未接键，未变更日常输入。本场授权结束，不自动重开。以下按各自记录时间理解。

**2026-12-27 23:51 · [自动选图和已保存版本对照](T10_PERSONAL_AUTOFIT.md)通过构造验证，20261227-face-autofit-r3 待命。** 本人希望把自动选图加精选多帧的 D 与刚保存的 B 比较。旧 B 用本人指认的本机当前版，原文件没有训练方式字段，获准后核对版本时间和短编号。本场新 B 与 D 共用自动选定的主帧、自然段和留出，D 在同一动作前后各加至多两帧。无需本人选图。每轮约一分钟，最多六轮，建议先三轮。另做一组新动作，程序判断 D 对旧 B、D 对新 B，最多只试一版。接近时优先合格的旧版。旧版保留，可回退。

**停在需要本人配合的地方。** 此次 A 只开发及构造验证。未执行设备发现或取景，未访问本人样本或版本，未训练本人模型或接键。没有操作手机、F7、Steam Input 和 Git。此前十一场记录与夜间原 129 项已核对。未领取新场次。等本人明确[本场范围](T10_PERSONAL_AUTOFIT.md#授权和资料)，包括只读加载当前版、轮数、示范取景及本机内存处理、两次独显训练、CPU 复核、独立检查取景和推荐试灯。若允许新增并设为当前版，试完仍要本人两步确认。持续模式与旧选项不授权启动。下方为历史快照。

**2026-12-27 23:32 · 本人已反馈，并确认[本场模型](T10_PERSONAL_COMPARE.md#首次本人三版比较已结束)已保存。** 以这版为后续试灯的基准，暂不增加示范或重训。保存状态由本人说明，未另行读取或重载验证。下次如获准，可直接加载当前版做独立 CPU 试灯，不必重新选图。仍需区分左右触发体验与眨眼、保持、松开和连续操作的验收。未获新的取景、加载或接键授权。

**2026-12-27 23:31 · [首次本人三版比较](T10_PERSONAL_COMPARE.md#首次本人三版比较已结束)已结束。** 本人另选 A。Compare r4 的 `20261227-003` 已使用。三轮示范、三次训练、独立检查和推荐版试灯完成，所有工作进程正常退出，清空无残留。保存由本人最后确认，技术日志不记录是否保存。本人手感待反馈，不从退出记录推断。没有接键或改变日常输入。不要自动再来，加载、管理版本或再取景需另行授权。下方为此前记录。

**2026-12-27 23:21 · [当场选图与三版比较](T10_PERSONAL_COMPARE.md)完成构造验证，20261227-face-compare-r4 待命。** 本人能看图，难在记住整轮动作和比较三版手感。新版每次轻闭后立即点、重做或跳过，每轮左右各 5 次、自然观看 3 段。最多六轮，建议先做三轮，够用可提前训练。三版用相同动作分别试本人单张、程序单张和本人单张加相邻帧。全部冻结后，另用一组约一分钟的动作自动比较。最多只试一版，接近时优先本人单张。未通过就停，不要求本人排名。

**停在需要本人配合的地方。** 这次 A 仅开发及绘制验证，没有设备发现、取景、个人资料访问、本人训练、本人版本存取、按键、手机、F7、Steam Input 或 Git 操作。没有领取新版场次。此前十场技术记录与夜间原 129 项保留。等本人明确同意[本场授权和资料范围](T10_PERSONAL_COMPARE.md#授权和资料)，包括轮数、取景与内存使用、三版训练、独立检查和推荐试灯。保存并设为当前版另行明确且须本人最后点击确认。旧场次、旧选项及持续模式不授权启动。下方按各自记录时间理解。

**2026-12-27 22:43 · [多轮示范第二场](T10_PERSONAL_LIBRARY.md#第二场已结束)已结束。** 本人要求重来后另用 `20261227-002`，该编号已消费。第一次取景后清空退出，无残留，未训练或保存模型，未接键。本人反馈选项难判断，当前仅讨论建议，未修改选图程序。

**2026-12-27 22:33 · [多轮个人示范首场](T10_PERSONAL_LIBRARY.md#首场主动停止)由本人主动停止。本人选 D，先不重开。** 本次 `20261227-001` 已领取并结束。首次采集与定位均正常退出，已清空，无残留。未启动本场训练、试灯或模型保存。没有本人模型留存。不要认定为识别失败，不自动重试。下方为此前状态。

**2026-12-27 22:24 · [个人模型多轮示范、本机保存、回退与独立 CPU 试灯](T10_PERSONAL_LIBRARY.md)已完成构造验证。** `20261227-face-library-r4` 待命。本轮 A 为工程开发和无设备验证，未领取真实场次、取景、访问个人资料、训练或保存本人模型，也未接键、改变 F7、操作手机或 Git。此前本人两场均结束清空，不可合并。本人愿意多采，建议同场开放三轮，每轮 13 段，可提前训练。全部保留时，左右各 12 次训练、各 3 次检查，另有 6 段自然观看训练、3 段检查。同场不代表跨天。

下一步等本人另行明确本场取景轮数、眼图与数字的内存使用、训练、试灯取景，以及是否允许本人点选后在本机加密长期保留模型并设为当前版。[使用和删除](T10_PERSONAL_LIBRARY.md#本人资料与版本)须提前说明。既往权限和持续模式不能替代本次确认。独立试灯、版本管理各有自己的单次入口。自动曝光不变，夜间原 129 项和此前八场单次标记保留。

**2026-12-27 22:04 · [同版个人训练与 CPU 试灯复测](T10_PERSONAL_FIT.md#同版复测)已结束。** 本人要求「再来一次」，本场使用独立的 `20261227-face-fitagain-r1`，已领取 `20261227-face-fitagain-used`，不可复用。沿用上场流程，用本场新示范在内存重新训练。两次采集、两次定位和训练均已正常退出，无残留。没有保留个人眼图或模型，未接键，F7 保持不变。只记录技术启停，结果文字留在对话中，实际体验由本人判断。本轮授权结束，不自动重开。此前七场的单次标记及夜间原包保留。

**2026-12-27 21:50 · [首次本人内存训练与 CPU 双灯体验](T10_PERSONAL_FIT.md#首次本人体验)已结束。`20261227-face-fit-r14` 已使用，禁止复用。** 本人回来后另选 A，同意一次本场内存示范与训练、CPU 复核和同场第二次取景试灯。两次采集、两次定位和训练进程全部正常退出，已清空，未留下个人样本或模型。未接键，未切换日常输入。项目只记技术退出情况，个人结果文字限本次对话判读。实际手感待本人反馈，不凭退出状态认定验收通过。此次授权已结束，不自动再开。下方待命说明为此前记录。

**2026-12-27 20:29 · [个人双眼训练与 CPU 试灯](T10_PERSONAL_FIT.md)已完成开发和无设备验证，单次包 `20261227-face-fit-r14` 待命。** 本人选 A，授权独立完成工程和构造验证，离开电脑，要求到需要本人配合时停止。已停在此处。`20261227-face-fit-used` 未领取。未做设备发现或取景，未访问个人资料、训练本人模型、留存样本、接键、改动 F7 或操作 Git。旧六场和夜间包均已使用，保护原标记、资料边界和输入清单。

本人提醒选图可能有误。保留[整行选图](C:/rightpad-artifacts/test-results/20261227-face-fit-r14/evidence/located-pick.png)、重选和跳过，对有矛盾的示范降低影响，不自动改标签。[构造联测](C:/rightpad-artifacts/test-results/20261227-face-fit-r14/evidence/timed.log)走完 13 段、显卡训练、内存导出、CPU 复核及 60 秒双灯。试灯只用图像模型。本人轻闭右眼、保持、松开和普通眨眼效果仍待实际体验。

后续须本人回来并[明确同意本次取景及本机内存训练用途](T10_PERSONAL_FIT.md#待本人回来)，试灯还须明确同意同场第二次预览及一分钟体验。两项可一次说明并确认。只有本人点击才打开预览、确认示范、开始训练或再次打开预览。本人不便截图，结果页保留自愿交付文字，项目技术记录不写个人结果。默认不留样或模型。此前的 A、持续模式和单次验证凭据都不授予启动权限。

**2026-12-27 19:55 · [选图版短示范](T10_GUIDED_DEMONSTRATION.md#本人看图选一组)已结束，`20261227-face-choices-r4` 已使用，禁止复用。** 本人另选 A 同意一次 Tail 2S 预览、示范和仅本场内存选图。采集与定位均正常释放，已清空，无残留。结果文字只在本次对话判读，项目只记技术退出情况。未留样、未训练、未接键。保留六场单次标记及夜间原包。本次授权已结束，后续开发、再次取景、训练和留存须按后续明确要求分别处理。下方待命状态为此前记录。

**2026-12-27 19:52 · 阶段 3 [本人看图选一组](T10_GUIDED_DEMONSTRATION.md#本人看图选一组)已完成开发和无设备验证，单次包 `20261227-face-choices-r4` 待命。** 本人选 A 仅授权开发、隔离验证和备包。未启动单次窗口或摄像头，未领取 `20261227-face-choices-used`。下次须本人另行明确同意一次 Tail 2S 预览、短示范和仅本场内存选图。未授权读旧资料、留存、训练、接键、切换 F7 或 Git 交付。此前五场和夜间对照均已使用，保护原包、标记和证据。

沿用预览、定位、六段提示与可选的结果文字回传。先关闭采集和定位，再由本人用小米左键对每段单眼动作[选一组双眼图](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/choose-right.png)或排除，最后统一确认。自然观看允许眨眼。此次只验证配对，结束清空，不能事后训练。已完成两轮绘制人脸计时联测，实际体验待验。不再让本人试旧的自动配对版，无需截图。下方按各自日期理解。

**2026-12-27 19:41 · 本人要求再来一次并由助手看结果。[带文字回传的短示范](T10_GUIDED_DEMONSTRATION.md#结果页文字回传)已结束，`20261227-face-readback-r1` 已使用，不复用。** 本人无法截图。后续体验尽量沿用「交给助手并关闭」，无需本人截图、抄写或记忆结果。保留上版定位和配对算法，取景与定位正常退出，复查无残留。本人主动交给助手的结果文字仅在本次对话判读，不转录入项目。阶段 3 尚未通过，先解决单眼示范选帧问题，不重复同版取景。保留五次单次标记和夜间原包。未留样、未训练、未接键。再次取景或开发按后续明确要求执行。

**2026-12-27 19:37 · [阶段 3 配对重构版](T10_GUIDED_DEMONSTRATION.md#按实际动作配对)单次示范已结束，`20261227-face-events-r15` 已使用，不可重开。** 本人选 A，随后要求继续。中断时尚无单次标记、正式日志和会话目录。只核验通过后仅启动一次。[本次退出记录](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/release.log)确认采集和 CPU 定位都正常释放，复查无残留。保留 `20261227-face-events-used`。未留样、未训练、未接键，未动 F7。窗口内的配对状态及原因不写日志，待本人反馈。此次取景和本场内存配对授权已结束。以下是此前各时点记录。

**2026-12-27 19:27 · [阶段 3 动作配对重构](T10_GUIDED_DEMONSTRATION.md#按实际动作配对)已通过无设备验证，`20261227-face-events-r15` 已备好，未启动。** 本人复测后选 D，预览正常，左右眼均未配对，自然项未知。没有上场个人记录可推断原因。随后选 A 仅做开发、隔离验证和备包。沿用预览与定位，按本人的一次确认、各次实际变化、相邻原图与回睁选择代表帧。允许轻闭、明显跟眯和独立眨眼。未配上的一侧[按段说明原因](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/reasons.png)。无需再试旧版。

[构造对照](T10_GUIDED_DEMONSTRATION.md#配对重构的构造验证)中，同组指定动作旧版选中 36/144，新版 144/144，两版均未收 240 个反例。相同核心代码连续两轮实际计时六段均核对原始帧。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/proof.log)与只核验通过。真实效果未验。新标记 `20261227-face-events-used` 未创建。前三场与夜间对照均已使用，旧包和标记保留。下一步等本人另行同意一次新版 Tail 2S 预览和仅本场内存配对，不留样、不接续训练。未授权查看旧个人资料、训练、接键、改 F7 或 Git 交付。以下为此前各时点记录。

**2026-12-27 19:04 · 本人要求「再来一次」，[同版短示范复测](T10_GUIDED_DEMONSTRATION.md#同版短示范复测)已关闭。** 保留 steady-r8，另备 `20261227-face-steadyagain-r2`，只调整单次任务名、标记与校验，定位、配对、界面和取景参数未改。准备时 r1 构造联测未全部配对，保留失败记录，r2 相同输入复测通过，波动原因未确定。[本次退出记录](C:/rightpad-artifacts/test-results/20261227-face-steadyagain-r2/evidence/release.log)确认采集与定位正常释放，无残留。两次修复版均已使用，保留全部单次标记，不再调用。未留存个人图像或配对结果，未训练、接键或变更 F7。本人体验和配对结果待反馈，未授权再次取景。

**2026-12-27 19:00 · [定位修复版短示范](T10_GUIDED_DEMONSTRATION.md#闭眼时的定位与中断处理)已关闭，steady-r8 已用，待本人反馈。** 本人另选 A，同意一次 Tail 2S 预览和本场内存配对。[退出记录](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/release.log)确认采集端 25252、CPU 定位端 15588 正常释放，退出码均为 0，复查无残留。14 项清单复核通过，保留 `20261227-face-steady-used`，不得重开。本次授权已结束。只凭此记录无法判断闭右眼和眨眼时的预览、六段完成情况或配对结果。未留存眼图、训练或接键。下方 18:57 为启动前的准备记录。

**2026-12-27 18:57 · [阶段 3 短示范定位修复](T10_GUIDED_DEMONSTRATION.md#闭眼时的定位与中断处理)已通过构造验证，单次包 `20261227-face-steady-r8` 已准备，尚未取景。** 本人在夜间测试后另选 A，只开发并验证。闭眼时仍确认单脸、双眼中心和同帧面部位置相符才辅助校正眼角。单帧缺图不补样本、不更新 100 毫秒期限，旧点击作废。真正丢失目标仍排除当前段。预览短暂缺图保持左右布局，示范中断后如有下一段，回到预览时显示原因。

[构造联测](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/locator.log)两次自然观看、左右各两次均配对，最终包的 24 帧人为偏移全部恢复。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/proof.log)和只核验通过，工作进程均已退出。未用摄像头、个人资料、训练或按键，未动 F7。旧 guided-r12 和夜间包已用，继续保留原标记和清单。新系列单次标记 `20261227-face-steady-used` 未创建。等本人另行明确选择后，只对 steady-r8 做一次预览和内存示范，不留存、不接续训练。本人自然眨眼、闭右眼时还能否看见当前双眼、示范能否完成均待确认。下方为此前记录。

**2026-12-27 18:41 · [夜间开灯对照](T10_PAIR_WATCH.md#夜间开灯实测已结束)已完成，建议日夜均保留自动曝光。** 本人明确开始后，`20261227-face-pairnight-r1` 两档均完成。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-exit.json)通过，独立保护恢复自动曝光，退出后复核人脸测光、0 EV、ISO 100～6400、预览关闭，采集、定位、保护进程和临时任务无残留。本人主动提交的数字仅在当次对话判读。白天和夜间两包均已使用，保留清单和标记，不再调用。本次授权已结束。

**2026-12-27 18:33 · [个人双眼方案](T10_PERSONAL_MODEL_PLAN.md)阶段 3 首次[短示范](T10_GUIDED_DEMONSTRATION.md)已关闭。** 本人选 A，同意一次 Tail 2S 取景与本场内存配对。20261227-face-guided-r12 已用，单次标记保留，勿重开。[退出记录](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/release.log)确认采集端 7196 和 CPU 定位端 19044 均正常释放，退出码 0，无残留。仅凭记录无法判断是否完成六段、是否确认或三项配对情况。没有保存眼图、动作或配对结果，没有训练或接键。本次授权已结束，再次取景、留存或训练须另行约定。

此前[离线核验](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/proof.log)通过，官方 CPU 定位从程序绘制的 4K 人脸取得同帧眼图，约 27 秒的六个构造片段均找到对应帧。本人随后反馈闭右眼和眨眼都会提示「正在寻找双眼」，选 B 只分析原因和方案，未改程序。夜间曝光对照没有验证这一问题。本人愿意为效果多次配合，优先查明具体缺口。

**2026-12-27 · [阶段 1、2 构造验证](T10_BINOCULAR_SYNTHETIC.md)已完成。** RTX 4080 SUPER 已训练程序生成的双眼图案，导出 ONNX 并结束训练端后，独立 C# 程序已在 Ryzen 7 9800X3D 上验证 CPU 推理、同帧裁切、分段标记和一排双灯。构造演示不用本人做动作。本人亮灯验收仍先看右眼自然轻闭、左眼稳定、跟眯、眨眼、保持和松开，保留防闪。

[旧方案与试验记录](HISTORY.md#面部识别历史记录)只供追溯。不要按旧的 P1～P7 顺序重开任务、继续调旧阈值或重新安排三排体验。未授权再次取景、个人资料访问、留存或训练。已用单次包不复用。F7 日常输入保持原状。下方按日期保留历次结论。

**2026-12-27 16:12 · [眼睑间距版](T10_JOINT_WATCH.md#左右眼漏亮与眼睑间距候选)本人验收未通过。** 体验后本人选 H，明确表示整体比上一版 lampfix-r3 更差。停止推进此次组合判法，保留上一版已确认有效的防闪处理。本人未说明本版具体退步项。此前选 A 启动的 `20261227-face-lamplids-r3` 已使用。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/joint-view.log)显示已确认预览，进入计时后提前结束，[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/joint-exit.json)为 Stopped。采集和模型正常退出，无残留，不复用。未记录具体停止原因或个人亮灯情况。右眼无法触发、左眼不稳定、闪烁消失是对上一版 lampfix 的反馈。未改相机设置或日常输入，夜间曝光包独立等待。

**2026-12-27 16:04 · [一分钟亮灯修复版](T10_JOINT_WATCH.md#一分钟版本人反馈与修复)本人验收未通过。** 本人确认提示闪烁消失，右眼仍无法触发，左眼时灵时不灵，整体不好用。 本人选 A，`20261227-face-lampfix-r3` 已使用。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/joint-view.log)显示已确认预览、进入计时、提前结束。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/joint-exit.json)为 Stopped，采集与模型均正常退出，无残留。单次机会已用，不复用。提前停止原因未确认。零触发、提示反复闪烁是本人对上一版 lampminute 的反馈。夜间包仍单独等待。

**2026-12-27 15:51 · [一分钟亮灯体验](T10_JOINT_WATCH.md#延长至一分钟)进入计时后提前停止。** 本人反馈上次 12 秒太短，要求再试。保持原识别判断，准备 4 秒、自由体验 60 秒。新包 `20261227-face-lampminute-r1` 无脸联调完整通过。真人[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/joint-view.log)为提前结束，[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/joint-exit.json)为 Stopped，采集和模型均已正常退出，无残留。日志未指明停止原因，不能据此判断本人手感或是否主动停止。单次标记已占用，勿重开。夜间曝光对照未启动。

**2026-12-27 15:45 · [一排两灯 r4 单次真人体验](T10_JOINT_WATCH.md#2026-12-27-单眼亮灯体验)已正常结束，待本人反馈。** 本人强调实际体验优先、加快进度，已明确选 A 启动 `20261227-face-lampwatch-r4` 一次。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-view.log)和[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-exit.json)通过。采集与模型均正常退出，无残留。机会已用，不复用 r4 或 r2。未保留画面、动作或亮灯结果，勿从流程成功推断本人体验。三排 DEF 仍有效。未读取个人样本、训练、接键、调整相机或更改日常输入。夜间曝光测试未启动，仍等本人明确要求开始。

**2026-12-27 · [双眼收窄、减速和跟眯对照](T10_DYNAMICS_STUDY.md)结束，暂不转真人。** 本人选 A。公开组 252 段复现后冻结，[新时序组 288 段](C:/rightpad-artifacts/test-results/20261227-face-dynamicsstudy-r2/evidence/replay.log)中双眼动态判断相对 Fixed 的常规多帧误报 51 → 26 次，普通目标及时首报 180 → 181 / 192。新增 6 次、另 5 次变迟，含 4 次连续动作。右侧轻闭 6 / 6，明显跟眯 12 / 12。仅 3 次完整通过旧释放尺度。另 24 段同像或共同前缀反例全部误报。后续优先拆分回睁后首报、连续动作和释放问题，不把构造结果当本人验收。三排 DEF 不变。未取景、访问个人资料、训练、接键或部署，今晚曝光包仍等本人明确开始。

**2026-12-27 · [一帧确认独立验证](T10_CONFIRM_STUDY.md)结束，不推进真人观察。** 本人选 A。固定旧函数后，[r2 新构造组](C:/rightpad-artifacts/test-results/20261227-face-confirmstudy-r2/evidence/replay.log)252 段。Fixed 保住 109 次正常动作的及时首报，但无意图区间误报仅从 72 / 108 减到 67 / 108，62 次多帧误报全部通过。取帧或送达间隔变长时新增 24 次提前熄灭，故障后下一次仍 60 / 60 按时报对。只针对疑似回睁延长等待覆盖不到多数误报。后续优先检查多帧误报的早期信号和已亮后的连续性，保留跟眯。未改原算法、取景、访问个人资料、训练、接键或部署。三排 DEF 仍有效，今晚曝光测试独立等待本人明确开始。

**2026-12-27 · [闭眼、保持和回睁对照](T10_PHASE_STUDY.md)完成。** 本人选 A，继续离线。[r4 构造验证](C:/rightpad-artifacts/test-results/20261227-face-phasestudy-r4/evidence/checks.log)共 812 段。回睁直接否决会漏掉短暂放松，跟眯接近追平即拒绝也有漏报。事后顺序回放只在首次信号疑似回睁时等下一帧，Fixed 上保留原有 294 次回睁前同向首报，其中 16 次晚 8 或 21 毫秒，无意图段误报由 66 降至 36。尚无独立留出，不改善原有熄灯偏晚，未合入。三排 DEF 不变。后续可先独立验证两帧以上假动作、断开及连续动作。本轮未取景、读个人资料、训练或接键。今晚的单次包仍等本人明确开始。

**2026-12-27 · [第五版暗带与单眼轻闭对照](T10_BAND_STUDY.md)结束，保留原版作对照。** 本人要求等待夜间测试期间继续推进项目。独立构造研究，每组 274 段，[r3 两组验证](C:/rightpad-artifacts/test-results/20261227-face-bandstudy-r3/evidence/checks.log)通过。同列比较能缓解部分局部干扰，但动作中可测区域变窄时新增漏报，错峰眨眼仍误报，部分回睁熄灯晚一帧。未合入、未取景、未读个人资料、未训练或接键，三排 DEF 不变。后续可优先离线研究回睁时首次误报和及时熄灭。今晚单次包仍待本人明确开始。

**2026-12-27 · [今晚独立两档单次包](T10_PAIR_WATCH.md#12-月-27-日晚独立单次包)已备好，尚未启动。** 本人选 A，仅准备 20261227-face-pairnight-r1，等待本人晚上明确说开始。白天 r11 已用，旧标记和记录未变，夜间新标记尚未创建。沿用 r11 的 4K60 自动与手动 1/60 秒、ISO 6400 两档及相同测量规则。[五组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-pattern.log)、[独立保护模拟](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/independent.log)和[包核验](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/verify-only.log)通过，无测试残留。本次未访问真机或操作寻影大师，不自动启动。后续本人明确当场授权后只用夜间新包，先只读检查，再按专题执行一次，勿复用白天的包。

**2026-12-27 · [r11 白天两档真人对照](T10_PAIR_WATCH.md#r11-白天实测已结束)已完成，单次机会已使用。** 本人明确选择在白天测试。两档均正常结束，保护程序确认自动曝光恢复，[退出核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-exit.json)通过，无临时任务或本轮进程残留。本人主动提交的摘要仅在当前对话判读，不转录个人数字。建议保留自动曝光。白天测试不能替代夜间对照。不可复用旧包或重置标记，后续夜间测试需另行决定并准备独立单次包。

**2026-12-27 · [Tail 2S 两档观察 r11](T10_PAIR_WATCH.md#r11-先布防再显示首页)已准备，未使用。** 本人选 A，仅开发和隔离验证。当前候选 20261227-face-pairwatch-r11 先启动独立保护，确认就绪后才显示首页，点击开始后再核对原设置。首页 5 分钟，预览另计 60 秒，确认后 90 秒，手动档保护仍限 60 秒。与 r10 相同的前台点击、焦点交接和手动参数检查。已通过[启动与超时回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/watch-check.log)、[临时任务](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/independent.log)、[五组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-pattern.log)及[单次包离线核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/verify-only.log)。6 个模型正常退出，无本轮任务和进程残留。未操作真机、寻影大师、日常输入或个人资料。未取景、未消耗正式观察机会。暂保留自动曝光，等待本人夜间另选一次真人两档对照，不再单独反复测试开关。正式启动后即使首页超时或关闭也不退还单次机会。

**2026-12-27 · [r10 同路径无取景实测](T10_PAIR_WATCH.md#r10-同路径无取景实测)通过，自动曝光已恢复开启。** 本人另选 A，[PairTrial r3 唯一一次实测](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/TrialOnce-639339457036583283.log)使用与 r10 哈希一致的前台切换、点击、读值和保护代码。程序自行确认手动 1/60 秒、ISO 6400，两次焦点返回及窗口恢复均通过。原 r10 只读复查确认自动、人脸测光、0 EV、ISO 100～6400、预览关闭。无任务或保护进程残留。旧标记保留，本次试验标记已用，正式观察机会未动。未取景、启动定位或改手动值。r1 无点击预演曾在启动保护时失焦，r3 先布防再显示窗口通过。原 r10 正式观察窗口的启动顺序未改，建议下一步只做隔离适配与验证，不重复单独开关。真人画质对照未授权。

**2026-12-27 · [Tail 2S 两档观察 r10](T10_PAIR_WATCH.md#r10-前台换档候选)已接入前台换档并完成隔离验证，未实机验收。** 本人选 A，仅开发。第一档采集和模型结束后才移交焦点到指定寻影大师窗口，复核手动档及焦点归还后进入第二档，结束恢复自动。其他失焦及最小化仍停止。保留独立保护、眼区算法与主动提交。r10 [前台回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/watch-check.log)、[五组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/night-pattern.log)、[离线包核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/verify-only.log)通过，6 个模型正常退出，无临时任务或测试进程残留。程序向前台控件所在窗口定向发送按下和松开，实际效果与上次助手直接点击仍待对照。建议另选一次不取景的同路径实机验证，先做独立入口。未操作相机或寻影大师，未取景、访问个人资料或占用正式观察标记。暂保持自动曝光，未授权执行后续步骤。

**2026-12-27 · [Tail 2S 前台点击对照](T10_PAIR_WATCH.md#前台点击对照)通过，自动曝光已恢复开启。** 本人另选 A，助手将寻影大师恢复前台，在 PairRecovery r4 独立任务布防后正常点击关一次、开一次。界面及[程序连续 39 次读值](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/Foreground-dc8f30fadf7d47bdbc7ea17ec5476937.trace)均为 1/60 秒、ISO 6400。未调手动参数。恢复后两次核对自动、人脸测光、0 EV、ISO 100～6400，预览关闭，窗口已恢复最小化，r8 只读复查通过。无残留，旧标记不变，前台验证标记已用，未取景或占用正式观察机会。前台点击可用，后台切换原因仍未单独确定。建议保持自动，下一步先隔离适配前台换档和恢复，避免直接运行 r8 的后台切换。未授权后续真人观察。

**2026-12-27 · [Tail 2S 第二次独立保护实测](T10_PAIR_WATCH.md#第二次独立保护实测)结束，自动曝光保持开启。** 本人另选 A，授权一次新诊断。PairRecovery r3 [真机记录](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/Control-0f3b8d857dc94bb48498063361488ae9.trace)显示请求关一次，八次读到界面开关关，但始终只有自动 ISO 范围，未找到手动快门和 ISO 控件。保护端主动开一次并两次确认原配置，r8 只读复查通过。未确认传感器切至手动或本次手动数值，暂停 r8 两档真人观察。新诊断标记已用，临时任务和保护进程无残留。未取景、定位、改手动值或动日常输入。正式观察机会未用。若另获授权，优先对照前台操作，不重复同一路径。

**2026-12-27 · [Tail 2S 独立保护实测](T10_PAIR_WATCH.md#独立保护实测)结束，自动曝光已确认开启，手动切换未通过。** PairWatch r8 只读检查通过。本人随后选 A，另行授权一次无取景切换。PairRecovery r1 已布防，发起一次切换检查后未收到手动确认，退出 70。[事后只读复核](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/InspectOnly-639339442824279234.log)和 r8 再查均确认自动、人脸测光、0 EV、ISO 100～6400、预览关闭。无法确定开关是否短暂关闭，不可沿用早前手动读数认定通过。r2 仅补诊断并用虚拟设备验证。保护测试标记已用，禁止重试或重置。正式观察标记未用，暂停真人两档，建议保持自动。没有取景、定位或调整手动参数，日常输入不变。

**2026-12-27 · [Tail 2S 两档曝光实机候选](T10_PAIR_WATCH.md) 20261227-face-pairwatch-r8 已准备，未使用。** 本人此前单独授权无取景开关检查一次，关后寻影大师显示 1/60 秒、ISO 6400，重开后人脸测光、0 EV、ISO 100～6400 已复核恢复。随后选 A，仅开发和隔离验证。固定 4K60 自动与手动两档，同帧分侧统计、放大图及可选一键回传。r8 [临时独立任务模拟恢复](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/independent.log)、[官方 CPU 无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/night-pattern.log)与[离线核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/verify-only.log)通过，任务、保护进程和模型无残留。真实控制程序未接触设备或寻影大师，未取景、未访问个人样本或实际提交。暂保留自动。下一步建议另选 InspectOnly 只读核对真实控件。真实切换、恢复验证、本人观察未获授权。旧标记、日常 F7 和三排 DEF 不变。

**2026-12-27 · [Tail 2S 夜间自动与手动曝光对照](T10_EXPOSURE_PAIR.md)完成开发与隔离验证。** 本人选 A，仅离线。ExposurePair r2 复用原眼区算法与分侧计数，固定 4K60，等倍率放大对照，支持主动交付模拟。两轮构建及[五组构造](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/checks.log)、[模拟恢复](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/guard.log)与[摘要接收](C:/rightpad-artifacts/test-results/20261227-face-aepair-r2/evidence/summary.log)通过。建议暂时保留自动。下一步优先只读核对两种模式含未启用参数的可备份性。尚未验证真机备份、恢复或画质，无真实入口。未查询设备、操作相机设置、个人资料、日常输入或 Git，未训练、接键或实际回传。旧单次标记不复用，三排 DEF、日常 F7 不变。

**2026-12-27 · [Tail 2S 自动曝光检查](T10_EXPOSURE_CHECK.md)已完成离线开发与隔离验证。** 本人选 A，关心自动曝光应否开启。建议面部辅助输入暂时保留自动。上次 NightWatch 三档均报告自动，逐帧曝光时间与 ISO 缺失不改变该判断。本轮未查实时开关。独立工具分开显示开关、预热 1 秒、前 4 秒和后 11 秒的读数，[r2 构造检查](C:/rightpad-artifacts/test-results/20261227-face-aecheck-r2/evidence/checks.log)通过。采纳[第二对话眼区研究](T10_EYE_RELIABILITY_STUDY.md)的分侧解释，维持现有判据。决定夜间开关仍需同条件比较眼睑清晰度与稳定性。未操作设备、个人样本、日常输入或 Git，未训练、接键或新增回传。三排 DEF 和日常 F7 不变，未获后续取景或改设置授权。

**2026-12-27 · [Tail 2S 逐帧曝光与 ISO 独立排查](T10_FRAME_METADATA_STUDY.md)已完成。** 本人选 A，第二对话眼区研究提示词已交付，主对话静态比对 JointWatch 复测和 NightWatch 新版的真实构建。两版曝光读取与封包一致。[48 段构造验证](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/study-check.log)与复跑通过。即使只有一帧有效，摘要也保留单项中位数。统计时长差异可以产生旧版有值而新版缺失的结果，多种原因可生成同一摘要，实际缺值点及自动偏暗原因仍未知。见[帧属性结论](T10_FRAME_METADATA_STUDY.md#夜间亮度和下一步)。未操作设备、本人资料或日常系统，未训练、接键或扩展回传。三排 DEF、日常 F7 和单次标记不变，没有后续取景授权。

**2026-12-27 00:20 · [NightWatch 新版单次观察](T10_NIGHT_WATCH.md)和一键回传已完成。** 本人另选 A，20261227-face-nightshare-r2 已运行一次，[三档顺序完成](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-view.log)，[退出核验通过](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-exit.json)，6 个工作进程正常退出，无残留。本人主动提交摘要，本次自动曝光模式可读，逐帧曝光时间与 ISO 缺失，偏暗原因仍未知。技术记录不保存本人测量，不需要本人抄写。新旧单次标记均已使用，不重开，无后续取景授权。三排 DEF、日常 F7 和原资料期限不变。

**2026-12-27 凌晨 · [NightWatch 新版单次包](T10_NIGHT_WATCH.md#新版-r2-准备记录) 20261227-face-nightshare-r2 准备阶段记录。** 本人先选 B 免记忆、免抄写，后选 A 仅联调和准备。[摘要回归](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/summary-check.log)、[官方 CPU 模型五组无脸彩条联调](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-pattern.log)和[离线核验](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/verify-only.log)通过。7 个模型进程正常退出，无残留。未枚举或打开摄像头，未提交本人数据。

**2026-12-27 凌晨 · [旧版 NightWatch r3](T10_NIGHT_WATCH.md)单次启动已结束，标记已占用。** 本人选 A，跨午夜沿用任务 20261226-face-nightwatch-r3。[五组无脸彩条联调](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-pattern.log)和[只核验入口](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/verify-only.log)通过，七次模型正常退出。随后本人另选 A，单次窗口停在首页，[未开始预览](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-view.log)即[正常退出](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-exit.json)。未打开视频流，没有本人三档结果，不重开。真实三档可用性和自动曝光偏暗原因仍未知。原方法和 C 仅对照，F 仍只用于离线研究。

**2026-12-26 · [NightStudy 夜间成像自动分析](T10_NIGHT_STUDY.md)已完成开发和隔离验证。** 主对话选 A，独立构造分析 4K60／50／30 的同帧曝光与 ISO、左右眼画质、原方法和 C、F 的可测性与连续性。[r2 离屏验证](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/night-check.log)和[自动分析示例](C:/rightpad-artifacts/test-results/20261226-face-night-study-r2/evidence/patterns/overview.png)通过。F 仍只作离线对照。未接真实输入源、模型或个人资料，未操作设备、训练、接键或改日常版。数字汇总只做[可选设计](T10_NIGHT_STUDY.md#以后可选的数字汇总设计)，没有个人写盘入口。实机三档效果与自动曝光偏暗原因仍未确定。无后续取景、保存或读取授权，三排 DEF 和日常 F7 不变。

**2026-12-26 23:42 · [JointWatch 单次复测](T10_JOINT_WATCH.md#单次复测已完成)已完成。** 本人另选 A，修复异常退出，增加首帧阶段诊断，预览不查曝光。四组构造联调通过后，复测 r1 按当前设置只运行一次。[预览、确认、计时和结果页](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/joint-view.log)成功，两端正常退出，[核验](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/joint-exit.json)和进程复查无残留。本人确认两种方法可比较，逐帧曝光与 ISO 均有数值，未记住具体读数。尚不能判断方法优劣或自动曝光偏暗原因。未保存本人图像或测量，未调相机、训练或接键。两次标记均保留，无后续取景授权。三排 DEF 与日常 F7 不变。

**2026-12-26 23:32 · [JointWatch r7 单次观察](T10_JOINT_WATCH.md#r7-单次观察已结束)已结束，未进入计时。** 本人另选 A，点开始预览后没看到相机画面就结束。[技术记录](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-view.log)显示采集和模型已就绪，但两端都未正常应答关闭，已强制回收并逐一确认无残留。不能确定首个故障点，未获取真人测量结果。单次标记已占用，不复用、不自动重开。后续复测见上条。

**2026-12-26 · [Tail 2S 曝光与双眼联合观察](T10_JOINT_WATCH.md)的 r7 单次包准备记录。** 本人选择 A，主线只用内存生成的 4K 无脸彩条与官方 CPU 模型联调。[三种情形与退出](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-pattern.log)和[包核验](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/verify-only.log)通过。并行 [LightStudyNext](T10_LIGHT_STUDY_NEXT.md) 的 F 仅作离线对照，主线沿用原方法与 C，均不据此判向或接键。已提供独立运动研究提示词。未接触本人样本、训练、变更相机或日常输入。后续单次启动已结束，见上条。

**2026-12-26 · [Tail 2S 曝光与 4K60／50／30 对照](T10_EXPOSURE_STUDY.md)已完成独立离线验证。** 本人已反馈 P3v 修复版结果，房间侧光位置固定。主对话选 B，独立 ExposureStudy 分开读控件和帧元数据，比较画面送达、整体亮度与原图眼区细节。[构造验证与限制](T10_EXPOSURE_STUDY.md#隔离验证)已核对两套运行环境。没有真实取景入口，尚不清楚 Tail 2S 是否提供逐帧快门、ISO 和增益，未选出真实最佳帧率。未操作设备或个人样本，未训练、接键、部署或操作 Git。并行眼区算法研究独立交接。此前单次授权已结束，三排 DEF 与日常 F7 保留。

**2026-12-26 · [P3v 修复版单次复测](T10_IMAGING_P3V.md#修复版单次复测)已完成，待本人反馈结果页内容。** 本人另选 A，复测 r2 通过隔离验证后仅取景一次。计时完成，采集和模型均正常退出，已复核无残留。结果页也可能为测量不足，不能据此判断哪侧较暗。未保存本人画面或测量，未操作寻影大师或调整相机参数。初次与复测的单次标记均已保留，无后续取景授权。日常 F7 与三排 DEF 不变。

**2026-12-26 · [P3v 双眼成像检查](T10_IMAGING_P3V.md)单次取景已结束，未取得本人结果。** 本人选择 A，明确自行处理寻影大师预览。r2 已进入倒计时，未看到结果，技术记录为提前停止。采集与模型均已正常退出且无残留，停止原因未确定。r3 避免重复确认误停并细分停止提示，[16 项离屏检查](T10_IMAGING_P3V.md#本人观察及停止保护)通过，未再取景。未保存本人资料、读取旧样本、改变相机参数或操作寻影大师。未训练、接键、部署或改变日常 F7。三排 DEF 保留。本次授权结束，复测尚未选择。

**2026-12-26 · [P3u 双眼成像诊断](T10_IMAGING_P3U.md)开发与隔离验证完成。** 本人发现夜间 Tail 2S 自动曝光偏暗、手动反而变亮，左右眼也有明暗差。此前独立排查读到手动 1/60 秒、ISO 6400，已恢复自动人脸测光、0 EV、ISO 100～6400 和原预览开关。本人 E 仅指未看到或未留意该次曝光对照，P3t 亮灯体验仍未知，三排 DEF 有效。本轮选 A，独立工具支持双眼放大、亮度与细节分组对照。[第四轮验证](T10_IMAGING_P3U.md#验证与限制)通过，当前只有生成图案演示。未取景、加载模型、操作寻影大师、读取本人资料、训练、接键或改动日常 F7。尚未选择真机验证，无后续设备、取景或个人资料授权。

**2026-12-26 · [P3t 右眼信号单次观察](T10_PERSONAL_RIGHT_P3T.md)已结束。** 本人选 A。[隔离验证](T10_PERSONAL_RIGHT_P3T.md#隔离验证)通过后完成一次 Tail 2S 右眼 38 秒观察。[采集与模型均正常退出](T10_PERSONAL_RIGHT_P3T.md#单次运行与边界)，已复核无残留。结果只在本机窗口显示，未保存本人资料或读取旧样本。尚待本人反馈亮灯、误报、漏报与舒适度，三排本人结论仍为 DEF。未训练、接键、部署或改变日常 F7。取景授权已用完，原三场期限不变。没有后续读取、取景或复测授权。

**2026-12-26 · [P3s 右眼信号观察准备](T10_PERSONAL_RIGHT_P3S.md)已完成。** 本人选 A，范围截至隔离构造。[第二轮验证](T10_PERSONAL_RIGHT_P3S.md#验证和结论)通过，右眼已按 P3r 独立右侧判法和原间距对照实现逐帧处理。38 秒为正式观察设计，尚未实际取景。当前只有构造测试入口，未打包真实启动路径。[左眼研究](T10_P3S_LEFT_MECHANISM.md)发现信号先后也会受有序噪声和错峰眨眼影响，未接入实时判断。未打开相机、模型或个人资料，未训练、接键、部署或改动日常 F7。单眼本人验收仍为 DEF。原三场期限不变，无后续读取或取景授权。

**2026-12-26 · [P3r 左右眼分别判向与短确认](T10_PERSONAL_SIDES_P3R.md)已结束。** 本人选择 A 并行研发。复核发现短暂方向可掩盖回睁误报，构造复现后修正，[r3 隔离验证和预检](T10_PERSONAL_SIDES_P3R.md#隔离验证与保护)通过。由主执行者在原有效期内仅一次只读对照 P3k r1、P3l r2、P3o r1。原件前后一致，期限不变，读取授权已结束。左侧新条件过严，右侧间距值得独立验证，统一追加等待有明显代价。停止在这批资料上继续筛选同类门槛。未取景、训练、接键、部署或改变日常 F7。单眼本人验收仍为 DEF。[后续建议](T10_PERSONAL_SIDES_P3R.md#结论与边界)尚未选择。

**2026-12-26 · [P3q 单眼离线候选对照](T10_PERSONAL_CANDIDATES_P3Q.md)已结束。** 本人选 A，暂停后明确继续。并行研究后完成 [r3 隔离验证](T10_PERSONAL_CANDIDATES_P3Q.md#验证与资料保护)，由主执行者在原有效期内一次只读核对 P3k r1、P3l r2、P3o r1，原件前后一致，本次读取授权已结束。严格合议仍漏报，模型间距仍有自然反例和方向问题。暂不接键或重复同版体验。未取景、训练、部署或改变日常 F7。单眼本人验收仍为 DEF。个人资料各自期限不变，后续步骤待本人另行决定。

**2026-12-26 · [P3p 三场整段离线对照](T10_PERSONAL_WHOLE_P3P.md)已结束。** 本人选 A，[构造验证和技术时段预检](T10_PERSONAL_WHOLE_P3P.md#验证与收尾)通过后，按原有效期仅一次只读核对 P3k r1、P3l r2、P3o r1。加密原件前后一致，各自期限不变，本次授权已结束。比较保留多次变化与自然反例，尚无可用于自由输入的可靠早期判据。个人结果不写入通用证据。未重新取景、训练、接键或改动日常 F7，单眼验收仍为 DEF。后续读取、取景及其他操作均需另行决定。

**2026-12-26 · [P3o 自适应个人观察](T10_PERSONAL_ADAPTIVE_P3O.md#本人观察)。** 本人选 A，已开发按双眼稳定程度安排提示与回睁等待的独立窗口。[隔离验证](T10_PERSONAL_ADAPTIVE_P3O.md#隔离验证)通过后仅开一次 Tail 2S。观察已结束，工作端均正常退出并核实无残留。本人选择保留，版本 3 另存相对分段边界，沿用本机加密及 7 天期限。使用 [新版资料管理](C:/rightpad-artifacts/test-results/20261226-face-personal-p3o-r1/candidate/My-Eye-Data.cmd) 可查看和删除新旧格式。旧入口无法读取新格式。时序与个人回放细节不进通用文档。自动跳过和等待恢复均已生效，仍有多次变化、回落后再收窄等歧义。未建立可靠方向标签，未训练、未接键，单眼验收仍为 DEF，日常版未变。取景及本次保留授权已结束。后续建议先离线核对整段信息，尚未另获授权。

**2026-12-26 · [P3n 个人动作分段与配对对照](T10_PERSONAL_SEGMENT_REVIEW_P3N.md)。** 本人选择 A，完成离线分段改进并只读对照 P3k r1 和 P3l r2。新方法先从稳定时段建立可达的参考，再独立找收窄和回睁，最后才关联提示。能找出原先漏掉的变化，但未解决多段歧义和恢复不足。自然观看也可碰巧满足单段时间条件。不能把候选当作训练真值。本次访问结束，原件核对未变，仍按各自 7 天期限处理。没有取景、训练、接键和日常输入改动，验收仍为 DEF。建议如获授权再改进观察时机，先等自然稳定再提示，为回睁保留余量，按时结束。尚未实施。

**2026-12-26 · [P3m 本机曲线与离线核对](T10_PERSONAL_CURVES_P3M.md)。** 本人选 A 后在有效期内只读核对 P3k r1 与 P3l r2 已保留的加密数字。三路历史结果逐帧一致，原件前后核对未变。新增仅在内存显示的曲线查看器，保留原回答与未确认状态。旧配对的参考波动会使门槛超出量程，未配对不能推断本人未做。无指令时也可能有强差异及持续报告。建议如获授权先离线改进无方向分段与配对，保留歧义，尚未实施。未训练、未接键、未取景，单眼验收仍为 DEF，日常版不变。各场原有 7 天期限不变。本人数据和回放细节不进通用证据。此次分析授权到此结束。

**2026-12-26 · [P3l 个人观察开场检查](T10_PERSONAL_SEGMENTS_P3K.md#p3l-开场检查)。** 本人选 A 后，仅将个人观察预览确认后的等待上限改为 15 秒。沿用连续四次合格的条件，增加开场分类汇总。修复 r1 构造测试中的错误时间，r2 隔离验证后仅取景一次。[本次技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-view.log)显示开场 318 毫秒就绪，完成约 50 秒观察及本机加密保留和回放核对。此次出现过短暂无脸与右眼暗带缺失，不能倒推 P3k 第二场原因。核对无残留进程，授权已结束。

P3k r1 与 P3l r2 已各保留一场离线对照资料，按各自 7 天期限使用。个人回放计数、动作时序和回答细节不得进入通用证据。当时建议的本机离线检查已在 P3m 实施，未确认资料不能当成方向标签。未训练、未接键，单眼体验验收仍为 DEF。日常输入系统未变。未获下一步授权前不再取景、不再读取个人资料。

**2026-12-26 · [P3k 分段个人观察](T10_PERSONAL_SEGMENTS_P3K.md#本人观察)。** 本人选择 A 后完成独立采集改造，约 50 秒共八段。各段重建参考、核对连续性、独立回放，定位中断剔除受影响段，失焦、取消或异常仍整场丢弃。取代 P3g 计时后漏检 750 毫秒整场停止。保留开场 5 秒连续四次合格要求。未用跟踪器补缺测。

[r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-view.log) 完成观察并首次经本人前后两次选择保留本机加密数字，已有离线对照资料。按原定 7 天到期，到期后打开资料或下次保留时清理。不能把采集完整或提示方向视为动作真值。本人随后明确「再来」，[r2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r2/evidence/sample-view.log) 开场未就绪，尚未开始计时，未另存资料。两次都已核实退出。具体个人回放数据不写入通用文档。未训练，未接模拟或正式按键，未改变日常输入，单眼验收仍是 DEF。两次授权均已结束。后续 P3l 已增加开场检查。

**2026-12-26 · [P3j 眼周跟踪真人对照](T10_PERSONAL_TRACKING_P3J.md#本人对照结果)已结束。** 本人选 A，首次约 13 秒未发布汇总，本人说明出现其他弹窗并明确要求再来。第二次[实际计时 30.031 秒](C:/rightpad-artifacts/test-results/20261226-face-personal-p3j-r2/evidence/tracking-view.log)，1249 次回包均有及时的官方双眼位置，本次真实漏检为零。刻意不给跟踪器新坐标 1118 次，992 次与官方位置及眼宽相符，21 次不符，105 次未给出估计。可比较帧的中心差中位数与沿用短段起点相同，均为 4.5 像素。跟踪计算中位 0.5 毫秒。未证明能挽救真实漏检，不能当作单眼识别准确率。

P3j 两场均已核实退出，取景授权结束，当时无个人逐帧样本、训练、接键或日常输入改动。单眼验收仍为 DEF。当时建议的短段独立核对已在后续 P3k 实施。

**2026-12-26 · [P3i 独立 4K 眼周跟踪](T10_PERSONAL_TRACKING_P3I.md)仅完成离线构造验证。** 本人选 A，不含取景。每眼最多八处纹理，固定起始模板，双侧同时满足几何及中央细节检查才输出对照位置。两组构造运动各连续 43 帧不提供新定位，约 1.075 秒，下一帧与构造真值核对。修正中央遮挡被当成暗带后，15 项拒绝检查通过。另测起始位置偏 5.132 像素，跟踪稳定仍保留偏差。600 次双眼计算平均 0.601 毫秒，未用 GPU。[构造日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/tracking-pattern.log)。

P3i 当时尚未验证真人跟踪、NoReturn 恢复或单眼准确性。未接入个人采集，未修改 750 毫秒停止规则。仍无本人逐帧样本、训练及接键，单眼体验结论仍为 DEF。后续已完成 P3j 自然观看对照。

**2026-12-26 · [P3g r6 第四次个人观察](T10_PERSONAL_SAMPLE_P3G.md#本人观察)，在 P3h 之后。** 本人选 A，按诊断修复短暂位置或眼宽异常即整场停止的问题。固定中断前参照，超限帧留空，重新累计连续四次合格，保留原 750 毫秒截止时间。构造场次及 P1 至 P3h 隔离回归通过。随后本人启动一次观察，开场通过，在自然观看期间因 NoReturn 提前结束，尚未提示轻闭。本人事后反馈 **A，一直正常看屏幕、照常眨眼，没明显改变姿势**。

[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3g-r6/evidence/sample-view.log)显示采集含预览共 15.259 秒，模型回包间隔最长 31.1 毫秒。致停片段的截止时间内没有重新收到人脸关键点，未进入位置比较。无法确定画面原因，不能据此反推前三场。程序均已正常退出，无本人逐帧资料、训练、接键或日常 F7 变更。本人单眼验收仍为 DEF。本场授权结束。随后已完成 P3i 眼周跟踪构造验证。不得自动重开摄像头。

**2026-12-26 · [P3 第八部分，双眼定位诊断](T10_PERSONAL_LOCATION_P3H.md)完成。** 本人选 A，同意一次约 15 秒的独立定位检查，结束后反馈 A，右眼、左眼各自然轻闭了一次。计时 15.004 秒，双眼分数及暗带及时齐全 592/594 次。右眼提示段有一次未返回人脸，约 60 毫秒后收到有脸结果，约 180 毫秒后连续四次测量可用。按原 P3g 规则，首先会因一次位置偏差停止，未到 750 毫秒。左眼提示段没有发生定位中断。[本场技术汇总](C:/rightpad-artifacts/test-results/20261226-face-personal-p3h-r1/evidence/location-view.log)。测量恢复不等于位置已稳定或认对了动作，不能反推旧场次原因。

这次诊断仅留技术汇总，取景已结束。关于重新累计四次的建议已在后续 P3g r6 实施，未改动前述诊断对历史规则的统计。

**2026-12-26 · [P3 第七部分，个人动作观察与离线回放](T10_PERSONAL_SAMPLE_P3G.md)在 r4 完成停止原因细分，尚无本人逐帧样本。** 本人三次分别选 A，三场均未完成。r1 首次模型回包无脸，本人反馈 A。r2 先等开场稳定，随后本人反馈 A，轻闭右眼附近提示未检测到人脸。r3 允许短时缺测且严格切断动作，本人反馈 B，轻闭左眼附近出现同一提示。仅为当场反馈。r3 的提示也包含重新检测后位置、眼宽或测量稳定性不符。r4 已拆分停止原因，只做无设备验证。不能从旧日志推断持续丢脸或左、右眼动作的因果关系。

三次均正常释放，未保存个人样本或影像，未训练、接键、改动日常 F7。本人体验仍为 DEF。后续已完成 P3h 独立诊断。所有取景授权均已结束。后续取景、保留、训练、接键分别按本人选择执行。

**2026-12-26 · [P3 第六部分，20 秒自然观看联合检查](T10_PERSONAL_CHECK_P3F.md)完成。** 本人选 A，点击后进行一次 Tail 2S 4K60、官方模型 CPU 和同帧双眼测量。采集接收 59.93 帧/秒，762 次计入测量，每秒 38.13 次，取帧到结果中位 38.9 ms。双眼闭合分数与暗带及时齐全 754 次。再要求眯眼、三处有符号间距和共同两区以上边缘时 663 次，三区齐全 446 次。[真实汇总](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-view.log)。后续应保留分项有效标记，避免只取三区完整帧。

已经核实采集、模型及窗口正常退出。P3f 仅留技术汇总，无本人逐帧样本、无训练或接键，日常输入未动。测量覆盖不代表正确识别。本人单眼体验仍为 DEF。原取景授权已结束，不得自动启动。

**2026-12-26 · [P3 第五部分，独立预览](T10_PERSONAL_PREVIEW_P3E.md)完成一次真机取景和退出验证。** 本人选 A，点击开启 Tail 2S。沿用现有变焦，软件向左 22°。30.120 秒内 1807 帧，4K 采集 59.96 帧/秒，窗口更新约 23 次/秒。本人在窗口结束后确认 **A，方向正确、双眼都在画面内、预览够流畅**。可以沿用现有机位和预览方式。[取景日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-view.log)。采集端应答后正常退出，已核实进程消失。授权已用完，不能自动重开。

P3e 没有启用识别、闭眼实验、个人样本保留、训练或按键。日常 F7 及 Steam Input 未动。

**2026-12-26 · [P3 第四部分，官方模型通信与停止](T10_PERSONAL_WORKER_P3D.md)通过。** 本人选 A，仅用人工构造画面加载本机官方模型。三个进程分别验证预览停止、无脸返回和请求发出后失焦，均正常退出。无脸回包结束本场并丢弃，窗口结束状态已改回界面线程更新。[首轮问题](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r1/evidence/personal-worker.log) · [最终复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/personal-worker.log)。

P3d 阶段没有调用摄像头或麦克风，没有处理或保存本人资料、训练、接键或改动日常 F7。最新真人验收仍是 DEF。

**2026-12-26 · [P3 第三部分，Tail 2S 观察链路](T10_PERSONAL_TAIL_P3C.md)完成接口接入和构造验证。** 本人选 A，先做隔离验证。现有 4K 采集、转正、官方模型回包、同帧眼部测量和观察窗口的接口已编译。当时的新入口只运行构造验证。没有打开摄像头、加载模型、保存本人资料、训练、接键或改动日常 F7。最新真人体验仍为下方 DEF。

`TestFacePersonalTail` 复测 P1 至 P3b，用合成 4K 图和模拟回包检查同帧、方向、丢脸和停止。三场构造时序分别验证正常释放、退出失败和末尾右眼缺测。[验证记录](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/personal-tail.log) · [提示离屏图](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/tail/cue-fixture.png)。

**2026-12-26 · [P3 第二部分，独立观察窗口和本机资料隔离](T10_PERSONAL_WINDOW_P3B.md)完成。** 本人选择 A，仅做窗口、资料隔离与假来源验证。本人愿意多次配合。

`TestFacePersonalWindow` 先跑 P1、P2、P3a，再用两个独立进程验证模拟窗口、受限目录和中断恢复。默认仅本次，动作确认与保存分开。已检查十张离屏图和按时间排列的资料列表，未验证本人桌面操作或真实设备释放。[首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/01-home.png) · [提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/04-cue.png) · [验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-check.log)。

**2026-12-26 · [P3 第一部分，独立样本管理与假来源验证](T10_PERSONAL_MANAGEMENT_P3A.md)完成。**

`TestFacePersonalManagement` 在 P1 和 P2 后验证 50 秒模拟时钟、2500 帧、6 个提示。确认动作与同意保存分开。原三路及两份参考副本读回一致，多解与不确定不分配明确方向。五种保存故障、实际文件占用和删除重试已验证。管理测试样本已清理。当时尚无窗口或真人配对结论。[概要](C:/rightpad-artifacts/test-results/20261226-face-personal-p3a-r2/evidence/management/summary.md) · [复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3a-r2/evidence/management.log)。

**2026-12-26 · [个人模型 P2 自然参考与环境适应](T10_PERSONAL_REFERENCE_P2.md)已完成构造验证。**

`TestFacePersonalReference` 先复测 P1，再用 9 场 11968 帧对比原第五版和两份受保护副本。三路全段就绪的 25 段中，慢更新比保护固定多报告两段右闭，也多误报两段无指令。中断保护有明显不可用时间。r3 很轻的持续收窄在换光后被误当放松，r4 修正。首次开场仍无法证明相容的静态数字一定来自放松。不能用于接键。[一页结果](C:/rightpad-artifacts/test-results/20261226-face-personal-p2-r4/evidence/reference/summary.md) · [回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p2-r4/evidence/reference.log)。

**2026-12-26 · [个人模型 P1 构造数字离线回放](T10_PERSONAL_REPLAY_P1.md)完成。**

新入口 `TestFacePersonalReplay` 仅使用构造数字，三套原判定 3 场 925 帧、23 段直接输入与两次重读逐帧一致。左轻闭例第 218 帧候选方向分歧，219 帧只有左 L3 报告。相同开头的错峰眨眼例三路均可误报，不能据此推算本人成功率。r1 无报告段的证据截止问题在 r2 修正。[一页结果](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/synthetic/summary.md) · [复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p1-r2/evidence/replay.log) · [样本及限制](T10_PERSONAL_REPLAY_P1.md#工程与隔离)。

**2026-12-25 · [Tail 2S 上原版 A4、左 L3＋右 A4、第五版同场对照](T10_TAIL_2S_FRAMING.md#历史算法与第五版同场对照)本人验收未通过。本人反馈 DEF，三套都不好用，正常眨眼仍容易误触，右眼仍很难触发。** 三排亮灯左／右分别为 2／2、7／2、7／7。本人未逐次标注意图，不能把第五版单独亮灯的 10 组判作误触或命中。三套仅留作对照，不建议重复同版自由试用。仅保留本人选择的数字汇总，未保留逐帧样本。采集和模型均已退出，本次授权已用完。个人模型开发仍暂停，未接键，日常输入保持 F7。

**2026-12-25 · 个人数字样本与离线对照的最初设计。** 本人当时选择 C，随后暂停。此后已完成 [P1 构造样本回放](T10_PERSONAL_REPLAY_P1.md)及多轮对照。旧排期于 12 月 27 日移除。换卧姿、移动镜头或换地点的处理见[现行方案](T10_PERSONAL_MODEL_PLAN.md#长期使用与环境变化)。当次未新增取景、留存、训练、接键和部署授权。

**2026-12-25 · [Tail 2S 第五版自由亮灯](T10_TAIL_2S_FRAMING.md#第五版首次自由亮灯体验)本人验收未通过。本人反馈 DE，右眼仍然难以触发，正常眨眼容易误触。** [第四版](T10_TAIL_2S_FRAMING.md#第四版首次自由亮灯体验)本人反馈「不好用 需要使劲闭眼」。第五版根据[同场对照](T10_TAIL_2S_FRAMING.md#首次眼部运动与第四版同场对照)加入运动辅助和回睁保护。同场运动测量可用比例从 66.8% 提至 87.3%，不能推算准确率，也没有解决上述体验问题。本人眼睛较小，允许另一眼自然跟眯。优先区分自然眨眼与有意轻闭右眼。未接按键、未训练个人模型。取景授权已用完，日常输入仍按下方 F7 交付记录。

### 12 月 13 至 16 日的模拟与早期识别记录

**2026-12-16 晚，[闭眼持续时间第一场及本人反馈](T10_NEAR_EYE_COMPARISON.md#持续时间第一场)。本人明确反馈正常眨眼容易误触。** 双侧均用 L3 初始条件。即时对照左 16 右 36，B1（80 毫秒）左 14 右 31，B2（120 毫秒）左 11 右 28，B3（180 毫秒）左 10 右 24。未确定具体误触档位、方向或次数，暂不推荐默认档。优先处理正常眨眼误触，保留自然跟眯和持续确认需求。摄像头与模型均已正常退出。未接键，未改正式设置，不自行重开。

**2026-12-16 晚，[右眼对照后本人反馈](T10_NEAR_EYE_COMPARISON.md#右眼对照第一场)。** 触发仍有一点困难，希望闭眼持续一定时间才触发，减少误触。优先考虑右眼更易识别、左右眼均需保持后再触发，允许另一眼自然跟眯。具体时长未定。尚未改动判定或日常设置，未授权新一轮取景或接键。

**2026-12-16 晚，已完成本人选择的 [L3 右眼灵敏度同帧对照第一场](T10_NEAR_EYE_COMPARISON.md#右眼对照第一场)。** 左眼均保持 L3。右眼增幅领先要求依次为 0.08、0.07、0.06。L3 与 R1 均左 16 右 10，逐段一致。R2 左 16 右 13，保留原有全部同向报告，多报 3 段右眼。是否为主动闭眼待本人反馈。摄像头与模型已正常退出。尚未确定最终参数，未接键，不自行重开。

**2026-12-16 晚，[A4 左眼增强同帧对照第二场及本人反馈](T10_NEAR_EYE_COMPARISON.md#左眼对照第二场)。** 本人选择 A，认可 L3，未感到明显误触，左眼比较灵敏，右眼触发有一点点困难。第二场左眼 A4、L1、L2、L3 分别触发 25、32、32、41 次，右眼均为同样的 11 次。两场合计 L3 比 A4 多报 24 次左眼，保留 A4 全部 35 次左眼、29 次右眼。后续建议保留 L3 左眼，仅小幅调整右眼，尚未实施。摄像头和模型均已退出，未接键，不自行重开。

**2026-12-16 晚，已完成本人选择的 [A4 左眼增强同帧对照第一场](T10_NEAR_EYE_COMPARISON.md#左眼对照第一场)。** 原 A4 左 10 右 18，L1、L2 均左 14 右 18，L3 左 18 右 18。三套均保留 A4 全部同向报告，没有同段双侧触发或同侧重复。新增左眼触发有待本人区分主动闭眼和自然眨眼，未定最终参数。摄像头和模型均正常退出。保留原 A4，未接按键，不自行重开。

**2026-12-16 晚，[A1～A4 第二场本人反馈](T10_NEAR_EYE_COMPARISON.md#a1a4-简化判定同帧对照)已收到。** A1 正常眨眼就会触发，基本都是误触。本人认为 A4 明显更好，右眼明显比左眼容易触发。后续以 A4 为基准，保留简化偏好，优先评估左眼漏报，避免牺牲右眼体验。未确定原因或参数，未授权新一轮取景或接键。

**2026-12-16 晚，本人要求的 [A1～A4 第二场对照](T10_NEAR_EYE_COMPARISON.md#a1a4-简化判定同帧对照)已结束。** 保持第一场参数。两场合计 A2 触发 46 次、A4 触发 45 次，共同触发 32 段均同向，分别还有 14、13 段独有。两场 A4 首报中位数均较低。本人希望简化，仍需结合体验区分误触和漏报。摄像头与模型已退出。未接键，不自行重开。

**2026-12-16 晚，已完成一次 [A1～A4 简化判定同帧对照](T10_NEAR_EYE_COMPARISON.md#a1a4-简化判定同帧对照)。** 本人明确希望简化算法，原始分数中两眼一起升高、主动一侧明显更高。本人选择保留本场汇总。A1 在 71 个有报告的分数段中有 68 段双侧触发。A2、A3、A4 各报 17、7、18 次。A2、A4 共报 11 段且同向，其余各有 6、7 段独有。尚不能判断准确率。优先比较 A2 简洁性与 A4 体验，等待本人反馈，不自动取景或接键。

**2026-12-16 晚，已按本人要求完成一次 [MediaPipe 原始分数体验](T10_NEAR_EYE_COMPARISON.md#mediapipe-原始分数体验)。** 使用同一官方包和模型，在 rightpad 独立窗口直接显示左右眼原始系数。绕过自研动作判定，不保存读数。21.011 秒后停止，采集和模型均正常退出。本人体验反馈待定。此前 H1～H4 仅为建议，未实施，不自动重开或接按键。

**2026-12-16 晚，D 方案已完成一次 [r3 同帧对照](T10_NEAR_EYE_COMPARISON.md#自由闭眼体验)。** 本人选择保留汇总。上排高灵敏度版左 15、右 10，下排 r2 原版左 0、右 3。下排先即时识别，后切换 Standard70。两排界面均已应用全部触发。本人反馈 B，上排明显改善，大部分能正确识别，仍有部分闭眼无反应。误触追问选 A，本场正常眨眼和自然看屏幕时未发现上排误触。建议保留高灵敏度版作为比较基准。没有逐次动作标签，无法据此计算命中率或长期误触率。未接按键，不自行改参数或重开。保留本人无需准备的决定。

**2026-12-16 晚，亮灯体验 r2 已运行一次。** 本人选 F，要求延长且不用给准备时间。[r2 记录](T10_NEAR_EYE_COMPARISON.md#自由闭眼体验)取代下方 r1 的准备流程。设定三分钟上限，双眼可见即进入即时判定，后台参考满足后自动切换 Standard70。本人本场已进入两种判定，65.590 秒时 Stopped，停止来源未细分。两个工作进程均正常退出。本人反馈自然闭眼几十次，只有 3 次得到识别反馈，其他没有反应。r2 体验未通过，严重漏识别。该数来自本人，程序未存分支计数，无法据此计算准确率或确定具体原因。暂停将该版用于按键。无按键、不自动重开。

**2026-12-16 晚，Standard70 独立亮灯体验已开发并运行一场，待本人反馈。** 本人选择 A 后完成 [face-lights-r1](T10_NEAR_EYE_COMPARISON.md#自由闭眼体验)，下方 r5 中尚未获准开发的状态已更新。使用近距离 36° 不镜像，点击开始后自然准备，进入自由体验。只显示最近一次方向与左右计数，未记录动作和计数。采集、模型和窗口已正常退出。没有接通按键或日常输入，没有训练。不能从正常退出推断准确率。本次授权已用完，不自动重开。

**2026-12-16 晚，近距离 r5 已完成一场，以下 r4 等待开始状态已被取代。** 本人选择 A，使用新机位原始画面顺时针 36°、不镜像、1080p60，确认按提示完成并保留统计。[15 路结果与证据](T10_NEAR_EYE_COMPARISON.md)。眼宽约为旧机位两倍。Standard70 四个动作时段各报同侧一次，按首段比较三次同向，严格唯一配对仅一次。自然段未见该方法报方向，仍需验证日常误触及恢复。当前建议保留机位，优先考虑独立左右指示灯，尚未获准开发。摄像头和模型均正常退出，此次授权已用完。未训练、未接按键、未切换日常版，不自动重试。

**2026-12-16 晚，近距离机位已调整，等待本人确认方向并明确开始。** 约 40 厘米为目标距离，未测距。实际看过 Tiny 3 的 720p 预览，原始画面顺时针 36°、不镜像时双眼大致水平，头部完整。此值仅供本次[近距离双眼对照](T10_NEAR_EYE_COMPARISON.md)，替代该机位的旧 180°。角度来自执行者目视，未获本人最终确认。[首次校正](C:/rightpad-artifacts/test-results/20261216-221534-810-face-align-r1/evidence/camera-align.log)因窗口 75 秒超过采集端 60 秒而报错，进程已退出，没有写入角度确认。窗口已缩至 45 秒，[离线旋转与退出检查](C:/rightpad-artifacts/test-results/20261216-221810-039-face-align-r2/evidence/camera-offline.log)通过，[近距离 r4](C:/rightpad-artifacts/test-results/20261216-221837-386-face-near-r4/evidence/integration-build.log)已编译。修正后未再开相机，未运行 TestFaceNear 或 ViewFaceNear。等本人明确开始后再按下方步骤执行。

**2026-12-16 近距离双眼同场观察已整合，仅编译，等本人调整后再测试。** [操作与待测步骤](T10_NEAR_EYE_COMPARISON.md)。暂停继续单眼规则研究，未启动 3AE。本人估计 Tiny 3 目前距离眼睛 70～90 厘米，准备移至约 40 厘米，尚未确认移好。15 路共享原版 MediaPipe，含取景、早期与局部诊断。约 50 秒，每侧最多两次，另一眼可自然跟眯。确认后才保留本场数字摘要。仅 BuildFaceNear 编译完成，尚未运行测试或取景。等待本人明确开始后，先新任务 TestFaceNear，通过后再同任务 ViewFaceNear。不要自动启动、重试、训练或接按键。

**2026-12-16 T10-3AD 眼睑中间与两端运动差异离线验证完成。** [结论与限制](T10_3AD_LID_PROFILE.md) · [逐路时点](C:/rightpad-artifacts/test-results/20261216-183723-689-face-t10-3ad-r4/evidence/profile-stops.csv)。仅构造数字。中间相对两端的变化能补充旧摘要，也会被定向误差模仿。快速跟眯可在取得读数前就被部分方法拦下。保留诊断用途，未证明本人可分，未接观察、训练或按键。建议下一步 T10-3AE 先设计上下眼睑独立位移对照，尚未选择。无取景授权延续。

**2026-12-16 T10-3AC 个人单眼动作最小可分性方案设计完成。** [方案及停止条件](T10_3AC_PERSONAL_SEPARABILITY.md)。先单独核对眼睑中间相对两端的变化，区分保护前可测、太迟、缺测和无法配对。未证明本人存在可用差异。拟议的约 50 秒、每侧最多两次是未来可选的短观察设计，不是已安排的任务。无新增实现、观察或训练，历史取景授权已结束。建议下一步 T10-3AD 仅用构造数字做测量与反例验证，尚未选择。

**2026-12-16 T10-3AB 早期与补充信息组合策略离线研究完成。** [结论与边界](T10_3AB_EARLY_STRATEGIES.md) · [四方案分组](C:/rightpad-artifacts/test-results/20261216-182554-349-face-t10-3ab-r4/evidence/strategy-groups.csv)。共 19,808 条构造输入。仅补缺失增加命中同时增加误报与错侧，冲突拒判未解决这些问题，综合支持损失大量命中。打分前读数完全相同的跟眯和错峰双闭仍无法区分。暂停同类规则，不接按键，不开始本人观察或训练。若继续建议先设计个人最小可分性检查，未选下一步。

**2026-12-16 T10-3AA 早期运动补充统计与原因分类完成。** [研究与限制](T10_3AA_EARLY_DIAGNOSTICS.md) · [分组表](C:/rightpad-artifacts/test-results/20261216-181927-863-face-t10-3aa-r3/evidence/early-orders.csv)。TestFaceEarlyDiagnostics 只跑构造数字，18,704 条轨迹逐帧核对八路候选和时刻，均未改变。到原打分时可以补齐部分早期证据，直接替换原读数在短变化中有退步，定向误差仍可模仿真实方向。保留双份统计，不改判定，未接观察程序、模型、设备或按键。下一步未选，取景授权没有延续。

**2026-12-16 T10-3Z 眼睑早期运动信息可用性离线研究完成。** [结论及证据](T10_3Z_EARLY_COVERAGE.md) · [分组表](C:/rightpad-artifacts/test-results/20261216-181229-838-face-t10-3z-r6/evidence/coverage-budgets.csv)。TestFaceEarlyCoverage 共 12,480 条构造轨迹、490 行分组。3Y 中仅有打分的部分应优先查采样跨度与送达时限，只有早期读数的部分另查打分保护。扩大事后窗口可增加配对，也可反转符号。保留实时口径，未开启相机、模型或按键。建议先离线开发原因计数与打分时补充统计，不新增本人观察。下一步未选。

**2026-12-16 T10-3Y 本人无指令自然观察已完整结束。** [验证及证据](T10_3Y_UNPROMPTED_OBSERVATION.md)。本人点击开始一次，采集和模型均正常退出。可用方法未报方向，Standard70 参考不足，早期与稍后打分成对覆盖有限。不能推断主动动作可分或长期安全。仅保留独立汇总，未训练、发键或部署。本次观察授权已用完，不自动再次取景。建议下一步先用构造数据与已有汇总研究短时限覆盖，等待选择。

**2026-12-16 T10-3X 无摄像头官方模型链路验证完成。** [结果与限制](T10_3X_UNPROMPTED_MODEL.md) · [末轮日志](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/unprompted-model.log)。TestFaceUnpromptedModel 先跑 3W，再用已有官方 MediaPipe 和内存色条验证新观察分支。三轮共 174 帧均返回无人脸，六个工作进程均正常退出。主动停止后丢弃未读取的回复，无目标约 12 秒结束，无观察汇总。未调用摄像头、采集个人数据、训练、发键或操作日常链路。仍未知本人自然误报率与实际负载。后续真实观察和资料保存另行决定，当前未授权。

**2026-12-16 T10-3W 无指令自然眼部观察已完成隔离接入与纯构造数据验证。** [范围与证据](T10_3W_UNPROMPTED_INTEGRATION.md) · [末轮日志](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/integration-offline.log)。TestFaceUnpromptedIntegration 用当场静止与自然参考接入 3V，约 45 秒，参考不足不延长。两次独立复测通过，原有 13 份数值结果与 3V 一致。仅开放构造数据入口，未启动真实窗口、摄像头、识别进程或模型，未采集、训练、接按键或启动 T10-4。局部先后仍可造成误报。若继续，建议单独授权用非人脸图案做无摄像头的官方模型链路验证，真实取景及资料保存另定。下一步尚未选择。

**2026-12-16 T10-3V 无指令眼部变化统计工具已完成隔离开发和离线验证。** [结论与边界](T10_3V_UNPROMPTED_STUDY.md) · [场次汇总](C:/rightpad-artifacts/test-results/20261216-174029-446-face-t10-3v-r4/evidence/unprompted-sessions.csv)。TestFaceUnpromptedStudy 只用构造数字，23 场 3,282 段。局部符号能反转却不报候选，特定方向的误差也可令两个局部示例同时误报。未测本人实际误报率。原静止与自然参考仍为构造数据，尚未接入真人观察。若继续，建议先隔离适配同场参考和无提示流程，实际取景另定。未采集、训练、发键或启动 T10-4。下一步待选。

**2026-12-16 T10-3U 眼睑局部运动信息可靠性隔离研究完成。** [结论与反例](T10_3U_LOCAL_RELIABILITY.md) · [分组表](C:/rightpad-artifacts/test-results/20261216-173131-978-face-t10-3u-r5/evidence/reliability-groups.csv)。TestFaceLocalReliability 仅运行构造数字，冻结 3T 示例。472 组、92,160 条轨迹。采样相位可改变短动作的顺序符号，特定测点误差能模仿完整局部先后。所有误差幅度均为假设，未知本人实际有效信号与误差范围。暂不重复主动闭眼，不调阈值。若继续双眼研究，建议先做无指令自然变化分析工具的隔离开发和离线验证，实际观察另定。未取景、训练、接按键或启动 T10-4。未选下一步。

**2026-12-16 T10-3T 个人专属动作模型对照工具已完成隔离开发和两次离线复测。** [结论与限制](T10_3T_PERSONAL_STUDY.md) · [逐事件表](C:/rightpad-artifacts/test-results/20261216-172116-072-face-t10-3t-r7/evidence/personal-events.csv) · [相同开头对照](T10_3T_PERSONAL_STUDY.md#相同开头对照)。TestFacePersonalStudy 仅用构造数字和手写参数。局部顺序能分开特意构造的两条同均值轨迹。另一组 180 条右眼轨迹两个局部示例全部拒判。未证实本人有可用的局部先后差异。保留现有自然动作，暂停重复单眼取景与调参，不接按键。尚无本人训练集或个人模型。未启动 T10-4。后续研究、本人观察、资料保存、训练及接入分别等待明确任务。

**2026-12-16 T10-3S 个人专属面部动作模型可行性与技术选型研究完成。** [个人模型方案](T10_3S_PERSONAL_MODEL.md) · [本人记录中的自然偏左反例](T10_3S_PERSONAL_MODEL.md#新复核发现) · [配合预算](T10_3S_PERSONAL_MODEL.md#本人的配合预算)。建议沿用官方定位，先比较本人双眼各处的变化顺序，图像只在有额外价值时升级。旧日志无逐帧训练集。本次只有研究和文档，未训练、未取景、未决定保存个人资料。保留 3R 暂停反复调参、不接按键的决定。[建议的 T10-3T](T10_3S_PERSONAL_MODEL.md#下一步)仅做构造数据的离线对照工具。T10-4 双眉可独立推进。3S 结束时两项均未启动。3T 后续进展见上。

**2026-12-16 T10-3R 双眼离线评审完成。** [分侧结果、误触和使用方式](T10_3R_EYE_REVIEW.md) · [下一步建议](T10_3R_EYE_REVIEW.md#下一步建议)。复核 3Q 两场 61 段变化。按本人反馈配对，间距 50 和 80 的右眼均为 4/4，左眼 3/4、2/4。九种分侧组合均未超过 7/8，不能证明安全。保留右眼单击研究价值，左眼与双侧按住、切换均暂缓，不接任何按键。暂停重复单眼取景与新增模型。建议下个任务先做 T10-4 双眉抬起与自然抬眼的隔离开发和离线验证，随后分别核对下巴左右。五项范围不变。本轮仅分析和文档，未开启 T10-4，无新增设备授权。

**2026-12-16 T10-3Q r3 第二场完整观察已结束。** [两场比较](T10_3Q_STREAM_COMPARISON.md#第二场完整观察) · [本场记录](C:/rightpad-artifacts/test-results/20261216-160111-791-face-t10-3q-r3/evidence/repeat-02/eyecompare-view.log)。本人确认各做一次后自然眨眼。按首段配对，本场原版、Geometry80 和 Joint80 均只认出两次右眼，两种 50 毫秒档另认出左一，左二全部漏判。两场 Geometry50 为 7/8，80 为 6/8，100 为 5/8。未见额外候选。主比较无增益，暂停单眼方案推进，暂不接按键。此前 80 毫秒优先建议已更新。已用完追加观察授权，不自动重开。

**2026-12-16 T10-3Q r3 本人重试已完成。** [现场结论及配对限制](T10_3Q_STREAM_COMPARISON.md#本人观察结果) · [完整日志](C:/rightpad-artifacts/test-results/20261216-160111-791-face-t10-3q-r3/evidence/retry-01/eyecompare-view.log)。首次提前关闭，按本人要求重试一次，四次各做一次后自然眨眼。首段配对 Geometry50、80 各四次同向，100 漏右二，其余 25 段没有额外候选。多个变化落在同一评价窗，配对依赖本人反馈。原版、联合参考均仅 1 次合格，无法判优。保留 Geometry80 作研究候选。没有接入按键，未授权再取景。下方离线记录中的待观察状态已更新。

**2026-12-16 T10-3Q 双眼逐帧同场对照完成隔离开发和离线复测。** [报告与预先约定](T10_3Q_STREAM_COMPARISON.md) · [r3 最终候选](C:/rightpad-artifacts/test-results/20261216-160111-791-face-t10-3q-r3/evidence/eyecompare-offline.log)。同一个 MediaPipe 的读数供连续 Standard70、原始间距差和相对联合比较，保留 3K 分段对照。两遍合成轨迹改变提示时间后判定不变。无脸图案每秒 59.51 次结果。错峰双闭可误报，主眼过早缺测可漏判。r4 为旧入口回归，r5 为独立数值回归。最近本人观察仍为 3O r4，尚未进行 3Q 本人观察，未接入按键。若另获授权，仅用 3Q r3 的 ViewFaceEyeCompare 观察一次，窗口就绪立即提醒，本人点击开始。下方 3P 的未接入状态为当时记录。

**2026-12-16 T10-3P 双眼早期差异与联合判定已完成隔离开发和离线复测。** [研究与限制](T10_3P_EARLY_JOINT.md) · [合成轨迹](C:/rightpad-artifacts/test-results/20261216-155025-115-face-t10-3p-r5/evidence/study-offline.log) · [历史数值复核](C:/rightpad-artifacts/test-results/20261216-155025-115-face-t10-3p-r5/evidence/study-evidence.log)。仅 EyeStudy 研究程序使用新逻辑，未接入观察端或按键。五场本人摘要的统计口径不同，不能逐帧重放。3O 的 35 段中 29 段间距完整，四段早期方向突出，另有 10 段自然变化无明细。3E 保留一次后段反侧风险。相对联合能利用已有的间距、闭眼和眯眼读数，仍有错峰双闭误判、快速跟眯和主眼缺测漏判。未定本人阈值，不建议三模型常驻。建议 3Q 先开发同场逐帧对照并做无设备验证，尚未开始。最近本人观察仍为下方 3O r4，无新取景授权。

**2026-12-16 T10-3O r4 修复完成，首次完整本人同帧对照已结束。** [修复、实测与限制](T10_3O_R4_OBSERVATION.md) · [现场摘要](C:/rightpad-artifacts/test-results/20261216-153055-211-face-t10-3o-r4/evidence/eyeguide-view.log)。保留采集期间失焦与最小化停止，关停和回放阶段允许切换窗口。离线通过后本人点击启动，确认左、右、左、右各一次，随后自然眨眼。2,999 帧参与分段，三个模型正常回放，进程均退出。四个事后选出的变化早段几何方向与提示一致，不能当作自动判对四次。两款新模型均有方向不稳反例。建议先离线研究早期相对收窄和缺测保护，不重复取景。一次授权已使用，未接按键。以下 r3 是修复前记录。

**2026-12-16 T10-3O r3 首次本人观察已取景，回放失焦取消。** [现场结果与原因](T10_3O_EYE_GUIDE.md#首次本人观察) · [现场日志](C:/rightpad-artifacts/test-results/20261216-142756-795-face-t10-3o-r3/evidence/eyeguide-view.log)。本人点击开始，完成 12 个阶段。采集 3,014 帧，工作端可用 3,005 帧。摄像头已关，回放时窗口失焦，未留下模型对比摘要或可回放眼图。退出和清单已复核，未发键。最新完整真人动作分析仍为 3K r4。本次授权已使用，未重开。建议先隔离修复取景结束后的失焦处理并离线回归，实际观察另行授权。下面 r3 离线完成时的建议已执行。

**2026-12-16 T10-3O 双眼同帧观察窗口完成隔离开发及无设备验证。** [设计、授权边界与证据](T10_3O_EYE_GUIDE.md) · [r3 最终日志](C:/rightpad-artifacts/test-results/20261216-142756-795-face-t10-3o-r3/evidence/eyeguide-offline.log)。候选任务 `20261216-142756-795-face-t10-3o-r3`。全长合成引导 50.25 秒，模拟输入 3,016 帧，3,013 帧进入提示区间，先关采集再回放约 13.73 秒。三路 18 条模拟变化与恢复通过，停止、故障、进程和文件均已复核。未打开本人窗口或设备。最近真人记录仍为 3K r4。下一步须另获本人同意一次实际取景和临时内存缓存眼区，才可用同任务 ViewFaceEyeGuide，窗口就绪提醒，由本人点开始，不自动重开。

**2026-12-16 T10-3N 同帧对照与内存回放隔离开发、离线验证完成。** [结果和边界](T10_3N_EYE_REPLAY.md) · [r2 日志](C:/rightpad-artifacts/test-results/20261216-141811-925-face-t10-3n-r2/evidence/compare.log)。40 张合成图回放与原图读数一致到 0.00001 以内。两只眼三处间距全负时新模型仍有读数。模拟 1080p60 共 585/585 帧，先缓存眼区再依次回放 BlinkCNN 和 Intel，另测限额、取消清零、故障与重开。未取景、未发键、无本人数据。最近本人观察仍是 3K r4。下一步拟议 T10-3O 先接独立观察窗口并做无设备验证，未开始。实际取景与眼区临时缓存仍需另行同意。

**2026-12-16 T10-3M 眼部模型隔离离线筛选完成。** [结论与证据](T10_3M_EYE_SCREEN.md) · [r4 最终日志](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/evaluate.log)。已加载并运行 BlinkCNN v2 和 Intel open-closed-eye-0001，仅用 40 张获准评测的合成静态图及色块。两款和原 MediaPipe 闭眼分数均通过开闭及方向检查。首选单线程 BlinkCNN，Intel 留作低开销对照。裁剪偏移时 BlinkCNN 分类较稳，双眼新增开销 P95 约 4.72～5.32 毫秒。未验证本人伴随眯眼、动态误触和整链路实时性能。未取景、未发键，最新本人观察仍是 3K r4。下一步拟议 T10-3N 先做同帧比较工具的隔离开发与离线验证，尚未开始。本人取景和眼区缓存另行确认。

**2026-12-16 T10-3L 模型重新选型研究完成。** [结论与证据](T10_3L_MODEL_SELECTION.md) · [候选文件、样本与淘汰标准](T10_3L_EVALUATION_PLAN.md)。本人选择暂停 3K 后的分段和阈值优化。最新真人版本仍为 3K r4。建议保留 MediaPipe 定位，优先研究 BlinkCNN v2 独立读取两眼原图，Intel open-closed-eye-0001 作轻量对照。旧日志无眼图，不可重放新模型。此次只做研究及文档，未取得新权重或依赖，未开发、推理、取景或发键。**建议下一步 T10-3M 只做非本人离线筛选，尚未授权。** 本人观察、内存回放、持久保存样本、个人训练和接入输出均不包含在该建议中。以下 3K 的下一步为当时建议。

**2026-12-16 T10-3K r4 第二次本人观察完整结束。** [逐次判定与缺测分析](T10_3K_RIGHT_PARALLEL.md#第二次本人观察) · [现场日志](C:/rightpad-artifacts/test-results/20261216-133342-606-face-t10-3k-r4/evidence/eyeparallel-view.log)。r4 沿用 r3 源码参数。本人确认左、右、左、右各一次，之后自然眨眼。两档参考均为 10 段。四方案仅在右二第二段判右，联合早判最快，Confirm 走原路径。左一仅独立几何对照判左，右一有效证据 33 毫秒，左二出现先前变化阻断后续判断。独立自然段无候选。无发键，进程已退出。建议下一步先离线研究分段、左眼分数冲突及右眼部分测点，尚未开始。再次取景另行确认。

**2026-12-16 T10-3K r3 首次本人观察在参考不足时结束。** [结果与限制](T10_3K_RIGHT_PARALLEL.md#首次本人观察) · [现场记录](C:/rightpad-artifacts/test-results/20261216-132518-826-face-t10-3k-r3/evidence/eyeparallel-view.log)。本人点击后取景，888 次识别均有人脸。自然段采用 6 段变化，中等和较深收窄的合格参考各为 1、6，要求各至少 3 段。没有进入独立自然对照及四次动作提示，四方案真人表现仍未知。进程已退出，未发键。最近完整提示仍为 3I i3。r3 记录保留，未重开。再次观察另行确认，使用独立任务目录和离线验证。

**2026-12-16 T10-3K 右眼四方案同帧对照已完成隔离开发和离线验证。** [设计、验证与限制](T10_3K_RIGHT_PARALLEL.md) · [r3 离线日志](C:/rightpad-artifacts/test-results/20261216-132518-826-face-t10-3k-r3/evidence/eyeparallel-offline.log)。沿用 3I 个人参考和左、右、左、右提示，新增 3J 四方案同帧统计，比较右眼缺测前后、左眼跟眯和后续双眼闭合。原观察测试前 152 行与 3I 一致，独立研究日志与 3J 完全一致。r1 测试过早检查提示前准备状态，修正测试后 r2 通过，r3 增加分支停止时间和未知标记后通过。仅合成数据，未取景或发键。最近本人观察仍为 3I i3。下一步建议另行确认后用 r3 本人观察一次，窗口就绪时提醒，由本人点击开始。

**2026-12-16 T10-3J 右眼早期判断已完成独立离线研究。** [四方案结果与反例](T10_3J_RIGHT_STUDY.md) · [r4 算法日志](C:/rightpad-artifacts/test-results/20261216-131719-448-face-t10-3j-r4/evidence/study-offline.log)。合成组中联合早判和中断后核对均比 70 毫秒方案多命中 383 条右眼变体，但遇到延迟双眼闭合仍有误判，跟眯速度也影响核对。未把研究参数接入观察端或按键，未用模型及设备。最近本人观察及原程序仍为 3I i3。建议 T10-3K 先做无输出同帧对照的隔离开发与离线验证，尚未开始，真人观察另行确认。

**2026-12-16 T10-3I 本人同帧观察完成。** [逐次结果](T10_3I_BLINK_REFERENCE.md#本人同帧观察结果) · [现场证据](C:/rightpad-artifacts/test-results/20261216-130649-201-face-t10-3i-i3/evidence/eyeparallel-view.log)。i2 首次等待超时，未启用设备。本人同意重开后用同源 i3 离线通过，已提醒并完成一次观察。3H 同帧对照两档各 1 次，3I 各 7 次。本人确认左、右、左、右各一次，之后自然眨眼。四方案均在两次左眼首段判左，右眼连续方向证据只有 50、17 毫秒，因右眼测量中断均未判。5 秒独立自然段和后续自然变化均无候选。全程有连续 42 个无脸结果，六个统计窗口没有丢脸记录。未发键，进程已退出。建议 T10-3J 先离线研究右眼早段和延迟双眼闭合反例，尚未开始。后续取景另行确认。

**2026-12-16 T10-3H 首次本人观察因参考不足提前结束。** [观察结果](T10_3H_EYE_PREPARATION.md#本人观察结果) · [现场日志](C:/rightpad-artifacts/test-results/20261216-124619-647-face-t10-3h-r2/evidence/eyeparallel-view.log)。r2 已完成隔离开发和离线验证。本人同意的一次观察已执行完毕，两个进程正常退出。只读变焦两次均为 0，3G 为 15，未写入。放松基线有效，887 个新鲜结果均有人脸。自然段 6 个闭眼分数变化区间的分数峰值处均缺少右眼间距，5 段双眼间距都缺。严格及补充参考均为 0、0，补充路径拒绝 7 段，逐段原因未记录。程序约 15 秒后停止，没有单眼提示或按键。最近四次单眼动作仍为 3G。建议下一步先离线研究用闭眼分数确定变化区间、按档收集可靠间距并细分拒绝原因。后续取景另行同意。

**2026-12-16 T10-3G 本人同帧观察已结束。** [结论与逐次原因](T10_3G_EYE_PARALLEL.md#本人同帧观察结果) · [r3 现场日志](C:/rightpad-artifacts/test-results/20261216-003043-633-face-t10-3g-r3/evidence/eyeparallel-view.log)。r2 在准备阶段因变焦原始值 15 与旧检查要求的 0 不符而停止。本人选择保留取景，r3 修正只读检查并离线通过后，重试一次完成，两次读取均为 15。本人确认左、右、左、右每次各做一次，之后自然眨眼。四方法的两档自然参考均只有 2、1 次，均未达到各自所需的 3 次。无方向候选，不能比较准确率、延迟或误触。后两次首段还缺少放松确认。无按键，进程均已退出。建议 T10-3H 先离线研究参考准备和提示前放松状态，尚未开始。后续取景另行确认。

**2026-12-16 T10-3G 现场观察前的离线记录。** [隔离开发与验证](T10_3G_EYE_PARALLEL.md#离线验证与证据) · [r2 合成测试](C:/rightpad-artifacts/test-results/20261216-002623-388-face-t10-3g-r2/evidence/eyeparallel-offline.log)。单次推理对照原几何、早段、闭眼核对、眯眼辅助，按段记录方向、时间和原因。

**2026-12-15 T10-3F 闭合早期与左右差异化判断离线开发完成。** [报告](T10_3F_EARLY_STUDY.md) · [r4 合成回归](C:/rightpad-artifacts/test-results/20261215-232847-888-face-t10-3f-r4/evidence/study-offline.log)。在相同输入上对照原几何、早段、闭眼分数核对、左眼眯眼辅助。新增未判原因及右眼第三点对照。眯眼辅助改善一类左眼跟眯样例，同时增加延迟双眼闭合误判，右眼越线领先不足以排除误判。3E 本人数据仅有摘要，不能回放。未启用按键或再次取景。建议下一步只在隔离观察端并排统计并先离线验证，实际观察另行授权。

**2026-12-15 T10-3E 本人联合观察完成一次，取景已结束。** [分析与下一步](T10_3E_EYE_JOINT.md#本人联合观察结果) · [r3 本人记录](C:/rightpad-artifacts/test-results/20261215-231448-425-face-t10-3e-r3/evidence/eyejoint-view.log)。本人确认左、右、左、右各提示后做一次，后续自然眨眼。方向观察只给出一次正确的右眼 1，其他三次未判。六窗口两点恢复增加 86 帧，四个主动首段内增加 66 帧。闭眼分数偏右、眯眼分数偏左。优先离线验证闭合早段的双眼差异与拒绝原因。未调正式阈值，未放行按键，本次相机授权已用完。下条等待授权为此前状态。

**2026-12-15 T10-3E 眯眼与逐点间距联合观察已完成隔离开发和离线验证，等待本人授权取景。** [说明及验收](T10_3E_EYE_JOINT.md) · [r3 合成测试](C:/rightpad-artifacts/test-results/20261215-231448-425-face-t10-3e-r3/evidence/eyejoint-offline.log)。任务 `20261215-231448-425-face-t10-3e-r3`，已通过 TestFaceEyeJoint。仅获本人同意后使用同任务 ViewFaceEyeJoint。沿用 1080p60、180° 转正、不镜像、原变焦。约 50 秒，提示顺序左、右、左、右，无需加力或延长闭眼。12 秒自然参考与 5 秒独立观察分开。未验证真人眯眼信号，未启用按键。

**2026-12-15 T10-3D 纯离线开发与验证完成。** [方案、对照及限制](T10_3D_EYE_STUDY.md) · [最终合成测试](C:/rightpad-artifacts/test-results/20261215-230716-997-face-t10-3d-r4/evidence/study-offline.log)。独立程序研究每眼三个测点中保留可信的两个，以及按个人自然闭合过程判断方向。常规合成对照中个人方案减少误判，但双眼先后闭合仍可能提前判为单眼。不能据此推断本人识别率或放行按键。未改真实观察端、产品判定或设置。下一步建议先离线验证逐点质量与眯眼分数，再另行授权本人观察。保留 3C 本人习惯及取景，不要求加力或延长闭眼。

**2026-12-15 T10-3C 1080p60 双眼动作隔离观察完成。** [报告](T10_3C_EYE_MOTION.md) · [本人实测](C:/rightpad-artifacts/test-results/20261215-224210-492-face-t10-3c-r1/evidence/eyemotion-view.log)。本人确认每次提示后就做一次，后面自然眨眼。保留另一眼自然跟眯的习惯。50.223 秒，3005 个新鲜有脸结果。原模型分数在四次首段配对峰值均偏右。按各眼准备段基线计算的相对收窄差在该通道合计最高的有效帧依次为 +1.5、+9.0、−21.8、−18.0 个百分点。四次几何统计都中断，右侧与自然段最近仅差 0.7 个百分点。未放行单眼触发，不据此设阈值。建议下一步先离线验证部分测点缺失的处理，再作独立对照。未开始 T10-3D。当次相机授权不延续。

**2026-12-15 T10-3B-2 控制能力与高帧率隔离实测完成。** [完整报告](T10_3B2_RATES.md) · [只读参数](C:/rightpad-artifacts/test-results/20261215-223357-368-face-t10-3b2-r4/evidence/rates-probe.log) · [三档取景](C:/rightpad-artifacts/test-results/20261215-223357-368-face-t10-3b2-r4/evidence/rates-view.log)。1080p30、60、120 采集分别为 29.82、59.49、118.57 FPS，模型结果为 29.82、58.89、55.04 次/秒。本人确认三档预览时小米操作“和平时一样流畅”。本轮未写成像控制，变焦保持原始 0。后续 T10-3C 本人双眼动作观察建议 1080p60 原取景，沿用另一眼自然跟眯的习惯。取代前一条 30 FPS 建议，未改日常设置。观察未接输出，未验证主动左右眼动作可分性、长时或游戏负载。T10-3C 未开始，历史相机授权不延续。

**2026-12-15 T10-3B 三档分辨率与临时变焦对照完成。** [报告及复测入口](T10_3B_COMPARE.md) · [分辨率](C:/rightpad-artifacts/test-results/20261215-221559-936-face-t10-3b-r3/evidence/compare-view.log) · [变焦](C:/rightpad-artifacts/test-results/20261215-221818-511-face-t10-3b-r4/evidence/zoom-view.log)。本人同意 A、B、C 都试。仅自然观察。720p、1080p、4K 均约 30 FPS 采集，有效结果约 29.8、29.8、20.7 次/秒。建议下一次本人动作观察用 1080p30 原取景，未改产品默认值。临时变焦原始值 0 → 15 → 0，已连续四次回读确认恢复，未保存影像。眼周亮度仍有明显差异。保留本人单眼动作时另一眼自然跟眯的习惯。单眼能否区分、长期使用和小米手感仍待验证。未开始 T10-3C，未接按键。历史相机与变焦授权仅适用于当次。

**2026-12-15 T10-3A 现有取景成像诊断完成。** [计算、证据和限制](T10_3A_OPTICS.md) · [本机实测](C:/rightpad-artifacts/test-results/20261215-220412-408-face-t10-3a-r1/evidence/optics-view.log)。按选择 A 仅测当前 720p30，20 秒、599 次有效推理均有脸，两个进程正常退出。网格面部外接框约占画面 4.6%，模型左、右眼角宽约 36.5、40.8 px，三处眼睑平均间距中位数 8.7、8.6 px。两侧眼周亮度及边缘指标相差明显，原因未定。自动对焦、自动曝光启用，变焦原始值 0（范围 0～100），实际倍率未知。未改成像控制，未做指定动作。建议获准后再做 T10-3B，先固定变焦比较 720p30 与 1080p30。当前未开始 T10-3B，也未认定 720p 是单眼分差小的原因。

**2026-12-15 T10-3 双眼专项观察已完成一轮，单眼区分待验证。** [分段统计与局限](T10_3_EYES.md) · [实测汇总](C:/rightpad-artifacts/test-results/20261215-215152-519-face-t10-3-r1/evidence/eyes-view.log)。本人明确确认左眼和右眼各做两次，另一眼会自然跟着眯。无需重新访谈，也不要要求刻意撑开另一眼。约 50 秒 1,508 帧全部有脸，五个观察时段共 817 个有效双眼对，没有一帧某眼达到 60 且领先对侧 20。两次左眼提示期间同时高分的最长跨度较长，右眼分差与自然段重叠。仅为观察口径，未定个人阈值、未触发按键。完整引导结束并正常释放两个进程。建议另获授权后比较眼睑开合几何、各眼相对变化与原版分数，不放宽正式保护。尚未开始补充对照或 T10-4。下文未开始 T10-3 等为当时状态。

**2026-12-15 T10-2 真实单人模型自然观察已完成两次，本人体验验收通过。** [实测、读数与限制](T10_2_NATURAL.md) · [真实观察汇总](C:/rightpad-artifacts/test-results/20261215-192721-651-face-t10-2-r1/evidence/natural-view.log)。Tiny 3，1280 × 720，沿用 T10-1 本人验收的旋转 180°、不镜像。官方原版 MediaPipe 1.4.0，允许正常联网，单人 VIDEO。首次 35 秒采集 1,052 帧，推理 1,051 帧全部有脸，取帧到验完结果 P95 为 24.5 ms。两眼自然分数波动较大，双眉低且集中，下巴原始值近零，面罩下可用性待定。独立项目无按键或模拟贡献路径，未留个人影像。首次自动关闭。[第二次观察日志](C:/rightpad-artifacts/test-results/20261215-193810-089-face-t10-2-repeat/evidence/natural-view.log)记录 33.681 秒后提前停止，相机正常释放，模型进程强制回收，无残留，无完整推理汇总。本人选 A，确认画面流畅、数值正常变化、小米操作未受明显影响。T10-3 未开始。不能把有脸率当成动作准确率。尚未做指定动作、计算个人阈值、接入 T09 动作判定或部署。建议另获授权后先做短时双眼联合观察，对比自然眨眼和左右单眼。下文尚未开始 T10-2 等为当时状态。

**2026-12-15 T10-1 本人反馈与方向修正。** 本人确认 r3 画面清晰、取景合适，但上下颠倒。[修正版 r4](T10_1_CAMERA.md#r4-方向修正)按整帧旋转 180° 处理，镜像仅影响显示。[四角和镜像回归](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-offline.log)已通过。[r4 实际预览](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-view.log)完成，35 秒、30.02 FPS，自动关闭无残留。本人选 A，确认画面正立、左右自然，T10-1 取景验收通过。本人确认摄像头在屏幕上方，屏幕面朝下对着床面。OBSBOT 官方软件预览也倒置，具体原因未核实。当前摆位沿用旋转 180°、默认不镜像，后续模型输入只转正一次。下文实测为 r3。T10-2 未开始。

**2026-12-15 面部 T10-1 真实相机独立取景已实测，待本人反馈。** [实现、限制与复测](T10_1_CAMERA.md) · [两次开关](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-probe.log) · [桌面预览](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-view.log)。OBSBOT Tiny 3 实测 1280 × 720 NV12，约 30 FPS，35 秒取景自动关闭，三次采集均正常释放退出。仅本机限时显示，未保存个人影像，未加载模型、采集音频或启用任何按键。本人是否看清画面、方向和取景是否合适待确认。保留原卧姿、面罩、灯光、单人和官方原版允许联网决定。T10-2 尚未开始，下一步建议在取景确认并另行获准后只观察真实单人信号。下文尚未进入 T10 等描述为当时进度，历史授权不沿用。

**2026-12-15 面部验证 T09 无相机组合验证完成，尚未进入 T10。** [只观察链路、限制和复测](T09_OBSERVATION.md) · [单人组合 17/17](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/observation-tests.log) · [原模型对照 12/12](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/model-tests.log)。连同原 429 项共 458/458，独立候选自检通过。原版 MediaPipe 1.4.0、CPU、单人 VIDEO 已用合成无脸图接通同源预览，五项强动作及缺失、遮挡为明确标记的构造信号。只观察全程零模拟贡献。当前入口仅用于合成材料，未验证真人正例或相机。下一步建议另获明确授权后做 T10-1，仅观察 OBSBOT Tiny 3 的取景、方向、实际规格及关闭释放。需另接真实来源和非空结果适配，不直接复用合成图校验。保持原卧姿、面罩和灯光，不接按键，不默认记录个人材料。保留此前单人、联网和本人验收决定。

**2026-12-15 面部验证 T08～T09 专项修复完成，停在无相机组合验证之前。** [五项处理与复测证据](FACE_REVIEW_T08_T09.md#专项修复与验收)覆盖启动期间清除、下巴静止区、暂停重认、预览过期点击与迟到动作。隔离自动回归 429/429，另通过新候选独立自检。换采集条件启动新会话须显式要求重新确认，暂停期间允许找回本人，确认后手动恢复并等新自然状态。正常首次稳定自动确认不变。单人动作暂用既有 100 毫秒样本间隔同时限制帧龄，待实测。低帧率画面中断可能需重新点击。保留 T07 r4 本人体验候选和跳过决定。未加载模型、调用相机、接入真实按键或部署。下一步建议用非个人材料组合验证官方单人模型、同帧预览和只观察零模拟贡献。未开始 T10，实际相机另行授权。

**2026-12-15 面部验证 T08～T09 综合开发审查完成，尚未开始专项修复或 T10。** [审查发现、证据和验收建议](FACE_REVIEW_T08_T09.md)区分真实模型无脸实验与虚构数值、预览实验。已核对 T09-5 四组历史回归对应的源码，T09-3 模型实验之后管理端等源码有变化。本轮仅审查和记录，未运行测试或模型。建议先隔离复现启动清除、下巴静止区、暂停重认、过期画面重绘与迟到动作，再用非个人材料验证单人模型、同帧预览和只观察全程零模拟贡献。实际相机另获明确授权。维持下述单人、联网、T07 体验及跳过决定。

**2026-12-15 面部验证 T09-5 隔离开发与自动验收完成，停在真实相机观察之前。** [独立预览、实测与限制](T09_5_PREVIEW.md)覆盖第二条本机管道、限帧、隐藏与恢复、镜像选框、旧画面失效、离屏绘制和异常退出。[预览 36/36](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/preview-tests.log) · [数值进程 23/23](C:/rightpad-artifacts/test-results/20261215-181606-158-face-t09-5-vs/evidence/vector-tests.log) · [管理 40/40](C:/rightpad-artifacts/test-results/20261215-181632-288-face-t09-5-mg/evidence/manager-tests.log) · [时序 95/95](C:/rightpad-artifacts/test-results/20261215-181459-916-face-t09-5-stream/evidence/stream-tests.log)。默认预览 30 FPS，关闭预览保留识别。只使用虚构测试图和模拟贡献，未改动 T07 体验窗口，未接模型、相机或真实输入。正常隐藏后可恢复，预览通道故障时本次不再复用，重开独立会话恢复。保留下述单人和联网决定。T10 实际相机须另获明确授权，建议先按本人原姿势、面罩与灯光只观察 OBSBOT Tiny 3。

**2026-12-15 面部验证 T09-4 阶段记录。** [五步实现、历次失败与复测](T09_4_SINGLE.md)覆盖五项虚构信号、单人目标、动作判定、模拟贡献与安全释放、独立进程联测。[时序和动作 95/95](C:/rightpad-artifacts/test-results/20261215-180127-026-face-t09-4-stream-r2/evidence/stream-tests.log) · [数值进程 23/23](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/vector-tests.log) · [原进程回归 40/40](C:/rightpad-artifacts/test-results/20261215-180207-436-face-t09-4-manager-r2/evidence/manager-tests.log) · [人工验证窗自动回归 220/220](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-tests.log)。当时未加载模型、未接相机、预览或真实输入。保留 T07 r4 本人体验候选和 J05、J08 剩余体验跳过决定。

**单人方案为现行决定。** 后续真实识别按 `num_faces=1` 设计。旁人极少入镜，无须为此增加操作。开启后首次稳定自动确认，确认后新采到的自然状态才允许对应动作触发。失去确认目标先撤销，稳定后重新确认。全图人数未知，无法保证身份或发现所有近位替换。旧的全图唯一要求和最多两脸实验不适用于这条新路径。当前几何与稳定阈值属工程假设，面罩下的实际效果待测。沿用官方原版、允许正常联网的决定。

**2026-12-15 面部验证 T09-3 阶段记录。** [独立模型测试及性能记录](T09_3_MODEL.md)覆盖允许正常联网的原版 MediaPipe 1.4.0、CPU、最多两脸、IMAGE 和 VIDEO。仅用内存合成无脸图。[最终轮 12/12](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/model-tests.log) · [进程回归 40/40](C:/rightpad-artifacts/test-results/20261215-171814-521-face-t09-3-manager/evidence/manager-tests.log) · [时序回归 49/49](C:/rightpad-artifacts/test-results/20261215-171830-473-face-t09-3-stream/evidence/stream-tests.log)。真实模型已在独立管理链路完成推理、停止和故障后重开。没有摄像头、真人正例、实际多人判定、预览或真实输入。

**2026-12-15 面部验证 T09-2 阶段记录。** [本机通信、故障、回收与证据](T09_2_MANAGER.md)覆盖 C# 管理端和独立 Python 标准库替身。[最终联测 40/40](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log) 和 [T09-1 复测 49/49](C:/rightpad-artifacts/test-results/20261215-170759-389-face-t09-2-stream/evidence/stream-tests.log) 通过。实际验证启动、双向保活、采集换代、断管、挂起、管理端意外退出和重复开启。当时仅虚构帧及无脸回执，未接入模型、相机、UI 或输入输出。

**2026-12-15 面部验证 T09-1 阶段记录。** [实时观测规则与历次回归](T09_1_STREAM.md)使用虚构数据及人工时钟，[新工程 49/49](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-tests.log)，[既有人工回归 220/220](C:/rightpad-artifacts/test-results/20261215-164822-952-face-t09-1-baseline/evidence/face-tests.log)。采集、推理与已用观测分别推进，确认绑定连续目标。当时尚未接入识别进程、真人、摄像头或真实输出。T07 最新体验候选和此前验收、跳过决定不变。

**2026-12-15 T08 和联网决定。** [依赖与模型](C:/rightpad-artifacts/test-results/20261215-150808-974-face-t08-1/evidence/T08-1.md) · [独立环境](C:/rightpad-artifacts/test-results/20261215-151537-661-face-t08-2/evidence/T08-2.md) · [CPU 单帧与重开](C:/rightpad-artifacts/test-results/20261215-155128-434-face-t08-3/evidence/T08-3.md) · [统计请求和关闭等待](C:/rightpad-artifacts/test-results/20261215-160134-078-face-t08-4/evidence/T08-4.md)。已用合成无脸图加载模型并推理。用户随后选择官方原版、允许正常联网、优先独立运行与操作流畅，取代报告中强制断网建议。禁止沿用测试替换库。官方统计可能联网，rightpad 不主动上传或默认留存画面与面部轨迹。停止和撤回不能等待识别进程退出。实际相机、诊断保存、真实输入与部署各按后续授权处理。

**2026-12-15 面部验证 T01～T07 专项修复完成。** 最新独立候选 [face-t07-review-r4](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/candidate/face-validation/Release/Rightpad.Face.Validation.exe)。[五项修复](FACE_REVIEW_T01_T07.md)覆盖撤销延时缺少达线时长、持续模拟再次触发、多人条件及旧点击、自由试做分类提示、临界读数。[回归 220/220](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-tests.log#L273)，[历次失败、复测及独立自检](VERIFICATION.md#面部验证-t07-专项修复)已记录。保持默认 70%／55%、单页布局和隔离边界。本版未做本人体验，保留 J05 和 J08 剩余体验跳过决定。未部署，未开始 T08。

**2026-12-15 面部验证 T07-6 综合隔离验收。** 当时独立候选 [face-t07-6-r4](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/candidate/face-validation/Release/Rightpad.Face.Validation.exe)。[开发侧 84 项通过](T07_ACCEPTANCE.md#证据与结论)，[自动回归 213/213](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-tests.log)。[首次取样修正、候选核验和隐藏自检](VERIFICATION.md#面部验证-t07-6-综合隔离验收)已记录。保留 100 毫秒断帧保护和单页布局。J06、J07 本人已通过。[J08 桌面体验](VERIFICATION.md#面部验证-t07-6-j08-桌面体验)在 200% 缩放下由本人通过前三步，助手代操作验证模拟保存失败、重试和退出。跨缩放未验证。本人决定跳过 J05 和 J08 剩余本人体验，不再安排补做。[88 项汇总](T07_ACCEPTANCE.md#证据与结论)为 86 项通过、1 项跳过、1 项部分通过。未部署，未进入后续阶段。

**2026-12-15 面部验证 T07-5 取消小窗口模式。** 当时独立候选 [face-t07-5-r6](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/candidate/face-validation/Release/Rightpad.Face.Validation.exe)。本人使用 r4 默认布局完成目标确认、撤销预告、单击撤销复测和两项修改核对，[四步通过](VERIFICATION.md#面部验证-t07-5-本人体验)。本人跳过小窗体验，取消原第 14 项小窗分页。按[现行 R20](T07_REQUIREMENTS.md#6中断界面和无障碍)在同页看结果及操作，保留默认 1480 × 870 和放大能力，受限桌面自动适配。r6 [回归 206/206](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-tests.log)，[依赖、截图及独立自检](VERIFICATION.md#面部验证-t07-5-单页调整)通过。未替换 r4 体验窗口，未部署，当时尚未开始 T07-6。

**2026-12-15 面部验证 T07-5 隔离开发及验证完成。** 当时独立候选为 [face-t07-5-r4](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/candidate/face-validation/Release/Rightpad.Face.Validation.exe)。撤销前显示对象、当前值、上一步值及保留范围。一次只撤回最近一次建议改动的双阈值或触发延时，不自动保存。可比的完整示例复测一次，手动动作等待新检查。普通改参仍需确认目标。默认窗口 1480 × 870，空间不足时只在右侧分两页。已登记 [H01～H09](T07_ACCEPTANCE.md#h撤销草稿保存和退出)、[J01～J04](T07_ACCEPTANCE.md#j大小窗口左键可达性与本人体验)，[回归 205/205](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-tests.log)，[独立自检](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-app-modules.json)通过。见[低帧率中断、修复与复测](VERIFICATION.md#t07-5-历次复测)。当时尚未做本人体验，未切换原 r8 体验窗口或日常版。当时尚未开始 T07-6。

**2026-12-15 面部验证 T07-4 本人体验六项通过。** 当时的隔离候选 [face-t07-4-r8](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/candidate/face-validation/Release/Rightpad.Face.Validation.exe) 已实现原因、试用预告、同例复测一次与前后对比。默认触发 70%、释放 55%、延时 0 毫秒。完整单例可单击试用，手动保持和多段示例改为等待新检查。试用只改草稿，取消保留已试用值。普通改参仍需重新确认。已登记 [F01～F10、G01～G09](T07_ACCEPTANCE.md#f查看原因和调整前预告)，[构建零警告零错误](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-build.log)、[回归 194/194](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-tests.log)、[独立示例自检](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-app-modules.json)和[失败及复测记录](VERIFICATION.md#面部验证-t07-4-隔离验证)分开计证。[本人体验记录](VERIFICATION.md#面部验证-t07-4-本人体验)中第七项延时由本人跳过，保留自动证据。r8 的撤销仅作预告，本人验证了单项恢复。未部署。

**2026-12-15 面部验证 T07-3 五项本人体验通过。** T07-1～T07-3 已完成隔离开发。T07-2 排版已由本人确认。本人在 face-t07-3-r13 通过正常检查、动作误认和冲突保护体验，在 [face-t07-3-rest-r14](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/candidate/face-validation/Release/Rightpad.Face.Validation.exe) 复验结束、取消均自动恢复自然，取消保留上轮结果。[本人体验记录](VERIFICATION.md#面部验证-t07-3-本人体验)、[自动回归 183/183](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/evidence/face-tests.log)和[独立示例自检](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/evidence/face-app-modules.json)分别计证。未部署。

**现行操作**　[结束并查看结果](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/evidence/face-rest-finish.png)等待有效放松后按实际结果结算，[取消检查](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/evidence/face-rest-cancel.png)保留上一轮。两者都自动结束人工动作，按住正常松开，切换锁定保留，单击按原期限结束。不清除其他锁定，不为真实面部生成放松信号。详见[要求 R09、R10、R19](T07_REQUIREMENTS.md)和[验收 D07、D08](T07_ACCEPTANCE.md)。旧图与旧记录中还需另点恢复自然的做法已被取代。

**2026-12-14 面部验证 T07 设计已确认，功能尚未开发。** 本人选择 A 确认[第三版静态设计](C:/Users/zhq/.codex/visualizations/2026/12/14/01a27394-ed45-79e1-9ea1-5c81ffc77180/rightpad-t07-design-v3/T07.html)，14 项决定已写入[最终开发要求](T07_REQUIREMENTS.md)。[88 项验收清单](T07_ACCEPTANCE.md)均待执行。[分阶段计划与源码核对](T07_PLAN.md)建议从 T07-1 开始，先验证判定事实、独立到期和同一可信示例的一键复测。普通改参会清除目标确认，不能代为确认新目标。小窗只在右侧分页。仅整理文档，未获 T07 实施授权，未构建或运行新候选。最新已实现版本仍为下述 T06 专项修复版。

**2026-12-14 面部验证最新版本。** 用户选择 A，[六项修复、校准边界与无障碍反馈](FACE_REVIEW_T01_T06.md#专项修复与隔离复测)已完成。[最新独立候选](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)为 face-t06-review-r3，[构建零警告零错误、回归 129/129、独立自检通过](VERIFICATION.md#面部验证-t06-专项修复)。五项首开仍为 70%／55%，识别上限默认跟随采集，预览独立。仅使用示例数据和进程内存。尚未部署，未进入 T07。后续由用户明确决定。

**验收边界。** 上述修复版未由本人体验。[原综合验收](T06_ACCEPTANCE.md)记录的八步本人确认和一次代操作属于 face-t06-accept-r3。不同真实显示缩放、失焦与部分遮挡、小工作区个人完整操作仍待验证。下文按时间保留历史，前次“尚未授权修复”的状态已更新。

**2026-12-14 面部验证最新进展。** [本人体验与代操作记录](T06_ACCEPTANCE.md#本人体验与代操作记录)已补齐。用户逐项确认前八步，包括当前布局、左眼试用与恢复、示例校准、两点选框、实际最小化还原及性能设置。第九步由 Codex 按要求另开同一 r3 候选，重建两项修改，代操作模拟保存失败和重试退出。尚缺 A04 不同实际显示缩放、C12 失焦与部分遮挡、D11 实际小工作区完整个人体验。无需重复已确认的步骤。

**用户选择先审查再更新文档。** [T01～T06 静态审查](FACE_REVIEW_T01_T06.md)核对了候选 7 个文件和 48 份源码。建议下次获授权后，优先修复示例采集 60→30 FPS 后可能超时、识别上限 15 FPS 时可能漏判闭眼、过期确认提示被刷新覆盖。本人试用的是识别 90、预览 15 FPS。保留首开 70%／55% 和单左键操作。审查只更新文档，无新构建、回归或部署。尚未授权修复或 T07。下文为此前各轮记录。

**2026-12-14 用户已确认 T06-5 并授权 T06 综合验收与隔离回归。** [本轮 47 项验收记录及简短左键路径](T06_ACCEPTANCE.md)中 44 项通过，A04 真实显示缩放与布局、C12 桌面可见性、D11 本人操作与舒适度三项待验证。[当前独立候选](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)构建零警告零错误，121/121 自动回归和独立自检通过。只补测试和文档，保留首开 70%／55%，仅进程内保存。尚未完成本人验收，未进入 T07，未部署，未操作日常输入、真实相机、识别进程或 Git。以下为此前分段记录。

**2026-12-14 用户已确认 T06-4 并授权 T06-5 虚构摄像头与性能隔离开发。T06-5 已完成隔离验证，待本人体验，未部署。** [当前独立程序](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/candidate/face-validation/Release/Rightpad.Face.Validation.exe)仅使用内置示例设备与矢量画面。两角选框、镜像、放大及试用故障恢复已接通。切换采集条件会暂停清键，需要重新确认目标、手动恢复并等待自然状态。识别上限默认跟随采集，手动 15～120 FPS，预览独立。实际性能未测。保留五项初始 70%／55%，保存仅本次进程有效。[回归 112/112、独立自检及左键路径](VERIFICATION.md#面部验证-t06-5)。仍待完整 T06 验收核对和本人实际操作。未进入 T07，未接入真实硬件、识别或系统输出，未操作日常输入或 Git。

**2026-12-14 用户已确认 T06-3 并授权 T06-4 模拟校准隔离开发。T06-4 已通过隔离验证，待本人体验，未部署。** [当前候选](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/candidate/face-validation/Release/)提供自然状态与五项动作的独立校准。仅查看不暂停，开始采样才清键，结束保持暂停。示例自动完成动作与放松，无需本人配合。普通草稿和校准独立保存，仅本次验证进程有效。首次构建修正边距错误，随后通过两轮 101/101 及自检。[左键路径、失败与复测、设计取舍和证据](VERIFICATION.md#面部验证-t06-4)。保留初始触发 70% 和释放 55%。摄像头、性能页仍只读，尚未授权 T06-5。未操作日常输入、真实硬件或 Git。

**2026-12-14 用户已确认 T06-2 并授权 T06-3 隔离开发。T06-3 已完成隔离回归，待本人体验，未部署。** [当前独立候选](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/candidate/face-validation/Release/)沿用五项动作初始触发 70%、释放 55%。四页共用普通草稿，支持逐项恢复、全部放弃、统一保存和退出选择。保存仅本次验证进程有效，关掉程序再启动回到空记录。“异常模拟”可试下次保存失败。首测 91/92，修复切页后修改数量未同步，[复测 92/92 和自检通过](VERIFICATION.md#面部验证-t06-3)。摄像头和性能的跨项对照由测试注入示例值。校准、摄像头和性能页仍只读。T06-4 模拟校准尚未获授权。未操作日常输入、真实硬件或 Git。下文为分阶段记录。

**2026-12-14 T06-2 阈值更新。** 用户将五项动作的初始差值缩至 15 个百分点。保留触发 70%，释放改为 55%。旧图稿和规格中的 70%／40% 属于此前初值。保留已有设置及手动调出的差值。[新候选](C:/rightpad-artifacts/test-results/20261214-164627-761-face-gap15-r1/candidate/face-validation/Release/)已通过[隔离回归 82/82](C:/rightpad-artifacts/test-results/20261214-164627-761-face-gap15-r1/evidence/face-tests.log)和独立自检，待本人体验，未部署。

**2026-12-14 面部输入 T06-1 用户已验收，T06-2 已完成动作调试、选键与绑定的隔离开发和验证，待本人体验，未部署。** 本轮只授权 B。用[当前候选](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/candidate/face-validation/Release/)的动作调试页选动作、选键、手动启用、播放并确认示例目标。改绑或切范围会清键并撤销确认。持续的动作须恢复自然再模拟。关闭开关仍占键，选键页右上角可解除绑定。[验证范围及证据](VERIFICATION.md#面部验证-t06-2)。试用仅在本窗口有效，退出清空。统一保存、逐项恢复与退出选择等 T06-3 工作未获授权。校准、摄像头和性能保持只读。后续仍以[最终要求](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-requirements.md)及配套图册和验收清单为准。

**2026-12-14 面部输入 T06-1 已完成窗口框架及安全底栏的隔离验证，待本人体验，未部署。** 本轮仅授权 B。正常启动进入[四页验证窗口](../windows/Rightpad.Face.Validation/ValidationWindow.xaml)，空记录下单项左眼、五项全关且未绑定。播放只供观察，允许切页、暂停、恢复、全部松开、停止和退出。旧五步示例保留在独立自检路径。四页当前只读。目标确认界面、选键与调节、普通草稿与退出选择、模拟校准、虚构相机与性能交互等留待后续授权。继续开发前核对[最终要求](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-requirements.md)和[验收清单](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-acceptance.md)。T06 全部 47 项尚未验收完毕。

本机默认 SDK 为 8，[首次构建](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r1/evidence/face-build.log)未找到固定版本。沿用 T05 便携 SDK 后修正[边距参数编译错误](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r2/evidence/face-build.log)。[首次回归 72/75](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r3/evidence/face-tests.log)中测试在确认目标后更换了跟踪号，触发安全拒绝。修正夹具并强化持有显示检查，调整禁用颜色。[最终回归 75/75](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-tests.log)，[候选目录](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/candidate/face-validation/Release/)，[范围与证据](VERIFICATION.md#面部验证-t06-1)。

**2026-12-14 面部输入 T04 用户已验收，T05 已完成隔离验证，待用户验收，未部署。** [普通设置、校准和退出规则](VERIFICATION.md#面部验证-t05)在[验证会话](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs)中实现。普通参数即时试用，手动保存，校准单独确认。写入失败保留旧版与草稿，校准保存失败且会话仍有效时可在暂停中直接重试。退出只在普通参数有差异时提供保存、放弃、返回。写入期间再编辑则保留新稿，不自动退出。遇未知数据版本不覆盖原记录。仅在同一进程共享内存存储模拟重开，未写个人配置，未验证真实文件和跨进程保存。

[首轮 68/69](C:/rightpad-artifacts/test-results/20261214-123704-722-face-t05-r1/evidence/face-tests.log)发现新记录的值比较引入 System.Collections。核对程序集元数据后，验证窗口对该库只允许 EqualityComparer<T>，并补测校准重试，[第二轮 70/70](C:/rightpad-artifacts/test-results/20261214-123820-585-face-t05-r2/evidence/face-tests.log)。再检查不兼容项筛选和退出等待期间鼠标保护。[最终构建](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-build.log)零警告零错误，[回归 71/71](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-tests.log)。[候选](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/candidate/face-validation/Release/)七项文件哈希核对通过，三张示例渲染与 T04 相同，[依赖](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-dependencies.json)和[加载模块](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-app-modules.json)未见正式输入通路。仅虚构信号与内存模拟。未开始 T06，五步窗口没有设置或校准入口。

**2026-12-14 面部输入 T03 用户已验收，T04 已完成隔离验证，待用户验收，未部署。** [现行安全释放规则](FACE_ACTIONS.md#t04-安全释放)和[验证方法](VERIFICATION.md#面部验证-t04)。正常放松立即松开。暂时遮挡默认宽限 300 ms，确认换人、丢失目标或设备故障立即清理。面部鼠标左右键各自计时，共用 30 秒上限。任一到期清空全部面部输出，保留手机持有，等新自然状态再触发。用户不会重复绑定或同时按同一个键，内部保留同键保护，不增加操作。Windows「全部松开」已完成核心命令，按钮留到 T06。

[首轮 51/51](C:/rightpad-artifacts/test-results/20261214-122600-257-face-t04-r1/evidence/face-tests.log)。复查后修正持续遮挡在清空后可能再次启动宽限计时的问题，补测持续遮挡、旧回调与关闭。[最终构建](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-build.log)零警告零错误，[回归 53/53](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-tests.log)。独立调度在窗口线程停顿且无新帧时生效，本次单击、遮挡、鼠标上限、推理超时回调分别晚 12.05、7.23、5.31、0.52 ms。仅为本机单轮观测。[候选](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/candidate/face-validation/Release/)三张示例渲染与 T03 一致，[依赖](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-dependencies.json)和[进程模块](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-app-modules.json)未见正式输入通路。仅虚构数据和内存模拟，未验证真实硬件与游戏。未开始 T05。

**2026-12-14 面部输入 T03 已完成隔离验证，待用户验收，未部署。** [现行动作设计](FACE_ACTIONS.md)和[回归方法](VERIFICATION.md#面部验证-t03)适用于左右眼闭合、双眉抬起、下巴左右移动。取消冷却时间和释放延时，达到释放线立即结束动作。触发计时允许中途回落到两线之间，最终仍需达标。双眼分类和触发延时并行，确认双眼闭合结束单眼按住。单击默认 25 ms，重叠不补发。缺失信号不能视作自然，保留安全释放。用户单独闭一只眼时另一眼可轻微或明显眯起，几乎不会单独眨眼。个人参数和真实识别效果待测。

[首轮 31/31](C:/rightpad-artifacts/test-results/20261214-120244-069-face-t03-r1/evidence/face-tests.log)。[扩测 33/34](C:/rightpad-artifacts/test-results/20261214-120409-594-face-t03-r2/evidence/face-tests.log)复现等待期间主眼回落、另一眼闭合时误沿用主眼计时。修复并补测双向序列及切换锁定后，[最终构建](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-build.log)零警告零错误，[回归 36/36](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-tests.log)，含 15 种动作组合和 145 个模拟键。[候选](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/candidate/face-validation/Release/)仍显示五步示例，三张渲染与 T02 相同，[离屏进程正常退出](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-app-modules.json)。仅人工数据和内存模拟。未开始 T04，未做真实硬件或游戏验证。

**2026-12-14 面部输入 T01 用户已验收，T02 完成隔离验证，待用户验收，未部署。** [人工会话与测试规则](VERIFICATION.md#面部验证-t02)接入原五步示例。会话、采集和判定版本分开核对，按取帧、完成推理和心跳各自的时间检查停滞。旧帧、坏值、失效确认不能触发。故障后清空模拟持有，须另开会话。[首轮 18/18](C:/rightpad-artifacts/test-results/20261214-001154-801-face-t02-r1/evidence/face-tests.log)。复查后清除换版时残留的旧观测并保留原健康期限，增加对应回归。[最终构建](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-build.log)零警告零错误，[测试 19/19](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-tests.log)，[离屏示例正常退出](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-app-modules.json)。准备、按住、完成三张渲染与 T01 最终版哈希一致。[T02 示例](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/candidate/face-validation/Release/) · [隔离证据](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/)。仅虚构数据和人工时间，未验证真实进程、相机、本人识别、设备或游戏。未开始 T03。

**2026-12-13 面部输入 T01 完成隔离验证，待用户验收，未部署。** [独立入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)仅播放虚构左眼信号，模拟 Xbox A 按下一次、保持、松开一次，忽略过期闭眼消息。可中止，关窗清空。未接入摄像头、识别进程、正式接收器或真实输入。[首轮 7/8](C:/rightpad-artifacts/test-results/20261213-235238-717-face-t01/evidence/face-tests.log)，依赖检查漏列编译器使用的标准库，核对类型并修正后[复测 8/8](C:/rightpad-artifacts/test-results/20261213-235344-618-face-t01-r2/evidence/face-tests.log)。调亮播放中按钮文字并加强加载路径核对后，[最终回归 8/8](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/face-tests.log)，[候选进程正常退出](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/face-app-modules.json)。[最终示例](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/candidate/face-validation/Release/) · [隔离证据](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/) · [设计及任务顺序](C:/Users/zhq/.codex/visualizations/2026/12/12/01a26afc-3ace-7e53-92f7-6f95ef6fb747/rightpad-face-design-review-20261213-v1.0/12-Delivery.md)。未做真人识别、设备或游戏验证，未开始 T02。

## 完整历史记录

以下保存截至 **2026-12-04 19:23** 的交接原文和证据索引。文中的“当前”、PID、键位和授权均按各段日期理解。19:28 更新的三处项目备份见上半部的[最新备份](#82-git-与项目备份)。[返回当前接手状态](#当前接手状态)

按任务跳转：[双手与 MOVE 的早期游戏对照](#历史记录-24-统一接收器与新版左手方案) · [桌面倒计时实例](#历史记录-33-桌面倒计时游戏对照) · [历次正式版本与现场快照](#8-当前正式版本与现场快照) · [历史备份记录](#历史记录-82-git-与项目备份)

### rightpad 新对话完整交接：用户操作条件、开发习惯与当前项目状态

最近交接核对时间 **2026-12-04 19:23:12（北京时间）**。项目位于 `C:\rightpad`，开发产物默认放在 `C:\rightpad-artifacts`。

#### 历史记录 当前接手状态

**小米 14 上的 rightpad 是用户控制这台电脑的唯一方式。** 用户开始前看一眼手机是否连上，使用中看电脑，几乎不会主动退出接收器。凡可能中断输入的操作，先建立本轮独立恢复保护，结束前用小米实测 Windows 光标移动和一次完整的普通单击。[控制恢复要求](#历史记录-4-可能中断输入时的恢复要求)

##### 左手 MOVE 可切换三款 2.5× 箭头，当前使用 Windows 系统光标

三星整屏使用 MOVE，日常设置按 **Windows 系统光标** 选向，输出共享 Xbox 360 左摇杆。电脑「左手 → MOVE 摇杆外观」可选 **13 · 烟熏光锥环**、**16 · 八片光环罗盘** 和 **17 · 极光双弧舵**。点「保存设置」，下次按住三星时使用新外观。当前选用 17 号。三款均已去掉方向指示后方的圆形光晕，底环半径为 26 DIP，箭头采用定稿的 2.5× 比例。两种选向方式和 Xbox／WASD 均支持这三款。[三款去光晕前后对照](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/no-halo/comparison.png) · [17 号日常双机实测](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/input-daily/input-smoke.json)

##### 左手环形菜单已采用「烟晶透镜」

日常版使用用户确认的三成冷灰玻璃、小字和亮橙色窄光晕灯带。左手环内将两个模式开关显示为「攀爬」「驾驶」，数字小键盘的键名简写为 Enter、+、0 等。三星双击当前切 FN。要用三星开环，可在接收器「左手 → 双击用途」选「环形菜单」并保存，六个槽位由用户自行绑定。[日常设置与实测](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/final.json)

##### 「攀爬模式切换」可在各处的输出按键里绑定

**通用攀爬开关已进入日常版，当前尚未绑定，位置由用户自选。** 它和「驾驶模式切换」并列在「输出按键」类型里。小米普通层 M 当前是「单键绑定／未绑定」，小米 B 发 Xbox B，三星双击切 FN。触发攀爬开关后，按住小米 M 可左右横移，此时再按三星发 Xbox A。退出后 M 恢复之前保存的用途。小米普通触控板始终可以转镜头和点击。[统一接收器与左手操作](#历史记录-24-统一接收器与新版左手方案) · [倒计时方法](#历史记录-33-桌面倒计时游戏对照)

| 想做什么 | 操作 |
|---|---|
| 绑定攀爬开关 | 在目标位置的「输出按键」选择「攀爬模式切换」并保存。可用位置包括三星整屏自定义键、左右环形菜单槽位、小米 M 单键和 M 的三个固定区域。 |
| 开始攀爬 | 触发已绑定的按键，或在菜单中确认已绑定的槽位。若绑定在三星整屏自定义键，短单击在已保存的双击间隔结束后切换，双击仍可用于 FN。小米普通层 M 从下一次落指开始负责横移。 |
| 横移或侧跳 | 从 M 向左或向右拨动，横向超过 3 dp 后持续向该侧推满左摇杆，上下偏移忽略。回到横向死区或抬手即回中。按住 M 再按三星可同时触发攀爬键。原已按住的三星需松开再按。 |
| 退出攀爬 | 绑在三星自定义键时，抬起 M 后再点一次三星。用左手菜单进入时，双击三星重新开环，再确认同一槽位。用 M 单键或固定区域进入时，抬手后重新原地轻点 M 即退出。用右手菜单进入时，原地轻点 M 重新开环，再确认同一槽位。横移一趟滑回起点再抬手，仍留在攀爬模式。 |
| 更换跳跃键 | 在「左手 → 攀爬模式 → 三星攀爬时输出」选择键并保存。默认 Xbox A，也可在这里绑定「攀爬模式切换」，供按住 M 时用三星退出。 |

12 月 3 日用独立配置在双机空白窗口实测，三星自定义键、小米 M 固定区域和右手环形菜单均可进入和退出攀爬模式。向左右斜滑只产生横移，抬手回中，横移中三星 Xbox A 可以独立按下和松开。退出后，测试配置中绑定在 M 第一区的 Xbox X 恢复输出。Windows 回归 910/910 通过，覆盖了 M 单键及三个固定区域的进出。[双机实测](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/input-space/input-smoke.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261203-general-climb-output-r1/evidence/windows-tests.log)

正式接收器随后加载用户原来的日常键位，小米普通触控板移动 406 像素并完成一次普通单击，三星 B 正常按下和松开。12:25 再次读取日常设置，文件哈希仍与升级前一致。[正式验收](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/final.json) · [设置与操作](RECEIVER_UI.md)

##### 12 月 3 日上午的左手环形菜单攀爬版本

12 月 3 日的双机空白窗口使用独立配置，临时将开关放在左手菜单下方。两次均由三星双击开环、小米滑动选槽、三星确认。实测左右横移、纯上下滑保持中立、抬手回中、横移中三星 A 独立按下和松开，以及退出后 M 恢复普通单键。日常配置只恢复了 M 用途这一个值，左手双击和两边菜单槽位沿用用户设置。正式实例中，小米触控板移动 406 像素并完成普通单击，三星 B 正常按下和释放。Windows 回归 907/907 通过。游戏内手感待用户体验。[日常版验收](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/final.json) · [左手菜单双机实测](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/input-space/input-smoke.json) · [设置与操作](RECEIVER_UI.md)

##### 12 月 3 日凌晨的固定 M 攀爬版本

12 月 3 日 00:08，正式接收器 PID 30936 和日常守护已核对。双机空白窗口实测了带明显纵向偏移的左右滑、纯上滑和下滑、抬手回中、三星已按住时切入，以及横移时独立按下和释放攀爬键。独立配置实测空格的按下和松开，正式配置实测 Xbox A。首次正式验收因光标位置未确认而重开测试窗，同一接收器完成复测。小米普通触控板随后移动 406 像素，普通单击完整。连续检查 64.1 秒，鼠标与手柄输出失败均为零。正式设置逐字节与升级前一致，临时任务已注销。Windows 回归 905/905 通过。[日常版验收](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/final.json) · [空格双机实测](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/input-space/input-smoke.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/recovery/backup-20261203-000539-706/)

##### 12 月 2 日的 M 四向攀爬验收

**12 月 2 日 23:55，用户试用通过的四向攀爬已设为小米普通层 M 的日常用途。** 从 M 向上、下、左、右轻拨并保持即可持续推向该方向，抬手回中。按着 M 时，三星新按下输出 Xbox A。原本已按住的三星要松开再按才会发 A。平时三星发 Xbox B，双击切 FN。正式设置只改了 M 用途。[设置与操作](RECEIVER_UI.md) · [正式验收](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/final.json)

正式接收器 PID 2804 以默认设置启动。两部手机在空白窗口实测了四个方向、四次抬手回中，以及向左时按下和释放三星 A。小米普通触控板随后移动 404 像素并完成一次普通左键单击。连续观察 64.2 秒，鼠标与手柄输出失败均为零，日常守护正常。首轮因光标位于验收窗外自动恢复过原版。第二轮完成后，试用和升级的临时任务均已注销。[双机实测](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/input-daily/input-smoke.json) · [首轮回退](C:/rightpad-artifacts/test-results/20261202-climb-daily-r1/restored.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/recovery/backup-20261202-231648-604/)

12 月 2 日 23:33 开启的不限时试用已结束。当时使用独立设置，两轮三星左手测试均为每 2 秒按一次、持续 30 秒。用户确认「测试通过」后要求升级。[试用记录](C:/rightpad-artifacts/test-results/20261202-climb-unlimited-r1/playing.json) · [试用结束记录](C:/rightpad-artifacts/test-results/20261202-climb-unlimited-r1/promoted-to-daily.json)

**12 月 2 日 23:20，四向攀爬试用已结束，驾驶日常版已恢复。** 试用前保存的普通层 M 是「单键绑定／未绑定」，三星整屏为 Xbox B，双击切 FN。恢复后小米实测移动 404 像素并完成一次普通单击。23:21 核对时日常守护正常，本轮临时任务已注销，正式设置和小米布局均与试用前一致。[恢复记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/restored.json)

12 月 2 日另做了 **M 四向攀爬临时试用**。23:18:57 开启双机空白测试窗，原定 23:26:57（北京时间）到期，关闭或离开窗口也会提前恢复。启动后的小米原 M 区向四方轻拨均输出单轴满幅，三星新按下时 Xbox A 与向左同时成立。原本按住的三星 B 在 M 接管时被释放，小米抬手回中，普通触控板实测移动 406 像素并完成一次左键单击。试用设置独立，日常设置另存于恢复包。复核结束状态时看同目录的 `restored.json`。候选的 Windows 回归为 904/904。[试用窗口记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/playing.json) · [双机输入记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/input-trial/input-smoke.json)

##### 驾驶模式已进入日常版

**12 月 1 日 23:54，Windows 接收器和两部手机已进入驾驶日常版。** 按用户选择，驾驶切换留空，小米普通层 M 发 Xbox X、B 发 Xbox B，三星整屏发 Xbox B，双击仍切 FN。日常版以原设置启动，正式设置和小米布局与升级前逐字节一致。小米触控板实测移动 406 像素并完成一次普通左键单击，两机的三个普通按键均收到按下和释放。独立检查完成后，本次升级和试驾的临时任务均已注销。[日常版验收](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/final.json) · [双机实测](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/input-daily/input-smoke.json)

23:34 的《赛博朋克 2077》试驾使用过临时键位，三星 W 管油门，小米 M 切驾驶。在该试驾版的空白窗口内，小米向右、向左分别读到 32767、−32768，两次抬手均回中，退出驾驶后鼠标恢复。23:53 已换回正式设置启动，原定 00:34 的试驾定时恢复已撤销。[试驾输入](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r2/input-trial/input-smoke.json) · [试驾结束记录](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r2/promoted-to-daily.json) · [首轮真实回滚](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r1/restored.json)

在按键类型选「驾驶模式切换」，可绑定三星自定义、小米 M 单键／固定三区域，或左右环形菜单的任一槽位。用菜单进入后，重新打开菜单确认同一槽位即可恢复鼠标。驾驶独立于 FN，进出静默。左手继续控制油门，小米触控板以每次落指处为直行点，只取横向位移。默认输出共享 Xbox 左摇杆横轴，单侧 3 dp 以内回中、25 dp 满舵；也可选键盘 A/D。手指停住保持转向，抬手回中。配套的小米 APK 支持查询当前触点，接收器据此处理长弯和抬手包丢失。[设置与操作](RECEIVER_UI.md) · [输入协议](INPUT_PROTOCOL.md#driving-candidate-2026-12-01)

构建阶段 Windows 回归 **903/903 通过**，Android JVM 回归通过。两套 Android 发送代码与 Windows 模拟设备在 C-Z1 和 M-R1 均完成回环，覆盖左手 RT 持续按住、右手斜滑半舵、静止保持、反打、抬手、A/D 切换及鼠标恢复。[候选包](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/candidate/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/android-jvm.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/dual-phone-loopback.log)

##### 当前日常版与剩余验收

**FN 切层已上线，左手双击已保存为「FN 切层」。** 三星双击一次进入，再双击一次回到普通层。FN 层下，小米按 M 输出 LB，按 B 输出 RB，B 上滑／下滑输出十字键 ↑／↓。两层共用触控板的移动、单击和双击按住拖动。重启接收器或任一手机断连后从普通层开始。要换回环形菜单，在电脑「左手 → 双击用途」选「环形菜单」并保存。[日常版验收](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/final.json) · [双击设置页](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-r3/evidence/gravity-dock/left-fn.png)

**11 月 30 日 00:11，FN 青轴音效已更新到 Windows 日常版。** 三星双击成功进入 FN 时，电脑响一声 135 毫秒的高音。再次双击成功回到普通层时，响一声降低七个半音的 170 毫秒低音。两段录音均按原始幅度的 30% 播放。断连复位、普通按键和环形菜单静音。双机桌面实测中，Windows 默认音频输出与高、低音样本分别匹配一次，顺序正确。该版本的 Windows 回归 895/895 通过，C-Z1 和 M-R1 的双发送器回环均通过。游戏背景音里的辨识度待用户体验。[日常音频输出](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/fn-audio-output.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261129-fn-switch-sound-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261129-fn-switch-sound-r2/evidence/dual-phone-loopback.log)

本次桌面验收用三星双击切层，小米的 M、B 和 B 上滑／下滑均输出预期的手柄按下与释放。FN 中从原 X 区滑动，Windows 光标移动 406 像素，点按得到一次完整的鼠标左键，手柄保持中立。退出 FN 后实测普通层 M 输出 Xbox X、B 输出 Xbox B，松手均释放。本次 Steam 桌面配置的 RB 为空。11 月 29 日上一轮验收时，RB 曾设为切换按住鼠标左键。两轮按各自现场配置验证。[本次双机输入](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/input-daily/input-smoke.json) · [本次 Steam 桌面绑定](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/steam-desktop-rb.json) · [上次双机验收](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/final.json)

**右手日常版只保留 B、M 和触控板。** 11 月 29 日 19:04，Windows 接收器和两部手机曾一起更新到 `20261129-remove-right-x-r1`。B、M 保留原位置，原独立 X 区已并入普通触控板。小米前台实测通过。三星在后台完成安装，当时的手机输入实测使用小米。[小米实机画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-daily.png) · [日常版验收](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/final.json)

11 月 30 日验收 FN 音效时，普通层 M 使用「单键绑定」。 按住 M 输出 Xbox X，松手释放。「按住开火，滑动瞄准」可在接收器「右手」页选择。11 月 29 日启用 FN 时保存了「左手 → 双击用途」。本次音效升级后，正式设置和小米布局均与升级前逐字节一致，两部手机沿用原有 APK。[设置与布局核对](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/final.json)

00:11 核对时，日常接收器 PID 为 **8152**，日常守护进程 PID 为 **7288**。小米已重连，连续观察 61.4 秒，鼠标和手柄输出失败均为零。两项临时保护任务已注销。验收后三星回到原应用任务并恢复息屏，小米继续控制桌面。[日常运行记录](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/committed.json) · [三星收尾](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/samsung-restored.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/recovery/backup-20261130-000256-354/)

日常版总览主图采用用户选定的 C-Z1「分翼」，两个引擎后各有一道蓝金光环。左上小屏展示俯视、侧视和后视线稿，船坞背景的型号与说明已移除。[日常总览实图](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png)

- **日常操作。** 接收器打开「引力船坞」总览，关闭主窗口会收至托盘。托盘 **Exit** 默认「取消」，「诊断 → 停止接收器」默认「继续运行」，意外退出可由守护进程恢复。总览在前台时按需读取两机电量，收至托盘、切到游戏或其他页面时停止请求。手机离线约 2.5 秒后在绿色图标旁显示「—」。[接收器界面与行为](RECEIVER_UI.md)
- **两手配置。** 三星 Android 12 的「泊位灯」显示「已连接电脑」「当前按键 B」，顶栏显示本机电量和红色退出键。小米右手主屏有「切换左手」。左手当前使用 **B**，双击间隔 **300 毫秒**，双击切换 FN。另选环形菜单时，已保存的选槽方式是系统光标，上方是 **Esc**。右手在最近验收时使用 **C-Z1、250 Hz**。[三星实机画面](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/samsung-connected.png) · [统一接收器与按键行为](#历史记录-24-统一接收器与新版左手方案)
- **切换 MOVE。** 在电脑「左手」页选择 MOVE，保存后用共享 Xbox 360 左摇杆输出。也可以在同页先选「键盘 WASD（八方向）」再保存。MOVE 原地单击停车，连续两次原地点按会执行已保存的双击用途。菜单选槽也可手动改为「相对位移」，保存后下次打开生效。《毁灭战士：黑暗时代》已在该模式下验证锁光标时能选中 Esc。[三星 MOVE 画面](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/samsung-move.png) · [桌面与游戏对照](#11-月-26-日联测和升级记录)
- **源码基线。** 11 月 29 日 FN 日常版的源码交付包含右手 M 开火跟瞄、移除右手独立 X 键和左手双击 FN，也包含此前上线的接收器意外退出恢复、退出与停止确认、三星当前按键提示、双机连接与电量显示及总览主图。[Git 与项目备份](#历史记录-82-git-与项目备份)
- **待实测。** 新 M 在第一／第三人称射击游戏里同时前进、开火和跟瞄的手感待用户确认。仍需验证 Steam Input 重启后能否加载共享手柄布局、《地平线：西之绝境》里共享摇杆持续前进时能否跳跃落地并转视角，以及新版八方向 WASD 在《瑞奇与叮当：时空跳转》和《地平线：西之绝境》中的表现。已有 W 扫描码对照的具体组合见第 2.4 节。[游戏验收记录](#历史记录-24-统一接收器与新版左手方案)

#### 11 月 26 至 27 日的历史记录

##### 11 月 27 日引力船坞界面定版

用户选定「引力船坞」和 0.8 的设置区留白。后续接收器界面开发沿用此设计，聊天中的 HTML 预览也只保留这一套。总览、左手、右手、运动、布局和诊断是六个一级入口。左手在同页调整 MOVE 输出、双击间隔及六向槽位。右手点按、B/X 与 Mode 在同页编辑。布局在主窗口可直接试用，也可把同一份草稿展开到大窗口。接收器启停和随 Windows 启动的开关在「诊断」。[接收器界面约定](RECEIVER_UI.md)

总览采用用户定稿的闭舱「分翼」星际战机。左上识别屏展示主图中这架战机的三个视角，左侧为俯视，右上为侧视，右下为后视。窗口变窄时，主图、识别屏和标题一起等比缩放。聊天中唯一保留的六页交互预览也使用这张定稿；此前的飞船与座舱选型页已经移除。[日常接收器总览实图](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/evidence/overview-live.png) · [定稿原图](C:/rightpad-artifacts/test-results/20261127-dock-split-three-views-r1/evidence/ships/分翼-三视图小屏.png)

877 项 Windows 回归通过。六页均已离屏渲染，验证了切页保留草稿、从总览保存、右手切换用途及离开布局页暂停轮询。C-Z1 和 M-R1 均通过双发送器回环。15:37 日常 PID 12352 仍持有 UDP 50000/50001，小米为 Connected，鼠标和手柄输出失败各 0。正式 DLL、设置文件与本轮开始时哈希相同。[候选目录](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/candidate/Release/) · [界面截图](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/gravity-dock/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/shared-phone-loopback.log) · [日常版核对](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/daily-postcheck.json)

11 月 27 日 15:58（北京时间），用户在桌面试用「引力船坞」并确认选用。试用进程 PID 12328 使用独立设置副本，小米完成移动和普通单击。原定 16:10:55 回退的任务提前退出，接收器持续正常运行。正式切换前已重新建立独立恢复保护，部署结果见第 8 节。[试用窗口](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r2/trial-ready.json) · [试用输入](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r2/before-handoff/input-smoke.json) · [首次试用回退后的输入实测](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r1/after-restore/input-smoke.json) · [正式部署](#2026-11-27-日常版复核)

##### 11 月 26 日联测和升级记录

- **23:49 左手环形菜单手动切换已升级为日常版。** 用户沿用此前《毁灭战士：黑暗时代》的通过结果并明确授权升级。正式 Receiver 采用桌面试用通过的 `20261126-left-ring-navigation-r1`，PID **21564**，在交互桌面通过独立恢复任务监测 **60.9 秒／30 次**后放行。Windows 空白窗口收到小米光标位移和一组普通左键，三星 MOVE 按下时显示提示，松手后关闭，静止按压期间共享手柄保持中立。Windows 检测到一只 Xbox 360。正式设置逐字节一致，保留 **MOVE／150 毫秒／上方 Esc**，旧设置默认「系统光标」。启动项、两部手机 APK 和小米布局均核对一致。前两次分别因验收触控被取消和放行脚本误判而自动回退，之后用触控空闲判定和同一 PID 的输入记录完成升级。临时恢复任务均已注销。[正式核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/recovery/backup-20261126-234737-883/)

- **23:41 左手环形菜单两档候选完成桌面试用，已恢复日常版。** 同一个候选 Receiver PID **11344** 先打开「系统光标」约 **20.150 秒**，再通过「左手」页选择「相对位移」并点击 Save，读到候选设置落盘后重新开菜单约 **20.141 秒**。两轮通过小米滑动覆盖六个方向，均未发出槽位动作或鼠标左键。用户看到系统光标档在滑动时短暂分开，停下后对齐。相对位移档停下后仍错位。前两次分别因提示脚本编码和开菜单前小米仍有位移而中止，均由保护任务恢复。第三次等待光标静止后完成两轮。日常 Receiver PID **29848** 已重新连接，正式 DLL、设置、启动项、两部 APK、小米布局均核对一致，临时恢复任务已注销。用户亲自确认小米可以移动和单击。[系统光标试用](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/round-0.json) · [保存记录](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/saved-relative.json) · [相对位移试用](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/round-1.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/postcheck.json)

- **左手环形菜单手动切换候选已通过隔离验证。** 用户试用只显示槽位高亮后选择手动切换。候选 `20261126-left-ring-navigation-r1` 在接收器「左手」页提供「环形菜单选槽方式」。默认「系统光标」，菜单箭头和高亮跟随 Windows 光标。「相对位移」用菜单箭头显示累计方向，适用于游戏锁住系统光标的情况。点 Save 后下次打开菜单生效，MOVE 和 A／B／X／Y 共用设置。Windows **867 项通过**，包括保存时保持当前菜单的选槽方式、重新打开后双向切换和旧设置加载。C-Z1、M-R1 双发送器回环均通过。候选尚待真机试用，日常接收器 PID **33008** 继续运行，小米在线，正式 DLL 和设置哈希核对一致。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/evidence/left-ring-navigation-loopback.log)

- **23:28 完成左手环形菜单只显示槽位高亮的候选试用。** 用户选择统一相对位移并隐藏菜单自绘箭头。候选 `20261126-left-highlight-ring-r1` 通过 Windows **866 项**回归以及 C-Z1、M-R1 双发送器回环。正式路径在独立任务保护下临时加载候选 DLL，代按三星双击 MOVE 后计时 20 秒，让用户滑动观察高亮。菜单实际可见 **20.187 秒**，到点由三星路由关闭，槽位和鼠标左键输出均为零。日常接收器已恢复至 PID **33008**，原设置、启动项、两部 APK 和小米布局核对一致，小米已重连。候选待用户反馈手感。[试用记录](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-feel-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-feel-r1/postcheck.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-r1/evidence/windows-tests.log)

- **23:19 左手相对位移环形菜单完成又一轮 20 秒手感试用。** 日常启动路径在独立任务保护下临时加载 `20261126-left-relative-ring-r1`。Codex 代三星双击 MOVE，菜单出现后让用户滑动。计时 **20.007 秒**发起左手路由关闭，菜单实际可见 **20.167 秒**。日志覆盖六个方向，退出时槽位输出和鼠标左键均为零。日常 Receiver 恢复至 PID **11300**，原设置、启动项、两部 APK 和小米布局均核对一致。小米重连后已观察到桌面光标移动，独立任务已注销。前一次修正版也按时关闭，菜单可见 **20.189 秒**。用户手感意见待反馈。[本轮试用](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r3/result.json) · [本轮恢复](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r3/postcheck.json) · [上一轮试用](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r2/result.json)

- **23:11《毁灭战士：黑暗时代》候选版相对位移选槽联测通过。** 在独立恢复任务保护下用日常启动路径临时加载 `20261126-left-relative-ring-r1` 的 Receiver DLL。候选 PID **9936**。三星双击 MOVE 开菜单后，Windows 系统光标始终位于 `(1920,1080)`，小米滑动产生 57 条带位移的相对鼠标报告，接收器选中上方 Esc。小米单击退出时 Esc 仍选中，Windows 收到一组普通左键，Esc 和槽位动作输出为零。用户确认上方 Esc 高亮、退出关闭、游戏没有暂停。已恢复日常 Receiver PID **25520**，DLL、设置、两部手机 APK 和小米布局核对一致。空白复测窗未获得焦点，用户随后在聊天界面用小米亲自确认移动和单击。临时任务已注销。[游戏证据](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-doom-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-doom-r1/postcheck.json)

- **左手环形菜单相对位移候选已通过隔离验证。** 菜单以打开时的系统光标为圆心。打开以后，小米从新的位移起点累计选向，菜单箭头和高亮随之更新。每个已提交的鼠标计数对应 1 DIP，中性区半径为 12 DIP。Windows **866 项通过**，C-Z1 和 M-R1 双发送器本机回环均验证了系统光标固定时 MOVE 双击和面键双击仍可选槽、三星确认按住及松手、小米单击退出。滑动期间右手继续发送相对鼠标。日常接收器 PID **28972** 在线，候选待《毁灭战士：黑暗时代》复测。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/evidence/left-relative-ring-loopback.log)

- **23:06《毁灭战士：黑暗时代》正式版能开、能关左手环形菜单，槽位选向受系统光标限制。** 正式 Receiver PID **28972**，游戏全程前台。Codex 代按三星双击 MOVE，用户看到菜单。小米滑动时，用户看到视角转动，槽位未高亮。Windows 收到 520 条带位移的相对鼠标报告，716 次导航采样中，光标离开圆心最多 **2 像素**，中性区半径为 **24 像素**。用户在圆心用小米单击，菜单关闭。Windows 收到一组左键按下和松开，Esc 输出为零。正式设置核对一致，小米在线。[测试结论](C:/rightpad-artifacts/test-results/20261126-left-combined-doom-ring-r1/result.json) · [游戏输入采样](C:/rightpad-artifacts/test-results/20261126-left-combined-doom-ring-r1/samples.csv)

- **23:03《哈迪斯》正式版 X 和三星确认槽位通过。** 正式 Receiver PID **28972** 在同一进程中将左手用途临时保存为 X。用户确认 X 对应普通攻击。Windows 测得单击一组 X 按下与松开，按住持续 **890 毫秒**后释放。双击只输出第一下的 X，第二次接触按下时环形菜单已打开。用户确认第一次出招顺手。小米选中上方 **Esc** 后，三星确认关闭菜单。Raw Input 收到一组 Esc 按下和松开，鼠标左键为零，用户确认游戏正常暂停。结束后已恢复原来的 **MOVE** 用途，设置文件逐字节一致，小米在线。[X 联测结果](C:/rightpad-artifacts/test-results/20261126-left-face-hades-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-face-hades-r1/final.json)

- **22:53《哈迪斯》正式版 MOVE 停车、开菜单和退出全部通过。** 正式 Receiver 仍为 `20261126-left-combined-ring-r1`、PID **28972**。游戏全程前台，Codex 代按三星，用户用小米选向和单击。MOVE 松手后 105 次采样维持 `(-30429,-12158)`。单击后摇杆回中，随后 125 次采样保持中立，菜单保持关闭。双击打开环形菜单，小米将上方已绑定的 **Esc** 方向保持选中后单击。Windows Raw Input 收到一组鼠标左键按下和松开、零个 Esc 边沿。用户确认角色停下、菜单关闭、游戏未暂停。首轮提示窗在加载阶段失败，实际输入测试在 Windows PowerShell 重启提示窗后完成。试验结束时小米在线，Receiver 和本轮开始时的原设置均已核对。[测试结论](C:/rightpad-artifacts/test-results/20261126-left-combined-hades-r2/result.json) · [游戏输入采样](C:/rightpad-artifacts/test-results/20261126-left-combined-hades-r2/samples.csv)

- **19:42 左手 X／MOVE 共用环形菜单已升级为日常版。** 正式 Windows 包为通过双机联测的 `20261126-left-combined-ring-r1`，Receiver PID **28972**。独立恢复任务核对正式目录、候选和备份后切换，并完成 **62.8 秒／31 次**持续健康检查和放行。两部手机已重连。通过 ADB 实测三星 X 按下、保持和释放，以及小米光标移动和普通左键按下／松开。Windows 识别一只共享 Xbox 360。原设置文件、两部手机 APK、小米布局和登录启动项核对一致。新版从原设置读取 X 作为左手主用途，沿用原槽位和 **150 毫秒**双击间隔。临时保护任务已注销，升级前版本和设置备份保留。[正式核对](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/mouse-restored-fullscreen.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/backup-release/)

- **19:38 左手 X／MOVE 共用环形菜单双机桌面联测通过。** 两部实机由 ADB 操作，同一候选 Receiver 实例沿用 150 毫秒间隔。X 单击测得一次按下和释放，按住 780.8 毫秒后正常释放。X 双击只产生首触的一组 X 按下和释放，第二次按下开菜单。MOVE 锁定前进后原地点按从 `(0,32767)` 回中。重新锁定后双击，第一次松手停车，第二次松手开菜单。两种入口均在临时绑定 Xbox Y 的可见上方扇区内用小米单击退出。每次各收到一组普通左键按下和松开，槽位输出为零。正式 Receiver 已恢复至 PID **14636**，正式 DLL、设置、两部手机 APK、小米布局和登录启动项核对一致。小米移动、单击、双击拖动及松手释放复测通过，临时恢复任务已注销。[X 联测](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/x-result.json) · [MOVE 联测](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/move-result.json) · [恢复记录](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/final.json) · [收尾核对](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/postcheck.json)

- **左手双击菜单已并入面键和 MOVE，候选版隔离验证通过。** 「左手」页可选 A、B、X、Y 或 MOVE，所有选项共用槽位和「左手双击间隔」。面键第一次按下立即输出，松手释放。第一次按住最多 300 毫秒且间隔合格时，第二次按下开菜单并接管该触摸。MOVE 第一次原地点按停车，第二次原地点按在松手时开菜单。旧独立菜单设置继续使用已保存的面键、槽位和大小。小米单击退出沿用普通左键。Windows **865 项通过**，双发送器在 C-Z1、M-R1 回环均通过。当时日常接收器为 PID **22640**，小米连接正常。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/evidence/left-combined-ring-loopback.log)

- **19:23 左手环形菜单单击退出的候选版双机桌面联测通过。** 两部实机由 ADB 操作，使用同一 Windows 候选 `20261126-left-ring-click-dismiss-r2`。独立入口点按三星一次，MOVE 入口沿用日常版 150 毫秒的双击设置。两次通过轮均用小米滑到临时绑定 Xbox X 的可见上方扇区，再单击一次。窗口各收到一组左键按下／松开，环形菜单关闭，接收器没有槽位输出，XInput 分别 113、114 次采样保持中立。首轮选向越过可见外沿，第二轮独立入口的短距微调被当成单击。独立入口改用较长滑动后复测通过。正式 Receiver 已恢复至 PID **22640**，正式 DLL、联测前设置、两部 APK 和小米布局核对一致。小米移动、单击、双击拖动和松手释放复测通过，三轮临时恢复任务均已注销。候选待用户决定是否升级。[独立入口](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r3/standalone-result.json) · [MOVE 入口](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r2/move-result.json) · [日常恢复](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r3/final.json)

- **左手环形菜单的右手单击退出已通过隔离验证。** 独立菜单和 MOVE 双击打开的菜单都支持小米触控板单击退出。光标可停在任意位置，接收器关闭菜单并照常发送一次鼠标左键。高亮槽位不执行。滑动仍用于选向，三星确认仍可按住和释放槽位动作。Windows **863 项通过**，两套 Android 发送器在 C-Z1 和 M-R1 本机回环中均通过。当时日常接收器为 PID **20708**，小米连接正常。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/evidence/left-ring-click-loopback.log)

- **19:10 MOVE 双击与间隔设置已升级为日常版。** 用户明确要求先升级。正式 Windows 包为 `20261126-move-ring-interval-r2`，新 Receiver PID **20708**。独立恢复任务核验本轮发布与备份后切换，已通过 **60.9 秒／30 次**持续健康检查。两部手机均已重连并沿用现有 APK，Windows 只识别一只 Xbox。三星的日常用途仍为 **X**，按住和释放已实测。小米的移动、单击、双击拖动及释放均已实测。正式设置和小米布局哈希一致，登录启动项指向正式 EXE，临时恢复任务已注销。「左手」页可选 MOVE、配置菜单槽位、调整 `MOVE 双击间隔`。当前间隔为 **150 毫秒**，可在 **50–1000 毫秒**间调整，点 Save 后运行中生效。候选期的 400 毫秒为试验值，手动手感待用户体验。[正式核对](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/final.json) · [双机输入](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/mouse-restored-fullscreen.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/backup-release/)

- **19:02 MOVE 双击间隔已通过候选版双机联测。** 在 Windows 候选接收器的「左手」页，将「MOVE 双击间隔」从 **150 改为 400 毫秒**并点击 Save。保存前的慢双击估计间隔约 **269 毫秒**，停车后没有打开菜单。保存后的第一组按同一脚本执行，估计间隔约 **281 毫秒**，第二次松手打开菜单。两次测量均为第一次回中至观察到第二次 DOWN 日志的近似间隔。候选 PID **32280** 的创建时间前后一致。400 毫秒是这轮的试验值。日常接收器已恢复为 PID **33672**，三星回到 **X**，正式 DLL、设置、两部手机 APK 和小米布局均核对一致。首次恢复检测的光标移出了小测试窗口，随后在全屏空白窗口补测小米移动、单击、双击拖动及松手释放，全部通过。临时恢复任务已注销。[保存前后对照](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-desktop-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-desktop-r1/final.json)

- **MOVE 双击间隔已在 Windows 候选版开放调整。** 接收器「左手」页的「MOVE 双击间隔」可直接输入或用加减按钮调整，范围 **50–1000 毫秒**，旧设置文件默认 **150 毫秒**。它量的是第一次松手到第二次按下的最长时间。点 Save 后，接收器用新值判定下一组双击。保存会清除未完成的双击，当前菜单和已按住的动作可以正常结束。「Tap」页的右手间隔是独立设置。Windows **861 项通过**，已用固定时序验证保存前后、间隔边界、菜单持键和写入失败，本机双发送器回环在 C-Z1 和 M-R1 均通过。日常接收器 PID **22372** 继续运行。[候选目录](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/evidence/move-ring-loopback.log)

- **18:49 MOVE 双击开菜单双机桌面复测通过。** 用户授权 Codex 通过 ADB 代操作两部手机。单击使锁定的左摇杆回中。首轮双击的接触间隔估计约 157 毫秒，超过候选的 150 毫秒，菜单未开。去掉脚本额外等待后，使用同一候选复测，Windows 先读到回中，约 39 毫秒后收到第二次按下日志，第二次松手才出现环形菜单。小米选中上方 X，三星确认后 Windows 连续 90 次读到 X，松手释放。另一轮在第二次按住时用小米选向，松手后连续 83 次读到左推 `(-32768, 0)`，菜单未开。两轮均已恢复日常版，当前 Receiver PID **22372**，三星回到 **X**，正式 DLL、设置、手机 APK 和小米布局核对一致，小米移动、单击和双击拖动复测通过。两轮临时恢复任务已注销。150 毫秒的手动手感待用户体验。[首轮时序](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r1/samples.csv) · [通过轮记录](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r2/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r2/final.json)

- **MOVE 双击打开左手环形菜单已完成隔离验证。** 在 MOVE 锁定行走时，第一次原地点按在松手时立即停车。每次按住最多 300 毫秒、第一次松手到第二次按下最多 150 毫秒、两次均未选出方向时，第二次松手打开同一套左手菜单。「左手」页选 MOVE 就能配置共用槽位。再次按三星确认时沿用左手菜单的按住和松手释放。选出方向、丢失接触、断连或切换用途会中断双击。Windows **860 项通过**，Android 主机测试通过。两套实际发送器在 C-Z1 与 M-R1 本机回环中均完成锁定、双击停车并开菜单、右手选槽、左手输出 X 和松手释放，右手 B 在整个过程中保持。候选沿用现有 APK，日常接收器 PID **31412** 和正式设置已只读核对。下一步按用户安排做双机桌面联测。[候选目录](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/evidence/move-ring-loopback.log)

- **18:39 左手独立环形菜单双机桌面联测通过。** 用户授权由 Codex 通过 ADB 操作两部手机。在空白测试窗口内，三星点按开菜单、小米上滑选中绑定 Xbox X 的上方槽位、三星确认后关闭并产生一组 X 按下和释放，Windows 测得约 113 ms 按下。小米在左手菜单内点按无鼠标单击。三星长按期间可移光标，双手同时按 X 后，三星先松手的 85 次采样均为 X，直到小米松手才回中。中心确认无按键输出，左右手菜单互斥也通过。三星持键时退出 App，从发起 ADB 退出命令到采到释放约 386 ms。全程 Windows 识别到一只 Xbox。已恢复正式接收器 PID **31412** 和三星的 **X** 用途，正式 DLL、设置、两部手机 APK 和小米布局均与试验前一致，小米移动、单击和双击拖动已复测，临时恢复任务已注销。[输入记录](C:/rightpad-artifacts/test-results/20261126-left-ring-desktop-r1/result.json) · [收尾核对](C:/rightpad-artifacts/test-results/20261126-left-ring-desktop-r1/final.json)

- **左手独立「环形菜单」已完成首轮开发和隔离验证。** Windows 候选版的「左手」页提供第六种用途。点三星打开六扇区菜单，小米移动系统光标选方向，再按三星确认并关闭。轻点产生一组按下与释放，按住则持续到三星抬手。中心和空槽用于直接关闭。左手槽位、大小可独立保存，左右手菜单同时只开一个。Windows **855 项回归全过**，Android 主机测试通过。两套实际发送代码在 C-Z1、M-R1 两种模式下均通过本机回环，验证了右手点按不误触、双手共持 X、取消左手后右手 B 继续保持，以及菜单关闭后的右手单击。此版按实际系统光标选槽，游戏把光标固定在中心时会停在中性区。候选沿用两部手机的日常 APK。正式接收器 PID 24128 继续运行，设置哈希与本轮开始时一致，三星的正式用途仍为 X，小米连接正常。下一步按用户安排做双机桌面联测；MOVE 连续两次原地点按开菜单留待下一轮开发。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/windows-tests.log) · [Android 主机测试](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/android-jvm.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/left-ring-loopback.log)

- **18:05《哈迪斯》日常版 MOVE 双机实测通过。** 用户选择右上，确认角色向右上起步，松开三星后继续走，小米左右滑动和冲刺结束后仍继续走，再点三星停车。约 10 秒锁定期共 630 次 XInput 采样均为 (29949, 13295)，停车后回中。前两次倒计时沿用了只接受以向上为主的判定，提前结束；完整轮次允许任意非零方向，由用户确认画面与所选方向一致。全程使用正式接收器及日常 APK。测试后左手已保存为 X，设置文件哈希与测试前一致，小米移动、单击和双击拖动已复测。[完整轮次采样](C:/rightpad-artifacts/test-results/20261126-daily-hades-r1/game-180429/axes.csv) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-daily-hades-r1/mouse-restored.txt)

- **11 月 26 日，相对位移 MOVE 已升级为日常版。** 正式 Receiver 使用两款游戏通过的 `20261126-move-relative-r1`，三星 Android 12 和小米使用同一 `20261126-left-route-fix-r1` APK，仍分别选左手和右手。当前左手为 **X**；在正式接收器「左手」页选 A／B／X／Y／MOVE 并点 Save 即可切换。升级后正式环境 X → MOVE → X 实测通过，只有一只 Xbox；MOVE 前推锁定后，小米移鼠标及按 X 的 142 次采样全部保持前推，重新选向后锁定左移，点按回中。小米桌面移动、单击、双击拖动复测通过。原设置逐项核对，新增 `leftMoveEnabled=false`；小米布局哈希一致。原登录项指向升级后的正式 EXE，本轮未重启 Windows。[升级确认](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/committed.json) · [正式 MOVE 验证](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/axes-175907/result.json) · [右手实测](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/mouse-daily.txt) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/backup/)

- **17:53《毁灭战士：黑暗时代》相对位移 MOVE 双机验证通过。** 用户确认已打开游戏的左摇杆选项，沿用此前相同的候选版本、动作和分工。用户确认这轮人物起步、转视角时继续走、跳跃落地后继续走，点按三星后停车。三星松开后的约 10 秒，Windows 630 次 XInput 采样均为 (−7163, 31975)，停车后回到 (0, 0)。两部手机和接收器已恢复日常面键版，三星为 X，小米移动、单击和双击拖动复测通过。[本轮游戏采样](C:/rightpad-artifacts/test-results/20261126-move-doom-r2/game-175307/axes.csv) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-doom-r2/mouse-restored.txt)

- **17:44《毁灭战士：黑暗时代》MOVE 游戏验证未通过，停在人物起步。** 用户看到摇杆，上滑小米后摇杆移动、视角抬头，人物没有向前走。三星松开后的约 10 秒，Windows 端 626 次 XInput 采样均为 (0, 32767)，点按后回到 (0, 0)。游戏是否接纳左摇杆、该游戏的实际 Steam Input 映射及鼠标与手柄混用的影响尚待区分。下轮可对照单独前推同一只 Xbox 左摇杆、随后叠加右手鼠标位移时的游戏表现。两部手机和正式接收器已恢复日常面键版，小米移动、单击和拖动复测通过。[本轮轴值](C:/rightpad-artifacts/test-results/20261126-move-doom-r1/game-174329/axes.csv) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-move-doom-r1/mouse-restored.txt)

- **17:30《赛博朋克 2077》相对位移 MOVE 双机实测通过。** 用户确认这一轮蓝色指示点随小米上滑、人物起步，松开三星后转视角和跳跃落地均继续前进，点按三星后停车。选向阶段的 323 次采样中，系统光标始终在 (960, 540)；三星松开后的 10 秒里，静止、转视角、跳跃三个阶段共 620 次采样，左摇杆始终为 (2997, 32630)，停车后回到 (0, 0)。通过组合为 Receiver `20261126-move-relative-r1` 和 APK `20261126-left-route-fix-r1`。两机和接收器已恢复日常面键版，三星为 X，小米移动、单击和拖动复测通过。[本轮游戏采样](C:/rightpad-artifacts/test-results/20261126-move-relative-2077-r1/game-173021/axes.csv) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-relative-2077-r1/mouse-restored.txt)

- **固定光标时的 MOVE 选向已通过隔离验证，待游戏复测。** 本轮候选接收器在三星按下时用 Windows 光标定位提示中心，同时记下右手已输出的相对鼠标位移总量。按住期间和松开时，两轴相对按下时的变化决定提示点位置和左摇杆方向。双发送器回环将模拟光标固定在 (960, 540)，使用实际 Android 发送器、候选接收器及模拟鼠标和 Xbox。C-Z1 和 M-R1 都测得上滑时左摇杆为 (0, 32767)，松手后右手横滑、按键和松键时持续向前，原地点按及取消均回中。Windows 848 项回归及 Android 主机测试通过。日常设备继续使用面键版；下轮游戏验证组合为 Windows 候选 `20261126-move-relative-r1` 和已有修复 APK `20261126-left-route-fix-r1`。[双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-relative-r1/evidence/relative-loopback.log) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-relative-r1/evidence/windows-tests.log)

- **17:16《赛博朋克 2077》修复版 MOVE 复测停在选向。** 三星冷启动的首次按住已被接收器接受。用户确认看到了摇杆、已在小米上滑，人物没走。小米的一次上滑期间接收器的累计鼠标 Y 输出从 41 变到 −151，但选向阶段的 319 次 Windows 采样中，系统光标始终在同一位置，Xbox 左摇杆也始终为 (0, 0)。当前 MOVE 通过系统光标相对按下点的位置选向；本轮没有形成前进方向。跳跃、落地和停车留待选向通过后再验。下一步建议在隔离环境用固定系统光标复现，验证通过右手相对位移选向。两部手机和接收器已恢复日常面键版，小米移动、单击和双击拖动复测通过。[游戏轴值和光标采样](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/game-171614/axes.csv) · [接收器记录](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/log-trial/receiver.log) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/mouse-restored.txt)

- **17:13 左手 MOVE 冷启动故障已定位并修复，双机桌面复测通过。** 修复前，三星 Android 12 上两个独立 App 进程生成了相同的左手会话编号 `7D81A16796E0D138`。接收器按旧会话丢弃了三星新发的按下报文，切到 X、再保存 MOVE 都无法恢复。左手发送器现用 `SecureRandom` 为每条新连接生成 64 位会话编号，保留原报文和过期输入处理。修复后，接收器直接读取已保存的 MOVE、三星退出并冷启动 App、同一接收器保存 X 再切回 MOVE 三种情形均通过。两次 App 启动的首次按住都在光标处显示摇杆；三轮都实测了向前锁定、小米移鼠标和按 X 时继续锁定、换向及点按停车。候选 APK 为 `20261126-left-route-fix-r1`，候选 Receiver 为 `20261126-move-startup-diag-r1`。两部手机和接收器均已恢复日常面键版，三星 X 及小米移动、单击、拖动复测通过。下一项按用户安排，用修复版重做《赛博朋克 2077》游戏验证。[首次按住](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/axes-171016/result.json) · [三星重启后的会话编号](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/samsung-route-ids.txt) · [切回 MOVE](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/axes-171158/result.json) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/mouse-restored.txt)

- **16:55《赛博朋克 2077》MOVE 直接摇杆验证未通过。** 用户按提示上滑小米，未看到摇杆，人物未前进。三星 5 秒按住阶段的 320 次 XInput 采样均为 (0, 0)，Windows 光标采样始终为 (960, 540)，未观察到 MOVE 提示窗口。两机均发现同一接收器，三星代按坐标在左手按钮内；右手触控采样有增长，游戏阶段收到 A、B。随后在同一进程、同一配置的桌面空白窗口对照，三星按住也未出现提示。尚需定位左手 DOWN 是否到达并进入 MOVE，以及提示是否创建；本轮无法验收锁定、跳跃和停车。两机及接收器已恢复日常面键版，小米移动、单击和拖动已复测。[游戏轴值](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/game-165511/axes.csv) · [桌面对照](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/axes-165640/result.json) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/mouse-restored.txt)

- **16:50 左手 MOVE 真机桌面联测通过。** 两部手机使用同一候选 APK，正式 Windows 桌面只读采到一只 Xbox。三星按下时光标位于 (3523, 1613)，提示中心位于 (3522.62, 1612.62)。松手向前锁定后，小米移动和按 X 期间的 145 次采样均保持左摇杆 (0, 32767)。重新选向后锁定 (-32768, 0)，原地点按回中；再次锁定后三星退出也回中，小米独立移动、单击和拖动通过。试用后两部手机和接收器均已恢复日常面键版，三星为 X，小米布局及正式设置哈希与试用前一致。下一项是按用户安排用 MOVE 直接输出左摇杆做游戏验证。[轴值与提示中心](C:/rightpad-artifacts/test-results/20261126-move-desktop-r1/axes-164834/result.json) · [日常状态](C:/rightpad-artifacts/test-results/20261126-move-desktop-r1/final.json)

- **左手 MOVE 候选已通过隔离验证。** 新版以左手按下时的 Windows 光标为中心显示摇杆，右手选向，正常抬手锁定，再次按住可转向，原地点按停车。Windows 848 项回归、Android 主机测试和双发送器回环均通过。候选接收器和 APK 见任务 `20261126-left-move-r2`；本轮覆盖隔离验证。当前日常版本仍为下方 16:24 部署的面键版。MOVE 本轮输出共享 Xbox 左摇杆，左手环形菜单留待后续。[Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-move-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-move-r2/evidence/shared-phone-loopback.log)

- **16:29《赛博朋克 2077》正式版双机联测通过。** 按本轮的 Steam Input 布局，三星整屏 X 用于前进，小米负责转视角和跳跃。用户确认四项全部通过：按住 X 后人物前进，转视角时继续走，跳跃落地后继续走，松开 X 后停下。Windows 在同一只 Xbox 360 上测得 X 连续按住 9.983 秒，期间收到 B 和 A，X 持续按下。下一项计划是新版左手 MOVE 的选向、锁定和停车。[本轮输入记录](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/evidence/cyberpunk-162857/events.txt)
- **16:24 正式部署。** 三星 Android 12 选左手，小米 14 选右手，两机使用同一 APK，已自动连上同一个正式 Receiver，共用一只 Xbox 360。左手整屏面键当前为 **X**，可在 Receiver 的「左手」页选择 A／B／X／Y 后点 Save。右手相对鼠标、单击、双击拖动已通过正式版本桌面复测。原登录项指向此次已更新的 EXE；本轮未重启 Windows。原设置已核对，新增三星专用以太网 UDP 50001 发现规则。安卓 12 支持保留至用户换机。新版左手 MOVE 和环形菜单待开发。[正式运行记录](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/evidence/daily-final.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/recovery/backup-20261126-162019-714/)

##### 13:14 及此前的方案与试验记录

- **倒计时实验可随时调整。** 每轮按用户最新要求安排时长、动作、顺序、分工和观察项目。[第 3.3 节](#历史记录-33-桌面倒计时游戏对照)保留了《地平线》MOVE 对照的操作示例。
- **已定方案。** 在 `C:\rightpad` 内开发同一个 Android App 和 Windows Receiver。两部手机各选左手或右手，同时操作同一台电脑。Receiver 将两手的按键和摇杆状态合并到同一只 `libvirtualhid` Xbox 360，右手另行输出相对鼠标，Steam Input 保持开启。左手整屏单键，四个面键、MOVE 和环形菜单共六种用途在 Receiver 切换；两个环形菜单同一时间只开一个。`C:\leftpad` 仅用于参考功能和操作行为。新版左手功能按 `C:\rightpad` 的架构独立实现，禁止照搬旧实现或直接复制粘贴旧项目代码。[完整方案](#历史记录-24-统一接收器与新版左手方案) · [本地路径与仓库](#5-主要路径与运行依赖)
- **最近一次现场状态。** 11 月 26 日 13:14 的《地平线：西之绝境》MOVE 测试结束后，左手机已重新连上旧 LeftPad 接收器（PcDs4Server，PID 20352，键盘模式，手机选回 MOVE），右手运行正式 Rightpad.Receiver（PID 20176）。00:13 记录的 PID 7464 属于较早的共享手柄试验。下次接手先只读核对实际进程和连接，保留试验目录和恢复资料。[共享手柄试验计划与恢复身份](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/plan.json)
- **《地平线：西之绝境》MOVE 扫描码对照。** 两轮均用左手 MOVE 锁定 W 扫描码、右手 rightpad 转视角，Steam Input 开启。13:10 右手按钮绑定游戏动作“跳跃／抓钩”，人物能跳起，落地后停步；移动鼠标未打断前进。13:14 仅把同一按钮改绑键盘空格，用户确认落地后继续前进，移动鼠标也未打断。Windows 在 13:14:27.081 和 13:14:27.112 分别采到空格按下和松开，两次 W 均为按下，直到单击 MOVE 停车才释放。[W 与空格采样](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/key-states.log)
- **《瑞奇与叮当：时空跳转》键盘对照。** 游戏内前进绑定 W，右手 B 经 Steam 映射 W 可以前进。旧左手键盘模式下，MOVE 显示摇杆但人物未前进，普通 × 直接发送虚拟键 W 并按住约 3 秒也未前进。12:57 用同一左手机的普通 × 改发 W 扫描码（0x11），从 12:57:08.531 按到 12:57:11.533，用户确认人物移动。[普通 × 测试日志](C:/Users/zhq/AppData/Local/Temp/LeftPadWScan-1a59471c72704b0c9b44906f182c104b/trace.log)
- **MOVE 键盘模式已在该游戏通过。** 13:02，左手机按住 MOVE 约 5 秒，右手向上选向，松开 MOVE 后接收器锁定方向并持续按住 W 扫描码（0x11）。用户确认松手后人物持续前进，右手跳跃落地后继续走，移动鼠标也能继续走。约 10 秒后单击 MOVE，日志记录 W 释放，用户确认人物停下。该轮使用临时扫描码输出，正式统一接收器仍待开发。[MOVE 测试日志](C:/Users/zhq/AppData/Local/Temp/LeftPadMoveScan-1795669270409/trace.log)
- **已经验证。** 《哈迪斯》用 MOVE 选向，松手后持续行走，右手动作生效，移动鼠标可继续走，点 MOVE 停车。《赛博朋克 2077》用左手机 × 输出共享 Xbox X，经该游戏的 Steam 布局映射为左摇杆前推；用户确认前进中能跳跃，落地后继续走，滑动转视角也能持续前进。[2077 原始采样](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/2077-cross.csv)
- **开发进度。** 当前试验沿用旧左手机 App，验证了共享接收器上的 MOVE 和 ×；正式统一 App 的角色切换、完整左手功能和 Receiver 两页设置仍待实现。共享手柄的 Steam 布局保存及重启后加载、《地平线：西之绝境》在共享模式下的表现也待验。下一步由用户指定。[当前试验版源码](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/src)

> **开发期间的操作条件**　右手 rightpad 是用户控制这台电脑的唯一方式。开发中可以暂时断开连接，结束前必须恢复到用户能继续用右手操作电脑的状态。若中断输入，恢复过程须能在用户无法操作电脑时完成。[控制恢复](#43-运行实例与控制恢复)

> **开发目标**　左右手各用一部手机，在同一局域网同时操作同一台 Windows 电脑。左手只能单指单击、双击和原地按住，右手在另一部竖屏手机上单指操作。新版将在 rightpad 中重写 LeftPad，两部手机使用同一个 App，连接同一个 Receiver，左右手的手柄输入合并到同一只 `libvirtualhid` Xbox 360，右手另行输出相对鼠标。[操作方式](#21-实际操作方式) · [统一接收器与新版左手方案](#历史记录-24-统一接收器与新版左手方案)

> **协作范围**　交接文档提供背景，具体行动按用户当轮要求。历史授权仅适用于对应任务。用户说“写提示词”时交付可复制提示词和执行建议。

- **11 月 24 日右手组合快照**　小米 14 原版 rightpad + 当时正式 `.NET 8` Receiver，实测 **Windows 重启后登录自启、C-Z1 默认 250 Hz、手机自动重连**。11 月 24 日 23:34 复核时在用 **500 Hz**，当时设置保存 **C-Z1／C12、Tau 20 ms、灵敏度 10／10**。r4 试用已收尾，候选归档留存。见[第 8 节](#8-当前正式版本与现场快照)。
- **保留 C-Z1 档位切换**　用户于 11 月 24 日明确要求保留 250／500 Hz 手动切换，等以后明确不再需要时再删除。当前默认启动为 250 Hz。隔离回放、画图 A/B/A、真人游戏 A/B 及后续高报点轨迹为对比依据，其他 Motion 优化仍暂停。见[实验结果](#2026-11-24-c-z1-实验结果与暂停决定)。
- **换机与手机决定**　Windows 安装器负责 Receiver、随包运行时和两条防火墙规则。兼容 Virtual HID 驱动、Broker 和机器许可由用户提前准备。**Android 正式 APK 暂缓，用户不需要布局备份或导入功能，换新手机可从默认布局开始。** [安装说明](WINDOWS_INSTALLER.md) · [第 12 节](#12-迁移讨论换电脑重装-windows换手机)
- **源码与备份**　11 月 25 日的源码交付汇总 11 月 6 日及 11 月 8 日的 Receiver 修复、Windows 安装器、.NET 10 迁移、C-Z1 档位切换及双手机操作条件。具体提交以 `main` 上的 Git 历史为准。两轮安装器构建快照和 11 月 5 日项目备份见[第 8.2 节](#历史记录-82-git-与项目备份)。

下方按日期保留历史交付事实。实际操作前重新核对现场 PID、文件和设置。

#### 2026-11-24 C-Z1 实验结果与暂停决定

用户希望单指在竖屏小范围内操作时，各速度下的相对鼠标移动都更连续、平滑、均匀、稳定，镜头接近摇杆运镜的视觉连贯性。自然斜向往返即可取样，沿每趟自身方向分析，无需刻意画水平线。使用现有小米 14。真实画图和游戏操作由用户完成，H1 由用户亲自点击 **Diagnostics → Freeze Hitch Trace** 保存。

##### 250 Hz 与 500 Hz

- **当前使用方式**　在 **Motion → C-Z1 模式参数**点击 **250 Hz** 或 **500 Hz**。点击即请求切换，当前接触、待播释放和滑行结束后生效，无需 Save。所选档位仅对当前进程有效，重开默认 250 Hz。
- **隔离回放**　第一轮将 C-Z1 的 MotionClock 机会与积分步长从 4 ms 改为 2 ms，保留 C12 和参数。第二轮隔离候选让输入目标至少连续约 4 ms 未变时才允许低速吸附，用于控制缩短步长后慢移中过早归零的副作用。第二轮复核覆盖 16 个相同输入用例，各自重复导出 33 份文件一致。真人 A/B 使用第二轮 500 Hz 候选。两轮候选均保存在实验目录。[首轮验证](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261123-c500-offline-r1/verification.json) · [三路离线对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261123-c500-offline-r2/three-way.json)
- **画图 A/B/A**　250／500／250 Hz 的自然斜划中，B 的普通速度 6.94 ms 窗位移波动较低，16／32 ms 窗结果落在两次 A 之间。无合格的极慢配对，快速只有一组，自然手势之间也存在差异。[画图对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-paint-ab-r1/paint-comparison.csv)
- **真人游戏 A/B**　500 Hz 在部分短窗指标上较好。微调只有两组配对、普通扫视七组、快速无合格配对；H1 测到的是 Receiver 输出，实际游戏逐帧镜头变化未测。用户对普通扫视、快速短划后的停点和反向均反馈 **“暂时分不出来”**。当前实测不足以支持日常切换到 500 Hz。[游戏对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-game-ab-r1/game-comparison.csv)
- **此前两轮 A/B 的恢复**　两次 A/B 均恢复仓库原版和原设置，手机重连。用户确认移动、单击、双击拖动和抬手释放正常。每轮两条获授权的临时 UDP 50001 规则均已清理，临时保护任务已注销。[画图恢复](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-paint-ab-r1/postcheck.json) · [游戏恢复](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-game-ab-r1/postcheck.json)

##### 小米 14 原始触点与 250 Hz H1

13:21:12 +08:00 冻结的 H1 中，最长一段按住往返约 **15.405 秒**，手机内核与 Receiver 的 **1,831 个样本时间戳逐一匹配**。MOVE 间隔中位数 **4.227 ms**。样本晚于各自播放时刻 **0**，MotionClock **3,854** 次输出机会、漏拍 **0**，原生提交 **2,405** 次、失败 **0**、耗时 P99 **0.207 ms**。这些数据描述当次采样和 Receiver 路径，不能推算触控 IC 扫描率、绝对单向延迟或游戏实际帧输出。[原始 H1 摘要](C:/rightpad/windows/test-results/hitch/20261124-052112-195-45c1e52f/summary.txt) · [对齐结果](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/alignment.json)

各趟只取中间 60%，按 32 ms 窗评估沿滑动方向的速度波动。极慢一趟的手机报点间隔有 **31／207** 超过 20 ms，普通五趟 **0／470**，快速一趟 **0／31**。原始轨迹到实际鼠标输出的波动分别为 **77.5% → 53.9%**、**32.6% → 20.9%**、**13.4% → 6.6%**。极慢档有一处手机报点相隔 **87.9 ms**，C12 可用轨迹约 **75.2 ms** 没有下一点覆盖。长间隔已出现在手机内核，未独立测量手指实际运动，无法区分短暂停手和微小位移未及时形成报点。[对齐图](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/touch-alignment.png)

**暂停时保留的讨论**　计数密度 A/B 尚未执行，可在未来按用户要求用较高 Receiver 增益配合较低游戏鼠标灵敏度，校准实际转角后验证。固定 C16／C20 只做过离线估算，极慢中段超过 20 ms 的重建空档从 C12 的 **15 处**估算降至 **10／7 处**，最长仍约 **71／67 ms**。本次交接时这些方向均已暂停。[重建空档数据](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/coverage-gaps.csv)

#### 2026-11-08 Virtual HID 开机创建失败：部署记录

**23:12 部署完成。** 用户明确确认后，`20261108-vhid-startup-deploy-r2` 使用新计划和独立 guard，复用同一保护工具的 r1 隔离验证。Guard PID 4376 完成真实预检并发出 ready，确认同一 nonce 的 armed 后才停止旧 PID 19856。新 Receiver PID 9408／RunId 1 于 23:09:14.965 启动，手机自然心跳重连。部署侧观察 62.528 秒／19 次，guard 再观察 62.087 秒／25 次后于 23:11:23.069 放行。Guard 与宿主自行退出，临时任务已注销，未触发回退。正式 8 个文件匹配候选，设置与备份逐字节一致。该轮验证了普通启动和连接健康，后续开机观察见第 8 节。[交付报告](VHID_STARTUP_RECOVERY_20261108.md)

**23:06 首次尝试的历史记录。** `20261108-vhid-startup-deploy-r1` 的模拟正常发布与控制进程丢失后的独立回退均通过。真实 guard 已 ready，自动审批在 Deploy 执行前要求明确授权正式切换。该轮在 armed 前结束 guard 并注销临时任务，旧正式实例保持运行。之后用户明确确认，才使用 r2 新计划执行部署。[首次尝试收尾记录](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r1/evidence/cancelled-before-arm.json)

用户报告开机自启 Error。11:14:59 Windows Kernel-PnP 219 记录 `ROOT\LIBVIRTUALHID\0000` 的 WUDFRd 初始化失败；11:15:31 Receiver PID19856／Run1 因鼠标驱动节点不存在拒绝 SendInput 回退，未监听 UDP。底层触发原因仍属推断。新增普通 Start 的精确错误有限重试：2秒间隔、120秒截止、额外尝试上限60，等待时无UDP监听，UI可取消，Stop加入create并销毁取消候选；其他错误和设置Restart保持原处理。正式原生桥接、设置、Android均未改。

隔离 Release 0 警告／0 错误，启动专项 21/21，完整 Windows fake／回环 829/829。首轮两项导出测试因写产品诊断路径被沙箱拒绝，改用测试临时目录后重跑通过。8 个候选文件和日志归档在 `C:\rightpad-artifacts\test-results\20261108-vhid-startup-retry-r2`。11 月 8 日 18:38 的部署前快照仍为旧 DLL `73C97D0D…`，PID 19856／RunId 2，当晚 23:09 已由上述正式部署替换。[完整回归](C:/rightpad-artifacts/test-results/20261108-vhid-startup-retry-r2/evidence/windows-tests.log)

#### 2026-11-04 高采样率实际链路时序检查

已完成本人真实单指采集及既有 HitchTrace 对齐分析，见 [实测报告](SAMPLING_TIMING_EXPERIMENT_20261104.md)。有效完整接触 24.196312 秒／4671 样本，MOVE 中位间隔 4.195 ms；内核重叠前 12.746960 秒的 2491 个报告全部按原始时间戳在 Receiver 精确匹配。非 DOWN 样本相对固定 M8 映射播放点迟到 0，最小余量 7.619 ms；原生提交 18471 次、失败 0，耗时 P99 0.163 ms。长报告间隔仍存在；47 个大于 20 ms 的 Tick 间隔全部与缺少后续样本覆盖重叠，不能直接称为线程卡顿。不能由未同步时钟推导绝对单向延迟，也未区分人手暂停／手机报告策略。没有改 Motion 参数或生产代码／部署。工具箱恢复原 OFF，正式 rightpad 前台连接，Receiver PID10716／Runtime1及文件／设置不变，guard 完整恢复核对后退出0、临时任务注销。任务产物 `C:\rightpad-artifacts\test-results\20261104-sampling-timing-r1`；前两次无输入或错过60秒快照窗口的记录保留排除，详见报告。

#### 2026-11-03 Receiver I/O 中止异常取证（历史）

**11 月 3 日取证轮次的后续决定**　用户当时停止该轮复现测试，之后准备换手机。取证版本与恢复包保留。11 月 6 日用户针对自动熄屏后断连重新要求处理，已另行确认并部署 UDP 接收等待修复，见第 8.1 节。旧取证时点的根因判断和换机范围按当时记录理解。

用户报告再次断连并明确要求继续。原 Receiver PID **19808**／Runtime RunId **1** 于 **18:38:14.6663310 +08:00** 记录“由于线程退出或应用程序请求，已中止 I/O 操作。”；同 PID 后续已恢复到 RunId 2，该恢复不是本讨论代理触发。故障前仍在接收输入，原日志缺少堆栈及错误码，**根因仍未确认**，不能归因于 Wi-Fi、驱动、Moonlight 或已证实的取消竞态。此前“问题继续搁置”仅为旧任务状态，本轮已获明确继续授权。

已完成并正式发布**最小异常取证版本**：保留异常类型、原生/Socket 错误码、完整异常树与堆栈、接收/发现操作、取消状态、首次观察到完成的任务及清理前原异常。不吞错、不自动重试或重启，不改变 Motion、协议、输出、参数范围或正常取消行为。C 500 Hz 在该轮仍处于讨论阶段，后续隔离实验见 11 月 24 日记录。Release 0 错误/0 警告，Windows fake/回环完整 **813/813**，含五项新取证测试。

正式 Receiver 新 PID **30360**／创建 **23:08:05.0231386 +08:00**／Runtime RunId **1**，通过既有独立启动器运行，Session 1／Medium／Default。DLL SHA-256 **`EA8F079779F4494A9C675CA93EF3B18185FD13C00C6B9228B3143E8134B83D87`**；Sender **`D9D2A85B962AD219`** 自然接纳并 Connected。settings SHA-256 **`C9A8C991E8E0353CA668813F437562E7754D9F6F7D041C8AA347136F716E076E`** 前后相同；原生桥接哈希仍 `21A5556A…`。这些是本轮时点身份，不自动当作未来现场值。

独立 guard **31740** 在完整真实预检后 ready，并于 **23:07:54.771** 确认同一 nonce 的 armed 后才停止旧实例；部署观察 60 秒/19 次，独立发布后观察 **61.625814 秒/26 次**，**23:10:11.352** 健康放行，23:10:12.622 注销临时任务，无实际回退。两次前置工具预检问题（PowerShell 7 JSON 日期解析、桌面实例与陈旧 launcher 记录）均在停止程序前拦截，修正后才执行更新。正式任务继续运行；无游戏或生产输入注入，无 Android 更新、布局操作、驱动/许可或 Git 写入。真人使用由用户确认，**不能把取证发布说成断连根因已修复**。

本轮完整说明：[IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md](IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md)。原始故障冻结在 `C:\rightpad-artifacts\test-results\20261103-io-abort-recovery-r1\evidence\flight-recorder.previous.log`；独立故障片段、回归/保护/部署记录在 `C:\rightpad-artifacts\test-results\20261103-io-abort-diagnostics-r2\evidence`；恢复包为同任务 `recovery\backup-20261103-191352-192`。先前取证时“日志停写/故障记录缺失”的中间判断已撤回。

#### 2026-10-30 固定区域、反馈修正与仓库交付（历史）

用户当时授权更新交接文档，并将该轮源码、测试、文档和配套工具提交、普通推送到既有 `origin/main`。各开发报告中的“未执行 Git”属于各自轮次。11 月 5 日之后的 Git 状态见第 8.2 节。[10 月 30 日 Git 交付记录](GIT_DELIVERY_20261030.md)

**当前产品基线是固定三区域，禁止退回先前的相对 DOWN 设计。** 原地是原 Mode 矩形，一档紧接其右侧，二档紧接一档；两个设置值分别是独立区域宽度，不是相对落指的累计阈值，不要求二档宽于一档。没有斜向识别、回差、延迟确认或计时升档。旧对话中的相对距离演示仅是历史讨论，不能作为当前实现规范。只有原 Mode 内 DOWN 接纳；延伸区直接落指仍走原路由，Mode 接纳后保持所有权。

**当前反馈按每个 MOVE 的起点／最终区域变化提示。** 二档退回一档、后续反复跨档、回原地后重入均可再提示；同档移动、历史往返后最终同档、最终原地、任何永久无效及 UP 静默。全部历史样本仍顺序处理，不能为了合并反馈丢掉 entered／永久 invalid 事实。正常 UP 执行一次最终动作；入档后回原地 UP 取消，不补发原地，完整范围外永久取消。反馈只代表本地接纳／预选，不代表电脑成功。

**2026-10-30 17:54:34 +08:00 复核记录。** Receiver PID 20292／创建 11:23:35.456177 +08:00／Runtime RunId 1 仍为原实例，Running／Connected，Sender `55A60B1A1466E087`，LastError 为空，鼠标／手柄失败均为 0。正式 Receiver DLL 为 `8D5C9F4D8362D5E28E012EABA70DC80363417E35C8285D7BA5FB5C5E730DD4E5`；Android 新 APK 为 `EEC4D19C1B7ED24BCAAFBA36A7EAD52C5EA24E6508E5EDFA9CEEB935DFD33A2C`。这些身份和健康数据仅是该时点，不能套用于未来现场。

10 月 30 日当时读取的正式配置启用了手势用途，原地 **Q**／一档 **W**／二档 **E**，宽度 **22.5／20 dp**，settings SHA-256 为 `665E494B2229CCAD3C0F2A2820BCDBB3C355BA8BB2A633F91242C28F063F5F6F`。当前启用用途见第 8 节。713 字节布局保留证据在反馈交付轮次。两份 APK 的 ZIP 条目共 6 项，独立解压哈希比较仅 classes2.dex 改变，其余内容相同。

两轮工程交付已只读复核可接受：Windows 808/808 来自固定区域交付；Android 最新生产核心 346／生产 View 夹具 508 来自反馈修正。反馈轮次仅更新 Android，保留 Receiver 实例。固定区域首轮发生过保护工具误判并实际自动回退，独立审计恢复后才重新交付；反馈轮次没有实际回退。不能把两轮记录混写，也不能把自动化、Connected 或振动请求视为真人盲操／游戏验收。

**10 月 30 日时 I/O 中止问题处于搁置。** 已有两次旧 Receiver 实例的同类错误：2026-10-26 可定位 runtime_error 于 00:27:42.875；2026-10-29 仅可从快照推算最后输入约 19:07:25.697，保留日志从 19:48:07 已为 Error，不能编造精确故障时刻。两次底层根因均未确认，不能认定 Wi-Fi、驱动或某种取消竞态；后续 Connected 不证明已修复。原始证据分别保留于 `C:\rightpad-artifacts\test-results\20261026-receiver-disconnect-readonly-r1\evidence` 和 `C:\rightpad-artifacts\test-results\20261029-receiver-disconnect-readonly-r1\evidence`。11 月 6 日的修复范围见第 8.1 节。

外部 APK、正式设置、手机布局、日志、完整恢复包和运行目录继续留在本地产物根目录；源码仓库包含契约、交付记录、测试和专用恢复工具源码。无关 `pelican-bicycle.html` 原样保持本地未跟踪，不提交。本轮 Git 交付不产生新的真人验收结论。

**2026-10-30 Mode 档位反馈修正**：任务 `20261030-mode-region-feedback-r1`，Android 生产 `ModeFixedRegions` 已从整次接触每档一次，改为每个 MOVE 完整处理历史后比较事件前／最终区域；二档退一档、后续反复切换、回原地后重入均可请求短振。同档／历史往返最终同档、最终原地、永久无效、UP 静默。原 PRESS、固定几何、entered／invalid、Save 快照、所有权、协议和 Receiver 输出不变。完整 Android 主机入口通过，固定区域 **346**、生产 View 分派夹具 **508** 检查；assembleDebug/lintDebug 通过（0 错误／14 既有警告）。详情及正式更新证据见 [本轮交付报告](MODE_REGION_FEEDBACK_DELIVERY_20261030.md)。

本轮仅更新 Android，不构建／部署／重启 Receiver。现场 Receiver 为 PID **20292**／创建 **2026-10-30 11:23:35.456177 +08:00**／Runtime RunId **1**；启动器旧记录已陈旧，按真实进程、端口、上下文和快照核对，没有修改记录来掩盖现场。实际正式设置已由用户改为手势用途，宽度 **22.5／20 dp**，原地 Q／一档 W／二档 E；本轮原样保留。手机布局仍 **713 字节**、SHA-256 `C82C99AF…`，前后逐字节核对相同。新 APK `EEC4D19C…`；恢复包及独立 guard 在 `C:\rightpad-artifacts\test-results\20261030-mode-region-feedback-r1`。**已正式更新并自然重连**：Android PID **8119**、Sender **55A60B1A1466E087**；独立 guard **8788** 在完整真实预检／同一 armed 确认后保护安装，**60.684 秒／22 次**连续健康观察后自行退出，任务结果 0，临时任务已注销，无实际回退。没有 Git 写入、ADB 触摸或生产输入注入。实际短振、边界附近是否频繁以及游戏体验仍由用户正常使用确认；I/O 中止问题继续搁置。

**2026-10-29 固定区域实施轮次**：用户明确授权本机实现、隔离验证及独立保护下双端正式部署；这是本轮独立授权，不扩大其他历史权限。新的 Mode 第三用途为固定原矩形＋右侧两个独立 dp 宽度，UP-only，保留旧用途、正式值和布局，不自动启用。撤销的相对 DOWN 方案不恢复。契约见 [MODE_FIXED_REGIONS.md](MODE_FIXED_REGIONS.md)，本轮状态、精确验证和部署证据以 [交付报告](MODE_FIXED_REGIONS_DELIVERY_20261029.md) 为准。

本轮已正式更新两端：Receiver PID **19780**／Runtime RunId **1**／创建 **23:36:31.1978982 +08:00**；Android PID **18924**、Sender **E82B8B25C291BE40** 自然接纳。正式 DLL `8D5C9F4D…`、APK `D49E04B3…`，完整哈希见交付报告。Windows **808/808**、Android 新区域 **294**／生产 View **109** 检查、APK/lint 通过（14 既有警告）。第二个独立 guard PID **29916** 完整预检、同一 armed 确认、**61.986 秒／22 次**健康放行后自行退出，临时任务已注销。第一次因保护 Health 变量作用域错误误判，guard 已实际自动恢复旧组合；独立审计恢复后修正并重新受保护交付，两轮证据均保留。不是 Android 重连修复或故意回滚演练。

10 月 29 日部署时 Mode 为**单键／鼠标左键／普通按钮**；settings 哈希 `B8A9A60B…` 未变，手机布局 **713 字节原始字节相同**、哈希 `C82C99AF…`。实际 View **1200×2670**、density **3**、Mode **599,772,264,1881**、safe **0,134,1200,2670**，8/10 dp 草稿完整放得下。没有自动启用手势或改布局。真人盲操作、宽度体感、新反馈区分和游戏体验仍待用户正常使用确认。2026-10-26 I/O 中止底层根因仍未确认。最终证据 `C:\rightpad-artifacts\test-results\20261029-mode-fixed-regions-r2\evidence\attempt2`，恢复计划为同任务 `recovery\attempt2\plan.json`。本轮无 Git 写入。

#### 1. 新会话先记住的事项

**2026-10-24 Git 交付轮次**：用户已明确授权汇总当前源码、测试、工具和文档，
提交并普通推送到既有 `origin/main`；范围和既有验证边界见
[Git 交付记录](GIT_DELIVERY_20261024.md)。本轮不重新构建或部署，不改变运行输入链路。
无关 `pelican-bicycle.html` 保持本地未跟踪，历史资料与恢复包保留。
该授权仅限本轮，不构成以后自动提交／推送许可；各旧任务中的“未执行 Git”仍为历史事实。

**2026-10-24 Mode 本地 PRESS 交付记录**：用户当时明确授权给 Mode
增加与 B 相同的手机本地按下反馈。现 `TouchCaptureView` 只在原
`UdpTouchSender.modeDown()` 接纳 true 后，复用 `controls.feedback` 发出一次
PRESS／STRONG_ONE_SHOT（API 26+：10 ms／255；旧策略分支 legacy 10 ms，minSdk 仍 34）。
这只表示手机接纳接触，不表示 Receiver 已执行；未绑定单键及菜单打开／手动关闭
不需要 Android 镜像业务状态。MOVE／长按／UP／取消／重传／ACK／同步不新增反馈，
失败不重试、不阻挡接触。电脑声音保持彻底移除；B/X、Touchpad CONFIRM、Ring 两种
槽位确认、Mode 鼠标键、Motion 与布局保持原契约。

本轮 Android 主机入口 **27 个 main 测试类全部通过**，新增夹具直接提取生产 View
分派／收尾方法，在 fake Android 外壳中执行真实 router／ModeContactStream／反馈策略，
**94 项检查通过**。首次旧回归误定位新增 DOWN 分支，修正定位后通过，旧断言未删除。
assembleDebug／lintDebug 成功，lint 0 错误／14 项既有警告；未运行手机 instrumentation
或生产输入注入，未构建／部署 Windows 或原生组件。

Android 已保留数据覆盖安装，实际包哈希 `3DB4AC5581C2026147F55F9608626762F869D4BA3339178B089685C5418D8FE3`，
版本仍 0.1／versionCode 1；旧完整 base APK `493808D6852CC55EA624EDFB80095222B9C9085CE74D51FA29433CB916F4A898`，
现场无 splits，新旧签名一致。手机 PID 12662（时点值）；新 Sender `26649425012F37B3`
已自然 Connected；Receiver 仍 PID 31572、原创建时间、Runtime RunId 1，正式文件与设置
哈希保持。布局前后原始字节完全一致：696 字节，SHA-256
`0560DEA68780DDFF60249429A1EAB669CAF685E0719F2E4F61C38AB724F3A0CC`。

本轮独立 guard PID 31988，在真实 Task Scheduler／Limited／Session 1／Default 环境
完成非破坏预检；短启动进程退出后仍存活。已依次核对新 nonce、ready、armed 和同一
guard 确认后才安装。保护只恢复 Android，绝不重启 Receiver。已连续观察 62.29 秒／
25 次健康检查后放行，自行退出且 LastTaskResult=0，23:14:23 +08:00 注销本轮临时任务。
最终健康放行及收尾记录见 [本轮报告](MODE_LOCAL_PRESS_DELIVERY_20261024.md) 和
`C:\rightpad-artifacts\test-results\20261024-mode-local-press-r1\evidence` 为准。
完整旧 APK、原布局、候选与恢复脚本均保留在该任务目录。没有执行真实回滚；
Mode 振动体感、正常操作及真人游戏仍由用户验收，不把调用日志当作与 B 体感一致证明。

**2026-10-24 22:43 电脑声音移除记录**：用户实际体验后认为
“声音反馈不实用”，明确决定放弃并彻底移除。当前源码和正式运行包已删除电脑声音
设施、接线、配置类型、界面、音效与专属测试；不是关闭开关或默认静音，没有替代反馈。
不要再把声音列为待接入／待优化／默认开启功能。

新 Receiver PID **31572**，创建 `2026-10-24T14:42:13.9714541Z`（22:42:13 +08:00），
正式 DLL SHA-256 `CB6CD7423F9459E913200B2AC3DECE8BD9CC9D0D93AD32BF0947650345E26F81`。
这些是本轮时点记录，未来操作仍重新核对。新任务
`C:\rightpad-artifacts\test-results\20261024-mode-sound-removal`：Release 0 警告／0 错误，
完整 Windows 回归 **796/796**；专属声音测试组和入口已删除，原输入回归保留。

本轮独立 guard 20180 在真实 Limited 交互环境预检，启动进程退出后仍持续心跳；
新 nonce／PID／创建时间／ready 核对后 armed，同一 guard 确认后才停旧实例。完整候选
目录替换正式包，Android 自然重连，60 秒／19 次健康检查后独立放行，临时保护任务已
注销，正式 `Rightpad Receiver Dev` 保留运行。当前 Controls 没有声音面板或空面板。

正式 settings 原本没有 `modeSound`，实际未改写，SHA-256 仍为
`B02A5414C2FB2C8453DB77102821D9D9EEE9C8BEBD4C2058786BC03196B088D5`；保留鼠标左键／
Toggle、Ring 顶部 Esc、Sensitivity 12/12、C Amax 160000／Tau 30 及所有正式值。
用户已明确确认此前鼠标单键绑定通过；本轮保留这些接受行为，不重做输入功能。
未操作 Android／手机布局、驱动、Broker、许可及 Git 写入，既有未提交成果保留。

当前证据见 [移除交付报告](MODE_SOUND_REMOVAL_DELIVERY_20261024.md)。
[原声音交付报告](MODE_SOUND_DELIVERY_20261024.md) 保留当时成功事实，现仅为历史资料；
旧声音脚本、候选、恢复包、hold 和个人试听样例保留，不作为当前自动执行入口。
未执行真实回滚，未做真人游戏验收；本轮部署后的实际操作体验仍由用户确认。
本轮授权不构成以后部署许可。

1. 需求讨论、方案分析、写提示词和只读复核按用户当轮范围处理。用户明确交付实施、验证或部署时，由获授权的会话执行。
2. 用户说“写提示词”时，交付可复制提示词；**当前讨论助手不要自行实施**。
3. **每次写开发提示词，同时告诉用户建议使用什么执行者、模式、推理强度和速度。** 模式建议是针对任务的判断，不是永久固定偏好，也不自动扩大权限。
4. 用户自己做实际使用和游戏验收。不要擅自启动、操作或截图游戏，不要要求用户提前开游戏供代理操作。
5. 保留正式设置、手机布局、已接受手感、既有未提交/未跟踪工作、历史证据和恢复资料。
6. 用户最新明确取舍是：**只修明显影响使用的问题**。不要把 AI 审计报告整体变成整改任务。
7. 2026-10-23 的三项输入可靠性修复已经实现、构建、回归并部署到两端。**不要把它们重新列成未开发任务。**
8. 该轮真人双击拖动、实际取消释放及游戏体验按用户反馈记载，自动化或被动日志观察只支持相应的工程结论。
9. 新产物默认外置已经完成；异常 JSON 已处理；五批历史归档已经完成。没有新的清理或迁移授权。
10. Windows 安装器 0.1.0.1 和 0.1.0.2 已交付，用户在本机完成覆盖试装。Android 正式签名和 APK 发布暂缓。换机布局备份功能已从计划移除，Windows 设置导入导出仍停留在讨论。授权和验收均按各轮范围记录。
11. 2026-10-23 Mode 单键鼠标键轮次：P1 完成源码/构建/回归/候选/旧版备份/独立保护
    预检与演练；P2 修正保护缺陷后**已正式部署**（新实例 PID 10808，Receiver DLL
    `ADF44E…`，原生桥接 `21A555…`）。用户现已明确确认鼠标单键绑定通过；
    不要重复开发。§7A 的当时未验收状态仅为历史时点，不扩大为所有游戏验收。

#### 2. 用户的长期操作条件与产品要求

##### 2.1 实际操作方式

- **左手操作三星。** 左手只用一根手指，能单击、双击和按住，无法滑动。这三种动作都在同一块整屏触控区完成。
- **右手操作 rightpad。** 右手在另一部竖屏手机上只用一根手指，在很小的舒适范围内操作，负责鼠标移动、视角控制及 rightpad 的其他现有输入。
- **两手共用一个接收器。** 三星和小米都运行 rightpad。Windows 同时接收两部手机的输入，左手环形菜单和右手 Ring 同一时间只打开一个。旧 LeftPad 作为历史操作参考。
- 开发期间，用户只能用右手 rightpad 控制本机。涉及短暂断连的步骤，由执行者负责恢复右手控制。
- 开始前看一眼手机的连接状态，使用中只看电脑。手机上的操作位置与动作含义需要稳定。用户几乎不会主动退出 Windows 接收器，平时关闭窗口后让它留在托盘。
- rightpad 同时承担日常桌面控制和游戏输入，主要用于支持手柄的 Steam 游戏。
- **Steam Input 必须保持启用。** 用户依靠 Steam Input 的映射控制游戏。游戏测试、布局对照和新版左右手开发均以此为前提，包括临时排查。需要试验绑定时优先使用布局副本，保留可用布局和恢复入口。
- 用户关心小幅移动控制视角、微调、转向、停止、长时间舒适度，以及单指条件下完成不同动作。
- 新版用左手 MOVE 锁定共享 Xbox 360 的左摇杆方向，右手可同时移动视角或按键。左手 MOVE 的操作见[第 2.4 节](#历史记录-24-统一接收器与新版左手方案)。

##### 2.2 配置界面

- 重要设置尽量放在 Windows Receiver。
- 提供大按钮、清楚的选中状态、草稿值、正式值和运行状态。
- 通过左键完成，不依赖右键、滚轮、实体键盘快捷键或 Enter。
- 绑定选择提供可点击目录，不能要求手输扫描码、内部枚举或手改 JSON。
- 不要求用户自己在失去输入时运行 PowerShell、ADB 或恢复命令。
- 右手手机布局编辑采用电脑端完整、清晰、等比例的竖屏预览，用户接受独立大布局编辑窗口。新版左手的整个操作区就是一个键，无需布局编辑器。
- 用户不需要额外的局部放大和顶部/中部/底部定位功能。
- 不自行增加多指、陀螺仪、加速度计、自动游戏识别、账号或云同步。

##### 2.3 手感与算法边界

- 普通鼠标保留相对位移语义，不擅自变成摇杆速度控制。
- 不按速度、噪声、网络、FPS、游戏或负载动态调整灵敏度、增益、平滑、延迟或模式。
- 不未经批准增加预测、人工惯性、自动居中或新滑行。
- 固定重建完成已获得的真实位移，与额外制造距离的惯性不同。
- 已明确批准的例外要保留，尤其 C-Z1 的 true glide；不能用概括禁令删除已接受功能。
- 不能靠调 Motion 参数掩盖日志、资源争用、线程或协议问题。
- 用户重视稳定、可控、微调与长时间舒适度；不能只按最低延迟数字评判方案。
- 不因代码量、开发难度或价格直接否定有明确收益的方案；金钱成本、供应商许可、离线可用性、驱动维护和恢复依赖应分别评估。

##### 历史记录 2.4 统一接收器与新版左手方案

**2026-11-26，统一接收器与新版左手已上线。** `C:\leftpad` 仅用于参考功能和操作行为。新版左手功能按 `C:\rightpad` 的架构独立实现，禁止照搬旧实现或直接复制粘贴旧项目代码。两份源码和仓库地址见[第 5 节](#5-主要路径与运行依赖)。

- **电脑总览。** 「左手控制」的灯读取三星的左手会话，「右手触控」的灯读取小米的右手连接。灯旁文字说明对应手机的状态。卡片右上角的绿色电池图标与百分比在打开或切回前台总览时读取，也可点「刷新电量」再读一次。[实机总览](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png) · [接收器界面](RECEIVER_UI.md)
- **手机的角色。** 两部手机安装同一个 Android App。Android 14 及以上在 App 内选择左手或右手，Android 12／12L／13 直接进入左手模式。当前三星用左手，小米用右手。三星短按右上角红色电源键可退出。其余屏幕区域，包括电量显示，都用作同一个左手键，手指可始终停在同一位置。[三星顶栏与退出验收](C:/rightpad-artifacts/test-results/20261128-left-power-r1/evidence/final.json)
- **小米切换左右手。** 短按右手主屏右上角齿轮下方的「切换左手」，再选「切换为左手」或「保持右手」。进入左手后，按系统返回键，在菜单中选「切换为右手」。这次在小米实机点了「保持右手」，Windows 收到 410 像素的光标位移和一次完整的左键按下、松开。确认切到左手再切回右手的角色保存逻辑已在隔离测试中通过。[实机确认框](C:/rightpad-artifacts/test-results/20261127-right-switch-daily-r4/evidence/xiaomi-confirm.png) · [切换逻辑验证](C:/rightpad-artifacts/test-results/20261127-right-switch-daily-r4/evidence/role-flow.log)
- **左手「泊位灯」。** 用户在开始前看一眼连接状态，游戏中整屏盲操。发现电脑接收器后显示一条薄荷绿灯和「已连接电脑」，等待或丢失接收器时显示两段琥珀色空心灯和「未连接电脑」。按系统返回键仍可打开菜单。三星覆盖安装后，电脑总览从「等待左手机」切换到「左手机已连接」，三星前台也显示「已连接电脑」。[实机截图](C:/rightpad-artifacts/test-results/20261127-left-beacon-r1/evidence/samsung-beacon-connected.png) · [两端连接记录](C:/rightpad-artifacts/test-results/20261127-left-beacon-r1/evidence/verified.json)
- **电脑选左手用途。** 同一个 Windows Receiver 提供左手、右手两页设置。切换设置页面时两部手机仍可同时输入。左手页可选 A、B、X、Y、MOVE 或自定义按键。同页的「双击用途」可选「环形菜单」或「FN 切层」，两者共用双击间隔。旧设置默认环形菜单，本机已保存 FN。[双击设置与键位](RECEIVER_UI.md)
- **攀爬时三星发哪个键。** 在「左手 → 攀爬模式 → 三星攀爬时输出」选择游戏的跳跃键，当前为 Xbox A。先按住小米 M，再按三星即可边横移边跳。即使三星双击用来切 FN，也能在这里更换跳跃键。[攀爬开关及键位](RECEIVER_UI.md)
- **开始前看当前按键。** 三星「已连接电脑」下方的一行小字取自当前连接的接收器。面键显示「当前按键 B」等字样，MOVE 显示「MOVE · Xbox 360 左摇杆」或「MOVE · 键盘 WASD」，自定义按键显示设备和键名。电脑点「保存设置」后自动刷新。断开连接时清除旧提示，连接旧版接收器时仍可查看连接灯。[发现协议](DISCOVERY_PROTOCOL.md)

| 左手用途 | 整块触控区的操作 |
|---|---|
| Xbox 360 的 A、B、X、Y | 四项分别可选。第一次按下立即输出所选面键，按住期间持续输出，抬手释放。第一次短按后在设定间隔内再次按下时，触发已保存的 FN 切层或环形菜单，并消耗第二次触摸。 |
| MOVE | 左手按下时，以当时的 Windows 光标位置为中心。左手原地按住，右手滑动选向，由共享 Xbox 360 左摇杆或键盘 WASD 输出。松手后锁定最后选中的方向并持续行走。再次按住并选向可以转向，点一下且期间未选出方向则松手停车。连续两次点击均未选出方向时，第二次松手执行所选的 FN 切层或环形菜单。 |

在「左手 → MOVE 选向方式」可选「小米相对位移」或「Windows 系统光标」。小米相对位移沿用已有设置，以成功提交的鼠标位移为准，超过 2 个计数即推满，游戏锁住光标时也能选向。Windows 系统光标以按住三星时的实际光标位置为圆心；当前光标离圆心超过 2 个屏幕物理像素即推满，光标被游戏固定在圆心时保持原方向或中立。两种方式都按同一圆心换向，松开三星锁住最后选定的方向，原地点一下停车。只更改选向方式并保存，从下次按住 MOVE 生效。「环形菜单选槽方式」单独保存。[选向源码](../windows/Rightpad.Receiver/LeftMove.cs) · [设置页](RECEIVER_UI.md)

**2026-11-27 正式版新增自定义按键。** 在「左手 → 选择用途 → 自定义按键」中按分组选一个键，点 Save 后从下次按下起生效。可选 123 个键盘键、5 个鼠标键（含 X1、X2）和 17 个 Xbox 360 输入（含 Guide 和全按 LT、RT）。按住期间保存其他键，松手仍释放原键。双击沿用面键的开环操作。Windows 回归 872/872 和原生模拟设备 809 项检查均通过。本次实机验收保持日常 MOVE 配置，验证了小米的桌面移动和单击。[正式部署](#2026-11-27-日常版复核) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-single-binding-r3/evidence/windows-tests.log) · [原生检查](C:/rightpad-artifacts/test-results/20261127-left-single-binding-r3/evidence/native-tests.log)

**2026-11-27 左手选键列表精简。** `20261127-left-key-groups-r1` 最初作为候选保留，随后随 MOVE 输出模式一同升为日常版。「左手 → 自定义按键」移除了「系统键」「方向与导航」「功能键」，可新选 83 个键盘键、5 个鼠标键和 17 个 Xbox 360 输入。旧配置里已绑定的键继续生效，直到手动改选。[初版候选](C:/rightpad-artifacts/test-results/20261127-left-key-groups-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-key-groups-r1/evidence/windows-tests.log)

**2026-11-27 MOVE 输出模式已上线。** 在「左手 → 选择用途 → MOVE → MOVE 输出模式」选择「Xbox 360 左摇杆」或「键盘 WASD（八方向）」，点 Save。旧设置默认使用左摇杆。键盘模式下，向上、左、下、右分别按住 W、A、S、D，斜向同时按住两个键。两种模式均可松手锁定、原地点按停车、双击开环。切换输出模式并保存会停车，下次按住 MOVE 使用新模式。「当前用途」显示已保存的模式。新版 WASD 已通过模拟输出的双发送器回环，《瑞奇与叮当》和《地平线》的游戏表现待实机验证。[正式部署](#2026-11-27-日常版复核) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-move-output-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261127-left-move-output-r2/evidence/shared-phone-loopback.log)

菜单打开后，右手滑动选槽位，左手再按下确认并关闭菜单，松手释放所选动作。小米触控板单击也可关闭菜单，并照常发送一次鼠标左键。左手双击间隔在接收器设置，保存后应用到下一组双击。日常接收器在「左手」页提供「系统光标」和「相对位移」，默认使用系统光标，点 Save 后下次开菜单生效。

旧版行为参考取自 `feature/radial-action-press-release-v1` 的 `6dd1664`。[MOVE 选向与锁定](C:/leftpad/pc_ds4_server/PcDs4Server/VirtualJoystickController.cs) · [双击判定](C:/leftpad/pc_ds4_server/PcDs4Server/RadialTriggerRecognizers.cs) · [菜单动作按下与释放测试](C:/leftpad/pc_ds4_server/PcDs4Server.Tests/RadialActionPressSessionTests.cs)

**统一 Receiver 的手柄输出。** 两部手机各自维护本手正在按住的键和摇杆状态，Receiver 合并后向同一只 `libvirtualhid` Xbox 360 提交完整报告。左手 MOVE 锁定时，右手按键或松键均保留该方向；两手同时按住同一个键时，直到两手都松开才释放。一部手机断开时清除该手的输入，另一手继续工作。右手触控板沿用相对鼠标输出。Steam Input 保持开启，每款游戏可为这只手柄设置布局。

**共享方案的验收。** 《哈迪斯》已验证 MOVE 选向、松手锁定、右手动作、鼠标移动和点按停车。《赛博朋克 2077》已验证将共享 Xbox 的 X 映射为左摇杆前推时，右手跳跃和转视角能与持续前进配合。共享布局的保存与重启后加载，以及《地平线：西之绝境》在共享模式下的表现，仍待验证。

**按游戏记录的鼠标与手柄兼容性。** 用户目前在《瑞奇与叮当：时空跳转》和《地平线：西之绝境》中遇到鼠标与手柄同时使用时的冲突，其他玩过的游戏暂未发现同类问题。《地平线》的双手柄对照中，左手持续前进时移动鼠标会停步，鼠标静止后恢复。改用左手 W 扫描码、右手在 Steam 布局中绑定键盘空格后，已验证跳跃落地和鼠标转视角时都能持续前进。《瑞奇与叮当》已验证一种可用组合：左手 MOVE 用 W 扫描码锁定前进，右手跳跃和鼠标转视角均可继续操作。现有结果仅适用于各自实测的游戏、布局和输入组合。

**早期双手柄方案的背景。** 用户曾遇到共用手柄时前进被打断、Steam 布局无法保存，因此先测试了左 DS4 与右 Xbox 360。用户此前记得的一次成功组合是旧 LeftPad 的 DS4 配合 Moonlight 的 Xbox 360。以下按时间保留测试记录。

**2026-11-25《地平线：西之绝境》对照。** 右手固定使用 rightpad 的 Xbox 360 和鼠标。左手先用独立验证程序通过 libvirtualhid 创建 DS4，再换回旧 LeftPad 的 ViGEmBus DS4。Steam 两次均识别出 PS4 手柄。用户反馈两轮均可锁定前进，但前进时右手按键失效，移动鼠标时人物暂停，鼠标停下后又继续前进。第二轮右手成功提交手柄报告的时间集中在 MOVE 松开前，单独在松开后按键仍需复测。两只手柄重启后的布局持久性也待验证。[旧 LeftPad 接收器说明](C:/leftpad/README.txt) · [rightpad 手柄创建代码](../windows/native/Rightpad.VirtualHid/gamepad_session.hpp)

**Moonlight 对照与 MOVE 显示。** 同日在《地平线：西之绝境》换用 Moonlight 操作右手时，用户反馈按键与移动仍有相同现象。19:14 的 Steam 日志显示游戏同时加载了三只手柄：旧 LeftPad 的 DS4、Moonlight 的 Xbox 360 和仍在线的 rightpad Xbox 360。19:28:58 至 19:29:03，游戏保持前台，旧 LeftPad 的摇杆窗口在按住 MOVE 时可见约 5 秒，松手后隐藏。用户在电脑屏幕上看到了摇杆，并确认之前因图案较小而漏看。右手按键与鼠标移动对持续前进的影响仍待定位。

**跳跃键的静止／行走对照。** 19:32 的同一游戏场景中，人物静止时按 Moonlight 手柄的跳跃键可以起跳。旧 LeftPad 于 19:32:55 松开 MOVE、人物保持前进后，再按同一个键无法起跳。用户确认正常游玩时可以边前进边跳跃。19:33:05 单击 MOVE 停车。全程游戏在前台，rightpad 手机断开，接收器的手柄提交计数保持 4375。Steam 为该游戏加载了三只手柄，左手 DS4（1）的布局日志为 `uses xinput: true`，Moonlight Xbox 360（2）为 `mapping uses xinput: false`。这次对照确认了跳跃失效的触发条件，尚未定位输入在哪一层被忽略。

**同一只 DS4 的移动与跳跃对照通过。** 21:27 在《地平线：西之绝境》中，两次跳跃均由旧 LeftPad 的 DS4 × 发出。21:27:24 站立时点 ×，随后按住 MOVE 选向并松开，21:27:36 持续前进时再点 ×，21:27:39 点 MOVE 停车。用户确认这轮通过。19:32 和 21:27 两轮 Steam 均为该游戏加载三只手柄。在这组实测中，左 DS4 同时承担移动和跳跃可用，左 DS4 持续前进时由 Moonlight Xbox 360 发跳跃失败。Steam 映射、游戏对多手柄输入的处理和第三只手柄的影响尚未分开验证；鼠标移动打断前进仍是独立现象。

**移除第三只手柄后仍复现。** 21:36 临时停止 rightpad 接收服务，释放其 Xbox 360。21:36:44 Steam 给《地平线：西之绝境》仅加载旧 LeftPad DS4（1）和 Moonlight Xbox 360（2）。用户确认，站立时 Moonlight 跳跃生效；21:37:06 松开 MOVE、左手锁定前进后，同一个跳跃键失效。移动鼠标时前进中断，鼠标静止后又自行恢复前进。21:37:16 单击 MOVE 停车，随后 rightpad 服务和原 500 Hz 档位已恢复。两只手柄足以复现这两项现象。测试期间尚未同时采集 Windows 实际收到的 DS4 摇杆值和 Xbox 按键状态，输入在哪一层受到影响仍待确认。

**Windows 同时读到两只手柄的输入。** 21:44 在同一游戏前台，用后台非独占 DirectInput 读取旧 LeftPad DS4 和 Moonlight Xbox 360，并同步记录 Windows 光标位置。站立时 Xbox 多次出现按钮位 `0x0200`；松开 MOVE 后，同一按钮位仍多次按下和释放，此时 DS4 左摇杆保持在 (12288, 7168)。从松开到停车前选取的连续 262 条记录中，光标出现 24 个不同位置，左摇杆读数始终相同。21:44:49 单击 MOVE 停车，摇杆随后回中至 (32767, 32767)。用户确认同一轮游戏画面仍表现为前进时无法跳跃、移动鼠标时停步。Windows 设备层能同时观察到两个输入，Steam 映射和游戏如何处理它们仍待区分。正式 rightpad 已恢复 500 Hz。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-observe-1795614225571/input.csv)

**左手 × 映射 W 的对照。** 21:59，Steam Input 保持启用。用户把旧 LeftPad 的 DS4 × 映射为键盘 W。本轮只按住 ×，DS4 摇杆居中，右手仍用 Moonlight。用户确认，移动鼠标时可以继续前进，按右手跳跃键后人物成功起跳，落地后站住；左手仍按着 ×，人物也未自行恢复前进。Windows 读到右手在 21:59:23.007 按下跳跃对应的按钮位 `0x0200`，左手 DS4 的 × 持续按下至 21:59:36.928。本轮采集的是手柄和光标状态，落地时 Windows 的 W 键状态仍待复测。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-cross-w-1795615132623/input.csv)

**× → W 与右手跳跃的同步采样。** 22:19 的双手柄对照中，游戏保持前台。22:19:33.021 左手 DS4 × 与 Windows W 均为按下；22:19:34.499 右手 Xbox 跳跃按钮按下，22:19:34.530 松开。此后约 13.5 秒内，所有采样均显示 × 和 W 保持按下，直到 22:19:48.044 左手释放，两者一起归零。用户确认人物落地后仍站在原地。这次停步发生时，Windows 仍读到 W 持续按下。Steam 与游戏内部如何处理这段输入仍待区分。rightpad 接收服务已恢复 500 Hz。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-w-state-1795616344229/input.csv)

**W + Space 对照通过。** 22:26 在《地平线：西之绝境》中保持 Steam Input 启用，旧 LeftPad DS4 的 × 仍映射为 W，用户把 Moonlight Xbox 360 的同一个跳跃按钮从游戏“跳跃”动作改为键盘空格。Windows 记录到 W 持续按下约 15 秒，期间三次 Space 按下与释放，W 始终保持。用户确认人物能在前进中起跳，落地后继续前进。此结果对应左手按住 ×、右手使用 Moonlight 的组合；新版 MOVE 的模拟摇杆选向、松手锁定以及右手换回 rightpad 后的表现仍待验证。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-w-space-1795616715957/input.csv)

**旧 MOVE 锁定摇杆 + 右手 Space。** 22:29 同一游戏、同一双手柄组合，左手改回旧 MOVE 选向并松手锁定，右手保留 Moonlight 跳跃按钮到空格的映射。用户确认这时可以在前进中起跳，但移动鼠标仍会打断前进。停车前的 264 条采样中，DS4 摇杆保持同一前推值，W 始终未按下，Windows 记录到 5 次空格按下和释放。每次空格前后也有光标位置变化。结合 21:59 的 × → W 对照，目前在本游戏中，键盘前进与鼠标转视角可以并用，模拟摇杆锁定前进与鼠标转视角仍有冲突。右手换回 rightpad 以及用 Steam 布局把锁定摇杆映射成 WASD 均待实测。[本轮原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-move-space-1795616909573/input.csv)

**22:39 右手换回 rightpad。** Steam Input 开启，旧 LeftPad 输出 DS4，右手 rightpad 输出相对鼠标和 Xbox 360。用户已将 Xbox B 绑定为游戏原生「跳跃／抓钩」。22:39:51 松开 MOVE 后，rightpad 接收器记录到多次 B 键成功提交，游戏保持前台。用户确认持续前进时跳跃无效，移动鼠标仍会打断前进。本轮未取得 Windows 左摇杆轴采样。后续用 rightpad 测右手，保留左手任意角度模拟移动。键盘映射仅作既有排查记录。

用户确认，测试时右手 Xbox 360 在 Steam 界面里的「右摇杆行为」一直为「无」。此前根据布局文件中的 `Move` 条目推断右摇杆实际参与移动，证据不足。Steam 日志记录了该游戏的布局选择与激活，未记录本轮游戏实际采纳的摇杆动作。右摇杆保持现有设置。前进中右手原生跳跃无效、移动鼠标打断前进这两项现象均待定位。

**《赛博朋克 2077》普通按键对照，两轮通过（2026-11-25）。** 用户在窗口模式下开启 Steam Input，把旧 LeftPad 的 DS4 × 映射为左摇杆前推（`LSTICK_UP`）。右手使用 rightpad 的相对鼠标和独立 Xbox 360。23:07 和 23:09 两轮，Windows 均读到左手 × 持续按住约 12 秒。用户确认两次都能在前进中用右手跳跃，滑动右手转视角也能持续前进。这验证了本游戏中普通左手按键与右手可同时工作。用户通常在第一人称游戏中使用普通按键，本轮验收范围为按住 × 期间的配合；新版 MOVE 的任意角度选向、松手锁定和统一接收器仍待验证。《西之绝境》的结果单独保留，两款游戏使用了不同的左手操作和 Steam 布局。

**《哈迪斯》MOVE 配合测试通过（2026-11-25）。** Steam Input 开启，左手用旧 LeftPad 的 DS4，右手用 rightpad 的 Xbox 360 和相对鼠标。左手按住 MOVE 5 秒，右手滑动选向，松开 MOVE 后锁定行走，约 10 秒后单击 MOVE 停车。23:30 最后一轮，用户确认两个右手按键对应的动作均生效，动作结束后人物继续向左走，单独移动鼠标也未打断行走。Windows 在松手至停车采样窗口中记录到 220 次向左、1 次回中，以及两种右手按键状态；停车后 DS4 左摇杆回中。这组实测可作为统一接收器重写 MOVE 后在本游戏的验收基准。

**《赛博朋克 2077》左手切换为 libvirtualhid 后复测通过（2026-11-25）。** 23:39，旧左手机 App 连接独立验证程序 `LeftPadDs4Probe`，由 libvirtualhid 创建 DS4；右手继续使用 rightpad 的 libvirtualhid Xbox 360 和相对鼠标。沿用 23:07、23:09 两轮 ViGEmBus DS4 对照的 Steam Input 绑定，左手 × 映射为左摇杆前推。Windows 读到 × 持续按住约 12 秒，其间右手 Xbox 按键生效于设备层，最后 × 释放。用户确认游戏中能在前进时跳跃、落地后继续走，移动鼠标转视角也未打断前进。该结果验证了两个独立接收器下的普通按键配合。《哈迪斯》前述 MOVE 测试使用的是旧 LeftPad 的 ViGEmBus DS4；libvirtualhid DS4 的 MOVE 选向与松手锁定仍待在该游戏复测。

**《哈迪斯》左手 libvirtualhid DS4 的 MOVE 复测通过（2026-11-25）。** 23:46，旧左手机 App 连接独立验证程序 `LeftPadDs4Probe`，右手使用正式 rightpad 接收器的 Xbox 360 和相对鼠标，Steam Input 保持开启。用户确认：按住 MOVE 时用右手选方向，松手后人物持续沿该方向行走；行走中右手动作键生效；单独移动鼠标时人物继续走；最后单击 MOVE 能停车。松手后的 10 秒内，Windows 的 224 次采样均记录到同一左摇杆轴值 (65015, 27391)，期间也读到右手 Xbox 按键，停车后左摇杆回中至 (32767, 32767)。统一接收器接入左手功能后，可沿用这四项作为 MOVE 的游戏验收条件。

**《哈迪斯》共享一只 libvirtualhid Xbox 360 的对照通过（2026-11-25 23:55）。** 临时接收器同时接收两部手机，把左手 MOVE 的摇杆轴与右手按键合成一份完整报告。右手相对鼠标照常输出。Windows 在测试中枚举到一只 Xbox 360。MOVE 松手后的 221 次采样中，左摇杆始终为 (1024, 40310)，其中右手无键 189 次、按钮位 `0x0080` 26 次、`0x0400` 6 次。点 MOVE 后摇杆回中。用户确认游戏中右手两个动作均生效，动作结束后人物继续沿锁定方向行走，单独移动鼠标也未打断行走。共享设备的 Steam 布局保存与重启后是否保留仍待验证。试验后已恢复左 libvirtualhid DS4、右正式 Xbox 360 和 500 Hz，两部手机重连，设置文件哈希一致。

**11 月 26 日 00:00 共享手柄继续试用。** 用户要求保持共享模式，等其明确要求再恢复。两部手机已连接同一试验接收器，Windows 枚举到一只 libvirtualhid Xbox 360，右手保持 500 Hz。本轮《哈迪斯》MOVE 松手后的 223 次采样中，摇杆方向保持不变，期间出现两种右手按键状态，点 MOVE 后摇杆回中。此轮游戏画面待用户反馈。已取消健康运行时的定时回退，故障恢复保护仍运行。接手时先查实时状态；本轮独立恢复程序读取[本轮计划](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-bbdaf4d11a4049d089a093eeb1954422/plan.json)。

**11 月 26 日 00:09，《赛博朋克 2077》共享 Xbox 的左手 × 测试通过。** 临时共享接收器已从上一轮 MOVE 版直接切到支持普通 × 的版本。左手机 × 输出 Xbox X，当前游戏的 Xbox 布局将 X 映射为左摇杆前推，Y 映射为空格。Windows 仅枚举到一只 Xbox 360，读到 X 连续按住约 12 秒，其间有 11 条采样同时读到另一个手柄按键，最后 X 释放。用户确认前进中可以跳跃，落地后继续走，单独滑动右手转视角也能持续前进。继续保持共享模式及 500 Hz，用户要求恢复时使用[当前试验计划](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/plan.json)。

#### 3. 协作、授权与提示词习惯

| 用户表达 | 应交付的内容 | 不自动包含的动作 |
|---|---|---|
| “先讨论”“不要执行” | 讨论与方案；只读调查也需符合当轮范围 | 文件修改、设备操作、部署 |
| “看看源码/项目/报告” | 相关只读调查与证据判断 | 顺手修复、重启、改参数 |
| “写提示词” | 可复制的完整任务提示词，并说明建议模式 | 本讨论助手自己执行提示词 |
| “总结成文档” | 读取必要资料并创建文档 | 改程序、运行工程测试、部署 |
| 交给开发会话实施 | 在明确范围内实现、验证与交付 | 无关重构、清理或架构扩张 |
| 明确授权部署 | 备份、保护、受控更新与控制恢复 | 顺便更新驱动、系统或其他设备 |
| 询问目录体积/能否外置 | 体积分析或存放方案 | 删除、迁移、压缩历史证据 |
| Git 提交/推送 | 只按本轮明确仓库与范围操作 | 此后永久拥有 Git 写权限 |

交流要求：先给直接结论，再解释实际影响和证据；区分事实、推断、建议和未知项。长任务提供简短实质更新。不要反复确认已经明确授权的常规步骤，也不要将可自动完成的操作推给用户。

##### 3.1 开发执行者和模式

- 用户使用过 DeepSeek Harness 和基于 `dsh-orb-cordis` 改造的电脑操作插件。插件第一版已开发完成，曾用于 rightpad 任务；这不等于当前会话可以修改 Harness 或插件。
- 用户也把范围明确的修复交给 Codex。
- 每次写提示词，应说明执行者、工作目录、执行模式、推理强度和速度建议，并解释必要取舍。
- 最近三项可靠性任务的建议是：**Codex / Local / 默认执行模式（非仅 Plan）/ High / 标准速度 / `C:\rightpad`**。
- 上一条是任务建议，不是永久锁定模型，也不是自动授予 Full Access 或切换权限的指令。
- DeepSeek 的具体模式应结合其实际界面与任务判断；不要凭空写一个未经核实的模式名。
- 不承诺某个额度必然能完成几小时任务。

##### 3.2 实际测试由用户完成

用户负责游戏内的实际操作和验收。普通开发、排查和阅读交接文档沿用这一约定。用户明确发起的倒计时对照采用第 3.3 节的分工，Codex 执行当轮约定的左手机动作。

优先用 fake 输出、隔离端口和回环通信验证故障。用户自然使用产生的日志用于只读分析，真人验收按用户实际反馈记录。故障复现不要求用户用第二根手指或切断正在使用的输入链路。

##### 历史记录 3.3 桌面倒计时游戏对照

倒计时用来提示双方何时操作。每轮的测试内容、倒计时长、按住多久、何时松开或单击、由谁操作及要观察什么，都可按用户最新要求随时调整，屏幕提示也随之更新。用户只说“再来一次”时，沿用上一轮安排；同时提出改动时，按新要求执行。用户玩窗口模式时偏好把提示放在桌面右上角，也接受屏幕中间。提示窗保持游戏焦点，开始前给用户留出切回游戏的时间。

**历史示例：《地平线》的 MOVE 对照。** 当时约定倒计时 10 秒、按住 5 秒、松开后等 10 秒再单击。该轮先核对左手机上的 MOVE 位置，等手机连接且游戏在前台后开始计时。Codex 通过 ADB 操作左手机，用户用右手选向、跳跃和转视角。下表记录该轮实际安排。

| 从倒计时开始 | Codex 与屏幕提示 | 用户操作与观察 |
|---|---|---|
| 0–10 秒 | 显示 10 秒倒计时。 | 切回后保持游戏在前台，让人物站定。 |
| 10–15 秒 | 按住左手 MOVE 5 秒，提示选方向。 | 看到虚拟摇杆后，用右手在 rightpad 上向上滑，选定前进方向。 |
| 15–20 秒 | 松开 MOVE，提示“测跳跃”。 | 先看松手后能否持续前进，再按一次右手跳跃，观察能否起跳、落地后是否继续走。 |
| 20–25 秒 | 提示“移动鼠标”。 | 单独用右手转视角，观察前进是否中断；若停步，留意鼠标静止后是否恢复。 |
| 约 25 秒 | 距松开 MOVE 已过 10 秒，单击一次 MOVE 停车。 | 观察人物是否停下。 |

普通 × 按键另按当轮指定时长按住再松开。例如《赛博朋克 2077》测的是按住 × 前进期间的右手动作。这类对照的起止点按普通按键记录，MOVE 的松手锁定和点按停车仅适用于 MOVE 轮次。

**记录和收尾。** 记下游戏、Steam Input 布局中的实际绑定、左右手输出方式，以及当轮所测动作的关键时间。例如测 MOVE 时记录按下、锁定和停车。测 W 与空格时，对齐两键的按下和释放，查看跳跃发生时 W 是否仍保持。日志说明接收器或 Windows 收到了什么，人物能否前进、跳跃落地、转视角和停车由用户看画面确认。若游戏失去焦点或连接中断，结束该轮并释放测试按键。若临时切换了左手接收器，结束后恢复原接收器，核对左手机重新连接和右手正式接收器状态。最近一次的[倒计时工具源码](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonMove-1795669785183/Program.cs)、[MOVE 日志](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/trace.log)和[W 与空格采样](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/key-states.log)可供参照。

**近期复测的程序路径。** 早期从不同临时目录启动测试接收器时，Windows 按 EXE 完整路径匹配防火墙规则，曾在倒计时前重复弹窗。11 月 26 日的统一版候选试用已在独立恢复保护下沿用正式 EXE 路径。每轮日志单独保存，按实际连接和进程身份确认就绪后再开菜单或开始倒计时。

#### 历史记录 4. 可能中断输入时的恢复要求

##### 4.1 影响输入前先准备

停止 Receiver、替换正式程序、更新 Android 或改变重要配置前，应按任务准备：

- 当前现场程序、依赖、APK、设置和布局的可用备份。
- 核对后的恢复路径、运行环境、脚本及依赖。
- 能独立于 Receiver、Android App、当前终端和 agent 会话继续工作的保护。
- 在真实独立环境中验证保护能启动并找到正确备份，之后才进入可能断开输入的窗口。

不能用“脚本写好了”“任务注册成功”代替独立环境验证。不能要求已经失去控制的用户再启动保护。

##### 4.2 证据强度要分开

| 实际完成的事情 | 可以声称的结论 |
|---|---|
| 语法、路径和哈希检查 | 离线预检满足条件 |
| 独立计划任务执行预检 | 该独立环境能启动并完成预检 |
| 用模拟条件测试恢复决策 | 决策分支符合设计 |
| 部署后独立检查健康并退出 | 健康放行分支成功 |
| 真正替换旧版、启动并恢复操作 | 对应场景的真实恢复成功 |

真实回滚只按实测记录。故障夹具和健康放行各有独立证据，可在正常控制链路之外验证恢复决策。

##### 4.3 运行实例与控制恢复

- 若开发中暂时断开右手 rightpad，执行者应在本轮结束前恢复右手手机与 Receiver 的连接及桌面输入。若候选版本无法恢复控制，使用已验证可用的版本恢复。用户重新能用右手移动光标、点击桌面，是实际控制恢复的判断依据。
- 持久 Receiver 应通过批准的独立启动方式运行，避免继承 agent shell 的终止生命周期。
- 日常版自带独立进程 `Rightpad.Recovery.exe`。维护时优先从托盘选择 **Exit**，在确认框里点「退出接收器」。若脚本需要强制停止某个日常实例，先核实正式路径、会话、PID 与创建时间，打开该实例的 `Local\rightpad.Receiver.PlannedExit.<PID>.<创建时间的 Windows FILETIME>` 事件并置位，停止接收器，等待其守护进程退出，再替换文件。主动终止接收器来测试崩溃恢复时保留守护。版本切换仍按本节建立独立的旧版恢复保护。
- 核对实际 PID、创建时间、EXE 路径、DLL 哈希、当前用户、与 explorer 对应的交互 Session、Medium 权限和 Default 桌面。
- 停止旧实例后核对退出及 UDP 50000／50001 释放，再核对新实例和监听归属。
- EXE apphost 哈希可能不随 C# 代码改变，必须核对 Receiver DLL。
- Connected、进程存在、窗口响应、零输出失败均不能单独证明用户已恢复实际控制。
- 涉及的正式设置、布局及临时绑定应恢复；临时观察器和保护任务按本轮范围收尾，恢复包保留。
- 如果真人操作由用户验收，明确写待验收，不把只读快照写成全面通过。

#### 5. 主要路径与运行依赖

两个项目的本地源码目录都直接位于 **C 盘根目录 `C:\`**。

| 项目 | 本地源码目录 | GitHub 仓库地址 |
|---|---|---|
| rightpad（两部手机与统一接收器） | `C:\rightpad` | [rightpad 仓库](https://github.com/zhqxbmgit/rightpad) |
| LeftPad（旧左手操作参考） | `C:\leftpad` | [LeftPad 仓库](https://github.com/zhqxbmgit/leftpad) |

| 类别 | 位置或说明 |
|---|---|
| 当前推荐开发入口 | `C:\rightpad\tools\Invoke-Development.ps1` |
| 外部产物根配置 | `C:\rightpad\artifact-root.txt`，当前默认 `C:\rightpad-artifacts` |
| Windows 安装版入口 | 安装完成后为 `C:\Program Files\rightpad Receiver\app\Rightpad.Receiver.exe`，从开始菜单打开 **rightpad Receiver** |
| 日常 Windows Receiver | `C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe`，实际使用 .NET 10，部署沿用原目录名 |
| 仓库版独立启动器 | `C:\rightpad\windows\tools\RightpadReceiverTask.ps1`，目标为上方正式 EXE |
| Windows 安装包构建入口 | `C:\rightpad\tools\Build-WindowsInstaller.ps1`，产物与重建步骤见 [Windows 安装说明](WINDOWS_INSTALLER.md) |
| 正式 Windows 设置 | `%LOCALAPPDATA%\rightpad\settings.json`；当前用户为 `C:\Users\zhq\AppData\Local\rightpad\settings.json` |
| Receiver 发现身份 | `%LOCALAPPDATA%\rightpad\receiver-id`，不是驱动许可 |
| 手机包名 | `com.rightpad.capture` |
| 手机主界面 | `com.rightpad.capture/.MainActivity` |
| 手机布局 | App 私有 `files/screen-controls.properties` |

核对 LeftPad 的实现时优先查看 `C:\leftpad`，版本以当轮分支和提交为准。用户指出 DeepSeek 不方便访问 GitHub。[LeftPad 连接说明](C:/leftpad/README.txt)

Windows 0.1.0.2 安装包随包提供 **.NET 10 Desktop 10.0.15**。目标电脑需由用户提前准备兼容的 libvirtualhid 驱动/Broker 和有效机器许可。仓库旧 .NET 8 包回退时使用其原有 Desktop Runtime。当前 Windows 源码目标是 `net10.0-windows`，构建基线由 `global.json` 固定到 SDK `10.0.404`。

当前工程以 Windows 11 x64 为目标。生产鼠标后端是 libvirtualhid Virtual HID Mouse；SendInput 仅为显式开发/诊断覆盖，不是生产自动降级。不能擅自升级驱动、Broker、许可组件或改变后端。

项目记载的已验证驱动/Broker 为 `2026.914.1218.10`，libvirtualhid 固定依赖为 `53e1a949fc0784af716b782ddfa6c647cafd1f05`。未来迁移或升级时重新做兼容性核对，不把此快照解释为“以后只要装最新版本即可”。

#### 6. 当前产品契约

##### 6.1 Mouse 与 M/C

- Android 采集原始触摸、历史样本和时间戳并传输。
- Receiver 拥有普通鼠标 Gesture、Motion、设置和输出。
- 新设置的默认模式为 M-R1，采用固定 M8 重建、直接重建位置、Q0-C 和 1 ms 输出机会，重建完成后释放，无 glide。1 ms 表示输出机会。
- 本机已保存 C-Z1。11 月 28 日 17:33 日常版实测为 C12、4 ms／250 Hz、Tau 20 ms、Amax 160000，使用既有 servo 与 true glide。[现场参数](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json)
- M-R1 的位置整形不使用保存的 Tau/Support；正式灵敏度按既有规则生效。
- Receiver 本地 M/C 选择与手机 Mode 按钮用途独立。
- 当前是可信局域网个人设备系统，不主动扩展认证、配对、PIN、账号、HMAC 等体系；现有报文格式、来源/run 关联与防卡住措施仍应保留。
- 触摸期间静止按住合法，不能用无 MOVE 超时自动释放。
- 普通 Touch DOWN/UP 原规则为三份，MOVE 一份；网络 UDP 不是必达传输。

##### 6.2 右手屏幕键与设置

- B 点按输出 B，上滑 Y，下滑 A。
- 原独立 X 区属于普通触控板，可点按或滑动。从这里落指后划过 M，仍然移动鼠标。旧布局中的 X 坐标可以保留，手机只加载 B、M。
- 已接受的阈值、反馈和现场个人参数保留；不拿文档默认值覆盖用户当前值。
- 普通 tap 的最小保持机制与真正取消时的安全释放是不同语义。
- 统一 Save 采用磁盘成功后再发布正式设置；失败保留原正式值并提示。
- 布局试用是电脑草稿 → 明确试用 → 手机 60 秒期限 → 明确保留；否则回原现场布局。
- B3 的 3 秒未确认请求寿命不是将手机试用期改成 3 秒。

##### 6.3 Mode 单键与 Ring 菜单

- Windows 接收器在通用按键表中登记「攀爬模式切换」为 `ModeBindingKind.Climb`，保存键名为 `toggle`。设置保存用户选的绑定，接收器管理本次是否正在攀爬。重启接收器或任一手机断连后，M 回到已保存的普通用途。[按键表](../windows/Rightpad.Receiver/ModeBinding.cs) · [攀爬与退出判定](../windows/Rightpad.Receiver/ModeSession.Climb.cs) · [各入口的操作方法](RECEIVER_UI.md)
- Mode 单键用途支持键盘、手柄和鼠标左／右／中键，保留普通按钮和切换按住。手机静态 M 标签与 Receiver 本地 M/C 分别对应不同功能。
- Mode 还支持固定三区域手势。原地、一档、二档在正常 UP 时提交对应动作，二档可绑定打开／关闭 Ring。档位反馈按每个 MOVE 的起点与最终区域判断。[固定区域契约](MODE_FIXED_REGIONS.md)
- 菜单使用透明中心的六向 Ring，槽位顺序为上、右上、右下、下、左下、左上。菜单大小 50%～100%，每次调 5 个百分点。仅保存尺寸时，下次打开使用新尺寸，两种菜单入口共用该设置。[Ring 契约](MODE_SHORTCUT_MENU.md)
- 六向独立大按钮/Islands 已删除，旧外观值兼容为 Ring。
- 快捷菜单用途在有效 Mode DOWN 打开，固定区域用途由绑定 Ring 的二档正常 UP 打开。菜单已打开时，有效 Mode DOWN 手动关闭。
- 使用真实 Windows 系统光标；打开不跳光标，打开位置是固定锚点。
- 包含边界的中央 12 DIP 为中性区，无外圈上限，装饰间隙不阻断方向选择。
- 菜单打开时，已接纳移动只进入原 Motion → 量化 → Virtual HID 路径一次。**用户接受游戏收到导航位移。**
- 菜单点按在普通鼠标按键事件产生前分流，不能向游戏泄漏普通左键或双击拖动。
- 已绑定方向有效点按：一次按下，25 ms 脉冲完成释放后，通过原 Haptic Feedback v1 提交一次普通点击确认，然后关闭菜单。
- 未绑定方向有效点按：不输出键盘/手柄/普通左键，提交同样确认后立即关闭；不伪造按下、不等 25 ms。
- 中央区域：无动作、无确认、不关闭。
- 一次打开最多接纳一个有效槽位选择，已绑定和未绑定共用限制；没有原来的串行动作队列。
- 反馈为尽力而为，不等手机确认执行才关闭，不因失败重放按键。
- Mode DOWN 接纳后可在手机发出本地 PRESS。槽位动作后的普通点击确认是独立事件，含义和发送路径各自保留。
- 隐藏或受 ClipCursor 约束的系统光标不是菜单可用性否决条件；实际读取失败、显示区域/DPI 改变、租约及原生命周期故障仍会安全关闭并隔离旧输入。
- 不调用 SetCursorPos/ShowCursor/ClipCursor 制造私有导航，不加入游戏 Hook、注入或强制解除游戏约束。
- 菜单显示真实光标位置的白色主体、黑色轮廓箭头；箭头只读显示，不是另一套位置状态。
- 当前只有菜单窗口使用 SoftwareOnly，保留实际绘制机会跟随与已有时间统计，不改变全局绘制或 Motion。

##### 6.4 已有游戏反馈

用户曾在以下无边框游戏报告菜单打不开：瑞奇与叮当：时空跳转、地平线：西之绝境、毁灭战士：黑暗时代。

后续修复后用户报告“桌面正常，游戏可以点开，但看不见鼠标难选”；高亮能够变化。可见箭头随后交付。呈现节奏修正后《地平线：西之绝境》仍卡；菜单窗口 SoftwareOnly 版本部署后，用户明确反馈 **“明显改善”**。

这是具体版本、具体游戏的真人反馈，不等于所有游戏、独占全屏、反作弊或所有 DPI/多显示器都已验收。不要沿用“箭头问题仍完全未解决”的旧状态，也不能说全部游戏已经流畅。

#### 7. 2026-10-23 三项输入可靠性修复（历史交付）

状态：**实现、隔离构建、适用回归、独立恢复保护下的两端部署完成；本讨论会话已只读复核，工程交付可接受。真人操作体验仍待用户日常确认。**

##### 7.1 普通接触明确取消

原缺口：ACTION_CANCEL 或 pointer 异常在手机本地结束接触，没有普通 Touch 取消线事件；Receiver 静默超时只诊断，heartbeat 可能维持旧拖动。

当前实现：

- `stopCapture`、ACTION_CANCEL、多指/pointer 异常、暂停、目标变化和关闭接入取消收尾。
- 新增 UDP 50000 上 22 字节 v2/type9；身份包含 sender run、session、原 DOWN sequence、取消 sequence 边界。
- type9/RPTC 是这轮明确授权并已部署的必要扩展；旧文档“普通 Touch 无取消线事件”的历史描述不构成回退新实现的理由。
- 取消边界取自原 Touch 顺序域；既有普通 Touch 与 heartbeat 的字节含义未改变。
- UDP 50002 新增独立 28 字节 `RPTC` ACK，精确回显取消身份；没有借用普通 UP 或 RPHF。
- Receiver 先推进顺序围栏，再清理对应 Motion、Gesture、双击资格、排队点击和已保持左键。
- 取消不生成普通 click、菜单槽位动作或点击确认；type9 对菜单只清该 Touch 资格，不自行执行槽位。Mode 本身的取消仍是独立生命周期。
- 重复取消幂等；旧 run、错误来源、旧接触、迟到取消不释放新接触；取消先于 DOWN 到达也能防止旧接触复活。
- Android 最多一项待确认取消，等待时禁止新 capture，每 100 ms 最多尝试一次，窗口 1500 ms。
- ACK 耗尽后停止旧路由流量，安排同目标新 sender run 并重置相关事务缓存；若 UI 或通信不能恢复，不再以旧 heartbeat 续命，由既有 2000 ms presence 超时收尾。
- 上述时间是机制配置，不是任意网络/系统调度下的硬实时保证。

**仍未解决：正常 UP 所有 UDP 副本在网络中丢失，而 Android 没有明确取消的情况。不能宣称本轮解决所有丢包或任意故障下立即释放。**

##### 7.2 共享反馈监听恢复

- 原监听线程在同目标、同 sender run 下重建 socket。
- 退避为 100/200/400/800/1600/2000 ms，封顶，不启用 SO_REUSEADDR。
- identity 和 socket 接收代次都校验；失败 socket 的旧 UI 工作作废。
- socket 重建不重配 HapticFeedbackGate，保留已消费点击去重与期望 UP 身份。
- 覆盖原 RPHF、Controls 配置、健康状态、布局、Mode 回复及新取消 ACK。

##### 7.3 heartbeat 失败后的 Touch

- 首次 heartbeat 尚未成功：保持原接入门槛，显式安全放弃旧队列，必要时建立取消围栏，不等网络恢复后补发旧动作。
- 至少成功一次后的周期性 heartbeat IOException：当前有效 Touch 仍尝试发送，保持 DOWN/UP 三份、MOVE 一份。
- 没有无限 Touch 缓存或新 Touch 重传队列；Touch 自己的发送失败仍为 best-effort。

##### 7.4 验证与部署

| 项目 | 实际记录 |
|---|---|
| Windows 最终 Release | 0 警告、0 错误 |
| Windows 全量回归 | 785/785，通过数是该版本结果 |
| Android 主机 | 26 个 main 测试类全部成功；新增可靠性故障组 3/3 |
| Android 构建/lint | assembleDebug、lintDebug 成功，0 error、14 warning |
| 故障验证 | fake 输出、隔离动态端口和 loopback，非生产故障注入 |
| 更新顺序 | 先 Receiver，确认旧 Android 自然重连，再更新 Android |
| 独立保护 | Task Scheduler 真实环境预检、布局临时夹具字节写回、五种决策演练、独立健康放行 |
| 实际双端回滚 | **未执行** |
| 控制观察 | 被动观察自然移动和点击确认；有效只读按键/XInput 快照无保持 |
| 真人验收 | 双击拖动、实际取消释放、反馈体感和游戏仍待确认 |

部署前旧 PID 19128 没有可用可见主窗口。执行者按进程身份精确核对后终止残留，再更新；报告没有声称优雅退出。正式旧目录保留为 hold。

保护 ready 早于 armed 和部署；三个本轮临时预检/决策/Guard 任务已撤销，正式 Receiver 独立任务继续运行。没有真实回滚，不把预检、夹具或健康放行冒充为真实恢复。

#### 7A. 2026-10-23 Mode 单键鼠标键：**已部署（P2）**

P2 交付时已完成实现、Release 构建、全量回归、原生隔离构建、旧版备份、独立保护预检、
部署演练与正式部署。P2 已停止当时的旧实例（PID 24940）并
由批准启动器启动新实例（PID 10808，Receiver DLL `ADF44E…`、原生桥接 `21A555…`）。
正式 `settings.json` 与手机布局未被改动。

范围：只给 Mode“单键绑定”增加鼠标左键、右键、中键（滚轮按下），普通按钮与切换
按住；Ring 六个槽位继续不接受鼠标；无协议/字段/端口/Android 改动。

关键实现：

- `ModeBindingKind.Mouse = 3`（只追加），稳定标识 `left`/`right`/`middle`；
  非法或含鼠标槽位的配置整体回退为未绑定，不误输出其他按钮。
- 新增 `MouseButtonMerge`：触摸板 Gesture 与 Mode 各自持有按键贡献，同一个生产
  Virtual HID Mouse 输出 OR 后的有效状态；只有有效状态变化才提交边沿；一方释放
  不解除另一方仍需要的键。左/右/中可同时保持；移动报告保留按键状态。
- 原生桥接增量 `rightpad_vhid_mouse_api_version=1` 与
  `rightpad_vhid_button(handle, button, down)`（0 左/1 右/2 中），旧左键与
  mouse/gamepad ABI2 入口不变；桥接缺少扩展时右键/中键明确报错，左键仍可用。
- 普通 Touch 取消只撤销触摸板贡献，不清除有效 Mode 切换保持；Mode 自身
  CANCEL/租约/presence/run 变化才清除。

验证数字（时点）：Windows Release 0 警告 0 错误；全量回归 **796/796**（新增 11 项）；
原生 `bridge_tests` **773** 项通过。P2 部署：guard 由部署脚本异步启动并 ready，
armed→停旧→完整包替换→批准启动器启动→自然重连→60 s soak（19 次复核）→release，
guard 健康放行后注销本轮 guard 任务；未触发回滚。真实桌面鼠标右键/中键输出、游戏
手感、真人盲操作与真实回滚仍未验证。

交付与证据入口：

- [鼠标键交付报告](C:/rightpad/docs/MODE_MOUSE_BUTTONS_DELIVERY_20261023.md)（含 §7A 修正与 §7B 实际部署）
- 任务目录：`C:\rightpad-artifacts\test-results\20261023-mode-mouse-buttons`
- 旧版完整备份（保留）：`…\recovery\backup-20261023-194403-146`
- 旧版运行包 hold：`C:\rightpad\windows\Rightpad.Receiver\bin\Release\.hold-mode-mouse-buttons-20261023200532643`
- 部署证据：`…\evidence\deployment-armed.json`、`deployment-release.json`、
  `guard-released.json`、`cleanup.json`、`post-deploy-verification.json`
- 部署脚本：`…\recovery\DeployRound.ps1`（默认 DryRun；`-StartGuard` 自启保护）
- 本轮 guard 任务已注销；`Rightpad Receiver Dev` 仍在运行。

用户后来明确确认鼠标单键绑定通过。真人验收记录以该反馈的具体范围为准。

#### 8. 当前正式版本与现场快照

##### 2026-12-04 左手 MOVE 三款去掉箭头背后的圆形光晕

19:23:12 核对，日常接收器 PID 14640 持有 UDP 50000 和 50001，恢复守护 PID 30344。用户当前选用 17 号极光双弧舵。两部手机在更新前后各完成一次同向右推，箭尖亮色区域均到达距圆心 80 像素处，Xbox 输出均为 (32767, 0)。箭头旁同一处 3×3 像素与桌面背景的最大 RGB 通道差从 31 降到 0。松开三星锁向、再次点按回中，以及小米移动 406 像素和普通单击均已实测，正式设置与升级前逐字节一致。连续观察 64.2 秒，鼠标和手柄输出失败均为零，临时恢复任务已注销。[日常版实测](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/final.json)

三款共 12 张更新前后画面中，所有变化都落在原圆形渐变范围内。Windows 回归 914/914 通过。[像素对照](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/no-halo/comparison.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/windows-tests.log)

##### 2026-12-04 左手 MOVE 三款 2.5× 箭头进入日常版

18:53:49 核对，日常接收器 PID 14808 持有 UDP 50000 和 50001，日常恢复守护 PID 27860。当前设置按 Windows 系统光标选向，使用 Xbox 左摇杆和默认的 13 号烟熏光锥环。正式配置与升级前逐字节一致。200% 缩放的桌面实测中，三星按住 MOVE、小米向右滑，Windows 光标移动 406 像素，菱形箭头指向右方，Xbox 读数为 (32767, 0)。松开三星后锁向，再点回中。小米随后移动桌面光标 406 像素并完成普通单击。连续观察 64 秒，鼠标和手柄输出失败均为零，临时恢复任务已注销。[日常版验收](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-daily-r1/final.json) · [桌面实拍](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-daily-r1/input-daily/move-active.png)

三款的静止、部分推量、满推和 WASD 斜向共 12 张原生画面已与浏览器定稿逐张对照。Windows 回归 914/914，通过了界面切换、磁盘保存与重载、按住时保存外观以及行走锁定测试。双发送器还分别走通了 C-Z1 和 M-R1。[12 张画面对照数据](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/move-canvas-comparison/comparison.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/dual-phone-loopback.log)

##### 2026-12-04 左手 MOVE 新增 Windows 系统光标选向

12:45:43 核对，日常接收器 PID 20756 持有 UDP 50000 和 50001，守护 PID 17596。小米向左移动真实 Windows 光标 406 像素，同一份正式 DLL 的隔离测试读到位移 (−406, 0)、左摇杆 (−32768, 0)，松手锁向，原地点按回中。日常小米移动和普通单击通过，连续检查 64.5 秒，鼠标和手柄输出失败均为零，设置文件与升级前逐字节一致，临时保护任务已注销。[日常验收](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-daily-r2/final.json) · [Windows 回归 913/913](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-r2/evidence/dual-phone-loopback.log)

##### 2026-12-04 左手 MOVE 缩短换向行程

00:37:48 核对，日常接收器 PID 15528 持有 UDP 50000 和 50001，日常恢复守护 PID 10100。三星按住 MOVE 时，小米向右滑 28 像素，再向右滑 19 像素，两次均测得摇杆头停在右侧 34 像素、Xbox 向右满幅。随后向左滑 17 像素，摇杆头到左侧 34 像素、Xbox 向左满幅，松开三星锁住向左，再点一次回中。小米随后正常移动光标 406 像素并完成普通单击。连续检查 64.6 秒，鼠标和手柄输出失败均为零，日常设置与更新前逐字节一致，临时任务均已注销。[正式验收](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-daily-r1/final.json) · [Windows 回归 914/914](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-r2/evidence/windows-tests.log) · [两种运动模式的双发送器回环](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-r2/evidence/dual-phone-loopback.log)

##### 2026-12-04 恢复 Rightpad 原尺寸摇杆

00:22:56 核对，日常接收器 PID 31592 持有 UDP 50000 和 50001，日常恢复守护 PID 30288。正式程序包与缩小前的备份逐字节一致。小米 14 移动光标 406 像素并完成一次普通左键单击。连续观察 64.6 秒，鼠标和手柄输出失败均为零。设置与恢复前逐字节一致，两部手机的应用和小米布局已核对，临时任务均已注销。[实机与程序包核对](C:/rightpad-artifacts/test-results/20261204-left-move-original-size-daily-r1/final.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261204-left-move-original-size-r1/evidence/windows-tests.log)

##### 2026-12-04 左手 MOVE 摇杆尺寸日常版

00:06:58 核对，正式接收器 PID 31120 持有 UDP 50000 和 50001，日常恢复守护 PID 30764。三星按住 MOVE 时已采集升级前后的实机画面。升级后小米移动了 406 像素并完成一次普通左键按下和松开。连续观察 64.1 秒，鼠标、手柄输出失败均为零。正式设置与升级前逐字节一致，两部手机的应用和小米布局已核对，本轮临时任务均已注销。[正式验收](C:/rightpad-artifacts/test-results/20261204-left-move-legacy-size-daily-r4/final.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261203-left-move-legacy-size-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261204-left-move-legacy-size-daily-r4/recovery/backup-20261204-000441-118/)

##### 2026-12-03 晚间左手「烟晶透镜」日常版

23:28 核对，正式接收器 PID 19296 以普通开机命令启动，日常恢复守护 PID 31032。正式 DLL 与已确认的试用版逐字节一致，SHA-256 以 `F1A81FD718D8` 开头。新实例使用原日常设置，小米 14 实测移动 406 像素并完成一次普通左键单击。连续观察 64.7 秒，鼠标和手柄输出失败均为零。两部手机的应用版本、小米布局和右手角色均已核对，试用和升级的临时计划任务已注销。[正式验收](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/final.json) · [已确认版本的双机开环实测](C:/rightpad-artifacts/test-results/20261203-left-ring-bright-face-hands-on-r1/input-trial/input-smoke.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261203-left-ring-bright-face-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/recovery/backup-20261203-232251-835/)

##### 2026-12-03 通用攀爬切换键日常版

12:23 验收时，正式实例 PID 21192、日常守护 PID 27072，两部手机已连接。旧 PID 32440 已退出并释放端口。正式 DLL 的 SHA-256 以 `F12B51D737AA` 开头，升级前后设置文件的 SHA-256 均以 `982CB29B4B32` 开头。正式实例连续观察 64.3 秒，鼠标与手柄输出失败均为零。本次升级保留用户已保存的全部键位和菜单槽位。[日常版验收](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/final.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261203-general-climb-output-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/recovery/backup-20261203-122016-567/)

##### 2026-12-03 左手菜单切换攀爬日常版

11:51 验收时，正式接收器 PID 32440、守护 PID 4248。正式 DLL 的 SHA-256 以 `4D76FCC9C76D` 开头，日常设置以 `9D99C0695F14` 开头。正式实例连续观察 64.3 秒，鼠标与手柄输出失败均为零。首次升级预检在切换前因空白窗未能确认光标位置而停止，调整测试窗定位后完成验收。旧版恢复包包含固定 M 左右攀爬时的程序与设置。[当前构建](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-r3/candidate/Release/) · [日常版验收](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/recovery/backup-20261203-114902-135/)

##### 2026-12-03 凌晨固定 M 左右攀爬日常版

验收通过的 Windows 构建为 `20261203-climb-horizontal-r1`，日常部署为 `20261203-climb-horizontal-daily-r1`。正式 DLL 的 SHA-256 以 `E87F10075F3B` 开头。需要复原此次升级前的版本时，恢复包对应 12 月 2 日的四向攀爬日常版。[当前构建](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-r1/candidate/Release/) · [日常版验收](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/recovery/backup-20261203-000539-706/)

##### 2026-12-01 驾驶模式日常版

23:54 核验时，接收器 PID 为 25488，日常守护 PID 为 27104，UDP 50000 和 50001 均由该接收器监听。正式 DLL 的 SHA-256 以 `D870B806633A` 开头，两机 APK 均以 `AFB6E5C8F7D9` 开头。连续观察期间取得 57 个独立快照，鼠标和手柄输出失败均为零。恢复目录保留升级前的 Windows 日常版、设置、手机安装包和小米布局。[验收记录](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/recovery/)

##### 2026-11-29 右手移除独立 X 键

19:04 完成日常版验收。Windows 正式主 DLL 的 SHA-256 以 `FF43B847FE08` 开头，两部手机安装的 APK 均以 `07467C8EE828` 开头。升级前后接收器设置与小米布局逐字节一致。构建通过 887 项 Windows 回归、Android 单元测试和双手机隔离回环。[最终核对](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/final.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/android-jvm.log) · [双手机回环](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/dual-phone-loopback.log)

在小米原 X 区内，从 `(254, 1653)` 向左滑到 `(235, 1653)`，Windows 光标向左移动 406 像素。随后轻点原位置，空白测试窗口收到一次鼠标左键按下和松开。期间 80 次手柄采样都没有按键，结束时左键已释放。[小米输入记录](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/input-daily/input-smoke.json) · [升级前画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-before.png) · [升级后画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-daily.png)

##### 2026-11-29 右手 Mode 按住开火滑动瞄准

16:58 完成日常版验收。正式设置仅将 `modeControl.purpose` 从 0 改为 3。原单键绑定 Xbox X 保留，左手仍用 B，双击间隔 300 毫秒。小米沿用原布局、横纵灵敏度 12 和 C-Z1 的 250 Hz 配置。两部手机安装相同 APK，SHA-256 以 `74DEA06B0F05` 开头。[最终核对](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/final.json) · [新旧包与设置备份](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/recovery/)

小米在空白测试窗口从 M 内横坐标 908 滑到 929，跨过右边界 913。鼠标左键保持 959.2 毫秒，按住期间光标移动 474 像素，抬手后释放。单点 M 收到一组按下、松开。普通触控板也完成移动 406 像素和一次完整单击。C-Z1 和 M-R1 的双发送器回环均已验证左手保持 W 时右手可开火跟瞄。游戏内的配合与手感留待真人验收。[小米桌面记录](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/input-daily/input-smoke.json) · [双发送器回环](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-r2/evidence/dual-phone-loopback.log) · [889 项 Windows 回归](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-r2/evidence/windows-tests.log)

##### 2026-11-28 总览双手机连接灯

23:46 完成日常 Windows 构建 `20261128-overview-phone-lights-r1` 的验收。两项独立任务在交互桌面核验备份和旧版小米输入，23:44:50 确认布防后才切换。新接收器 PID 19028。三星「左手控制」和小米「右手触控」卡片各有一盏绿灯，旁边分别显示「左手机已连接」「右手机已连接」。[日常总览实图](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png) · [布防回执](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/armed.json) · [Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-r1/candidate/Release/) · [887 项 Windows 回归](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-r1/evidence/windows-tests.log)

新版在空白测试窗口收到小米向左移动 **405 像素**，随后收到一次普通左键按下和松开。连续观察 60.3 秒、37 次采样，鼠标和手柄输出失败均为零。正式设置、小米 APK 和布局与备份一致。左手当前为 **B**，双击间隔 **300 毫秒**。两项临时保护任务已注销，日常守护进程运行中。[小米实测](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/input-daily/input-smoke.json) · [最终验收](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/recovery/backup-20261128-234200-029/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览绿色电池图标

Windows 构建 `20261128-overview-battery-icon-r5` 使用船坞主题的薄荷绿（`#81D6AF`）绘制电池轮廓和填充。百分比使用白字，电量未知时显示空轮廓和「—」。日常版打开总览和手动刷新时，均实测三星 32%、小米 96%，与两部手机当时的系统读数一致。[实机总览](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/overview-live.png) · [双机读数](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/features-accepted.json)

前两轮更新在总览验收时自动回退。修复百分比的辅助功能读取并通过 887 项 Windows 回归后，在独立保护下更新日常版。新实例 PID 18036，主 DLL 的 SHA-256 以 `BFA2199967E3` 开头。小米使光标左移 406 像素，普通左键按下、松开各一次。连续 60 秒连接正常，鼠标与手柄输出失败均为零。临时保护任务已注销。[Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-r5/candidate/Release/) · [回归结果](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-r5/evidence/windows-tests.log) · [日常版验收](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/recovery/backup-20261128-202339-151/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览按需读取电量

19:33 验收日常 Windows 构建 `20261128-battery-on-demand-r1`，主 DLL 的 SHA-256 以 `EC8E5D5041D8` 开头。打开、切回总览或点「刷新电量」时，接收器通过现有发现协议各取一次读数。实机三次均显示三星 38%、小米 85%，与当时两机的系统读数一致。切到左手页的 3 次探测、收至托盘后的 4 次探测均没有请求电量。[实机总览](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/overview-live.png) · [前台与切页核验](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/features-accepted.json) · [托盘核验](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/background-offers.json)

887 项 Windows 回归通过。前两次预检因 Windows 搜索占据前台，在停止旧实例前中止。第三轮在独立保护下实测小米移动和单击后切换，新实例 PID 26880。升级后小米令光标左移 406 像素，空白窗口收到一次普通左键按下与松开。连续 60.2 秒连接健康，鼠标与手柄输出失败均为零。接收器已收回托盘，临时保护任务均已注销。两机沿用原 APK，已核对正式设置、小米布局与登录启动项。[Windows 候选](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-r1/evidence/windows-tests.log) · [最终验收](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/recovery/backup-20261128-193126-979/) · [两机当前 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览实时电量

19:09（北京时间）收尾时，Windows 日常构建为 `20261128-overview-battery-r1`，主 DLL 的 SHA-256 以 `AE7F93B8BB19` 开头。三星左手和小米右手均已安装同一签名 APK，SHA-256 以 `6C19179F7E10` 开头。总览两张卡片分别显示「电量 41%」和「电量 80%」。数值是当时的系统读数。之前的电脑低电量弹窗已移除，托盘退出和诊断停止的确认继续生效。[Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-battery-r1/candidate/Release/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk) · [实机总览](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/overview-live.png)

验收时临时把三星读数设为 14%、小米设为 9%，总览分别更新，未出现桌面提醒，随后两部手机均恢复真实系统读数。三星离开前台后自己的卡片显示「电量 —」，小米仍显示「电量 80%」，三星返回后读数自动恢复。[两部手机与总览的对照](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/features-accepted.json)

切换前两个独立任务在交互桌面核对备份，并实测小米移动和普通单击后布防。更新后小米令 Windows 光标向左移动 406 像素，空白窗口收到一次左键按下和松开。新接收器 PID 10864，连续观察 61.6 秒，鼠标和手柄输出失败均为零。正式设置、300 毫秒双击间隔、小米布局和登录启动项核对通过。临时任务已注销。[最终验收](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/final.json) · [升级前 Windows 程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/backup-20261128-190615-485/) · [三星原 APK 与配置](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/samsung/) · [小米原 APK 与布局](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/xiaomi/)

上一轮保护在实机总览截图时因旧脚本的弹窗尺寸限制触发回退。两机原 APK 和旧接收器恢复后，小米已通过移动和单击。最终轮次按实际窗口尺寸截图，并独立核验电量与输入。[实际回退记录](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r3/restored-both.json) · [回退后的小米输入](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r3/restored-input.json)

##### 2026-11-28 停止确认与手机低电量提醒

本次 17:33 记录为上一版历史快照。停止接收器的确认继续使用，电量显示已在当日晚些时候移入总览。

11 月 28 日 17:33（北京时间）收尾时，正式接收器 PID 为 15924，守护进程 PID 为 23608。接收器在交互会话 3 的 Default 桌面持有 UDP 50000 和 50001。后续操作以当时正在运行的实例为准。日常 EXE 的固定位置见第 5 节。[正式路径](#5-主要路径与运行依赖) · [部署与文件校验记录](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json)

| 对象 | 本次验收的文件 | 升级前的恢复资料 |
|---|---|---|
| Windows 接收器 | 构建 `20261128-stop-battery-r1`，主 DLL 的 SHA-256 以 `44036676DEC3` 开头。[构建目录](C:/rightpad-artifacts/test-results/20261128-stop-battery-r1/candidate/Release/) | [旧程序、settings.json 与备份清单](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/backup-20261128-172609-773/) |
| 三星和小米 | 两机安装相同的 APK，SHA-256 以 `E98A81F7E241` 开头。[本次 APK](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/candidate/rightpad.apk) | [三星原 APK 与配置](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/samsung/) · [小米原 APK 与触控布局](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/xiaomi/) |

17:31 在日常接收器的「诊断」页打开停止确认框，焦点位于「继续运行」。弹窗打开时，小米在空白窗口将光标向左移动 405 像素并完成一次左键按下和松开。点「继续运行」后，Windows 进程与本次接收保持运行。在隔离环境明确点「停止」后，测试程序可以重新绑定原端口。885 项 Windows 回归通过。[弹窗实测](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/features-accepted.json) · [小米输入](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/input-daily/input-smoke.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261128-stop-battery-r1/evidence/windows-tests.log)

在两部实机上分别临时模拟三星 15% 和小米 14%，电脑显示对应手机名、左右手与百分比。提醒显示约 6 秒，可以点透，前台焦点保持不变。两机各观察超过 12 秒，均只提示一次。随后恢复系统电量读数（三星 51%、小米 77%）。此次在 Windows 桌面验收，独占全屏游戏中的可见性尚无实测记录。Android 全套 JVM 回归通过，其中发现协议检查 311 项。[三星提醒](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/samsung-warning.png) · [小米提醒](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/xiaomi-warning.png) · [Android 回归](C:/rightpad-artifacts/test-results/20261128-stop-battery-android-tests-r2/evidence/android-jvm.log)

升级前已验证独立恢复与小米输入。升级后两机安装同一签名、同一哈希的新版 APK，三星处于左手、小米处于右手。连续观察 61.7 秒、33 次采样，鼠标和手柄输出失败均为零。正式设置逐字节一致，保留 B、300 毫秒及小米原布局。两项临时恢复任务均已注销。[最终记录](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json) · [升级前接收器、设置和两机备份](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/)

##### 2026-11-28 三星泊位灯显示当前按键

16:43 更新日常 Windows 接收器和三星 Galaxy S21。电脑在「左手」页选中 MOVE、尚未保存时，三星继续显示「当前按键 B」。保存后手机自动显示「MOVE · Xbox 360 左摇杆」。再保存 B 后，两端恢复原设置。三星重新连接期间，同一 Windows 实例继续接收小米右手输入。[三星实机验收](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/beacon-accepted.json) · [Windows 883 项回归](C:/rightpad-artifacts/test-results/20261128-left-binding-r2/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261128-left-binding-android-tests-r1/evidence/android-jvm.log)

两条独立任务在更新前核对备份并验证了小米移动和单击。升级后小米使 Windows 光标向左移动 406 像素，普通单击产生一次按下和松开。连续观察 61.6 秒，鼠标和手柄输出失败均为零。日常设置与升级前逐字节一致，双击间隔 300 毫秒。小米 APK、布局和 Windows 登录启动项均已核对，临时保护任务已注销。[最终记录](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/final.json) · [升级前接收器和手机备份](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/recovery/)

##### 2026-11-28 托盘退出确认

在两项独立回退保护下更新日常版后，从正式接收器的托盘菜单选 **Exit**，验证了隐藏主窗口时的真实弹窗。默认焦点落在「取消」，窗口打开期间，小米将 Windows 光标向左移动 **406 像素**，普通单击产生一次按下与松开。点「取消」后弹窗关闭，接收器与守护进程均继续运行。882 项 Windows 回归通过，包含真实 WPF 弹窗的默认回车、Esc、关闭、取消与明确退出路径。[弹窗确认记录](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/dialog-accepted.json) · [小米实测](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/input-daily/input-smoke.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/recovery/backup-20261128-161815-564/)

16:22 最终复核时，小米仍已连接，连续观察 60.26 秒，37 次采样中鼠标和手柄输出失败均为零。正式设置与升级前逐字节一致，两项临时回退任务均已注销。[最终验收](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/final.json)

##### 2026-11-28 日常接收器自动恢复

16:03 在已布防的两项独立任务保护下，强制结束新版正式接收器 PID **34004**。它的产品守护进程 **16540** 是新接收器 **21376** 的父进程。55 毫秒后观察到新进程，1.544 秒后确认小米连接与输出后端正常。新实例收在托盘，由 **11616** 继续守护。实测小米一次滑动让 Windows 光标向右移动 **405 像素**，随后一次普通单击产生一对按下、松开事件。连续观察 **60.09 秒、37 次**，鼠标与手柄输出失败均为零。16:04 收尾时两项临时任务已注销，正式设置与切换前逐字节一致，登录启动项、小米 APK 与布局均已核对。[故障恢复时间线](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/product-recovery.json) · [小米输入](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/input-daily/input-smoke.json) · [最终复核](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/final.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/recovery/backup-20261128-160008-021/)

日常版每次意外退出后可自动重开一次。恢复后的实例连续运行满 60 秒即重新具备恢复资格。托盘 **Exit** 表示主动退出。普通关闭窗口收至托盘，小米单独断网按原流程重连。881 项 Windows 回归已通过，包含隔离进程连续崩溃、明确退出、维护停机和注销判断。[接收器行为](RECEIVER_UI.md) · [测试记录](C:/rightpad-artifacts/test-results/20261128-daily-recovery-r1/evidence/windows-tests.log)

##### 2026-11-28 舷标日常版

00:19:55，Windows 任务计划程序中的独立监护确认升级前小米移动和单击正常，备用恢复进程已就绪。00:20:26，接收器从 PID **11312** 切换到 **6712**。正式窗口返回的 32、64 像素图标与「舷标」逐像素一致。小米使 Windows 光标向左移动 **406 像素**，空白窗口随后收到一次左键按下和松开。连续观察 60.2 秒，鼠标和手柄输出错误均为 0。设置文件、登录启动项、小米 APK 和布局均与升级前一致。两个临时任务已注销，旧版恢复包已保留。[正式核对](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/final.json) · [小米实测](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/input-daily/input-smoke.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/recovery/backup-20261128-001857-765/)

##### 2026-11-27 日常版复核

**23:00 完成闭舱「分翼」与三视图升级。** 版本 `20261127-split-wing-r2` 通过 877 项 Windows 回归。第一次切换时，设置文件写出了三个原先省略的默认值，监护按文件哈希触发回退，恢复后小米移动和单击也已验证。逐项确认这三个值分别为 Xbox 360 左摇杆、自定义按键关闭、绑定为空后，使用新备份重新布防。22:58:57 从 PID **20220** 切至 **11312**。小米将 Windows 光标向右移动 **406 像素**，随后完成一次普通左键按下和松开。连续观察 **61.4 秒、35 次**，鼠标和手柄输出错误均为 **0**。临时任务已注销。最终设置文件与升级前逐字节一致，保留 MOVE、Xbox 360 左摇杆和 300 毫秒双击间隔。登录启动项、小米 APK 和手机布局均已核对。[正式核对](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/input-daily/input-smoke.json) · [首次回退后的小米验证](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r1/restored-input.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/recovery/backup-20261127-225629-550/)

**17:00 完成总览飞船插画升级。** 版本 `20261127-surveyor-r1` 通过 877 项 Windows 回归。总览以外五页与上一版的渲染图逐张一致。16:58:30 确认独立恢复已布防，16:59 从 PID **6800** 切换至正式 PID **12888**，新窗口默认选中「总览」。小米将 Windows 光标向左移动 **406 像素**，随后完成一次左键按下和松开。连续观察 **60.2 秒、37 次**，鼠标和手柄输出错误均为 **0**。两项临时任务注销后，小米仍然在线。八个部署文件、正式设置、登录启动项和小米 APK、布局均已核对。左手继续用 MOVE、Xbox 360 左摇杆和 300 毫秒双击间隔。[正式核对](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/input-daily/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/recovery/backup-20261127-164951-702/)

**16:30 完成「引力船坞」唯一界面版升级。** 独立恢复任务在 16:27:44 确认布防，正式接收器从 PID **11400** 切到 **6800**。八个部署文件均与 `20261127-dock-only-r1` 匹配，实机窗口显示六个一级入口，初始选中「总览」。小米在验证窗口向左移动光标 **406 像素**，随后完成一次普通左键按下和松开。连续观察 **60.8 秒、37 次**，鼠标和手柄输出失败均为 **0**。两项临时任务注销后，小米仍在线。日常设置与备份逐字节一致，保留 MOVE、Xbox 360 左摇杆、300 毫秒双击间隔和上方 Esc。新版通过 **877 项 Windows 回归**，六页截图与定版逐张一致。独立恢复包保存的是上一次通过实测的飞船版。[正式核对](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/input-daily/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/recovery/backup-20261127-162325-944/) · [界面截图](C:/rightpad-artifacts/test-results/20261127-dock-only-r1/evidence/gravity-dock/)

**16:11 复核「引力船坞」日常版。** 两个独立计划任务分别在用户的交互桌面完成预检。16:10:05 确认布防后，接收器从试用配置切换到日常设置文件。正式 PID **11400** 接管 UDP 50000 和 50001，八个部署文件与 `20261127-gravity-dock-r4` 逐项匹配。小米在 Windows 空白窗口把光标向左移动 **404 像素**，随后完成一次左键按下和松开。连续观察 **61.5 秒、38 次**，鼠标和手柄输出失败各 **0**。三项临时任务注销后再次确认小米已连接。设置文件逐字节一致，保留 MOVE、Xbox 360 左摇杆、300 毫秒双击间隔和上方 Esc。[正式核对](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/input-daily/input-smoke.json) · [上一日常版与设置备份](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/recovery/daily-before-ui/)

**13:41 复核 MOVE 输出模式日常版。** 独立计划任务在交互桌面完成实机预检，13:39:20 确认布防，13:39:49 才停止原 PID **472**。正式文件与通过 877 项 Windows 回归的 `20261127-left-move-output-r2` 逐项匹配。新 PID **12352** 接管 UDP 50000 和 50001。独立保护监测 **62.1 秒／31 次**后放行。注销临时任务后，小米连接正常，鼠标和手柄输出失败各 **0**。正式设置文件与备份逐字节相同，MOVE 使用 Xbox 左摇杆，双击间隔为 300 毫秒，环形菜单上方为 Esc。[正式核对](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/final.json) · [上一日常版与设置备份](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/recovery/backup-20261127-133804-008/)

本次小米实机滑动使 Windows 光标从 (3195, 1464) 移到 (2789, 1464)，向左 **406 像素**。随后小米单击空白窗口，Windows 收到一次左键按下和松开。[小米输入实测](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/input-smoke.json)

**13:12 首版自定义按键复核（上一日常版）。**

13:09 独立计划任务完成实机健康预检并确认已布防。13:10 旧 PID **13860** 退出，UDP 50000 和 50001 释放，新 PID **472** 从原正式路径启动并接管两个端口。8 个正式文件的 SHA-256 与已测试候选逐项一致，设置文件与升级前逐字节一致。独立保护持续核对 **62.4 秒／31 次** 后放行。13:12 注销本轮临时任务后，小米仍为 Connected，鼠标和手柄输出失败均为 0。[正式核对](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/final.json) · [升级前程序与设置备份](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/recovery/backup-20261127-130605-237/)

通过 ADB 在小米实机触控区滑动，Windows 光标向左移动 **406 像素**。随后小米单击空白验证窗口，窗口收到一组左键按下和松开，复核时左键处于释放状态。[小米输入实测](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/input-smoke.json)

##### 2026-11-26 日常版复核

| 项目 | 核对结果 |
|---|---|
| 正式部署 | 23:49 完成 `20261126-left-ring-navigation-r1` 升级，独立保护在 **60.9 秒／30 次**持续健康检查后放行，临时保护任务已注销 |
| 进程与连接 | 23:54 只读复核 PID **21564**、`Connected`、鼠标输出失败 **0**。升级验收时同一 PID 持有 UDP **50000／50001**，处于 Session 1／Medium／Default 桌面 |
| 文件与设置 | Receiver DLL SHA-256 为 `6D96F6966F1920C0987916F51FDAF8D6E3942A10EA2AEDC52A1CFF3DAA08D099`，设置与部署前逐字节一致。运行配置为 `net10.0`，正式 EXE 路径见[第 5 节](#5-主要路径与运行依赖) |
| 验收 | Windows 回归 **867/867**，C-Z1 与 M-R1 双发送器回环通过。正式版实测三星 MOVE 按下、松开，小米移动、一次按下与松开组成的普通左键。Windows 检测到一只 Xbox 360 |
| 备份与恢复 | [升级前日常包和设置备份](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/recovery/backup-20261126-234737-883/) · [正式核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/input-smoke.json) |

##### 2026-11-24 整机重启快照（历史）

- **登录自启已验证**　Windows `Kernel-General` 事件 12（RecordId **48832**）记录 **22:28:20 +08:00** 启动。**22:28:58**，`explorer.exe` 在 Session 1 启动正式路径下的 Receiver（PID **18976**），命令行与该用户的 HKCU 登录自启项一致。该 PID 首个保留快照显示 **C-Z1 4 ms／250 Hz**，**22:29:01** 已记录 `Running / Connected`，鼠标输出失败 **0**。本次开机另有一条 Virtual HID 的 `Kernel-PnP` 219 警告（22:28:23，RecordId **48861**，`0xC0000365`），约 35 秒后 Receiver 正常启动。事件与连接快照可确认本次启动成功，具体是否走过启动重试分支以该 PID 的取证日志为准。
- **23:34 只读复核**　正式 PID **18976** 持有 UDP **50000／50001**，EXE、托管 DLL 和 Virtual HID DLL 的 SHA-256 与下方 r3 部署快照逐项一致。Receiver 日志为 `Running / Connected`、**C-Z1 2 ms／500 Hz**、Tau **20 ms**、鼠标输出失败 **0**。当前正式 `settings.json` **1,740 字节**，SHA-256 `FE434737208D5D5477007BF81684B07E97F2AE7ADC28693550ABD04DF784403A`。逐字段对比部署前设置备份，只有 `cz1.tauMs` 从 **30** 改为 **20**。设置文件保存的是 Tau，档位仍按进程内选择生效。日志在 `%LOCALAPPDATA%\rightpad\diagnostics\flight-recorder.log` 及其轮转文件 `flight-recorder.previous.log`。

##### 2026-11-24 正式 .NET 8 切档版部署快照

**21:45 验收与收尾完成。** 已基于 2026-11-08 仓库正式 `.NET 8` 基线（含 11 月 6 日 UDP 接收等待修复与 11 月 8 日 Virtual HID 启动重试，不带入 `.NET 10` 或安装器工作树改动）仅叠入 C-Z1 250／500 Hz 手动切换与 H1／Diagnostics 同步，完成隔离 `.NET 8` Release 构建（0 警告／0 错误）、PE／SxS 清单离线启动校验、16 例历史离线对照（原版 250 Hz 16/16 与第二轮 500 Hz 16/16 逐行一致）及完整 Windows fake／回环回归 **843/843**。[最终候选清单](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/candidate.json) · [完整回归](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/windows-tests.log) · [历史对照](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/historical-parity.log)

| 项目 | **2026-11-24 21:45:01 +08:00** 核对结果 |
|---|---|
| 正式 EXE 路径 | `C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe`（裸路径启动，无 `--dev-*` 参数） |
| 当前进程 | PID **18144**，21:44:55 +08:00 重开创建，Session 3／Medium（`S-1-16-8192`）／`Default` 桌面 |
| Receiver DLL SHA-256 | `CDF01B0F4168E3221CC01E0CE6AE1A88F83C42C16BD7A00CF4B4F59DA1E27CE2` |
| Receiver EXE SHA-256 | `73C607B4CC828FD0B375F26447DADCA80B8946F280AF46426BE5ADD641AC63E3` |
| 原生 Virtual HID DLL | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721`（沿用原件） |
| UDP 与连接 | `0.0.0.0:50000`、`0.0.0.0:50001` 归属 PID **18144**；`Running / Connected`（`senderRunId = 43AC23834FBAD131`）；`libvirtualhid` 与 Xbox 360 手柄正常，鼠标输出失败 **0**，`LastError=null` |
| 切档与默认行为 | 默认启动 **`C-Z1 · Reconstruction 12 ms · ... · 4 ms / 250 Hz nominal`**；在 **Motion → C-Z1 模式参数**点 **250 Hz**／**500 Hz** 即提出请求无需 Save，忙时等待接触／待播释放／滑行结束，仅当前进程有效不写 `settings.json`；重开恢复 **250 Hz**（已由 PID 2152 切至 `2 ms / 500 Hz nominal` 后重开为 PID 18144 实测验证） |
| 正式 settings.json | 1,740 字节，SHA-256 `E2482CC2134C87D6D0AE4F7711DD3CB747ADE5FB6A8CDBFA736CD663D0ACCB90`（全程零改写，保留灵敏度 10/10、Tau 30 ms、Amax 160000 及全部按键设置） |
| Windows 登录自启项 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\rightpad Receiver` = `"C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe"`（部署时核对，22:28 整机重启后实测见上方） |
| 防火墙与试用清理 | 保留正式永久规则 `rightpad UDP 50000` 与 `Rightpad-Discovery-UDP50001-Private-Phone-20261010`；`r4` 临时规则 `Rightpad-Cz1Cadence-Trial-20261124-r1-Discovery` 已清理（`remaining=false`），旧辅助进程已退出，临时任务 `Rightpad-Cz1Cadence-Trial-20261124-r1` 与 `Rightpad-FormalNet8-Deploy-20261124-r2` 均已注销（剩余临时任务 0） |
| 回滚包与 r4 归档 | 正式回滚包（8 个 2026-11-08 原正式 `.NET 8` 文件，DLL `478653F2…` 及 `settings-original.json`）：[backup-formal-net8](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/backup-formal-net8)；`r4` `.NET 10` 候选与试用记录归档于 `C:\rightpad-artifacts\test-results\20261124-cz1-cadence-toggle-r4` 及 `20261124-cz1-cadence-toggle-trial-r1`，不再作为日常入口 |

**本轮部署留痕（含首轮真实回退）**　首轮正式部署（`20261124-formal-net8-cz1-cadence-r2`）因 PowerShell `>` 重定向使 `app.manifest` 写成 UTF-16 LE，触发 Windows 并行配置错误；独立部署 Guard（PID 32224）在 1 秒内自动回退恢复了 2026-11-08 原正式 `.NET 8` 包（PID 22096，`478653F2…`）并确认小米 14 重连，同时旧 `r4` 临时 UDP 50001 规则自动清除。随后改用原始字节提取纯 UTF-8 `app.manifest` 重建 `r3` 并加做部署前 PE／SxS 冒烟验证，由独立部署 Guard `r2`（PID 22540）完成受保护替换（PID 2152）。用户亲自用小米 14 验收通过（含 250／500 Hz 切换、Diagnostics 显示、移动、单击、双击拖动与抬手释放），随后执行重开默认 250 Hz 核对（新 PID 18144）并放行清理。[首轮自动回退记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r2/recovery/rolled-back.json) · [r3 部署记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/deployed.json) · [重开验证记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/restarted.json) · [放行记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/released.json)

##### 2026-11-24 仓库原版（2026-11-08 基线）恢复快照

下表保留画图和游戏 A/B 收尾后、部署本轮切档版之前的原 `.NET 8` 基线记录（完整 8 文件回滚包见上方 `backup-formal-net8`）。

| 项目 | 2026-11-24 核对结果 |
|---|---|
| Receiver | PID **29664**，13:06:01 +08:00 创建，路径见第 5 节。Receiver DLL SHA-256 `478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C` |
| 手机与连接 | 小米 14 原版 `com.rightpad.capture`。触点采集结束复核为 **Connected**，同一 Receiver 和 sender。临时原始触点记录已结束。[采集收尾](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/postcheck.json) |
| 已保存的触控 | **C-Z1 250 Hz／C12**，灵敏度 **10／10**，Tau **30 ms**，Damping **1**，Amax **160000**，Vmax **15000**，GlideDeceleration **120000**，PositionThreshold **0.5**，VelocityThreshold **2** |
| settings.json | SHA-256 `E2482CC2134C87D6D0AE4F7711DD3CB747ADE5FB6A8CDBFA736CD663D0ACCB90`。与触点采集前一致 |

##### 2026-11-18 安装版与本机升级（历史）

用户手动完成了 0.1.0.1 的本机安装和联机，随后从已安装的 0.1.0.1 直接覆盖到 **0.1.0.2**。22:19:29 核对到手机重新 `Connected`，已有实际接收和 Virtual HID 鼠标、Xbox 360 手柄成功输出。升级前后 `settings.json` 的 SHA-256 一致。开始菜单指向安装后的 EXE，程序实际加载同目录的 CoreCLR、hostfxr 和 WPF，关键文件与 0.1.0.2 候选包匹配。

| 项目 | **2026-11-18 22:27:18 +08:00** 只读快照 |
|---|---|
| Receiver | **0.1.0.2**，PID **12060**，创建于 **22:17:28.933 +08:00**，Session 1。EXE 为 `C:\Program Files\rightpad Receiver\app\Rightpad.Receiver.exe` |
| UDP 与连接 | `0.0.0.0:50000` 和 `0.0.0.0:50001` 均归属 PID 12060。Runtime RunId **1**，`Running / Connected`，心跳 **1,136**，连接超时、鼠标输出失败及手柄输出失败均为 **0**，`LastError=null` |
| 防火墙 | 安装器拥有的本地规则仍为 `50000` 和 `50001` 两条，均绑定安装后的 EXE，UDP 入站、`Private`、`LocalSubnet`。仓库旧版已有的规则仍在。已核对本地规则配置，具体哪条活动规则放行本次连接尚未确认 |
| Receiver DLL SHA-256 | `3B601552497F81CB6B8E3A4BB02FDDE811D2C8A41D2195E6841D5BB0CE5A8469` |
| Receiver EXE SHA-256 | `8751C8EFB71ABF56D5355AD779C47FF8647DE838AB7E0323E9A7582368E15A22` |
| 原生 Virtual HID DLL SHA-256 | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721` |
| settings.json | **1,740 字节**，SHA-256 `752047FB654FB6A0435194A1549D67A705AA18FB274C4EC04E9748E56F5FA7E2`。运行 **M-R1**，保存灵敏度 **10／10**。Mode 为**单键／鼠标左键／普通按钮**。Ring **70%**、顶部 **Esc**，手势仍保存 **Q／W／E、22.5／20 dp** |
| Android | 现有 APK 与安装版自然联机。本轮通过 Receiver 日志核对连接。最近一次独立核对 APK 和布局字节仍是 [10 月 30 日交付](MODE_REGION_FEEDBACK_DELIVERY_20261030.md) |

###### 安装包与验证证据

| 候选 | 安装包 SHA-256 与验收范围 |
|---|---|
| **0.1.0.2** · .NET 10 Desktop 10.0.15 | `BF2C523E070649B8CB68C09547DE90D746F667227CBEA4CF5C2AF6C5BD5EBF0C`。独立 Release 和匹配载荷的自包含回归各 **829/829**，解包 **484** 个文件核对通过，独立重建 EXE 哈希一致。覆盖与恢复的文件夹具和防火墙内存替身 **26/26**。本机实际覆盖和联机已通过。[Setup](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/candidate/Installer/rightpad-Receiver-0.1.0.2-win-x64-Setup.exe) · [验证报告与清单入口](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/evidence/VERIFICATION.md) |
| **0.1.0.1** · .NET 8 Desktop 8.0.34 | `D7D26890EFB7A1C4ECAD0AD0D8416C6C29C0DE526C69BAB38FD3EB9B4E8B348F`。正常和自包含回归各 **829/829**，解包 **475** 个文件核对通过，本机安装、联机已通过。原包保留作升级起点和回退。两轮 Setup 均为未签名的本地试装包。[原始 Setup](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/candidate/Installer/rightpad-Receiver-0.1.0.1-win-x64-Setup.exe) · [验证报告](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/evidence/VERIFICATION.md) |

**实测边界**　0.1.0.2 在防火墙配置失败时尝试恢复旧应用目录，夹具已验证旧文件逐字节恢复，恢复载荷的启动专项 **21/21**。真实故障回退、干净 Windows 11 x64 首装、安装版卸载与自启清理、换网重连仍待各自实测。升级和回退前从托盘选择 **Exit** 释放两端口，再运行目标版本 Setup。也可使用仓库原正式包回退。流程与恢复入口见 [Windows 安装说明](WINDOWS_INSTALLER.md)。

现场以实际进程、端口和同 PID 的 `%LOCALAPPDATA%\rightpad\diagnostics\flight-recorder.log` 快照为准。11 月 18 日核对时，`C:\rightpad-artifacts\receiver-runtime\current.json` 指向当日 21:37 曾由独立启动器打开的仓库旧版。当天安装版通过开始菜单另行启动。[仓库旧版该次运行日志](C:/rightpad-artifacts/receiver-runtime/20261118-213702-811-13412/receiver.log)

##### 2026-11-12 仓库原正式包的历史快照

以下保留 **2026-11-12 17:22:38 +08:00** 的只读核对，用于辨认仓库原正式包及开机重试证据。

| 项目 | 本次核对值 |
|---|---|
| Receiver | PID **19876**，创建于 **2026-11-12 11:26:03.434 +08:00**，Session 1，正式 EXE 路径见第 5 节 |
| 启动来源证据 | 父进程 `explorer.exe` PID 9916。进程命令行和 HKCU `rightpad Receiver` 均指向同一正式 EXE，进程没有 `--dev-log-dir` 参数 |
| UDP 监听 | `0.0.0.0:50000` 和 `0.0.0.0:50001` 均归属 PID 19876 |
| 运行状态 | RunId **1**，`Running / Connected`，`LastError=null`，Sender `BD30AE3D0ECF15C5` |
| 累计计数 | 心跳 **36,166**，连接超时 **1**，鼠标和手柄输出失败 **0**。快照时连接健康，超时原因未调查 |
| Receiver DLL SHA-256 | `478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C` |
| Receiver EXE SHA-256 | `401302F79ABF875211ACDEF2E33CA7A9EE8E3F7986E6D8E9CD6AAAAD61671514` |
| 原生 VirtualHid DLL SHA-256 | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721` |
| settings.json | **1,740 字节**，SHA-256 `3ECD4D634A7F9C4E642DDBF3505315B47C133BF7BD937C2B2DC09955D8FCEA87`，与 11 月 8 日部署审计一致 |
| 已保存的触控与 Mode | **M-R1**，灵敏度 **12／12**。Mode 为**单键／鼠标左键／切换按住**。Ring 保存 **70%**，顶部为 **Esc**。手势保存 **Q／W／E、22.5／20 dp**，当前启用的是单键用途 |
| Android 包与布局 | 最近的交付校验记录为 10 月 30 日，APK SHA-256 `EEC4D19C1B7ED24BCAAFBA36A7EAD52C5EA24E6508E5EDFA9CEEB935DFD33A2C`，布局 713 字节、SHA-256 `C82C99AF3586141919D09757176FBC56BE93EBCE0BABADCFBB0329C03A65933C`。本次只读核对使用 Receiver 心跳，未重新读取手机 APK 或布局 |

本次按候选清单核对了 8 个正式文件的长度及 SHA-256，全部匹配 11 月 8 日启动重试候选。[候选清单](C:/rightpad-artifacts/test-results/20261108-vhid-startup-retry-r2/evidence/candidate.json) · [部署审计](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r2/evidence/final-audit.json) · [Android 交付证据](MODE_REGION_FEEDBACK_DELIVERY_20261030.md)

**开机验证边界**　Windows System 日志记录 11 月 12 日 **11:25:24** 系统启动（Kernel-General 12，RecordId 45244），**11:25:29** 对 `ROOT\LIBVIRTUALHID\0000` 报 WUDFRd 加载失败（Kernel-PnP 219，RecordId 45281，状态 `0xC0000365`）。约 34 秒后当时的正式 Receiver 启动，同一进程的 RunId 1 在复核时已连接。Flight Recorder 的启动时段已经滚动，无法确认这次是首尝试成功还是实际进入了 `mouse_startup_retry`，也无法从此快照得出首次连接时间。真人操作与复现后重试分支的验证按后续证据记录。

11 月 12 日复核时，独立启动器的 `current.json` 指向 11 月 8 日运行的 PID 9408，对应 [11 月 8 日启动器运行日志](C:/rightpad-artifacts/receiver-runtime/20261108-230914-902-24180/receiver.log)。

##### 8.1 近期正式交付记录

| 日期 | 内容与已验证范围 |
|---|---|
| 2026-11-24 | 正式 `.NET 8` Receiver 合入 C-Z1 250／500 Hz 手动切换（250 Hz 沿用原版 4 ms 立即吸附，500 Hz 沿用第二轮 2 ms + 4 ms 目标静止吸附；仅当前进程有效、重开默认 250 Hz、不写 `settings.json`；同步 Diagnostics 与 H1 跨切换分段）。基于 11 月 8 日 `.NET 8` 正式基线隔离构建（0 警告／0 错误），PE／SxS 冒烟通过，16 例历史离线对照 250/500 Hz 均 16/16 一致，完整 `.NET 8` fake／回环回归 **843/843**。首轮 `r2` 因清单编码触发独立 Guard 真实自动回退；修正 UTF-8 清单后 `r3` 经独立 Guard 正式部署、用户真机验收通过，并实测重开恢复 250 Hz（PID 18144，DLL `CDF01B0F…`）；旧 `r4` 试用任务与临时规则全部清理。回滚包位于 [backup-formal-net8](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/backup-formal-net8)。 |
| 2026-11-08 | Virtual HID 鼠标启动重试。仅匹配驱动节点缺失的特定创建错误，等待间隔 2 秒、截止 120 秒。启动专项 21/21，完整 Windows fake／回环 829/829，正式部署后独立 guard 放行。恢复包位于 `20261108-vhid-startup-deploy-r2\recovery\backup-20261108-230824-571`。[交付报告](VHID_STARTUP_RECOVERY_20261108.md) · [恢复包](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r2/recovery/backup-20261108-230824-571) |
| 2026-11-06 | UDP 接收等待修复。此前自动熄屏后记录 `SocketException 995 / OperationAborted`，发生于 `touch_receive`，当时 Run 取消令牌未触发。现在本地计时到点只结束等待，保留同一个未完成 UDP 接收。真正非预期的接收失败仍进入故障路径。完整回归 819/819，正式 DLL `73C97D0D…` 后被 11 月 8 日版替换。用户随后确认可用手机触控板恢复亮屏。[部署记录](C:/rightpad-artifacts/test-results/20261106-udp-receive-deadline-deploy-r1/evidence/cleanup.json) · [回归记录](C:/rightpad-artifacts/test-results/20261106-udp-receive-deadline-deploy-r1/evidence/regression-identity.json) |
| 2026-11-05 | 透明中心六向 Ring 和 50%～100% 菜单大小。菜单大小首轮切换未获放行并实际恢复旧版，重新部署于 18:40:41 经独立 guard 放行，候选完整回归 817/817。该轮 DLL 为 `028EF2B2…`。[Ring 契约](MODE_SHORTCUT_MENU.md) · [重部署记录](C:/rightpad-artifacts/test-results/20261105-mode-ring-size-redeploy-r1/evidence/cleanup.json) |
| 2026-11-03 | 最小 I/O 异常取证已部署，记录 Socket 错误码、取消状态及异常树。该轮结论为取证功能交付，之后的故障处理见 11 月 6 日记录。[交付报告](IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md) |
| 2026-10-29～30 | Mode 固定三区域及每个 MOVE 的档位切换反馈已交付。[固定区域交付](MODE_FIXED_REGIONS_DELIVERY_20261029.md) · [反馈修正交付](MODE_REGION_FEEDBACK_DELIVERY_20261030.md) |
| 2026-10-23 | 普通 Touch 取消、反馈监听恢复、heartbeat 发送故障下的 Touch 处理，以及后续的 Mode 单键鼠标绑定已交付。P2 的 PID 10808／DLL `ADF44E…` 及当时的 APK、设置和布局哈希是该轮历史值。[可靠性交付](INPUT_RELIABILITY_DELIVERY_20261023.md) · [鼠标键交付](MODE_MOUSE_BUTTONS_DELIVERY_20261023.md) |

恢复目录中的旧 APK 和旧 Windows 包按各自备份时点使用。脚本依赖本机用户、路径、会话或设备地址，恢复前核对对应交付计划。[10 月 23 日证据索引](C:/rightpad-artifacts/test-results/20261023-input-reliability-r1/EVIDENCE_INDEX.md) · [10 月 23 日鼠标键部署后复核](C:/rightpad-artifacts/test-results/20261023-mode-mouse-buttons/evidence/post-deploy-verification.json)

##### 历史记录 8.2 Git 与项目备份

12 月 4 日晚的日常 MOVE 对应源码提交 `5f347c8`。提交包含 Windows 系统光标选向、三款可切换的 2.5× 箭头，以及去掉圆形光晕后的绘制与回归测试。日常接收器 DLL 的 SHA-256 为 `6ED5767ECE1958C74032CF395442E7BD0D539039BF8723C52699AF96B69270A0`。现场选用 17 号「极光双弧舵」，右手小米移动和单击已实测。升级前版本及当时的个人设置保存在本机恢复包中。[源码提交](https://github.com/zhqxbmgit/rightpad/commit/5f347c899209b783604b88851e0010a47522de8b) · [正式版验收](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/final.json) · [本轮恢复包](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/recovery/backup-20261204-191842-041/)

12 月 3 日晚的日常版源码对应 `main` 上的 `b2257dc`。该提交包含驾驶、通用攀爬切换、左手「烟晶透镜」菜单及橙色灯带资源，也包含对应的 Android 和 Windows 测试。第 8 节晚间记录链接了正式验收证据，以及用于回退到升级前版本的恢复包。[日常版源码提交](https://github.com/zhqxbmgit/rightpad/commit/b2257dc2f009ccca3aecd4af7c1ce75e5bbb59b1)

最近确认的整项目备份为 `rightpad-20261130-232840.zip`，覆盖到 11 月 30 日的 `baeca78`。电脑副本在 `C:\RightpadBackups`；三星、小米的副本当时均在「内部存储 → Download → Rightpad备份」完成校验。12 月 3 日重新计算的电脑 ZIP 哈希与配套校验文件一致。12 月的驾驶和攀爬更新晚于这份 ZIP。[电脑备份](C:/RightpadBackups/rightpad-20261130-232840.zip) · [SHA-256](C:/RightpadBackups/rightpad-20261130-232840.zip.sha256)

11 月 30 日的源码快照对应带青轴音效的日常构建 `20261129-fn-switch-sound-r2`。在 11 月 29 日的 FN 基础提交 `dcc3b1b` 上，这一版加入了切层播放代码、高低两段 WAV、素材许可及回归测试。日常接收器、手机 APK 和个人设置的恢复入口见[当前日常版与剩余验收](#当前日常版与剩余验收)。

11 月 29 日的源码交付对应 Windows 日常构建 `20261129-right-fn-layer-r3`。两部手机沿用 19:04 部署的 `20261129-remove-right-x-r1` APK。源码提交包含 Windows、Android、测试、界面资源、安装器脚本和文档。运行包与个人设置保存在本机恢复目录。[双机日常版验收](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/final.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/recovery/)

11 月 28 日整理时，本机 `main` 与远端跟踪引用 `origin/main` 均指向 `47f779e33444793a69f35e48a936056c34a4c457`。此提交包含「引力船坞」和双手输入改造。其后日常版使用的意外退出恢复、托盘退出确认、三星当前按键提示、停止确认、按需读取电量、总览电池图标、双光环主图和双手机连接灯仍有本地未提交改动。复现本轮验收的运行组合可使用第 8 节列出的 Windows 构建与双机 APK。[已推送提交](https://github.com/zhqxbmgit/rightpad/commit/47f779e33444793a69f35e48a936056c34a4c457) · [日常构建与恢复资料](#2026-11-28-总览双手机连接灯)

11 月 26 日先后推送了统一双机和左手基础功能的 `60e0d8a`，以及左手环形菜单切换的 `79032b4`。后者对应当时的日常构建 `20261126-left-ring-navigation-r1`。[11 月 26 日提交](https://github.com/zhqxbmgit/rightpad/commit/79032b40367c879eb9fc9868f3a2b6d4eb9c0e27)

11 月 25 日源码交付的起点为 `7a894f2de7a04166dee175f64392aef87182695f`，该 11 月 5 日提交包含 Ring 大小和 I/O 取证。本次源码快照涵盖其后的 UDP 接收等待修复、Virtual HID 启动重试、Windows 安装器、.NET 10 迁移、C-Z1 250／500 Hz 手动切换及配套测试和文档。旧安装器的实际构建输入分别见 [0.1.0.1 源码快照](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/evidence/build-source.zip) 和 [0.1.0.2 源码快照](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/evidence/build-source.zip)。恢复具体版本时核对对应源码快照、安装包和本机设置。

.NET 10 SDK 首次运行曾自动创建未受信任的 localhost 开发证书。开发轮次已撤回新增的证书条目，未处理私钥。打包入口在构建期间设置 `DOTNET_GENERATE_ASPNET_CERTIFICATE=false`，结束后恢复原环境值。[证书取证和收尾](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2/evidence/development-certificate-restoration.json)

11 月 5 日的两份历史备份最后一次确认可读取是在 11 月 18 日。11 月 28 日核对时，原目录 `C:\Users\zhq\AppData\Local\Temp\rightpad-project-backups` 仍在，以下两个文件均未在原位置找到。当前日常版的恢复文件见第 8 节。[11 月 28 日恢复资料](#2026-11-28-总览双手机连接灯)

| 备份 | 实际内容 |
|---|---|
| `rightpad-project-2026-11-05-191109.zip` | 基准为 `499b0f9`，包含基准之后当时的工作树项目文件，包括 Ring 大小和 I/O 取证。427 个项目文件，另有 `BACKUP-HANDOFF.md` 和 SHA-256 清单。范围为源码、测试、工具和交接文档。 |
| `rightpad-history-2026-11-05-192442.bundle` | `refs/heads/main` 与 `HEAD` 均指向 `7a894f2`，备份范围为该提交可达的 Git 历史。同期未提交的项目文件收在上面的 ZIP 中。 |

两份备份的截止时间均为 11 月 5 日，早于后续两次 Receiver 修复、Windows 安装器和 .NET 10 迁移。ZIP 的备份范围还排除了外部运行包、个人设置、手机私有数据、签名密钥和开发环境。移动硬盘或云盘副本情况未知。

#### 9. Android 详细录制问题：已修复默认开启，未证明改善手感

2026-10-22 已交付 Android 诊断录制改造，10 月 23 日可靠性 APK 继续保留该行为。

- 普通启动不创建 CSV、诊断队列或诊断 worker，不输出逐样本及逐包成功详细日志，也不先构造这些字符串。
- 生命周期、连接、错误和低频日志仍存在；不能说整个项目不记录日志。
- 开发者通过一次性 intent 参数 `rightpad.diagnostic.touch=true` 显式开启。
- 每次最多 60 秒或 10,000 条诊断尝试，样本和发送成功诊断共同计数；256 项有界队列。
- 真实 Touch 先按原路径提交；诊断文件和详细日志由独立 worker 处理，满时仅丢诊断。
- 暂停、目标变化或关闭终止本次诊断，Resume/Activity 重建不自动续录。
- 旧 82 个 CSV 及手机私有资料保留，没有因此获得清理授权。
- 没有端到端延迟/CPU 前后基准；用户当时反馈 **“感觉不到”**，不能写成用户已感到明显改善或卡顿根因已修复。

Windows 的 receiver.log、FlightRecorder、手动 Hitch 导出与 Android 详细触摸 CSV 是不同机制。用户问“什么时候录制”时应分别说明。

证据：[Android 诊断交付](C:/rightpad/docs/ANDROID_TOUCH_DIAGNOSTICS_DELIVERY_20261022.md)。旧任务证据仍在 `C:\rightpad\windows\test-results\android-touch-diagnostics-20261022`，属于保留恢复资料。

#### 10. 开发产物外置与历史归档：已经完成，不重新清理

##### 10.1 未来产物的默认位置

2026-10-22 已接入统一根目录。源码仍在 `C:\rightpad`：

| 类别 | `C:\rightpad-artifacts` 下的默认位置 |
|---|---|
| Windows 构建 | `builds\windows\<任务或local>\<项目>\bin\<配置>\…` |
| .NET 中间文件 | `builds\windows\<任务或local>\<项目>\obj\…` |
| 原生构建 | `builds\native\<任务或local>\<配置>\bin`、`obj` |
| Android 构建 | `builds\android\<任务或local>\app\build` |
| Android 项目缓存 | `builds\android\gradle-cache` |
| Android JVM 测试 | `builds\android\<任务或local>\jvm-tests` |
| 每轮证据/候选/恢复 | `test-results\<任务>\evidence`、`candidate`、`recovery` |
| 独立启动器实例日志 | `receiver-runtime\<时间-PID>`，登录启动的裸 EXE 日志核对见第 8 节 |
| 新手工导出约定 | `exports` 或本轮 evidence |

当前 .NET 实际出现 `obj\Release\Release\net8.0-windows`；这是已核实的冗余路径/文档准确性问题，没有证据显示它影响正常运行。本轮没有授权修它。

正式运行目录、设置和旧资料不因默认外置自动移动。构建生成候选不等于部署；Start 启动正式目录也是既定流程，不是应当偷偷自动部署的缺陷。

HitchTraceExport 的手动导出从 EXE 向上查找项目路径，在源码树内使用 `C:\rightpad\windows\test-results\hitch`，找不到项目时回落到 `%LOCALAPPDATA%\rightpad\diagnostics\hitch`。测试夹具的临时目录与产品导出路径分开。

文档：[开发产物流程](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS.md)、[外置交付](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS_DELIVERY_20261022.md)。

##### 10.2 异常 JSON 已处理

原问题是 PowerShell Get-Content 附加的 PSDrive/Provider 等元数据被递归序列化，产生数百 MiB 的 JSON。

本会话已按授权处理六份异常 JSON：约 917.5 MiB 精简为约 23.3 KiB；原始字节以 gzip 保存约 56 MiB，并保留哈希、说明和映射。对应 phone-verify.ps1 改用纯文本行读取及体积保护，离线检查通过。

这不是删除原始证据，后续没有重复压缩/解压/去重。维护资料随完整 `mode-ring-only-20261020` 历史任务归档，位置为：

`C:\rightpad-artifacts\archive\rightpad-history\windows\test-results\mode-ring-only-20261020\json-maintenance-20261022`

未来证据只序列化显式字符串、数值、布尔、数组和路径，生成后检查大小与解析性；不要把进程、文件、Provider 等扩展对象直接深度序列化。

##### 10.3 五批历史归档

每批均先建立源基线，复制到归档并验证，再同卷移动原件到 holds；旧路径实际移出。归档和 holds 各保留一套，不建立链接，不删除原件或失败证据。

| 批次 | 完成范围 | 文件数 | 逻辑字节 |
|---|---|---:|---:|
| `20261022-232846-history-archive-batch1` | 5 项，含两份源码导出等 | 77 | 12,836,179 |
| `20261022-235043-history-archive-batch2` | 6 项旧构建目录 | 324 | 81,970,403 |
| `20261023-001243-history-archive-batch3` | 28 个旧 Receiver run；1 个关联依赖项当时保留 | 104 | 111,831,622 |
| `20261023-003207-history-archive-batch4` | 6 个历史任务/预览目录 | 724 | 88,627,492 |
| `20261023-122435-history-archive-batch5-consolidated` | 21 个完整历史任务与关联旧 run，共 22 根 | 5,292 | 653,583,811 |

归档根：`C:\rightpad-artifacts\archive\rightpad-history`。  
原件 holds：`C:\rightpad-artifacts\migration-holds\<批次>`。  
两者均保留原项目相对层级。

第五批结束时，项目逻辑体积从 751.41 MiB 降至 **128.11 MiB**，减少约 82.95%。这是历史时点，不是最新可靠性部署后的实时体积；后来有新源码及正式旧版 hold。不能用这个数宣称当前目录一定仍为 128.11 MiB。

**同一 C 盘保留 archive 和 holds 两套资料，没有释放 C 盘总空间。** 用户原目标是项目目录整理，不能偷偷将其扩展为删除 holds 或全盘去重。

第五批仍原位保护 Hitch、旧运行记录、当前软件绘制版本恢复资料、Android 诊断恢复资料、固定原生依赖、measurements 等。Receiver 后来换成新实例，不自动解除这些文件的保留要求。

历史报告、脚本和 JSON 内的旧绝对路径保持原字节；追溯使用索引映射，不保证旧路径可直接重放。尤其恢复脚本可能存在包外依赖，不能只搬一个 recovery 子目录。

- [统一归档索引，包含前四批入口](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/archive-index.md)
- [第五批完整报告](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/README.md)
- [初始迁移调查](C:/rightpad-artifacts/test-results/20261022-history-migration-survey/README.md)

#### 11. AI 审计的筛选结果与尚未授权事项

用户陆续提供过多份 AI 审计。不能把“多人都这么说”当作正确证据；需要对照当前源码、固定依赖及当前契约。

##### 11.1 已修复，不要重复开发

- 普通取消缺少 Windows 收尾。
- 同身份反馈监听故障不恢复。
- 心跳失败主动吞掉已出队 Touch。

这些修复已在第 7 节所列的 10 月 23 日交付中完成。

##### 11.2 10 月审计留下的候选事项

下表保留当时的审计判断。后续如收到具体任务，先对照当前实现、交付记录和新证据。

| 候选 | 已知边界 |
|---|---|
| Mode 手柄暂未就绪被当作输出失败锁存 | 在恢复窗口操作手柄绑定可能阻断后续 Mode；应区分未尝试输出的暂不可用与结果不明的真实输出失败，不能全局清掉安全锁存 |
| 首次 Mode 键盘设备同步创建 | 在输入接收/Mode 锁路径内，有服务异常时阻塞风险；实际 5 秒/10 秒停顿未测，不是已确认正常卡顿根因 |
| Stop Receiver 界面 | 11 月 28 日已加入默认「继续运行」的停止确认。确认停止会切断 rightpad 输入。受保护重启或维护语义按单独任务讨论。 |
| 启动器 CloseMainWindow 与托盘隐藏 | 不能保证走正常退出清理；不等于已证明驱动残留按键；本轮部署已如实处理残留终止 |
| 日志异常隔离 | 同步日志及错误处理再次写日志可能妨碍故障收尾；不等于必须进行整套异步日志重构或已证明卡顿根因 |
| 后台 Mode CANCEL 持续重发 | 旧路径存在后台收尾问题；不保证系统任何后台状态都精确 50 Hz；不是本轮专门整改项目 |
| 普通 DOWN 多余 gamepad 安全中性 | 调用路径存在；不能断言每次必定三个包抢在 DOWN 前，更不能全局省略真正安全释放 |
| Type8 入口超时/收包统计遗漏 | 统计与短暂租约边界问题存在，非无限绕过超时；用户此前选择暂不纳入 |
| 布局合并 UI 投递竞态 | 有丢唤醒窗口，后续包可能重新唤醒；非所有情况永久失效；本轮按范围未改 |
| 序列上限、构建路径、签名/打包、文档漂移 | 属于边界、迁移或维护事项，不能自动扩展为整改 |

首次手柄 Neutral 提交失败后安装不可用对象的代码事实存在，但现有启动自动重试只允许一个已识别的创建错误。不能把实际输出失败的 fail-stop 策略一概判为错误，更不能无分类自动重试、重放旧按键。

##### 11.3 不应照单实施的审计结论

- **“Runtime::create 驱动失败返回 nullptr，键盘必然 Native AV”不成立。** 固定版本工厂使用 make_unique，返回对象或抛异常，桥接有异常边界。可讨论防御检查，不能据此宣称已确认崩溃。
- **“clock() 与 now 是不同生产时钟域”不成立。** 都以 Stopwatch 为基准；成功按下后再取时钟可避免输出调用耗时吃掉最小脉冲，不应统一改成更早的 now。
- **“布局前设 State 就一定首帧箭头错位”证据不足。** 现有 OnRenderSizeChanged 会重算；中间数值不等于已显示错误帧。
- **“Hitch 写旧目录违反已承诺外置范围”不成立。** 它已明确保留。
- **“未跟踪源码证明全新 clone 必然引用缺失新文件而构建失败”推导过头。** Git HEAD 不包含所有工作树新引用。正确结论是最新工作尚未全部通过 Git 交付。
- **“Start 不直接启动新 candidate 是缺陷”不成立。** 构建和部署刻意分开。
- 无测量依据不能将 GetDpiForMonitor、GC 分配、锁竞争或日志写入直接定为当前游戏卡顿根因。

用户于 11 月 24 日要求暂停优化。只有用户提出具体下一项时再展开调查、提示词、候选实现或真人测试。

#### 12. 迁移讨论：换电脑、重装 Windows、换手机

Windows 已有自包含安装包和本机覆盖实测。11 月 28 日的日常接收器部署在第 5 节列出的正式 EXE 路径。三星和小米已安装同一份 APK，三星进入左手「泊位灯」，小米使用右手。换机时可从本次归档取得该 APK，新机首装和换网重连仍待实机验收。Windows 设置目前可手动备份，导入导出仍是讨论方案。[日常构建与双机 APK](#2026-11-28-总览双手机连接灯)

##### 12.1 换电脑/重装系统

- 用户提前安装兼容的 Virtual HID 驱动/Broker 并激活机器许可。安装器负责 Receiver 和随包 .NET Desktop 运行时，驱动与激活向导已从需求中移除。日常使用从开始菜单启动，源码仓库和 SDK 用于开发。
- 原有许可在新电脑或重装后能否沿用，以用户账户的激活名额和厂商规则为准。
- `%LOCALAPPDATA%\rightpad\settings.json` 在项目目录外。需要带走灵敏度、绑定和 Ring 设置时，单独备份该文件。覆盖安装保留原文件。Start with Windows 由当前账户的 Receiver 开关控制，对应 HKCU Run，新系统需要时重新打开。
- 安装器管理绑定到已安装 EXE 的 UDP `50000`／`50001` 入站规则，仅允许 `Private` 和 `LocalSubnet`。换网时，两端接入可互通的同一可信局域网，新 Windows 网络若为公用则由用户确认后设为专用，安装器规则可沿用。UDP `50002` 的反馈方向为 Windows 到 Android。
- 自动发现通常无需固定原电脑 IP。新旧 Receiver 同一局域网同时运行时可能选到其中一个，当前没有手动主机选择器。
- 开发脚本、local.properties 和本轮恢复脚本存在本机路径、用户、会话、设备地址假设，不能原样当跨机安装器。
- 继续开发还需恢复 SDK/JDK/编译工具及相关路径；只运行现成版不需要完整开发环境。

用户曾说明新电脑有其他操作方法。当前开发用电脑只靠右手 rightpad 控制，本机切换前按第 4 节准备独立恢复入口。[Windows 安装、覆盖与恢复](WINDOWS_INSTALLER.md)

##### 12.2 换手机

- 当前仅 Android 客户端，没有 iPhone 版本。
- 统一 App 的 `minSdk=31`、`targetSdk=36`。三星 SM-G9910 使用 Android 12。Android 12／12L／13 直接进入左手模式，Android 14 及以上可选左右手。用户决定保留 Android 12 支持，等以后换新手机后再结束。正式右手旧 APK 的最低版本仍为 Android 14。
- 用户明确不需要保存或迁移布局。换新手机可从默认布局开始，布局导入导出已从计划移除。现用手机的布局由现有 App 正常保存。Manifest 当前为 `allowBackup=false`。
- **Android 正式签名与发布 APK 继续暂缓。** 原版调试签名 APK 曾与 0.1.0.2 在本机联机，最新运行组合见第 8 节。用户目前继续使用小米 14，暂不考虑换手机和 iPhone 移植。
- 触摸采样、密度和振动硬件可能不同，相同参数不保证完全相同体感；不因此自动改 Motion 或加补偿。

##### 12.3 容易遗漏的源码与签名

- .NET 10 源码、安装器和先前修复纳入 11 月 25 日源码交付。重建历史安装包时，使用第 8.2 节对应版本的构建输入快照。本机日常包使用 .NET 10，正式路径及独立启动入口见第 5 节。
- 当前 APK 是 debug 构建，项目没有专门的 signingConfig。换开发电脑/重装后可能生成不同 debug 签名，不能直接覆盖安装到旧手机。
- 未来若另获授权发布或换开发电脑后要继续覆盖现装 APK，再核对实际签名和 keystore 的可恢复性。调试 keystore 通常在开发用户 `.android\debug.keystore`，实际位置仍需核对。签名密钥盘点和备份尚未执行。
- 当前普通用户版本仍为 `0.1 / versionCode 1`，不能只按版本号区分 APK，应使用哈希与签名。

完整迁移包仍是讨论方案。第 8 节记录了 Windows 安装版从 0.1.0.1 覆盖升级到 0.1.0.2 的本机实测，也列出了 11 月 28 日验收的接收器构建、双机 APK 和升级前备份。后续涉及设备、系统重装、签名或 Git 写入时按各轮授权处理。

相关外部核对入口：

- [Android APK 签名说明](https://developer.android.com/studio/publish/app-signing.html)
- [Android API 等级对应](https://developer.android.com/guide/topics/manifest/uses-sdk-element)
- [上游 Windows 驱动、平台及机器许可说明](https://github.com/LizardByte/libvirtualhid/blob/master/docs/windows-driver.md)

#### 13. 证据、测试、Git 与工具约定

- 源码分析、构建、回归、部署、实际加载版本、生产链路、真人游戏和真实回滚分别报告。
- 测试结果按候选版本引用。安装版 0.1.0.2 的 .NET 10 回归及本机升级见第 8 节。11 月 8 日旧正式版的 829/829 和 21/21，以及 10 月 23 日的 785/785，分别属于各自交付。
- 不因用户问状态或文档整理重新全量构建、测试和部署。
- 故障回归优先 fake、替换接口、回环和独立端口，避免真实输入。
- 失败尝试与修正后重测都保留，不能只报成功摘要。
- 用户观察过构建/测试负载期间输入更容易卡，不等于正常游戏卡顿根因已经确认；避免无意义并行重负载，不擅自改进程优先级。
- PowerShell 5.1 与 7 的脚本、JSON 日期、编码及 stderr 行为有差别；按实际独立环境核对。
- 进程、端口、CIM 或计划任务只读查询若受限，先找安全替代并说明限制，不因补证据提权或改 ACL。
- 每轮 Git commit/push 单独授权；不要 reset、checkout 回退、改历史或 git clean，不为了“干净工作树”清掉真实工作。
- 不自动压缩、去重、迁移、删除归档、holds、失败记录、源码导出或恢复包。
- 没有新授权，不修改 DeepSeek Harness、电脑操作插件或 C:\leftpad。

#### 14. 新会话的推荐阅读顺序

1. 完整读本文件，重点看顶部的当前接手状态、第 2.4 节的统一方案、第 3.3 节的倒计时方法和第 8 节的正式版本及备份。
2. 根据用户当轮要求，依次读当前 AGENTS、架构、相关产品契约与交付记录。
3. 涉及旧证据时查历史交付和归档索引，按路径映射定位资料。

核心资料：

| 文件 | 用途 |
|---|---|
| [原用户约定](C:/rightpad/docs/USER_PREFERENCES_AND_WORKFLOW.md) | 长期条件与完整历史；个别状态滞后，结合本文件更新 |
| [AGENTS](C:/rightpad/AGENTS.md) | 当前工程约束；顶部覆盖说明优先于被替代旧段 |
| [架构](C:/rightpad/docs/ARCHITECTURE.md) | 模块职责及历史演进 |
| [接收器界面](RECEIVER_UI.md) | 引力船坞六个页面、两部手机的独立连接灯、按需查看电量、托盘与诊断确认 |
| [局域网发现](DISCOVERY_PROTOCOL.md) | 两机发现电脑、左手显示当前按键、电量的按需请求和离线过期 |
| [Motion](C:/rightpad/docs/MOTION_ENGINE.md) | M-R1/C-Z1 与固定算法 |
| [Receiver 本地 M/C](C:/rightpad/docs/RECEIVER_TOUCH_MODE.md) | 模式选择权威 |
| [Ring 菜单](C:/rightpad/docs/MODE_SHORTCUT_MENU.md) | 当前菜单交互 |
| [固定三区域](C:/rightpad/docs/MODE_FIXED_REGIONS.md) | 手势档位、UP 动作与 MOVE 反馈 |
| [Mode 接触协议](C:/rightpad/docs/MODE_CONTACT_PROTOCOL.md) | 与普通 Touch 取消分开的 Mode 生命周期 |
| [普通 Touch 取消](C:/rightpad/docs/TOUCH_CANCELLATION_PROTOCOL.md) | 最新 type9/RPTC |
| [触觉反馈](C:/rightpad/docs/HAPTIC_FEEDBACK_PROTOCOL.md) | 普通点击确认与去重 |
| [右手屏幕键](C:/rightpad/docs/SCREEN_CONTROLS.md) | 当前 B、M 及历次控件行为 |
| [远程布局协议](C:/rightpad/docs/REMOTE_LAYOUT_PROTOCOL.md) | 草稿/试用/保留/恢复 |
| [软件绘制真人反馈](C:/rightpad/docs/MODE_MENU_CURSOR_SOFTWARE_FOLLOWUP_20261022.md) | 用户“明显改善”及证据边界 |
| [Virtual HID 启动重试交付](C:/rightpad/docs/VHID_STARTUP_RECOVERY_20261108.md) | 仓库原正式包的修复、部署和恢复证据 |
| [Windows 安装说明](C:/rightpad/docs/WINDOWS_INSTALLER.md) | 0.1.0.2 自包含构建、覆盖升级和失败恢复 |
| [2026-10-23 可靠性交付](C:/rightpad/docs/INPUT_RELIABILITY_DELIVERY_20261023.md) | 三项已交付修复的历史记录 |
| [Mode 鼠标键交付（已部署 P2）](C:/rightpad/docs/MODE_MOUSE_BUTTONS_DELIVERY_20261023.md) | 鼠标键契约、验证数字、候选/备份、保护与部署（§7B） |
| [开发产物流程](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS.md) | 当前构建/测试/备份入口 |
| [归档统一索引](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/archive-index.md) | 五批迁移及新旧路径映射 |

#### 15. 可直接贴给新对话的开场文字

现行开场文字见首页。[新对话提示词](#新对话提示词)

#### 16. 后续维护约定

- 本文件是项目内固定的交接入口；后续在用户授权的文档维护或任务交付范围内更新，不必为每轮重新建立一个主入口文件。
- 更新整理日期；长期偏好、当前实现、历史记录、待验收和建议分开维护。
- 完成的新任务以实际交付、源码或证据为依据同步；未实施的建议不能升级成已完成事实或自动授权。
- 运行快照必须注明核对时间，及时替换当前版本与证据入口；历史 PID、哈希和测试数不充当下一轮默认值。
- 用户的真人反馈按具体版本和场景记录；不能拿自动化通过覆盖未验收项。
- 已完成任务从待办中移出，避免新对话重复开发；尚未授权的候选仍保留授权边界。
- 历史交付报告、失败证据和归档索引保留原意；本文件只汇总当前理解，不倒改历史成功与恢复证明。
- 项目工程规则以当前 AGENTS 和相关任务契约为准，用户最新明确要求优先；本交接文件不自行扩大实施范围。
- 原用户约定文档保留长期背景并链接到这里；当前工作区日期版是 2026-10-23 的快照，后续以项目内本文件为持续维护版本。

---

本页是持续维护的交接入口。长期用户约定保留在原文档，具体操作以用户当轮要求和当前现场证据为准。
