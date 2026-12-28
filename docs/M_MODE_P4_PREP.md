# M 模式 P4 · 临时体验版与恢复预检

**后续已完成[桌面自由体验](M_MODE_P4_DESKTOP.md)。** 下列 r4 流程属于首轮历史记录。当前临时安装为 r5，修正日志的 r6 仅做过隔离验证。旧预检和命令不得直接用于新一轮。

**2026-12-24 12:43 已完成 [P4 首轮同档短测与恢复](M_MODE_P4_RESULTS.md)。** 本文保留前序验证及中止记录。12:25 本人曾选择先停在日常版，随后明确恢复短测。以下旧版本、早期预检编号和当时的授权仅作历史记录。

## 后续恢复记录与 r4

- 12:37 第三次接管，确认窗报告 [pointer-outside](C:/rightpad-artifacts/test-results/mtrial-20261224-123618-332/input-window.json)。实际单屏为 3840 × 2160，任务计划下 Windows PowerShell 报告 1920 × 1080，指针靠近屏幕边缘时直接比较矩形存在误判风险。旧日志不足以还原退出瞬间的逻辑坐标。改为核对同一显示器身份，保留屏幕变化、失焦和中止保护。独立预检加入 9 个模拟边缘位置及不同显示器拒绝检查。
- 第三次[恢复到日常版 24540](C:/rightpad-artifacts/test-results/mtrial-20261224-123618-332/restored.json)后空白窗已收到真实移动与完整左键。原 4 秒复核期间仍有其他接触，[自动核对未通过](C:/rightpad-artifacts/test-results/mtrial-20261224-123618-332/post-input.json)。[后续复核](C:/rightpad-artifacts/test-results/mtrial-20261224-123618-332/post-reviewed.json)在相同发送会话确认空闲，401 个样本、954 次移动、962 次总输出，零失败。仅回程核对时限改为 12 秒。
- 12:39 第四次接管，[首次确认通过](C:/rightpad-artifacts/test-results/mtrial-20261224-123848-187/input.json)。甲组热身约 1 秒后[误停](C:/rightpad-artifacts/test-results/mtrial-20261224-123848-187/blocks.jsonl)，没有计分。临时版把两秒普通触摸静默误作故障，心跳一直正常。[自动恢复](C:/rightpad-artifacts/test-results/mtrial-20261224-123848-187/restored.json)到日常版 6472，[回程确认通过](C:/rightpad-artifacts/test-results/mtrial-20261224-123848-187/post-input.json)。两次均无有效对照结果。
- r4 去掉对累计触摸静默计数的故障判断。保留发送端在线、真实断连、运行会话变化、输出、档位、窗口与心跳保护。两组均用假设备与真实回环时钟检查静止按住和抬指休息各 2.42 秒，停发心跳后正确判定断连。[专用测试](C:/rightpad-artifacts/test-results/20261224-mtrial-r4/evidence/trial-tests.log)、[完整回归 961 / 961](C:/rightpad-artifacts/test-results/20261224-mtrial-r4/evidence/windows-tests.log)均通过。两种运动算法不变。
- 经本人同意，将 [r3 原包](C:/rightpad-artifacts/test-results/20261224-mtrial-r4/recovery/trial-r3-before-update/)完整备份，再在原临时安装目录更新 DLL 与 PDB。[安装记录](C:/rightpad-artifacts/test-results/20261224-mtrial-r4/evidence/temporary-install.json)和 [r4 清单](C:/rightpad-artifacts/test-results/20261224-mtrial-r4/evidence/candidate.json)对应完整受测包。r3 原清单对应更新前的备份，不能再用 r3 作为当前受测包。未修改正式程序或防火墙规则。

## 前两次接管和恢复记录

