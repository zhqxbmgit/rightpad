# Tail 2S 曝光与 4K 三档对照

2026-12-26，主对话选项 B。本人已反馈上次成像检查，房间侧光位置固定。此次只开发曝光诊断和三档离线对照，使用独立目录 [Rightpad.Face.ExposureStudy](../windows/Rightpad.Face.ExposureStudy/Rightpad.Face.ExposureStudy.csproj)。不改并行的眼区算法研究和原有取景、输入或样本程序。未使用任何真实采集、设备枚举、模型、个人样本或按键。没有新增真人入口。以前的设置和取景授权均已用完。

## 如何查看

[离线演示](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/candidate/Exposure-Demo.cmd)只加载两组生成图案的结果。左键切换逐帧曝光、控件读数、画面送达和双眼细节。右上角切换完整与缺测示例。启动前不需要退出其他程序或调整相机。二进制程序只接受 `--demo` 或受限的 `--fixture` 路径，无外部图像导入和保存结果选项。本轮只做离屏验证，没有弹出本人桌面窗口。

- [逐帧曝光](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/patterns/metadata.png) · [控件报告](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/patterns/controls.png) · [画面送达](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/patterns/rates.png)
- [双眼细节](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/patterns/eyes.png) · [缺测示例](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/patterns/missing.png)

## 为什么先核对曝光来源

