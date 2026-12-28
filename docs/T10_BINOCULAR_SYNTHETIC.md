# 双眼合成训练与 CPU 双灯验证

**2026-12-27 · 早期阶段 1、2 构造验证。** 当时在独立工程运行。后续进展见[短示范](T10_GUIDED_DEMONSTRATION.md)和[已完成阶段](T10_PERSONAL_MODEL_PLAN.md#分阶段交付)。本次构造验证没有访问旧个人资料、训练本人分类器、看真人亮灯、运行游戏对照或接入输入。

## 可用产物

- 本机 [双眼合成演示](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/candidate/Rightpad.Face.Binocular.exe)可在原目录双击。只播放程序生成的图案，无需本人做动作。无需启动 Python、接收器、相机或手机。这个目录还包含模型、说明文件和 CPU 运行库，保留整套即可。
- [首页](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/home.png)有两个入口。「播放双灯演示」用 CPU 对合成眼图逐次判断，演示[右灯](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/right.png)、[眨眼熄灯](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/blink.png)、[左灯](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/left.png)和[失测](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/missing.png)。图案脚本只选输入图像，灯由模型和状态机决定。
- 「体验分段标记」从[预览](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/preview.png)开始，确认方向后按本人左右显示自然观看、[右眼轻闭且左眼跟眯](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/mark-right.png)与[左眼轻闭](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/mark-left.png)三段。可跳过，结束只需[确认一次](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/screens/review.png)，不确定就全部排除。演示完成清空内存中的片段。随时可以点左下角停止，失焦和最小化共用停止路径。
- 构建和验证使用 [独立脚本](../tools/Test-FaceBinocular.ps1)。[本轮结果](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/result.json)及[进程时间](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/processes.jsonl)记录各步骤退出。只在离屏界面核验，未抢占交互桌面。未改 F7、Steam Input、驱动、系统 Python 或原 MediaPipe 工作端。单独待命的[夜间曝光包](T10_PAIR_WATCH.md)未启动，原清单及其 129 项 SHA-256 前后均一致。

## 训练和独立回放

| 核对项 | 本次合成结果 |
|---|---|
| [构造输入](../windows/Rightpad.Face.Binocular/Examples.cs) | 先按整场划分。16 组场次，每场 5 个构造场景，每场景 4 个事件。前 12 场共 240 个训练事件，另 4 场共 80 个检查事件。额外 39 对边界图案只核对导出一致性 |
| [训练](../tools/Rightpad.Face.Binocular/train.py) | 隔离 CPython 3.14.6、PyTorch 2.14.1+cu130、CUDA 13.0、ONNX 1.24.0。RTX 4080 SUPER 上做 144 步更新。模型、输入、前向输出、损失和卷积梯度均在 cuda:0。首层梯度范数约 0.01645，12 个参数张量全部更新。21,672 个参数，[PyTorch 分配峰值](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/training.json)约 176 MiB，仅含张量分配统计 |
| [导出与版本](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/candidate/model.json) | ONNX opset 20，单文件约 108 KiB。与 r3 的导出哈希相同。模型和清单绑定格式、预处理、类别顺序、拒判与释放规则。清单另校验模型摘要 |
| [CPU 复核](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/cpu.json) | 确认训练启动器和解释器退出后，用独立 C# 进程加载候选目录的 ONNX Runtime 1.32.0。顺序执行，算子内外各 1 线程，关闭自旋。运行库列出 CPU 和 Azure，只启用 CPU。[单独跟踪的一次推理](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/synthetic-cpu_2026-12-27_17-46-48_796.json)中 18 个内核均为 CPU。未加载 Python、Torch 或 CUDA 训练库 |
| 一致性 | 359 对图案，三类概率及放松概率的最大绝对误差约 0.00000190，容差 0.0002。最高类别、方向、拒判全部一致。边界图案中 6 对拒判。29 帧顺序回放共 5 次点亮，逐帧亮灭一致 |
| 同批对照 | 构造检查组图像分类最高类别 80/80。数字对照在训练组刻意缺 9 个测量，检查组缺 2 个，剩余检查事件中 77/78 一致，有一个右眼事件判为无操作。数字缺失不剔除图像。该结果仅验证两套程序在合成场景的行为，无法用于选定个人模型 |

### 实现边界

1. [生成器](../windows/Rightpad.Face.Binocular/Patterns.cs)在 3840 × 2160 BGRA 缓冲区绘制眼部图案，把眼角正向投影到模拟转正的 1920 × 1080 坐标系。[裁切](../windows/Rightpad.Face.Binocular/EyeCrop.cs)核对场次、取帧编号、单调时刻、来源时钟、持有槽和镜像信息。预览左转 22°，未镜像时本人左眼在画面右侧。只反变换一次，按眼角和眼宽对齐，双线性采样。每侧覆盖 1.5 倍眼宽，转灰度并独立标准化，截到 ±3。原始缓冲区仅同步借用。
2. 输入为固定 float32 [1, 2, 64, 128]，先本人左眼后右眼。共用同一卷积编码器，合并左、右特征和左减右。输出前三项经 softmax 得到无操作、左、右，末项经 sigmoid 表示可信放松。最后一项只区分放松与需要继续清灯的状态，双闭或拒判不能重置为就绪。模型只见眼图，不见提示、时间、文件名、答案或亮灯结果。[数字对照](../tools/Rightpad.Face.Binocular/train.py)用训练组估计均值和标准差，对两侧相对参考图的变化、带符号差及绝对差做 L2 正则化多项逻辑回归。窗口不加载数字分类器。
3. [分段](../windows/Rightpad.Face.Binocular/Segments.cs)在本次内存中按取帧时刻查找变化。只在确认且提示后有单次、连续、方向清楚并已恢复的动作里取一个代表帧。检查离参考和离峰值图案的距离，排除重复、部分回落再次变化、未恢复和中断。自然对照可含普通眨眼，不推定眨眼时间。等待和回睁不作动作正例。合成用例的放松标签来自生成器的已知状态。真人示范尚无相应真值，不能沿用生成器的答案。
4. [判定](../windows/Rightpad.Face.Binocular/Contract.cs)和[双灯](../windows/Rightpad.Face.Binocular/Lamps.cs)的常数仅用于冻结合成版本。连续两次可信放松后才可点亮，保持时不换侧、不重复。可信回睁、双闭、方向冲突、拒判和失测即时灭灯。同一来源重复、乱序或帧龄到 100 毫秒取消本轮。提示文字延迟 500 毫秒出现，稳定恢复 250 毫秒或确实点亮后消失。无新结果时由独立定时器按 20 毫秒间隔检查帧龄，界面心跳停顿 500 毫秒终止本场。界面线程阻塞时屏幕只能在恢复绘制后更新。程序没有模拟按键或真实输出通道。
5. [版本检查](../windows/Rightpad.Face.Binocular/CpuModel.cs)拒绝坏摘要、不兼容版本、类别或输入顺序不符、张量形状或类型错误、无纹理和非有限值。失败停用。没有回到旧算法的路径。

### 开销和退出

本机 r10 的 Release 实测，单次模型加载约 69 毫秒。先完成预热与对照，再对合成图案计时。模型推理和裁切加推理采用两组独立测量，后者用不同位置、姿态和双侧亮度的 4K 图案，计时不含绘制图案。

| 测量范围 | 次数 | 中位 | P95 | P99 | 最大 |
|---|---:|---:|---:|---:|---:|
| 输入检查、模型与决策 | 1,000 | 0.0683 ms | 0.0844 ms | 0.1158 ms | 0.2516 ms |
| 同帧裁切、输入检查、模型与决策 | 200 | 0.2158 ms | 0.2650 ms | 0.3441 ms | 0.4957 ms |

第一组循环的进程 CPU 时间共约 78 毫秒。独立验证进程在第一组结束时峰值工作集约 65 MiB，第二组结束时约 99 MiB，包含测试框架、合成画面和运行库。真实取帧、定位、排队及游戏帧时间均未测量，不能据此推断每秒识别次数、本人准确率或游戏影响。

- [CPU 验证](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/cpu.log)通过 2,230 次断言，包含逐对核对、镜像方向、错槽、帧龄、亮度、跟眯、22 个分段用例和故障保护。
- [窗口验证](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/window.json)通过 346 次断言，含 220 帧播放和 15 张离屏构造图。直接触发应用内按钮处理逻辑，不操纵桌面鼠标。失焦和最小化走同一处理函数，未操作真实桌面焦点。[日志](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/window.log)中的文件缺失是主动注入，验证模型不可用时清灯停止。
- [实际计时的离屏复测](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/timed.json)中双灯播放 11.06 秒，三段示例共 9.97 秒，确认后暂存帧数归零。界面停止更新时，独立保护约 527 毫秒结束本次演示。候选目录和运行前后输入已分别核对，[清单](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/candidate.json)保留全部 10 个候选文件的哈希。
- [r2 首次导出](C:/rightpad-artifacts/test-results/20261227-face-binocular-r2/evidence/cuda.log)因 PyTorch 导出时的 TF32 设置冲突失败。改为只在独立训练子进程中设置 [NVIDIA_TF32_OVERRIDE](https://docs.pytorch.org/docs/main/cuda_environment_variables.html)，[r3 复测](C:/rightpad-artifacts/test-results/20261227-face-binocular-r3/evidence/training.json)成功。导出器提示未安装可选的 torchvision 和 Triton，网络不使用这些算子或其运算量统计。
- [r5 反例](C:/rightpad-artifacts/test-results/20261227-face-binocular-r5/evidence/cpu.log)显示只看离参考图的距离会漏掉部分回睁后再次收窄。增加与动作峰值图的直接核对，[r6 复测](C:/rightpad-artifacts/test-results/20261227-face-binocular-r6/evidence/cpu.log)通过。r8 逐张检查 15 张图，r10 同名图片哈希一致。r1 至 r9 在本次产生的重复 NuGet 临时缓存逐文件核对后移除，共用独立环境内的一份。证据与失败记录保留。

## 复跑

在 C:\rightpad 使用 PowerShell 7 x64。开发脚本内部调用既有 Invoke-Development.ps1 的 NewTask，使用外置 .NET SDK 10.0.404、已有 .NET 10 桌面运行时和独立离线 NuGet 源。每次换用全新任务名。先核对夜间包原始清单，清单或输入不符即停止，不修改原包。无需运行任何夜间脚本。

~~~powershell
# 只重放已冻结的 r3 合成模型，不启动训练。
& .\tools\Test-FaceBinocular.ps1 -Task 20261227-face-binocular-r101 -Suite Replay

# 从构造帧开始，实际训练、导出、结束训练进程、CPU 回放、离屏验证。
& .\tools\Test-FaceBinocular.ps1 -Task 20261227-face-binocular-r102 -Suite Full
~~~

- 默认环境为 [20261227-face-binocular-env-r1](C:/rightpad-artifacts/test-results/20261227-face-binocular-env-r1/evidence/ready.json)。无需重复安装。只有单独重建隔离环境时才用 [Prepare.ps1](../tools/Rightpad.Face.Binocular/Prepare.ps1)，任务名形如 20261227-face-binocular-env-r2，并以 -EnvironmentTask 指定。使用当前的 CPython 3.14 x64 创建独立 venv，[锁文件](../tools/Rightpad.Face.Binocular/requirements.lock)按本次 17 个包的安装报告固定版本和轮包摘要。重建时需要访问官方包源。
- [源码清单](C:/rightpad-artifacts/test-results/20261227-face-binocular-r10/evidence/inputs.json)、候选与验证报告分开保存。只有程序生成的图案、构造数字与合成模型可以写入上述目录。不可把这里的二进制文件格式、日志或离屏截图入口复用于真人数据。

## 后续进展

[原工作端](../tools/Rightpad.Face.Worker/natural.py)传回的眼中心与宽度不足以还原每只眼的两个眼角。[阶段 3 独立短示范](T10_GUIDED_DEMONSTRATION.md)已通过程序绘制的人脸检查眼角、同帧原始槽的有效期和释放，未更改本页工程与夜间包。本人方向、双眼细节和一次动作能否配对仍需单独验证。跟眯与错峰眨眼可能产生相同的单帧外观，构造结果无法消除这类歧义。没有明确用途许可就不取景、不训练、不留存。
