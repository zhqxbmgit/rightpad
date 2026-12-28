# 面部辅助输入 T08～T09 综合开发审查与专项修复

后续进展见[单人模型与只观察组合验证](T09_OBSERVATION.md)。第 ① 项的无相机部分已完成，真人观察仍待 T10。

2026-12-15 · [阶段计划](C:/Users/zhq/.codex/visualizations/2026/12/12/01a26afc-3ace-7e53-92f7-6f95ef6fb747/rightpad-face-design-review-20261213-v1.0/12-Delivery.md#L26) · [动作与释放](FACE_ACTIONS.md) · [T01～T07 审查与修复](FACE_REVIEW_T01_T07.md) · [交接首页](NEW_CHAT_HANDOFF.md#工程与资料入口)

## 原审查结论与先后顺序

下文保留修复前的分析和当时的源码行号。后续实施结果见[专项修复与验收](#专项修复与验收)。

T08 的独立环境和 T09 的分项隔离结果可以保留。**接真实相机前，先把原版单人模型、同一帧的预览和只观察模式接在一起，用非个人材料证明即使收到强动作也不会产生模拟按键。** 当前能跑真实模型的入口要求每次都没有脸，能展示运动图案并判定五项动作的入口使用虚构数值。没有一个现有入口可以直接用于本人观察。

| 处理时机 | 本次发现 | 对使用者的影响 |
|---|---|---|
| 第一次接相机前 | ① 缺少独立的只观察路径及同源画面证据 | 不能直接把测试画面换成摄像头，也不能用暂停代替只观察 |
| 相关控制接入前 | ② 启动期间清除可能误报协议错误 | 刚打开就点“全部松开”可能导致本次启动失败 |
| 开放本人模拟前 | ③ 下巴静止值可能越过低触发线，④ 暂停与重新确认的顺序冲突，⑤ 过期画面重绘后旧点击可能重新生效 | 可能误触、无法按原流程恢复，或接受一次已经失效的确认 |
| 开放本人模拟前 | ⑥ 现有联测的超时参数允许明显滞后的动作 | 故障尚未到期时，旧动作已有可能失去操作价值 |

②③⑤ 是按当前代码推演出的具体路径，④ 含两个模块组合时的冲突，⑥ 是测试条件的适用范围。**本轮只做源码、清单和既有证据审查。未运行复现、构建、测试或识别程序，未修复上述问题。** 建议下一轮先在隔离环境处理②至⑤并给⑥补延迟边界用例，随后完成①。只观察独立成立且模拟入口不可达时，模拟专属问题可单独跟踪到 T11 前。

## 一、跨模块核对及验收用例

### ① 真实模型和实时预览还没有共同的只观察入口

- [开发入口](../tools/Test-FaceManager.ps1#L1)分开选择模型、数值和预览。[管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs#L27)的模型入口使用协议 v2。[模型脚本](../tools/Rightpad.Face.Worker/synthetic.py#L91)设为最多两脸，向模型送入内存合成图，[结果必须全空](../tools/Rightpad.Face.Worker/synthetic.py#L140)。[模型用例](../windows/Rightpad.Face.Manager.Tests/ModelTests.cs#L125)也校验两脸配置。保留这组历史对照。
- [数值和预览入口](../windows/Rightpad.Face.Manager/WorkerManager.cs#L83)使用 v3，限定虚构来源 640 × 480、50 FPS。[替身](../tools/Rightpad.Face.Worker/fixture.py#L144)按完成次序生成信号，[预览](../tools/Rightpad.Face.Worker/preview.py#L73)按帧号生成色块。已能验证管道票据、帧号和图像传输，但两种数据没有共同的模型输入像素。[单人会话](../windows/Rightpad.Face.Stream/SingleTracking.cs#L13)创建判定器，稳定后会进入[确认与动作路径](../windows/Rightpad.Face.Stream/StreamSession.cs#L174)。[管理端快照](../windows/Rightpad.Face.Manager/VectorSource.cs#L45)缺少观察所需的逐项数值、可靠性和不可用原因。
- [数值适配](../tools/Rightpad.Face.Worker/vectors.py#L32)使用已知的测试几何与外部给出的下巴可见标记。不能从模型返回了下巴点就推断面罩下的下巴可见。需将局部不可用、整脸不可靠、真正无脸、数据格式损坏分开处理。无下巴证据时仍允许观察可靠的眼眉。

**建议验收。** 管理端明确选择只观察，双方核对版本、来源和能力。可跟踪、取景和显示五项信号，不授予动作权限，不创建可触发的判定器。即使沿用已启用的规则、收到连续强值、旧确认、恢复或换绑命令，模拟贡献变化全程为零，无真实输出依赖。关闭、重开和协议错误都不能转入模拟。不得只检查结束时没有按住，因为一个短单击可能早已结束。

用官方原版 CPU、单人 VIDEO 和内存合成无脸帧，验证同一份源图的推理、缩略图、帧号、取帧时刻和镜像坐标。另用明确标记的构造结果覆盖五项强值、缺项及矛盾，走同一接收和显示逻辑。故意交换时间、像素或帧号，覆盖旧帧、慢刷新、关预览和丢帧。对不上时不叠标记，原帧已覆盖就放弃。合成图和构造正例分别报告，真人正例留待 T10。

### ② “全部松开”可能让正常启动被拒绝

[控制入口](../windows/Rightpad.Face.Manager/VectorSource.cs#L63)允许在就绪前操作。[清除或暂停](../windows/Rightpad.Face.Stream/StreamSession.cs#L261)把判定分界推进到当前时刻。[Ready 调用的 Fresh](../windows/Rightpad.Face.Stream/StreamSession.cs#L48)同时检查这条分界。假设工作端在 100 毫秒发出就绪，101 毫秒本地清除，102 毫秒管理端收到就绪。消息只晚了 2 毫秒，却会因早于清除而被判为 [Stale readiness](../windows/Rightpad.Face.Manager/WorkerManager.cs#L233)，继而按[协议错误](../windows/Rightpad.Face.Manager/WorkerManager.cs#L404)结束。影响是启动被中止。

**建议验收。** 就绪按运行实例、采集版、身份、能力、时间顺序和超时校验。判定分界继续拒绝旧帧。覆盖就绪前后和同一时刻的清除、暂停、改规则和停止。清除可随时用，暂停状态不能丢，真正过期、重复、错代的就绪仍拒绝，停止后的迟到消息不能复活会话。

### ③ 下巴静止区仍可触发低门槛动作

[静止区规则](T09_4_SINGLE.md#L18)要求有方向证据才承认侧移。[信号换算](../windows/Rightpad.Face.Stream/SingleFace.cs#L78)在静止区保留了左右分值。[合法规则](../windows/Rightpad.Face.Core/FacePlan.cs#L42)允许低门槛，[判定器](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L194)按释放线、触发线和[两侧大小](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L284)判断，看不到这组值已被归类为静止。

**建议复现条件。** 启用下巴左移按住，延时为零，无校准，触发 10%、释放 5%。确认后先给 0／0 的自然帧，再在正常间隔内给可见、左 12%、右 1%、位移 0 的一帧。它符合静止区，却也能满足左侧触发条件。若之前已按住，回到这组值仍高于释放线。使用“更容易触发”把默认值逐步调到 15%／0% 时，左 15%、右 1%、位移 0 也能达到触发线。默认 70%／55% 不会被以上例子触发。

**建议验收。** 保留原始观察值。可信静止只给判定器自然信号，方向确凿才允许侧移。缺失、被遮挡或矛盾的读数继续按不可用处理。覆盖左右、三种触发方式、1／0、10／5、15／0、70／55、静止区边界、回中和左右校准不对称。按住应松开，切换不能自行翻转，单击不能重发。无需限制用户可选灵敏度。

### ④ 暂停时找回本人，与换采集条件后的恢复顺序

[T07 的工作区](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L131)在切换采集条件时暂停并要求重新确认。[人工观察](../windows/Rightpad.Face.Core/ExampleSession.cs#L121)允许暂停时产生候选，[窗口](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L262)在确认前拒绝恢复，符合 [I07](T07_ACCEPTANCE.md#L164)。[单人链路](../windows/Rightpad.Face.Stream/StreamSession.cs#L187)在未确认且暂停时每帧都清掉候选。暂停后目标消失再回来，即使一直稳定也无法先确认。直接复用 T07 的恢复按钮时，双方会互相等待。现有[旧时序测试](../windows/Rightpad.Face.Stream.Tests/TargetTests.cs#L207)还明确检查暂停时不保留候选。两套流程目前分开运行。

另一个方向也要防止。[新来源需重开进程](../windows/Rightpad.Face.Manager/WorkerManager.cs#L162)，单纯创建新会话会回到首次开启的默认状态，无法表达“换采集条件后仍须暂停和确认”。关闭预览时[直接确认被拦截](../windows/Rightpad.Face.Manager/VectorSource.cs#L79)，这是有效保护。找回目标时应就地提供“显示预览”，通道损坏则提示重开独立会话，不绕开画面确认。

**建议验收。** 保留首次正常开启、稳定后自动确认的决定。暂停期间只跟踪、显示并按需要允许手动确认，不自动恢复。切设备、规格或识别框后，先清除旧贡献，只把暂停和重认要求交给新会话，旧人脸、点击、自然证据、校准候选均不继承。稳定后可依次左键确认、手动恢复。只有恢复后新采到的自然状态才使相应动作重新可用。普通丢失后按原规则重认，无须额外增加一次暂停操作。覆盖校准结束仍暂停、切换失败回原条件、预览关闭及故障重开。

### ⑤ 预览停顿后先重绘再松手，旧点击仍可能有效

[既有测试](../windows/Rightpad.Face.Preview.Tests/DisplayTests.cs#L156)覆盖按下后停 450 毫秒、先松手再重绘。这时旧画面过期，松手被拒绝。反向顺序仍有缺口。如果后台持续跟踪同一候选，界面停顿超过 [250 毫秒有效期](../windows/Rightpad.Face.Manager/Preview.cs#L67)，恢复后[先取到新图](../windows/Rightpad.Face.Preview/PreviewSurface.cs#L97)，就不会走清除旧按下的分支。[显示新图](../windows/Rightpad.Face.Manager/Preview.cs#L150)后，[松手检查](../windows/Rightpad.Face.Manager/Preview.cs#L166)只要求新画面有效且候选连续，先前的按下仍可能通过。这里涉及同一候选中途失去有效显示，已有换人、隐藏和换代检查仍然有用。

**建议验收。** 检查画面是否连续有效，在新图覆盖已失效的旧图之前清除旧按下。补测停顿后先重绘再松手、先松手再重绘、画面暂空及窗口最小化恢复。用 5 FPS 和 30 FPS 验证连续有效画面上的慢点击仍能一次成功，不给用户加点击时限。正式窗口接入时还需像 [T07](../windows/Rightpad.Face.Validation/ValidationWindow.Performance.cs#L16) 一样验证最小化和临时隐藏，[离屏组件](../windows/Rightpad.Face.Preview/PreviewSurface.cs#L68)目前只观察加载与可见状态。

### ⑥ 区分工作进程还在运行和当前动作仍值得执行

[预览测试](../windows/Rightpad.Face.Preview.Tests/Program.cs#L11)使用观测年龄 1500 毫秒、推理超时 950 毫秒。[新候选](../windows/Rightpad.Face.Stream/SingleTracking.cs#L35)另查 100 毫秒样本间隔和年龄。已确认后，[观测接收](../windows/Rightpad.Face.Stream/StreamSession.cs#L128)与[动作判定](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L156)分别检查通用年龄和相邻取帧间隔。两帧取样接近，并不保证处理时仍新鲜。

例如已确认且 100 毫秒得到自然帧，133 毫秒取到足以立即触发的抬眉，直到 700 毫秒才完成并收到结果。采集和心跳持续、没有其他故障时，相邻间隔只有 33 毫秒，结果已晚 567 毫秒，仍可能进入模拟判定。这是用测试配置推演的延迟场景，未测得本人操作有这样的延迟。

**建议验收。** 观察阶段分别测取帧至结果、取帧至绘制、连续缺样和最长停顿。无法取得曝光时刻就从取帧算起。模拟前用固定的内部时限拒绝过旧动作，不能靠旧帧更新自然资格、续目标或推迟释放。覆盖临界值两侧、只迟到一帧、持续拥堵、无新帧、已有按住和短单击。保留独立的故障计时和本地松开。不根据游戏负载自动调灵敏度，也不增加用户设置。

## 二、已有保护与证据范围

本次逐项阅读 T08 四份报告和 T09 五份专题，检查开发入口、工作进程、管理端、Stream、Core、WPF 预览、相关测试及 T07 暂停、校准、保存接口。对照原有阶段计划和后续单人、联网决定。下面的运行数字来自历史产物，本轮按文件重新计算哈希、统计日志并读取调试符号中的源文件校验值。

| 证据 | 本轮核对结果 |
|---|---|
| [T08-1](C:/rightpad-artifacts/test-results/20261215-150808-974-face-t08-1/evidence/T08-1.md)、[T08-2](C:/rightpad-artifacts/test-results/20261215-151537-661-face-t08-2/evidence/T08-2.md) | 21 份归档和 [3,223 个候选文件](C:/rightpad-artifacts/test-results/20261215-151537-661-face-t08-2/evidence/baseline-r3.json)均匹配。运行目录 3,205 个文件，另有 18 个 sounddevice 文件隔离在外。嵌入式 CPython 3.14.11 x64、MediaPipe 1.4.0、NumPy 2.5.5、OpenCV 5.1.0.95。19 个 wheel 中启用 18 个。分发前仍需单独复核声明与许可。 |
| [T08-3](C:/rightpad-artifacts/test-results/20261215-155128-434-face-t08-3/evidence/T08-3.md)、[T08-4](C:/rightpad-artifacts/test-results/20261215-160134-078-face-t08-4/evidence/T08-4.md) | 两套原版候选各 3,206 个文件均匹配。T08-3 单脸 IMAGE 有 15 次常规和 6 次故障前无脸推理。T08-4 的[对照记录](C:/rightpad-artifacts/test-results/20261215-160134-078-face-t08-4/evidence/review.json)区分原库和测试替换库。统计请求样本来自专用测试条件，不能推断所有真人会话的网络内容。 |
| [T09-1 时序](T09_1_STREAM.md)、[T09-2 进程](T09_2_MANAGER.md) | [49/49](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-tests.log)、[40/40](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log)。虚构源已覆盖多时钟、旧结果、断管、挂起、管理端退出和重开。 |
| [T09-3 模型](T09_3_MODEL.md) | [12/12](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/model-tests.log)，[3,207 个模型测试文件](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/synthetic-files.json)均匹配。12 个场景汇总得模型空结果 1,016 次，管理端接纳 1,014 次。其中一次因校验证明不符被拒绝，另一次在停止时仍在推理。[Video60](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Video60/worker.json) 为 610 张合成无脸图，去前 10 张后，[取帧至管理端的第 95 百分位](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Video60/manager.json)为 4.4831 毫秒。仅限当时的最多两脸配置，无法代表相机、真人或显示延迟。 |
| [T09-4 单人和模拟](T09_4_SINGLE.md) | [时序 95/95](C:/rightpad-artifacts/test-results/20261215-180127-026-face-t09-4-stream-r2/evidence/stream-tests.log)、[数值 23/23](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/vector-tests.log)、[管理 40/40](C:/rightpad-artifacts/test-results/20261215-180207-436-face-t09-4-manager-r2/evidence/manager-tests.log)、[人工窗 220/220](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-tests.log)。人工窗候选中的 Core 和 Validation 调试符号所列 47 份仓库文件与当前一致。原 T07 r4 体验候选、验收和跳过决定保留。 |
| [T09-5 实时预览](T09_5_PREVIEW.md) | [预览 36/36](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/preview-tests.log)、[数值 23/23](C:/rightpad-artifacts/test-results/20261215-181606-158-face-t09-5-vs/evidence/vector-tests.log)、[管理 40/40](C:/rightpad-artifacts/test-results/20261215-181632-288-face-t09-5-mg/evidence/manager-tests.log)、[时序 95/95](C:/rightpad-artifacts/test-results/20261215-181459-916-face-t09-5-stream/evidence/stream-tests.log)，本阶段合计 194 项。离屏 15 FPS 档 2.267 秒收、画各 34 帧，界面阻塞 750 毫秒时仍处理了 24 次数值结果。未覆盖可见窗口、相机或真人。 |

上述 T09 的 11 组日志通过项计数与末行相符，对应构建和测试文件清单共 184 条，逐条比对均一致，另计上表模型副本。不同阶段的重复回归不累加成独立覆盖数。T09-5 四组调试符号所列 35 份去重仓库源码、预览候选的三个 Python 脚本均匹配当前工作区。T09-3 的 `synthetic.py` 仍匹配，但当时调试符号所列 16 份仓库源码已有 9 份变化，包括管理端、协议、时序和动作判定。**不能把旧的 12/12 当作当前代码与模型组合后的回归结果。** 清单相符仅说明文件一致。

### 接入时应保留的行为

- **稳定和低负担。** 正常首次开启采用单人稳定后自动确认。失去确认目标先撤销，找回后重新确认，新采自然状态后各动作独立恢复。按本人左右，镜像只改变观看方向。无法可靠发现所有近位替换，沿用用户已接受的限制。无需录入身份、增加多人选择或要求大幅转头。
- **独立计时与退出。** [管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs#L140)先在本地停用并撤回，再异步退出。[作业对象](../windows/Rightpad.Face.Manager/LocalWorker.cs#L152)约束本次子进程。旧容器关闭约 7 秒，T09-3 六次正常关闭约 492～588 毫秒，条件不同，不能归因于单一因素。相机接入时统一管理打开和重开，旧实例回收后才开新实例。实测进程退出与设备可再次打开分别记录。
- **按键保护。** [判定与计时](../windows/Rightpad.Face.Core/FaceEvaluator.Safety.cs#L31)区分短暂遮挡和目标丢失。保留从首次必要信号缺失取帧算起默认 300 毫秒、鼠标左右键分别默认 30 秒、单击独立到期和故障优先。只撤销面部贡献。[64 条变化历史](../windows/Rightpad.Face.Stream/SingleActions.cs#L6)仅用于诊断，不拿它驱动真实输出。现有共键测试使用内存替身。
- **设置和资料。** 保留 [T07 保存成功才更新基线](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L250)、旧回执失效和校准结束仍暂停。T09 未接入本人设置。真实采集条件和人工示例分开，避免复用不兼容的校准。按已定方案使用允许正常联网的官方原版，禁用测试替换库。rightpad 不主动上传画面，不默认保存照片、视频、逐帧信号、面部轨迹或诊断包。

## 三、建议的下一轮与实机边界

1. **不接相机的专项修复。** 先用人工时钟、数值替身和离屏组件重现上面的边界，保留失败证据，按影响面复测时序、管理、数值、预览。改动共享判定或人工窗口时重跑 220 项。用新的任务标识保留证据，不替换本人体验候选。
2. **不接相机的组合验证。** 在当前代码上复核原版模型对照，新增独立的单人只观察用例。检查启动、异常、慢关闭、重新打开和缺帧。验证停止立即清空本地状态，工作端不能遗留，旧会话无权继续更新。审查默认日志和异常输出。两步可分开验收，不需要本人操作。
3. **另获明确授权后才进入 T10。** 首次仅核对 OBSBOT Tiny 3、实际规格、方向、取景、帧率、五项信号与关闭释放。找不到指定设备就提示，避免静默打开别的相机。保持本人原卧姿、呼吸机面罩与灯光，先自然观察，按舒适度分次区分自然眨眼、单眼伴随闭合、抬眼与抬眉、下巴左右及呼吸带动面罩。看不清的项明确标记待定，不要求摘面罩。全程只需鼠标左键，随时可停，小米输入受影响或本人疲劳即止。本人模拟、游戏负载、真实输出和日常部署继续分别验收。

本轮未接触手机、正式接收器、真实输出、相机或麦克风，未更改系统、网络或 Steam Input，未做 Git 操作。T10 尚未开始。

## 专项修复与验收

2026-12-15，按方案 A 处理审查项 ②～⑥。使用人工时钟、独立 Python 标准库替身、进程内模拟贡献和离屏 WPF。① 原版模型、同帧预览和只观察组合验证留待下一轮。没有修改人工体验窗、共享 Core、真实模型脚本、设置格式或日常接收器。

### 五项处理

| 项目 | 实现 | 验收要点 |
|---|---|---|
| ② 启动时全部松开 | [就绪校验](../windows/Rightpad.Face.Stream/StreamSession.cs#L48)单独检查同一实例和时间有效性。清除产生的判定分界继续拦截旧帧，不再使已经发出的就绪失效。 | 以 101 毫秒为操作时刻，分别在 100、101、102 毫秒发出就绪，交叉清除、暂停和换规则。旧版本、重复就绪、停止后的回执均拒绝。 |
| ③ 下巴静止区 | [信号换算](../windows/Rightpad.Face.Stream/SingleFace.cs#L78)只把静止区、可见性和校准检查通过的值交给判定器作为双侧零值。原始特征保留。矛盾、看不清、静止经校准后过大仍为不可用。 | 左右两侧、按住／切换／单击、触发与释放 1／0、10／5、15／0、70／55，连同回中、方向边界和先前的非对称校准一起检查。默认参数不变。 |
| ④ 暂停与重认 | [单人会话](../windows/Rightpad.Face.Stream/StreamSession.cs#L163)暂停期间可形成待确认目标，不自动确认或执行动作。需要重认时先确认再恢复。校准结束仍暂停。[新来源入口](../windows/Rightpad.Face.Manager/WorkerManager.cs#L33)支持显式传入 `requireReconfirmation: true`。 | 冷启动仍稳定后自动确认。切采集条件重开时，调用方须传入上述标记，新会话从暂停、待重认开始。旧点击、旧版本和自然证据不转入新实例。关闭预览须先显示新画面。只验证了接口及替身重开，未接真实设备切换或 T07 窗口。 |
| ⑤ 过期画面和慢点击 | [管理端](../windows/Rightpad.Face.Manager/Preview.cs#L150)接纳新画面前先检查上一张是否仍有效。[预览组件](../windows/Rightpad.Face.Preview/PreviewSurface.cs#L69)清空画面时撤销按下，处理宿主最小化和恢复，保留主动隐藏意图。 | 同一候选在有效画面连续更新时可以慢慢松手。已过期、暂空、隐藏或换人后，重绘也不能复用旧点击。单张画面从取帧起 250 毫秒失效。最小化只测状态判定和离屏隐藏恢复，未在可见桌面实际最小化窗口。 |
| ⑥ 迟到动作 | [单人观测](../windows/Rightpad.Face.Stream/StreamSession.cs#L130)同时限制相邻采样间隔和取帧至判定的年龄，沿用 `MaxSampleGap`，当前默认 100 毫秒。超过时保留顺序检查，不推进推理健康或确认目标的期限，不允许触发或积累自然证据。 | 100 毫秒及前后一个时钟刻度、567 毫秒迟到、连续拥堵、原先已有保护及单击独立到期均覆盖。迟到结果仍可否定原目标。若还是原目标，动作证据视为缺失，已按住时从首个缺失帧算保护，不能续期。100 毫秒是隔离工程参数，有待真实取帧数据复核。 |

### 复现与调整

- 修复前的[时序 95/100](C:/rightpad-artifacts/test-results/20261215-183606-224-face-t09-review-red-stream/evidence/stream-tests.log)和[预览 36/37](C:/rightpad-artifacts/test-results/20261215-183524-842-face-t09-review-red-preview/evidence/preview-tests.log)保留了六组失败，包含迟到帧取消已开始的保护、停顿后先重绘再松手。
- [第一轮时序 100/100](C:/rightpad-artifacts/test-results/20261215-183656-275-face-t09-review-stream-r1/evidence/stream-tests.log)通过。[扩展后 101/102](C:/rightpad-artifacts/test-results/20261215-184018-140-face-t09-review-stream-r2/evidence/stream-tests.log)中第三个迟到结果跨过 320 毫秒保护到期点。原测试误要求按住、切换和单击都返回已观察。按住、切换已发生清除换代，应丢弃跨代结果。改测版本是否确实变化，并逐项断言返回值和松开原因。
- [第一轮预览 36/37](C:/rightpad-artifacts/test-results/20261215-183700-794-face-t09-review-preview-r1/evidence/preview-tests.log)拦截了旧点击，但原 5 FPS 慢点击用例失败。5 FPS 两次请求至少相隔 200 毫秒，取帧至结果、绘制和测试轮询同样消耗 250 毫秒有效期。原来只核对最后一张图，不能证明中途一直连续。
- [第二轮预览 40/40](C:/rightpad-artifacts/test-results/20261215-183918-730-face-t09-review-preview-r2/evidence/preview-tests.log)分开测默认 30 FPS 和低延迟替身在 5 FPS 到图即画的慢点击。最终轮再保留常规替身 5 FPS、每隔 110 毫秒刷新四次的原场景，检查每次替换前后是否过期。实际记录为中途过期，拒绝旧点击，新点击成功。**低帧率下若处理延迟令画面失去连续性，仍可能需要重新点一次。** 没有延长画面有效期或要求使用者加快操作。

### 最终隔离回归

| 范围 | 实际结果 | 文件核对 |
|---|---|---|
| 人工时钟、单人跟踪、动作和保护 | [102/102](C:/rightpad-artifacts/test-results/20261215-184050-453-face-t09-review-stream-r3/evidence/stream-tests.log) | [8 项](C:/rightpad-artifacts/test-results/20261215-184050-453-face-t09-review-stream-r3/evidence/stream-files.json) |
| 五项虚构信号与真实独立进程 | [26/26](C:/rightpad-artifacts/test-results/20261215-183838-581-face-t09-review-vectors-r1/evidence/vector-tests.log) | [22 项](C:/rightpad-artifacts/test-results/20261215-183838-581-face-t09-review-vectors-r1/evidence/manager-files.json) |
| 预览管道与离屏组件 | [41/41](C:/rightpad-artifacts/test-results/20261215-184054-907-face-t09-review-preview-r3/evidence/preview-tests.log) | [25 项](C:/rightpad-artifacts/test-results/20261215-184054-907-face-t09-review-preview-r3/evidence/manager-files.json) |
| 进程管理与异常回收 | [40/40](C:/rightpad-artifacts/test-results/20261215-184133-154-face-t09-review-manager/evidence/manager-tests.log) | [21 项](C:/rightpad-artifacts/test-results/20261215-184133-154-face-t09-review-manager/evidence/manager-files.json) |
| 原人工验证窗 | [220/220](C:/rightpad-artifacts/test-results/20261215-184200-199-face-t09-review-wpf/evidence/face-tests.log) | [7 项](C:/rightpad-artifacts/test-results/20261215-184200-199-face-t09-review-wpf/evidence/face-candidate.json) |

合计 429/429，包含原 414 项和新增 15 项。最终各组均为零警告、零错误。逐名比对 T09-5 四组和 T09-4 窗口回归，另复核以上 83 条文件清单、调试符号所列工作区源码及工作端脚本。预览慢点击用例的条件和断言按上文拆分。原人工窗另通过[隔离候选自检](C:/rightpad-artifacts/test-results/20261215-184200-199-face-t09-review-wpf/evidence/face-app-modules.json)。只运行了新任务目录下的自动验证，保留原 T07 r4 本人体验候选及跳过决定。

- [新增时序测试](../windows/Rightpad.Face.Stream.Tests/ReviewTests.cs) · [独立进程测试](../windows/Rightpad.Face.Manager.Tests/VectorTests.cs#L85) · [显示和点击测试](../windows/Rightpad.Face.Preview.Tests/DisplayTests.cs#L122)。
- 本轮预览 30 FPS 和低延迟替身 5 FPS 下的连续有效点击分别历时 497.8、592.9 毫秒。界面停顿 750 毫秒期间仍处理 25 次数值结果，25 毫秒单击晚处理 0.278 毫秒。故意卡住预览并慢退出时，本地停止调用用时 0.016 毫秒。均为单次隔离读数。
- 使用便携 SDK 10.0.404 和 [开发入口](../tools/Invoke-Development.ps1)，各轮采用新的任务标识。沿用 [T09-5 四组命令](T09_5_PREVIEW.md#L61)及 [T09-4 的窗口构建和测试](T09_4_SINGLE.md#L67)，同一轮窗口构建和测试共用一个任务标识。未执行 TestFaceModel，未调用相机、麦克风或真实输出，未操作手机和正式接收器，未变更 Steam Input、系统或网络设置，未进行 Git 操作。
