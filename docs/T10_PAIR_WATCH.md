# Tail 2S 两档曝光实机候选

## 夜间开灯实测已结束

**2026-12-27 18:41 · `20261227-face-pairnight-r1` 已使用。** 本人当晚开灯后明确要求开始。4K60 下先自动，再手动 1/60 秒、ISO 6400，两档均完成。建议在白天和本次夜间开灯条件下继续用自动曝光，无需每日换档。本次只比较成像，无法判定闭右眼或眨眼时短示范中断的原因。

- 原包离线核验通过。首次只读预检时寻影大师未运行。本人打开并关闭预览后，第二次预检仍未通过，查到选中的是「控制台」。只切至「图像」页，保留预览关闭，原包复核设备、自动配置和独立保护通过。两次未通过均发生在正式启动前，未取景或切换曝光。
- 正式观察只启动一次。[技术日志](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-view.log)确认两档采集与 CPU 定位均正常释放，无强停。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-exit.json)为 Complete，清单未变。独立保护确认恢复，退出后复读自动曝光开启、人脸测光、0 EV、ISO 100～6400、预览关闭。采集、定位、保护进程和临时任务无残留。
- 本人主动提交的限定数字仅在当次对话判读，不将个人测量或摘要写入项目。未留存眼图、训练或接键。原 129 项输入复核一致。保留 `20261227-face-pairnight-used` 和 `protection.claim`，不重置、不复用。下方为准备阶段和更早的记录。

## 12 月 27 日晚独立单次包

**2026-12-27 · 20261227-face-pairnight-r1 准备时的记录。** 本人选 A，只准备今晚的包，等本人在夜间明确说开始。无预约或自动启动。准备时没有设备发现、取景、设置切换或个人样本访问。白天的 20261227-face-pairwatch-r11 已用，原单次标记、保护领取记录、清单及技术日志的哈希和时间均复核未变。

- 从白天 r11 校验过的 129 项输入出发，122 项哈希相同，7 项改动限于新任务名、单次标记及相关验证。保持 4K60，先自动，后手动 1/60 秒、ISO 6400，每档预热 1 秒、统计 4 秒。曝光控制、焦点交接、先布防再显示首页、眼位接纳与覆盖门槛、算法和主动提交均未改动。七张离屏图与 r11 一致。
- [构建](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/watch-build.log)零警告零错误。[窗口与时限](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/watch-check.log)、[独立任务](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/independent.log)、[主动提交](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/summary-check.log)与[五组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-pattern.log)通过。六个模型进程正常退出，测试目录没有采集程序，测试进程及临时任务无残留。复核 145 项文件与 7 张图。[单次清单](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/night-ready.json)共 3,219 项，全部位于本次任务目录。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/proof.log)与[只核验](C:/rightpad-artifacts/test-results/20261227-face-pairnight-r1/evidence/verify-only.log)均通过。
- [启动脚本](../tools/Start-FacePairWatch.ps1)使用 `-Task 20261227-face-pairnight-r1`，已测试拒绝白天任务名。正式观察目录、日志、退出报告及 `20261227-face-pairnight-used` 均未创建。夜间各构建修订共用这一个新标记，不得重置。仅在本人明确授权当场观察后，先用 `-InspectOnly` 核对设备、预览关闭与原配置，核对通过再执行一次 `-ObserveOnce`。寻影大师预览开关由本人处理。正式启动即消耗机会，首页关闭或过期也不退还。仅本人主动点「交给助手并关闭」才接收数字，不将个人摘要转录到仓库。

## r11 白天实测已结束

**2026-12-27 · 本人明确要求白天也测试一次。** 20261227-face-pairwatch-r11 已使用。界面沿用「夜间成像对照」，本次实际环境为白天。自动与手动两档完成，保护程序确认恢复自动曝光后才显示结果。本人主动提交限定数字，启动脚本在释放核验后交付到当前对话。个人测量及摘要不写入项目文档。

