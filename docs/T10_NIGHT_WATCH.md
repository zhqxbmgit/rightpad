# Tail 2S 4K 三档自动对照

## 当前状态

2026-12-27 00:20，本人另选 A，20261227-face-nightshare-r2 已完成一次真实三档观察和主动摘要回传。[运行记录](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-view.log)和[退出核验](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-exit.json)通过，三档依序完成，3 个采集进程和 3 个模型进程正常退出，无残留。旧版与新版单次标记均已占用，禁止复用，无后续取景授权。摘要仅用于本次对话分析，技术记录不保存本人测量。自动曝光模式可读，本次逐帧曝光时间和 ISO 缺失，原因待查，不能据此判定自动曝光偏暗原因。

### 新版 r2 准备背景

2026-12-27 凌晨，本人先选 B 开发「把结论和数字交给助手」，希望免记忆、免截图、免抄写。随后选 A 仅进行官方 CPU 模型彩条联调和新版单次包准备。**20261227-face-nightshare-r2 准备结束时已核验，尚未使用。** [新版首页](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/patterns/home.png)和[结果页](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/patterns/result.png)均为离屏示例。

### 新版 r2 准备记录

- [构建](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/watch-build.log)零警告、零错误。[三档回归](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/watch-check.log)和[一键提交验证](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/summary-check.log)通过。141 项文件和 6 张图复核无变化，图与新版 r1 一致。技术日志未发现摘要字段。
- [官方模型联调](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/night-pattern.log)只使用无脸彩条，联调目录无采集程序。预览停止、在途停止、模拟源故障、换档前停止、完整三档均通过。7 个模型进程均正常应答并以 0 退出，未强制结束，复查无残留。完整组 60／50／30 档分别收到 219／182／120 张新鲜构造帧，不能用作实机帧率或眼区测量。
- 联调清单 3,216 项，单次包清单 3,219 项。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/proof.log)与清单摘要一致，[只核验入口](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r2/evidence/verify-only.log)通过。未生成真实运行目录、观察日志、退出报告或新版使用标记。旧版标记保留。

### 一键交给助手

- 三档完成后，结果页右上角绿色按钮一次提交并关闭。当前对话发起并仍在等待的启动命令接收摘要，助手可直接分析。点「关闭，不发送」、直接关窗、失焦、最小化、结果页满 5 分钟或中途停止都不交出摘要。重复点击最多提交一次。
- [摘要生成](../windows/Rightpad.Face.NightWatch/AssistantSummary.cs)按 60／50／30 分档，包括送达帧率、曝光模式和判读、曝光时间和 ISO 各自的中位数、有效配对及接近帧周期且高 ISO 等计数、眼区覆盖、暗侧、左右亮度与对比度、原方法和 C 双眼可测次数。数据不足时标明缺失，眼位不足则省略眼区细节和方法比较。可测次数只能说明方法能否给出测量。
- [窗口](../windows/Rightpad.Face.NightWatch/NightWindow.cs)仅在主动提交后生成一行固定字段。[启动脚本](../tools/Start-FaceNightWatch.ps1)将它与技术日志分开，按[接收规则](../tools/NightWatchSummary.ps1)核对字段、档位顺序和计数，核实完整退出和释放后才返回。异常、重复或夹带其他内容时不返回。无图像、坐标、逐帧记录或曲线，不使用剪贴板，不另存摘要文件。已提交的数字可能留在聊天与工具运行记录中，关闭窗口不会撤回。
- [构造回归](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r1/evidence/watch-check.log)和[提交验证](C:/rightpad-artifacts/test-results/20261227-face-nightshare-r1/evidence/summary-check.log)通过。重新核对 139 项文件及 6 张图，只有首页和结果页相对旧版变化。构造日志未发现摘要行。本轮未验证真实窗口回传。新版任务为 20261227-face-nightshare-rN，核对并保留旧标记，独立单次标记尚未生成。

### 旧版 r3 单次启动已结束

