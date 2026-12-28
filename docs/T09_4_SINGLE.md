# T09-4 单人跟踪、五项动作与模拟释放

2026-12-15，Windows 隔离开发与自动验收。五步完成，停在 T09-5 之前。保留 [T07 本人体验边界](FACE_REVIEW_T01_T07.md)、[T09-1 时序](T09_1_STREAM.md)、[T09-2 进程管理](T09_2_MANAGER.md) 和 [T09-3 原版模型验证](T09_3_MODEL.md) 的历史证据。

## 本轮决定与范围

- 用户长期卧床、佩戴呼吸机口鼻面罩，摄像头固定朝向床头。旁人入镜极少，且届时游戏多已暂停。用户选择常规单人方案。后续真实识别按 `num_faces=1` 设计。开启后先等框内目标稳定，首次自动确认，不要求再点一次、做指定表情、录入身份或学习新的设置。失去已确认的目标后先撤销模拟贡献，新候选稳定后需重新确认，各动作还要等到新的自然状态。
- 单人结果只证明本次返回了一个目标。不能据此保证画面里只有一人，或确认这就是本人。首次锁错人、位置相近的替换及缓慢漂移都可能漏判。只保留当前连续性所需状态，不保存身份模板。此前要求全图和框内同时唯一的验证路径仍供旧用例复测，不再作为新路径的开启条件。T09-3 的最多两脸参数属于历史实验。
- 沿用官方原版、允许正常联网、优先独立运行和流畅性。官方统计可能联网。rightpad 不主动上传画面或轨迹。本轮只运行标准库替身，未调用模型、摄像头、麦克风、实际按键、虚拟设备、手机、正式接收器或 Steam。未调整系统和网络设置。没有实际预览或新的人体验收。
- 验收限定在虚构数字输入、状态机、进程通信和内存模拟。未将新流程装进 T07 界面，未替换原有候选或日常版。T09-3 原版模型的 12/12 只覆盖当时的合成无脸图，本轮未复跑。

## 五步实现与验收口径

### 1. 五项信号

[数值替身](../tools/Rightpad.Face.Worker/vectors.py)构造和 FaceLandmarkerResult 字段同形的稀疏测试对象，验证人脸与分类组配对、478 点布局和所用坐标。按名称取 eyeBlinkLeft、eyeBlinkRight、browInnerUp、browOuterUpLeft、browOuterUpRight、jawLeft、jawRight。用逆序分类验证顺序无关。重复项、非有限值、坏坐标和错误配对拒绝，缺少字段保留缺失状态，忽略无关字段。测试几何来自预设数值，不能据此推断真实遮挡或识别精度。

[信号换算](../windows/Rightpad.Face.Stream/SingleFace.cs)使用未镜像坐标，以本人左右为准。眼睛成对检查，另一只眼即使禁用仍参与分类。眉毛用三项较小值，外眉之差超过 40 个百分点则不可用。下巴须有可见性和相对双眼轴的有符号位移支持。两侧至多 15%、位移绝对值至多 0.02 个眼距为静止区。方向证据要求两侧相差至少 10 个百分点，位移超过 0.02 个眼距且方向一致。面罩遮挡、矛盾、换算后方向反转或相等、静止区被放大到区外均不提供对应下巴读数。下巴缺失仍允许可靠眼眉独立工作，已有贡献的丢失保护优先。

自然和舒适端点按动作分别使用。模型、算法、来源、分辨率、帧率、区域须匹配。缺失或无效端点回退到相应的 0 或 100，五项强度只换算一次。没有自动学习、额外滤波、冷却或延迟释放。上述判断常数和测试可见性均为工程假设，待本人实际观测验证，未写入个人资料。

### 2. 单人目标

[单人跟踪](../windows/Rightpad.Face.Stream/SingleTracking.cs)与[时序管理](../windows/Rightpad.Face.Stream/StreamSession.cs)通过独立入口接收结果。整图人数始终未知。使用双眼外角中点和间距，检查中点落在设置区域内。连续三次观测才产生稳定候选，默认相邻间隔及确认时最新候选年龄均不超过 100 毫秒。测试容差为中点移动不超过较小眼距的 45%，较小与较大眼距之比至少 0.75。坐标换算计入宽高比。

无脸、越界、位置或大小跳变、明确不确定以及目标过期均撤销原目标。重新确认使用按下时的候选对象，旧点击不可转交。确认前摄取的帧不能触发或充当自然证据，仍可否决连续性。只有明确标注的暂时遮挡允许短时保护，不续目标期限。未知状态不能擅自归为短暂遮挡。

### 3. 动作判定

