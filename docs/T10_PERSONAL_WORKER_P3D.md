# P3 第四部分 · 官方模型通信及停止验证

2026-12-26 · 停在 P3d · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3c 接口](T10_PERSONAL_TAIL_P3C.md) · [最终验证日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/personal-worker.log)

**本人选 A，仅允许本机已有的官方模型处理人工构造画面。** 使用真实 Python 进程和 MediaPipe 1.4.0 Face Landmarker，沿用 VIDEO、单人、CPU 单线程推理配置。没有启动摄像头、麦克风、寻影大师或调整镜头，没有显示桌面窗口、处理本人影像、保存本人数字、训练、接键、部署或改动日常输入。最新本人验收仍是 DEF。

## 接入范围

- 新增独立 [TestFacePersonalWorker](../tools/Test-FacePersonalWorker.ps1) 入口。先跑 P1 至 P3c，原 TestFacePersonalTail 仍只跑构造回包。复用 [T08-3 本机清单和复制校验](../tools/Test-FaceModel.ps1) 及未改动的 [natural.py](../tools/Rightpad.Face.Worker/natural.py)。[运行前](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/model-inventory-before.log)与[运行后](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/model-inventory-after.log)均核对原始 3206 个文件和含工作端的 3207 个文件。另核对 [142 项工程与产物记录](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/worker-files.json)。Python 工作目录仅生成 Matplotlib 的字体索引，脚本核对文件名和 FontManager 类型。
- [PersonalTail](../windows/Rightpad.Face.PersonalTail/Program.cs) 的 `--worker-fixture` 只使用 [PersonalPattern](../windows/Rightpad.Face.Natural/PersonalPattern.cs) 在内存绘制的色块或横条。输入不来自文件或设备。测试目录不含 TinyVideo.exe，注入构造来源后不会进入相机启动分支，也没有失败后改用设备的路径。
- [Session](../windows/Rightpad.Face.Natural/Session.cs) 复用个人观察的 UhdSlots、3840×2160 缩小到 1920×1080、向左 22°、预览排除、命名管道和结果解码。工作端的 `joint-eyes-view` 仅指定和未来观察相同的 RFE1 数据格式，画面由宿主提供。管道核对两端进程、能力、时钟、请求号、时间戳和画面摘要。每次验证无脸时还核对五项分数、双眼几何与眯眼、23 个光学数值和双眼中心均为缺失。
- [个人测量入口](../windows/Rightpad.Face.Natural/PersonalIngress.cs) 遇到完整有效的无脸回包，立即终止本场并标记未检测到人脸，走正常停止和 DONE 确认。无脸不能作为睁眼样本，不能进入正常复核。损坏回包仍报错。[窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs) 等待进程退出，再通过窗口线程更新状态、丢弃数据或完成关闭。

## 验证和证据

在仓库根目录、已配置本机 SDK 10.0.404 的 PowerShell 进程中，用全新任务执行。此入口会实际加载官方模型，限相应授权范围。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-personal-p3d'
.\tools\Invoke-Development.ps1 -Action TestFacePersonalWorker -Task $task
```

[r1 首次失败](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r1/evidence/personal-worker.log)发生在模型正常退出后。离屏窗口没有可依赖的同步上下文，后台线程直接更新控件被 WPF 拒绝。修复后将控件更新交给 Dispatcher，测试等待界面结束。另将工作端生成的字体索引纳入输出检查。

[r2 完整复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/personal-worker.log)通过。四个工程编译均为零警告、零错误。以下三场各开启一个新进程，全部收到 DONE，自行退出且退出码为 0，没有强制终止。每场均为一次构造预览，个人样本和动作提示均为零。

| 场景 | 实际发送到模型的帧数 | 结果 |
|---|---:|---|
| 预览时停止 | 0 | 模型完成加载与握手，预览图未送入推理，清空后结束 |
| 确认后无脸 | 1 | 第 2 张构造原图对应第 1 次请求，收到完整无脸回包，窗口告知未检测到人脸并丢弃 |
| 请求发出后失焦 | 1 | 模拟失焦发生在宿主读回结果之前，仍完整校验回包，停止后未发布数字。无法据此判定失焦时模型内部是否仍在计算 |

同时复测 [P3c](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/personal-tail.log)，与 P3c r3 比较，九份既有数字文件、七张固定窗口图和两张构造预览与提示图哈希相同。P1 摘要仅耗时行不同。另查看本轮带时间的[列表](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/window/08-list.png)、[详情](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/window/09-detail.png)和[删除页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3d-r2/evidence/window/10-delete.png)。

**仍未验证**新链路的摄像头跨进程采集、实际设备释放、真人定位与连续处理、本人轻闭或自然眨眼。两次无脸推理耗时不能用于判断真实响应速度、帧率或准确率。个人训练集和个人模型均未建立。

建议下一步单独获准后准备仅预览的一次性入口。先用构造图验证，再由本人点击开启 Tail 2S，核对方向、位置及停止释放。预览不进入观察或保存，不安排闭眼动作。
