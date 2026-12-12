# Windows 11 接收器

[项目入口](../README.md) · [系统架构](../docs/ARCHITECTURE.md) · [接收器界面](../docs/RECEIVER_UI.md) · [历史版说明](../docs/history/WINDOWS_README_BEFORE_20261212.md)

## 日常运行

「引力船坞」接收两部手机的输入。正常启动打开总览，点击左右手机卡片进入对应设置。普通关闭收至托盘。意外退出后成功恢复的实例直接进入托盘。**诊断页停止和托盘 Exit 都会中断小米控制。** 排查前先看[运行与恢复](../docs/OPERATIONS.md)。

| 路径或组件 | 作用 |
|---|---|
| [Rightpad.Receiver](Rightpad.Receiver) | WPF 应用和运行服务，也是守护进程使用的受管程序集 |
| [Rightpad.Receiver.Tests](Rightpad.Receiver.Tests) | 自定义测试程序，含 fake、回环、离屏 UI、独立实验和需另行授权的设备入口 |
| [native/Rightpad.VirtualHid](native/Rightpad.VirtualHid) | C++ 鼠标、键盘、Xbox 360 桥接和原生测试 |
| [tools](tools) | 原生构建、只读兼容性检查、飞行记录导出和独立开发启动器 |
| [installer](installer) | 安装策略、升级与离线验证。试装包依赖见[安装说明](../docs/WINDOWS_INSTALLER.md) |

## 从界面追到输出

1. [Program.cs](Rightpad.Receiver/Program.cs) 解析启动方式、加载配置，创建 [MainWindow](Rightpad.Receiver/MainWindow.xaml.cs) 和 [工作区](Rightpad.Receiver/Views/DockWorkspace.xaml)。
2. [ViewModels](Rightpad.Receiver/ViewModels) 维护界面草稿和状态。[Settings](Rightpad.Receiver/Settings) 负责持久化与发布。手机布局试用单独走 [Layout](Rightpad.Receiver/Layout)。
3. [ReceiverRuntime](Rightpad.Receiver/Runtime/ReceiverRuntime.cs) 管理本轮设备和任务。[UdpReceiver](Rightpad.Receiver/UdpReceiver.cs) 分发协议，独立维护左右手接触。共享设备按[输入状态表](../docs/INPUT_STATE_TRANSITIONS.md)合并输出。
4. [Diagnostics](Rightpad.Receiver/Diagnostics) 包含滚动日志、卡顿轨迹和专项追踪。查看故障先定位同一进程和同一轮运行。

## 构建与运行目录

[工程文件](Rightpad.Receiver/Rightpad.Receiver.csproj) 目标为 `net10.0-windows`，[global.json](../global.json) 固定 SDK 10.0.404。生产鼠标依赖兼容的 libvirtualhid 驱动、Broker 和机器许可。显式开发后端只用于指定开发场景。

| 区域 | 识别方式 |
|---|---|
| 当前任务候选 | [开发脚本](../tools/Invoke-Development.ps1) 的 `BuildWindows` 产生任务专属候选及清单。用同一任务运行 `TestWindows` |
| 仓库日常版 | `Rightpad.Receiver\bin\Release\net8.0-windows` 沿用旧目录名，实际目标框架查程序集配套文件 |
| 安装版 | `C:\Program Files\rightpad Receiver\app`，与仓库运行目录分开 |
| 用户数据 | `%LOCALAPPDATA%\rightpad` 下的正式设置、发现身份和诊断目录 |

[构建命令与产物路径](../docs/DEVELOPMENT_ARTIFACTS.md) · [验证范围](../docs/VERIFICATION.md) · [运行实例与控制恢复](../docs/NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)
