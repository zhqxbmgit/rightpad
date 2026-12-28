# 双眼短示范与同帧定位

## 本人看图选一组

**2026-12-27 19:55 · 选图版已使用。** 本人另选 A 同意一次本场内存体验。19:54:19 领取 `20261227-face-choices-used`，19:55:35 [技术退出记录](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/release.log)确认采集 25040 和 CPU 定位 8048 正常应答，均未强停，退出码 0。复查无残留。技术记录仅有五行启停状态，不含个人结果。63 项输入、14 项单次清单、此前五包与夜间 129 项原输入复核通过。眼图已清空，未训练，本次授权已结束。下文待命状态为启动前记录。

**2026-12-27 19:52 · 阶段 3，`20261227-face-choices-r4` 已完成无设备验证及单次备包，尚未启动。** 本人选 A 仅授权开发、隔离构建、构造验证和备包。后续取景须另行同意。以下是现行操作。下面 readback、events 等旧版的自动配对条件和启动状态仅用于追溯。

### 怎样选

1. 本人点开预览并确认看得清。沿用原有六段约 27 秒，顺序为自然、右、左、自然、左、右。按平时的力度轻闭一次就放松，另一眼可以跟眯。允许正常眨眼、休息或跳过。
2. 等采集、定位和在用画面全部释放后，每个有候选的单眼段单独显示。[右眼示例](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/choose-right.png)和[左眼示例](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/choose-left.png)均按本人左右排列。点最符合刚才动作的一整行即可，相似的任选。每页最多三组，必要时[看下一页](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/more.png)。眨眼、方向错、看不清时不选，找不到合适的一组就排除该段。
3. 在[总览](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/review.png)点已选的单眼段可以重选或排除。两段自然观看允许普通眨眼，点卡片排除不合适的一段。已排除的段不能恢复。最后确认余下各段或全部排除。仍沿用从打开预览起全场 120 秒的上限，选图和总览显示余时。停止、失焦、最小化或超时均清空，不会代选。
4. 仅在本场确认后核对每类至少一次配对，随后清空眼图。是否把[结果页](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/done.png)可见文字交给助手由本人决定。保留下方文字回传边界。无须截图。所有链接图片均为程序绘制。配对成功只表示找到了本人确认的画面，不能推断个人模型表现。此版不存样、不训练、不接键，事后也没有可用来训练的眼图。

### 选图依据与验证

- [候选排序](../windows/Rightpad.Face.Demonstration/CandidatePicker.cs)比较准备期与提示期间两眼各自的局部变化，兼顾提示侧、相邻帧、外观和时刻差异。跟眯、多次变化、仅一帧清楚均可供选择。普通眨眼或反向动作也可能出现，由本人判断。候选顺序不构成识别结论。原来的单眼自动判断只留作构造回归，自然段保留原有无操作对照。
- [片段](../windows/Rightpad.Face.Demonstration/Trial.cs)只保留每段至多六对单眼动作候选，提示前后和未选入候选的单眼段画面立即清空。临时排序不改原图，单眼标签只对应本人选定并确认的一帧。中断不拼接，缺图不补帧。沿用上版采集、定位、裁切、时限与退出记录。[场次控制](../windows/Rightpad.Face.Demonstration/Guide.cs)按页面和段号校验点击，切页防连点。[界面](../windows/Rightpad.Face.Demonstration/GuideWindow.xaml.cs)离开选图页清空显示缓冲和位图。
- [r2 的失败记录](C:/rightpad-artifacts/test-results/20261227-face-choices-r2/evidence/checks.log)来自漏一帧后恰好相隔 100 毫秒的构造用例。保留原有过期保护，分开验证 90 毫秒短缺图和 100 毫秒中断。[r4 检查](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/checks.log)通过 1,450 项逻辑和 282 项离屏断言。48 组构造时序中 40 组指定画面并非第一项，全部核对到指定原图。另 8 组不同姿态多于候选上限，指定单帧均在第一页。满容量 1,800 对构造输入，生成候选用时 19.0 毫秒，确认清空用时 9.8 毫秒。不能作为本人准确率。
- [r3](C:/rightpad-artifacts/test-results/20261227-face-choices-r3/evidence/locator.log)和[r4 计时联测](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/locator.log)均由 CPU 定位绘制人脸。来源退出后模拟点选四段，两段自然观看一起确认，六段均追溯到预设来源，结束保留零帧。r4 实际提示约 27.4 秒。采集适配器只编译。[单次清单](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/ready.json)和[离线证明](C:/rightpad-artifacts/test-results/20261227-face-choices-r4/evidence/proof.log)核验通过。复查 63 项输入、14 项单次清单、五个已用包和夜间清单 129 项原输入通过，无本轮测试进程残留。

