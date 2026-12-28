# T09-5 实时预览链路隔离验收

2026-12-15，Windows 11 x64。预览传输和离屏 WPF 组件已与 [T09-4 单人模拟链路](T09_4_SINGLE.md) 一起验证。数据来自独立 Python 标准库替身。测试使用蓝橙色块、活动白条和帧号，没有真人图像。未加载模型、调用相机和麦克风、改动手机或正式接收器、接入真实按键、改变 Steam Input 或系统设置。未执行 Git 操作。

## 用户能感受到的行为

- 保留预览默认打开、30 FPS，另可用 5、10、15、60 FPS。档位只限制预览上限。识别速度、采集速度和显示速度分别计数。启动时也可按已选关闭状态运行。
- 隐藏或关闭预览立即撤销旧画面的显示与确认资格，停止请求后续图像。此前已发出的一个请求可能仍在返回，收到后丢弃。重新显示时只使用切换以后取到的帧。保持原有模拟贡献和识别状态。
- 预览跟不上时取最新一张，过期就清空，不连续补放。镜像只改变观看方向。框、画面和同帧标记一起变换，点击位置换回原图的归一化坐标，黑边不参与选择。
- 首次开启继续使用单人方案的稳定自动确认。失去原目标后，需要重新确认时，按钮按下时记录实际画出的候选，松开时允许画面更新，但必须仍是同一个连续目标。手指可以慢慢松开。隐藏、换目标、换代或画面过期都不能借用旧点击确认。预览本身没有产生按键的权限。

## 实现与隔离边界

1. [管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs)明确选择 StartPreview。原 v3 数值链路与预览各用一个本机管道，各有独立随机名称。沿用当前登录会话访问限制、拒绝远端、双向进程核对和独立作业对象。只有本轮预览入口复制[画面替身](../tools/Rightpad.Face.Worker/preview.py)。工作端在独立线程按请求生成对应帧的图案，无网络和磁盘图像中转。
2. [传输](../windows/Rightpad.Face.Manager/PreviewPipe.cs)采用固定 72 字节小端请求，核对魔数、版本、方向格式、会话、请求序号、取帧号、原始 QPC 取帧时刻、采集版、判定代次及预览代次。回应须匹配票据。源帧已覆盖时仅回缺帧标识。正常回应另有 24 字节布局和固定像素区。只接受 640 × 480 虚构源对应的 320 × 240 正向 BGRX 缩略画面，每行 1280 字节、总计 307200 字节。先验布局，再读固定缓冲区。不会根据对端声明的尺寸申请内存。
3. [管理端预览状态](../windows/Rightpad.Face.Manager/Preview.cs)最多一个未完成请求、一个等待读取的画面。三个可复用像素缓冲区分别供接收、等待和复制使用。像素复制及 WPF 绘制均在判定锁外。唤醒通知最多积压一次。替身保留最近 16 个虚构帧编号及时刻，按需生成可重复的像素，不保存图像队列。预览只读既有采集状态，不能推进采集、保活或推理。确认场景请求对应观测的原帧，其余优先最新采集，绝不用旧识别点装饰新图。
4. [离屏组件](../windows/Rightpad.Face.Preview/PreviewSurface.cs)使用 WriteableBitmap 和 WPF 绘制。界面主动拉取，工作端不向界面堆积绘图任务。单帧从取帧起 250 毫秒失效。界面线程完全卡住时，已绘制的像素可能暂时留在屏幕上，但不能当作有效证据，恢复刷新就清空或换新。未停用先前的目标、按键和失联保护。
5. 预览连接等待上限 2500 毫秒，单次往返上限 750 毫秒。损坏包、断管或超时时清空并隔离本次预览，原数值通道继续运行。正常关闭或隐藏后可原地恢复。协议故障后该次预览通道不再复用，须重开独立会话。识别故障、退出及手动停止仍由原管理端优先撤销模拟贡献。独立预览计时使用本进程内的等待对象，不修改系统计时精度。以上尺寸和期限均为本阶段工程参数。

## 证据与读数

| 隔离范围 | 结果 | 复核 |
|---|---|---|
| 画面通道、离屏绘制与异常 | [36/36](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/preview-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/manager-build.log) · [依赖](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/manager-dependencies.json) · [25 文件](C:/rightpad-artifacts/test-results/20261215-181528-246-face-t09-5-notify/evidence/manager-files.json) |
| 五项数值进程 | [23/23](C:/rightpad-artifacts/test-results/20261215-181606-158-face-t09-5-vs/evidence/vector-tests.log) | [22 文件](C:/rightpad-artifacts/test-results/20261215-181606-158-face-t09-5-vs/evidence/manager-files.json) |
| 原有独立进程管理 | [40/40](C:/rightpad-artifacts/test-results/20261215-181632-288-face-t09-5-mg/evidence/manager-tests.log) | [21 文件](C:/rightpad-artifacts/test-results/20261215-181632-288-face-t09-5-mg/evidence/manager-files.json) |
| 人工时钟、跟踪和判定 | [95/95](C:/rightpad-artifacts/test-results/20261215-181459-916-face-t09-5-stream/evidence/stream-tests.log) | [8 文件](C:/rightpad-artifacts/test-results/20261215-181459-916-face-t09-5-stream/evidence/stream-files.json) |

各组零警告、零错误，复算以上文件清单均匹配。后三组与 T09-4 最终通过项逐名对照。未改动原人工验证窗和 Core。本轮未重跑 T07 的 220 项，也未运行 TestFaceModel。

