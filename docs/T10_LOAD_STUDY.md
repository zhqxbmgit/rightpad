# 第六阶段 · 游戏负载与长时间运行的无输出验证

**第六阶段已结束。** [仅游戏端逐帧检查](#逐帧权限与现场入口)没有开启识别。[真实双段对照](#真实游戏双段对照)、[固定视角复测](#固定视角复测)和[30 分钟后台真人验证](#长时间后台真人验证)的识别侧均为旧 B。不能据此推断 TCN 的游戏性能或长时稳定性。TCN 的[验收条件](T10_PERSONAL_MODEL_PLAN.md#验收与停止条件)要求游戏时面部链路全程使用 CPU。

下文按当时的阶段记录实现、失败及复测，旧权限和启动状态均已失效。

**2026-12-28 16:31 · [后台真人验证 endurance-r1](#长时间后台真人验证)已完整结束。** 计时 30 分钟，两个子进程正常退出，本人已主动交回，单次包不可再次使用。没有追加游戏对照、接键或部署。

**2026-12-28 15:59 · 本人另行同意一次[长时间后台真人验证](#长时间后台真人验证)。** 只读使用旧 B，允许摄像头和后台 CPU 识别，不留图、不接键。没有授权日常部署、换模型或追加游戏追踪。

**2026-12-28 15:53 · [固定视角复测](#固定视角复测)完成。** 本人已确认固定视角并主动交回结果。没有测试移动或转视角手感，个人汇总只在对话中判读。本次单次授权已用完。

**2026-12-28 15:46 · 本人要求[固定视角复测](#固定视角复测)。** 上次游戏中持续移动可能影响两段负载。沿用 gamepair-r2 的关闭与开启旧 B 对照。轻量候选仍在离线工程中。

**2026-12-28 15:37 · [降低 CPU 开销的构造比较](#缩图与旋转的构造比较)。** 已在独立 LoadStudy 中比较三种非个人绘图路径。未将候选接入现场 GamePair、已有试灯或日常输入。本人模型、触发逻辑均未更改。

**2026-12-28 15:33 · [真实游戏双段对照](#真实游戏双段对照)已完成。** 本人已主动交回汇总，现场任务已结束。对照所用的旧 B 没有改动。

**2026-12-28 15:16 · 本人已另行批准一次[真实游戏双段对照](#真实游戏双段对照)。** 第一段关闭识别。第二段打开 Tail 2S，只读加载已保存的旧 B，由 CPU 识别。每段 60 秒，自动切换和停止。本人不必记住切换时刻。禁止留图、训练、变更版本、接键或影响日常输入。下方相应未授权记录均按当时状态理解。

**2026-12-28 15:15 · [游戏端逐帧短检查](#逐帧权限与现场入口)已完成并收到本人主动回传。** r13 完整收到结果和关闭信号，包装进程退出码 0。游戏窗口时间戳可用，未确认光标从菜单变为游玩的信号，后续不可用该信号单独判定游戏状态。个人数据仅在对话中解释。不重开 r12、r13，不将此次数据当成识别负载对照中的关闭段。

**2026-12-28 15:11 · [单次逐帧检查](#逐帧权限与现场入口)改为游戏回前台后等 30 秒。** 本人反馈 r12 点击开始、回到游戏后一直没有开始计时。已同意仅在这次 10 秒检查中把光标降为诊断信号，未辨明菜单时也可以检查前台提交时间。这项许可不涉及正式游玩评价、两段识别对照或任何输入输出。

**2026-12-28 13:35 · [仅游戏端的逐帧权限预检](#逐帧权限与现场入口)已获授权。** 本人要求先解决逐帧计时权限再开游戏。已准备单次入口。游戏实测、普通权限演练和管理员预检结果分别记录。未授权摄像头、个人版、接键或改变日常输入。以下旧条目按各自时间理解。

**2026-12-28 13:20 · [进入游戏前的准备时间](#离屏操作和停止)从 15 秒延长至最多 3 分钟。** 本人需要更充裕的时间回到游戏。3 分钟是工程默认值，提前确认游玩状态就提前开始。准备时间单独计算。仅完成构造验证，真实游戏尚未运行。

**2026-12-28 · [游戏连测](#离屏操作和停止)默认每段 60 秒。** 本人反馈每段 20 秒太短，具体时长由工程先取一分钟。两段记录共两分钟，预热和切换另算，从进入游玩状态到自动停止约 2 分 10 秒。单独的游戏端信号检查及独立绘图短跑另计。下方旧记录保留当时的时长。尚无现场授权。

**2026-12-28 13:04 · [游戏帧事件、自动连测和双进程保护](#游戏帧事件构造验证)通过构造验证。** 现场绑定只编译为目标文件。未运行追踪，未查询实际游戏和桌面，未接入真实采集或个人识别。一次开始，中间不切出，结束自动停，结果稍后自愿回传。

**2026-12-28 12:39 · 《赛博朋克 2077》[一次开始两段](#离屏操作和停止)已通过构造验证。** 本人切出游戏不便。正常测量时自动从关闭识别转为开启识别，结束后自动停止，不切出游戏、不代按、不自动回传。仍没有现场入口。

**2026-12-28 · 本次范围只到独立构造验证。** 已有的个人识别方案和日常输入保持原样。这里测的是程序绘图在本机走完识别链路的成本，另用合成游戏帧时间核对比较方法。不能据此判断实际游戏掉帧、实际手感、本人模型准确率或整日稳定性。

[开发方案](T10_PERSONAL_MODEL_PLAN.md) · [工程](../windows/Rightpad.Face.LoadStudy/Rightpad.Face.LoadStudy.csproj) · [验证入口](../tools/Test-FaceLoadStudy.ps1) · [构造界面](#离屏操作和停止) · [现场边界](#现场前还缺什么)

## 验证范围

| 路径 | 本轮实际运行 | 没有做 |
|---|---|---|
| [本机计时](../windows/Rightpad.Face.LoadStudy/Bench.cs) | 四种程序插画、4K 三槽、官方 CPU 定位、同帧双眼裁切、一个合成 CNN、内存判定 | 真取景、个人样本、个人模型库、训练和输入输出 |
| [游戏帧统计](../windows/Rightpad.Face.LoadStudy/GameFrames.cs) | 程序提供目标标识、场景、显示流序号、呈现时间和丢事件标记 | 打开游戏、查找窗口、抓屏、跟踪进程、安装工具或改动覆盖层 |
| [对照与手感](../windows/Rightpad.Face.LoadStudy/Study.cs) | 固定时钟、虚构目标、模拟的安全状态和体验选择，回传到测试内存 | 本人操作、真实手感、剪贴板、联网和提交个人结论 |
| [持续运行](../windows/Rightpad.Face.LoadStudy/EnduranceChecks.cs) | 五分钟实时时钟绘图与八小时虚拟时间统计分开验证 | 数小时实际负载、真实游戏并行与长时真人取景 |

没有本人入口或单次真人包，不领取历史场次。无模拟按键、真实按键、鼠标、手柄或接收器输出。既有双灯窗口、失焦规则、手机、Steam Input、F7、驱动、正式设置均保持不变。

## 本机绘图结果

2026-12-28 的 `20261228-face-load-r3` 已完成 [All](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/summary.txt)。以下是不同进程各自预热后的计时窗口。定位段的有效次数统计至双眼裁切，完整段统计至 CPU 判定。

| 条件 | 有效次数 | 次/秒 | 帧龄 P95 / P99 | 平均逻辑核当量 |
|---|---:|---:|---:|---:|
| [关闭 20 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/off.json) | — | — | — | 0.005 |
| [定位含裁切 20 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/locate.json) | 762 | 38.10 | 43.2 / 44.2 ms | 1.691 |
| [完整 20 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/on.json) | 772 | 38.60 | 43.4 / 44.1 ms | 1.669 |
| [完整 300 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/soak.json) | 11,619 | 38.73 | 43.1 / 44.1 ms | 1.691 |

五分钟内预定 18,000 帧全部送出，6,380 帧在取用前被新帧替代，截止时 1 帧尚未完成。其余 11,619 帧均在 100 ms 内完成。前后半段分别为 38.66、38.80 次/秒，最长无新结果 46.223 ms，最大帧龄 49.157 ms。没有 ≥100 ms 的判定停顿。源频率高于消费能力时主动取最新帧，不能把 60 Hz 送入频率当作判定频率。

主进程与定位进程分别消耗 362.73 和 144.53 个 CPU 秒。单次平均等待及复制 9.02 ms、缩图旋转 12.47 ms、定位通信 12.20 ms、裁切 0.61 ms、构造 CNN 判定 0.19 ms。分段是经过时间，不能相加当作 CPU 时间。两次短跑之间有波动，完整段核当量略低不足以说明增加 CNN 会省资源。若现场确有争用，先检查缩图、复制与定位通信。

301 次资源采样中，合计私有内存由 432.89 增至 463.48 MiB，峰值 469.58 MiB，后半段增加 20.68 MiB。第 1 至第 5 分钟的定位进程私有内存为 184.29 → 184.20 MiB，主进程为 249.44 → 279.29 MiB。合计句柄从开头 859 增至第 1 分钟 965，后四个分钟点为 959、951、960、961。保留这组原始结果，不从单次净增加推断原因。

[构建](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/build.log)零警告、零错误。[8 个步骤](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/processes.jsonl)含非法参数预期退出 64，其余均为 0，均未超时。核对五次定位启动与应答退出 PID 一致、退出码 0、无需强停。完成当时核对 [45 项输入](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/inputs.json)、[10 项构造文件](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/check.json)及 [35 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence.json)。后续专项扩展了入口和脚本，按任务保留各版清单。

## 缩图与旋转的构造比较

在 [load-r11](C:/rightpad-artifacts/test-results/20261228-face-load-r11/evidence/pixels.log) 中单独运行 Pixels。[单线程 AVX2 候选](../windows/Rightpad.Face.LoadStudy/PixelKernel.cs)固定处理 3840×2160 BGRA，四像素平均、交换红蓝通道、1920×1080 旋转 −22°。保留两次插值的舍入顺序和边界填充。四幅程序绘图、全黑、全白、交错极值和八幅固定种子随机图共 15 例。与原路径逐字节核对两幅中间结果，每例每幅 8,294,400 字节，无差异。另验长度、重叠拒绝及清空。

[试验](../windows/Rightpad.Face.LoadStudy/PixelTrial.cs)使用原 60 Hz 插画源、真实 CPU 定位和合成 CNN。每轮独立启动定位，预热 4 秒、计时 12 秒。原版、候选、不超过 40 次的候选，先顺序后倒序各一次。第三种每次取最新帧前等到上次处理开始后 25 ms，不积压、不补跑，不按负载动态调节。表中为[两轮各自指标](C:/rightpad-artifacts/test-results/20261228-face-load-r11/evidence/pixels.json)的算术平均。帧龄从构造源发布前算到有效判定。CPU 覆盖测量程序和定位进程。

| 构造路径 | 缩图与旋转均值 | 有效判定每秒 | 平均逻辑核当量 | 两轮帧龄 P95 均值 |
|---|---:|---:|---:|---:|
| 原版 | 13.15 ms | 35.17 | 1.622 | 45.10 ms |
| 单线程 AVX2 | 7.95 ms | 44.29 | 1.387 | 39.80 ms |
| 单线程 AVX2，最多 40 次/秒 | 8.31 ms | 38.75 | 1.247 | 41.65 ms |

六轮均无过期和 ≥100 ms 判定停顿。限频候选相对原版平均核当量低约 23.2%，不限频候选低约 14.5%。仅供选择后续工程候选。按需限频可能改变实际响应时间，且本试验不含摄像头、本人模型、游戏帧测量和手感。不能推算实际游戏提升。未替换现有程序。核对 [29 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r11/evidence.json)、49 项输入和 10 个构造文件，含回归的八次定位均正常退出。六轮同进程私有内存起止读数分别约 474 与 630 MiB，另做重复启停诊断。

## 内存专项

**2026-12-28 15:39 · [六次独立启停](C:/rightpad-artifacts/test-results/20261228-face-load-r12/evidence/restart.json)。** load-r12 的 Restart 仅对上述最多 40 次的候选做单独诊断。每次重新打开构造模型，启动定位，预热 4 秒、测量 5 秒，在定位退出后再做两次完整回收，四幅程序插画一直持有。每次回收前托管占用 160.44 至 160.47 MiB，回收后 127.16 至 127.18 MiB，回收后托管已提交均为 137.73 MiB。主进程回收后私有内存 184.13 → 185.53 MiB，句柄 406 → 398。含回归共八次定位正常退出。已核对 [29 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r12/evidence.json)。结果支持短轮间临时分配可被回收，不足以解释 r11 的全部增长或证明长时间无泄漏。现场不执行强制回收。

[Memory](../windows/Rightpad.Face.LoadStudy/MemoryCheck.cs) 是独立的 190 秒构造诊断。同一进程保持相同四幅插画、定位进程和构造模型，在第 5、65、125、185 秒分别做一次回收前后对照。每个点仅在这个诊断进程内主动回收两次，中间等待终结器。该入口不进入 All，不能用它衡量时延，日常识别也不采用定时强制回收。

| [r5 记录](C:/rightpad-artifacts/test-results/20261228-face-load-r5/evidence/memory.json) | 回收前托管 MiB | 回收后托管 MiB | 回收后 GC 已提交 MiB | 主进程私有 MiB | 主进程 / 定位句柄 |
|---|---:|---:|---:|---:|---:|
| 5 秒 | 160.88 | 159.68 | 193.46 | 242.23 | 427 / 434 |
| 65 秒 | 167.11 | 159.68 | 199.46 | 247.72 | 422 / 541 |
| 125 秒 | 167.10 | 159.68 | 199.46 | 247.93 | 420 / 537 |
| 185 秒 | 167.18 | 159.68 | 202.65 | 250.26 | 417 / 528 |

三个一分钟间隔内，回收前托管内存各增加约 7.4 MiB，回收后首尾相差不足 0.002 MiB。同期主进程私有内存增加 8.04 MiB，GC 已提交内存增加 9.19 MiB，定位进程私有内存增加 0.54 MiB。定位句柄先升后降。退出定位并释放测量对象后，主进程仍有意持有四幅构造源，回收后托管内存为 127.14 MiB，随后清空插画并退出。

这支持临时分配和堆提交变化会影响私有内存读数。没有看到回收后托管对象占用持续上升。两场相互独立，不能把第一场的 30.59 MiB 逐项归因，也不能证明整日无泄漏。后续在实际获准的运行时长内继续核对趋势，暂不改动识别算法或回收策略。

## 工程边界

- [脚本](../tools/Test-FaceLoadStudy.ps1)只调用既有开发入口的 NewTask，固定外部离线 SDK、四个本机 NuGet 包、通用 CPU 定位环境、定位脚本和[阶段 1、2 的程序构造模型](T10_BINOCULAR_SYNTHETIC.md)。只读使用 `20261227-face-binocular-r10` 的 `synthetic.onnx` 及 `model.json`，校验摘要和模型契约。没有导入本人版本加载或训练组件。
- [入口](../windows/Rightpad.Face.LoadStudy/Host.cs)只接受专用构造目录中的固定动作，不收图像、模型、进程、窗口或用户路径参数。[隔离边界](../windows/Rightpad.Face.LoadStudy/FixtureBoundary.cs)只给共享代码补齐内存传输类型和旋转辅助。工程链接 Camera 中的像素旋转，未链接采集、发现或 WinRT 取景程序。
- [三槽](../windows/Rightpad.Face.Natural/UhdSlots.cs)只保留最新待取画面，已借出的原图直至本次裁切完成才释放。构造源按 60 Hz 调度，迟到跳过，不补发积压。沿用 [FrameBridge](../windows/Rightpad.Face.Demonstration/FrameBridge.cs) 的来源绑定、重复检查和缩图。在计时循环中分别测量取帧与复制、缩到 1920×1080 并旋转 −22°、定位往返、双眼裁切和构造分类判定。
- [定位进程](../tools/Rightpad.Face.Demonstration/locator.py)固定 CPU 单线程 VIDEO 模式，只收内存中的插画。沿用受限本机管道、进程身份与会话校验、创建即纳入作业、单个未完成请求、回包帧号与图像摘要核对。只从同一张 3840×2160 原图按解剖左右逐眼裁切 128×64。复用对齐、位置检查和 100 ms 有效期。图像和推理缓冲在使用后清理。
- [合成分类器](../windows/Rightpad.Face.Binocular/CpuModel.cs)用 ONNX Runtime 1.32.0，顺序、单线程、关闭自旋。实际计时不启用剖析。在独立的 32 组绘制眼图上核对 576 次内核执行均为 CPUExecutionProvider。复用[现行判定保护](../windows/Rightpad.Face.PersonalFit/Signals.cs)，判定仅在内存中运转。这里的“有效”指取到可信双眼并在帧到期前完成计算，包含不触发判定，与亮灯次数、动作正确率无关。

## 计时与资源口径

各段分别启动新进程。关闭段只运行计时和安全监测，定位段含绘图源、定位与裁切，完整段另加单个合成 CNN 和判定。预生成插画、加载运行时、握手和 4 秒预热都不计入测量窗口。预热帧晚到不计，结束后完成的请求不计入处理率。

- [帧龄](../windows/Rightpad.Face.LoadStudy/Metrics.cs)从构造源写入三槽前的单调时间戳算到完成判定。它不含镜头曝光、采集设备传输或动作确认所需的多帧等待。P50、P95、P99 用 0.1 ms 分桶上沿，均值与最大值用微秒原数。有效间隔另计，超过 2.5 秒的间隔保留真实均值与最大值，超出桶范围的分位数留空。
- 计划数等于调度跳过加已发布。发布数等于被新帧替代、截止时待取、截止时未完成和已处理之和。已处理再分过期、不可用、有效。有效次数除以整段秒数。首尾空白也纳入最长无新结果时间和 ≥100、≥250 ms 的停顿计数。
- [资源统计](../windows/Rightpad.Face.LoadStudy/Resources.cs)只读取本进程和已核对的定位子进程句柄。合计 CPU 秒除以实际墙钟秒为平均逻辑核当量，1.0 表示平均占用一个逻辑核的时间，不能直接当整机百分比。每秒采一次，保留合计私有内存、工作集之和、句柄和每分钟摘要。工作集之和可能重复计算共享页。构造源常驻插画、复制、定位脚本的图像一致性检查和统计本身也消耗资源。
- 显存仅检验已知数值和读数缺失两种统计分支。这里没有启用实际显存采集，实际报告为 `null`。CPU 执行证据不能证明零显存或零游戏影响。

## 离屏操作和停止

[界面](../windows/Rightpad.Face.LoadStudy/Panel.cs)不创建桌面窗口。首款游戏已选《赛博朋克 2077》。本人平时可打开菜单后点游戏外，但切出不便。**一次开始，保持游戏前台，由程序切换识别开关。** 此决定取代 r3 中间切出再确认的做法。下列窗口身份、游戏状态、帧时间和连接都由构造程序提供。

1. [选择目标](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/01-select.png)后点击[一次开始两段](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/02-confirm.png)，此时起最多有 [3 分钟准备](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/03-handoff.png)。回到游戏和[停在菜单](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/17-entry-menu.png)共用这段时间。准备好后再从菜单继续。确认游玩状态就自动开始预热，不必等满 3 分钟。等待期间没有计时窗口、帧事件计数器或识别负载。[到期仍未确认游玩](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/18-entry-end.png)就取消本次，不记录、不续跑。已进入游戏后又切出仍会停。目标须匹配窗口、进程、创建时间与会话。没有程序代按、切窗口或抢回焦点。
2. 先关闭识别，准备 4 秒、[记录 60 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/04-off.png)。[自动切换](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/05-auto.png)要求第一段数据完整、资源正常释放，并在截止后 500 ms 内再次收到同一目标的安全状态。通过后才启动定位与构造 CNN，再单独预热 4 秒、[记录 60 秒](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/07-on.png)。正常结束自动释放。只运行一对，不需在两段之间或结束时切出。
3. [保护逻辑](../windows/Rightpad.Face.LoadStudy/Round.cs)在测量中收到菜单状态、失焦、目标改变、状态不明、控制异常、断连、最小化、设备故障或停止路径不可用时终止。判定过期限 100 ms，心跳限 500 ms，启动限 25 秒，持续 2.5 秒无处理进展即停。保留大号停止按钮。中断不自动恢复。计时先到但退出确认前出现失焦，也不能开启下一段。
4. 结果可[稍后查看](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/09-feel.png)。不要求记住切换时刻，可以选说不准。手感变差的反馈优先。点击交给助手才生成摘要，仅交给构造内存接收端，失败不自动重试。自动切换不包括自动回传。

## 怎样判断两段可比

游戏提交和实际显示分别统计。显示帧可包含生成帧，不能把它们计入提交帧。构造检查刻意使用每秒 100 次提交和每秒 200 次显示，验证两套数值不会混算。帧来源不明、前后来源不同、测试条件标识变化均不作有效对照。若第二段明显更快也会提示差异，不能由此断言开启识别有加速效果。

同一目标、场景和显示流，先关闭再开启，两个等长窗口不重叠。需要连续序号和严格递增的微秒时间戳。每段至少 100 个间隔，覆盖至少 99%，首尾各缺失不超过 100 ms。丢事件、换流、时间倒退、重复、切出、未完成释放或第二段缺少有效工作均不能得到“两段接近”。

平均帧率按完整区间个数除以首尾时间跨度。帧时间用最近秩分位数。1% 低帧取最慢 1% 间隔的平均时长再求倒数，个数向上取整。另记超过 33.333、50、100 ms 的帧数、连续慢帧和每分钟超过 50 ms 的次数。

[构造对照](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/game-fixtures.json)中，平均帧率 100.0 → 96.2，P99 仍为 10 ms，但 1% 低帧 100.0 → 21.1，新增 9 个超过 50 ms 的帧。[结果页](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/11-slower.png)能提示检查负载。演练用的提示线是平均跌 ≥5%、低帧跌 ≥10%、P95 增 ≥2 ms、P99 增 ≥3 ms、超过 50 ms 增至少两帧或超过 100 ms 增多，任一即可。这些规则只用于提示，验收以本人体验为准。程序不会据此换设备、换模型或调手感。

## 复核入口

**进入游戏准备时间专项。** [load-r10](C:/rightpad-artifacts/test-results/20261228-face-load-r10/evidence/checks.log)用虚拟时钟验证等待、取消、失焦、断连和心跳异常。18 张离屏图中两张更新、两张新增，已查看这四张，其余与 r9 一致。[gameprobe-r8](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r8/evidence/checks.log)共 72 个场景、586 项断言，含 [20 组连测流程](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r8/evidence/game-only.json)。游玩状态在第 0.8 秒和截止前 1 微秒确认的两组，均完成两段各 60 秒的回放。恰好到期的组没有启动任何一段。单独 10 秒的信号检查也沿用相同的准备上限。构造等待使用虚拟时间，不占用系统追踪保护时限。实时时钟下的两段测量仍采用 r9 记录。

**当前 Auto 每段 60 秒。** [load-r9](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/automatic.json)用实时时钟和非个人绘图跑完一轮。按每段结束与开始时间之差复核两个窗口均为 60,000,000 微秒。各自有 5,999 个合成提交间隔，切换含第二次预热共 5.2024 秒，单独排除。关闭段没有定位和判定，开启段完成 2,521 次有效判定，42.02 次/秒，帧龄 P95 为 42.9 ms。[自动停止与退出](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence/auto.log)正常。逐张查看 5 张变化的离屏图，另 11 张与 r8 摘要相同。核对 47 项输入、10 个构造文件和 [27 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r9/evidence.json)。脚本中 Auto 的进程等待上限单独增至 180 秒，心跳与异常停止时限保持原值。以下为历史验证。

**Auto** 在 Check 之后运行[同进程自动连测](../windows/Rightpad.Face.LoadStudy/AutomaticTrial.cs)。首轮 [r6](C:/rightpad-artifacts/test-results/20261228-face-load-r6/evidence/auto.log) 通过。随后补充计时到期与失焦同时到达、游玩状态未知时的保护。[r7 构建](C:/rightpad-artifacts/test-results/20261228-face-load-r7/evidence/build.log)零警告零错误。[复测](C:/rightpad-artifacts/test-results/20261228-face-load-r7/evidence/checks.log)覆盖在途取消、菜单、断连、切换中止与延后查看。16 张离屏界面与逐张核对的 r6 一致。核对 47 项输入、10 项构造文件和 [27 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r7/evidence.json)。

[r7 结果](C:/rightpad-artifacts/test-results/20261228-face-load-r7/evidence/automatic.json)中关闭段没有定位与 CNN，开启段实际走完 785 次绘图判定，39.25 次/秒，P95 为 42.9 ms。两段各 20 秒，切换含第二段预热约 5.19 秒，单独排除。自动连测仅启动一次定位，正常应答退出。使用相同时间窗口回放合成提交和显示时间戳，仅验证统计口径。实际游戏帧率及本人体验均留空。

在 C:\rightpad 用 PowerShell 7 x64 调用 [Test-FaceLoadStudy.ps1](../tools/Test-FaceLoadStudy.ps1)。任务名固定前缀 `20261228-face-load-r` 后接未用过的正整数。Check 覆盖逻辑、真实 CPU 构造推理、取消与故障退出和离屏检查。Short 再跑三个 20 秒窗口。All 另加五分钟持续运行及汇总。只在获准重新做构造验证时使用全新任务名。没有现场模式。

- `20261228-face-load-r1` 完成初版三段计时。[首轮完整链路](C:/rightpad-artifacts/test-results/20261228-face-load-r1/evidence/on.json)得到 770 次有效判定。后续把截止时仍待取的最后一帧从已替代帧中单列。
- `20261228-face-load-r2` 完成[离屏和对照检查](C:/rightpad-artifacts/test-results/20261228-face-load-r2/evidence/checks.log)。逐张核对 15 张界面图，r3 同名图摘要逐项一致。
- `20261228-face-load-r3` 的[检查](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/checks.log)包括在途取消、数据源抛错、槽覆盖、来源重复、到期拒收、焦点切换、控制异常、独立心跳和回传失败。[八小时虚拟时钟](C:/rightpad-artifacts/test-results/20261228-face-load-r3/evidence/virtual.json)以 40 Hz 检查 1,152,000 次统计与保护，计数循环在当前线程测得分配为 0 字节。没有跑八小时推理。

- `20261228-face-load-r4` 的[内存诊断初次编译](C:/rightpad-artifacts/test-results/20261228-face-load-r4/evidence/build.log)失败。等待终结的对象数是 64 位，改为保留原始 long 类型。使用新任务复核。
- `20261228-face-load-r5` 的 [Memory 构建](C:/rightpad-artifacts/test-results/20261228-face-load-r5/evidence/build.log)零警告、零错误。[复测](C:/rightpad-artifacts/test-results/20261228-face-load-r5/evidence/checks.log)和[内存专项](C:/rightpad-artifacts/test-results/20261228-face-load-r5/evidence/memory.log)均通过。三次定位均核对同 PID 正常应答退出。复核 46 项输入、10 项构造文件和 [26 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r5/evidence.json)，离屏图与 r3 一致。专项目的是分析内存，三段和五分钟的常规计时结果仍取自 r3。

## 游戏帧事件构造验证

[GameProbe](../windows/Rightpad.Face.GameProbe/Rightpad.Face.GameProbe.csproj) 使用与 [LoadStudy](../windows/Rightpad.Face.LoadStudy/Study.cs) 相同的控制流程和统计方法。现有构造程序只能接收内置数据。没有接入现场目标选择、追踪或模型。仅查阅了本机 Windows 发布者的静态事件格式和 SDK 头文件，没有读取任何实际事件记录。

- [Windows 适配器](../windows/Rightpad.Face.GameProbe/WindowsSource.cpp)只用编译器的 `/c` 生成独立目标文件。设计上只接受已指定的前台窗口及其进程、创建时间和交互会话，核对 Cyberpunk2077.exe。事件源仅请求该进程的 DXGI 指定事件，拒绝失败后扩大采集范围。实际未链接进测试包。
- [构造 DLL](../windows/Rightpad.Face.GameProbe/Fixture.cpp) 用本机 SDK 构造内存记录，复用[解码器](../windows/Rightpad.Face.GameProbe/Decode.h)。只接受 Microsoft-Windows-DXGI 的 64 位 v0 事件 42/43、55/56。按线程和事件种类配对，剔除 TEST，拒绝失败状态、重启、倒序、缺失、重叠或混流。按成功提交调用开始时的 QPC 计时。排除预热开始的调用，窗口内开始的调用必须等到配对完成。回调到达时间不参与统计。
- 这条路径只统计 **DXGI 成功提交间隔**。显示帧、实际渲染帧、帧生成以及显存用量均未知。不能用这项统计认定屏幕到达率或帧生成状态。测试中另行提供的模拟显示时间仍与此分开。
- [进入游戏](../windows/Rightpad.Face.GameProbe/Probe.cs)演练从可见、活动范围自由的光标状态持续 250 ms，到隐藏且限制在客户区的状态持续 400 ms。两者只是候选信号。首次进入游玩状态的确认须在 3 分钟准备期内完成，回到菜单不会重置准备期。只有一个信号不启动，计时中信号丢失或回到菜单候选状态就结束。没有根据光标静止或居中断定正在游戏，也不观察按键。单段验证另设虚拟的 1 秒预热和 10 秒关闭识别窗口。
- [两段回放](../windows/Rightpad.Face.GameProbe/Pair.cs)覆盖同一目标一次确认、每段 4 秒预热和 60 秒计时、晚到事件处理、停止回执以及交接窗口。两段交换链、事件族、标记和同步间隔须匹配。每段使用独立计数器，上一段晚到的数据不能进入下一段。第一段清理后须在原截止时间起 500 ms 内再次确认安全。超出即停，不提示本人切出来补确认。第二段缺少有效识别工作时不给比较结论。
- [停止保护](../windows/Rightpad.Face.GameProbe/SessionGuard.h)用虚构时钟和内存对象演练创建前约定标识、创建后核对句柄、心跳、硬截止以及有限次清理。标识或句柄不匹配就不操作。只有正常释放、读取线程已退出、目标保持一致且无丢失才采用该段。即使补救清理成功也中止对照。
- [双进程演练](../windows/Rightpad.Face.GameProbe/ProcessChecks.cs)另用实时时钟和独立的合成数据子进程。保护方在父进程内单独维护模拟会话。三个子进程按顺序运行，分别正常结束、未报告关闭即退出及停止心跳。子进程仅通过标准输入输出传递固定消息，自行限时退出。没有启动 Windows 追踪会话，现场独立保护仍待接入和验证。

在另行获准复跑构造验证时，使用 PowerShell 7 x64 和 [Test-FaceGameProbe.ps1](../tools/Test-FaceGameProbe.ps1)，任务名为 `20261228-face-gameprobe-r` 加未用过的正整数。只从本地离线构建。没有本人入口。

| 任务 | 可复核结果 |
|---|---|
| gameprobe-r7 | 每段 60 秒版本的[构造检查](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r7/evidence/checks.log)共 70 个场景、544 项断言，含 [18 组连测](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r7/evidence/game-only.json)。核对两段各自在第 30 秒仍计时，第二段第 50 秒遇菜单时停止且不评分。单次模拟会话的保护上限改为 70 秒，构造检查演练 66 秒到期。心跳限仍为 500 ms。 |
| gameprobe-r1 | [36 个构造场景](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r1/evidence/checks.log)通过，覆盖字段、窗口、计时、事件配对和中断。 |
| gameprobe-r2 → r3 | [初次两段检查](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r2/evidence/checks.log)发现切换期限到达已停止，但误报为取消。改为读取交接失败原因，补验 499,999 与 500,000 微秒两侧，[复测](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r3/evidence/checks.log)通过。 |
| gameprobe-r4 → r5 | [模拟保护](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r4/evidence/checks.log)通过后把保护回执接入两段流程。[r5 检查](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r5/evidence/checks.log)共 66 个场景、482 项断言，含 17 组两段流程。 |
| gameprobe-r6 | [最终检查](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence/checks.log)共 69 个场景、502 项断言。新增[三个双进程场景](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence/game-only.json)，未报告关闭的子进程按预期以 23 退出，保护方在最后心跳后 3 ms 模拟清理。另一个子进程仍存活但无心跳时，保护方在 529 ms 模拟清理。三个子进程均已退出。这是单次记录，不保证实际响应上限。核对 28 项输入、4 个构造文件、[12 项证据](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence.json)及 [8 个步骤](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence/processes.jsonl)。原生 DLL [只导入 KERNEL32](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence/imports.log)，托管工程的原生调用仅限[四个构造接口](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r6/evidence/exports.log)。 |
| load-r8 | [原控制流程回归](C:/rightpad-artifacts/test-results/20261228-face-load-r8/evidence/checks.log)通过，16 张离屏图与 r7 摘要一致。[重新连测](C:/rightpad-artifacts/test-results/20261228-face-load-r8/evidence/automatic.json)用程序绘图完成 713 次有效判定，35.65 次/秒，帧龄 P95 为 44.9 ms，切换和预热约 5.20 秒。三次定位进程均正常应答退出。核对 47 项输入、10 个构造文件和 [27 项证据](C:/rightpad-artifacts/test-results/20261228-face-load-r8/evidence.json)。 |

[r5 构造结果](C:/rightpad-artifacts/test-results/20261228-face-gameprobe-r5/evidence/game-only.json)中，同速组为每秒 100 次提交，仍等待本人手感。第二组人为加入 10 个 70 ms 间隔，平均提交率仅下降约 3%，P99 不变，但 1% 低帧下降 75%，程序提示查负载。此处均为人工指定的输入与预期，真实游戏结果为空。

## 逐帧权限与现场入口

**2026-12-28 15:13 · r13 游戏窗口检查通过。** 前台倒计时后收到 `warm`、`recording`、`drain`、`released`、`complete`。游戏窗口的 10 秒 DXGI 提交间隔已通过单流、配对、时间顺序、事件丢失、覆盖度以及释放检查。随后在交互会话核对到 FrameAccess、CheckFrames 和 FrameSimulation 进程均为零。结果由本人决定是否交回，个人数字不写入文件。这是游戏端计时与停止路径验证，没有运行个人识别或测量其对游戏的影响。

**2026-12-28 15:12 · gamecheck-r13。** [构造检查](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r13/evidence/offline.log)在始终无法判断光标状态时完整等待 30 秒，再自动预热 1 秒、检查 10 秒、停止和核对模拟时间戳。编译期核对 3 分钟边界、迟至最后 1 ms 切回也有完整准备期、倒计时失焦中断和光标信号提前出现不缩短准备期。已查看 6 张离屏图并核对 [22 个证据文件](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r13/evidence.json)。新包仅打开一次。真实预检再次报告 `READY guard=closed frames=120`，点击开始后依次报告 `select`、`armed`、`front`。

**2026-12-28 · r12 后续。** 旧面板只回报 `CLOSED`，没有游戏数据和中断环节，无法据此确定原因。原来的入口要求先看到可见且自由的系统光标，再看到隐藏且受限的光标。本人已同意这一次重试不依赖上述变化。旧包已用，原权限进程已退出。

**2026-12-28 14:57 · gamecheck-r12 真实预检通过。** 本人在开游戏前主动确认 Windows 管理员提示。进程管道回报 `READY guard=closed frames=120`，同时核对到就绪界面。独立进程成功清理空会话，隐藏窗口的 120 次成功提交均取得对应调用区间内的真实事件时间，读取与追踪已停止。本次只证明测试窗口的逐帧来源和停止路径可用。真实游戏提交、菜单区分及识别影响仍需各自验证。

本人同意只验证《赛博朋克 2077》游戏端，要求逐帧时间，且管理员确认应在进入游戏之前。普通启动令牌为 Medium，Windows 启用安全桌面。空会话[返回拒绝访问](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r1/evidence/access.log)，没有创建追踪。没有修改用户组、UAC、任务、服务、驱动或正式设置。不得由助手代点权限提示。

另用自有 Direct3D 测试程序查验累计计数。r2 和 r4 的头文件编译问题已修复。r3、r5 至 r7 核对查询权限和无提交计数的情况。对已绘制的无焦点微型窗口，[r8 旧式交换链](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r8/evidence/frames.log)可数出 20 和 40 次，[r9 翻转交换链](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r9/evidence/frames.log)始终为零。此路径已移除，没有将计数、屏幕刷新率或识别速度当作逐帧时间。

1. [准备脚本](../tools/Test-FaceGameCheck.ps1)仅在专用任务目录离线构建和模拟，正常演练不请求管理员权限。r10 缺少共享 System.IO 引用，已补齐。[r11](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r11/evidence/offline.log)验证双进程和隐藏窗口。[r12](C:/rightpad-artifacts/test-results/20261228-face-gamecheck-r12/evidence/offline.log)另跑完 1 秒预热、10 秒实时时钟和合成逐帧回放。已看过五张离屏图。仅 [FrameAccess](../windows/Rightpad.Face.GameCheck/FrameAccess.cpp) 有系统事件追踪入口。未在普通演练中运行它。
2. [单次启动](../tools/Start-FaceGameCheck.ps1)核对准备摘要、源码及包内文件。默认只核对。现场打开的[普通权限界面](../windows/Rightpad.Face.GameCheck/Screen.cs)锁定本次助手文件并领取一次标记。本人明确点击申请按钮才会通过 Windows 正常授权对话框启动本地未签名的 FrameAccess.exe。安全桌面可能无法使用手机，不自动申请、不修改策略。已领用的包不能重开。
3. [独立保护](../windows/Rightpad.Face.GameCheck/Watch.h)通过匿名共享对象与进程句柄监视本次会话，先用无提供者的空会话验证停止，再由[隐藏测试窗口](../windows/Rightpad.Face.GameCheck/CheckFrames.cpp)发送 120 次真实 Present 调用。[控制器](../windows/Rightpad.Face.GameCheck/Controller.cs)将每一个开始时间与同一次调用前后的 QPC 区间核对，检查故意放慢的一次间隔，确认读取和会话都已停止才提示打开游戏。失败就停，不能直接进入游戏。
4. 通过预检后，助手最多等待 15 分钟，不保持活动追踪。游戏已打开时可保持暂停。本人从面板点一次开始后，有 3 分钟切回游戏。只接受唯一的 Cyberpunk2077 进程，限定已选择的窗口、会话和进程创建时间。首次核实目标在前台后单独倒数 30 秒，供本人继续游戏。两段准备时间都不启动游戏追踪。此后才创建限定该 PID 和指定 DXGI 事件的临时会话，预热 1 秒，检查 10 秒，自动停止并复核目标。回到前台后若检测到失焦、最小化或目标变化即中断。游戏内不显示倒计时，不抢焦点、不代按。本人保持游戏在前台约 45 秒即可，之后可方便时再回面板。
5. 面板仅自动报告技术阶段及失败代码。提交间隔数、频率、P99 和光标变化标志需本人主动点击才交回。无 ETL、截图、剪贴板或网络回传。光标变化只是线索。取得的提交时间只说明前台窗口的逐帧来源可用，不能据此确认游玩状态、显示帧、帧生成或识别影响。

## 长时间后台真人验证

**2026-12-28 16:31 · 真人运行结束。** 已收到 `STAGE releasing`、`CAMERA released=True`、`LOCATOR released=True`、`STAGE complete`。包装脚本按原 PID 核对正常应答、无强制退出及退出码 0。本人点选交回后收到完整时长的合规汇总和 `CLOSED`，包装进程返回 0。复核本包采集进程无残留，领取标记保留。没有留图、训练、修改模型、切换日常输入或部署。个人汇总及其判读仅在对话中，以下构造测试数字不能代表本人的实际数据。短时游戏对照与本次长时间后台运行两项分别完成。没有连续整日运行结论，也未验收按键或动作准确率。

**2026-12-28 16:01 · 本人已点开始。** 已收到定位与取景就绪、预热和 `STAGE running`。此时仅能确认正式计时已经开始。后续需核对采集及定位退出、完整计时和本人主动交回。

**2026-12-28 16:00 · endurance-r1 已校验并打开单次面板。** 已收到普通桌面保护通过及 `READY panel=idle`。本包已领取，不可重开。面板就绪不代表已点开始、已取景或已完成真人运行。收到实际释放与本人交回后再记录现场进度，个人统计只留在对话中。

[独立工程](../windows/Rightpad.Face.Endurance/Rightpad.Face.Endurance.csproj)和本包采集组件均已离线编译。[构造验证](C:/rightpad-artifacts/test-results/20261228-face-endurance-r1/evidence/offline.log)分开验证了 1800 秒虚拟时钟（72000 个处理回调、10 秒眼部不可用和一帧过期）及 60 秒实时时钟 CPU 插画（2183 个有效帧）。另验手动提前结束、心跳中断和重复启动拒绝，三次定位进程均按原 PID 应答并正常退出。插画组句柄 871 → 987，触发需复核提示。实际运行看分段及最终变化，不能凭构造组短时增量判断泄漏。已核对 64 项输入、19 个包文件和 [12 项证据](C:/rightpad-artifacts/test-results/20261228-face-endurance-r1/evidence.json)，查阅四张构造图，包括[开始](C:/rightpad-artifacts/test-results/20261228-face-endurance-r1/evidence/01-ready.png)和[运行中](C:/rightpad-artifacts/test-results/20261228-face-endurance-r1/evidence/02-active.png)。构造过程没有取景或访问本人模型。

本次取 30 分钟作为工程默认时长。本人点一次开始，正常使用电脑即可。可以最小化、切换窗口或自然移开视线。准备时先取得有效双眼画面，预热 4 秒后自动计时。结束自动关闭采集和定位，先在本机看结果。提前关闭就停止，不提交残段。结果页点「交给助手并关闭」才交回汇总，点「仅关闭」则不交回。无需打开游戏、额外提权、录屏、做特定动作或记录开始结束时间。

- [单次入口](../windows/Rightpad.Face.Endurance/PairWindow.cs)使用独立进程和大按钮。普通桌面及小米控制保护在准备、运行、结束时检查。读取现有接收器状态快照，异常就停止面部验证，不改接收器。只在点击开始后才由[旧 B 只读入口](../windows/Rightpad.Face.GamePair/CurrentB.cs)加载当前版。禁止换版、接键、训练和存图。
- [识别](../windows/Rightpad.Face.Endurance/Vision.cs)沿用原版 TailUhd60、4K 三槽、同帧定位与双眼裁切、CPU 推理和内存判定。保护线程检查面板心跳 500 毫秒、源时间无进展 2.5 秒及总时限。准备限 25 秒。画面有更新但眼部暂不可用时继续统计，失效的判定不延续。确认两个子进程正常释放后才接受结果。
- [运行统计](../windows/Rightpad.Face.Endurance/Session.cs)每秒读取本进程及已握手的采集、定位子进程 CPU、私有内存和句柄。30 分钟分成六段，分别累计处理和有效识别帧数、每五分钟的内存。P95 是有效帧从取景到判定的耗时。停顿按处理回调间隔 ≥250 毫秒统计，包含两端空档。有效帧要求双眼可用且 100 毫秒内完成，包含无动作判定，不能表示触发率或准确率。
- 自动提示仅供筛查。任一段有效帧平均不足每秒 1 帧时提示覆盖不足。后半段私有内存增加至少 64 MiB、句柄净增至少 100，或末段处理量比首段少超过 20% 时提示复核。还应结合分段趋势、视线离开和本人体验判断。未触发提示不能证明整天无泄漏。现场不强制回收。
- [离线准备](../tools/Test-FaceEndurance.ps1)在新的任务目录生成两份源文件副本。先核对源文件哈希，只调整本包的摄像头时限，主端 1850 秒，TailUhd60 子进程 1870 秒。原有工程和已用包均未更改。构造包没有采集程序。[现场包](../tools/Start-FaceEndurance.ps1)不带构造模型、游戏助手或逐帧追踪。只允许一次领取，封包校验、技术状态和个人自愿交回分开处理。

## 固定视角复测

**2026-12-28 15:53 · gamepair-r3 已结束。** 真实预检通过，原游戏窗口前台确认、两段各自的预热计时、第一段停止与交接、第二段定位和采集就绪均有技术应答。收到 `CAMERA released=True`、`LOCATOR released=True`、`STAGE complete`。复核本次追踪、测试窗口与采集进程均已退出，随后收到本人固定场景确认及自愿回传，面板关闭，包装进程返回 0。未重训、接键或改动正式配置。判读须同时看平均提交速率、1% 低帧、P99 和明显长帧。此轮不评手感，不代表轻量候选或长时间运行结果。

**2026-12-28 15:49 · gamepair-r3。** 本人要求本轮复测后，另建全新任务，与 r2 的 74 项构建输入逐项比较，仅 PairWindow.cs 的操作提示、场景确认和手感反馈流程改变。测量和识别代码完全沿用，未引入 AVX2 候选。[构造检查](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r3/evidence/offline.log)跑满 30 秒准备、两段各 60 秒，核对 [25 个证据文件](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r3/evidence.json)、13 个进程步骤，查看 8 张离屏图。仅本人主动点击后交回汇总。控制状态检查通过，已打开单次普通权限面板，不得重复打开该包。

本人在上次结束后另行要求重新测试，指出持续移动可能影响帧率差异。本次仅允许一轮相同的两段，沿用下节的自动切换和保护流程。使用新的单次包，原包不再启动。第二段才允许 Tail 2S 取景并只读使用旧 B。无留图、训练、接键或配置变更。

先在安全且人车较少的地点固定视角再暂停。切回游戏后有 30 秒从菜单继续。两段均保持实时场景，角色不走动，视角不转动。本人可以自然眨眼和活动，不用刻意做动作。场景确认由本人点选，程序不抓屏，不检测按键或移动。场景未确认则不比较。两项手感留空，不能解释成体验相同。结果仍须本人主动交回。

比较本次开关识别的相对变化和帧时间，另与上次变化方向、幅度对照。不同场景的绝对帧率不能直接相减来估算识别成本。固定视角减少了镜头运动带来的变化，无法消除场景动态、负载波动和先后顺序的影响。不得据此认定上次差异全部来自单一原因。

## 真实游戏双段对照

**2026-12-28 15:33 · gamepair-r2 现场结束。** 预检通过，按顺序核对前台、第一段预热与测量、读取释放和第二段准备。定位、采集均明确就绪，第二段预热与测量完成。收到 `CAMERA released=True`、`LOCATOR released=True`、`STAGE complete`，随后收到本人主动回传和关闭信号，进程返回 0。未见 FrameAccess、CheckFrames、FrameSimulation、TinyVideo 或本次面板残留。个人汇总仅在对话内判读。后续性能分析优先用构造材料。不能从单对窗口判定全部差异的原因，也没有长时取景结论。

**2026-12-28 15:25 · 已打开 gamepair-r2 单次普通权限面板。** [r1](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r1/evidence/build.log)在选取连接快照的字节串匹配处编译失败，改用 IndexOf。[r2 构建](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r2/evidence/build.log)零警告零错误。[完整构造对照](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r2/evidence/offline.log)在没有光标状态变化的情况下按真实时钟等待 30 秒，再预热和切换两段各 60 秒。两段各 5,999 个构造提交间隔，第二段 2,039 次有效的绘图判定。定位子进程应答并正常退出。复核 [13 个进程步骤](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r2/evidence/processes.jsonl)和 [25 份技术证据](C:/rightpad-artifacts/test-results/20261228-face-gamepair-r2/evidence.json)，逐张查看 8 张离屏图。用模拟消息核对正常汇总、未确认场景、缺少退出、错误进程、清理失败、重复回传、多余内容和没有完成标记。普通权限实机只读连接检查通过。已使用的一次入口不能再启动。

现场授权仅限这一次《赛博朋克 2077》双段。与此前单独的 10 秒游戏检查分开，不能凑成一对。严禁读取样本、测试其他版本、改设备设置、发送按键或修改日常输入。现场失败后不自动重来。

- [准备](../tools/Test-FaceGamePair.ps1)固定本机离线 SDK、CPU 运行时、模型和脚本摘要，另建任务。构造目录不含真实追踪助手或采集程序。单次目录不含构造模型、模拟追踪助手、训练入口或样本。由[现场启动器](../tools/Start-FaceGamePair.ps1)核对清单。打开面板前只检查设备身份和控制状态。本人点击申请才请求本次 Windows 提权。仅 FrameAccess.exe 家族获得追踪权限，个人版和采集在普通权限下运行。
- [操作面板](../windows/Rightpad.Face.GamePair/PairWindow.cs)先查空会话停止保护和隐藏测试窗口 120 个逐帧时间。本人点开始后最多 3 分钟回到游戏。回到原前台窗口后再给 30 秒从菜单继续，随后 4 秒预热，记录 60 秒。中间不切出。[控制器](../windows/Rightpad.Face.GamePair/PairRun.cs)查第一段时间覆盖、释放应答和目标连续性。须在第一段截止后 500 ms 内通过交接，才进入第二段准备。两段分别创建临时追踪，首次就绪、切换、预热不计入样本。第二段得到有效双眼推理后才开始 4 秒预热和 60 秒计时。两段提交链、事件族、同步与标记须匹配。
- [只读入口](../windows/Rightpad.Face.GamePair/CurrentB.cs)沿用 v1 格式、当前用户访问控制与本机解密。该格式没有训练方法标签。按本人此前确认，要求当前版的创建时间落在 12 月 27 日三轮示范那次会话内。只取启用版的密文，验证摘要、契约、维度和 CPU 后端。无备用版、保存、切换或删除入口。持有同一模型库互斥锁。不开样本目录，不输出个人模型标识。
- [第二段识别](../windows/Rightpad.Face.GamePair/Vision.cs)沿用 TailUhd60、UHD 三槽、缩图旋转、同帧定位与双眼裁切，逐帧清理中间缓冲。判定仅在内存中运转。定位与采集子进程在创建时加入各自的退出保护作业，必须核对正常应答。时间窗口内需要有效推理且不能长时间缺测。有效指在帧到期前完成判定，不等于触发或识别准确率。CPU 与私有内存按普通权限控制进程、定位和采集两个子进程累计，不含游戏或追踪助手，不代表整机百分比。显存未采集。
- [控制检查](../windows/Rightpad.Face.GamePair/Protection.cs)只读接收器现有诊断文件尾部的最新连接快照，允许原有写入和轮转。核对接收器与发送会话连续、仍连接、快照与心跳新鲜、未新增断连或鼠标输出失败。无触摸活动要求。原快照约每秒一次，有检测延迟，不能代替本人感受。状态无法确认、前台丢失、目标变化或心跳异常即中断。停止操作仍可打开菜单后点到游戏外。仅打开菜单不能保证停止。识别另有独立心跳检查和总时限。
- 游戏内无叠加提示，保持前台约 3 分钟即可，允许稍后再查看。本人确认测量中全程在玩且场景接近后，才做性能比较。鼠标、转视角可以选说不准。进过菜单、场景变化或说不准则不给性能结论。回传仍须本人主动点击，用户结果不写项目文件。

## 现场前还缺什么

这是原先游戏端短检查后的问题。逐帧权限、双段衔接、固定视角和 30 分钟运行已有上文记录。原有单次许可已用完。游戏内系统光标曾保持在中心，不能只靠进入菜单判定结束。测量失败应停止，不自行提权、改驱动或用识别处理率代替游戏帧时间。

以后如获准验证 TCN，优先同场景比较关闭与开启识别，保留充裕准备时间、自动停止和本人主动交回，不要求中途切出。小米控制有异常就结束面部测试。无需为此重新采样训练或重跑曝光对照。接键与部署单独决定。
