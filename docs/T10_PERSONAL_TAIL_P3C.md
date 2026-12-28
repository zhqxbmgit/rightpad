# P3 第三部分 · Tail 2S 观察链路接入与隔离验证

2026-12-26 · 停在 P3c · 已编译真实接口，实际运行仅用构造来源

[当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3b 窗口](T10_PERSONAL_WINDOW_P3B.md) · [最终回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/personal-tail.log)

**本人选 A 接入现有 Tail 2S、4K 分析和官方模型链路，先做隔离验证。** 本轮没有打开摄像头、调用麦克风、操作寻影大师或镜头、运行 Python、加载模型、生成真人取景许可、保存个人序列、训练或接键。日常 F7 和 Steam Input 未动。真实体验仍为 DEF。没有测得新的本人准确率、真实性能或游戏手感。

## 现在能走到哪里

[新接入项目](../windows/Rightpad.Face.PersonalTail/Rightpad.Face.PersonalTail.csproj)单独引用已有采集、数字回放和窗口项目。为避免原版与离线版同名类型混用，采集程序集使用单独别名。原 P3b 模拟程序继续只引用数字项目，不加载采集程序集。

- **真实接口已在源码中连接并通过编译。** [TailLink.PrepareObservation](../windows/Rightpad.Face.PersonalTail/TailLink.cs)创建仅内存的观察窗口。开始预览才会请求 [Session.ObservePersonal](../windows/Rightpad.Face.Natural/Session.cs)。继续使用 TailUhd60、UhdSlots、原工作端握手、RFE1 及 RFJ1、图像摘要和原有进程退出检查。原 [natural.py](../tools/Rightpad.Face.Worker/natural.py) 保持官方 Face Landmarker 的 CPU 单线程 VIDEO 路径。没有改成 GPU 或训练其他模型。
- **当前没有发布真人启动入口。** 本轮新程序 [Main](../windows/Rightpad.Face.PersonalTail/Program.cs) 只接受构造验证参数。没有打包 TinyVideo.exe、Python 环境或模型，也没有开启真人资料读写。以后真机观察需要当轮许可、新任务的依赖与版本核验、工作端准备和独立的一次性启动流程。不得使用旧观察凭据。
- **预览和测量分离。** 沿用 [TailFraming](../windows/Rightpad.Face.Natural/TailFraming.cs) 当前机位预设向左 22°，不镜像。3840×2160 BGRA 每 2×2 像素取平均，缩到 1920×1080 后转正。预览仅向窗口交付可替换的 640×360 图，不向个人会话交付动作样本。预览超过 250 ms 拒绝确认，确认后清空显示缓冲，只有晚于确认的采集时刻才能进入观察。当前接入限定此方向，实际机位变化需重新核对。
- **只分析同一帧。** [UhdSlots](../windows/Rightpad.Face.Natural/UhdSlots.cs) 在持有读槽时核实原图内存、原始帧号和采集时刻。最新已发布帧可以前进，不替代当前槽号。模型请求序号独立连续。摄像头在两次推理之间多交一帧不构成模型丢包。仍按采集间隔检查中断。
- **数值接口。** [PersonalIngress](../windows/Rightpad.Face.Natural/PersonalIngress.cs) 在释放读槽前调用既有分辨率与光学校验。用 [TailPixels](../windows/Rightpad.Face.Natural/TailPixels.cs) 的逆变换和暗带扫描、[TailMotion](../windows/Rightpad.Face.Natural/TailMotion.cs) 的内中外局部边缘测量。原始 4K 画面只在当前帧同步处理。每眼保留闭合分数、眼宽、暗带百分比、分区上下边缘与有效位，以及眯眼分数、模型眼宽和三处有符号间距。亮度、对比度、边缘强度来自模型输入画面的光学回包。原图位置只在内存用于连续性检查。负间距和缺失分开，缺测不补成零。
- **共用测量。** [TailLink](../windows/Rightpad.Face.PersonalTail/TailLink.cs) 按原始时钟换算相对采集、测量、送达时刻。同一份 Sample 喂给 P1 的原 A4、左 L3＋右 A4、第五版。接入路径与 P3a 的构造资料存储完全分开。没有可靠视线量和目标身份连续性证明，未伪造 P2 所需输入，P2 两个试验副本仍留在构造对照。丢脸、无法定位、眼序错误、时序异常和明显位置跳变中止该链路。位置连续不能证明身份。
- **停止与复核。** [窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs) 只允许单场，预览最多 60 秒，确认方向后约 50 秒，观察阶段不刷新预览。首提示前检查原始测量覆盖，六个提示仍在同一位置。记录的是 UI 更新时刻，真实显示误差尚未验证。关闭、失焦、停止或信号长时间不足时终止。先撤销新测量，再等待工作任务完成。异常释放不进入正常确认页。完成时还检查最近一次有效双眼测量，末尾测量过旧则丢弃。该保护可能遇到临近结束时自然眨眼而放弃整场，真人阶段需关注。仅显示测量覆盖，不评定动作准确率，确认或退出清空临时数字。没有接通个人配对、保留、训练或按键。

