# P3u 双眼成像诊断

2026-12-26。本人选 A，独立开发与隔离验证完成。当前仅有生成图案的可运行演示和离屏验证入口。未接真人取景、模型进程、相机控制、样本存储、按键或日常接收器。P3u 期间没有启动设备、操作寻影大师、读取本人资料、训练、部署或操作 Git。

## 为什么先看成像

本人发现两侧眼区明暗不同。以前 Tiny 3 在夜间关灯后开启自动曝光可以提亮，Tail 2S 在昏暗环境下画面很黑，关闭自动曝光反而变亮。这是本人使用反馈。此前 [Tiny 3 帧率对照](T10_3B2_RATES.md)和 [Tail 2S 双眼放大](T10_TAIL_2S_FRAMING.md#双眼放大观察)也曾有左右亮度或边缘差异，机位和环境不同，不能由此认定哪一眼始终较暗，或把单眼误报归因于照明。

在本轮开发前的独立设置排查中，寻影大师显示自动人脸测光、补偿 0 EV、ISO 100～6400。关闭自动曝光后看到手动值为 1/60 秒、ISO 6400。自动模式的实时快门和 ISO 未显示。先后切到全局 0、全局 +1、人脸 +1，最终复核已恢复原有人脸 0、原 ISO 范围和原预览开关。控制工具只能看到设置窗。**本人回答 E，未看到或未留意那次预览，未判定哪档好。** 该 E 仅对应寻影大师曝光对照。[P3t 右眼观察](T10_PERSONAL_RIGHT_P3T.md)的亮灯、误报、漏报和体验仍未获反馈，既有三排结论 DEF 保留。上述参数是历史快照，不代表下一次运行的设备状态。此次设置排查授权已结束。

## 运行范围

[本机离线演示](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/candidate/Imaging-Demo.cmd)仅启动本轮便携 SDK 下的独立 WPF 程序，点「开始演示」后约 25 秒，结束可用鼠标左键切换两页对照。演示绘制五组图案，分别表现光线不足、单侧偏暗、均匀照明、过亮偏软和定位中断。图案明暗与具体相机模式没有映射关系。

[开发入口](../tools/Invoke-Development.ps1)新增 TestFaceImaging，配合 [验证脚本](../tools/Test-FaceImaging.ps1)限定全新本机任务、Release、已有便携 SDK 10.0.404 和空包源。开发标识为 `20261226-face-imaging-p3u-rN`，N 取尚未用过的正整数。独立项目 [Rightpad.Face.Imaging](../windows/Rightpad.Face.Imaging/Rightpad.Face.Imaging.csproj)只链接 Reading、Optics、TailEyeFeed 三个现有源文件，排除原相机解码器。命令只接受 `--demo` 和指向新任务构造目录的 `--fixture`。没有真人 View 命令、模型运行时、硬件探测、外部图像或样本导入。演示没有保留按钮。验证进程只为生成图案产生五张界面图，独立于日常运行。

## 同帧判读和分组

- [成像测量](../windows/Rightpad.Face.Imaging/ImagingRun.cs)在调用者持有已核验的 RFE1 画面期间同步读取转正、不镜像的 1920 × 1080 BGRA 和匹配的双眼中心、光学结果。未来若复用 4K 采集，此处对应原链路缩小转正后的模型画面，不能推断原始 4K 的全部细节。Receive 接收原始字段，既有采集模块的画面摘要、模型回包、序号与时间校验仍须在上游执行。此次用[程序生成的图案和光学计算](../windows/Rightpad.Face.Imaging/PatternSource.cs)驱动相同入口。
- [双眼放大](../windows/Rightpad.Face.Natural/TailEyeFeed.cs)仅缓存最新一对 240 × 132 等大区域，不分别提亮。过界或缺失立即清除对应一侧。到达帧龄达到 150 毫秒即拒绝，界面旧图也在 150 毫秒截止。预览中两侧亮度分别取整后相减，便于对读。中断、乱序、跨组、重复时刻和无效回包不能当作新测量。
- 亮度为 0～255 加权灰度。对比度取眼区灰度标准差，边缘强度沿用 40 × 20 等尺度拉普拉斯均方根，高频残差取相邻 2 × 2 对角和之差绝对值的中位数除以二。黑位与白位取灰度不高于 5、不低于 250 的像素占比。按眼宽设横向半径 0.625 倍、纵向半径 0.33 倍，含边界。眼周反光、噪声和纹理都会影响数值，边缘强度不能单独证明眼睑清晰，高频残差不能单独证明传感器噪声。
- 每组按独立起点先等 1 秒，再统计 4 秒。这是本轮构造方案，真实自动曝光稳定所需时间未验证。只纳入取帧与送达均在测量结束前的同帧双眼。连续有效间隔不超过 100 毫秒才累计覆盖，缺失不跨接，最长间隔包含首尾。覆盖不足 70% 或有效双眼不足 20 对，显示测量不足。定位稳定性看连续覆盖和最长空档，未衡量定位坐标准确度。
- 直方图按十分之一单位累计，报告左右各项中位数和亮度 P95 减 P5。亮度差为逐帧左右差绝对值的中位数，单侧至少暗 0.5 级的帧数超过有效对数的一半才标暗侧。取两侧各自中位数相减会漏掉左右轮流变暗的情况。没有总分、自动择优或自动调整。
- 分组支持人脸 0、全局 0、全局 +1、人脸 +1 以及手动曝光的独立标签。每组唯一，组别由来源明确标记，不能跨用构造和相机标签。只有来源正常结束且已完成至少两组才交付内存汇总。[窗口](../windows/Rightpad.Face.Imaging/ImagingWindow.xaml.cs)在失焦、最小化、停止、关闭或演示刷新停顿超过 250 毫秒时清除运行中的画面与数据。回答无需闭眼、换机位或配合测动作。当前可执行演示只绑定生成器。

## 验证与限制

- [第一轮构建](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r1/evidence/imaging-build.log)发现共享源文件依赖 System.IO 全局引用，只在独立项目补充。[第二轮检查](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r2/evidence/imaging-check.log)发现整块达到黑位或白位时浮点乘法会略超 100%，已改成先乘 100 再除以总数。
- [第三轮](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r3/evidence/imaging-check.log)通过后查看五张图，发现预览的整数与差值分别舍入时可能差一级。第四轮统一显示，分开构造和相机组名，补充原始字段入口、暗侧多数判断和左右交替反例。
- [第四轮构建](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/imaging-build.log)零警告、零错误。[检查记录](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/imaging-check.log)通过，前后核对 [16 项文件](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/imaging-files.json)。包括同帧和侧别、纯黑与缺失、阈值边界、亮而细节弱、噪声、无效字段、截止、跨组、覆盖恰为 70%、断续定位、退出失败和离屏交互。交替偏暗时两侧分布相同，逐帧差仍为 80，未标固定暗侧。
- 第四轮实际复看修改过的 [同帧放大](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/patterns/live.png)、[亮度与定位](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/patterns/compare.png)、[细节与暗部](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/patterns/texture.png)。[首页](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/patterns/home.png)和[小窗口缺测](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r4/evidence/patterns/lost.png)与已查看的第三轮逐文件相同。未在本人桌面启动演示或实测操作感受。

尚未连接真实帧、加载模型或测量本人的两侧亮度。真实入口需另行选择、接入和验证，并在本人点击后才可取景。相机控制、寻影大师预览占用与跨组曝光确认、原设置恢复需独立处理。不能把本轮开发或此前设置排查作为后续取景、修改曝光、保存或读取个人数据的授权。
