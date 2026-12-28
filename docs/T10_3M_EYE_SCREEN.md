# T10-3M · 两款独立眼部模型离线筛选

2026-12-16。按 [3L 筛选计划](T10_3L_EVALUATION_PLAN.md)评估两个原始 ONNX 和旧 MediaPipe 的闭眼分数。全程只使用合成静态图和程序生成的色块。没有现场观察、个人训练、接入动作或按键。最近真人证据仍是 [3K r4](T10_3K_RIGHT_PARALLEL.md#第二次本人观察)。

**建议以单线程 BlinkCNN 作为下一步眼部候选，MediaPipe 留作定位和原版对照，Intel 留作低开销备选。** 两款模型通过静态方向核验。BlinkCNN 裁剪偏移更稳，开销在优先线附近，仍需验证完整链路。清楚开闭的图片没有证明它能区分本人跟眯。

## 资源与授权

只读取 [T08-3 基线](C:/rightpad-artifacts/test-results/20261215-155128-434-face-t08-3/evidence/baseline.json)及[独立输入目录](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/)。两个模型的发布摘要和预处理见 [3L 候选文件](T10_3L_EVALUATION_PLAN.md#候选文件)。未安装全局 Python 包、转换模型、安装 OpenVINO 或访问 GPU。复测时需要保留以下固定版本。

| 资源 | 来源及复核 |
|---|---|
| BlinkCNN v2 | [发布快照](https://huggingface.co/fodorad/blink_detection/tree/1afbaee33e9e02b9c7c912d86363ba026b9d1cf7) · [MIT 声明](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/blink-model.md)。20,073,974 字节，核对 ONNX 自身的 SHA-256。 |
| Intel open-closed-eye-0001 | [2022.1 原始模型目录](https://storage.openvinotoolkit.org/repositories/open_model_zoo/public/2022.1/open-closed-eye-0001/) · [清单](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/intel.yml) · [Apache 2.0](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/intel-license.txt)。46,164 字节，按原清单核对 SHA-384。 |
| CPU 运行环境 | CPython 3.14.11 x64、NumPy 2.5.5、MediaPipe 1.4.0、OpenCV 5.1.0.95。新增 [onnxruntime 1.32.0](https://pypi.org/project/onnxruntime/1.32.0/#files) 和 [protobuf 7.37.0](https://pypi.org/project/protobuf/7.37.0/#files) 两个 Windows x64 wheel。校验 SHA-256 后解压到独立副本，沿用已有 flatbuffers、packaging 和音频隔离。 |
| 合成眼部样本 | [BiyoVes Synthetic Portrait and Eye-State Dataset](https://huggingface.co/datasets/mehmetaytugyuruk/biyoves-faces/tree/77365d1a8ca59f57e3dc27d23ba7b82c3d68692e/eye_states), generated with OpenAI GPT Image and curated by the BiyoVes maintainer. [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/) · [使用说明](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/source.md) · [标注](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/metadata.csv)。只取 eye_states 的 40 张 PNG，逐个核对 [LFS SHA-256](C:/rightpad-artifacts/test-results/20261216-140346-790-face-t10-3m-r1/evidence/tree.json)。在内存中缩放、裁剪及校正，不训练，不打包分发。 |

## 怎样读分数

公开样本只有 10 个合成人物。每个编号各有双眼睁开、双眼闭合、画面左侧闭合和画面右侧闭合四张图。按照数据说明，把画面右侧记为本人左眼。先固定整个编号 01、02 为方向检查，03～10 用来复核。两种尺寸、两只眼和所有偏移版本都属于同一编号，不能当成新的独立人物。没有本人样本。

用同一份已核验的 MediaPipe 单脸模型在 IMAGE 模式逐张定位并取闭眼分数。将整图按原双眼平均宽度等比缩放到约 55 像素，重新定位，获得 49.1～61.0 像素的眼宽，均值 54.9。缩小版能近似 [3K 取景尺度](T10_3K_RIGHT_PARALLEL.md#第二次本人观察)，不能模拟真实噪声、曝光、运动、床头角度或面罩。每帧的两个眼角同时供两款模型使用。

BlinkCNN 每眼取 2 倍眼宽的 RGB 正方形，缩至 64×64，除以 255，双眼一批、时间维为 1。输出经一次 sigmoid。Intel 每眼取 1.8 倍眼宽，按眼角轴校正旋转，缩至 32×32，BGR 每通道减 127 再除以 255，两次推理。输出为 1×2×1×1，两个值和为 1。按事先从 MRL 标注提出的假设，第一个为闭眼，第二个为睁眼。没有事后交换标签。方向检查和复核均支持这一解释。

| 约 55 像素，03～10 号 | 同一只眼闭合分高于睁开 | 单眼图方向正确 | 用 0.5 同时分对两眼 | 睁眼最高 / 闭眼最低 |
|---|---:|---:|---:|---:|
| MediaPipe 闭眼系数 | 16/16 | 16/16 | 6/16 | 0.304 / 0.386 |
| BlinkCNN v2 | 16/16 | 16/16 | 16/16 | 0.037 / 0.928 |
| Intel | 16/16 | 16/16 | 15/16 | 0.913 / 0.984 |

原尺寸三种方法的两种方向对照也都为 16/16，统一 0.5 时分别是 7、16、14 张单眼图同时判对两眼。约 55 像素时 Intel 在 06 号本人左眼闭合图中，另一只睁开的右眼也给出 0.913。原图还有 03 号右眼闭合只有 0.301。Intel 多个样本极接近 0 或 1，不能按该分数直接解释闭合幅度。

**统一 0.5 只能检查输出量级。** 三套分数含义不同，0.5 不是产品动作线，MediaPipe 对照没有使用 3K 的几何和连续时间规则。三者都通过预设开闭排序检查。

### 分界与取景偏移复核

r2 得到统一 0.5 结果后，r3 增加以下探索性分析。对每个模型用前两组缩小图中最高睁眼与最低闭眼分数的中点作为临时分界，在其余八组 64 只眼复核。MediaPipe 用 0.3853794 得 64/64，BlinkCNN 用 0.5029149 得 64/64，Intel 用约 0.5 得 63/64。MediaPipe 分界离复核组最低闭眼值仅约 0.00026。该方法是在看过 r2 结果后提出的，不能当作独立盲测。不要将这三个分界写入产品。

在约 55 像素眼宽的八组图上，分别将裁剪中心向左、右、上、下移动 3 像素，或将裁剪宽度调整为 90%、110%。保持眼部原图内容不变。针对两款新模型各得到 384 个重复测量，均未颠倒单眼图的强弱顺序。BlinkCNN 的开闭分类相对未偏移时翻转 0 次，Intel 翻转 10 次，包含原本错误变正确的情况。Intel 偏移后共错 6 个眼部读数。最大分数变化分别约 0.165 和 0.982。该项只评价裁剪敏感性，不能模拟眼睑真实运动，也没有给 MediaPipe 全脸模型做等价的裁剪偏移。

## 运行开销

同一台电脑、CPUExecutionProvider、顺序执行、关闭线程空转，使用已经定位的 40 张缩小图循环输入。每档预热 24 次，以每秒 60 次的计划时刻运行三轮，每轮 180 对眼。计时包含双眼裁剪、转换、推理和分数换算。未计入取景、全脸定位、跨进程传输、动作确认和游戏负载。P95 是约 95% 的测量不超过的耗时。表中每行列出三轮 P95，单位毫秒。

| 任务 | BlinkCNN 单线程 | Intel 单线程 | BlinkCNN 双线程 |
|---|---|---|---|
| [r2 首测](C:/rightpad-artifacts/test-results/20261216-140732-768-face-t10-3m-r2/evidence/evaluate.log) | 5.19 / 4.96 / 4.93 | 0.64 / 0.58 / 0.61 | 未测 |
| [r3 对照](C:/rightpad-artifacts/test-results/20261216-140846-210-face-t10-3m-r3/evidence/evaluate.log) | 4.89 / 4.72 / 4.83 | 0.53 / 0.53 / 0.55 | 4.85 / 5.73 / 5.28 |
| [r4 复测](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/evaluate.log) | 5.00 / 5.32 / 5.16 | 0.52 / 0.58 / 0.61 | 5.03 / 4.92 / 5.05 |

BlinkCNN 单线程九轮有四轮超过 5 毫秒优先线，r4 第一轮原值 5.0023。最高 5.3151 毫秒，仍落在 3L 的待查区间。双线程未稳定降低尾部耗时，消耗约 39%～52% 的单核时间，单线程约 25%～29%。这个比例由进程处理器时间除以经过时间估算，不是整机占用。Intel 最快，但裁剪敏感。离线循环各档均未出现一对眼晚于下一次计划时刻处理完的情况。尚不能推断带全脸定位和实际取景的每秒结果数。

r4 启动导入约 305 毫秒，单线程读取文件、核验及建立会话分别约 51.9 和 1.3 毫秒。这些是同机重复运行，包含文件缓存影响。实际只用本地资源，没有要求断网，不代表已验证断网或所有第三方组件无联网。

## 程序与运行核对

[项目入口](../tools/Invoke-Development.ps1)新增 TestFaceEyeScreen，使用新的 Task 名称。由[隔离脚本](../tools/Test-FaceEyeScreen.ps1)只复制固定清单中的 T08 文件，先核对基线清单散列，再把逐文件核对通过的副本用于离线处理。仅在该次任务的 candidate/eyes 内增加运行库和 [screen.py](../tools/Rightpad.Face.EyeScreen/screen.py)。入口无取景或按键模式，只读固定 r1 资源，不在复测时下载。没有对现有工作端文件或正式目录做改动。复测命令示例如下。

```powershell
& .\tools\Invoke-Development.ps1 -Action TestFaceEyeScreen -Task ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-eye-screen')
```

- r1 保存原始输入。首次在受限环境创建外部任务目录时被拒，获准后通过项目入口创建。r2 完成两套模型首测和跨进程重开。[首测分数](C:/rightpad-artifacts/test-results/20261216-140732-768-face-t10-3m-r2/evidence/eyes.csv)。
- r3 加入单独分界、六种裁剪扰动和双线程对照。退出状态的记录路径插值有误，误写到仓库根目录 .log。核实新文件只有本次两个 PID 的退出状态后，已原样移入 [r3 证据目录](C:/rightpad-artifacts/test-results/20261216-140846-210-face-t10-3m-r3/evidence/processes.log)。修正为 Join-Path，r4 用新目录复测。
- r4 运行前后核对 [3,595 项候选清单](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/inventory.json)。[主日志](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/evaluate.log) · [分数](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/eyes.csv) · [裁剪扰动](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/sensitivity.csv) · [每次耗时](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/timing.json) · [进程退出码](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/processes.log)。校验通道、单眼和批次一致性、交换左右、缺眼、越界、非有限值、过时编号、错误维度及恢复。双线程与单线程在 40 对缩小眼图上分数差不超过 0.00001。
- [错误核验](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/reject.log)故意传入错误的校验值，打开推理会话前按预期退出 23，原文件不变。[取消测试](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/cancel.log)收到进程内取消标记后约 3.27 毫秒停止循环，释放及回收约 5.53 毫秒。该结果不含跨进程通知。[新进程重新加载](C:/rightpad-artifacts/test-results/20261216-141027-139-face-t10-3m-r4/evidence/reopen.log)复核合成色块结果相同。主测、取消、重开进程均退出 0。
- r2、r3、r4 的 160 行分数文件 SHA-256 相同，为 `d492920acc9ce7ec679ce59c37b7304296739c92cfa85681ea064d5b04f25d55`。r3、r4 的偏移结果文件也逐字节相同。每次各用新任务，不覆盖旧结果。

## 建议下一步

后续已完成 [T10-3N 隔离开发与离线验证](T10_3N_EYE_REPLAY.md)。以下为 3M 当时建议。

拟议 T10-3N 只做同帧比较工具的隔离开发和离线验证。用全脸定位、有限内存眼区回放、原版对照和新方案进行整链路计时，补测过期、连续间隔、缺失、停止和清理，不把旧间距有效性作为新模型读数的前提。优先推理 BlinkCNN，Intel 只在相同样本上顺序回放，避免并发抢占。先证明不会积压或影响退出。保留原确认与模拟释放边界。

在本人另行同意取景和内存回放后，才有机会用一次短观察比较主动眼、另一眼跟眯、自然眨眼、视线变化及恢复。两边接近饱和且方向信息仍不足时应停止该路线，避免重复做相同提示。本轮没有半眯标注、真实人物图或连续眼动录像，未估计真人正确率、误触率或按键延迟。没有保存任何本人图像、操作设备、变更系统或网络、调整日常接收器或 Steam Input。