## 结果页文字回传

**2026-12-27 19:41 · `20261227-face-readback-r1` 已使用，不复用。** 本人无法截图，明确要求再来一次并由助手看结果。沿用 events-r15 的取景、定位、裁切、动作配对和标签规则。新单次包仅调整单次身份与保护、结果交付及相关校验。本人体验后，阶段 3 仍需改进单眼动作选帧。下方旧版「只在窗口显示」的说明按对应版本理解。

- 取景和定位结束，本人确认后清空眼图。结果页点绿色「交给助手并关闭」，本次对话接收页面上可见的三栏状态及未配对原因。已经配对的栏不附带其他段情况。文字可能保留在本次聊天及工具记录中，不写入技术日志和仓库。「仅关闭」、失焦、全部排除或故障均不提供结果。不截屏、不传眼图、时刻、曲线和分数。
- [启动脚本](../tools/Start-FaceDemonstration.ps1)将固定字段与技术退出记录分开。只在完整退出、释放校验和旧包核对通过后返回一次。[离屏构造界面](C:/rightpad-artifacts/test-results/20261227-face-readback-r1/evidence/reasons.png)仅为示例。[构造逻辑与界面](C:/rightpad-artifacts/test-results/20261227-face-readback-r1/evidence/checks.log)通过 810 项逻辑断言、163 项离屏断言，含连点、过期点击、不交付、清空和可见字段核对。[计时联测](C:/rightpad-artifacts/test-results/20261227-face-readback-r1/evidence/locator.log)六段均核对原始帧。[单次包](C:/rightpad-artifacts/test-results/20261227-face-readback-r1/evidence/ready.json)和只核验通过。
- 19:40:51 领取 `20261227-face-readback-used`，19:41:31 [技术退出记录](C:/rightpad-artifacts/test-results/20261227-face-readback-r1/evidence/release.log)确认采集 3884 与 CPU 定位 22524 正常应答退出，未强停，退出码 0。复查无残留，记录仅含五行技术状态。14 项单次清单、此前四包和夜间清单 129 项输入复核通过。未保存样本或训练，本次授权随退出结束。

## 按实际动作配对

**2026-12-27 19:37 · `20261227-face-events-r15` 已使用，禁止复用。** 本人选 A 同意一次取景和仅本场内存配对，中断后要求继续。确认当时没有领取标记、创建正式日志或会话目录，核验通过后只启动一次。19:36:15 领取单次标记，19:37:02 [退出核验](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/release.log)通过。采集 18656、CPU 定位 12200 均正常应答，未强停，退出码 0，复查无残留。14 项包清单、此前三场的标记及退出记录、夜间原清单与 129 项输入均相符。未留存眼图或配对结果，不接续训练。实际配对和未配原因等本人反馈，不能由进程状态推断。下方为启动前记录。

**2026-12-27 19:27 · 新包 `20261227-face-events-r15` 已通过离线准备，未开窗、未取景，单次标记未领取。** 本轮仅限独立开发、构造验证和备包。本人另行明确同意后才可启动一次单次短示范。只允许该场内存配对，不留样、不接续训练、不接键。预览、同帧定位、取景参数和退出保护沿用上版。旧包均不可重开。

**2026-12-27 晚 · 本人复测后选 D，预览正常，左右眼均未配对。** 未报告自然观看结果。此前没有保存眼图、逐帧变化或个人配对记录，无法确定现场原因。本人随后选 A，授权保留定位修复，重做第三阶段的动作配对并准备体验包。旧版两次体验已经给出改进方向，不重做同版测试。

### 本人操作

仍用原来的预览、六段约 27 秒、取景结束后一次确认。按平时的力度轻闭一次就松开，另一眼可以明显跟眯。正常眨眼，不必特意等到提示结束。没做对或不确定的段仍可排除。每一类至少一段配到对应画面才显示「已配对」。未配上的一侧分别显示两段的原因，不要求立即重做。原因只在本场窗口显示，结束即清空。

