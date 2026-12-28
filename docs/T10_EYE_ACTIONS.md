# 第七阶段 · 双眼动作设置

## 短时序识别

**当前决定。** 保留本人已认可的紧凑左右分栏、右侧分页和左键操作。两眼默认都选[单击](#自然轻闭和双眼单击)，一次有效动作只点一次。按住、切换、保持、松开和异常释放都只做内存模拟。旧 r7 示例里的按住和切换仅供回看当时界面。

[个人 TCN](T10_TCN_LIBRARY.md)已经在独立程序完成训练、试灯、本人确认保存和跨进程 CPU 加载。现阶段没有把 TCN 接入真实输出，也未部署。下文 OriginalLamp、EyeTrial 等使用旧 B 的比较均已结束。后续按[现行方案](T10_PERSONAL_MODEL_PLAN.md)检查轻闭和恢复，避免重建界面或继续微调旧 B。

## 自然睁眼与动作恢复

**2026-12-28 19:22**　本人已确认预览，完成试灯并主动交回。启动脚本核对采集和定位进程均正常应答释放，无强制结束，主程序清空检查与三路汇总校验通过，退出码 0。此轮已结束，勿重开。体验和个人结果仅在对话内判读。相邻证据段可能来自同一次动作，不能用段数代替本人实际尝试次数。

**2026-12-28 19:20**　OriginalLamp r5 已通过构造验证并按本次授权打开一次，普通交互桌面、小米连接只读保护和窗口响应均正常。已领取的包不可再开，后续体验以本人为准。保留原版自由试灯界面，点预览才取景和只读加载旧 B。确认后试灯最多 60 秒，可提前点右下「结束试灯」。只在本人主动点「交给助手并关闭」且程序核验通过后交回汇总。未接键、未训练、未部署，个人结果只在对话分析。

- [预览和同帧识别](../windows/Rightpad.Face.OriginalLamp/FitFrames.cs)沿用旧 B 和 CPU。预览时用原分类为放松或不确定、无动作领先且自然分足够的帧估计[本次自然睁眼参考](../windows/Rightpad.Face.OriginalLamp/NaturalRecovery.cs)。只统计两个分数的直方图，预览中断重置。合格帧至少 5 张、跨度至少 80 毫秒、占预览有效帧至少三分之一才按有界中位数调整。确认时清空直方图，冻结参考，试灯后清除。参考不足时不放宽睁眼判定。预览不预先准备动作，跨越确认的推理结果丢弃。
- [三路对照](../windows/Rightpad.Face.OriginalLamp/SameView.cs)共用同帧一次推理。A 走原版 Signals，E 只把符合本次睁眼参考的不确定帧转为放松，再走独立的 Signals。F 用本次参考加动作恢复，只有 F 显示在双灯上。原版两帧放松仍可恢复，接近参考时要求至少三帧且跨度至少 40 毫秒。另一路要求持续至少四帧且跨度至少 65 毫秒，末帧须有原动作分下降、自然分回升且无动作领先等共同证据。仅方向一致的缓慢过渡允许延至 420 毫秒。保留明确否决、方向冲突、过期及中断保护。
- 重新准备好仍需同侧连续两帧达到旧 B 原动作标准才能亮灯。持续闭眼不靠计时重触发，同侧再次开始距上一段末尾不超过 120 毫秒时拦截，可能挡住极快的主动连点。没有额外校准页，不保存图像、个人参考或逐帧分数。本人意图未知，新增亮灯不直接视为正确触发。

### r5 汇总补充

沿用下方 r3 原版字段。starts 仍指 A，A 和 E 的刷新计数只表示同一刷新时刻可能看到的亮灯。quick 的末列在 r5 对同眼间隔至多 120 毫秒的双亮计数，不限中间是否有原版放松帧。

|字段|说明|
|---|---|
|adapt|预览有效帧、合格帧、是否启用参考、试灯中额外符合睁眼参考的帧数、F 从未准备到准备好的次数、其中按分数相对变化恢复的次数、F 延长过渡后亮灯次数|
|E、F|各 21 项，依次为左右起亮、左右刷新读到、相对 A 同段新增左右、相对 A 同段减少左右，左接左、右接右、左换右、右换左前后都亮的对数，紧邻同眼双亮总对数，以及新增起亮在 A 的 8 类拦截状态，顺序同 blocked。每侧起亮数应等于该侧 A 的起亮数加上新增数再扣除减少数|
|denied|F 至少两帧同侧仍未亮的段数，合计双眼，依次为初始未准备、未恢复、过渡超时、明确否决、方向冲突、定位间断、同侧过近、其他。其和加 F 起亮总数应等于两眼 pairs 总数|

**构造验证**　预检先发现清理语句并入了原版核对片段，已分开。r4 构造检查发现定位中断会清掉 E 此前的累计起亮数，该版未进入真人环节。r5 保留累计数，独立重置动作，补入连续中断回归。[构造记录](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/offline.log)覆盖原判定和三路各 375,000 帧、18,000 步混合时序、预览迟到、恢复、否决、持续闭合、切出与停止、非个人插画和构造 CPU 模型完整一分钟。另核对 AutoFit r3 的 29 项输入、采集程序、168 组原判定序列和 12 个异常汇总，双灯区域与原版构造图一致。可查看[入口](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/01-open.png)、[右亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/05-right.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r5/evidence/06-done.png)。

## 原版自由试灯复现

**2026-12-28 19:12**　本人已确认预览并试灯，主动点击交回后正常关闭。启动端确认采集和定位均按对应进程应答退出、无强制结束，主程序清空检查通过，退出码 0。回传仅在对话内分析。原版个人体验能否复现以本人实际感受为准。包已用完，不重启。

**2026-12-28 19:10**　OriginalLamp r3 已领取并在普通交互桌面打开一次，连接保护和窗口响应核对通过，初始等待本人点预览。启动后进度与本人体验按后续对话确认。该包不可再次启动。[最终构造验证](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/offline.log)通过，包含 375,000 帧观察统计检查、确认边界、失焦及停止保护、非个人插画和构造 CPU 模型实跑整分钟。29 项 r3 输入检查、原采集程序哈希、原版与本版检查 DLL 的 168 组亮灯序列、汇总结构和 7 个异常样例均通过。与 AutoFit r3 的[熄灭](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/03-rest.png)、[左亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/04-left.png)、[右亮](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/05-right.png)构造截图比较，952 × 287 双灯区域像素一致。其余离屏图为[入口](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/01-open.png)、[构造条纹预览](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/02-preview.png)及[构造结果](C:/rightpad-artifacts/test-results/20261228-face-originallamp-r3/evidence/06-done.png)。

**2026-12-28**　四方案自由操作对照 r6 已由本人主动交回，取景、定位及主程序正常退出。本人指出，早先得到良好反馈的是 AutoFit r3 推荐旧 B 后的自由试灯。仅在动作版分类后接入相同的 Signals 不能复现当时从预览、取景到双灯的整个过程。本人本次授权在[独立工程](../windows/Rightpad.Face.OriginalLamp/Rightpad.Face.OriginalLamp.csproj)恢复试灯流程，构造通过后打开一次。勿重开当晚的 AutoFit 包。个人体验和比较数字只在对话里判读。

- 直接链接原来的 [WPF 布局](../windows/Rightpad.Face.AutoFit/FitWindow.xaml)、[双眼控件](../windows/Rightpad.Face.Binocular/EyeTile.cs)、同帧定位、眼区对齐裁切、CPU 模型和 [Signals](../windows/Rightpad.Face.PersonalFit/Signals.cs)。[接收流程](../windows/Rightpad.Face.OriginalLamp/FitFrames.cs)保留原有预览和取景检查，[试灯会话](../windows/Rightpad.Face.OriginalLamp/FitRun.cs)仅保留试灯分支。未加入动作模拟、训练、保存、重新选型或任何真实按键输出。没有修改原 AutoFit 工程和亮灭逻辑。
- 点「打开摄像头，先预览」才允许单次只读加载原已确认的旧 B 和取景。预览稳定至少 250 毫秒、至少三帧，点「看清了，开始试灯」后以最近位置为参考，重置对齐，清空预览。预览最多 60 秒，确认后另计 60 秒自由试灯。沿用 32 毫秒界面刷新、原判定和超时。只在识别之后做[计数](../windows/Rightpad.Face.OriginalLamp/LampStats.cs)。保留小米连接及交互桌面只读保护。正常结束用右下「结束试灯」或等到时，等摄像头和定位程序释放后可点「交给助手并关闭」。切出、最小化、「停止并清空」、「仅关闭」均不交回。启动程序核实进程退出、两项应答和格式之后才交付。
- 保留原窗口尺寸及双灯位置，首页、隐私说明和结果页针对单次只读用途调整。没有原场景的个人图像和逐帧分数，无法保证当时的光照、注视和定位条件相同。构造一致不代表本人体验已恢复。

### OriginalLamp 汇总字段

|字段|说明|
|---|---|
|lampMs、starts、seen|试灯毫秒数，左右原判定起亮次数，左右至少被界面刷新读到一次的起亮次数。持续亮只记一次，刷新读到不代表本人看见|
|losses|无效帧数，其中超龄帧数，以及当前帧有效但上一帧已过期的间断次数|
|classes|试灯有效帧中放松、不确定、明确否决、左、右的帧数，预览不计|
|unclear|不确定帧中仅无动作分数达到 0.75、仅自然分数达到 0.75、二者均未达且无动作最高或并列、左最高、右最高。第六项为两分均至少 0.55 的附加数量，可能重叠，仅做分析|
|runs、pairs|左右连续同侧证据段数及其中至少两帧的段数。和 r6 的原始段同类，不等于本人实际意图|
|blocked|左右至少两帧而未亮的段各 8 个入口状态，依次为初始未准备、触发后未恢复、仅一帧放松、过渡超时、明确否决、方向冲突、定位间断、其他。前一次拦截可延续多段。每侧起亮数加拦截段数等于该侧 pairs|
|quick|依次左接左、右接右、左换右、右换左。各含 5 项，前后两段间放松帧为 0、1、至少 2 的对数，前后都亮的对数，同眼间有放松且间隔不超过 120 毫秒的双亮对数。使用间隔不超过 600 毫秒的相邻至少两帧原始段，无 r6 的跨不确定帧合并。时间只用于汇总|

首版 r1 构建发现原首页文字颜色引用遗漏，已补回。r2 一分钟构造验证完成后额外解析发现回传脚本格式错误，未打开真人窗口。r3 构建检查已加入脚本解析、合法数字结构和拒绝多余字段的验证。

## 四方案自由操作同场对照

**2026-12-28 18:51**　r5 已由本人主动交回，取景和定位程序正常退出。固定提示有间隔，无法代表本人自然连续使用。本人另行授权开发自由对照并打开一次独立真人无输出窗口。r6 已领取，桌面窗口正常响应，初始待开始。后续按对话确认开始、停止及交回情况，不得重开已领取包。不留图，不发键，不训练、不更换或写入旧 B。个人结果只在对话里分析。

- [本次界面](../windows/Rightpad.Face.EyeTrial/Panel.Free.cs)在本人点「开始识别」后才只读加载旧 B、打开取景。目标稳定后自然看屏幕 3 秒，普通眨眼 3 秒，放松 1.2 秒，接着自由操作。本人决定速度、顺序、次数，随时点「关闭识别」结束，保留 5 分钟上限。失焦暂停，暂停时摄像头仍开。重新确认前不计入四路。定位中断、手动松开或暂停会切断序列，不跨中断配对。仍需本人点「交给助手并关闭」才交回固定格式的汇总。仅关闭不交回。
- [统计](../windows/Rightpad.Face.EyeTrial/FreeStudy.cs)复用 r5 四种判定，单次 CPU 推理，A 与实际的原版内存单击核对。B、C、D 只计数。保留 r4 全场原试灯和动作对照。自由期另计相邻同侧的连续帧段，区分仅有一帧和至少两帧。分组时，同侧两帧间仅有一帧不确定且前后相隔至多 80 毫秒，可归到同一组。只有至少两个同侧有效结果的组才参与连续性比较。单独一帧不改变上个有效组。每个组按有无起亮统计一次，未起亮先看首段原因，若首段只有单帧，优先记后续实际拦截。
- 从前一组最后一帧到后一组首帧相隔 600 毫秒以内，按同眼连续、左换右、右换左统计。同眼之间无放松帧的另计为碎片。结果表连续和换眼两列的分子为前后两组均起亮的对数，分母为识别到的相邻组对数。紧邻双触发指同眼两组之间检测到放松、相隔不超过 120 毫秒且两组都触发。这些时间只用于分析。紧邻可能来自主动连点，未起亮的信号也可能只是动作的一部分。无法从这些数字得出真实漏触率、误触率，也无法知道完全没出现单眼信号的尝试次数。
- 推荐只供考虑下一次试用。要求 A 与模拟一致、前两段检查各至少 12 帧、准备期间无中断、有自由帧、至少三对同眼连续或快速换眼。候选不能有准备期间触发、相对 A 新增的紧邻双触发、丢失 A 已触发的组或更多同眼碎片起亮。仅当前一组也起亮、后一组相较 A 补回且不属于紧邻双触发时，记为一次连续收益。至少两次才可优先试用，收益高者优先，同分依次 B、C、D。没有自动切换。

### r6 汇总字段

保留至 changed 的 r4 全场字段。其后 free 有 45 个整数，各方案各 99 个。下表使用从 1 开始的序号。

|字段|序号|内容|
|---|---|---|
|free|1–7|观看帧、眨眼帧、自由帧、中断次数、A 核对差异、观察完整标志、推荐编号（0 保留原方案，2 至 4 为 B 至 D）|
|free|8–17|左右原始段数、左右至少两帧的段数、六类有效组数。六类依次为独立、左接左、右接右、左换右、右换左、无放松同眼碎片|
|free|18–29|同眼含碎片、左换右、右换左各四项，组间放松帧依次为 0、1、2、至少 3|
|free|30–45|自由期放松、不确定、否决、左、右的帧数，六类仅单帧组数，原始单帧段被放松、不确定、否决、反侧、中断或结束切断的次数|
|A 至 D|1–11|自由期左、右起亮，观看、眨眼、准备及放松时起亮，跨波动起亮，起亮组数，相对 A 补回组、损失组、连续收益、新增紧邻双触发|
|A 至 D|12–27|六类起亮组、六类前后均起亮（独立项置零）、按放松帧数四档统计紧邻双触发|
|A 至 D|28–43|左、右未起亮的原始段，各 8 个原因|
|A 至 D|44–75|独立、同眼连续、快速换眼、同眼碎片未起亮的组，各 8 个原因|
|A 至 D|76–99|相对 A 补回时 A 的拦截原因、左和右至少两帧仍未起亮的原始段，各 8 个原因|

原因顺序沿用 r5，依次为无目标侧、单帧未确认、无放松准备、只有一帧放松、明确否决、过渡超时、方向冲突、上次起亮后尚未恢复。首项留作兼容，无法计数无信号的本人动作。全场汇总包含开始前检查，自由期分组仅使用已确认的自由操作帧。

[r6 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/offline.log)通过。[构造测试](../windows/Rightpad.Face.EyeTrial/FreeChecks.cs)覆盖双向交替、重复风险、短暂波动、单帧去向、中断、推荐、7 万步随机序列和非个人插画端到端自由操作。保留 r5 的 375,000 次原判定逐帧核对和 13 段虚拟时钟回归。另用 AutoFit r3 和本包各自的离线 DLL 核对 168 组构造序列，无差异。回传格式检查通过 2 个允许样例，拒绝 13 个无效样例。核对过[初始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/10-free-ready.png)、[自由操作](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/11-free-play.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r6/evidence/12-free-result.png)三张离屏构造图，图中计数均为构造输入。

## 四方案同场自动对照

**2026-12-28 18:38**　r4 已由本人交回并正常退出。此前自由体验未记录动作意图，不能从片段数推断本人漏触率。本人同意另开一次四方案对照，使用摄像头和只读旧 B，不留图、不发键，保留「交给助手并关闭」。r5 已打开，初始等待本人点「开始识别」。后续按对话核实启停和主动交回。包已领取，禁止重开。

- [四种判定](../windows/Rightpad.Face.EyeTrial/FourWays.cs)共用同一条取景、定位、CPU 推理和分类链。A 沿用原 Signals，只由它驱动左 A、右 B 两个内存模拟单击。A 的诊断逐帧对比实际亮灯与按下。B 将放松准备改成一帧。C 允许同侧的两个有效结果中间夹一帧不确定，前后有效结果相隔最多 80 毫秒。D 同时使用 B、C。四路都要求两个有效同侧结果，保留明确否决、反向冲突、超时和异常释放。B、C、D 没有绑定路径，不自动应用任何方案。A 到 D 只表示规则，不是重新训练的模型。
- [右侧提示](../windows/Rightpad.Face.EyeTrial/Panel.Guide.cs)待目标稳定后开始，准备 2.5 秒，左右各 4 次轻闭、普通眨眼 3 次、自然观看 2 段。每段 2.25 秒，间隔放松 1.2 秒，约 47 秒后自动结束取景。只做一次，不要求补做。失焦、暂停、手动松开或目标中断时取消当前未完成段，不计为本人漏触。暂停摄像头仍开，5 分钟上限不变。按下「关闭识别」可提前结束。
- 每路按提示统计左右命中、眨眼时触发、自然观看及间隔时触发、错侧和同段重复。按提示推断意图，不能保证每个动作确实发生。另计连续同侧证据段未起亮的首个原因。提示未命中与片段统计分开，每次提示最多记一次，多个原因时优先记录实际拦截，保留最近一个。仅当全部提示完整、A 核对通过、四类风险计数均为零、两侧各至少命中两次且均不低于 A 时可推荐。若 A 也无意外触发，替代方案需至少多命中两段。相同结果优先原版，其次顺序 B、C、D。建议仅供下一次选型。
- 保留 r4 的计数和时长汇总。新字段 cues 顺序为左、右、眨眼、观看的完整段数，中断段数、A 差异帧数、推荐编号（0 暂不推荐，1 至 4 对应 A 至 D）。每路 40 个整数，前 8 个依次为左右起亮、左右命中、眨眼、静息、错侧、重复。其后每 8 个为一组，依次为左侧未起亮片段、右侧未起亮片段、左侧未命中提示、右侧未命中提示。组内顺序为未出现目标侧、单帧未确认、无放松准备、只有一帧放松、明确否决、过渡超时、方向冲突、上次触发后尚未恢复。四路只统计已确认目标的判定。结果页只在主动点击后回传汇总，个人结果不写入文档。
- [r5 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/offline.log)通过，[构造测试](../windows/Rightpad.Face.EyeTrial/FourChecks.cs)包含原规则 375,000 次逐帧核对、四路差异、8 类原因、拒绝误触换命中、定时提示、中断和回传限制。另用非个人插画、构造模型及真实调度走完 13 段并自动结束。已核对[开始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/07-four-ready.png)、[提示](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/08-four-prompt.png)、[构造结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r5/evidence/09-four-result.png)，图中成绩全部来自构造信号。

## 原试灯与动作同场对照

**2026-12-28 18:27**　r3 已主动交回，采集和定位正常应答退出，不能再启动。本人仍觉得轻闭明显不如之前，当前真人体验未通过。不能依据总单击数反推本人意图、漏触率或是否在等确认。本人另行允许一次同场对照，只读旧 B，不留图、不接键，仅点击交回汇总。

- [r4 对照](../windows/Rightpad.Face.EyeTrial/Session.Compare.cs)在首次目标稳定后，使用同一批有效帧和同一次 CPU 分类结果。参考侧使用原 AutoFit 的 Signals 判定，动作侧继续执行原有目标确认、绑定及释放保护。定位中断或过期时撤销，恢复后参考灯可接受新放松证据，动作仍等本人确认。被拦住的情况只计数，禁止补按。手动暂停、失焦期间两路都停止判定，摄像头仍开。未改变识别阈值或添加模型。
- 这是分类结果之后的对照。相同帧、相同侧的参考灯起亮与模拟按下算一次匹配。两边一样仍可能都没认出本人的轻闭。不能重现上一次的光照、注视位置和上游定位。本人不必记次数、截图或回忆是否需要确认。
- 结果仅由本人主动交回，旧字段保留。lamps 表示左右参考起亮，matches 为同帧同侧匹配，gated 为寻找或等确认时的参考单独起亮，other 依次为其他仅参考和仅动作。losses 为已确认后丢失次数及其中证据过期次数。ms 为可触发、寻找（含首次等待稳定）、待确认、暂停时长，停止后等待进程退出不计入。frames 为参与比较的判定帧数。runs、pairs 分别是左右连续同侧判定段数及其中达到至少两帧的段数，均不能当作本人尝试次数。changed 标记使用过非默认设置。不传眼图、分数或逐帧记录。个人汇总仅在对话内判读。
- [r4 离线验证](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/offline.log)通过，覆盖定位中断、100 毫秒过期、等待再确认、暂停、两路匹配、禁止回放、回传保护和构造插画。已核对[初始窗口](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/01-ready.png)、[等待确认](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/04-confirm.png)和[构造结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r4/evidence/06-result.png)。[独立模拟版 r11](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r11/evidence/offline.log)共享动作回归通过。

## 自然轻闭和双眼单击

**2026-12-28 18:16**　第一次真人体验 r2 已主动交回，摄像头和定位程序正常应答退出，原包不再使用。本人将两眼改为单击后反馈自然轻闭难以触发，需要更用力或重试。汇总里的单击时长不能表示闭眼时长，也不能还原哪次未识别。个人数据只在对话里判读。

本人同意恢复自由试灯的触发方式，并用新包再做一次真人无输出体验。真人版默认左眼 Xbox A、右眼 Xbox B，均已启用，单击 25 毫秒、额外延时 0。模拟版仍从空白未启用开始，载入示例时也使用双单击。按住和切换仍可手选。[真人版初始界面为离屏构造截图](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r3/evidence/01-ready.png)。

- 修复前，放松后刚出现一个单侧候选，再遇一帧不确定，动作层会重建识别状态，后续连续同侧也无法触发。[动作层](../windows/Rightpad.Face.EyeActions/Actions.cs)现在把已确认目标的每个有效判定交给[原版试灯](../windows/Rightpad.Face.PersonalFit/Signals.cs)。短暂不确定时由原规则决定是否仍可触发，仍需后面连续两次同侧确认。可选延时单独重新计时。单击不连发，已触发后仍需放松。明确否决、目标丢失、失焦和紧急释放的保护保留。未更改旧 B、分类阈值、定位或采集。
- [模拟版 r10](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r10/evidence/offline.log) 覆盖 15,625 组六帧序列的 93,750 次逐帧对照，另测按住、切换、单击、计时和异常释放。[体验版 r3](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r3/evidence/offline.log) 校验 AutoFit r3 的 Signals.cs 哈希，通过[两眼默认单击、六种帧间隔](../windows/Rightpad.Face.EyeTrial/TrialChecks.cs)、插画 CPU 流程和保护测试。另外用 AutoFit r3 与 EyeTrial r3 各自的离线检查 DLL 核对 28 种构造序列 × 6 种帧间隔，亮灯顺序和触发次数全部一致。这些结论限于构造输入，真人自然程度以本人体验为准。

## 首次真人无输出体验

**2026-12-28 18:04**　本人认可独立模拟版界面，允许本次使用摄像头和只读旧 B 做真人无输出体验。不留图、不接实际按键。下方 r7 是上一轮的纯示例版本，本次独立使用 [EyeTrial](../windows/Rightpad.Face.EyeTrial/Rightpad.Face.EyeTrial.csproj)。不改变日常输入，旧 B 不重训、不替换。构造验证通过与真人验收分别记录。

- [入口](../tools/Start-FaceEyeTrial.ps1)核对单次包、普通交互桌面、唯一 Tail 2S 和小米连接的既有状态快照。[面板](../windows/Rightpad.Face.EyeTrial/Panel.Live.cs)复用用户确认的左右分栏、按键目录及底栏。初始左眼 A 按住、右眼 B 切换，只在内存中使用。模拟操作按钮换成识别灯及本轮触发次数。首次稳定目标自动确认，放松后可做动作。目标丢失或证据过期立即撤回，重新稳定后点击「确认当前目标」。当前定位器没有可靠的同目标遮挡标记，因此不提供遮挡宽限调节。
- 仅在本人点「开始识别」后，[识别进程](../windows/Rightpad.Face.EyeTrial/Vision.cs)走原有[只读当前旧 B](../windows/Rightpad.Face.GamePair/CurrentB.cs)检查，沿用原版 TailUhd60、同帧眼区、CPU 推理和第七阶段动作会话。实际帧进入定位前记下会话版本，释放、改绑或重新确认之前的帧不可补按。单人连续性检查只依据当次连续位置，不是身份认证。无照片、录屏、事件文件或游戏追踪。
- 准备最长 25 秒。首个有效结果后最多 5 分钟，允许提前结束。改绑、失焦或暂停会松开动作并停止判定，摄像头仍开，计时继续。关闭识别、退出、到时、控制异常、锁屏或失去进度会结束本场。正常结果页在两个子进程应答退出后出现，仅点「交给助手并关闭」回传时长、分眼触发次数及最长保持、松开次数。个人汇总仅在对话内判读，不由统计推断准确率。
- [离线构造](../tools/Test-FaceEyeTrial.ps1)和真人包分别存放，构造包不含采集程序。[r1](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r1/evidence/offline.log) 检查早于按钮呈现，改为等界面确认按钮出现并增加旧按钮失效检查。[r2](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/offline.log) 构建无错误警告，核对 79 项输入和两包 21 个文件。构造分数覆盖保持、锁定、单击、失去目标、过期确认、手动松开、自愿交回限制。两轮非个人插画经过真实 CPU 定位和构造模型，复测失焦、确认、提前结束与调度中断，两次定位子进程均正常应答退出。共六张构造截图，包括[开始](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/01-ready.png)、[动作](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/02-hold.png)、[结果](C:/rightpad-artifacts/test-results/20261228-face-eyetrial-r2/evidence/06-result.png)。[独立模拟版 r9](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r9/evidence/offline.log) 共享界面回归通过。

## 独立模拟版

2026-12-28　本人选定左右分栏、右侧分页的紧凑界面。[独立候选 r7](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/candidate/simulation/)已构建并完成离屏构造验证。本人随后已认可这套界面，见[首次真人无输出体验](#首次真人无输出体验)。保持 F7、手机、Steam Input、驱动及个人旧 B 原样。

## 操作

以下只记录 r7 初版控件和示例。两眼初始触发方式后续已统一为单击。

- [启动页](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/01-empty.png)默认两眼未绑定、未启用。打开候选目录中的 `Rightpad.Face.EyeActions.exe` 只进入模拟界面。可点「载入示例」得到左眼 Xbox A 按住、右眼 Xbox B 切换。示例不会自行开始。所有设置只在本窗口有效。
- 点左侧动作名称选择要编辑的眼睛。点卡片下方的绑定行或右侧「选择按键」进入[按键目录](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/03-picker.png)。手柄沿用两页，[键盘](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/05-keyboard.png)按原来的 12 组直达，[鼠标](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/06-mouse.png)列出五键。再次打开直接定位到当前绑定所在页。浏览、返回和重选原键不改动会话。
- 选择可用键后返回[动作设置](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/02-editor.png)。首次选键须另点开关启用，改绑保留原开关状态。停用仍占键，解除绑定会停用且释放占用。改绑、切换触发方式和开关变化先暂停、松开原模拟贡献。另一眼的同名键以设备类型区分。
- 右侧直接点选按住、切换或单击。[时间与保护](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/07-timing.png)在原位展开，暂停后调节，点「应用」生效，取消或收起丢弃草稿。每眼延时默认 0 毫秒，单击默认 25 毫秒。共用遮挡宽限默认 300 毫秒，仅限已明确连续的同目标短暂遮挡。鼠标左、右键最长按住默认各 30 秒。
- 「开始识别」只运行示例。点闭左眼或闭右眼维持该示例，点放松结束。切换模式要放松后再做一次才解锁。左侧显示每眼状态及最近事件的按键和实际模拟时长。点「全部松开」立即清空本轮贡献及候选，不用退出目录。失焦暂停，目标丢失先松开，需确认时[在左侧点选](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/08-confirm.png)。关闭识别结束旧会话并保留本窗口的设置，退出清空。

## 工程范围

[界面](../windows/Rightpad.Face.EyeActions/Panel.xaml)和[会话控制](../windows/Rightpad.Face.EyeActions/Panel.cs)位于独立 EyeActions 工程。复用原验证窗的[按键目录](../windows/Rightpad.Face.Validation/KeyDirectory.cs)、Core 的键符号和保护参数。没有修改旧验证窗。只保留两眼，不重新引入五项调试、强度阈值或校准流程。

[示例源](../windows/Rightpad.Face.EyeActions/Program.cs)提供虚构分类分数，经过[个人双眼信号规则](../windows/Rightpad.Face.PersonalFit/Signals.cs)、[会话与超时](../windows/Rightpad.Face.EyeActions/Session.cs)及[动作持有与释放](../windows/Rightpad.Face.EyeActions/Actions.cs)。只有内存中的模拟状态。界面使用「示例数据」「无摄像头」，不宣称加载个人模型。无采集、存图、训练、个人库、实际输入或接收器通道。

## 验证

[Test-FaceEyeActions.ps1](../tools/Test-FaceEyeActions.ps1) 用独立的新任务、已有 SDK 和空依赖源构建。使用 EXE 的 `--verify` 执行[动作回归](../windows/Rightpad.Face.EyeActions/Checks.cs)与[离屏验证](../windows/Rightpad.Face.EyeActions/PanelChecks.cs)。核对文件清单、构建输入、两项工程依赖、错误参数拒绝、进程退出和候选文件哈希。不得复用旧任务写证据。

- [r3](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r3/evidence/build.log) 的线条连接枚举名已修复。[r4](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r4/evidence/offline.log) 的等距检查未通过。用 Grid 分配各列和各行的余量，[r5](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r5/evidence/offline.log) 复测通过。[r6](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r6/evidence/offline.log) 加入独立 EXE 和固定底栏。
- r7 [构建](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/build.log) 0 警告、0 错误。[验证日志](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/offline.log)覆盖 145 键 × 两眼 × 三种触发方式、15,625 组短序列、四小时虚拟时钟、独立计时和并发释放。另用真实 WPF 调度计时器离屏触发、翻页、松开并关闭，未在交互桌面打开窗口。
- 7 种客户区尺寸下检查完整目录、可用按钮中心命中、边界和底栏。左侧卡片和手柄首页按键间距均为 8 个 WPF 逻辑单位。生成 12 张构造截图。[验证进程](C:/rightpad-artifacts/test-results/20261228-face-eyeactions-r7/evidence/processes.jsonl)均正常结束。尚未验证本人操作或摄像头联动，后续真实输入与部署须分别决定。
