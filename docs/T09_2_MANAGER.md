# T09-2　独立工作进程与本机通信

2026-12-15 完成。本轮在 Windows x64 上让实际 C# 管理端与独立 CPython 3.14.11 x64 进程通信。Python 使用标准库和虚构的帧号、时间与无脸结果。未加载 MediaPipe、模型或图像，未启动相机、麦克风、接收器、真实输出或 T07 验证窗。

## 运行约定

1. [隔离入口](../tools/Test-FaceManager.ps1)核验 T08-2 的清单哈希，按白名单复制 9 个文件到本次任务，再放入 [Python 测试替身](../tools/Rightpad.Face.Worker/fixture.py)。使用 `-I -B -S`，目录没有 packages 和模型。没有下载、外发逻辑或联网限制变更。该隔离是工程和进程分离，不提供操作系统权限沙箱。
2. [Windows 启动与管道](../windows/Rightpad.Face.Manager/LocalWorker.cs)先创建随机单实例本机管道。保护访问列表只授予本次登录，拒绝远端并核对双方 PID、Windows 会话和本次进程句柄。按 [Windows 命名管道说明](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createnamedpipea) 设置本机限制。未实际跨主机或跨用户发起连接。
3. 创建时通过 [JOB_LIST 属性](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-updateprocthreadattribute) 使子进程直接加入自己独占的匿名作业，创建后复核归属。作业句柄不继承，启用[关闭最后句柄时结束所属进程](https://learn.microsoft.com/en-us/windows/win32/procthread/job-objects)。创建、归属或清理失败不得退化成按名称清理。
4. [协议 v1](../windows/Rightpad.Face.Manager/Protocol.cs)每包固定 56 字节，小端序，包含魔数、版本、消息类型、16 字节随机会话号、序号、单调时间、值和采集代次。当前只定义测试能力，无图像、键名、个人配置或任意对象反序列化。预览不进入此通道。握手核对 Python 的 QPC 频率和 C# Stopwatch 频率，并检查对端采样在本次发出与收回之间。握手往返不代表推理延迟。
5. [管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs)分别记录启动、就绪、已收到当前代观测、停止和已退出。接入 [T09-1](T09_1_STREAM.md) 的单一执行顺序，按原始取帧时间和派发号核对结果。改采集版时要求同一请求的回执，旧任务仅按其原身份结束。未回执、过早取帧、结果重放、错误票据、未知类型和超时不能恢复控制资格。
6. 本地停止先作废当前会话。收到正在关闭或已结束的回复后仍要等进程句柄真正退出。超过收尾期限就关闭本次作业，直至确认退出之前同一管理端不接受新开。测试中 Forced 表示关闭作业时尚未观察到进程退出，不能仅凭退出码 0 判为正常收尾。异常退出和断管可能先后到达，记录先观察到的故障与最终进程退出码。
7. 管理端用独立于管道读取的周期检查处理到期。替身检查双向心跳，管理端无响应时另由 Python 监测线程退出。若 Python 所有线程均停滞且管理端也失去调度，本轮没有证明仍能按时退出。测试时限仅为故障注入条件，未确定真人使用参数。

## 复现和证据

项目根目录使用指定 .NET SDK 10.0.404，保持标准产物根及 T08-2 原证据。使用便携 SDK 时限定在本次构建进程的 PATH 和 DOTNET_ROOT。构建使用单节点、空包源和警告视为错误。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-2'
.\tools\Invoke-Development.ps1 -Action TestFaceManager -Task $task
```

| 记录 | 结论 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261215-170541-599-face-t09-2-r1/evidence/manager-tests.log) | 构建成功。普通 .NET 组列表未获得登录标识，管道创建前停止。改用 TokenLogonSid，保持原访问限制 |
| [r2](C:/rightpad-artifacts/test-results/20261215-170612-892-face-t09-2-r2/evidence/manager-tests.log) | 29/29。基础进程、时间、收发、异常和退出 |
| [r3](C:/rightpad-artifacts/test-results/20261215-170745-720-face-t09-2-r3/evidence/manager-tests.log) | 35/35。增加配置回执超时原因、管理端无响应、退出回执后仍卡住、独立作业互不影响 |
| [r4](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log) | 40/40。增加早于派发、未知消息、完成结果重放、连接前管理端退出和连续重开 |
| [T09-1 重建复测](C:/rightpad-artifacts/test-results/20261215-170759-389-face-t09-2-stream/evidence/stream-tests.log) | 49/49。T07 沿用此前 220/220 证据，本轮未重跑 |

最终 [构建](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-build.log) 零错误、零警告。[依赖图](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-dependencies.json) 只有 Core、Stream、Manager 及 Manager.Tests。[文件清单](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-files.json) 11 个构建输出和 10 个替身目录文件均复核 SHA-256。详见 [测试代码](../windows/Rightpad.Face.Manager.Tests/Program.cs)。

| r4 实测场景 | 结果 |
|---|---|
| [关闭时替身尝试等待 7 秒](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log#L62) | 收到正在关闭，未收到退出确认。本地 Stop 返回耗时 0.025 ms，测试等待限额 600 ms，从发出停止到确认进程退出 624.8 ms，之后重开成功 |
| [回复已退出后继续停滞](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log#L66) | 仍按实际句柄状态强制回收。同一时间另一独立测试作业可以继续运行 |
| [管理端关闭管道或不再响应](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log#L71) | 替身分别在 22 ms 和 3624 ms 后退出。监测线程阈值 3.5 秒 |
| [测试管理端被强制终止](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log#L75) | 已连接且替身卡住时 13 ms，未连接时 15 ms，均通过已核实归属的句柄确认退出 |
| [连续 8 次启动](C:/rightpad-artifacts/test-results/20261215-170907-628-face-t09-2-r4/evidence/manager-tests.log#L79) | 每次都取得新观测、切换采集代次、正常退出、重新创建同名首实例验证旧管道已释放。旧管理调用不影响新会话 |

以上为本机单次测试样本。没有测量真人输入延迟、实际按键释放、相机释放、UI 响应、游戏负载或官方库联网关闭耗时。

## 停止位置

T09-3 未开始。后续另行授权后，建议用 T08 固定的官方原版和非个人内存合成图测试 CPU IMAGE 与 VIDEO。真实推理要独立声明能力、校验版本和模型摘要、管理原始图像的存活期并保持控制通道可响应。替身只回传编号，不证明能取回某一帧的像素。不得把虚构无脸回执或测试时间当作模型结果。保持已确认的正常联网决定，不部署 T08-4 的模拟传输库。