### 一段如何取得标签

1. [Trial](../windows/Rightpad.Face.Demonstration/Trial.cs)保留同一来源的双眼原图和时刻，提示前、动作提示和放松按取帧时刻划分。先释放采集与定位，等本人确认。未确认、跳过、排除或中断不产生标签。
2. [Appearance](../windows/Rightpad.Face.Demonstration/Appearance.cs)给每只眼单独选一张有代表性的准备画面。比较眼周边缘，补偿小幅裁切偏移。按自身准备时的对比度归一化，比较中部图像变化的大小、垂直分布和纹理。临时描述只用于选帧，原图不变。准备期用中位数和中位绝对偏差估计波动，避免一次眨眼抬高整段门槛。
3. [EventPicker](../windows/Rightpad.Face.Demonstration/EventPicker.cs)先在提示内独立找出各次连续变化，按局部回落分开。用相邻真实画面支持动作高峰，允许高峰后立即回睁。短缺图不补帧，缺图两边不能互作相邻证据。双眼一同变化且姿态相近时不贴单眼标签，可与前后独立的单眼动作分开。连续核心画面的方向合起来核对，不再要求每帧目标眼的像素变化都比另一侧大。方向冲突、动作重叠难分、多次单眼变化、只有过渡、没看清恢复均可拒绝。放松期只能帮助检查时机与回睁。
4. 只为一次明确动作选取一对实际眼图，标签取本人确认的意图。同一段的等待、邻近支持帧、过渡、回睁均不转为该侧正例。自然段允许普通眨眼，选取提示内的无操作对照，不声明哪一帧一定是眨眼。[场次控制](../windows/Rightpad.Face.Demonstration/Guide.cs)核对原始票据，确认结束在清理路径中清空裁片、标签和临时计算结果。只留下当屏所需的分类状态与简短原因。

这里仍有用于排除歧义的图像和时序判断。没有把配对器接到实时亮灯，也没有训练个人分类器。本人自然跟眯与普通眨眼能否分开仍须实际体验。

### 配对重构的构造验证

| 证据 | 结果 |
|---|---|
| [r15 逻辑及离屏窗口](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/checks.log) | 810 项逻辑断言、147 项离屏界面断言。35 种基本分段，原有 120 种变体中 48 个同向动作选中，其余未收。新增同一组 144 个指定动作全部选到预设区间的真实来源帧，240 个反例无误收。另用 4 组不同构造场景变速、左右对比度不等、峰值不停顿，24 个动作均选中唯一峰值，48 个反例无误收。满容量 1,800 对确认并清空用时 29.3 毫秒 |
| [两侧待核对](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/reasons.png) · [一侧待核对](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/unclear.png) · [三项都配对](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/done.png) | 全为程序绘制的示例。两段不同原因逐项核对，退出后不留原因。没有本人截图 |
| [r14 联测](C:/rightpad-artifacts/test-results/20261227-face-events-r14/evidence/locator.log) · [r15 联测](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/locator.log) | 45 项共同输入哈希一致，两次约 27 秒的六段都验到各自原始画面。r15 正常处理 23 帧人为眼角偏移。把绘制眨眼放入左右提示均拒绝，反向提示拒绝。主动动作前后各一次眨眼时，右、左分别选中第 40、42 号画面，指定区间为 35 至 44。失焦、断流和界面停顿保护均通过 |
| [Release 构建](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/build.log) · [进程](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/processes.jsonl) · [输入](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/inputs.json) · [单次清单](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/ready.json) · [离线证明](C:/rightpad-artifacts/test-results/20261227-face-events-r15/evidence/proof.log) | 零警告零错误。七步退出码为 0，四次 CPU 定位均确认退出、未强停，复查无残留。采集端只编译。VerifyOnly 通过。60 项输入、4 项校验文件、5 项构建产物、14 项包清单复核一致。旧三包清单、15 项历史标记及技术文件、夜间原清单及 129 项输入未变 |

这些构造用例用于工程回归，不代表本人识别成功率。中间验证和失败记录均保留。

