# 面部辅助输入 T01～T07 审查与专项修复

2026-12-15 · [既有 T01～T06 审查](FACE_REVIEW_T01_T06.md) · [动作与保护](FACE_ACTIONS.md) · [T07 要求](T07_REQUIREMENTS.md) · [原验收](T07_ACCEPTANCE.md) · [复测记录](VERIFICATION.md#面部验证-t07-专项修复)

审查基线为 `face-t07-6-r4`。候选清单七个文件和调试符号内 71 份工作区 C#、XAML 均与当时源码匹配。五项问题在[新增离屏测试](../windows/Rightpad.Face.Validation.Tests/PracticeReviewTests.cs)中通过虚构观测和人工时钟复现。测试只操作独立验证窗内部的 WPF 控件。

## 五项修复及回归场景

| 场景 | 修复前的证据 | 现在的处理和复测要点 |
|---|---|---|
| H03 撤销延时 | [报告读取空时长](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L273) | 双眉短暂示例先将延时从 200 调至 190 毫秒，另做峰值 66% 的完整示例，再撤销至 200 毫秒。[报告](../windows/Rightpad.Face.Validation/ValidationWindow.Advice.cs#L232)保留参数前后值，说明未达线、差 4 个百分点。未达线时没有可比较的持续时间。原有 195 毫秒示例仍显示实际时间。 |
| B03、D10 持续模拟中再触发 | [已解锁仍报告锁定](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L286) | 92% 逐级减至 62% 仍是原动作，52% 已放松。随后升至 72% 并恢复自然。[再次观察](../windows/Rightpad.Face.Validation/FreePractice.cs#L179)依据校准后强度，独立统计第二次峰值。切换、按住、单击各走一遍，第一次检查编号只结算一次。 |
| D01、C02、I09 确认后旁人进入 | [检查可点却被拒绝](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L291)及[强度操作绕过拒绝](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L297) | 保持跟踪连续的原目标和原有锁定。[检查](../windows/Rightpad.Face.Validation/ValidationWindow.Check.cs#L71)及新试做提示等待单人。强度按钮遇多人限制新操作，[点击时核对启动结果](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L241)，即使按钮还没刷新也不能注入被拒绝的动作。恢复单人后可继续。未确认时保留仅观察的校准预览。 |
| F04 自由试做分类保护 | [只显示没有独立结果](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L303) | 右眼自然值 8、校准动作值 81，伴随值 56 换算约 65.75%。在左眼闭合示例中超出人工伴随上限。[原位提示](../windows/Rightpad.Face.Validation/ValidationWindow.Outcome.cs#L56)双眼变化未判为单眼闭合，保留上轮事实，下一次正常示例清除提示。没有改变分类条件。 |
| F01 临界强度取整 | [实际低于触发线却显示 70%](C:/rightpad-artifacts/test-results/20261215-140356-185-face-t07-review-r2/evidence/face-tests.log#L309) | 双眉自然值 7，示例值 72，换算约 69.89%。[读数](../windows/Rightpad.Face.Validation/Advice.cs#L14)在动作行、无障碍说明和摄像头页显示「<70%」。略高于释放线时可显示「>55%」。恰好等于阈值时保留原值，缺失仍显示横线。 |

## 后续接入前的核对事项

- 真实采集和识别分开运行后，须用不同速率、延迟和乱序的人工数据核对[采集进度与结果接收](../windows/Rightpad.Face.Core/ExampleSession.cs#L77)。避免新采集帧持续挤掉仍有效的识别结果，保留版本、目标、新鲜度和超时保护。
- 正式输出需逐键处理各来源的持有和撤回。一个键已锁定时另一个键按下又松开，[整体持有状态](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L84)可能始终为真。[模拟来源合并](../windows/Rightpad.Face.Core/SimulatedInputs.cs)尚未连接真实设备。计时器到期时需另测真实输出时长。
- 本人佩戴呼吸机面罩时的眼部伴随、自然眨眼及下巴信号可用性，实际负载和识别延迟均需在后续获授权阶段验证。保留原有本人体验记录和跳过决定。
