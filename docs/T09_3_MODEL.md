# T09-3　官方模型与独立进程连续 CPU 推理

2026-12-15 隔离验收通过。实际进程连接了原版 MediaPipe，仅处理运行时生成的 640 × 480 RGB 黑底和几何图。没有人脸素材、摄像头、麦克风、预览、真实按键或正式输入。此次不评估个人动作是否可用。

## 运行和复核

- [T08-3](C:/rightpad-artifacts/test-results/20261215-155128-434-face-t08-3/evidence/T08-3.md) 的清单摘要与 T08-4 原版候选相同。[准备入口](../tools/Test-FaceModel.ps1)限定清单 SHA-256，运行前后均核对原始 3,206 个文件及添加单份 Python 脚本后的 3,207 个副本文件。[复核计数](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/inventory.json) · [逐文件哈希](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/synthetic-files.json) · [单独的管理端与替身目录清单](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/manager-files.json)
- 嵌入式 CPython 3.14.11 x64，NumPy 2.5.5，官方 MediaPipe 1.4.0，float16/1，CPU 请求 1 线程，整图最多两脸，开启表情系数。未统计底层总线程数。模型和 libmediapipe.dll 在工作进程内再次验摘要和位置。未用 T08-4 测试替换库，未装 sounddevice 和 PortAudio。[运行库与模型实测](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Video60/worker.json)
- 继承用户决定，允许官方组件正常联网。没有改整机代理、网络或防火墙，没有监测请求内容或验证服务器收件。模型及运行时由本机副本提供。测试仅在子进程内设置临时目录、字体缓存位置和计算线程选项，限制 Python 派生外部命令。任务证据内有 Matplotlib 字体清单。未把合成图写盘，未核查全系统缓存。
- [首轮](C:/rightpad-artifacts/test-results/20261215-171526-914-face-t09-3-r1/evidence/model-tests.log) 10/10。第二轮增加 60 帧组和毫秒时间错误，同时用绝对时刻调度合成源，错过周期不突发补帧。下文数据仅来自[最终轮](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/model-tests.log) 12/12。[Release 构建](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/manager-build.log)零错误零警告。[依赖图](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/manager-dependencies.json)未引用正式接收器。[进程替身回归](C:/rightpad-artifacts/test-results/20261215-171814-521-face-t09-3-manager/evidence/manager-tests.log) 40/40，[时序回归](C:/rightpad-artifacts/test-results/20261215-171830-473-face-t09-3-stream/evidence/stream-tests.log) 49/49。T07 的 220/220 为此前证据，未重跑。

## 观测与停止

