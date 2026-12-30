# 个人 TCN 模型保存、重载和回退

**2026-12-29 12:49 · 当前使用入口已更新。** 本人已在[可移植目录](T10_PERSONAL_DATA.md#轻闭方案当前版)确认另存并启用 TCN 轻闭方案 B，新进程核对和[同日重开真人试灯](T10_PERSONAL_MODEL_PLAN.md#轻闭方案-b-只读重开试灯)均已通过。下方原机加密库保留原选择，两个目录不会自动同步。

**本页记录原机加密版本库。** 2026-12-29 已将 r105 保存的当前 TCN 和独立旧 B [分别导出并在新进程重载](T10_PERSONAL_DATA.md#本人两套当前版已导出)。原库不变，后续选版不会跨目录同步。可移植目录的[只读试灯与示范留存入口](T10_PERSONAL_DATA.md#直接试灯与留存示范)已完成构造验证。第 9.1 步使用 Lesson 留存示范，第 9.8 步使用 OnsetLamps 只读加载已保存的轻闭方案 B。未在新电脑或新账户实测。

**2026-12-28 22:52 · 个人 TCN 首次确认保存，跨进程只读加载通过。** 训练场 `20261228-face-tcnlibrary-r105` 于 22:50:06 领取。本人已完成三轮示范，训练端正常退出后 CPU 核验、独立检查和自由试灯完成。本人在面板上主动确认另存并设为当前版，主动交回结果。[首场退出](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/release.log)记录两次取景、两次定位和训练进程均正常应答，无强停，面板 22:52:27 正常退出。

只读场 `20261228-face-tcnlibrary-r106` 于 22:52:29 领取。新进程已成功解密并按指定版本编号核对刚保存的同一版个人 TCN，双图加载和 16 帧 CPU 试运行通过，已进入只读准备页。[只读场退出](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r106/evidence/release.log)为 22:52:33，退出码 0。未启动这次预览或第二次真人试灯，没有只读场个人汇总。无法从退出记录判断关闭原因。复查两场 7 个进程均不在运行。r105、r106 已使用，不得重复领取。个人计数和体验只留在对话。后续若本人希望再次试灯，使用另行获准的新只读场次，无需再做三轮示范。

## 真人端接入和新场次

**2026-12-28 22:50 · 本人同意一次三轮示范、训练、自由试灯，主动确认另存后再重新加载验证。** 新的 [TcnLive 工程](../windows/Rightpad.Face.TcnLive/Rightpad.Face.TcnLive.csproj)编译链接 r6 的版本库、训练接收、只读试灯和确认窗口。训练端使用 TcnTrial r4 的筛选和双网络训练代码。未改识别、触发和恢复保护。旧 B 不参与本场。没有键盘、鼠标、手柄输出或日常接收器部署。

- [三轮示范](../windows/Rightpad.Face.TcnLive/LessonWindow.xaml.cs)沿用熟悉的[首页](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/01-welcome.png)和原来的提示顺序。本人打开预览、看清双眼后再确认开始，三轮各 8 段，前两轮用于训练，[第三轮](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/04-held.png)只做独立检查。[采集](../windows/Rightpad.Face.TcnLive/Source.cs)保留同帧定位、双眼对齐与位置约束。第一次采集和定位完全结束后才允许训练。[训练完成](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/06-ready.png)后先由本人点击开始预览，再确认进入试灯。停止、失焦、控制异常均不应代替保存确认。
- [程序入口](../windows/Rightpad.Face.TcnLive/Live.cs)和[启动脚本](../tools/Start-FaceTcnLive.ps1)只读核对小米控制健康和交互桌面。训练包与重载包使用各自的单次标记。确认另存后，待首个进程正常退出、相机和定位及训练进程应答释放，才传递本场已提交的版本编号给另一个只读进程。必须匹配同一版并通过 CPU 试运行才能进入只读窗口。只读包不带训练脚本，不能自动切换旧版，也不能自动开始取景。本人主动交回才在完整退出后返回汇总，技术记录不写个人结果、模型编号或眼图。
- [构造验证脚本](../tools/Test-FaceTcnLive.ps1)核对 46 项既有输入，示范分组仅调整编译别名，示范页面仅调整窗口类名，视频适配器与原版摘要相同。r101 的 UI 异常调度编译检查和 r103 的构造钩子缺项分别留有[首次记录](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r101/evidence/library.log)及[第二次记录](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r103/evidence/fixture.log)。更正后，r105 的[真人构建](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/library.log)和[构造构建](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/fixture.log)均为零警告、零错误。构造程序拒绝真人入口，使用绘制的 4K 人脸验证定位、对齐、预览和停止，另用 24 段构造动作完成[训练、试灯和确认保存](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/verify.log)。[另起进程](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/cold.log)核对相同版本及 40,320 个浮点输出，通过双侧试灯且文件未变。共 15 张构造页面，见[证据清单](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence.json)。[预检凭据](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r105/evidence/ready.json) SHA256 为 `5BCE457D259BBF7B2A4D0A914F85B346CE7601B018B1E4C1500E6BF5BF140B44`。预检不领取场次。

## 早先的独立构造阶段

**2026-12-28 · 独立工程和非个人构造验证。** [原 r4 真人体验](T10_TEMPORAL.md#首次完成个人训练和试灯)的内存模型已清除。r6 在 r105 之前完成，只在新任务中生成构造图和构造模型。未访问个人样本或已保存模型库，没有启动真人端、摄像头、定位或日常输入。旧 B 独立保留。下文描述新工程的行为。

## 本人操作

1. 以后在获准可选保存的场次，示范、训练、独立检查和自由试灯正常结束，取景来源退出后才出现[是否保留](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/01-offer.png)。点「查看保存选项」，核对后再点[确认保存并使用](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/02-confirm.png)。已有 TCN 时会列出[原当前版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/04-new-version.png)。成功后显示[新当前版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/03-saved.png)，以后可直接加载。每次另存一版，不覆盖旧版。
2. 「不保存，看结果」先清除本场新模型。未确认关闭、失焦、最小化、超时或失败均不会代替确认。确认页的「返回」回到选择页，仍可重新决定。仅内存训练和只读加载没有保存选项。仅在结果页主动点击「交给助手并关闭」后才提供汇总。保存、回传是两个独立决定。
3. 另一次获准的[只读试灯](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/06-loaded.png)直接加载当前 TCN。看清预览后再开始[自由试灯](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/07-light.png)，无需示范、训练或读取旧 B。加载不会更新模型。换光线、镜头角度或跨天表现需要以后固定同一版做真人观察。
4. [版本管理](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/08-versions.png)独立打开，不取景。点目标旁的「使用这版」，[再次确认](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/09-rollback.png)并通过 CPU 检查后才完成[切换或回退](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/10-rolled-back.png)。[删除](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/12-delete.png)也要另行确认，删除当前版后停用，不猜测想用哪一版。[分页](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/13-paging.png)每页四版，沿用原 64 版上限，满时拒绝新增，不自动淘汰。上述截图均由程序离屏绘制。

## 工程边界

- [独立项目](../windows/Rightpad.Face.TcnLibrary/Rightpad.Face.TcnLibrary.csproj)默认构建为 .NET 10 Windows 类库。直接编译链接原 [AutoFit 双灯界面](../windows/Rightpad.Face.AutoFit/FitWindow.xaml)、[版本窗口](../windows/Rightpad.Face.Library/VersionWindow.cs)、TCN 的预处理、时序计算、亮灯状态与试灯会话，以及 r4 的示范分组和留出检查。保留旧项目及其凭据。未引入旧 B 存取、设备、真实输出或接收器代码。
- [LocalSession](../windows/Rightpad.Face.TcnLibrary/LocalSession.cs) 提供可选保存训练、仅内存训练、当前版只读试灯和版本管理。每场只选一种。训练端按原三轮 24 段提供已经对齐的双眼对，时间为同一单调时钟的微秒。来源只在回调期间借出数据，退出前须停止投递、释放资源。由 [Teach](../windows/Rightpad.Face.TcnLibrary/Teach.cs) 经本地管道复用 r4 的 SEL3 训练端，训练进程退出后才用 CPU 复核训练帧及独立检查。训练样本随后清空。只读路径不启动训练，管理路径不接受图像源。
- [窗口](../windows/Rightpad.Face.TcnLibrary/FitWindow.xaml.cs)和[会话](../windows/Rightpad.Face.TcnLibrary/Trial.cs)复用双灯与左键按钮。预览和试灯各限 60 秒，准备、保存选择和确认各限 120 秒。检查页面、按下时的选择以及防连点间隔。实时心跳从开始预览起生效。只有正常完成本场试灯、结束数据源并释放推理历史后才开放选择。交回接口只返回本次左右起亮、帧数、中断数和检查项汇总，不交回眼图、分数或权重。
- [启动边界](../windows/Rightpad.Face.TcnLibrary/Host.cs)分离构造与个人用途。构造程序只在新建任务的 `candidate\check` 运行，存储根仅为同任务的 `scratch\generated-tcn`。不含个人目录分支。默认类库没有命令行入口。后续真人端仍须另有明确授权，使用新场次、单次用途标记和独立启动保护，接入来源并核对桌面、退出和主动交回。本轮未制作或领取真人包，禁止重开原 TcnTrial 单次包。

## 版本保护

- [双网络](../windows/Rightpad.Face.TcnLibrary/Network.cs)共同组成一版。联合校验覆盖长度、顺序和两个模型。加载核对模型家族、图像与时序角色、左右及裁图约定、形状、状态顺序、历史输入、运行策略和 ONNX Runtime 1.32.0 CPU，试跑 16 帧再清空历史。未改 r4 的触发门槛、恢复或防误触逻辑。
- [本机库](../windows/Rightpad.Face.TcnLibrary/Vault.cs)沿用单帧库的当前用户目录权限、DPAPI 分别保护目录索引和各版、同目录加密暂存及整体替换。现有个人库位于 `%LOCALAPPDATA%\Rightpad.EyeTcn\tcn.rpt`，独立路径、互斥、格式和加密用途，只存成对模型及版本、时间、当前选择和校验所需信息。没有图像、样本、逐帧记录或优化器。当前用户加密不能隔离同账户有相应权限的程序。账户密钥丢失后可能无法解密。
- 保存或回退时核对显示时的文件快照，暂存刷新后重新读取，核对每版密文和目标的 CPU 试运行，发布前再检查原文件及暂存文件。通过后一次替换。[写入失败](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/11-failed-save.png)保留原版。只读加载不会清理暂存或更新选择。[当前版损坏时停用](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/05-disabled.png)，索引仍可读时允许手动切换到可用版。整个文件缺失、截断或索引损坏无法靠此文件回退，没有额外保存的个人备份。

## 构造验证

[验证脚本](../tools/Test-FaceTcnLibrary.ps1)从开发入口创建新任务，利用本机已固定的离线依赖。最终任务 `20261228-face-tcnlibrary-r6` 的[类库](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/library.log)和[构造程序](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/fixture.log)均为 Release，零警告、零错误。构造程序拒绝真人入口。未用任何上一场的权重或数据。

| 检查 | 结果 |
|---|---|
| [第一版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/first.log)和[第二版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/second.log) | 程序绘制 24 段，使用 r4 的训练代码，分别覆盖精确筛选和按整段学习不触发的路径。两次构造训练分别核对 1,851 和 1,707 帧，最大绝对差约 0.00003815 和 0.00002670。两个训练进程都应答后正常退出，两版输出确有不同。 |
| [重新加载第一版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/reload-first.log)、[第二版](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/reload-second.log)、[回退](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/rollback.log)及[回退后重开](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/reload-rollback.log) | 每次在新进程用 8 段留出构造数据核对 1,152 帧。每帧含 28 个图像输出和 7 个时序输出。1,152 帧共 40,320 个浮点值，连同阶段、起亮、灯态逐帧计算摘要，与对应模型保存前逐位一致。另经 144 帧构造试灯。只读场次没有启动训练，库文件字节和最后写入时间未变。 |
| [取消与故障](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/faults.log) | 覆盖模式隔离、放弃、关闭、超时、失联、退出异常、过期确认、双图错配、左右或策略不兼容、索引及版本损坏、截断、残留暂存、发布前取消、暂存被改、Windows 实际锁定目标导致替换失败、手动恢复、删除与容量上限。写入失败后原文件字节一致。 |
| [故障后再次重开](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/final.log) | 故障模拟在隔离目录还原构造文件后另起进程，第一版再次匹配。测试不涉及个人目录或本人模型。 |

[技术证据清单](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence.json)共 31 项，含 13 张构造截图。[进程记录](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/processes.jsonl)的 12 个步骤均按预期退出，真人入口拒绝码为 64，其余为 0。复核 49 个输入、12 个构造包文件和 4 个[验证凭据](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r6/evidence/ready.json)条目。凭据 SHA256 为 `BC5496E277663A8F6820A9D1FD315F0507E575487459381BC7F9779E52176F27`，只用于本轮构造验证。

保留此前尝试。[r1](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r1/evidence/library.log)修正任务编号与子目录分离。[r2](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r2/evidence/first.log)隔离并列场景的模拟时间。[r3](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r3/evidence/faults.log)发现一种索引破坏未被拒绝，补全密文索引校验后 [r4](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r4/evidence/faults.log) 复测通过。[r5](C:/rightpad-artifacts/test-results/20261228-face-tcnlibrary-r5/evidence/final.log) 经类库调用入口通过，r6 又复核了预览开始前的等待和 Windows 拒绝替换。

以上 r6 的回退和故障注入使用构造资料。本人 r105 保存和 r106 重载见页首。跨天适应、游戏负载、跨机恢复和真实动作输出仍未验证。未改 F7、手机或 Steam Input，未接键、未部署。
