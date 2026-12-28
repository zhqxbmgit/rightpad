# M — 平滑轻刹 F2 推荐档移植

[实施计划](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md) · [F1 基准](M_LIGHT_BRAKE_F1_BASELINE.md) · [交接首页](NEW_CHAT_HANDOFF.md)

**2026-12-24，F2 离线验收通过。** 已把 16 ms 轻刹作为独立的 Windows 运动引擎路径编入 Release 候选。当前只从引擎的 `RequestProfile(MotionProfile.SmoothBrake)` 进入。旧模式入口、默认设置和日常运行程序均保持原样。未开放用户切换、未部署、未实测真实桌面或游戏。下一步 [F3 参数与双频率](M_LIGHT_BRAKE_IMPLEMENTATION_PLAN.md#f3-参数与双频率)。

## 引擎边界

- [独立动力学](../windows/Rightpad.Receiver/Motion/SmoothBrakeDynamics.cs) 固定使用 12 ms 重建链、4 ms 步长，Tau 16 ms，制动力度 1.25，阻尼比 1，最大加速度 160000，速度上限 15000，位置和速度停止阈值 0.5／2。保留二维限速、逐轴停点、递减收尾、原有整数舍入与自然余量。制动仅抵消原方向速度。系数 1.00 仍启用全部基础停点保护。
- [调度接入](../windows/Rightpad.Receiver/Motion/ResampledMotion.cs) 在重建后进入新路径。抬指只走完实际输入。原地再点不重启倒计时，真实位移可继续，静止允许保持。成功输出后才提交位移。取消、换发送会话或输出异常会清理相应状态。切档等待旧动作结束，跨模式不继承旧余量。
- 继续用 `MotionMode.M_R1` 作为现有本地运动入口容器。新增本地 [MotionProfile](../windows/Rightpad.Receiver/MotionProfileState.cs)，未放宽 Android type 7。引擎及跟踪能区分新 M，设置层的 `TouchMode` 映射、升级和页面选择留到 F4、F5。不要提前把旧设置当成新模式。没有带入临时程序的分组、浮窗、强制倍率或计时器。
- [03／01 核心](../windows/Rightpad.Receiver/Motion/LakeMotion.cs)、权重和旧 C-Z1 动力学未改动。新 M 的推荐档不读取 C-Z1 的高级参数和频率。双灵敏度沿用现有输入边界。

## 实测证据

[构建日志](C:/rightpad-artifacts/test-results/20261224-m-light-f2-a/evidence/windows-build.log) · [Windows 回归](C:/rightpad-artifacts/test-results/20261224-m-light-f2-a/evidence/windows-tests.log) · [历史原始回放](C:/rightpad-artifacts/test-results/20261224-m-light-f2-a/evidence/lake-replay.log) · [候选逐行对照](C:/rightpad-artifacts/test-results/20261224-m-f2-check-a/evidence/compare.log) · [来源哈希](C:/rightpad-artifacts/test-results/20261224-m-f2-check-a/evidence/sources.json) · [输出摘要](C:/rightpad-artifacts/test-results/20261224-m-f2-check-a/evidence/output-hashes.json)

候选 `20261224-m-light-f2-a`，Receiver DLL SHA-256 为 `6261AE3D23A22024D47485C61666FE8CF49FAA2E0D457674B467A578291F35D3`。核对测试目录、候选目录和比较工具实际加载的 DLL。构建 0 警告、0 错误。Windows 常规回归 **965/965**。新增 [4 项专项测试](../windows/Rightpad.Receiver.Tests/SmoothBrakeTests.cs)，原有双灵敏度用例通过枚举覆盖新路径。未另跑 F6 的游戏识别归档项目。

| 对照 | 场景数 | 逻辑步数 | 非零回调 | 比较结果 |
|---|---:|---:|---:|---|
| 03，10／15／30 | 405 | 303,693 | 108,818 | 与改造前日常版一致 |
| 01，10／15／30 | 405 | 303,693 | 108,697 | 与改造前日常版一致 |
| 新 M，10/10 | 133 | 84,090 | 27,144 | 与 r16 A 档一致 |
| 新 M，15/15 | 133 | 84,160 | 29,965 | 与 r15 A 档一致 |
| 合计 | 1,076 | 775,636 | 274,624 | 运动输出无差异 |

- 另对 03 和 01 运行原始 63 次接触、43,410 步回放，两档整数差异均为零。每一步小数余量也与封存结果一致。表内覆盖持续慢推、稳速、折返、停点、抬指、再落、故障与切换等指定输入。各组 71 个漏周期源于人为迟醒和长停顿用例。
- 新 M 两组各有 120 个手机输入场景与原测试程序集交叉核对。表中按两次送达方式和倍率分别计数，来自 99 笔实际手势。模拟输出回调时间、方向、位移、下笔首步、余量和结束状态均相符。
- **唯一剥离的诊断差异** 为临时选档在首次 DOWN 前写入的空 Reset。r16 每场景 1 条，共 133 条，r15 每场景 2 条，共 266 条。比较器严格核验旧记录的案例名、零时刻、零会话和全零内容。正式实现无试验选档。所有候选记录均参与比较，原版落指后的重置及零输出步均保留。
- 额外对照 r14 的 P 档。使用它原有的 20 ms、系数 1.00，以便单独检验保护机制。30 组双向二维急停、按住和抬指共 3,020 步，连续位置、整数输出和结束标志均一致。16 ms、系数 1.00 的轴向保护由专项测试另验。尚未证明任意参数组合或 500 Hz。
- 旧基准工具单独复跑，[原 20 份关键文件](C:/rightpad-artifacts/test-results/20261224-m-f2-check-a/evidence/f1-legacy-recheck.json)仍逐字节相同。日常接收器磁盘 DLL 与 F1 记录一致。

## 复核与后续

[候选检查入口](../tools/Rightpad.MBaseline/CheckCandidate.ps1) 使用封存输入、[候选对照程序](../tools/Rightpad.MBaseline/Candidate.cs)和内存输出，校验 F1 清单及 r14 身份。以下命令在仓库根目录使用项目 SDK 和 PowerShell 7，验证既有候选。再次修改产品后，先用开发入口生成新任务，再指定实际候选名。

```powershell
$check = 'm-f2-recheck-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
& .\tools\Rightpad.MBaseline\CheckCandidate.ps1 -Candidate '20261224-m-light-f2-a' -Task $check
```

F3 在独立参数快照和双频率适配后继续跑本对照，保持 250 Hz 推荐值输出不变。新 M 的 500 Hz 要独立验收。03 和 01 固定 250 Hz。设置迁移、实际选择、本人试用和日常部署按后续阶段分别处理。
