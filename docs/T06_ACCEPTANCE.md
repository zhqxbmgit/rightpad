# T06 综合验收与隔离回归

2026-12-14　**r3 综合验收基线为 47 项中 44 项通过，3 项待验证，0 项失败，0 项不适用。** 同次自动回归通过 121/121。后续本人反馈补充了三项的部分证据。下表保留 r3 原用例判定。

**后续专项修复已完成隔离复测。** [新候选](C:/rightpad-artifacts/test-results/20261214-181537-066-face-t06-review-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe)已修复采集降档、低档闭眼、确认提示、缺失预览、单击反馈和异常规格，补强校准到期检查及无障碍反馈。[专项复测 129/129](FACE_REVIEW_T01_T06.md#专项修复与隔离复测)。这是新一轮自动回归，原 47 项清单和此前本人体验继续保留原记录。下方链接及表格均指原综合验收候选。

[验收清单](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-acceptance.md) · [开发要求](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06-requirements.md) · [图文合订版](C:/Users/zhq/.codex/visualizations/2026/12/13/01a27014-bca1-7bd0-a2bb-d2a2c6c062a9/rightpad-t06-spec-20261214/T06.html) · [本次独立验证窗](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/candidate/face-validation/Release/Rightpad.Face.Validation.exe) · [完整日志](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log)

## 本人体验与代操作记录

2026-12-14，用户用日常小米控制方式体验 r3 独立窗口，对前八步逐项回复 A。以下按当时各步的问题记录反馈。无需为本次审查重复操作或做表情。

| 步骤 | 操作者 | 本次确认的内容 |
|---|---|---|
| 1 | 本人 | 当前窗口的首屏布局、大小、对比度和按钮可接受。 |
| 2 | 本人 | 给左眼闭合选择 Xbox A，再手动启用。 |
| 3 | 本人 | 播放、确认示例目标，模拟按住和恢复自然时的反馈可辨认。 |
| 4 | 本人 | 从查看修改恢复绑定，确认自动关闭、松开模拟键、修改数和提示。 |
| 5 | 本人 | 完成左眼闭合的示例校准并保存本项。 |
| 6 | 本人 | 在摄像头页用两次单击完成手动选框。 |
| 7 | 本人 | 放大、隐藏和显示预览，以及实际最小化后还原，反馈正常。 |
| 8 | 本人 | 试用识别上限 90 FPS、预览 15 FPS，查看性能详情和高级设置。 |
| 9 | Codex 代操作 | 另开同一 r3 候选，模拟保存并退出失败，核对保留的值，再重试退出。 |

**第九步的证据边界。** 用户明确要求代操作。当时窗口列表中未找到原验证窗，原因未确认。重新打开的窗口从零项修改开始，只重建识别上限 90 FPS 和预览 15 FPS 两项普通修改。点“模拟下次保存失败”后选择“退出验证 → 保存并退出”，窗口显示模拟空间不足并保留。已保存栏仍为跟随采集和 30 FPS，试用栏仍为 90 和 15 FPS。点“重试保存并退出”后再次查看，列表中已无该验证窗。没有沿用前八步的草稿，未验证跨进程保存或本人操作第九步的舒适度。

**仍待补证。** A04 缺不同真实系统缩放下的完整布局对照。C12 已有本人最小化和还原反馈，尚缺失焦、部分遮挡时预览行为的独立核对。D11 缺实际小工作区尺寸与本人完成失败重试退出的体验。未记录到这些条件时不推断误点率或长期疲劳程度。

## 简短左键路径备查

保持现有小米控制方式。验证窗只显示虚构信号，无需做表情。可以分次体验，关闭进程后本次设置不保留。

1. **先看是否好点。** [小窗口](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-shell-800-start.png)和[大窗口](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-shell-1600-start.png)都从左眼开始。点“选择按键”选手柄 A，再点左眼右侧的开关。小窗口的灵敏度在“高级参数”里。
2. **试着按下和松开。** 点“播放示例”→“确认示例目标”，等自然状态后点“模拟动作”。点“查看修改”并恢复绑定行，应同时松开模拟键、关闭左眼。点“返回”。如需继续模拟，先重新确认目标，再点“恢复自然”。
3. **试一次校准。** 点“校准”→“左眼闭合”，按提示确认示例目标。等待自动采样，点“确认并保存本项”→“返回校准首页”。结束后仍暂停。
4. **试一次选框。** 点“摄像头”→“手动选框”，先点画面左上角，再点右下角，无需拖动。点“确认区域”→“返回摄像头设置”。可用[放大预览](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-zoom.png)查看底部安全按钮。
5. **试一次失败退出。** 回“动作调试”→“异常模拟”→“模拟下次保存失败”→“退出验证”→“保存并退出”。[失败时仍留在窗口](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-journey-retry.png)，点“重试保存并退出”。

[小窗口摄像头页](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-camera.png)的选框按钮和[性能页](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-performance.png)的读数排得较密。这是离屏截图中的观察，未据此认定本人操作困难。

## r3 候选和自动验证证据范围

下表全部使用任务 `20261214-173419-541-face-t06-accept-r3` 的 Release 候选（.NET 10，WPF）。每行数字对应同一次[回归日志](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log)的行号，截图来自该轮离屏窗口。静态设计稿只用于对照，不计入通过数。

- 通过 `tools/Invoke-Development.ps1` 依次执行 `BuildFaceValidation` 和 `TestFaceValidation`。[构建](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-build.log)零警告、零错误。[构建目标](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-targets.log)与[依赖图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-dependencies.json)仅涉及 Core、Validation 及其 Tests 三项面部工程，无外部包。
- [候选清单与 SHA-256](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-candidate.json)共 7 项。本次重建的 EXE 与[上一轮清单](C:/rightpad-artifacts/test-results/20261214-171625-932-face-t06-5-r4/evidence/face-candidate.json)相同，两个 DLL 及其符号文件哈希不同。本轮按新清单校验所有文件，并核对测试目录与本轮候选的两个 DLL 完全一致。
- [Core 类型](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/Rightpad.Face.Core.types.txt)仅涉及基础运行时和集合。[验证窗类型](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/Rightpad.Face.Validation.types.txt)另含 Core、WPF、线程和受限的 ComponentModel。两个产品程序集均通过原生导入和禁止类型检查。[独立进程自检](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-app-modules.json)退出码 0，观察到 125 个模块，含该候选 EXE 与两个面部 DLL。未发现通向正式接收器、恢复宿主、实际输入、真实相机、Python 或正式配置的依赖。
- 自动测试在离屏实例上触发 WPF 按钮事件，选框直接送入窗口坐标。125% 和 150% 是 WPF 内容变换，未改 Windows DPI。安全验证把虚构手机与人工时间轴组合测试，另在独立计时器测试中仅放宽测试会话的健康超时至 45 秒，以免别的保护先触发。界面线程不处理消息，两键先后锁定后停止送帧，本轮首次 30 秒期限过后约 13.8 毫秒由独立计时器清键。该数值仅代表本次唤醒。
- 未操作手机、日常接收器、驱动、真实相机、识别进程或 Git。未部署，未进入 T07。实测吞吐量、个人校准效果、跨进程保存及正式输入仍无结论。

## 逐项判定

### 隔离、布局与首次使用

| 编号 | 结果 | 核对内容 | 日志行号及截图 |
|---|---|---|---|
| A01 | 通过 | 核对工程图、目标、文件清单、模块与编译引用。故障只清理示例会话，存储限内存。见隔离证据。 | [101、104](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L101) |
| A02 | 通过 | 旧五步回放一次按下、一次松开，逐步中止和重开，迟到帧不能重按。 | [6、11、105](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L6) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-finished.png) |
| A03 | 通过 | 空记录左眼单项，五项均关闭、无绑定，强度为“—”。允许先观察或直接选键。 | [109、117](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L109) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-shell-1600-start.png) |
| A04 | 待验证 | 三档工作区、内容缩放、四页、放大和退出提示已离屏核对。本人认可当前布局和按钮。不同真实系统缩放下的裁切与左键可达性待核。 | [109、120、146、153](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L109) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-shell-800-start.png) |
| A05 | 通过 | 拒绝换人、过期、框外、多人和人数未知。确认后须先有新的自然状态。 | [23、24、117、143](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L23) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-camera-two.png) |
| A06 | 通过 | 旁人出现时仅明确连续的同一目标可继续，断跟踪或换人会清空并撤销确认。 | [25、62](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L25) |
| A07 | 通过 | 五路分别调 ±1、±10 并复位。检查零值和缺失显示不同，信号调节不改草稿。 | [119、154](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L119) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-strength.png) |
| A08 | 通过 | 模拟断开和识别停止均清键、清画面。重开拒收旧帧，保留草稿并重新确认。 | [21、119、155](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L21) |