[人工会话](../windows/Rightpad.Face.Core/ExampleSession.Safety.cs)和单人会话共用[动作判定](../windows/Rightpad.Face.Core/FaceEvaluator.cs)与[安全计时](../windows/Rightpad.Face.Core/FaceEvaluator.Safety.cs)。[对照测试](../windows/Rightpad.Face.Stream.Tests/ActionTests.cs)覆盖本人左眼、右眼、双眉、下巴左、下巴右乘以按住、切换和单击三种方式。逐项比较状态，同时核对按下和松开。默认触发 70%、释放 55%。保留双眼错峰眨眼保护、单眼伴随闭合、单项范围、全帧竞争、冲突后放松、延时末次达线与释放帧不转交等规则。眼睛观察时间和用户延时并行。

### 4. 模拟贡献和释放

[逐项贡献](../windows/Rightpad.Face.Stream/SingleActions.cs)为每次按下分配编号，松开引用原编号和原键，记录同键剩余贡献。最近 64 项变化仅用于内存检查，序号可识别覆盖，不充当输出队列。[模拟来源合并](../windows/Rightpad.Face.Core/SimulatedInputs.cs)保留小米、三星及其它动作仍持有的同键。单击从实际模拟按下开始计时，不等待下一帧或界面刷新。左右鼠标保护按各自首次连续占用计时。缺失宽限从首次相关观测取帧时开始，不能换部位续期。

暂停、全部释放、进入校准、有效改绑、超时和停止均能撤回贡献。结束校准仍暂停。旧帧不能在解除暂停后补按，跨清除的原任务只可否决仍保留的目标。无效编辑保留当前规则。重新开始使用新会话。[保护测试](../windows/Rightpad.Face.Stream.Tests/ReleaseTests.cs)包含同刻到期、故障优先、无帧、旧唤醒及重复绑定。

### 5. 独立进程联测

[管理端](../windows/Rightpad.Face.Manager/WorkerManager.cs)显式选择 StartVectors，使用 [v3 协议](../windows/Rightpad.Face.Manager/Protocol.cs)和能力值 4。继承本机管道、双向身份、独立作业和时钟检查。56 字节小端包头，只有 SingleResult 追加固定 96 字节，包含状态、可用性和质量位、三个定位值及八个数值。无图像、按键名或身份模板。v1 标准库无脸替身和 v2 原版模型测试保持独立。结果必须对应原会话、代次、帧号和取帧时刻。工作端没有按键决定权。

[进程用例](../windows/Rightpad.Face.Manager.Tests/VectorTests.cs)覆盖五项正例、眨眼、面罩、跳变重认、遮挡、暂停、校准、改绑、长按保护、冻结、重放、半包、错误字段、停滞、退出和重开。[管理端计时](../windows/Rightpad.Face.Manager/DeadlineWake.cs)用当前实例自己的高精度单次等待，失败可回退到普通定时器，另有周期健康检查。唤醒后按管理端时钟重查，不改全局计时精度。未强制模拟高精度接口不可用的情形。

## 最终结果与证据

四组按各自范围独立计数。全部构建为零警告、零错误。逐名核对原有 49 项时序、40 项进程和 220 项人工验证窗自动用例均保留。复算四份清单内文件的 SHA-256，均相符。

| 范围 | 结果与日志 | 构建和清单 |
|---|---|---|
| 人工时钟与数值观测 | [95/95](C:/rightpad-artifacts/test-results/20261215-180127-026-face-t09-4-stream-r2/evidence/stream-tests.log)，含原 49 项 | [构建](C:/rightpad-artifacts/test-results/20261215-180127-026-face-t09-4-stream-r2/evidence/stream-build.log) · [8 文件](C:/rightpad-artifacts/test-results/20261215-180127-026-face-t09-4-stream-r2/evidence/stream-files.json) |
| v3 虚构动作独立进程 | [23/23](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/vector-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/manager-build.log) · [依赖](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/manager-dependencies.json) · [22 文件](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/manager-files.json) |
| v1 管理端原有回归 | [40/40](C:/rightpad-artifacts/test-results/20261215-180207-436-face-t09-4-manager-r2/evidence/manager-tests.log) | [构建](C:/rightpad-artifacts/test-results/20261215-180207-436-face-t09-4-manager-r2/evidence/manager-build.log) · [21 文件](C:/rightpad-artifacts/test-results/20261215-180207-436-face-t09-4-manager-r2/evidence/manager-files.json) |
| 既有离屏 WPF 与共享 Core | [220/220](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-tests.log) · [隐藏自检退出 0，125 项模块](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-app-modules.json) | [构建](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-build.log) · [7 文件](C:/rightpad-artifacts/test-results/20261215-175130-019-face-t09-4-wpf/evidence/face-candidate.json) |

