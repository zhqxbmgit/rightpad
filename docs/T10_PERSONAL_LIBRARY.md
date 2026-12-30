# 个人双眼多轮示范与本机模型

**旧 B 单帧库仍独立保留。** 下文只描述原 Library 的示范、校验与本机加密存储。后续[三版比较](T10_PERSONAL_COMPARE.md)中本人确认保存 B，[自动选图对照](T10_PERSONAL_AUTOFIT.md)已重载。现用时序算法见[独立 TCN 库](T10_TCN_LIBRARY.md)。2026-12-29 [两套当前版已分别导出并独立重载](T10_PERSONAL_DATA.md#本人两套当前版已导出)，原加密库均未改动。

## 第二场已结束

**2026-12-27 22:43 · 本人要求重来，沿用同版程序与上一场范围。** 22:42:01 领取 `face-library-20261227-002-used`，不可再用。22:43:28 [退出记录](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/release-20261227-002.log)确认首次采集 9520 和定位 13500 均正常应答、退出码 0，无强停。主程序清空退出，复核无残留。本场没有第二次取景、训练、试灯或模型保存。日志没有记录退出原因。本人提到选项难判断，目前讨论选图体验，不自动重开。

## 首场主动停止

**2026-12-27 22:33 · 本人明确主动停止，选择 D，先不重开。** 本人选 A 后，使用 `20261227-face-library-r4`，单次授权包括最多三轮示范、本场内存训练、CPU 复核和一次试灯，保存和启用须本人最后点击确认。22:30:51 领取 `face-library-20261227-001-used`。22:32:38 [退出记录](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/release-20261227-001.log)确认第一次采集 18540、定位 24492 正常应答，退出码均为 0，未强停。主程序清空退出，复核无残留。未开始第二轮取景、训练、试灯或保存，未接键。本场不作识别效果判断。单次编号不可复用，后续等本人明确指令。

## 工程准备记录

**2026-12-27 · 工程准备与构造验证。** 本人选择开发模型保存、加载、版本回退和独立试灯，并表示愿意多次采样。新程序允许同一场做一至三轮。本次只允许构造验证，未获本人取景、训练、保存或加载个人模型的许可。此前[两次内存体验](T10_PERSONAL_FIT.md)都已清空，不存在可以合并的旧样本。

[现行方案](T10_PERSONAL_MODEL_PLAN.md) · [项目入口](../windows/Rightpad.Face.Library/Rightpad.Face.Library.csproj) · [离线验证](#构造验证) · [本人资料与版本](#本人资料与版本)

## 建议怎样采样

首次正式训练建议开放三轮。先按平常习惯做，轮间可休息。若还自然就继续，累了或觉得够了可以提前训练。每轮 13 段，动作提示约一分钟，选图另计。沿用已经试过的轻闭方式，允许另一只眼跟眯。无需刻意用力、移动镜头、改变卧姿、切灯或调曝光。自然观看允许普通眨眼。无法判断的段可以跳过。

| 全部保留时 | 本人做的左右单眼动作 | 进入训练的左右单眼动作 | 留作检查的左右单眼动作 | 自然观看训练／留出 |
|---|---|---|---|---|
| 1 轮 | 各 5 次 | 各 4 次 | 各 1 次 | 2 段／1 段 |
| 2 轮 | 各 10 次 | 各 8 次 | 各 2 次 | 4 段／2 段 |
| 3 轮 | 各 15 次 | 各 12 次 | 各 3 次 | 6 段／3 段 |

每次单眼动作只取本人选定的一对原始眼图。自然观看每段最多 48 对，按完整事件分配权重。用连续帧数描述动作数量会高估独立示范。三轮仍在同一场，不能据此估计隔天、白天、夜间、换枕头或换姿势的表现。更有用的后续检查是用已认可的同一版模型，在自然出现的不同条件下单独试灯。增加样本能否改善本人体验仍需实际验证。参见 [Google 关于训练材料的代表性和独立性](https://developers.google.com/machine-learning/crash-course/overfitting/overfitting)。

### 本人操作

下列图均来自程序绘制的构造场景。所有步骤都可用小米左键完成。保持 Steam Input 启用，F7 日常控制不变。

1. [首页](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/multi-start.png)由本人点开预览。看清左右才开始。每轮为左右各 5 段和自然观看 3 段。看不清、方向不对或出现他人就停。休息和重做当前段沿用[原有流程](T10_PERSONAL_FIT.md#本人怎样操作)。
2. 等摄像头和定位程序完全退出，再对每个动作[点选一整行](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/located-pick.png)。每轮最多点选 10 次，另有重选和跳过。用[核对页](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/multi-review.png)决定是否「确认本轮，再做一轮」。已确认的前轮只在内存中保留选定的双眼对和自然对照，不能回去改选。在[休息页](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/between.png)另点下一轮预览才重新取景。切出、超时或停止会清空全部轮次。
3. 核对页上方显示累计段数，下方只改本轮。累计保留左右各 4 段、自然观看 2 段即可训练。授权轮数有余时，[缺项](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/partial.png)可用[下一轮补足](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/partial-recovered.png)。到最后一轮仍不足就报告缺项，结束清空。满足数量后可随时在[核对页](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/multi-last.png)点「确认并开始训练」。所有轮次一起训练一次。
4. 训练进程结束，CPU 校验完成，另有试灯许可才会出现[打开试灯预览](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/trained.png)。本人主动点开、看清双眼再确认。自由试约一分钟，可提前结束。留意轻闭、保持、松开、连续动作和正常眨眼，不要求固定次数。只显示两盏灯，不发送键盘、鼠标或手柄事件。
5. 另有模型留存和启用许可时，试灯结束、设备和定位退出后才出现[是否保留这版](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/ask-save.png)。先点「查看保存选项」，再点[确认保存并使用](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/confirm-save.png)才会写盘。决定放弃可以关闭或选「不保存，看结果」。[结果页](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/done.png)默认不交付，主动点「交给助手并关闭」才会在完整退出后返回初筛及试灯结束状态或缺项，无需截图。结果不进项目日志，可能出现在对话和工具记录中。
6. 后续另行获准后，可用[独立试灯](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/independent.png)直接加载当前模型，无需示范和训练。本人点开预览并确认才会试灯，结束不更新模型。[版本管理](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/versions.png)是独立入口，无摄像头。点旧版旁的「使用这版」并[再次确认](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/restore.png)可回退。删除某版须[单独确认](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/delete.png)。删除当前版后保持停用，不自动选择其他版本。

单次预览上限 60 秒。每轮首次取景连同示范上限 180 秒，选图与核对共享 240 秒。轮间、训练后待试灯、保存选择和保存确认各限 120 秒。前台失焦、最小化或心跳失效即停止当前活动，不能自动重启。未落盘的眼图和候选在取消时清空，已完成保存的版本不随窗口关闭而消失。

## 本人资料与版本

- **授权逐项说明。** 训练场说明轮数、Tail 2S 取景、本场双眼图和数字的内存使用、独显训练与 CPU 复核、另一次试灯取景。若希望留用，还要同意按下述方式保存模型和设为当前版。可以在同一次回复中逐项明确。持续模式、愿意多采、确认选图和既往体验均不提供当前授权。保留自动曝光，寻影大师预览开关由本人控制。
- 原 Library 实现将本人单帧模型保存在 `%LOCALAPPDATA%\Rightpad.EyeModels\models.rpe`，用于本机双眼试灯。保留到本人删除。每版包含独立编号、保存时间、通过 CPU 复核的图像模型、格式和校验信息。每次从本场示范重新训练，不从旧版继续学习。不会保存样本库、眼图、视频、音频、逐帧数字、数字对照、选图内容、分数或优化器，不上传。不同场次不会自动累积样本。
- [版本文件](../windows/Rightpad.Face.Library/Vault.cs)限制当前 Windows 用户访问。索引与各版模型分别用 [Windows DPAPI 当前用户范围](https://learn.microsoft.com/en-us/windows/win32/api/dpapi/nf-dpapi-cryptprotectdata)保护。不能防止同一账户下有权限的其他程序读取。更换 Windows 账户、重装系统或丢失用户密钥后可能无法解密。构造目录及加密用途与本人版本隔离。
- 版本绑定解剖左右、预处理、类别与运行策略。只收训练端已退出、经完整 GPU 与 CPU 分数和决定复核、试灯已结束且本人明确确认的模型。先写同目录加密临时文件，刷新、重读、核对目标图和 CPU 试运行，通过后一次替换。发生中断，未提交文件不可作为当前版，下一次获准修改时清理。最多保留 64 版，达到上限将拒绝新增，不主动淘汰。
- 单个模型损坏或不兼容时[停用](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/disabled.png)，索引完好可手动退回可用版。整个文件缺失、截断、索引损坏或用户密钥不可用时无法从该文件恢复。不另建明文或隐形备份。删除某个版本不改变其他版本学到的内容。此处的删除为文件系统层面的删除，无法抹去本机之外自行制作的副本。

## 实现与复核入口

[会话](../windows/Rightpad.Face.Library/FitRun.cs)和[轮间与保存确认](../windows/Rightpad.Face.Library/Rounds.cs)分开管理每轮采集、样本所有权、训练、试灯和确认。保留同帧校验、选图、分组、原网络、动作判定及 100 毫秒失效规则。单独工程通过编译链接保留[原预览和图像来源](../windows/Rightpad.Face.PersonalFit/FitFrames.cs)、[CPU 推理](../windows/Rightpad.Face.PersonalFit/PersonalModel.cs)及[双灯逻辑](../windows/Rightpad.Face.PersonalFit/Signals.cs)。已有首场及复测清单均未修改。项目沿用原内部命名空间以复用锁定源文件，程序集为 `Rightpad.Face.Library`。

- [样本分组](../windows/Rightpad.Face.Library/TrainingSet.cs)包含轮序号。每次新取景可从头编号，轮内拒绝重复输入。每类在各轮各留最后一整段，数量不足时优先保证训练组左右各至少 3 次、自然至少 1 段，同时每类都必须有留出。完成分组再估计训练参考、计算权重和增强。先冻结图像模型和数字对照，之后才发送检查图，检查答案不交给训练端。初筛统计所有留出单眼动作。分数、数字和初筛都不替本人决定留用哪一版。
- [独显训练入口](../tools/Rightpad.Face.Library/fit.py)扩展了管道允许的分组和数量，复用原来通过校验的 [CNN、数字对照、误选降权和导出](../tools/Rightpad.Face.PersonalFit/fit.py)。只在独立训练进程使用 RTX 4080 SUPER。C# [接收与验证](../windows/Rightpad.Face.Library/Trainer.cs)在训练子进程退出后运行 ONNX Runtime 1.32.0 CPU 单线程，复核类别、方向、策略、分数和动作决定。只有获准留存的场次才临时持有通过复核的 ONNX。字节在拒绝、失败、停止、保存或超时后清空。
- [启动程序](../windows/Rightpad.Face.Library/Host.cs)限制三种交互用途。独立试灯不启动训练，版本管理不取景。独立试灯使用已固定的 CPU 定位程序和图像分类器。每个交互场次用不同的 `YYYYMMDD-NNN` 编号、一次性标记和技术日志，已领取的场次不复用。一次只允许一个交互会话。测试目录不含取景适配器。真实程序的退出记录只允许技术启停和清理状态，不含个人结果。
- [启动脚本](../tools/Start-FaceLibrary.ps1)无交互参数或加 `-VerifyOnly` 仅验证，不会发现设备或领取场次。获本人明确授权后，执行者按所选范围使用 `-TrainOnce` 和 `-Rounds 1..3`。另有试灯授权才加 `-AllowLights`，另有长期保存并启用许可才加 `-AllowSave`，后者还需本人亲自点击确认。另两种独立入口为 `-LampOnce`、`-ManageOnce`，各需另有明确指令。真实启动前仍要核对本人当轮授权、交互桌面、程序和使用条件。在前台核实能完成操作。摄像头如已被占用，不代替本人操作寻影大师预览。
- [构造验证脚本](../tools/Test-FaceLibrary.ps1)按获准工程范围另取空任务目录。使用本机现有 SDK、隔离源、训练环境与 CPU 定位环境。套件 `Logic` 检查交互和判定，`Learn` 检查 CUDA、内存导出及 CPU，`Rounds` 检查多轮和重开，`Timed` 做短时绘制人脸联测。完整 `Prepare` 包含一分钟联测、重开后独立短试灯、适配器编译、[原包保护](../tools/Rightpad.Face.Library/Guard.ps1)与[证明核对](../windows/Rightpad.Face.Library/Receipt.cs)。未修改接收器、手机、Steam Input、相机设置或系统 Python。

## 构造验证

任务 `20261227-face-library-r4` 使用全部构造输入。以下结果只用于检查实现，未验证本人多轮训练效果、本人版保存和跨天试灯、摄像头实际帧率或游戏负载。

| 检查 | 结果 |
|---|---|
| [构建](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/build.log)和[基础回归](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/checks.log) | 0 警告、0 错误。289 项基础检查、14 个逻辑界面。故意注入释放失败，必须停止且不得训练。另验权限组合与单次领取 |
| [独显训练和 CPU](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/learn.log) | 7 组各 150 步，全部 12 个参数张量更新。各 96 对构造图重放无反向、无自然或眨眼误亮。分数最大差 3.573 × 10⁻⁷。抽查 1,230 条执行节点均为 CPU。两次主动取消训练均已回收 |
| [多轮示范](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/rounds.log) | 两轮测试中第一轮跳过两次右眼，第二轮补足，选入 206 对训练、100 对留出。完整三轮得到 312 对训练、150 对检查，其中左右各 12 次训练、各 3 次检查。同一事件没有跨组。验证重开相机的模拟源帧号归零、失焦、跨页旧点击、选择保存前没有文件、写入失败保留原版 |
| [新进程重开](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/reopen.log) | 两个不同的构造版本，重新启动后与保存前固定输入的判断分数分别一致。验证加密索引破损、尾部截断、额外数据、单版损坏、未提交临时文件、取消切换、回退确认、不能切到坏版、删除当前版不隐式回退及清空最后一版。未加载所查 CUDA 和 Torch 模块 |
| [整条计时联测](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/timed.log) | 程序绘制的 4K 人脸经真实 CPU 定位、裁切、13 段示范和选图，确认后训练，退出后 CPU 复核。60.006 秒自由试灯处理 2,179 对图，15 次动作各亮一次并释放，15 次普通眨眼无误亮，无错侧或保持中断。试灯输入帧龄 P95 为 46.802 毫秒，单独 CNN 推理 P95 为 0.267 毫秒。结束后按两步确认保存到构造目录 |
| [独立重开试灯](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/reload-lamps.log) | 在另一进程重新加载同版加密构造模型，未启动训练。真实 CPU 定位和推理走约 9 秒绘制人脸，2 次动作正常保持和释放，2 次眨眼无误亮。版本未变，随后由测试清空构造模型文件。此短测不等于游戏负载或跨天验收 |
| [外层进程](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/processes.jsonl)及[证明](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/proof.log) | 11 个外层步骤退出码 0，无超时。18 次工作进程启动与退出逐一匹配，无本次进程残留。独立取景适配器仅编译，测试目录内无该适配器。未选择或发现设备。47 张程序离屏界面，未打开桌面窗口 |
| [输入](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/inputs.json)、[检查件](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/check.json)、[构建产物](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/built.json)、[备包](C:/rightpad-artifacts/test-results/20261227-face-library-r4/evidence/ready.json) | 72、10、9、25 项逐一复核。3,206 项 CPU 定位环境、7,153 项训练库文件、旧八场标记与夜间 129 项原始输入复核。构造训练诊断文件为空，绘制定位工作目录有字体索引。没有本人场次工作目录或真实退出日志 |

计时联测中的动作开始时间按绘制源给定的时间表计算。帧龄从模拟源发布算起，推理时间不包含定位或真实取景。没有测本人端到端时延、游戏帧率或鼠标手感。

### 开发中发现的问题

- [r1 编译](C:/rightpad-artifacts/test-results/20261227-face-library-r1/evidence/build.log)的单次领取方法名与用途枚举冲突，改名后通过。
- [r2 构造两轮](C:/rightpad-artifacts/test-results/20261227-face-library-r2/evidence/rounds.log)在训练导出时管道中断。[构造诊断](C:/rightpad-artifacts/test-results/20261227-face-library-r2/scratch/generated-fit/fixture-errors.txt)确认新入口漏引用原训练步数，已改为从固定训练模块引用。未写出模型。[r3 多轮](C:/rightpad-artifacts/test-results/20261227-face-library-r3/evidence/rounds.log)和[重开](C:/rightpad-artifacts/test-results/20261227-face-library-r3/evidence/reopen.log)通过。r4 增验中断临时文件、删除当前版、用途参数和完整计时流程。

### 仅复核，无取景

在 `C:\rightpad` 用 PowerShell 7 运行以下命令，只验证构造证据、清单、模拟授权和进程顺序，不会领取真实机会、读取个人模型或发现设备。

```powershell
& .\tools\Start-FaceLibrary.ps1 -Task 20261227-face-library-r4 -VerifyOnly
```