[退出核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-exit.json)通过，[技术日志](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-view.log)记录两档采集和模型均正常应答、未强停。复查临时保护任务及本轮进程均已退出。正式观察标记和保护领取记录保留，不复用或重置。本次未获得另一场夜间观察授权。如另选夜间对照，需独立准备新单次包，先保留已恢复的自动曝光设置。

## r11 先布防再显示首页

**2026-12-27 · 当前候选 20261227-face-pairwatch-r11 已完成隔离验证和单次包准备。** 本人选 A，仅同步启动顺序、协调超时及离线联调。本轮未查询或使用真实摄像头、未操作寻影大师、未读取个人样本、未取景或提交真实数字。上轮实机结束时为自动曝光、人脸测光、0 EV、ISO 100～6400，预览关闭。本轮未更新该快照。r10 及以下为历史记录。

- [观察窗口](../windows/Rightpad.Face.PairWatch/PairWindow.cs)先等[会话](../windows/Rightpad.Face.PairWatch/PairSession.cs)启动独立任务、核对自动档并收到就绪回执，然后才建立和显示[首页](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/patterns/home.png)。首页等待时复查保护是否仍在线。布防失败不显示可启动的首页，等待中失去保护即结束。直接关闭、超时及建窗失败也要收尾保护任务。点「开始预览」后由同一任务再核对一次自动设置，收到 READY 后才允许启动采集和定位。未点开始不会取景。
- 首页 5 分钟，预览另计 60 秒，确认方向后两档合计上限 90 秒。结果最多保留 5 分钟，展示前已结束保护。首页不占预览时间。[保护程序](../windows/Rightpad.Face.PairWatch/Sentinel.cs)分段等待首页请求最多 330 秒，确认开始预览后重计最多 165 秒等待换档或释放。手动档确认后沿用独立 60 秒恢复时限，此时不再需要本人确认。[计划任务](../windows/Rightpad.Face.PairWatch/Independent.cs)最长 12 分钟，留出启动、读值与恢复时间，正常完成随即清理。正式单次标记仍在显示窗口前领取，首页关闭或过期不会退还机会。
- 对比 r10 构建清单，Center.cs 与 Foreground.cs 未变，沿用已验证的开关、手动值与焦点交接代码。保留异常失焦、最小化、关闭、心跳及独立恢复。r11 整体尚未取景验收。之前仅验证过同路径无取景的正常切换与恢复，未做真机异常中断试验。
- [构建](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/watch-build.log)零警告零错误，[离屏与模拟回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/watch-check.log)覆盖布防失败、保护中断、等待到第 299999 毫秒才点预览、首页和预览时限、手动超时、失焦及停止。[临时任务](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/independent.log)验证首页不取景关闭、正常恢复和断开恢复。[主动交付回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/summary-check.log)通过。复核 145 项文件和 7 张生成界面。
- [五组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-pattern.log)通过预览停止、在途停止、注入源故障、换档停止及完整两档，6 个官方 CPU 模型进程正常退出。彩条联调目录不含采集程序。[最终清单](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/night-ready.json)共 3,219 项，[证明](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/proof.log)和[仅核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r11/evidence/verify-only.log)均通过。临时任务及本轮测试进程均无残留。旧标记保留，正式观察标记、工作目录、日志及退出报告未创建。
- 建议暂保留自动曝光。下一步等本人在平时夜间环境另行明确选择一次 r11 真人两档。无需再单独切换曝光。寻影大师预览开关仍由本人处理。只在内存显示眼区对照图，本人点「交给助手并关闭」才传固定数字摘要，未点不传。本人授权前不得自动启动。

## r10 同路径无取景实测

**2026-12-27 · 本人另选 A，仅一次真实曝光关闭与恢复。PairTrial r3 通过。** 当前寻影大师自动曝光开启，人脸测光、0 EV、ISO 100～6400，预览关闭，设置窗口恢复最小化。本人无需操作。此记录更新下方 r10 离线阶段的待验证状态。