### 动作、绑定与安全

| 编号 | 结果 | 核对内容 | 日志行号及截图 |
|---|---|---|---|
| B01 | 通过 | 五项逐一选择、绑定和启用。单项随选择，联合保留各开关，改阈值不换范围。 | [49、117、154](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L49) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-joint.png) |
| B02 | 通过 | 逐键核对键盘 123、手柄 17、鼠标 5。左右修饰键分列，扳机仅 0／255。翻页和切分类保持绑定及右上角入口。 | [55、114、156](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L55) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-modifier.png) |
| B03 | 通过 | 右眼关闭仍占用 B 或空格。单项、联合及保存重开均拦截冲突，键盘 A 和手柄 A 可并存。 | [115、116、157](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L115) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-reserved.png) |
| B04 | 通过 | 改绑和换范围撤回旧按键，拒收旧版本。恢复到空闲 A 保留开关，锁定须重新确认、放松再触发，已占用时拒绝。 | [58、117、124、158](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L58) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-conflict.png) |
| B05 | 通过 | 五项首开默认触发 70%、释放 55%，间距 15 个百分点。简单调节保留间距，高级调节不越线，延时可为零。 | [42、56、57、118](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L42) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tap-settings.png) |
| B06 | 通过 | 两线之间保留计时，到期复核触发线，回到释放线取消或立即松开。 | [42、47](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L42) |
| B07 | 通过 | 五项按住、切换、单击。单击从实际模拟按下计时，持续或重复动作不排队、不续期。 | [41、52、118](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L41) |
| B08 | 通过 | 双眼互斥、本人左右、竞争与同帧冲突。无自动接管，不撤销无关锁定。 | [43、48、49、50、51、141](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L43) |
| B09 | 通过 | 短缺失恢复首帧复核，跨部位不续期，零宽限与超时清空，单击仍按时结束。 | [60、61、62、63、64](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L60) |
| B10 | 通过 | 人工时钟测左右键先后持有、提前松开和虚构手机保留。另用真实计时器测两键锁定后界面不刷新、无新帧，最早 30 秒期限清空全部面部贡献。 | [67、73、82、162](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L67) |
| B11 | 通过 | 持有、锁定、暂停、校准时直接全部松开，持续动作不重按，同刻到期优先处理故障。 | [65、66、77、110、111](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L65) |
| B12 | 通过 | 关闭的右眼解绑或改绑后，双眉可选 B。单独恢复被拦截，整组放弃还原原键和开关。 | [115、159](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L115) |
| B13 | 通过 | 两种开关状态分别从手柄、键盘分组和鼠标页解绑。启用时两项差异，关闭时一项，放弃不重放。 | [115、117、156](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L115) |