本人另选 A 后启动过一次 20261226-face-nightwatch-r3。已核对设备身份，窗口停留在首页，未开始预览，未打开视频流或启动模型，没有三档结果。[窗口记录](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-view.log)为 STOP Night not started，[退出核验](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-exit.json)显示正常退出、释放确认、无残留工作进程。旧标记 20261226-face-nightwatch-used 已占用并保留，不重开。

## 旧版 r3 准备记录

2026-12-26 晚至 12-27 凌晨，主对话选择 A。已完成 [NightWatch](../windows/Rightpad.Face.NightWatch/Rightpad.Face.NightWatch.csproj) 真实采集适配、自动换档、分析、退出保护、构造验证及单次包准备。任务从 26 日开始，编号沿用 20261226-face-nightwatch-r3。未枚举或启动摄像头，未启动可见观察窗口，未用本人图像或样本，未操作寻影大师、手机、接收器、相机设置或 Git。未训练、接键或部署。仅用本机官方 CPU 模型处理内部生成的无脸彩条。没有开启个人数字汇总保存功能。

准备结束时尚未使用单次入口，后续启动情况见上。此前 [JointWatch](T10_JOINT_WATCH.md) 只实测过本机 4K60 路径，旧授权均已结束。当前不能确定驱动是否可按顺序提供三档、每档 1 秒预热是否足够、自动曝光为何偏暗或哪档更适用。该工具保持当前曝光模式，不能单独完成自动与手动曝光的因果对照。

## 窗口与本人操作

以下六图记录旧版 r3，由程序离屏构造，窗口内的内容均为虚构示例。旧版真实窗口没有演示切换、导出或保存按钮。新版提交方式见上。

[首页](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/home.png) · [预览](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/preview.png) · [计时](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/timing.png) · [换档](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/switching.png) · [结果](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/result.png) · [中途停止](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/patterns/stopped.png)

1. 本人一直自行处理寻影大师的视频预览。若以后选择单次观察，仍不替本人操作寻影大师。观察窗口打开时空闲，点「开始预览」后才启动模型和 4K60 视频流。确认头顶朝上、两眼都在画面内后，点一次「方向正确，开始三档对照」。
2. 确认后清除预览，保持平时姿势，自然看屏幕，正常眨眼。依次 4K60、50、30，每档预热 1 秒、统计 4 秒，共 15 秒，另有启动与换档等待。后两档内部核对新画面，清除临时预览，不显示也不需要本人再次确认。
3. 「停止并丢弃」、失焦、最小化、刷新停顿、超时、运行异常都会终止。预览限时 60 秒，确认后总限时 90 秒，独立计时器监视窗口响应。三段都正常结束后才显示「自动分析」。位置不足的档位仍可看曝光与帧率。关闭、切换窗口、最小化或结果显示满 5 分钟会清空结果。无需记住全部数字。

## 实现与保护

以下为旧版 r3 的实现与证据。源码链接指向当前工作区，新版单次标记和摘要处理见上。