- [无取景工程](../windows/Rightpad.Face.PairTrial/Rightpad.Face.PairTrial.csproj)和[独立入口](../tools/Test-FacePairTrial.ps1)直接编译 r10 的 Center、Foreground、ForegroundChecks、Sentinel。四个源文件 SHA-256 均与 r10 构建清单一致，复核[本轮 20 项](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/verified.json)通过。独立任务使用自己的脚本、管道和一次标记，不包含视频采集、定位模型或个人数据入口。未更改 PairWatch r10 候选。
- r1 在[只切换窗口预演](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r1/evidence/FocusOnly-639339456256353446.log)时遇到保护任务启动期间意外失焦，正常取消，没有点击开关或使用真实标记。原因未单独确定。调整为先启动独立保护，再显示验证窗口，保留失焦和最小化停止规则。r2 [局部变量重名导致构建失败](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r2/evidence/build.log)，已更正。r3 [构建](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/build.log)、[虚拟设备与恢复](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/fixture.log)、[只读](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/inspect-passed.log)及[焦点预演](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/focus-passed.log)均通过。
- [本轮唯一一次真实记录](C:/rightpad-artifacts/test-results/20261227-face-pairtrial-r3/evidence/TrialOnce-639339457036583283.log)确认独立任务已布防，程序自行调出寻影大师，向已核对的前台开关定向发送按下和松开，手动页确认 1/60 秒、ISO 6400。第一次焦点和窗口状态恢复通过。第二次调出并重开自动曝光，原配置及焦点、窗口状态恢复通过，保护端和父端退出码均为 0。未用助手点击兜底。随后原 r10 InspectOnly 核验单次包并独立复读两次通过。三个项目临时任务和保护进程均无残留。本次专用 20261227-face-pairtrial-used 已消耗，旧标记未复用。正式观察标记、工作目录、日志和退出报告均未创建。
- 这次通过的是 r10 的真实前台点击、设置读值、焦点往返及正常恢复。验证窗口与正式观察窗口不同。正式 r10 目前在窗口已经显示、本人点开始预览后才启动独立保护，仍可能发生 r1 那样的意外失焦。下一步建议先在隔离版本对齐布防顺序，协调首页等待与保护超时，保留失焦即停。不再单独重复真实开关。没有取景、测量逐帧快门或比较画质，未验证真机异常退出后的恢复。暂保持自动曝光，真人观察须另行决定。

## r10 前台换档候选

**2026-12-27 · 本人选 A，仅开发及隔离验证。当前候选 20261227-face-pairwatch-r10 已通过离线检查，尚未实机验收。** 本轮未操作寻影大师、未查找或打开真机、未做真实开关或取景，未读取个人资料。上次前台对照结束时自动曝光已开。本次不更新该实机快照，也不据此判断哪档画质更好。

### 观察流程

- [两档会话](../windows/Rightpad.Face.PairWatch/PairSession.cs)延续 4K60 自动、手动 1/60 秒与 ISO 6400，每档预热 1 秒、统计 4 秒。原有图像接纳、左右眼对照、结果清空、本人点选提交和退出审核保持不变。第一档的采集及模型退出确认后才换档。观察窗口回到前台且界面确认已激活后才允许启动第二档。第二档释放完成后恢复自动并核对。取消不能取消恢复。失败或提前结束不发布结果。
- [前台切换](../windows/Rightpad.Face.PairWatch/Foreground.cs)和[观察窗口](../windows/Rightpad.Face.PairWatch/PairWindow.cs)只在程序发起交接期间，允许第 2 档换档或释放阶段暂时移交焦点至已记录的寻影大师窗口和进程。单次限 12 秒。程序尝试还原设置窗口先前的最小化状态。其他应用、观察窗口最小化、响应中断和超时仍触发停止。预览、统计及结果展示期间无焦点例外。
- [控制端](../windows/Rightpad.Face.PairWatch/Center.cs)由原有独立受限任务持有。锁定 Tail 2S、原进程、设备位、图像页和自动曝光控件。根据实时控件范围取点，复查前台、遮挡、进程、控件、按键状态和开关状态。仅向命中窗口定向发送客户端左键按下与松开消息，不移动系统光标，不使用全局鼠标注入，不设置手动值。每个方向最多请求一次，等待期间只读。需连续两次确认手动值或原自动配置，独立保护继续复读。失败时核对是否已经恢复，必要时由执行者负责恢复。
- **与 r4 的差别**　r4 由助手在寻影大师前台直接点击，r10 由独立任务发定向窗口消息。二者对寻影大师的实际效果尚未对照。虚拟测试未验证 Windows 实际激活权限、Qt 对消息的响应、真实控件命中、焦点归还或异常恢复。下一步建议单独授权一次不取景的同路径验证，先实现不依赖正式观察标记的隔离入口。不要直接启动真人观察，不复用旧开关标记。旧 r8 包仅作历史对照。

