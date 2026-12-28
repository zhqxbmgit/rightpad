# P3m 本机眼部曲线与离线核对

2026-12-26 · 本人选择 A 后，完成 [P3k 和 P3l](T10_PERSONAL_SEGMENTS_P3K.md) 各一场已保留资料的限定离线核对。本人回答、提示、缺测和旧规则结果原样保留。单眼验收仍为 DEF。未形成训练集，未训练，未接模拟或正式按键。没有再次取景，也没有改动日常输入。后续访问本人资料按当轮授权执行。

## 使用与资料保护

[窗口](../windows/Rightpad.Face.PersonalWindow/CurveWindow.xaml.cs)只用鼠标左键。默认选较新一场的第一段有效动作提示。上方切换场次和指标，底部挑片段，点曲线查看同一时刻的两眼读数。蓝色实线为本人左眼，橙色虚线为本人右眼。小旗标出对应算法的报告送达时刻，图下单列对照或提示后窗口内的报告。完整时间轴可查看提示前变化。已排除段置灰。未确认场次保留原提示，不转作方向标签。

- [开发入口](../tools/Invoke-Development.ps1) 的 TestFacePersonalCurves 仅构建数字回放和窗口，运行构造检查。ReadFacePersonalCurves 需另有个人资料访问授权，只接受按时间排列的两场已保留观察任务。先核对构造验证和包文件，再按每场开始标记及结束日志确定时间范围。各范围内文件创建时刻和解密头部时间都须符合。范围重叠、多个匹配、格式错误、缺场或过期均不能形成双场分析。
- [资料读取](../windows/Rightpad.Face.PersonalWindow/EyeVault.cs)和[页面选择](../windows/Rightpad.Face.PersonalWindow/CurveStudy.cs)使用原本机当前账户 DPAPI、权限和目录检查。只读模式不创建资料目录，不清理、不删改、不另存。沿用临时独占锁，加载后即释放，查看期间仍可用原资料管理窗口删除。窗口每秒检查所显示资料是否到期或原件已删，失效即关闭。以后本人重新打开时可看范围内仍有效的一场。7 天期限从各次保留起算，查看不会续期。到期清理仍由原资料管理和保存流程负责。
- [打包脚本](../tools/Test-FacePersonalCurves.ps1)核对两个项目共八个程序文件。个人汇总只在本次会话中查看，禁止重定向或写入通用证据。candidate 下 My-Eye-Curves.cmd 仅包含本机运行环境、程序位置及查询时段。曲线在内存绘制。普通截图、日志、文档与 Git 都不存本人逐帧数字、曲线、回答详情、文件标识、时序或分场统计。前后另核对两份加密原件的文件名、内容散列、长度及修改时间一致。

## 核对方法

1. [EyeCurves](../windows/Rightpad.Face.PersonalReplay/EyeCurves.cs)先调用已发布格式的 [AnalyzeSegments](../windows/Rightpad.Face.PersonalReplay/Segments.cs)。各完整段单独重置原三路回放，再用同帧同序重算，逐帧核对结果与状态，复核全段和无指令窗口计数。算法只读历史测量，提示和回答在回放外解释。旧算法、旧配对和源样本均不变。
2. 取帧时刻为曲线横轴，段内实际界面提示或自然对照起点为零。统计区间要求取帧不早于零，送达早于段末。前置变化保留在图上。仅在相邻两次都可用且间隔不超过 50 毫秒时累计覆盖。缺测断开，既不补零也不跨段连接。
3. 闭合分数、眯眼分数为官方模型历史测量。暗带、上下缘、内中外跨度和短时运动来自原 4K 局部分析。上下缘是图像亮暗边界，无法保证等于眼睑。模型间距按各眼宽归一，保留有符号投影。A 和 C 不能直接当成左右对称区域。每段前 3 秒使用原配对的完整参考帧。局部边缘显示相对参考的变化。初始光标取同眼分数上升和暗带变薄共同明显的位置，只用于浏览，不改变配对，不推断动作起点。
4. [原变化标记](../windows/Rightpad.Face.PersonalReplay/PersonalTrial.cs)使用各眼各量的中位数，变化要求至少为四分位距的三倍，并有最小值。闭合分数向上、暗带厚度向下，四项有任一越线即可开始。若分数门槛大于 100 或暗带门槛不大于 0，对应通道便无可能触发。工具显示这一原因，不截断或修改历史阈值。原配对仍要求本人确认、唯一完整变化、提示后 0.2 至 2 秒内起始且段内恢复。
5. [事件对照](../windows/Rightpad.Face.PersonalReplay/CurveReport.cs)分列取帧、送达、结束与重新就绪。检查第五版报告附近等长的 150 毫秒时段，包括自然对照，比较各自相对参考的左右变化差。按指标要求有足够数据，缺失不猜。这里用到报告后的数字，属于事后描述，不能直接用于实时决策。历史灯亮、无指令报告、配对候选、本人意图和实际按键分别对待。

## 结论与待办

下述离线分段建议已在 [P3n](T10_PERSONAL_SEGMENT_REVIEW_P3N.md) 完成对照，原配对结果保持不变。

真实资料中发现参考段波动可使原配对门槛超出可测范围。未配对不能推断本人没做。无指令报告也可出现强烈差异，且可能持续。单个峰值、左右分数差、局部边缘或延长计时均未证明能可靠区分意图。更值得核对的是各眼相对于自身的收窄、两眼跟随、短暂回睁与恢复全过程。重放中的提示至报告时长包含本人反应，不能当作识别延迟。自然观看没有逐次眨眼真值，不报告准确率。

若本人另行选择，优先在原资料有效期内对比独立的无方向变化分段。检查稳定参考的可达性，先找完整变化，再关联提示。保留未确认、无指令、多次变化、跨界和不完整状态。不得依照旧算法报告挑出符合提示的真值，不把下一步建议视作已授权实施。当前没有更改配对、训练、接键或重新取景任务。

## 隔离验证

[r1](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r1/evidence/curves-check.log)完成初版曲线和只读检查。[r2](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/curves-check.log)加入量程诊断、送达标记、等长时段对照及资料释放检查。两版仅构建数字回放与窗口，零警告、零错误，复测 P1、P2、P3a、P3b。构造用例核对提示与回答互换后回放完全相同，方向、重复报告、缺值、间隔、有符号投影、取帧和送达时钟、门槛不可达、账户加密、范围歧义、过期拒读、只读禁写及主动删除后的有效性检查。

已核对 r2 构造界面 [总览](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/sample-pattern/overview.png)、[局部缺测](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/sample-pattern/edges.png)、[小尺寸间距](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/sample-pattern/gaps.png)、[未确认和已排除](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/sample-pattern/uncertain.png)和[自然观看](C:/rightpad-artifacts/test-results/20261226-face-personal-p3m-r2/evidence/sample-pattern/natural.png)。这些截图全部为构造内容。
