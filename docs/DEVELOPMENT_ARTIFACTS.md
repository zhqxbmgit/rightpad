# 开发命令与产物位置

[文档目录](README.md) · [按改动选择验证](VERIFICATION.md) · [运行与恢复](OPERATIONS.md)

源码为 `C:\rightpad`。开发产物默认根目录由仓库根部 `artifact-root.txt`
统一定义为 `C:\rightpad-artifacts`。同在 C 盘只改变归属，不减少 C 盘总占用。
长期设计与正式交付报告仍在 `docs`。当前工具不迁移、删除、压缩或改写旧资料。
[个人双眼资料](T10_PERSONAL_DATA.md#存放边界)由本人在本机另行备份。个人模型、学习片段、个人评估与导出包都放在源码和开发产物目录之外。个人模型的构造验证只使用非个人资料，不随项目打包个人目录。
部署、停止或重启接收器、操作手机、真实输入和 Git 交付按当轮授权执行。隔离构建成功本身不授权部署。

[T10-3D](T10_3D_EYE_STUDY.md#构建复测和验收)与 [T10-3F](T10_3F_EARLY_STUDY.md#验证与下一步)共用 TestFaceEyeStudy 和独立任务名。只构建并运行纯合成数据控制台程序，无取景入口。

## 推荐入口

[双眼合成训练与 CPU 验证](T10_BINOCULAR_SYNTHETIC.md)使用独立的 [Test-FaceBinocular.ps1](../tools/Test-FaceBinocular.ps1)，通过现有 NewTask 建立独立任务。训练环境、构建、合成模型和离屏证据在仓库外。夜间对照包的共享入口与输入清单保持不变。

[双眼短示范](T10_GUIDED_DEMONSTRATION.md)使用 [Test-FaceDemonstration.ps1](../tools/Test-FaceDemonstration.ps1)。构造校验目录和单次包分别在 20261227-face-guided-r12 的 candidate\check 与 candidate\once。独立通用运行环境为 20261227-face-guided-core-r1。r12 已使用，保留单次标记和技术退出记录，勿重开。本场眼图、动作和配对结果不写入产物目录。

[P3o 自适应观察](T10_PERSONAL_ADAPTIVE_P3O.md#资料与回放)沿用 P3l 的独立任务目录和本人双重选择流程，更新 sample-ready.json 凭据。版本 3 需用本次或后续兼容版本的 My-Eye-Data.cmd 管理。sample-view.log 不记录本人回答或个人回放结果。

[P3n 动作分段](T10_PERSONAL_SEGMENT_REVIEW_P3N.md#用法和范围)沿用 TestFacePersonalCurves、构造凭据和曲线查看器。另设 ReadFacePersonalSegments 仅供获准的两场个人离线对照，不保存个人输出。

[P3m 本机曲线](T10_PERSONAL_CURVES_P3M.md#使用与资料保护)的 TestFacePersonalCurves 生成 curves-ready.json、curves-check.log 和构造检查图。ReadFacePersonalCurves 在授权范围内只读两场已有资料，生成 candidate 下的 My-Eye-Curves.cmd，使用原加密文件。没有曲线导出或个人分析日志。

[P3l 个人观察开场](T10_PERSONAL_SEGMENTS_P3K.md#p3l-开场检查)沿用 P3k 的任务和目录，更新 sample-ready.json 对应的构造验证。sample-view.log 中 OPENING 只包含开场技术汇总，不含个人眼部读数或提示阶段的配对信息。

[P3k 分段观察](T10_PERSONAL_SEGMENTS_P3K.md#隔离验证)复用 P3g 的 TestFacePersonalSample、ViewFacePersonalSample 与 My-Eye-Data.cmd，使用新版 sample-ready.json 凭据，sample-once 与其他取景入口互斥。仅个人资料目录保留加密数字，sample-view.log 不写个人动作及回放结果。

[P3j 眼周跟踪对照](T10_PERSONAL_TRACKING_P3J.md#隔离验证)使用 TestFacePersonalTrackCheck 生成 tracking-pattern.log、tracking-check.log、构造图和 tracking-ready.json。ViewFacePersonalTrackCheck 单次获准时记录 tracking-view.log。工作目录 tracking-once 与其他取景入口互斥。无个人样本。

[P3i 眼周跟踪](T10_PERSONAL_TRACKING_P3I.md#隔离验证)使用 TestFacePersonalTracking。P3c 后只追加 tracking-pattern.log 构造汇总，不复制模型或视频程序，不生成取景凭据。

[P3h 定位诊断](T10_PERSONAL_LOCATION_P3H.md#隔离验证)使用 TestFacePersonalLocation 生成 location-pattern.log、构造窗口图及 location-ready.json。获准后 ViewFacePersonalLocation 仅启动一次，location-view.log 仅写技术汇总及程序状态。

[P3g 独立观察](T10_PERSONAL_SAMPLE_P3G.md#个人资料)使用 TestFacePersonalSample 生成 sample-ready.json、构造验证及 candidate 下的 My-Eye-Data.cmd 资料查看入口。获准使用 ViewFacePersonalSample 时只记录技术日志。本人选留资料仅在当前账户专用目录，禁止放入任务、通用证据或 Git。

[P3f 联合检查](T10_PERSONAL_CHECK_P3F.md#工程与验证)使用 TestFacePersonalCheck，先验证 P3d 与 P3e，再运行组合构造检查，生成 check-pattern.log 和 check-ready.json。获准时用 ViewFacePersonalCheck 一次，check-view.log 记录技术统计，不生成本人样本文件。

[P3e 一次性预览](T10_PERSONAL_PREVIEW_P3E.md#程序和隔离)使用 TestFacePersonalPreview，在 candidate/personal-preview 生成无模型候选，记录 preview-files.json、preview-ready.json 和 preview-pattern.log。ViewFacePersonalPreview 限另行获准的同一候选，使用一次后不可复用。

[P3d 本机官方模型](T10_PERSONAL_WORKER_P3D.md#验证和证据)使用 TestFacePersonalWorker。先跑 P3c，在新任务 candidate/natural 复制并核对 T08-3 及 natural.py。记录 worker-files.json、模型前后清单和 personal-worker.log。只用构造图，不打包视频采集程序。

[P3c Tail 2S 接入](T10_PERSONAL_TAIL_P3C.md#验证和证据)使用 TestFacePersonalTail。复测 P1 至 P3b，另生成采集与接入工程构建日志、tail-files.json、personal-tail.log 和 evidence/tail 下两张离屏图。只用合成原图和构造回包，无真人启动入口。

[P3b 模拟窗口](T10_PERSONAL_WINDOW_P3B.md#工程与复测)使用 TestFacePersonalWindow。先执行 P3a，再在全新任务下生成 window-build.log、window-files.json、window-seed.log、window-check.log 及 evidence/window 下的离屏图与空测试目录。不会启动交互演示或真实取景。

[P3a 样本管理](T10_PERSONAL_MANAGEMENT_P3A.md#工程与复测)使用 TestFacePersonalManagement。先复测 P1 和 P2，增加 management.log 和 evidence/management/summary.md。管理测试只在全新任务内生成、读回和清理构造场次，不能用于保留个人资料。

[P2 自然参考与环境适应](T10_PERSONAL_REFERENCE_P2.md#工程与证据)使用 TestFacePersonalReference。全新任务先复测下方 P1，再用同一数字 DLL 独立跑 P2。增加 reference.log 和 evidence/reference 下的 summary.md、reference.csv、episodes.csv。只有构造输入。

[P1 数字回放](T10_PERSONAL_REPLAY_P1.md#工程与隔离)使用 TestFacePersonalReplay 和全新本机任务。仅构建 Rightpad.Face.PersonalReplay，生成 replay-build.log、replay-files.json、replay.log 与 evidence/synthetic 下的构造测量、标签、索引、概要及两张对照表。不能启动真人观察。

[近距离双眼观察](T10_NEAR_EYE_COMPARISON.md)使用 BuildFaceNear 仅编译。后续 TestFaceNear 使用独立任务，成功后同任务 ViewFaceNear 仅使用一次，个人汇总须本人选择保留。

ViewFaceAlignment 在明确授权取景后使用同一任务已通过 TestFaceCamera 的独立构建。只预览 Tiny 3 原始画面，可旋转，最长 45 秒。镜像仅用于显示。确认方向后在 camera-align.log 写入非镜像角度，关闭或超时不确认。不会自动修改相机或日常设置。

ViewFaceLights 为独立的 [闭眼亮灯对照](T10_NEAR_EYE_COMPARISON.md#自由闭眼体验)。在新任务 TestFaceNear 通过后单独启动。与同任务 ViewFaceNear 共用一次性运行目录，只能二选一。验证 near-offline.log 中的双路亮灯回归和近距离管线清单。r3 起仅本人在结束页点“保留统计并关闭”时，保存 observation-01/lights-summary.txt。observation-view.log 只留运行状态与性能信息。

TestFaceOfficial 在全新任务中完成构造回归、原版运行环境核验和 RFB1 色块检查，生成独立的 official-ready.json。ViewFaceOfficial 仅接受同任务的核验结果，需当次取景授权。本人点击开始后只显示 Face Landmarker 的左右闭眼系数。没有个人统计文件、按键输出或模型修改。详见[原始分数体验](T10_NEAR_EYE_COMPARISON.md#mediapipe-原始分数体验)。

ViewFaceOfficial、ViewFaceSimple、ViewFaceLeft、ViewFaceRight 和 ViewFaceHold 共用一次性工作目录。同一新任务在 TestFaceOfficial 通过后只能选一个入口。各对照模式均先核验对应的构造回归。仅本人在结束页选择保留时，在 observation-01 下写入对应的数字汇总。

| 对照入口 | 方案 | 保留文件 |
| --- | --- | --- |
| ViewFaceSimple | [A1～A4](T10_NEAR_EYE_COMPARISON.md#a1a4-简化判定同帧对照) | simple-summary.txt |
| ViewFaceLeft | [A4 和三个左眼方案](T10_NEAR_EYE_COMPARISON.md#a4-左眼灵敏度同帧对照) | left-summary.txt |
| ViewFaceRight | [L3 和两个右眼方案](T10_NEAR_EYE_COMPARISON.md#l3-右眼灵敏度同帧对照) | right-summary.txt |
| ViewFaceHold | [双侧 L3 与 80、120、180 毫秒](T10_NEAR_EYE_COMPARISON.md#闭眼持续时间同帧对照) | hold-summary.txt |

[T10-3AD](T10_3AD_LID_PROFILE.md) 使用 TestFaceLidProfile 和新任务名，复跑 3AB 数值回归，新增 study-profile.log、profile-groups.csv 和 profile-stops.csv，均仅含构造对照。

[T10-3AB](T10_3AB_EARLY_STRATEGIES.md) 使用 TestFaceEarlyStrategies 和独立任务名。复跑 3AA 数值回归后新增 study-strategies.log、strategy-groups.csv、strategy-paired.csv 和 strategy-reference.csv，均为构造对照。

[T10-3AA](T10_3AA_EARLY_DIAGNOSTICS.md) 使用 TestFaceEarlyDiagnostics 和新任务名。先运行 3Z 纯数值回归，再生成 study-diagnostics.log、early-reasons.csv 和 early-orders.csv。新增表仅保存构造分组汇总。

[T10-3Z](T10_3Z_EARLY_COVERAGE.md) 使用 TestFaceEarlyCoverage 和新任务名。执行 3V 及此前数值回归，再导出 study-coverage.log、coverage-cases.csv 与 coverage-budgets.csv。程序只读构造输入，未链接采集和模型运行环境。

[T10-3Y](T10_3Y_UNPROMPTED_OBSERVATION.md) 复用 3X 新任务并追加相机离线测试和 observation-pipeline.log。经授权的单场 View 使用 observation-01 专用目录，汇总不进入普通日志或分发包。已有任务不可复用。

[T10-3X](T10_3X_UNPROMPTED_MODEL.md) 使用 TestFaceUnpromptedModel 和新任务名。先运行 3W 纯数字回归，再由 Test-FaceModel.ps1 从已验证的 T08-3 候选复制运行环境和模型到本任务 candidate/natural。保留 unprompted-model.log、unprompted-model-files.json、model-inventory-before.log 和 model-inventory-after.log。不构建或复制 TinyVideo。

[T10-3W](T10_3W_UNPROMPTED_INTEGRATION.md#离线验证)使用 TestFaceUnpromptedIntegration 和新任务名。先执行 3V 的数值回归，再单独编译 Natural，新增 integration-build.log、integration-offline.log 和 unprompted-integration-files.json。仅运行 --unprompted-offline，不配备 TinyVideo 或识别环境。这些产物不能放行真人观察。

[T10-3V](T10_3V_UNPROMPTED_STUDY.md#验收与证据)使用 TestFaceUnpromptedStudy 和新任务名。纯数字回归、3T、3U 后再运行无指令统计。新增 study-unprompted.log、unprompted-sessions.csv、unprompted-changes.csv 和 unprompted-methods.csv。无真人观察入口。

[T10-3U](T10_3U_LOCAL_RELIABILITY.md#工程证据和下一步) 使用 TestFaceLocalReliability 和新任务标识。先执行原合成回归和 3T，再导出 study-reliability.log、reliability-groups.csv、reliability-events.csv 和 reliability-examples.csv。只运行 EyeStudy，不读取本人记录或加载识别模型。

[T10-3T](T10_3T_PERSONAL_STUDY.md#复测与边界) 使用 TestFacePersonalStudy 和新任务名。只构建 EyeStudy，先跑原合成数值回归，再跑手写参数对照。证据目录包含 study-build.log、study-files.json、study-offline.log、study-personal.log、personal-events.csv、personal-timeline.csv、personal-prefixes.csv。没有历史摘要、模型、摄像头或输入设备步骤。

[T10-3Q](T10_3Q_STREAM_COMPARISON.md#无设备验证) 使用 TestFaceEyeCompare 独立构建和验证合成轨迹、图案源和官方模型空结果，产生 eyecompare-offline.log。ViewFaceEyeCompare 使用同一已通过任务的构建与清单，须单独获得本人取景授权。本轮未运行。不要用旧版任务替代。

[T10-3P](T10_3P_EARLY_JOINT.md#验证与证据) 使用 TestFaceEyeStudy 单独运行合成轨迹。TestFaceEyeEvidence 先运行同一回归，再读取已核验的 3E、3G、3I、3K、3O 本人摘要及 3N 合成数值表。两个入口均须新任务名，均不加载模型、访问设备或发键。历史资料只读，另生成 study-evidence.log。

[T10-3O](T10_3O_EYE_GUIDE.md) 使用 TestFaceEyeGuide 和新任务名。依赖 T08-3 基线、3M 固定权重、依赖与合成样本。实际取景和眼区内存回放须另行明确授权，ViewFaceEyeGuide 仅复用通过离线检查的同一任务。两种日志分别为 eyeguide-offline.log 和 eyeguide-view.log。

[T10-3N](T10_3N_EYE_REPLAY.md#复测入口及下一阶段) 使用 TestFaceEyeReplay 和新任务名。复用 TestFaceEyeScreen 的固定资源与隔离准备。仅合成图、数值和内存回放，无设备入口。

[T10-3M](T10_3M_EYE_SCREEN.md#程序与运行核对) 使用 TestFaceEyeScreen 与新任务名。依赖 r1 目录的固定合成样本、模型和 wheel，以及 T08-3 基线。入口不会下载资源、取景或启动正式程序。

T10-3G 使用 [TestFaceEyeParallel](T10_3G_EYE_PARALLEL.md#离线验证与证据) 和新任务名。ViewFaceEyeParallel 需当轮本人授权，复用同任务及原构建。证据文件为 eyeparallel-offline.log 和 eyeparallel-view.log。

T10-3E 使用 [TestFaceEyeJoint](T10_3E_EYE_JOINT.md#离线验证与证据) 和新任务名。只有本人同意现场观察才在同任务调用 ViewFaceEyeJoint。每轮分别保留证据。

[T10-3C 双眼动作](T10_3C_EYE_MOTION.md#实机与验证)用新任务执行 TestFaceEyeMotion。按当轮本人授权，复用同一构建执行 ViewFaceEyeMotion。证据为 eyemotion-offline.log、eyemotion-view.log。保留时段及变化摘要，不保存影像和逐帧数据。

[T10-3B-2 帧率对照](T10_3B2_RATES.md#验证与复测)在新任务用 TestFaceRates 离线核验，通过后按当轮授权复用同一构建，先 ProbeFaceRates 只读查询，再 ViewFaceRates 观察。依次保留 rates-offline.log、rates-probe.log、rates-view.log。三个入口都不写入成像控制。

[T10-3B 成像对照](T10_3B_COMPARE.md#验证与复测)使用新任务 TestFaceCompare 离线验证。按当轮授权在同一任务分别用 ViewFaceCompare、ViewFaceZoom，保留 compare-offline.log、compare-view.log、zoom-view.log 和 zoom-view/zoom-state.log。仅变焦试验写入临时值，检查末行恢复标记。若启用备用恢复，另查 zoom-return.log。

[T10-3A 成像诊断](T10_3A_OPTICS.md#验证与复测)用新任务调用 TestFaceOptics，按当轮授权复用同一构建调用 ViewFaceOptics，保存 optics-offline.log 与 optics-view.log。未获实际相机授权时仅用离线入口。

[T10-3 双眼观察](T10_3_EYES.md#实现和验证)用新任务执行 TestFaceEyes，在同一已通过构建中按当轮授权执行 ViewFaceEyes。两个步骤分别留 eyes-offline.log 和 eyes-view.log。仅本人点开始后打开真实相机。

[T10-2 自然观察](T10_2_NATURAL.md#证据与复测)使用同一新任务。TestFaceNatural 先跑相机离线测试，再用独立模型副本及合成图自检，保存 camera-files.json、natural-files.json 和两个 offline 日志。ViewFaceNatural 会打开相机并推理，依当轮授权单独运行，保存 natural-view.log 聚合统计。不接受接收器参数或覆盖旧观察。

[T10-1 限时取景](T10_1_CAMERA.md#构建与证据)以新任务执行 TestFaceCamera，保存 camera-files.json 和 camera-offline.log。ProbeFaceCamera 与 ViewFaceCamera 是独立的真实相机操作，按当轮授权复用已核对的同一构建，分别留 camera-probe.log 和 camera-view.log。常规回归不打开相机。

面部合成图的两项原版模型验证需要单独的任务标识。TestFaceModel 运行旧版最多两脸对照。新的 [TestFaceObservation](T09_OBSERVATION.md) 运行单人 VIDEO、同帧离屏预览和只观察隔离检查。两者都从 T08-3 固定清单建立隔离副本，按已确认的联网决定使用原版库，只处理程序合成的材料。后者保留 `evidence/observation-tests.log`、`inventory.json`、`synthetic-files.json` 和各场景汇总，不使用摄像头。TestFacePreview、TestFaceVectors 和 TestFaceManager 继续只用标准库替身。

面部独立验证的 [T09-4 复测入口](T09_4_SINGLE.md#复测与下一步)分别保留时序、虚构数值进程、原进程管理和人工验证窗的证据。TestFaceVectors 与 TestFaceManager 使用不同任务名，日志分别为 `evidence/vector-tests.log` 和 `evidence/manager-tests.log`。[TestFacePreview](T09_5_PREVIEW.md) 使用独立的 WPF 测试工程，复用 vectors.py 并增加 preview.py，记录 `evidence/preview-tests.log`。真实模型另走独立入口。

Windows 11 x64 自包含试装包的构建与离线验证入口见 [Windows 安装器](WINDOWS_INSTALLER.md)。

Receiver 和 Windows 测试现在面向 .NET 10，`global.json` 固定 SDK 10.0.404。若使用便携 SDK，将其目录加到当前构建进程的 `PATH` 后调用 `BuildWindows` / `TestWindows`。新任务的外部产物使用 `net10.0-windows`；仓库旧运行目录和独立启动器仍沿用下文的 `net8.0-windows` 路径。

Windows PowerShell 5.1 可用。任何终端工作目录均可使用绝对入口：

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-development'
& C:\rightpad\tools\Invoke-Development.ps1 -Action NewTask -Task $task
& C:\rightpad\tools\Invoke-Development.ps1 -Action BuildWindows -Task $task
# 下条是显式执行普通 fake/loopback 回归；不执行设备 smoke 选项
& C:\rightpad\tools\Invoke-Development.ps1 -Action TestWindows -Task $task
# 只备份现场正式程序/配置并预检，不停止、部署或执行 Recover
& C:\rightpad\tools\Invoke-Development.ps1 -Action Backup -Task $task
```

`BuildWindows` 构建 Tests 项目及其 Receiver 引用、原生依赖，记录构建日志，
复制 Receiver 输出为该任务候选并生成 SHA256 清单。已有候选拒绝覆盖，重做应换任务身份。
候选绝不可冒充当前已运行版本。`TestWindows` 只执行同一任务/配置已构建的测试 DLL，
找不到则报错；不会回退到旧 bin。普通测试不等于本次任务必需全跑，按改动选适用验证。
例如 `-Action TestWindows -Task $task -TestArguments @('--artifact-paths')` 只运行五项
源码定位/离屏渲染检查。TestWindows 在子进程期间将 TEMP/TMP 指向该任务 evidence 下
temporary-fixtures，结束后恢复原进程值；没有修改系统环境。直接运行测试的临时夹具
仍遵守原系统临时目录契约。测试用构建元数据定位源码，不从外部二进制路径向上猜测；
源码依赖测试应在源码路径变化后重建。测试渲染图默认写该任务 evidence/render 与 panel-preview。

2026-10-24 增加显式 `BuildWindows -ReuseDeployedNative`（仅 Release）：当本轮未改原生
桥接且正式桥接已经匹配时，将正式原生 DLL 和两份许可复制到本任务原生目录并逐一
核对哈希，记录 `evidence/native-reuse.json`，通过 `RightpadReuseNative=true` 跳过原生
重建。默认构建流程不变；该选项不授权部署或升级依赖。候选清单改为递归记录相对
文件名，完整覆盖候选中实际存在的发布文件。此前声音资源已按用户决定移除，
该通用候选清单与原生复用入口继续供当前开发使用。

```powershell
& C:\rightpad\tools\Invoke-Development.ps1 -Action BuildNative -Task $task -Configuration Debug
& C:\rightpad\tools\Invoke-Development.ps1 -Action TestAndroidJvm -Task $task
# 使用同一 $task 先完成 BuildWindows，再运行 Windows 专项。跨语言联测还需要上面的 TestAndroidJvm。
& C:\rightpad\tools\Invoke-Development.ps1 -Action TestWindows -Task $task -TestArguments @('--remote-layout')
# 编解码、布局事务和双手机模拟回环。只测布局事务时可改用 TestRemoteLayoutJava。
& C:\rightpad\tools\Invoke-Development.ps1 -Action TestProtocolsJava -Task $task
# 下条只读采集 PC；只有单独授权后才加 -IncludeAndroid
& C:\rightpad\windows\tools\FreezeRightpadFlightRecorder.ps1 -Task $task
& C:\rightpad\windows\tools\RightpadReceiverTask.ps1 -Mode Status
```

Windows 布局专项写入 `evidence/remote-layout-tests.log`。`TestProtocolsJava` 依次写入
`evidence/protocols-java.log`、`evidence/remote-layout-java.log` 和
`evidence/shared-phone-loopback.log`，保留全量 `windows-tests.log`。任一步失败即停止。
`TestRemoteLayoutJava` 单独运行中间的布局事务。联测从 `JAVA_HOME` 查找 Java，
未设置时使用 PATH 中的 `java.exe`。各项均使用与 Windows 构建相同的配置。

Android 构建用 Windows Wrapper（没有设备访问、安装或重启）：

```powershell
Set-Location C:\rightpad\android
.\gradlew.bat "-PRightpadArtifactScope=$task" assembleDebug
# 仅配置/路径检查：
.\gradlew.bat "-PRightpadArtifactScope=$task" -I ..\tools\gradle-paths.init.gradle rightpadArtifactPaths
```

## 面部验证 T01

T01～T06-5 共用以下独立入口。使用仓库指定的 SDK 10.0.404。在仓库根目录选一个新任务，两步使用相同的任务名和配置。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t06-5'
& .\tools\Invoke-Development.ps1 -Action BuildFaceValidation -Task $task
& .\tools\Invoke-Development.ps1 -Action TestFaceValidation -Task $task
```

[面部专用脚本](../tools/FaceValidation.ps1)只构建 `Rightpad.Face.Core`、`Rightpad.Face.Validation` 和 `Rightpad.Face.Validation.Tests`。使用本地 SDK 和空包源，不调用接收器构建、原生桥、恢复或正式测试。测试先比对本任务清单和程序集，再运行[隔离验证](VERIFICATION.md#面部验证-t01)。

从 `test-results\<任务>\candidate\face-validation\Release\Rightpad.Face.Validation.exe` 打开[四页验证窗口](VERIFICATION.md#面部验证-t06-3)。点“播放示例”可观察虚构强度，点“停止示例”结束。无需做表情。配置为 Debug 时选对应目录。

动作调试支持试用选键、开关和参数。四页共用一份草稿。点项目名或“查看修改”可逐项恢复。保存和放弃作用于全部普通修改。可在“异常模拟”里选择“模拟下次保存失败”。保存仅本次验证进程有效，重新启动程序回到空记录。

[模拟校准](VERIFICATION.md#面部验证-t06-4)可以跳过，也可只选自然状态或一个动作。点击“开始校准”，若尚未确认示例目标，按窗口提示单击确认。示例自动采样，确认保存只更新本项。采样后保持暂停，需要手动恢复模拟。

[虚构摄像头与性能](VERIFICATION.md#面部验证-t06-5)沿用四页草稿。设备列表和相机默认项都来自内置示例。可在摄像头页试用规格和固定识别区域。手动选框只需依次点击左上角和右下角。切换采集条件后重新确认目标，再手动恢复模拟。性能页的“跟随采集”和手动上限单独保存，预览可单独关闭。没有真实采集、识别或性能读数。

窗口保留五步示例。`TestFaceValidation` 验证[人工时间与故障场景](VERIFICATION.md#面部验证-t02)、[五项动作判定](VERIFICATION.md#面部验证-t03)、[安全释放与独立计时](VERIFICATION.md#面部验证-t04)和[模拟保存与退出](VERIFICATION.md#面部验证-t05)，结果写入当前任务的 `evidence/face-tests.log`。T05 在同一进程内复用虚构存储模拟重新打开，不创建个人设置文件。

## 路径关系和隔离

| 产物 | 默认路径（根目录下） |
|---|---|
| Windows 输出 | `builds\windows\<任务或local>\<项目>\bin\<配置>\net10.0-windows\` |
| .NET 中间文件、NuGet 项目 assets | `builds\windows\<任务或local>\<项目>\obj\<配置>\`，SDK 继续分 TFM/RID |
| 原生输出/中间文件 | `builds\native\<任务或local>\<配置>\bin` / `obj` |
| 原生固定依赖源码 | `builds\native\dependencies\libvirtualhid`；固定版本校验，多个轮次共用只读源 |
| Android 各项目输出 | `builds\android\<任务或local>\app\build`（根项目 `_root`）；AGP 继续隔离 debug/release 等 variant |
| Android JVM tests/fixtures | `builds\android\<任务或local>\jvm-tests` |
| Android 项目缓存 | `builds\android\gradle-cache`（Gradle 自身锁管理；不是用户级缓存） |
| 每轮任务 | `test-results\<日期-任务名>\evidence`、`candidate\<配置>`、`recovery\backup-<生成时刻>` |
| 开发启动器运行日志 | `receiver-runtime\<时间-PID>`，根部保存 `current.json`、`launch-options.json` |
| 新导出资料 | `exports`，使用共享 helper 取根目录后显式指定；现无通用导出生成器 |

直接 `dotnet build/run` 默认使用外部 `local` 范围；推荐带
`-p:RightpadArtifactScope=<新任务>`。Receiver 与 Tests 从源目录名取得稳定项目身份，
不会共用 obj；WPF 临时项目沿用所属项目的中间目录。旧 `bin/**`、`obj/**`
显式排除源码通配符，移动中间目录不会把历史生成 C# 重新编入。
同一任务/配置增量构建属于正常复用；独立轮次使用新身份，避免无必要的并行构建。

## 覆盖与错误处理

项目工具的 `-ArtifactRoot 'C:\path with spaces'` 只作用于该命令，不改环境。
直接 MSBuild 用 `-p:RightpadArtifactsRoot=...`（正常的 MSBuild 全局属性优先级），
`BaseOutputPath`、`OutputPath`、`BaseIntermediateOutputPath` 或 SDK `--artifacts-path`
仍按 SDK 原语义生效；跨多个项目不要传同一个扁平 `-o` 或共享 obj。
`--artifacts-path` 只覆盖托管 SDK 输出，桥接模块仍按 Rightpad 根目录/任务生成。
不要为任务覆盖参数修改系统环境变量、全局工具配置或统一默认文件。

Android 覆盖整个根目录使用当前命令的进程环境 `RightpadArtifactsRoot`，完成后恢复原值；
Wrapper 与 settings 读取相同值。`-PRightpadArtifactScope` 选择轮次；不支持用 `-P`
覆盖根目录，以免 Wrapper 缓存与 Gradle 输出分裂。显式 `--project-cache-dir` 优先于
Wrapper 默认缓存位置。SDK、Gradle 用户级缓存、NuGet 用户缓存、工具安装位置不变。

所有当前工具对目录创建/写入失败显式报错，没有项目内降级路径。根目录必须绝对；
任务身份限字母、数字、点、下划线和横线，拒绝 `.`/`..`。参数含空格需要整体引用。
不要自行猜测候选路径，再从父目录寻找源码、正式设置或 launcher。

## 正式运行与恢复

正式程序仍为 `C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows`；
独立启动器仍为 `C:\rightpad\windows\tools\RightpadReceiverTask.ps1`；
正式 settings 仍为 `%LOCALAPPDATA%\rightpad\settings.json`。
源码路径、外部候选和正式目录是三个独立概念。替换正式文件需明确授权，
普通构建不再覆盖正式程序，也不为了 EXE 锁定停止 Receiver。

2026 年 10 月迁移时，旧实例沿用了原先打开的
`C:\rightpad\windows\test-results\receiver-runtime\...`；该实例的记录不迁移、不截断。
Status 同时读取新旧 current.json，优先核对真实存活身份（PID、创建时间、路径），
若两个记录都存活则报错，不自动处理进程。Status 不创建新运行目录或改计划任务。
开发启动器的 Start 使用外部日志目录，附带 `--dev-log-dir`。此入口不会自动启用无参数启动的日常守护。详见[启动和守护的范围](OPERATIONS.md#启动和守护的范围)。
独立任务依据持久源码配置读取默认值，
不依赖终端 cwd 或临时环境。现有计划任务命令、正式 EXE 路径保持兼容。

`Backup` 默认只复制现场正式目录、settings 和包内 `Recovery.ps1`，带相对文件清单/哈希。
包内文件依据 `$PSScriptRoot` 定位，可整体复制后离线 Preflight；正式部署目标和外部
launcher 仍作为绝对路径明确保留。脚本默认 Preflight，只有明确 `-Mode Recover`
才执行 Stop/恢复/Start。2026 年 10 月的路径迁移仅预检了模拟包和真实快照，未执行 Recover。
实际部署前仍必须验证独立计划任务下的恢复保障，不能把 Preflight 当作真实恢复成功。
脚本不会删除正式目录多出来的文件；涉及依赖集合变化的部署必须另行评估恢复方案。

## 保留旧位置的例外

- 已部署正式 EXE/依赖、settings、用户布局、正在写的日志均保持原位。
- Receiver 自身的 `%LOCALAPPDATA%\rightpad\diagnostics` 滚动诊断与正式配置属于产品运行数据，
  Freeze 复制出来的新证据默认在外部任务目录。
- 手机端诊断仍保存在手机内部。
- 旧 windows/test-results、measurements、各轮 Deploy/Guard/Recover/phone-verify、旧恢复包
  和 android 旧 build/.gradle 都是历史资料，未批量改写，原脚本仍可能写旧目录。
  不要将历史报告命令当成当前开发默认入口；重新开发使用本页入口。
- `CheckVirtualHidCompatibility.ps1` 是只读兼容性工具，仍可读项目内旧固定依赖源码，
  缺失时按既有逻辑读远端；它不创建构建或证据输出。
- POSIX `android/gradlew` 是标准历史 Wrapper，非当前 Windows 11 推荐入口；直接使用时
  Gradle build 目录仍遵从 settings，但项目缓存需显式 `--project-cache-dir`。未新增其他平台支持。
- 手工命令/第三方工具显式指定的输出、旧 adb pull/导出指令无法由默认配置拦截，必须自行
  指向任务目录或 exports；没有新增全局拦截或自动清理机制。

2026 年 10 月的交付与实测清单见 [DEVELOPMENT_ARTIFACTS_DELIVERY_20261022.md](DEVELOPMENT_ARTIFACTS_DELIVERY_20261022.md)。
