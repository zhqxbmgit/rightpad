# 面部辅助输入 T01～T06 静态审查与专项修复

2026-12-14 · 独立验证窗 r3 · [逐项验收和本人反馈](T06_ACCEPTANCE.md) · [动作与安全规则](FACE_ACTIONS.md) · [T06 最终要求](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-requirements.md) · [47 项清单](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-acceptance.md)

## 专项修复与隔离复测

2026-12-14，用户选择 A，授权在独立验证工程内修复六项问题，补测校准保存和无障碍交互。下方原审查保留当时的推演和验收基线。旧候选名为 `face-t06-accept-r3`，本次修复用 `face-t06-review` 单独编号。

| 事项 | 修复方式与复测范围 |
|---|---|
| 1 采集降档 | [按采集版本更新示例帧筛选器](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L171)，保留会话时钟、健康期限和输出帧号。模拟 60 FPS 播放 10 秒，分别用更换规格、恢复单项、放弃修改回到 30 FPS，继续送帧 2.25 秒，确认仍暂停、能重新确认目标和手动恢复。 |
| 2 低档闭眼 | [调整虚构示例的定时周期](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L155)。识别上限 15～19 FPS 时按每帧间隔向上取整至毫秒，其他档保持 50 毫秒。仅调整示例供帧，不补帧，不改变识别上限、预览设置和 100 毫秒断帧保护。对照 15、16、19、20、90 和跟随采集，分别搭配预览 15 和 60 FPS。覆盖轻微抖动、自然释放与真实间隔超过 100 毫秒的虚构采样。 |
| 3 目标确认 | [按版本保留重试提示](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L154)。左键按下时记录的候选过期后拒绝本次确认，出现新候选时持续提示再次确认。下一次确认仍由本人点击，重开清除提示。 |
| 4 缺失预览 | [区分丢失、遮挡与框外](../windows/Rightpad.Face.Validation/ValidationWindow.Camera.cs#L56)。[不等预览刷新就撤下缺失画面](../windows/Rightpad.Face.Validation/ValidationWindow.Performance.cs#L33)，暂停依赖该画面的选框，显示恢复路径。保留离线示意和主动冻结。 |
| 5 单击反馈 | [校验来源动作和版本](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L180)。联合调试换项不再冒用上一项的“已单击”。单击时长、锁定和实际模拟持有规则不变。 |
| 6 异常规格 | [按候选规格判断可用性](../windows/Rightpad.Face.Validation/ValidationWindow.Camera.cs#L174)，区分设备断开与规格不支持。注入 31 FPS 或 641×480 的记录，阻止无效播放和保存，允许主动选择支持的组合，保留原记录直到明确保存。 |
| 校准保存 | [内存存储](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs#L46)取得提交锁后，在[会话接受回执时](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs#L99)先处理已到期限，再核对暂停状态、版本和目标。安全计时器无需等待存储。已失效候选和重复回执均不能发布。 |
| 无障碍 | [调试范围和触发方式](../windows/Rightpad.Face.Validation/ValidationWindow.Actions.cs#L23)增设勾选，当前页签加粗底边。动作行、绑定、摄像头和性能等按钮补充无障碍名称。首开测试直接检查可见控件。保留单左键、固定安全底栏和原有设置层级。 |

[新增用例](../windows/Rightpad.Face.Validation.Tests/ReviewRegressionTests.cs)用可控时钟推进示例，专门构造计时回调尚未执行的情形。原有独立计时器和阻塞界面用例继续运行。以下均为隔离验证，不使用真实摄像头或输入设备。

- [修复前 r1](C:/rightpad-artifacts/test-results/20261214-181114-114-face-t06-review-r1/evidence/face-tests.log) 通过 121/129。八组新增检查均失败，包括采集超时、低档漏判、重试提示消失、缺失画面、单击反馈、规格提示、校准到期和选项辨认。原有 121 项通过。800 毫秒为启动超时测试值，旧逻辑在刚好到期时仍返回 Saved。此轮未进入独立自检。
- [修复后 r2](C:/rightpad-artifacts/test-results/20261214-181330-355-face-t06-review-r2/evidence/face-tests.log) 通过 129/129，[独立自检](C:/rightpad-artifacts/test-results/20261214-181330-355-face-t06-review-r2/evidence/face-app-modules.json)退出码 0。后续进一步核对实际示例窗口所用的两秒期限、按钮命中区域、运行中改档和异常配置恢复，并改善小窗口换行和缺失画面的操作提示。

- [最终复测 r3](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-tests.log#L161) 通过 129/129。[最终候选](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)已用可控时钟分别检查 799／800／801 毫秒的启动边界和确认目标后 1999／2000／2001 毫秒的健康期限。两组均仅到期前接受保存，到期和到期后拒绝，重复回执无效。运行中改识别上限再放弃、异常规格下退出与主动重选亦通过。[小窗口左键路径](../windows/Rightpad.Face.Validation.Tests/AcceptanceTests.cs#L294)和[新增命中检查](../windows/Rightpad.Face.Validation.Tests/ReviewRegressionTests.cs)在离屏 WPF 窗口内检查了选框、重试退出、关键安全按钮、动作行及调试选项的中心位置。

**界面对照**　[小窗口选中项](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-selection-800.png) · [大窗口选中项](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-selection-1600.png) · [目标更新提示](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-retry-target.png) · [目标丢失](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-missing-Lost.png) · [暂时遮挡](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-missing-Covered.png) · [重试退出](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/evidence/face-journey-retry.png)

**适用范围。** [构建和独立自检证据](VERIFICATION.md#面部验证-t06-专项修复)。本次结果不代替真实显示缩放、失焦与部分遮挡、本人在小工作区的完整体验或读屏器实测。未进入 T07。下文为修复前的审查记录，源码链接指向工作区当前对应位置。

## 修复前的审查结论

**建议先修示例时序和确认反馈，再推进 T07。** 日常输入与面部验证保持隔离。本次发现的两条时序路径会影响模拟结果，另有几处画面和文字容易让人误判。下文给出源码依据及建议补测的场景。所有时间线均为代码推演，本轮未运行程序或测试，未改产品和测试代码。

## 核对范围

- 基准为 `20261214-173419-541-face-t06-accept-r3`。只读复核 [Release 候选](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/candidate/face-validation/Release/)的 7 个文件，数量及 SHA-256 均与[清单](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-candidate.json)一致。按两个候选 PDB 和[同期测试 PDB](C:/rightpad-artifacts/builds/windows/20261214-173419-541-face-t06-accept-r3/Rightpad.Face.Validation.Tests/bin/Release/net10.0-windows/Rightpad.Face.Validation.Tests.pdb) 中的文档摘要核对仓库源文件，Core 6 份、Validation 28 份、Tests 14 份，合计 48 份 C#／XAML 全部相符。此比对不涵盖构建脚本、工程文件和生成代码。
- [构建入口](../tools/FaceValidation.ps1#L18)与[依赖图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-dependencies.json)显示仅含三项面部工程。检查当前源码、[程序集引用约束](../windows/Rightpad.Face.Validation.Tests/Program.cs#L253)和[模块记录](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-app-modules.json)，未发现调用日常接收器、系统输入后端、真实相机、识别进程、手机或正式配置的路径。虚构按键均留在内存。
- [原回归](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log)为 121/121。程序集审计覆盖两个产品程序集。[独立自检](../windows/Rightpad.Face.Validation/Program.cs#L15)播放旧五步示例并加载空白新窗，[模块采样](../tools/FaceValidation.ps1#L80)只覆盖该进程在自检期间的采样时刻。四页交互另有离屏用例。不能据此推断每条交互都经过动态监控，或将本次新增场景算作通过。

## 架构和安全边界

| 阶段 | 现有实现与应保留的约束 |
|---|---|
| T01 | [正常入口](../windows/Rightpad.Face.Validation/Program.cs#L9)打开四页验证窗。旧五步左眼示例单独保留用于自检。首开五项均关闭且未绑定。 |
| T02 | [会话](../windows/Rightpad.Face.Core/ExampleSession.cs#L60)核对运行标识、采集与判定版本、时序和目标连续性。初次确认须全画面与区域内均恰有一人，确认后等待新自然状态。旁人出现须能连续追踪原目标，断跟踪就撤销确认。 |
| T03 | [判定核心](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L143)对左右眼闭合、双眉抬起、下巴左右移做单项或联合判定，保留按住、切换、单击及同帧冲突保护。[当前初值](../windows/Rightpad.Face.Core/FacePlan.cs#L42)为 70%／55%，相差 15 个百分点。旧稿 70%／40% 和 D01 预置数据均不用于首开。 |
| T04 | [独立计时器](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs#L56)与[到期处理](../windows/Rightpad.Face.Core/ExampleSession.Safety.cs#L31)负责故障优先、遮挡宽限 300 毫秒、左右鼠标各自 30 秒上限及单击到期。全部松开使旧判定失效，保留原模式。[虚构手机持有](../windows/Rightpad.Face.Core/SimulatedInputs.cs)单独核对。 |
| T05 | [工作区](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L88)区分普通草稿、保存基线、校准候选和已确认摘要。[内存存储](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs#L33)校验提交，失败保留原值。只支持同一进程共享存储的模拟重开。 |
| T06 | [四页窗口](../windows/Rightpad.Face.Validation/ValidationWindow.xaml)通过工作区和示例会话驱动交互。保留单左键选键、显式启用、两点选框、分项恢复、自动示例采样、失败重试和固定安全底栏。虚构采集条件、识别上限、预览分别设置，真实性能未测。 |

## 建议优先修复

### 1. 采集从 60 调回 30 FPS，可能在切换成功后超时

**涉及 C10、C11、D03、D05。** [播放循环](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L161)用会话累计秒数乘当前采集帧率生成序号。[帧筛选器](../windows/Rightpad.Face.Validation/ExampleCapture.cs#L102)拒绝不超过旧序号的帧。[切换、恢复和放弃](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L91)会更新采集版本，但窗口只在重新播放时重建这个筛选器。

例如 60 FPS 播放约 10 秒，筛选器已见序号约 600。改成 30 FPS 后序号约 300，需要约 10 秒才能超过旧值。如果没有额外模拟事件，心跳仍会更新，采集和推理没有进展，[2 秒期限](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L19)先到，会话停止。用户看到切换成功，却等不到能重新确认的目标。核心[保留原健康期限](../windows/Rightpad.Face.Core/ExampleSession.cs#L142)是必要保护。

**建议** 让筛选器按采集版本区分新旧序号，或让源序号跨规格单调递增。继续拒收旧版本，不延长任何超时。[原测试](../windows/Rightpad.Face.Validation.Tests/CameraTests.cs#L176)检查升档、回退和放弃后的即时状态。补测长时间播放后直接降档、逐项恢复、全部放弃，持续观察超过 2 秒，验证新画面到达、旧帧无效、仍暂停且需要重新确认和手动恢复。

### 2. 识别上限设为 15 FPS 时，示例可能漏掉闭眼

**涉及 B06、B08、C15。** [窗口每 50 毫秒请求一次示例](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L155)，[限帧](../windows/Rightpad.Face.Validation/ExampleCapture.cs#L108)从上次实际接纳时刻算间隔。15 FPS 要求至少约 66.7 毫秒。若窗口每 51 毫秒更新一次，实际接纳间隔会变成 102 毫秒，超过[人工帧间隔上限 100 毫秒](../windows/Rightpad.Face.Core/FacePlan.cs#L100)。

以已确认且已启用的左眼为例。把一次自然帧记为 0 毫秒，1 毫秒时点[模拟动作](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L104)立即送入强度 92% 的示例。51 毫秒处被限帧，102 毫秒处距动作开始已有 101 毫秒。[判定器](../windows/Rightpad.Face.Core/FaceEvaluator.cs#L211)会取消候选，持续闭眼也要先恢复自然。本人体验的组合是**识别上限 90、预览 15 FPS**，未据此判定该组合有问题。

**建议** 调整示例供帧节奏，使正常低档下仍有足够的新鲜样本。保留 100 毫秒保护、只用最新帧、不补帧、不自动改档。[原测试](../windows/Rightpad.Face.Validation.Tests/PerformanceTests.cs#L138)分开测限帧和设置。补测 15、16、19、20、跟随采集及不同预览档，覆盖正常轻微抖动、真正断帧、双眼同闭和动作放松。

### 3. 迟到的确认被安全拒绝，但重试提示可能看不见

**涉及 A05、D11。** 主窗口在[按下左键时记住候选](../windows/Rightpad.Face.Validation/ValidationWindow.xaml#L223)。若按下至松开期间原候选超过 500 毫秒有效期，新候选已经出现，[确认失败](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L89)会写入“目标已变化，请再确认”。同一轮[刷新](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L145)又因存在新候选而恢复默认文字。用户可能只看到点过以后没有反应。

**建议** 保留拒绝旧帧的规则，原位显示可读的重试原因，不替用户确认新目标。避免要求加快点击、长按或双击。[现有按钮用例](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs#L27)直接发出点击事件。补测按下与松开之间候选有效、刚好过期、已换人和已无目标四种情况，验证一次普通左键即可重试。

## 其余可定位的问题

### 4. 丢失或遮挡时，大预览仍可能画出自然睁眼

**涉及 A07、B09、C08。** [异常模拟](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L57)为丢失和遮挡发送空信号。[预览逻辑](../windows/Rightpad.Face.Validation/ValidationWindow.Performance.cs#L28)只要有观测即可更新。[摄像头页](../windows/Rightpad.Face.Validation/ValidationWindow.Camera.cs#L99)继续传入空信号，[绘制代码](../windows/Rightpad.Face.Validation/ExampleSurface.cs#L53)仍画中心人脸，将缺失眼部值[按零绘制](../windows/Rightpad.Face.Validation/ExampleSurface.cs#L109)。五项强度显示“—”，大图却像已放松。核心仍区分未测和零值。

**建议** 在示例画面明确区分目标丢失、暂时遮挡和有效自然状态。单独保留离线选框、框外有人和主动冻结的画面语义。补测持续遮挡、丢失后切到摄像头页、放大和恢复，检查图、文、持有状态一致。

### 5. 联合调试快速换项时，“已单击”可能属于上一项

**涉及 B01、B07。** [单击提示](../windows/Rightpad.Face.Validation/ValidationWindow.Examples.cs#L176)在到期后保留 650 毫秒，只记录版本和时间。[联合调试切换选中项](../windows/Rightpad.Face.Validation/ValidationWindow.Actions.cs#L33)不换版本。若左眼刚单击就点选右眼，右眼尚未触发甚至未启用，状态栏也可能仍显示“已单击”。影响反馈归属，未发现由此重复发出模拟按键。

**建议** 给提示带上来源动作，切换选中项后只显示该项反馈。补测快速换项、同项重复、全部松开和版本变更，确保提示不会改变实际单击期限。

### 6. 不支持的正数采集规格可能堵住恢复入口

**涉及 C07、D07，仅限注入的异常内存记录。** 例如设备 1、640×480、31 FPS 能通过[字段校验](../windows/Rightpad.Face.Validation/ValidationSettings.cs#L6)和[加载检查](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs#L8)，但超出[内置规格](../windows/Rightpad.Face.Validation/ExampleCapture.cs#L15)。[规格列表](../windows/Rightpad.Face.Validation/ValidationWindow.Camera.cs#L174)按当前配置的 `CanPlay` 禁用所有选择。换设备仍沿用 31 FPS，又被[试用检查](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L118)拒绝。正常页面不能选出 31 FPS，当前无真实磁盘配置受影响。

**建议** 分开处理字段损坏、原设备离线和当前规格不支持。逐个校验候选规格，说明原因、保护原记录，允许本人明确选择可用组合，禁止自动换机。[异常记录用例](../windows/Rightpad.Face.Validation.Tests/SettingsTests.cs#L294)还需覆盖正数但不支持的帧率、分辨率以及设备暂时不可用。

## 审查时待验证的事项

- **校准保存与超时同时发生（C05）。** [回执处理](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs#L224)先读会话快照，再提交到[内存存储](../windows/Rightpad.Face.Validation/MemoryValidationStore.cs#L46)。[读取快照](../windows/Rightpad.Face.Validation/ScheduledSimulation.cs#L43)本身不推进时钟。[已有测试](../windows/Rightpad.Face.Validation.Tests/CalibrationWindowTests.cs#L208)覆盖先取消、先全部松开或先故障再回执。还需用可控时钟验证期限已到但计时回调尚未执行，以及检查与提交之间发生失效的顺序。**未证实旧校准已被错误保存。** 建议明确接受回执的时刻，在同一会话保护下先结算到期再核对版本和目标，避免存储等待阻塞安全计时。
- **无需靠颜色辨认当前选项（A04、B01、D11）。** [选中样式](../windows/Rightpad.Face.Validation/ValidationWindow.xaml#L59)主要改变颜色。单项／联合和按住／切换／单击可沿用[性能页的勾选](../windows/Rightpad.Face.Validation/ValidationWindow.Performance.cs#L92)。[首开测试](../windows/Rightpad.Face.Validation.Tests/ShellTests.cs#L66)读取的范围文字位于[性能页容器](../windows/Rightpad.Face.Validation/ValidationWindow.xaml#L327)，在[动作页被隐藏](../windows/Rightpad.Face.Validation/ValidationWindow.xaml.cs#L119)。现有尺寸断言主要覆盖页签、播放和安全底栏。建议直接检查可见选项、动作行、两点选框和失败重试按钮的命中区域，给复合按钮补清楚的无障碍名称。未实际使用读屏器验证。
- **个人使用。** 保留本人已认可的布局与大小，优先就地提示。无需让用户重复前八步或做表情。小工作区、不同 Windows 缩放、失焦与部分遮挡仍按[验收记录](T06_ACCEPTANCE.md)单列。不得从示例推断戴面罩时的识别效果、实际延迟、身份识别能力或长期游戏手感。

## 审查时的建议（已获授权并实施）

若获授权，先用人工时间序列和隔离窗口固定第 1～3 项的触发条件，再修复并补测。第 4～6 项、校准边界和无障碍检查按上述场景继续。沿用独立任务目录和面部验证入口，保留失败与复测证据。无需增加个人设置或改变阈值。

原审查阶段仅更新文档。后续专项修复见[本文开头](#专项修复与隔离复测)。T07 的自由试做、“检查一次”、上一轮摘要和误认归因尚未开始。真实文件保存、依赖评审、识别进程、真实采集、个人算法、设备输出和日常版接入均需另行安排。
