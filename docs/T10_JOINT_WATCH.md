# Tail 2S 4K60 单眼亮灯体验与早期联合观察

**历史体验记录。** 后续按[个人双眼识别开发方案](T10_PERSONAL_MODEL_PLAN.md)执行。沿用固定灯区、缺测提示和失效保护，停止推进下列亮灯算法。已使用的单次包不再启动。

## 2026-12-27 单眼亮灯体验

### 左右眼漏亮与眼睑间距候选

**2026-12-27 眼睑间距版 lamplids-r3 验收未通过。** 本人在体验后选择 H，表示整体比紧邻的上一版 lampfix-r3 更差。此次同时改动了测量组合和亮灯前的方向判断，现有反馈无法区分各自影响，也未明确左右眼触发、误亮、错侧或提示闪烁分别有何变化。以本人实测为准，停止推进这套组合判法。保留上一版已确认有效的防闪处理，上一版识别仍未达可用标准。

**本人确认 lampfix-r3 提示闪烁消失。右眼完全无法触发，左眼有时能触发、有时不能，整体不好用。** 这是对 16:03 至 16:04 单次体验的反馈。保留固定灯区和缺测提示处理。没有本人对误亮、保持、松开或提前停止原因的结论。

复查发现两处限制。原先暗带测得到时，分数和暗带必须同时过线。即使改走分数判断，分数的最低升幅仍然相同。原先还会在一侧刚过线时提前选定方向，另一侧后来明显收窄也可能无法报告。未记录本人逐帧测量，无法断定这些机制分别影响了哪只眼。

- [对照输入](../windows/Rightpad.Face.JointWatch/LampChecks.cs)使用生成的 4K 明暗条、模拟分数和眼睑距离。交换目标侧和不同的开场眼睛大小，检查分数升幅小、暗带不变、对眼先跟眯三种情况。[修改前](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r1/evidence/watch-check.log)两侧都漏掉这三种构造动作。[修改后](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r2/evidence/watch-check.log)均同侧亮一次并在睁眼后释放。仅眼睑间距变化、双眼一起闭合再错开睁眼这两类构造没有亮灯。不能从这些用例推算本人的识别率。
- [双眼测量](../windows/Rightpad.Face.JointWatch/TrialLights.cs)复用原有同帧模型传回的三处上下眼睑距离和 [Aperture](../windows/Rightpad.Face.EyeStudy/Aperture.cs) 的开场参考。左右眼各自相对于平时睁眼程度计算。两边的间距都可信且暗带均可测时，每侧取换算后的闭眼分数升幅、暗带收窄和眼睑收窄三者的中间值。分数与眼睑位置出自同一模型，可能一起出错。间距不可用时保留分数与暗带判定，暗带缺测仍沿用 lampfix 的双眼分数判断，分数也偏弱时仍可能漏亮。
- [方向判断](../windows/Rightpad.Face.JointWatch/LampMotion.cs)在灯亮前允许后来的一侧重新争取方向。需要仍在收窄、超过原侧峰值且原侧尚未明显睁回，重新开始方向确认。保持期间不换边。使用三项测量时，提前熄灯也检查其中两项是否从同一峰值帧明显回落。保留失测、超时和退出清灯。没有改动窗口、相机设置或日常输入。

**2026-12-27 16:11 至 16:12，眼睑间距候选 `20261227-face-lamplids-r3` 已单次启动，进入计时后提前结束。** 本人选 A 启动，体验后的评价为 H。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/joint-view.log)显示预览、本人确认、计时和关闭，末行为 `STOP Joint released early`。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/joint-exit.json)为 Stopped，采集端 25448 和本机模型 8472 都正常应答退出，未强制回收，无首错或进程残留。启动证明和新旧单次标记已复核。未记载停止原因、触发情况或个人测量。不能据此推断本人是否主动停止、右眼能否触发或左眼是否稳定。单次机会已使用，不复用或自动重开。夜间对照未启动。

