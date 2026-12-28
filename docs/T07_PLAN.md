# T07 分阶段开发计划 · 从 T06 独立验证窗继续

2026-12-14　｜　**原始计划和源码基线。** 2026-12-15 完成 [T07-6 综合隔离验收](VERIFICATION.md#面部验证-t07-6-综合隔离验收)。开发侧 84 项通过，J06、J07 保留本人在早期版本的体验结论，J05 跳过，J08 部分通过。本人决定跳过剩余体验，跨缩放未验证。[清单](T07_ACCEPTANCE.md#证据与结论)与[交接](NEW_CHAT_HANDOFF.md#工程与资料入口)已更新。自动恢复自然和取消小窗模式按 R09、R10、R19、R20 的现行要求执行。

[最终开发要求](T07_REQUIREMENTS.md) · [88 项验收清单](T07_ACCEPTANCE.md) · [第三版静态图册](C:/Users/zhq/.codex/visualizations/2026/12/14/01a27394-ed45-79e1-9ea1-5c81ffc77180/rightpad-t07-design-v3/T07.html) · [架构](ARCHITECTURE.md) · [动作与安全规则](FACE_ACTIONS.md)

**原计划先做 T07-1。** 先验证能否准确记录按键变化，能否一次点击复测同一个可信示例，以及安全释放能否始终优先。第一段只在隔离工程内用虚构观测证明，不交付新的可操作界面。后续阶段和本人体验按当轮明确任务进行。

## 当前基线

- 最新实现为 [face-t06-review-r3](FACE_REVIEW_T01_T06.md#专项修复与隔离复测)。当时自动回归 129/129，独立示例自检通过。校准、生效版本、采集降档、低档供帧、目标确认、缺失预览、单击归属、规格恢复和无障碍反馈均需保留。本人尚未体验这版修复。
- [face-t06-accept-r3](T06_ACCEPTANCE.md) 当时自动回归 121/121，综合验收 47 项中 44 项通过、3 项待验证。前八步本人操作，第九步由 Codex 代操作。不同真实缩放、失焦与部分遮挡、小工作区完整失败重试退出继续分开记录。
- T07 的 14 项评审决定已确认。[第三版记录](C:/Users/zhq/.codex/visualizations/2026/12/14/01a27394-ed45-79e1-9ea1-5c81ffc77180/rightpad-t07-design-v3/T07-review.md)中的 328 张图是画面对照。其大窗、小窗、翻页和按钮跳转只证明静态设计。本文的工程拆分、内部数据组织和验证方式是建议，不增加用户选项。

## 源码核对

以下链接指向编写计划时的文件。行号随实现可能移动，定位时以成员名称为准。

| 已有入口 | 当前行为与缺口 | 建议落点 |
|---|---|---|
| [FacePlan](../windows/Rightpad.Face.Core/FacePlan.cs) · [FaceEvaluator](../windows/Rightpad.Face.Core/FaceEvaluator.cs) | 已有五项规则、延时、眼部观察、竞争、按住／切换／单击。每项状态主要描述当前一刻，触发、并列项和候选起点可在下一次观测时消失 | 在现有判定位置提取事实，保留事件发生时的对象与时间，避免复制一套判定算法 |
| [ExampleSession.Observe](../windows/Rightpad.Face.Core/ExampleSession.cs#L101) · [安全期限](../windows/Rightpad.Face.Core/ExampleSession.Safety.cs) · [虚构按键合并](../windows/Rightpad.Face.Core/SimulatedInputs.cs) | 已有会话、目标、故障、保护和来源隔离。总体持有不变时，单个动作仍可能触发、翻转或撤回 | 区分帧被接收、获准参与动作判定和只用于更新健康状态。明确记录正常撤回及保护原因 |
| [ScheduledSimulation](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs#L64) | 命令和计时器先在同一把锁下推进时间，读取快照不推进。短单击可能在两次绘制之间结束 | 在命令和独立到期两条路径同步结算。窗口只读同一时刻的结果，锁内不调用界面、存储或外部回调 |
| [SupplyExample](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L47) · [供帧筛选](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L155) · [强度换算](../windows/Rightpad.Face.Validation/ValidationSettings.cs#L139) | 现有模拟主要保持一个动作直到恢复自然。未确认时还有示意波形。供帧、校准与预览各有自己的节奏 | 增加可复现的完整示例和结束标记。只统计确认后实际参与判定的有效强度，避免二次换算 |
| [ValidationWorkspace.Edit](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L88) · [Reconfigure](../windows/Rightpad.Face.Core/ExampleSession.cs#L142) | 普通改规则会换判定版本、清输出、撤销目标确认。直接用它做自动复测会卡在重新确认。累计冲突也可能被清空 | 普通改参原样保留。单独验证同一可信人工示例中的有限试用路径。会话累计与当前判定器内部计数分开 |
| [动作选择](../windows/Rightpad.Face.Validation/ValidationWindow.Actions.cs#L33) · [范围切换](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L70) | 联合换编辑项不会改变范围，单项换对象会改变。绑定目录仍拒绝重复占用 | 把当前编辑对象、检查目标和实际触发动作分别保存，禁止用最新选中项解释旧结果 |
| [按项恢复](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L136) · [TrialChange](../windows/Rightpad.Face.Validation/TrialChange.cs) · [验证存储](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs) · [回执](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L224) | 现有恢复基于已保存值。普通草稿与校准分开，异步保存只发布已提交的内容 | 最近一步只保留实际改动字段的前后值。提交、撤销、保存、失败和迟到回执各有核对条件 |
| [SignalRow](../windows/Rightpad.Face.Validation/SignalRow.xaml.cs) · [Refresh](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L205) · [窗口](../windows/Rightpad.Face.Validation/ValidationWindow.xaml) | 已有即时强度、持有与短暂单击反馈，缺少五项独立结果和最近一轮详情 | 分开呈现当前值、逐项结果、实时键和唯一摘要，保留长键名、多个来源及缺失提示 |
| [Reflow](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L52) · [SizeDetail](../windows/Rightpad.Face.Validation/ValidationWindow.Picker.cs#L25) | 窗口高度小于 690 或宽度小于 1230 时，常规详情可横跨左右两栏 | T07 原因、复测、撤销和示例目录采用右侧专用布局。保留原选键器、选框和保存确认自己的空间规则 |

## 关键问题

### 1　如何保证一次点击能安全复测

建议在同一人工示例会话内，为建议试用和撤销验证一条受限路径。普通编辑、范围变化、采集变更、目标改变及其他会话继续执行原有重新确认规则。以下是工程验证条件。

1. 点击携带原轮编号、当前会话及采集与判定版本、本人已确认的目标修订、示例标识、校准依据、原始规则和拟修改字段。先结算所有已经到期的安全事件，再在同一串行操作中重新核对。仅允许本项双阈值或触发延时这一组发生变化。
2. 限于同一连续且新鲜的人工目标。不得替本人点确认、复用旧候选、伪造自然帧、延长健康期限或绕过暂停。先证明自然且没有未结束的候选、脉冲或不可安全保留的持有。若起始锁定不同或无法比较，明确告知原因并提供安全的重新检查路径，不能为了对比偷偷清除、复制或反转锁定。
3. 验证通过才协调发布新规则和草稿，废弃旧的排队工作。接受边界后真实送达的新鲜自然观测，再执行一次受控示例。原确认只在上述连续性可证明时沿用，不能扩展为通用免确认开关。手动来源只进入新检查。未提交就失败时保持原值，已提交再中断时标明试用保留。
4. 对照普通编辑必须仍撤销确认。测试身份变化、版本过期、同刻超时、全部松开、取消、重复点击和越权改字段。若无法同时满足正常一键复测和现有安全边界，记录最小反例与影响，保留安全行为，单独报告冲突。其他不依赖该路径的授权工作可继续。

### 2　为什么不能从界面倒推结果

25 毫秒的单击可能比一次窗口刷新更短。B 已锁定时 A 又按下，汇总状态可能始终为「有键按下」。解锁时当前绑定贡献已消失。已接收的帧也可能处于暂停或确认前。只读取当前强度、`HoldChange`、`LastInference`、`LastTriggered` 或短暂提示都可能丢失事实。

建议在判定和到期处理时直接记录必要变化，再生成不可变的显示快照。分别保存检查编号、目标动作、具备资格的观测、触发时刻及并列项、实际贡献变化、自然证据和中断原因。每个动作只保留最近一次独立结果，整窗只保留一条完整摘要、一个当前检查和最近一次有效调整。允许有限的在途单击跟踪，按动作及发生次序归属。禁止把这些数据变成持久记录或逐帧事件列表。

### 3　怎样复现 195 毫秒的示例

正常人工供帧间隔为 50 毫秒，识别上限 15～19 时周期还会变化。不能数界面刷新次数，也不能把计算耗时或放松帧当作最后一帧达标时间。建议保存内置示例的生成参数和相对时间，用可控时间先证明同一输入经过现有取帧、校准、分类和延时规则时的结果，再验证窗口与独立保护同时工作。

例如双眉在相对 0、50、100、150、195 毫秒均有效达线，随后放松。延时 200 毫秒不触发，190 毫秒可在第 195 毫秒触发。只有实际进入判定的样本满足这些条件才显示此数字。低档筛选、断帧或校准改变了有效证据时如实显示，不补帧、不伪造相同输入。人工时钟负责精确边界，运行中的安全计时独立推进。

## 建议分六段实施

下表按主要交付分配全部 88 项。前几段可以先完成某项的核心验证，窗口和本人部分等具备条件再补。每段复跑已实现范围，最终以同一候选综合核对。单独授权一段不会自动启动下一段。

| 阶段 | 可交付的结果 | 重点要求 | 对应验收 |
|---|---|---|---|
| T07-1 | 判定事实、独立到期、安全复测可行性 | R02～R05、R10、R15、R19 | A01～A06、I01～I10，提前证明 B05、D09～D12、E04～E07、G06、G09 的核心条件 |
| T07-2 | 五行读数、保持与恢复、完整示例 | R01、R05～R08、R20 | B01～B07、C01～C09，初查 J01～J04 |
| T07-3 | 检查一次、各方式结算、误认与并列 | R09～R11、R19 | D01～D12、E01～E08 |
| T07-4 | 原因、试用预告、一次同例复测与对比 | R12～R16 | F01～F10、G01～G09 |
| T07-5 | 一步撤销、草稿、保存退出与同页对比 | R15～R20 | H01～H09、J01～J04 |
| T07-6 | 综合回归、候选证据、分次本人体验 | R01～R20 | A01～J04 全部复核，J05～J08 单独登记 |

### T07-1　把判定事实与安全边界做实

1. 先用现有入口核对隔离基线。沿用 [SessionTests](../windows/Rightpad.Face.Validation.Tests/SessionTests.cs)、[ActionTests](../windows/Rightpad.Face.Validation.Tests/ActionTests.cs)、[SafetyTests](../windows/Rightpad.Face.Validation.Tests/SafetyTests.cs)。新增用例登记到[实际运行列表](../windows/Rightpad.Face.Validation.Tests/Program.cs)，不删除旧断言来取得通过。
2. 在已有会话、判定器和计时器中区分实际触发、正常撤回、锁定／解锁、单击到期、并列及中断。校验原输入序列的动作、持有、目标与时间边界没有改变。窗口未刷新也能取得正确事实。
3. 用最小人工序列证明一次有限试用后能安全地接受新自然证据并复测。覆盖左眼和双眉、默认与非默认规则，另做普通改参、旧帧、换人、不可比起点、保护同刻到期的反例。留存原参数、试用参数、版本边界及实际结果的测试摘要。
4. **完成标准**　能用证据说明哪些帧被计入、为什么触发或未触发、何时结束及为什么不能误认保护释放。给出同例复测可行或仍受阻的准确结论。此段不做完整检查页面、十项示例目录、自动调整或持久化。

### T07-2　先让自由试做好用

- 在 [示例来源](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs)和[动作页](../windows/Rightpad.Face.Validation/ValidationWindow.Actions.cs)区分连续保持、完整单例、成组示例和干扰信号。为每个内置示例说明开始、结束、自然段、有效作用对象、允许范围以及能否同例复测。保持按钮只需单击。
- 依照 R06 分开显示实时强度、每行动作独立结果、面部与键、上一轮。自由试做的尝试以明确的模拟操作和有效证据为依据。普通眨眼、预览刷新或未经确认的示意波形不能构成失败。
- **完成标准**　五项、十例、两种范围和默认窗口均可操作。受限工作区另核对右栏可用宽度、左栏及安全按钮位置。保留 T06 选键、异常模拟、校准、预览和保护。

### T07-3　把一次检查做完整

- 发起时固定检查对象和本轮起点。区分等待旧动作放松、等待新模拟、观察中、等待脉冲或放松、完成、取消和因故中断。上述区分用于实现，界面只呈现本人当前需要的信息。
- 按 R10 结算。开始、结束、取消均须核对原请求。结束或取消时停止人工动作，自动恢复自然，按原规则保留锁定与单击期限。结束等待有效放松，取消不补写结果。错误动作先达标或多项并列立即给结论。结论产生后只更新实时状态。保留原范围，下一独立尝试自然接续。
- **完成标准**　同一编号任何顺序都只结束一次。眼、眉、下巴、三种触发方式、旧按键、手动多次、无动作和相邻点击均有用例。优先核对合并键未变化、触发时强度与后来最高强度不同、单击迟到三类情况。

### T07-4　看懂原因并完成一次试用

- 从原轮证据推导强度差、时间差、分类或可用性问题。只有存在依据才提供一组建议。人工序列分别核对 66／70、195／200、74／75、75／75 和 85／75。预告不偷改设置。
- 接入第一段验证过的有限试用路径。完整单例只复测一次。手动信号等待新检查。可比较的结果按四种组合展示，不能比较时解释具体原因。先保留调整前值，供下一段撤销使用。
- **完成标准**　箭头、解释、实际模拟键与草稿对应同一次操作。重复点击、取消、超时、丢失目标或不可比都不会生成虚假的「复测完成」。不提供未接通的撤销按钮作为可用功能。

### T07-5　只撤销一步并同页查看结果

- 用当前草稿上的字段差异实现一步撤销，核对同一动作、字段、版本和保存基线。验证「60／45 → 65／50，保存基线仍为 70／55」与「延时 190 → 200」，另有无关草稿改动。确认恢复、放弃、校准和退出沿用 [T06 保存逻辑](../windows/Rightpad.Face.Validation/ValidationWindow.Saving.cs)。
- 2026-12-15 本人完成默认窗口体验，明确跳过并取消小窗模式。参照第三版[大窗完整对比](C:/Users/zhq/.codex/visualizations/2026/12/14/01a27394-ed45-79e1-9ea1-5c81ffc77180/rightpad-t07-design-v3/1600x900/extra-table.png)逐类核对提示、主要操作、无障碍名称和命中范围。桌面可用空间不足时做隔离适配检查，保留原尺寸图册作为历史证据。
- **完成标准**　所有关键路径可左键单击完成。右侧同屏展示结论、对比和操作。查看及返回期间不遮挡左栏、不移动安全底栏、不改变模拟键。保存失败可返回或重试，撤销不改写无关草稿。

### T07-6　综合验收与本人反馈分开

- 用新的任务标识生成独立候选。复跑[专项回归](../windows/Rightpad.Face.Validation.Tests/ReviewRegressionTests.cs)、[窗口与首开](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs)、[既有完整流程](../windows/Rightpad.Face.Validation.Tests/AcceptanceTests.cs)以及本次新增用例。复核依赖、候选、程序集、加载模块、独立自检与 A01～J04。
- 按同一候选填写验收记录，逐项列出通过、失败、待验证和不适用。发现回归时保留原记录，修复后用新任务复测。只给本人准备简短的 J05～J08 路径，分别说明体验条件。本人未参与的项目保留待验证。
- **完成标准**　说明当前实现、自动验证、实机条件、代操作、本人体验和仍需处理的风险。更新交接和证据入口。任何通过结论都不授予部署、接入设备、执行真实输入、提交或推送的权限。

## 隔离开发入口和证据

以下为各阶段隔离构建与验证的命令示例。工作目录为 `C:\rightpad`。参照[开发产物说明](DEVELOPMENT_ARTIFACTS.md)和[面部专用脚本](../tools/FaceValidation.ps1)。以第一段为例，每个新候选使用独立任务标识。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t07-1'
& .\tools\Invoke-Development.ps1 -Action BuildFaceValidation -Task $task
```

核对构建成功、项目范围与候选清单后，沿用同一任务、配置和 PowerShell 会话。

```powershell
& .\tools\Invoke-Development.ps1 -Action TestFaceValidation -Task $task
```

仅允许 `Rightpad.Face.Core`、`Rightpad.Face.Validation`、`Rightpad.Face.Validation.Tests`。沿用本地 SDK 和空包源。产物根由 `artifact-root.txt` 决定，本机默认 `C:\rightpad-artifacts`。在 `test-results\<任务>\` 下核对以下内容。

| 证据 | 能说明什么 |
|---|---|
| `evidence/face-build.log`、`face-targets.log`、`face-dependencies.json` | 构建、依赖图和构建步骤未牵入接收器或正式输出 |
| `evidence/face-candidate.json` 与 `candidate/face-validation/Release/` | 候选文件身份、哈希及实际受测程序集的一致性 |
| `evidence/face-tests.log`、用例对应表及必要的离屏窗口图片 | 本次实际运行的断言、原有覆盖及新增行为。不能从总数推断所有体验项通过 |
| `evidence/face-app-modules.json` 及独立自检结果 | 仅本次候选自检的加载模块和退出情况。不能证明实际桌面控制或真实识别能力 |

发现候选产物写入隔离目录之外、构建牵入正式程序或输入后端时，停止该路径并查明原因。不得调用日常接收器、访问手机或摄像头、操作 Steam Input、启用识别进程或用生产配置补测。

## 历史验收索引

[原评审的追溯表](C:/Users/zhq/.codex/visualizations/2026/12/12/01a26afc-3ace-7e53-92f7-6f95ef6fb747/rightpad-face-design-review-20261213-v1.0/13-Traceability.md)只用于找回覆盖点。产品行为以本次确认和现行 T01～T06 规则为准。下列 W 编号属于原评审，R 编号在本文中只指 T07 最终开发要求。

| 原编号 | 核对内容 | 本轮覆盖 |
|---|---|---|
| W08、W09、W10 | 检查资格、旧动作和可靠等待 | D01～D06 |
| W11、W12 | 解释证据、不虚构失败与取消 | B03、D06～D08、F01～F05、F10 |
| W13、W14、W15 | 单个贡献、切换、脉冲与放松 | B05、D09～D11、I10 |
| W16、W17 | 误认、同键与并列 | E01～E07 |
| W18、W19 | 结论保留、单次结算与旧回调 | B03、B07、D12、E08、G08 |
| W20、W21 | 保护、故障、改参、暂停与退出 | G06、G09、H08、H09、I01～I10 |
| W30、W32 | 关窗清理与数据范围 | A01～A03、C09、H09 |