[P3u 历史排查](T10_IMAGING_P3U.md#为什么先看成像)确认的是自动允许范围和切换后的手动设置，无法倒推此前每帧的快门和 ISO。[P3v 复测](T10_IMAGING_P3V.md#修复版单次复测)没有读取这些实际字段。根据[官方规格](https://www.obsbot.cn/obsbot-tail-2-series-4k-ptzr-live-production-camera/specs)，Tail 2S 的常规 ISO 标称范围为 100～6400，最长曝光时间受帧率限制。[官方变焦说明](https://www.obsbot.cn/obsbot-tail-2-series-4k-ptzr-live-production-camera/faq)确认光圈随焦距变化。没有依据从历史倍率推定本次光圈，不能把 [Tail 2 夜景模式](https://www.obsbot.com/explore/obsbot-tail-2/discover-night-view-mode)套用到 Tail 2S。[国内更新说明](https://www.obsbot.cn/news/august-update-cn-2025)对适用型号有区分。

- [曝光读取](../windows/Rightpad.Face.ExposureStudy/ExposureReader.cs)和[格式适配](../windows/Rightpad.Face.ExposureStudy/Bridge.cs)的 WinRT 部分单独编译，仅借用调用者已持有的帧、源和控制器。无打开、枚举、改格式、写设置或订阅事件的方法。区分源协商格式与转换后的帧格式，允许 NV12 转 BGRA8，校验尺寸和帧率分数。此处看不到 USB 线上原始编码。
- 每档单独一个读取器，控件查询最多每秒一次，保留基础自动标志、原始 log₂ 秒、扩展自动标志和毫秒值、ISO 自动标志与数值以及 EV。开始、完成时间均须落在统计窗口内，拒绝错档和乱序，控件页只显示最后一次查询。控件字段不保证同时采得，也不代替逐帧信息。
- 从 [MediaFrameReference.Properties 的捕获子表](https://github.com/microsoft/Windows-Camera/blob/master/Samples/ExtendedControlAndMetadata/WinRT_ExtendedControlAndMetadataSample/README.md)尝试读取曝光时间、ISO、模拟及数字增益。[微软元数据定义](https://learn.microsoft.com/en-us/windows-hardware/drivers/stream/mf-capture-metadata)将这些字段列于预览等特定场景，视频流不保证提供。对照本机 SDK 10.0.26100.0 的 mfapi.h，曝光时间兼容 UINT32 和 UINT64 的 100 纳秒单位，ISO 取 UINT32，增益按两项小端浮点数读取。不支持、缺失或类型不符则单独留空，不沿用上一帧。
- [固定数值格式](../windows/Rightpad.Face.ExposureStudy/Readings.cs)将帧编号、档位与送达时刻绑定，控件报告独立。两端用相同的生成字段做内存往返和格式核对。未搭建真实跨进程传输。未来须由现有安全采集边界负责设备身份、像素与定位回包的同帧校验、生命周期和工作端释放。

## 三档判读

[分段管理](../windows/Rightpad.Face.ExposureStudy/Comparison.cs)只接受同一时钟下顺序送入的 3840 × 2160、60 → 50 → 30 三段，暂定每段预热 1 秒、统计 4 秒。只进入已确认的档位，前段正常结束并确认释放后才接受下一段。拒绝回退时间、变更格式、无效缓存及错配的同帧票据。开头或末尾缺口超过 250 毫秒、提前结束、结束超出 500 毫秒及以上或释放失败均不能交付完整结果。中间长间隔单独报告。Dispose 放弃未完成结果，Complete 只交付一次。这是离线规则，未验证真实曝光稳定需要多少时间。

- [帧率](../windows/Rightpad.Face.ExposureStudy/RateStudy.cs)区分协商分数、源时间戳间隔与程序送达间隔。保留 60000/1001 和 30000/1001 等分数及对应 59.94、29.97 档。1.5 倍周期以上的长间隔仅表示异常线索。源时钟缺失或重复时仍计送达，不计内容，不跨缺口拼接。预热末帧不进入统计。源时钟并非传感器曝光开始时间。
- [亮度与双眼](../windows/Rightpad.Face.ExposureStudy/Measurements.cs)的全图亮度为固定 64 × 36 点采样，包含背景与人物运动。按有效帧统计 P95 减 P5，少于两项不报波动。相邻帧绝对变化的 P95 仅供同档分析，不能反推灯源频率。曝光占比为每帧曝光时间中位数除以协商帧周期。超过帧周期 0.1 毫秒以上单列，ISO 恰为 6400 单独计数。各字段独立统计，不能用两个中位数断言同帧同时达到极限。
- [眼周测量](../windows/Rightpad.Face.ExposureStudy/EyeMeasure.cs)使用解码后的 4K BGRA，按眼轴在原图选取像素，不对暗侧提亮。保留与 TailPixels 一致的逆向旋转坐标换算。眼宽 80～384 像素，横纵半径为眼宽的 0.625 和 0.33 倍。测量加权灰度、标准差、四邻域拉普拉斯均方根、高频残差与近黑白比例。边缘与残差取完整邻域，含纹理和噪声影响，不能直接与 P3u 缩小后的绝对边缘数值比较。
- 仅同帧双眼、收到时帧龄小于 100 毫秒、接收也未到统计截止时才计入，未安排定位与明确缺测分开。只累计不超过 100 毫秒的连续有效间隔，遇到帧流或测量断点即断开。覆盖低于 70% 或少于 20 对时不比较。差值取逐对绝对差中位数，单侧至少暗 0.5 级的帧数超过一半才标该侧。覆盖和定位准确性分别判断。

## 隔离验证

[专属脚本](../tools/Test-FaceExposureStudy.ps1)调用现有 Invoke-Development.ps1 的 NewTask，不修改共享脚本。使用已有便携 SDK 10.0.404、空包源、单节点 Release 和 Windows 本地 WinMetadata。复测使用全新编号，如下例须在 r7 未用时执行。

```powershell
.\tools\Test-FaceExposureStudy.ps1 -Task 20261226-face-exposure-study-r7
```

1. [r1](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r1/evidence/study-build.log)发现构造参数重复捕获，改为显式构造。[r2](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r2/evidence/study-check.log)通过，逐张查看五幅离屏图。
2. 加入 Framework 构造测试后，[r3](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r3/evidence/projection-check.log)出现元数据丢失，[r4](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r4/evidence/projection-check.log)定位为 CLR 访问 IPropertyValue 的 TypeAccessException。去除显式强转，直接使用投影后的标量和数组。[r5](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r5/evidence/projection-check.log)通过，包括系统 PropertyValue 创建的构造标量和字节数组。
3. r6 补充缺时钟、跨档和孤立读数等检查，界面增加曝光占比及 ISO 统计。[构建](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/study-build.log)零警告零错误，[Framework 检查](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/projection-check.log)与 [.NET 10 检查](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/study-check.log)的两种固定字段摘要分别相同，[27 项清单](C:/rightpad-artifacts/test-results/20261226-face-exposure-study-r6/evidence/study-files.json)复核通过。重新查看曝光页，其余四张与 r2 一致。
4. [生成图案](../windows/Rightpad.Face.ExposureStudy/Examples.cs)使用相同的 3 Hz 亮度变化及两个纹理块，三档有效 240、200、120 帧，均有 100 对图案位置。亮度波动均为 12，逐帧相邻变化 P95 分别为 2、3、4，说明采样间隔本身会改变相邻差值。缺测例故意省略部分字段、跳帧、重复和遗漏时间戳、丢失一侧定位。全部为软件验证，不能据此给相机档位排名。

本轮未修改现有真实采集和模型链路，未触及寻影大师、设备、本人样本、日常 F7、Steam Input 和 Git。后续如另获授权，先在原 4K60 下确认有无可信字段，再决定是否有必要验证另外两档。真实取景、切换流格式、改变相机参数和接入个人资料均无现行授权。
