# 历史资料与证据索引

[现行文档](README.md) · [最新交接](NEW_CHAT_HANDOFF.md) · [完整交接原文](NEW_CHAT_HANDOFF.md#完整历史记录) · [旧交接入口](NEW_CHAT_HANDOFF_HISTORY_20261204.md)

历史文件保留原路径。下列月日均属 2026 年，同日多轮实验的先后及失败原因以原报告为准。旧报告中的“当前”、命令、键位、PID 和授权只对应当时。外部证据链接可能依赖原电脑、归档包或开发产物目录。

## 近期交付从哪里查

| 主题 | 入口 |
|---|---|
| 双机、MOVE、左右菜单、驾驶、攀爬、摇杆方向绑定 | [交接首页时间线](NEW_CHAT_HANDOFF.md#开发历史) · [双机历史](NEW_CHAT_HANDOFF.md#历史记录-24-统一接收器与新版左手方案) |
| 界面、双机状态、9 至 12 月的版本记录 | [版本与现场快照](NEW_CHAT_HANDOFF.md#8-当前正式版本与现场快照) · [日常恢复验收](NEW_CHAT_HANDOFF.md#2026-11-28-日常接收器自动恢复) |
| 完整项目备份和旧证据 | [备份入口](NEW_CHAT_HANDOFF.md#82-git-与项目备份) · [旧归档记录](NEW_CHAT_HANDOFF.md#10-开发产物外置与历史归档已经完成不重新清理) |

## 面部识别历史记录

以下为早期研究和验证资料。旧报告里的下一步、试验参数和单次授权只适用于当时。双眼开发统一按[现行方案](T10_PERSONAL_MODEL_PLAN.md)执行。

[面部输入逐次交接](NEW_CHAT_HANDOFF.md#面部输入历次交接)保留原有证据、失败与复测。五份过期的弱光和帧属性短交接已并入对应完整研究。下列历史入口不安排重复测试。

### 双眼示范和版本演进

| 阶段 | 实现及证据 |
|---|---|
| 最初的构造与示范 | [阶段 1、2](T10_BINOCULAR_SYNTHETIC.md) · [阶段 3 示范配对](T10_GUIDED_DEMONSTRATION.md) · [两场内存训练](T10_PERSONAL_FIT.md) |
| 单帧个人模型旧 B | [原库](T10_PERSONAL_LIBRARY.md) · [三版比较与保存](T10_PERSONAL_COMPARE.md) · [自动选图和重载对照](T10_PERSONAL_AUTOFIT.md) |
| 游戏、持续运行与动作 | [旧 B 负载验证](T10_LOAD_STUDY.md) · [双眼动作和恢复对照](T10_EYE_ACTIONS.md) |
| TCN | [首次 r4 内存试灯](T10_TEMPORAL.md#首次完成个人训练和试灯) · [另一次训练和确认保存](T10_TCN_LIBRARY.md) · [现有资料及换机限制](T10_PERSONAL_DATA.md#现在能恢复什么) |

### Tail 2S 亮灯与成像

| 当时的任务 | 记录 | 细节和证据 |
|---|---|---|
| 弱光与测量反例 | [暗带与 C](T10_LIGHT_STUDY.md) · [连续测量 F](T10_LIGHT_STUDY_NEXT.md) | [多帧方向与停止](T10_MOTION_STUDY_NEXT.md) · [分侧可靠性](T10_EYE_RELIABILITY_STUDY.md) |
| 曝光和帧属性 | [帧属性读取与缺失](T10_FRAME_METADATA_STUDY.md) | [自动曝光分段检查](T10_EXPOSURE_CHECK.md) · [两档构造对照](T10_EXPOSURE_PAIR.md) |
| 单眼亮灯的本人反馈 | [防闪修复和眼睑间距版](T10_JOINT_WATCH.md#左右眼漏亮与眼睑间距候选) | [三排同场对照](T10_TAIL_2S_FRAMING.md#历史算法与第五版同场对照) |
| 方向、眨眼、回睁和连续动作 | [双眼动态对照](T10_DYNAMICS_STUDY.md) | [动作阶段](T10_PHASE_STUDY.md) · [一帧确认](T10_CONFIRM_STUDY.md) |
| 双眼成像和曝光 | [同帧诊断](T10_JOINT_STUDY.md) · [夜间三档](T10_NIGHT_WATCH.md) | [两档曝光对照记录](T10_PAIR_WATCH.md) |
| Tail 2S 曝光与 4K 三档对照 | [独立演示](T10_EXPOSURE_STUDY.md#如何查看) | [三档判读](T10_EXPOSURE_STUDY.md#三档判读) · [离线验证](T10_EXPOSURE_STUDY.md#隔离验证) |
| P3 当前设置单次成像检查 | [P3v 取景及边界](T10_IMAGING_P3V.md) | [本人反馈与停止保护](T10_IMAGING_P3V.md#本人观察及停止保护) |
| P3 双眼成像诊断 | [夜间曝光与离线演示](T10_IMAGING_P3U.md) | [成像测量和分组](T10_IMAGING_P3U.md#同帧判读和分组) · [隔离验证](T10_IMAGING_P3U.md#验证与限制) |
| Tail 2S 4K 分析与左右眼亮灯 | [取景与历次观察](T10_TAIL_2S_FRAMING.md) | [第四版同场对照](T10_TAIL_2S_FRAMING.md#首次眼部运动与第四版同场对照) · [第五版反馈](T10_TAIL_2S_FRAMING.md#第五版首次自由亮灯体验) |

### 个人数字研究

| 当时的任务 | 记录 | 细节和证据 |
|---|---|---|
| P3 右眼信号单次观察 | [真实入口与退出保护](T10_PERSONAL_RIGHT_P3T.md#入口与退出保护) | [隔离验证](T10_PERSONAL_RIGHT_P3T.md#隔离验证) · [运行与边界](T10_PERSONAL_RIGHT_P3T.md#单次运行与边界) |
| P3 右眼实时观察准备 | [判法、提示与界面](T10_PERSONAL_RIGHT_P3S.md) | [隔离范围](T10_PERSONAL_RIGHT_P3S.md#隔离范围) · [构造验证与限制](T10_PERSONAL_RIGHT_P3S.md#验证和结论) · [左眼新依据研究](T10_P3S_LEFT_MECHANISM.md) |
| P3 左右眼分别判向 | [两侧证据与短确认](T10_PERSONAL_SIDES_P3R.md) | [比较与停止条件](T10_PERSONAL_SIDES_P3R.md#比较与停止条件) · [隔离验证与保护](T10_PERSONAL_SIDES_P3R.md#隔离验证与保护) · [结论与边界](T10_PERSONAL_SIDES_P3R.md#结论与边界) |
| P3 单眼离线候选 | [五种判法与原三路对照](T10_PERSONAL_CANDIDATES_P3Q.md) | [比较口径](T10_PERSONAL_CANDIDATES_P3Q.md#比较口径) · [验证与资料保护](T10_PERSONAL_CANDIDATES_P3Q.md#验证与资料保护) · [本轮结论](T10_PERSONAL_CANDIDATES_P3Q.md#本轮结论) |
| P3 三场整段对照 | [离线比较方法](T10_PERSONAL_WHOLE_P3P.md) | [范围和保护](T10_PERSONAL_WHOLE_P3P.md#范围和保护) · [验证与收尾](T10_PERSONAL_WHOLE_P3P.md#验证与收尾) |
| P3 自适应个人动作观察 | [提示时机与恢复等待](T10_PERSONAL_ADAPTIVE_P3O.md#使用流程) | [资料与回放](T10_PERSONAL_ADAPTIVE_P3O.md#资料与回放) · [本人观察](T10_PERSONAL_ADAPTIVE_P3O.md#本人观察) · [隔离验证](T10_PERSONAL_ADAPTIVE_P3O.md#隔离验证) |
| P3 个人动作分段 | [离线配对对照](T10_PERSONAL_SEGMENT_REVIEW_P3N.md) | [分段方法](T10_PERSONAL_SEGMENT_REVIEW_P3N.md#方法) · [验证与结果](T10_PERSONAL_SEGMENT_REVIEW_P3N.md#验证与结果) |
| P3 个人离线曲线 | [本机查看与资料保护](T10_PERSONAL_CURVES_P3M.md#使用与资料保护) | [核对方法](T10_PERSONAL_CURVES_P3M.md#核对方法) · [结论与待办](T10_PERSONAL_CURVES_P3M.md#结论与待办) · [隔离验证](T10_PERSONAL_CURVES_P3M.md#隔离验证) |
| P3 分段个人观察 | [分段与资料保护](T10_PERSONAL_SEGMENTS_P3K.md#分段规则) | [开场检查](T10_PERSONAL_SEGMENTS_P3K.md#p3l-开场检查) · [本人观察](T10_PERSONAL_SEGMENTS_P3K.md#本人观察) · [隔离验证](T10_PERSONAL_SEGMENTS_P3K.md#隔离验证) |
| P3 眼周跟踪真人对照 | [检查流程](T10_PERSONAL_TRACKING_P3J.md) | [漏检与独立定位的统计口径](T10_PERSONAL_TRACKING_P3J.md#统计口径) |
| P3 独立 4K 眼周跟踪 | [原理和边界](T10_PERSONAL_TRACKING_P3I.md) | [构造结果与 CPU 开销](T10_PERSONAL_TRACKING_P3I.md#隔离验证) |
| P3 定位恢复检查 | [15 秒专门诊断](T10_PERSONAL_LOCATION_P3H.md) | [实测、限制和建议](T10_PERSONAL_LOCATION_P3H.md#本次结果) |
| P3 个人观察与定位恢复 | [采集、标记与离线回放](T10_PERSONAL_SAMPLE_P3G.md) | [第四次观察、本人反馈和限制](T10_PERSONAL_SAMPLE_P3G.md#本人观察) |
| P3 联合测量是否可用 | [20 秒自然观看](T10_PERSONAL_CHECK_P3F.md) | [分项覆盖与限制](T10_PERSONAL_CHECK_P3F.md#实测结果) |
| P3 真机预览情况 | [Tail 2S 取景与释放](T10_PERSONAL_PREVIEW_P3E.md) | [本次实测](T10_PERSONAL_PREVIEW_P3E.md#本次实测) |
| P3 是否加载过官方模型 | [本机模型通信与退出](T10_PERSONAL_WORKER_P3D.md) | [无设备验证](T10_PERSONAL_WORKER_P3D.md#验证和证据) |
| P3 如何接入 Tail 2S | [接口与边界](T10_PERSONAL_TAIL_P3C.md) | [构造验证](T10_PERSONAL_TAIL_P3C.md#验证和证据) |
| P3 独立观察窗口怎样操作 | [窗口与十张离屏图](T10_PERSONAL_WINDOW_P3B.md) | [本机资料隔离](T10_PERSONAL_WINDOW_P3B.md#本机资料隔离) |
| P3 如何确认动作、保留或删除构造样本 | [假来源管理验证](T10_PERSONAL_MANAGEMENT_P3A.md) | [配对规则](T10_PERSONAL_MANAGEMENT_P3A.md#配对如何避免错误标记) |
| P2 参考变化怎样影响右闭和眨眼 | [同场对照与限制](T10_PERSONAL_REFERENCE_P2.md) | [保护与恢复](T10_PERSONAL_REFERENCE_P2.md#试验设计与保护) |
| P1 如何重放同一份数字、定位三路分歧 | [离线回放与结果](T10_PERSONAL_REPLAY_P1.md) | [样本与验证边界](T10_PERSONAL_REPLAY_P1.md#工程与隔离) |

### 早期双眼选型与取景

| 当时的任务 | 记录 | 细节和证据 |
|---|---|---|
| Tiny 3 移近至约 40 厘米后一次比较双眼 | [近距离观察准备](T10_NEAR_EYE_COMPARISON.md) | [本人操作](T10_NEAR_EYE_COMPARISON.md#本人操作) · [早期执行记录](T10_NEAR_EYE_COMPARISON.md#早期构建和执行流程) |
| 眼睑中间相对两端的变化能否及时测出 | [T10-3AD 离线验证](T10_3AD_LID_PROFILE.md) | [误差反例](T10_3AD_LID_PROFILE.md#信息和误差) · [快速跟眯](T10_3AD_LID_PROFILE.md#快速跟眯) |
| 个人单眼动作在判定前能否区分 | [T10-3AC 最小可分性验证方案](T10_3AC_PERSONAL_SEPARABILITY.md) | [首项测量](T10_3AC_PERSONAL_SEPARABILITY.md#第一项待验证的区别) · [判断与停止](T10_3AC_PERSONAL_SEPARABILITY.md#怎样决定下一步) |
| 早期读数和补充信息是否值得合并 | [T10-3AB 四种组合策略](T10_3AB_EARLY_STRATEGIES.md) | [主要结果](T10_3AB_EARLY_STRATEGIES.md#主要结果) · [跟眯和错峰双闭](T10_3AB_EARLY_STRATEGIES.md#跟眯和错峰双闭) |
| 如何区分眼部早期缺测和来不及送达 | [T10-3AA 早期补充统计](T10_3AA_EARLY_DIAGNOSTICS.md) | [构造实验结果](T10_3AA_EARLY_DIAGNOSTICS.md#构造实验结果) · [验证记录](T10_3AA_EARLY_DIAGNOSTICS.md#验证记录) |
| 眼部变化早期和后续打分为何不一定配对 | [T10-3Z 早期可用性](T10_3Z_EARLY_COVERAGE.md) | [离线对照](T10_3Z_EARLY_COVERAGE.md#离线对照) · [验证记录](T10_3Z_EARLY_COVERAGE.md#验证记录) |
| 本人无指令观察的完成情况和限制 | [T10-3Y 自然观察](T10_3Y_UNPROMPTED_OBSERVATION.md) | [验证记录](T10_3Y_UNPROMPTED_OBSERVATION.md#验证记录) · [解读限制](T10_3Y_UNPROMPTED_OBSERVATION.md#解读限制) |
| 无摄像头时怎样验证官方模型的空回包和停止 | [T10-3X 非人脸图案验证](T10_3X_UNPROMPTED_MODEL.md) | [验证结果](T10_3X_UNPROMPTED_MODEL.md#验证结果) · [仍需区分的能力](T10_3X_UNPROMPTED_MODEL.md#仍需区分的能力) |
| 无提示观察怎样接到同场参考 | [T10-3W 接入与纯数字验证](T10_3W_UNPROMPTED_INTEGRATION.md) | [隔离范围](T10_3W_UNPROMPTED_INTEGRATION.md#隔离范围) · [离线验证](T10_3W_UNPROMPTED_INTEGRATION.md#离线验证) |
| 无指令时如何统计眼部变化和误报 | [T10-3V 连续离线对照](T10_3V_UNPROMPTED_STUDY.md) | [统计方法](T10_3V_UNPROMPTED_STUDY.md#怎样统计) · [验收与证据](T10_3V_UNPROMPTED_STUDY.md#验收与证据) |
| 眼睑局部变化能否抵抗测量抖动 | [T10-3U 可靠性研究](T10_3U_LOCAL_RELIABILITY.md) | [测量误差](T10_3U_LOCAL_RELIABILITY.md#不同测量误差的影响) · [采样时刻](T10_3U_LOCAL_RELIABILITY.md#采样时刻本身也有影响) · [工程证据](T10_3U_LOCAL_RELIABILITY.md#工程证据和下一步) |
| 局部变化顺序能多区分什么 | [T10-3T 个人动作模型离线对照](T10_3T_PERSONAL_STUDY.md) | [逐事件与时间](T10_3T_PERSONAL_STUDY.md#全程和共同有效事件) · [相同开头对照](T10_3T_PERSONAL_STUDY.md#相同开头对照) · [复测](T10_3T_PERSONAL_STUDY.md#复测与边界) |
| 个人专属面部动作模型是否值得做 | [T10-3S 选型研究](T10_3S_PERSONAL_MODEL.md) | [本人反例](T10_3S_PERSONAL_MODEL.md#新复核发现) · [配合预算](T10_3S_PERSONAL_MODEL.md#本人的配合预算) · [更新和回退](T10_3S_PERSONAL_MODEL.md#如何更新和退回) |
| 单眼能否独立使用、按住和误触风险 | [T10-3R 离线评审](T10_3R_EYE_REVIEW.md) | [分侧对照](T10_3R_EYE_REVIEW.md#分开设置是否有用) · [后续验证顺序](T10_3R_EYE_REVIEW.md#下一步建议) |
| 双眼连续判定、同场比较与复测 | [T10-3Q 逐帧对照](T10_3Q_STREAM_COMPARISON.md) | [无设备验证](T10_3Q_STREAM_COMPARISON.md#无设备验证) · [本人观察前的约定](T10_3Q_STREAM_COMPARISON.md#本人观察前的约定) |
| 双眼早期差异、跟眯、错峰闭合 | [T10-3P 算法与历史复核](T10_3P_EARLY_JOINT.md) | [合成结果和限制](T10_3P_EARLY_JOINT.md#离线结果) · [下一步建议](T10_3P_EARLY_JOINT.md#下一步建议) |
| 取景后允许切换窗口、三路本人读数 | [T10-3O r4 首次完整同帧对照](T10_3O_R4_OBSERVATION.md) | [局限和下一步](T10_3O_R4_OBSERVATION.md#观察结论和限制) |
| 双眼同帧观察窗口、停止取景后回放 | [T10-3O 窗口与结果](T10_3O_EYE_GUIDE.md) | [摘要读法](T10_3O_EYE_GUIDE.md#摘要怎样读) |
| 同一帧比较原间距、表情和两款眼部模型 | [T10-3N 内存回放](T10_3N_EYE_REPLAY.md) | [离线结果与限制](T10_3N_EYE_REPLAY.md#离线结果) |
| 两款眼部模型离线执行与筛选 | [T10-3M 实测结论](T10_3M_EYE_SCREEN.md) | [资源、进程与验证证据](T10_3M_EYE_SCREEN.md#程序与运行核对) |
| 双眼模型重新选型、另一眼跟眯 | [T10-3L 研究结论](T10_3L_MODEL_SELECTION.md) | [模型接口、离线筛选与一次观察方案](T10_3L_EVALUATION_PLAN.md) |
| 右眼四方案同帧验证、缺测后左眼跟眯 | [T10-3K 隔离观察](T10_3K_RIGHT_PARALLEL.md) | [摘要读法](T10_3K_RIGHT_PARALLEL.md#摘要读法) |
| 右眼早期差异、测量中断与误判 | [T10-3J 右眼对照](T10_3J_RIGHT_STUDY.md) | [反例和取舍](T10_3J_RIGHT_STUDY.md#反例和取舍) |
| 闭眼时眼睑间距缺测、按闭眼分数划分自然变化 | [T10-3I 个人参考](T10_3I_BLINK_REFERENCE.md) | [本人同帧对照与右眼未判原因](T10_3I_BLINK_REFERENCE.md#本人同帧观察结果) |
| 自然参考不足、提示前的放松确认 | [T10-3H 观察准备](T10_3H_EYE_PREPARATION.md) | [本人观察与提前结束原因](T10_3H_EYE_PREPARATION.md#本人观察结果) |
| 同一次单眼动作比较四种判断方法 | [T10-3G 同帧对照](T10_3G_EYE_PARALLEL.md) | [本人观察与参考不足原因](T10_3G_EYE_PARALLEL.md#本人同帧观察结果) |
| 单眼闭合早期、左右差异与漏判 | [T10-3F 合成对照](T10_3F_EARLY_STUDY.md) | [反例与测点选择](T10_3F_EARLY_STUDY.md#反例与测点选择) |
| 眯眼、闭眼与逐点间距 | [T10-3E 联合观察](T10_3E_EYE_JOINT.md) | [本人观察与对照](T10_3E_EYE_JOINT.md#本人联合观察结果) |
| 眼睑缺点、个人自然变化与单眼误判 | [T10-3D 离线研究](T10_3D_EYE_STUDY.md) | [反例和等待时间](T10_3D_EYE_STUDY.md#反例和等待时间) |
| 1080p60 双眼动作与个人差异 | [T10-3C 本人观察](T10_3C_EYE_MOTION.md) | [实机与验证](T10_3C_EYE_MOTION.md#实机与验证) |
| 摄像头控制能力与帧率 | [T10-3B-2 实机对照](T10_3B2_RATES.md) | [验证与复测](T10_3B2_RATES.md#验证与复测) |
| 面部分辨率与临时变焦对照 | [T10-3B 实测与建议](T10_3B_COMPARE.md) | [验证与复测](T10_3B_COMPARE.md#验证与复测) |
| 面部有效分辨率与眼周细节 | [T10-3A 当前取景诊断](T10_3A_OPTICS.md) | [验证与复测](T10_3A_OPTICS.md#验证与复测) |
| 双眼动作专项观察 | [T10-3 分段结果](T10_3_EYES.md) | [实现和验证](T10_3_EYES.md#实现和验证) |
| 真实单人模型与自然读数 | [T10-2 只观察实测](T10_2_NATURAL.md) | [证据和复测](T10_2_NATURAL.md#证据与复测) |
| 真实相机独立取景 | [T10-1 实测与待验收项](T10_1_CAMERA.md) | [离线与硬件操作范围](T10_1_CAMERA.md#构建与证据) |
| 面部模型、同帧预览和只观察 | [T09 无相机组合验证](T09_OBSERVATION.md) | [开发入口](DEVELOPMENT_ARTIFACTS.md) · [证据和复测](T09_OBSERVATION.md#证据和复测) |
| 面部独立预览、单人跟踪与模拟释放 | [T08～T09 审查与专项修复](FACE_REVIEW_T08_T09.md#专项修复与验收) · [T09-5 实时预览](T09_5_PREVIEW.md) · [T09-4 判定和模拟释放](T09_4_SINGLE.md) | [时序](T09_1_STREAM.md) · [进程](T09_2_MANAGER.md) · [历史模型实验](T09_3_MODEL.md) |

## 设备、输入可靠性和诊断

- [libvirtualhid mouse integration POC](VIRTUAL_HID_MOUSE_POC.md)
- 10-22　[Android 原始触摸诊断默认关闭与有界录制交付](ANDROID_TOUCH_DIAGNOSTICS_DELIVERY_20261022.md)
- 10-23　[三项输入可靠性修复交付](INPUT_RELIABILITY_DELIVERY_20261023.md)
- 11-03　[Receiver I/O 中止异常取证交付](IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md)
- 11-08　[Virtual HID 鼠标启动恢复交付](VHID_STARTUP_RECOVERY_20261108.md)
- [早期真机 UDP 测量](../measurements/20260908-real-finger-udp-retry/REPORT.md)

## 运动和采样研究

- [Motion 研究结论](MOTION_RND_CONCLUSIONS.md)
- [Moonlight Trackpad Reference Analysis](reference/MOONLIGHT_TRACKPAD_REFERENCE.md)
- [M-R1 fixed FIR experiment (](M_R1_FIXED_FIR_EXPERIMENT.md)
- [C-Z1 Tau 下限 10 ms 的历史验证](C_Z1_TAU10_VALIDATION.md)
- 11-02　[Android 包名与触控上报频率实机实验](SAMPLING_IDENTITY_EXPERIMENT_20261102.md)
- 11-03　[游戏工具箱单变量实机实验](SAMPLING_TOOLBOX_EXPERIMENT_20261103.md)
- 11-03　[正式原包名高采样率对照实验](SAMPLING_ORIGINAL_PACKAGE_EXPERIMENT_20261103.md)
- 11-04　[小米 14 正式版触控报点稳定性复测](SAMPLING_STABILITY_EXPERIMENT_20261104.md)
- 11-04　[Xiaomi 14 高采样率实际链路时序检查](SAMPLING_TIMING_EXPERIMENT_20261104.md)
- 11-04　[高报点轨迹 M-R1 离线对照](SAMPLING_OFFLINE_REPLAY_20261104.md)

## 界面和远程布局

- [接收器第一代界面](RECEIVER_UI_V1_HISTORY.md)
- 10-15　[Windows 远程屏幕按键布局交付记录](REMOTE_LAYOUT_DELIVERY_20261015.md)
- 10-15　[Receiver 手机布局预览显示调整](REMOTE_LAYOUT_PREVIEW_20261015.md)
- 10-15　[Receiver 独立大布局编辑窗口](REMOTE_LAYOUT_WINDOW_20261015.md)
- 10-16　[B3：隐藏编辑器后旧 Try 迟到首次生效 — 修复记录](B3_LAYOUT_RECONCILIATION_20261016.md)

## M 键和固定区域

- 10-17　[Mode 单键绑定交付报告](MODE_CONTROL_DELIVERY_20261017.md)
- 10-23　[Mode 单键绑定鼠标键交付报告](MODE_MOUSE_BUTTONS_DELIVERY_20261023.md)
- 10-24　[Mode Android 本地 PRESS 交付](MODE_LOCAL_PRESS_DELIVERY_20261024.md)
- 10-24　[Mode 电脑声音反馈交付](MODE_SOUND_DELIVERY_20261024.md)
- 10-24　[Mode 电脑声音反馈移除交付](MODE_SOUND_REMOVAL_DELIVERY_20261024.md)
- 10-29　[Mode 向右固定三区域：实施、验证与双端交付](MODE_FIXED_REGIONS_DELIVERY_20261029.md)
- 10-30　[Mode 固定三区域：回撤与再次入档的本地反馈修正](MODE_REGION_FEEDBACK_DELIVERY_20261030.md)
- [早期声音部署工具的适用范围](../tools/ModeSoundDeployment/README.md)

## Ring 操作与显示

- 10-18　[Mode 电脑快捷菜单交付](MODE_SHORTCUT_MENU_DELIVERY_20261018.md)
- 10-19　[Mode 原系统光标与方向菜单交付](MODE_SYSTEM_CURSOR_DELIVERY_20261019.md)
- 10-19　[Mode 菜单速度与误关闭修复记录](MODE_MENU_FIXES_20261019.md)
- 10-20　[Mode 菜单移动/点按分流交付报告](MODE_MOTION_ROUTE_DELIVERY_20261020.md)
- 10-21　[Mode 菜单槽位确认与自动关闭交付报告](MODE_MENU_ACTION_DELIVERY_20261021.md)
- 10-22　[Mode 菜单兼容修复交付](MODE_MENU_COMPAT_DELIVERY_20261022.md)
- 10-22　[Ring 菜单真实光标可见标记交付](MODE_MENU_CURSOR_MARKER_DELIVERY_20261022.md)
- 10-22　[Ring 白色箭头呈现节奏修正](MODE_MENU_CURSOR_CADENCE_DELIVERY_20261022.md)
- 10-22　[Ring 标记仍卡顿：只读复核](MODE_MENU_CURSOR_STUTTER_AUDIT_20261022.md)
- 10-22　[Ring 标记卡顿诊断版](MODE_MENU_CURSOR_FRAME_DIAGNOSTIC_20261022.md)
- 10-22　[Ring 呈现停顿证据与窗口软件绘制候选](MODE_MENU_CURSOR_SOFTWARE_DELIVERY_20261022.md)
- 10-22　[Ring 软件绘制版本用户复测记录](MODE_MENU_CURSOR_SOFTWARE_FOLLOWUP_20261022.md)

## 工程交付

- 10-16　[源代码与 Git 交付审计](GIT_DELIVERY_20261016.md)
- 10-22　[开发产物默认外置交付](DEVELOPMENT_ARTIFACTS_DELIVERY_20261022.md)
- 10-24　[Git 源码交付](GIT_DELIVERY_20261024.md)
- 10-30　[Git 源码交付](GIT_DELIVERY_20261030.md)

## 旧路径与可用性

2026-12-12 在本机按原路径核对。下列历史引用保留原文，路径存在性与备份内容校验分别判断。

| 老记录 | 现在去哪里找 |
|---|---|
| 10 月 20 日右 Ring 和移动路由的三份说明 | 已迁入外部归档。[Ring 证据](C:/rightpad-artifacts/archive/rightpad-history/windows/test-results/mode-ring-only-20261020/README-evidence.md) · [Ring 验收](C:/rightpad-artifacts/archive/rightpad-history/windows/test-results/mode-ring-only-20261020/README-acceptance-20261020.md) · [移动路由](C:/rightpad-artifacts/archive/rightpad-history/windows/test-results/mode-motion-route-20261020/README-evidence.md) |
| 11 月 26 日双机试验 | 交接中 10 处引用涉及 8 个 Temp 下的临时文件，本机原路径未找到。可查[当时的操作与结论](NEW_CHAT_HANDOFF.md#11-月-26-日联测和升级记录)，原始轨迹、试验计划及临时代码的可用性未确认 |
| 11 月 30 日完整备份与校验文件 | 本机原路径未找到。另有 12 月 4 日的[备份](C:/RightpadBackups/rightpad-20261204-192855.zip)与[校验文件](C:/RightpadBackups/rightpad-20261204-192855.zip.sha256)，对应不同提交。恢复前按[交接](NEW_CHAT_HANDOFF.md#82-git-与项目备份)核对所需版本 |

## 文档旧版

以下文件保存整理前的正文，归档日期不代表功能交付日期。相对链接按新位置调整。

- [旧架构](history/ARCHITECTURE_BEFORE_20261212.md) · [旧项目状态](history/PROJECT_STATE_BEFORE_20261212.md) · [旧手势设计](history/GESTURE_ENGINE_BEFORE_20261212.md)
- [Android 旧版说明](history/ANDROID_README_BEFORE_20261212.md) · [Windows 旧版说明](history/WINDOWS_README_BEFORE_20261212.md)
- [10 月 17 日用户约定](history/USER_PREFERENCES_AND_WORKFLOW_20261017.md) · [整理前的协作说明](history/USER_PREFERENCES_AND_WORKFLOW_BEFORE_20261212.md)
