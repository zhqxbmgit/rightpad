# T10-3L · 面部辅助输入模型重新选型

后续已完成 [T10-3M 隔离离线筛选](T10_3M_EYE_SCREEN.md)。以下保留研究阶段的结论。

2026-12-16 · 研究结论，未实施。本人选择重新选型，暂停 3K 后提出的原判定规则优化。最新真人版本仍为 [T10-3K r4](T10_3K_RIGHT_PARALLEL.md#第二次本人观察)。

**建议保留 MediaPipe 做全脸定位和其他表情的基线，给双眼增加一条直接看原图的对照。先离线筛选两个模型，只把通过筛选的方案带到一次共同观察中。** 首选研究 BlinkCNN v2 的逐眼输出，用 Intel 的小模型作低成本对照。未来正式运行优先只留一个有增益的眼部模型。现在没有证据支持整套换掉、训练大模型或要求本人改变动作。

[候选文件与运行环境](T10_3L_EVALUATION_PLAN.md#候选文件) · [一次采集与回放设计](T10_3L_EVALUATION_PLAN.md#样本方案) · [评价与淘汰标准](T10_3L_EVALUATION_PLAN.md#评价与淘汰标准)

## 为什么停下调参

### 输出有共同来源

本机 [工作端](../tools/Rightpad.Face.Worker/natural.py#L91)固定的模型 SHA-256 与 [LiteRT 公布的任务包](https://huggingface.co/litert-community/MediaPipe-FaceLandmarker)相符。按[上游计算流程](https://github.com/google-ai-edge/mediapipe/blob/master/mediapipe/tasks/cc/vision/face_landmarker/face_blendshapes_graph.cc#L295-L314)，模型从 478 个点中取 146 个点的二维坐标，再计算包括闭眼、眯眼在内的 52 个表情系数。[我们的眼睑间距](../tools/Rightpad.Face.Worker/natural.py#L131-L161)也从同一张脸的关键点计算。三种读数互有补充，却可能一起受眼睑定位误差影响。3K 四种右眼判断策略共用这些输入，无法回答换一种视觉测量是否有用。

有脸、眼角可定位、眼睑可测、能判断主动意图，是四个不同结果。眼睛闭深时上下眼睑点的投影可能交叉。[现行测量](../windows/Rightpad.Face.EyeStudy/Aperture.cs#L11-L36)保留负值原因，排除不可用点。两点不足或不一致时没有可靠间距。此时原图可能仍有信息。不能把负数直接当作完全闭合，不能把缺失当作松开。

### 本人数据能说明什么

| 已核对的证据 | 对选型的含义 |
|---|---|
| [3B 分辨率](T10_3B_COMPARE.md)、[3B-2 帧率](T10_3B2_RATES.md)、[3G 变焦对照](T10_3G_EYE_PARALLEL.md) | 原链路 1080p60 和 120 档分别得到 58.89、55.04 个结果/秒。3E 到 3G 眼宽中位数明显增加，双眼完整间距比例约 87.6% 和 87.7%。条件不同，无法据此单独归因。先保持当前取景、1080p60、旋转 180°、不镜像。 |
| [3C](T10_3C_EYE_MOTION.md) 和 [3E](T10_3E_EYE_JOINT.md)、[3H](T10_3H_EYE_PREPARATION.md#本人观察结果) | 右眼主动早段有可用差异，自然段也有短暂偏侧。3H 六段变化在闭眼分数和最高时，六段右眼均缺间距。应专门比较深闭、另一眼跟眯时的单眼图像输出。 |
| [3I](T10_3I_BLINK_REFERENCE.md#本人同帧观察结果)、[3K 首次](T10_3K_RIGHT_PARALLEL.md#首次本人观察)和[第二次](T10_3K_RIGHT_PARALLEL.md#第二次本人观察) | 同一套自然参考规则，两档合格次数依次为 7 和 7、1 和 6、10 和 10，含一次提前结束。3I 两次左眼判出，两次右眼未判。3K r4 四种右眼方案均只判出右二。参考建立失败需单列，不能从分母悄悄删去。 |
| [3J 同开头反例](T10_3J_RIGHT_STUDY.md#反例和取舍) | 延迟双眼闭合且右眼缺测的 1620 条合成变体中，联合早判、中断后核对分别误报 991、495 条。只代表构造的压力场景。若在某时刻以前可见信息相同，任何只看过去的算法都无法提前保证区分未来意图。 |

[3K r4 现场原始记录](C:/rightpad-artifacts/test-results/20261216-133342-606-face-t10-3k-r4/evidence/eyeparallel-view.log)还有两个容易被忽略的发现。

- 两次右眼在缺测前最后一个可测帧，主眼与伴随眼的收窄差为 42.8、43.3 个百分点。缺测后左眼达到 75 的时间却相差很大，分别是 33、150 毫秒。两段的前 40 毫秒平均闭眼分差仍有 19.2、18.0。应该检验新模型能否稳定保留两眼差异。最后一帧由缺测发生的时刻决定，不能拿这两个数当作已验证的个人阈值。
- 16 段摘要中，只有右一第一段、右二第二段记录到右向累计证据，分别 3 帧和 6 帧。原规则只报出后一段。左一也被两种纯几何对照判出，加入闭眼分数保护后被拦下。左二在很早的一段变化后没有及时重新确认放松，后续左侧收窄较强时仍被阻断。这些都需要公平的原规则对照。只替换模型不会自动修好分段。

### 选择依据

本人长期卧床、佩戴口鼻面罩，头部活动范围小，视线随屏幕内容移动，另一眼自然跟眯。目标是舒适地独立使用左眼和右眼，允许普通眨眼，避免自然变化发键。保持现有左眼 A、右眼 B、双眉 I、下巴向左 J 和向右 K、按住／切换／单击及[释放契约](FACE_ACTIONS.md)。眯眼只是观察信号。不给用户新增模型、帧数、裁剪和校准算法设置。

## 成熟产品能借鉴什么

| 来源 | 查到的公开做法 | 适用边界 |
|---|---|---|
| Google Project Gameface | [官方介绍](https://blog.google/innovation-and-ai/products/google-project-gameface/)使用 MediaPipe，允许调动作幅度。[Windows 映射](https://github.com/google/project-gameface/blob/main/Windows/README.md)按动作设阈值和触发方式。[可选动作表](https://github.com/google/project-gameface/blob/main/Windows/src/shape_list.py#L82-L97)及 [Android 枚举](https://github.com/google/project-gameface/blob/main/Android/app/src/main/java/com/google/projectgameface/BlendshapeEventTriggerConfig.java#L96-L120)列了嘴和眉部动作。 | 底层特征表有左右闭眼，所查两处可选动作表没列单眼闭合。不能据此推断其已解决跟眯。[仓库](https://github.com/google/project-gameface)在 2025-09-05 归档。借鉴简单调节，避免绑定旧工程。 |
| playAbility | [官方帮助](https://help.playability.gg/en/article/use-face-gestures-as-controls-1oua6g4/)有眼部分类、可区分的左右动作、灵敏度、反向阈值和检测延时。[Face Tester](https://help.playability.gg/en/article/find-reliable-face-gestures-with-face-tester-1geknm/)对照自然与主动读数。[FAQ](https://www.playability.gg/faq/)含眨眼映射。 | 在这些公开资料中未查到具体权重、双眼互相排除的算法或适用于本人的误触数据。借鉴动作测试反馈，不能假定它在用某款模型。 |
| ChromeOS Face Control | [产品说明](https://support.google.com/chromebook/answer/15824371?hl=en)把左右眯眼与双眼眨眼分开。[Chromium 源码](https://github.com/chromium/chromium/blob/main/chrome/browser/resources/chromeos/accessibility/accessibility_common/facegaze/gesture_detector.ts#L113-L144)给单侧眯眼设置另一眼的排除信号，另见[实际比较](https://github.com/chromium/chromium/blob/main/chrome/browser/resources/chromeos/accessibility/accessibility_common/facegaze/gesture_detector.ts#L210-L228)。 | 对侧闭眼或眯眼分数超过 0.5 就排除该眯眼。3K 两个右眼样例最后可测帧的左眼眯眼分数换算为 0.507、0.497，恰在两边。这仅说明固定排除线敏感，不能断言 ChromeOS 对整次动作会怎样判断。 |
| Android Camera Switches | [官方说明](https://support.google.com/accessibility/android/answer/11150722?hl=en)允许分别调动作幅度和持续时间。 | 保留 rightpad 已有的灵敏度、触发延时和调试反馈。内部判断等待不应悄悄叠加用户设置的延时。 |

## 模型优先级

### 第一批只评估两款

| 候选 | 真正增加的信息 | 局限与决定 |
|---|---|---|
| **BlinkCNN v2**，文件 `blinkcnn.onnx` | 单眼 RGB 图像，每帧独立给一个闭合分数。支持单帧，也可把同帧左右眼组成批次。[作者模型卡](https://huggingface.co/fodorad/blink_detection)与[数据组织](https://github.com/fodorad/BlinkLinMulT/blob/main/docs/data.md)明确区分每眼状态与整段眨眼。 | **主要研究候选**。训练资料包含室内摄像头场景，仍需查低分辨率、遮挡和视角。它给的是状态分数，0.55 不能解释成眼睑合上 55%。独立检验半眯、深闭是否饱和成一样的数。 |
| **open-closed-eye-0001**，原始 ONNX | 单眼 32×32，模型很小，适合检验低计算量方案是否已足够。[官方说明](https://docs.openvino.ai/2023.3/omz_models_model_open_closed_eye_0001.html)报 95.84%，按每十张取一张测试。 | **轻量对照**。[MRL 原始资料](https://mrl.cs.vsb.cz/eyedataset.html)为 37 人的红外眼图，只有开与闭两类。未证明跨人、普通彩色视频、伴随眯眼或主动意图能力。另有输出顺序疑点，先做[方向核验](T10_3L_EVALUATION_PLAN.md#候选文件)。 |

两个公开数字不能直接比较。[BlinkCNN 作者的对照](https://github.com/fodorad/BlinkLinMulT#model-comparison)在 RN30 的 35 段留出录像上报告平均精度 AP 为 0.7893，旧时序模型 BlinkLinMulT 为 0.3815。AP 反映在不同阈值下把闭眼帧排在前面的能力，不能换算成每次主动动作的成功率。作者也说明预处理、训练数据和评测条件有利于新版。Intel 的 95.84% 来自另一套数据和指标。优先研究 BlinkCNN 的理由是彩色逐眼输入、无需等待未来帧，以及可独立核验的部署文件。

两者都从同帧原图独立读眼，但眼角定位仍可一起出错。**本次没有找到已经在类似床头彩色画面上证实能直接输出可靠半眯程度和左右主动意图、同时适合本机分发的现成模型。** 对每个模型分别记录两个眼睛的原始分数和可用性。无法区分就淘汰，不能把二分类置信度包装成精确的连续开度。

### 备选与暂缓项

| 路线 | 研究结论 |
|---|---|
| 专用轮廓与关键点 | [MediaPipe Iris 独立子图](https://github.com/google-ai-edge/mediapipe/blob/master/mediapipe/modules/iris_landmark/iris_landmark_cpu.pbtxt)对 64×64 眼区产生 71 个轮廓点及 5 个虹膜点。[GazeML ELG](https://github.com/swook/GazeML)提供眼区地标和预训练路径，[代码许可 MIT](https://github.com/swook/GazeML/blob/master/LICENSE)。若两款分类器在跟眯时都饱和，再研究轮廓宽度、可见开口面积和沿眼轴的多处高度。单独核实权重许可、遮挡及闭眼时会否臆测不可见点。 |
| 像素分割 | [RITnet](https://github.com/AayushKrChaudhary/RITnet)针对 [OpenEDS](https://arxiv.org/abs/1905.03702)头显、近眼相机、受控照明的瞳孔／虹膜／巩膜分割。未确认可随项目分发的权重许可。[EllSeg](https://github.com/RSKothari/EllSeg)侧重瞳孔与虹膜椭圆，[代码 MIT](https://github.com/RSKothari/EllSeg/blob/master/License.md)。拟合被遮住的虹膜与测量真实可见开口目的不同。画面条件也相距较大。 |
| 眼睑个性化标注 | [Pylids](https://github.com/piecesofmindlab/pylids)支持瞳孔、眼睑和选帧微调，依赖 DeepLabCut，面向 Pupil Labs 工作流，[代码 GPLv3](https://github.com/piecesofmindlab/pylids/blob/main/LICENSE)。仅在轮廓方案确有收益时考虑独立研究，标注与环境成本高。 |
| 其他开闭及序列模型 | [RT-BENE](https://github.com/Tobias-Fischer/rt_gene)代码为 CC BY-NC-SA 4.0，[论文](https://openaccess.thecvf.com/content_ICCVW_2019/papers/GAZE/Cortacero_RT-BENE_A_Dataset_and_Baselines_for_Real-Time_Blink_Estimation_in_ICCVW_2019_paper.pdf)的双眼融合结果不直接提供本项目所需的两个独立方向。[BlinkLinMulT 的早期时序模型](https://github.com/fodorad/BlinkLinMulT#real-time-pipeline)需要窗口，作者演示中的一种读数滞后约 233 毫秒。先用逐帧版，只有因果时序方案显著减少误触时才复议。 |
| 整体换脸部模型 | [OpenSeeFace](https://github.com/emilianavt/OpenSeeFace)声明代码和模型为 BSD-2-Clause，支持 ONNX，适合作为定位失败时的后备。但[眼部特征计算](https://github.com/emilianavt/OpenSeeFace/blob/master/tracker.py#L260-L271)和[闭眼赋值](https://github.com/emilianavt/OpenSeeFace/blob/master/tracker.py#L478-L485)仍依赖几何，不能保证解决本问题。[OpenFace 2](https://github.com/TadasBaltrusaitis/OpenFace/blob/master/Copyright.txt)和 [OpenFace 3](https://github.com/CMU-MultiComp-Lab/OpenFace-3.0/blob/main/LICENSE)均有研究用途条款，暂不纳入日常软件。 |
| 个人模型 | 只有独立眼部数据含有稳定差异、简单规则仍频繁漏判时，才以小样本个性化分类为下一步。先冻结特征提取器，保留按动作前后连续变化判别的能力。[训练及验证设计](T10_3L_EVALUATION_PLAN.md#个人模型)。 |

## 下一步决定

推荐 **T10-3M 两款眼部模型的隔离离线筛选**。先核验来源、许可、输出方向和本机开销，再决定是否值得本人参与。旧日志没有眼图，现阶段无法重放新模型，也不能比较其真人准确率。若只剩一款可行，保留原版基线和这一款。若两款都未过关，直接报告原因，不安排无效体验。

本轮只查阅项目资料、已有日志、公开说明、模型元数据和源码，更新研究文档及索引。未下载模型或依赖、未编写或运行识别程序、未测试或采集，未变更设备、网络、正式输入或 Steam Input，未进行 Git 操作。选型建议和验证标准均待实施，未改变产品行为或既有授权。
