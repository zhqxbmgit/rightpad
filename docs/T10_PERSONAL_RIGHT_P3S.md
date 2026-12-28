# P3s 右眼信号观察准备

2026-12-26。本人选 A，范围为右眼实时无按键工具、[左眼新依据研究](T10_P3S_LEFT_MECHANISM.md)、隔离构造验证。仅构造，未开启相机、加载模型、读取个人资料、训练、接键或部署。未修改设备、Steam Input、日常接收器或手机。**未用真人验证，三排本人结论仍为 DEF。**

## 右眼判法

[逐帧计算](../windows/Rightpad.Face.PersonalReplay/LiveRight.cs)的主路采用 [P3r](T10_PERSONAL_SIDES_P3R.md) 的独立右侧 RightLead。原间距 Aperture 作同帧对照，保留原来左右共用一次报告的限制，仅对照其中的右向报告。主路和对照各自消耗判断机会。没有把上轮漏掉左侧的 LeftRelative 加回，也没有启用双侧 Guarded 合并或额外 25 毫秒的 Confirmed 等待。左眼本轮研究不接入灯。右眼仍需要对眼测量，允许另一眼自然跟眯。

- 每段只用前三秒截止前已到达的测量建立本段 P3n 稳定参考和六个间距参考，建立后释放开场序列。每个间距独立要求至少 20 份完整双眼测量上的有效读数。缺参考时不能凭后面的动作补齐。
- 两眼放松至少 80 毫秒后，首次双信号过线开启一次变化。目标眼持续过线 90 毫秒和方向支持 25 毫秒并行计时。只看开始后 240 毫秒内的进展。沿用另一眼追平和回睁保护，严重中断不拼接。每帧只处理新到达的测量，不重新分析整个历史。报告是一次信号，未定义按住、松开或按键时长。
- 可能把稍后才追平的双眼眨眼当作右眼动作。两种过程前半段可完全相同。实际验收还要问自然程度、误报、漏报与主观及时性。不能把构造的无误差重放、平均计算时间或一次提示内的单个报告当作本人识别率。

## 观察流程

[窗口](../windows/Rightpad.Face.PersonalWindow/RightObservation.cs)沿用原大按钮、预览确认、失焦停止、关闭等待和单次操作。预览确认后最多等 15 秒，连续四次有效才开始正式计时。预览和开场不计入。正式观察 **38 秒**，自然看屏幕 8 秒，再安排四段各 7.5 秒。预设右眼两次、左眼一次、自然观看一次。真实模式拟打乱后四段顺序，相邻任务不同。左眼提示仅用于观察是否误报成右眼。照常眨眼，看到动作提示时轻闭一次就放松，没亮灯也无需补做。

[计时和汇总](../windows/Rightpad.Face.PersonalReplay/RightCourse.cs)使用取帧、接收和界面时钟。判向端看不到任务和本人回答。后四段一律在段内 3.3 秒起等放松，需至少 4 个测量、连续覆盖 120 毫秒、双眼四项回到参考附近、间距齐全、最近测量未满 100 毫秒。到 4.5 秒仍未满足就跳过。提示文字最多 2.2 秒。打断和跳过的段不要求重新配合。变化在提示前已开始的报告算在动作窗口外。提示时熄灭前次余灯，提示时机不由任一算法是否报告决定。

- 主路用一盏灯同时给出文字和颜色变化，提示最多 500 毫秒。出现中断、测量缺失、进入下一段或出现新提示时可提前熄灭。灯的显示长度和界面刷新间隔不参与判向，原间距对照不点灯。
- 动作检查从显示决策时刻起算 2.5 秒，测量须在截止前收到。右眼记录唯一同侧与重复，左眼统计右向信号。跨提示不能作为唯一同侧，也不归咎于左侧提示。另看唯一同侧中，从共同过线的取帧时刻起 180 毫秒内收到所需测量的段数。该时长未计后续处理、屏幕刷新或本人从看见提示到动作的时间。
- 自然观看统计对应两段各自前三秒参考之后的整个时段，合计最多 9.5 秒。按相邻有效测量的取帧间隔累计。自然段要求测量至少覆盖该时段的 70%，动作段要求覆盖提示后窗口的 70%。单独显示自然观看实际可判断时长，零时长不当成零误报成绩。跳过、中断、覆盖不足及这些段已有的主路信号另列。
- 采集和模型工作端都成功退出后，才可显示本次回答页。选择不确定时不评价左右动作。中止、失焦、超时或退出异常不出比较结果。结果页切换窗口清空显示。没有保留选项、个人资料库读写、训练或按键接口。

