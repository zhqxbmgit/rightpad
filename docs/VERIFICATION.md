# 如何选择验证

## 个人双眼识别

| 需要验证的内容 | 依据和边界 |
|---|---|
| 原机 TCN 加密版本库 | [构造验证](T10_TCN_LIBRARY.md#构造验证)使用 [Test-FaceTcnLibrary](../tools/Test-FaceTcnLibrary.ps1)。核对配对校验、两版保存、跨进程加载、选择回退、故障停用、取消和写入失败 |
| 真人端与模型保存 | [Test-FaceTcnLive](../tools/Test-FaceTcnLive.ps1)以构造材料覆盖完整流程。另行获准的 [r105、r106](T10_TCN_LIBRARY.md)已验证个人保存和原机新进程 CPU 加载。r106 在预览前关闭，不复用单次包 |
| 本地可移植副本 | [Test-FacePortable](../tools/Test-FacePortable.ps1) 构造验证覆盖跨目录重载、原库不可访问、留存分组与失败回退。另见[已完成的两套本人当前版导出和新进程核对](T10_PERSONAL_DATA.md#本人两套当前版已导出)。另一账户或新电脑尚未实测 |
| 可移植目录试灯与示范留存 | [Test-FaceArchive](../tools/Test-FaceArchive.ps1) 仅用构造资料和离屏窗口核对双灯、取消、分组和重放。[工程复核记录](T10_PERSONAL_DATA.md#工程入口与复核)区分编译、无设备预检和本人试用。[第 9.1 步](T10_PERSONAL_DATA.md#首次真人示范留存)已完成示范留存，专用只读试灯见第 9.8 步。资料管理和直接试灯都不要求重新训练 |
| 单场轻闭与多天学习 | [第 9.2 至 9.5 步](T10_PERSONAL_MODEL_PLAN.md#轻闭离线比较)完成同场筛选和一次独立检查。[Test-FaceEase](../tools/Test-FaceEase.ps1) 只跑构造资料。个人比较另需授权。跨天留出、跨天手感与[多天联合训练](T10_PERSONAL_MODEL_PLAN.md#多天联合训练与针对性补学)仍待验证。只在非游戏时训练或比较 |
| 第 9.6 步新候选自由试灯 | [Test-FaceOnset](../tools/Test-FaceOnset.ps1) 分开编译构造端、真人端。[构造回归](C:/rightpad-artifacts/test-results/20261229-face-onset-r1/evidence/generated.log)核对内存训练、CPU 逐帧结果、双灯、停止和主动交回。[Start-FaceOnset](../tools/Start-FaceOnset.ps1) 默认无设备预检。已领取的包不能复用 |
| 第 9.7 步本机模型保存与启用 | [Test-FaceKeep](../tools/Test-FaceKeep.ps1) 通过[构造验证](C:/rightpad-artifacts/test-results/20261229-face-portable-r23/evidence/generated.log)和[独立重载与回退](C:/rightpad-artifacts/test-results/20261229-face-portable-r23/evidence/cold.log)。先确认另存，原选择不动，逐帧比对通过后再确认启用。构造回退与本人实际换版分开核对。个人成绩不写入技术证据 |
| 第 9.8 步同日重开 | [构造端 r30](C:/rightpad-artifacts/test-results/20261229-face-portable-r30/evidence/cold.log)只加载当前配对，检查版本限制、灯态、中断和主动交回。[Archive r4](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯) 的 OnsetLamps 已通过本人同日重开验收。只读使用已保存版，未重训。单次包已用，跨天另验 |
| 第 10.1 步单场适应性分析 | [Test-FaceAdapt](../tools/Test-FaceAdapt.ps1) 离线构建两个角色，用构造版核对 24 段、52 种条件、分眼隔离、逐帧重放和评分。[Invoke-FaceAdapt](../tools/Invoke-FaceAdapt.ps1) 默认只预检，个人分析逐次授权。详见[分析与证据](T10_PERSONAL_MODEL_PLAN.md#第-101-步单场适应性分析) |
| 第 10.2 步环境增强训练 | [Test-FaceAugment](../tools/Test-FaceAugment.ps1) 在非游戏时用人工图案完成三次串行离线训练、CPU 核对、四轮同帧比较及筛选检查。[Invoke-FaceAugment](../tools/Invoke-FaceAugment.ps1) 默认只预检。个人比较需当次授权，详见[方法与边界](T10_PERSONAL_MODEL_PLAN.md#第-102-步环境增强训练与比较) |
| 第 10.3 步 Wide 临时体验 | [Test-FaceWideTrial](../tools/Test-FaceWideTrial.ps1) 构建隔离两端，仅运行构造版。核验内存 Wide、原始与 63 种变化、实际 CPU 定位与模拟动作，检查主动交回及丢弃。[Start-FaceWideTrial](../tools/Start-FaceWideTrial.ps1) 默认无设备预检。真人包单次使用，见[复核方法](T10_PERSONAL_MODEL_PLAN.md#第-103-步-wide-临时真人体验) |
| 第 10.4 步自动恢复 | [Test-FaceContinuity](../tools/Test-FaceContinuity.ps1) 仅构造，核对新旧确认次数、独立计时释放、100 毫秒截止、恢复边界、多人、时钟异常、动作与关闭竞争及虚拟 30 分钟。[验证记录](T10_EYE_ACTIONS.md#第-104-步短暂中断自动恢复)与[离线日志](C:/rightpad-artifacts/test-results/20261230-face-continuity-r5/evidence/offline.log) |
| 第 10.5 步 Wide 自动恢复与右眼诊断 | [Test-FaceWideReview](../tools/Test-FaceWideReview.ps1) 构造训练、CPU 复核、原双眼面板、恢复、交回和丢弃。另有 `-NoticeOnly` 只用构造事件验证连续提示、点击作废和新目标保护。[r3 真人已退出，r5 仅显示回归](T10_EYE_ACTIONS.md#第-105-步-wide-自动恢复与右眼诊断)。不可重开单次包 |
| 第 10.6 步眨眼定位与识别连续性 | [Test-FaceBlink](../tools/Test-FaceBlink.ps1) 使用程序插画、通用 CPU 定位器、扰动坐标和构造时序。核对同帧裁剪、异常释放、恢复期限、辅助点冲突、歧义与 90,000 帧虚拟时钟。[独立验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r13/evidence/offline.log)及[防闪烁复查](C:/rightpad-artifacts/test-results/20261230-face-portable-r6/evidence/notice.log)都不涉及真人取景 |
| 第 10.7 步 Wide 真人连续性复验 | [Test-FaceWideReview](../tools/Test-FaceWideReview.ps1) 核对第 10.6 步定位接入、自动恢复前后逐帧一致、稳定后提示、异常提前停止和交回。[构造验证](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/verify.log)通过，真人已[退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r10/evidence/release.log)，连续性未通过，右眼专项未进入。不可重开 |
| [第 10.8 步定位版本回溯与最小对照](T10_EYE_ACTIONS.md#第-108-步定位版本回溯与最小对照) | [Test-FaceLocatorStudy](../tools/Test-FaceLocatorStudy.ps1) 核对历史技术清单、同画面单人与双人上限、睁闭眼对照、多人否决与提前停止。[r17 离线验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r17/evidence/offline.log)通过，未验证真人诱因 |
| [第 10.9 步真人定位专项对照](T10_EYE_ACTIONS.md#第-109-步真人定位专项对照) | [Test-FaceLocatorPair](../tools/Test-FaceLocatorPair.ps1) 核对同帧双结果、四段失效、主动结束与提示计时。[r20 构造验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/offline.log)通过，单次真人已交回并[正常退出](C:/rightpad-artifacts/test-results/20261230-face-continuity-r20/evidence/release.log)，不可重开 |
| [第 10.10 步单人定位与自动恢复](T10_EYE_ACTIONS.md#第-1010-步单人定位与自动恢复) | [Test-FaceSingleRecovery](../tools/Test-FaceSingleRecovery.ps1) 使用构造插画和通用 CPU 单人定位，验证中断松开、稳定与放松、位置跳变、确认提示及点击失效。[r22 验证](C:/rightpad-artifacts/test-results/20261230-face-continuity-r22/evidence/offline.log)通过，未接入真人 |
| [第 10.11 步单人定位真人无输出体验](T10_EYE_ACTIONS.md#第-1011-步单人定位真人无输出体验) | [Test-FaceSingleTrial](../tools/Test-FaceSingleTrial.ps1) 分离构造与真人端，复核[插画阶段与亮灯](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/discard.log)、[短中断自动恢复、提示和动作](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/verify.log)及回传边界。r13 本人已交回，[正常退出](C:/rightpad-artifacts/test-results/20261230-face-portable-r13/evidence/release.log)，不可重开 |
| 第十一阶段 TCN 与动作模拟 | [Test-FaceEyeActions](../tools/Test-FaceEyeActions.ps1) 用新的 `20261229-face-tcnactions-rN` 任务核对原 TCN 判定、两眼三种动作、迟到结果、失焦、超时、同键来源和离屏界面。[r4 和原模拟工程回归](T10_EYE_ACTIONS.md#整合验证记录)仅使用构造输入，无取景、个人模型或真实按键 |
| 第十一阶段单次真人联动 | [Test-FaceTcnActionTrial](../tools/Test-FaceTcnActionTrial.ps1) 从构造双眼数组走 CPU 推理、亮灯、内存动作和交回。[构造记录与启动约束](T10_EYE_ACTIONS.md#第十一阶段真人无输出体验)区分模型选择保护、采集前检查、操作体验与主动分享。单次入口不得重复使用 |
| 第 12.1 步负载与长时构造 | [Test-FaceTcnLoadStudy](../tools/Test-FaceTcnLoadStudy.ps1) 使用新建的构造任务，分别核对 [本机绘图双段、虚拟长时和模拟提交时间](T10_LOAD_STUDY.md#第十二阶段验证准备)。默认 Full 各测 60 秒，Short 各测 3 秒，Trend 再用新进程单测开启 180 秒并拆分两进程资源变化。未实测本人模型或游戏 |
| 第 12.2 步固定视角对照 | [Test-FaceTcnGamePair](../tools/Test-FaceTcnGamePair.ps1) 分开编译 CPU 构造与单次版本。[Start-FaceTcnGamePair](../tools/Start-FaceTcnGamePair.ps1) 默认只做包校验与交回检查。实际权限、触发条件、停止和一次性限制见[专题](T10_LOAD_STUDY.md#第-122-步固定视角对照) |
| 第 12.3 步后台真人长测 | [离线构建和验证](../tools/Test-FaceTcnEndurance.ps1)使用构造时序流与插画，核对六段统计、异常停止与动作清空。[单次启动](../tools/Start-FaceTcnEndurance.ps1)默认仅校验，现场取景适用[长测说明](T10_LOAD_STUDY.md#第-123-步-tcn-后台长测) |
| 第 12.4 步后台连续性构造 | [Test-FaceTcnEndurance](../tools/Test-FaceTcnEndurance.ps1) 显式指定 `-Mode Probe` 做 180 秒插画、`-Mode Checks` 做边界、强制过期、释放和完整回归、`-Mode Study` 做 1,800 秒实钟插画。每次用新任务目录，三个模式仅编译构造版，无真人入口、摄像头程序和个人库。参见[连续性诊断](T10_LOAD_STUDY.md#第-124-步后台识别连续性) |
| 第 12.5 步三分钟后台验证 | [Test-FaceTcnEndurance](../tools/Test-FaceTcnEndurance.ps1) 使用 `-Mode Short` 构建 180 秒新单次包并执行无设备验证，含准备及运行中断。 [Start-FaceTcnEndurance](../tools/Start-FaceTcnEndurance.ps1) 的 `-Short` 与长测凭据互斥，默认只做预检。授权及进度见[短测专题](T10_LOAD_STUDY.md#第-125-步三分钟后台短测) |
| 第 12.6 步后台连续性复测 | [Test-FaceTcnEndurance](../tools/Test-FaceTcnEndurance.ps1) 使用 `-Mode Preflight` 核对虚拟 1,800 秒、实钟 180 秒插画、准备及计时中断。[启动器](../tools/Start-FaceTcnEndurance.ps1)默认校验长测时长、完整结果和中断诊断，实测须当次授权及本人开始。见[复测专题](T10_LOAD_STUDY.md#第-126-步后台连续性复测) |
| 第 13.2 步独立真人诊断 | [Test-FaceEyeProbe](../tools/Test-FaceEyeProbe.ps1) 离线构建、构造插画完整流程、实际裁剪与输入对照、失去目标、主动交回和退出。默认预检不取景。见[诊断验证与现场](T10_EYE_ACTIONS.md#诊断验证与现场) |
| 第 13.2 步独立程序真人体验 | [Test-FaceDeskTrial](../tools/Test-FaceDeskTrial.ps1) 离线编译构造和真人版，构造插画通过 CPU 定位，验证同窗和跨进程重开、设置、后台、暂停松开、手动确认与退出。启动器默认只预检，真人入口逐次授权。详见[构造记录](T10_EYE_ACTIONS.md#独立程序构造验证) |
| 第 13.1 步独立桌面程序 | [Test-FaceDesk](../tools/Test-FaceDesk.ps1) 编译两个无摄像头候选，仅运行构造版离屏验证。覆盖跨进程重开、设置保存及失败、构造 CPU 推理、后台模拟、暂停恢复、清空与故障。详见[桌面构造验证](T10_EYE_ACTIONS.md#桌面构造验证) |
| 游戏和真实输入 | [旧 B 游戏和长时运行](T10_LOAD_STUDY.md)已结束。当前 TCN 已完成独立游戏对照和后台长测。[动作设置](T10_EYE_ACTIONS.md)目前只做内存模拟。无输出验证不授予接键或部署权限 |

### 早期工程和对照

[本人首次 TCN 试灯准备](T10_TEMPORAL.md#第一次个人体验)使用 [Test-FaceTcnTrial](../tools/Test-FaceTcnTrial.ps1)，以插画定位及程序绘制的双眼片段验证内存训练、独立检查和试灯。另行授权的真人单次包只由 [Start-FaceTcnTrial](../tools/Start-FaceTcnTrial.ps1)领取，未经再次授权不得重复取景或训练。已领取包均已结束。个人回传不写入工程文档。

[短时序识别](T10_TEMPORAL.md)使用 [Test-FaceTcn](../tools/Test-FaceTcn.ps1) 创建单独的构造任务。检查成对图片、完整序列分组、弱标注演练、训练与 CPU 一致、相同末帧不同历史、按真实动作窗口统计的构造回归、异常撤销、原双灯样式与主动交回。只有非个人构造模式，没有摄像头及真实输入启动器。不得把构造单帧结果当作旧 B 的验证。

[自然睁眼与动作恢复](T10_EYE_ACTIONS.md#自然睁眼与动作恢复)沿用 Test-FaceOriginalLamp 和独立单次启动流程。[三路回归](../windows/Rightpad.Face.OriginalLamp/RecoveryChecks.cs)检查预览参考不足及确认边界、原判定一致性、弱恢复和缓慢过渡、持续闭眼、眨眼否决、紧邻双亮、换眼、中断与累计统计。构造验证不推断真人漏触或误触率。个人汇总只在主动交回后于对话内判读。

[原版自由试灯复现](T10_EYE_ACTIONS.md#原版自由试灯复现)使用 [Test-FaceOriginalLamp](../tools/Test-FaceOriginalLamp.ps1)，以 AutoFit r3 已有构建清单为准复核共享源码、试灯代码片段、采集程序和界面。使用非个人构造序列和插画测试 60 秒全流程、统计、窗口和释放。另按当轮授权使用 [Start-FaceOriginalLamp](../tools/Start-FaceOriginalLamp.ps1) 的独立单次包。禁止重用原包，不能将本人的汇总写进工程记录。

[四方案自由操作同场对照](T10_EYE_ACTIONS.md#四方案自由操作同场对照)由 [Test-FaceEyeTrial](../tools/Test-FaceEyeTrial.ps1) 使用非个人构造数据验证。覆盖左右连续、双向快速交替、紧邻双触发、片段与单帧去向、时间边界、检查期间触发、中断清空、构造插画端到端、结果封口和仅主动回传。原 13 段提示流程保留虚拟时钟回归。实际尝试次数未知，不用信号组数估计本人漏触率。

[四方案同场自动对照](T10_EYE_ACTIONS.md#四方案同场自动对照)由 Test-FaceEyeTrial 使用构造信号和非个人插画验证。离线自动走完 13 段，核对原版一致性、放松与波动规则、未命中原因、误触、提示中断、推荐保守性和主动回传保护。真人比较另按本场授权打开。

[自然轻闭与双单击回归](T10_EYE_ACTIONS.md#自然轻闭和双眼单击)对照原版自由试灯和动作版的同帧结果，分别检查短暂不确定、连续同侧确认、明确否决、持续闭合和再次放松。先通过离线验证，再按当轮授权使用全新单次体验包。

[第七阶段真人无输出体验](T10_EYE_ACTIONS.md#首次真人无输出体验)使用 [Test-FaceEyeTrial](../tools/Test-FaceEyeTrial.ps1) 独立离线验证。[Start-FaceEyeTrial](../tools/Start-FaceEyeTrial.ps1) 默认仅核对证据。单次真人窗口需另有本人授权并由本人点击开始。核对取景和定位的正常退出，个人汇总只在主动交回时判读。

[第七阶段动作设置](T10_EYE_ACTIONS.md#验证)使用 [Test-FaceEyeActions.ps1](../tools/Test-FaceEyeActions.ps1) 的全新独立任务。EXE 离屏检查动作、超时和释放、七种尺寸的选键目录、固定安全底栏及真实调度计时。只喂虚构分数，模拟状态不会发往设备。本人上手、取景和输出分开验收。

[真实双段对照](T10_LOAD_STUDY.md#真实游戏双段对照)使用 [Test-FaceGamePair](../tools/Test-FaceGamePair.ps1) 和全新独立任务。构造验证使用合成模型、程序绘图和模拟事件。现场另需本人授权，运行 [Start-FaceGamePair](../tools/Start-FaceGamePair.ps1) 默认只核验清单。必须核对两段逐帧来源、切换、取景与定位应答退出和本人场景确认，手感优先。本人回传的个人数字不得写入技术证据。

《赛博朋克 2077》[游戏端逐帧权限预检](T10_LOAD_STUDY.md#逐帧权限与现场入口)独立于构造工程。Test-FaceGameCheck 默认运行离线模拟，Start-FaceGameCheck 默认只核验包。现场仅经本人主动点击向 Windows 申请本次权限，先核对独立停止保护和隐藏窗口的 120 次提交。禁止用累计计数替代逐帧时间。

[游戏事件与停止保护](T10_LOAD_STUDY.md#游戏帧事件构造验证)使用 [Test-FaceGameProbe](../tools/Test-FaceGameProbe.ps1) 和独立新任务。只回放程序构造的 DXGI 记录、菜单与焦点状态及清理回执。真实 Windows 绑定仅编译，不链接、不执行。真实菜单、提交间隔与追踪停止仍待现场单独核对。

《赛博朋克 2077》的[自动连测](T10_LOAD_STUDY.md#复核入口)使用 Test-FaceLoadStudy 的 Auto。用同一个构造进程从关闭识别自动过渡到开启识别，验证一轮一次开始、自动停止、切换时失焦不续跑、游戏提交与显示时间分离。无真实游戏或本人数据。

[阶段 6 独立负载验证](T10_LOAD_STUDY.md#复核入口)使用 [Test-FaceLoadStudy](../tools/Test-FaceLoadStudy.ps1) 和全新任务目录。Check 验证安全停止、游戏帧时间算法、虚拟长时统计、离屏界面、CPU 内核及定位进程中断清理。Short 增加三段实时时钟构造对照。All 再加五分钟完整链路和汇总。Memory 另做主动回收前后的构造进程内存检查，不能混入性能计时。没有真实游戏、本人版本、取景或输入路径。不能把合成游戏帧率或识别处理率当成实测游戏帧率。

[自动选图和已保存模型对照](T10_PERSONAL_AUTOFIT.md#构造验证)由 [Test-FaceAutoFit](../tools/Test-FaceAutoFit.ps1) 的 Prepare 验证。隔离构造版覆盖自动主帧、相邻帧边界、重做和跨轮补足。用故意认错侧的旧版测新版胜出和回退，用单独训练的绘制旧版测结果接近时文件保持原样。复核相同动作、同一组全新检查、CPU 双灯、重开和释放。[Start-FaceAutoFit](../tools/Start-FaceAutoFit.ps1) 默认只离线核对。真实范围见[本场授权](T10_PERSONAL_AUTOFIT.md#授权和资料)。下方是此前各版。

[当次选图与三版比较](T10_PERSONAL_COMPARE.md#构造验证)使用 [Test-FaceCompare](../tools/Test-FaceCompare.ps1) 的 Prepare 做无设备验证。覆盖即选即清、最多六轮、按事件比较、单次检查取景的模拟、推荐、双灯及版本管理。[Start-FaceCompare](../tools/Start-FaceCompare.ps1) 默认只核对证明。真实取景、训练、保存、加载或管理本人版本须分别按本次范围处理。以下 Library 与 PersonalFit 为此前记录。

[多轮、本机版本与独立试灯](T10_PERSONAL_LIBRARY.md#构造验证)覆盖重复轮次、跳过补足、取消、写盘失败、分版加密、损坏拒绝、重开、回退、删除及加载后 CPU 双灯。使用新项目的 [Start-FaceLibrary](../tools/Start-FaceLibrary.ps1) 默认路径只核对证明。下方 PersonalFit 的两场旧包均已使用，不重新启动。

[阶段 4、5 的工程验证](T10_PERSONAL_FIT.md#无设备验证)用合成图测试误选、整段留出、数字对照缺测、CUDA 参数更新、内存导出和 CPU 判定一致性。另验取消、失焦、仅训练与第二次预览的分离。完整联测用绘制人脸检查每次灯亮、保持、眨眼和熄灭。备包核对使用 [Start-FacePersonalFit](../tools/Start-FacePersonalFit.ps1) 的 `-VerifyOnly`，不会领取单次标记。本人训练与试灯另行授权和验收。

[阶段 3 本人看图选一组](T10_GUIDED_DEMONSTRATION.md#本人看图选一组)的检查以选中画面的真实来源为准。用绘制的双眼测试单帧变化、普通眨眼、明显跟眯、多次变化、提示边界和中断。离屏检查翻页、排除、重选、连点、超时、失焦、位图清空与本人自愿回传文字。计时联测核对摄像头模拟源和 CPU 定位退出后才出现选图，以及六段各自配对的原始帧。旧版自动判断用例作回归对照，不能代表本人的选图体验。

[现行开发方案](T10_PERSONAL_MODEL_PLAN.md)的[第一批构造验证](T10_BINOCULAR_SYNTHETIC.md)已完成。独立脚本可重放已冻结的合成模型，也可以从头进行合成训练、导出、CPU 核对和离屏验证。本人短示范、个人训练、自由亮灯、游戏负载与输出各按[验收条件](T10_PERSONAL_MODEL_PLAN.md#验收与停止条件)另验。下列旧试验只用于追溯各自实现。无需为新版逐项重跑。旧观察入口和个人资料均无使用授权。

[阶段 3 配对重构的构造验证](T10_GUIDED_DEMONSTRATION.md#配对重构的构造验证)核对实际选中的原始帧，覆盖轻闭、明显跟眯、普通眨眼干扰、变速、错侧、回睁和中断。另验官方 CPU 定位、离屏窗口、六段实际计时和清空。Pairing 只跑图案及离屏检查，Check 加入构造人脸联测，Prepare 另编译适配器和核验单次包。真实取景按[独立核验与单次运行边界](T10_GUIDED_DEMONSTRATION.md#核验和单次运行边界)另行授权。旧 guided-r12、steady-r8 和 steadyagain-r2 均已使用，不再启动。不能从技术退出记录推断本人配对情况。

## 早期成像与双眼试验

[曝光和帧率对照](T10_EXPOSURE_STUDY.md#隔离验证)使用独立 Test-FaceExposureStudy.ps1，经 NewTask 验证 Windows 读取适配器、两套运行环境的固定字段、4K 三档时钟、同帧眼区与五张离屏界面图。只使用构造数据，不开设备，不载入模型。

[P3o 自适应观察](T10_PERSONAL_ADAPTIVE_P3O.md#隔离验证)沿用 TestFacePersonalSample，新增 8 个构造流程和 P3n 检查。验证等待期间不提示、跳过、延长回睁、硬上限、版本 3 时钟、排除段清空、双重保留和退出。ViewFacePersonalSample 只用于获准的单次取景。

[P3n 个人动作分段](T10_PERSONAL_SEGMENT_REVIEW_P3N.md#验证与结果)复用 TestFacePersonalCurves 构造验证，核对方向互换、前缀一致、时钟边界、回落再闭、参考不可达、缺测和自然对照。ReadFacePersonalSegments 只在获准时读取指定两场个人资料，分场结果不入通用证据。

[P3m 本机曲线](T10_PERSONAL_CURVES_P3M.md#隔离验证)使用 TestFacePersonalCurves。构造资料验证标签隔离、量程、送达时钟、变动分段、缺测、窗口操作和只读边界。ReadFacePersonalCurves 会访问本人的两场加密资料，需当轮授权。单独核对原件一致性，个人结果不进通用日志。

[P3l 开场检查](T10_PERSONAL_SEGMENTS_P3K.md#p3l-开场检查)继续使用 TestFacePersonalSample。除原有分段场景外，还须验证计时前不进样本、立即就绪与延迟就绪、第四次结果在 14999 和 15000 毫秒时的区别、分类计数、无回包、失焦、取消及官方模型处理 4K 构造画面始终未检出人脸时的退出。P3h、P3j 独立检查的 5 秒开场不变。

[P3k 分段观察](T10_PERSONAL_SEGMENTS_P3K.md#隔离验证)沿用 TestFacePersonalSample，检查 14 种构造路径、跳过提示、完整段独立回放、中断段全部眼部读数清空、双重保留及退出保护。下方 P3g 的 750 毫秒停止边界仅为历史测试。ViewFacePersonalSample 每次需要独立授权和未使用的验证包。区分程序完成、本人确认、是否保留和单眼识别验收。

[P3j 独立跟踪对照](T10_PERSONAL_TRACKING_P3J.md#隔离验证)使用 TestFacePersonalTrackCheck。验证独立位置估计、真实缺测和不给坐标的分开统计、恢复冲突、丢失、取消、失焦及异常退出。ViewFacePersonalTrackCheck 在当次获准时一次性使用，核对是否真的形成汇总及独立进程释放。

[P3i 眼周跟踪](T10_PERSONAL_TRACKING_P3I.md#隔离验证)使用 TestFacePersonalTracking。仅在构造画面上复测 P1 至 P3c、移动与闭眼、初始位置误差、遮挡与漂移、错误返回、帧时效、共享内存及计算开销。没有真人入口。

[P3h 双眼定位诊断](T10_PERSONAL_LOCATION_P3H.md#隔离验证)使用 TestFacePersonalLocation，复测 P1 至 P3g 后检查九组构造流程与官方模型无脸路径。获准后 ViewFacePersonalLocation 仅一次，检查实际提示、技术汇总、无逐帧样本和两个进程退出，动作完成情况与算法验收分开。

[P3g 个人观察](T10_PERSONAL_SAMPLE_P3G.md#隔离验证)使用 TestFacePersonalSample 验证构造场次、无脸及恢复、标记、加密回读、删除与过期。检查固定参照、位置或眼宽超限后重新累计四次、749 和 750 毫秒边界、三路状态清空及中断动作不配对。ViewFacePersonalSample 仅供单独获准的单场使用。区分设备退出、完整观察和本人样本保留。个人资料不得进普通日志。

[P3f 自然观看联合检查](T10_PERSONAL_CHECK_P3F.md#工程与验证)使用 TestFacePersonalCheck。构造 20 秒时序和跨进程无脸检查通过后，仅按当轮授权用 ViewFacePersonalCheck 启动一次。分别核对模型和摄像头的应答、退出以及汇总覆盖。

[P3e 真机预览](T10_PERSONAL_PREVIEW_P3E.md#程序和隔离)使用 TestFacePersonalPreview 复测 P1 至 P3c 及无设备视频与跨进程图案预览。仅在当轮明确授权下使用 ViewFacePersonalPreview，由本人点击取景。核对采集和预览计时、停止应答、退出及本人反馈。

[P3d 官方模型通信](T10_PERSONAL_WORKER_P3D.md#验证和证据)使用 TestFacePersonalWorker。会实际加载本机官方模型，仅用构造图检查预览停止、无脸返回、失焦后收完回包和进程退出。摄像头与真人路径另验。

[P3c Tail 接入](T10_PERSONAL_TAIL_P3C.md#验证和证据)使用 TestFacePersonalTail。先跑 P3b，再用合成 4K 图、模拟模型回包和三场构造时序核对同帧、方向、缺测与退出。真实模型工作端、摄像头跨进程传输和设备释放另验。

[P3b 模拟窗口](T10_PERSONAL_WINDOW_P3B.md)使用 TestFacePersonalWindow。包含 P3a，另做 WPF 离屏渲染、按钮命中与事件、受限目录、两个独立进程间的中断恢复检查。桌面操作及真人设备释放另验。

[P3a 独立样本管理](T10_PERSONAL_MANAGEMENT_P3A.md)使用 TestFacePersonalManagement。先复测 P1 和 P2，再检查假来源生命周期、确认与保留分离、歧义配对、失败不发布和删除重试。未验证真人观察端或正式个人存储。

[P2 自然参考与环境适应](T10_PERSONAL_REFERENCE_P2.md)使用 TestFacePersonalReference。先跑 P1，再检查两份受保护副本和未改动的原第五版。使用构造数值和灰度条验证放松参考、冻结、中断、恢复及误报代价。真人定位、长期使用和按键安全另行验证。

[P1 个人动作数字回放](T10_PERSONAL_REPLAY_P1.md)使用 TestFacePersonalReplay。只用构造数字检查 A4、左 L3＋右 A4、Tail V5 的回放一致性、时限、缺测、分歧、恢复和数据隔离。无设备、模型、界面或输出，不使用含官方模型的 TestFaceTail 代替。

Tiny 3 [近距离双眼同场对照](T10_NEAR_EYE_COMPARISON.md#早期构建和执行流程)的早期入口为 TestFaceNear 和 ViewFaceNear。[r5 实测](T10_NEAR_EYE_COMPARISON.md#r5-实际结果)按当时设备和机位理解。

[T10-3AD](T10_3AD_LID_PROFILE.md#验证记录) 使用 TestFaceLidProfile。仅构造数字，核对三处投影、采样误差、实时与各路停止前的区别、同一开头和事后配对。

[T10-3AC](T10_3AC_PERSONAL_SEPARABILITY.md) 记录早期个人动作可分性的设计依据。没有独立验证命令。

[T10-3AB](T10_3AB_EARLY_STRATEGIES.md#验证记录) 使用 TestFaceEarlyStrategies。仅用构造数字，逐帧核对原判定和同一开头的分支，区分命中、未报、错侧、误报，另比较实时读数和原打分共同可用的输入。

[T10-3AA](T10_3AA_EARLY_DIAGNOSTICS.md#验证记录) 使用 TestFaceEarlyDiagnostics。核对原八路状态和时刻、补充时点、缺失首因、取消及无方向反例。只验构造数字，不接设备。

[T10-3Z](T10_3Z_EARLY_COVERAGE.md#验证记录) 使用 TestFaceEarlyCoverage。对照采集与送达边界、缺测位置、放松与打分保护。先逐条检查 80 毫秒结果与 3V 相同，再看其他时限的事后覆盖。

[T10-3Y](T10_3Y_UNPROMPTED_OBSERVATION.md) 使用 TestFaceUnpromptedObservation 离线验证完整图案链路。ViewFaceUnpromptedObservation 仅按另行明确的真实观察授权启动。2026-12-16 的一次本人观察已完成。

[T10-3X 无摄像头官方模型验证](T10_3X_UNPROMPTED_MODEL.md#验证结果)使用 TestFaceUnpromptedModel。会加载现有官方模型。验证构造图案产生的空回包、发送后停止、无目标超时、无汇总和进程正常退出。3W 纯数字入口仍不加载模型。

[T10-3W 无提示接入](T10_3W_UNPROMPTED_INTEGRATION.md#离线验证)使用 TestFaceUnpromptedIntegration。构造同帧回包并验证静止参考、两种自然参考独立冻结、八路统计、错帧、超时、停止和离屏控件。设备、识别进程、真实桌面与个人表现均未验证。

[T10-3V 无指令观察工具](T10_3V_UNPROMPTED_STUDY.md#验收与证据)使用 TestFaceUnpromptedStudy。核对背景、变化段、准备失败、到达时间、测点冲突、复位和同段重复。分开局部符号、方法误报候选和不可用时长。当前只有合成回归。

[T10-3U 局部运动可靠性](T10_3U_LOCAL_RELIABILITY.md#怎样复算)使用 TestFaceLocalReliability。分开核对各点坐标与投影间距扰动、采样间隔与相位、独立复核组、全程覆盖、顺序符号和最终候选。构造误差上限不能作为设备精度或本人验收标准。

[T10-3T 个人动作模型工具](T10_3T_PERSONAL_STUDY.md#复测与边界)使用 TestFacePersonalStudy。分别核对同均值局部顺序、相同前缀、提示和场次隔离、中断恢复、全程及共同有效事件、最晚证据和结果到达时刻。合成断言通过可以同时存在误报、漏判和拒判。

[T10-3G 四方案同帧对照](T10_3G_EYE_PARALLEL.md#如何阅读日志)须先核对各方法的参考数量、同一时段的可用读数及中断。区分合成验证、本人观察和实际按键体验。

[T10-3F 离线对照](T10_3F_EARLY_STUDY.md)随 TestFaceEyeStudy 一起执行。分开报告常规命中、延迟双眼闭合、分数共同偏移、测点冲突和越线领先。

[T10-3E 双眼联合观察](T10_3E_EYE_JOINT.md#离线验证与证据)把构造的眼部数据、官方模型处理无脸合成图案和本人取景分开核对。离线通过不代表真实左右眼可分。

[文档目录](README.md) · [构建命令与输出路径](DEVELOPMENT_ARTIFACTS.md) · [控制恢复](OPERATIONS.md)

先按改动选择证据。查资料或整理文档时只核对文件、链接、源码和差异。任何可能操作实际桌面、手机或正式实例的验证都按当轮授权和恢复要求进行。

眼睑几何及自然跟眯用 [T10-3D 合成研究](T10_3D_EYE_STUDY.md#构建复测和验收)。常规对照和延迟双眼闭合反例分别报告，后者仍能复现误判。通过不代表本人识别验收。

## T10-3C 本人双眼动作观察

[实测及限制](T10_3C_EYE_MOTION.md#实机与验证)。TestFaceEyeMotion 离线检查同帧分眼归一、闭合次序、恢复、缺失、窗口和停止。ViewFaceEyeMotion 等本人开始。分别核查引导完成、分数配对、间距有效性和几何段完整性。对照自然眨眼，不能由提示方向相符直接推算识别率。

## T10-3B-2 控制能力与帧率

[测试与结果](T10_3B2_RATES.md#验证与复测)。TestFaceRates 离线验证三档时间戳、重复画面、观察协议和预览。ProbeFaceRates 只查询真实视频设备。ViewFaceRates 分档短测，分别记录取帧、相邻画面全等、推理、结果间隔、眼周统计和 CPU 占用。小米操作手感由本人另行确认。

## T10-3B 分辨率与临时变焦对照

[实测与复测](T10_3B_COMPARE.md#验证与复测)。TestFaceCompare 离线验证三种尺寸、预览绘制与清除、变焦渐变和写入失败恢复。ViewFaceCompare 只切换本次采集规格。ViewFaceZoom 单独试用临时变焦，核对同一轮 1080p 原取景、实际稳定值和恢复记录。分别记录采集率和有效结果率。检出面部不能证明单眼区分成功。

## T10-3A 成像诊断

[现有取景基线](T10_3A_OPTICS.md)。TestFaceOptics 验证已知几何、局部图像、无效值和空结果。ViewFaceOptics 打开实际摄像头，只读查询控制参数，以自然状态估计眼部有效像素。分开报告设备原始值和已确认倍率，保留未知项。

## T10-3 双眼专项观察

[双眼配对及真实观察](T10_3_EYES.md)。TestFaceEyes 使用构造读数和合成图。ViewFaceEyes 获授权后由本人启动引导。分开检查提示是否完整、本人实际动作、有效配对、同帧分差与持续跨度、进程退出。不可根据提示次数推算识别准确率。

## T10-2 真实自然观察

[真实结果及适用范围](T10_2_NATURAL.md)。TestFaceNatural 加载官方模型并使用合成色块。ViewFaceNatural 按当轮授权短时打开指定相机。每次统计分开记录取帧、推理、检测到面部、超时、画面更新、进程退出和本人体验。两次观察后本人确认画面流畅、读数正常变化、小米操作未受明显影响。仅首次完整统计，第二次提前停止。未经动作对照，不据此认定单眼、眉毛或下巴可触发。

## T10-1 独立取景

[离线检查、真实相机数据和本人验收范围](T10_1_CAMERA.md)。TestFaceCamera 仅运行色块和故障检查。ProbeFaceCamera 和 ViewFaceCamera 使用真实相机，需本轮有对应授权。r3 三次采集正常关闭，本人反馈上下颠倒。r4 旋转和镜像离线测试通过，真实取景 35 秒正常关闭，本人确认正立和左右方向均符合习惯。

## 面部验证 T09 无相机组合验证

2026-12-15，见[实际范围、分项证据和复测入口](T09_OBSERVATION.md)。TestFaceObservation 17/17，TestFaceModel 12/12，另复测原 429/429 及独立自检。两项模型实验使用原版库和内存合成无脸图，合成动作仅用于只观察隔离检查。未验证真人、实际相机或真实输出。

## 面部验证 T08～T09 专项修复

2026-12-15，见[修复前复现、失败分析、回归命令与证据](FACE_REVIEW_T08_T09.md#专项修复与验收)。TestFaceStream 102/102、TestFaceVectors 26/26、TestFacePreview 41/41、TestFaceManager 40/40、TestFaceValidation 220/220，独立候选自检通过。仅使用虚构输入和离屏显示，不含真实模型或摄像头。

## 面部验证 T09-5 实时预览

使用 [TestFacePreview](T09_5_PREVIEW.md) 复测独立画面管道、限帧、暂停绘制、故障、旧目标点击及离屏 WPF 像素。不会启动真实模型或摄像头。预览与数值来源共用管理进程，变动时也要核对下述 T09-4 时序、管理与数值进程用例。实际取景和本人体验另行验收。

## 面部验证 T09-4 单人模拟

见[验收报告与复测命令](T09_4_SINGLE.md)。TestFaceStream 验证人工时钟与单人判定，TestFaceVectors 用独立 Python 标准库进程发送虚构动作，TestFaceManager 复测原进程管理，BuildFaceValidation 加 TestFaceValidation 复测共享 Core 和原有离屏验证窗。这四组均不加载真实模型。TestFaceModel 是单独的原版模型实验入口，须按当轮范围使用。

## 面部验证 T07 专项修复

2026-12-15，按[五项审查记录](FACE_REVIEW_T01_T07.md)补测。使用 [BuildFaceValidation 和 TestFaceValidation](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)、独立任务目录、离屏 WPF、虚构观测、内存模拟键和进程内存储。保留每轮证据，回归失败的轮次未执行独立自检。

- [r1 构建环境](C:/rightpad-artifacts/test-results/20261215-140338-113-face-t07-review-r1/evidence/face-build.log) 默认 PATH 仅找到 SDK 8.0.422，未能构建。自 r2 起仅在构建、测试进程中指定此前使用的便携 SDK 10.0.404，未修改全局环境或 SDK 版本要求。
- [r2 修复前 213/219](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L273) 原 213 项通过，新增 6 组均复现。异常由离屏测试捕获，未在本人使用的窗口诱发崩溃。
- [r3 首次修复 217/219](C:/rightpad-artifacts/test-results/20261215-140651-093-face-t07-review-r3/evidence/face-tests.log#L212) 新增 6 组通过，但限制强度操作时一并拦截了未确认目标的观察预览。[校准换算](C:/rightpad-artifacts/test-results/20261215-140651-093-face-t07-review-r3/evidence/face-tests.log#L212)及[切换五项后的信号显示](C:/rightpad-artifacts/test-results/20261215-140651-093-face-t07-review-r3/evidence/face-tests.log#L236)失败。恢复确认前的仅观察路径，保留确认后的试做资格检查。多人限制下禁用新强度操作，另加一组按钮尚未刷新就收到新观测的回归。

- [r4 完整回归 220/220](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-tests.log#L273) 任务 `20261215-140942-180-face-t07-review-r4`。逐条比对 T07-6 r4 原 213 项名称，全部保留并通过。上轮两项失败在[第 212 行](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-tests.log#L212)和[第 231 行](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-tests.log#L231)通过。末尾新增 7 组覆盖五项修复，包括按钮显示后才到达多人观测的情况。

**r4 候选核验。** [Release 构建](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-build.log)零警告零错误。[依赖](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-dependencies.json)仅三个面部工程。[七个候选文件](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-candidate.json)长度及 SHA-256 全部相符，测试目录内两份产品 DLL 与候选一致。核对三个 PDB 记录的工作区文件，核心 8 份、验证窗 38 份、测试 26 份均匹配。W32 存储和 W01 程序集检查通过。[隐藏示例自检](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-app-modules.json) PID 7084，退出码 0。观察到 125 个模块，包含候选 EXE 和两份产品 DLL，未见接收器、恢复程序或正式输出后端。

**离屏画面**　[撤销延时](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-review-delay.png) · [第二次动作解锁](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-review-unlock.png) · [多人时保留旧锁定](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-review-crowd.png) · [分类提示](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-review-classification.png) · [临界强度](C:/rightpad-artifacts/test-results/20261215-140942-180-face-t07-review-r4/evidence/face-review-precision.png)。复核默认窗口、安全底栏、主要按钮命中和受限工作区排版。未进行本人体验、跨显示器缩放或真实设备测试。未部署，未进入 T08。

## 面部验证 T07-6 J08 桌面体验

2026-12-15，[face-t07-6-r4](#面部验证-t07-6-综合隔离验收)，默认窗口。系统缩放 200%，主屏逻辑尺寸 1920 × 1080，工作区 1920 × 1032。没有改系统设置。

- 本人确认默认布局与目标确认、切换窗口及部分遮挡、最小化还原后三步通过。助手核对切回后检查仍等待模拟动作，还原后左眼峰值 92%，模拟 Xbox A 已释放，未保存 2 项。
- 助手接手保存操作时原窗口已显示「已保存」，无法追溯此前的保存过程。保留该窗口，另开同版独立验证窗，在未播放示例时重建左眼绑定 Xbox A 和启用两项修改。模拟空间不足后旧值仍为未绑定、关闭，两项草稿均保留。助手单击「重试保存」，回到动作调试，显示已保存，绑定与开关正确，无模拟键。单击「退出验证」后临时窗口消失，原窗口仍在。仅验证进程内存储。
- 此次保存失败、重试、退出记为代操作通过。本人决定跳过剩余体验。跨缩放对照未验证。失焦时的独立计时保护仍引用隔离测试，本次桌面体验未测持键到期。

## 面部验证 T07-6 综合隔离验收

2026-12-15，任务 `20261215-132325-167-face-t07-6-r4`。由助手运行隔离脚本，使用虚构观测、内存模拟键和进程内存储。[清单](T07_ACCEPTANCE.md#证据与结论) A01～J04 共 84 项按本次候选复核，逐行列出对应日志行。本人 J06、J07 沿用 T07-4 r8、T07-5 r4 的独立反馈，当时 J05、J08 尚未验证。后续决定见[体验记录](T07_ACCEPTANCE.md#最短体验路径)。本轮无本人操作或交互窗口代操作，未切换已打开的体验窗口，未接触手机、正式接收器、正式设置、真实输出、端口、摄像头或识别进程。未部署。

- **A01、A06**　[构建](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-build.log)零警告零错误。[构建步骤](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-targets.log)和[依赖](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-dependencies.json)只有三个面部工程，无外部包。[七个候选文件](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-candidate.json)长度与 SHA-256 全部相符，测试目录中的两份产品 DLL 与候选一致。W01 核验[核心](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/Rightpad.Face.Core.types.txt)及[窗口](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/Rightpad.Face.Validation.types.txt)的引用、导入和类型。W32 核验存储内容。独立 [隐藏示例自检](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-app-modules.json)进程 3248 退出码 0，观察到 140 个模块，包含本任务 EXE 和两份产品 DLL，未见 rightpad 接收器、恢复程序或正式输出后端。
- **覆盖范围**　[回归 213/213](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-tests.log)逐条对照[原 129 项](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-tests.log)及 [T07-5 r6 的 206 项](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-tests.log)，名称全部匹配。总计原 129 项、T07-1～T07-5 的 77 项以及[本次新增 7 项](../windows/Rightpad.Face.Validation.Tests/T07AcceptanceTests.cs)。[窗口首开](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs)、[既有流程](../windows/Rightpad.Face.Validation.Tests/AcceptanceTests.cs)、[专项修复](../windows/Rightpad.Face.Validation.Tests/ReviewRegressionTests.cs)及五步演示均重跑。新增检查未改变默认 70%／55%、延时 0 毫秒、单击 25 毫秒。
- **B～E**　[五行实时读数与峰值](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-practice-five-1600.png)分开显示，自由试做保留独立结果，[放松后仅剩 B 锁定](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-practice-relaxed.png)。从目录选新示例时暂隐无关结果，回到自由试做仍有原记录。本人在早期版本体验结束与取消的记录见 [T07-3](#面部验证-t07-3-本人体验)。[左右误认](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-check-wrong-1600.png)显示目标 52%、实际 82%。[两项冲突](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-check-tie-1600.png)由目录操作触发。[三项冲突](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-triple-1480.png)由核心按独立编号判定，再将该结果交给窗口报告展示，三项均未新增键。目录仍只提供两项并列示例。
- **F～H**　[差 5 毫秒](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-delay-800.png)按 195／200 的有效证据建议 190 毫秒。[66% 复测](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-comparison-66-1600.png)和其他三种前后组合均按实际触发情况呈现。G08 保留误认及冲突的窗口、报告两层证据。撤销只恢复最近一步涉及的字段，[撤销后](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-undone-1600.png)其他修改仍在。保存失败、过期回执和重开均使用内存夹具。
- **I**　按住、锁定、单击和延时分别与暂停、全部松开、校准组合。遮挡宽限覆盖 0、300、2000 毫秒，鼠标保护覆盖 1、30、120 秒。人工时钟核对到期边界，独立计时器在窗口不刷新时仍能清理。实际唤醒存在调度延迟，见日志中的 dispatcher idle。I10 所列 650 毫秒源于 T06 旧提示。[现行界面](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs)在到期后最多显示 1500 毫秒。按提示归属验收，测试覆盖前 650 毫秒及后续时段，未改提示时长。另验证旧单击在第 25 毫秒撤回，未影响其他锁定和新检查。
- **J01～J04**　离屏非激活 WPF，共 155 张验证窗图片，日志中窗口 DPI 比例为 2。核对[默认下限](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-normal-floor.png)、[默认撤销预告](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-undo-1480.png)、1600 × 900 放大窗口及模拟受限工作区。没有恢复小窗模式或变更系统缩放。跨缩放、失焦、遮挡、最小化还原和本人操作负担仍按 [J05、J08](T07_ACCEPTANCE.md#最短体验路径)另记。T06 原 A04、C12、D11 的条件不变。

### T07-6 历次复测

以下均为 2026-12-15 的独立任务。各版沿用 [BuildFaceValidation 和 TestFaceValidation](../tools/FaceValidation.ps1)，保留每次构建和回归。脚本只在整套回归通过后执行隐藏自检。

| 候选及日志 | 实际结果和处理 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261215-131612-686-face-t07-6-r1/evidence/face-tests.log) | 209/210。新增 E06 测试直接投递了普通帧。没有启动与本次检查对应的示例，普通帧不应代替该示例发布摘要。改用独立观察编号让核心判定三项并列，再将其判定结果作为窗口展示用例的数据，保留原有来源校验 |
| [r2](C:/rightpad-artifacts/test-results/20261215-131837-242-face-t07-6-r2/evidence/face-tests.log) | 211/211。[自检](C:/rightpad-artifacts/test-results/20261215-131837-242-face-t07-6-r2/evidence/face-app-modules.json)退出码 0，125 个模块。三项冲突、旧单击与新检查同时存在、摘要颜色均通过。另补首开五项数值、自然帧下结束和取消，以及切换调试对象时的检查归属 |
| [r3](C:/rightpad-artifacts/test-results/20261215-132107-595-face-t07-6-r3/evidence/face-tests.log) | 211/212。G06 的 15 帧实时用例在第 2 帧至第 3 帧之间发生采样中断，没有生成虚假结果。首个动作帧之前的精确唤醒时刻未记录，无法唯一归因。新增用例单独复现过早取样会消耗同一采集序号的条件，另补实时失败时的间隔记录 |
| [r4](C:/rightpad-artifacts/test-results/20261215-132325-167-face-t07-6-r4/evidence/face-tests.log) | 213/213。新增首次取样时序对照通过，G06 实时 15 帧连续三轮通过，独立自检通过。仍须在真实间隔超过 100 毫秒时中止本轮 |

**低帧率下的第一个动作帧。** [原修复](#t07-5-历次复测)保护试用和撤销后等自然帧的阶段。普通定时示例也存在首次取样过早的窗口。以 30 帧采集、15 帧识别上限为例，上一帧在 68 毫秒，134 和 135 毫秒同属第 4 个采集时段。提前在 134 毫秒送入过滤器，间隔只有 66 毫秒，达不到识别要求，还会占用下一毫秒原本可以接收的序号。[现在](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs)在首次定时取样前检查原识别上限，未到时不启动示例时钟、不占用序号。[对照用例](../windows/Rightpad.Face.Validation.Tests/T07AcceptanceTests.cs)保留原过滤器行为，核对间隔 66 毫秒时的过早唤醒、间隔 67 和 100 毫秒的有效取样与同例复测、101 毫秒的真实中断。未补帧、放宽保护期限或更改用户设置。

## 面部验证 T07-5 单页调整

2026-12-15，依照[本人体验反馈](#面部验证-t07-5-本人体验)取消小窗模式。保留原窗口、四个入口和安全底栏。[窗口尺寸](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs)由原默认尺寸和 Windows 工作区共同约束。可用空间足够时，普通缩放下限取 1480 × 870，仍可放大、最大化。工作区不足时按可用宽高适配。[原因及复测](../windows/Rightpad.Face.Validation/ValidationWindow.Advice.cs)和[原参数对比](../windows/Rightpad.Face.Validation/ValidationWindow.Outcome.cs)取消翻页命令及页码状态，直接显示差距、参数、按键结果和可用操作。高度受限时合并双阈值行。选键和保存清单自身的分页不变。

- [窗口回归](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs)在离屏窗口中模拟工作区变化。验证默认下限、放大、工作区缩至 1280 × 720 后再恢复。原小尺寸用例改为模拟受限工作区，继续验证控件、模拟输出与保护。[单页用例](../windows/Rightpad.Face.Validation.Tests/UndoTests.cs)覆盖查看、返回、重新打开、旧点击、结论替换和草稿保持。未改系统缩放和工作区。离屏验证不能替代个人体验或真实显示器切换。
- [r5 首次记录](C:/rightpad-artifacts/test-results/20261215-130730-065-face-t07-5-r5/evidence/face-tests.log)为 205/206。监听系统设置变化引入 System.ObjectModel，W01 依赖审计拒绝，未进入独立自检。改用 WPF 工作区动态资源，保持原有依赖白名单。同时从[受限高度截图](C:/rightpad-artifacts/test-results/20261215-130730-065-face-t07-5-r5/evidence/face-delay-800.png)发现延时说明重复和自动折行截断，合并重复信息，给单击参数留足两行并加入回归。
- [r6 构建](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-build.log)零警告零错误，[回归](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-tests.log) 206/206，[依赖](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-dependencies.json)及 W01 通过，[候选](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-candidate.json)七个文件长度和 SHA-256 均匹配，[独立自检](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-app-modules.json)退出码 0，观察到 125 个模块。对照 r4 和 r6，默认尺寸的撤销预告与并列、1600 × 900 的撤销前后、延时、66% 试用预告和 62% 复测共七张离屏图散列相同。未操作 r4 体验窗口、手机、接收器或摄像头，无正式部署。
- [默认布局](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-normal-floor.png) · [默认撤销预告](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-undo-1480.png) · [空间受限时同页对比](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-undo-800.png) · [延时说明复测](C:/rightpad-artifacts/test-results/20261215-130955-252-face-t07-5-r6/evidence/face-delay-800.png)

## 面部验证 T07-5 本人体验

2026-12-15，使用 face-t07-5-r4 默认窗口，仅模拟。助手配置五项绑定并启用联合调试，保存在该候选进程的内存中。双眉延时从 0 改为 10 毫秒，保留草稿。本人单击确认示例目标。助手以左眼 62% 示例准备两次试用，70%／55% → 65%／50% → 60%／45%，实际从未触发到已触发。

本人确认撤销预告清楚，亲自单击撤销并复测、查看两项修改，四步均通过。复核窗口显示左眼 65%／50%、已保存 70%／55%，同例差 3 个百分点，模拟键已释放，双眉仍试用 10 毫秒。未另作点击距离测量。本人选择跳过小窗体验并提出移除小窗模式。原小窗步骤未执行，按新决定取消。原 r4 窗口的两项修改保留为草稿。

## 面部验证 T07-5 隔离验证

2026-12-15，验证范围为 [H01～H09](T07_ACCEPTANCE.md#h撤销草稿保存和退出) 和 [J01～J04](T07_ACCEPTANCE.md#j大小窗口左键可达性与本人体验)。[专项自动用例](../windows/Rightpad.Face.Validation.Tests/UndoTests.cs)操作离屏、不激活的 WPF 窗口和独立内存存储。未切换 T07-4 本人体验窗口，未操作手机、正式接收器、摄像头、识别进程或真实输入。未部署。当时 J05、J07 和 J08 均单列。J07 后续情况见[本人体验](#面部验证-t07-5-本人体验)。本节两页方案为 r4 及更早版本的历史记录。

- **H01、H02、H06**　[一步撤销](../windows/Rightpad.Face.Validation/PracticeTrial.cs)只保留最近的建议调整。已保存左眼 70%／55%，另有双眉延时草稿。峰值 62% 试至 65%／50% 仍差 3 个百分点，点「再调一级」只预览，明确试用至 60%／45% 才触发。单击撤销只回到 65%／50%，同例再测未触发，双眉草稿保留。验过重复命令和旧按钮，未发生反复翻转。另从相同起点走恢复已保存灵敏度、按项恢复双眉、放弃修改三条路径，核对实际差异及已确认的校准。
- **H03～H05**　[受限改参](../windows/Rightpad.Face.Core/ExampleSession.Trial.cs)核对版本、目标、自然帧、无持有、动作和合法步长。撤销按当前草稿只写回一组双阈值或一个延时。双眉连续达线 195 毫秒，延时从 200 试至 190 后触发，撤回 200 后差 5 毫秒。单独覆盖试用期间修改左眼、双眉阈值和单击时长。普通规则编辑仍要求确认目标，旧示例不能复用。确认后可撤销并等待新检查，或用新完成的可信示例撤销并复测一次。手动保持不重放，撤销后不限时等新动作。过期、版本变化、字段不符、已有锁定及已消费命令不会改写草稿。
- **H07～H09**　沿用[内存保存与退出](../windows/Rightpad.Face.Validation/ValidationWindow.Saving.cs)。核对失败重试、返回、较新草稿、重复回执、退出失败后放弃、保存并退出、同一存储重开和全新存储。校准待写入时全部松开、目标切换或健康到期都阻止旧回执，另验正常提交与普通草稿独立。检查号、结果、排队示例及撤销资格不跨窗口。
- **J01～J04**　[右侧报告](../windows/Rightpad.Face.Validation/ValidationWindow.Advice.cs)随可用空间排版。窗口外框按 WPF 逻辑单位设置为 1600 × 900、默认 1480 × 870、1260 × 785、1120 × 680、800 × 530。离屏 WPF 返回缩放因子 2，截图只含客户区。两端撤销按钮实测 774 × 52 和 370.5 × 40 逻辑单位。检查了按钮中心命中、左栏和安全命令、焦点资格、自动化名称、两页切换、第二页更新结论与旧控件失效。合用已有的普通、保持、误认、并列、长键名、多键、十示例、选键、异常恢复和校准用例。离屏数据不能替代实际点击距离、本人舒适度、真实失焦遮挡或不同系统缩放。
- [大窗完整对比](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-1600.png) · [默认窗口](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-1480.png) · [小窗第一页](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-800.png) · [第二页](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-table-800.png) · [撤销后](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undone-800.png) · [延时](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-delay-800.png) · [手动检查](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-undo-manual-800.png) · [五行缺失](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-missing-rows-800.png) · [累计冲突一千次](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-many-conflicts-800.png)

### T07-5 历次复测

| 任务及日志 | 观察及处理 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261215-123950-231-face-t07-5-r1/evidence/face-tests.log) | 198/198，隐藏示例自检通过。核对离屏画面后恢复大窗原有字号，较矮的报告区沿用两页。补测恢复、保存、校准、退出和新结果替换 |
| [r2](C:/rightpad-artifacts/test-results/20261215-124220-722-face-t07-5-r2/evidence/face-tests.log) | 201/202。8 组新增专项通过。G06 实时上限 15 帧时出现一次等待新自然帧中断，保留试用，没有生成对比。该次日志未记录精确调度相位，不能确定唯一成因。回归未全过，未进入独立自检 |
| [r3](C:/rightpad-artifacts/test-results/20261215-124446-027-face-t07-5-r3/evidence/face-tests.log) | 204/204，[隐藏示例自检](C:/rightpad-artifacts/test-results/20261215-124446-027-face-t07-5-r3/evidence/face-app-modules.json)通过。复现同一采集序号下，66 毫秒过早取样会使 67 毫秒也被过滤。改为[等到供帧时刻再取样](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs)。试用和撤销均验证 67 毫秒可用，撤销后 101 毫秒中止，不放宽 100 毫秒上限。15 帧实时用例连跑三次通过。补测手动改参并重新确认后用新示例复测 |
| [r4](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-tests.log) | 205/205。T07-5 新增 11 组全部通过，G06 实时三轮再次通过。验证在其他规则改动并重新确认后，旧示例失效，新完成的双眉示例可以复测。核对双眉单击时长、两个阈值、左眼延时及校准保留。[构建](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-build.log)零警告零错误，[依赖](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-dependencies.json)仅三个面部工程，[候选清单](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-candidate.json)7 个文件长度和 SHA-256 均匹配，[隐藏示例自检](C:/rightpad-artifacts/test-results/20261215-124711-130-face-t07-5-r4/evidence/face-app-modules.json)退出码 0，观察到 125 个模块 |

## 面部验证 T07-4 本人体验

2026-12-15，助手打开 r8 并准备五项模拟绑定及联合调试，本人确认示例目标，六项逐一确认通过。双眉轻微动作 66% 低于 70% 的原因分析、单击试用 65%／50% 并复测成功、撤销影响预告、左眼误触调整预告、左眼 92% 在 75%／60% 下仍触发、只恢复左眼至 70%／55% 并保留双眉修改。本人要求保留预告设计。第七项延时不足及复测主动跳过，仅有自动验证。r8 未提供实际一步撤销，不计 J07。体验结束时仅余双眉一项未保存，目标待确认。

## 面部验证 T07-4 隔离验证

2026-12-15，按 R12～R16 在三个面部工程内验证。[原因和步长](../windows/Rightpad.Face.Validation/Advice.cs)只读结算时的有效证据。[试用命令](../windows/Rightpad.Face.Validation/PracticeTrial.cs)在模拟锁内先结算期限，再核对原轮、确认身份、版本、原参数、校准、保存基线、起止持有和新鲜自然状态。复用[有限改参入口](../windows/Rightpad.Face.Core/ExampleSession.Trial.cs)，单次只改双阈值或延时，既不代为确认也不保存。常规编辑仍撤销确认。保留最近一步供预告，撤销执行属于 T07-5。

- [窗口专项用例](../windows/Rightpad.Face.Validation.Tests/AdviceTests.cs)覆盖门槛差值、个人差值、延时、对比、取消、旧操作、持有、单独手动检查、混合尝试及实时低帧率。[原核心夹具](../windows/Rightpad.Face.Validation.Tests/ControlledExampleTests.cs)另核对换人、换设备、过期、并发期限和旧脉冲。窗口使用离屏、不激活的真实 WPF 控件，人工时钟和实时时钟分开验证。离屏图不代表本人操作、实际桌面缩放或真实相机效果。
- 完整、可归属的单个示例只保留生成参数，使用新帧重走一次校准、分类和模拟键生命周期。手动保持、混合尝试和连续两次改为等待新检查。普通短暂示例在 50 毫秒节奏下最后达线为 150 毫秒。定向检查短例在识别上限允许时采用 0、50、100、150、195 毫秒五个达线机会，实际差距按被接纳的观测计算。低上限仍限帧。跳过采样点不得补帧或冒充同例。已提交的试用被取消或中断时保留草稿，旧结果注明原参数。
- 离屏证据包括[差 4 个百分点](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-advice-66-800.png)、[差 5 毫秒](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-delay-800.png)、[调高触发线的影响](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-advice-74-1600.png)、[等待自然帧](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-retesting.png)、[复测第一页](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-comparison-66-800.png)、[第二页](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-comparison-table-800.png)、[长键名](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-long-table-800.png)和[大窗完整对比](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-comparison-66-1600.png)。
- G08 分两层核对。用联合调试产生实际抢先和并列事件，验证试用后的新检查给出相应结论。再将相同事件送入同例复测的报告逻辑，核对保持原事件、没有二元对比。固定单动作示例不会人为添加第二个竞争动作。F04 另用离屏窗口核对自然眨眼、分类保护、另一眼缺失和空检查均不给调参建议。

### T07-4 历次复测

| 任务与日志 | 观察及处理 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261215-120510-843-face-t07-4-r1/evidence/face-tests.log) | 181/183。低帧率连续示例失败，保存回执额外推进时钟导致快照改变。改为按生成时序取样，回执只在锁内标记基线变化 |
| [r2](C:/rightpad-artifacts/test-results/20261215-120716-660-face-t07-4-r2/evidence/face-tests.log) | 188/188，独立示例自检通过。检查渲染图后缩短小窗左下摘要、对齐表头 |
| [r3](C:/rightpad-artifacts/test-results/20261215-121014-146-face-t07-4-r3/evidence/face-tests.log) | 189/191。实时示例没有结果可查看，新增小窗用例误点不可见的常规控件。改走高级参数入口，打开目录跨采样周期时先处理到期观测 |
| [r4](C:/rightpad-artifacts/test-results/20261215-121204-924-face-t07-4-r4/evidence/face-tests.log) | 191/192。15 帧上限下复测采样中断，正确保留试用值。改按下个可采样时刻安排窗口计时，独立安全期限不变 |
| [r5](C:/rightpad-artifacts/test-results/20261215-121323-853-face-t07-4-r5/evidence/face-tests.log) | 192/192，独立示例自检通过。补充跨尝试证据和精度边界 |
| [r6](C:/rightpad-artifacts/test-results/20261215-121531-820-face-t07-4-r6/evidence/face-tests.log) | 192/193。低帧率实时复验在换参后的首次自然观测前中断，无虚假对比。改为按原有帧率限制处理点击时已到期的观测，提交后由原供帧流程接收新帧。旧帧不可用于新规则，保留 100 毫秒间隔上限 |
| [r7](C:/rightpad-artifacts/test-results/20261215-121641-393-face-t07-4-r7/evidence/face-tests.log) | 193/193，独立示例自检通过。实时上限 15 帧的同例路径连跑三次。继续补分类提示和非二元结果分支 |
| [r8](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-tests.log) | 194/194，11 组 T07-4 专项全部通过，含实时上限 15 帧连续三轮。核对示例生成参数及误认并列分流。[构建](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-build.log)零警告零错误，[依赖](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-dependencies.json)仅三个面部工程，[候选清单](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-candidate.json)7 个文件散列匹配，[隐藏示例自检](C:/rightpad-artifacts/test-results/20261215-121831-851-face-t07-4-r8/evidence/face-app-modules.json)退出码 0，观察到 125 个模块。未切换交互窗口，未接设备或部署，待本人体验 |

## 面部验证 T07-3 本人体验

2026-12-15，五项分两版由本人单击体验并确认通过。r13 覆盖正常检查、动作误认和冲突保护。r14 由助手准备五项模拟绑定和联合调试，本人确认示例目标，分别在左眼闭合按住 Xbox A 时直接结束、取消，均不用另点恢复自然。结束后峰值 92%，显示已触发、已释放。取消后当前为 0%，无模拟键，回到自由试做，仍显示上轮已触发和 92%。[自动回归 183/183](C:/rightpad-artifacts/test-results/20261215-003315-252-face-t07-3-rest-r14/evidence/face-tests.log)单独计证。仅覆盖人工示例，不替代 J05～J08 全部体验与实机条件。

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

## 面部验证 T06-1

[窗口回归](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs)走[面部专用入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)，用 WPF 内部按钮事件和离屏渲染核对。正常启动只读，左键操作路径为“播放示例” → 切换四页 → “暂停模拟” → “全部松开” → “恢复模拟” → “停止示例” → “退出验证”。播放期间只有虚构观测，未提供确认目标操作。测试另在内存中预置规则、确认虚构目标并送入动作，检验真实的模拟持有状态。无摄像头或系统输入。

2026-12-14 任务 `20261214-161443-173-face-t06-1-r4` 的[构建](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-build.log)为零警告零错误，[回归](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-tests.log)含原有 71 项与新增 4 组。按本段交付范围记录如下。

| 场景 | 结果及证据 |
|---|---|
| A01、A02 | 本段通过。[依赖](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-dependencies.json)、[构建目标](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-targets.log)、[七项清单](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-candidate.json)及[运行模块](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-app-modules.json)检查通过。自检同时创建新窗口并播放旧五步示例，退出码 0，采样 125 个模块。 |
| A03、A04 | 已通过首开状态、观察与四页切换子项。核对 1600×900、1120×680、800×530 逻辑尺寸。[大窗口](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-shell-1600-start.png)与[小窗口](C:/rightpad-artifacts/test-results/20261214-161443-173-face-t06-1-r4/evidence/face-shell-800-paused.png)。选键、放大、退出提示和不同系统缩放待验证。 |
| B11 | 本段通过。持有、锁定、暂停、校准中清除与故障优先级均有覆盖。另测阻塞界面后的鼠标到期、故障重开及两种关闭途径。 |
| 其余场景 | 待后续分段验证。当前保留的核心回归不能代替相应页面验收。小米实操舒适度由用户验收。 |

## 面部验证 T06-2

任务 `20261214-162607-312-face-t06-2-r7` 使用[隔离入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)，仅运行三个面部工程。[窗口回归](../windows/Rightpad.Face.Validation.Tests/ActionWindowTests.cs)使用内部按钮事件和虚构帧。左键试用路径为选择左眼 → 模拟绑定 → Xbox A → 手动启用 → 播放示例 → 确认示例目标 → 等待自然 → 模拟左眼闭合 → 恢复自然。再测切换、单击、改绑、联合调试和全部松开。小窗口点“示例预览”和“动作列表”往返。没有个人配置读写、系统输入或摄像头访问。

| 核对范围 | 本次结果 |
|---|---|
| A01、A02 | [构建](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-build.log)零警告零错误。[依赖](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-dependencies.json)、[目标](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-targets.log)、[七项候选清单](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-candidate.json)、[运行加载](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-app-modules.json)与旧五步示例自检通过。[回归 82/82](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-tests.log)，含 75 项旧回归与 7 组新检查。 |
| A03～A08 | [空记录](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-shell-1600-start.png)、[小窗口预览](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-compact-preview.png)、过期确认、[模拟强度](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-strength.png)、遮挡、目标丢失、故障换代保留动作草稿通过。多人及连续性仍由模拟会话回归验证。 |
| B01～B04、B12、B13 | 通过本段选键和改绑检查。按键页遍历得到 145 个不重复符号，等于核心目录。[键盘分组](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-groups.png)、[关闭仍占键](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-reserved.png)、[冲突保留双方](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-conflict.png)、[小窗口选键](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-compact-pad.png)。异常重复记录沿用无效记录保护，保留原记录，试用有效副本或全关初值。旧键逐项恢复冲突留待 T06-3。 |
| B05～B11 | [高级参数](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-tap-settings.png)、三种触发、[联合锁定](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r7/evidence/face-joint.png)、安全参数、持有中改绑及解除、全部松开通过对应回归。精确时序、并列判定、手机同键和超时沿用核心测试。 |
| 待验证 | 全部 47 项尚未完成整体验收。当前仅试用、计数和整体放弃。跨页逐项恢复、保存与退出、模拟校准、相机与性能设置、不同系统缩放及用户实际操作体验待后续验证。 |

保留[样式声明顺序错误](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r1/evidence/face-build.log)、[边框字号错误](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r2/evidence/face-build.log)和[首次回归 81/82](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r3/evidence/face-tests.log)。切范围后测试仍保持闭眼，补测持续动作不能触发并显式恢复自然，[复测 82/82](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r4/evidence/face-tests.log)。小窗口补充预览切换，修正[控件命名空间遗漏](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r5/evidence/face-build.log)后[通过 82/82](C:/rightpad-artifacts/test-results/20261214-162607-312-face-t06-2-r6/evidence/face-tests.log)。最后修正预览高亮随所选部位更新并复测。

## 面部验证 T06-3

2026-12-14 用户已确认 T06-2。T06-3 任务 `20261214-164805-161-face-t06-3-r2` 使用[面部专用入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)。[独立验证程序](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/candidate/face-validation/Release/Rightpad.Face.Validation.exe)使用虚构信号，所有按键状态只在内存中模拟。保存仅本次验证进程有效。重开验证由两个窗口共享同一存储对象完成。正常关闭整个程序后重启为空记录。

**左键试用路径。** 在“动作调试”给左眼闭合选择 Xbox A → 启用 → 点一次“更容易触发” → 切到性能 → 查看修改 → 恢复左眼闭合绑定。应看到取消绑定、自动关闭，剩一项灵敏度。点“返回” → “异常模拟” → “模拟下次保存失败” → “退出验证” → “保存并退出”。确认失败仍在窗口内，可重试保存并退出，也可返回继续编辑。小窗口可从“高级参数”调灵敏度。无需做表情。

| 核对范围 | 本段结果和证据 |
|---|---|
| A01、A02 | [构建](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-build.log)零警告零错误。[传递依赖](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-dependencies.json)只有 Core、Validation 和 Tests 三个工程，无包引用。[目标](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-targets.log)通过原脚本隔离检查。[候选七项及哈希](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-candidate.json)与测试中的两份程序集一致。[独立加载](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-app-modules.json)观察到候选 EXE、Validation 和 Core 两个 DLL，共采样 125 个模块，旧五步示例自检退出码 0。 |
| W01 | [编译引用及回归](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-tests.log)中 Core 只引用 System.Runtime、System.Collections。验证程序另用 Core、WPF、System.Threading，新增对系统程序集 System.ComponentModel 的引用，仅准许其 CancelEventArgs 类型用于取消关窗。[类型记录](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/Rightpad.Face.Validation.types.txt)。原有集合类型约束、原生导入和文件、网络、进程、动态加载检查保留。 |
| D01～D03 | 测试预置旧值 65%／40%，改到 55%／30%，用 60% 虚构强度对照并逐页核对。首开仍为 70%／55%。[三项明细](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-review.png)中采集 30→60、识别上限 60→90 由测试注入，实际点击恢复，核对 3→2→1→0 和不同恢复顺序。另测不兼容选框、过期行、跟随采集与手动上限重开。两页编辑入口留待 T06-5。 |
| D04、B03 | [恢复为未绑定](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-restored.png)一次撤键并关闭，对照 3→1、2→0 和已关闭不提示。验证关闭的其他动作仍占键、旧键冲突不覆盖、恢复可用键保持当前开关。 |
| D05～D07 | 保存时保留现有模拟按住，放弃不回滚已确认校准，重开不恢复会话。[失败页](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-save-failed.png)显示旧值、试用值、原因和重试操作。测试占用、空间不足、中断、写入失败、版本冲突、重复请求、未知格式和损坏记录。 |
| D08～D10 | [退出选择](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-exit.png)、[失败未退出](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-exit-failed.png)、[保存期间又有修改](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-newer.png)。窗口关闭和底部退出共用流程。仅有校准候选时直接清理。验证 55% 在途又改成 50%、旧回执、超时松开、暂停、单击、故障与关窗。另测校准在途取消、全部松开、丢失目标后重新确认均拒绝旧结果。 |
| D11 部分 | 用离屏 WPF 窗口内部按钮事件走通 800×530 逻辑尺寸的[明细](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-small-review.png)、[翻页](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-small-page.png)、[失败](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-small-failed.png)和[退出](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-small-exit.png)。校准、选框尚未接通。截图来自运行窗口，静态稿仅供对照。不同系统缩放、实际左键舒适度与误点由本人验收。无真人、相机或桌面输出验证。 |

[首次回归 91/92](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r1/evidence/face-tests.log)发现测试注入两项设置后，切至性能摘要未同步刷新保存栏。四页统一刷新后[完整复测 92/92](C:/rightpad-artifacts/test-results/20261214-164805-161-face-t06-3-r2/evidence/face-tests.log)，含既有 82 项和新增 10 组。该数量为工程回归，T06 验收清单尚未全部完成。

**改动文件和职责。** 下列源文件位于 `windows` 对应工程。

| 工程 | 文件与改动 |
|---|---|
| Rightpad.Face.Core | `ExampleSession.cs` 标识目标确认与失效，供在途校准校验。 |
| Rightpad.Face.Validation | `ScheduledSimulation.cs` 在同一快照提供目标版本。`ValidationSettings.cs` 区分跟随采集和手动上限。`TrialChange.cs` 对比和恢复普通字段。`ValidationWorkspace.cs` 校验恢复、取消写入和过期结果。 |
| 同一验证窗口 | `ValidationWindow.xaml`、`ValidationWindow.xaml.cs` 共用保存栏和页面刷新。`ValidationWindow.Actions.cs` 共用计数和放弃。`ValidationWindow.Picker.cs` 管理二级页清理。`ValidationWindow.Examples.cs` 提供一次失败模拟。`ValidationWindow.Saving.cs` 处理提交、回执和关闭。`ValidationWindow.Review.cs` 呈现明细、分页、恢复及退出选择。 |
| Rightpad.Face.Validation.Tests | `Program.cs` 注册回归和限定程序集类型。`ShellTests.cs`、`ActionWindowTests.cs` 复用离屏窗口、查找按钮及清理。`ReviewTests.cs`、`ReviewExitTests.cs` 验证明细、保存、退出和安全行为。 |
| docs | `NEW_CHAT_HANDOFF.md`、`DEVELOPMENT_ARTIFACTS.md` 和本页记录阶段边界、操作路径和证据。 |

## 面部验证 T06-4

2026-12-14 已确认 T06-3。T06-4 使用[面部专用入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)和本地 SDK 10.0.404。[独立程序](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)在 WPF 窗口中使用虚构数据，校准可跳过，未绑定也能采样。普通草稿与校准分别提交，保存仅本次验证进程有效。无真人、相机、识别进程、桌面输入或个人配置读写。

**左键路径。** 校准 → 左眼闭合的“开始校准” → 若尚未确认目标，点“确认示例目标” → 自动完成三次有效动作与放松 → 查看详细数据 → 返回简明结果 → 确认并保存本项 → 返回校准首页。也可直接点“恢复模拟”。恢复时需要新自然证据。只更新自然基准时选“自然状态”，逐项核对后点“保存有效结果”。

**异常演示。** 采样前可点“异常模拟” → “下次自然校准下巴信号不足”或“下次动作校准第三次失败” → 返回。两项只作用于下次对应采样。也可选择“模拟下次保存失败”，校准确认失败后点“重试保存”，无需再采三次。已有普通修改时，校准成功后返回仍能看到普通修改数。

| 范围 | 结果与证据 |
|---|---|
| A01、A02、W01 | [构建](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-build.log)零警告零错误。原[目标检查](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-targets.log)通过。[传递依赖](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-dependencies.json)只有三个面部工程，无包依赖。[候选七项](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-candidate.json)及两份被测程序集哈希一致。[运行加载](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-app-modules.json)包含候选 EXE 和两份 DLL，采样 125 个模块，旧五步示例自检退出码 0。Core 仅引用 System.Runtime 与 System.Collections。验证程序额外引用 Core、WPF、System.Threading 和受限的 System.ComponentModel，沿用 T06-3 的类型及互操作检查。 |
| C01、B11 | [校准首页](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-home.png)查看不暂停，开始才撤回模拟按住。取消或保存后保持暂停，手动恢复不能续按旧动作。采样中全部松开保持校准模式，过期结果不可写入。 |
| C02 | [分部位采样](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-natural-sampling.png)与[部分成功](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-natural-result.png)。分开保留实际零值、缺失、原条件与不兼容旧条件。用不同时间段的眼眉数据验证无需同时稳定。下巴左右分别验证旧值、无旧值和旧条件。 |
| C03 | [两次有效后自动补采](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-sampling.png) → [简明结果](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-result.png) → [伴随数据](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-details.png)。五项均测第三次不合格后保留两次。重新采样清空此次候选。 |
| C04、D08 | [保存本项](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-saved.png)不修改绑定、触发或释放阈值，不提交普通草稿。放弃普通修改保留已确认摘要。退出返回保留候选，普通保存并退出不提交该候选。 |
| C05 | [保存失败重试](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-small-retry.png)在有效暂停会话保留结果。测试取消、全部松开、故障及过期回执，并复跑原有目标失效与关闭保护。 |
| C06 | [条件与可用状态](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-calibration-states.png)、[各部位自然基准](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-natural-report.png)。区分缺失、无效、条件不符和幅度重叠。只使用兼容的部位，保留原始摘要。 |
| D11 部分 | [800×530 首页](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-small-calibration.png)、[自然结果](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-small-natural.png)、[小窗口明细](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-small-details.png)。通过离屏窗口内部按钮事件核对，截图取自实际 WPF 渲染。第二版静态稿只作对照。小米实操舒适度、不同系统缩放仍待本人验收。选框与摄像头、性能设置留待后续阶段。 |

**示例计算约定。** 为可重复验证，采用以下虚构判据。自然信号连续三次极差不超过 2 个百分点时保留这一部位的平均值。单项只计有足够幅度、可分辨并恢复自然的样本，三次有效峰值取中位数。左眼示例 72、80、76 得出 76，另一组 51、68、58 得出 58。换算时把有效自然基准映射到 0%，有效舒适幅度映射到 100%，缺少某个端点时沿用该端默认值 0 或 100。缺失的输入仍缺失。逐次数据仅供本次查看，存储对象只收摘要。以上为窗口演示参数，不能据此判断真人的准确率或舒适度。

**文件与职责。** 以下代码在 windows 下，未改隔离脚本或接收器。

| 工程 | 修改文件 |
|---|---|
| Rightpad.Face.Validation | `ValidationSettings.cs` 分部位记录条件、合并及换算，`ValidationWorkspace.cs` 提供候选有效性检查，`CalibrationSamples.cs` 生成和评估虚构信号。 |
| 同一验证窗口 | `ValidationWindow.xaml` 与 `ValidationWindow.xaml.cs` 接入总览、状态和安全操作。`ValidationWindow.Calibration.cs` 处理采样、确认和回执，`ValidationWindow.CalibrationView.cs` 呈现进度、结果及失败处理。`ValidationWindow.Actions.cs`、`ValidationWindow.Examples.cs` 切换部位高亮、示例信号及异常演示。`ValidationWindow.Saving.cs`、`ValidationWindow.Review.cs` 协调普通退出和校准返回。 |
| Rightpad.Face.Validation.Tests | `Program.cs` 注册回归，`SettingsTests.cs` 调整旧测试数据结构，`CalibrationTests.cs`、`CalibrationWindowTests.cs` 分别检查示例算法和窗口流程。 |
| docs | `DEVELOPMENT_ARTIFACTS.md`、`NEW_CHAT_HANDOFF.md` 和本页维护操作入口、状态和证据。 |

**失败与复测。** [首次构建](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r1/evidence/face-build.log)因 WPF 边距构造参数不完整失败，修正后[首次完整回归 101/101](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r2/evidence/face-tests.log)。检查截图发现小窗口校准入口偏矮、原始自然信号预览误标为下巴右移。改用两列大按钮，修正原始信号显示，增加明确的校准状态，保持采样进度更新时的取消按钮。任务 `20261214-165954-229-face-t06-4-r3` [完整复测 101/101](C:/rightpad-artifacts/test-results/20261214-165954-229-face-t06-4-r3/evidence/face-tests.log)，含既有 92 项和新增 9 组，另通过独立自检。工程回归数量与 T06 产品验收清单分别记录。

## 面部验证 T06-5

2026-12-14 用户已确认 T06-4。本段使用 [BuildFaceValidation 和 TestFaceValidation](DEVELOPMENT_ARTIFACTS.md#面部验证-t01) 及本机 SDK 10.0.404。[独立候选](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/candidate/face-validation/Release/Rightpad.Face.Validation.exe)中“Windows 默认摄像头”固定对应示例相机 01，指定设备也来自内置目录。两个虚构设备各有 640×480、1280×720、1920×1080 的 30／60 FPS 组合。刷新只更新虚构列表。物理相机始终未开启。

**左键操作路径**

- 摄像头 → 手动选框 → 在画面内点左上角和右下角 → 微调区域 → 确认区域。可先放大再点选。未播放时使用离线示意，确认只改普通草稿。运行时选框暂停模拟，取消不提交区域，结束冻结后需手动恢复。精细和快速都可单击移动或围绕中心调整宽高。自动选框给出固定建议，确认后不跟随目标。
- 播放示例 → 确认示例目标 → 摄像头 → 异常模拟 → 选试用结果 → 选择不同的采集规格。失败可恢复时仍暂停。断开时选择其他设备，或模拟重连并刷新。重新启动须手动播放。选框外有第二人的检查可用“在画面边缘增加一人”。
- 性能 → 识别帧率上限 → 自定义。默认跟随时，以当前采集请求作为调整起点，打开页面不改设置。按 ±1 或 ±10 后才变为手动档。返回保留试用值。预览刷新率和关闭预览独立调整。隐藏预览是临时操作，关闭预览可随草稿保存。保存仅本次验证进程有效。

| 范围 | 本段检查与证据 |
|---|---|
| A01、A02、W01 | [构建](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-build.log)零警告零错误。[传递依赖](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-dependencies.json)仅三项面部工程，无外部包。[构建目标](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-targets.log)通过隔离检查。[候选七项及哈希](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-candidate.json)与测试程序集一致。[加载模块](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-app-modules.json)观察到候选 EXE 和两个 DLL，共 126 个模块，旧五步自检退出码 0。Core 只引用 System.Runtime 和 System.Collections，验证窗口另用 Core、WPF、System.Threading 和受限的 System.ComponentModel。保留[类型审计](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/Rightpad.Face.Validation.types.txt)及原生导入检查。 |
| C07 | [虚构设备](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-devices.png)、[规格](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-formats.png)、[未开启时修改](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-camera-off.png)。离线选择和保存均不启动示例采集。 |
| C08、C09、A04、A05 | [自动建议](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-camera-auto.png)、[手动选框与方向错误](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-small-manual.png)、[放大](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-small-zoom.png)、[移动和调整](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-small-adjust.png)、[框外第二人](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-camera-two.png)。核对镜像、横纵留边、非整数缩放、两角跨尺寸、空框和边界。冻结仅保留示例姿态，计时及目标检查继续。 |
| C10 | [正常试用](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-trial-Normal.png)、[失败回原规格](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-trial-Rollback.png)、[断开停止](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-trial-DisconnectDevice.png)。前两条均先暂停清键，确认目标后才可手动恢复。第三条清除旧画面、旧帧及按键，保留原请求，不自动切换。 |
| C11、D02、D03 | [真实窗口内分别选取采集 60、识别上限 90、预览 15](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-three-rates.png)。逐项恢复只改对应字段，保持其他试用值。 |
| C12 | [隐藏及关闭预览](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-preview-off.png)、镜像、放大不撤模拟键。离屏窗口实际执行隐藏和显示，核对预览停止更新、信号继续、恢复原设置。最小化按同一可见性判断做状态测试。未操作桌面、托盘或焦点。预览判断不使用焦点或局部遮挡。 |
| C13 | [性能主页](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-performance.png)、[帧率与延迟](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-metrics-0.png)、[资源](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-metrics-1.png)、[稳定性](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-metrics-2.png)、[高级选项](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-processor.png)。六项实测读数未接入，显示未测或预览状态。未填演示读数，未启用 GPU、线程数选择。 |
| C14、C15 | [跟随采集](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-follow.png)、[最小值](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-custom-min.png)、[最大值](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-custom-max.png)及[48 FPS](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-custom-48.png)。跟随和固定同值分别比较，手动 30、48 和跟随在共享内存中重开复核。200 FPS 人工序列验证跟随不设 120 上限，重复、积压和限帧跳过不回补。此序列只验证选帧规则。窗口的定时示例由界面时钟供帧，手动诊断事件单独注入，均不代表真实吞吐量。 |
| D11 部分 | 在 800×530 逻辑尺寸检查[摄像头页](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-small-camera.png)、[性能页](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-small-performance.png)及二级操作。窗口截图来自离屏 WPF 渲染，内部按钮事件和画面坐标直接送至验证窗口。不同系统缩放、真实鼠标点击与本人舒适度待验收。未操作手机、正式接收器或真实摄像头。 |

**本段修改文件与职责**

| 位置 | 文件 |
|---|---|
| windows/Rightpad.Face.Validation | `ExampleCapture.cs` 虚构目录、画面人数、坐标及选帧规则，`ExampleSurface.cs` WPF 矢量画面，`ValidationSettings.cs` 预览选项校验，`ValidationWorkspace.cs` 试用、回退和暂停保护。 |
| 同一窗口 | `ValidationWindow.xaml` 和 `ValidationWindow.xaml.cs` 两页布局及播放状态。`ValidationWindow.Camera.cs`、`ValidationWindow.Region.cs`、`ValidationWindow.Performance.cs` 设备、区域及性能交互。`ValidationWindow.Examples.cs`、`ValidationWindow.Calibration.cs` 接入全画面和区域状态。`ValidationWindow.Picker.cs`、`ValidationWindow.Saving.cs`、`ValidationWindow.Review.cs` 协调选框、恢复和退出。 |
| windows/Rightpad.Face.Validation.Tests | `Program.cs` 注册回归，`CameraTests.cs` 和 `PerformanceTests.cs` 分别验证两页、跨页行为与保护。 |
| docs | `NEW_CHAT_HANDOFF.md`、`DEVELOPMENT_ARTIFACTS.md` 和本页维护阶段状态、操作路径与证据。 |

**回归记录。** [原有 101 项](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r1/evidence/face-tests.log)通过。增加 11 组后[首轮 112/112](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r2/evidence/face-tests.log)。检查[原放大截图](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r2/evidence/face-small-zoom.png)发现小窗口只增加横向留边。隐藏重复操作区，增大实际图像，加入尺寸断言和小窗口帧率按钮检查，[复测 112/112](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r3/evidence/face-tests.log)。最后补充校准条件与设备回退检查。实际识别区域改变时仅停用不兼容的原摘要，恢复原区域后重新可用。镜像不改变校准条件。回到断开的设备时停止示例，模拟重连也不自动开播。任务 `20261214-171625-932-face-t06-5-r4` [完整复测 112/112](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-tests.log)，独立程序自检通过。工程回归和 47 项产品验收清单分开记录。

## 面部验证 T06 综合验收

2026-12-14 用户确认 T06-5，授权综合验收与隔离回归。[逐项结果、左键路径、截图与失败复测](T06_ACCEPTANCE.md)对应任务 `20261214-173419-541-face-t06-accept-r3`。[构建](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-build.log)零警告零错误，[自动回归](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log)通过 121/121，[独立候选自检](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-app-modules.json)退出码 0，观察到 125 个模块。新增 9 项组合测试，三项差异用页面按钮设置。原有产品代码未改。

r3 的 47 项清单中 44 项通过，3 项待验证。离屏渲染和模拟计时不能代替个人使用体验或硬件实测。未进入 T07，未部署。

**2026-12-14 后续体验。** [前八步由本人确认，第九步为代操作](T06_ACCEPTANCE.md#本人体验与代操作记录)。本人已确认当前布局、放大、隐藏和显示预览、实际最小化还原等。Codex 在另开的同版本窗口重建两项修改，见到模拟空间不足后保留原值及试用值，再点重试退出，复查时窗口已不在列表。A04 不同实际显示缩放、C12 失焦与部分遮挡、D11 实际小工作区完整个人体验仍待验证。

**同日静态复核。** [T01～T06 审查与补测建议](FACE_REVIEW_T01_T06.md)记录了 7 个候选文件和 48 份 C#／XAML 源文件的摘要核对结果。需增加长时间播放后降低采集帧率、低识别上限下闭眼、迟到点击、预览缺失与单击反馈归属、异常规格和校准到期等用例。未执行新构建或回归，不将这些场景计入 r3 结果。

## 面部验证 T06 专项修复

2026-12-14，用户选择 A，授权六项修复、校准边界验证、无障碍反馈和完整隔离回归。使用本地 SDK 10.0.404 和 [BuildFaceValidation／TestFaceValidation](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)。[修复说明、三次记录与截图](FACE_REVIEW_T01_T06.md#专项修复与隔离复测)区分此前综合验收与本次专项复测。

- [r1 修复前](C:/rightpad-artifacts/test-results/20261214-181114-114-face-t06-review-r1/evidence/face-tests.log) 121/129，新增八组均失败。[r2 修复后](C:/rightpad-artifacts/test-results/20261214-181330-355-face-t06-review-r2/evidence/face-tests.log) 129/129，独立自检通过。进一步完善提示和验证覆盖后，使用新任务 `20261214-181537-066-face-t06-review-r3` 生成[最终候选](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)。
- [r3 构建](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-build.log)零警告、零错误。[回归](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-tests.log#L161) 129/129。阻塞界面且停止送帧的专用测试沿用 45 秒健康时限，独立计时器在首个 30 秒鼠标期限后约 4.2 毫秒唤醒并清键，仅代表此次测试。
- [依赖图](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-dependencies.json)仅含三个面部工程。[候选清单](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-candidate.json)的 7 份文件与目录及哈希相符。两份候选 PDB 和同任务 Tests PDB 中的 49 份仓库 C#／XAML 摘要相符，分别为 Core 6、Validation 28、Tests 15。[独立进程自检](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-app-modules.json)退出码 0，采样 127 个模块。与原综合验收相比新增 Windows 和 .NET 桌面运行时的 UIAutomationCore、UIAutomationProvider。未发现新增外部包或日常输入依赖。
- 无真实输入、真实摄像头、识别进程或正式配置操作。没有部署、Git 操作或 T07 开发。实际使用反馈仍单独记录在 [T06 验收](T06_ACCEPTANCE.md)。

## 交付记录

写明任务范围、源码版本与候选位置、验证入口与实际结果、运行实例及证据、设置与布局恢复、失败和复测、未验证内容、待用户验收项。区分“保护经正常观察放行”和“实际执行了恢复”。新证据按日期链接到[交接](NEW_CHAT_HANDOFF.md)，不要改写以前失败的结果。