启动前的[构造动作及窗口检查](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/watch-check.log)、[四组本机模型无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/joint-pattern.log)、[单次包复核](C:/rightpad-artifacts/test-results/20261227-face-lamplids-r3/evidence/verify-only.log)通过。窗口与防闪验证源码和 lampfix-r3 一致。设置的完整计时为 4 秒准备和 60 秒自由体验。四次模型进程都已退出，无残留。

### 一分钟版本人反馈与修复

**本人验收失败。** 2026-12-27 本人反馈，单闭一眼时提示频繁闪烁，整个体验一次也没触发，感觉比研究个人模型之前还差。以此为实际结论。未确认具体是哪一行提示，也无法用仅含技术状态的日志判断某次动作的测量或亮灯。此前的 [三排 DEF](T10_TAIL_2S_FRAMING.md#历史算法与第五版同场对照) 同样未通过，旧版不直接当作已验证的替代方案。本次程序使用本机通用模型和固定判定，没有训练或加载个人分类模型。

旧窗口把任一眼的暗带缺测、眼位丢失、人脸丢失和过期帧统一处理。一次缺测会同时清空动作、要求重新放松两眼并替换整个灯区。当闭眼时暗带间歇消失，就可能出现一直不能亮灯和提示反复切换。历史三排的前两排可以在没有暗带时使用双眼分数。另一项差异是历史三排会暂留最近触发，新版直接显示当前状态。无法据此断定本人这一场是哪种原因。

- [生成图案复现](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r1/evidence/watch-check.log)保持模拟右眼闭合及两眼分数有效，让右侧暗带隔帧消失。旧代码整段没有亮灯，可用与缺测切换 24 次。[相同输入复测](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r2/evidence/watch-check.log)仅亮右灯一次，保持到回睁，中途没有缺测状态切换。数字只描述构造回归。
- [测量处理](../windows/Rightpad.Face.JointWatch/TrialLights.cs)独立维护双眼分数变化。人脸、双眼位置、双侧分数与来源时间均有效时，暗带缺测可继续用两侧相对开场的分数变化及速度判断。同一动作不来回切换依据，单次亮灯不会因为另一种测量恢复而跨侧或重报。保留失脸、丢眼位、重复来源、超龄和退出的清灯保护。没有修改曝光、放宽动作阈值或延长亮灯显示。
- [窗口](../windows/Rightpad.Face.JointWatch/WatchWindow.cs)保留两盏灯的位置。信号失效立即熄灯，连续半秒不可用才改变上方文字。短暂恢复再丢失时不来回换文字。[离屏验证](../windows/Rightpad.Face.JointWatch/WindowChecks.cs)覆盖交替缺测、持续丢失、恢复以及亮灯期间停止。若眼位本身不稳定或分数变化辨识度不足，仍可能漏亮。分数独立判断的误亮情况也待实测。

**修复版 `20261227-face-lampfix-r3` 于 2026-12-27 16:03 至 16:04 单次运行，进入计时后提前结束。本人确认闪烁消失，右眼不能触发，左眼不稳定，未通过验收。** 本人另选 A。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/joint-view.log)显示已确认预览、计时、正常关闭，结尾为 `STOP Joint released early`。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/joint-exit.json)为 Stopped，采集与模型均正常应答退出，未强制回收，无首错和进程残留。启动证明未变，新旧标记均保留，禁止复用。日志未注明停止原因，也不记录实际亮灯结果。上文零触发和提示闪烁是本人对修复前版本的反馈。夜间曝光包未启动。

启动前的[回归](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/watch-check.log)、[无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/joint-pattern.log)与[只核验](C:/rightpad-artifacts/test-results/20261227-face-lampfix-r3/evidence/verify-only.log)均通过，四次模型进程退出无残留。此版设置 4 秒准备和 60 秒自由体验，无按键输出和个人信息回传。

### 延长至一分钟

