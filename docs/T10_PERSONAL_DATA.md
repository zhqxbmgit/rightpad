# 个人双眼资料的本机保存与换机恢复

**2026-12-29 · [一键备份与恢复](#原机导出和换机恢复)已放到根目录。** [轻闭方案 B 已启用并通过同日重开](#轻闭方案当前版)，原 TCN 和旧 B 保留。本人选择存放位置，程序自动复制和核对。GitHub 只存项目。原加密库保留。尚未在另一台电脑或新账户上实测。

[识别与学习方案](T10_PERSONAL_MODEL_PLAN.md) · [现有 TCN 库](T10_TCN_LIBRARY.md#版本保护) · [现有旧 B 库](T10_PERSONAL_LIBRARY.md#本人资料与版本) · [验证范围](VERIFICATION.md#个人双眼识别)

[管理与备份](#原机导出和换机恢复) · [实际导出记录](#本人两套当前版已导出) · [直接试灯与留存示范](#直接试灯与留存示范) · [构造验证](#第八阶段构造验证) · [工程入口与复核](#工程入口与复核)

## 现在能恢复什么

| 现有资料 | 已实现 | 限制 |
|---|---|---|
| 旧 B | `%LOCALAPPDATA%\Rightpad.EyeModels\models.rpe`，单帧 CNN，有独立版本管理 | 不能与 TCN 混用。保留原库 |
| 个人 TCN | `%LOCALAPPDATA%\Rightpad.EyeTcn\tcn.rpt`，r105 本人确认另存，r106 跨进程核对同一版 | 保存了成对的图像网络、时序网络和必要管理信息。未保存当场双眼序列、逐帧记录或训练优化器 |
| 更早的 TcnTrial r4 | 识别算法和训练工程保留 | 仅内存的个人权重和示范已清除，无法重载或补存 |

[旧 B](../windows/Rightpad.Face.Library/Vault.cs)和[TCN](../windows/Rightpad.Face.TcnLibrary/Vault.cs)现有库均使用 Windows DPAPI 当前用户保护。**原加密文件依赖原机原账户。** 复制这两个文件、复制源码或重新获取仓库，都不能保证换电脑或重装 Windows 后能打开个人模型。原账户密钥丢失后可能无法解密。切勿依据本方案提前清除原机或原库。

## 轻闭方案当前版

2026-12-29 12:04，[第 9.7 步](T10_PERSONAL_MODEL_PLAN.md#轻闭方案保存与启用)已完成本人确认、另存并启用。后续优先从 `C:\rightpad-personal\face` 读取当前 TCN。原 TCN 仍可单独加载，旧 B 属于独立模型系列。原机加密库仍指向原机旧选择，不会自动同步，不能通过重新导出覆盖现有目录。需要回退时双击根目录的 [个人资料迁移.exe](../个人资料迁移.exe)，在 TCN 版本列表中选择之前的版本并确认。新版继续保留。

初次导出后新增了示范、检查记录和新版，原 `backup-check.json` 未自动刷新。原机资料增加时可直接点「一键备份」。程序为核对过的副本生成新清单，原机的旧清单保持不变。「检查资料」比较的是打开目录内的清单，原机仍可能显示差异。

## 本人两套当前版已导出

**2026-12-29 00:37:46 · 原机，Windows 本地时间。** 本人确认导出当前旧 B 和当前 TCN 各一版，允许自动重载核对。原库全程以只读句柄保持选择不变，操作前后两份原库的内容摘要一致。使用新目录，目标已存在就拒绝覆盖。导出只含两套当前模型及清单，共 7 个文件。没有导出旧版历史、示范或个人评估。TCN 来源是 r105 当场确认保存、r106 重载的版本。两次个人训练都没有可供补学的历史眼图。

- [四进程核对记录](C:/rightpad-artifacts/test-results/20261229-face-portable-r10/evidence/ExportCurrent-20261228163746202.json)包含原库检查、新目录写入、原版对照及只读副本重载。均以 0 退出。逐版核对当前选择、元数据、载荷摘要及成对关系。对每套模型用同样的 36 帧固定构造输入，对比 CPU 分数、判定、灯态及触发顺序，结果相同。该验证不评价本人识别效果。
- [独立复查](C:/rightpad-artifacts/test-results/20261229-face-portable-r12/evidence/CheckCopy-20261228165600128.json)仅打开副本，访问原库数为 0。清单核对及两套 CPU 加载均通过。两次核对均在同一台电脑上完成。验证记录只含步骤、技术状态、进程与时间。
- 原机已将新目录访问限制为当前用户。导出副本不依赖旧账户的 DPAPI 密钥，任何能读到副本的人都可能读到模型。请本人妥善保管。副本与原库彼此独立，修改当前选择不会跨库同步。此次导出已经结束，不重复执行。

## 存放边界

- **项目仓库**只包含实现、格式说明、文档和非个人构造测试资料。任何真实个人模型、训练片段、特征、标签、个人评估、个人索引、导出包和备份均不进工作树、Git 历史、Git LFS、远程发行包或自动同步。仓库私密性不改变这项决定。
- **个人资料**使用仓库和开发产物目录之外的本地独立文件夹。原机现用 `C:\rightpad-personal\face`。管理面板可以用鼠标左键选择其他资料目录。选择本机固定磁盘上的非同步文件夹，避免放进任何同步工具管理的路径。内部引用使用相对路径，不绑定盘符、用户名、旧电脑或显卡型号。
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
  backup-check.json   原机导出或一键备份时为对应副本生成的清单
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

[现有裁图](../windows/Rightpad.Face.Binocular/EyeCrop.cs)为每眼 128 × 64，训练通道当前接收处理后的浮点数据。每场 `lesson.json` 固定 r4 的三轮 24 段顺序和提示窗口。每个有效段独立写 `clip-XX.gz`，逐帧存段内微秒时间和同帧本人左右眼。支持原有归一化浮点输入，也可接收裁切后、归一化前的灰度，保存浮点灰度和各眼原始双精度均值、缩放量。两种形式都做无损压缩，不能从已归一化的数据反推原灰度。新场次的留存入口使用归一化前的灰度，已在[第 9.1 步](#首次真人示范留存)实际使用。

每段 3.6 秒，含引导 600 毫秒、动作 2300 毫秒和休息 700 毫秒。有效段为 72 至 256 帧，时间严格递增，段首、段中和段尾均不得有 100 毫秒或更长空档。跳过、中断、质量不足、意图不明的段只记原因。训练场前 16 段与后 8 段独立检查分开，另可整场只用于开发对照或跨天独立检查。按场次与分组读取，完整校验后才交出帧序列。

### 个人评估

[评估接口](../windows/Rightpad.Face.Portable/Evaluation.cs)将已确认的 `review.json` 关联到指定模型版本和检查段。分开记录左右提示结果、意外动作、重复触发、保持中断、本人体验、是否认可及其适用条件。保存的反馈由本人决定。后续可依据可靠的检查结果建议改善项，避免重复要求本人回忆旧版本。自由操作计数不充当训练标签。本人保存资料不等于向助手交回结果，交回仍由本人主动点击。

## 原机导出和换机恢复

**双击项目根目录的 [个人资料迁移.exe](../个人资料迁移.exe)。** 两套原机加密库的[首次导出和核对](#本人两套当前版已导出)已经完成，不需要重复导出。备份和恢复前先关闭试灯和训练程序。

1. **原机点「一键备份」。** 选择本人保管的本地磁盘、移动硬盘或 U 盘上的存放目录，避开项目、开发产物、资料目录和云同步位置。每次新建一份 `rightpad-双眼备份-年月日-时分秒-毫秒`。等到显示「备份完成」再移走介质。原目录和以前的备份均保留。
2. **新机点「一键恢复」。** 准备好同一款单文件程序和 Windows x64 的 .NET 10 桌面运行时。即使本机没有资料，也可直接选备份文件夹。选上级目录时按文件夹名称中的日期时间取最新一份。选定后程序自动核对并恢复至 `C:\rightpad-personal\face`。旧版手工副本须有相符的清单。备份只含资料，程序随项目另行携带。
3. **已有本机资料时**，相同内容不重复替换。内容不同时，程序将原目录保留在同级的 `rightpad-恢复前-日期时间`。要退回完整的原资料，点「一键恢复」并选该目录。受损原件会单独保留并提示，避免重新记录为正常备份。资料发生冲突时不合并两个目录。

**使用范围。** 只使用本人保管的备份。备份包含两个模型系列的版本及当前选择、保留的示范和评估，不含 F7 设置。备份不绑定旧账户，能读取介质的人也可能读取其中的资料。试灯还需另行准备取景、定位、运行时和小米控制保护。新机手感可用就直接沿用模型，需要补充示范时再单独安排。恢复不会启动摄像头、训练、接键或部署。

## 验收与回退

- **2026-12-29 12:37 · 一键备份和恢复。** [实现](../windows/Rightpad.Face.Portable/Backup.cs)在目标磁盘先准备临时目录，复读模型、选择、片段、评估和清单，核对无误后才发布。来自本人选定目录的备份沿用存放位置的访问权限。恢复到本机时为新账户建立独立权限。清单不符、缺少关联、目录含无关文件或进行中的写入时会拒绝不安全的复制。最新备份损坏时不会擅自使用旧版。
- [r28 构造备份](C:/rightpad-artifacts/test-results/20261229-face-portable-r28/evidence/verify.log)与[独立进程恢复](C:/rightpad-artifacts/test-results/20261229-face-portable-r28/evidence/relocated.log)覆盖目录选择后的界面回调、旧清单、新机首次恢复、重复恢复、退回上一份、损坏原件保留、取消、复制中发生变化、最后一次重命名失败回退及损坏副本拒绝。见[新机页](C:/rightpad-artifacts/test-results/20261229-face-portable-r28/evidence/10-new-pc.png)和[恢复结果](C:/rightpad-artifacts/test-results/20261229-face-portable-r28/evidence/12-previous.png)。[r29 桌面构建](C:/rightpad-artifacts/test-results/20261229-face-portable-r29/evidence/viewer.json)已打包，核对了[根目录文件](C:/rightpad-artifacts/test-results/20261229-face-viewer-r4/evidence/installed.json)、[默认解包](C:/rightpad-artifacts/test-results/20261229-face-viewer-r4/evidence/payload.log)和[七个首页按钮](C:/rightpad-artifacts/test-results/20261229-face-viewer-r4/evidence/home.log)。使用的是本机不同目录和构造资料，未实际备份、恢复本人资料或用另一台电脑实测。

- **2026-12-29 根目录程序启动修复。** 初版的[带参数检查](C:/rightpad-artifacts/test-results/20261229-face-viewer-r1/evidence/check.log)在进入界面前退出，且使用了独立解包目录。实际从根目录双击时，文件继承的低完整性标签使默认临时目录[解包失败](C:/rightpad-artifacts/test-results/20261229-face-viewer-r2/evidence/default-error.log)（错误 5，退出码 `0x800080A0`）。正常交付文件后又复现空白窗口，初始内容为空时等不到 `ContentRendered`。[桌面入口](../windows/Rightpad.Face.Portable/Viewer.cs)已改为在 `Loaded` 时一次性打开首页或新机目录选择器。
- **交付与复核。** [构造迁移及回退](C:/rightpad-artifacts/test-results/20261229-face-portable-r24/evidence/relocated.log)与 [60 项故障检查](C:/rightpad-artifacts/test-results/20261229-face-portable-r24/evidence/faults.log)通过。用 .NET 10 SDK 的 `BundleAllContent` 打包 [r25 桌面程序清单](C:/rightpad-artifacts/test-results/20261229-face-portable-r25/evidence/viewer.json)的 8 个文件。本机先在同卷开发产物目录准备并校验副本，再将副本移动到根目录，保留原件，不修改目录权限。更新后从资源管理器无参数打开根目录程序，复核[文件摘要](C:/rightpad-artifacts/test-results/20261229-face-viewer-r3/evidence/installed.json)、[默认解包的 7 个依赖](C:/rightpad-artifacts/test-results/20261229-face-viewer-r3/evidence/payload.log)和[首页 5 个可见且启用的按钮](C:/rightpad-artifacts/test-results/20261229-face-viewer-r3/evidence/home.log)。本次仅打开首页，没有执行个人资料检查、更新清单或在新机实测。

- 新资料在同级临时位置写入，重读通过才发布。导出目标须是新目录，拒绝原地合并。两套当前版选择独立，切换再次核对目标及先前选择。取消、文件被占用、故障或版本变化时保留已发布内容。中断遗留的 `.pending` 不列为版本，整目录核对会提示异常。
- 清单使用 SHA-256 检查内容和引用，用来发现损坏、漏复制和选择变化。它无法证明文件来自可信来源。只打开本人保管的副本。`constructed-only` 和 `personal-local` 文档互不通用。
- 分开报告同机重开、移到其他路径、新账户或新电脑恢复，以及新机真人手感。未实际完成的条件保留待验证。原机导出成功也不代表本人已经完成备份。
- 候选通过校验后由本人确认启用。旧版可独立回退，失效时停用该版，不自动切换。已确认保留的个人资料由本人决定是否删除，不自动清理。移除示范不会自动消除历史模型已学习的内容或本人另存的副本。

## 直接试灯与留存示范

[独立入口](../windows/Rightpad.Face.Archive/Live.cs)每场只允许一种用途。试灯和示范都不接按键、不训练或切换模型。启动前核对单次包、当前交互桌面、Tail 2S 和小米控制状态，程序运行中持续监护。本人主动点击预览才打开取景，再次确认才开始。失焦、中止或控制异常会停止。没有主动交回时，技术记录里不写个人汇总。第八阶段只完成编译、构造验证和无设备预检。第九阶段分别使用 Lesson 留存示范和 OnsetLamps 重开已保存的轻闭方案 B。

## 首次真人示范留存

**2026-12-29 11:22 · 第 9.1 步完成。** `20261229-face-archive-r3` 于 11:20:28 领取 Lesson 用途。本人完成三轮示范，取景和定位退出后确认保存并主动交回。两项工作进程均正常应答，无强制停止，面板于 11:22:19 正常退出。[退出记录](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/release.log)仅记录技术状态。此次未训练或切换模型。示范留存完整性与动作识别效果分开判断，后续离线分析按授权执行。本机资料已增加，初次导出的备份清单未自动更新。

后续[第 9.2 至 9.5 步](T10_PERSONAL_MODEL_PLAN.md#轻闭离线比较)已在本机只读复用该场示范、原检查记录和当前 TCN。候选仅在进程内使用，未新增个人版本、示范或评估。此场第三轮已用于一次独立检查。

### 两种入口的操作

2026-12-29 12:47，[第 9.8 步](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯)已用只读试灯的专用入口重开轻闭方案 B。该入口限用默认本机目录的已保存方案 B，不打开旧版或历史示范。本人交回后[进程均正常退出](C:/rightpad-artifacts/test-results/20261229-face-archive-r4/evidence/release.log)。12:49 本人通过同日重开验收。原通用入口的选择其他目录功能独立保留。此次未验证跨天、其他目录或换机后的真人手感。

| 本人想做什么 | 程序行为 |
|---|---|
| 使用已有 TCN | [只读试灯](../windows/Rightpad.Face.Archive/ReadOnlyLamps.cs)从本地目录直接打开当前 TCN，使用 r4 的 CPU 识别、原动作保护和原双灯。可用左键选择迁移后的目录。模型缺失或损坏就停止，不查原加密库，不退回旧 B。无需历史示范。不会写入眼图、检查结果或新模型 |
| 为以后改善积累资料 | [三轮示范](../windows/Rightpad.Face.Archive/LessonArchive.cs)共 24 项，约 86 秒。仅在确认开始后暂存完整片段的双眼小图。取景和定位结束后先在内存中核对，再选择「仅保留示范」「示范和检查结果」或「不保存」。保存范围需再次点击确认。选择不保存、确认前关闭或等待超过 120 秒均会清空待存数据 |

- [示范管理](../windows/Rightpad.Face.Archive/CaptureScope.cs)使用原提示顺序、片段检查和时间戳。用[同帧裁图](../windows/Rightpad.Face.Archive/RawCrop.cs)留取归一化前的本人左右灰度。只有还原后与原处理结果逐值相同，才允许保留。拼接、失测和不完整片段不能混入有效示范。
- [第三轮独立检查](../windows/Rightpad.Face.Archive/Assessment.cs)仅重放有效的第三轮片段，按提示窗口内的触发顺序核对。观看、眨眼或提示外的触发单独统计。交替动作证据不足时标成不确定。保持提示下同侧多次启动仅作为可能中断的线索。没有本人评价时不推断手感或是否认可。检查不可用时仍可单独保存已核实的示范。
- 示范和检查分开写入。若示范已保存，后续检查结果写入失败只报告部分成功。关闭不删除已明确确认并写入的资料。主动点「交给助手并关闭」且相关进程正常释放后才交回本场汇总。示范只传保留段数及检查是否保存。试灯只传次数、帧数和中断数。均不传眼图、权重或逐帧结果。没有训练、后台学习或自动换版。

## 工程入口与复核

| 工程记录 | 结果和范围 |
|---|---|
| [Test-FacePortable](../tools/Test-FacePortable.ps1) · r16 | [回归](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/verify.log)覆盖独立模型、原 r4 流式输入对照、1,920 帧精确重放和 [60 项故障拒绝](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/faults.log)。[完整恢复](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/locked-restore.json)锁定 41 个原始构造文件，[只含当前版恢复](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/locked-pair.json)锁定 9 个，均由新进程独立重载副本 |
| [Build-FacePortable](../tools/Build-FacePortable.ps1) · r17 | [独立类库、命令行管理和桌面管理程序](C:/rightpad-artifacts/test-results/20261229-face-portable-r17/proof.json)编译通过。桌面入口[只打开本机目录](../windows/Rightpad.Face.Portable/Viewer.cs)。[管理首页](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/03-home.png)和[检查页](C:/rightpad-artifacts/test-results/20261229-face-portable-r16/evidence/04-verified.png)为构造示例。单次[原机导出工具](../tools/Invoke-FacePortable.ps1)使用先前的 r10。它的只读副本检查只适合初次导出的两版目录，日后有新资料时使用管理面板 |
| [Test-FaceArchive](../tools/Test-FaceArchive.ps1) · r19 | 测试构建不链接相机、定位或真人入口。[两种真人参数均被拒绝](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/processes.jsonl)。[离屏过程](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/verify.log)验证 60 种眼角几何变化、5 组无效输入、预览前关闭、亮灯中断、选择与返回、超时、单独保存和主动交回。构造灯态 80 帧与原版一致，左右各亮一次，目录不变 |
| [新进程复核](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/cold.log) · r19 | 人为损失一帧，整段排除，保留 15 段供学习和 8 段供独立检查。1,840 对构造灰度小图、时间和还原的模型输入逐值一致。仅第三轮 CPU 检查重算一致。没有代填本人反馈 |
| [Build-FaceArchive](../tools/Build-FaceArchive.ps1) · archive r3 | [独立入口](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/compile-Rightpad.Face.Archive.log)与[原 TcnLive](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/compile-Rightpad.Face.TcnLive.log)分别 Release 构建，零警告零错误。对照[四份共用源码](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/legacy-branches.json)，原分支与 r6、r105 记录逐字相同。视频适配器摘要不变。未启动原场次 |
| [Start-FaceArchive](../tools/Start-FaceArchive.ps1) · archive r3 | 默认仅做[无设备预检](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/preflight.log)。6 组合法和 10 组非法模拟回传、错误回执及不兼容用途检查通过。[候选清单](C:/rightpad-artifacts/test-results/20261229-face-archive-r3/evidence/ready.json)对应的单次包已于第 9.1 步领取并结束，不可复用。后续取景需要另行授权及新场次 |

[十张离屏构造图索引](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/proof.json)包括[示范范围](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/04-offer.png)、[保存确认](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/05-confirm.png)、[直接加载](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/07-loaded.png)、[左灯](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/08-left.png)、[右灯](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/09-right.png)及[主动交回](C:/rightpad-artifacts/test-results/20261229-face-portable-r19/evidence/10-finished.png)。以上均使用非个人数据。

保留中间失败记录。r7 的执行审查未通过，未启动。随后将构造源与个人源分为不同编译文件。r8 对测试自身的拒绝用标记产生匹配，调整后 r9 通过。后续 [r15 元组名称冲突](C:/rightpad-artifacts/test-results/20261229-face-portable-r15/evidence/compile-Check.log)和 [archive r2 目录变量重名](C:/rightpad-artifacts/test-results/20261229-face-archive-r2/evidence/compile-Rightpad.Face.Archive.log)均已修正并分别复测。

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
