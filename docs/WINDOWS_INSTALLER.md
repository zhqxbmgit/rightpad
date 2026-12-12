# Windows 11 x64 Receiver 试装包

[文档目录](README.md) · [开发与正式路径](DEVELOPMENT_ARTIFACTS.md) · [独立保护与控制恢复](OPERATIONS.md#获授权切换时的核对顺序)

## 安装与使用

目标电脑需要先安装兼容的 Virtual HID 驱动和 Broker，并完成机器许可激活。启动遇到驱动或许可问题时，Receiver 继续显示原有错误。0.1.0.2 自带 .NET 10 Desktop 10.0.15 和 x64 Virtual HID 桥接，双击 Setup 后同意 UAC 即可安装。

安装位置固定为 `%ProgramFiles%\rightpad Receiver\app`。安装结束后从开始菜单打开 **rightpad Receiver**。此入口使用交互用户权限。将电脑连接到受信任的专用网络，让手机连接到同一个可互通的局域网，打开现有 rightpad App 即可按原协议搜索电脑。安装器为该位置的 `Rightpad.Receiver.exe` 管理 UDP 50000 和 50001 两条入站规则，远端限定 `LocalSubnet`，配置文件限定 `Private`。

从托盘菜单选择 **Exit** 后，重新运行 Setup 可覆盖安装或修复。在 Windows **设置 → 应用 → 已安装的应用** 卸载。覆盖和卸载均保留 `%LOCALAPPDATA%\rightpad`。登录自启仍由 Receiver 的 **Start with Windows** 开关管理。卸载只清理已加载用户配置单元中名为 `rightpad Receiver` 且仍指向此安装路径的登录条目。尚未加载的用户配置单元保持原状。

候选 EXE 未签名，用于隔离试装。.NET 10 为 LTS，Microsoft 支持至 2028 年 11 月 14 日。0.1.0.1 的 .NET 8 仅用于本轮兼容与恢复验证。[Microsoft .NET 支持策略](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core)

## 从 0.1.0.1 覆盖与恢复

1. 在已授权隔离的 Windows 11 x64 上，用原始 0.1.0.1 Setup 安装，核对 SHA-256 为 `D7D26890EFB7A1C4ECAD0AD0D8416C6C29C0DE526C69BAB38FD3EB9B4E8B348F`。准备测试设置和自启项，记录设置哈希、开始菜单目标、两条 rightpad 规则及一条无关规则。
2. 从托盘退出 Receiver，直接运行 0.1.0.2 Setup。在已安装的应用中核对版本，复查开始菜单、设置哈希、自启路径及防火墙。已准备好驱动和许可时，从开始菜单启动，检查交互权限、进程路径及 UDP 50000 和 50001 的归属，再用原 APK 验证自然发现和换网重连。
3. 如果 0.1.0.2 在交换文件后配置防火墙失败，Setup 报错并尝试恢复旧应用目录，同时保留原卸载登记。提示旧文件已恢复时，从开始菜单启动旧版。若自动恢复失败或需要在成功升级后退回，从托盘退出 Receiver，修复阻碍文件交换或防火墙配置的原因，再直接运行已核对的原始 0.1.0.1 Setup。完成后核对版本、设置哈希、两条规则和旧 Receiver 启动。
4. 从托盘退出 Receiver，在 Windows 设置中普通卸载。核对两个安装器规则已移除，无关规则及设置保留，已加载用户中只有仍指向此安装路径的自启项被清理。

## 重建和离线验证

在开发机准备 .NET SDK **10.0.404**、便携 [NSIS 3.13](https://nsis.sourceforge.io/Download) 和对应 Release 原生三文件目录。该目录须含 `Rightpad.VirtualHid.dll`、`libvirtualhid-LICENSE.txt` 与 `lizardbyte-common-LICENSE.txt`。可用已交付的原生三件，也可按 [开发产物流程](DEVELOPMENT_ARTIFACTS.md) 构建。打包时访问 NuGet 和 .NET 上游获取固定版本和随包许可。

```powershell
$task = '20261118-windows-installer-rc2-rebuild-example' # 每次使用新任务身份
$nsis = 'C:\Tools\nsis-3.13\makensis.exe'
$native = 'C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows'
& C:\rightpad\tools\Build-WindowsInstaller.ps1 -Task $task -Version 0.1.0.2 `
    -NativeDirectory $native -MakeNsis $nsis -DotNet 'C:\Tools\dotnet-10.0.404\dotnet.exe'

$candidate = "C:\rightpad-artifacts\test-results\$task\candidate\Installer"
& C:\rightpad\windows\installer\Test-WindowsInstaller.ps1 -CandidateDirectory $candidate `
    -SevenZip 'C:\Tools\7-Zip\7z.exe'
& C:\rightpad\windows\installer\Test-InstallerPolicy.ps1
```

`candidate\Installer` 保存 Setup、`SHA256SUMS.txt`、`manifest.json` 和发布文件。`evidence` 保存日志和 `build-source.zip`。清单记录构建时的 Git 基线及实际工作树文件哈希。重建同一候选时，使用归档对应的工作树内容与清单中的工具和原生输入。离线验证解包并逐个核对哈希，策略测试通过内存替身执行。

为策略脚本同时传入 `-PreviousPayload`、`-UpgradePayload` 和新的 `-FixtureDirectory`，可使用两个已验收的解包目录，复现真实文件交换和内存防火墙故障。夹具目录只承载普通文件，不运行 Setup 或调用 Windows 防火墙。
