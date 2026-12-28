# M 模式第四轮 A-P5 · 隔离实现与等价验证

**2026-12-24 · A-P5 已完成。** 本阶段验证对照工具能否正确运行。尚未按 [A-P4 晋级规则](M_MODE_A_P4_PROTOCOL.md#晋级规则)比较手感收益，未定新参数。下一步为 [A-P6 按住专项](M_MODE_A_P4_PROTOCOL.md#a-p6-输入和时间口径)。P17 继续暂缓。

[交接首页](NEW_CHAT_HANDOFF.md) · [阶段与交付](M_MODE_A_P1_PLAN.md#阶段与交付) · [A-P3 原版归因](M_MODE_A_P3_ATTRIBUTION.md) · [A-P4 实现约定](M_MODE_A_P4_PROTOCOL.md#a-p5-隔离实现与等价验证) · [运行与证据](#运行与证据)

## 可继续使用的对照

| 重建等待 | 最大加速度 | 允许的研究用途 |
|---|---:|---|
| 12 ms | 160,000 | 原版 C-Z1 及同夹具等价对照，含原版完整抬指和滑行 |
| 8 ms | 160,000 | 只提前 C 的固定时间映射，按住诊断 |
| 12 ms | 240,000 | 只改变固定加速度上限，按住诊断 |
| 12 ms | 320,000 | 核对 A-P3 已有上界，允许重放归档中的完整 C 行为，仅作机制参照 |

统一 15/15、250 Hz、4 ms 步长、τ20、阻尼比 1、速度上限 15,000、位置和速度阈值 0.5／2、原版就近取整。四条路径均做按住检查。入口拒绝其他档位，专门核对 12 ms／200,000、8 ms／240,000、10 ms／160,000 未放行。A-P6 若触发预登记条件，需在后续独立范围加入相应组合并复查，不能修改 A-P5 证据。

## 隔离和计时

- [入口](../tools/Rightpad.MStudyAP5/Invoke-AP5.ps1)只在新任务中通过项目入口构建并运行指定测试入口。[测试目标](../tools/Rightpad.MStudyAP5/AP5.targets)仅为 Rightpad.Receiver.Tests 引入研究代码，复用 P14 环境。构建复制已部署的原生依赖到独立产物目录。运行使用模拟时钟、固定输入和内存提交，未启动日常接收器或实际 HID 输出。
- [预检](../tools/Rightpad.MStudyAP5/prepare.py)从已固定摘要的 A-P3 审计记录反查源码和 P15 合成证据，共核对 58 个来源。任务目录派生 [ResampledMotion](../windows/Rightpad.Receiver/Motion/ResampledMotion.cs) 副本。替换类和构造函数名、C 的重建等待选择及对应说明文字，单独保留替换清单和副本摘要。[时钟入口](../tools/Rightpad.MStudyAP5/StudyClock.cs)仅在初始化时设定等待，另提供只读映射和累计目标观测。原版文件、M8、正式设置和现有研究程序集源码不变。
- [回放](../tools/Rightpad.MStudyAP5/Replay5.cs)逐笔从 DOWN 建立独立坐标与整数账本。1 MHz 时钟，每 1 ms 检查唤醒。同刻先接纳已到达样本，按 C 自己的截止时刻执行 4 ms 动力学更新。8 ms 路径保持 C 的时基与调度规则，首个截止、映射和末点标记相对原版各提前 4 ms，未借用 M 的 1 ms 轨迹。
- 两个单因素路径都在抬指释放生效前停止，不执行滑行。UP 报告和末点仍进入目标与映射记录，因截断尚未提交的位移不算丢失，也不能记作已完成。正常 UP 收尾、前笔余量承接及点击重叠属于 A-P7。

## 通过的验证

| 范围 | 样本与结果 | 核对内容 |
|---|---|---|
| P15 原版抽核 | 前四组 hold、lift、brake、skew，共 16 条。1,644 个输入、17,312 个 1 ms 帧、3,268 次整数提交 | 原版 [P14 回放](../tools/Rightpad.MStudyP14/Replay14.cs)逐帧比对时刻、截止、运行与释放状态、T／X／P／I 和速度。研究副本也核对映射、整数事件及完成时刻 |
| A-P3 合成归档 | 原版与 320,000 上界共 4,098 对，2,980,740 次核心更新、1,171,962 次非零整数提交 | 读取原有 164 字节逐拍记录，校验时刻、状态、位置、速度、加速度、限幅、归位、量化、整数事件和结束。原版未触及加速度上限的 2,434 对逐拍完全相同 |
| 新按住用例 | 45 个合成用例 × 4 路 = 180 条。每条运行两次，逐拍记录和事件相同。单次共 40,113 次更新、9,189 次非零提交 | 每个用例的原版研究副本与原始 C 完整回放复核。两种只改上限的对照均保持重建与调度一致，原版未触及相应限制的 52 对全部相同 |
| 末点与截断 | 40 个保持用例 × 4 路，160 条均在释放前达到输入目标且速度为零。另 5 个释放边界用例 × 4 路，20 条按时间截断 | 后 20 条包括末点仅在 UP、迟到 UP、同刻 UP、亚毫秒 UP、直接抬指，单独核对截断，不计为已完成收尾 |
| 状态边界 | 5 种中断 × 4 路共 20 组。另验证 3 种未开放设置和 2 条新路径的完整释放请求被拒绝 | 重置、换发送会话、替代 DOWN、模拟提交失败、UP 待播放时重落。核对旧代次唤醒失效、无空中位移、新笔与独立输入一致。这里只验证原 C 与研究副本已有行为 |
| 独立复算 | 40,113 次更新及全部原始整数事件逐项通过，最大连续量绝对差 0，允许 10⁻⁷ | 使用 [Python 标准库复核](../tools/Rightpad.MStudyAP5/verify.py)，从原始合成浮点触点、到达、唤醒和档位重建，不调用 C# 的更新和取整函数 |

### 关键边界

- **因果重建。** 两条输入在 48 ms 到达之前相同，只改变尚未收到的后续坐标。四路在 48 ms 之前的重建、浮点和整数历史各自完全一致，到达后才分开。全部用例中有右端样本 3,803 拍、无右端 36,310 拍，后者包含长时间静止，不能当成网络丢包率。
- **时间异常。** 统计到 308 次迟到、12 次跳过的计划拍、12 个重复时间戳、4 个回退时间戳。计数包含四路和刻意构造的异常。检查同刻先接纳、相同映射点覆盖、回退后按到达重建、漏拍从原相位继续。并列验证 8／16 ms 批送与稀疏移动。
- **迟到 UP。** 抬指采样在 16 ms、报告在 51 ms 才到达。12／8 ms 等待的映射标记分别在 28／24 ms，但收到它之前已经在 48 ms 提交过移动。按住记录的截止是第一处同时满足已接收 UP 且已到映射标记的唤醒网格时刻。保留之前的事件，停止于第一次滑行更新之前。此例两路都在 51 ms 截断。
- **位移和截断。** 零位移不产生移动，匀速正负轴与斜向不回退。0.25 回调有反向整数事件，稀疏末段有竖向输出。另以一次大阶跃检验两轴合限，四路均触及加速度与速度限制，合速度上限处为（−12,000，9,000）计数/秒。保持后均完整提交（−2,400，1,800）计数。这是压力边界，不代表本人手速。
- **验证范围。** 独立脚本和 C# 使用同一份合成输入及相同的离散运动契约。相符只验证本批实现与记录。没有比较两条路径的快慢优劣，没有访问个人原始触摸档案或执行新路径的历史复核。未进行完整 Windows、Android、真实硬件、桌面或本人手感验收。

## 运行与证据

最终任务 [20261224-m-study-a-p5-r3](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence)。构建零警告、零错误。[预检与源文件摘要](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/preflight.json) · [构建日志](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/windows-build.log) · [测试日志](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/windows-tests.log) · [专项统计](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/ap5.json) · [原始按住记录](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/traces.jsonl.gz) · [独立复算和文件摘要](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r3/evidence/verified.json)。

- [r1 首次失败](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r1/evidence/windows-tests.log) 的原版和上界归档已通过，按住用例在迟到 UP 报 Unexpected release。原断言只比较标记时间，误把接收 UP 前已执行的拍判为越界。修正校验并加入 48 ms 已执行拍必须保留的回归条件，未改变接收器或研究路径的运动计算。
- [r2 复测](C:/rightpad-artifacts/test-results/20261224-m-study-a-p5-r2/evidence/verified.json) 的 44 个用例及独立复算通过。检查覆盖发现按住小样本未触发速度上限，补入二维合限阶跃，r3 从预检开始完整重跑。保留前两次记录。用现有工具重复核验请使用 r3。
- [合成用例](../tools/Rightpad.MStudyAP5/PhaseAP5.cs)、[归档读取](../tools/Rightpad.MStudyAP5/Archives5.cs)和[生命周期检查](../tools/Rightpad.MStudyAP5/Lifecycle5.cs)只在专项入口运行。traces.jsonl.gz 每行含 Label、Settled、path、missed、runs。每条路径保存 Clock、Map、Steps、Events、Marker、ExitUs、Completed、LastOutput 及异常计数。时间单位为微秒，Mask 低五位沿用 A-P3 的滑行、完成、归位、限加速度、限速度。Completed 为 false 表示按住截断。
- 在项目根使用 PowerShell、项目 SDK 10.0.404、Python 3.11 以上及本机固定的旧合成归档。示例仅复验 r3，不构建或覆盖已保存的结果。

```powershell
python -B -X utf8 .\tools\Rightpad.MStudyAP5\verify.py C:\rightpad-artifacts\test-results\20261224-m-study-a-p5-r3
```

完整复现使用 `Invoke-AP5.ps1 -Task` 和全新 `YYYYMMDD-m-study-a-p5-标识`，标识使用小写字母、数字或连字符。便携 SDK 用 `-SdkRoot` 指向对应目录。保留输入、证据和源码摘要。今后改实验时另建研究范围，避免改写已验证的夹具及基线。

## 下一步

[A-P6 输入](M_MODE_A_P4_PROTOCOL.md#a-p6-输入和时间口径)先比较两个单因素的按住表现。分别看 300／400 直线空间落后、600 上沿及折返制动、切角、5／10 Hz 平滑、0.25 单位回调、批送和异常边界。条件分支仅按[预先登记的触发条件](M_MODE_A_P4_PROTOCOL.md#首轮矩阵)执行。保留无方案晋级的可能。A-P6、A-P7、A-P8 均未开始。日常接收器、手机、手势保护和个人设置保持原样。
