# P3t 右眼信号单次观察

2026-12-26。本人选 A。隔离验证通过后，使用 Tail 2S 完成一次 38 秒观察，采集与官方 CPU 模型均已正常退出。**技术记录只确认流程完成，亮灯、误报、漏报、舒适度和及时性待本人反馈。** 无按键输出，三排本人结论仍为 DEF。此次取景授权已用完。

## 入口与退出保护

[开发入口](../tools/Invoke-Development.ps1)增加 TestFacePersonalRightWatch 和 ViewFacePersonalRightWatch。[核验脚本](../tools/Test-FacePersonalPreview.ps1)限定独立 P3t 任务和本机产物根，核验程序、模型运行环境、构造记录和凭据。[专用入口](../windows/Rightpad.Face.PersonalTail/RightWatch.cs)先用生成画面验证，再离线复核运行包。真实入口在显示窗口前独占创建所有 P3t 修订共用的空标记。关闭、取消、定位失败均不自动重来。不得清除标记重开。

- [窗口](../windows/Rightpad.Face.PersonalWindow/RightObservation.cs)沿用 [P3s 判法与观察流程](T10_PERSONAL_RIGHT_P3S.md#观察流程)。只有点击「开始预览」才启动模型和采集。预览确认限时 60 秒，点击「方向正确，开始」后最多等 15 秒，连续四次合格才开始 38 秒正式计时。先自然看屏幕 8 秒，再打乱四段各 7.5 秒的顺序。右眼两段、左眼一段、自然观看一段。左眼用于检查是否误报成右眼。实际动作提示可以跳过。
- [窗口生命周期](../windows/Rightpad.Face.PersonalTail/Preview.cs)保留失焦停止和等待释放。首页、停止后的回答页和结果页各自最多停留 5 分钟。采集和模型均正常退出才可进入回答或结果。没有足够的动作测量时不要求回答。切换窗口会清空结果。
- [测量通路](../windows/Rightpad.Face.PersonalTail/RightLink.cs)沿用独立右侧判断与原间距对照。只在内存中处理，未写入图像、眼部测量、曲线、提示顺序、亮灯或比较结果、本人回答。真实日志只保留启动、退出和流程完成状态。未读取历史个人样本，旧资料的期限和读取边界不变。

## 隔离验证

任务 `20261226-face-personal-p3t-r1`。五项构建均为零警告、零错误。[右眼构造](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/right-check.log)通过 28 组、5,838 帧数字核对和 16 种窗口流程，包含停止、失焦、静默、漂移、中断、退出异常和回答页清空。

[模型工作端](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/personal-worker.log)、[构造预览](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/preview-pattern.log)和[联合检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/check-pattern.log)通过。[P3t 专项](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/right-pattern.log)使用 3840 × 2160、60 帧源的无脸生成画面和本机官方 1.4.0 模型，VIDEO 模式、CPU。开场等待 15 秒后按预期停止，未开始正式计时、未出报告、未建立记录，两个进程均正常退出。[离线复核](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/right-proof.log)通过。构造画面的速度不能代表本人观察时的识别延迟。

## 单次运行与边界

[真实运行技术记录](C:/rightpad-artifacts/test-results/20261226-face-personal-p3t-r1/evidence/right-view.log)确认 TailUhd60、3840 × 2160、官方 1.4.0 VIDEO CPU。采集进程 23156 和模型进程 9720 都确认退出，未强制终止，退出码均为 0。窗口返回后复核两者均无残留。运行前后清单通过，真实工作目录只见通用字体索引，单次标记长度为 0。

`PASS P3t released complete` 只说明正式计时走完并正常释放。不能推断每个提示都已显示、动作都已完成、本人已看见结果或识别合格。后续先听本人实际感受，不要求复做。本次未训练、接键、部署、操作 Git 或调整云台、变焦、麦克风、手机、日常 F7 或 Steam Input。