**2026-12-27 15:50 至 15:51，`20261227-face-lampminute-r1` 已单次启动，进入计时后提前停止。** [技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/joint-view.log)显示预览、确认、计时和关闭，最终为 `STOP Joint released early`。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/joint-exit.json)为 Stopped，两端正常应答退出，未强制回收，无首错、无残留，已核实启动证明与标记。日志起止间隔含首页、预览与退出，不能换算本人实际亮灯时长，也无法分辨主动停止、失焦或其他保护。本人对触发和闪烁的反馈见上节。单次机会已用，旧标记保留，不重开。夜间曝光包仍未启动。

[构造动作和窗口](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/watch-check.log)、[四次本机模型彩条联调](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/joint-pattern.log)和[单次包核验](C:/rightpad-artifacts/test-results/20261227-face-lampminute-r1/evidence/verify-only.log)通过。完整跑满 4 秒准备和 60 秒自由体验的是无脸彩条联调。

本人反馈 12 秒太短，明确要求再试一次。沿用同一套亮灯判断、同一预览方式和自然力度。确认后仍有 4 秒准备时间，随后自由体验 60 秒，允许提前停止。为避免原画质统计的 15 秒及 1,024 帧上限，[亮灯分支](../windows/Rightpad.Face.JointWatch/WatchFeed.cs)只校验并传递同帧数据，保留源时间去重、超时、失焦清灯和退出保护。旧画质统计仍按原期限运行在独立验证中。新包要求 r4 的旧标记已占用，并有自己的一次性标记。夜间曝光包独立。

### 首轮 12 秒体验

本人选 A，要求实测优先、加快进度。本轮把独立的 JointWatch 窗口改为一排两灯，复用原来的本机预览、同帧定位、退出和单次保护。历史曝光复测已结束。旧任务和标记保留。新的体验与 [PairWatch 的夜间曝光对照](T10_PAIR_WATCH.md)分开，互不授权。三排 DEF 的本人反馈仍有效。

**2026-12-27 15:45，r4 单次真人体验已完成，不再启动。** 本人针对该版本明确选 A。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-view.log)确认预览、本人确认、计时和正常关闭。采集端和本机模型均正常应答，退出码为 0，无强制回收。[退出核验](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-exit.json)为 Complete，已复核两个工作进程均未残留，启动证明未变化，亮灯单次标记已保留。夜间曝光标记未占用。未保存本人画面、动作或亮灯记录。流程完成不能证明亮灯是否可用，待本人反馈。

- [窗口](../windows/Rightpad.Face.JointWatch/WatchWindow.cs)首页不启动设备。本人点击开始预览后沿用 Tail 2S 4K60 与软件旋转 −22°，不写曝光或镜头设置。确认画面后自然看屏幕 4 秒，含 1 秒预热和 3 秒建立左右眼各自的参考。随后可以自由试 12 秒。只要自然轻闭、保持、睁开，看同侧灯能否跟上，不强求次数或力度。随时点停止或切走。可用[离屏示例](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/patterns/watch-timing.png)了解界面。
- [帧处理](../windows/Rightpad.Face.JointWatch/TrialLights.cs)取已核对的同一帧原暗带和本机模型眼睛分数。开场看不清时不亮灯。失去双眼、收到重复源帧、当前测量不可用或超时均清灯。仅视频节奏偶尔跳一帧时按实际双眼采样间隔和新鲜度处理。确认和保持分开，首个双眼放松帧清灯，连续两个放松帧后才能开始下一次。退出和失焦取消并清空。无照片、视频、个人数字写盘或提交路径，不接按键。技术日志限允许的阶段、进程、错误及退出信息。
- [单个候选](../windows/Rightpad.Face.JointWatch/LampMotion.cs)沿用 [Motion](T10_DYNAMICS_STUDY.md) 的双眼速度和跟眯判断，缩短速度观察和确认时间。同一峰值后分数与暗带一起明显回落可提前熄灯。未引入同列相对暗带、个人训练或新设置。没有把确认时长当作实际触发延迟。误亮、漏亮和保持感仍需本人体验，尤其是右眼轻闭和错峰眨眼。
- [r1](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r1/evidence/watch-check.log)把刻意压暗左眼的构造帧误判为应当可用，改为检查正确拒绝。[r2](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r2/evidence/joint-pattern.log)联调后发现原画质统计中的一次视频间隔异常也会重置亮灯，已分开处理。r2 不再选用。[r3](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r3/evidence/watch-check.log)连续动作构造只给一个放松帧，第二次未亮，组合断言在检查重复帧前就已失败。保留两帧重新准备的保护，修正构造并拆开断言。