- [r1 旧算法对照](C:/rightpad-artifacts/test-results/20261227-face-events-r1/evidence/checks.log)沿用上一版选帧代码。144 个指定动作仅 36 个选中，240 个反例没有误收。[r2](C:/rightpad-artifacts/test-results/20261227-face-events-r2/evidence/checks.log)检查绘制眼图的分布，仍走旧配对。[r3](C:/rightpad-artifacts/test-results/20261227-face-events-r3/evidence/checks.log)重构后漏掉 24 个带偏移的动作，修正偏移搜索误把已经找到的最佳匹配当作零偏移，[r4](C:/rightpad-artifacts/test-results/20261227-face-events-r4/evidence/checks.log)同组通过。
- [r5](C:/rightpad-artifacts/test-results/20261227-face-events-r5/evidence/locator.log)和 [r6](C:/rightpad-artifacts/test-results/20261227-face-events-r6/evidence/locator.log)发现绘制人脸已回睁，定位点仍在回稳。改查每次变化相对自身高峰的恢复，[r7](C:/rightpad-artifacts/test-results/20261227-face-events-r7/evidence/locator.log)六段通过。[r8](C:/rightpad-artifacts/test-results/20261227-face-events-r8/evidence/locator.log)中双眼一起眨动未被误收，原因却归为多次变化。[r9](C:/rightpad-artifacts/test-results/20261227-face-events-r9/evidence/locator.log)修正后归为双眼相似，前后有眨眼的左右动作均选中。
- [r10](C:/rightpad-artifacts/test-results/20261227-face-events-r10/evidence/checks.log)的变速构造图在混合时有浮点越界，图像校验拦截。修正构造方式并增加完整性断言。[r11](C:/rightpad-artifacts/test-results/20261227-face-events-r11/evidence/checks.log)暴露一侧对比度降低时误收 12 个眨眼反例，按各眼自身准备画面的对比度处理后，[r12](C:/rightpad-artifacts/test-results/20261227-face-events-r12/evidence/checks.log)同组通过。[r13](C:/rightpad-artifacts/test-results/20261227-face-events-r13/evidence/locator.log)增加实际计时六段的原始画面核对。[r14](C:/rightpad-artifacts/test-results/20261227-face-events-r14/evidence/checks.log)补验提示结束时的过渡画面，保留提示内完成后继续保持的动作。

## 同版短示范复测

**2026-12-27 19:04 · 本人要求「再来一次」，`20261227-face-steadyagain-r2` 已使用。** 旧标记和包保留。与 steady-r8 的 57 项构建输入相比，52 项哈希不变，只在启动、构建、保护及程序入口和凭据校验处区分这次单独授权。未改定位算法、界面、配对条件或摄像头设置。

- [r1 离线联测](C:/rightpad-artifacts/test-results/20261227-face-steadyagain-r1/evidence/locator.log)恢复 24 帧人为偏移后，六段配对未全部通过。未制作正式包、未取景。保留失败记录。[r2 构造联测](C:/rightpad-artifacts/test-results/20261227-face-steadyagain-r2/evidence/locator.log)使用相同的 57 项输入和验收条件，25 帧人为偏移均恢复，六段均配对。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-steadyagain-r2/evidence/proof.log)与只核验通过。构造配对有波动，未确定具体原因。
- 仅启动一次 r2。[退出记录](C:/rightpad-artifacts/test-results/20261227-face-steadyagain-r2/evidence/release.log)确认采集 20764、CPU 定位 23064 均正常应答，未强停，退出码 0。复查无残留，14 项包清单、前两场标记与释放记录、夜间 129 项输入均核对通过。单次标记 `20261227-face-steadyagain-used` 已领取，不复用。没有留存眼图或个人配对结果，不接续训练。本人是否看到定位中断、是否完成六段及确认结果均待反馈。

## 闭眼时的定位与中断处理

**2026-12-27 19:00 · `20261227-face-steady-r8` 已使用，不可重开。** 本人选 A 另行同意一次真实预览和本场内存配对。开窗前原包核验通过，寻影大师预览关闭。[退出记录](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/release.log)确认采集端 25252 和 CPU 定位端 15588 收到退出应答，均未强停，退出码均为 0。复查无残留，14 项清单未变，单次标记保留。没有保存眼图、逐帧定位或配对结果，无法事后训练。本人是否遇到中断、六段及配对情况待反馈。下方为启动前记录。