### 失败、修正和补测

1. [基线 49/49](C:/rightpad-artifacts/test-results/20261215-174838-039-face-t09-4-base/evidence/stream-tests.log) → [信号 54/54](C:/rightpad-artifacts/test-results/20261215-174935-384-face-t09-4-signals/evidence/stream-tests.log) → [目标 59/59](C:/rightpad-artifacts/test-results/20261215-175026-519-face-t09-4-track/evidence/stream-tests.log)。
2. [对照初轮 67/79](C:/rightpad-artifacts/test-results/20261215-175156-310-face-t09-4-actions/evidence/stream-tests.log)。跨文件静态测试数据依赖初始化顺序，导致部分虚构观测缺少有效位。改为按需构造。另发现 0.55 乘 100 后略大于释放线。对精确百分位做往返校验，保留相邻不同读数。[修复后 79/79](C:/rightpad-artifacts/test-results/20261215-175223-915-face-t09-4-actions-r2/evidence/stream-tests.log) · [释放与邻值 91/91](C:/rightpad-artifacts/test-results/20261215-175311-785-face-t09-4-release/evidence/stream-tests.log)。
3. [数值进程初轮 20/21](C:/rightpad-artifacts/test-results/20261215-175601-865-face-t09-4-v1/evidence/vector-tests.log)。重放用例与旧场景同名，在按下前就注入帧重放。两类脚本场景分开，改为按住后重放原结果，要求实际观察到撤销。加入长按超时、改绑与适配器异常检查。[复测 23/23](C:/rightpad-artifacts/test-results/20261215-175848-430-face-t09-4-v2/evidence/vector-tests.log)。目录末尾 v1 和 v2 是本轮试次名，两次均测试协议 v3。
4. 补测候选失效、迟到的第三次观测和单项范围。[94/94](C:/rightpad-artifacts/test-results/20261215-175945-407-face-t09-4-final/evidence/stream-tests.log) · [23/23](C:/rightpad-artifacts/test-results/20261215-180029-109-face-t09-4-vectors/evidence/vector-tests.log) · [40/40](C:/rightpad-artifacts/test-results/20261215-175956-191-face-t09-4-manager/evidence/manager-tests.log)。复查左右校准不对称可能改变下巴方向，增加方向一致性检查与静止区保护，最终结果见上表。
5. 工作端第七次结果后冻结，专门测无新帧单击到期。普通计时器初轮 1、25、200 毫秒单击分别晚处理 3.984、15.130、9.233 毫秒。换用局部计时器后，[最终轮](C:/rightpad-artifacts/test-results/20261215-180139-808-face-t09-4-vectors-r2/evidence/vector-tests.log#L22)分别晚 0.553、0.316、0.439 毫秒。记录的是管理端处理模拟松开相对计划到期的偏差，每种时长每轮一次。测试断言还要求冻结期间结果数不变、按时长计划、没有提前松开、迟到小于 100 毫秒及随后看门狗正确结束。没有验证高负载上限、真实输入延迟、模型性能或游戏手感。

## 复测与下一步

在项目根目录使用已有便携 SDK 10.0.404，仅对当前构建进程指定环境。产物分别写入独立任务目录。v3 联测由[隔离入口](../tools/Test-FaceManager.ps1)核对既有运行环境清单后复制九个 Python 运行文件及两个测试脚本，启动参数为 `-I -B -S`。没有模型文件或第三方识别包。经当轮授权复测时可依次使用以下入口。

```powershell
$env:DOTNET_ROOT = 'C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$env:PATH = "$env:DOTNET_ROOT;$env:PATH"
$ErrorActionPreference = 'Stop'
$id = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-4'
.\tools\Invoke-Development.ps1 -Action TestFaceStream -Task "$id-stream"
.\tools\Invoke-Development.ps1 -Action TestFaceVectors -Task "$id-vectors"
.\tools\Invoke-Development.ps1 -Action TestFaceManager -Task "$id-manager"
.\tools\Invoke-Development.ps1 -Action BuildFaceValidation -Task "$id-wpf"
.\tools\Invoke-Development.ps1 -Action TestFaceValidation -Task "$id-wpf"
```

T09-5 尚未开始。建议独立验证预览更新、关闭和恢复。预览繁忙、隐藏或暂停绘制时，判定、保护和停止仍要按时进行。旧画面不能确认新目标。真实摄像头另行授权后先只观察，重点核对本人方向、自然眨眼、伴随闭合、面罩遮挡、下巴动作和长时间舒适度。不要求摘面罩或大幅移动头部。真人模拟按键、负载体验、真实输出和部署继续分开验收。