## 验证和证据

在仓库根目录、配置本机 SDK 10.0.404 的 PowerShell 进程下，以新任务执行。使用空本地包源。该入口不运行含真实模型的 TestFaceTail，也不调用摄像头程序。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-personal-p3c'
.\tools\Invoke-Development.ps1 -Action TestFacePersonalTail -Task $task
```

[开发入口](../tools/Invoke-Development.ps1) · [验证脚本](../tools/Test-FacePersonalTail.ps1) · [构造流程](../windows/Rightpad.Face.PersonalTail/Program.cs)

| 实测项目 | 本轮结果 |
|---|---|
| 合成双眼图 | 内存生成 4K 轮廓，实际经过匿名共享内存、缩小、旋转、预览及原图测量。模拟的是两块眼部测试图。[预览离屏图](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/tail/native-fixture.png)不代表真实取景效果 |
| 同帧和方向 | 摄像头构造第 4 帧对应模型请求 1。读槽持有时再发布第 5 帧，原槽仍为 4。左、右眼宽 244、280 像素，暗带占眼宽 21.31%、10.36%，两侧三区掩码都为 7。原版三路与同一帧重新回放一致 |
| 回包与拒绝 | 使用人工生成的模型回包，调用实际解码检查。交换左右、旋转方向错误、异帧原图、错误摘要、请求序号、时间不符、无脸、重复和停止后迟到均未进入正常路径。另复测原有缩小、共享内存清零、运动和亮灯构造用例 |
| 三场时序 | 在一组原图测量值上重复构造时钟，每场 2500 份数字、六次提示。第一场延迟退出成功后再确认，第二场退出失败不确认，第三场最后六帧缺右暗带不确认。[提示离屏图](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/tail/cue-fixture.png)。这些数字不代表 7500 帧真实图像处理或推理吞吐 |
| 隔离限制 | 本轮无真实相机生产进程、跨进程相机传输、命名管道工作端、模型推理、真实桌面操作或设备释放验证。构造现场只有两张离屏界面图和任务日志，未生成任何本人样本 |

- [r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r1/evidence/window-build.log) 因关闭调度未等待而被严格编译拦截，已改为等待关闭操作。[r2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r2/evidence/personal-tail.log) 通过主链与两场退出对照，复查后加入测量新鲜度与末尾缺测检查。
- r3 [采集工程构建](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/Rightpad.Face.Natural-build.log)和[接入工程构建](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/Rightpad.Face.PersonalTail-build.log)及数值、窗口工程均零警告零错误。核对 [138 份文件](C:/rightpad-artifacts/test-results/20261226-face-personal-p3c-r3/evidence/tail-files.json)。P1～P3a 九份关键结果及 P3b 七张固定页面与 P3b r5 一致。窗口测试目录无样本残留。

**建议下一步。** 如本人同意，先在无摄像头的独立验证中用已有本机官方模型及构造画面核对真实工作端握手、管道传输、无脸返回、停止和进程退出。随后再安排一次单独获准的 Tail 2S 真人观察。没有真实数据保留授权时不保存个人序列。