**2026-12-27 18:57 · `20261227-face-steady-r8` 已准备，未启动。** 本人先选 B 分析首次示范问题，夜间对照结束后另选 A 做独立修复和构造验证。首次取景没有保存画面、逐帧定位或个人结果，无法据此断定当时是哪项检查失败。本轮未取景、读取个人资料、训练、接键或调整日常输入。新版是否适合本人的卧姿、面罩、照明和自然跟眯仍要实际体验。

### 本次变化

1. [本机 CPU 定位](../tools/Rightpad.Face.Demonstration/locator.py)对同一张画面仍只做一次推理。[回包](../windows/Rightpad.Face.Demonstration/Locator.cs)增加两侧太阳穴附近、鼻梁和额头四点，连同眼角按同一个来源、原图槽和摘要核对。四点不可用时可以照常使用合格的直接裁切。没有引入个人分类器。
2. [眼区校正](../windows/Rightpad.Face.Demonstration/EyeAlignment.cs)先从至少三次连续可靠的直接定位取得几何参考。眼角短时变形时，用当前帧的两侧间距和方向求缩放与旋转，用鼻梁和额头求平移。检查四点及当前两眼中心是否一致，合格才从此刻的 4K 原图重新裁切。最多参考 600 毫秒内的直接几何，校正结果不能延续这个期限。没有旧图替代、插帧或闭眼分数要求。
3. [示范](../windows/Rightpad.Face.Demonstration/Guide.cs)区分最新收到的帧和最近合格的图。单脸、双眼角和目标位置仍有效时，偶发缺图只跳过，不能更新最后合格图的 100 毫秒期限。缺图两侧的孤立变化不互作[配对证据](../windows/Rightpad.Face.Demonstration/Trial.cs)。点开始时已在途的预览图可验证连续性，不能进入示范或建立新的几何参考。休息、目标丢失、重新确认和结束会清除参考。
4. [预览](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/preview.png)短时缺图立即清空图像、撤销确认和旧点击，保留[左右眼位置](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/waiting.png)。上次显示有效预览后 450 毫秒内抑制大字提示，保护和取景期限照常执行。无脸、位置跳变、来源重复或乱序、超龄时仍撤销目标。示范中排除受影响的段，如有下一段，回到[带原因的预览](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/lost.png)重新确认。原因只在当前窗口显示。

### 本轮离线验证

- [构建](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/build.log)零警告零错误。[逻辑与离屏窗口](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/checks.log)270 次逻辑断言、124 次界面断言，覆盖预览、确认时在途帧、六段分别缺一帧、孤立变化、持续缺图、位置跳变、旧点击、排除和清空。120 个构造配对中 48 个同向事件被接受，其他事件未纳入。
- [同帧与连续验证](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/locator.log)用绘制人脸和可控偏移。45 帧旧裁切拒绝的构造输入经校正与当前原图的正确裁切逐值相同，13 个负例与参考超时拒绝。另用官方 CPU 定位运行约 27.4 秒，六段中主动扰动的 24 帧全部恢复，六段配对且结束后清空。失焦、源故障、界面停顿通过。构造数不能当作本人成功率。
- [过程记录](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/processes.jsonl)七个步骤均正常退出。四次 CPU 定位进程均确认退出，未强停，复查无残留。采集适配器仅编译。复核 57 项输入、4 项校验文件、5 项构建产物和 [14 项单次清单](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/ready.json)。[离线证明](C:/rightpad-artifacts/test-results/20261227-face-steady-r8/evidence/proof.log)及 VerifyOnly 通过。新标记、正式日志和取景工作目录均未创建。旧示范与夜间两项标记及七项技术证据的时间和哈希未变，夜间 129 项输入复核一致。

保留中间记录。[r1](C:/rightpad-artifacts/test-results/20261227-face-steady-r1/evidence/build.log)构造函数冲突，[r2](C:/rightpad-artifacts/test-results/20261227-face-steady-r2/evidence/locator.log)修正后定位通过。[r3](C:/rightpad-artifacts/test-results/20261227-face-steady-r3/evidence/locator.log)和 [r4](C:/rightpad-artifacts/test-results/20261227-face-steady-r4/evidence/locator.log)在构造眨眼时定位中断，发现太阳穴两点同向偏移，改用鼻梁和额头确定平移。[r5](C:/rightpad-artifacts/test-results/20261227-face-steady-r5/evidence/locator.log)把全部校正次数与注入次数比较，改为逐帧核对注入成功数。[r6](C:/rightpad-artifacts/test-results/20261227-face-steady-r6/evidence/locator.log)暴露刚确认时的在途帧问题，修复后 [r7](C:/rightpad-artifacts/test-results/20261227-face-steady-r7/evidence/locator.log)和 r8 连续通过。仅准备了 r8 的新单次包。