### 校准、相机和性能

| 编号 | 结果 | 核对内容 | 日志行号及截图 |
|---|---|---|---|
| C01 | 通过 | 仅看校准页不中断，采样先清键，结束仍暂停，手动恢复后等待自然。 | [98、131](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L98) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-calibration-home.png) |
| C02 | 通过 | 自然基准按部位发布。下巴不足时区分无记录、同条件旧值、旧条件值。 | [85、132、133](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L85) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-natural-result.png) |
| C03 | 通过 | 五项分别采样，第三次不合格保留前两次。详情、重采和重试保存分开。 | [134、135](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L134) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-calibration-details.png) |
| C04 | 通过 | 确认校准不夹带普通修改，放弃草稿不丢已确认摘要，普通保存不收未确认样本。 | [85、86、135、136](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L85) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-calibration-saved.png) |
| C05 | 通过 | 有效候选直接重试。故障、取消、版本失效后，过期回执不能发布或恢复按键。 | [99、100、137、138](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L99) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-retry.png) |
| C06 | 通过 | 分别识别缺失、无效、不兼容和重叠，不静默改写原始摘要或阻断其余可靠部位。 | [97、139](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L97) |
| C07 | 通过 | 只列内置设备，离线改规格与保存不会启动采集，实际值与请求分开。 | [140](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L140) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-camera-off.png) |
| C08 | 通过 | 自动框、两角、冻结、重选、调整、重置和取消。无效区域无法提交，确认后才更新。 | [141、142、143](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L141) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-adjust.png) |
| C09 | 通过 | 镜像、不同留边与放大还原同一原图坐标。框外旁人仍阻止首次确认。 | [23、49、141、143](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L23) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-zoom.png) |
| C10 | 通过 | 在线切换先暂停清键。成功只试用，失败恢复原规格，断开清图停机，没有自动换机或恢复输入。 | [144](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L144) |
| C11 | 通过 | 独立试用采集 60、识别 90、预览 15 FPS，单项恢复互不影响。无实测数据时不填请求值。 | [145、148](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L145) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-three-rates.png) |
| C12 | 待验证 | 隐藏和重新显示验证窗、手动关闭及恢复已测。本人确认实际最小化与还原正常。仍待核对失焦及部分遮挡时的预览。 | [146](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L146) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-preview-off.png) |
| C13 | 通过 | 主页、三类详情和高级设置标明未测，区分主动跳过和异常丢帧，未填虚构实测值，未接入的设置禁用。 | [147](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L147) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-performance.png) |
| C14 | 通过 | 空记录跟随采集，改采集不改上限。同值固定档也计差异，恢复及内存重开保留模式。 | [148、149](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L148) |
| C15 | 通过 | 自定义 15～120，两端禁用越界步骤，可反向微调。48 FPS 可放弃或保存重开，跟随高帧源不补帧。 | [148、150](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L148) |