### 隔离证据

- r9 [离线回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r9/evidence/watch-check.log)通过。r10 增补中途停止后的恢复处理和前台回归凭据。[构建](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/watch-build.log)零警告零错误，[前台和窗口回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/watch-check.log)、[独立任务虚拟恢复](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/independent.log)、[可选提交](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/summary-check.log)均通过。复核 145 项文件及 7 张离屏图的哈希。[首页](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/patterns/home.png) · [换档页](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/patterns/switching.png)
- [无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/night-pattern.log)覆盖预览停止、在途停止、注入视频源故障、换档停止及完整两档。联调目录无采集程序，6 个官方 CPU 模型进程正常应答并退出，未产生真人测量。[最终清单](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/night-ready.json)共 3,219 项，[离线证明](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/proof.log)与[仅核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r10/evidence/verify-only.log)均通过。没有本轮测试进程或临时任务残留。旧验证标记仍在，正式观察标记、工作目录、观察日志和退出报告未创建。

## 前台点击对照

**2026-12-27 · 本人另选 A，单次前台开关对照通过。当前自动曝光开启。** 本次只验证寻影大师设置页。未取景、启动模型或测量逐帧曝光。不能由此判断夜间画质优劣，也不能直接放行使用后台开关的 r8。

- PairRecovery r4 新增[前台监测](../windows/Rightpad.Face.PairRecovery/Foreground.cs)。[入口](../tools/Test-FacePairRecovery.ps1)仅在核对先前两个标记、构建清单及事前只读检查后运行前台验证。独立任务先核对原配置并布防，程序不能请求关闭真实自动曝光。由助手通过寻影大师前台正常点击，关一次、开一次。独立任务最多等 90 秒开始，读到关闭后等候恢复最多 60 秒，超时后再次核对状态，必要时才尝试开启并复核。本次未触发超时恢复。该兜底在前台手动页的实际效果尚未验证。
- [构建](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/build.log)、[模拟](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/fixture.log)和[事前核对](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/Inspect-aad3100b2aaa4bf6b6186aa9e72504c9.trace)通过。[真机记录](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/Foreground-dc8f30fadf7d47bdbc7ea17ec5476937.trace)在 14640～26460 ms 共 39 次读取手动页，每次 dsbShutter 两种读值均为 60，sbISO 均为 6400。与界面显示 1/60 秒、ISO 6400 一致。这 39 次均为同一次关闭期间的控件读取，不代表视频帧或多次开关试验。未调两项数值。
- 重新开启后，独立任务两次读到自动、人脸测光、0 EV、ISO 100～6400，预览保持关闭。[结果](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r4/evidence/ForegroundOnce-639339449307887793.log)退出 0。恢复寻影大师最小化后原 r8 的 InspectOnly 也通过。无临时任务或保护进程残留。先前两个验证标记哈希未变，本次专用 20261227-face-pairfront-used 已用。正式观察标记、目录、日志及退出报告未创建。
- 上次后台切换未读到手动控件，本次前台点击可以读取。这两次同时改变了窗口状态与操作方式，无法单独确定原因。后续建议沿用前台正常点击和程序复读，在隔离环境先处理观察窗口失焦中止、换档前释放和恢复确认。本人另选前不启动真人观察，不再单独反复切换。

## 第二次独立保护实测

