# P3 第五部分 · Tail 2S 一次性预览

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3d 模型通信](T10_PERSONAL_WORKER_P3D.md) · [本次取景日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-view.log)

**本人选 A。已完成一次新窗口的真机预览及退出验证，本次授权已用完。** 本入口只取视频并在本人桌面显示。没有打开麦克风、启动 Python 或 MediaPipe、调用寻影大师、调节变焦或云台、做闭眼实验、生成个人逐帧数据、建立训练集、训练或接键。没有改动日常 F7、手机或 Steam Input。未保存或读取真人截图。单眼判定验收仍为 DEF。

## 本次实测

| 项目 | 结果 |
|---|---|
| 机位与方向 | OBSBOT Tail 2S Camera，保留原变焦，软件向左 22°，软件不镜像 |
| 格式 | 3840×2160，60/1，NV12，工作端交付 BGRA，通过匿名共享内存传输 |
| 采集 | 首帧约 1048 ms，30.120 秒内 1807 帧，源和接收均为 59.96 帧/秒，最长采集间隔 39.4 ms，没有相邻像素完全重复或缺失设备时间戳 |
| 窗口 | 首末更新相距 29.993 秒，写入预览 691 次，约 23 次/秒，最大间隔 62.5 ms。只显示最近可用的 640×360 图，不以刷新次数代替采集帧率或屏幕实际呈现次数 |
| 结束 | 约 30 秒限时结束，窗口内未点「画面正常，结束」。采集端的 userStop 表示收到停止信号，不能推断具体是哪种按钮。确认释放、没有强制停止、退出码 0。另核实本次采集 PID 1328 已消失，该任务预览宿主剩余 0 个 |
| 本人反馈 | 本人在预览结束后回复 **A，方向正确，双眼都在画面内，预览够流畅**。本次预览通过本人体验验收。可以沿用该机位和预览方式，无需重复本场。此反馈只评价预览，不代表识别验收，也不授权再次取景。 |

## 程序和隔离

- [开发入口](../tools/Invoke-Development.ps1) 新增 TestFacePersonalPreview 和 ViewFacePersonalPreview。前者使用全新本地任务，依次复测 P1 至 P3c、[无设备视频测试](../tools/Test-FaceCamera.ps1)和[独立预览验证](../tools/Test-FacePersonalPreview.ps1)。单独复制四个托管项目的运行文件及本次编译的 TinyVideo.exe 到 candidate/personal-preview，不包含模型或 Python。验证前后核对[173 项清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-files.json)。
- [预览入口](../windows/Rightpad.Face.PersonalTail/Preview.cs)区分图案和一次性预览。正式取景限本次通过核验的候选，检查同一交互桌面、当前唯一 Tail 2S 名称、VID_3564、PID_FEFD、MI_00 及设备实例。由[原视频工作端](../tools/Rightpad.Face.Camera/TinyVideo.cs)再次匹配完整 WinRT 路径。新建专用目录并独占创建零字节 used 标记，禁止重复使用。已使用任务不得重新打开相机。
- [视频路径](../windows/Rightpad.Face.PersonalTail/PreviewFeed.cs)只保留共享内存、缩小、转正和预览。沿用原视频进程的停止应答和退出检查。[桥接](../windows/Rightpad.Face.PersonalTail/TailLink.cs)在预览时不创建判定回放，拒绝启动测量和接收样本。[窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)复用原有按钮和显示缓冲，[首页](../windows/Rightpad.Face.PersonalWindow/ObservationWindow.xaml.cs)只显示对应说明，不显示模拟资料选项。
- 仅本人点击开始。等待点击最多 5 分钟，首帧等待最多 16 秒，显示最多 30 秒。可以点「画面正常，结束」或「停止预览」。确认只结束预览，不进入观察。切换窗口、最小化、关闭、长时间无新帧或界面停止响应时停止。先清空画面，等采集端退出后显示结果。界面外另有限时保护。
- 本轮五个托管项目编译零警告、零错误。[视频构造回归](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/camera-offline.log)包含错误尺寸和阻塞回收。[四场跨进程彩色图案检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-pattern.log)覆盖确认、手动停止、失焦、界面不再响应。四场均收到退出应答，未强制终止。已查看[构造首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-pattern/home.png)、[彩色图案](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-pattern/preview.png)及[结束页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3e-r1/evidence/preview-pattern/stopped.png)。这些图均来自无设备测试。

## 后续边界

P3d 已单独验证构造图与真实模型。P3e 已单独验证真人预览与真机释放。新程序尚未验证真实画面和模型同时运行时的定位、测量、及时性或释放。不能从此次预览推断眼部识别效果。以后如获准继续，优先做短时间的自然观看检查，先不提示动作、不保存样本。真实取景、样本保留与训练按各自授权处理。
