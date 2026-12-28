# 右手单指运动测量

2026-12-18 开发的独立 Windows 工具。[新版程序](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/candidate/Release/Rightpad.FingerStudy.exe) · [源码](../tools/Rightpad.FingerStudy/) · [八方向首页](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/evidence/directions-home.png) · [左上引导](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/evidence/directions-cue.png) · [原六项版本](C:/rightpad-artifacts/test-results/20261218-finger-study-r4/candidate/Release/Rightpad.FingerStudy.exe)

**已完成本人三轮六项、五轮八方向、六轮日常鼠标移动、六轮标准摇杆模拟。** [第四阶段操作](#第四阶段标准摇杆模拟)、[前两轮标准摇杆结果](#两轮标准摇杆结果)、[第三轮不费力测量](#第三轮标准摇杆不费力测量)、[第四轮舒适行程](#第四轮舒适行程测量)、[第五轮短行程](#第五轮困难方向短行程测量)和[第六轮四方向](#第六轮四方向舒适行程测量)。八方向第五轮单独标记为「不刻意费劲」。桌面测量看[前三轮结果](#三轮日常移动结果)、[第四轮左上与右下](#第四轮左上与右下)、[第五轮不同距离](#第五轮不同距离)、[第六轮短距离重复精度](#第六轮短距离重复精度)。[用户描述](USER_PREFERENCES_AND_WORKFLOW.md#右手单指的舒适活动范围)见长期操作条件。方向、距离与提示时间均为当次观察，未调整摇杆或日常鼠标。工具不随系统启动。本次授权和设备状态仅适用于本次测量。

**独立测量工具。** [个性化标准摇杆 V2-A](#v2-a-个性化摇杆推幅响应) · [顺序 A](C:/rightpad-artifacts/test-results/20261218-finger-stick-r10/candidate/Release/个性化标准摇杆模拟器-V2-A-顺序A.lnk) · [顺序 B](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/candidate/Release/个性化标准摇杆模拟器-V2-A.lnk)。已完成[第一轮 B](#第一轮-v2-a-个性化分档测量)和[第二轮 A](#第二轮-v2-a-个性化分档测量)，两轮共用所有手感参数。

**V1 测量基线。** [个性化标准摇杆模拟器](#个性化标准摇杆模拟器) · [专用快捷方式](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/candidate/Release/个性化标准摇杆模拟器.lnk) · [第一轮](#第一轮个性化分档测量)和[第二轮个性化分档测量](#第二轮个性化分档测量)已完成。

## 标准右摇杆体验版

2026-12-18 已完成独立 Windows 接收器候选 `20261218-v2a-standard-r2`。[体验说明与源码](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/v2a-stick-01/V2A.md) · [候选目录](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/candidate/Release/) · [源码归档](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/v2a-source.zip) · [产物核验](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/v2a-verified.json)。本轮没有切换接收器、更新手机或登记游戏。体验前由执行者按[交接](NEW_CHAT_HANDOFF.md#43-运行实例与控制恢复)落实当次授权与独立恢复保护，不能与日常版并行启动。

用户接受标准摇杆，关注日常游戏中的运镜、瞄准和舒适度，无需把停圈成绩作为游戏验收条件。此版冻结 V2-A 的手机像素行程、方向插值和推幅曲线，直接输出同一虚拟手柄的右摇杆。未增加方向纠正、滤波或游戏死区补偿。普通 M 临时让出前进，在指定游戏前台点一次进入，电脑顶部有[提示条](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/stick-badge.png)。小米每笔以落指为中心，偏移后停住持续保持，松手回中。三星先按住 MOVE 时，小米下一笔用于选向。再按 M 或切出游戏回到鼠标，回到游戏不自动进入。

[首次回归](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r1/evidence/windows-tests.log)的一个测试误用多样本抬手包，已保留拒收检查并修正合法输入。[最终回归](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/windows-tests.log) 974/974 通过。[四轮旧记录回放](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/v2a-replay.log)经过触点解码、路由和模拟输出，4,173 条报告、96 次回中，无鼠标事件，单轴最大偏差 2/32767。[窗口身份检查](C:/rightpad-artifacts/test-results/20261218-v2a-standard-r2/evidence/target-check.log)仅用了独立测试进程与模拟对象。真实手机坐标、手柄输出、游戏内起转与持续运镜、Steam Input、提示切换和原生辅助瞄准待实测。

### V2-A 首次实机体验反馈

2026-12-18 在《地平线 西之绝境》中试用上述独立接收器，之后[已恢复日常原版](C:/rightpad-artifacts/test-results/20261218-v2a-standard-live01/final.json)。本人反馈「难以控制，过于灵敏」，最明显的是「已经在转了，稍微动一下就忽快忽慢」。后续优先评估持续运镜时小幅变动对速度的影响。起转、转向、停转、辅助瞄准与 UI 表现没有单独验收。

**解释用算例。** 按 [V2-A 源码](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/v2a-stick-01/windows/Rightpad.Receiver/PersonalViewStick.cs)，正右满推 10 手机像素，在 4 到 5.5 像素区间每增加 1 手机像素，杆量增加 13 个百分点。向右推 4.85 和 5.23 手机像素分别约为 45% 和 50%。复算[前一天水平普通视角记录](C:/rightpad-artifacts/test-results/20261217-hfw-curve-01/evidence/curve-10876.log)第 37、41 次正向输入，取 400 至 1600 毫秒内完整且通过质量检查的保持样本，各 38 条，以净画面位移绝对值除以覆盖时间，分别约 116 和 310 画面像素/秒。这个算例说明局部灵敏度可能偏高。它不能还原本次手指实际波动，也不能推断其他游戏或方向的响应。尚未修改参数。

### V3-A 标准右摇杆独立体验版

2026-12-18 从已核验的 V2-A 归档创建独立副本 `20261218-v3a-standard-r1`。[体验说明和独立源码](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/v3a-stick-01/V3A.md) · [候选目录](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/candidate/Release/) · [源码归档](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/evidence/v3a-source.zip) · [归档核验](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/evidence/v3a-verified.json)。本轮仅开发和隔离验证，未切换接收器、更新手机、登记游戏或调整 Steam Input。

根据本人反馈「已经在转了，稍微动一下就忽快忽慢」，扩大水平及右上、左下方向的满推行程，所有方向均从落指点线性推到满幅。候选选择左右 20、右上和左下 30 个手机像素，上下仍为 7，左上 4，右下 5.5。保留方向插值、静止保持、松手回中、M 切换、FN 退出优先、三星 MOVE、鼠标路径和异常退出机制。版本提示与游戏窗口登记目录独立。

[两版映射对照](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/evidence/v2a-v3a-mapping.csv)从正右 50% 推幅回收 0.54 手机像素，V2-A 降至 42.98%，V3-A 降至 47.30%。若历史水平起转门槛仍为 38%，正右起转所需距离约从 4.31 增至 7.60。线性只针对固定方向，转向仍可能改变推幅。例如向上推 3.5 像素，从正上向右偏 10°，保持距离时 V3-A 推幅从 50% 降至约 35.34%。这些数值描述手柄输出，实际手感、起转和变速待本人验收。

[完整回归](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/evidence/windows-tests.log) 976/976 通过，含 27 项摇杆检查。[四轮分档和五轮自然滑动回放](C:/rightpad-artifacts/test-results/20261218-v3a-standard-r1/evidence/v3a-replay.log)共 136 笔、7,131 条报告，136 次回中，无鼠标事件。相对以整数坐标差独立计算的 V3-A 预期，模拟手机浮点坐标回放的单轴最大偏差为 3/32767。

## 本人测量记录

第一阶段共 18 条有效接触。[第一轮](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy/20261218-152035-046-8f2dd9a0) · [第二轮](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy/20261218-152224-288-a21e7741) · [第三轮](C:/Users/zhq/AppData/Local/rightpad/FingerStudy/20261218-152529-819-61a7d715) · [向右轨迹图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-three-rounds.png)。第 3 项自然向右时分别向上偏 15.7°、14.9°、16.3°。三轮中已有偏移的向右动作都能在保持提示前观察到上偏。18 个保持统计段中 17 个没有坐标更新，余下一次最大偏离约 0.34 个手机像素。不能推断真实手指绝对静止，也没有证据表明偏角总是固定。

第二阶段[重开后第一轮](C:/Users/zhq/AppData/Local/rightpad/FingerStudy-Directions/20261218-153203-653-6146230f)共 8 条有效接触、366 条报告。[本人八方向轨迹图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-153203.png)。每项只做一次，不代表最大活动范围或普遍成功率。表中均为从落指到提示保持前最后一个报告点的净位移，单位为估算的手机像素。

| 提示方向 | 横向 | 纵向 | 直线距离 |
|---|---:|---:|---:|
| 右 | 右 50.9 | 上 19.2 | 54.4 |
| 上 | 右 1.5 | 上 10.9 | 11.0 |
| 右上 | 右 40.1 | 上 22.6 | 46.0 |
| 左上 | 左 12.7 | 上 2.3 | 12.9 |
| 左 | 左 42.2 | 下 19.8 | 46.6 |
| 下 | 左 13.3 | 下 18.1 | 22.4 |
| 左下 | 左 60.1 | 下 34.2 | 69.1 |
| 右下 | 右 11.8 | 下 1.2 | 11.8 |

对比从落指点到首次达到约 5、10、20、40 像素的实际采样点的方向。左与左下的夹角依次为 20.1°、16.6°、13.1°、6.8°，终点只差 4.5°。右与右上依次为 6.7°、6.1°、9.1°、9.0°，终点差 8.8°。实际采样可能略超指定距离，夹角由未舍入坐标计算。右下开始时一度右上，随后才向下。仅凭起步方向或终点角度都可能误判意图。建议后续重点核对这些易混方向的重复性，暂不固定方向阈值。

### 八方向第二轮（2026-12-18）

[第二轮原始记录](C:/Users/zhq/AppData/Local/rightpad/FingerStudy-Directions/20261218-153629-683-77f51a01) · [两轮轨迹对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-compare-153629.png)。第二轮八项均完成，448 条报告的 JSON 与 CSV 已核对。5 项保持统计段内没有新坐标，其余 3 项最大偏离分别为左上 0.06、下 0.48、左下 0.67 个估算像素。

向右和向右上第一次达到约 5 像素的实报点夹角仅 0.37°，约 10 像素时为 4.3°，终点为 15.3°。向左和向左下在这三个位置的夹角分别为 21.0°、18.3°、12.9°。右上两次直线距离为 46.0、45.4 像素，方向为水平向右偏上 29.5°、31.2°。向下则从第一轮左 13.3、下 18.1 变为第二轮右 5.3、下 6.6，横向偏移换边。尚无依据给向下设置固定的左右补偿，也不宜在起步时锁定方向。

### 八方向第三轮与三轮对照（2026-12-18）

[第三轮原始记录](C:/Users/zhq/AppData/Local/rightpad/FingerStudy-Directions/20261218-153906-960-488e39e3) · [三轮八方向轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-compare-153906.png) · [右与右上起步对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-right-vs-diagonal-153906.png)。第三轮八项完成，681 条报告已逐条核对 JSON 和 CSV 的动作、时间与坐标，三轮八方向共 24 项、1,495 条报告。

| 观察值 | 第一轮 | 第二轮 | 第三轮 |
|---|---:|---:|---:|
| 右上，直线距离（估算手机像素） | 46.0 | 45.4 | 228.9 |
| 右上，相对水平向右的仰角 | 29.5° | 31.2° | 29.8° |
| 右与右上，首次达到约 40 像素时的方向差 | 8.99° | 14.08° | 0.34° |
| 右与右上，提示保持前的方向差 | 8.8° | 15.3° | 5.6° |
| 左与左下，首次达到约 5 像素时的方向差 | 20.1° | 21.0° | 18.3° |
| 左与左下，提示保持前的方向差 | 4.5° | 12.9° | 6.4° |

各距离取首次达到或超过该距离的真实报告。第三轮「右」和「右上」刚达到约 10、20、40 像素时分别仅差 0.41°、0.21°、0.34°。两条起步轨迹几乎重合，仅靠起步角度锁定意图可能误判。三轮左与左下起步时都比终点更容易区分，仍需更多依据才能判断稳定性。

第三轮 4 个保持统计段没有新坐标，其余 4 项最大偏离分别为右上 3.61、左 0.33、下 1.16、左下 1.34 个估算像素。向下本身只移动约 5.81 像素，保持段的 1.16 像素约为该行程的五分之一。短行程若放大会同时放大保持时的变化。提示未必等同于手指实际停止，不据此认定漂移原因。没有启用方向补偿或修改产品。

### 八方向第四轮与落指位置对照（2026-12-18）

[第四轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Directions/20261218-154223-196-523e3a06) · [四轮轨迹对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-compare-154223.png) · [保留实际落指位置的对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-landings-154223.png)。第四轮 8 项均完成，675 条报告已核对 JSON 和 CSV。四轮八方向累计 32 项、2,170 条报告。日常接收器未重启，测量已停止。

用户不确定第三轮行程变化的原因。用各次 DOWN 坐标按手机屏幕尺寸换算，第三、四轮向右的落点相距约 5.1 像素，直线行程分别为 138.7 和 155.3 像素。第一、四轮向左落点相距仅 3.1 像素，行程却分别为 46.6 和 152.8 像素。第三、四轮向上落点相距约 116.9 像素，行程为 6.4 和 50.3 像素。落点确有变化，无法单凭位置解释行程差别，也不能推断是否刻意改变了姿势、距离或用力程度。

第四轮右和右上首次达到约 10、20、40 像素的实报点夹角依次为 0.49°、0.51°、1.51°，提示保持前为 4.83°。左与左下首次达到约 5 像素时只差 5.93°，小于前三轮的 18.3° 至 21.0°，终点只差 1.70°。前三轮观察到的左侧起步差异并不固定。保持统计段内 3 项没有坐标更新，有更新的 5 项中最大偏离为向左的 2.43 像素。这些记录不足以确定锁向阈值或固定行程。

### 左上和右下的操作限制（2026-12-18 本人补充）

用户明确说明，向左上和右下都很困难，只能刻意挪一点点。四轮中，左上提示下从落指到保持提示前的直线距离约为 6.0～12.9 个手机像素，右下约为 4.5～14.6 个手机像素。这些是当次实际位移的长度，包含偏离提示方向的分量，不能推断日常舒适行程、最大能力或能稳定控制的速度档位。

评估位置式摇杆时，要检查这点微小位移能否让镜头朝想要的方向起动，是否还能细调、保持和停住，以及其他方向的自然偏移会不会被误放大。避免要求通过反复抬指来补足推杆距离。尚未确定增益、死区或方向补偿参数。

### 八方向第五轮 · 不刻意费劲（2026-12-18）

[第五轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Directions/20261218-155102-522-45378ca5) · [全部轨迹和短距离放大图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-directions-relaxed-155102.png)。用户开始前明确说「这次我不会刻意费劲」。前四轮用力程度未统一记录。开始时测量窗口最小化、失焦，未保存项目。恢复并最大化后完成 8 项，右下提前抬手的尝试未计入。已核对 JSON 与 CSV 共 788 条报告。五轮八方向累计 40 项、2,958 条报告，工具已停止读取。

从落指到提示保持前，按估算手机像素计算。表中方向是电脑给出的提示，横纵位移是实际移动，距离是起点到末点的直线距离。

| 提示 | 横向 | 纵向 | 距离 |
| --- | ---: | ---: | ---: |
| 右 | 右 161.34 | 上 82.47 | 181.20 |
| 上 | 右 9.81 | 上 10.29 | 14.22 |
| 右上 | 右 111.13 | 上 64.44 | 128.46 |
| 左上 | 左 1.88 | 上 2.95 | 3.50 |
| 左 | 左 141.17 | 下 101.12 | 173.65 |
| 下 | 右 2.05 | 下 2.88 | 3.54 |
| 左下 | 左 158.15 | 下 111.05 | 193.24 |
| 右下 | 右 2.69 | 下 0.39 | 2.72 |

左上、右下均短于各自前四轮记录。右下的向下分量仅约 0.39 像素，短行程的角度容易受微小变化影响。两项保持统计段内均无坐标更新。右与右上首次达到约 40 像素的实报点夹角仅 1.05°，左与左下在提示保持前的末点方向相差约 0.54°。仅按距离放大仍难区分这些提示。每项只有一次有效样本，不据此推定稳定可控范围、用力程度的影响或摇杆参数。

## 第三阶段日常鼠标移动

2026-12-18 用户提出由电脑指定屏幕位置，自己用日常方法移动鼠标。观察每个目标需要几次落指、每一段往哪边走、抬指后在哪里重新落下、何时反向或做最后的微调。和前两阶段单次滑动分开统计。

[准备页](C:/rightpad-artifacts/test-results/20261218-finger-targets-r2/evidence/target-home.png) · [目标页](C:/rightpad-artifacts/test-results/20261218-finger-targets-r2/evidence/target-live.png) · [离线测试](C:/rightpad-artifacts/test-results/20261218-finger-targets-r2/evidence/tests.log) · [构建](C:/rightpad-artifacts/test-results/20261218-finger-targets-r2/evidence/build.log) · [文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-targets-r2/evidence/files.json)。独立候选 r2 零警告、零错误，119 项检查通过，含合成的多次落指、过冲返回、跳过、失焦后继续、手机前台异常。真人结果另记。

用户要求更换目标位置。独立工具 r3 保留原布局 `--targets`，新增 `--targets-b`，在新位置按相同的圆心间距覆盖八个方向。省略参数仍可使用八方向和原六项。下列命令只打开准备页。[r3 构建](C:/rightpad-artifacts/test-results/20261218-finger-targets-r3/evidence/build.log)零警告、零错误，[140 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-targets-r3/evidence/tests.log)含两种布局、不同窗口尺寸、失焦暂停及继续、跳过和文件布局标记。[文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-targets-r3/evidence/files.json)已核对。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-targets-r3\candidate\Release\Rightpad.FingerStudy.exe' --targets-b
```

1. 小米保持 rightpad 在前台。点「开始测量」，用普通触控板把鼠标移到起点。起点不计入结果。随后一次只显示一个圆圈，不提示滑动方向，不画路线，不移动鼠标。
2. 像日常使用一样移动，可抬指、换落点、分段、绕路、回调和休息。到圈内松手，光标在圈内连续约 450 毫秒即可，无需点击。手指仍按住或未收到完整接触时不计为完成。
3. 圆半径 28 个 Windows 逻辑单位，逐项换算为桌面像素。原布局的斜向比水平和垂直距离长，新布局的圆心间距相等。跳过后下一段可能变化，以实际起始光标和目标中心为准。暂停、失焦、移动或缩放窗口、连接异常会停止读取，已存项目保留。同一窗口继续会先回到参考起点。跳过项无轨迹文件。
4. 每项确认手机前台后写入 `%LOCALAPPDATA%\Rightpad\FingerStudy-Targets\轮次\序号.json`。真人来源为 `Xiaomi14-cursor-v1`，合成来源为 `synthetic-target-v1`。含小米触点、屏幕换算参数、目标、光标、落指次数、起点至目标中心距离、光标采样路径长度、首次进圈时间、进入次数和总时长。总时长含反应、休息和确认停留。

光标定时读取，目标间隔 12 毫秒，固定位置保留首尾。实际间隔受调度影响，可能漏掉短折返。触点与光标共享本次读取的电脑单调时钟，手机另存内核时间。ADB 送达与日常鼠标处理延迟不同，不能逐帧强行配对。Windows 光标坐标向下为正。手指每次重新落下的位置变化不能作为滑动距离累加。桌面轨迹不能直接换算摇杆参数或游戏镜头速度。

### 三轮日常移动结果

2026-12-18 原始记录为[第一轮](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-160218-912-5b30153a)、[第二轮](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-160254-752-5924d52b)、[第三轮新位置](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-160734-574-7ccc2e41)。已核对 24 个目标、43 次完整落指、2,369 条触摸报告、1,687 个已保存光标点。逐项检查来源、时间、接触顺序、与前一项的光标连续性、入圈和停留、路径长度与记录汇总。三轮分别 16、12、15 次落指，均完成 8 项。工具显示已停止读取，日常接收器未切换。

[逐笔回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-targets-160218/replay.html) · [光标路线总览](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-targets-160218/cursor-routes.png) · [右下与向下首笔对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-targets-160218/first-contacts.png) · [24 个目标](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-targets-160218/targets.csv) · [43 次触摸](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-targets-160218/touches.csv)。导出表的绝对坐标向右、向下为正，净位移以右、上为正。手机坐标为估算手机像素，光标坐标为桌面像素。

前两轮按右、左上、下、左下、上、右下、右上、左的顺序。第三轮换为右下、右、上、左上、左、左下、下、右上，圆心间隔约 606 桌面像素。三轮目标半径均为 56 桌面像素，上一项结束时光标在圈内的实际位置会影响下一项距离。r2 文件无 Layout 字段，r3 以 original-v1 或 equal-v1 区分。比较时按方向配对，不能按项目序号直接对齐。

| 目标 | 三轮落指次数 | 光标路径倍数（第一、二、三轮） |
| --- | --- | --- |
| 右上 | 1、1、1 | 1.01、1.01、1.00 |
| 左下 | 1、1、2 | 1.14、1.06、1.09 |
| 右下 | 2、3、2 | 4.19、4.52、4.26 |
| 左上 | 4、2、3 | 3.93、2.70、3.97 |
| 下 | 2、1、2 | 3.83、4.03、4.02 |
| 上 | 3、2、1 | 3.05、2.14、5.87（触边） |
| 右 | 1、1、1 | 1.55、3.79、1.00 |
| 左 | 2、1、3 | 2.88、1.72、2.06 |

路径倍数用光标各采样点间的路程之和除以实际起点到最终停点的直线距离。越接近 1 越直，只反映路线。文件里的 DirectPx 指向圆心，不能直接替代上述分母。

- **右下。** 用户确认，先向右上再向左下折回是日常做法。三个样本的头两笔都在单次接触中完成这样的折返。按第一笔最靠右的点分段，第一、二、三轮第一笔最终分别向右 13.16、10.83、9.57，向下 18.62、17.65、18.02。第三轮第一笔先向右 53.82、向上 12.55，再向左 44.25、向下 30.57。第二次落指相对第一次抬指分别上移 21.0、19.9、13.8，空中的换位不计入滑动。
- **正下及相近起步。** 三轮正下首笔也先向右上再折回，净横移分别仅向左 4.00、1.11、0.15。第二轮右、下、右下首笔首次到达至少 10 个估算手机像素时，实报点相对落指角度为 24.51°、24.08°、24.72°（右为 0°，向上为正）。不能用起步角度直接锁定目标，也不能把折返一概消掉。
- **触边。** 用户确认有时会主动靠屏幕边缘折回。第三轮向上有 3 个连续光标点位于右边缘 X=3839，Y 从 590 到 418。手指净向右 18.54、向上 25.41 个手机像素，光标却净向左 32、向上 518 个桌面像素。该次单独标记，不能用它拟合常规位移比例。尚无法仅凭记录确定每次碰边的主观意图。
- **研究限制。** 每个方向只有三次，布局变化同时改变顺序和距离。桌面允许先离开目标方向再折回，位置式右摇杆在折回前已经可能控制镜头朝另一侧转动。评估时需要分别看起动、折返中的偏移、保持和微调。当前没有方向识别、游戏参数或摇杆手感结论。

### 第四轮左上与右下

2026-12-18 用户要求专测困难方向。独立工具 r4 的 `--targets-diagonal` 布局以右下为不计分起点，交替移向左上、右下各四次。Layout 为 `nw-se-v1`，保留前两种布局和原有六项、八方向。圈半径仍为 28 个逻辑单位，圈内松手停留约 450 毫秒。测量窗口和缩放与第三轮相同，两圈中心在桌面坐标 (1706, 816)、(2134, 1245)，相距约 606 像素。若跳过，下一次实际位移方向须单独核对。[构建](C:/rightpad-artifacts/test-results/20261218-finger-targets-r4/evidence/build.log)零警告、零错误，[160 项离线验证](C:/rightpad-artifacts/test-results/20261218-finger-targets-r4/evidence/tests.log)包括三种布局、暂停恢复、跳过和标记。只构建独立工具，未改日常接收器或手机。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-targets-r4\candidate\Release\Rightpad.FingerStudy.exe' --targets-diagonal
```

[本轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-161519-106-336c7327) · [第四轮逐笔回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-nw-se-161519/replay.html) · [第四轮光标分笔图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-nw-se-161519/nw-se-routes.png) · [四轮困难方向首笔对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-nw-se-161519/at-ten-and-lift.png) · [8 个目标](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-nw-se-161519/targets.csv) · [19 次落指](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-nw-se-161519/touches.csv)。

第四轮 8 项全部完成，19 次落指、951 条触摸报告、595 个已保存光标点。桌面目标四轮合计 32 项、62 次落指、3,320 条报告、2,282 个光标点。逐项核对来源、触点顺序、时间、圈心与停留、路径长度及汇总。每项只记录到一次进圈，未观察到触边。工具显示已停止读取。

| 方向 | 项号 | 依次落指次数 | 首次进圈时间中位数 | 光标路程相对起终点直线距离的倍数中位数 |
| --- | --- | --- | --- | --- |
| 左上 | 1、3、5、7 | 3、2、3、2 | 2.46 秒 | 4.15 |
| 右下 | 2、4、6、8 | 2、3、2、2 | 2.29 秒 | 4.31 |

分笔时以抬指和下一次落指的电脑接收时刻中点切分光标。每个间隔中点两侧的相邻光标记录相同，改用抬指后 45 毫秒和下次落指前 45 毫秒也得到相同停点。下列数据采用桌面像素。

- 左上四次第一笔光标净向上 406、398、340、296，横向分别为右 256、右 86、右 20、左 112。后续净向左 688、518、432、300。可见部分动作先接近目标高度，再补水平距离。
- 右下四次中，后三次首笔有明显的右上再向左下折返。第 2 项首笔净向左 176、向下 280，第二笔才出现大幅折返，净向右 580、向下 118。因此前三轮反复出现的顺序并不固定。
- 将四轮桌面测量的左上、右下各 7 项按目标方向合并。每项第一笔首次离落点至少 10 个估算手机像素的实报点，14 次都位于右上或左下，其中 11 次的上下方向与目标相反。按第一次抬指相对落点的净位移，14 次上下方向均与目标一致，9 次左右方向也一致。这是两个时刻的位置对照。更早的 2 至 5 像素内部分样本曾位于目标象限，不能泛化成每个时刻都反向。固定交替的两类目标不足以证明已能实时识别任意方向。

### 第五轮不同距离

2026-12-18 日常鼠标移动第五轮，首次比较左上与右下五档距离。独立工具 r7 以 `--targets-distance` 打开，Layout 为 `nw-se-distance-v1`。只在这个布局按每项目标出现时的实际光标位置计算新圆心，沿 45° 对角线交替向左上、右下，依次为 200、100、50、200、400、50、100、400、600、600 个桌面像素。实测均与计划距离相符。测量圈半径统一为 22 桌面像素，避免原来的 56 像素半径覆盖 50 像素起点。第一处起点及预计越界后的备用起点半径 40 像素，不计分。不会移动光标。保留原三套目标、原六项、八方向。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-targets-r7\candidate\Release\Rightpad.FingerStudy.exe' --targets-distance
```

[r5 隔离测试](C:/rightpad-artifacts/test-results/20261218-finger-targets-r5/evidence/tests.log)遗漏越界后重新到起点，[r6](C:/rightpad-artifacts/test-results/20261218-finger-targets-r6/evidence/tests.log)离线截图后未恢复模拟窗口大小。修正测试流程后 [r7 构建](C:/rightpad-artifacts/test-results/20261218-finger-targets-r7/evidence/build.log)零警告、零错误，[193 项检查](C:/rightpad-artifacts/test-results/20261218-finger-targets-r7/evidence/tests.log)通过。未改动日常程序或输入参数。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-162120-503-02312a38) · [每笔回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-distance-162120/replay.html) · [五档光标路线对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-distance-162120/distance-routes.png) · [目标表](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-distance-162120/targets.csv) · [触摸表](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-distance-162120/touches.csv)。十项都完成，共 15 次落指、760 条触摸报告、613 个已保存光标点。逐项核对方向、实际距离、半径、来源、时间和入圈结果。分笔仍按相邻抬指与落指接收时间中点切分。第 10 项抬指后约 48 毫秒光标还有更新，本轮验证改在间隔两端各向内 65 毫秒复核，均与中点位置一致。结束后已停止读取。

| 起点到圈心（桌面像素） | 左上落指次数 | 右下落指次数 | 左上手指总路程 | 右下手指总路程 |
| ---: | ---: | ---: | ---: | ---: |
| 50 | 1 | 1 | 4.92 | 1.75 |
| 100 | 1 | 1 | 10.77 | 6.29 |
| 200 | 1 | 1 | 16.17 | 20.04 |
| 400 | 3 | 2 | 43.63 | 86.71 |
| 600 | 2 | 2 | 138.36 | 139.33 |

手指路程为估算手机像素，不计抬指换位。用户确认本次近距离移动「比较自然，不怎么费力」。50 像素右下手指净右 1.20、下 1.27，光标净右 24、下 26，已在圈内。100、200 像素两向均在一次接触内转向。400 像素两向各进圈两次。600 像素两向第一笔光标均主要完成纵向移动，第二笔主要补横向。之前远距离下观察到的起步方向不能直接套到短距离。每个方向和距离仅一次，目标宽度相对距离的比例不同。不能推定固定分界、连续保持能力或摇杆死区。

### 第六轮短距离重复精度

2026-12-18 独立工具 r8 的 `--targets-precision` 模式。Layout 为 `nw-se-precision-v1`。左上、右下各测 50、100、200 桌面像素，预先混排三组，每组每个组合各一次。从实际起点确定 45° 目标。半径从上一轮 22 缩到 16 桌面像素。[编译](C:/rightpad-artifacts/test-results/20261218-finger-targets-r8/evidence/build.log)零警告、零错误，[264 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-targets-r8/evidence/tests.log)通过，保留既有各模式。入口只打开准备页。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-targets-r8\candidate\Release\Rightpad.FingerStudy.exe' --targets-precision
```

起点松手后开始。进入小圈时保持单指接触，连续约 180 毫秒后开始 1 秒观察，完成时显示「可以抬手」。无 MOVE 仍属有效接触。中途出圈、抬指或光标采样间隔超过 150 毫秒会终止当前观察。Holds 记录观察起止的电脑单调时间及结果。提前抬指后在圈内停留 450 毫秒也可完成定位，单独核对是否有完整保持。若松手后落在圈外则可补滑。此模式保留静止时的光标采样，其他布局仍按原规则压缩静止段。

[本轮原始数据](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Targets/20261218-162636-851-223dac18) · [按提示和抬指回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/replay.html) · [18 项光标路线](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/paths.png) · [四次出圈放大图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/release.png) · [目标表](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/targets.csv) · [逐笔触点汇总](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/touches.csv) · [保持记录](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-precision-162636/holds.csv)。

用户反馈费劲的是「松手时容易把光标带偏」和「进圈前的最后一点微调」。18 项均完成，跳过 0 项。共 22 次落指、1,345 条触点报告、6,094 个光标样本。逐项核对来源、方向、距离、接触顺序、时间、入圈及保持记录。22 笔各有一次完整保持。已停止读取，日常接收器未切换。

| 方向 | 距离 | 只落指一次完成 | 首次完整保持前出圈再进入 | 首次提示后出圈并补滑 |
| --- | ---: | ---: | ---: | ---: |
| 左上 | 50 | 3/3 | 0 | 0 |
| 右下 | 50 | 1/3 | 2 | 2 |
| 左上 | 100 | 2/3 | 1 | 1 |
| 右下 | 100 | 2/3 | 1 | 1 |
| 左上 | 200 | 3/3 | 0 | 0 |
| 右下 | 200 | 3/3 | 1 | 0 |

- 第 1、7、12、16、18 项在首次完整保持前进圈后又出圈。第 1、3、7、16 项首次完成保持后出圈，需第二笔。两组重叠 3 项。14 项一次落指完成。距离短不保证更容易。
- 只取每项第一次完整保持，14/18 没有收到新的手机触点坐标，11/18 的光标采样位置未变。相对保持起点最大偏离的中位数为 0 桌面像素，最远一次为 14.56。无新坐标不能证明手指绝对静止。保持窗口只在进圈后开始，位置稳定性不能代替摇杆速度稳定性。
- 四次补滑在「可以抬手」时距离圈心 8.7、12.2、8.5、15.6 个桌面像素，第一次松手停稳后为 33.5、58.7、25.5、53.2，补滑后为 6.8、3.0、3.6、3.5。按两笔之间的时间中点取停点，换用抬指送达后 65 毫秒和下一笔前 65 毫秒复核，位置相同。四次均观察到抬指前的触点位移。ADB 接收和鼠标处理有时差，不单凭时序推断原因。
- 与第五轮相比，目标尺寸、停留指令和顺序同时变化。每个组合只有三次，不能把次数比当作长期成功率或据此直接确定死区。没有改动日常输入或启用抬指过滤。

## 第四阶段标准摇杆模拟

2026-12-18，独立窗口 `--stick`。只读竖屏小米 14 触点，白点显示标准位置式摇杆的模拟推幅和方向。使用者看电脑上的绿圈，在普通触控板上单指操作，不用点击。桌面鼠标仍由日常接收器控制，模拟不读取光标、不抓画面、不生成鼠标、键盘或 Xbox 输出。未改正式接收器、Android、Steam Input、游戏或日常设置。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r1\candidate\Release\Rightpad.FingerStudy.exe' --stick
```

入口打开准备页。点开始后先松手，出现绿圈再落指。每笔落指建立固定原点，右正上正，不旋转。以两轴分别换算的手机像素计算位移向量，除以 12.5 与当前位移长度两者中的较大者。满行程固定为 12.5 个估算手机像素，超出圆周只限幅，抬指立即回中。模拟无死区、无平滑、无方向吸附。第六轮日常鼠标测量中，三种距离首次保持时的手指净位移约 2.5、5、10 手机像素，故选这些量级作为观察点。满行程只用于这次实验。

- 共 12 项。前 8 项分别向右上、右、左上、下、左下、左、右下、上推到 40%。后 4 项向右上、左上、右、右下，每项保持连续接触，依次跟随 20% → 80% → 20% 三个目标。先说明换圈，看到「可以抬手」再松开。任何时候费力都可以抬指或跳过。
- 绿圈半径为满行程的 10%，按白点到圈心的二维距离判定。连续进圈约 180 毫秒后，固定观察约 2 秒，期间出圈不重计。静止没有 MOVE 仍正常计时。8 秒仍未稳定进圈就提示松手。提前抬指和超时单独保留，不补造后续目标或样本。已完成观察和观察期内始终留在圈内分开核对。
- 失焦、断连、界面更新严重中断或前台校验失败会暂停。点继续从当前未保存项重来。每项保存一个 JSON，包含原始触点、单调时钟提示、观察区间及结果。真人标记 `Xiaomi14-stick-v1`，离线标记 `synthetic-stick-v1`。主统计按电脑接收时间，沿用上一读数到下一条报告，抬指前的短时变化另用手机时钟核对。两轮相对落指的到达偏差绝对值最大约 21.7 毫秒，不包含固定传输延迟。提示时刻与实际看到提示可能有差异。
- [构建记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r1/evidence/build.log)零警告、零错误。[305 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r1/evidence/tests.log)通过，覆盖整轮模拟触点、居中、限幅、静止、离圈保留、提前松手、超时、暂停续测、断连和已有模式。[界面样例](C:/rightpad-artifacts/test-results/20261218-finger-stick-r1/evidence/stick-hold.png)使用模拟数据。[候选文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-stick-r1/evidence/files.json)。

### 两轮标准摇杆结果

[第一轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick/20261218-163633-592-5a4f6e06) · [第二轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick/20261218-163948-256-822f0abd) · [两轮交互回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/replay.html) · [第一轮八方向](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163633/directions.png) · [第一轮换圈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163633/changes.png) · [第二轮八方向](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/directions.png) · [第二轮换圈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/changes.png) · [抬指前 200 毫秒](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/release.png) · [各段统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/stages.csv) · [松手统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/release.csv) · [相对轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-163948/trace.csv)

| 2026-12-18 | 记录项数 | 触点报告 | 八方向完成 | 连续换圈完成 | 完整观察段 | 整段在圈内 | 提示后出圈 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 第一轮 | 12 | 783 | 8/8 | 3/4 | 18 | 18/18 | 1/11 |
| 第二轮 | 12 | 830 | 8/8 | 4/4 | 20 | 20/20 | 3/12 |

每项只落指一次。两轮顺序和行程一致。第一轮第 9 项右上第一段保持完成，第二个圈呈现约 0.91 秒后抬指，第三段未呈现。用户确认「没看清换圈或提示」。第二轮已提前提醒换圈，右上三段顺利完成。两轮共计划 40 段，实际呈现 39 段，38 段完整。

| 第二轮同一笔换圈 | 近圈平均推幅 | 远圈平均推幅 | 收回后平均推幅 | 换至远圈到开始保持 |
| --- | ---: | ---: | ---: | ---: |
| 右上 | 24.8% | 78.5% | 22.9% | 1.62 秒 |
| 左上 | 17.4% | 80.2% | 21.7% | 3.33 秒 |
| 右 | 29.2% | 80.3% | 19.5% | 2.68 秒 |
| 右下 | 16.0% | 78.2% | 21.4% | 2.02 秒 |

- **本人体验。** 第一轮后明确「左上圈如果太远会费劲」。两次左上远圈分别保持在平均 71.0% 和 80.2%，从换圈到开始保持分别用时 1.65 和 3.33 秒，含反应、移动、调整和进圈等待。记录可达性与舒适度须分开，不能把 10 像素当作建议日常行程。
- **进圈和保持。** 16 项单圈有 6 项在开始保持前进圈又出圈。从落指到首次进圈的中位数约 0.60 秒，到开始保持约 1.18 秒。全部 38 段完整观察累计约 76.33 秒，21 段无新坐标报告，28 段推幅最大值与最小值相差不超过满行程的 1 个百分点，最大差约 5.12 个百分点。无新读数不能证明绝对静止。
- **低推幅精度。** 15 段近圈的平均推幅约 16.0% 至 29.2%。20%、40%、80% 三档的平均向量方向相对目标的绝对角差中位数分别约 7.2°、2.8°、2.4°。同样的圈半径在近处容许更大角差，各档方向、次数和先后任务也不同。按原始轨迹事后把容差降到满行程的 5%，仅 19/38 段始终在内，未测缩小圈后主动调整的结果。
- **抬指前。** 23 次提示松手中有 4 次随后出圈，分别为第一轮右下、第二轮右、下、左下。第一次圈外报告距实际抬指约 67、41、59、33 毫秒。第一轮右下推幅约 43.8% → 43.9%，方向改变。第二轮左下推幅约 42.1% → 87.3%。这些变化发生在回中之前，无法单凭时序判定意图，未加入过滤。
- **适用范围。** 当前只验证了看得到点和圈时的短时位置控制。尚未验证无摇杆提示的镜头跟踪、长时舒适性、实际 Xbox 输出、游戏死区与响应曲线、辅助瞄准或 UI 行为。两轮结束后已核对窗口关闭、无本次触点读取和日常接收器进程未切换。

### 第三轮标准摇杆不费力测量

2026-12-18，本人主动指定「完全不费力，挪不动我就松手」。沿用 r1 的 `--stick` 模拟，满行程 12.5 个估算手机像素、圈半径 1.25、顺序和提示均与前两轮一致。提前抬指保留为真实尝试，不补做。第三轮标记只适用于下列独立记录，程序没有测量用力大小。

[第三轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick/20261218-164540-533-820016bb) · [三轮交互回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/replay.html) · [直接推与停后再推对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/compare.png) · [第三轮八方向](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/directions.png) · [第三轮连续换圈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/changes.png) · [三轮各段统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/stages.csv) · [松手统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/release.csv) · [相对轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-stick-164540/trace.csv)

- 12 项、12 次落指、539 条触点报告。9 项走完全程，3 项在远圈阶段提前松手，后续收回目标未出现。共呈现 17 段，14 段完成约 2 秒观察，14 段均全程留在圈内。八方向 40% 单圈均从首次进圈保持到抬指前，进圈用时中位数约 0.69 秒。单圈左上、右下的平均保持推幅为 36.5%、47.0%。
- 第 9 项右上单笔完成换圈，保持平均 18.5% → 81.0% → 19.3%。提示松手后推幅又升至 57.1%，手机首个圈外报告距抬指约 68 毫秒。本轮 9 次正常提示松手，只有这次随后出圈。
- 第 10 项左上，近圈平均 17.8%。换远圈后最高 29.7%（距落点 3.71 个估算手机像素），末点方向与左上相差约 0.1°，距远圈边缘最近还差 5.04 个估算手机像素。相同方向直接推向中圈时，保持平均距离可达 4.56。两项的落点、目标距离和动作顺序不同，不能由此认定固定行程上限或断定停顿是原因。
- 第 11 项向右，近圈平均 17.4%。换远圈后约 0.25 秒松手。本人明确「没看清换圈或习惯性松手」。这笔最高 27.4% 不用作舒适行程依据，向右远圈在本轮未验证。
- 第 12 项右下，近圈平均 25.0%。换远圈后最高 70.6%（距落点 8.83 个估算手机像素），方向与目标相差约 6.0°，按二维距离到圈边最近还差 0.28 个估算手机像素。第 7 项直接推向右下中圈时，途中先向右上绕行，推幅一度达到 83.4%。不能把途中最大推幅视作目标方向可用行程，也需留意绕行对真实运镜的影响。
- 同一试验行程下，前两轮都完成的左上、右下连续换圈在本轮未完成。两方向当次表现差别较大，不据一次测量设置统一或分方向的正式行程。后续可在同一目标距离上重复比较直接推与停后再推，保留费力就松手的要求。记录完成后已确认独立窗口关闭、无本次触点流，日常接收器没有切换。

### 第四轮舒适行程测量

2026-12-18，沿用「完全不费力，挪不动就松手」。独立程序 r2 新增 `--stick-comfort`，保留原 `--stick`。白点跟随触点，未改变日常鼠标、手柄或手机应用。该模式只读小米 14 触点，在电脑上显示模拟位置，无实际摇杆输出。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r2\candidate\Release\Rightpad.FingerStudy.exe' --stick-comfort
```

右上、左上、右、右下各做两次直接推、两次停后再推。每组 8 项，第二组调换各方向两种动作首次出现的顺序。满行程仍为 12.5 个估算手机像素。直接推时出现绿圈（80%，距落点 10 像素）。停后再推时先到黄圈（20%，距落点 2.5 像素），保持两秒后同一笔继续向绿圈移动。两种圈的半径均为 1.25 像素。圆盘下方增加文字提示，黄圈保持期间持续提醒先别抬手。仍采用约 180 毫秒入圈等待及 2 秒固定观察。提前松手保留当次记录。程序不测力，主观感受由本人补充。

[编译记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r2/evidence/build.log)零警告、零错误。[373 项隔离检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r2/evidence/tests.log)通过，含两组顺序、换圈保留原点、静止、提前松手、前台校验、断开和旧模式回归。[黄圈保持提示](C:/rightpad-artifacts/test-results/20261218-finger-stick-r2/evidence/comfort-near.png)和[换绿圈提示](C:/rightpad-artifacts/test-results/20261218-finger-stick-r2/evidence/comfort-change.png)为模拟触点测试图。真人记录使用 `Xiaomi14-stick-comfort-v1`，离线记录使用 `synthetic-stick-comfort-v1`。

[第四轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Comfort/20261218-165142-711-543ed3fb) · [16 项同尺度对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/comparison.png) · [按方向交互回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/replay.html) · [远圈及本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/comfort.csv) · [各段统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/stages.csv) · [抬指统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/release.csv) · [相对轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-comfort-165142/trace.csv)

共 16 项、16 次落指，跳过 0 项，889 条触点报告。黄圈 8/8、绿圈 9/16 完成观察，7 项在绿圈阶段提前松手，均未进绿圈。完成的 17 段共约 34.12 秒，按电脑接收时刻重建，全部在对应圈内。第 13 项向右完成保持后，提示松手至实际抬指间曾出圈。已核实采集结束、窗口关闭和日常接收器未切换。

| 方向 | 直接推到远圈并保持 | 先停再推到远圈并保持 | 本次观察 |
| --- | ---: | ---: | --- |
| 左上 | 0/2 | 0/2 | 第 10 项本人确认「往左上挪不动，松手时带偏了」。临近抬指转向左下，不能将 86.7% 的峰值视作有效左上行程。其余三项距绿圈边缘最近仍差约 2.98、4.99、3.32 个估算手机像素。 |
| 右下 | 0/2 | 1/2 | 第 4 项换绿圈后约 3.98 秒首次进圈，平均保持推幅 75.8%。本人明确「那次到远圈其实有点费力」。另外三次距圈边最近约差 2.04、2.43、2.02 个估算手机像素。 |
| 向右 | 2/2 | 2/2 | 四次均完成远圈保持，补充了第三轮因换圈提示不清而未验证的记录。 |
| 右上 | 2/2 | 2/2 | 四次均完成远圈保持。 |

每项距圈边的距离按进入保持前白点与目标中心的最小二维距离减去半径计算，下限为零。另列忽略抬指前 100 毫秒的结果作对照，未改动原始记录或输入。各方向每种动作仅两次，落点有变化。右下唯一到达的一次有点费力，不能据此认定先停有帮助。当前证据显示远目标的方向差异明显，尚未确定停顿是否改变行程。第三轮中圈可达，第四轮困难方向的远圈无法轻松重复。下一步可先在较短距离上比较左上、右下，保持固定方向和轻松操作要求。尚未设置日常摇杆参数或验证真实镜头。

### 第五轮困难方向短行程测量

2026-12-18，独立工具 r3 的 `--stick-short`。任务沿用「完全不费力，挪不动就松手」。只缩短单圈目标距离，仍以每一笔落点为原点，满行程为 12.5 个估算手机像素。每组 6 项，交替左上、右下，三组内轮换每档的位置。每次只有一个绿圈，无中途换圈。圈半径仍为 1.25 像素，入圈连续约 180 毫秒后固定观察 2 秒。切换目标需抬指。与此前相同，提前松手照常保存。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r3\candidate\Release\Rightpad.FingerStudy.exe' --stick-short
```

[构建记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r3/evidence/build.log)零警告、零错误。[455 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r3/evidence/tests.log)通过，含实际圈心距离、方向、组序、提前松手保留、整轮提示、暂停、断连及已有模式回归。[首项界面](C:/rightpad-artifacts/test-results/20261218-finger-stick-r3/evidence/short-first.png)为离线样例。真人来源 `Xiaomi14-stick-short-v1`，合成样例 `synthetic-stick-short-v1`。选择此模式不会输出游戏手柄信号。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Short/20261218-165757-858-d38644ee) · [按目标切换三组回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/replay.html) · [实际停点分布](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/positions.png) · [18 项轨迹对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/short.png) · [逐项结果与本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/short.csv) · [各段统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/stages.csv) · [抬指统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/release.csv) · [逐点相对轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-short-165757/trace.csv)

18 项、18 次落指、632 条触点报告，均有进圈记录。17 项完成观察，累计约 34.07 秒，期间白点均在圈内。表中各组数值为观察期间离落点距离的时间加权平均值，单位为估算手机像素。开始保持用时为完整项从落指至开始观察的中位数，含进圈等待。未完成的项不记为 0。

| 方向 | 圈心距离 | 完整保持 | 第一组 | 第二组 | 第三组 | 开始保持用时 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 左上 | 3 | 3/3 | 3.07 | 2.60 | 2.65 | 0.68 秒 |
| 左上 | 4 | 3/3 | 3.39 | 3.85 | 3.53 | 0.87 秒 |
| 左上 | 5 | 3/3 | 4.16 | 4.29 | 4.31 | 1.27 秒 |
| 右下 | 4 | 3/3 | 3.80 | 3.62 | 3.97 | 1.02 秒 |
| 右下 | 5.5 | 3/3 | 5.92 | 4.50 | 4.48 | 1.15 秒 |
| 右下 | 7 | 2/3 | 提前抬指 | 7.11 | 6.10 | 1.44 秒 |

- **本人反馈按目标档记录。** 左上 5 像素「能做到，但有时需要用劲」。右下 7 像素「能推到，但不容易对准或停住」。左上困难涉及用力，右下还要评估接近目标时的方向、折返和停点。
- 第 6 项右下 7 像素有两次短暂入圈，按电脑收到的报告分别约 17、31 毫秒，均未达入圈等待时间，约 3.05 秒抬指。该笔轨迹累计约 34.38 像素，包含往返。其余两次该档能保持。第 2 项右下 5.5 像素已完成保持，在提示抬手后出圈，手机第一次圈外报告距抬指约 42 毫秒。其余 16 项提示后到抬指前没有出圈。
- 相邻距离的圈有重叠，进入并保持不等于推到圈心。左上 5 像素三次均停在近侧。右下 5.5 像素有两次保持均值约 4.5 像素。本轮没有确定舒适上限，也未验证使用更短满行程后的小幅控制、长时使用或游戏镜头。未调整正式参数。已核对窗口关闭、无本次触点读取，日常接收器未切换。

### 第六轮四方向舒适行程测量

2026-12-18，独立工具 r4 的 `--stick-four` 补测向上、向下、向左和左下。按本人要求，轻松推，挪不动就松手。两组各 12 项，同组内四个方向各有近、中、远三个单圈目标。第二组调整次序，组间有休息提示。向下和左下的文字提示移到圆盘上方。每次落指为原点，坐标不旋转。满行程为 12.5 个估算手机像素，绿圈半径 1.25，进圈内持续约 180 毫秒后固定观察 2 秒。沿用上轮口径，计时结束与实际保持在圈内分别核对。未输出真实摇杆信号。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r4\candidate\Release\Rightpad.FingerStudy.exe' --stick-four
```

[构建记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r4/evidence/build.log)零警告、零错误。[566 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r4/evidence/tests.log)通过，含两组目标和次序、提示、提前松手、暂停、前台和断连、已有模式回归。[向下示例](C:/rightpad-artifacts/test-results/20261218-finger-stick-r4/evidence/four-goal-3.png)和[左下示例](C:/rightpad-artifacts/test-results/20261218-finger-stick-r4/evidence/four-goal-12.png)为离线测试图。真人来源 `Xiaomi14-stick-four-v1`，合成来源 `synthetic-stick-four-v1`。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Four/20261218-170412-114-770bc58e) · [24 项本地回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/replay.html) · [两组轨迹对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/tracks.png) · [逐项结果与本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/four.csv) · [各段统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/stages.csv) · [抬指统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/release.csv) · [逐点相对轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/trace.csv)

24 项、24 次落指、1,068 条触点报告。23 项完成观察，合计 46.18 秒，记录中的白点在这 23 个观察段均留在圈内，含边界。13 段在保持期间没有新坐标报告，沿用上一读数，不能据此推断手指绝对静止。表中目标为圈心距落点的距离，第一组和第二组为保持期间离落点距离的时间加权平均值，均以估算手机像素表示。开始保持用时为完成项从落指至观察开始的中位数，含进圈等待。

| 方向 | 圈心距离 | 完整保持 | 第一组 | 第二组 | 开始保持用时 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 向上 | 4 | 2/2 | 5.03 | 3.82 | 0.67 秒 |
| 向上 | 7 | 2/2 | 7.05 | 5.94 | 0.94 秒 |
| 向上 | 10 | 2/2 | 10.01 | 9.29 | 1.59 秒 |
| 向下 | 4 | 2/2 | 3.97 | 4.75 | 1.03 秒 |
| 向下 | 7 | 2/2 | 7.72 | 6.14 | 1.57 秒 |
| 向下 | 10 | 1/2 | 11.17 | 提前抬指 | 1.78 秒 |
| 向左 | 4 | 2/2 | 4.73 | 4.93 | 0.69 秒 |
| 向左 | 7 | 2/2 | 7.46 | 6.03 | 1.13 秒 |
| 向左 | 10 | 2/2 | 8.98 | 9.17 | 1.24 秒 |
| 左下 | 5 | 2/2 | 4.76 | 5.09 | 1.33 秒 |
| 左下 | 8 | 2/2 | 8.51 | 8.55 | 0.88 秒 |
| 左下 | 11 | 2/2 | 10.64 | 11.19 | 1.48 秒 |

- **本人反馈垂直向上、向下反复推远圈会费力。** 向上 10 即使两次均完成，也不宜当作日常舒适要求。向下 10 第一次（第 3 项）短暂进圈又出来，调整后完成。第二次（第 24 项）本人确认「再往下就需要用劲了」。该次向下约 8.65、向左约 0.28，白点距圈边最近约 0.13，最后约 0.49 秒无新坐标，随后抬指。保留此次主动松手，不把差值当作需要补足的量。向上、向下 7 均完成两次，是否可长期轻松重复仍待验证。
- **进圈、保持和抬指分开看。** 第 3、4、19 项开始保持前各出圈一次。第 10、13、15、16、17、22 项在提示可以抬手后才出圈，手机时间戳显示首次圈外报告在抬指前约 8～17 毫秒。向左 10 两次均停在靠近起点的一侧。左下 11 的第二次先推过圈再回到圈内。两方向都不能只看圈心距离推断可用行程。
- **八方向对照。** [实际停点图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/eight.png)及[50 次单圈记录](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-four-170412/eight.csv)仅合并第四轮 8 次直接推、第五轮 18 次和第六轮 24 次，排除第四轮先停再推。44 次完成圈内保持，图中每点是两秒内横纵坐标各自的时间加权平均值。橙色标出本人反馈费力或难停准的目标档。各方向测量距离和次数不同，未连成能力边界。未确定个人舒适上限、正式满行程、游戏死区或连续运镜效果。已核对测量窗口关闭、无本次触点读取，日常接收器未切换。

## 个性化标准摇杆模拟器

2026-12-18，独立工具 r7 的 `--stick-personal` 和 r8 的 `--stick-personal-b` 分别用于[第一轮](#第一轮个性化分档测量)和[第二轮个性化分档测量](#第二轮个性化分档测量)。下列行程仍为候选值。

[启动模拟器](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/candidate/Release/个性化标准摇杆模拟器.lnk) · [程序目录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/candidate/Release) · [选择页](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/personal-home.png) · [自由练习](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/personal-practice.png) · [左上小幅](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/personal-small.png) · [右下大幅保持](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/personal-hold.png)。截图均来自离线模拟。快捷方式已指定模式，如直接运行程序请带参数。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r7\candidate\Release\Rightpad.FingerStudy.exe' --stick-personal
```

打开只显示选择页。选定模式后才确认唯一的小米 14、竖屏触摸面和 rightpad 前台，沿用独立工具只读 ADB 通道。操作时看电脑，用普通触控板单指轻推，避开 B、M。日常鼠标仍会跟随手指。工具不读取系统光标或游戏画面，不向系统和游戏发送输入。失焦、关闭、断开或读数异常会停止读取并回中，已保存记录保留。

### 操作与记录

- **自由练习。** 等圆盘出现再落指。左侧白点显示推幅与方向，右侧准星固定，网格沿镜头的反方向移动。固定偏转持续移动，抬指时白点回中、网格停在当前位置。每次重新落指定新中心。点「结束练习」返回。自由练习不写触点文件。预览按输入到达电脑的时间分段积分，按窗口刷新绘制，满推每秒移动 160 个 WPF 逻辑单位，水平和垂直同速。无游戏死区、加速或瞄准辅助模型。
- **分档测量。** 每组 8 项，共 3 组。每组八个方向各一次，每个方向合计各测一次 20%、50%、80%。每次一个绿圈，出现后准备好再落指。目标半径为模拟满推的 10%，白点在圈内连续约 180 毫秒后开始固定观察 2 秒，期间出圈照常记录。8 秒内未稳定入圈提示松手。挪不动就松手，提前松手也保存。第 8、16 项后安排组间休息。可以跳过或暂停。在同一窗口内可暂停后先练习，再继续未完成项。
- **记录。** 个人测量位于 `%LOCALAPPDATA%\Rightpad\FingerStudy-Stick-Personal\<本次目录>`。真人来源 `Xiaomi14-stick-personal-v1`，离线来源 `synthetic-stick-personal-v1`。每项一个 JSON，`FullPx` 为目标方向的满推距离。实际推幅按每个触点的真实方向计算。原始 `Touches` 与 `Personal.Output` 逐条对应，最后一条回中。`Personal.Profile` 保存八方向值和插值版本。`Complete` 表示走完整段观察，`Personal.StayedInside` 表示观察期间始终在圈内，`MeanPercent` 为保持时按时长加权的平均推幅，`MaxDriftPercent` 为相对保持起点的最大向量漂移占满推的百分比，`ExitAfterCue` 单列提示后到抬指前出圈。未完整保持时这四项留空。能否轻松重复由本人反馈确认。

### 候选行程和验证

距离按手机触摸轴各自比例换算，单位为估算手机像素。表中三档是沿对应方向到圈心的距离。参数来自前六轮测量和本人反馈，尚未确认适合长期使用。

| 方向 | 满推 | 小幅 20% | 中幅 50% | 大幅 80% |
| --- | ---: | ---: | ---: | ---: |
| 左上 | 4 | 0.8 | 2 | 3.2 |
| 上、下 | 7 | 1.4 | 3.5 | 5.6 |
| 左 | 9 | 1.8 | 4.5 | 7.2 |
| 右、右上、左下 | 10 | 2 | 5 | 8 |
| 右下 | 5.5 | 1.1 | 2.75 | 4.4 |

[八方向映射和练习预览](../tools/Rightpad.FingerStudy/PersonalStick.cs)以每笔落点为固定原点，向右和向上为正。先按当前位移方向找到相邻的两个 45° 锚点。令 t 为扇区内的角度比例，按 `t²(3−2t)` 在两端满推距离间插值。位移向量除以该方向满推距离和实际长度中的较大者。八条轴附近斜率连续，角度不旋转，不吸附，无滤波、惯性或自动增益。等长位移沿不同方向移动时推幅会随行程变化。尤其要验证左上轻推能否停准，向左上和右下转向时速度变化是否容易控制。分档测量只测单圈，连续换向和游戏手感要分别验收。

[首版检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r5/evidence/tests.log)发现自由练习首次进入时多显示「跳过这项」，修复后[复测 674 项](C:/rightpad-artifacts/test-results/20261218-finger-stick-r6/evidence/tests.log)通过。预览改为按窗口刷新绘制后，[最终构建](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/build.log)零警告、零错误，[676 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/tests.log)通过。覆盖角度连续、限幅、静止持续运镜、反向、抬指回中、不均匀刷新、长帧中止、练习与测量切换、24 项记录、前台检查、断连和旧模式。[最终候选文件](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/files.json)已核对哈希，快捷方式目标和参数已回读。[历史轨迹离线回放](C:/rightpad-artifacts/test-results/20261218-finger-stick-r7/evidence/personal-history.txt)通过候选 DLL 读取第四至六轮的 50 次单圈直接推，共 2,067 条触点报告。各次方向保持一致且松手回中。旧数据对应之前的任务目标，不能用来推断新三档完成率或实际游戏镜头匀速性。

### 第一轮个性化分档测量

2026-12-18，小米 14 竖屏，独立工具 r7 的 `--stick-personal`，沿用上述八方向候选行程。三组各八项，每种方向和推幅组合仅一次。自由练习不保存触点。此次统计只包含第一轮分档测量，不与原先固定 12.5 像素满行程的六轮合并。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Personal/20261218-172110-490-a53c4bea) · [按方向和档位回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/replay.html) · [24 项轨迹及停点](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/levels.png) · [左上与右下进圈时间](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/focus.png) · [逐项结果与本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/personal.csv) · [推幅与进圈时长](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/timing.csv) · [观察段](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/stages.csv) · [松手](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/release.csv) · [相对触点和模拟输出](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal1-172110/trace.csv)

24 项均有记录，合计 1,211 条触点报告。按保存的八方向参数重算逐点输出并核对观察结果。23 项至少进圈一次，17 项完成两秒计时，合计 34.12 秒。16 项在观察期间全程留在圈内，10 个完整观察段没有新的坐标报告。另有 5 项提前松手，2 项到时未开始观察。表中数值为完整观察段按时长加权的平均模拟推幅，百分比以满推为基准。未完成项不补为零。

| 方向 | 20% 小幅 | 50% 中幅 | 80% 大幅 | 全程圈内 |
| --- | ---: | ---: | ---: | ---: |
| 左上 | 超时 | 61.5%，曾出圈 | 提前松手 | 0/3 |
| 右下 | 23.8% | 超时 | 提前松手 | 1/3 |
| 向上 | 16.9% | 48.1% | 提前松手 | 2/3 |
| 向下 | 提前松手 | 45.9% | 84.1% | 2/3 |
| 向左 | 18.8% | 提前松手 | 74.1% | 2/3 |
| 向右 | 25.6% | 54.9% | 85.0% | 3/3 |
| 右上 | 21.3% | 54.1% | 77.6% | 3/3 |
| 左下 | 13.0% | 51.0% | 77.2% | 3/3 |
| 全程圈内 | 6/8 | 5/8 | 5/8 | 16/24 |

- **左上。** 本人反馈「方向容易偏，很难对准」。第 2 项小幅从落指至抬手提示约 8 秒，推幅在 10%～30% 内累计 4.26 秒，实际进入二维目标圈 3 次，共约 0.30 秒，最长一次约 144 毫秒。第 18 项中幅约 5.11 秒开始观察，约 0.32 秒后出圈，圈内时间只占该观察段的 15.9%。第 14 项大幅两次进圈，推幅一度到 100%，后续往回收时穿过目标，没有持续停在圈内。
- **右下。** 本人反馈「能推到，难对准或停住」。第 10 项小幅约 0.81 秒开始观察，全程在圈内。第 6 项中幅的推幅在 40%～60% 内累计 3.45 秒，实际在圈内约 0.23 秒。第 22 项大幅经过目标后出圈。对照图从落指算到提示抬手或提前松手，按电脑收到报告的时间估算，沿用上一次坐标直到更新。推幅落在目标上下 10 个百分点内仅是进圈的必要条件，方向也影响二维距离。
- **向左与松手。** 第 9 项向左中幅约 0.40 秒提前松手，唯一未进圈。本人回忆「习惯性松手或没看清」，不能作为向左行程不足的证据。第 19 项向左小幅虽全程在圈内，观察期间推幅从 11.1% 变到 21.9%。全程在圈内仍有可能出现速度变化。第 1、7 项在提示抬手后才出圈。第 18 项在提示前已经出圈，单列。
- **计时限制。** [模拟器判定](../tools/Rightpad.FingerStudy/StickRun.cs)以界面更新首次检测到圈内为起点，在后续更新检查约 180 毫秒等待，收到圈外触点会清除等待。按原始报告间隔估算，第 6 项第一次与第 14 项第二次在圈内约 185、211 毫秒，手机时间戳也约为 185、210 毫秒。两次均没有开始观察，可能受界面检查时机影响。未记录逐帧时间，不能还原确切原因。即使按报告时间判断，两次也都没有连续留在圈内两秒。原始判定保留，后续对照应同时看入圈时段和程序计时。
- 已核对窗口关闭、触点读取结束，日常接收器未切换。未调整行程、计时或游戏输入。各组合一次不足以确定复现率，也没有验证真实游戏表现。

### 第二轮个性化分档测量

2026-12-18，按本人要求只调整 24 个目标的出现顺序。独立工具 r8 的 `--stick-personal-b` 使用顺序 B，原 `--stick-personal` 仍为顺序 A。实际两轮以方向及推幅配对，逐项核对八方向满推行程、角度插值版本、目标位置和 10% 半径均一致。仍由界面更新检查约 180 毫秒入圈等待、固定观察 2 秒、8 秒未开始观察提示松手。每组 8 项，保留组间休息。每个目标所处组别及组内位置均改变，左上与右下目标之间至少隔两项。

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r8\candidate\Release\Rightpad.FingerStudy.exe' --stick-personal-b
```

顺序 B 依次对应第一轮项号 `13 11 15 14 12 16 10 9 / 20 19 18 17 24 23 22 21 / 3 6 5 1 8 4 2 7`。真人来源 `Xiaomi14-stick-personal-b-v1`，离线来源 `synthetic-stick-personal-b-v1`，两套真人顺序使用相同的个人测量根目录和各自独立的会话子目录。[构建记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r8/evidence/build.log)零警告、零错误。[788 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r8/evidence/tests.log)通过，含两套顺序的完整流程及原模式回归。启动前已核对候选文件哈希及[第一项界面](C:/rightpad-artifacts/test-results/20261218-finger-stick-r8/evidence/personal-b-small.png)。

[本轮原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Personal/20261218-172818-101-3f985ba0) · [两轮按方向及推幅切换回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/compare.html) · [两轮对照图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/paired.png) · [两轮配对明细](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/matched.csv) · [第二轮轨迹图](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/levels.png) · [四项小幅出圈过程](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/small.png) · [第二轮回放](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/replay.html) · [本人反馈与逐项结果](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/personal.csv) · [进圈时长](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/timing.csv) · [保持统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/stages.csv) · [抬指统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/release.csv) · [逐点轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-personal2-172818/trace.csv)

本轮 24 项、992 条触点报告，逐点核对映射及保持时段。23 项进过圈，20 项完成两秒观察，合计约 40.13 秒。16 项观察期间全程在圈内，另 4 项计时后出圈。4 项提前松手，没有超时。11 个完整观察段中没有新的坐标报告。按电脑收到的触点估算，本轮未发现连续在圈内达到 180 毫秒而未开始观察的项。第 23 项左上 20% 最长约 179 毫秒，手机时间戳约 177 毫秒。保留原始结果。

| 目标 | 第一轮完成计时 | 第二轮完成计时 | 第一轮全程圈内 | 第二轮全程圈内 | 两轮均全程圈内 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 20% | 6/8 | 7/8 | 6/8 | 3/8 | 3/8 |
| 50% | 6/8 | 6/8 | 5/8 | 6/8 | 4/8 |
| 80% | 5/8 | 7/8 | 5/8 | 7/8 | 5/8 |
| 合计 | 17/24 | 20/24 | 16/24 | 16/24 | 12/24 |

- **本人反馈小幅「想停住，但很轻的动作也容易推过头」。** 四项计时期间出圈均在 20% 档，按两秒观察开始和结束前的读数，向右第 1 项从 14.3% 增至 28.9%，右下第 7 项从 19.2% 增至 28.8%，向下第 13 项从 26.9% 增至 36.1%，向上第 21 项从 23.0% 增至 32.8%。第一次出圈分别约在计时后 17、975、157、1,232 毫秒。向右、右下首次出圈时推幅为 14.3%、27.4%，相对目标偏角约 30.7°、17.5°。向下、向上首次出圈时已超过 30%。全程在圈内的 16 项里，另有 5 项在提示抬手后出圈，和计时期间出圈分开统计。
- **本人确认左上 50%（第 11 项）和右下 80%（第 15 项）「两个都费劲」。** 本轮两项均全程在圈内，第一轮分别为观察中出圈、提前松手。左上 20%、左上 80%、右下 50%、向下 20% 两轮均未在圈内停满两秒。右上是唯一三档在两轮都全程圈内的方向。
- **第 16 项左下 50%。** 约 0.49 秒松手，期间到达满推，唯一未进圈。本人回忆「习惯性滑了一下或没看清」。该次保留，不能据此判断左下行程不足。
- 两轮各 16 项全程在圈内，其中 12 个目标重合，另有 4 项只在第一轮、4 项只在第二轮做到。每个目标仅两次，顺序、熟悉程度、用力、落点等因素未分离，尚不能归因于顺序变化或确认长期能轻松使用。未改正式参数，未验证真实游戏运镜。测量结束时已核对独立窗口关闭、触点读取结束，日常接收器进程未切换。

### V2-A 个性化摇杆推幅响应

2026-12-18，独立工具 r9。按本人要求，仅改变相同手指位移对应的推幅。以第二轮 V1 的顺序 B 为对照。保留 V1 的 `--stick-personal` 和 `--stick-personal-b` 入口。以下为离线验证，真人数据见[第一轮分档测量](#第一轮-v2-a-个性化分档测量)。

[专用快捷方式](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/candidate/Release/个性化标准摇杆模拟器-V2-A.lnk) · [程序目录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/candidate/Release) · 离线截图 [首页](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/personal-v2a-home.png) / [自由练习](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/personal-v2a-practice.png) / [向右小幅](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/personal-v2a-small.png)

```powershell
& 'C:\rightpad-artifacts\test-results\20261218-finger-stick-r9\candidate\Release\Rightpad.FingerStudy.exe' --stick-personal-v2a
```

**保留的行为。** 从右侧起逆时针八方向的满推行程仍为 10、10、7、4、9、10、7、5.5 个估算手机像素，方向间插值仍为 `angular-smoothstep-v1`。落指为中心，抬指立即回中。自由练习的满推速度仍为每秒 160 个界面单位。分档测量仍为顺序 B 的 24 项，每 8 项一组，三档目标为 20%、50%、80%，圈半径为满推的 10%。入圈等待约 180 毫秒，观察 2 秒，搜索限时 8 秒。没有增加死区、吸附、方向修正、停点锁定或时间滤波。

**推幅曲线。** [实现](../tools/Rightpad.FingerStudy/PersonalStick.cs)先按原方向的满推行程求出行程比例，再等比缩放横纵两轴。0% 至 5% 和 65% 至 100% 与 V1 相同。15% 至 30% 区间每多推 1 个百分点，输出增加 0.7 个百分点。40% 至 55% 区间则增加 1.3 个百分点。其余区间的斜率线性过渡，推幅连续递增。自由练习、测量判圈和记录使用相同曲线。

| 手指行程占该方向满推行程的比例 | 5% | 15% | 20% | 25% | 30% | 40% | 50% | 65% | 80% | 100% |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| V2-A 输出 | 5% | 13.5% | 17% | 20.5% | 24% | 34% | 47% | 65% | 80% | 100% |

准确到达三个目标中心分别需要约 24.29%、52.31%、80% 的手指行程。小幅有更多调整空间，中幅更敏感。左上、右下的实际用力程度和方向偏差仍需本人反馈。

**记录与核对。** 自由练习不保存触点。分档测量按会话单独写入 `%LOCALAPPDATA%\Rightpad\FingerStudy-Stick-Personal-V2A`。记录来源为 `Xiaomi14-stick-personal-v2a-v1` 或 `synthetic-stick-personal-v2a-v1`，`Personal.Profile.Response` 为 `v2a`。V1 保留原目录和记录格式。[构建](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/build.log)零警告、零错误，[1,000 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/tests.log)通过。已核对[候选文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/files.json)及快捷方式的目标和参数。

**两轮 V1 轨迹离线回放。** [核对结果](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/v2a-history.txt) · [逐项明细](C:/rightpad-artifacts/test-results/20261218-finger-stick-r9/evidence/v2a-paired.csv)。使用 r9 候选程序的映射代码重放全部 48 条轨迹、2,203 条触点报告，V1 与原记录逐点一致，V2-A 与独立公式相符，48 次抬指均回中。逐项核对第二轮的 24 个目标、行程和容差一致。下表只统计 V1 已完成的 37 个两秒观察段，固定原起止时间。波动范围取各段推幅最大值与最小值之差后求平均，单位为百分点。

| 目标 | V1 全程在圈内 | V2-A 回放全程在圈内 | V1 平均波动范围 | V2-A 平均波动范围 |
|---|---:|---:|---:|---:|
| 20% | 9/13 | 12/13 | 4.52 | 3.28 |
| 50% | 11/12 | 11/12 | 2.58 | 3.24 |
| 80% | 12/12 | 12/12 | 1.12 | 1.12 |

第二轮第 7、13、21 项（右下、下、上小幅）在原观察段内按新曲线会留在圈中。第二轮第 1 项向右小幅和第一轮第 18 项左上中幅仍会出圈。回放未重新选择入圈和计时起点，也无法反映本人看到新输出后会怎样调整动作。不能据此推算 V2-A 的实际成功率或游戏手感。

### 第一轮 V2-A 个性化分档测量

2026-12-18，小米 14 竖屏，独立工具 r9 使用 `--stick-personal-v2a`，顺序 B。前次练习窗口已关闭，本次重新打开 V2-A 后开始分档测量。核对了唯一在线小米、rightpad 前台、触摸屏及 24 项的方向、行程、目标和容差。逐点复算 V2-A 推幅及两秒观察结果。结束后确认独立窗口已关闭、触点读取已结束，日常接收器 PID 保持 23904，未改日常输入和模拟器参数。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Personal-V2A/20261218-174730-110-df14af20) · [与 V1 第二轮逐项对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/matched.csv) · [逐项结果和本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/personal.csv) · [进圈时间](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/timing.csv) · [观察统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/stages.csv) · [抬手统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/release.csv) · [逐点轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a1-174730/trace.csv)

本轮共 24 项、1,043 条触点报告，无跳过或超时。23 项进过圈，20 项完成两秒观察，合计约 40.19 秒，19 项全程在圈内。下表每档均以全部 8 项为分母，提前松手保留在统计里。V1 两轮均为实测，第二轮与本轮顺序相同。

| 推幅 | V1 第一轮全程圈内 | V1 第二轮全程圈内 | V2-A 本轮进过圈 | V2-A 完成观察 | V2-A 全程圈内 |
|---|---:|---:|---:|---:|---:|
| 20% | 6/8 | 3/8 | 8/8 | 8/8 | 8/8 |
| 50% | 5/8 | 6/8 | 7/8 | 5/8 | 5/8 |
| 80% | 5/8 | 7/8 | 8/8 | 7/8 | 6/8 |
| 合计 | 16/24 | 16/24 | 23/24 | 20/24 | 19/24 |

- **20% 小幅。** 本人对比 V1 反馈「感觉差不多」。第二轮计时中出圈的右、右下、下、上和提前松手的左上，本次均全程在圈内。仅比较同顺序两次都完成观察的 7 个小幅目标，各段推幅峰谷差的平均值从 6.18 降至 2.46 个百分点。左上本轮从约 17.4% 推到 29.7%，在圈内仍有明显移动。将本轮 8 段小幅同一手指位移按 V1 线性算法复算，固定本轮观察时间，向下、向上、左上会出圈。该复算未改变入圈时机或手指动作，不能替代本人对用力、难易和可重复性的评价。
- **50% 中幅。** 5 项完成观察后都全程在圈内。向上第 5 项与左上第 11 项分别最长连续进圈约 106、161 毫秒，未开始两秒观察。左上进圈 3 次，本人反馈「往左上挪动本身就费劲」。右下第 18 项落指约 0.57 秒后松手，未进圈，本人回忆「习惯性松手或没看清」。这些记录不足以判定中幅过敏或右下行程不足。
- **80% 大幅。** 左上第 4 项连续约 3.99 秒推幅在 70% 至 90% 之间，但最长连续进圈约 128 毫秒，单看推幅会遗漏方向偏差。向下第 6 项是本轮唯一计时期间出圈的记录，约 288 毫秒时出圈，推幅从约 80.2% 增至 93.4%。其余 6 项全程在圈内。
- **提示抬手后。** 第 3、12、23、24 项在观察段内全程在圈内，提示抬手后才出圈。单独计入抬手统计，不更改保持结果。

同一顺序下，两轮各有 20 项完成观察。V1 第二轮计时期间出圈 4 项，本轮 1 项。仅完成一轮 V2-A，无法分离练习、疲劳和曲线的影响。未确认主观更省力，也未验证实际游戏手感。

### 第二轮 V2-A 个性化分档测量

2026-12-18，按本人要求使用 V1 第一轮顺序 A。独立工具 r10 的 `--stick-personal-v2a-order-a` 直接复用 V1 顺序 A 的目标表与 V2-A 第一轮的推幅曲线。原 `--stick-personal-v2a` 仍为顺序 B。两种顺序共用 V2-A 数据根目录，按会话分开。顺序 A 真人来源为 `Xiaomi14-stick-personal-v2a-order-a-v1`，离线来源为 `synthetic-stick-personal-v2a-order-a-v1`。

[顺序 A 快捷方式](C:/rightpad-artifacts/test-results/20261218-finger-stick-r10/candidate/Release/个性化标准摇杆模拟器-V2-A-顺序A.lnk) · [构建记录](C:/rightpad-artifacts/test-results/20261218-finger-stick-r10/evidence/build.log) · [1,136 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-stick-r10/evidence/tests.log) · [候选文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-stick-r10/evidence/files.json)。构建零警告、零错误。核对 24 项目标方向、幅度、顺序、行程、圈心和容差与 V1 第一轮一致。与 V2-A 第一轮共用曲线、180 毫秒入圈等待、两秒观察和 8 秒搜索限时。小米 14 在线、rightpad 位于前台，窗口为「V2-A · 顺序 A」，第一项右上 50%。结束后确认独立窗口已关闭，触点读取子进程为零，日常接收器 PID 保持 23904。

[原始记录](C:/Users/zhq/AppData/Local/Rightpad/FingerStudy-Stick-Personal-V2A/20261218-175304-512-d0a4b432) · [本轮逐项结果及本人反馈](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/personal.csv) · [顺序 A 对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/matched.csv) · [四轮同目标对照](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/four-rounds.csv) · [四项未开始计时的动作](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/acquisition.csv) · [进圈时间](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/timing.csv) · [观察统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/stages.csv) · [抬手统计](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/release.csv) · [逐点轨迹](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/trace.csv) · [固定本轮观察时段复算 V1](C:/Users/zhq/.codex/visualizations/2026/12/17/01a284bc-0185-72e3-b818-dd4f1ec43430/rightpad-20261218-v2a2-175304/fixed-windows.csv)

**本轮实测。** 共 24 项、927 条报告，无跳过或超时。23 项进过圈，20 项完成两秒观察，合计约 40.17 秒，20 项均在观察期间全程留在圈内。第 17、20、22、23、24 项在提示抬手后才出圈。4 项提前松手，均未开始两秒计时。

| 全程在圈内 | V1 第一轮 A | V2-A 第二轮 A | V1 第二轮 B | V2-A 第一轮 B | V1 合计 | V2-A 合计 |
|---|---:|---:|---:|---:|---:|---:|
| 20% | 6/8 | 8/8 | 3/8 | 8/8 | 9/16 | 16/16 |
| 50% | 5/8 | 5/8 | 6/8 | 5/8 | 11/16 | 10/16 |
| 80% | 5/8 | 7/8 | 7/8 | 6/8 | 12/16 | 13/16 |
| 合计 | 16/24 | 20/24 | 16/24 | 19/24 | 32/48 | 39/48 |

- **小幅。** 本人对比 V1 反馈费力程度「差不多」。四轮按顺序、方向和幅度配对，在两个版本均完成观察的 13 对小幅记录中，各段推幅峰谷差的平均值从 4.52 降至 2.13 个百分点。全部 16 对小幅目标首次入圈时间的中位数从约 0.64 秒增至 0.82 秒。固定 V2-A 第二轮原来的观察时段，按 V1 复算这次 8 项小幅也全部在圈内。真实两轮结果支持继续保留 V2-A 作对照，仍不能分离曲线、熟悉程度和每次动作差异。
- **右下和向上 50%。** 本人反馈「挪动费劲，很难控制力度」。第 6 项右下连续进圈约 178 毫秒，手机时间戳约 176 毫秒，随后达到 60.3% 推幅，距圈心约 10.74 个百分点，超出圈边约 0.74 个百分点。约 1.70 秒后才有下一条触点报告，不能视为手指完全静止。第 12 项向上曾对准方向，连续进圈约 57 毫秒后继续向外。两项均未达到约 180 毫秒的入圈等待，缩短等待本身也不能保证后续保持成功。
- **左上。** 第 14 项 80% 进圈约 59 毫秒后继续向外到满推。第 18 项 50% 持续约 4.61 秒，未进圈，最近时推幅约 48.2%、偏角约 14.6°，距圈边约 2.60 个百分点。本人反馈「两种或多种困难都有」，没有进一步指定组合。
- **重复出现的困难。** V2-A 两轮中，右下、向上、左上 50% 以及左上 80% 都未完成观察。上一轮右下 50% 本人回忆「习惯性松手或没看清」，与本轮反馈分开保留。V2-A 的 10 次中幅完整观察都全程在圈内。向上 50% 在 V1 两轮均完成，值得关注。右下 50% 和左上 80% 四轮均未达成全程在圈内。当前证据更适合先研究进圈前的力度与方向控制，未根据测试结果修改参数或日常输入。

## 第二阶段操作

新版打开时默认显示「右手方向测量」。点「开始八方向测量」，按右、上、右上、左上、左、下、左下、右下各自然滑一次。沿用原来的移动、保持和松手提示。每次只做一个舒服的动作，困难时可以「跳过这项」。跳过的接触不写入测量记录，结束后可以补测。没有净位移的完成项保留原始记录，方向留空。

本阶段保存在 `%LOCALAPPDATA%\Rightpad\FingerStudy-Directions`，与原六项分开。角度从右侧 0° 开始往上计，斜向以 45° 的倍数作参考，不要求本人对准。说明文件列出首次达到不同直线距离的读数，未达到的距离不列出。首页可点「切换到原六项」找回第一阶段。两个阶段都只在主动开始或重测后接入手机。

## 第一阶段操作与通用说明

1. 小米 14 竖屏，rightpad 留在前台，使用普通触控板，避开 B、M。日常接收器保持运行，鼠标照常工作。测量时让工具窗口在前台，留意日常光标仍可移动到窗口之外。
2. 打开独立程序，默认停在首页。可点「先看模拟结果」熟悉回看页，这一步不连手机、不保存。点「开始六项测量」才检查手机并开始读取。实时采集需要电脑上的 Android SDK、已授权且在线的唯一一条小米 14 ADB 连接和读取触摸屏的权限。日常 rightpad 已连接不能证明 ADB 在线。
3. 只看电脑。看到动作提示后再自然落指，每次落指都是新的起点。滑到舒服的位置就停，不追求极限距离、固定速度、绝对直线或特定角度。看到「可以抬手了」再松开。结束前不显示测量轨迹。
4. 每项做一次。相邻两项之间可以一直休息，准备好再落指。过早落指会提示先松开，过早抬指会重试同一项。点「暂停测量」保留已完成项。离开窗口、检测到手机前台不符、断连或异常触点时也会暂停，当前未完成的接触不计入结果。
5. 回看时选择左侧项目，可以「重测这一项」并用「上一次」「下一次」对照。若中途暂停，可继续未完成项。重新打开后点「回看上次测量」读取最近有记录的一轮。重新开始六项会另存一轮。

| 项目 | 要观察的现象 |
|---|---|
| 原地轻放 | 落指、自然保持和抬起附近的坐标变化。静止时可能一直没有新报告。 |
| 向右一小段 | 很短的横移是否已经伴随上下变化。 |
| 向右滑动 | 对照水平半程、接近末端、提示保持和保持区间内的变化。 |
| 向左滑动 | 独立观察反向，不假定和向右对称。 |
| 顺手的斜向 | 沿最轻松的左下往右上自然滑动，箭头仅提示方向。 |
| 向右后微调 | 先向右、保持，等向上提示才有意挪一点点。保留主动微调的对照样本。 |

## 如何读图

左图保留横纵比例，各项单独缩放，比较距离时看标尺和数值。右图显示相对落指点的上下位移，零线上方为向上。蓝、橙、绿依次标出移动、保持、主动微调的提示区间。阴影只覆盖计算保持净变化的部分。没有新坐标时沿用上次读数，不增加虚构采样点。

初版静止项提示保持约 2.5 秒。其余项落指后约 1.7 秒提示保持，约 2.2 秒后切换。第六项另留约 1.6 秒提示向上微调。实际提示时刻由电脑收到落指后的单调时钟记下，结合手机相对落指的时间切分。界面调度、显示和传输都有延迟。相对落指的送达时间变化超过 100 毫秒时会提示重测，固定延迟无法这样检出。没有根据时间推断本人真实意图。

- 水平进度以提示保持前最后的水平位移为基准，按该项预期方向取首次达到 50% 和 90% 的实报点。首个过半点若已超过 65%，省略半程值。没有预期方向的位移时不算进度。90% 后到保持提示前的变化另记，便于检查早早停下的情况。回折、短行程或稀疏报点都要结合原图看。
- 保持区间从保持提示后 250 毫秒至下一提示前 150 毫秒。分别记录净变化、相对区间起点的最大偏离、上下范围和更新次数。没有坐标更新只表示没有观测到新读数。第六项从向上提示前最后的坐标开始单独统计微调。
- 抬指提示起的样本及 UP 保留在原始记录，排除在图表和位移统计之外。抬指未到、多个触点、明确丢帧标记和时间倒退的接触不能作为有效完成项。

## 采集边界与结果

独立 WPF 程序不引用接收器，不占用 rightpad 端口，不输出鼠标、键盘或手柄信号，不抓取电脑画面。没有更换 Android App、改接收器、改摇杆或调整 Steam Input。使用 Android SDK 内的 adb.exe，按当前 transport ID 和设备代号 houji 核对目标，动态查询触摸屏事件节点、坐标范围和屏幕尺寸。没有写死旧 IP 或 event7。不会主动配对、连接指定 IP 或停止 ADB 服务。

在开始、读取期间约每 3.5 秒和每次写盘前检查手机前台。检查是离散的，不能排除间隔内短暂切走。测量期间请保持 rightpad 前台。通过 getevent 只读指定触摸屏，在 SYN_REPORT 边界合并轴更新。这里得到的是触摸驱动报告，位于 Android 应用手势识别及 Windows 鼠标处理之前。它无法区分手机上的 B、M、普通触控板，也不包含 Android MotionEvent 的历史批次标记。手机像素按竖屏尺寸和两轴范围分别估算，不能当作物理毫米或游戏转角。

「打开记录目录」进入本轮文件夹。默认根目录为 `%LOCALAPPDATA%\Rightpad\FingerStudy`。每个完成项独立发布，重测追加，旧结果保留在本机。包含触点绝对坐标和时间，请按个人测量资料保管。

| 文件 | 内容 |
|---|---|
| `说明.txt` | 中文摘要、提示时刻、水平进度、保持变化、微调与时间质量 |
| `samples.csv` | 各条 DOWN、MOVE、UP，内核微秒时间、相对时间、电脑接收时刻、送达偏差、原始 X/Y、右正上正的相对像素、提示阶段和保持统计标记 |
| `trial.json` | 回看所需的原始样本、屏幕范围、提示时间和来源。测试合成数据有独立标识，不能作为真人记录加载。 |

## 隔离验证

八方向 r1 [编译](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/evidence/build.log)零警告、零错误。[98 项隔离检查](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/evidence/tests.log)包含八个方向、跨越 0°、垂直及无净位移、跳过时释放未完成接触、独立存储和两套完整引导。[文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-directions-r1/evidence/files.json)已核对。本人测量后另外核对了重开的 8 个 JSON 与 CSV 的坐标、时间和动作，工具已回到结果页并停止读取。

使用仓库指定的 .NET 10.0.404 SDK。独立脚本通过 `Invoke-Development.ps1 -Action NewTask` 建立新任务，在空包源下只构建工具和测试。按需用 `-Dotnet` 指定便携 SDK 的 dotnet.exe，`-Fixture` 可附加现有 getevent.txt 离线对照。省略参数时不要求旧记录。

```powershell
& .\tools\Rightpad.FingerStudy\Verify.ps1
```

2026-12-18 的 [r4 构建日志](C:/rightpad-artifacts/test-results/20261218-finger-study-r4/evidence/build.log)零警告、零错误。[67 项离线检查](C:/rightpad-artifacts/test-results/20261218-finger-study-r4/evidence/tests.log)包括模拟子进程读写、等待时取消、六项引导、静止无 MOVE、提前落指和抬指、失焦、断连、回读及单项重测。[程序文件哈希](C:/rightpad-artifacts/test-results/20261218-finger-study-r4/evidence/files.json)由验证脚本记录，交付 DLL 与测试引用的 DLL 一致。

离线回放 [2026-11-24 的旧触点记录](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/getevent.txt) 得到 4,480 个报告、51 次落指、50 次抬指。最后一次接触没有结束。与[归档对照表](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/sample-alignment.csv)的 1,831 条时间戳、动作和按归档比例换算的相对坐标吻合。这些历史数据只用于验证读取。