**2026-12-27 · 当前自动曝光开启，界面开关的关闭和恢复有记录，未证实相机进入手动档。暂停用 r8 进行两档真人观察。**

本人另选 A，允许新的单次诊断，未授权取景或调整手动数值。PairRecovery r3 保留原版 PairWatch r8 的 Sentinel，使用独立的[设置读取](../windows/Rightpad.Face.PairRecovery/Center.cs)与[诊断记录](../windows/Rightpad.Face.PairRecovery/Diagnostics.cs)，分开核对开关、快门、ISO 及恢复。手动字段暂缺时做有限次只读复查，不重发关闭请求。原 r8 和先前标记保持不变。

- [构建](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/build.log)及[虚拟测试](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/fixture.log)通过，包括断开、提前恢复、延迟读值、不匹配与超时。[事前核对](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/Inspect-652690c30b8940e4a14eb0b458c5d0fa.trace)四次通过。
- [真机控制记录](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/Control-0f3b8d857dc94bb48498063361488ae9.trace)按保护进程的相对时间记录。1047 ms 仅一次请求关，1136～3025 ms 共八次读到开关关。每次均找不到手动控件 dsbShutter 与 sbISO，仍有自动范围 lbISORangeLower、lbISORangeUpper。不能确认 1/60 秒和 ISO 6400，也没有证据表明手动数值有误。界面切换行为、控件可见性和设备是否执行仍需区分。
- 3162 ms 保护端再次确认开关关，发起唯一一次开启请求。3258、3462 ms 开关均为开，随后两次完整核对人脸测光、0 EV、ISO 100～6400 通过，预览关闭。[父端结果](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r3/evidence/CycleOnce-639339446480731604.log)为提前收到恢复回执，保护端 81，父端 70。手动档验证失败与恢复已确认分别记录。原 r8 的 InspectOnly 随后另行复读通过，两个项目临时任务和保护进程均为零。
- 本次专用 `20261227-face-pairdiagnostic-used` 已用，旧 `20261227-face-pairrecovery-used` 哈希未变。未创建正式观察标记、观察工作目录、日志或退出报告。未打开视频预览、取景、运行定位或修改手动值。建议保持自动。避免继续重复后台 Toggle 或仅延长等待。若另获许可，优先对照此前能显示手动控件的寻影大师前台操作，并保留独立恢复保护。

## 独立保护实测

**2026-12-27 · 自动曝光已确认开启。手动切换未通过，暂缓两档真人观察。**

- 前次 PairWatch r8 的 `-InspectOnly` 通过。本人随后另选一次真实开关与恢复检查。[PairRecovery](../windows/Rightpad.Face.PairRecovery/Rightpad.Face.PairRecovery.csproj)直接链接 r8 的 Center 与 Sentinel，使用独立的[临时任务](../tools/Invoke-PairRecoveryGuard.ps1)和[验证入口](../tools/Test-FacePairRecovery.ps1)。无观察窗口、取景或模型依赖。未更改 r8 源码及单次包。
- 初始脚本解析错误发生于执行前，已修正。r1 [构建](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/build.log)、[虚拟恢复](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/fixture.log)、[事前只读](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/inspect-passed.log)通过。[唯一一次真实检查](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/CycleOnce-639339442751534951.log)只记录到 ARMED，终端报 IOException，父进程退出 70。没有 MANUAL 及完成回执。不能判定开关是否生效、手动值是否符合要求或是否由保护程序实际切回。不能用此前另一次界面读数填补。任务计划程序的运行历史未启用，未改动系统日志设置。
- [事后只读](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r1/evidence/InspectOnly-639339442824279234.log)与原 r8 再次独立启动只读检查均通过，两个入口使用同一套读值逻辑。寻影大师显示自动、人脸测光、0 EV、ISO 100～6400，预览关闭。未再操作开关，未更改手动值。仅核对控制页，未测逐帧曝光或画质。
- r2 只改了失败诊断，区分提前收到恢复回执与手动档确认，保留失败阶段及保护端退出码。[虚拟设备回归](C:/rightpad-artifacts/test-results/20261227-face-pairrecovery-r2/evidence/fixture.log)通过，其中 UNCONFIRMED 为故意构造的提前恢复，不能反推 r1 的原因。81～85 分别表示数据校验、数值解析、控件操作状态、COM、I/O 异常。r2 未接触真机。
- 两个项目的临时任务、保护进程均无残留。`20261227-face-pairrecovery-used` 已占用，不得清除或复用。`20261227-face-pairwatch-used` 及正式观察工作目录、日志、退出报告均未创建。若后续另获一次许可，先设计可区分开关状态、控件读值和恢复结果的单独验证，再决定是否观察。

