# 自动选图、精选多帧与已保存版本对照

**旧 B 的历史重载对照。** 此页的“当前版”指旧单帧库。当时的一次试灯不能代替连续操作验收。后续见[旧 B 同场对照](T10_EYE_ACTIONS.md#四方案自由操作同场对照)和[现行个人 TCN 方案](T10_PERSONAL_MODEL_PLAN.md)。

## 首次本人自动选图对照已结束

**2026-12-28 00:02:53 · 本场已清空退出。** 本人在工程完成后另选 A，允许一次只读加载当前版、最多六轮自动选图、双眼图和数字在本机内存中使用、两次独显训练及 CPU 复核、一组独立检查和一次推荐试灯。只有推荐新版且本人试灯后两步确认，才允许保存并设为当前版。使用 `20261227-face-autofit-r3`，于 2026-12-27 23:53:59 领取 `face-autofit-20261227-004-used`，此编号不可再用。

本场实际走完六轮示范、新 B 和 D 依次训练、独立检查及推荐试灯。原本机当前版已在本场重新加载并参与比较。[技术退出记录](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/release-20261227-004.log)核对八次采集、八次定位、两次训练均有正常退出应答，退出码全为 0，无强停。主程序正常清空退出，交互桌面复查无本场窗口或工作进程残留。输入、检查件、构建产物和备包共四份清单复核通过，旧包和夜间原清单保持不变。

本人主动交回的比较文字只在对话中判读，不写入项目。技术记录不含个人分数、实际保留的样本数或保存选择。没有另行打开个人版本库。后续以本人自由试灯的感受为准，不默认重复采样或重训。未接键。本场授权结束。下方为此前准备和构造验证记录。

**2026-12-27 23:51 · AutoFit 通过构造验证，等待新的本人授权。** 本人已确认保存[上一场](T10_PERSONAL_COMPARE.md#首次本人三版比较已结束)的 B。这次想知道自动选图加精选多帧的 D 是否用起来更好。工程准备期间未核查本人文件、取景或训练本人模型，未领取新场次。只做双灯体验，保持小米 14、Steam Input 和 F7 日常输入不变。

[开发方案](T10_PERSONAL_MODEL_PLAN.md) · [工程入口](../windows/Rightpad.Face.AutoFit/Rightpad.Face.AutoFit.csproj) · [怎样比较](#怎样比较) · [授权和资料](#授权和资料) · [构造验证](#构造验证)

## 本人操作

1. [开始页](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/multi-start.png)显示本机当前版的保存时间和短编号。版本不符就退出。准备好后用鼠标左键打开[预览](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/located-preview.png)，看清自己的左右眼再开始。维持平常姿势、照明和自动曝光。寻影大师预览仍由本人掌握。
2. [轻闭一次](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/auto-Right.png)随即放松，另一只眼跟眯也可以。自然观看时照常眨眼。程序逐段自动选图，不必记次数、翻图或逐次确认。[没选到合适画面](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/retry.png)会暂停，可以只重做这次或跳过。做错时可点「休息一下」重新预览并重做这一段。跳过的动作两版都不用。
3. 每轮约一分钟，左右各 5 次、自然观看 3 段。每轮结束先关闭取景和定位，再显示[累计次数](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/multi-review.png)。左右各至少 4 次、自然观看至少 2 段即可确认训练。本人可以提前训练，也可在本场允许的上限内继续，[最多六轮](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/multi-last.png)。建议先做三轮，仍然轻松再继续。前后轮在本场内累积，结束后不跨场续用。
4. 点「确认并训练」，等新 B 和 D 依次完成。点[打开检查预览](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/validation.png)并确认，按提示做一组约一分钟的新动作。包含轻闭、自然观看、[普通眨眼](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/exam-Blink.png)、[保持](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/exam-Hold.png)和[分两次轻闭](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/exam-Twice-again.png)。三版共用这一组，检查不回流训练。
5. 有[推荐](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/trained.png)时，点开试灯预览并确认。只试一版[双灯](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/lamp-2.png)，最多约一分钟，可提前结束。留意轻闭是否省力、眨眼是否误亮、保持是否断开、睁眼是否及时熄灭。只需说顺不顺手。没有推荐就结束，不试灯、不保存。
6. 若推荐新版且本场允许保存，试完后点[查看保存选项](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/ask-save.png)，再点[确认保存并使用](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/confirm-save.png)才会新增并设为当前版。可直接放弃。推荐旧版时不重复保存。[结果页](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/done.png)可选「仅关闭」或「交给助手并关闭」，无需截图。

预览和没选到图的暂停各最多 60 秒，暂停时相机仍连接但停止采样。每轮示范、整次独立检查各含预览最多 300 秒。累计页最多 240 秒。轮间、等待检查、等待试灯和两步保存页各 120 秒。请保持窗口在前面，停止、切出、最小化或超时会放弃未保存内容。已完成的保存不受随后关闭影响。

## 怎样比较

| 版本 | 来源 | 要回答的问题 |
|---|---|---|
| 旧 B | 从本机只读加载本人指定的当前版，冻结全程 | 原来已经能用的版本是否值得更换 |
| 新 B | 本场自动选定每次动作的一对同帧双眼图 | 用同一批新动作、只用主帧时效果怎样 |
| D | 与新 B 完全相同的主帧，可再加每个动作前后各至多两对合格双眼图 | 在同一批新动作上，增加相邻帧是否有益 |

D 对旧 B 用于决定是否值得换版，差异可能来自示范批次、选图和多帧。D 对新 B 更适合观察多帧的作用。相邻画面增加同一动作的外观变化，独立动作数不变。实时仍由 CPU 对一对同帧双眼图做一次分类，沿用已有亮灭确认，不等未来帧。尚未采用时序网络。

- [自动选图](../windows/Rightpad.Face.AutoFit/Lesson.cs)沿用[已验证的排序](../windows/Rightpad.Face.Demonstration/CandidatePicker.cs)取第一组。目标眼变化量还要达到提示前中位值加 0.015，这个条件对两版一致。跟眯不单独否决。不能保证自动选中每次真实意图，因此仍保留重做和跳过。
- D 从主帧向两侧逐帧找。限同一提示段、距主帧至多 100 毫秒、每步至多 55 毫秒。遇缺帧、任一眼外观差异超过主帧目标眼变化量的 35%，或目标眼变化量低于主帧的 72%，该方向就停止。没有合格相邻帧，该动作只用主帧。若整个训练集没有新增相邻帧，D 的两项对照显示无法判断，D 不参与推荐。
- [按整次动作划分](../windows/Rightpad.Face.AutoFit/TrainingSet.cs)。同一轮、同一段的主帧与相邻帧不拆开。每轮每类优先留出最后一次，确保训练至少有左右各 3 次、自然观看 1 段。留出单眼动作两版只检查同一张主图。自然段取相同的画面，每段最多 48 对。所有示范完整时的数量如下。

| 轮数 | 每侧做／训练／留出 | 自然段训练／留出 | 新 B 用于训练的动作图对数 | D 用于训练的动作图对数 |
|---|---|---|---|---|
| 一轮 | 5／4／1 | 2／1 | 8 | 8 到 40 |
| 三轮 | 15／12／3 | 6／3 | 24 | 24 到 120 |
| 六轮 | 30／24／6 | 12／6 | 48 | 48 到 240 |

[训练](../tools/Rightpad.Face.Compare/fit.py)与[导出复核](../windows/Rightpad.Face.Compare/Trainer.cs)沿用上一版。只用主帧和自然段估计参考及可靠程度。每次动作的权重在组内分配，主帧至少占一半。两版使用相同网络、训练步数及数字对照，RTX 4080 SUPER 依次训练，逐版退出训练进程再由 CPU 核对。数字对照不决定亮灯。旧 B 不重新训练。

[独立检查和推荐](../windows/Rightpad.Face.AutoFit/Comparison.cs)在三版冻结后进行。取景只做一次，保留一组新动作及时间信息，释放设备后由 CPU 在相同时间线上逐版重放。每段轮换运行顺序。只比较完整的片段，必要类型要齐全，每侧至少有 4 次可评，通常各 5 次。检查按提示意图统计，不能把结果当作日常准确率。

1. 错侧、自然观看或眨眼误亮、提前亮、重复触发或未及时释放均淘汰。每侧干净完成的次数都要过半。保持中断另记。
2. 两版都合格时，成功总数和较弱一侧均不能倒退，保持中断不能增加。减少保持中断、成功总数至少多两次或弱侧至少多两次才按动作判优。仅多一次普通成功保留原选择。
3. 两侧成功数分别相同时，至少四次能估计动作起止且动作逐一对应，才参考响应和单次推理中位耗时。亮或灭快超过 50 毫秒、另一项最多慢 25 毫秒、推理最多慢 1 毫秒，或推理快超过 1 毫秒且亮和灭各最多慢 25 毫秒，可判优。动作起止来自外观变化估计，未测本人端到端或游戏延迟。
4. 新版必须通过且明显胜过旧版才可替换。两种新版都能胜过旧版且彼此接近时优先新 B。没有合格版本就不给推荐。结果页分别列出 D 对旧 B、D 对新 B 的简短结论。体验是否达标仍由本人判断。

## 授权和资料

本次 A 仅工程准备和构造验证。下一次须本人明确同意加载当前版本作为旧 B、允许的轮数、Tail 2S 示范取景、双眼图与数字只在本机内存使用、训练新 B 与 D、CPU 复核、新动作检查取景和一次推荐试灯。是否允许保存新版并设为当前版可在同一次回复中说明。进入试灯后仍可选择放弃。旧场次、历史选项或持续模式均不单独授权。

- [本机版本](../windows/Rightpad.Face.AutoFit/Vault.cs)继续使用 `%LOCALAPPDATA%\Rightpad.EyeModels\models.rpe`，按当前 Windows 用户加密，最多 64 个版本，保留到本人主动删除。旧格式没有记录训练方法，只能确认当前编号、时间、内容完整性和能否由 CPU 加载。此处的「旧 B」依据本人指认。启动时仅解密索引和当前模型，缺失或校验失败即停止，不自动换别的版本。
- 本场保持与旧程序相同的互斥保护。首次读取核对版本文件摘要并记下当前编号。只在本人允许保存、试完推荐的新版、完成两步确认后才可新增。保存前检查原库、编号和容量，同目录生成加密临时文件、再读校验并加载新模型，替换前再核原库。原有记录保留，能在另行授权后[回退](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/restore.png)。无授权、结果接近且旧版合格、取消或拒绝写入时不切换。详细限制见[本机版本说明](T10_PERSONAL_LIBRARY.md#本人资料与版本)。
- 不保存本人视频、眼图、逐帧数字、评分、数字对照或优化器，不上传。获准保存也只保留本人确认的一版图像模型和版本信息。技术退出记录只核对工作进程和清理状态。主动交给助手时只返回推荐项和 D 相对两版的结论，可能出现在本次对话和工具记录里。返回值不说明本人是否满意或是否保存。

### 工程入口

[验证脚本](../tools/Test-FaceAutoFit.ps1)以新任务名 `20261227-face-autofit-rN` 调用开发入口，在独立目录运行。完整准备使用 `Prepare`。测试目录没有摄像头适配器。构造版本只使用该任务 scratch 下的 generated-vault，和本人版本使用不同的加密用途。原项目源码、夜间对照包、各场标记和技术记录由[保护脚本](../tools/Rightpad.Face.AutoFit/Guard.ps1)核对。

[启动脚本](../tools/Start-FaceAutoFit.ps1)默认及 `-VerifyOnly` 只离线复核，不发现设备、不领取场次、不访问本人版本、不训练或运行模型。真实操作必须另行授权，使用已验任务及全新 `-Session` 编号。以下仅说明入口。

| 用途 | 参数和限制 |
|---|---|
| 与当前版比较 | `-TrainOnce`、`-Rounds`（1 至 6）、`-AllowCurrent`、`-AllowValidation`、`-AllowLights`。允许新增并设为当前版时才附加 `-AllowSave` |
| 只读加载当前版并试灯 | `-LampOnce`，不调用训练程序 |
| 版本管理 | `-ManageOnce`，无设备发现、取景和训练，回退或删除需本人确认 |

[程序入口](../windows/Rightpad.Face.AutoFit/Host.cs)和[单次授权检查](../windows/Rightpad.Face.AutoFit/Receipt.cs)区分离线证明与真实使用。真实使用消耗 `face-autofit-日期-序号-used`，不得续用。新场次不会在启动时自动取景。[状态机](../windows/Rightpad.Face.AutoFit/FitRun.cs)和[窗口](../windows/Rightpad.Face.AutoFit/FitWindow.xaml.cs)负责阶段、点击、失焦、超时、中止和清空。两次训练全部退出后才有新动作检查，释放检查取景后才可试灯。脚本核对采集、定位及训练退出顺序、应答和回收，异常时不返回个人比较文字。

## 构造验证

本轮完整任务为 `20261227-face-autofit-r3`。相机适配器只编译，绘制测试目录无此适配器。首次[逻辑验证](C:/rightpad-artifacts/test-results/20261227-face-autofit-r1/evidence/checks.log)和[多轮验证](C:/rightpad-artifacts/test-results/20261227-face-autofit-r2/evidence/rounds.log)单独通过后，再执行下列整套验证。测试中所有眼图与模型都来自程序绘制，不能据此判断 D 在本人身上是否胜出。

| 证据 | 结果 |
|---|---|
| [构建](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/build.log)和[逻辑](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/checks.log) | 零警告、零错误。413 项检查，含自动主帧、相邻帧边界、无可用画面、重做或跳过、失焦、旧点击、取消和清空。验证 D 胜出、只多一次、没有新增帧、保持、眨眼及无可用推荐等分支。释放异常是故意模拟的失败，确认程序会停止 |
| [训练与 CPU 复核](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/learn.log) | 七次合成训练各 150 步，使用 RTX 4080 SUPER。含相互矛盾、过渡帧、误选眨眼等情况。ONNX Runtime 1.32.0 的 1,230 个节点事件均为 CPU，七次复核的最大分数偏差为 3.573 × 10⁻⁷。另两次强制取消验证回收 |
| [多轮](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/rounds.log)和[重开](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/reopen.log) | 特意准备左右相反的旧版，检验新版可以胜出。两轮缺段后补足，训练图对数新 B 为 206、D 为 234。六轮完整时新 B 为 624、D 为 720，含相同的自然观看，D 多 96 对，两版同留 300 对，整次动作无交叉。验证双确认、拒绝在原库已变化时写入、保留原版、写入失败、损坏、回退、删除和重开 |
| [另制旧版](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/seed.log) | 独立进程将绘制的 4K 人脸经 CPU 定位和双眼裁切，训练一版旧 B，加密写入隔离构造库并退出。另一进程载入当作已有版本。对照旧版源码，版本格式、加密用途、解码和模型校验一致 |
| [4K 绘制动作全程](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/timed.log) | 13 段约 59.6 秒，人工选图 0 次，主帧与相邻帧逐个对照绘制动作。两次训练与复核共约 14 秒。12 段新检查中三版各左、右 5 次通过，均无错侧、漏亮、重复或保持中断。结果接近，推荐旧 B，版本文件逐字节未变 |
| [一分钟试灯](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/timed.log) | 60.006 秒，处理 2,668 对。15 次动作各自亮起并释放，15 次眨眼无误亮，未观察到重复、错侧或断开。按绘制时间计算的亮和灭中位约 66 和 41 毫秒。试灯帧龄 P95 为 37.849 毫秒，单次 CPU 推理 P95 为 0.204 毫秒。未测游戏负载 |
| [重开试灯](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/reload-lamps.log) | 独立进程只加载构造旧版，CPU 识别 9.035 秒，未训练。两次动作和两次眨眼符合预期。最后删除构造库中剩余的测试版本 |
| [进程](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/processes.jsonl)和[离线证明](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/proof.log) | 12 个步骤退出码全为 0，22 次工作进程启动与退出逐项核对，无残留。47 张离屏界面图。构造版本目录已空，没有真实场次目录和退出记录 |
| [输入](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/inputs.json)、[检查件](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/check.json)、[构建](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/built.json)和[备包](C:/rightpad-artifacts/test-results/20261227-face-autofit-r3/evidence/ready.json) | 73、10、9、26 项全部复核。3,206 项定位环境、7,153 项训练库文件、此前十一场技术记录和夜间原 129 项均通过。备包清单 SHA-256 为 `E3B90F12D82782D7BD6F98DB737F85325A0E9E11AB8455118D47A9BC80AC5790` |

计时日志中 `held-out evaluation=Weak` 来自旧版载入时填入的默认值。旧版未参与本场训练，因而没有本场训练时的留出评级。该字段不参与推荐，三版实际比较见同一日志的 `DRAWN Original`、`DRAWN Automatic` 和 `DRAWN Neighbours`。
