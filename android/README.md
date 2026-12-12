# Android 手机端

[项目入口](../README.md) · [系统架构](../docs/ARCHITECTURE.md) · [通信协议](../docs/README.md#协议速查) · [历史版说明](../docs/history/ANDROID_README_BEFORE_20261212.md)

## 同一安装包，两种角色

应用包名为 `com.rightpad.capture`，入口为 [MainActivity](app/src/main/java/com/rightpad/capture/MainActivity.java)。[构建配置](app/build.gradle) 使用 Java 17，minSdk 31，compileSdk 和 targetSdk 36。

| Android 版本 | 启动和切换 |
|---|---|
| 12、13（API 31–33） | 直接进入左手。系统返回菜单可继续或退出 |
| 14 及以上（API 34+） | 优先使用已选角色。未选角色时，有现存右手布局的升级用户进入右手，全新安装先选手。右手可切左手，左手通过系统返回菜单切回 |

[角色判断](app/src/main/java/com/rightpad/capture/HandRole.java) 以本机为单位。右手采样需要 API 34 的纳秒时间戳。前台保持屏幕唤醒，退到后台停止保持。发现与重连使用可信 Wi-Fi 局域网，见[发现协议](../docs/DISCOVERY_PROTOCOL.md)。

## 修改入口

以下类位于 [capture 源码目录](app/src/main/java/com/rightpad/capture)。

| 工作 | 先看 | 再核对 |
|---|---|---|
| 小米点按、移动和拖动 | `TouchCaptureView`、`ScreenControlRouter`、`ProtocolV2Encoder` | [普通手势](../docs/GESTURE_ENGINE.md) 在 Windows 识别。保留 MOVE 历史样本和触摸归属 |
| B 和 M | `ScreenControlDefinition.rightHand`、`ScreenControls`、`ModeContactStream` | [B/FN](../docs/SCREEN_CONTROLS.md) 和 [M 接触](../docs/MODE_CONTACT_PROTOCOL.md)。旧 X 区可普通点击和移动 |
| 三星整屏 | `LeftHandScreen`、`LeftHandSender`、`LeftBeaconButton` | [左手接触与 MOVE](../docs/GAMEPAD_PROTOCOL.md)。仅发接触，选向由接收器完成 |
| 暂停、反馈或重连 | `ReceiverDiscoveryClient`、`UdpTouchSender`、`HapticFeedbackListener` | [取消确认](../docs/TOUCH_CANCELLATION_PROTOCOL.md)、[健康状态](../docs/STATUS_PROTOCOL.md)，区分新路由与同目标恢复 |
| 个人布局 | `ScreenControlLayoutEditor`、`ScreenControlLayoutStore`、`RemoteLayoutBridge`、`RemoteLayoutSession` | [试用与恢复](../docs/REMOTE_LAYOUT_PROTOCOL.md)。B、M 使用稳定 ID，共用实际 View 坐标 |
| 触摸取证 | `TouchDiagnostics`、`TouchRecordWriter` | [诊断设计与历史验证](../docs/ANDROID_TOUCH_DIAGNOSTICS_DELIVERY_20261022.md)。采样输出与正式配置分开 |

手机布局位于应用私有 `files/screen-controls.properties`。不要用测试矩形、旧报告坐标或默认布局覆盖个人文件。接收器保存行为设置不会重写手机布局。

## 开发与验证

- [开发入口](../docs/DEVELOPMENT_ARTIFACTS.md) 提供 `TestAndroidJvm` 和带任务标识的 `assembleDebug`。JVM 用例在 [tests](tests)，设备用例在 [androidTest](app/src/androidTest/java/com/rightpad/capture)。
- [验证选择](../docs/VERIFICATION.md) 区分主机、双端回环、设备 View 与真人输入。编译 APK 不涉及手机安装。
- 两部手机运行同一包，更新前按[恢复要求](../docs/OPERATIONS.md)确认目标、角色、签名、数据和可独立恢复的保护。