## 首次取景记录

**2026-12-27 18:33 · [个人双眼方案](T10_PERSONAL_MODEL_PLAN.md)阶段 3 的单次包 `20261227-face-guided-r12` 已使用，不可重开。** 本人另选 A，同意一次 Tail 2S 取景与本场内存配对。[技术记录](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/release.log)确认摄像头采集和 CPU 定位均已启动，退出时分别收到释放确认，均未强制终止，退出码均为 0。启动脚本核验通过，未发现工作进程残留。单次标记保留，14 项包文件和技术证据复核相符。未保存眼图或配对结果，无法从技术记录判断六段是否完成或哪些项配对成功。没有个人训练、游戏对照或按键输出。

本人随后反馈闭右眼和眨眼时都会提示「正在寻找双眼」，选择仅分析原因与方案，未改程序。[夜间开灯对照](T10_PAIR_WATCH.md#夜间开灯实测已结束)已另行完成，不能据此确认短示范提示出现的原因或配对结果。

## 第一次示范

先约定一次 Tail 2S 视频取景、当场眼区资料及配对用途。征得本人明确同意后才运行单次入口。本次只想确认三个问题。本人左右显示是否正确，画面能否看清，以及自然观看、轻闭右眼和轻闭左眼能否各找到对应的双眼画面。保持原来的卧姿、面罩和用力程度。

| 本人看到的页面 | 操作与反馈 |
|---|---|
| [开始页](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/welcome.png) | 打开程序时摄像头尚未启动。用小米左键点「打开摄像头，先预览」才开始取景。可直接退出 |
| [双眼预览](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/preview.png) | 按本人的左右摆放两张灰度眼图。稳定后核对方向、清晰度和是否为本人。可以轻闭一侧核对方向，无需校准。看不清、方向有误或出现他人就停止。确认前不积累示范 |
| [自然观看](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/natural.png) · [右眼](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/right.png) · [左眼](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/left.png) | 点「看清了，开始示范」。依次为自然、右、左、自然、左、右。每段约 4.5 秒，共约 27 秒。看到轻闭提示做一次，随即放松，另一侧跟着眯也可以。正常眨眼，无需数次数或等提示结束才睁眼 |
| [休息](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/rest.png) · [中断](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/lost.png) | 休息会清除当前段并回到预览，摄像头仍开着，再次确认可重做本段。跳过直接排除。目标丢失或换位时排除当前段，如有剩余段，重新确认预览后从下一段继续。想关镜头就点「停止并清空」 |
| [结束取景](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/releasing.png) · [一次确认](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/review.png) | 先核对采集和定位都已退出。点掉没做对或不确定的段，再点「确认余下各段」。都按提示完成时只点确认。也可全部排除。排除后本轮不可恢复 |
| [结果](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/done.png) · [有一侧待核对](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/unclear.png) | 每类有至少一段找到对应画面才显示「已配对」。不明确时只在屏幕说明原因。「未纳入」表示没有对应的已确认材料。眼图已清空。可以直接说哪项待核对，或说三项都已配对。无需发图 |

上表全是离屏构造示例。预览、休息和确认时间计在示范时长之外。每次预览最长 60 秒，自首次点开预览至完成确认总计最多 120 秒。停止、失焦、最小化、关闭或超时均清除本场片段。工作程序故障或退出不完整时停止，不进入动作确认。不能由一次配对或程序正常退出推断本人亮灯表现。

## 本场资料和下一步

- 全幅画面只在本机短暂经过取景、定位和同帧裁切。预览只显示当前双眼。确认后在内存暂存成对眼区、来源时刻、提示与本次选择，用于检查这轮能否配对。每段上限 300 对，每眼 128 × 64，每对 64 KiB，六段眼图最多 112.5 MiB，另有取景和模型运行内存。
- 无音频、截图、录像、个人图像文件、训练或自定义上传通道。工作端只用本机管道，Python 审计钩子拒绝连接和派生进程。未改系统网络配置。技术记录限进程标识、释放确认和程序退出状态。个人动作、分数、位置、图像摘要和配对结果不进入技术记录。构造图和构造时序日志只能在校验目录生成。
- 本次包没有保留眼图或训练的入口。关窗后无法再用本批材料训练。若要推进阶段 4，在另一次示范开始前先约定材料、内存训练、验证以及模型是否留存。可在获准后让同一批可用事件接续训练，先关相机再用 RTX 4080 SUPER，独立 CPU 验证。旧样本和旧数字观察没有新授权。本人愿意为效果多次配合，先排查定位和裁切问题，再按实际缺口决定补充。
- 只用一套定位进程。没有把[合成分类器](T10_BINOCULAR_SYNTHETIC.md)或历次失败的闭眼判断接到本人身上。没有模拟或实际按键、手机操作、F7 切换或 Steam Input 调整。

## 实现

1. [取景和退出](../windows/Rightpad.Face.Demonstration/Session.cs)复用现有 TailUhd60 视频路径、匿名三槽共享内存、进程作业和释放确认。只请求 3840 × 2160、标称 60 帧及预览槽。用户的示范确认不发送曝光测量命令。未改变曝光、焦距、变焦或云台，未编入夜间协议。准备期间真实设备路径只编译。后续获准的一次取景已核对启动与退出，实际画面方向待本人反馈。
2. [同帧桥接](../windows/Rightpad.Face.Demonstration/FrameBridge.cs)把缩小和通道转换合并，1920 × 1080 画面软件左转 22°，未镜像。[本机工作端](../tools/Rightpad.Face.Demonstration/locator.py)使用隔离的 CPython 3.14.11 和官方 MediaPipe 1.4.0，VIDEO 单目标、CPU 单线程，返回本人左眼 362、263 和右眼 33、133。关闭表情分数和变换矩阵。单目标不能确认身份，也不能保证整幅画面只有一人。
3. [传输](../windows/Rightpad.Face.Demonstration/Locator.cs)核对本机管道两端、进程号、单调时钟、请求、原始序号、来源时刻、槽和仅在内存使用的帧摘要。每次只处理一个请求，原始槽保留到[双眼裁切](../windows/Rightpad.Face.Binocular/EyeCrop.cs)完成。消费时只取最新帧。帧龄达到 100 毫秒、来源重复、失序、位置无效或中断不能提供动作证据。按下时对应的候选已消失则拒绝旧点击。
4. [场次控制](../windows/Rightpad.Face.Demonstration/Guide.cs)至少三次稳定且跨越 250 毫秒才可确认。每段预备约 0.95 秒，提示约 2.3 秒，放松约 1.25 秒。界面心跳停顿 500 毫秒，由独立定时器取消本场。新段开头防止连点误跳过。没有对使用者规定闭眼持续时间。
5. guided、steady 和 steadyagain 的旧版配对按 4 × 4 区块比较单一峰值，要求高峰期间每帧左右差值通过。events 系列改用[逐次变化与本人确认](#一段如何取得标签)。

## 无设备证据

| 检查 | 结果 |
|---|---|
| [构建](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/build.log) · [运行进程](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/processes.jsonl) | Release 零警告、零错误。7 个独立步骤退出码均为 0。设备适配器只编译。[协议替身](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/wire.log)只使用生成的字节，没有相机源码或 WinRT 引用 |
| [逻辑和窗口](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/checks.log) | 240 次逻辑断言，94 次离屏界面断言。23 种分段情形，另用 12 组位置、亮度和跟眯组合做 120 种构造配对，48 个同向事件选到目标帧，其余未纳入。界面检查只触发未显示窗口的内部按钮事件，不操纵桌面 |
| [真实 CPU 定位与构造时钟](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/locator.log) | [绘制的人脸](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/illustration-0.png)连续 12 帧均找到眼角并裁切。前后 6 帧无脸图均无可用眼图。自然眨眼、右眼和左眼各 36 帧，代表帧在实际变化区间。覆盖处理期间原始槽推进、拒绝积压、缺失和重复来源及等待回包时停止 |
| [实时钟联测](../windows/Rightpad.Face.Demonstration/Rehearsal.cs) | r12 持续 27.3965 秒，构造源共发布 1,470 帧，六段暂存 1,005 对，六段均找到对应帧，确认后归零。独立心跳保护在约 502.5 毫秒结束停顿用例。预览失焦和断流注入均通过。4 次通用定位进程均收到退出确认、未强制终止、退出码 0。未测真实相机速度、游戏负载或本人动作准确率 |
| [输入](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/inputs.json) · [校验目录](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/check.json) · [单次包清单](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/ready.json) · [离线证明](C:/rightpad-artifacts/test-results/20261227-face-guided-r12/evidence/proof.log) | 4 个校验文件与单次包中的同名文件一致，单次包另含采集端。单独的[通用运行环境](C:/rightpad-artifacts/test-results/20261227-face-guided-core-r1/evidence/baseline.json)核对 3,206 个文件。[夜间对照](T10_PAIR_WATCH.md)原清单与 129 项哈希保持不变，未调用其入口或使用标记 |

[早期分段](C:/rightpad-artifacts/test-results/20261227-face-guided-r2/evidence/locator.log)遇到睁回后定位点仍在回稳，把两侧都判为未恢复。[r3](C:/rightpad-artifacts/test-results/20261227-face-guided-r3/evidence/locator.log)用构造变化定位原因。[r5](C:/rightpad-artifacts/test-results/20261227-face-guided-r5/evidence/checks.log)又发现逐步收窄时可能选中过渡帧。[r6 复测](C:/rightpad-artifacts/test-results/20261227-face-guided-r6/evidence/checks.log)通过。连续流程在 [r8](C:/rightpad-artifacts/test-results/20261227-face-guided-r8/evidence/locator.log) 和 [r9](C:/rightpad-artifacts/test-results/20261227-face-guided-r9/evidence/locator.log)中断，后者记录上一帧已超 100 毫秒。取消重复的整帧颜色转换后，保持原保护时间，[r10](C:/rightpad-artifacts/test-results/20261227-face-guided-r10/evidence/locator.log)、[r11](C:/rightpad-artifacts/test-results/20261227-face-guided-r11/evidence/locator.log)和 r12 连续完成。r11 是中间验证版本，本次只使用 r12。

## 核验和单次运行边界

`20261227-face-choices-r4` 已使用，各修订共用的 `C:\rightpad-artifacts\test-results\20261227-face-choices-used` 已领取。readback-r1 同样已用，保留 `C:\rightpad-artifacts\test-results\20261227-face-readback-used`。两包及各自退出记录均保留，不复用。

在 C:\rightpad 使用 PowerShell 7 x64。steadyagain-r2、steady-r8 和 guided-r12 均已使用。保留各自的单次标记、清单和退出记录，复核时查技术证据，不再对这些包调用启动脚本。

`20261227-face-events-r15` 已使用。events 系列共享的 `C:\rightpad-artifacts\test-results\20261227-face-events-used` 已领取。保留原包、标记和退出记录，不再调用该包入口。后续取景须单独授权。

[开发脚本](../tools/Test-FaceDemonstration.ps1)通过原开发入口的 NewTask 建立独立任务。复测须用新任务号。Pairing 跑程序生成的双眼图案和离屏界面。Check 另含绘制人脸的 CPU 定位及实际计时联测。Prepare 还编译采集适配器并检查单次包。[启动脚本](../tools/Start-FaceDemonstration.ps1)默认只核验。[程序内验证](../windows/Rightpad.Face.Demonstration/Receipt.cs)还核对任务路径、运行库、生成用例、依赖与凭据。准备时只使用模拟标记。

本人明确同意本次范围后，才可由执行者使用相应新包启动脚本的 ObserveOnce 参数。它只接受交互桌面和唯一匹配的 Tail 2S。每场独立授权的各修订共用一个单次标记。steady 与 steadyagain 的标记分别为 `20261227-face-steady-used` 和 `20261227-face-steadyagain-used`，均在 `C:\rightpad-artifacts\test-results` 下。打开单次窗口即占用，哪怕没有点开预览也不撤销。失败或中止不自动再开。结束核对采集与定位进程的启动、对应退出、释放确认和残留。不能把技术退出记录当成本人的动作结果。
