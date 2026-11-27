# Windows 接收器界面 · 引力船坞

引力船坞是 rightpad Windows 接收器的唯一界面。打开接收器或随 Windows 登录启动时，主窗口进入总览。左侧导航直达六个页面，页脚提供共用的「保存设置」按钮。

| 页面 | 可查看或操作的内容 |
|---|---|
| 总览 | 两部手机的连接状态、已保存的 MOVE 输出和双击间隔。点击手机卡片可直接进入对应的手部设置。 |
| 左手 | 选择整屏用途，设置自定义按键、MOVE 输出、双击间隔、环形菜单选槽方式和六向槽位。 |
| 右手 | 在「点按与拖动」卡片调整点按最长时间、移动阈值、左键保持时间和双击间隔。同页可编辑 B、X、Mode 及其绑定。 |
| 运动 | 选择 M 或 C，查看实际生效的模式，调整灵敏度、C-Z1 参数和输出频率。 |
| 布局 | 查看手机上报的布局，调整坐标与尺寸，试用、保留或恢复。展开大窗口时沿用同一个编辑器和同一份草稿。 |
| 诊断 | 查看接收器状态、连接与输出计数，启停接收器，设置随 Windows 启动，冻结卡顿轨迹。 |

普通设置草稿可以跨页编辑，点击「保存设置」后写盘。运动页的模式选择和 C-Z1 操作使用各自标示的生效范围。手机布局由 Android 确认试用，60 秒内可保留或提前恢复。[运动参数](C_Z1_RECEIVER_PARAMETERS.md) · [手机布局协议](REMOTE_LAYOUT_PROTOCOL.md)

主窗口的关闭按钮会将接收器收至系统托盘。双击托盘图标或选择 **Open rightpad Receiver** 可回到同一窗口，选择 **Exit** 会停止接收器并退出。

「舷标」图标沿用顶栏的三道橙色斜杠。可执行文件、任务栏窗口和系统托盘共用一份 ICO，内含 16 至 256 像素的十二档图像。[图标资源](../windows/Rightpad.Receiver/Resources/Rightpad.ico)

## 实现与验证

主窗口承载 `DockWorkspace`，应用加载 `GravityDockTheme.xaml`。总览展示座舱闭合的「分翼」战机。左上小屏中，左侧是同一架战机的俯视图，右上是侧视图，右下是后视图。船坞主图和三视图都随接收器打包，标题由窗口单独绘制。新增设置沿用现有页面、样式和草稿保存路径。[工作区](../windows/Rightpad.Receiver/Views/DockWorkspace.xaml) · [船坞主图](../windows/Rightpad.Receiver/Resources/SplitWingDock.jpg) · [三视图](../windows/Rightpad.Receiver/Resources/SplitWingViews.png)

`DockWorkspaceTests` 使用实际控件验证六个导航入口、跨页保存、右手点按和 Mode 设置、布局轮询与最小窗口宽度。部署及小米实机输入记录见当前交接文档。[界面回归](../windows/Rightpad.Receiver.Tests/DockWorkspaceTests.cs) · [当前部署](NEW_CHAT_HANDOFF.md#2026-11-28-舷标日常版) · [早期验收记录](RECEIVER_UI_V1_HISTORY.md)