| 任务 | 中止原因 | 恢复与实测 |
|---|---|---|
| [12:21 首次接管](C:/rightpad-artifacts/test-results/mtrial-20261224-122032-126/loaded.json) | 临时版 12144 收到一次心跳，约两秒后记录 presence_timeout，无触摸。现场前台为 PickerHost，系统在 12:21:13 记录该临时路径的入站允许规则，晚于候选退出。未由执行者修改防火墙。[确认未通过](C:/rightpad-artifacts/test-results/mtrial-20261224-122032-126/input.json) | [自动恢复到 23064](C:/rightpad-artifacts/test-results/mtrial-20261224-122032-126/restored.json)，原回程确认窗提前关闭。[另开空白窗通过](C:/rightpad-artifacts/test-results/mtrial-20261224-122032-126/post-check-122153.json)，28 个样本，61 次移动，63 次鼠标输出，含普通左键按下和松开 |
| [12:23 本人同意重试](C:/rightpad-artifacts/test-results/mtrial-20261224-122316-304/loaded.json) | 临时版 22172 持续连接，6 个心跳、25 个触摸样本、175 次移动、零输出失败。前台仍是 ChatGPT。初次获焦等待被错误当成失焦，约 2.5 秒后[确认中止](C:/rightpad-artifacts/test-results/mtrial-20261224-122316-304/input.json) | [自动恢复到 10736、守护 19632](C:/rightpad-artifacts/test-results/mtrial-20261224-122316-304/restored.json)，[原回程确认](C:/rightpad-artifacts/test-results/mtrial-20261224-122316-304/post-input.json)未通过。[修正后独立任务空白窗通过](C:/rightpad-artifacts/test-results/mtrial-20261224-122316-304/post-check-122443.json)，35 个样本、68 次移动、70 次鼠标输出，左键按下和松开完整，零失败，手指已离开 |

两次都核对了候选 DLL、端口、恢复的正式版本、设置与接收器标识。均没有 go.json 或 blocks.jsonl。两次回程确认窗提前关闭的具体分支未记录，不能认定与去程完全相同。修正仅在保护工具。确认窗允许第一次真实轻点取得焦点，已获焦后失焦仍退出，保留 45 秒时限和屏幕变化等检查，并记录退出原因。修正版在日常接收器上验证通过，尚未验证临时版的完整入组与组间流程。

