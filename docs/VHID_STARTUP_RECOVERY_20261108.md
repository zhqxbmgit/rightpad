# Virtual HID 鼠标启动恢复交付（2026-11-08）

状态：用户明确“确认部署本轮启动重试修复”后，已正式部署并由独立guard放行，无实际回退，未执行Git写操作。下方23:06审批拒绝是前次尝试的历史记录。

## 23:12 正式部署完成（当前状态优先）

新任务 `C:\rightpad-artifacts\test-results\20261108-vhid-startup-deploy-r2` 使用新计划、nonce和guard。
候选及测试文件身份重新核对；复用829/829回归，以及r1中相同hash的guard、宿主和启动器保护验证，未重复模拟测试或改保护逻辑。

北京时间2026-11-08：guard PID4376于23:08:47.516完成真实预检并ready；
23:09:02.163确认同一计划armed，23:09:05.087旧PID19856退出，随后切换正式包。
新Receiver PID9408创建于23:09:14.965，经批准的独立启动器运行，Session1／Medium／Default，
Runtime RunId1，包装进程PID24180。23:09:17.553手机自然心跳接纳并Connected。
部署侧连续观察62.528秒／19次，于23:10:20.105发布；
独立guard再观察62.087秒／25次，于23:11:23.069放行。
23:11:41.273确认guard及宿主自行退出、任务结果0后注销临时guard任务，正式启动器任务继续运行。

最终健康快照为Running／Connected、LastError空、288个心跳、presenceTimeouts0、鼠标及手柄输出失败0，
UDP50000和50001均由新PID9408持有。全部8个正式文件长度／SHA-256匹配候选；
正式DLL现为 `478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C`。
settings共1740字节，与本轮新备份逐字节一致，SHA-256为
`3ECD4D634A7F9C4E642DDBF3505315B47C133BF7BD937C2B2DC09955D8FCEA87`。
HKCU `rightpad Receiver` 仍是原正式EXE的quoted命令，未改开机启动项。

新恢复包为本任务 `recovery\backup-20261108-230824-571`；原正式目录也保留在
`C:\rightpad\windows\Rightpad.Receiver\bin\Release\.20261108-vhid-startup-deploy-r2-a0acc9ff2358470e9aa4bc7206f3a3e5-old`。
运行日志 `C:\rightpad-artifacts\receiver-runtime\20261108-230914-902-24180\receiver.log`。
本任务evidence包含新ready／armed／两段健康观察／guard-released／cleanup／final-audit记录。
本次验证了正式切换、普通启动和生产连接健康；没有重启Windows，真实冷启动恢复仍待下一次正常开机验收。
未操作Android、驱动、Broker、许可、手机布局或游戏／生产输入注入。

## 23:06 部署准备及审批结果

部署任务 `C:\rightpad-artifacts\test-results\20261108-vhid-startup-deploy-r1` 已核对候选及旧包，
并验证同一套独立 guard／宿主的两种模拟路径：正常发布部署侧观察62.15秒、guard观察60.89秒；
控制进程丢失后独立恢复旧模拟包并观察60.59秒。夹具期间正式PID19856及50000/50001端口归属不变。
临时夹具计划任务均已收尾。

正式恢复包为该任务 `recovery\backup-20261108-230359-784`。
正式 guard PID16700／宿主32916 于23:04:23完成旧版真实健康预检并ready，
但 Deploy 命令在创建进程前被自动审批拒绝。拒绝原因：用户只有“下一步”，
审批要求本轮明确授权停止正式Receiver、替换Release包和重启，因该操作会中断实际输入。
没有armed／transition／old-stopped记录，未停止或替换正式程序，也没有实际回退。

随后严格核对未armed和原实例／文件身份，只结束该guard及其宿主、注销本轮guard任务。
该次主动取消的任务结果为-1，不记为正常健康放行。备份、候选和证据保留。
23:06:04只读快照：PID19856／Run2仍Running／Connected，LastError空，鼠标及手柄输出失败均0。
正式DLL仍 `73C97D0D…`；settings SHA-256为
`3ECD4D634A7F9C4E642DDBF3505315B47C133BF7BD937C2B2DC09955D8FCEA87`，
与本轮备份一致；HKCU `rightpad Receiver` 的原quoted EXE开机启动命令相同。
证据见该任务 `evidence\isolated-protection-validation.json` 和 `cancelled-before-arm.json`。
后续明确获准时应创建新计划／nonce／guard，不复用已取消的guard请求。

