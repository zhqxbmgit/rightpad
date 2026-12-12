# 第 19 项全局清理复查

2026-12-12，基于 `a6bb895` 和工作区内的前序改动。范围包括 Windows 接收器与原生桥、Android 应用、测试、构建入口和维护文档。日常版本、个人设置、手机布局与 Steam Input 保持原状。各轮记录见[交接](NEW_CHAT_HANDOFF.md#工程与资料入口)。

## 源码交付边界

本轮从工作区复制仍在使用的已跟踪文件和新增源码，在独立目录构建，排除 Git 已忽略的本机产物和 Android `local.properties`。构建输入按相对路径和 SHA-256 逐一核对。工具链、Gradle 依赖缓存和原生依赖继续使用本机已安装的版本。

复查时发现 4 个尚未跟踪的正式源码文件，本次 Git 交付已将它们纳入。

- Android 的 [CaptureBackground.java](../android/app/src/main/java/com/rightpad/capture/CaptureBackground.java) 和 [LayoutCoverage.java](../android/app/src/main/java/com/rightpad/capture/LayoutCoverage.java)
- Windows 的 [GamepadStateMerger.cs](../windows/Rightpad.Receiver/GamepadStateMerger.cs) 和 [ModeSession.Reset.cs](../windows/Rightpad.Receiver/ModeSession.Reset.cs)

一并纳入的 12 个测试相关文件包括旧 X 控件迁往设备测试后的三个文件、主机夹具和跨端协议测试。旧 X 控件的原位置同步移除。

[提交前的文件清单](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/file-status.json)列出具体路径，含本次一并交付的 13 个新增文档。[构建输入清单](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/build-inputs.csv)共 367 项，构建后再次核对工作区和独立副本，路径及哈希均一致。另有 `pelican-bicycle.html` 和 `tools/SamplingIdentityExperiment/timing-ui.png` 两个本地文件，未作为产品构建输入，原样保留。

## 抬手丢失的复现与修复

[输入边界第 5 项](INPUT_STATE_TRANSITIONS.md#待验证边界)涉及普通触控板。拖动时 Windows 已经收到按下，Android 把 UP 放进队列就清掉了活动接触。此时暂停可能丢掉队列中的 UP。若工作线程已取出 UP，快速恢复后还可能发出上一轮接触的抬手。另一条失败路径是首次发送报错后直接退出，跳过剩余两份。

[旧实现加新用例](C:/rightpad-artifacts/test-results/20261212-221738-review/evidence/release-baseline.log)六项中四项失败。以下为[当前发送器](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java)和[模拟发送测试](../android/tests/InputReliabilityTests.java)的处理结果。

| 场景 | 候选行为 |
|---|---|
| UP 排队中暂停，或已出队、尚未发送时暂停 | 保留原接触身份，发起一次逻辑取消。恢复后旧 UP 受序号限制，匹配的 RPTC 确认才解除等待 |
| 正常发送，或第一次本地发送失败 | 仍用原来的三次发送机会，至少一次成功就结束待释放状态，无额外取消 |
| 本地三次全部失败 | 该 UP 仍为最新原始输入时，按原 DOWN 身份发起取消，复用已有确认、超时及换会话规则 |
| 旧 UP 的三次发送失败，下一次 DOWN 已入队 | 保留新接触。旧 UP 的失败不能取消新 DOWN |

[六种场景各重复 30 次](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/release-post.log)，180 次通过。没有改变正常触摸包、发送端口、静止按住规则或运动参数。已成功交给系统的 UDP 副本仍可能全部在网络中丢失。[取消协议](TOUCH_CANCELLATION_PROTOCOL.md)说明了确认和重同步的适用条件。

## 清理与保留项

- **Windows 输出。** 删除无调用的 `ReceiverRuntime.IsRestarting` 和 `ResampledMotion.ActiveKernel`。界面正在使用的 `MainViewModel.IsRestarting`、重启互斥和运动算法均保留。移除重复的左键按下与释放包装，正式后端和模拟后端统一经 [SetButton](../windows/Rightpad.Receiver/IMouseOutput.cs) 调用。左键仍用[原生桥的原有导出](../windows/Rightpad.Receiver/NativeVirtualHidMouse.cs)。
- **Android 发送目标。** 删除仅供测试读取地址与端口的两个方法。[回环测试](../android/tests/UdpTouchSenderTest.java)直接从目标端口接收心跳，并校验发送会话。
- **兼容行为。** 当前右手屏幕没有独立 X 区。保留旧布局、RPCT 配置记录、Xbox X 绑定，以及测试使用的旧控件实现。协议页已按[新攀爬层](RECEIVER_UI.md#攀爬层)订正 M 上滑退出，日常版记录按原日期保留。

## 全局复查范围

| 检查 | 结果与限制 |
|---|---|
| 符号和调用 | [Roslyn](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/csharp-symbols.tsv)核对 Windows 接收器声明 2,732 条，纳入正式、测试和生成代码。[Java 编译器](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/java-symbols.tsv)分析应用与设备测试共 69 个源文件，列出正式声明 1,316 条。另查主机夹具、接口分发、资源释放、平台回调和序列化。零条直接引用仅作筛选 |
| XAML 和反射 | [核对明细](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/implicit-inputs.json)覆盖 13 个 XAML 文件、132 种直接绑定路径、24 个资源键及 11 个元素名。区分框架属性与应用成员。设备测试引用的 19 个应用字段均在编译后类中找到。Android 系统私有字段及实际界面行为仍需设备验证 |
| Android 资源与包 | Manifest 启动页和主题有效，6 个字符串均有引用。APK 的 DEX 类型描述符中，三个旧 X 控件只见于设备测试包。主机测试夹具未见于应用包。Gradle 已排除的采集实验保持原状 |
| 重复与构建依赖 | [连续八行比对](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/repeated-lines.log)忽略空行、短分隔行、注释和导入后，未见两端正式 C# 与 Java 内完全相同的长片段。另对照鼠标后端与兼容分支。测试工程单向引用接收器，原生桥和两份许可沿用现有构建入口。静态检查无法证明所有动态调用、短片段或等价实现都已覆盖 |

## 最终独立副本验证

任务 `20261212-223200-final` 重新创建构建目录。Windows 使用 .NET SDK 10.0.404、CMake 和 UCRT64，Android 使用 Android Studio JBR、SDK 36 和离线 Gradle 缓存。此次验证只覆盖现有工具链环境。

| 入口 | 结果 |
|---|---|
| [Windows Release](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/windows-build.log)和[原生模拟](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/native-test.log) | 重新编译原生桥与托管代码，0 警告、0 错误。原生桥测试 1/1 |
| [Windows 默认回归](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/windows-tests.log) | 949/949，含取消确认、迟到取消隔离、共享鼠标按键和静止拖动 |
| [Android 离线构建](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/android-build.log) | 应用 Debug APK 和 androidTest APK 均成功。[lint](C:/rightpad-artifacts/builds/android/20261212-223200-final/app/build/reports/lint-results-debug.html) 0 错误、15 条警告，类别、文件与行号同基线 |
| [Android 主机测试](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/android-jvm.log) | [首次运行](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/android-jvm-first.log)在高频 MOVE 用例的 15 ms 接收等待超时。相同副本与阈值整套复测通过，[发送器另跑 8 轮](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/sender-repeat.log)均通过。首次超时原因未确定 |
| [双向编解码](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/protocols-java.log)与[远程布局](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/remote-layout-java.log) | Windows 到 Java 12 项，Java 到 Windows 15 项，布局场景 7 项通过 |
| [双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/shared-phone-loopback.log) | M-R1 和 C-Z1 各 9/9，包含 B 方向、M 左移及上滑退出、三星独立跳跃和恢复普通层 |

## 尚待确认

- lint 记录 5 条文本拼接、3 条视图构造，以及目标版本、竖屏、平台 API、备份规则、图标、点击无障碍和从右到左布局各 1 条。[左手退出按钮](../android/app/src/main/java/com/rightpad/capture/LeftExitButton.java)在手势成立时调用继承的 `performClick()`。本次保留竖屏和既有交互，未压制警告。
- 未换日常接收器、未安装 APK，未做真机后台切换、桌面鼠标实测、用户游戏手感验收或恢复演练。候选构建和回环结果不能替代这些证据。