[Python 合成源和推理](../tools/Rightpad.Face.Worker/synthetic.py)与 [C# 管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs)复用 T09-2 的作业对象和本机管道。替身协议 v1 维持原用途。真实合成验证用 [v2](../windows/Rightpad.Face.Manager/Protocol.cs)，握手明确 IMAGE 或 VIDEO。该协议只接受空人脸列表、空表情列表和空矩阵列表同时成立的结果。检测到人脸或数据异常则停止，不向动作层发布。

1. 合成源在内存中嵌入采集版本、帧号和 QPC 取帧时刻。源端发送整帧 CRC32，模型调用前从 MediaPipe 图像视图核对标记和校验值，结束后再次检查像素。CRC32 用于检查错帧和内容变化。像素本身不经过管道。
2. 一次仅派发一帧，管理端保留最新等待帧。工作进程需等管理端确认新帧才能释放旧等待图，交接时最多暂存两个尚未派发的图像。模型创建、推理和关闭由单独的串行执行线程完成，通信和心跳独立推进。
3. [帧核验](../windows/Rightpad.Face.Manager/SyntheticProbe.cs)逐一检查实际派发、取帧、时钟、图像校验值与结果。VIDEO 双端按共同起点换算毫秒，要求严格递增。模型模式禁止原地沿用跟踪历史换源，新源需重开进程。无脸只证明推理进度。
4. 停止先作废本地会话。正常测试给后台收尾预留最多 16 秒，便于观察真实关闭。与 T09-2 故意逼出超时的 600 毫秒设置分开。两者均为测试条件。新开前须确认旧进程退出。

## 实测

[测试及统计源码](../windows/Rightpad.Face.Manager.Tests/ModelTests.cs)每组单独启进程。下表时长单位为毫秒，各组前 10 次完成结果保留在总数中，排除在稳定期样本之外。P95 和 P99 用向上取整的排名。取帧在合成图案生成后、嵌入标记前计时，终点为 C# 接收结果进入会话判定。未计相机曝光、动作观察、界面刷新或输出。

| 模式及目标频率 | 接纳数 / 稳定期样本 | 实际交付 Hz | 模型中位 / P95 / P99 / 最大 | 取帧至管理端中位 / P95 / P99 / 最大 | 最长交付间隔 |
|---|---:|---:|---|---|---:|
| [IMAGE 30](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Image/manager.json) | 160 / 150 | 30.00 | 0.93 / 1.21 / 1.49 / 2.96 | 3.24 / 4.75 / 4.90 / 5.59 | 36.89 |
| [VIDEO 30](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Video/manager.json) | 160 / 150 | 30.01 | 0.97 / 1.32 / 1.92 / 2.30 | 3.20 / 4.78 / 4.89 / 6.35 | 36.52 |
| [VIDEO 60](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Video60/manager.json) | 610 / 600 | 60.00 | 0.90 / 1.25 / 1.55 / 4.72 | 3.14 / 4.48 / 5.65 / 7.39 | 21.28 |

- 这些组均未替换等待帧。VIDEO 60 运行约 10.16 秒，派发到工作进程收到指令的中位耗时 1.49 毫秒，模型调用结束到管理端收到结果中位耗时 0.49 毫秒，包含轮询、校验和调度开销。该阶段 Python 进程 CPU 时间约 1.16 秒，未测整机负载或游戏体验。
- 三个正常对照从启动请求到观察到就绪约 1.28～1.41 秒，包含启动和包导入。创建识别器约 45～54 毫秒。最终轮六次正常关闭调用 491.7～588.0 毫秒，平均 522.4 毫秒。与 T08 的容器条件、模式、配置均有差异，不能归因于联网或承诺固定时延。
- [压力组](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Pressure/manager.json)每次检测前额外等待 80 毫秒。81 帧中管理端接纳 32 份，替换等待帧 48 张，停止时余 1 张未派发。交付约 11.90 Hz，取帧至管理端中位约 100.48 毫秒。[工作端记录](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Pressure/worker.json)显示最多两个交接槽位。

## 故障与恢复

- [错误模型](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/InvalidModel/worker.json)仅在内存中截短，加载前即拒绝。原件和副本未损坏。[篡改像素](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/WrongPixels/worker.json)在第 4 幅送入模型前被拦截。[回执校验值错误](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/WrongProof/manager.json)和 [VIDEO 时间偏差 1 毫秒](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/WrongTime/manager.json)均被管理端拒绝。
- [推理停滞](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Stall/manager.json)在第 5 次调用前人为挂起执行线程。即使仍有 70 帧与 46 次心跳，也按推理超时回收。[主动异常退出](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Abort/manager.json)记录退出码 73。未制造原生崩溃或底层推理死锁。
- [忙时停止](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/StopBusy/worker.json)在第 5 次调用前插入 450 毫秒等待。工作端完成 5 次，[管理端](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/StopBusy/manager.json)只接纳停止前的 4 次，本地停止方法返回耗时 0.0192 毫秒。不能解读为真实松键耗时。[故障后新进程](C:/rightpad-artifacts/test-results/20261215-171702-243-face-t09-3-r2/evidence/Recovery/manager.json)完成 30/30 并正常退出。
- 12 个场景共记录 1,016 次实际模型调用，均为有效无脸结果。管理端接纳 1,014 份。差额为故意传错校验值的一份和停止后完成的一份。故障注入阶段按预期结束才计为通过。

## 复测和停止位置

在项目根目录使用项目指定的 SDK 10.0.404 和标准产物根，保留 T08-2 与 T08-3 的原始目录。只有明确允许加载原版和使用正常网络时才执行模型入口。每次用新任务名。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-3'
.\tools\Invoke-Development.ps1 -Action TestFaceModel -Task $task
```

T09-4 尚未开始。建议先以独立的虚构观测覆盖五项信号、多人和目标连续性、模拟贡献及安全释放。未验证模型真实人脸输出、面罩下的识别效果或实际相机帧率。不得将合成测试能力当成真人确认。