### 草稿、恢复、写入和退出

| 编号 | 结果 | 核对内容 | 日志行号及截图 |
|---|---|---|---|
| D01 | 通过 | 清单预置 65%／40%，调至 55%／30%，四页始终一项差异。合格 60% 信号仅触发试用值。 | [87、121](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L87) |
| D02 | 通过 | 用页面按钮改采集 30→60、识别 60→90，和灵敏度共三项。对照已保存与试用值。 | [121、145](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L121) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-review.png) |
| D03 | 通过 | 先恢复识别，再分别覆盖余下两种顺序。3→2→1→0，清零后保存和放弃禁用。 | [121、122、145](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L121) |
| D04 | 通过 | 恢复到未绑定会同步关闭并松键。核对 2→0、3→1 及原已关闭的提示差异。 | [123、124](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L123) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-restored.png) |
| D05 | 通过 | 放弃回基线，保存后同进程共享存储重开，仅恢复已提交设置和校准。 | [84、125](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L84) |
| D06 | 通过 | 忙碌、空间不足、中断、版本冲突、重复点击和旧回执。失败保留草稿及重试路径。 | [90、91、92、126](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L90) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-save-failed.png) |
| D07 | 通过 | 未知版本、损坏字段或重复绑定不覆盖原记录，回到可用副本或全关初值。 | [96、116、126](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L96) |
| D08 | 通过 | 标题关闭与底部退出覆盖无修改、单项、多项和校准候选。只询问普通差异。 | [88、89、112、127、136](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L88) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-small-exit.png) |
| D09 | 通过 | 退出保存失败可重试。提交 55% 时新调到 50%，只更新已保存基线，不关窗。 | [92、128](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L92) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-newer.png) |
| D10 | 通过 | 退出或写入等待时保护、单击到期、故障和清理继续生效，关闭后旧回调无效。 | [93、94、95、129](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L93) |
| D11 | 待验证 | 800×530 离屏走通首开、选键启用、模拟、恢复、校准、选框、保存失败与重试退出。本人确认前八步，第九步由 Codex 在新窗口代操作。实际小工作区的完整个人体验待核。 | [130、137、142、160](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log#L130) · [图](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-journey-retry.png) |

## 失败与复测

- [r1 构建](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r1/evidence/face-build.log)中新增测试缺少切换模式枚举引用，编译出现三处 CS0103。补全引用后 r2 构建成功。
- [r2 回归](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r2/evidence/face-tests.log)为 118/121。缩放后小窗口没有直接显示灵敏度按钮，改从“高级参数”进入。切换范围、恢复绑定后目标确认失效，两条测试未重新确认就尝试恢复自然。改为等待可确认的示例目标、确认后再恢复自然。该轮未执行独立程序自检。
- [r3 回归](C:/rightpad-artifacts/test-results/20261214-173419-541-face-t06-accept-r3/evidence/face-tests.log)重跑以上路径，并分别检查键盘、手柄和鼠标的键数。未跳过用例，未放宽按钮可用性、目标确认或工程隔离检查。

## 文件和职责

r3 综合验收阶段仅修改独立测试与文档。[AcceptanceTests.cs](../windows/Rightpad.Face.Validation.Tests/AcceptanceTests.cs)补充 9 项组合测试，[Program.cs](../windows/Rightpad.Face.Validation.Tests/Program.cs)登记用例，[ReviewTests.cs](../windows/Rightpad.Face.Validation.Tests/ReviewTests.cs)改用页面按钮选择采集与识别档位。本文记录结果，[验证记录](VERIFICATION.md)与[交接首页](NEW_CHAT_HANDOFF.md)提供入口。各段产品文件与此前失败复测见验证记录中的 T06-1 至 T06-5。 后续本人体验记录与静态审查只更新文档。
