# Tail 2S 夜间曝光与帧属性排查

2026-12-27 · 历史排查 · [实际编译结果对照](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/method-comparison.csv) · [构造检查](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/study-check.log)

**有效读数一旦进入统计，现有摘要能保留单项数值，哪怕只出现一次。** 旧单档与新三档的实际编译结果使用相同的帧属性读取代码。新三档仍有一个无法由已交出的摘要回答的问题。进入统计前可能没有相应字段，也可能有字段但访问异常、类型或值未通过检查，或者只在统计窗口外出现。现有证据不足以定位当时的真实原因，也无法判断夜间自动曝光为什么比手动暗。

本轮仅新建独立离线工程和专题，未改取景、回传、日常程序或设置。未枚举设备，未打开摄像头、模型、旧启动包或个人资料，未训练、接键和部署。下文测试数字全部来自构造。历史反馈沿用 [JointWatch 复测](T10_JOINT_WATCH.md) 和 [NightWatch 单次运行](T10_NIGHT_WATCH.md) 的边界，未把本人数字做成构造样例或写入工程。当时的三排 DEF 已结束，单次标记保留。后续[分段曝光检查](T10_EXPOSURE_CHECK.md)已有记录。

## 两次实际构建

对照的是 20261226-face-jointwatch-recheck-r1 和 20261227-face-nightshare-r2。前者曾完成单档，后者完成三档和主动回传。未进入计时的单档 r7 和停在首页的旧三档 r3 不代表本人曝光观察。

[静态核对脚本](../windows/Rightpad.Face.FrameMetadataStudy/History.ps1)取两次构建的 watch-files.json，对照 joint-ready.json、night-ready.json 里相同文件的摘要，复算构建目录各自的 TinyVideo.exe、Rightpad.Face.Natural.dll、观察程序 DLL，共六个文件。用本机 ildasm 读取指令，不运行它们。[历史文件与源码核对](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/history.csv)中 Current 对源码表示当前文件和该次记录相同，对二进制表示构建文件与当时清单相同。历史退出报告均有完整释放与凭据未变记录。本轮未检查任何运行实例。

- [单档编译](../tools/Test-FaceJointWatch.ps1)和[三档编译](../tools/Test-FaceNightWatch.ps1)的采集端均为 x64 .NET Framework，均定义 JOINT_WATCH、WINRT_BRIDGE，三档增加 NIGHT_WATCH。两个 .NET 10 观察工程以 capture 别名引用 Natural，各自链接同一批 ExposureStudy 读数源码。观察端不定义 WINRT_BRIDGE，WinRT 读帧发生在采集端。旧版与新版的 ExposureReader、Bridge、Readings、RateStudy、Measurements 源码摘要分别一致。TinyVideo、JointWire、Camera/Program、PersonalIngress、WatchFeed、JointStudy 有变化。
- [方法对照](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/method-comparison.csv)中 SameIL 按反汇编方法文本比较，同名重载合在一起。两版 ReadFrame、ReadMetadata、Lookup、数值校验、控件读取、Pack、Unpack、Samples.Add 和 Read 等一致。完整 Open、Write、ReadJointAsync、WatchFeed.Source 及 JointStudy.Capture 都有变化。另取两个片段，把指令和跳转地址换成相对片段起点的偏移再比。采集端从调用 CheckFormat 到调用 StageBitmap，统计端从调用 RateStudy.Add 到调用 FieldMeter.Add，均一致。这个结果针对具体片段，不包含片段外的分支与被调用方法的全部行为。
- 两次记录均经过预览、确认、控件、计时与正常关闭。只要有控件包便可记录 Controls，不能据此断定帧属性齐全。历史日志只保留 READY 的受限字段。[单档过滤](../windows/Rightpad.Face.JointWatch/Program.cs)及[三档过滤](../windows/Rightpad.Face.NightWatch/Program.cs)均去掉原始协商分数及编码等字段。无法还原当时选中的是 VideoRecord 还是 VideoPreview、是哪种源编码或转换后帧的具体描述。更早的 [P3f](T10_PERSONAL_CHECK_P3F.md) 确认过 NV12，不能代入这两次。

## 读数沿途会在哪里丢失

