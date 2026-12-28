# 个人双眼资料的本机保存与换机恢复

**2026-12-29 · 第八阶段独立工程已通过非个人构造验证。** GitHub 仅保存 rightpad 项目。个人资料留在电脑上，由本人自行备份、保管和转移。换电脑时应能分别恢复项目和个人资料。历史示范用于日后补学，日常识别只需一个可用模型。

[识别与学习方案](T10_PERSONAL_MODEL_PLAN.md) · [现有 TCN 库](T10_TCN_LIBRARY.md#版本保护) · [现有旧 B 库](T10_PERSONAL_LIBRARY.md#本人资料与版本) · [验证范围](VERIFICATION.md#个人双眼识别)

[第八阶段构造验证](#第八阶段构造验证) · [可移植类库](../windows/Rightpad.Face.Portable/Rightpad.Face.Portable.csproj) · [本机管理面板](../windows/Rightpad.Face.Portable/Management.cs) · [隔离验证脚本](../tools/Test-FacePortable.ps1)

## 现在能恢复什么

| 现有资料 | 已实现 | 限制 |
|---|---|---|
| 旧 B | `%LOCALAPPDATA%\Rightpad.EyeModels\models.rpe`，单帧 CNN，有独立版本管理 | 不能与 TCN 混用。保留原库 |
| 个人 TCN | `%LOCALAPPDATA%\Rightpad.EyeTcn\tcn.rpt`，r105 本人确认另存，r106 跨进程核对同一版 | 保存了成对的图像网络、时序网络和必要管理信息。未保存当场双眼序列、逐帧记录或训练优化器 |
| 更早的 TcnTrial r4 | 识别算法和训练工程保留 | 仅内存的个人权重和示范已清除，无法重载或补存 |

[旧 B](../windows/Rightpad.Face.Library/Vault.cs)和[TCN](../windows/Rightpad.Face.TcnLibrary/Vault.cs)现有库均使用 Windows DPAPI 当前用户保护。**跨进程重载只验证了原机原账户。** 复制这两个文件、复制源码或重新获取仓库，都不能保证换电脑或重装 Windows 后能打开个人模型。原账户密钥丢失后可能无法解密。切勿依据本方案提前清除原机或原库。

第八阶段实现了由原机导出独立副本、直接打开已复制目录和核对备份的组件。当前未把它接到真人场次或日常版，未访问、导出或备份本人资料。下列操作流程用于后续接入。在任何本人资料操作之前，须明确本次允许读取的库、版本与保存范围。

## 存放边界

- **项目仓库**只包含实现、格式说明、文档和非个人构造测试资料。任何真实个人模型、训练片段、特征、标签、个人评估、个人索引、导出包和备份均不进工作树、Git 历史、Git LFS、远程发行包或自动同步。仓库私密性不改变这项决定。
- **个人资料**使用仓库和开发产物目录之外的本地独立文件夹。建议位置为 `C:\rightpad-personal\face\`，仅作目录示例，尚未创建或迁移。管理组件提供左键选择目录的接口。选择本机固定磁盘上的非同步文件夹，避免放进任何同步工具管理的路径。内部引用使用相对路径，不绑定盘符、用户名、旧电脑或显卡型号。
- **构建与验证**继续使用[开发产物目录](DEVELOPMENT_ARTIFACTS.md)。正式个人目录和构造目录隔离，构造程序不探测本人模型和示范。普通构建、发布、项目备份、诊断和清理均不得包含或改动个人资料。通用工程证据只记技术步骤与结果，不写个人内容、模型编号或逐帧分数。
- **本人自行备份。** 资料面板可显示本机路径，核对文件与备份清单。无需账号、云服务、额外数据库或自动上传。项目副本不等于个人备份。本人可以只带模型，也可带完整资料以继续学习。

## 一个可复制的本地目录

[目录读写](../windows/Rightpad.Face.Portable/Storage.cs)采用下列结构。每个模型、场次和评估单独占一个固定格式编号的子目录。使用时只读取需要的部分。

```text
<本人选择的本地目录>\
  models\
    legacy-b\         旧 B 独立版本和当前选择
    tcn\              TCN 独立版本和当前选择
  samples\            每场一份经允许的双眼示范与独立检查材料
  evaluations\        按版本关联的个人比较结果及本人愿意保留的反馈
  backup-check.json   本人主动记录的可选备份清单，供复制后自动比对
```

### 模型

[版本和加载](../windows/Rightpad.Face.Portable/Models.cs)使用 `model.json` 和 `weights.rpm`。每版单独保存，使用可移植文件格式，恢复时无需原 Windows 账户密钥。导出副本不再受原机 DPAPI 保护，能读取该目录的人也可能读取其中的个人资料。旧 B 与 TCN 各有版本目录和当前选择，例如各自的 `current.json`。保留同一版 [TCN 的双网络](../windows/Rightpad.Face.TcnLibrary/Network.cs)，一起校验和加载，禁止拆分、跨版拼接或根据时间自动选最新文件。

每版记录模型家族、格式版本、版本时间、算法与预处理版本、本人左右方向、输入形状、阶段顺序、时序与保护约定、推理依赖和完整性校验。存在来源材料时记录场次、训练与检查的分组、改善目的及上一个认可版本。旧库导出沿用原编号和原记录时间，缺少来源时如实标注，不能从权重推断原画面、训练过程或本人意图。新模型接口只接收已完成训练端核验的完整 TCN 载荷，可关联已保留且有训练段的场次。保存与切换分开确认，缺少历史材料时仍可加载完好的模型。

### 学习材料

[示范接口](../windows/Rightpad.Face.Portable/Samples.cs)按场次独立保存本人允许留作学习的有效示范。优先保留成对的、按时间排列的双眼灰度裁图，支持未来使用新算法重算特征。无需保存全天录像、整张 4K 画面、音频或无关桌面内容。只存模型也应可以独立使用。

| 每场保留的内容 | 用途 |
|---|---|
| 同一帧的左右眼图、方向、段内相对时间、由此可算的帧间隔及中断原因 | 重放动作速度、保持、回睁及左右交替。不能丢掉顺序或跨断点拼接 |
| 提示类型、动作顺序、实际片段边界、有效性及标记来源 | 区分可靠意图、普通观看和眨眼，剔除不确定片段。不能将提示或预测直接当成每帧真值 |
| 场次、日期、必要环境与画质信息、裁切和归一化约定 | 多天联合训练、定位角度和照明差异。无需本人逐帧标注 |
| 训练、开发比较、未参与选型的独立检查分组 | 防止同一动作泄漏到两边，保留跨天检验依据 |

[现有裁图](../windows/Rightpad.Face.Binocular/EyeCrop.cs)为每眼 128 × 64，训练通道当前接收处理后的浮点数据。每场 `lesson.json` 固定 r4 的三轮 24 段顺序和提示窗口。每个有效段独立写 `clip-XX.gz`，逐帧存段内微秒时间和同帧本人左右眼。支持原有归一化浮点输入，也可接收裁切后、归一化前的灰度，保存浮点灰度和各眼原始双精度均值、缩放量。两种形式都做无损压缩，不能从已归一化的数据反推原灰度。当前真人端尚未接入留存。

每段 3.6 秒，含引导 600 毫秒、动作 2300 毫秒和休息 700 毫秒。有效段为 72 至 256 帧，时间严格递增，段首、段中和段尾均不得有 100 毫秒或更长空档。跳过、中断、质量不足、意图不明的段只记原因。训练场前 16 段与后 8 段独立检查分开，另可整场只用于开发对照或跨天独立检查。按场次与分组读取，完整校验后才交出帧序列。

### 个人评估

[评估接口](../windows/Rightpad.Face.Portable/Evaluation.cs)将已确认的 `review.json` 关联到指定模型版本和检查段。分开记录左右提示结果、意外动作、重复触发、保持中断、本人体验、是否认可及其适用条件。保存的反馈由本人决定。后续可依据可靠的检查结果建议改善项，避免重复要求本人回忆旧版本。自由操作计数不充当训练标签。本人保存资料不等于向助手交回结果，交回仍由本人主动点击。

## 原机导出和换机恢复

以下第 1 至 4 项涉及的底层读写、核对与复制恢复已用构造资料在同机不同路径验证。尚未完成真实原库导出、本人备份或异机试用。

1. **原机导出。** 获得具体授权后，在能正常读取旧库的原机原账户中，经[只读导出接口](../windows/Rightpad.Face.Portable/Transfer.cs)分别打开本人指定的旧 B、TCN 版本。管理面板的简化入口针对获准系列的当前版，接口也支持显式选取多版。通过现有校验后导出独立可移植副本。保留原文件、当前选择和两套回退能力。仅有权重的历史版也能导出使用。
2. **验证副本。** 写到本地独立暂存位置，关闭后重读，检查完整性、成对关系与版本。独立新进程用同一组固定输入比较原版和导出版的 CPU 输出与动作序列。失败或取消时保持原库和上一个可用副本不变。没有验证成功就不宣称可迁移。
3. **本人备份。** 在原机「检查与备份」中核对范围，确认资料齐全后点「准备备份」和「确认记录」。只写清单。写入结束后由本人复制所需目录。复制整个个人目录可连同示范、评估和版本历史一起带走。只带 `models` 目录可独立加载模型，未带走的示范无法用于联合训练。
4. **新机恢复。** 单独准备项目和 CPU 运行依赖，选择本人转移的资料目录。核对路径、清单、左右、版本、依赖和配对，再做无摄像头 CPU 试运行。完整复制可在「检查与备份」中自动对照 `backup-check.json`。资料变化或复制不全会提示差异。没有清单时只能检查找到的内容。不要在缺件的副本上重记清单来消除差异。不同盘符与账户待实测。缺少学习材料不应阻断完好的独立模型。当前版缺失、损坏或不兼容时保持关闭，列出可用版本供本人选择，不覆盖新机已有版本。
5. **重新使用。** 本人确认版本后，另按取景授权检查新机方向、机位和双眼清晰度，无输出试灯。原模型足够好用就继续用。仅在真实环境差异影响手感时补充必要示范。换机不强制重训，也不自动接键或部署。

## 验收与回退

- 新资料在同级临时位置写入，重读通过才发布。导出目标须是新目录，拒绝原地合并。两套当前版选择独立，切换再次核对目标及先前选择。取消、文件被占用、故障或版本变化时保留已发布内容。中断遗留的 `.pending` 不列为版本，整目录核对会提示异常。
- 清单使用 SHA-256 检查内容和引用，用来发现损坏、漏复制和选择变化。它无法证明文件来自可信来源。只打开本人保管的副本。`constructed-only` 和 `personal-local` 文档互不通用。
- 分开报告同机重开、移到其他路径、新账户或新电脑恢复，以及新机真人手感。未实际完成的条件保留待验证。原机导出成功也不代表本人已经完成备份。
- 候选通过校验后由本人确认启用。旧版可独立回退，失效时停用该版，不自动切换。已确认保留的个人资料由本人决定是否删除，不自动清理。移除示范不会自动消除历史模型已学习的内容或本人另存的副本。

## 第八阶段构造验证

**2026-12-29 00:09 · `20261229-face-portable-r6` 通过。** [四种构建与进程退出记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/processes.jsonl)对应独立类库、两个原格式构造写入程序和构造验证程序。全部 Release 构建零警告、零错误。正式分支只编译。三个构造入口均拒绝真人参数。使用本机离线 SDK、CPU 版 ONNX Runtime 1.32.0 和[六个程序生成的微型网络](../tools/Rightpad.Face.Portable/fixtures.py)。没有启动相机、定位器、训练器、游戏或输入。没有访问个人资料。

| 核对项 | 实际结果 |
|---|---|
| 8.1 本地目录 | 构造进程仅接受本次任务隔离路径。项目目录、开发目录用作个人存放位置、网络路径和越界路径的拒绝逻辑已作构造检查。正式入口另有限制，只编译，未选择真人目录 |
| 8.2 可移植模型 | [旧 B 写入器](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/write-OldB.log)和[TCN 写入器](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/write-OldTcn.log)分别链接未改动的原库代码，在专用构造范围内各生成两版。TCN 每版两个网络按整体校验 |
| 8.3 只读导出 | [导出](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/export.log)后在[新进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/verify.log)逐版核对来源、元数据、CPU 分数和动作。两份[构造源文件摘要](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/generated-originals.json)每步复查均未变 |
| 8.4 副本恢复 | [独占锁定](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/locked-restore.json)两份构造源库及首次导出目录中的 39 个文件。[另一进程](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/relocated.log)只依靠已复制的资料，在中文新路径及仅含模型的路径分别重放四版各 80 帧。选择与回退互不影响，整目录清单一致。漏复制整批示范可检出 |
| 8.5 双眼序列 | 对照 [4K 原裁切](../windows/Rightpad.Face.Binocular/EyeCrop.cs)和构造灰度渐变，使用双精度统计量恢复模型输入。两种编码共 24 段、1,920 帧，像素、时间及重建后的浮点输入逐值相同 |
| 8.6 时间和标签 | 重走原 [GuideClip](../windows/Rightpad.Face.Tcn/Guide.cs) 后，CPU 分数、阶段、灯态及触发一致。中断段只存原因。拒绝时间倒退、超时、残缺片段、错误提示及无效像素 |
| 8.7 独立检查 | 首场 16 段训练、8 段独立检查，另一构造日期再留 1 段独立检查。另测整场开发对照。禁止将检查段作为训练段读取，禁止将只有检查段的场次关联为训练来源。这些日期仅用于结构验证 |
| 8.8 评估和版本 | 单独确认保存一份构造评估，跨进程复核。另测关联前版与场次的候选保存、手动切换和回退，以及仅复制模型时的缺失关联提示 |
| 8.9 失败与回退 | [故障程序](../windows/Rightpad.Face.Portable/Faults.cs)中 [60 次预期拒绝](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/faults.log)通过，包括双网络错配、第二套源库被占用、损坏、权限拒绝、过期确认、取消与写入中断。另有导出和切换步骤的拒绝测试。[末次冷启动](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/final.log)复核两份完整目录与仅模型目录 |

[八张构造图和技术证据索引](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/proof.json)包含[导出](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/01-export.png)、[目录首页](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/03-home.png)、[自动核对](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/04-verified.png)、[版本管理](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/05-versions.png)和[准备备份](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/08-prepare.png)。均为 1040 × 700 离屏软件绘制，验证按钮尺寸和页面边界，未做真人点击或桌面切换。[构造程序](../windows/Rightpad.Face.Portable/Checks.cs)和[输入清单](C:/rightpad-artifacts/test-results/20261229-face-portable-r6/evidence/inputs.json)记录本次可复核范围。

此前保留 [r1 泛型编译错误](C:/rightpad-artifacts/test-results/20261229-face-portable-r1/evidence/compile-Library.log)、[r2 离屏命名空间错误](C:/rightpad-artifacts/test-results/20261229-face-portable-r2/evidence/compile-Check.log)、[r3 两个时序构造图相同，交换无效](C:/rightpad-artifacts/test-results/20261229-face-portable-r3/evidence/faults.log)。调整构造图并检查不同版本确有差异，[r4 首次完整通过](C:/rightpad-artifacts/test-results/20261229-face-portable-r4/evidence/final.log)。[r5 增加解析渐变图对照时逐值不一致](C:/rightpad-artifacts/test-results/20261229-face-portable-r5/evidence/export.log)。r6 按原版次序计算双线性采样，用解析灰度独立检查采样，再与原裁切输入做精确比较。原版 r4 识别和触发保护未改。