**20261227-face-lampwatch-r4 启动前的隔离验证。** [构建](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/watch-build.log)零警告和错误。[生成动作、原图与窗口](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/watch-check.log)通过，含右侧有跟眯、轻微放松、回睁、重新轻闭、跳一帧仍保持、重复源帧熄灯、失焦和超时。六张生成图与 r2 一致。[四组无脸彩条](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-pattern.log)覆盖预览停止、模型处理中停止、完整计时和模拟来源中断，模型均正常退出，无残留。[核验](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/verify-only.log)及 [3,219 项清单](C:/rightpad-artifacts/test-results/20261227-face-lampwatch-r4/evidence/joint-ready.json)复查通过。

此次已通过 [启动脚本](../tools/Start-FaceJointWatch.ps1)执行一次离线核验和一次真人启动。不可重置标记、复用 r4 或改用 r2。本人只需说最明显的感受，无需给数字或截图。以下章节是 12 月 26 日曝光试验的历史记录。

## 单次复测已完成

2026-12-26 23:40 至 23:42，复测 r1 只启动一次。[技术记录](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/joint-view.log)依次通过取帧、预览、本人确认、控件查询、计时和关闭，结果页已生成。采集端 30056 与官方 CPU 模型 10728 均正常应答，未强制回收，退出码均为 0。[退出核验](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/joint-exit.json)为 Complete，无首错，已复核无残留，启动证明仍与清单一致。工作目录仅见通用字体缓存。两次单次标记均保留，授权已用完，不自动重开。

本人确认总览可以比较两种方法，曝光信息的逐帧曝光时间和 ISO 都有数值，未记住具体读数。由此可确认本机这次 Tail 2S 视频路径能分别得到两类帧读数，双眼对照通过显示门槛。具体值、同帧齐全比例、两种方法的优劣、真实持续帧率和自动曝光偏暗原因仍未知。未保存画面或个人测量，不能从技术日志补出读数。未操作寻影大师或调整镜头、曝光等设置。此次未复现 r7 的中断，r7 的最初诱因仍无法确定。

## 单次复测的改动和隔离验证

2026-12-26，r7 提前结束后本人另选 A，范围为修复、隔离验证、准备新版和一次复测。寻影大师的预览由本人处理，沿用当前相机设置。复测编号为 20261226-face-jointwatch-recheck-r1。使用独立的一次性标记并要求原标记仍是普通空文件，跨修订不能复用。

- [联合取帧](../tools/Rightpad.Face.Camera/JointWire.cs)把首次等待上限从 2.5 秒增至 6 秒，后续仍为 2.5 秒。预览期间仅核对来源、格式、时间及原图传递，确认后才在后续请求中读曝光元数据和控件。固定实际源格式，仍要求 3840 × 2160 的 BGRA8 位图，转换后可选的帧率字段允许未提供或同属 60／59.94 的表示。没有调整实际相机帧率或曝光参数。
- [采集主机](../windows/Rightpad.Face.Camera/Program.cs)和[观察会话](../windows/Rightpad.Face.Natural/Session.cs)保留最先出错的技术阶段和错误码。原流程在采集抛错后会跳过正常关闭模型的步骤。现在若模型通道空闲且握手已完成，仍独立请求模型正常退出。仅在已读完一组数据时尝试正常关闭采集，保留超时回收。原故障原因不能从两端都曾被强制回收反推。
- [构建](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/watch-build.log)零警告、零错误。[构造回归](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/watch-check.log)覆盖预览与确认指令、九个采集故障阶段、首错保留、同帧取数和窗口保护。[六张构造界面](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/generated-files.json)按文件名逐一核对，均与 r7 摘要相同。
- [官方 CPU 模型与构造源](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/joint-pattern.log)通过预览停止、在途停止、完整计时、首帧前模拟中断四组。完整组含预热 16,012.5 毫秒，统计段 763 帧、511 次定位，510 次无脸、1 次过龄。模拟中断保留 Source 错误，无报告，四组模型均正常应答退出。以上数字只来自无脸彩条。单次包 3,219 项的[启动证明](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/proof.log)和[只核验检查](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-recheck-r1/evidence/verify-only.log)通过。

