# T10-3W 无指令自然眼部观察接入

2026-12-16。已按本轮明确授权进行隔离开发和纯构造数据回归。使用 [3V 连续统计](T10_3V_UNPROMPTED_STUDY.md)检查一段无指令输入是否会产生单眼方向候选。本轮只能证明连接和规则行为。本人准确率、误报频率和实际负载仍未知。

## 隔离范围

- [Session](../windows/Rightpad.Face.Natural/Session.cs) 保留原提示式流程。新增内部 ObserveUnprompted，沿用原观察端的单人、1080p60、当前取景、旋转 180°、默认不镜像、同帧校验和释放路径，跳过预览、提示、原动作报表与按键。未开放真人启动命令。没有用本次构建触发该设备路径。
- [观察面板](../windows/Rightpad.Face.Natural/UnpromptedWindow.cs) 使用独立的大号开始和停止按钮，点击前不启动工作任务。观察时只显示状态和剩余时间，不提示主动动作。切换窗口、最小化、关窗、界面延迟超过 500 毫秒都会请求停止。等候开始上限 120 秒，点击后首个有效目标等待上限约 12 秒。连续 1.5 秒没有新鲜有效的双眼读数就终止，不把之后的目标接入原场次。沿用单人假设，不能辨认重新出现的人是否相同。
- [会话](../windows/Rightpad.Face.Natural/UnpromptedSession.cs) 在核过序号、采集时刻和图像摘要的回包上继续核对 RFJ1 序号和时刻。按采集时间分段，原始时钟间隔超过 50 毫秒、跳号、结果年龄超过 100 毫秒都会打断连续证据。即使换算至微秒后恰好为 50 毫秒也保留实际超限。重复、倒序和错帧作废。对侧三点沿用工作端的解剖顺序对应，左右符号以构造数据复核。
- 手动停止、数据异常、准备失败、中途退出或退出失败不交付统计。完整结束后等待工作任务成功退出，调用方只取一次内存汇总。停止时撤销会话引用并清理图像及传输缓冲，不能据此承诺托管内存物理擦除。没有个人文件导出、训练、输入贡献、网络服务或日常版改动。

## 当次参考和计时

45 秒是本次隔离实现选择的试验时长。首个新鲜且双眼轴有效的读数为时钟原点。三个阶段对使用者没有切换动作的要求，不延长观察来凑眨眼数。

| 时段 | 用途 | 参考不足时 |
| --- | --- | --- |
| 0 至 3 秒 | 跳过前 150 毫秒，取新鲜、连续、双眼三点完整、眯眼通道有效且两侧闭眼分数均低于 30 的读数。用第 75 百分位建立每眼、每个测点及各组合参考 | 合格帧少于 45 或任一测点分母为零就结束，本场不出汇总 |
| 3 至 15 秒 | 独立运行 BlinkReference 和 ChangeReference。前者要求两档各有至少三个合格周期，后者按完整恢复的自然变化建立相对中心 | 各自冻结就绪状态。缺哪种参考就停用依赖它的方法，不用示例或别场数据填补 |
| 15 至 45 秒 | 复用 [3T 逐帧对照](../windows/Rightpad.Face.EyeStudy/PersonalComparison.cs) 和 [3V 连续统计](../windows/Rightpad.Face.EyeStudy/UnpromptedStudy.cs)，不从评估段追加学习 | 仍可核对原始局部覆盖。方法不可用时不得把零候选解释成准确 |

合成参考构造函数只保留在 EyeStudy 的 PersonalFixtures.cs。观察端只链接显式传入当场参考的构造函数。未修改示例权重、方向公式或正式参数。控制器不收到动作标签。未来如要记录汇总，须先确定可保留的项目、目的、位置及期限。

汇总中的 faceMissing、stale 和 gaps 覆盖整个输入，包括准备段，gaps 包括跳号及长间隔。staleEval、skippedEval、wideEval 和 interruptions 为评估段对应统计，中断按帧去重。rawUs 是完整局部测量覆盖，commonUs 为八路共同可用时长。每种方法依次列出可用微秒数、左候选、右候选、重复、共同可用变化中有候选的段数、80 毫秒内已送达的候选数。背景、早期、打分三项各列有效数和绝对值第 95 百分位。

