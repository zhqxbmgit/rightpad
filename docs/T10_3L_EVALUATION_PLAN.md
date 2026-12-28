# T10-3L · 眼部模型离线筛选与后续验证建议

> **历史研究。** 当时的选型与后续建议已退出开发排期。当前以[个人双眼识别方案](T10_PERSONAL_MODEL_PLAN.md)为准。

后续记录见 [T10-3M 实测与限制](T10_3M_EYE_SCREEN.md)。下文为开始筛选前的建议。

2026-12-16 · [重新选型结论](T10_3L_MODEL_SELECTION.md)的技术附录。这里的型号、口径和停止条件供决策。**本轮没有取得新权重、安装运行库或执行推理。** T10-3M 尚未授权，范围建议限于非本人材料的离线检查。下文的本人观察、样本保留、个人训练、接入动作以及日常部署都在该范围之外。

## 候选文件

以下摘要来自发布页或发布清单。还没有本地文件可供核验。取得文件时记录不可变版本、原始网址、字节数、发布时间、许可文本及散列。源文件与本机副本分别核对，遇到更换、跳转到未确认的来源、依赖外部权重或许可不清就停下该项。禁止自动追最新版或在日常运行时临时拉取权重。

### BlinkCNN v2

- 只考虑 [blinkcnn.onnx](https://huggingface.co/fodorad/blink_detection/blob/main/blinkcnn.onnx) 及[配套元数据](https://huggingface.co/fodorad/blink_detection/blob/main/blinkcnn.onnx.json)，逐帧 ConvNeXt-Femto，标识 `blinkcnn-onnx`，opset 17。所查[模型库快照](https://huggingface.co/fodorad/blink_detection/tree/1afbaee33e9e02b9c7c912d86363ba026b9d1cf7)对应文件约 20.1 MB，页面 SHA-256 为 `6ae7083ad1883c5ab512d559764a9db14a45df441f189a32fd5269bf538a56b4`。JSON 中的 `source_sha256` 对应训练检查点 `blinkcnn.pt`，不能拿来校验 ONNX。无需取回或反序列化训练检查点。
- 按[裁剪定义](https://github.com/fodorad/BlinkLinMulT/blob/main/blinklinmult/preprocess/geometry.py)和[实时示例](https://github.com/fodorad/BlinkLinMulT/blob/main/blinklinmult/live.py#L338-L368)，用眼角间距约 2 倍的正方形，RGB 等比缩至 64×64，通道在前，float32 除以 255。ImageNet 标准化已在图内。核对 `crops` 的形状为批次 × 时间 × 3 × 64 × 64，`sequence` 为批次 × 时间 × 1，原始输出按[作者推理路径](https://github.com/fodorad/BlinkLinMulT/blob/main/blinklinmult/detector.py)只做一次 sigmoid。先验证单眼单帧，左右分别算与同帧两眼一批的分数应一致。时间维保持 1。缺一眼时不得挪动另一眼的位置。
- 元数据给出的 0.53 是作者任务的工作点。现在只保留原始分数及变化，不以它宣布眯眼或发键。区分此版本与[2023 年的序列模型论文](https://www.mdpi.com/2313-433X/9/10/196)。作者[测试表](https://github.com/fodorad/BlinkLinMulT#onnx-optimization)的 4.15 毫秒是 10 核机器、4 线程、15 帧窗口预热后的每帧摊销值。[实时流程](https://github.com/fodorad/BlinkLinMulT#real-time-pipeline)有一档评分为 10.6 毫秒。两者都不能代替本机逐帧双眼耗时。
- [模型卡](https://huggingface.co/fodorad/blink_detection)标 MIT，[项目许可](https://github.com/fodorad/BlinkLinMulT/blob/main/LICENSE)为 MIT。[封装包](https://github.com/fodorad/BlinkLinMulT/blob/main/pyproject.toml#L29)要求 Python ≥3.12 且 <3.14，带模型获取逻辑。独立验证直接读本地 ONNX，不安装该包，不为此降级当前 Python，不引入其全脸定位、头姿、训练库或服务端。

### Intel open-closed-eye-0001

- 按 [Open Model Zoo 清单](https://github.com/openvinotoolkit/open_model_zoo/blob/master/models/public/open-closed-eye-0001/model.yml)定位原始 `open_closed_eye.onnx`，清单本地名 `open-closed-eye.onnx`，46,164 字节。[校验算法](https://github.com/openvinotoolkit/open_model_zoo/blob/master/tools/model_tools/src/omz_tools/download_engine/cache.py#L101-L120)为 SHA-384，清单值 `2615bce53b55620c629db21b043057600ccc53466f053c0a8277c43577c2db21e48f330cf9b15213016d17cddb8cba27`。另算 SHA-256 供本地复核。
- 按[原模型说明](https://docs.openvino.ai/2023.3/omz_models_model_open_closed_eye_0001.html)及[验证配置](https://github.com/openvinotoolkit/open_model_zoo/blob/master/models/public/open-closed-eye-0001/accuracy-check.yml)检查 `input.1`、1 × 3 × 32 × 32、BGR、float32，每通道按 (像素 − 127) / 255 处理。不要把转换后 IR 内置的预处理重复套在原图上。核对输出 `19` 的两个值及 softmax，避免重复归一化。按[官方示例](https://github.com/openvinotoolkit/open_model_zoo/blob/master/demos/gaze_estimation_demo/cpp/include/eye_state_estimator.hpp#L27)先用约 1.8 倍眼宽的正方形和滚转校正。固定批次 1 时复用同一会话分两次计算。
- **先解决开闭顺序。** 文档依次列 open、closed。[MRL 数据说明](https://mrl.cs.vsb.cz/eyedataset.html)及[标注转换器](https://github.com/openvinotoolkit/open_model_zoo/blob/master/tools/accuracy_checker/accuracy_checker/annotation_converters/mrlEyes_2018_01.py#L62-L72)采用 0 闭、1 开，[配套示例](https://github.com/openvinotoolkit/open_model_zoo/blob/master/demos/gaze_estimation_demo/cpp/src/eye_state_estimator.cpp#L50-L72)按第二值大于第一值判断睁眼。文字列举顺序可能不代表下标。用来源和用途明确、已知开闭的多组非本人眼图检查两个输出，再在不同样本上复核。切勿凭一次结果交换标签，或把无效裁剪折算为闭眼。不能复现方向就不进入本人阶段。
- 清单指向[上游 Apache 2.0 许可](https://raw.githubusercontent.com/opencv/openvino_training_extensions/develop/LICENSE)。[Open Model Zoo](https://github.com/openvinotoolkit/open_model_zoo)处于维护状态。使用原始 ONNX 可避免依赖旧下载器及转换工具。小文件只意味着存储需求低，不能据此认定耗时或准确率合格。

### 运行环境与分发

[本机配置](NEW_CHAT_HANDOFF.md#日常接收器所在电脑)为 Windows 11、Ryzen 7 9800X3D、RTX 4080 SUPER，游戏和桌面共用显卡。[已核验的环境](C:/rightpad-artifacts/test-results/20261215-151537-661-face-t08-2/evidence/versions.json)使用嵌入式 CPython 3.14.11 x64、NumPy 2.5.5、MediaPipe 1.4.0 和 OpenCV 5.1.0.95。[现有验证](T10_2_NATURAL.md)要求原始基线和独立观察环境分别通过 3,206 和 3,207 个文件的检查。新实验须另建产物目录和清单，保留基线及其严格检查。复用包时只从核验通过的来源复制，保留音频隔离。禁止就地安装到任一现有环境。

| 选择 | 使用理由与限制 |
|---|---|
| **ONNX Runtime CPU 首选** | [PyPI 文件页](https://pypi.org/project/onnxruntime/1.32.0/#files)列出 `onnxruntime-1.32.0-cp314-cp314-win_amd64.whl`，17.1 MB，发布的 SHA-256 为 `2b08ee990d00ab2ee129c5e039f7339963335a4d76f5bd22bfb4f896ae1cec0a`。这是待核验候选。先查内含依赖、Windows DLL、常规 GIL 版本和算子，再测实际导入。按[线程说明](https://onnxruntime.ai/docs/performance/tune-performance/threading.html)从单线程、顺序执行、关闭空转等待开始，若超预算再比较两线程。只启用 CPU。 |
| OpenCV DNN 备选 | 现有包有机会复用 [ONNX 导入接口](https://github.com/opencv/opencv/blob/5.x/modules/dnn/include/opencv2/dnn/dnn.hpp)。先与同一权重的参考输出逐项比较。五维输入、动态维度、算子及数值一致性均待查。没有必要同时维护两个后端。 |
| 暂不采用 OpenVINO | [Intel 的支持说明](https://www.intel.com/content/www/us/en/support/articles/000093369/software/development-software.html)未把 AMD CPU 列为受支持目标。原始 Intel 模型可先走通用 ONNX 路径，能否加载另验。 |
| GPU 延后 | [CUDA 路径](https://onnxruntime.ai/docs/execution-providers/CUDA-ExecutionProvider.html)还涉及 CUDA、cuDNN 和驱动匹配，CPU 原图与 GPU 间有[搬运成本](https://onnxruntime.ai/docs/performance/tune-performance/iobinding.html)。[DirectML](https://onnxruntime.ai/docs/execution-providers/DirectML-ExecutionProvider.html)已转维护，新功能转向 Windows ML。只有模型有效而 CPU 确实超预算时，再单独评估与 4K 游戏并发的帧时间、显存和输入延迟。 |

分发前分别归档模型、代码、验证图和运行时的授权及第三方声明，核对再分发与修改要求，包括 [ONNX Runtime MIT](https://github.com/microsoft/onnxruntime/blob/main/LICENSE)、[OpenCV 许可](https://opencv.org/license/)和[T08 依赖记录](C:/rightpad-artifacts/test-results/20261215-150808-974-face-t08-1/evidence/T08-1.md)。代码许可不能代替权重或图片授权，能读取的研究数据也不能自动打进安装包。离线能力的目标是资源备齐后可直接本机推理，须另验证冷启动与无缓存重开。沿用[官方原版允许正常联网](T09_4_SINGLE.md#本轮决定与范围)，不设防火墙规则。官方统计可能联网，rightpad 不主动上传图像或轨迹。

## 样本方案

### T10-3M 只做非本人离线筛选

1. 通过[现有开发入口](DEVELOPMENT_ARTIFACTS.md)在独立任务目录准备经核验的资源。先查模型接口、形状、算子、文件依赖和输出范围。用色块、左右不对称的测试图、缺失与错帧检查裁剪方向、通道、批次及错误处理。这类输入只能检验接口。
2. 找到明确允许该用途、有开闭标记的非本人样本后，先用少量不同人物的清楚睁／闭配对验证方向，再换一批互不重复的人验证。优先普通彩色相机，红外结果单列。原图与缩到眼宽约 55 像素再裁剪的结果分开报。若有独立半眯标注，单列半眯与闭合的分布重叠。不得借用眼动身份库、抓取社交照片或用全黑图代替闭眼。没有合适授权就保留为未验证，继续其余可做项目，不调用本人摄像头补缺。
3. 只比较独立进程内的本机执行开销。先测单帧单眼、双眼，再让同一批输入按 60 Hz 到达。计冷启动、稳定开销、停止、失败、重开及资源回收。中断不触碰正式接收器。离线测量只决定能否进入下一阶段。
4. 交付每款的来源与授权、原始清单、失败与复测记录、预处理、方向依据、输出示例、计时和淘汰结论。不得把未执行的真人比较写成已通过。若一款也不合适，就在这里停下。

### 另行授权后，一次观察供多路比较

**优先使用一次性内存回放。** 仅当新候选已通过离线检查，且本人明确同意当轮取景和短时缓存眼区后，才考虑以下方案。不给用户增加设置，不要求练习另一眼保持全开或改变头位。

- 沿用当前 1080p60、旋转 180°、不镜像，不写摄像头参数。窗口准备好就提醒，由本人点一次开始。保留清晰的停止入口、超时、故障清理，停止后不自行重开。参考普通 3K 的时长，留出自然段和四次单眼提示，每侧两次。可平衡打乱方向，逐次清楚提示，无需记顺序。只询问一次有无偏离提示。先按平时方式做，允许另一眼自然跟眯，后续正常眨眼。
- [现有工作端](../tools/Rightpad.Face.Worker/natural.py#L307-L343)从同一帧取得已校正朝向的 RGB 和全脸结果。建议在释放图像前，只截取两块保留原分辨率的眼区及必要边距，不再打开相机。使用[现有眼角定义](../tools/Rightpad.Face.Worker/natural.py#L131-L161)，本人左 362／263，右 33／133。用非对称图检查本人左右和显示方向，不照搬演示镜像。[亮度测量小块](../tools/Rightpad.Face.Worker/natural.py#L224-L250)约为眼宽的 1.25 × 0.66 倍，不能拉伸成分类器需要的正方形。
- 保留同帧号、真实取帧时刻、左右标记、局部眼角、裁剪边界和质量掩码，以及原版判定所需的数值。按各模型的裁剪和方向要求分别取样。不能把同一张已缩小的 32×32 图放大给另一款。越界、定位跳动、遮挡和只有一眼时显式计缺失。原几何缺测但两处裁剪可靠的帧，恰是这次需要单列的比较组。
- 先结束取景，再让各款顺序读取同一份内存输入，避免几个模型同时争用 CPU 扭曲采样。比较只读其中的当前和过去，按原始帧间隔推进状态，不使用未来帧或提示答案。重放不能证明实时流畅，也不能比较全脸定位器。内存回放如需跨进程，先验证对象访问范围、限额、异常清理和终止顺序。
- 两块 128×128 RGB、60 帧/秒、50 秒约占 281 MiB，实际随眼宽和边距变化。提前限制缓存，记录漏帧和截断。停止或取消时立即终止并丢弃缓存，正常比较结束后也释放。内存方案不主动写图，不能承诺系统分页或异常转储永无痕迹。若不同意缓存，可另议只在本机实时比较一款并汇总，放弃后续重放能力。

**持久留样另作决定。** 眼区可能含眉毛、面罩边缘和可识别的个人细节。默认不保存眼图、全脸、可回放的逐帧数值或身份模板。若本人希望以后换模型时免做动作，另行说明用途、内容、位置、保留期限和删除方式，经同意后只在本地独立、限本人访问、排除同步与常规打包的目录存最少眼区及复现信息。不得混入仓库、普通证据、安装包或上传。保存图片、保存逐帧数值、训练个人模型分别取得同意。只留分数可改判断规则，无法用新模型再读原图。留眼图也无法复核全脸定位。旧报告与历史证据继续保留。

## 评价与淘汰标准

### 先检验测量，再检验动作

| 比较 | 要回答的问题 |
|---|---|
| 3K 原规则完整重放 | 保留原版 Original、Gap、SquintAssist 和等价的 Standard70 路径。原参考不足要计为无法开始，单独报告完成率。禁止调整旧阈值去追新样本。 |
| 逐帧同源比较 | 同时列出旧眼睑间距、闭眼、眯眼及各候选逐眼分数。比较自然放松、主动侧、伴随眼、自然双眨、眼睑点交叉和恢复。特别报告几何缺测时新模型有读数的比例和方向是否可靠。有数值本身不算成功。 |
| 相同条件下的动作比较 | 另开研究用对照，只让统一的有效性、方向、连续时间和放松规则读取各自按预先确定方式换算的测量。再比较各候选单独使用及与旧读数合用的增益。参考失败不能抹掉原始分数，也不能据此放行产品。禁止将旧的几何参考成功作为所有新读数的前提。 |
| 控制干扰 | 同一时刻、同一眼角来源。列出眼角不稳、两眼都缺失、眼角可用但间距缺失三类。前两类若占主要部分，优先查定位。两眼均迅速饱和、无法分出跟眯时，改查眼睑轮廓。若原始分数能分开而规则漏判，再查分段和恢复。 |

提示只表示大致时间和目标侧。本人确认的动作次数与可确认的动作起点分开记录。提前划定评价窗口和配对规则，一次提示至多匹配一次同向候选。提前报错侧、重复触发、漏判、时刻不明和独立自然段误报分开列出，不挑最好的一帧或用后续自然眨眼补命中。若难以判明，列出确定值和可能范围。视线移动特别是向下看可能改变眼睑读数，[相关研究](https://link.springer.com/article/10.3758/s13428-026-02984-4)支持把视线变化作为干扰项，不可直接迁移其设备的阈值。

### 预先拟定的工程筛选线

这些是项目建议，尚未实测或批准为产品参数。目的在于尽早淘汰不合适的路线，避免反复请本人配合。

| 项目 | 进入下一步的建议条件 | 不通过时 |
|---|---|---|
| 离线正确性 | 版本、授权、预处理和输出方向可追溯。单眼与双眼批次对应，交换输入只交换相应输出。无效或迟到样本不会形成候选。已知开闭的独立彩色配对中，至少 9/10 对闭眼分数高于睁眼，同时给出人数和原始分布。 | 材料不足标为未定。方向不稳、严重饱和或依赖不合适就暂停该款。这个小样本门槛只排除明显问题。 |
| 离线开销 | 从单线程开始，每档预热后同批输入重复 3 次。双眼裁剪、换算与推理合计 P95 先以 ≤5 毫秒为优先，5～10 毫秒为待查。支持失败退出、快速停止、重开，无持续积压。 | 优先查批次与拷贝，给一次有依据的对照。持续 >10 毫秒或挤占输入时放弃该实时配置。若确有测量收益可保留离线研究。 |
| 首次本人比较 | 左右两侧均有可确认的正确候选。四次中至少三次正确，优于同场原版，未见错侧、重复及独立自然段误报。原版未能建立参考时单列原因，缺少共同可判样本就不宣称胜出。 | 不把一次四次提示当作准确率验收。发现严重误判，先停在已有材料上查原因。无增益就结束该路线，优先推进其他已确认动作。 |
| 后续独立复核 | 分场次分别报告左、右正确次数、漏判、错侧、重复、无法开始、误触次数/自然小时、自然双眨误判数/总数、候选和放松延迟。困难样本不剔除，另报可见期间的结果。 | 先看误触和错侧，再看漏判、延迟及个人舒适度。误判增多不换取表面命中。无充分依据时只保留观察。 |

[3K r4 日志](C:/rightpad-artifacts/test-results/20261216-133342-606-face-t10-3k-r4/evidence/eyeparallel-view.log)记录一次约 50 秒的历史基线。采集 59.98 FPS，新鲜结果 59.42 次/秒，眼宽中位数左 55.1、右 57.4 像素。全脸推理中位 4.6、P95 为 5.2 毫秒，从取帧至结果中位 21.9、P95 为 32.8 毫秒。最长新鲜结果间隔 83.4 毫秒，已有超过 50 毫秒的间隔。60 Hz 对应约 16.7 毫秒一帧，处理和传输可以重叠，不能从这几个数直接减出可用时间。

将来只给胜出的一款做实时验证。与同台同期基线比较，暂以新鲜结果 ≥55 次/秒、年龄 P95 增量 ≤8 毫秒且无持续积压为观察目标。分别记录中位、P95、P99、最大值和超过连续性限度的次数。分拆取帧、等待、全脸、裁剪、双眼、收件、首次判定和可靠放松。当前工作端的 `began`、`ended` 只包住全脸推理，不得据此漏计新增耗时。动作时间按取帧算，提示到动作的个人反应时间单列。记录 CPU、内存及停止后资源，另验游戏负载与小米鼠标手感。体验受影响即停止候选，保持日常接收器与 Steam Input 原状。

一次自然段零误报只能说明当次没看到。若粗略假定误报独立且速率固定，观察 T 小时零误报的单侧 95% 速率上界约为 3/T 次每小时，见 [NIST 零次事件公式](https://www.itl.nist.gov/div898/handbook/apr/section4/apr451.htm)。真实疲劳和光线变化可能破坏此假设。长期证据可在本人愿意的无输出观察中逐步积累，无需专门连续配合数小时。

### 现有输入边界

本研究只到无输出的候选。后续即使模型胜出，也须另行审查[单人确认和五项动作](T09_4_SINGLE.md)、[时序](T09_1_STREAM.md)及[按键与释放](FACE_ACTIONS.md)。保留单人模式、已确认目标连续性、本人左右、两眼成对检查和禁用侧仍参与分类。新测量版本不得套用旧校准，不能静默修改设置。眼部观察等待与用户触发延时仍并行。

缺失、过期和不连续都不能伪装成闭眼或放松。不得续接已断开的证据，也不能用缓存补发。按原契约处理暂时遮挡、有效放松、切换锁定、单击到期、丢失目标和故障。退出及撤销面部贡献不等待模型退出，保留其他来源仍持有的键。任何接入先用模拟贡献验证，不触碰正式输入。

## 个人模型

只有在逐眼读数能够分离主眼与伴随眼，而固定规则跨场次仍不稳定时，才考虑个人化。先取本人舒适的读数范围做固定换算，再决定是否值得训练。没有可分信息时，增加模型复杂度也不会凭空产生证据。

1. 冻结视觉模型，优先用正则化逻辑回归等小分类器。特征限于当前与过去几十至上百毫秒内的两眼分数、变化速度、差值、先后、几何可用性及恢复。区分左、右和无动作，保留低把握时暂不判断。禁止读提示、固定顺序、未来帧或绝对场次时间。使用本人数据训练须另经同意。
2. 第一次四个动作只检查有无差异，不训练。若值得继续，建议从分散在至少三个场次的每侧约 10～20 次明确动作与更多自然变化估算成本。这是探索规模，不能保证泛化。尽量利用本人同意保留的既有记录，按舒适度分次积累。保留跟眯、自然双眨、视线变化和遮挡。用整段标注，不把整段每一帧都强标成闭眼。
3. 按整段和日期分组，整场留出。参考 [GroupKFold](https://scikit-learn.org/stable/modules/cross_validation.html#cross-validation-iterators-for-grouped-data)。同一次眨眼的相邻帧、左右眼、重叠窗口和增强副本不能跨训练与验证。只用训练场次估计标准化和阈值，最后留一场不用来调参。若场次不足只报告探索结果。
4. 个人模型应可关闭、可回退，换摄像头取景或测量版本要检查适用性，不静默学习。没有稳定增益就保留较简单方案。只有轮廓明显丢失且已有专门标注意愿时，再评估眼睑分割或微调成本。避免把长期标注工作转给本人。
