# P3k 分段个人观察与 P3l 开场检查

2026-12-26 · [当前交接](NEW_CHAT_HANDOFF.md) · [个人模型方案](T10_PERSONAL_MODEL_PLAN.md) · [此前四次个人观察](T10_PERSONAL_SAMPLE_P3G.md) · [独立跟踪对照](T10_PERSONAL_TRACKING_P3J.md)

## P3l 开场检查

2026-12-26 · 本人在 P3k 第二场后选 A。仅针对个人观察窗口，将原 5 秒开场改为最多 15 秒。本人点击「方向正确，开始」后，连续四次有效就立即开始 50 秒分段计时，无需等足 15 秒。预览和开场仍不进入个人样本。其他定位诊断和跟踪对照时限不变。

[采集桥](../windows/Rightpad.Face.PersonalTail/TailLink.cs)按回包处理时刻检查截止时间，15 秒整及以后不再接纳开场测量。[窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)显示剩余等待时间，也能在没有新回包时触发同一截止检查。开场与超时在同一把锁内决定，已合格的第四次不会被界面超时覆盖。取消、失焦、通信异常及原有看门狗仍可提前终止。

沿用 [P3h 测量计数](../windows/Rightpad.Face.PersonalTail/LocationStudy.cs)。就绪条件仍为有脸、眼位有效、双眼分数与暗带齐全、帧龄小于 100 毫秒，相邻取帧间隔不超过 65 毫秒。超过间隔时，当前合格帧可作为新一串的第一次。设备和模型正常释放后，完整观察或开场超时才输出 OPENING 技术汇总。没有图像、坐标、分数值、动作标签或逐帧记录。

| 字段 | 统计含义 |
|---|---|
| status、waitMs、results | 就绪或超时、等待毫秒数、截止前参加判定的开场回包数。总推理次数可能包含跨过时限的回包 |
| noFace、noSites、noScores | 未检测到人脸、有脸但缺双眼位置、有脸但闭合分数不齐。无脸不重复计为缺眼位或缺分数 |
| late、gaps65 | 帧龄达到 100 毫秒、相邻取帧间隔超过 65 毫秒。第一帧无前序间隔 |
| noBandL、noBandR | 有眼位且及时的测量中，本人左眼或右眼缺暗带的次数。可能同一帧两侧都缺 |
| good、best | 合格回包总数、最长连续合格次数。各项计数可能重叠，不能相加作为失败总数 |

## 本人观察

**P3l r2，改进开场后的一次观察。** 本人另选 A，完成隔离验证后仅开一次。[本场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-view.log)记录开场在 318 毫秒就绪。截止前参与判定的 11 次开场回包中，6 次无脸、1 次右眼暗带缺失、4 次合格并连续。无眼位缺失、分数缺失、迟到或超间隔记录。此场在原 5 秒内也能就绪，不能确定 P3k r2 的原因或断定延长等待解决了以往的定位问题。

本次完成约 50 秒观察、动作回答、本人双重选择保留、本机加密及独立回放核对。含预览共 53.425 秒，3205 帧，实际送达 59.97 帧/秒，官方 CPU 推理中位 5.7 毫秒。取景、模型均正常应答退出，未强制停止，核对无本场残留进程，临时目录仅空使用标记与字体缓存。本人资料与回放细节不进入技术文档。P3k r1 和 P3l r2 均曾成功保留，仍按各自 7 天期限处理。未训练、未接键，取景授权已结束。单眼验收仍为 DEF。

### P3k 两场历史

**第二场 r2。** 本人明确说「再来」后，使用同一版程序和新任务，[再次通过 14 种构造流程与退出检查](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r2/evidence/sample-pattern.log)，仅另开一次。[第二场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r2/evidence/sample-view.log)记录 LOCATION_STOP Opening。含预览共 8.342 秒，500 帧，送达 59.82 帧/秒，215 次模型回包，最大回包间隔 28.7 毫秒，CPU 推理中位 5.4 毫秒。开场 5 秒内未能连续四次取得合格测量，没进入分段计时及动作提示。该类别不细分无脸、缺眼位、缺分数、缺暗带或时效问题。仅凭回包统计不能确定原因。没有新增个人资料，未改动第一场。两个工作端均应答、退出码 0，无强制停止。核实相关进程全部退出，临时目录仅有使用标记及字体缓存。两次取景授权已结束，未训练、未接键。

**第一场 r1。** 本人选择 A 后完成开发、隔离验证及一次约 50 秒观察。首次走完个人观察、分段取舍、本人回答、二次确认保存、解密回读及逐帧回放。确有局部定位中断，未导致整场丢弃。仅在当前账户保留用于本机离线对照的数字。普通文档不存个人逐帧值、动作顺序、回答细节或回放统计。此次完成采集流程，单眼体验结论仍为 DEF。

[第一场技术日志](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-view.log)含预览及定位共 54.042 秒，3242 帧，送达 59.97 帧/秒，模型 CPU 推理中位 5.8 毫秒。两个工作端均正常应答、退出码 0，未强制停止。核对本场窗口及工作进程无残留，临时目录仅有空使用标记与字体缓存。

## 分段规则

