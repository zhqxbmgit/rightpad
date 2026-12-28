# T09-1　实时观测规则与隔离回归

2026-12-15 完成。验证对象是人工时钟下的 C# 会话，输入是虚构的帧信息和五项观测。没有摄像头、模型、工作进程、真实图片、按键派发或正式配置。T07 人工示例继续使用原来的 [ExampleSession](../windows/Rightpad.Face.Core/ExampleSession.cs) 和 [旧帧回归](../windows/Rightpad.Face.Validation.Tests/SessionTests.cs#L164)，不向它逐次提交真实采集进度。

## 后续如何使用

- [StreamSession](../windows/Rightpad.Face.Stream/StreamSession.cs) 由单一管理端顺序推进。新开新建实例，先 AdvanceTo，再处理已发生的停止、故障、暂停、清除和配置变更，最后才处理观测。NextDeadline 是管理端下次必须检查的期限。这里没有后台计时器。
- [时钟与消息](../windows/Rightpad.Face.Stream/Observations.cs) 使用会话内单调时间。StreamClock 只检查已知共同起点和频率的整数换算。每次取帧、开始、完成、收到、判定各有时刻。VIDEO 毫秒取整后相同则跳过，不补造时间。跨进程需要另验计数器、误差和来源。
- Ready 表示启动就绪。心跳不能代替新采集或有效推理。改参不延长故障期限。Stop 按运行实例生效，避免暂停后忽略同一个进程的退出。控制命令还需匹配采集版和判定代次。改变采集版才允许帧号重起。
- Capture 仅更新采集进度及最新等待位。StartLatest 一次只能取走一帧。Complete 校验当次派发对象并立即处理这份结果，不要求它等于最新采集。LastCapture、LastInference、LastApplied 分别表示最新采集、有效推理及可给判定层使用的观测。无脸可证明推理有进展，不能表示放松。Applied 也不能直接用于按键。
- 候选对象由界面在按下时保留，单击完成用原对象 Confirm。仅全图和框内均唯一、可靠且连续时跨帧保留。同一个跟踪号消失再出现也不能复用旧点击。确认前或同时取帧，后来才查出多人、遮挡或失去目标，撤销确认。确认后旁人经过，只有原目标仍可靠连续才保留。
- 目标有效期取观测年龄上限和连续性上限中较短者。达到期限即失效。明确的暂时遮挡不会刷新最后可靠时刻。逐项自然证据要求确认后新取帧、对应信号可用且达到释放线。超出动作样本间隔即不能沿用。HasFreshRest 只记录这段时间曾经见过放松，无法替代动作分类、竞争、保持和释放。
- 暂停、恢复、全部松开和改参会作废旧判定资格并丢弃等待帧。仍在处理的一帧结束前不会启动第二份工作。若清除或暂停保留了同一目标，只允许该次在途观测否定其连续性，禁止续期、授权、恢复自然证据或推进推理时钟。其他过期回调、旧运行和重复回调无法消费当前任务。
- 关联号、连续性和暂时遮挡由测试指定。真实场景还需由管理端根据观测核实，不得直接相信列表顺序。StreamRun、Candidate、Inference 只在本进程有意义。后续通信需绑定本次工作进程、会话、原始帧及命令回执，不可收到时补盖当前版本。T09-1 不授予相机、个人资料、真实输入或部署权限。

## 回归与证据

在仓库根目录使用 global.json 指定的 SDK 10.0.404。新入口 [TestFaceStream](../tools/Test-FaceStream.ps1) 使用独立任务、空包源和单节点构建。默认 PATH 只找到 SDK 8，本轮在构建和测试进程内使用 T07 已有便携 SDK。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-t09-1'
.\tools\Invoke-Development.ps1 -Action TestFaceStream -Task $task
```

| 轮次 | 回归 | 结果及修正 |
|---|---|---|
| [既有人工基线](C:/rightpad-artifacts/test-results/20261215-164822-952-face-t09-1-baseline/evidence/face-tests.log) | 220/220 | 单独用 BuildFaceValidation 和 TestFaceValidation 从本轮源码重建。[隐藏自检](C:/rightpad-artifacts/test-results/20261215-164822-952-face-t09-1-baseline/evidence/face-app-modules.json)退出码 0，观察到 125 个模块。没有替换原 r4 |
| [r1](C:/rightpad-artifacts/test-results/20261215-165211-533-face-t09-1-r1/evidence/stream-tests.log) | 38/41 | 连续性期限短于通用年龄时，收件后出现过期候选。另有测试重复完成时刻和记录比较所需依赖漏列 |
| [r2](C:/rightpad-artifacts/test-results/20261215-165258-526-face-t09-1-r2/evidence/stream-tests.log) | 45/45 | 判定时再次检查连续性期限，分开测试点击边界与重复完成，限定 System.Collections 仅允许 EqualityComparer<T>。补测断帧、采集超前及停止竞争 |
| [r3](C:/rightpad-artifacts/test-results/20261215-165345-579-face-t09-1-r3/evidence/stream-tests.log) | 46/49 | 新增用例复现确认期间迟到的多人或遮挡、等待帧中的多人、暂停或清除掩盖目标丢失 |
| [r4](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-tests.log) | 49/49 | 按取帧与点击时刻区分先后，跨清除时只保留对原目标的否决能力，全部通过 |

最终 [构建](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-build.log) 零警告、零错误。[依赖](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-dependencies.json) 为测试工程、观测库和既有 Core，复核 [8 个文件的 SHA-256](C:/rightpad-artifacts/test-results/20261215-165410-222-face-t09-1-r4/evidence/stream-files.json)。测试源码包括 [速度、时序和帧序](../windows/Rightpad.Face.Stream.Tests/Program.cs)、[确认和版本](../windows/Rightpad.Face.Stream.Tests/TargetTests.cs)、[健康和隔离](../windows/Rightpad.Face.Stream.Tests/HealthTests.cs)。

人工输入持续一秒，结束后处理完剩余工作。同一时刻先采集再结束上一次推理。表中为完成数／替换的等待帧数。

| 人工采集 | 每帧 15 ms | 每帧 25 ms | 每帧 40 ms |
|---|---|---|---|
| 30 FPS | 30／0 | 30／0 | 26／4 |
| 60 FPS | 60／0 | 41／19 | 26／34 |
| 120 FPS | 68／52 | 41／79 | 26／94 |

以上为规则验证，包含最后排空耗时。不能据此推算真实识别速度。各项时限均是测试条件。T09-2 如另获授权，先用替身验证本机通信、共同时间基准、异常失联和专属进程回收。真实动作与按键贡献衔接、个人可用性和设备负载均待后续验证。