## r7 单次观察已结束

2026-12-26 23:32，本人另选 A，按当前设置启动一次。本人反馈点了「开始预览」后尚未看到相机画面就结束了。未确认方向，未进入 15 秒统计，无曝光、ISO、眼区对照或本人动作结论。未操作寻影大师、镜头参数、手机、接收器或资料库。单次标记已占用并保留，不复用 r7，不自动重开。

[真实启动技术日志](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-view.log)记载官方 CPU 模型 11692 和 TailUhd60 3840 × 2160 采集端 16736 先后就绪，随后两端均为 `ack=False forced=True code=0`，最终 `FAIL Joint release`。没有收到正常关闭确认，管理端走了强制回收。已逐一确认两个进程均不再运行，工作目录仅见通用字体缓存。退出码 0 不能代替正常应答。

就绪消息在第一次请求画面之前发出。r7 日志未保留首个故障阶段，无法区分等待首帧、格式核验、数据传输、预览处理和其他异常。构造源联调未覆盖真实 WinRT 取帧。后续故障注入和退出修复见上文。

## r1～r7 准备阶段记录

2026-12-26，[JointStudy](T10_JOINT_STUDY.md) 的离线计算已接入独立的 [JointWatch 工程](../windows/Rightpad.Face.JointWatch/Rightpad.Face.JointWatch.csproj)。r1～r4 仅做采集适配和模拟回归。随后本人选择 A，主线使用本机官方模型和程序构造图联调，准备单次观察包。未启动摄像头，未读个人样本。没有改动并行算法工程、日常输入或相机设置。

### 官方模型构造联调与单次包

1. [回归入口](../tools/Test-FaceJointWatch.ps1)默认仅跑模拟。显式选择 `-PrepareObservation` 后，仍要先通过原模拟和编译，再由[准备脚本](../tools/Prepare-FaceJointWatch.ps1)调用[既有模型工具](../tools/Test-FaceModel.ps1)，核对固定 T08-3 清单和 3,206 个原始文件。任务副本仅增加本轮核验过的 natural.py，前后各核对 3,207 个文件。沿用官方 MediaPipe 1.4.0 CPU VIDEO 和本地资源，未更改网络设置，未监测官方组件的网络活动。
2. [构造源和离屏驱动](../windows/Rightpad.Face.JointWatch/JointPattern.cs)在独立 joint-check 包中运行，目录内没有 TinyVideo.exe。由内存生成 3840 × 2160 彩条，给每帧附带虚构曝光与独立控件读数。按实际单调时钟推进，错过周期不突发补帧。复用原始槽、帧信息接收、2 × 2 缩小、−22° 软件转正、1920 × 1080 输入、官方工作端、本机管道和 RFE1 回包校验。这里的 joint-eyes-view 只标识模型协议，图案源全程替代采集进程，失败不会切换相机。
3. 每轮独立验证预览停止、图像已写出但尚未读取回包时失焦、正常预热和计时。每个模型回包均核对序号、时间、画面摘要、无脸标记、光学字段、双眼与中心点缺测值。无脸可以正常结束并提示测量不足。停止时不展示部分报告，模型须返回 DONE，退出码为 0，无强制结束。工作目录仅允许通用字体缓存。
4. 通过后再装配 joint-once。核对联调和观察两个包的托管组件、运行时和基础证据完全对应，观察包另含本轮编译的联合采集端。启动证明绑定观察包清单。[启动入口](../tools/Start-FaceJointWatch.ps1)默认只作核验，先比对清单和脚本，再调用 `--proof`，不会枚举设备或占用单次标记。只有以后本人另选真实观察才可使用单次入口。新任务编号不能重置已使用的标记。