## 此前的 r8 准备记录

2026-12-27 · 主对话 · 20261227-face-pairwatch-r8 · 准备完成，未取景，单次入口未使用

**建议现阶段保留自动曝光。** 先前单独获准在寻影大师检查一次开关，关后显示快门 1/60 秒、ISO 6400，随即重新开启。复核人脸测光、0 EV、ISO 100～6400 恢复。该次未取景，未调节手动数值。该检查不能代替本程序控制接口的实机验证。本轮只开发和隔离验证，没有运行真实控制、观察、模型取景、个人数据读写、训练、接键或 Git。日常输入和两个已用标记保持原状。

[首页](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/home.png) · [预览](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/preview.png) · [换档](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/switching.png) · [倒计时](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/timing.png) · [结果](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/result.png) · [分侧](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/detail.png) · [停止](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/patterns/stopped.png)均为程序生成的离屏示例。

## 单次观察设计

- [独立工程](../windows/Rightpad.Face.PairWatch/Rightpad.Face.PairWatch.csproj)复用 [NightWatch](T10_NIGHT_WATCH.md) 的 NightUhd60 视频握手、三槽同帧传输、官方 CPU 定位与眼区算法。Natural 只添加本工程内部访问声明。未改正式接收器、手机、既有两种眼区算法和 TinyVideo。两次均要求相同 3840 × 2160、60 帧档及源格式。没有 +1 EV、50 或 30 帧档。
- [窗口](../windows/Rightpad.Face.PairWatch/PairWindow.cs)由本人左键开始预览，确认一次方向后进入两档。每档预热 1 秒，统计 4 秒，另有启动、切换和释放时间。预览 60 秒、确认后 90 秒、结果 5 分钟限时。中途停止、失焦、最小化或响应中断触发停止，等工作进程退出。寻影大师预览由本人自行处理，程序不点预览开关。
- [会话](../windows/Rightpad.Face.PairWatch/PairSession.cs)先布防，第一档结束并收到采集及模型正常退出后才准切换。每档四次控件轮询须与开关一致，手动档控件若返回 ISO 或曝光时间也须相符。控件未提供数值时仍须由寻影大师确认手动参数。逐帧缺值单独保留。两档结束、恢复与保护退出核对齐全才给出结果。
- [同帧判读](../windows/Rightpad.Face.PairWatch/WatchFeed.cs)用共同的 Eyes 接纳规则，原暗带和 C 的判据不变。固定在统计中点后 250 毫秒内找首对确实推进合格计数的眼位，在槽释放前取样。两档最多共四块 168 × 84 同倍率眼图，转正、不单侧提亮。只在内存中短暂保留用于[对照页](../windows/Rightpad.Face.PairWatch/Panel.cs)，关闭和退出清空应用缓冲，不保证物理擦除。无合格中段图则留空。眼位少于 20 对或覆盖不足 70% 时不发布该档眼图和方法统计。中段单帧不能衡量眨眼拖影，亮度和有值率不能单独确定哪档更好。
- 本人明确点「交给助手并关闭」才发出[固定字段摘要](../windows/Rightpad.Face.PairWatch/Summary.cs)。含两档顺序、手动设定、帧率、逐帧快门及 ISO 各自中位数与配对数、眼位覆盖和分母、两眼亮度、对比度、波动、黑白位、边缘与残差、原暗带和 C 各自左眼、右眼和双眼同时有值次数。[接收脚本](../tools/PairWatchSummary.ps1)和启动器核对退出与字段，不接受额外或重复内容。未点击或拒绝则丢弃。无图像、坐标、逐帧序列、剪贴板或摘要文件，已交出的数字可能留在对话及工具记录中。

