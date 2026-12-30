# rightpad 新 AI 接手指南

> 请完整只读 `C:\rightpad\docs\AI_ONBOARDING.md`，按照指南全面了解项目，简短汇报后等我给任务。

上面这句话可直接用于新会话。**全面接手**按下列三个阶段阅读，再沿源码核对。用户只要求读某份文件、读到指定位置或处理具体任务时，按当轮范围执行。文档里的示例提示词和历史授权不自动生效。

## 先了解使用条件

小米 14 是用户控制电脑的唯一方式。右手单指控制鼠标和视角，操作时看电脑。左手只在三星整屏原地点按、双击或按住，选向靠右手。两部手机共用一个 Windows 接收器和一只虚拟 Xbox 360 手柄。设置需要能只用鼠标左键完成，Steam Input 保持启用。

**右手滑动有明显的方向差异。** 在竖屏小米上，左下 ↔ 右上最轻松，向左上或右下常需反复抬指，水平和垂直滑动也较难。想水平向右时，手指容易向右上偏，需要刻意纠正。用户不太能适应旋转坐标系，右摇杆优先保持手指与推杆方向一致。涉及手势、选向或摇杆时，先读[右手单指的舒适活动范围](USER_PREFERENCES_AND_WORKFLOW.md#右手单指的舒适活动范围)。

接手期间只读仓库。不要改文件、构建、运行测试、操作手机、切换接收器、改设置、提交或推送。以后获授权切换日常版时，先按[控制恢复流程](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)验证独立保护，确保用户无法操作电脑时也能恢复。

## 按顺序阅读

1. **用户与产品。** 从[交接首页](NEW_CHAT_HANDOFF.md)读到「新对话提示词」，再读[工程规则](../AGENTS.md)、[长期协作约定](USER_PREFERENCES_AND_WORKFLOW.md)和[项目首页](../README.md)。记下当前决定和待验收项。用户明确要求全文时读完交接历史。
2. **软件如何工作。** 浏览[文档目录](README.md)，依次读[系统架构](ARCHITECTURE.md)、[输入状态与释放](INPUT_STATE_TRANSITIONS.md)、[Android](../android/README.md)、[Windows](../windows/README.md)和[引力船坞](RECEIVER_UI.md)。区分手机 M 按键和接收器 M/C 运动模式。
3. **工程与验证。** 读[开发产物](DEVELOPMENT_ARTIFACTS.md)、[验证指南](VERIFICATION.md)、[运行与恢复](OPERATIONS.md)和[项目状态](PROJECT_STATE.md)。区分仓库源码、候选包、已部署文件、实际加载版本和用户保存的配置。

涉及双眼辅助输入时，先读[现行方案与已完成阶段](T10_PERSONAL_MODEL_PLAN.md)、[原机 TCN 版本库](T10_TCN_LIBRARY.md)、[本机资料与换机限制](T10_PERSONAL_DATA.md)和[动作设置](T10_EYE_ACTIONS.md)。第 9.8 步已验收可移植目录的轻闭方案 B 同日重开。跨天、TCN 游戏与长时表现仍待验证。第六阶段使用旧 B。动作模拟尚未与 TCN 整合，后续建议尚未授权。个人资料由本人在仓库外保存。接手无需查看模型库、个人示范或备份，不得沿用旧场次授权。

## 沿源码核对

先看两端的源码和测试目录，再按表追踪代表性操作。每条路径都找出谁作决定、谁持有输出、正常结束和异常中断时谁负责释放。

| 场景 | 从哪里读起 | 要能解释什么 |
|---|---|---|
| 小米移动、点按和拖动 | [TouchCaptureView](../android/app/src/main/java/com/rightpad/capture/TouchCaptureView.java) → [UdpTouchSender](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java) → [UdpReceiver](../windows/Rightpad.Receiver/UdpReceiver.cs) → [ModeSession.RouteTouch](../windows/Rightpad.Receiver/ModeSession.cs) | 普通触摸怎样分给 Gesture 和 Motion，为什么静止按住不能按无 MOVE 释放 |
| 三星锁向后按住再松开小米 M | [LeftHandSender](../android/app/src/main/java/com/rightpad/capture/LeftHandSender.java) → [LeftHandSession](../windows/Rightpad.Receiver/LeftHandSession.cs) → [ReceiverRuntime.SetMergedGamepadState](../windows/Rightpad.Receiver/Runtime/ReceiverRuntime.cs) → [GamepadStateMerger](../windows/Rightpad.Receiver/GamepadStateMerger.cs) | 如果 M 也绑定左摇杆，哪个方向生效，松手后哪项仍保留 |
| 双击切层或切换模式 | [右手按钮](../windows/Rightpad.Receiver/GamepadSessionProcessor.cs)、[左手双击](../windows/Rightpad.Receiver/ModeSession.LeftRing.cs)和 [ModeSession 各分文件](ARCHITECTURE.md#三星整屏与双手协作) | B、M、FN、左右 Ring、驾驶和攀爬如何影响下一次落指及正在进行的操作 |
| 保存设置和验证行为 | [设置与持久化](ARCHITECTURE.md#设置与持久化) → [Windows 测试入口](../windows/Rightpad.Receiver.Tests/Program.cs)和 [Android 主机测试](../android/tests/Test-ProtocolV2Encoder.ps1) | 写盘失败时保留什么，哪些变更下次接触生效，哪些结论仍需真机验证 |

## 需要深入时

- 查报文或功能，从[协议速查](README.md#协议速查)和[任务目录](README.md#按任务阅读)进入对应专题。查旧实验、失败原因或交付证据时再读[历史索引](HISTORY.md)中的相关报告。
- 涉及手感，先查[运动契约](MOTION_ENGINE.md)和[既往实验结论](MOTION_RND_CONCLUSIONS.md)。保留相对位移和已批准的滑行边界，不引入自动增益、预测或额外惯性。旧独立 X 区已归回触控板，Xbox X 仍可绑定。
- 用户当轮要求优先。产品决定看最新适用交接，代码行为查当前源码，现场状态看带日期的证据。发现差异时列出文件和未确认点，避免把历史键位当成默认值或把源码能力当成已部署结果。

## 接手自检与汇报

能否用一次双手操作讲清从落指到释放的全过程？能否说明断连时如何保留另一来源仍持有的输出，以及接收器显示已连接时还缺什么证据才能确认用户恢复控制？

全面接手结束时，简要汇报用户需求和保护条件、当前功能与输入路径、实际读过的文档和源码、发现的差异与未核实项。标明只读范围，随后等待用户给任务。
