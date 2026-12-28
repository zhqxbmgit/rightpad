# Tail 2S 曝光与双眼联合诊断

后续 A 阶段的采集适配、延迟回包、单次保护和模拟证据见 [JointWatch](T10_JOINT_WATCH.md)。本文保留 C 阶段的独立离线演示记录。

2026-12-26，主对话本轮选择 C，并行开发。当前交付为独立的 4K60 生成示例与离线计算。真实采集、模型、本人资料、按键和日常输入都没有接入。与第二个对话的 LightStudyNext 分开，沿用已核对的 [ExposureStudy r6](T10_EXPOSURE_STUDY.md) 和 [LightStudy r4](T10_LIGHT_STUDY.md)。三排 DEF 仍有效，P3t 本人体验仍未知。

## 本轮能回答什么

[本机离线演示](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/candidate/Joint-Demo.cmd)只计算程序生成的图案，显示两组汇总。启动不会打开相机，左键可以切换页面、完整和缺测示例、关闭。主对话本轮仅做离屏验证。所有数字都是构造结果。

[总览](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/overview.png) · [双眼细节](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/eyes.png) · [缺测原因](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/methods.png) · [连续性](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/continuity.png) · [曝光信息](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/exposure.png) · [帧与定位](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/timing.png) · [测量不足](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/patterns/limited.png)

同一帧里的眼区亮度、原暗带、中央暗槽 C、原运动分区和曝光信息一起计算。原方法缺测时也保留可定位的画面计数。控件和逐帧读数分开，缺值不填补。针对原方法每只眼的缺测，另列当帧眼周亮度、对比度、曝光、ISO、逐项读数数目以及两项曝光字段同时提供的帧数。

[亮度对照](../windows/Rightpad.Face.JointStudy/ChecksJoint.cs)将同一几何形状的两侧每个对应灰度严格设为 1∶2。下表是三个独立的理想灰度条测试。数值单位为 0–255 灰度级，比例与具体相机无关。

| 暗侧参考与带内灰度 | 亮侧参考与带内灰度 | 原暗带 | C |
|---|---|---|---|
| 80 与 32 | 160 与 64 | 双眼可测 | 双眼可测 |
| 20 与 8 | 40 与 16 | 暗侧参考亮度不足 | 双眼可测 |
| 80 与 68 | 160 与 136 | 暗侧明暗差不足 | 双眼可测 |

**只知道两眼亮度比例，无法判断原方法是否失测。** 宽暗纹假目标在 32 个相位均被两路接受。反光图案 32 个相位均只有原方法有双眼读数。有值也需核对具体测量对象。不能把结果换算成本人成功率、意图、误触或设备自动曝光策略。

## 数据流程与限制

- [独立工程](../windows/Rightpad.Face.JointStudy/Rightpad.Face.JointStudy.csproj)只链接 9 个纯计算源文件，使用 .NET 10 WPF。没有启用 WINRT_BRIDGE。主程序只接受 --demo 和限定在新任务空目录的 --fixture。没有读取个人图像、导入测量或任意目录导出的选项。
- [联合时段](../windows/Rightpad.Face.JointStudy/JointStudy.cs)仅接受 3840 × 2160、60 帧档，兼容 60000/1001 等。单档预热 1 秒、统计 15 秒，不调用原来必须三档齐备的 Comparison。模拟同一采集时钟、源时间戳、格式、80 字节逐帧信息和 58 字节控件信息，检查档位、时间、递增序号与同帧凭证。采集号跳变、长间隔、源时间重复或缺失都会断开连续统计。时间戳不是快门开始时间。确认停止与正常释放、最后一项工作已结束后才结算一次。取消或错误时清空计算状态。
- [定位与眼区](../windows/Rightpad.Face.JointStudy/Eyes.cs)区分未安排定位与有回包。分母使用收到的定位回包。请求跳号按发生次数统计，无法由该数推算尾部未返回的请求量。排除无效源时间、过龄、丢脸、双眼位置不全、位移或尺度突变及测区越界。沿用模型左在图右、软件转正 −22° 后位置逆映射、原生 80–384 像素眼宽。位置偏移超过前次眼宽 45% 或宽度变化超过 25% 时冻结原锚点，回到可接受位置才从新段开始。不跨缺口借用原位置。持续偏离可能导致测量不足。
- 同步测量开始前、结束后均要求帧龄小于 100 毫秒，计算完成也要早于统计截止。定位覆盖只计相邻有效点间不超过 100 毫秒的区间。有效双眼少于 20 对或覆盖低于 70% 时，不发布眼区明暗或算法比较。亮度差为各对绝对差的中位数，某侧暗至少 0.5 级且占过半才标固定暗侧。
- [双眼统计](../windows/Rightpad.Face.JointStudy/Signals.cs)原路用 TailPixels.Measure，C 用 CenterAgreement 的最终 Height。每眼和同帧双眼各分为两路都有、仅原、仅 C、两路都缺。每条路独立算相邻差，断序、缺测或间隔超过 50 毫秒就重起。连续至少四次统计每段第 4 次起的时点数。双眼差异及变化取同一眼内绝对差再取两眼较大者。C 独有时另查原 TailMotion 的单帧共同两区。没有运行方向判断、动作门控或接键，未用任何测量填补另一条路。
- [缺测解释](../windows/Rightpad.Face.JointStudy/Missing.cs)只在原暗带失测时复算同一位置的 25 列。先看至少 4 列能否让较暗端局部参考达到 24，再看满足参考的列中至少 4 列能否让平滑后暗点与参考差达到 14。原算法还要求相邻与位置等条件，因此通过两项只说明不能由这两个下限解释。中位数按各字段的实际有效集合计算，不假设曝光与 ISO 两个中位数同时出现。