- [会话控制](../windows/Rightpad.Face.NightWatch/NightSession.cs)使用一组单次任务，三段各有独立的采集和模型进程。结束一档时停止取帧、等待在途回包、核实两进程应答与退出，并检查统计窗口、最近回包和结果计数。完成这些检查后才允许下一档。主动取消、格式不匹配、异常退出或截止时间不满足时丢弃整组，不回退档位，不重新启动。
- [采集主机](../windows/Rightpad.Face.Camera/Program.cs)通过 [个人观察入口](../windows/Rightpad.Face.Natural/PersonalIngress.cs)的专用参数选档。仅 [TinyVideo 三档编译分支](../tools/Rightpad.Face.Camera/TinyVideo.cs)接受 NightUhd60、NightUhd50、NightUhd30，对应 19、20、21 号握手。仅限所选 Tail 2S、纯视频和 3840 × 2160，每次只请求当前视频流的格式。60 和 30 允许各自的标准分数档及 59.94、29.97，50 只接受 50。保留 −22° 软件转正，不写入曝光、ISO、变焦、对焦或云台设置。
- [帧信息](../tools/Rightpad.Face.Camera/JointWire.cs)沿用预览与确认两种请求，确认后才读曝光和控件。控件最多每秒查询一次。主机验证帧包和查询所属档位、帧号、尺寸、编码、时钟和原始槽，逐帧缺值保持空白。[异步接收](../windows/Rightpad.Face.JointWatch/WatchFeed.cs)允许后到帧先发布，测量仍绑定模型持有的那张原图。旧单档默认 60 帧和 15 秒统计不变。
- [分档汇总](../windows/Rightpad.Face.NightWatch/NightResult.cs)在当前档内累计同帧高 ISO 与曝光接近帧周期次数，交叉核对时间有效帧、读数和控件数量。[结果页](../windows/Rightpad.Face.NightWatch/ReportView.cs)复用 [NightStudy 的分析规则](T10_NIGHT_STUDY.md#如何判读)。真实路径保留连续性中断后的重新定位检查，只比较原方法与 C。F 及其源码未链接进这个包。可测次数不能换算成动作准确率。
- [启动入口](../tools/Start-FaceNightWatch.ps1)默认只核验。显式单次入口还会核对交互会话及唯一设备。[单次保护](../windows/Rightpad.Face.NightWatch/SingleUse.cs)核对工作目录、官方工具基线、构造联调、程序清单和启动证明。真实窗口前占用跨修订标记 20261226-face-nightwatch-used，失败、未预览、提前停止也不重开。真实日志只放行固定技术阶段、首个错误码、进程身份和退出状态，不记录画面、眼位、曝光或测量结果。未监测官方组件的网络活动。

## 隔离验证记录

[构建脚本](../tools/Test-FaceNightWatch.ps1)使用独立任务、空包源和单节点 Release。普通、旧单档和三档采集端只编译。另编不引用 WinRT 的 [Framework 检查](../tools/Rightpad.Face.Camera/NightWireCheck.cs)，向 .NET 10 送入三档生成数据。仅显式准备模式会调用[模型联调与包准备](../tools/Prepare-FaceNightWatch.ps1)，构造联调目录内没有采集程序。

| 证据 | 核验结果 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r1/evidence/watch-check.log) | 25 帧档按预期被拒绝，检查未识别参数越界异常。改为精确核对异常类型与 fps 参数。 |
| [r2](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r2/evidence/watch-check.log) | 构造预览采用过旧时间，触发正常时效保护。改为以真实单调时钟推进构造回包，保留 250 毫秒限制。 |
| [r3 构建](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/watch-build.log) · [回归](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/watch-check.log) | 零警告、零错误。构造 60／50／30 各送入 240／200／120 帧，定位请求 120／100／120 次，初次稳定后分别有 117／97／117 对有效位置。核对错档、错票、晚回包、缓冲清零、28 个窗口情形。已逐一查看六张离屏图。 |
| [官方模型与无脸彩条](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/night-pattern.log) | 五组依次为预览停止、在途停止、首帧前故障、换档前停止、三档完成。首次故障保留 Source，换档前停止只启动一个模型。完整组自动跑完三档，统计期收到 229／192／120 张新鲜构造帧，通过无脸测量不足提示和清空检查。七个模型进程均正常应答、未被强制结束、退出码 0，已核对无残留。构造帧数不代表设备送达率。 |
| [单档回归](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r7/evidence/study-check.log) · [三方法回归](C:/rightpad-artifacts/test-results/20261226-face-night-study-r3/evidence/night-check.log) | 原有 1 + 15 秒单档计算、三种方法和离屏界面回归通过。 |

最终 [139 项文件](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/watch-files.json) 和[六图](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/generated-files.json)重新核对无变化。联调清单 3,216 项、单次包清单 3,219 项，[证明](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/proof.log)与清单摘要一致。[仅核验入口](C:/rightpad-artifacts/test-results/20261226-face-nightwatch-r3/evidence/verify-only.log)包含三档释放顺序、提前停止、错误和未知技术输出拒绝检查。未生成真实运行目录、观察日志、退出报告或使用标记。准备阶段到此结束，无后续运行授权。
