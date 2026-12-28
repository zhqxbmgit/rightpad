# P3 第六部分 · 自然观看 20 秒联合检查

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3e 预览验收](T10_PERSONAL_PREVIEW_P3E.md) · [真实检查日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-view.log)

本人选择 A，允许一次自然观看和技术汇总。**新程序已完成一次 Tail 2S、官方 Face Landmarker 和原始 4K 双眼测量联合运行。** 本场未安排单眼动作，没有判定眨眼或按键。本人先前对三套算法的验收仍为 DEF。未保留本人画面、裁剪图、逐帧数值、位置轨迹或训练样本，未训练、接键或改动日常 F7。此次取景授权已使用完毕。

## 实测结果

本人点击一次「开始检查」。沿用本人已经确认的构图，软件向左 22°，不加镜像。未调整变焦、云台或其他相机控制，未打开麦克风。首张就绪图仅用于排除启动阶段，不在窗口显示。计时后自然观看，无需刻意闭眼、强睁、静止或移动头部。

| 项目 | 技术汇总 |
|---|---|
| 采集 | 3840×2160，60/1，NV12，20.074 秒，1204 帧。源 59.95 帧/秒，接收 59.93 帧/秒，最长间隔 38.1 ms。无连续相同 BGRA 或缺失设备时间戳 |
| 模型 | 原版 MediaPipe 1.4.0，VIDEO，CPU 单线程配置，启动约 1.317 秒。763 次模型返回，推理中位 5.7 ms，P95 7.4 ms，最大 9.9 ms |
| 同帧测量 | 首末计入的采集时间相距 19.957 秒，762 次，每秒 38.13 次。取最近画面，模型请求和采集帧号分别计数。通信计时包含读完的回包，技术汇总只计 20 秒窗口内及时进入统计的测量。多出的 1 次回包未计入，未记录逐帧原因 |
| 延迟 | 视频工作端取帧至双眼结果到达汇总入口，中位 38.9 ms，P95 48.4 ms，最大 60.3 ms。无超过或等于 100 ms 的结果。相邻入选原图时刻间隔超过 50 ms 共 3 次，最大 53.0 ms。未包含取帧前的硬件延迟、动作确认等待、输入输出或游戏响应 |
| 定位 | 4K 画面投影眼宽中位数，左 245.7 px，右 271.7 px。双眼中心相对首帧的最远偏移约为首帧平均眼宽的 9.7%。本场未因丢脸或位置跳变中断。该指标也受定位抖动影响，不能断定头部移动幅度、身份连续性或大幅换姿表现 |
| 释放 | 采集进程 27028、模型进程 11220 均正常应答，退出码 0，没有强制终止。另核对两个 PID 和该任务预览宿主均不再运行。真实工作目录仅含一次性零字节标记及运行库字体索引 |

以下各项的分母均为 **762 次计入的测量**。这些数值只体现本场信号覆盖，无法评估单眼命中、自然眨眼误触或真实按键成功率。

| 信号 | 左眼 | 右眼 |
|---|---:|---:|
| 官方闭合分数 | 762 | 762 |
| 官方眯眼分数 | 762 | 762 |
| 4K 暗带 | 762 | 754 |
| 三处有符号眼睑间距齐全 | 762 | 762 |
| 三处均非负且不超过眼宽 | 687 | 638 |
| 原始边缘至少两区可测 | 745 | 718 |
| 原始边缘内中外三区可测 | 589 | 558 |

| 双眼在同一帧同时满足的条件 | 次数 | 占比 |
|---|---:|---:|
| 不到 100 ms 且双眼闭合分数和暗带齐全 | 754 | 98.95% |
| 再要求眯眼、三处有符号间距齐全，且双眼至少同样两个区域的边缘可测 | 663 | 87.01% |
| 再要求双眼三个区域边缘全部可测 | 446 | 58.53% |

**工程判断。** 保留各信号独立的有效标记，边缘信息按区域选用，比较运动时沿用同一时间窗内的共同区域。部分区域缺失时不把整个样本丢掉，也不能拿零代替缺失。有符号间距保留负值及质量标记，不能将负值当作可靠的解剖距离或闭眼证据。右眼闭合分数全程有返回，仍无法判断右眼轻闭时的信号可分性。没有理由仅凭这次结果调整镜头、切换 GPU 或再做相同的自然观看检查。

## 工程与验证

- [开发入口](../tools/Invoke-Development.ps1)新增 TestFacePersonalCheck 和 ViewFacePersonalCheck，复用[独立候选及许可核对](../tools/Test-FacePersonalPreview.ps1)。新任务检查 P1 至 P3e、官方运行环境、真实模型配构造图、视频进程和组合检查。五个托管项目零警告零错误。[175 项视频相关清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/preview-files.json)与[146 项模型相关清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/worker-files.json)有重叠。运行前后均核实 T08-3 原 3206 项、工作副本 3207 项及[检查凭据](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-ready.json)。
- [窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)点击后才启动。等待就绪、检查和停止分别有保护。切换窗口、最小化、关闭、界面停止响应或测量中断时取消。[入口](../windows/Rightpad.Face.PersonalTail/CheckEyes.cs)和[桥接](../windows/Rightpad.Face.PersonalTail/TailLink.cs)复用 [Session](../windows/Rightpad.Face.Natural/Session.cs) 和 [PersonalIngress](../windows/Rightpad.Face.Natural/PersonalIngress.cs)。检查模式不创建动作回放，直接送入[计数与直方图](../windows/Rightpad.Face.PersonalTail/Coverage.cs)，不向样本列表添加记录。位置仅保留初始参考及相邻测量所需的临时值。正常结束且双进程退出后才发布整场测量汇总。
- [构造验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-pattern.log)用虚拟时钟检查完整 20 秒、失焦、退出异常和起始缺测。另由真实视频进程只生成 4K 图案，经共享内存与官方模型返回无脸，未产生完整测量汇总。已查看[构造首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-pattern/home.png)、[计时状态](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-pattern/running.png)、[完成页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3f-r1/evidence/check-pattern/complete.png)。这些图均来自构造验证。

## 后续工作

当时的短观察后来进入 [P3g](T10_PERSONAL_SAMPLE_P3G.md) 和 [P3k 分段验证](T10_PERSONAL_SEGMENTS_P3K.md)。固定提示时间和动作次数不再沿用。后续按[现行样本标记方案](T10_PERSONAL_MODEL_PLAN.md#本人操作与样本标记)处理。