## 离线验证

[开发入口](../tools/Invoke-Development.ps1) 的 TestFaceUnpromptedIntegration 在新任务中先跑原 EyeStudy 构造数字回归、3T、3U、3V，再用[独立脚本](../tools/Test-FaceUnpromptedIntegration.ps1)编译 Natural。使用本机已有的 .NET 10.0.404、空包源、单进程构建，限定链接源码，检查零外部包和四项输出。新入口只传 --unprompted-offline，不执行旧观察端需要模型的 offline 命令。

- 首次执行请求在运行前被自动审批拒绝。用户随后明确授权写入项目、构建隔离产物和运行纯构造数据测试。未绕过审批。授权不涉及摄像头、模型或日常输入。
- [r1](C:/rightpad-artifacts/test-results/20261216-175150-670-face-t10-3w-r1/evidence/integration-offline.log) 通过同场参考、改变眼宽比例和时钟原点、零或两个周期、仅一种参考成立、停止和控件测试。[r2](C:/rightpad-artifacts/test-results/20261216-175313-939-face-t10-3w-r2/evidence/integration-offline.log) 把同帧附加数据校验纳入会话，覆盖左右互换、无局部先后、错序号和错时刻，补跑旧观察端准备、自然眨眼、右侧对照和 3Q 合成回归。
- 复核发现刚过 50 毫秒的原始间隔虽然已打断连续证据，换算到微秒后仍可能少计一次长间隔。现已分开统计跳号和长间隔，断言正好 50 毫秒与再加一个时钟单位的结果。另测 100 与 100.001 毫秒年龄、44 与 45 帧基准、单点零分母、短暂丢失、1.5 秒丢失终止、错序、各阶段停止、完成后撤销、失败退出和停止后的迟到回包。
- [r3](C:/rightpad-artifacts/test-results/20261216-175348-719-face-t10-3w-r3/evidence/integration-offline.log) 和 [r4](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/integration-offline.log) 各自独立构建。两轮 [EyeStudy](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/study-build.log) 和 [Natural](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/integration-build.log) 均零警告、零错误。另核 [37 项清单](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/study-files.json) 和 [44 项清单](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/unprompted-integration-files.json) 对应的 SHA-256，两个任务均无差异。接入测试日志逐字节相同。旧九张 CSV 和四份数值日志与 [3V r4](C:/rightpad-artifacts/test-results/20261216-174029-446-face-t10-3v-r4/evidence/study-unprompted.log) 逐项散列相同。3V 原有 23 场、3,282 段均为构造数据。
- [新测试](../windows/Rightpad.Face.Natural/UnpromptedTests.cs) 构造的完整场次含 142 帧有效静止参考、三个准备周期、1,500 帧评估、五段变化且均恢复。按 20 毫秒间隔统计首末评估帧相距 29.98 秒。特意施加的局部顺序让两个局部示例各报一次左侧，颠倒先后则各报一次右侧，取消先后均无报告。只用整体量的模板和线性示例在三种情况下均未报方向。局部顺序仍可能由测点误差模仿，两个方法共用信号，不能视作独立证据。

## 尚未验证与建议

下文保留 3W 当时的范围。后续 [T10-3X](T10_3X_UNPROMPTED_MODEL.md) 已使用官方模型和非人脸图案验证无目标与停止，未接摄像头。

离屏测试只测量布局和触发按钮事件，后台任务由构造对象替代。未验证实际窗口焦点、桌面缩放、相机与模型启停、真实回包质量、本人自然变化、游戏负载及输入手感。未建立个人训练集，未训练或发键。没有运行手机、接收器、摄像头、麦克风或识别进程，未改 Steam Input。

若继续，建议下一步单独授权无摄像头的官方模型链路验证。以非人脸图案检查原工作进程的回包、空目标、停止及释放，在运行前明确模型环境和日志范围。该步骤会加载官方模型，当前没有执行。暂不要求本人配合。真实观察及保存范围另定。即使未来一次自然观察没有候选，也不能证明主动闭眼可分或长期安全。