## 保护与边界

[独立任务](../windows/Rightpad.Face.PairWatch/Independent.cs)在当前用户交互桌面按需创建临时受限任务。随机任务名、无触发器、无存储凭据，通过仅当前用户的管道与观察程序通信。[任务入口](../tools/Invoke-PairWatchGuard.ps1)核对程序集哈希。父端核对会话、管道客户端及退出。临时任务正常结束自行清理，父端也按名称和定义复核清理。不修改 Rightpad Receiver 任务。本机构建依赖已验证的本地 PowerShell 7 宿主版本和便携 .NET 10.0.404，路径变化需重新验证。

[控制端](../windows/Rightpad.Face.PairWatch/Center.cs)限唯一原实例、寻影大师 2.0.18、设备位 1、图像页及可识别的控件。通过可访问性控件查值，唯一允许的写动作是自动曝光开关，不做坐标猜测，不激活窗口，不更改快门、ISO、补偿、测光、云台或预览。必须符合已核实的自动配置，关后检查 1/60 与 6400，若不符则终止并尝试恢复。没有通过厂商接口备份任意配置的能力。

[保护程序](../windows/Rightpad.Face.PairWatch/Sentinel.cs)在独立任务内持有恢复责任。正常结束、取消、出错、断开或超时均走恢复核对。恢复时先辨认当前开关，已开不重复点。多次复读人脸测光、0 EV 和 ISO 上下限。若设备、应用、控件页或可访问性接口不可用、切换影响其他设置、保护进程本身异常等，仍可能无法恢复，禁止交付结果，执行者须独立核对并恢复，不能要求本人自行处理。尚未验证真机识别、控制和实际恢复，不得把模拟通过当成放行。

## 证据与下一步

- [构建脚本](../tools/Test-FacePairWatch.ps1)和[准备脚本](../tools/Prepare-FacePairWatch.ps1)使用独立任务。r1、r2 遗留三档工程引用已移除。r3 构造通过，r4 无脸彩条联调通过但发现终端作业约束。r5 独立测试首次连接超时，改用本机 PowerShell 7。r6 发现跨进程退出码读取失败，改持有对应句柄。r7 正常恢复通过，[断开退出未确认](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r7/evidence/independent.log)，r8 修正断管时的流收尾，继续严格核对退出码。
- r8 [构建](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/watch-build.log)零警告零错误。[传输](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/wire-check.log)、[构造回归](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/watch-check.log)、[一键交付](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/summary-check.log)通过。143 项文件及七张图复核无变动。独立进程模拟 EOF 和超时通过，[当前用户临时任务虚拟设备正常和断开恢复](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/independent.log)通过。核对本轮临时任务和保护进程无残留。
- [无脸彩条联调](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/night-pattern.log)覆盖预览停止、在途停止、首帧前源故障、切换停止、完整两档，6 个官方 CPU 模型进程正常应答、退出码 0，复查无残留。完整组的帧数仅用于传输验证。联调目录不含采集程序。最终[单次清单](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/night-ready.json)共 3,219 项，[离线证明](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/proof.log)和[只核验](C:/rightpad-artifacts/test-results/20261227-face-pairwatch-r8/evidence/verify-only.log)通过。没有创建真实观察工作目录、日志、退出报告或 pairwatch-used 标记。r4 不再作为候选。
- [启动脚本](../tools/Start-FacePairWatch.ps1)默认只验证。下一步建议另获许可用 `-Task 20261227-face-pairwatch-r8 -InspectOnly`，仅查真实设备身份和现有控制页，运行本程序只读检查。该分支不会切换、打开采集或占用单次标记。此后实际切换保护验证与本人观察仍需分别按当轮决定。只用 r8 或后续复核版本，旧 nightshare、nightwatch 标记不可复用。