| 记录 | 结论 |
|---|---|
| [r5 编译](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r5/evidence/watch-build.log) | 构造彩条转换为只读区导致填色编译错误，改用可写 Span。未开始模型联调。 |
| [r6 官方模型联调](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r6/evidence/joint-pattern.log) | 三次正常退出，完整计时 16,035 毫秒。统计段 704 帧、451 次定位，450 次无脸、1 次过龄。此轮包只保留历史证据。 |
| **[r7 最终构建](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/watch-build.log)** · [模拟回归](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/watch-check.log) · [官方模型](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-pattern.log) | 零警告、零错误。预览停止未发推理请求，在途停止只发送一次并收完整空回包，均未发报告。完整计时 16,004.2 毫秒，含预热的推理共 530 次。统计段 745 帧、506 次定位，506 次无脸、0 次过龄。已查离屏窗口的测量不足文字及失焦清空。三次模型均正常应答退出，已核对 PID 无残留。 |

**本轮准备完成的包为 20261226-face-jointwatch-r7。** [3,216 项构造清单](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-check.json)和[3,219 项单次包清单](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/joint-ready.json)已互核。[启动证明](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/proof.log)和[只核验模式](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/verify-only.log)通过。r7 加强提前停止时的核验，异常或无对应启动记录的退出不能作为从未启动处理。收到退出行时立即查看进程是否已退出。10 个模拟释放检查通过，含异常、乱序、重复、缺项、PID 不符及未知输出。[六张离屏图](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r7/evidence/generated-files.json)与 r4 逐张相同。未调用真实观察入口，未发现真实工作目录、观察日志或单次占用标记。准备阶段到此结束，不继承任何取景授权。

## 纯模拟验证的结论

定位回包晚于下一帧时，仍能查到定位所用原帧的曝光。构造回归对 900 帧安排了 450 次定位，每次都让一帧新画面抢先送达。原方法左眼、右眼分别缺测的两个时段中，逐帧曝光与 ISO 中位数分别为 14 毫秒与 1200、10 毫秒与 600。新帧为 6 毫秒与 300，控件末次 ISO 为 750。两组统计都取到了预设的原帧值。曝光与 ISO 属于整帧，左右统计选取的帧集合不同。

模拟有一个源时间重复，另有一次未找到脸、一次双眼位置不全。初始和三次中断后各等三个点，第四个稳定点才进入对照。450 次回包中有 436 次可对照，覆盖 96.0%。这些数字由图案和时序决定，不能推算本人动作识别率，也不能解释真机自动曝光开关的效果。

## 采集和统计

1. [TinyVideo](../tools/Rightpad.Face.Camera/TinyVideo.cs) 的联合编译分支只接受 TailUhd60 和 15 号握手。按指定 Tail 2S 实例选择 3840 × 2160，允许 60、60000/1001 或 59.94 帧档。只为本次视频流请求对应格式，沿用软件转正 −22°，不写入曝光、对焦、变焦或云台参数。
2. [帧信息](../tools/Rightpad.Face.Camera/JointWire.cs)在 WinRT 帧有效期内读取曝光、ISO、增益和源时间。原 4K 图留在三个匿名共享槽内。管道帧头后附 80 字节读数、1 字节标志和可选的 58 字节控件读数。控件最多每秒查询一次，逐帧缺值保持空白。源时间与本机取帧时钟分开处理。
3. [接收端](../windows/Rightpad.Face.Camera/Program.cs)及[共享槽](../windows/Rightpad.Face.Natural/UhdSlots.cs)在发布前核对格式、槽号、帧号和时间。定位持有原槽，后到的帧不能覆盖它。[联合统计](../windows/Rightpad.Face.JointWatch/WatchFeed.cs)按采集顺序记录全帧数据和中断次数，随后用定位所持原图、帧号和采集时刻核对曝光。中断从对应帧开始生效，不能提前影响旧回包。
4. [眼区统计](../windows/Rightpad.Face.JointStudy/Eyes.cs)按双眼几何位置重获，连续间隔超过 65 毫秒重新计数。原暗带或 C 没有读数也能参与缺测解释。计算前后均要求帧龄小于 100 毫秒，至少 20 对且有效覆盖达到 70% 才发布眼区对照。联合路径保留原定位票据、哨兵及数值校验，跳过旧版额外区域测量和直方图。

