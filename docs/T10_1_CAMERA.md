# T10-1 · OBSBOT Tiny 3 独立取景

后续进展见 [T10-2 真实单人模型自然观察](T10_2_NATURAL.md)。以下为 T10-1 当时记录。

2026-12-15，Windows x64。已完成实际打开、取帧、关闭重开和一次限时桌面预览。**本人确认 r3 画面清晰、取景合适，但上下颠倒。r4 本人验收通过，画面正立、左右自然。** 没有将相机连接到 [T09 模型观察](T09_OBSERVATION.md)或任何按键路径，未开始 T10-2。

## r4 方向修正

原测试能验证像素排列，无法知道床头实际景物的上下方向。本人确认摄像头在屏幕上方，屏幕面朝下对着床面，OBSBOT 官方软件预览同样倒置。屏幕朝向不能单独确定相机机身是否倒装，也不能据此推断画面顶边朝床头还是床尾。[Tiny 3 说明书](https://cdn.accentuate.io/15604572586371/1769617200089/OBSBOT_Tiny_3_User_-Manual_EN_v1.0.pdf?v=1769617200089#page=5)区分向下拍摄和倒装拍摄。相机安装方向和卧姿之间的相对角度可能影响画面，具体成因未核实。独立取景管理端读取完整紧密排列的 BGRA 帧后，将整帧旋转 180° 再发布。只在本工具生效，不改相机、系统或其他程序。原来的镜像按钮只负责左右对调。若只希望相对 r3 上下翻转、左右保持不变，开启镜像即可比较。后续接模型时需单独验证源图方向和本人左右，只对输入转正一次，不把显示镜像传给模型。

[r4 构建](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-build.log) · [文件清单](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-files.json) · [离线结果](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-offline.log)。合成四角色块在发布后、WPF 显示和镜像开关往返均符合预期，设备筛选、异常长度和阻塞恢复回归通过。[r4 实际取景](C:/rightpad-artifacts/test-results/20261215-191449-598-face-t10-1-r4/evidence/camera-view.log)使用同一构建，Tiny 3 实际协商 1280 × 720、NV12、30/1。35.014 秒收到 1,052 帧，30.02 FPS，最大取帧间隔 34.7 毫秒，首帧 553.4 毫秒。WPF 更新 1,042 次。窗口自动关闭，采集进程 16292 正常应答并退出，退出码 0，复查无残留。未保存个人影像。日志不能判断实际方向和本人镜像偏好。

## r3 实测

Windows 枚举到状态正常的 OBSBOT Tiny 3 StreamCamera，USB VID 3564、PID FF02、接口 00。三个独立进程均核对设备，实际协商 NV12、1280 × 720、30/1。所选彩色视频源列出 86 个格式条目，含 720p60、1080p30 和 1080p60。这三个规格仅枚举，未实测。未改云台或曝光设置。

| 阶段 | 收到帧数 | 首末帧间隔 | 收到的帧率 | 最大取帧间隔 | 启动到首次取帧¹ | 采集进程 |
|---|---:|---:|---:|---:|---:|---:|
| [首次打开](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-probe.log) | 122 | 4.033 秒 | 30.01 | 34.3 毫秒 | 610.1 毫秒 | 27292 |
| [关闭后重开](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-probe.log) | 91 | 3.000 秒 | 30.00 | 34.4 毫秒 | 595.6 毫秒 | 2484 |
| [桌面预览](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-view.log) | 1,052 | 35.014 秒 | 30.02 | 35.2 毫秒 | 512.7 毫秒 | 25028 |

¹ 从管理端创建子进程后开始计时，到工作端取得首个帧引用为止。帧率按相邻帧数与工作端取帧时间计算，三次按源时间戳计算均为 30.02 FPS。以上不含显示器出图时间，也不能代表游戏中或推理时的延迟。

预览提交给 WPF 位图 1,044 帧，约 29.8 次/秒。只取最新画面，收到的 8 帧未单独提交显示。计数不能证明每帧在显示器上可见，也不能代替本人判断画面。程序在内存抽样检查明暗差异和变化，只记录是否存在。变化也可能来自噪声。未检查人脸内容。三次都收到停止应答，未强制结束，退出码均为 0。预览计时结束自动关闭，复查 TinyVideo 进程为 0。实际手动提前关闭、抢占、拔线和长期负载尚未实测。

## 实现和限制

- [TinyVideo](../tools/Rightpad.Face.Camera/TinyVideo.cs) 用 Windows MediaCapture，仅视频、独占控制。名称和 USB 前缀必须同时唯一匹配，初始化后复核完整设备 ID。匹配失败、设备忙或格式不符就终止，不按序号打开其他相机。只在本次会话选格式。独占模式可能与其他相机应用冲突。
- [管理端](../windows/Rightpad.Face.Camera/Program.cs)仅复用 [LocalWorker](../windows/Rightpad.Face.Manager/LocalWorker.cs) 的本机管道和 Windows 作业对象。核对两端进程、格式、长度和时序，单次请求一帧。异常和超时只回收本任务的子进程。关闭时清空本地待画帧，正常停止等待工作端释放读取器和采集对象再确认。
- [独立窗口](../windows/Rightpad.Face.Camera/Finder.cs)不主动激活、不置顶，原图等比显示。镜像只改显示，支持左键立即关闭。刷新时清除已过 250 毫秒的画面，最小化也清屏。窗口最小化不停止本次计时采集。本工具只作限时取景，不应作为正式预览管道。全尺寸 BGRA 拷贝量约每秒 111 MB，未评估与游戏、推理并行的代价。
- 该项目没有模型、模拟器、接收器或输入后端依赖。未请求音频，未保存或上传个人帧、截图、录像和像素摘要。未检查系统级转储、交换文件或其他应用。未操作手机、日常接收器或 Steam Input，未改系统和网络设置，未执行 Git 操作。

## 构建与证据

1. 首次 PnP 查询受执行环境权限限制，随后同一只读查询成功。[r1 管理端构建](C:/rightpad-artifacts/test-results/20261215-190915-438-face-t10-1-r1/evidence/camera-build.log)缺少 System.IO，在独立项目内补齐。[r2 工作端构建](C:/rightpad-artifacts/test-results/20261215-190925-513-face-t10-1-r2/evidence/camera-worker-build.log)引用的扩展需要合并版 Windows.winmd，本机只有分拆元数据。改用系统自带的异步完成回调和 DataReader。
2. [r3 构建](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-build.log)使用已有 .NET SDK 10.0.404、空还原源、WPF、Framework64 和系统 WinMetadata。Roslyn 编译工作端成功时无输出。[SHA-256 清单](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-files.json)含五个源码或项目文件和五个产物，运行后复查全部相符。[离线测试](C:/rightpad-artifacts/test-results/20261215-190959-652-face-t10-1-r3/evidence/camera-offline.log)覆盖选错或多台同款拒绝、原图与镜像上下左右、越界长度、模拟卡住回收和新工作进程恢复。离线故障场景主动回收属于预期。未重跑 T09 的 458 项，原共用源码未改动。
3. [开发入口](../tools/Invoke-Development.ps1)转入[专用脚本](../tools/Test-FaceCamera.ps1)。复测时先设置当前 PowerShell 进程内的 SDK 路径并使用新任务。以下命令只做离线测试。

```powershell
$env:DOTNET_ROOT = 'C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$id = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t10-1-retest'
.\tools\Invoke-Development.ps1 -Action TestFaceCamera -Task $id
```

两项硬件操作会打开真实相机，按当轮授权单独执行。使用同一已通过离线测试的任务标识，分别选择 ProbeFaceCamera（两次短采集）或 ViewFaceCamera（一次约 35 秒的本机取景）。脚本检查清单并拒绝覆盖同名日志。旧任务的通过记录不授予再开相机权限。

## 本人验收和下一步

保持原卧姿、呼吸机面罩、灯光和小米控制方式。本人选择 A，确认取景合适、上下和左右正常。当前设备和摆位沿用旋转 180°、默认不镜像。无需抬头、摘面罩或反复练习。

另行授权后，建议 T10-2 先适配真实单人非空结果和同帧预览。使用已选官方原版模型，仅观察自然状态下五项信号和局部可见性。无法可靠判断的部位标为待定，避免把面罩呼吸起伏当作下巴动作。持续检查零模拟贡献、无真实输出、可立即停止和释放。本人疲劳或小米操作受影响立即停止。
