# P3 第九部分 · 独立 4K 眼周跟踪

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [P3g 第四次观察](T10_PERSONAL_SAMPLE_P3G.md#本人观察)

本人选 A，限开发与离线构造验证。第四次个人观察在自然观看阶段因 NoReturn 停止。没有那场的逐帧资料，无法从日志还原漏检画面。本轮没有打开摄像头或麦克风、加载官方模型、读取个人资料、保存本人数字、训练、发键、部署或 Git 操作。未改变现有采集、恢复判断、日常输入或 Steam Input。

## 能力和限制

[跟踪器](../windows/Rightpad.Face.Natural/TailEyeTracker.cs)研究双眼已定位后，短时间只看原始像素能否继续估计位置。它需要同一帧的双眼中心和眼宽作为起点。本轮全部由构造器提供。不能在完全没有起点时找脸，也不能确认身份。跟踪失败会立即丢弃两侧结果和参照。重新开始需要新的有效起点。输出只包含对照状态、可选的位置估计和每侧支持数，没有闭眼分数、动作、按键或样本准入权限。

- 复用 [UhdSlots](../windows/Rightpad.Face.Natural/UhdSlots.cs) 当前持有的 3840×2160 BGRA 帧。核对读槽、采集序号、时钟和外部参照的同帧归属。保留原始画面中的左右关系，按双眼连线选取周围纹理。起点通过先前的 [TailPixels](../windows/Rightpad.Face.Natural/TailPixels.cs) 暗带测量及中心细节检查才可建立。帧不出读槽，模板仅在内存短时存在。
- 每侧在眼周八个区域寻找横竖方向都具备纹理的点，避开主要睑裂与瞳孔。在上次变换附近从粗到细搜索，与起始 13×13 灰度模板做零均值归一化互相关。拒绝低对比、低相关和相似程度接近的竞争位置。每次与固定起点模板比，不从估计结果更新模板。
- 枚举两只眼各一处匹配得到的平移、旋转与等比例缩放假设。按一致点最多的假设重拟合。每眼至少四处支持，眼睛两端都要有证据。核对整体形变、相邻位移和总漂移。再核对两眼暗带和中央细节，单侧证据不足则整对拒绝。
- 仅靠纹理得到位置记 Local。外部位置回来时先独立算出本帧位置再核对，中心误差不大于估计眼宽 8%，眼宽差不大于 10% 才记 Agrees。冲突时不输出坐标，清空参照。Agrees 只说明落在容差内。时钟倒退、同一帧被重复使用、相邻取帧超过 65 毫秒、帧龄达到 100 毫秒或起始参照已满 1500 毫秒均不能继续沿用。1500 毫秒是本轮独立对照的模板寿命，P3g 原 750 毫秒停止条件不变。
- 所有这些界限都是初版试验值。固定模板会受光照、面罩、皮肤纹理、眉毛活动、反光、实际机位和姿态变化影响。两个位置相符也不能排除共同偏差或遮挡。一侧跟踪失败可能使双侧都不可用。未证明真人片段可以保留或拼接。

## 隔离验证

[开发入口](../tools/Invoke-Development.ps1)指定 TestFacePersonalTracking 和全新任务。[验证脚本](../tools/Test-FacePersonalTail.ps1)先执行 P1、P2、P3a、P3b、P3c，通过后只启动 [--tracking-fixture](../windows/Rightpad.Face.PersonalTail/Program.cs)。[构造检查](../windows/Rightpad.Face.Natural/TailEyeTrackingChecks.cs)复用 [TailPixelTests.Paint](../windows/Rightpad.Face.Natural/TailPixelTests.cs) 绘制眼睑和反光，另在眼周生成连续纹理、亮度及噪声变化。没有新增真实取景入口。既有 P3b、P3c 仍输出构造界面截图，跟踪测试只写技术汇总。

[首轮 r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r1/evidence/tracking-pattern.log)发现中央被均匀深色区域挡住、眼周纹理仍在时，原暗带测量会把遮挡边界当作有效信号。新增沿眼轴中央九个位置检查局部明暗变化，至少四处有足够差异才允许继续。保留模拟完全闭眼时的细暗线。[r2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r2/evidence/tracking-pattern.log)通过。只证明能拒绝这类构造遮挡。

[最终 r3](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/tracking-pattern.log)加入故意带偏差的起点。四个项目构建均零警告、零错误，[151 项清单](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/tail-files.json)复核一致，candidate 目录为空。前序 [P1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/replay.log)、[P2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/reference.log)、[P3a](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/management.log)、[P3b](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/window-check.log)、[P3c](C:/rightpad-artifacts/test-results/20261226-face-personal-p3i-r3/evidence/personal-tail.log)均通过。未运行需模型或相机的后续链路。

| 构造内容 | 结果 |
|---|---|
| 左侧主闭、右侧跟眯，叠加双闭、视线、眉部变化及整体运动 | 双眼中心平均误差 0.217 像素，最大 0.558，眼宽最大误差 0.251 |
| 右侧主闭、左侧跟眯，另一组纹理和运动 | 平均 0.219 像素，最大 0.698，眼宽最大误差 0.293 |
| 固定头位，初始坐标经 1080p 至 4K 的实际投影故意偏离 | 左眼初始偏差 5.132 像素，两眼相对起点最大漂移 0.668，最后核对仍通过，左眼偏差仍为 5.132 |
| 15 项拒绝 | 整眼和中央遮挡、纹理替换、纹理过弱、重复纹理、两侧相对运动冲突、跳变、累积漂移、返回位置或尺度冲突、左右交换、错误序号、过时、帧间隔过长、模板过期，均拒绝且无新参照不能续用 |
| 读槽与清理 | 新画面发布时仍核对当前持有帧，拒绝外来缓冲区和重复读取，释放后不可继续调用 |

移动组起始眼宽 246、272 像素，倾斜 22°。每组每 25 毫秒取一帧。起点后 43 帧没有外部定位，历时 1.075 秒，第 44 帧才拿构造真值复核。每组误差统计覆盖 44 帧双眼各 44 个位置。若一直使用起点，平均位置误差为 26.440 像素。以上数值只描述构造画面的坐标误差，不能当作本人的跟踪精度、真实漏检恢复率或闭眼命中率。

**CPU 开销。** 在三个预先生成的 4K 数组上交替测量，预热 90 次后统计 600 次双眼计算，含两侧暗带与中心细节检查。平均墙钟 0.601 毫秒，中位数 0.580，P95 为 0.717，最大 1.031。进程 CPU 时间平均约 0.599 毫秒每对，计时循环当前线程托管分配 0 字节。另测清空和初始化 100 次平均 0.106 毫秒。未用 GPU。计时不含图案生成、帧发布和读槽核对、视频、模型或界面，不能作为整套系统延迟或真实机器持续负载。

## 下一步建议

如本人另选，可做约 30 秒的自然观看对照。由本人点击开启一次，同时计算官方定位和局部跟踪。部分短段只在起点给局部跟踪器参照，官方结果留作事后同帧比较。实际漏检和主动不给坐标的构造对照分开统计。即使本场没有真实漏检也能检查定位差异。只留技术汇总，拒绝时不补旧坐标、不保存逐帧数据、不标闭眼、不训练、不接键。P3i 当时未授权真人取景。后续另获本人同意，[P3j 自然观看对照](T10_PERSONAL_TRACKING_P3J.md)已完成。
