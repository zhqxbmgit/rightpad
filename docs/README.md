# rightpad 文档目录

[项目首页](../README.md) · [新会话交接](NEW_CHAT_HANDOFF.md) · [历史资料](HISTORY.md)

## 按任务阅读

| 任务 | 先读 | 需要深入时 |
|---|---|---|
| 个人双眼识别与后续改善 | [现行方案和已完成阶段](T10_PERSONAL_MODEL_PLAN.md) | [自然轻闭与长期学习](T10_PERSONAL_MODEL_PLAN.md#模型选择与训练) · [本人如何操作](T10_PERSONAL_MODEL_PLAN.md#本人操作与样本标记) · [验收与停止条件](T10_PERSONAL_MODEL_PLAN.md#验收与停止条件) |
| TCN 试灯、保存、重载与回退 | [当前轻闭方案 B 与上版](T10_PERSONAL_DATA.md#轻闭方案当前版) | [r4 算法和早期内存试灯](T10_TEMPORAL.md) · [原机加密版本库](T10_TCN_LIBRARY.md#版本保护) · [旧 B 独立库](T10_PERSONAL_LIBRARY.md#本人资料与版本) |
| 个人资料与换机 | [本人备份和换机恢复](T10_PERSONAL_DATA.md#原机导出和换机恢复) | [两套个人当前版已导出](T10_PERSONAL_DATA.md#本人两套当前版已导出) · [直接试灯与留存示范](T10_PERSONAL_DATA.md#直接试灯与留存示范) · [第八阶段复核](T10_PERSONAL_DATA.md#工程入口与复核)。异机待实测，GitHub 只存项目 |
| 左右眼动作设置与游戏验收 | [第七阶段动作设置与第十一阶段 TCN 整合](T10_EYE_ACTIONS.md) | [第六阶段旧 B 游戏对照](T10_LOAD_STUDY.md#真实游戏双段对照) · [旧 B 长时验证](T10_LOAD_STUDY.md#长时间后台真人验证) · [TCN 待验项目](VERIFICATION.md#个人双眼识别) |
| 查旧识别方案和相机试验 | [本人示范、旧 B 和历次研究](HISTORY.md#面部识别历史记录) | [历次交接与证据](NEW_CHAT_HANDOFF.md#面部输入历次交接) |
| 新会话接手 | [交接首页](NEW_CHAT_HANDOFF.md#当前接手状态) 读到「新对话提示词」 | [新 AI 接手指南](AI_ONBOARDING.md) · [工程规则](../AGENTS.md) · [长期协作](USER_PREFERENCES_AND_WORKFLOW.md) · [项目状态](PROJECT_STATE.md) |
| 设置按键、双击、MOVE、菜单、驾驶、攀爬 | [接收器界面](RECEIVER_UI.md) | [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [右手 B 和 FN](SCREEN_CONTROLS.md) |
| 跟踪一次操作的源码 | [系统架构](ARCHITECTURE.md) | [Android 端](../android/README.md) · [Windows 端](../windows/README.md) |
| 历史模拟验证 T01～T06 | [动作与安全规则](FACE_ACTIONS.md) · [T06 验收与本人反馈](T06_ACCEPTANCE.md) | [T01～T06 审查与专项修复](FACE_REVIEW_T01_T06.md) · [分段验证](VERIFICATION.md#面部验证-t01) |
| 历史模拟界面 T07 | [当时的第三版要求](T07_REQUIREMENTS.md) · [88 项验收清单](T07_ACCEPTANCE.md) | [T01～T07 审查与专项修复](FACE_REVIEW_T01_T07.md) · [分阶段开发计划与源码核对](T07_PLAN.md) · [第三版静态图册](C:/Users/zhq/.codex/visualizations/2026/12/14/01a27394-ed45-79e1-9ea1-5c81ffc77180/rightpad-t07-design-v3/T07.html) |
| 检查本轮清理与交付范围 | [第 19 项全局复查](CLEANUP_REVIEW.md) | [各轮证据](NEW_CHAT_HANDOFF.md#工程与资料入口) · [七项输入边界](INPUT_STATE_TRANSITIONS.md#待验证边界) |
| 点击、拖动、移动手感 | [手势判定](GESTURE_ENGINE.md) · [Motion](MOTION_ENGINE.md) | [接收器 M／03／01](RECEIVER_TOUCH_MODE.md) · [旧 C-Z1 参数](C_Z1_RECEIVER_PARAMETERS.md) |
| M — 平滑轻刹正式改造，保护 03 并保留 01 | [F7 正式部署与恢复包](M_LIGHT_BRAKE_F7_DELIVERY.md) · [产品决定与实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F1 已封存基准与复跑](M_LIGHT_BRAKE_F1_BASELINE.md) · [F2 推荐档移植结果](M_LIGHT_BRAKE_F2_RESULTS.md) · [F3 参数与双频率结果](M_LIGHT_BRAKE_F3_RESULTS.md) | [F4 旧设置迁移结果](M_LIGHT_BRAKE_F4_RESULTS.md) · [F5 运动页及验证截图](M_LIGHT_BRAKE_F5_RESULTS.md) · [F6 体验及回程记录](M_LIGHT_BRAKE_F6_PREP.md) · [部署与回退](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f7-正式部署与回退) |
| M 模式第四轮 · 高速追随、精准制动与精细定位 | [A-P1 研究计划](M_MODE_A_P1_PLAN.md) · [本人最新取舍](M_MODE_A_P1_PLAN.md#本人最新取舍) · [A-P2 个人运动特征](M_MODE_A_P2_ANALYSIS.md) · [动作清单](M_MODE_A_P2_ANALYSIS.md#动作清单) | [阶段与交付](M_MODE_A_P1_PLAN.md#阶段与交付) · [A-P3 追赶和超程归因](M_MODE_A_P3_ATTRIBUTION.md) · [A-P4 方案与实验约定](M_MODE_A_P4_PROTOCOL.md) · [A-P5 隔离实现与验证](M_MODE_A_P5_IMPLEMENTATION.md) · [A-P6 专项结果 · 零款晋级](M_MODE_A_P6_RESULTS.md) · [晋级规则](M_MODE_A_P4_PROTOCOL.md#晋级规则) · [A-P7 抬指收尾暂缓](M_MODE_A_P1_PLAN.md#a-p7-抬指收尾与重新落指) · [筛选与复核](M_MODE_A_P1_PLAN.md#a-p8-与-a-p9-筛选和独立复核) · [P17 暂缓与输入保护](M_MODE_A_P1_PLAN.md#p17-至-p19-的条件) |
| M 模式第三轮 · 可见光标精准定位与平滑 | [P16 独立复核](M_MODE_P16_RESULTS.md) · [P15 离线比较](M_MODE_P15_RESULTS.md) · [P14 隔离实现与边界验证](M_MODE_P14_IMPLEMENTATION.md) · [P13 C-Z1 跟随与收停分析](M_MODE_P13_ANALYSIS.md) · [P12 第三轮研究计划](M_MODE_P12_PLAN.md) · [P11 第二轮结论](M_MODE_P11_RESULTS.md) · [本人两组反馈](M_MODE_P11_RESULTS.md#本人反馈) | [阶段与交付](M_MODE_P12_PLAN.md#阶段与交付) · [P16 取舍](M_MODE_P16_SELECTION.json) · [微调复测](M_MODE_P16_RESULTS.md#扩展微调复测) · [复算证据](M_MODE_P16_RESULTS.md#证据与复现) · [P16 当时建议](M_MODE_P16_RESULTS.md#后续建议) · [P15 约定](M_MODE_P15_PROTOCOL.md) · [冻结清单](M_MODE_P15_FREEZE.json) · [逐拍证据](M_MODE_P15_RESULTS.md#证据与复现) · [P14 证据](M_MODE_P14_IMPLEMENTATION.md#证据和复现) · [P14 最小比较矩阵](M_MODE_P13_ANALYSIS.md#最小比较矩阵) · [测量约定](M_MODE_P13_ANALYSIS.md#测量约定) · [离线比较](M_MODE_P12_PLAN.md#离线比较) · [真实目标定位](M_MODE_P12_PLAN.md#真实目标定位) · [输入保护](M_MODE_P12_PLAN.md#输入保护) |
| M 模式第二轮平滑、停点与反向 | [P10 桌面体验与恢复](M_MODE_P10_RESULTS.md) · [P9 三组体验与恢复准备](M_MODE_P9_PREP.md) · [P8 独立复核与体验候选](M_MODE_P8_RESULTS.md) · [第二轮名单](M_MODE_P8_SELECTION.json) · [P7 离线比较](M_MODE_P7_RESULTS.md) · [P6 隔离实现](M_MODE_P6_IMPLEMENTATION.md) · [P5 研究计划](M_MODE_P5_PLAN.md) · [本人首轮反馈](M_MODE_P4_RESULTS.md#本人后续反馈) | [比较约定](M_MODE_P7_PROTOCOL.md) · [P7 冻结记录](M_MODE_P7_FREEZE.json) · [候选与对照](M_MODE_P5_PLAN.md#算法与对照) · [阶段与交付](M_MODE_P5_PLAN.md#阶段与交付) · [运动契约](MOTION_ENGINE.md) · [接收器模式选择](RECEIVER_TOUCH_MODE.md) |
| M 模式首轮记录和证据 | [第一轮计划](M_MODE_RESEARCH_PLAN.md) · [P1 个人记录](M_MODE_P1_ANALYSIS.md) · [P2 隔离回放](M_MODE_P2_ALGORITHMS.md) · [P3 离线筛选与保留组复核](M_MODE_P3_RESULTS.md) · [P4 首轮同档短测](M_MODE_P4_RESULTS.md) · [桌面自由体验](M_MODE_P4_DESKTOP.md) | [预检与修复](M_MODE_P4_PREP.md) · [首轮评价约定](M_MODE_P3_PROTOCOL.md) · [冻结记录](M_MODE_P3_FREEZE.json) · [单指桌面测量](FINGER_STUDY.md#三轮日常移动结果) |
| 普通触控板低速连续运镜 | [研究计划与下次起点](TOUCHPAD_CINEMATIC_RESEARCH_PLAN.md) | [本人手指测量](FINGER_STUDY.md#本人测量记录) · [历史手感结论](MOTION_RND_CONCLUSIONS.md) |
| 配置手机 M 与右 Ring | [M 的用途](MODE_CONTROL.md) · [固定三区域](MODE_FIXED_REGIONS.md) | [右手菜单](MODE_SHORTCUT_MENU.md) · [已撤销的 Mode 声音](MODE_SOUND.md) |
| 编辑手机控件位置 | [布局试用、保留与恢复](REMOTE_LAYOUT_PROTOCOL.md) | [控件与本地布局](SCREEN_CONTROLS.md) · [待验证边界](INPUT_STATE_TRANSITIONS.md#待验证边界) |
| 构建、测试或迁移 | [开发产物与命令](DEVELOPMENT_ARTIFACTS.md) · [验证选择](VERIFICATION.md) | [Windows 试装包](WINDOWS_INSTALLER.md) · [实际运行路径](NEW_CHAT_HANDOFF.md#5-主要路径与运行依赖) |
| 查输入故障 | [运行与恢复](OPERATIONS.md) · [手动冻结卡顿轨迹](HITCH_FLIGHT_RECORDER_H1.md) | [交接中的恢复流程](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复) · [历史报告](HISTORY.md) |

## 协议速查

表中端口是接收端 UDP 端口。除发现外，手机上行到 Windows 50000，Windows 反向发到小米 50002。左手独立使用 type 11，电量与标签走发现服务。

修改报文、控件稳定 ID 或时序常量时，可用 [TestProtocolsJava](DEVELOPMENT_ARTIFACTS.md) 联测两端实际编解码、布局事务和双手机回环。[验证说明](VERIFICATION.md#各入口实际覆盖什么)列出覆盖范围。

| 报文 | 含义 | 详细定义 |
|---|---|---|
| 50001 请求和回复 | 发现、身份、手机电量、左手标签 | [Discovery](DISCOVERY_PROTOCOL.md) |
| v2 type 1 / 2 / 3 / 4 | 右手普通 DOWN、MOVE、UP、心跳 | [Touch v2](INPUT_PROTOCOL.md) |
| type 5 | 右手屏幕手柄完整状态、最短保持、强制中立 | [Gamepad](GAMEPAD_PROTOCOL.md) |
| type 6 / RPCT | 控件配置请求与快照，含兼容记录 | [Control Config](CONTROL_CONFIG_PROTOCOL.md) |
| type 7 | 旧 Android Motion Profile 遥测，接收器控制 M/C | [Motion Profile](MOTION_PROFILE_PROTOCOL.md) |
| type 8 / 10 / RPMD | M 接触、扩展几何、代次与确认 | [Mode 接触](MODE_CONTACT_PROTOCOL.md) · [扩展格式](MODE_FIXED_REGIONS.md) |
| type 9 / RPTC | 普通触摸明确取消与确认 | [Touch Cancel](TOUCH_CANCELLATION_PROTOCOL.md) |
| type 11 | 三星的 Idle、Down、Held、End、Up | [左手独立接触](GAMEPAD_PROTOCOL.md) |
| type 12 | 携带原始样本的 M，开火跟瞄和攀爬共用 | [原始 M](MODE_CONTACT_PROTOCOL.md) |
| type 13 / RPDQ | 驾驶接触报告与反向查询 | [驾驶扩展](INPUT_PROTOCOL.md) |
| RPLY | Windows 下发布局请求，手机上报快照 | [布局事务](REMOTE_LAYOUT_PROTOCOL.md) |
| RPHF | 普通点击和右 Ring 确认反馈 | [触觉反馈](HAPTIC_FEEDBACK_PROTOCOL.md) |
| RPST | 输入、手柄和配置状态 | [接收器状态](STATUS_PROTOCOL.md) |

## 如何维护

| 信息 | 主维护位置 | 更新时机 |
|---|---|---|
| 当前操作条件、产品决定、交付和待验收 | [交接首页](NEW_CHAT_HANDOFF.md) | 带日期更新，保留证据与失败记录。个人键位不能固化成产品默认值 |
| 长期偏好、工程约束 | [长期约定](USER_PREFERENCES_AND_WORKFLOW.md)、[AGENTS.md](../AGENTS.md) | 用户改变长期做法时核对两处 |
| 组件、调用和持有关系 | [架构](ARCHITECTURE.md)、[状态表](INPUT_STATE_TRANSITIONS.md) | 改归属、同步、合并或清理逻辑时同步对应行 |
| 字节格式与行为细节 | 本页协议表指向的专题 | 改报文时检查发送、解码、兼容、超时与两端用例。已有专题内的旧阶段只作对照 |
| 开发命令和验证 | [产物说明](DEVELOPMENT_ARTIFACTS.md)、[验证指南](VERIFICATION.md) | 脚本、参数、依赖或验证入口变更时更新 |
| 交付、实验、归档 | [历史目录](HISTORY.md) | 新证据按日期链接。原始报告保留当时结论，后续复测另记 |

仓库内优先使用相对链接，机器专属证据保留本机路径。GitHub 能浏览仓库文件，本机日志、个人配置和外部恢复包需要在对应电脑上核对。
