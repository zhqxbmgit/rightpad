# P3v 当前设置下的双眼成像检查

2026-12-26。本人选 A，中断后明确继续。范围为既有参数下的一次 15 秒自然观看，单独确认寻影大师的预览由本人自行处理。没有授权切换曝光组、操作寻影大师、调整镜头或记录本人测量。

## 实现和边界

- [单次入口](../windows/Rightpad.Face.PersonalTail/RightWatch.cs)复用 P3t 的包核验和一次性启动保护，P3v 独立任务、构造记录、启动凭据、工作目录和跨修订的空标记。TestFaceImagingWatch 与 ViewFaceImagingWatch 通过[开发入口](../tools/Invoke-Development.ps1)区分。真实包禁止借用其他观察入口重新取景。清单和设备匹配失败时不开窗口。
- [窗口](../windows/Rightpad.Face.PersonalTail/Baseline.cs)仅在本人单击「开始预览」后启动 Tail 2S 和本机官方 1.4.0 CPU VIDEO 模型。本人确认新鲜预览的方向后等待 1 秒，再测量 15 秒，不要求动作。沿用 3840 × 2160、60 帧档，2 × 2 缩小和软件左转 22°。预览最多 60 秒，首页和结果各最多 5 分钟。停止、关闭、失焦、最小化、心跳异常、工作端故障均丢弃本次比较。停止时先清图，确认工作端正常结束才发布结果，结果页失焦清空。
- [采集适配](../windows/Rightpad.Face.Natural/PersonalIngress.cs)在原始 4K 读槽有效期内复用 [Session](../windows/Rightpad.Face.Natural/Session.cs) 已核验的同帧 1080p 画面、RFE1 眼区中心与光学测量。单独传给 [ImagingRun](../windows/Rightpad.Face.Imaging/ImagingRun.cs)，不进入动作、样本和回放路径。沿用 [P3u 同帧统计](T10_IMAGING_P3U.md#同帧判读和分组)，增加仅允许一组的「当前设置」，拒绝与其他组混用。覆盖低于 70% 或不足 20 对时仅提示测量不足。最长间隔与覆盖衡量连续性，不能证明眼睑定位准确或单眼动作可用。
- [启动脚本](../tools/Test-FacePersonalPreview.ps1)仅保留窗口与工作进程的技术状态。真实结果只在本人窗口显示，不保留帧、眼图、坐标、亮度、细节、覆盖或比较结论。完成标记也可能对应测量不足。没有单独读取快门、ISO、变焦或自动测光的实际状态，不把上次设置快照当作本次实测。

## 隔离验证

首轮完成构造回归及 P3f 后，专用入口检查因命令名称拼接漏掉 Face 而拒绝继续，未打开设备，已修正。独立 [P3u r5 回归](C:/rightpad-artifacts/test-results/20261226-face-imaging-p3u-r5/evidence/imaging-check.log)通过，保留多组和构造演示的边界。

[离屏窗口检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging-check.log)覆盖完整、缺测、失焦、手动停止、停顿、退出异常、关闭、预览退出、结果页失焦。首轮逐张查看构造图，第二轮核对五张均相同。[首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging/home.png) · [预览](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging/preview.png) · [放大](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging/live.png) · [构造结果](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging/result.png) · [测量不足](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging/missing.png)。

第二轮五项构建零警告零错误。[4K 构造图与官方 CPU 模型](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging-pattern.log)完成等待和 15 秒计时，无脸时出现测量不足，两进程已释放。[离线包核验](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging-proof.log)通过。首轮构建的审批说明误写了上一轮的 P3t 字样，实际命令及任务为 P3v 构造测试，第二轮已更正。

## 修复版单次复测

2026-12-26，本人另选 A。复测独立使用 `p3v-recheck` 任务与一次性空标记，保留初次标记。[复测 r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-recheck-r1/evidence/imaging-check.log)在构造预览断言处停止，未开设备。模拟帧原先在窗口创建与首页绘制前取时间，可能被 250 毫秒时效检查拒绝。[构造检查](../windows/Rightpad.Face.PersonalTail/BaselineChecks.cs)改在首页绘制后取时间，实际预览时限未动。复测 r2 的 [16 项窗口检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-recheck-r2/evidence/imaging-check.log)、[4K 生成画面与官方模型](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-recheck-r2/evidence/imaging-pattern.log)和[运行包核验](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-recheck-r2/evidence/imaging-proof.log)通过，六张构造图与原 r3 逐一同哈希。

[复测 r2 单次运行](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-recheck-r2/evidence/imaging-view.log)为 PASS P3v released complete，已走完计时并进入结果页。TailUhd60 采集 8132 和官方 1.4.0 VIDEO CPU 模型 11596 均正常应答退出，退出码 0，无强制终止，已复核无残留。真实工作目录仅有通用字体缓存。未保存本人图像或测量，未操作寻影大师或调整相机参数。完成状态包括「测量不足」，本人看到的内容待反馈。复测授权已用完。

## 本人观察及停止保护

本人反馈 **已经看到倒计时，但没有看到结果**。[r2 单次运行技术记录](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r2/evidence/imaging-view.log)确认 TailUhd60、3840 × 2160、官方 1.4.0 VIDEO CPU，结尾为 STOP P3v released early。不能认为正式测量完成，也不能将其归因于暗光、定位不足、误点、失焦或某个具体保护条件。无可用于判断哪侧更暗、亮度差或边缘质量的本人结果。采集进程 16600、模型进程 4876 正常应答退出，均未强制终止，退出码均为 0，已复核两者不再运行。真实工作目录仅有通用字体缓存，单次标记为空。授权已用完，未重开。

r2 确认按钮会在同位置变为提前结束，连续点击可能误停。r3 计时后移除此处按钮，左侧停止位置不变。保留失焦与超时保护，在停止页给出具体说明，启动脚本只允许额外记录限定的技术原因代码。缺少末秒新鲜回包和双眼覆盖不足是不同情况。前者停止，后者在正常释放后可显示测量不足。旧日志不能补推本次具体原因。

[r3 构造验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r3/evidence/imaging-check.log)使用 TestFacePersonalTail，仅离屏验证，四项构建零警告零错误，16 种流程通过，包含重复确认、释放时失焦、长停顿、末秒无新回包、计时超限及预览超时。已查看[计时页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r3/evidence/imaging/live.png)与[停止示例](C:/rightpad-artifacts/test-results/20261226-face-personal-p3v-r3/evidence/imaging/stopped.png)，其他四图与 r2 一致。停止示例只表示构造的回包超时场景。未生成新的真人包或启用硬件，r3 尚未真机验证。

本轮未操作寻影大师、云台、变焦、对焦、曝光、手机、麦克风、日常 F7 或 Steam Input。未读旧个人样本，未训练、接键、部署或操作 Git。P3t 体验未获反馈，原三排 DEF 仍保留。后续如果本人选择复测，需新任务和独立单次授权，保留已用标记，不能复用 r2 包或重置旧凭据。
