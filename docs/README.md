# rightpad 文档目录

[项目首页](../README.md) · [新会话交接](NEW_CHAT_HANDOFF.md) · [历史资料](HISTORY.md)

## 按任务阅读

| 任务 | 先读 | 需要深入时 |
|---|---|---|
| 新会话接手 | [交接首页](NEW_CHAT_HANDOFF.md#当前接手状态) 读到「新对话提示词」 | [新 AI 接手指南](AI_ONBOARDING.md) · [工程规则](../AGENTS.md) · [长期协作](USER_PREFERENCES_AND_WORKFLOW.md) · [项目状态](PROJECT_STATE.md) |
| 设置按键、双击、MOVE、菜单、驾驶、攀爬 | [接收器界面](RECEIVER_UI.md) | [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [右手 B 和 FN](SCREEN_CONTROLS.md) |
| 跟踪一次操作的源码 | [系统架构](ARCHITECTURE.md) | [Android 端](../android/README.md) · [Windows 端](../windows/README.md) |
| 检查本轮清理与交付范围 | [第 19 项全局复查](CLEANUP_REVIEW.md) | [各轮证据](NEW_CHAT_HANDOFF.md#工程与资料入口) · [七项输入边界](INPUT_STATE_TRANSITIONS.md#待验证边界) |
| 点击、拖动、移动手感 | [手势判定](GESTURE_ENGINE.md) · [Motion](MOTION_ENGINE.md) | [接收器 M／03／01](RECEIVER_TOUCH_MODE.md) · [旧 C-Z1 参数](C_Z1_RECEIVER_PARAMETERS.md) |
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