1. [TinyVideo](../tools/Rightpad.Face.Camera/TinyVideo.cs) 优先选满足当前 UHD 档位的彩色 VideoRecord，其次是 VideoPreview。按 NV12、YUY2、MJPG 或 MJPEG、RGB32 或 BGRA8 排序，请求 BGRA8 输出。两版实际编译的选源谓词、编码排序和转换格式读取相同。60 档允许 60、60000/1001 与 59.94。新三档为各档独立进程和 19、20、21 号握手，旧单档为 15。第一档在后续切换前已结束，不能把第一档的缺值归因于之后的换档。
2. [帧请求](../tools/Rightpad.Face.Camera/JointWire.cs)预览用 16～18，确认后用 32～34。确认前不读帧曝光与控件。确认后的请求先读交付帧属性，再取软件位图，最后按上限每秒一次独立读取控件。第一档由本人确认，后两档在各自新预览后内部确认。请求已经是 BGRA8 输出，即使程序在访问位图之前读取属性，也不能由此判断上游转换是否保留了所有元数据。[微软 CreateFrameReaderAsync 文档](https://learn.microsoft.com/en-us/uwp/api/windows.media.capture.mediacapture.createframereaderasync?view=winrt-26100)说明指定输出子类型的重载返回副本，未据此推断发生了字段丢失。
3. [ExposureReader](../windows/Rightpad.Face.ExposureStudy/ExposureReader.cs)读取 MediaFrameReference.Properties 的 CaptureMetadata 子表，再查曝光时间、ISO 和增益键。层次与[微软 WinRT 示例](https://github.com/microsoft/Windows-Camera/blob/master/Samples/ExtendedControlAndMetadata/WinRT_ExtendedControlAndMetadataSample/README.md#mediaframereferenceproperties)相符。本机 Windows SDK 10.0.26100.0 的 mfapi.h 1526～1531、1569～1582、1628～1631 行的四个 GUID 与现行代码一致。头文件曝光时间注释为 UINT32，[微软捕获属性表](https://learn.microsoft.com/en-us/windows-hardware/drivers/stream/mf-capture-metadata)列 UINT64，单位 100 纳秒。现有代码兼容两种无符号表示，转毫秒后保留大于 0 且不超过 1000 的值。ISO 仅接受除 0 和最大值以外的 UINT32。不会根据数字看似合理就接受错误类型。
4. Properties 访问抛错会使整帧元数据为空。子表缺失、访问抛错、投影类型不符也可能两项都空。进入子表后字段分别处理，一项异常不应抹去另一项。现有空值没有分原因。微软将这两项列在 Preview 与 Still，并说明预览和视频元数据按可用性尽力提供。选源优先级值得查，仍不能据此断定当时使用了哪条流，或设备没有能力。
5. [读数封包](../windows/Rightpad.Face.ExposureStudy/Readings.cs)用 80 字节表示帧信息，独立可选 58 字节表示控件。[接收端](../windows/Rightpad.Face.Camera/Program.cs)三档新增帧率、票据及控件时间校验，错包会失败。[WatchFeed](../windows/Rightpad.Face.JointWatch/WatchFeed.cs)在交付槽内同步解包。[JointStudy](../windows/Rightpad.Face.JointStudy/JointStudy.cs)排除预热、源时间缺失与重复，仅对时间有效的帧分别累积曝光和 ISO，同时具备才计入联合数。是否定位到眼睛不影响这项统计。
6. [旧版曝光页](../windows/Rightpad.Face.JointStudy/Panel.cs)中间列为逐帧中位数和有效个数，右列为末次控件，两者并排。保留本人明确反馈，不能从技术日志恢复数字、两项是否同帧、出现在哪一秒或覆盖多少。新版[首页及详情](../windows/Rightpad.Face.NightWatch/ReportView.cs)与[主动摘要](../windows/Rightpad.Face.NightWatch/AssistantSummary.cs)分工不同。[70% 条件](../windows/Rightpad.Face.NightStudy/Limits.cs)影响概括和首页，摘要的 ms 和 ISO 各自取中位数。[回传接收规则](../tools/NightWatchSummary.ps1)完整核对原行，未将低覆盖读数改成缺失。按当前代码，已提交摘要两项均为缺失可缩小到统计窗口的有效帧中两者各自都没有获准数值。单独的配对数为零无法得出同样结论。

## 纯构造验证

[独立工程](../windows/Rightpad.Face.FrameMetadataStudy/Rightpad.Face.FrameMetadataStudy.csproj)通过[专项脚本](../tools/Test-FaceFrameMetadataStudy.ps1)调用 Invoke-Development.ps1 的 NewTask。用本机便携 SDK 10.0.404、Visual Studio 18 的 MSVC、Windows SDK、Framework 及空包源，单节点 Release。独立复跑须使用新的 rN，不能复用记录过的任务目录。脚本会校验本轮所链接的旧源码与三档 r2 清单。

- [NativeMaps.cpp](../windows/Rightpad.Face.FrameMetadataStudy/NativeMaps.cpp)用系统头文件的键、原生 C++/WinRT 双层视图、PropertyValue 标量和一组系统 MediaPropertySet 子表构造输入。对比以往托管 Dictionary 的验证，这次还实际经过原生映射到 Framework 的投影。[Producer](../windows/Rightpad.Face.FrameMetadataStudy/Producer.cs)用两套编译条件分别验证 12 组原生表与 3 组异常注入，调用原始 ReadMetadata。分类辅助函数只在固定构造表上重复读取。完整、单项、类型不符、无子表、空子表、错误层级、非法值与局部抛错均符合预期。[单档投影](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/joint-projection.log) · [三档投影](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/night-projection.log)
- 两个构造进程使用当前 JointWire 各自的单档和三档分支。每组生成一个预览包、1 秒预热、15 秒单档统计或 4 秒三档统计。成对的 60 档从预览到前 4 秒统计结束逐字节相同。[离线读取](../windows/Rightpad.Face.FrameMetadataStudy/Offline.cs)对生成的数字包调用提取的原 ReadJointAsync 代码，WatchFeed 仅重定向命名空间至[模拟入口](../windows/Rightpad.Face.FrameMetadataStudy/FakeIngress.cs)，之后进入实际 JointStudy、NightSegment、Limits、AssistantSummary 及 PowerShell 回传验证。只提供空白内存和末次无脸回包，不执行眼区算法。确认、时钟与槽位为模拟，未运行窗口、真实管道、硬件、驱动、MediaFrameReference.Properties 访问器或取景进程。旧单档测试使用当前保留的单档分支，旧二进制只做静态对照。

| 构造情形 | 结果 |
| --- | --- |
| 全程有效 | 15 秒单档 900 对。4 秒三档各 240、200、120 对。构造帧数值与控件不同，摘要保留帧值。 |
| 只有统计首帧或 4 秒内最后一帧有效 | 低于覆盖要求，两个单项中位数仍可见。 |
| 曝光和 ISO 交替出现 | 4 秒 60 档各 120 次，同帧为零，两个中位数仍可见。只有一项时另一项仍缺失。 |
| 只在预热期有值，或只在源时间重复、缺失帧有值 | 两类都不会进入有效帧测量。后者每档的有效分母减少两帧。 |
| 从统计满 4 秒才有字段 | 60 档的 15 秒窗口收到 660 对，三个 4 秒窗口全空。这是构造反例，不能估计真机开始提供字段的时间。 |
| 无子表、预热后无读数、4 秒以后才有读数、交替出现各种无效字段 | 四种情形产生完全相同的三档摘要。只有读取处能区分其中的具体失败。 |
| 自动标志及控件值完全相同 | 一组帧字段齐全但无接近帧周期现象，另一组虚构的 15.75 毫秒和 ISO 6400 仅 60 档被判为接近帧周期且 ISO 高，还可以出现全缺失。自动标志无法单独推出实测快门或 ISO。 |

[首轮失败](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r1/evidence/study-build.log)为隔离生成文件缺少显式可空上下文，补齐后 [r2](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r2/evidence/study-check.log) 通过 40 段。补充相对偏移片段、不同缺失机制同摘要与自动标志反例后，[r3 构建](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/study-build.log)零警告零错误，[48 段检查](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/study-check.log)和[12 组回传、取消、重复拒绝](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r3/evidence/summary-check.log)通过。仅用构造摘要测试纯接收函数，不启动旧脚本入口。

[r4 独立复跑](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/study-check.log)与 r3 的两份构造包、输入清单、历史核对、方法对照、两份投影日志、统计与摘要检查逐文件一致。复算 r4 的 [49 个输入](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/inputs.json)和 [14 个输出](C:/rightpad-artifacts/test-results/20261227-face-framemeta-r4/evidence/outputs.json)，未发现变化。以下复跑示例仅在该编号空闲时使用，须由脚本准备隔离编译文件。

```powershell
.\tools\Test-FaceFrameMetadataStudy.ps1 -Task 20261227-face-framemeta-r5
```

## 夜间亮度和下一步

[厂商规格](https://www.obsbot.cn/obsbot-tail-2-series-4k-ptzr-live-production-camera/specs)列出 ISO 100～6400，最长快门受帧率限制。[厂商常见问题](https://www.obsbot.cn/obsbot-tail-2-series-4k-ptzr-live-production-camera/faq)说明光圈会随焦距改变。30 帧的时间预算较长，实际快门是否用到额外时间仍未知。已有观察顺序固定，三档都为自动，之前[手动设置的历史快照](T10_IMAGING_P3U.md)不能充当同一时刻自动档的实际读数。保留 60 主线与 30 夜间候选。不能用眼区亮度反推曝光量或将暗侧差异直接归因于测光策略。

下一步建议仅先设计单档分段诊断。若以后另获明确许可，首选一次 4K60、无需刻意动作，同一条流分 1 秒预热、前 4 秒与后 11 秒。仅确认后开始计数，优先无模型。控制查询保持独立。用同一次属性访问分别累计取帧、有效源时间、访问失败、子表不存在或类型不符、两个键各自的缺失、异常、类型、非法值、有效次数和同帧次数，核对封包前与接收统计数量。另记流类别、协商编码和交付格式类别，不收集设备标识、未知键、逐帧原值或图像。这样能判断是否与时间窗口、投影或统计筛选有关。若整段交付帧都无子表，仍需区分驱动、流类别和格式转换，不能直接认定相机不支持。

现有摘要不扩容。若以后另批回传，仍由本人主动一键选择、可不发、确认正常释放后才交付，不要求记数或截图。单档读数检查仍无法回答自动与手动的因果差异，后者另需同场受控对比。本轮未准备或启动此类观察。