## 故障证据及推断边界

Windows 在 2026-11-08 11:14:59 +08:00 记录 Kernel-PnP 219：
`\\Driver\\WUDFRd` 为 `ROOT\\LIBVIRTUALHID\\0000` 加载失败，状态 `0xC0000365`。
Receiver PID 19856 于 11:15:31 启动，Runtime RunId 1 在鼠标 create 阶段报错：
`libvirtualhid status=2: mouse creation failed: driver-backed device node absent; libvirtualhid SendInput fallback rejected before input`。
当时未绑定 UDP，未接收手机数据。检查时 Broker 为 Running，控制设备为 Started，安装驱动版本为 2026.914.1218.10。

以上支持开机阶段设备初始化未完成或失败的推断，但未证明具体底层触发原因。
UMDF Operational 日志未启用，不能编造 Windows 重试时间。
本轮末尾只读快照为同一 PID 19856、RunId 2、Running / Connected、LastError 空，
时点 18:38:23 +08:00。本轮代理未启动或重启该正式实例；后续成功创建不等于冷启动修复已验收。

## 实现

- 原生 ABI 和桥接二进制不变；托管边界保留 status、nativeError、operation，错误显示文本不变。
- 只有 VirtualHid 鼠标 create 的 status 2 和上述精确 nativeError 可等待恢复。
- 普通 Start 每 2 秒重试，单调时钟窗口 120 秒，额外恢复尝试最多 60 次；到达截止时间不再 create。
- 等待时状态为 Starting，不创建 UDP 监听，不发送回退输入；Overview 的 Cancel Startup 可取消。
- Stop 取消等待、加入正在进行的同步 create；取消后成功返回的候选会销毁，旧等待不会进入新 Run。
- 成功后继续原启动路径。非匹配错误立即失败；配置页 Restart 保留原来的两次目标／一次恢复行为。
- Motion、协议、设置格式和 Android 不变。长期驱动故障仍可能在窗口结束后报 Error。

## 验证与候选

任务 `20261108-vhid-startup-retry-r2`。Release 构建 0 警告／0 错误；
启动专项 21/21（其中新增恢复用例 10 项），完整 Windows fake／回环 829/829。
覆盖无失败直启、精确错误分类、恢复后回环输入、永久故障、时钟截止、尝试上限、迟到唤醒、
取消及新 Run 隔离、Stop/create 竞争、UI 取消和设置 Restart。

首轮完整回归 827/829：两个既有 HitchTrace 测试把输出指向产品诊断目录，受到沙箱权限阻止。
仅把测试夹具 TestRoot 改到 Path.GetTempPath 后，重建并完整回归通过；未修改产品导出路径。
保留首轮失败日志。构建采用既有 restore 元数据和正式原生依赖复用，没有升级依赖。

部署前正式 DLL SHA-256：`73C97D0D12190E2CF7C262588EC818902F2697A9EE1D186F5F4E52A33FD97F6E`。
候选 DLL SHA-256：`478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C`，
与测试输出目录的 Receiver DLL 一致。此为文件身份核对，不冒称额外的进程模块观测。
候选含 8 个文件，清单记录每项长度及 SHA-256。

完整任务从临时隔离目录归档到 `C:\rightpad-artifacts\test-results\20261108-vhid-startup-retry-r2`，
102 个文件复制后逐一核对哈希。package-audit.json 保留原始临时路径。
候选为该任务 `candidate\Release`；证据含 `windows-build.log`、`mouse-startup-tests.log`、
`windows-tests.log`、`windows-tests-first.log`、`candidate.json` 和 `package-audit.json`。

此前源码和隔离验证阶段未替换正式包或操作正式进程。后续正式部署已完成，见顶部23:12记录；
不能把fake回归或普通正式启动称为真实冷启动已通过。
