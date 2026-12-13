# 输入状态与释放

[文档目录](README.md) · [架构图](ARCHITECTURE.md) · [界面操作](RECEIVER_UI.md) · [验证选择](VERIFICATION.md)

排查时先找本次按下由谁处理，再看哪种动作会结束它，最后看合并后是否还有别的来源持有相同输出。本页记录预期行为。末尾列出源码审查发现的例外和未复测边界。

## 接触归属

小米落指时，[触摸采集](../android/app/src/main/java/com/rightpad/capture/TouchCaptureView.java)和[路由](../android/app/src/main/java/com/rightpad/capture/ScreenControlRouter.java)按设置键、电源键、屏幕控件（B、M）、切换左右手、普通触控板的顺序确定归属。三个工具按钮共用一个手势跟踪器。移动超过 8 dp 再移回，或中途取消，都不会激活按钮。

两次 M 接触可能复用同一指针编号。判断 MOVE 和 UP 时还要看事件携带的落指时间。上一次接触的事件不能改变当前 M 的区域选择或提前结束本次接触。普通 M 的明确取消和指针异常仍优先处理。

| 操作 | 何时确定动作 | 正常结束 |
|---|---|---|
| 小米普通触控板 | DOWN 确定归属，越过控件边缘也不换区。移动和点击分别判断 | UP 结束接触，点按可产生短脉冲，拖动结束。Motion 按所选模式收尾 |
| 小米 B | DOWN 读取手势参数，接收器在首次非中立按钮动作确定层。长按转滑动沿用该层 | 点按受最短保持约束，长按及滑动松手回中。明确安全释放可提前结束保持 |
| M 单键 | 按下时按当前层和绑定处理。按住生效、按下切换分别管理 | 普通按住松开后到达最短保持时间即释放。切换按住再次触发释放 |
| M 固定三区域 | 保存本次接触的手势绑定快照，移动只预选 | 正常 UP 提交最终有效区域。取消不执行槽位。仅修改手势绑定时在途接触仍用旧快照 |
| M 开火跟瞄 | 从 M 内落指，普通层按住鼠标左键，原始样本进入 Motion | UP 结束开火。跨出 M 可继续移动，不送普通点按识别器 |
| 三星面键或自定义普通键 | 第一次 DOWN 立即操作，按住维持。第二次符合双击时消耗整个第二触 | 按原来持有的键释放。切换成模式开关的边界见文末 |
| 三星自定义模式开关 | 短单击待双击间隔结束才切换，双击执行双击用途 | 超过短按时限的接触在松开时切换。取消不能触发延迟单击 |
| 三星 MOVE | 按下记录原点、选向来源和输出方式，右手移动选向 | 确认 UP 再采样一次并锁住最后选中方向。全程未选出方向则停车 |

[普通手势](GESTURE_ENGINE.md) · [B 与 FN](SCREEN_CONTROLS.md) · [M 用途](MODE_CONTROL.md) · [固定区域](MODE_FIXED_REGIONS.md) · [三星接触](GAMEPAD_PROTOCOL.md)

## 双手和模式切换