## 窗口与单次保护

- [窗口](../windows/Rightpad.Face.JointWatch/WatchWindow.cs)打开后空闲。本人左键开始预览，画面时效小于 250 毫秒才能确认，预览限时 60 秒。确认后清图，预热 1 秒，自然看屏幕 15 秒。停止、失焦、最小化、刷新中断或超时会取消该次观察。最后一秒无定位回包、源时间无效、处理超时分别提示，均不发布残缺结果。
- [会话](../windows/Rightpad.Face.Natural/Session.cs)等待在途定位回包，随后相机与模型分别按自己的时限关闭。只有两端都正常确认并退出才显示结果。结果页切换窗口、最小化、关闭或满 5 分钟即清空。没有保存图像、导出测量或发送按键的按钮。[技术输出](../windows/Rightpad.Face.JointWatch/Program.cs)只放行受限的工作端身份、退出字段、固定阶段和状态、首个故障阶段及错误码。
- [单次入口](../windows/Rightpad.Face.JointWatch/SingleUse.cs)限定任务和包目录，核对包、运行时、工作端源码、模型和日志清单。离线证明绑定清单摘要。真机窗口前独占创建跨修订的单次标记，关闭、失败、未开始预览都不会自动重开。模拟仅用两个独立空文件核对拒绝、重复和占用行为。
- 官方模型构造测试与真实复测分开记录。构造测试使用与设备格式对应的尺寸和帧率声明，交付数量受内存拷贝和调度影响，不能当作设备帧率。

## r1～r4 隔离验证记录

[验证脚本](../tools/Test-FaceJointWatch.ps1)使用独立任务、空包源和单节点 Release 构建。单独编译普通版与联合版采集端。只有不引用设备程序集的 [Framework 构造检查](../tools/Rightpad.Face.Camera/JointWireCheck.cs)和 .NET 10 离屏模拟运行。最终候选目录为空。

| 证据 | 结果 |
|---|---|
| [r1](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r1/evidence/watch-check.log) | 模拟预览时刻过旧，预览交接被拒绝。改为按实际单调时钟推进构造序列，保留 250 毫秒保护。 |
| [r2](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r2/evidence/watch-check.log) | 延迟回包、构造图、单次保护和窗口回归通过。 |
| [r3](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r3/evidence/watch-check.log) | 加入严格帧率筛选、独立释放计时、停止原因、跳过旧统计和普通采集端编译。逐张复查六幅生成图。 |
| [r4 构建](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/watch-build.log) · [回归](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/watch-check.log) · [清单](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/watch-files.json) | 零警告、零错误，核对 133 项输入与构建产物。新增日志过滤和跨运行时检查，.NET 10 接收端直接解析 Framework 生成的三份帧头及读数，包含重复与缺失源时间、控件读数和临时缓冲清零。[27 个窗口情形](../windows/Rightpad.Face.JointWatch/WindowChecks.cs)均通过。[六图清单](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/generated-files.json)与 r3 逐图同哈希。 |
| [JointStudy r5](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r5/evidence/study-check.log) · [r6](C:/rightpad-artifacts/test-results/20261226-face-jointstudy-r6/evidence/study-check.log) | 原离线演示两次回归通过。完整和缺测示例统计不变，帧与定位页新增等待稳定计数。 |

构造界面可查看 [首页](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-home.png) · [预览](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-preview.png) · [计时](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-timing.png) · [关闭工作端](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-releasing.png) · [结果](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-result.png) · [中止](C:/rightpad-artifacts/test-results/20261226-face-jointwatch-r4/evidence/patterns/watch-stopped.png)。
