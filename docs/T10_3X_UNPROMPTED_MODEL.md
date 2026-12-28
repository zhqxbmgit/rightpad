# T10-3X 无摄像头的官方模型链路验证

2026-12-16。用户明确授权隔离修改、构建和加载已有官方 MediaPipe 模型，输入限非人脸构造图案。未访问摄像头、麦克风、个人样本、手机或日常接收器，未更改 Steam Input。无训练、部署或 Git 操作。

## 验证路径

[开发入口](../tools/Invoke-Development.ps1) 的 TestFaceUnpromptedModel 只使用新任务，先运行 [3W 构造数据和离屏回归](T10_3W_UNPROMPTED_INTEGRATION.md)，再执行[独立模型验证脚本](../tools/Test-FaceUnpromptedModel.ps1)。3W 原来的 TestFaceUnpromptedIntegration 仍然只运行纯数字测试。

1. 使用本机已有 .NET 10.0.404、空包源和单进程构建。检查 Natural 输出只含 DLL、PDB 及两份运行描述文件，不允许 TinyVideo.exe。没有进入原相机测试脚本、设备枚举或预览窗口。
2. 复用 [Test-FaceModel](../tools/Test-FaceModel.ps1) 的 Natural 准备流程，按固定清单验证 T08-3 的 3,206 个文件，复制至本任务并加入现有 [natural.py](../tools/Rightpad.Face.Worker/natural.py)，共 3,207 个文件。执行前后复核两处 SHA-256。没有下载包或替换正式运行环境。
3. [图案源](../windows/Rightpad.Face.Natural/UnpromptedPattern.cs) 在内存生成 1920×1080 BGRA 移动色条和对角颜色标记。为降低负载，每约 200 毫秒更新一次。沿用 180° 旋转和最新帧缓冲。图案分支直接提供帧，不调用 Camera.Program.Capture。原 1080p60 的协议格式仍然保留，不代表本次输入达到每秒 60 帧。
4. [Session](../windows/Rightpad.Face.Natural/Session.cs) 通过本地命名管道连接独立进程，使用 joint-offline 和 RFJ1。工作端核实模型与本地库散列，加载 MediaPipe 1.4.0 Face Landmarker，CPU 单线程、VIDEO、单人。每帧转换为 RGB，检查角标及图像内容后实际调用 detect_for_video。检查返回序号、时钟、图像摘要、无人脸标志、五项分数、23 项光学量、两项眯眼系数与双眼几何缺失标记。额外的协议自检仅用构造数字，不计入送给模型的图案帧。
5. 两场分开创建模型进程。第一场在第 4 帧完整写入、读取回复前发出停止，继续读完并校验回复，丢弃该帧。此时模型可能已算完，不能据此声称中断了正在执行的推理。第二场由 3W 原控制器按真实时钟等待首个目标约 12 秒，始终没有有效人脸，自动停止。两场都要求会话不进入准备、汇总为空、图案源结束、工作端回复 DONE 且进程正常退出。关闭时清空图像及回包缓冲。

## 验证结果

[r1 构建日志](C:/rightpad-artifacts/test-results/20261216-175752-489-face-t10-3x-r1/evidence/integration-build.log)记录了构造图案时误选只读跨度重载的编译错误。显式选择可写缓冲后，[r2](C:/rightpad-artifacts/test-results/20261216-175812-508-face-t10-3x-r2/evidence/unprompted-model.log)完成两场验证。随后增加运行环境前后校验日志及空目标推理耗时统计，使用两个新任务独立复测。

| 任务 | 场景 | 发送 / 空回包 | 会话接收 / 丢弃 | 从启动到请求停止 | 请求停止后等待任务结束 |
| --- | --- | --- | --- | --- | --- |
| [r2](C:/rightpad-artifacts/test-results/20261216-175812-508-face-t10-3x-r2/evidence/unprompted-model.log) | 主动停止 | 4 / 4 | 3 / 1 | 2,103 毫秒 | 655 毫秒 |
| r2 | 等待超时 | 54 / 54 | 54 / 0 | 12,010 毫秒 | 624 毫秒 |
| [r3](C:/rightpad-artifacts/test-results/20261216-175916-373-face-t10-3x-r3/evidence/unprompted-model.log) | 主动停止 | 4 / 4 | 3 / 1 | 2,078 毫秒 | 578 毫秒 |
| r3 | 等待超时 | 54 / 54 | 54 / 0 | 12,019 毫秒 | 605 毫秒 |
| [r4](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/unprompted-model.log) | 主动停止 | 4 / 4 | 3 / 1 | 2,031 毫秒 | 605 毫秒 |
| r4 | 等待超时 | 54 / 54 | 54 / 0 | 12,029 毫秒 | 625 毫秒 |

三轮合计 174 帧，全部返回无人脸。六个进程逐个核对启动和退出 PID，均确认释放、无强制终止、退出码 0。会话接收仅指处理空读数，未建立静止参考，未产生任何观察汇总。停止请求立即作废会话，后台仍须收尾。表中收尾时间不代表按钮延迟或按键释放时间。

两次最终复测的无目标超时场次中，单帧模型推理耗时中位数分别为 1.3 和 1.2 毫秒，从图案发布时刻到收齐回包的中位数均为 25.0 毫秒，第 95 百分位分别为 26.4 和 26.0 毫秒。第四帧主动停止试验人为阻塞回包读取，不能混入该时间统计。

- r3、r4 的 [EyeStudy 构建](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/study-build.log) 和 [Natural 构建](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/integration-build.log) 均零警告、零错误。两轮九份 CSV 和五份数值或接入日志与 [3W r4](C:/rightpad-artifacts/test-results/20261216-175407-120-face-t10-3w-r4/evidence/integration-offline.log) 逐项 SHA-256 一致。含进程号与实际计时的模型日志按行为判断。
- 两轮均复核 [37 项](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/study-files.json)、[45 项](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/unprompted-integration-files.json)、[48 项](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/unprompted-model-files.json) 清单，三份清单有重叠。运行环境[执行前](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/model-inventory-before.log)及[执行后](C:/rightpad-artifacts/test-results/20261216-180001-136-face-t10-3x-r4/evidence/model-inventory-after.log)均通过。工作目录只有 Matplotlib 字体缓存，未保存图案、视频或个人数据。

## 仍需区分的能力

以下保留 3X 时点的结论。后续已按单次授权完成 [3Y 自然观察](T10_3Y_UNPROMPTED_OBSERVATION.md)，该授权已用完。

这里验证的是无人脸时的真实模型回包和停止。未走相机驱动、真实桌面焦点、真实人脸测点、实时高帧率负载或长期游戏使用。无人脸结果既不能说明本人自然眨眼的误报率，也不能证明主动单眼动作可分。未建立个人训练集，未训练个人模型，未向模拟或实际按键发送贡献。

建议如继续，仅在本人另行明确授权后准备一次无指令短场，先确定是否允许保留哪些汇总。沿用已确认的当前取景、旋转 180°、默认不镜像。自然看屏幕，不要求闭单眼，不因参考不足追加动作。程序未开放新的真人入口，未自动开始下一阶段。