| 场景 | 保留什么 | 改变或结束什么 |
|---|---|---|
| 三星双击切 FN | 普通触控板和当前 B 动作的层 | 下一次 M 为 LB，B 为 RB，上滑／下滑为方向键上／下。进入 FN 时释放普通层已锁定的 M 单键。任一手机断连或重启回普通层 |
| 左 Ring 打开 | 小米移动仍可选向。选向来源独立于 MOVE | 三星新按下确认，松开释放所选普通键。小米触控板新点按会关闭左 Ring 并发一次普通左键，不执行高亮槽 |
| 右 Ring 打开 | 小米移动继续经过原 Motion 和鼠标输出 | 触控板点按供菜单确认，不能泄漏普通点击或双击拖动。再次按 M 可关闭。两边菜单先打开的一方占用 |
| 切入驾驶 | 三星可继续承担油门等动作。Xbox 转向只接管左摇杆横轴 | 清理旧普通触摸，等待有效接触报告和新落指。松开回直行，退出后新接触恢复鼠标。报告过期退出驾驶。改动驾驶设置时先结束旧驾驶，重新进入后使用新输出和参数 |
| 切入[攀爬层](RECEIVER_UI.md#攀爬层) | 保留已保存的用途、普通触控板和原拖动。三星独立跳跃，M 抬起仅结束左移 | 停止 MOVE、FN 和驾驶。B 负责右、前、后。M 上滑结束攀爬并释放输出。已提交的 B 动作须先收到中立包，尚在手机判定的 B 以首次提交时的层为准 |
| 仅改 MOVE 选向方式 | 当前按住用原选向来源 | 下次按住使用新来源。改输出模式或切离 MOVE 会清旧贡献 |
| 保存普通设置 | 手机矩形、无关的已保存设置 | 写盘成功再发布。改变用途可能需要取消旧动作，不能将已按住的键直接改绑 |
| 远程布局试用 | 草稿和正式布局分开。试用请求保留原接触，恢复布局时不重新命中 B 或普通鼠标 | 等实际空闲，最长等 10 秒。实际发布后计 60 秒，明确保留才写盘。M 几何改变仍按原安全规则取消 |

**MOVE 的两个细节。** 选向半径为 2，系统光标方式按屏幕物理像素，相对位移方式按已提交的鼠标计数。游戏固定系统光标时，后者仍可选向。已选方向后回到中心，按住期间回中，松手仍锁最后选中过的方向。停车要等右手停稳后原地点一下三星。

面键和普通自定义键在第二次按下时执行双击用途。MOVE 要等第二次松手，确认两次都未选向。每次短按最多 300 ms，两次之间按第一次 UP 到第二次 DOWN 计算，间隔设置独立于小米双击拖动。

**重置 M 接触时**，[重置策略](../windows/Rightpad.Receiver/ModeSession.Reset.cs)会终止当前 M 动作并轮换同步代次。普通触摸接管原始 M、左 Ring 打断跟瞄或攀爬时，可以保留当前驾驶或攀爬模式。保留模式仍需新的有效接触才能继续动作。切换攀爬时，由切换逻辑决定切换后的模式。明确的 M 取消会结束驾驶和攀爬。

## 共享输出

| 输出 | 合并原则 | 如何判断是否已释放 |
|---|---|---|
| 鼠标按钮 | [MouseButtonMerge](../windows/Rightpad.Receiver/MouseButtonMerge.cs) 按来源持有 | 本来源撤回后，最后一个持有者结束才抬起 |
| 键盘 | [KeyboardOwner](../windows/Rightpad.Receiver/ModeSession.Keyboard.cs) 区分右手、左手键、MOVE、驾驶 | 例如 MOVE 和自定义输出共用 W，要分别核对来源和键盘设备代次 |
| Xbox 数字按钮与扳机 | 按钮按位并，左右扳机分别取最大值 | 一个来源中立不清除其他来源 |
| Xbox 摇杆 | 每根摇杆单独取优先级最高的非零完整向量。低到高依次为右手屏幕状态、左手面键或 MOVE、左手绑定、Mode。驾驶横轴最后单独覆盖 | 高优先级贡献归零时，仍在保持的向量重新生效 |

例如三星 MOVE 锁向左，普通层小米 M 绑定「左摇杆向上，按住生效」。按住 M 输出正上，松开 M 后重新向左。驾驶回正时，横轴为 0，仍由驾驶控制。退出驾驶时才交还横轴，恢复其他来源当前合并的方向。[合并规则](../windows/Rightpad.Receiver/GamepadStateMerger.cs) · [组合用例](../windows/Rightpad.Receiver.Tests/GamepadStateMergerTests.cs)

## 静止、丢包与断连

| 信号 | 时间或触发条件 | 预期处理 |
|---|---|---|
| 普通 Touch 暂时无新样本 | 默认 2 秒 | 记录输入静默。合法静止按住仍可继续 |
| 右手在线状态失效 | 心跳间隔 500 ms，存在超时 2 秒 | 清理右手普通输入、相关 Mode 和右手屏幕贡献。另查左手自身状态 |
| 普通触摸明确取消 | type 9 对应指定 run、session、原 DOWN 和取消序号 | 阻挡旧接触，释放拖动并清双击资格。RPTC 单独确认，旧取消不得误释放新接触 |
| 右手手柄保持失效 | 300 ms 租约 | 撤回右手屏幕贡献。手柄序号与 Touch 分开 |
| Mode 失去刷新 | 600 ms 租约 | 重置同步和相关动作，陈旧代次不能重按 |
| 三星保持或在线状态失效 | 按住时 300 ms，空闲在线 2 秒 | 丢失保持时取消该接触。确认 UP 后的 Idle 可维持锁向，失联或路由退休清除左手贡献 |

时间是逻辑阈值，实际处理受调度影响。区分 UP、明确取消和无数据。详见 [Touch 取消](TOUCH_CANCELLATION_PROTOCOL.md)、[Mode 接触](MODE_CONTACT_PROTOCOL.md)、[左手与手柄](GAMEPAD_PROTOCOL.md)。

## 待验证边界

2026-12-12 审查记录。用户反馈前五项日常基本遇不到。七项修复已随[三端日常版](NEW_CHAT_HANDOFF.md#工程与资料入口)交付，表中保留原排列和各自的验证范围。[全局复查](CLEANUP_REVIEW.md)记录了尚未覆盖的情况。

| 情形 | 观察点 |
|---|---|
| 正在拖动时切换攀爬 | 2026-12-12 候选已移除切换本身对普通接触的拦截。[ClimbDuringDrag](../windows/Rightpad.Receiver.Tests/ModeFireAndAimTests.cs) 验证从三星自定义键进入时拖动持续到原 UP，并只释放一次 |
| 三星按住普通键时保存成模式开关 | 2026-12-12 候选已修复。[LeftButtonUp](../windows/Rightpad.Receiver/ModeSession.LeftRing.cs) 优先释放原接触持有的键。[RebindToSwitch](../windows/Rightpad.Receiver.Tests/LeftRingTests.cs) 覆盖键盘、鼠标侧键和手柄改绑为驾驶或攀爬，检查松手、租约到期、发送端退出和停止时的释放 |
| 按住时收到布局试用、重复或过期请求 | 2026-12-12 已修复提前停止采集。[桥接主机测试](../android/tests/fixtures/layout/RemoteLayoutBridgeTests.java)通过，待[真机验证](../android/app/src/androidTest/java/com/rightpad/capture/RemoteLayoutSmoke.java) |
| 本地布局控件覆盖整屏 | 2026-12-12 已修复。[本地编辑器](../android/app/src/main/java/com/rightpad/capture/ScreenControlLayoutEditor.java)和[远程事务](../android/app/src/main/java/com/rightpad/capture/RemoteLayoutSession.java)共用覆盖检查。主机验证拒绝时保留草稿和文件，未回写旧布局 |
| 普通 UP 入队后立即暂停或首次发送失败 | 2026-12-12 已复现并修复。[发送器](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java)保留未发送 UP 的身份，暂停时取消，单份失败仍尝试剩余副本。三次均失败且仍为最新输入时取消。[六种时序测试](../android/tests/InputReliabilityTests.java)覆盖新旧接触交错。无法识别本地成功后在网络中丢失的全部副本 |
| Xbox 启动重试期间按过 M | 2026-12-12 已隔离复现并修复。尚未创建设备时不补发旧按键，恢复后允许新接触。真实提交失败仍阻止后续输出。[模拟手柄测试](../windows/Rightpad.Receiver.Tests/GamepadStartupRecoveryTests.cs)覆盖旧 DOWN 重复、抬手、新按下及释放和提交失败。未做真机验收 |
| 发送会话改变而布局版本未变 | 2026-12-12 已修复。切换 Run 后，未编辑的[草稿](../windows/Rightpad.Receiver/Layout/RemoteLayoutDraft.cs)自动跟随，有修改的草稿保留并冻结。[客户端](../windows/Rightpad.Receiver/Layout/RemoteLayoutClient.cs)拒绝对新试用执行旧的保留或恢复请求。[离屏测试](../windows/Rightpad.Receiver.Tests/RemoteLayoutWindowTests.cs)通过，未做真机切换 |