## 隔离证据

[脚本](../tools/Test-FaceJointStudy.ps1)通过现有 NewTask 创建独立任务，用便携 SDK 10.0.404、空包源、单节点、禁共享编译、Release。重复验证使用未占用编号，r5、r6 已用于 A 阶段回归。脚本对照原算法清单及 Natural 中 Site 和 Measure 的方法原文，核对构建输入与输出，验证七张生成图后才创建演示入口。

| 轮次 | 结论 |
|---|---|
| [r1 构建](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r1/evidence/study-build.log) | Eyes 的主构造参数重复捕获，改显式初始化 |
| [r2 验证](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r2/evidence/study-check.log) | 计算通过。界面断言匹配到说明文字中的“未提供”，改为逐格核对完整值与数量 |
| [r3 验证](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r3/evidence/study-check.log) | 通过，逐张查看七幅界面 |
| [r4 构建](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/study-build.log) · [r4 验证](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/study-check.log) | 加入旧曝光清单核对、构造元数据解析、同亮度比例、覆盖边界、取消、格式和耗时检查。零警告零错误，七幅截图与 r3 逐一同哈希。[35 项输入和构建产物](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/study-files.json) · [演示及截图清单](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r4/evidence/generated-files.json) |

[构造场景](../windows/Rightpad.Face.JointStudy/Simulation.cs)中完整示例有 900 帧、450 次定位。安排了明亮、一侧偏暗、细纹、近黑、反光等连续片段。双眼两路都有 100 次，仅原 75 次，仅 C 245 次，两者皆缺 30 次。C 独有中原运动同帧具备共同两区为 0 次。组合比例由图案时长指定，不能用于给算法排名。缺测例有 269/450 次有效、覆盖 59.11%，眼区对照未发布。即使控件有值也没有补填逐帧字段。

[信号检查](../windows/Rightpad.Face.JointStudy/ChecksSignals.cs)含 7 类图案各 32 个相位、24/14 和列数、局部已成形但整眼拒绝、数字序列断开。[时钟检查](../windows/Rightpad.Face.JointStudy/ChecksClock.cs)含串帧、交付时序、100 毫秒边界、计算期间过龄、释放顺序与重复结算。覆盖恰好 70% 时可比较，少 1 微秒时不可比较。模拟 100 毫秒间隔即使计入定位覆盖也不会被当成连续运动。

在 130 像素眼宽、一侧原暗带缺测的固定图案上预热后测 300 对，双眼画质、原暗带、原运动分区、C 和一次缺测解释合计 P50/P95/P99 约 0.956/1.376/1.434 毫秒，最大 1.758 毫秒。该小例未含真实采集、定位模型、传输、界面或应用负载，不承诺硬件持续帧率。

## 后续边界

下一步若获准接真实来源，需要在工作端已有帧的有效期内读取曝光及时间，与原始 4K 槽号、实际取帧时间、定位请求和已核对的回包绑定。P3v 的缩小图回调不能直接作为原图输入。当前模拟把定位回包与所对应的原帧顺序提交，没有真实跨进程传输，实际来源必须处理到达顺序、在途请求与停止屏障。需要保留原单次授权与包核验、本人点击预览并确认、连续四次重获、失焦停止、超时、清图、释放与不落盘保护。没有放宽原输入约束。本人资料、真机观察、变更帧率或曝光均未获本轮授权。