[传输用例](../windows/Rightpad.Face.Preview.Tests/Program.cs)在每档短时采样，计数从已接收第一张之后开始。以下数据只反映这次虚构源的实际进度，60 FPS 是上限，虚构源本身按 50 FPS 上限调度。

| 限速 FPS | 秒 | 采集 | 数值结果 | 收到画面 |
|---:|---:|---:|---:|---:|
| 5 | 1.107 | 51 | 36 | 5 |
| 10 | 1.109 | 50 | 36 | 11 |
| 15 | 1.105 | 50 | 36 | 16 |
| 30 | 1.111 | 51 | 36 | 33 |
| 60 | 1.101 | 50 | 36 | 50 |

- [显示用例](../windows/Rightpad.Face.Preview.Tests/DisplayTests.cs)使用真实 WPF 离屏位图，检查颜色、镜像、矩形、黑边、缩放、未绘制帧和旧点击。15 FPS 档连续 2.267 秒，收 34 帧，画 34 帧，约 15.00 FPS。只代表离屏绘制，不代表显示器实际呈现速度。
- 界面线程停止处理 750 毫秒期间，数值结果增加 24 次，覆盖旧画面 21 次。25 毫秒模拟单击晚处理 0.115 毫秒。预览卡住且子进程故意慢退出时，本地停止调用耗时 0.036 毫秒。两项都是单次管理端观测，不是硬实时上限。
- 预览持续更新时故意停止数值结果，仍触发推理超时并释放模拟按键。[管理端异常退出用例](../windows/Rightpad.Face.Preview.Tests/Orphan.cs)先核对嵌套测试作业与进程句柄，只结束本次创建的测试管理端，13 毫秒后观察到其与工作端都已退出。未测试真实相机句柄。
- 最终轮之前也保留了[数值复测](C:/rightpad-artifacts/test-results/20261215-181402-726-face-t09-5-vectors/evidence/vector-tests.log)与[原进程复测](C:/rightpad-artifacts/test-results/20261215-181428-411-face-t09-5-manager/evidence/manager-tests.log)。

## 失败与改进记录

| 阶段 | 结果和处理 |
|---|---|
| 首轮入口 | 任务 `20261215-180951-818-face-t09-5-transport` 的文件清单检查脚本有语法错误，构建前停止，仅有终端报错，没有测试日志。修正清单后重新开目录 |
| [第二轮构建](C:/rightpad-artifacts/test-results/20261215-181005-925-face-t09-5-transport-r2/evidence/manager-build.log) | 读取同帧位置的权限不足。改为对外只读，仍只有 Stream 内部能设置 |
| [传输 25/25](C:/rightpad-artifacts/test-results/20261215-181023-738-face-t09-5-transport-r3/evidence/preview-tests.log) | 普通延时下 30 FPS 档 1.102 秒只收到 23 帧。将独立预览限速改用高精度单次等待，按实际请求时刻计时，错过的帧不补发 |
| [界面 31/32](C:/rightpad-artifacts/test-results/20261215-181121-243-face-t09-5-display/evidence/preview-tests.log) | 刚形成可确认候选时，前一张没有确认资格的图仍可能显示，测试首次按下被拒绝。现在候选从无到有也会让旧图失效 |
| [界面复测 34/34](C:/rightpad-artifacts/test-results/20261215-181222-403-face-t09-5-display-r2/evidence/preview-tests.log) | 增加按下期间目标改变、管理进程意外退出检查。确认不能转移，关联子进程被回收 |
| [扩充 36/36](C:/rightpad-artifacts/test-results/20261215-181325-314-face-t09-5-preview/evidence/preview-tests.log) | 加入启动时关预览和 WPF 连续绘制。15 FPS 档 2.253 秒收到 33 帧，画出 28 帧。去掉界面端第二次固定限速，改为一次最多一个待处理的刷新通知，保留超时检查 |

## 复测方法与后续边界

在 `C:\rightpad` 使用现有便携 SDK 10.0.404，仅在当前构建进程指定路径。每轮使用新的任务标识。入口检查本机已有 Python 运行文件及脚本清单，输出位于 `C:\rightpad-artifacts\test-results\<任务名>\evidence`。预览任务不加载模型或使用外部图片。

```powershell
$env:DOTNET_ROOT = 'C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$ErrorActionPreference = 'Stop'
$id = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-5'
.\tools\Invoke-Development.ps1 -Action TestFacePreview -Task "$id-preview"
.\tools\Invoke-Development.ps1 -Action TestFaceVectors -Task "$id-vectors"
.\tools\Invoke-Development.ps1 -Action TestFaceManager -Task "$id-manager"
.\tools\Invoke-Development.ps1 -Action TestFaceStream -Task "$id-stream"
```

独立 WPF 组件仅做离屏自动验证，未改变 T07 体验窗口。没有本人可见窗口体验、实际相机画面、真实识别正例、相机断开与重开、720p 或 1080p 实机缩放、GPU 或游戏负载结论。测试图案仅核对传输和显示，不能证明面罩下的个人动作可靠，也不能识别所有近位替换。

T10 另获明确授权后，建议从 OBSBOT Tiny 3 只观察开始。保持本人卧姿、面罩和灯光，先核对设备、取景方向、实际格式、帧率、画面与观测对应及关闭释放。确认画面可用后再分项观察自然眨眼、伴随闭合、抬眉、抬眼、下巴左右与呼吸时面罩被动移动。暂不接入按键。真实模拟、游戏负载和日常接入仍须分别验收。
