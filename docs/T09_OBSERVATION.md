# T09 专项修复后 · 单人模型与只观察组合验证

2026-12-15，Windows x64。[综合审查第 ① 项](FACE_REVIEW_T08_T09.md#L24)的无相机部分。保留[原模型对照](T09_3_MODEL.md)、[数值模拟](T09_4_SINGLE.md)、[预览](T09_5_PREVIEW.md)和[五项修复](FACE_REVIEW_T08_T09.md#专项修复与验收)。

**本次只使用程序生成的合成图。** 模型确实逐帧运行，所有成功推理都要求返回空的人脸列表。构造的动作由另一个明确标示的测试来源提供。没有使用任何真人照片、录像、相机或麦克风。所有窗口检查都在独立自动验证中完成，无需本人操作。T07 本人体验候选、日常输入、两部手机和 Steam Input 均保持原状。

## 只观察怎样隔离

| 本地入口 | 版本和能力 | 结果用途 |
|---|---|---|
| 既有 TestFaceModel | v2，能力 2 或 3 | 历史 IMAGE／VIDEO 最多两脸的无脸实验，固定样本数 |
| 既有 TestFaceVectors 和 TestFacePreview | v3，能力 4 | Python 标准库替身，虚构单人信号，允许内存模拟 |
| 新 TestFaceObservation | v4，能力 5 | 原版模型单人 VIDEO，合成图无脸观测，不允许模拟 |
| 同一入口的 Constructed 场景 | v4，能力 6 | 实际空结果验完后才代入构造的数值，用于验证显示与隔离，界面标明来源 |

1. [管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs#L33)在启动前选定模式，核对本机管道进程、会话、时钟及能力。[报文](../windows/Rightpad.Face.Manager/Protocol.cs)使用独立结果类型，固定头 56 字节，数值体 96 字节。观察进程无法请求切换到模拟。测试还故意在无脸能力下送入正例，管理端拒收并结束该会话。
2. [管理端接收](../windows/Rightpad.Face.Manager/WorkerManager.cs#L279)沿用调度和超时规则。时序会话只收到无可认领目标的空场景，没有单人判定器。五项数值单独进入[最新观测](../windows/Rightpad.Face.Manager/ObservationSource.cs)，不会成为自然资格、动作或按键。[模拟控制](../windows/Rightpad.Face.Manager/VectorSource.cs)仅对数值替身开放。验证传入有启用动作的方案、旧候选、旧画面、暂停恢复、校准和重设命令均不能越界。核对累计变化数、当前持有者、目标和历史序号，短暂按下再松开也算失败。
3. [工作端](../tools/Rightpad.Face.Worker/synthetic.py#L112)给每张程序合成的 640 × 480 RGB 图写入采集版、帧号和高精度取帧时刻。对送入模型的实际像素视图在推理前后校验 CRC32，并由管理端核对派发、时间和像素证明。原版 MediaPipe 1.4.0，CPython 3.14.11 x64，NumPy 2.5.5，CPU 请求一个推理线程，单人 VIDEO，开启表情系数。沿用允许正常联网的决定，未使用测试替换库，未做流量监视。
4. [画面线程](../tools/Rightpad.Face.Worker/preview.py)仅在收到请求时，从实际推理使用的只读来源生成 320 × 240 正向 BGRX 缩略图。仅保留两个有界原帧槽，覆盖后回缺帧。每次只用完整接纳的观测请求原帧。[接收端](../windows/Rightpad.Face.Manager/PreviewPipe.cs)先核对票据和布局，再在判定锁外按合成规律独立核对 76,800 个像素，包含帧号和原始时刻。画面损坏只停止本次预览，主通道可继续。合成图的逐像素核对不适用于真实相机。
5. [离屏显示](../windows/Rightpad.Face.Preview/PreviewSurface.cs)从已画帧附带的观测绘制来源、数值和不可用原因。镜像只变换图像与位置，文字和本人左右保持原义。关预览后观测继续，重开只取新帧。无新结果时，显示和最新读数从取帧起 250 毫秒失效。停用时先本地撤销，后台独立关闭，旧实例回收完成后再开新实例。

## 验证条件和局限

- [五项构造测试](../windows/Rightpad.Face.Preview.Tests/ObservationTests.cs)按原帧编号验证左右眼、双眉、下巴左右、自然状态、缺项、矛盾和下巴不可见。下巴不可用时可靠的眉毛仍显示。可靠性来自人为构造，未验证面罩下的可见度、眨眼与单眼闭合的区分或呼吸带动面罩的影响。
- 本轮不接入真实采集或正脸数据。正式观察前仍须实现真实设备来源、格式和几何核对、真实非空结果适配、局部质量判断和相机释放，不能直接把合成图脚本换成摄像头。若以后进入 T10，需保留只观察的权限边界，另行明确实际相机授权。
- 测试日志只用于合成材料。每个场景留管理端汇总和可用的工作端汇总，强制退出可能只有上一次写出的工作端记录。没有对真人数据或系统级崩溃转储作出结论。

## 证据和复测

| 隔离范围 | 实际结果 | 构建与文件 |
|---|---|---|
| 单人只观察和同帧预览 | [17/17](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/observation-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/manager-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/manager-files.json) |
| 历史双脸上限的模型对照 | [12/12](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/model-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/manager-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/manager-files.json) |
| 时序与单人判定 | [102/102](C:/rightpad-artifacts/test-results/20261215-185324-906-face-t09-observe-stream/evidence/stream-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185324-906-face-t09-observe-stream/evidence/stream-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185324-906-face-t09-observe-stream/evidence/stream-files.json) |
| 虚构数值进程 | [26/26](C:/rightpad-artifacts/test-results/20261215-185329-495-face-t09-observe-vectors/evidence/vector-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185329-495-face-t09-observe-vectors/evidence/manager-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185329-495-face-t09-observe-vectors/evidence/manager-files.json) |
| 原管理端 | [40/40](C:/rightpad-artifacts/test-results/20261215-185353-009-face-t09-observe-manager/evidence/manager-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185353-009-face-t09-observe-manager/evidence/manager-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185353-009-face-t09-observe-manager/evidence/manager-files.json) |
| 原预览及离屏绘制 | [41/41](C:/rightpad-artifacts/test-results/20261215-185420-186-face-t09-observe-preview/evidence/preview-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185420-186-face-t09-observe-preview/evidence/manager-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185420-186-face-t09-observe-preview/evidence/manager-files.json) |
| 原人工验证窗 | [220/220](C:/rightpad-artifacts/test-results/20261215-185458-666-face-t09-observe-wpf/evidence/face-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-185458-666-face-t09-observe-wpf/evidence/face-build.log) · [清单](C:/rightpad-artifacts/test-results/20261215-185458-666-face-t09-observe-wpf/evidence/face-candidate.json) |

七组共 458/458。原有 429 项按用例名称逐项比对，原模型对照另计 12 项，新组合 17 项。各组构建零警告、零错误。复核七份构建或候选清单共 127 条记录，另核对调试符号中的源文件校验值与候选脚本。人工验证窗另通过[独立候选自检](C:/rightpad-artifacts/test-results/20261215-185458-666-face-t09-observe-wpf/evidence/face-app-modules.json)。没有替换 T07 r4 本人体验候选。

- [首轮对照](C:/rightpad-artifacts/test-results/20261215-184801-476-face-t09-observe-control/evidence/model-tests.log)与[最终对照](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/model-tests.log)均为 12/12。最终对照汇总 1,016 次有效空结果，管理端接纳 1,014 次，差额为错误证明和停止时的在途任务。对照只验证旧实验在当前实现中仍可工作。
- [首轮组合 15/15](C:/rightpad-artifacts/test-results/20261215-184953-262-face-t09-observe-joint-r1/evidence/observation-tests.log)后增加原帧覆盖后恢复、损坏模型两项。[第二轮 17/17](C:/rightpad-artifacts/test-results/20261215-185123-402-face-t09-observe-joint-r2/evidence/observation-tests.log)中，[常规模型](C:/rightpad-artifacts/test-results/20261215-185123-402-face-t09-observe-joint-r2/evidence/Model/manager.json)收 156 张图，只实际绘制 4 张，测试刻意停止消费画面。最终轮在同一场景中再增加 3 秒连续离屏绘制，单独报告连续段。前两轮不重复计入总数。
- [原版基线及本轮副本前后校验](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/inventory.json)覆盖 T08-3 的 3,206 个文件，加上 synthetic.py、vectors.py 和 preview.py 后为 [3,209 个文件](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/synthetic-files.json)。[对照副本](C:/rightpad-artifacts/test-results/20261215-185222-281-face-t09-observe-control-r2/evidence/inventory.json)只添加 synthetic.py。组合实验的证据目录仅有 JSON 和日志，包括字体缓存，没有图片、录像、原始请求或逐帧面部读数。继续允许原版库正常联网，未检查外发流量。

### 组合实验实测

[常规场景工作端](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Model/worker.json)与[管理端](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Model/manager.json)的进程、次数、协议和结果一致。以下时间仅代表本次合成无脸图实验。

| 指标 | 观测值 | 如何理解 |
|---|---|---|
| 启动到管理端观察到就绪 | 1,414.6 毫秒 | 包含进程启动和导入，创建识别器约 78.2 毫秒 |
| 常规场景总计 | 261 次真实推理，261 次空结果，247 张预览收到，95 张实际绘制 | 包含关闭预览、故意阻塞界面和停止消费预览等测试，不能用总接收数代表绘制数 |
| 连续离屏绘制段 | 3.025 秒，91 次结果，新收 90 张，绘制 91 张 | 开始时已有一张待取画面。约 30 FPS，实际设置上限 30，非显示器呈现帧率 |
| 取帧至管理端处理 | 抽取 139 个不同读数，第 95 百分位 4.555 毫秒 | 不含相机曝光、真人推理、显示器或游戏负载 |
| 本地停止调用与模型关闭 | 分别 0.275 毫秒和 562.1 毫秒 | 本地状态先撤销，后台完成清理。两项均为单次测量 |

[构造场景](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Constructed/manager.json)与[该场景的模型汇总](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Constructed/worker.json)分别留有证据。即便图上显示强动作，模型本身看到的仍然是无脸图。17 个场景均核对无模拟授权、无持有和累计按键变化为零。

### 异常与恢复

- 错误能力、来源与结果冲突、像素证明或 VIDEO 时间不符时，主通道拒收。[错误内容](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/WrongBody/manager.json)没有产生任何有效结果。损坏模型测试只截短内存副本，在创建前由摘要检查拦截。
- [改坏一个像素](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/WrongPicture/manager.json)或[返回错误时刻](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Stamp/manager.json)时，隔离预览，继续接收观测。缺帧不补放。持续故意延迟时允许没有可用图。[仅延迟首张](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Delayed/manager.json)时原图已覆盖，随后成功取到并绘制新图。
- [推理停滞](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Stall/manager.json)时，旧读数失效，继续取帧和心跳也不能掩盖推理超时。[异常退出](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Abort/manager.json)使本次观察结束。[推理中停止](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/StopBusy/worker.json)时工作端完成 5 次，管理端只接纳停止前的 4 次。
- [故意慢退出](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/SlowClose/manager.json)只在本次测试设置 600 毫秒等待，超时后回收该作业内的子进程。[重新开启](C:/rightpad-artifacts/test-results/20261215-185724-833-face-t09-observe-joint-r3/evidence/Recovery/manager.json)可正常推理、取图和关闭，旧点击和旧会话无权操作新会话。未验证物理相机的占用与释放。

## 复测方法

在项目根目录使用便携 SDK 10.0.404，仅在本次构建进程调整路径。各项测试使用不同任务名，窗口构建和测试使用同一任务名。前两项按原版允许正常联网的决定运行实际模型，无需下载依赖。其余沿用隔离回归。

```powershell
$ErrorActionPreference = 'Stop'
$env:DOTNET_ROOT = 'C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$id = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-observe'
.\tools\Invoke-Development.ps1 -Action TestFaceObservation -Task "$id-joint"
.\tools\Invoke-Development.ps1 -Action TestFaceModel -Task "$id-control"
.\tools\Invoke-Development.ps1 -Action TestFaceStream -Task "$id-stream"
.\tools\Invoke-Development.ps1 -Action TestFaceVectors -Task "$id-vectors"
.\tools\Invoke-Development.ps1 -Action TestFaceManager -Task "$id-manager"
.\tools\Invoke-Development.ps1 -Action TestFacePreview -Task "$id-preview"
.\tools\Invoke-Development.ps1 -Action BuildFaceValidation -Task "$id-wpf"
.\tools\Invoke-Development.ps1 -Action TestFaceValidation -Task "$id-wpf"
```

未改变系统或网络设置，未进行部署、Git 操作或真实输出测试。