- [窗口](../windows/Rightpad.Face.PersonalWindow/TailObservation.cs)继续使用预览确认和开场连续四次双眼就绪。P3k 的开场时限为 5 秒，P3l 改为 15 秒。Tail 2S 原始 4K60 画面供局部测量，软件左转 22° 的 1080p 画面供官方 CPU 模型定位。没有调整云台、焦距、相机配置或日常输入。
- 计时共 50 秒。先两段各 7 秒自然观看，再六段各 6 秒，左右各两次、自然观看两次，顺序打乱。每段独立启动三路原算法，先自然观看，前 3 秒建立参考，后六段各在段内约 3.3 秒才显示提示。动作只需按习惯轻闭一次，另一只眼可以跟着眯。提示前参照不足或定位中断即跳过，提示后发现问题也剔除该段。无需补做。记录的是界面切换时间或跳过决定时间。
- [采集桥](../windows/Rightpad.Face.PersonalTail/TailLink.cs)不再因计时期间单纯无脸超过 750 毫秒终止整场。无脸、眼位缺失、位置或宽度超限、时效中断均切断原动作。相对中断前固定位置，每侧中心各轴偏差不超过眼宽 45%，眼宽变化不超过 25%，两侧分数与暗带及时齐全、相邻间隔不超过 65 毫秒，连续四次合格才重新接纳。位置检查不能认证身份。未用跟踪器填补空缺。
- [独立回放](../windows/Rightpad.Face.PersonalReplay/Segments.cs)按取帧时刻划段，要求段首、段末有覆盖，段内相邻取帧间隔不超过 65 毫秒、帧龄小于 100 毫秒，前 3 秒至少 20 次完整测量且累计相邻完整时长至少 1 秒。暗带个别缺值不当闭眼。失效段清除全部眼部读数和附加测量，保留时间、缺测类型与提示计划，区分未显示和显示后中断。只有完整段进入离线回放，逐段与采集时的三路结果核对，不跨段拼接。
- [配对](../windows/Rightpad.Face.PersonalReplay/Pairing.cs)沿用 P3g 的无方向变化标记，事后才参考提示及回答。测量完整的段仍可能存在未恢复的变化、多段变化或动作不确定。只有本人确认、段内唯一变化、提示后 0.2 至 2 秒内开始且段内恢复才是候选。自然观看不能直接标成眨眼。无指令计数仅来自完整自然段的对照时段，长度随可用段数变化。与 P3g 连续回放的次数不能直接比较。
- 主动停止、失焦、卡顿超限、通信或进程退出异常仍丢弃整场。没有完整段不能保存。默认仅本次，前后两次明确选择保留才由 [EyeVault](../windows/Rightpad.Face.PersonalWindow/EyeVault.cs) 使用当前账户 DPAPI 加密，核对解密及回放后发布。新格式版本 2，保留旧格式读取分支。沿用受限目录和 [资料保护规则](T10_PERSONAL_SAMPLE_P3G.md#个人资料)。7 天后禁用，下次打开资料或保留时清理，可提前删除。不保存画面、声音、屏幕截图或原图坐标。没有自动训练或按键路径。

## 隔离验证

P3l [r1 构造用例](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r1/evidence/sample-pattern.log)中模拟帧龄为 100 毫秒的第七帧误把 140 毫秒写成送达时间，导致取帧时间回退到 40 毫秒，触发顺序检查。r2 仅将构造送达时间改为 240 毫秒，保持取帧时间为 140 毫秒并补充失败帧号。r1 未取景。

P3l [r2 隔离复测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-pattern.log)五个项目构建均零警告、零错误。14 个分段流程和五个开场用例通过。验证即时与超过原 5 秒后就绪、混合缺测计数、第四次合格在 14999 毫秒接纳而在 15000 毫秒拒绝、无回包、取消和失焦。实际官方模型处理 4K 构造图案，时限内 661 次全部无脸，到期正常退出。已查看构造图 [等待中](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-pattern/opening.png)、[连续不足四次](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-pattern/opening-timeout.png)及[始终无脸](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-pattern/opening-no-face.png)。[本场验证凭据](C:/rightpad-artifacts/test-results/20261226-face-personal-p3l-r2/evidence/sample-ready.json)已用于本次观察。

使用已有便携 SDK 10.0.404 和独立任务 TestFacePersonalSample。复测 P1 至 P3f。[r1 构造验证](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern.log)五个项目构建均零警告、零错误。14 种构造流程覆盖仅本次、拒绝、失焦、取消、退出失败、跨段长缺测、持续不稳定、位置突跳、宽度突变、全空、尾段中断、眼位缺失及确认保留。另查整段清空、篡改拒绝、回放一致、到期清理与删除。官方模型处理 4K 构造图案，验证开场始终未定位时停止并释放。

已检查构造界面 [保留选择](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/compare.png)、[跳过](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/skipped.png)、[提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/cue.png)、[回答](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/review.png)、[确认](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/choice.png)、[加密完成](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/kept.png)与[回放](C:/rightpad-artifacts/test-results/20261226-face-personal-p3k-r1/evidence/sample-pattern/detail.png)。以上界面中的数值均为构造数据。
