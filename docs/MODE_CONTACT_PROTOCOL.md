# M 接触同步、原始采样与 RPMD

[协议速查](README.md#协议速查) · [固定区域与 type 10](MODE_FIXED_REGIONS.md) · [模式切换](INPUT_STATE_TRANSITIONS.md)

type 8 是早期兼容接触。扩展同步用 type 10 和 RPMD v2，原始 M 使用 type 12。攀爬在接收器内部有独立用途，发送给手机时仍使用原始 M 用途值 3。Windows 按当前用途和 FN 层分流，不能仅凭值 3 判定已按下鼠标左键。[编码](../windows/Rightpad.Receiver/ModeGestureProtocol.cs) · [分流](../windows/Rightpad.Receiver/ModeSession.FireAndAim.cs)

## 按住开火，滑动瞄准（2026-11-29 日常版）

RPMD v2 的用途值 3 选择此功能。Android 先通过既有 type10 Idle 同步实际 M 矩形、布局身份及配置版本。双方确认就绪后，只有原 M 矩形内的单指 DOWN 可以发起开火接触。收到旧版本回复或尚未完成同步时，此用途保持不可用。

Type12 走现有 Touch UDP 端口，采用小端序。前 34 字节如下。后接一个完整的原始 Touch v2 DOWN、MOVE 或 UP，沿用发送器全局序号、接触会话、原始纳秒时间戳和 View 坐标。MOVE 保留同一事件的历史样本及最后一个样本。

| 偏移 | 长度 | 内容 |
| --- | --- | --- |
| 0 | 1 | 版本 2 |
| 1 | 1 | 类型 12 |
| 2 | 8 | Mode generation |
| 10 | 4 | Mode 边沿序号。MOVE 使用所属 DOWN 的序号 |
| 14 | 4 | Mode 接触编号 |
| 18 | 8 | 配置版本 |
| 26 | 8 | 布局身份 |
| 34 | 可变 | 原始 Touch v2 帧 |

DOWN、MOVE、UP 首发按采样顺序排队。DOWN 和 UP 同时保留在 Mode 的有界确认队列，可沿用 RPMD ACK 重传。空闲或按住期间重复发送的最近边沿只维持同步和租约。接收器按同一接触的两条边沿设置、释放鼠标左键，并将新采样送入现有 Motion 路径一次。普通点击及双击拖动识别器只接收普通触控板输入。CANCEL 复用 type10，租约沿用 600 ms。任一边界取消后，旧接触的重传不能恢复开火。

## 早期版本与兼容

2026-10-29：固定三区域新用途使用独立 type10/96 字节 Mode v2 与 RPMD v2/56 字节，
不占用 v1 reserved。v1 和旧用途保留，新用途拒绝旧 type8 执行动作。完整字段、身份、
同步和过渡见 [MODE_FIXED_REGIONS.md](MODE_FIXED_REGIONS.md)。

2026-10-24：Mode 新增 Android 本地、接纳后的一次 PRESS 振动，复用 B 的
10 ms／255 策略。当前 [View](../android/app/src/main/java/com/rightpad/capture/TouchCaptureView.java) 在
`modeDown(down, finger)` 返回 `CONTROL` 或 `AIM` 后尝试振动。振动只表示手机接纳接触。
此反馈保留既有 type8/RPMD 字节、序号、接触代次、ACK、租约和重传。
RPMD 接收、重同步与维护不触发振动；正常 UP、CANCEL 和失败接纳也不触发。
反馈失败隔离且不补发，不以反馈结果控制接触发送。见
[Mode 契约](MODE_CONTROL.md) 与[交付证据](MODE_LOCAL_PRESS_DELIVERY_20261024.md)。

2026-10-23：单键绑定新增鼠标左键/右键/中键。**本协议没有变化**：Android 仍只上报
接触事实，不携带键、鼠标按钮或“保持开启”状态；字节、长度、序号、contact、租约、
代次、RPMD 与既有 worker/端口全部不变。鼠标键是纯 Receiver 本地解释：有效 DOWN
改变该会话的鼠标来源贡献，正常 UP/切换、租约与安全中断按原契约推进。普通 Touch 的
type9/RPTC 取消只清普通点击资格与触摸板自己的按钮贡献，**不会**清除有效的 Mode
切换保持；Mode 自己的 CANCEL/租约/presence/run 变化才清除它。一次代次失效仍然只
撤销本代次输出，旧代次消息不能重新按下新绑定。见
[MODE_CONTROL.md](MODE_CONTROL.md) 与
[MODE_MOUSE_BUTTONS_DELIVERY_20261023.md](MODE_MOUSE_BUTTONS_DELIVERY_20261023.md)。

2026-10-19：系统光标方向选择仍完全位于 Receiver，本协议字节和去重规则不变。
光标/显示环境故障关闭并切换代次，普通鼠标从新 DOWN 恢复；环境恢复后，新同步
代次的明确 Mode DOWN 可重试打开。真实设备按下/释放失败保留原输出错误门闩。

2026-10-21：槽位动作完成后菜单自动关闭，同样只发生在 Receiver 本地，不发送 CANCEL、
不轮换本次 Mode 代次，Android 不需要重新同步；下一次明确 Mode DOWN 可再次打开。
自动关闭清理本次菜单接触与旧点击资格，普通鼠标从下一次新 DOWN 恢复。正常 UP 仍然
只结束接触并确认，不会关闭菜单。

2026-10-18：接触字节、RPMD、序号、600 ms 租约、代次和既有 worker/端口均未改变。
Receiver 可将有效 DOWN 解释为快捷菜单开关，每次接触只切换一次；正常 UP 仅结束
接触并确认，不能关闭菜单。主动菜单进入/退出清理不发 CANCEL 或轮换自身 Mode
代次，避免开关循环。配置实际变化及安全中断仍轮换代次，并关闭菜单、撤销脉冲。
相同完整配置或无关 Save 不撤销或重开菜单。业务契约见 [MODE_SHORTCUT_MENU.md](MODE_SHORTCUT_MENU.md)。

当前格式：2026-10-17。绑定与保持状态只由 Windows Receiver 解释。Android 上报
Mode 接触事实，不携带键盘键、手柄键、按压行为或“切换开启”的业务状态。

复用 Android Sender worker/socket → UDP 50000，以及 Windows 既有 reverse worker
→ Android UDP 50002 listener。不新增应用传输端口、socket 或工作线程，不复用保留位。
Touch types1–4、GAMEPAD_STATE type5、RPCT/type6、legacy type7、RPLY/RPHF/RPST
保持各自格式及序号域。Mode 消息不能建立或续期 Touch presence，也不改变 Touch
序号或 Motion 的时间线。只有当前已 Connected 的 Sender run/source 才参与处理。

## Android → Windows：恰好 32 字节

所有多字节整数 little endian。

| Offset | Bytes | 字段 |
|---:|---:|---|
| 0 | 1 | Touch 协议版本 2 |
| 1 | 1 | packetType 8，MODE_CONTACT |
| 2 | 8 | senderRunId |
| 10 | 8 | generation，Receiver 发放的非零失效代次 |
| 18 | 4 | sequence，独立有序转换序号 |
| 22 | 4 | contact，独立接触编号 |
| 26 | 1 | phase：0 Idle、1 DOWN、2 正常 UP、3 CANCEL |
| 27 | 5 | reserved，全部为 0 |

Idle 要求 sequence=0、contact=0；非 Idle 要求 sequence 非零。字段、精确长度、phase
及 reserved 校验完成后才进入状态机。正常 DOWN/UP 还必须满足下面的运行语义。

## Windows → Android：RPMD，恰好 32 字节

| Offset | Bytes | 字段 |
|---:|---:|---|
| 0 | 4 | ASCII RPMD |
| 4 | 1 | version 1 |
| 5 | 1 | message 1，当前代次/确认快照 |
| 6 | 2 | reserved=0 |
| 8 | 8 | destinationSenderRunId |
| 16 | 8 | generation，非零 |
| 24 | 4 | acknowledgedSequence |
| 28 | 1 | ready：0 或 1；Receiver 是否已接收本代次 Idle |
| 29 | 3 | reserved=0 |

这不是触觉消息。HapticFeedbackListener 按独立 magic 分流；先校验精确格式，再在
UI 回调时重新核对当前 source 地址、Sender run 和 listener 身份，最后交给 Sender。
不调用任何触觉 API。

## 新代次与接触

1. Receiver 在 presence 或配置安全边界建立新 generation，序号/接触编号归零，释放。
   当前实现使用进程启动时 UTC ticks 为种子、进程内单调递增的 64 位计数；它不是
   密钥或认证 token。
2. Android 接受更大的 generation 后丢弃旧转换队列、旧接触和可发送状态，先发 Idle。
   较小的 generation 被忽略；同代次确认不得倒退或超过本地已创建的序号。
3. Receiver 接受正确 run/source/generation 的 Idle，置 ready 并回复；Android 看到
   ready 后才允许下一次新的 DOWN。同步前已经发生的接触不自动重放。
4. 首次 DOWN 为 sequence=1、contact=1；每次转换 sequence 加一，每次新 DOWN
   contact 加一。Receiver 只按 acknowledgedSequence+1 应用正常转换。
5. DOWN 要求当前未 touching，contact 恰好是前一次加一。UP 要求当前 touching 且
   contact 与本次相同。错误顺序不会先行解释，等待发送端重传缺失转换。

Receiver 只记录当前代次的最后确认转换、当前 contact、touching 和自身输出状态，
不积累每次接触的历史。完全相同的最后确认报文可续期 Mode lease，不再次输出。
更早的序号、同接触的新 DOWN 序号、错误 contact 不得重新切换。

Android 保留最多 32 个未确认转换，按头部顺序发送。收到确认后移除已确认前缀，
保留最后确认状态作为刷新状态。序号/接触编号接近 uint32 上限或队列满时，转为
CANCEL，等待新代次，不进行回绕重放。

## 重传、活性与失效

- 新事实立即唤醒既有 Sender。未确认队头固定每 20 ms 重试；队列为空时，每 100 ms
  刷新最后确认的 Idle、DOWN 或 UP。正常确认推进可立即调度下一个队头。
- 相同确认不强迫立即再次发送，避免 ACK/刷新忙循环。
- Receiver 在转换、Idle 和必要的乱序响应时发确认，并每 100 ms 提供当前快照。
  复用既有 reverse 有界队列；队列丢弃或网络丢失由后续周期快照和重传恢复。
- Mode lease 固定 600 ms，独立于 Touch presence 2000 ms 和 B/X gamepad lease
  300 ms。相同有效 DOWN 刷新允许静止长按；正常 UP 刷新允许切换保持持续存在。
- Receiver 的现有收包循环约每 10 ms 及每次收包检查 Mode deadline。600 ms 没有
  有效 Mode 活性则释放、清除保持并更换 generation。保留原有鼠标 MotionClock。
- Android 连续 600 ms 没有有效当前确认时停止承认新 DOWN，提交 CANCEL。
  恢复后仍等待新代次同步和新的明确接触。

无法保证任意长断网期间的每个短按都被执行：超时以安全释放、丢弃旧工作为准，
不在恢复后补做游戏动作。

CANCEL 是安全转换。Android 丢弃未确认普通队列，在前台优先发送并重试 CANCEL。
Receiver 在当前 run/source/generation 有效时允许其跨越普通转换序号间隙，直接
释放并更换 generation。因此丢失的旧 DOWN/UP 不阻挡取消，迟到的旧 DOWN 也不能
在取消或超时后复活。旧代次 CANCEL 同样不能取消新代次状态。

Android 暂停时停止接听确认。[发送线程](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java)
对当前路由最多尝试一次 Mode CANCEL，随后不再为 Mode 定时唤醒。若报文丢失，
接收器仍通过 600 ms 租约或在线状态变化释放。恢复到同一目标后，未完成的取消
恢复前台重试。旧代次的 Ready 不能重新允许按下，必须等新代次就绪并重新落指。
普通 [Touch 取消](TOUCH_CANCELLATION_PROTOCOL.md) 仍按自己的确认和重试规则处理。

关闭和切换目标时，发送线程仍会尽力向旧路由发出最终安全消息。目标切换创建新的
ModeContactStream 并更换 Sender run。Receiver Stop/Dispose 在本地直接释放。

## 绑定变更与输出确认

2026-10-24：用户已决定移除电脑声音反馈，当前程序没有该设施或配置。
本轮移除不改变 type8/RPMD、ModeBinding、接触代次及以下输入提交／失败处理。

Mode 配置不加入 RPCT，也不要求 Android 缓存绑定。Receiver 成功 Save 后，只有完整
ModeBinding 改变才释放旧输出并建立新 generation；相同配置及无关 Save 不触发状态变化。
这同时阻止旧绑定下的未确认接触按新绑定解释。具体保存与键盘/手柄归属见
[MODE_CONTROL.md](MODE_CONTROL.md)。

业务转换在后端处理后才正常推进确认。后端失败时释放/关闭故障输出、清除保持并保留
真实错误，用错误门闩和失效代次阻止旧工作复活。正常转换中的输出失败立即切换
generation；维护时延后释放的失败也关闭故障设备并阻止后续按下，租约随后使代次失效。
不把 ACK 当作游戏已处理输入的证明。RPMD ready 只表示
接触流同步完成，不是驱动健康或按键成功标志。界面使用本地 ModeSession 的实际
成功提交状态及错误，不依据网络请求或 ready 宣称按下成功。

## 兼容性

旧 Android 不发送 type8，新 Receiver 的 Mode 留在同步等待且无输出，原鼠标/B/X
照常工作。全新启动的新 Android 遇到旧 Receiver 时得不到 RPMD，不建立 Mode 接触流，
原鼠标/B/X 不依赖此功能。若 Android 已连接过新 Receiver，而只把 Windows 单端换回
旧版，旧代次刷新/CANCEL 可能被旧 Receiver 计为未知类型；它们不会解释成 Touch。
生产部署及本轮恢复包同时配套更新/恢复 Receiver、DLL 与 APK，未验证所有混搭版本。

跨 Receiver 进程的 generation 以主机 UTC ticks 排序。若主机时钟被显著回拨后再重启
Receiver，Android 可能保守拒绝较小的新代次并保持 Mode 无输出；此特殊时钟变更场景
没有做实测。本轮没有引入持久代次、时钟同步或认证系统。

## 验证

Windows ModeBindingTests 覆盖顺序、重复、失效代次、活性、保存、后端失败及合并；
Java ModeContactTests 覆盖队列、ACK、丢包重试、取消、边界和格式；真机测试复用实际
View/Sender 和当前正式矩形。结果与明确未覆盖项见
[MODE_CONTROL_DELIVERY_20261017.md](MODE_CONTROL_DELIVERY_20261017.md)。
