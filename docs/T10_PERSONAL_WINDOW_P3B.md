# P3 第二部分 · 独立观察窗口和本机资料隔离

2026-12-26 · P3b 完成假来源与窗口离屏验证 · 没有真人取景、样本、训练或按键

[当前交接](NEW_CHAT_HANDOFF.md) · [方案](T10_PERSONAL_MODEL_PLAN.md) · [P3a 样本管理](T10_PERSONAL_MANAGEMENT_P3A.md) · [复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-check.log)

**本次 A 只做窗口、资料隔离和假来源验证。** [独立 WPF 项目](../windows/Rightpad.Face.PersonalWindow/Rightpad.Face.PersonalWindow.csproj)只引用数字回放项目。没有相机、麦克风、官方模型工作端、寻影大师、网络、接收器或按键入口。当前演示所有动作均由软件生成，无需本人跟做，不能推断本人识别效果。真实体验仍是 Tail 2S 三排 DEF。

## 窗口与操作

[界面](../windows/Rightpad.Face.PersonalWindow/ObservationWindow.xaml) · [操作与计时](../windows/Rightpad.Face.PersonalWindow/ObservationWindow.xaml.cs) · [入口](../windows/Rightpad.Face.PersonalWindow/Program.cs)

| 操作 | 实际窗口离屏图 | 行为 |
|---|---|---|
| 选择 | [默认仅本次](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/01-home.png) · [允许保留](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/02-keep.png) | 两个整块可点选区域，选中状态有勾和文字，重回首页恢复默认。常驻模拟演示、摄像头已关闭和退出 |
| 预览 | [方向示意](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/03-preview.png) | 用双眼线图说明未镜像的本人左右，预览不写入观察序列 |
| 演示 | [大字提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/04-cue.png) · [较小尺寸](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/05-small.png) | 50 秒模拟时钟，先自然观看再给六个同位置提示。5 秒是提示间隔，非闭眼时长。无亮灯引导。运行中右下角可随时停止并丢弃 |
| 结束 | [动作确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/06-review.png) · [保存决定](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/07-choice.png) | 假来源释放后才进入确认。有跳过或不确定时整场主动标签暂不采用。只有预先允许保留的场次才显示第二步保存。失焦、关闭、停止或计时异常清掉未确认资料 |
| 资料 | [按时间排列](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/08-list.png) · [详情](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/09-detail.png) · [删除确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window/10-delete.png) | 每页四场，大按钮前后翻页。详情显示帧数、动作确认及可配对数。删除先列出场次和文件范围，确认删除与前页删除按钮分处左右，取消不改变数据 |

假来源沿用 [P3a 构造帧](../windows/Rightpad.Face.PersonalReplay/ManagementChecks.cs)，每 20 ms 一帧，固定模拟提示次序。窗口按单调时钟更新，回调间隔超过 160 ms 就停止。测试按 50 ms 模拟时钟推动，实际桌面帧率、DPI、提示呈现延迟、失焦事件送达、本人可读性和小米点击手感尚未验收。将来真实观察需要独立的采集计时和实际呈现记录，不能把模拟时间或 P3a 构造变化条件直接复用为真人标签。

## 本机资料隔离

[目录权限与独占](../windows/Rightpad.Face.PersonalWindow/PrivateArea.cs) · [构造样本事务](../windows/Rightpad.Face.PersonalReplay/ConstructedStore.cs)

- 程序交互入口仅支持显式 `--demo`，没有默认真人模式。本轮只在全新任务的 `evidence/window/profile` 模拟本机目录。未打开桌面窗口，未在本人的真实应用数据目录创建资料。
- 以后明确启动演示时，模拟数据使用 `%LOCALAPPDATA%\Rightpad.Face.Personal\Constructed-v1`。只在本地固定磁盘创建受保护目录，以当前用户作为所有者和唯一授权主体。核对父目录、演示目录、场次文件夹和文件的权限，拒绝不符的已有边界与重解析点，不改写既有目录权限。独占文件防止两份演示同时管理样本。仅本次模式不写样本文件。
- `Personal-v1` 预留给后续个人资料，本轮只在测试目录验证空目录隔离。演示管理只进入构造目录。Windows 权限隔离不能防止同一用户下的其他程序访问，也不提供额外的文件加密。未来个人保存范围、期限与启用流程仍需另定。
- 只保留明确选择的构造场次。沿用 P3a 四份文件、校验、重读和完整登记。以本机自然日计，演示样本次日起过期，重开或再次管理时检查清理。不设后台定时任务。待登记和待删除目录由恢复逻辑处理，不提升未完成场次。文件占用或无法核对时报告失败，保留重试途径。

## 工程与复测

在仓库根目录，使用已配置本机 SDK 10.0.404 的 PowerShell 进程，以全新本机任务运行。

```powershell
$task = (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-face-personal-p3b'
.\tools\Invoke-Development.ps1 -Action TestFacePersonalWindow -Task $task
```

[开发入口](../tools/Invoke-Development.ps1)先跑 P1、P2、P3a，再由[窗口脚本](../tools/Test-FacePersonalWindow.ps1)编译 WPF 项目，限定依赖并核对复用的数字 DLL。两个独立进程执行 [窗口检查](../windows/Rightpad.Face.PersonalWindow/WindowChecks.cs)。第一个进程正常保留一场，另一次在校验后模拟发布中断，随后退出。第二个进程重开后只保留完整一场并清理残留。没有实际杀进程或断电。使用 WPF 布局、渲染、可见命中范围和按钮 Click 事件测试，不向真实桌面注入鼠标。

- [r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r1/evidence/window-seed.log)离屏控件缺少可见窗口，常规输入命中检测失败。[r2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r2/evidence/window-seed.log) 和 [r3](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r3/evidence/window-seed.log)复现第二次进入首页时视觉树命中已折叠面板。已核对并仅清理两轮各一场构造样本，保留失败日志。
- [r4](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r4/evidence/window-check.log)按可见且可命中的视觉树检查控件中心，验证通过。实际查看全部 10 张离屏图。资料列表由随机编号改为按新到旧的本机保存时间，复核改动图片，其余五张与 r4 哈希一致。
- r5 [构建](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-build.log)零警告、零错误。[首进程](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-seed.log)和[复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-check.log)通过权限不合要求时拒绝、重复打开拒绝、停止、失焦、关闭、计时中断、保存与放弃、单场删除、五场翻页和到期清理。核对 [51 份文件](C:/rightpad-artifacts/test-results/20261226-face-personal-p3b-r5/evidence/window-files.json)。P1、P2、P3a 九份关键输出与 P3a r2 一致。五轮窗口测试目录均无残留样本。

**停止位置。** 建议下一步接入已有 Tail 2S 的独立观察链路，先以替身验证方向、时钟、新鲜度、异常停止和设备释放约束。取景、留存本人逐帧数字、训练与接键仍分别决定。