## 隔离范围

[测量适配](../windows/Rightpad.Face.PersonalTail/RightLink.cs)复用 [TailLink](../windows/Rightpad.Face.PersonalTail/TailLink.cs) 的双眼开场、位置尺度保护、心跳、取消与释放。中断使当前段失效，恢复需要连续四次合格，位置比较沿用中断前参考。专用分支和 Guided 互斥，不建立样本记录，不存入原回放列表，不能调用保存流程。构造入口只注入假时钟、人工测量、受控退出和程序生成的预览。机位工厂仅有源码，当前没有 P3s 的真实取景命令、运行包、启动凭据或 View 动作。

[开发入口](../tools/Invoke-Development.ps1)的 TestFacePersonalRight 限定本机默认产物根、独立新任务、Release 和已有便携 SDK 10.0.404。使用空包源，仅构建 PersonalReplay、PersonalWindow、Natural、PersonalTail 四个托管工程。复用 P1、P2、P3a、P3b、P3c 回归，含构造存储与离屏 WPF，构造资料只在独立任务目录内。[专用验证脚本](../tools/Test-FacePersonalTail.ps1)在 P3c 后执行 --right-fixture，核对前后散列、检查项和七张构造界面图。没有进入摄像头、Python、正式模型、个人资料、旧比较或桌面输入路径。

## 验证和结论

[首轮](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r1/evidence/right-check.log)通过后，复核发现上一信号有可能亮到新提示，另有提示前起始的动作可能到提示后才收到，误算入左眼对照。第二轮在提示时清除余灯，重新归类跨提示报告。另收紧窗口激活条件、第四次开场测量与界面计时的并发边界，补上失焦清空和没有可判断时长时的提示。

[第二轮](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right-check.log)四个工程均零警告、零错误，核对 194 项文件。[实时对照](../windows/Rightpad.Face.PersonalReplay/LiveRightChecks.cs)使用 28 组、5,838 帧构造数字逐帧核对两路报告、两路可用状态、放松、参考和变化起点。64 次构造循环，建立参考平均 0.3731 毫秒，建立后每步平均 0.5450 微秒。仅为这批纯数字计算的测量，不能外推模型、相机、显示延迟或游戏开销。

[流程构造](../windows/Rightpad.Face.PersonalReplay/RightCourseChecks.cs)覆盖无信号、错侧、重复、延迟、无判断机会、跨界、覆盖不足、提示重排与跳过。[窗口及桥接](../windows/Rightpad.Face.PersonalTail/RightChecks.cs)通过 16 种流程，包括预览退出、失焦、停止、停顿、测量中断、位置漂移、开场超时、静默、关闭、释放失败、未确认与丢弃。已查看构造界面，[首页](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/home.png)、[右眼提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/right.png)、[信号亮起](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/pulse.png)、[小窗口左眼提示](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/left.png)、[跳过](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/skipped.png)、[回答](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/review.png)、[结果](C:/rightpad-artifacts/test-results/20261226-face-personal-p3s-r2/evidence/right/result.png)。第二轮仅结果图变化，已重新查看，其他六图与首轮逐文件一致。

[左眼构造](T10_P3S_LEFT_MECHANISM.md)通过，确认相同幅度和均值也可能有不同时间顺序。错峰眨眼及有序噪声同样会制造差异，不能据此作为本人判向条件。实际观察和使用体验仍需本人另行决定。若选择右眼短观察，先单独补齐核验过的真实入口和运行包，验证设备释放及不保存边界。不得把本次测试或旧凭据当成取景授权。