[研究计划第 6～8 节](M_MODE_RESEARCH_PLAN.md#6-本人参与的短测流程) · [P3 结果与抬手风险](M_MODE_P3_RESULTS.md) · [恢复约束](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复) · [工程规则](../AGENTS.md)

## 体验安排

- 本人只看电脑，用小米 14 普通触控板单指操作，保持手机前台。无需三星配合。选择空白桌面环境，保留 Steam Input。先等确认窗出现，再滑动、抬指，普通左键轻点一次。窗内任意位置都能点。
- 每组热身 1 项，接着 5 项。屏幕只显示甲或乙，目标顺序和尺寸相同。1920 × 1080 下第一段宽带朝右上，中心距 400 像素。接着微调 100 像素到半径 22 的圈，向右下移动 200 像素，再折回左上 100 像素，最后回到大圈。允许分笔、绕路、跳过。末项可以立即轻点，也可以只停住。
- 任意目标移进圈后抬指，待真实输出收完、左键已松、圈内连续停留 450 ms 自动通过。起点已在圈内时先移出再进入。甲结束时自动停在休息页，点「进入乙组」才继续。每组活动最多 90 秒，暂停不计入该组，但计入整场。两组后可选「甲更稳／乙更稳／差不多／都不好」，也可直接结束。
- 本轮取 10 分钟为整场上限，从临时接收器启动计入首个确认窗与休息。确认窗各限 45 秒，回日常版后的第二次确认另计。体验期间随时可以点「结束」。本人说停，执行者立即发停止信号。恢复无需本人点中任何按钮。
- 优先询问哪组更好控，是否黏、过头、累。必须区分微调、主动折返、抬手后补移、点击时目标变化。原版静止与点击保护不变。P3 的模拟结果和此次准备均不能证明真实手感、点击准确率或省力程度。

## 构建与隔离证据

| 检查 | 结果 |
|---|---|
| [r3 构建](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/windows-build.log) · [包清单](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/candidate.json) | .NET SDK 10.0.404，Release，0 警告、0 错误，正式原生桥接文件原样复制。受测 DLL 与临时包 DLL 一致 |
| [专用测试](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/trial-tests.log) | 6 轮历史资料，60 项、99 笔，0／8／16 ms 送达各跑两组。360 条记录逐次时间、整数移动与完成时刻均与 P3 对应回放相同。另有 66 条漏拍、快速重接、切换发送会话、取消及等待释放检查 |
| [回环与预览](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/) | 一次模拟 Runtime，随机本地端口、内存鼠标和假手柄。两组各 198 计数及一次左键按下和松开，设置副本未变。3 个尺寸、5 个阶段共 15 张离屏渲染。见[宽带](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/1920-Moving.png)和[反馈页](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/1920-Vote.png)。没有打开现场窗口 |
| [Windows 完整回归](C:/rightpad-artifacts/test-results/20261224-mtrial-r3/evidence/windows-tests.log) | 961 / 961。包含 C-Z1、01、03、模式切换、双灵敏度、手势、布局、释放和守护回归。守护测试使用私有目录中的替身 |
| 先前尝试 | [r1](C:/rightpad-artifacts/test-results/20261224-mtrial-r1/evidence/windows-build.log) 测试项目的 Point 引用冲突，已限制隐式引用。[r2](C:/rightpad-artifacts/test-results/20261224-mtrial-r2/evidence/windows-tests.log) 的入口检查挡住测试守护，959 / 961。r3 恢复原守护专用入口并重跑，双击接收器仍不能启动临时接管 |

[构建脚本](../tools/Rightpad.MTrial/Build.ps1)通过项目开发入口和[专用编译配置](../tools/Rightpad.MTrial/Trial.targets)，只在任务产物目录生成 M8 源码副本与 P3 数学代码。正式源码、工程默认构建、P3 冻结源和正式安装目录保持原状。候选为 `20261224-mtrial-r3`，DLL SHA-256 为 `B8BF47EC123E859B33D3D88EF8EF6A761E46C5C44294574D578BB12950E3AC44`。

[入口](../tools/Rightpad.MTrial/TrialEntry.cs)只读取设置副本，在内存指定 M、18/18、自动切换关闭。候选正常运行须有本轮独立保护、正式切换标记、启动凭据、停止事件和有效心跳。保留接收器普通 Gesture、Q0-C、1 ms 输出机会及原有手势阈值。[运动处理](../tools/Rightpad.MTrial/TrialMotion.cs)只在空闲时切组。原始重建持续使用 M8，入围款使用 P3 的 25 点等权位置平均，跨度 24 ms，不对已输出整数做二次滤波。未加预测、加速或滑行。

[体验窗](../tools/Rightpad.MTrial/TrialWindow.cs)逐项记录相对窗内的光标采样、进入次数、按下和松开、接触次数、手指行程、耗时、休息、跳过与结束原因。`blocks.jsonl` 中 `b=false` 为甲组原版 M-R1，`b=true` 为乙组 M5-L24。反馈前不在屏幕或操作提示中展开映射。运行快照的 M-R1 字段代表底层重建，组别还要核对每项实际生效的字段。光标按界面定时器采样，不作为 1 ms 输出日志。没有录屏、上传或个人新数据采集任务。

## 保护与预检

首次获焦修正后的[独立预检](C:/rightpad-artifacts/test-results/mtrial-20261224-122456-303/inspected.json)已收尾。日常 PID 10736、守护 19632，两个端口均归日常实例，小米 Connected，临时任务数为 0。该次预检期间没有接管。

首次接管前的预检 `mtrial-20261224-121625-720` 的 [恢复包](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/recovery/backup-20261224-121626-289/)、[清单](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/recovery/backup-20261224-121626-289/manifest.json)、[计划](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/plan.json)与[收尾记录](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/inspected.json)保留在本机。核实正式程序及副本各 9 个文件、临时包 9 个文件、设置和接收器标识、恢复目标、脚本、外部启动依赖。手机和布局不在此次变更范围内。

- 预检时日常版 PID 19964，守护 20004，C-Z1 250 Hz，Tau 20 ms，普通 10/10，自动切换关闭。实际加载 DLL 摘要 `37D45EC5A7F66E2444B24F561C694CD5C50F09A93FC8042E028DFBDE0A8D6216`，桥接 DLL 位于正式目录。小米 Connected，UDP 50000、50001 均归日常实例。进程编号等仅为此次快照。
- 任务计划服务启动 [Inspect](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/Inspect-ready.json)、[Reserve](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/Reserve-ready.json)、[Trial](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/Trial-ready.json)。三者同用户、与 Explorer 一致的会话 1、Medium、Default 桌面，父进程为任务计划服务，作业标志为 0。均能独立找到对应备份和正在运行的日常实例。
- 两个独立进程使用专用演练信号，故意只写一次测试心跳。备用任务约 [9.01 秒后识别过期](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/probe-timeout.json)，另一任务[收到回执](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/probe-confirmed.json)。本次只验证判断和通信，不调用恢复动作。[隔离检查](C:/rightpad-artifacts/test-results/mtrial-20261224-121625-720/evidence/guard-tests.log)另覆盖进程退出、PID 复用、启动超时、整场到期、恢复超时、静止接触、拖动和端口释放。未向原接收器发送 PlannedExit。
- 临时进程正常退出或异常时，独立进程以未被改动的正式目录、原设置和原身份恢复日常版。另保留已核验的离线恢复包。普通恢复不覆盖正式文件，不把历史备份反写到未知现场。

## 执行者仅在本人重新明确要求开始后使用

1. 先按交接复核当前实例、已加载版本、设置、运行参数、未保存草稿及空闲条件。保持小米前台，告知本人先抬指等空白窗。若现场或脚本已变，保留新状态，重新检查，不能强行套用旧快照。仅预检时在项目根调用 `.\tools\Rightpad.MTrial\Safety\Start.ps1 -Candidate 20261224-mtrial-r4 -TrialInstall 20261224-mtrial-r3`。改动候选源码须先用独立新任务构建并回归。
2. **本轮已结束，不沿用之前的授权或预检号。** 若本人再次明确要求实测且新现场核对通过，执行者在真实用户环境保留上一步的候选与临时安装参数，加上 `-Verified` 后跟新预检目录名以及 `-Live`。记录其打印的新目录。此命令会备份当时的日常版、重新预检、布防，并在确认空闲后实际切换。
3. 跟踪新目录的 `Inspect-ready.json`、`Reserve-ready.json`、`guarding.json`、`reserve-heartbeat` 和 `Trial-ready.json`。两条独立保护先于切换。无活动接触、未按鼠标按钮、输入和移动均已空闲，复核 PID、创建时间、正式路径、DLL 和守护。用本实例 PlannedExit 结束日常版，等守护退出及两个端口释放。单实例临时版从独立任务启动。核对 `loaded.json`、进程与桥接 DLL 路径、端口、自然重连。要求首个空白窗真实移动并完成普通左键按下、松开，`input.json` 两项确认均真才进入甲组。
4. 本人说停，执行者立即在**本次新任务目录**创建名为 `stop` 的空文件。窗口失焦、屏幕变化、断连、输出异常、手柄异常、停止信号或整场到期均结束。窗口心跳过期 4 秒、持续健康异常 5 秒、备用心跳丢失 5～6 秒时中止。备用进程在执行者异常退出、比较阶段心跳过期 9 秒、切换后准备超过 80 秒或总时长超过 620 秒时独立接手。中止后不自动重试。
5. 观察 `recovering.json`、`restored.json` 及 `post-input.json`。核对日常 DLL、正式路径、守护、双端口、设置、身份、原模式与小米重连。再次在空白窗完成实际移动和普通左键按下、松开。未观察到真人确认时明确记录为待确认，监看并核实恢复，不能凭日志宣称桌面已可用。按需使用已核验的恢复包救援。核对任务注销与临时进程退出，保留本次原始记录，不做日常替换或 Git 交付。

[保护入口](../tools/Rightpad.MTrial/Safety/Start.ps1) · [独立保护](../tools/Rightpad.MTrial/Safety/Guard.ps1) · [身份检查](../tools/Rightpad.MTrial/Safety/Identity.ps1) · [空白确认窗](../tools/Rightpad.MTrial/Safety/Verify.cs) · [隔离回归](../tools/Rightpad.MTrial/TrialSuite.cs)
