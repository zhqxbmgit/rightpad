# 普通触控板的点按与拖动

[系统架构](ARCHITECTURE.md) · [输入状态](INPUT_STATE_TRANSITIONS.md) · [重整前设计](history/GESTURE_ENGINE_BEFORE_20261212.md)

本页只说明小米普通触控板。B 的上下滑、M 的固定区域和三星双击分别见[屏幕控件](SCREEN_CONTROLS.md)、[固定区域](MODE_FIXED_REGIONS.md)及[左手规则](GAMEPAD_PROTOCOL.md)。

## 一次点按

Android 上报触摸事实。[GestureProcessor](../windows/Rightpad.Receiver/GestureProcessor.cs) 在 Windows 使用手机样本时间计算持续时间，并逐个检查相对落指点的横、纵坐标。普通移动仍由 [Motion](MOTION_ENGINE.md) 独立处理，点击阈值不会截去鼠标位移。

| 设置 | 新设置默认值 | 生效时机 |
|---|---|---|
| `tapMaxDurationMs` | 300 ms | DOWN 取快照，UP 时长不超过上限 |
| `tapMovementThresholdPx` | 8 px | DOWN 取快照。任一轴偏移绝对值严格大于阈值后，回原点也不恢复点按资格 |
| `doubleTapIntervalMs` | 130 ms | 新 DOWN 比较上次合格 UP。间隔等于上限仍有效 |
| `clickHoldMs` | 25 ms | 合格 UP 触发点击时传给输出控制器 |

默认值与范围见 [RuntimeSettings](../windows/Rightpad.Receiver/Settings/RuntimeSettings.cs)。例如 8 px 阈值下，相对落指点偏移 (8, 8) 仍在范围内，某次样本到达 (9, 0) 就取消点按资格。位移使用手机 View 像素。

## 双击按住拖动

1. 第一次合格 UP 立即请求一次普通点击，记录其时间。
2. 下一次 DOWN 消耗这次资格。时间未倒退且间隔在范围内时，立即开始拖动，不用等移动或长按。
3. 匹配 UP 结束拖动。这次正常 UP 可作为下一次快速续拖的时间起点。替代 DOWN 可收掉遗失 UP 的旧拖动。
4. [LeftButtonController](../windows/Rightpad.Receiver/LeftButtonController.cs) 串行处理重叠点击。转入拖动时清待发点击，必要时先抬起旧点击再按下。普通点击计时器不能提前结束拖动。

## 哪些情况会改变路径

- 静止按住合法。输入静默计数不直接释放鼠标。[明确取消](TOUCH_CANCELLATION_PROTOCOL.md)、在线失效和发送会话替换需要清理手势、双击资格与持有输出。
- [ModeSession.RouteTouch](../windows/Rightpad.Receiver/ModeSession.cs) 负责分流。右 Ring 的点按给菜单。左 Ring 的新点按关菜单并发普通左键。驾驶使用转向路径。M 原始接触不进入普通双击判断。
- 鼠标左键也可以由其他来源持有。[MouseButtonMerge](../windows/Rightpad.Receiver/MouseButtonMerge.cs) 只在最后一个来源结束时抬起物理输出。普通点击确认见 [RPHF](HAPTIC_FEEDBACK_PROTOCOL.md)。

[手势判定测试](../windows/Rightpad.Receiver.Tests/GestureProcessorTests.cs) · [拖动测试](../windows/Rightpad.Receiver.Tests/DoubleTapDragTests.cs) · [点击输出测试](../windows/Rightpad.Receiver.Tests/LeftButtonControllerTests.cs) · [取消测试](../windows/Rightpad.Receiver.Tests/TouchCancellationTests.cs)
