# M 模式 P9 · 三组桌面体验版与独立恢复预检

**2026-12-24 · 本文保留 P9 准备时的记录。** 后续 [P10 实际体验和恢复](M_MODE_P10_RESULTS.md)已结束，日常版实例已变化。下文预检号仅供追溯，不可再次使用。未授权重开。

[第二轮计划](M_MODE_P5_PLAN.md#阶段与交付) · [P8 比较与选择](M_MODE_P8_RESULTS.md) · [甲乙名单](M_MODE_P8_SELECTION.json) · [首轮桌面经验](M_MODE_P4_DESKTOP.md) · [交接与恢复要求](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)

## 操作与边界

使用小米 14 单指在日常桌面自由操作。三组都在临时进程内使用普通灵敏度 15/15，自动切换关闭，读取现场设置副本。起始为甲。原有点击与手势处理保持不变，保留三星及手柄配置。没有改动 Android、系统鼠标、Steam Input、防火墙或正式设置。

| 浮窗按钮 | 当前实际算法 | 体验时重点看 |
|---|---|---|
| 甲 M-C | M8，连续有限临界阻尼 τ12、60 ms，1 ms，Q0-C | 抬手后停点、反向修正 |
| 乙 Z-16 | M8，固定离散响应 τ16、64 ms，1 ms，Q0-C | 快移、慢摆与轻微抖动 |
| C-Z1 | C12，原版 250 Hz、τ20、原限幅与滑行 | 在相同灵敏度下直接对照 |
| 结束 | 提前结束并恢复 | 无须等满 15 分钟 |

浮窗显示算法名并高亮实际生效项。按住顶部可拖动，左键点选，同一实例切换。等触摸、鼠标按键、尾段或滑行释放，并检查空闲和末次样本年龄各至少 100 ms，再在 Motion 锁内确认空闲才生效。等候时仍高亮原组，显示「等待抬指和收尾」。再点当前组可取消挂起请求。记录请求与生效的组别、算法及相对时间。普通桌面应用换前台允许。界面计时从空白窗核实控制并显示浮窗时开始。窗口卡住、桌面失效、保护异常、连接或输出故障、到时、本人结束均进入恢复路径。静止按住与抬手休息不能单独判为断连。

[浮窗预览](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/desktop-1-0.png) · [等待切换](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/desktop-1-3.png) · [C-Z1 预览](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/desktop-2-2.png)

## 受测包和回归

新工具在 [Rightpad.MTrialP9](../tools/Rightpad.MTrialP9/Build.ps1)。通过项目开发入口，在独立产物目录生成临时构建用的 Motion 与 Runtime 源文件。甲调用原连续滤波，乙复用研究版离散响应，C 走原版路径。未修改正式接收器源文件。另见[入口与健康检查](../tools/Rightpad.MTrialP9/TrialEntry.cs)、[切换与收尾](../tools/Rightpad.MTrialP9/TrialMotion.cs)、[桌面浮窗](../tools/Rightpad.MTrialP9/DesktopTrial.cs)、[专用测试](../tools/Rightpad.MTrialP9/TrialSuite.cs)和[本轮保护脚本生成](../tools/Rightpad.MTrialP9/Prepare-Guard.ps1)。

- **r7** 的静止按住回环在模拟 2.42 秒后仍发送 4、8 ms 的旧时间戳并紧接 UP，C 组等待移动超时。[保留失败日志](C:/rightpad-artifacts/test-results/20261224-mtrial-r7/evidence/windows-tests.log)。修正测试时钟并确认按住时确有输出，再发 UP。旧时间戳另做三组对照，结果与原算法一致。
- **r8** 专项通过，[完整回归 959/961](C:/rightpad-artifacts/test-results/20261224-mtrial-r8/evidence/windows-tests.log)。临时入口漏接同包守护程序分支，导致模拟崩溃重启和计划维护两项失败。已恢复独立守护的原有入口。测试使用专用假进程，运行中的日常实例未参与。
- **r9** 为唯一待体验构建。[构建](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/windows-build.log) 0 警告、0 错误，[完整回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/windows-tests.log) 961/961。另有[专用回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/trial-tests.log) 540 组逐事件及完成时刻一致性检查（60 项 99 笔 × 三种到达 × 三算法），180 组尾段重接、取消、发送会话变化、漏拍检查。三组实际走回环、假 HID 和假手柄，覆盖静止按住、抬指休息、移动、三次左键按下及松开、真实心跳停止、提交异常、组别映射、按钮范围与计时边界。未在日常桌面注入输入。
- **目录与版本不同**。受测版本为 `20261224-mtrial-r9`，原有放行的临时安装目录为 `20261224-mtrial-r3\candidate\Release`。先核对原 r5 包并[完整备份](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/recovery/trial-r5-before-update/)，仅在该临时目录更新 DLL、PDB。核对两个目录的 9 个文件均与 [r9 清单](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/candidate.json)相符。见[更新记录](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/temporary-install.json)与[源码摘要](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/evidence/trial-sources.json)。不可按 r3 原始构建或首轮命令启动。

## 独立恢复预检

本轮仅预检编号 `mtrial-20261224-151212-181`。[备份与恢复清单](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/recovery/backup-20261224-151212-847/manifest.json)包含完整正式程序、设置、恢复脚本及启动依赖的校验信息。接收器身份另存 `receiver-id.copy`。核实备份与正式文件一致、恢复指向正确，执行了 Recovery.ps1 的 Preflight。

- Windows 任务计划服务独立启动 [Inspect](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/Inspect-ready.json)、[Reserve](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/Reserve-ready.json)、[Trial](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/Trial-ready.json)。同用户、与 Explorer 一致的会话 1、Medium、Default 桌面。父进程均为任务计划服务，作业标志 0。三个进程都找到正确备份和受测包，并分别核对 9 个模拟屏幕边缘位置。
- [模拟保护判断](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/evidence/guard-tests.log)通过。两进程独立演练使用专用测试事件和故意不续写的心跳，备用进程在 [9.09 秒后识别过期](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/probe-timeout.json)，[另一进程确认](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/probe-confirmed.json)。未触发实际停止、回滚或 PlannedExit。
- [预检结束](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/inspected.json)及[最终核验](C:/rightpad-artifacts/test-results/mtrial-20261224-151212-181/evidence/final-audit.json)确认日常 PID 25232 和守护 10788 未变，双端口仍归日常接收器，小米 Connected、鼠标与手柄输出失败均为 0。日常 C-Z1 250 Hz、10/10、自动切换关闭。设置、身份和正式包哈希一致，临时任务 0。编号及状态仅为当时快照。
- 正式 DLL 为 `37D45EC5A7F66E2444B24F561C694CD5C50F09A93FC8042E028DFBDE0A8D6216`。临时 DLL 为 `B2645BBEC2E94E67B2563D335F4EAC43BDFE888356500E6EC688D89CD18015C1`。已验证临时包在磁盘上与受测包一致，尚未作为桌面接收器加载。不得用 EXE 摘要替代加载核验。

## P10 执行者入口

**仅本人明确要求开始后才可实际切换。** 不需要本人手动启动。下列命令仅做预检。所用入口为本轮产物中的 [Start.ps1](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/Safety/Start.ps1) 与 [Guard.ps1](C:/rightpad-artifacts/test-results/20261224-mtrial-r9/Safety/Guard.ps1)。

```powershell
$start = 'C:\rightpad-artifacts\test-results\20261224-mtrial-r9\Safety\Start.ps1'
& $start -Candidate 20261224-mtrial-r9 -TrialInstall 20261224-mtrial-r3 -FreeDesktop
```

1. 核对本人当前要求、正式实例及加载的 DLL、桌面、守护、两端口、设置、未保存草稿、运行参数和备份。保持小米前台。状态或程序有变时保留现场，按需要重新回归、预检。不得覆盖个人新设置来迁就旧计划。
2. 获准后告知本人抬指等待空白确认窗。仅当现场与本轮有效预检一致，执行者使用同一命令另加 `-Verified` 和匹配的预检目录名及 `-Live`。记录打印的新目录。程序会新建备份、再做真实桌面检查，独立 Reserve 布防及 Trial 就绪后才可等空闲并切换。检查保护心跳、旧守护与端口释放、新实例身份、加载版本、两端口与小米自然重连。
3. 本人在入场空白窗移动光标，抬指后普通轻点一次。窗口确认移动、左键按下和松开、接收器有对应输出且手指空闲，才进入浮窗。监看实际启动目录的 `input.json`、`go.json`、`desktop.jsonl`、心跳与恢复记录。中止后不自动重开。
4. 结束时由独立保护恢复原接收器。在回程空白窗重新实测移动与一次完整普通左键。复核正式路径、DLL、守护、运行模式、端口、连接、设置、身份及临时任务清理。控制未恢复时立即按已核验路径救援。独立保护放行、真实回滚与本人验收分别记录，保留失败与恢复资料。
