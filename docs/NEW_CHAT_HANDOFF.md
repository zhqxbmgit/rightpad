# rightpad 新对话交接

文档导航更新于 **2026-12-24**，最近一次 Windows 日常版交付记录为 **2026-12-24**。新对话先读到「新对话提示词」。本文保留完整历史，按当轮任务选择专题。

[文档目录](README.md) · [系统架构](ARCHITECTURE.md) · [输入状态与释放](INPUT_STATE_TRANSITIONS.md) · [运行与恢复](OPERATIONS.md) · [验证选择](VERIFICATION.md) · [历史资料](HISTORY.md) · [旧证据路径](HISTORY.md#旧路径与可用性)

## 当前接手状态

**2026-12-24 Windows 日常版已交付。** [接收器运动页](RECEIVER_TOUCH_MODE.md)使用 M 平滑轻刹、03 稳速跟手和 01 适度减惯性原版。旧 M 和 C 读取为新 M 推荐档，保留原 03 或 01 选择。新 M 推荐 16 ms、制动 1.25、250 Hz，抬指后不额外滑行。M 可手动选 500 Hz，03 和 01 固定 250 Hz。[双灵敏度](RECEIVER_UI.md#普通鼠标和游戏视角双灵敏度)加减步长 2，新输入为整数。首次保存旧配置时保留原件。

日常候选 Windows 976 项通过，含 1 项可选历史归档回放。已确认独立保护、正常重连、真实移动、左键按下及松开。03 的游戏手感仍待实际确认。下方为早期版本记录。接手时不要复用历史运行标识或授权。

**2026-12-23 23:08 [普通鼠标和游戏视角双灵敏度](RECEIVER_UI.md#普通鼠标和游戏视角双灵敏度)已更新 Windows 日常版。** 按本人要求直接部署已通过回归的 04 版。交付时自动切换保持关闭，普通值继承 10.0 / 10.0，游戏预填 30.0 / 30.0，C-Z1 250 Hz。保留原有滑行和残余运动。开启并保存后，确认菜单即让同笔新位移回普通，确认视角后只允许下一笔升档。无需指定游戏。完全自绘且没有可观测变化的菜单仍有误判风险。未启动游戏，自动切换开启后的现场识别和本人手感待验收。见[运动契约](MOTION_ENGINE.md#双灵敏度的输入边界)。

本机产物根下 `test-results/20261223-dualgain-04/evidence` 保存构建、离屏界面、模拟输出和日志。最终 962 项全过，含默认回归 961 项和 1 项额外归档回放。早期 02 的两项旧字段数量断言失败已保留，03 修正并复测，04 增加 GUI 保存至模拟 HID 的回环。十段《地平线 西之绝境》历史观察共 142,225 条，首次坐标变化前视角 11/11、菜单 8/8，返回 12/12，留在菜单 10/10，详见 `view-replay.txt`。这些标注不等于真实 DOWN 或游戏兼容保证。

**2026-12-22 [运动页增加 01 和 03](RECEIVER_TOUCH_MODE.md)。** 按本人要求，Windows 日常接收器加入临时版已试过的 **01 适度减惯性原版** 和 **03 稳速跟手**。保留 M-R1 和原版 C-Z1，交付时仍选中 C-Z1 250 Hz。未改两部手机、灵敏度或 Steam 右摇杆死区。原版 C-Z1 下本人报告的慢推偶发停顿仍待研究，本次未调整算法消除停顿。

**无障碍开发目标。** 用户因瘫痪长期卧床，所有软件开发都是为了让自己能无障碍地操作电脑、玩游戏。用户平时佩戴呼吸机口鼻面罩，头部只能轻微抬起，面部运动基本正常。

**小米 14 是用户控制这台 Windows 电脑的唯一方式。** 右手在竖屏小米上用一根手指，在很小的舒适范围内移动光标、单击和转视角。左手用三星，只能在同一块整屏触控区单击、双击和原地按住，无法滑动。开始前看一眼手机连接状态，使用时只看电脑。设置要能只用鼠标左键完成；玩游戏依靠 Steam Input 映射，须保持启用。[长期操作条件](#21-实际操作方式)

**全项目设计原则（2026-12-14）。** [尽量降低使用者的学习成本](USER_PREFERENCES_AND_WORKFLOW.md#功能设计)。常用功能容易上手，操作方式前后一致，精细调节按需提供。

### 2.4 统一接收器与新版左手方案

两部手机运行同一个 rightpad App，共用 Windows「引力船坞」接收器和一只虚拟 Xbox 360 手柄。下表为 12 月 12 日晚升级时的日常版快照，实际键位以现场为准。

| 操作 | 日常行为 |
|---|---|
| 三星 MOVE | 按住三星，以 Windows 光标选向，输出 Xbox 左摇杆；松手锁住方向。停车时先停住小米光标，再原地轻点三星。当前外观为 17 号「极光双弧舵」，可选 13／16／17。 |
| 三星双击 | 300 毫秒内双击切换 FN。左手环形菜单采用「烟晶透镜」，菜单槽位由用户决定。 |
| 小米普通层与 FN | 普通层 M 为左摇杆向上，按住生效。B 为 Xbox B。FN 层 M 发 LB，B 发 RB，B 上滑／下滑发十字键上／下。与三星共用摇杆时见[优先级](INPUT_STATE_TRANSITIONS.md#共享输出) |
| 攀爬 | [新攀爬层](RECEIVER_UI.md#攀爬层)已部署，升级时未绑定切换入口。进入后 M 左移，B 右移，B 上滑前进、下滑后退，三星独立跳跃 Xbox A。M 上滑退出，按下至退出前会短暂向左 |
| 摇杆方向绑定 | 「输出按键 → Xbox 360 手柄」在 RT 后提供左右摇杆各自的上、下、左、右，共八项，可选按住生效或按下切换。[日常版下拉框实测](C:/rightpad-artifacts/test-results/20261209-stick-bindings-daily-r3/evidence/daily-picker.json) |

**日常版验收（12 月 9 日）**：Windows 回归 914/914 通过。升级前后，小米各移动光标 406 像素并完成一次左键按下和松开；保存的设置逐字节一致。待按需真人验收的项目有 Steam 重启后的布局载入、《地平线：西之绝境》的跳跃与转视角、该游戏和《瑞奇与叮当：时空跳转》的八向 WASD，以及 M 开火跟瞄手感。[升级记录](C:/rightpad-artifacts/test-results/20261209-stick-bindings-daily-r3/final.json)

**12 月 12 日 23:22 三端日常版升级通过。** Windows 与两部手机使用提交 [ecf6ca1](https://github.com/zhqxbmgit/rightpad/commit/ecf6ca10383205ebe21fc5caf30fc97191c3c7b4) 的接收器 DLL 和应用 APK。保留原生桥、启动方式、C-Z1 250 Hz、正式设置与手机布局。已验证小米真实光标移动和左键、三星 MOVE 按住与释放。攀爬开关位置由用户决定，未临时改绑，真机攀爬及游戏手感待验收。[本轮验收](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/final.json) · [七项边界](INPUT_STATE_TRANSITIONS.md#待验证边界)

## 4. 可能中断输入时的恢复要求

升级前备份正式程序、设置及涉及的手机资料，在真实交互桌面验证独立恢复保护已经就绪。切换时确认旧实例退出、端口释放，再核对新实例、桌面、权限和端口。结束前必须用小米在空白测试窗移动真实光标，完成一次普通左键按下和松开。发生故障时，恢复流程须能在用户无法操作电脑的情况下执行。[具体恢复操作](#43-运行实例与控制恢复)

## 项目在本机和 GitHub 的位置

| 项目 | 本机位置 | 用途 |
|---|---|---|
| [rightpad 仓库](https://github.com/zhqxbmgit/rightpad) | `C:\rightpad` | 当前项目，主分支 `main`。手机端在 `android\app`，接收器和回归测试在 `windows`。 |
| [旧 LeftPad 仓库](https://github.com/zhqxbmgit/leftpad) | `C:\leftpad` | 对照旧版左手摇杆、锁向和停车手感。 |
| 开发产物 | `C:\rightpad-artifacts` | 候选包、测试记录和每轮恢复包。[构建与测试入口](DEVELOPMENT_ARTIFACTS.md) |

### 日常接收器所在电脑

电脑配置于 **2026-12-09** 从 Windows 和 NVIDIA 显卡驱动读取，摄像头型号由用户提供。

| 项目 | 配置 |
|---|---|
| 处理器 | AMD Ryzen 7 9800X3D，8 核 16 线程 |
| 显卡 | NVIDIA GeForce RTX 4080 SUPER 独显（约 16 GB 显存），另有 AMD Radeon Graphics 核显 |
| 显示输出 | 采集时由 RTX 4080 SUPER 输出 **3840 × 2160（4K），120 Hz**。 |
| 内存 | 64 GB（32 GB × 2），采集时配置为 4800 MT/s |
| 主板 | 微星 MPG B850 EDGE TI WIFI（MS-7E62） |
| 存储 | 致态 TiPro9000 2 TB NVMe SSD |
| 操作系统 | Windows 11 专业版，内部版本 26300 |
| 摄像头 | OBSBOT Tiny3 |

### 8.2 Git 与项目备份

12 月 12 日升级前已将 [rightpad-20261212-230412.zip](C:/RightpadBackups/rightpad-20261212-230412.zip) 保存到电脑及三星、小米的「内部存储 → Download → Rightpad备份」。[三处核验](C:/rightpad-artifacts/test-results/20261212-230340-full-backup/evidence/backup-verification.json)通过。Git 历史覆盖提交 `ecf6ca1`，包内接收器与两部手机 APK 为升级前版本。12 月 4 日备份仍保留。[本轮升级恢复包](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/recovery/)

## 开发历史

| 时间 | 延续到今天的决定 |
|---|---|
| 9 月至 10 月初 | 从单手机相对触控板起步，接入 Virtual HID 和 Xbox 输出，形成 M-R1 和 C-Z1 两条固定手感路径。[Motion 契约](MOTION_ENGINE.md) |
| 10 月 | 小米 M 支持电脑配键、固定区域和六槽菜单，设置由接收器保存。[右手菜单](MODE_SHORTCUT_MENU.md) |
| 11 月中下旬 | 验证三星移动、小米转视角可以同时进行，两部手机合用一个接收器和一只手柄。接收器定为「引力船坞」，随后加入双手 FN 层。[双机实测](#历史记录-24-统一接收器与新版左手方案) |
| 12 月 1–3 日 | 加入驾驶、攀爬和「烟晶透镜」菜单，用户可自行决定攀爬开关的位置。[攀爬交付](#2026-12-03-通用攀爬切换键日常版) |
| 12 月 4–9 日 | MOVE 支持 Windows 光标选向和三款透明外观；随后输出列表加入八个可绑定的摇杆方向。[MOVE 交付](#2026-12-04-左手-move-三款去掉箭头背后的圆形光晕) · [方向绑定说明](RECEIVER_UI.md) |

### 3.3 桌面倒计时游戏对照

用户启动游戏并验收手感。明确发起对照后，先核对手机、游戏焦点及分工，再按约定倒计时、按住、松开和停车。失焦或断连时结束该轮并释放测试按键。[倒计时实例](#历史记录-33-桌面倒计时游戏对照)

## 工程与资料入口

**2026-12-14 面部输入 T04 用户已验收，T05 已完成隔离验证，待用户验收，未部署。** [普通设置、校准和退出规则](VERIFICATION.md#面部验证-t05)在[验证会话](../windows/Rightpad.Face.Validation/ValidationWorkspace.cs)中实现。普通参数即时试用，手动保存，校准单独确认。写入失败保留旧版与草稿，校准保存失败且会话仍有效时可在暂停中直接重试。退出只在普通参数有差异时提供保存、放弃、返回。写入期间再编辑则保留新稿，不自动退出。遇未知数据版本不覆盖原记录。仅在同一进程共享内存存储模拟重开，未写个人配置，未验证真实文件和跨进程保存。

[首轮 68/69](C:/rightpad-artifacts/test-results/20261214-123704-722-face-t05-r1/evidence/face-tests.log)发现新记录的值比较引入 System.Collections。核对程序集元数据后，验证窗口对该库只允许 EqualityComparer<T>，并补测校准重试，[第二轮 70/70](C:/rightpad-artifacts/test-results/20261214-123820-585-face-t05-r2/evidence/face-tests.log)。再检查不兼容项筛选和退出等待期间鼠标保护。[最终构建](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-build.log)零警告零错误，[回归 71/71](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-tests.log)。[候选](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/candidate/face-validation/Release/)七项文件哈希核对通过，三张示例渲染与 T04 相同，[依赖](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-dependencies.json)和[加载模块](C:/rightpad-artifacts/test-results/20261214-123935-036-face-t05-r3/evidence/face-app-modules.json)未见正式输入通路。仅虚构信号与内存模拟。未开始 T06，五步窗口没有设置或校准入口。

**2026-12-14 面部输入 T03 用户已验收，T04 已完成隔离验证，待用户验收，未部署。** [现行安全释放规则](FACE_ACTIONS.md#t04-安全释放)和[验证方法](VERIFICATION.md#面部验证-t04)。正常放松立即松开。暂时遮挡默认宽限 300 ms，确认换人、丢失目标或设备故障立即清理。面部鼠标左右键各自计时，共用 30 秒上限。任一到期清空全部面部输出，保留手机持有，等新自然状态再触发。用户不会重复绑定或同时按同一个键，内部保留同键保护，不增加操作。Windows「全部松开」已完成核心命令，按钮留到 T06。

[首轮 51/51](C:/rightpad-artifacts/test-results/20261214-122600-257-face-t04-r1/evidence/face-tests.log)。复查后修正持续遮挡在清空后可能再次启动宽限计时的问题，补测持续遮挡、旧回调与关闭。[最终构建](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-build.log)零警告零错误，[回归 53/53](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-tests.log)。独立调度在窗口线程停顿且无新帧时生效，本次单击、遮挡、鼠标上限、推理超时回调分别晚 12.05、7.23、5.31、0.52 ms。仅为本机单轮观测。[候选](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/candidate/face-validation/Release/)三张示例渲染与 T03 一致，[依赖](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-dependencies.json)和[进程模块](C:/rightpad-artifacts/test-results/20261214-122728-066-face-t04-r2/evidence/face-app-modules.json)未见正式输入通路。仅虚构数据和内存模拟，未验证真实硬件与游戏。未开始 T05。

**2026-12-14 面部输入 T03 已完成隔离验证，待用户验收，未部署。** [现行动作设计](FACE_ACTIONS.md)和[回归方法](VERIFICATION.md#面部验证-t03)适用于左右眼闭合、双眉抬起、下巴左右移动。取消冷却时间和释放延时，达到释放线立即结束动作。触发计时允许中途回落到两线之间，最终仍需达标。双眼分类和触发延时并行，确认双眼闭合结束单眼按住。单击默认 25 ms，重叠不补发。缺失信号不能视作自然，保留安全释放。用户单独闭一只眼时另一眼可轻微或明显眯起，几乎不会单独眨眼。个人参数和真实识别效果待测。

[首轮 31/31](C:/rightpad-artifacts/test-results/20261214-120244-069-face-t03-r1/evidence/face-tests.log)。[扩测 33/34](C:/rightpad-artifacts/test-results/20261214-120409-594-face-t03-r2/evidence/face-tests.log)复现等待期间主眼回落、另一眼闭合时误沿用主眼计时。修复并补测双向序列及切换锁定后，[最终构建](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-build.log)零警告零错误，[回归 36/36](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-tests.log)，含 15 种动作组合和 145 个模拟键。[候选](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/candidate/face-validation/Release/)仍显示五步示例，三张渲染与 T02 相同，[离屏进程正常退出](C:/rightpad-artifacts/test-results/20261214-120506-608-face-t03-r3/evidence/face-app-modules.json)。仅人工数据和内存模拟。未开始 T04，未做真实硬件或游戏验证。

**2026-12-14 面部输入 T01 用户已验收，T02 完成隔离验证，待用户验收，未部署。** [人工会话与测试规则](VERIFICATION.md#面部验证-t02)接入原五步示例。会话、采集和判定版本分开核对，按取帧、完成推理和心跳各自的时间检查停滞。旧帧、坏值、失效确认不能触发。故障后清空模拟持有，须另开会话。[首轮 18/18](C:/rightpad-artifacts/test-results/20261214-001154-801-face-t02-r1/evidence/face-tests.log)。复查后清除换版时残留的旧观测并保留原健康期限，增加对应回归。[最终构建](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-build.log)零警告零错误，[测试 19/19](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-tests.log)，[离屏示例正常退出](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/face-app-modules.json)。准备、按住、完成三张渲染与 T01 最终版哈希一致。[T02 示例](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/candidate/face-validation/Release/) · [隔离证据](C:/rightpad-artifacts/test-results/20261214-001312-544-face-t02-r2/evidence/)。仅虚构数据和人工时间，未验证真实进程、相机、本人识别、设备或游戏。未开始 T03。

**2026-12-13 面部输入 T01 完成隔离验证，待用户验收，未部署。** [独立入口](DEVELOPMENT_ARTIFACTS.md#面部验证-t01)仅播放虚构左眼信号，模拟 Xbox A 按下一次、保持、松开一次，忽略过期闭眼消息。可中止，关窗清空。未接入摄像头、识别进程、正式接收器或真实输入。[首轮 7/8](C:/rightpad-artifacts/test-results/20261213-235238-717-face-t01/evidence/face-tests.log)，依赖检查漏列编译器使用的标准库，核对类型并修正后[复测 8/8](C:/rightpad-artifacts/test-results/20261213-235344-618-face-t01-r2/evidence/face-tests.log)。调亮播放中按钮文字并加强加载路径核对后，[最终回归 8/8](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/face-tests.log)，[候选进程正常退出](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/face-app-modules.json)。[最终示例](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/candidate/face-validation/Release/) · [隔离证据](C:/rightpad-artifacts/test-results/20261213-235457-296-face-t01-r3/evidence/) · [设计及任务顺序](C:/Users/zhq/.codex/visualizations/2026/12/12/01a26afc-3ace-7e53-92f7-6f95ef6fb747/rightpad-face-design-review-20261213-v1.0/12-Delivery.md)。未做真人识别、设备或游戏验证，未开始 T02。

**2026-12-12 第 21 项三端部署，第 22 项 Git 与完整备份均已完成。** 下方各轮的「未部署」仅描述当时状态。独立保护在交互桌面核对备份并[布防](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/armed.json)。原接收器 PID 18384 退出，释放两个端口。新进程 PID 26352、守护 PID 21212，接收器只切换一次，旧小米会话自然重连。先升级三星，再升级小米，Windows Runtime RunId 保持 1。[小米新会话](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/new-run.json)和[三星按住与释放](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/left-run.json)均已确认。通过 ADB 在小米触发滑动和点按，空白窗口在切换前、切换后、两机更新后分别测得 336、338、338 像素和一次完整左键。观察 64.5 秒共 58 个快照，鼠标和手柄失败均为零。[保护放行](C:/rightpad-artifacts/test-results/20261212-2315-unified-daily/committed.json)后已核对临时任务退出，未触发实际回滚。

**2026-12-12 第 19 项全局复查完成，已隔离验证，未部署。** [收尾报告](CLEANUP_REVIEW.md)汇总了本轮改动、复测和交付边界。普通 UP 在发出前被暂停打断或本地全部发送失败时，按接触身份走既有取消流程。[旧实现六例中四例失败](C:/rightpad-artifacts/test-results/20261212-221738-review/evidence/release-baseline.log)，[候选重复 180 次通过](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/release-post.log)。Windows [949/949](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/windows-tests.log)，Android [主机复测](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/android-jvm.log)与[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/shared-phone-loopback.log)通过。本次 Git 交付包含复查发现的 4 个新增正式源码、12 个测试文件和 13 份文档，见[提交前的文件清单](C:/rightpad-artifacts/test-results/20261212-223200-final/evidence/file-status.json)。

**2026-12-12 第 18 项诊断、日志和工具整理完成，已隔离验证，未部署。** [原版加新测试](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics-baseline/evidence/windows-tests.log)原有 945 项通过，新增 4 项复现重启首次追加漏轮换、Windows 换行少算一字节、停用后继续采集及关闭后回调异常。[飞行记录](OPERATIONS.md#日志怎么看)已修复这四处问题。MotionTrace 导出摘要复用活动分段。Android 在诊断工作线程内创建逐样本记录器，普通界面保留中断日志。历史实验、恢复脚本及原始资料保留。[Windows 构建](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/windows-build.log)零警告零错误，[回归](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/windows-tests.log) 949/949。[Android 主机](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/android-jvm.log)含诊断 8/8，[APK 构建](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/android-build.log)、[编解码](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/protocols-java.log)、[布局事务](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/remote-layout-java.log)通过，[双手机模拟](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。默认 v2 校验拒绝仓库旧 v1 日志，新增仅供离线的 `-HistoricalV1` 后[历史样本](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/historical-sender.log) 7657 条通过。[合成 v2 和双向版本拒绝](C:/rightpad-artifacts/test-results/20261212-220444-diagnostics/evidence/offline-sender-checks.log)通过。未做本轮真机或游戏验收。

**2026-12-12 第 17 项协议与跨端重复实现整理完成，已隔离验证，未部署。** [原实现加新用例](C:/rightpad-artifacts/test-results/20261212-215510-wire-baseline/evidence/android-jvm.log)复现 Android 接受损坏的 UTF-8 试用标签。现与 Windows 一致拒绝整包，中文与空标签继续可用。输入分发复用各解码器的类型常量，Windows 模拟手机的四个方法移入[测试项目](../windows/Rightpad.Receiver.Tests/PhonePackets.cs)。保留旧 X、旧版 Mode 和攀爬原始 M 接触，未改有效报文格式、默认值和时序。[Windows 构建](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/windows-build.log)零警告零错误，[默认回归](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/windows-tests.log) 945/945，[Android 主机回归](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/android-jvm.log)和[两个 APK 构建](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/android-build.log)通过。新增 [TestProtocolsJava](DEVELOPMENT_ARTIFACTS.md)，同一任务的[双向编解码](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/protocols-java.log)从 Windows 发出 12 份样本、Java 回传 15 份，[布局事务](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/remote-layout-java.log)通过，[双手机模拟](C:/rightpad-artifacts/test-results/20261212-215510-wire/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。未做真机或游戏验收。

**2026-12-12 第 16 项 Android 主界面与生命周期整理完成，已隔离验证，未部署。** [首次夹具编译](C:/rightpad-artifacts/test-results/20261212-213558-activity-baseline/evidence/android-jvm.log)发现脚本匹配类名时忽略了大小写，修正后在[原实现](C:/rightpad-artifacts/test-results/20261212-213558-activity-original/evidence/android-jvm.log)复现右手恢复前台时，触摸取消超时回调在新 OFFER 前提前开启反馈和输入健康显示。现由[主界面状态](ARCHITECTURE.md#线程与生命周期)统一限制，确认前保留搜索中。普通触摸发送原本就等待确认。同步整理电量监听、常亮标志、重复应答、左手路由切换、编辑器返回回调和电源退出。[主机回归](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/android-jvm.log)通过，含 36 个启动组合和 296 项发现检查。[调试包及设备测试包构建](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/android-build.log)成功。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-213558-activity/evidence/shared-phone-loopback.log)复用第 15 项 Windows 测试程序，C-Z1、M-R1 各 9/9。未连接手机，未做真机或游戏验收。

**2026-12-12 第 15 项 Mode、左右 Ring 和驾驶整理完成，已隔离验证，未部署。** [原实现加新增测试](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup-baseline/evidence/windows-tests.log)复现三处问题。三星按住 W 时改绑驾驶开关，松手遗漏释放。[修复](INPUT_STATE_TRANSITIONS.md#待验证边界)覆盖键盘、鼠标侧键和手柄改绑为驾驶或攀爬。驾驶从 Xbox 改为 A/D，模拟在发布设置与 Mode 收到通知之间插入 MOVE，旧会话半舵误输出 1，现按同一份驾驶配置输出 16384 再结束。右环合格 UP 的光标读取从两次减为一次，[按键与空槽](MODE_SHORTCUT_MENU.md#代码位置)共用一次选择和确认逻辑。保留上一轮攀爬层的左摇杆方向和独立跳跃。[构建](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/windows-build.log)零警告、零错误，[Windows 回归](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/windows-tests.log) 945/945，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-212701-mode-cleanup/evidence/shared-phone-loopback.log) C-Z1、M-R1 各 9/9。未做真实设备或游戏验收。

**2026-12-12 攀爬层已按用户确认的方案实施并隔离验证，未部署。** [操作说明](RECEIVER_UI.md#攀爬层)保留原开关入口。M 按下立即左移，允许上滑退出前短暂向左，候选取向上至少 18 dp 且超过横向位移。B 沿用已保存的手势和 400 ms 长按设置，输出右、前、后，滑动选向后锁至抬手。三星独立跳跃，双击连跳，按住换方向不打断。进出各用两声青轴提示。恢复普通层时释放方向和跳跃，未改个人配置或手机产品代码。[构建](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/windows-build.log)零警告、零错误，[Windows 回归](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/windows-tests.log) 942/942。[首次回环](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer/evidence/shared-phone-loopback.log)在攀爬通过后切换驾驶超时，模拟端增加 M 代次确认后，[双机回环](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/shared-phone-loopback.log)及[重复验证](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/shared-phone-loopback-repeat.log)每次均为 C-Z1、M-R1 各 9/9。[一次主机测试](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r2/evidence/android-jvm.log)的无目标线程等待断言失败，未改该测试或发送器，[完整复测](C:/rightpad-artifacts/test-results/20261212-194021-climb-layer-r3/evidence/android-jvm.log)通过。真机的上滑距离、左移时长、提示音和游戏手感待验收。第 15 项其余 Mode、Ring、驾驶清理未在本次展开。

**2026-12-12 第 14 项 Windows UDP 接收与协议分发，已隔离验证，未部署。** [触摸分发](ARCHITECTURE.md#小米普通触控板)复用回调，按报文传入接收时间和设置快照。相同 Release 环境下每组预热 128 包，再分发 10,000 个单样本 MOVE。对比[修改前](C:/rightpad-artifacts/test-results/20261212-185952-udp-baseline/evidence/windows-tests.log)与[候选回归](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/windows-tests.log)，接入 Mode 时当前线程分配量从 3,200,000 降到 1,440,000 字节，未接入时从 1,920,000 降到 1,440,000 字节。测试不计网络收包和真实输出。统一发送会话与来源校验，保留断线后同来源重试取消确认且不续期的行为。[输入协议](INPUT_PROTOCOL.md#statistics-and-gui)已注明收包统计例外，保留此前暂缓的 Mode 入口超时与计数行为。[构建](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/windows-build.log)零警告、零错误，前后回归均 938/938，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-185952-udp/evidence/shared-phone-loopback.log)两档各 8 组通过。未测真实输入延迟或游戏手感。下一项是 Mode、Ring、驾驶与攀爬。

**2026-12-12 第 13 项 Windows 接收器生命周期，已隔离验证，未部署。** [旧版回归](C:/rightpad-artifacts/test-results/20261212-185148-runtime-baseline/evidence/windows-tests.log)复现两项问题。Xbox 创建重试期间触发过绑定 LB 的 M，恢复后新按键仍报输出失败。接收循环结束后连续两次释放，输入清理执行了三次。现在[M 的 Xbox 输出](MODE_CONTROL.md)在创建设备的重试窗口内跳过未能提交的按下，恢复后不补发，须重新按下。已尝试提交的输出故障仍受保护。[生命周期](ARCHITECTURE.md#线程与生命周期)按运行实例隔离手柄回调并统一解除设置订阅，输入清理只执行一次。[构建](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/windows-build.log)通过，[全量回归](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/windows-tests.log) 936/936，覆盖绑定端口失败、重复启停与迟到回调。模拟手柄专项[第一轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-1.log)、[第二轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-2.log)、[第三轮](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/gamepad-3.log)均 42/42。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-185148-runtime/evidence/shared-phone-loopback.log)两档各 8 组通过。未在正式设备上制造启动失败，未做真实桌面或游戏验收。下一项是 Windows UDP 接收与协议分发。

**2026-12-12 第 12 项 Windows 窗口与诊断刷新，已隔离验证，未部署。** [主窗口模型](../windows/Rightpad.Receiver/ViewModels/MainViewModel.cs)按变化通知，进入右手页才读取 M 状态。[诊断模型](../windows/Rightpad.Receiver/ViewModels/RuntimeStatsViewModel.cs)保留跨页速率历史，按需格式化。最小化或隐藏后暂停主窗口定时刷新，[恢复显示](RECEIVER_UI.md)立即更新并重置速率窗口。[旧版专项](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh-baseline/evidence/windows-tests.log)在停止、运行和诊断页三组稳定状态下每 100 次刷新均发出 1,500 次主窗口属性通知。[新版专项](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/ui-settings.log) 9/9，三组均降为 0。[构建](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/windows-build.log)及[全量回归](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/windows-tests.log) 933/933 通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-184511-ui-refresh/evidence/shared-phone-loopback.log)两档各 8 组通过。未实测日常托盘、手机输入、CPU 或游戏表现。按当前清理顺序，下一项是 Windows 接收器运行时与生命周期。

**2026-12-12 Windows 设置清理，已隔离验证，未部署。** [修改前的回归](C:/rightpad-artifacts/test-results/20261212-180306-settings-baseline/evidence/windows-tests.log)复现三项问题。定时刷新会清空 M 手势保存失败的原因，保存新 C 参数会重复提交，运行状态未变时 C 面板每轮仍发出 15 次属性通知。现保留[保存提示](RECEIVER_UI.md)，遇到独立写盘错误时同时显示，直接保存新 C 参数只提交一次，运行状态未变时跳过重复通知。数值范围及默认值见[设置与持久化](ARCHITECTURE.md#设置与持久化)。[最终构建](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/windows-build.log)通过，[Windows 全量](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/windows-tests.log) 930/930，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/shared-phone-loopback.log)两档各 8 组通过。[新旧设置读取对照](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/settings-parity.log)使用[合成样本脚本](C:/rightpad-artifacts/test-results/20261212-180306-settings-r2/evidence/settings-parity.ps1)检查 45 个字段、1,485 组输入，结果和警告一致，未改写样本。未改个人设置，未做真实桌面或手机输入验收。

**2026-12-12 Windows 布局与设置，已隔离验证，未部署。** 旧版[两项测试失败](C:/rightpad-artifacts/test-results/20261212-174151-layout-client-baseline/evidence/windows-tests.log)涉及发送 Run 切换后仍引用旧草稿，以及旧的保留操作误指向新试用。现在未编辑的草稿跟随新会话，有修改的草稿保留并冻结。保留和恢复只针对界面显示的试用。布局预览改用字段比较，设置存储合并延迟保存的取消逻辑并复用 JSON 选项。[首次构建](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-build-size-error.log)遇到 Size 类型歧义，指定 WPF 类型后[重建](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-build.log)通过。[Windows 全量](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/windows-tests.log) 927/927，含[布局专项](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/remote-layout-tests.log) 19/19。仓库已有 LayoutPeer [原联测](C:/rightpad-artifacts/test-results/20261212-174151-layout-client-baseline/evidence/original-java.log) 5 项通过，现由[主机脚本](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/android-jvm.log)编译，新增 [TestRemoteLayoutJava](DEVELOPMENT_ARTIFACTS.md) 入口，[跨语言联测](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/remote-layout-java.log) 7/7。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-174151-layout-client/evidence/shared-phone-loopback.log)两档各 8 组通过。未做真机切换、实际文件保存或桌面输入验收。

**2026-12-12 Android 布局与绘制，已隔离验证，未部署。** [原桥接](C:/rightpad-artifacts/test-results/20261212-173331-layout-baseline/evidence/old-bridge.log)在模拟按住 B 时收到试用请求会停止采集两次。[原本地编辑器](C:/rightpad-artifacts/test-results/20261212-173331-layout-baseline/evidence/old-local.log)允许保存覆盖整屏的草稿。现改为等实际空闲再试用，本地与远程共用[剩余鼠标区检查](../android/app/src/main/java/com/rightpad/capture/LayoutCoverage.java)。[主机回归](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/android-jvm.log)通过，模拟按住 B 时保留原归属，停止采集 0 次。[布局补测](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/coverage-grid.log)覆盖 625 组矩形与逐像素对照。分离[背景绘制](../android/app/src/main/java/com/rightpad/capture/CaptureBackground.java)，统一八个缩放手柄的绘制与命中计算。[APK 构建](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/android-build.log)和[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-173331-layout/evidence/shared-phone-loopback.log)通过。回环未覆盖跨语言布局事务，未做真机触摸或界面验收。

**2026-12-12 Android 控件清理，已隔离验证，未部署。** [旧 X 左右滑动](SCREEN_CONTROLS.md)移至测试源码，保留协议校验、旧布局和 Xbox X 绑定。手柄聚合器按来源一起保存按钮和最短保持时间。[聚合基线](C:/rightpad-artifacts/test-results/20261212-172611-controls-baseline/evidence/GamepadAggregatorTests.log)与[主机回归](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/android-jvm.log)均通过 20 项聚合检查。[构建](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/android-build.log)通过。直接对 APK 使用 dexdump 失败，解压后[核对 DEX](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/apk-comparison.log)确认应用调试包内旧 X 手势相关类从 11 个降到 0 个，测试包仍含历史实现。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-172611-controls/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未做真机或游戏验收。

**2026-12-12 Android 触摸采集，已隔离验证，未部署。** [右手触摸分发](INPUT_STATE_TRANSITIONS.md#接触归属)复用一次控件命中结果，三个工具按钮共用一个手势跟踪器。模拟两次普通 M 接触复用指针编号，[修改前](C:/rightpad-artifacts/test-results/20261212-171650-capture-baseline/evidence/old-view.log)迟到的 MOVE 多触发一次提示，旧 UP 提前结束新接触。[修复后](C:/rightpad-artifacts/test-results/20261212-171650-capture-baseline/evidence/late-mode-fixed.log)新接触等自己的 UP 才结束。未在真机复现。[首次完整回归](C:/rightpad-artifacts/test-results/20261212-171650-capture/evidence/android-jvm.log)因三处测试仍用旧路由接口而未编译通过。更新后[主机全套](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/android-jvm.log)通过，其中触摸分发与反馈 531 项检查。[两种 APK 构建](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/android-build.log)通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-171650-capture-r2/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。

**2026-12-12 Android 发送器，已隔离验证，未部署。** [发送循环](../android/app/src/main/java/com/rightpad/capture/UdpTouchSender.java)按职责拆分，保留原线程、发送顺序和锁。右手 App 暂停后不再为 [Mode 取消](MODE_CONTACT_PROTOCOL.md)定时重试，恢复时仍要求新代次就绪。本机回环中，空闲和按住 M 两种场景暂停 30 秒的累计取消包均从 [967 个](C:/rightpad-artifacts/test-results/20261212-170732-sender-baseline/evidence/mode-pause.log)降至 [1 个](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/mode-pause.log)，手柄安全归零仍各发 3 份。[主机回归](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/android-jvm.log)和 [APK 构建](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/android-build.log)通过。复用上一轮 Windows 测试程序集，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-170732-sender/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未测真机耗电或实际桌面输入。

**2026-12-12 Windows 架构重构，已隔离验证，未部署。** [Mode 重置](../windows/Rightpad.Receiver/ModeSession.Reset.cs)按显式策略保留驾驶或攀爬，原日志名不变。[手柄合并](../windows/Rightpad.Receiver/GamepadStateMerger.cs)按运行实例独立维护，驾驶回正与退出分别使用 0 和空值。新增 3 组模式切换用例后，[重构前基线](C:/rightpad-artifacts/test-results/20261212-140655-mode-baseline/evidence/windows-tests.log) 918/918。重构后增加 5 组手柄用例，[完整回归](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/windows-tests.log) 923/923，[手柄筛选](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/gamepad-filter.log) 41/41。[Android 主机测试](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/android-jvm.log)通过，[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-140655-mode-merger/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。原生依赖沿用正式版，未做真机、桌面或游戏验收。

**2026-12-12 源码清理，已隔离验证，未部署。** 移除无调用的手势校验、运动跟踪状态属性和 Android 无参 M 入口。合并发送会话 ID 读取、旧路由释放报文准备、固定区域布局校验和运动模式分类。未调整手感参数。Windows 复用已部署的原生桥接，[默认回归](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/windows-tests.log) 915/915 通过。[Android 主机测试](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/android-jvm.log)与[调试及测试 APK 构建](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/android-build.log)通过。[双手机模拟回环](C:/rightpad-artifacts/test-results/20261212-134619-cleanup/evidence/shared-phone-loopback.log)在 C-Z1、M-R1 下各通过 8 组。未做真机、桌面输入或游戏验收。

按本轮要求确定操作范围。[工程约束](../AGENTS.md) · [长期协作约定](USER_PREFERENCES_AND_WORKFLOW.md) · [正式程序与依赖路径](#5-主要路径与运行依赖) · [历次版本与现场快照](#8-当前正式版本与现场快照) · [安装与迁移](WINDOWS_INSTALLER.md)

## 新对话提示词

全面了解项目时可复制[新 AI 接手指南](AI_ONBOARDING.md)开头的提示词。日常接手用下面的简短版本。

> 请先只读 `C:\rightpad\docs\NEW_CHAT_HANDOFF.md` 的首页摘要，读到「新对话提示词」为止。简短确认项目位置、GitHub 仓库、我的双手操作条件和小米输入保护约定，然后等我给任务。涉及具体功能、故障或游戏对照时，再按索引查完整历史。

---

## 完整历史记录

以下保存截至 **2026-12-04 19:23** 的交接原文和证据索引。文中的“当前”、PID、键位和授权均按各段日期理解。19:28 更新的三处项目备份见上半部的[最新备份](#82-git-与项目备份)。[返回当前接手状态](#当前接手状态)

按任务跳转：[双手与 MOVE 的早期游戏对照](#历史记录-24-统一接收器与新版左手方案) · [桌面倒计时实例](#历史记录-33-桌面倒计时游戏对照) · [历次正式版本与现场快照](#8-当前正式版本与现场快照) · [历史备份记录](#历史记录-82-git-与项目备份)

### rightpad 新对话完整交接：用户操作条件、开发习惯与当前项目状态

最近交接核对时间 **2026-12-04 19:23:12（北京时间）**。项目位于 `C:\rightpad`，开发产物默认放在 `C:\rightpad-artifacts`。

#### 历史记录 当前接手状态

**小米 14 上的 rightpad 是用户控制这台电脑的唯一方式。** 用户开始前看一眼手机是否连上，使用中看电脑，几乎不会主动退出接收器。凡可能中断输入的操作，先建立本轮独立恢复保护，结束前用小米实测 Windows 光标移动和一次完整的普通单击。[控制恢复要求](#历史记录-4-可能中断输入时的恢复要求)

##### 左手 MOVE 可切换三款 2.5× 箭头，当前使用 Windows 系统光标

三星整屏使用 MOVE，日常设置按 **Windows 系统光标** 选向，输出共享 Xbox 360 左摇杆。电脑「左手 → MOVE 摇杆外观」可选 **13 · 烟熏光锥环**、**16 · 八片光环罗盘** 和 **17 · 极光双弧舵**。点「保存设置」，下次按住三星时使用新外观。当前选用 17 号。三款均已去掉方向指示后方的圆形光晕，底环半径为 26 DIP，箭头采用定稿的 2.5× 比例。两种选向方式和 Xbox／WASD 均支持这三款。[三款去光晕前后对照](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/no-halo/comparison.png) · [17 号日常双机实测](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/input-daily/input-smoke.json)

##### 左手环形菜单已采用「烟晶透镜」

日常版使用用户确认的三成冷灰玻璃、小字和亮橙色窄光晕灯带。左手环内将两个模式开关显示为「攀爬」「驾驶」，数字小键盘的键名简写为 Enter、+、0 等。三星双击当前切 FN。要用三星开环，可在接收器「左手 → 双击用途」选「环形菜单」并保存，六个槽位由用户自行绑定。[日常设置与实测](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/final.json)

##### 「攀爬模式切换」可在各处的输出按键里绑定

**通用攀爬开关已进入日常版，当前尚未绑定，位置由用户自选。** 它和「驾驶模式切换」并列在「输出按键」类型里。小米普通层 M 当前是「单键绑定／未绑定」，小米 B 发 Xbox B，三星双击切 FN。触发攀爬开关后，按住小米 M 可左右横移，此时再按三星发 Xbox A。退出后 M 恢复之前保存的用途。小米普通触控板始终可以转镜头和点击。[统一接收器与左手操作](#历史记录-24-统一接收器与新版左手方案) · [倒计时方法](#历史记录-33-桌面倒计时游戏对照)

| 想做什么 | 操作 |
|---|---|
| 绑定攀爬开关 | 在目标位置的「输出按键」选择「攀爬模式切换」并保存。可用位置包括三星整屏自定义键、左右环形菜单槽位、小米 M 单键和 M 的三个固定区域。 |
| 开始攀爬 | 触发已绑定的按键，或在菜单中确认已绑定的槽位。若绑定在三星整屏自定义键，短单击在已保存的双击间隔结束后切换，双击仍可用于 FN。小米普通层 M 从下一次落指开始负责横移。 |
| 横移或侧跳 | 从 M 向左或向右拨动，横向超过 3 dp 后持续向该侧推满左摇杆，上下偏移忽略。回到横向死区或抬手即回中。按住 M 再按三星可同时触发攀爬键。原已按住的三星需松开再按。 |
| 退出攀爬 | 绑在三星自定义键时，抬起 M 后再点一次三星。用左手菜单进入时，双击三星重新开环，再确认同一槽位。用 M 单键或固定区域进入时，抬手后重新原地轻点 M 即退出。用右手菜单进入时，原地轻点 M 重新开环，再确认同一槽位。横移一趟滑回起点再抬手，仍留在攀爬模式。 |
| 更换跳跃键 | 在「左手 → 攀爬模式 → 三星攀爬时输出」选择键并保存。默认 Xbox A，也可在这里绑定「攀爬模式切换」，供按住 M 时用三星退出。 |

12 月 3 日用独立配置在双机空白窗口实测，三星自定义键、小米 M 固定区域和右手环形菜单均可进入和退出攀爬模式。向左右斜滑只产生横移，抬手回中，横移中三星 Xbox A 可以独立按下和松开。退出后，测试配置中绑定在 M 第一区的 Xbox X 恢复输出。Windows 回归 910/910 通过，覆盖了 M 单键及三个固定区域的进出。[双机实测](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/input-space/input-smoke.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261203-general-climb-output-r1/evidence/windows-tests.log)

正式接收器随后加载用户原来的日常键位，小米普通触控板移动 406 像素并完成一次普通单击，三星 B 正常按下和松开。12:25 再次读取日常设置，文件哈希仍与升级前一致。[正式验收](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/final.json) · [设置与操作](RECEIVER_UI.md)

##### 12 月 3 日上午的左手环形菜单攀爬版本

12 月 3 日的双机空白窗口使用独立配置，临时将开关放在左手菜单下方。两次均由三星双击开环、小米滑动选槽、三星确认。实测左右横移、纯上下滑保持中立、抬手回中、横移中三星 A 独立按下和松开，以及退出后 M 恢复普通单键。日常配置只恢复了 M 用途这一个值，左手双击和两边菜单槽位沿用用户设置。正式实例中，小米触控板移动 406 像素并完成普通单击，三星 B 正常按下和释放。Windows 回归 907/907 通过。游戏内手感待用户体验。[日常版验收](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/final.json) · [左手菜单双机实测](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/input-space/input-smoke.json) · [设置与操作](RECEIVER_UI.md)

##### 12 月 3 日凌晨的固定 M 攀爬版本

12 月 3 日 00:08，正式接收器 PID 30936 和日常守护已核对。双机空白窗口实测了带明显纵向偏移的左右滑、纯上滑和下滑、抬手回中、三星已按住时切入，以及横移时独立按下和释放攀爬键。独立配置实测空格的按下和松开，正式配置实测 Xbox A。首次正式验收因光标位置未确认而重开测试窗，同一接收器完成复测。小米普通触控板随后移动 406 像素，普通单击完整。连续检查 64.1 秒，鼠标与手柄输出失败均为零。正式设置逐字节与升级前一致，临时任务已注销。Windows 回归 905/905 通过。[日常版验收](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/final.json) · [空格双机实测](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/input-space/input-smoke.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/recovery/backup-20261203-000539-706/)

##### 12 月 2 日的 M 四向攀爬验收

**12 月 2 日 23:55，用户试用通过的四向攀爬已设为小米普通层 M 的日常用途。** 从 M 向上、下、左、右轻拨并保持即可持续推向该方向，抬手回中。按着 M 时，三星新按下输出 Xbox A。原本已按住的三星要松开再按才会发 A。平时三星发 Xbox B，双击切 FN。正式设置只改了 M 用途。[设置与操作](RECEIVER_UI.md) · [正式验收](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/final.json)

正式接收器 PID 2804 以默认设置启动。两部手机在空白窗口实测了四个方向、四次抬手回中，以及向左时按下和释放三星 A。小米普通触控板随后移动 404 像素并完成一次普通左键单击。连续观察 64.2 秒，鼠标与手柄输出失败均为零，日常守护正常。首轮因光标位于验收窗外自动恢复过原版。第二轮完成后，试用和升级的临时任务均已注销。[双机实测](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/input-daily/input-smoke.json) · [首轮回退](C:/rightpad-artifacts/test-results/20261202-climb-daily-r1/restored.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261202-climb-daily-r2/recovery/backup-20261202-231648-604/)

12 月 2 日 23:33 开启的不限时试用已结束。当时使用独立设置，两轮三星左手测试均为每 2 秒按一次、持续 30 秒。用户确认「测试通过」后要求升级。[试用记录](C:/rightpad-artifacts/test-results/20261202-climb-unlimited-r1/playing.json) · [试用结束记录](C:/rightpad-artifacts/test-results/20261202-climb-unlimited-r1/promoted-to-daily.json)

**12 月 2 日 23:20，四向攀爬试用已结束，驾驶日常版已恢复。** 试用前保存的普通层 M 是「单键绑定／未绑定」，三星整屏为 Xbox B，双击切 FN。恢复后小米实测移动 404 像素并完成一次普通单击。23:21 核对时日常守护正常，本轮临时任务已注销，正式设置和小米布局均与试用前一致。[恢复记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/restored.json)

12 月 2 日另做了 **M 四向攀爬临时试用**。23:18:57 开启双机空白测试窗，原定 23:26:57（北京时间）到期，关闭或离开窗口也会提前恢复。启动后的小米原 M 区向四方轻拨均输出单轴满幅，三星新按下时 Xbox A 与向左同时成立。原本按住的三星 B 在 M 接管时被释放，小米抬手回中，普通触控板实测移动 406 像素并完成一次左键单击。试用设置独立，日常设置另存于恢复包。复核结束状态时看同目录的 `restored.json`。候选的 Windows 回归为 904/904。[试用窗口记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/playing.json) · [双机输入记录](C:/rightpad-artifacts/test-results/20261202-climb-hands-on-r2/input-trial/input-smoke.json)

##### 驾驶模式已进入日常版

**12 月 1 日 23:54，Windows 接收器和两部手机已进入驾驶日常版。** 按用户选择，驾驶切换留空，小米普通层 M 发 Xbox X、B 发 Xbox B，三星整屏发 Xbox B，双击仍切 FN。日常版以原设置启动，正式设置和小米布局与升级前逐字节一致。小米触控板实测移动 406 像素并完成一次普通左键单击，两机的三个普通按键均收到按下和释放。独立检查完成后，本次升级和试驾的临时任务均已注销。[日常版验收](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/final.json) · [双机实测](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/input-daily/input-smoke.json)

23:34 的《赛博朋克 2077》试驾使用过临时键位，三星 W 管油门，小米 M 切驾驶。在该试驾版的空白窗口内，小米向右、向左分别读到 32767、−32768，两次抬手均回中，退出驾驶后鼠标恢复。23:53 已换回正式设置启动，原定 00:34 的试驾定时恢复已撤销。[试驾输入](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r2/input-trial/input-smoke.json) · [试驾结束记录](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r2/promoted-to-daily.json) · [首轮真实回滚](C:/rightpad-artifacts/test-results/20261201-cp2077-driving-hands-on-r1/restored.json)

在按键类型选「驾驶模式切换」，可绑定三星自定义、小米 M 单键／固定三区域，或左右环形菜单的任一槽位。用菜单进入后，重新打开菜单确认同一槽位即可恢复鼠标。驾驶独立于 FN，进出静默。左手继续控制油门，小米触控板以每次落指处为直行点，只取横向位移。默认输出共享 Xbox 左摇杆横轴，单侧 3 dp 以内回中、25 dp 满舵；也可选键盘 A/D。手指停住保持转向，抬手回中。配套的小米 APK 支持查询当前触点，接收器据此处理长弯和抬手包丢失。[设置与操作](RECEIVER_UI.md) · [输入协议](INPUT_PROTOCOL.md#driving-candidate-2026-12-01)

构建阶段 Windows 回归 **903/903 通过**，Android JVM 回归通过。两套 Android 发送代码与 Windows 模拟设备在 C-Z1 和 M-R1 均完成回环，覆盖左手 RT 持续按住、右手斜滑半舵、静止保持、反打、抬手、A/D 切换及鼠标恢复。[候选包](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/candidate/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/android-jvm.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261201-silent-driving-r3/evidence/dual-phone-loopback.log)

##### 当前日常版与剩余验收

**FN 切层已上线，左手双击已保存为「FN 切层」。** 三星双击一次进入，再双击一次回到普通层。FN 层下，小米按 M 输出 LB，按 B 输出 RB，B 上滑／下滑输出十字键 ↑／↓。两层共用触控板的移动、单击和双击按住拖动。重启接收器或任一手机断连后从普通层开始。要换回环形菜单，在电脑「左手 → 双击用途」选「环形菜单」并保存。[日常版验收](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/final.json) · [双击设置页](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-r3/evidence/gravity-dock/left-fn.png)

**11 月 30 日 00:11，FN 青轴音效已更新到 Windows 日常版。** 三星双击成功进入 FN 时，电脑响一声 135 毫秒的高音。再次双击成功回到普通层时，响一声降低七个半音的 170 毫秒低音。两段录音均按原始幅度的 30% 播放。断连复位、普通按键和环形菜单静音。双机桌面实测中，Windows 默认音频输出与高、低音样本分别匹配一次，顺序正确。该版本的 Windows 回归 895/895 通过，C-Z1 和 M-R1 的双发送器回环均通过。游戏背景音里的辨识度待用户体验。[日常音频输出](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/fn-audio-output.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261129-fn-switch-sound-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261129-fn-switch-sound-r2/evidence/dual-phone-loopback.log)

本次桌面验收用三星双击切层，小米的 M、B 和 B 上滑／下滑均输出预期的手柄按下与释放。FN 中从原 X 区滑动，Windows 光标移动 406 像素，点按得到一次完整的鼠标左键，手柄保持中立。退出 FN 后实测普通层 M 输出 Xbox X、B 输出 Xbox B，松手均释放。本次 Steam 桌面配置的 RB 为空。11 月 29 日上一轮验收时，RB 曾设为切换按住鼠标左键。两轮按各自现场配置验证。[本次双机输入](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/input-daily/input-smoke.json) · [本次 Steam 桌面绑定](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/steam-desktop-rb.json) · [上次双机验收](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/final.json)

**右手日常版只保留 B、M 和触控板。** 11 月 29 日 19:04，Windows 接收器和两部手机曾一起更新到 `20261129-remove-right-x-r1`。B、M 保留原位置，原独立 X 区已并入普通触控板。小米前台实测通过。三星在后台完成安装，当时的手机输入实测使用小米。[小米实机画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-daily.png) · [日常版验收](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/final.json)

11 月 30 日验收 FN 音效时，普通层 M 使用「单键绑定」。 按住 M 输出 Xbox X，松手释放。「按住开火，滑动瞄准」可在接收器「右手」页选择。11 月 29 日启用 FN 时保存了「左手 → 双击用途」。本次音效升级后，正式设置和小米布局均与升级前逐字节一致，两部手机沿用原有 APK。[设置与布局核对](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/final.json)

00:11 核对时，日常接收器 PID 为 **8152**，日常守护进程 PID 为 **7288**。小米已重连，连续观察 61.4 秒，鼠标和手柄输出失败均为零。两项临时保护任务已注销。验收后三星回到原应用任务并恢复息屏，小米继续控制桌面。[日常运行记录](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/committed.json) · [三星收尾](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/samsung-restored.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261130-fn-switch-sound-daily-r1/recovery/backup-20261130-000256-354/)

日常版总览主图采用用户选定的 C-Z1「分翼」，两个引擎后各有一道蓝金光环。左上小屏展示俯视、侧视和后视线稿，船坞背景的型号与说明已移除。[日常总览实图](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png)

- **日常操作。** 接收器打开「引力船坞」总览，关闭主窗口会收至托盘。托盘 **Exit** 默认「取消」，「诊断 → 停止接收器」默认「继续运行」，意外退出可由守护进程恢复。总览在前台时按需读取两机电量，收至托盘、切到游戏或其他页面时停止请求。手机离线约 2.5 秒后在绿色图标旁显示「—」。[接收器界面与行为](RECEIVER_UI.md)
- **两手配置。** 三星 Android 12 的「泊位灯」显示「已连接电脑」「当前按键 B」，顶栏显示本机电量和红色退出键。小米右手主屏有「切换左手」。左手当前使用 **B**，双击间隔 **300 毫秒**，双击切换 FN。另选环形菜单时，已保存的选槽方式是系统光标，上方是 **Esc**。右手在最近验收时使用 **C-Z1、250 Hz**。[三星实机画面](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/samsung-connected.png) · [统一接收器与按键行为](#历史记录-24-统一接收器与新版左手方案)
- **切换 MOVE。** 在电脑「左手」页选择 MOVE，保存后用共享 Xbox 360 左摇杆输出。也可以在同页先选「键盘 WASD（八方向）」再保存。MOVE 原地单击停车，连续两次原地点按会执行已保存的双击用途。菜单选槽也可手动改为「相对位移」，保存后下次打开生效。《毁灭战士：黑暗时代》已在该模式下验证锁光标时能选中 Esc。[三星 MOVE 画面](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/samsung-move.png) · [桌面与游戏对照](#11-月-26-日联测和升级记录)
- **源码基线。** 11 月 29 日 FN 日常版的源码交付包含右手 M 开火跟瞄、移除右手独立 X 键和左手双击 FN，也包含此前上线的接收器意外退出恢复、退出与停止确认、三星当前按键提示、双机连接与电量显示及总览主图。[Git 与项目备份](#历史记录-82-git-与项目备份)
- **待实测。** 新 M 在第一／第三人称射击游戏里同时前进、开火和跟瞄的手感待用户确认。仍需验证 Steam Input 重启后能否加载共享手柄布局、《地平线：西之绝境》里共享摇杆持续前进时能否跳跃落地并转视角，以及新版八方向 WASD 在《瑞奇与叮当：时空跳转》和《地平线：西之绝境》中的表现。已有 W 扫描码对照的具体组合见第 2.4 节。[游戏验收记录](#历史记录-24-统一接收器与新版左手方案)

#### 11 月 26 至 27 日的历史记录

##### 11 月 27 日引力船坞界面定版

用户选定「引力船坞」和 0.8 的设置区留白。后续接收器界面开发沿用此设计，聊天中的 HTML 预览也只保留这一套。总览、左手、右手、运动、布局和诊断是六个一级入口。左手在同页调整 MOVE 输出、双击间隔及六向槽位。右手点按、B/X 与 Mode 在同页编辑。布局在主窗口可直接试用，也可把同一份草稿展开到大窗口。接收器启停和随 Windows 启动的开关在「诊断」。[接收器界面约定](RECEIVER_UI.md)

总览采用用户定稿的闭舱「分翼」星际战机。左上识别屏展示主图中这架战机的三个视角，左侧为俯视，右上为侧视，右下为后视。窗口变窄时，主图、识别屏和标题一起等比缩放。聊天中唯一保留的六页交互预览也使用这张定稿；此前的飞船与座舱选型页已经移除。[日常接收器总览实图](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/evidence/overview-live.png) · [定稿原图](C:/rightpad-artifacts/test-results/20261127-dock-split-three-views-r1/evidence/ships/分翼-三视图小屏.png)

877 项 Windows 回归通过。六页均已离屏渲染，验证了切页保留草稿、从总览保存、右手切换用途及离开布局页暂停轮询。C-Z1 和 M-R1 均通过双发送器回环。15:37 日常 PID 12352 仍持有 UDP 50000/50001，小米为 Connected，鼠标和手柄输出失败各 0。正式 DLL、设置文件与本轮开始时哈希相同。[候选目录](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/candidate/Release/) · [界面截图](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/gravity-dock/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/shared-phone-loopback.log) · [日常版核对](C:/rightpad-artifacts/test-results/20261127-gravity-dock-r4/evidence/daily-postcheck.json)

11 月 27 日 15:58（北京时间），用户在桌面试用「引力船坞」并确认选用。试用进程 PID 12328 使用独立设置副本，小米完成移动和普通单击。原定 16:10:55 回退的任务提前退出，接收器持续正常运行。正式切换前已重新建立独立恢复保护，部署结果见第 8 节。[试用窗口](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r2/trial-ready.json) · [试用输入](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r2/before-handoff/input-smoke.json) · [首次试用回退后的输入实测](C:/rightpad-artifacts/test-results/20261127-gravity-dock-live-r1/after-restore/input-smoke.json) · [正式部署](#2026-11-27-日常版复核)

##### 11 月 26 日联测和升级记录

- **23:49 左手环形菜单手动切换已升级为日常版。** 用户沿用此前《毁灭战士：黑暗时代》的通过结果并明确授权升级。正式 Receiver 采用桌面试用通过的 `20261126-left-ring-navigation-r1`，PID **21564**，在交互桌面通过独立恢复任务监测 **60.9 秒／30 次**后放行。Windows 空白窗口收到小米光标位移和一组普通左键，三星 MOVE 按下时显示提示，松手后关闭，静止按压期间共享手柄保持中立。Windows 检测到一只 Xbox 360。正式设置逐字节一致，保留 **MOVE／150 毫秒／上方 Esc**，旧设置默认「系统光标」。启动项、两部手机 APK 和小米布局均核对一致。前两次分别因验收触控被取消和放行脚本误判而自动回退，之后用触控空闲判定和同一 PID 的输入记录完成升级。临时恢复任务均已注销。[正式核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/recovery/backup-20261126-234737-883/)

- **23:41 左手环形菜单两档候选完成桌面试用，已恢复日常版。** 同一个候选 Receiver PID **11344** 先打开「系统光标」约 **20.150 秒**，再通过「左手」页选择「相对位移」并点击 Save，读到候选设置落盘后重新开菜单约 **20.141 秒**。两轮通过小米滑动覆盖六个方向，均未发出槽位动作或鼠标左键。用户看到系统光标档在滑动时短暂分开，停下后对齐。相对位移档停下后仍错位。前两次分别因提示脚本编码和开菜单前小米仍有位移而中止，均由保护任务恢复。第三次等待光标静止后完成两轮。日常 Receiver PID **29848** 已重新连接，正式 DLL、设置、启动项、两部 APK、小米布局均核对一致，临时恢复任务已注销。用户亲自确认小米可以移动和单击。[系统光标试用](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/round-0.json) · [保存记录](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/saved-relative.json) · [相对位移试用](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/round-1.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-feel-r3/postcheck.json)

- **左手环形菜单手动切换候选已通过隔离验证。** 用户试用只显示槽位高亮后选择手动切换。候选 `20261126-left-ring-navigation-r1` 在接收器「左手」页提供「环形菜单选槽方式」。默认「系统光标」，菜单箭头和高亮跟随 Windows 光标。「相对位移」用菜单箭头显示累计方向，适用于游戏锁住系统光标的情况。点 Save 后下次打开菜单生效，MOVE 和 A／B／X／Y 共用设置。Windows **867 项通过**，包括保存时保持当前菜单的选槽方式、重新打开后双向切换和旧设置加载。C-Z1、M-R1 双发送器回环均通过。候选尚待真机试用，日常接收器 PID **33008** 继续运行，小米在线，正式 DLL 和设置哈希核对一致。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-r1/evidence/left-ring-navigation-loopback.log)

- **23:28 完成左手环形菜单只显示槽位高亮的候选试用。** 用户选择统一相对位移并隐藏菜单自绘箭头。候选 `20261126-left-highlight-ring-r1` 通过 Windows **866 项**回归以及 C-Z1、M-R1 双发送器回环。正式路径在独立任务保护下临时加载候选 DLL，代按三星双击 MOVE 后计时 20 秒，让用户滑动观察高亮。菜单实际可见 **20.187 秒**，到点由三星路由关闭，槽位和鼠标左键输出均为零。日常接收器已恢复至 PID **33008**，原设置、启动项、两部 APK 和小米布局核对一致，小米已重连。候选待用户反馈手感。[试用记录](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-feel-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-feel-r1/postcheck.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-highlight-ring-r1/evidence/windows-tests.log)

- **23:19 左手相对位移环形菜单完成又一轮 20 秒手感试用。** 日常启动路径在独立任务保护下临时加载 `20261126-left-relative-ring-r1`。Codex 代三星双击 MOVE，菜单出现后让用户滑动。计时 **20.007 秒**发起左手路由关闭，菜单实际可见 **20.167 秒**。日志覆盖六个方向，退出时槽位输出和鼠标左键均为零。日常 Receiver 恢复至 PID **11300**，原设置、启动项、两部 APK 和小米布局均核对一致。小米重连后已观察到桌面光标移动，独立任务已注销。前一次修正版也按时关闭，菜单可见 **20.189 秒**。用户手感意见待反馈。[本轮试用](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r3/result.json) · [本轮恢复](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r3/postcheck.json) · [上一轮试用](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-feel-r2/result.json)

- **23:11《毁灭战士：黑暗时代》候选版相对位移选槽联测通过。** 在独立恢复任务保护下用日常启动路径临时加载 `20261126-left-relative-ring-r1` 的 Receiver DLL。候选 PID **9936**。三星双击 MOVE 开菜单后，Windows 系统光标始终位于 `(1920,1080)`，小米滑动产生 57 条带位移的相对鼠标报告，接收器选中上方 Esc。小米单击退出时 Esc 仍选中，Windows 收到一组普通左键，Esc 和槽位动作输出为零。用户确认上方 Esc 高亮、退出关闭、游戏没有暂停。已恢复日常 Receiver PID **25520**，DLL、设置、两部手机 APK 和小米布局核对一致。空白复测窗未获得焦点，用户随后在聊天界面用小米亲自确认移动和单击。临时任务已注销。[游戏证据](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-doom-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-doom-r1/postcheck.json)

- **左手环形菜单相对位移候选已通过隔离验证。** 菜单以打开时的系统光标为圆心。打开以后，小米从新的位移起点累计选向，菜单箭头和高亮随之更新。每个已提交的鼠标计数对应 1 DIP，中性区半径为 12 DIP。Windows **866 项通过**，C-Z1 和 M-R1 双发送器本机回环均验证了系统光标固定时 MOVE 双击和面键双击仍可选槽、三星确认按住及松手、小米单击退出。滑动期间右手继续发送相对鼠标。日常接收器 PID **28972** 在线，候选待《毁灭战士：黑暗时代》复测。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-relative-ring-r1/evidence/left-relative-ring-loopback.log)

- **23:06《毁灭战士：黑暗时代》正式版能开、能关左手环形菜单，槽位选向受系统光标限制。** 正式 Receiver PID **28972**，游戏全程前台。Codex 代按三星双击 MOVE，用户看到菜单。小米滑动时，用户看到视角转动，槽位未高亮。Windows 收到 520 条带位移的相对鼠标报告，716 次导航采样中，光标离开圆心最多 **2 像素**，中性区半径为 **24 像素**。用户在圆心用小米单击，菜单关闭。Windows 收到一组左键按下和松开，Esc 输出为零。正式设置核对一致，小米在线。[测试结论](C:/rightpad-artifacts/test-results/20261126-left-combined-doom-ring-r1/result.json) · [游戏输入采样](C:/rightpad-artifacts/test-results/20261126-left-combined-doom-ring-r1/samples.csv)

- **23:03《哈迪斯》正式版 X 和三星确认槽位通过。** 正式 Receiver PID **28972** 在同一进程中将左手用途临时保存为 X。用户确认 X 对应普通攻击。Windows 测得单击一组 X 按下与松开，按住持续 **890 毫秒**后释放。双击只输出第一下的 X，第二次接触按下时环形菜单已打开。用户确认第一次出招顺手。小米选中上方 **Esc** 后，三星确认关闭菜单。Raw Input 收到一组 Esc 按下和松开，鼠标左键为零，用户确认游戏正常暂停。结束后已恢复原来的 **MOVE** 用途，设置文件逐字节一致，小米在线。[X 联测结果](C:/rightpad-artifacts/test-results/20261126-left-face-hades-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-left-face-hades-r1/final.json)

- **22:53《哈迪斯》正式版 MOVE 停车、开菜单和退出全部通过。** 正式 Receiver 仍为 `20261126-left-combined-ring-r1`、PID **28972**。游戏全程前台，Codex 代按三星，用户用小米选向和单击。MOVE 松手后 105 次采样维持 `(-30429,-12158)`。单击后摇杆回中，随后 125 次采样保持中立，菜单保持关闭。双击打开环形菜单，小米将上方已绑定的 **Esc** 方向保持选中后单击。Windows Raw Input 收到一组鼠标左键按下和松开、零个 Esc 边沿。用户确认角色停下、菜单关闭、游戏未暂停。首轮提示窗在加载阶段失败，实际输入测试在 Windows PowerShell 重启提示窗后完成。试验结束时小米在线，Receiver 和本轮开始时的原设置均已核对。[测试结论](C:/rightpad-artifacts/test-results/20261126-left-combined-hades-r2/result.json) · [游戏输入采样](C:/rightpad-artifacts/test-results/20261126-left-combined-hades-r2/samples.csv)

- **19:42 左手 X／MOVE 共用环形菜单已升级为日常版。** 正式 Windows 包为通过双机联测的 `20261126-left-combined-ring-r1`，Receiver PID **28972**。独立恢复任务核对正式目录、候选和备份后切换，并完成 **62.8 秒／31 次**持续健康检查和放行。两部手机已重连。通过 ADB 实测三星 X 按下、保持和释放，以及小米光标移动和普通左键按下／松开。Windows 识别一只共享 Xbox 360。原设置文件、两部手机 APK、小米布局和登录启动项核对一致。新版从原设置读取 X 作为左手主用途，沿用原槽位和 **150 毫秒**双击间隔。临时保护任务已注销，升级前版本和设置备份保留。[正式核对](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/mouse-restored-fullscreen.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-left-combined-daily-r1/backup-release/)

- **19:38 左手 X／MOVE 共用环形菜单双机桌面联测通过。** 两部实机由 ADB 操作，同一候选 Receiver 实例沿用 150 毫秒间隔。X 单击测得一次按下和释放，按住 780.8 毫秒后正常释放。X 双击只产生首触的一组 X 按下和释放，第二次按下开菜单。MOVE 锁定前进后原地点按从 `(0,32767)` 回中。重新锁定后双击，第一次松手停车，第二次松手开菜单。两种入口均在临时绑定 Xbox Y 的可见上方扇区内用小米单击退出。每次各收到一组普通左键按下和松开，槽位输出为零。正式 Receiver 已恢复至 PID **14636**，正式 DLL、设置、两部手机 APK、小米布局和登录启动项核对一致。小米移动、单击、双击拖动及松手释放复测通过，临时恢复任务已注销。[X 联测](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/x-result.json) · [MOVE 联测](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/move-result.json) · [恢复记录](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/final.json) · [收尾核对](C:/rightpad-artifacts/test-results/20261126-left-combined-desktop-r1/postcheck.json)

- **左手双击菜单已并入面键和 MOVE，候选版隔离验证通过。** 「左手」页可选 A、B、X、Y 或 MOVE，所有选项共用槽位和「左手双击间隔」。面键第一次按下立即输出，松手释放。第一次按住最多 300 毫秒且间隔合格时，第二次按下开菜单并接管该触摸。MOVE 第一次原地点按停车，第二次原地点按在松手时开菜单。旧独立菜单设置继续使用已保存的面键、槽位和大小。小米单击退出沿用普通左键。Windows **865 项通过**，双发送器在 C-Z1、M-R1 回环均通过。当时日常接收器为 PID **22640**，小米连接正常。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-combined-ring-r1/evidence/left-combined-ring-loopback.log)

- **19:23 左手环形菜单单击退出的候选版双机桌面联测通过。** 两部实机由 ADB 操作，使用同一 Windows 候选 `20261126-left-ring-click-dismiss-r2`。独立入口点按三星一次，MOVE 入口沿用日常版 150 毫秒的双击设置。两次通过轮均用小米滑到临时绑定 Xbox X 的可见上方扇区，再单击一次。窗口各收到一组左键按下／松开，环形菜单关闭，接收器没有槽位输出，XInput 分别 113、114 次采样保持中立。首轮选向越过可见外沿，第二轮独立入口的短距微调被当成单击。独立入口改用较长滑动后复测通过。正式 Receiver 已恢复至 PID **22640**，正式 DLL、联测前设置、两部 APK 和小米布局核对一致。小米移动、单击、双击拖动和松手释放复测通过，三轮临时恢复任务均已注销。候选待用户决定是否升级。[独立入口](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r3/standalone-result.json) · [MOVE 入口](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r2/move-result.json) · [日常恢复](C:/rightpad-artifacts/test-results/20261126-left-ring-click-desktop-r3/final.json)

- **左手环形菜单的右手单击退出已通过隔离验证。** 独立菜单和 MOVE 双击打开的菜单都支持小米触控板单击退出。光标可停在任意位置，接收器关闭菜单并照常发送一次鼠标左键。高亮槽位不执行。滑动仍用于选向，三星确认仍可按住和释放槽位动作。Windows **863 项通过**，两套 Android 发送器在 C-Z1 和 M-R1 本机回环中均通过。当时日常接收器为 PID **20708**，小米连接正常。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-click-dismiss-r2/evidence/left-ring-click-loopback.log)

- **19:10 MOVE 双击与间隔设置已升级为日常版。** 用户明确要求先升级。正式 Windows 包为 `20261126-move-ring-interval-r2`，新 Receiver PID **20708**。独立恢复任务核验本轮发布与备份后切换，已通过 **60.9 秒／30 次**持续健康检查。两部手机均已重连并沿用现有 APK，Windows 只识别一只 Xbox。三星的日常用途仍为 **X**，按住和释放已实测。小米的移动、单击、双击拖动及释放均已实测。正式设置和小米布局哈希一致，登录启动项指向正式 EXE，临时恢复任务已注销。「左手」页可选 MOVE、配置菜单槽位、调整 `MOVE 双击间隔`。当前间隔为 **150 毫秒**，可在 **50–1000 毫秒**间调整，点 Save 后运行中生效。候选期的 400 毫秒为试验值，手动手感待用户体验。[正式核对](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/final.json) · [双机输入](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/mouse-restored-fullscreen.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-daily-r1/backup-release/)

- **19:02 MOVE 双击间隔已通过候选版双机联测。** 在 Windows 候选接收器的「左手」页，将「MOVE 双击间隔」从 **150 改为 400 毫秒**并点击 Save。保存前的慢双击估计间隔约 **269 毫秒**，停车后没有打开菜单。保存后的第一组按同一脚本执行，估计间隔约 **281 毫秒**，第二次松手打开菜单。两次测量均为第一次回中至观察到第二次 DOWN 日志的近似间隔。候选 PID **32280** 的创建时间前后一致。400 毫秒是这轮的试验值。日常接收器已恢复为 PID **33672**，三星回到 **X**，正式 DLL、设置、两部手机 APK 和小米布局均核对一致。首次恢复检测的光标移出了小测试窗口，随后在全屏空白窗口补测小米移动、单击、双击拖动及松手释放，全部通过。临时恢复任务已注销。[保存前后对照](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-desktop-r1/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-desktop-r1/final.json)

- **MOVE 双击间隔已在 Windows 候选版开放调整。** 接收器「左手」页的「MOVE 双击间隔」可直接输入或用加减按钮调整，范围 **50–1000 毫秒**，旧设置文件默认 **150 毫秒**。它量的是第一次松手到第二次按下的最长时间。点 Save 后，接收器用新值判定下一组双击。保存会清除未完成的双击，当前菜单和已按住的动作可以正常结束。「Tap」页的右手间隔是独立设置。Windows **861 项通过**，已用固定时序验证保存前后、间隔边界、菜单持键和写入失败，本机双发送器回环在 C-Z1 和 M-R1 均通过。日常接收器 PID **22372** 继续运行。[候选目录](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-ring-interval-r2/evidence/move-ring-loopback.log)

- **18:49 MOVE 双击开菜单双机桌面复测通过。** 用户授权 Codex 通过 ADB 代操作两部手机。单击使锁定的左摇杆回中。首轮双击的接触间隔估计约 157 毫秒，超过候选的 150 毫秒，菜单未开。去掉脚本额外等待后，使用同一候选复测，Windows 先读到回中，约 39 毫秒后收到第二次按下日志，第二次松手才出现环形菜单。小米选中上方 X，三星确认后 Windows 连续 90 次读到 X，松手释放。另一轮在第二次按住时用小米选向，松手后连续 83 次读到左推 `(-32768, 0)`，菜单未开。两轮均已恢复日常版，当前 Receiver PID **22372**，三星回到 **X**，正式 DLL、设置、手机 APK 和小米布局核对一致，小米移动、单击和双击拖动复测通过。两轮临时恢复任务已注销。150 毫秒的手动手感待用户体验。[首轮时序](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r1/samples.csv) · [通过轮记录](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r2/result.json) · [恢复核对](C:/rightpad-artifacts/test-results/20261126-move-ring-desktop-r2/final.json)

- **MOVE 双击打开左手环形菜单已完成隔离验证。** 在 MOVE 锁定行走时，第一次原地点按在松手时立即停车。每次按住最多 300 毫秒、第一次松手到第二次按下最多 150 毫秒、两次均未选出方向时，第二次松手打开同一套左手菜单。「左手」页选 MOVE 就能配置共用槽位。再次按三星确认时沿用左手菜单的按住和松手释放。选出方向、丢失接触、断连或切换用途会中断双击。Windows **860 项通过**，Android 主机测试通过。两套实际发送器在 C-Z1 与 M-R1 本机回环中均完成锁定、双击停车并开菜单、右手选槽、左手输出 X 和松手释放，右手 B 在整个过程中保持。候选沿用现有 APK，日常接收器 PID **31412** 和正式设置已只读核对。下一步按用户安排做双机桌面联测。[候选目录](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-ring-r1/evidence/move-ring-loopback.log)

- **18:39 左手独立环形菜单双机桌面联测通过。** 用户授权由 Codex 通过 ADB 操作两部手机。在空白测试窗口内，三星点按开菜单、小米上滑选中绑定 Xbox X 的上方槽位、三星确认后关闭并产生一组 X 按下和释放，Windows 测得约 113 ms 按下。小米在左手菜单内点按无鼠标单击。三星长按期间可移光标，双手同时按 X 后，三星先松手的 85 次采样均为 X，直到小米松手才回中。中心确认无按键输出，左右手菜单互斥也通过。三星持键时退出 App，从发起 ADB 退出命令到采到释放约 386 ms。全程 Windows 识别到一只 Xbox。已恢复正式接收器 PID **31412** 和三星的 **X** 用途，正式 DLL、设置、两部手机 APK 和小米布局均与试验前一致，小米移动、单击和双击拖动已复测，临时恢复任务已注销。[输入记录](C:/rightpad-artifacts/test-results/20261126-left-ring-desktop-r1/result.json) · [收尾核对](C:/rightpad-artifacts/test-results/20261126-left-ring-desktop-r1/final.json)

- **左手独立「环形菜单」已完成首轮开发和隔离验证。** Windows 候选版的「左手」页提供第六种用途。点三星打开六扇区菜单，小米移动系统光标选方向，再按三星确认并关闭。轻点产生一组按下与释放，按住则持续到三星抬手。中心和空槽用于直接关闭。左手槽位、大小可独立保存，左右手菜单同时只开一个。Windows **855 项回归全过**，Android 主机测试通过。两套实际发送代码在 C-Z1、M-R1 两种模式下均通过本机回环，验证了右手点按不误触、双手共持 X、取消左手后右手 B 继续保持，以及菜单关闭后的右手单击。此版按实际系统光标选槽，游戏把光标固定在中心时会停在中性区。候选沿用两部手机的日常 APK。正式接收器 PID 24128 继续运行，设置哈希与本轮开始时一致，三星的正式用途仍为 X，小米连接正常。下一步按用户安排做双机桌面联测；MOVE 连续两次原地点按开菜单留待下一轮开发。[候选目录](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/windows-tests.log) · [Android 主机测试](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/android-jvm.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-ring-r2/evidence/left-ring-loopback.log)

- **18:05《哈迪斯》日常版 MOVE 双机实测通过。** 用户选择右上，确认角色向右上起步，松开三星后继续走，小米左右滑动和冲刺结束后仍继续走，再点三星停车。约 10 秒锁定期共 630 次 XInput 采样均为 (29949, 13295)，停车后回中。前两次倒计时沿用了只接受以向上为主的判定，提前结束；完整轮次允许任意非零方向，由用户确认画面与所选方向一致。全程使用正式接收器及日常 APK。测试后左手已保存为 X，设置文件哈希与测试前一致，小米移动、单击和双击拖动已复测。[完整轮次采样](C:/rightpad-artifacts/test-results/20261126-daily-hades-r1/game-180429/axes.csv) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-daily-hades-r1/mouse-restored.txt)

- **11 月 26 日，相对位移 MOVE 已升级为日常版。** 正式 Receiver 使用两款游戏通过的 `20261126-move-relative-r1`，三星 Android 12 和小米使用同一 `20261126-left-route-fix-r1` APK，仍分别选左手和右手。当前左手为 **X**；在正式接收器「左手」页选 A／B／X／Y／MOVE 并点 Save 即可切换。升级后正式环境 X → MOVE → X 实测通过，只有一只 Xbox；MOVE 前推锁定后，小米移鼠标及按 X 的 142 次采样全部保持前推，重新选向后锁定左移，点按回中。小米桌面移动、单击、双击拖动复测通过。原设置逐项核对，新增 `leftMoveEnabled=false`；小米布局哈希一致。原登录项指向升级后的正式 EXE，本轮未重启 Windows。[升级确认](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/committed.json) · [正式 MOVE 验证](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/axes-175907/result.json) · [右手实测](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/mouse-daily.txt) · [升级前备份](C:/rightpad-artifacts/test-results/20261126-move-daily-r1/backup/)

- **17:53《毁灭战士：黑暗时代》相对位移 MOVE 双机验证通过。** 用户确认已打开游戏的左摇杆选项，沿用此前相同的候选版本、动作和分工。用户确认这轮人物起步、转视角时继续走、跳跃落地后继续走，点按三星后停车。三星松开后的约 10 秒，Windows 630 次 XInput 采样均为 (−7163, 31975)，停车后回到 (0, 0)。两部手机和接收器已恢复日常面键版，三星为 X，小米移动、单击和双击拖动复测通过。[本轮游戏采样](C:/rightpad-artifacts/test-results/20261126-move-doom-r2/game-175307/axes.csv) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-doom-r2/mouse-restored.txt)

- **17:44《毁灭战士：黑暗时代》MOVE 游戏验证未通过，停在人物起步。** 用户看到摇杆，上滑小米后摇杆移动、视角抬头，人物没有向前走。三星松开后的约 10 秒，Windows 端 626 次 XInput 采样均为 (0, 32767)，点按后回到 (0, 0)。游戏是否接纳左摇杆、该游戏的实际 Steam Input 映射及鼠标与手柄混用的影响尚待区分。下轮可对照单独前推同一只 Xbox 左摇杆、随后叠加右手鼠标位移时的游戏表现。两部手机和正式接收器已恢复日常面键版，小米移动、单击和拖动复测通过。[本轮轴值](C:/rightpad-artifacts/test-results/20261126-move-doom-r1/game-174329/axes.csv) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-move-doom-r1/mouse-restored.txt)

- **17:30《赛博朋克 2077》相对位移 MOVE 双机实测通过。** 用户确认这一轮蓝色指示点随小米上滑、人物起步，松开三星后转视角和跳跃落地均继续前进，点按三星后停车。选向阶段的 323 次采样中，系统光标始终在 (960, 540)；三星松开后的 10 秒里，静止、转视角、跳跃三个阶段共 620 次采样，左摇杆始终为 (2997, 32630)，停车后回到 (0, 0)。通过组合为 Receiver `20261126-move-relative-r1` 和 APK `20261126-left-route-fix-r1`。两机和接收器已恢复日常面键版，三星为 X，小米移动、单击和拖动复测通过。[本轮游戏采样](C:/rightpad-artifacts/test-results/20261126-move-relative-2077-r1/game-173021/axes.csv) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-relative-2077-r1/mouse-restored.txt)

- **固定光标时的 MOVE 选向已通过隔离验证，待游戏复测。** 本轮候选接收器在三星按下时用 Windows 光标定位提示中心，同时记下右手已输出的相对鼠标位移总量。按住期间和松开时，两轴相对按下时的变化决定提示点位置和左摇杆方向。双发送器回环将模拟光标固定在 (960, 540)，使用实际 Android 发送器、候选接收器及模拟鼠标和 Xbox。C-Z1 和 M-R1 都测得上滑时左摇杆为 (0, 32767)，松手后右手横滑、按键和松键时持续向前，原地点按及取消均回中。Windows 848 项回归及 Android 主机测试通过。日常设备继续使用面键版；下轮游戏验证组合为 Windows 候选 `20261126-move-relative-r1` 和已有修复 APK `20261126-left-route-fix-r1`。[双发送器回环](C:/rightpad-artifacts/test-results/20261126-move-relative-r1/evidence/relative-loopback.log) · [Windows 回归](C:/rightpad-artifacts/test-results/20261126-move-relative-r1/evidence/windows-tests.log)

- **17:16《赛博朋克 2077》修复版 MOVE 复测停在选向。** 三星冷启动的首次按住已被接收器接受。用户确认看到了摇杆、已在小米上滑，人物没走。小米的一次上滑期间接收器的累计鼠标 Y 输出从 41 变到 −151，但选向阶段的 319 次 Windows 采样中，系统光标始终在同一位置，Xbox 左摇杆也始终为 (0, 0)。当前 MOVE 通过系统光标相对按下点的位置选向；本轮没有形成前进方向。跳跃、落地和停车留待选向通过后再验。下一步建议在隔离环境用固定系统光标复现，验证通过右手相对位移选向。两部手机和接收器已恢复日常面键版，小米移动、单击和双击拖动复测通过。[游戏轴值和光标采样](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/game-171614/axes.csv) · [接收器记录](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/log-trial/receiver.log) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-move-fixed-2077-r1/mouse-restored.txt)

- **17:13 左手 MOVE 冷启动故障已定位并修复，双机桌面复测通过。** 修复前，三星 Android 12 上两个独立 App 进程生成了相同的左手会话编号 `7D81A16796E0D138`。接收器按旧会话丢弃了三星新发的按下报文，切到 X、再保存 MOVE 都无法恢复。左手发送器现用 `SecureRandom` 为每条新连接生成 64 位会话编号，保留原报文和过期输入处理。修复后，接收器直接读取已保存的 MOVE、三星退出并冷启动 App、同一接收器保存 X 再切回 MOVE 三种情形均通过。两次 App 启动的首次按住都在光标处显示摇杆；三轮都实测了向前锁定、小米移鼠标和按 X 时继续锁定、换向及点按停车。候选 APK 为 `20261126-left-route-fix-r1`，候选 Receiver 为 `20261126-move-startup-diag-r1`。两部手机和接收器均已恢复日常面键版，三星 X 及小米移动、单击、拖动复测通过。下一项按用户安排，用修复版重做《赛博朋克 2077》游戏验证。[首次按住](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/axes-171016/result.json) · [三星重启后的会话编号](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/samsung-route-ids.txt) · [切回 MOVE](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/axes-171158/result.json) · [恢复后小米复测](C:/rightpad-artifacts/test-results/20261126-left-route-phones-r1/mouse-restored.txt)

- **16:55《赛博朋克 2077》MOVE 直接摇杆验证未通过。** 用户按提示上滑小米，未看到摇杆，人物未前进。三星 5 秒按住阶段的 320 次 XInput 采样均为 (0, 0)，Windows 光标采样始终为 (960, 540)，未观察到 MOVE 提示窗口。两机均发现同一接收器，三星代按坐标在左手按钮内；右手触控采样有增长，游戏阶段收到 A、B。随后在同一进程、同一配置的桌面空白窗口对照，三星按住也未出现提示。尚需定位左手 DOWN 是否到达并进入 MOVE，以及提示是否创建；本轮无法验收锁定、跳跃和停车。两机及接收器已恢复日常面键版，小米移动、单击和拖动已复测。[游戏轴值](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/game-165511/axes.csv) · [桌面对照](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/axes-165640/result.json) · [恢复后右手复测](C:/rightpad-artifacts/test-results/20261126-move-2077-r1/mouse-restored.txt)

- **16:50 左手 MOVE 真机桌面联测通过。** 两部手机使用同一候选 APK，正式 Windows 桌面只读采到一只 Xbox。三星按下时光标位于 (3523, 1613)，提示中心位于 (3522.62, 1612.62)。松手向前锁定后，小米移动和按 X 期间的 145 次采样均保持左摇杆 (0, 32767)。重新选向后锁定 (-32768, 0)，原地点按回中；再次锁定后三星退出也回中，小米独立移动、单击和拖动通过。试用后两部手机和接收器均已恢复日常面键版，三星为 X，小米布局及正式设置哈希与试用前一致。下一项是按用户安排用 MOVE 直接输出左摇杆做游戏验证。[轴值与提示中心](C:/rightpad-artifacts/test-results/20261126-move-desktop-r1/axes-164834/result.json) · [日常状态](C:/rightpad-artifacts/test-results/20261126-move-desktop-r1/final.json)

- **左手 MOVE 候选已通过隔离验证。** 新版以左手按下时的 Windows 光标为中心显示摇杆，右手选向，正常抬手锁定，再次按住可转向，原地点按停车。Windows 848 项回归、Android 主机测试和双发送器回环均通过。候选接收器和 APK 见任务 `20261126-left-move-r2`；本轮覆盖隔离验证。当前日常版本仍为下方 16:24 部署的面键版。MOVE 本轮输出共享 Xbox 左摇杆，左手环形菜单留待后续。[Windows 回归](C:/rightpad-artifacts/test-results/20261126-left-move-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261126-left-move-r2/evidence/shared-phone-loopback.log)

- **16:29《赛博朋克 2077》正式版双机联测通过。** 按本轮的 Steam Input 布局，三星整屏 X 用于前进，小米负责转视角和跳跃。用户确认四项全部通过：按住 X 后人物前进，转视角时继续走，跳跃落地后继续走，松开 X 后停下。Windows 在同一只 Xbox 360 上测得 X 连续按住 9.983 秒，期间收到 B 和 A，X 持续按下。下一项计划是新版左手 MOVE 的选向、锁定和停车。[本轮输入记录](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/evidence/cyberpunk-162857/events.txt)
- **16:24 正式部署。** 三星 Android 12 选左手，小米 14 选右手，两机使用同一 APK，已自动连上同一个正式 Receiver，共用一只 Xbox 360。左手整屏面键当前为 **X**，可在 Receiver 的「左手」页选择 A／B／X／Y 后点 Save。右手相对鼠标、单击、双击拖动已通过正式版本桌面复测。原登录项指向此次已更新的 EXE；本轮未重启 Windows。原设置已核对，新增三星专用以太网 UDP 50001 发现规则。安卓 12 支持保留至用户换机。新版左手 MOVE 和环形菜单待开发。[正式运行记录](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/evidence/daily-final.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261126-unified-daily-r1/recovery/backup-20261126-162019-714/)

##### 13:14 及此前的方案与试验记录

- **倒计时实验可随时调整。** 每轮按用户最新要求安排时长、动作、顺序、分工和观察项目。[第 3.3 节](#历史记录-33-桌面倒计时游戏对照)保留了《地平线》MOVE 对照的操作示例。
- **已定方案。** 在 `C:\rightpad` 内开发同一个 Android App 和 Windows Receiver。两部手机各选左手或右手，同时操作同一台电脑。Receiver 将两手的按键和摇杆状态合并到同一只 `libvirtualhid` Xbox 360，右手另行输出相对鼠标，Steam Input 保持开启。左手整屏单键，四个面键、MOVE 和环形菜单共六种用途在 Receiver 切换；两个环形菜单同一时间只开一个。`C:\leftpad` 仅用于参考功能和操作行为。新版左手功能按 `C:\rightpad` 的架构独立实现，禁止照搬旧实现或直接复制粘贴旧项目代码。[完整方案](#历史记录-24-统一接收器与新版左手方案) · [本地路径与仓库](#5-主要路径与运行依赖)
- **最近一次现场状态。** 11 月 26 日 13:14 的《地平线：西之绝境》MOVE 测试结束后，左手机已重新连上旧 LeftPad 接收器（PcDs4Server，PID 20352，键盘模式，手机选回 MOVE），右手运行正式 Rightpad.Receiver（PID 20176）。00:13 记录的 PID 7464 属于较早的共享手柄试验。下次接手先只读核对实际进程和连接，保留试验目录和恢复资料。[共享手柄试验计划与恢复身份](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/plan.json)
- **《地平线：西之绝境》MOVE 扫描码对照。** 两轮均用左手 MOVE 锁定 W 扫描码、右手 rightpad 转视角，Steam Input 开启。13:10 右手按钮绑定游戏动作“跳跃／抓钩”，人物能跳起，落地后停步；移动鼠标未打断前进。13:14 仅把同一按钮改绑键盘空格，用户确认落地后继续前进，移动鼠标也未打断。Windows 在 13:14:27.081 和 13:14:27.112 分别采到空格按下和松开，两次 W 均为按下，直到单击 MOVE 停车才释放。[W 与空格采样](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/key-states.log)
- **《瑞奇与叮当：时空跳转》键盘对照。** 游戏内前进绑定 W，右手 B 经 Steam 映射 W 可以前进。旧左手键盘模式下，MOVE 显示摇杆但人物未前进，普通 × 直接发送虚拟键 W 并按住约 3 秒也未前进。12:57 用同一左手机的普通 × 改发 W 扫描码（0x11），从 12:57:08.531 按到 12:57:11.533，用户确认人物移动。[普通 × 测试日志](C:/Users/zhq/AppData/Local/Temp/LeftPadWScan-1a59471c72704b0c9b44906f182c104b/trace.log)
- **MOVE 键盘模式已在该游戏通过。** 13:02，左手机按住 MOVE 约 5 秒，右手向上选向，松开 MOVE 后接收器锁定方向并持续按住 W 扫描码（0x11）。用户确认松手后人物持续前进，右手跳跃落地后继续走，移动鼠标也能继续走。约 10 秒后单击 MOVE，日志记录 W 释放，用户确认人物停下。该轮使用临时扫描码输出，正式统一接收器仍待开发。[MOVE 测试日志](C:/Users/zhq/AppData/Local/Temp/LeftPadMoveScan-1795669270409/trace.log)
- **已经验证。** 《哈迪斯》用 MOVE 选向，松手后持续行走，右手动作生效，移动鼠标可继续走，点 MOVE 停车。《赛博朋克 2077》用左手机 × 输出共享 Xbox X，经该游戏的 Steam 布局映射为左摇杆前推；用户确认前进中能跳跃，落地后继续走，滑动转视角也能持续前进。[2077 原始采样](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/2077-cross.csv)
- **开发进度。** 当前试验沿用旧左手机 App，验证了共享接收器上的 MOVE 和 ×；正式统一 App 的角色切换、完整左手功能和 Receiver 两页设置仍待实现。共享手柄的 Steam 布局保存及重启后加载、《地平线：西之绝境》在共享模式下的表现也待验。下一步由用户指定。[当前试验版源码](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/src)

> **开发期间的操作条件**　右手 rightpad 是用户控制这台电脑的唯一方式。开发中可以暂时断开连接，结束前必须恢复到用户能继续用右手操作电脑的状态。若中断输入，恢复过程须能在用户无法操作电脑时完成。[控制恢复](#43-运行实例与控制恢复)

> **开发目标**　左右手各用一部手机，在同一局域网同时操作同一台 Windows 电脑。左手只能单指单击、双击和原地按住，右手在另一部竖屏手机上单指操作。新版将在 rightpad 中重写 LeftPad，两部手机使用同一个 App，连接同一个 Receiver，左右手的手柄输入合并到同一只 `libvirtualhid` Xbox 360，右手另行输出相对鼠标。[操作方式](#21-实际操作方式) · [统一接收器与新版左手方案](#历史记录-24-统一接收器与新版左手方案)

> **协作范围**　交接文档提供背景，具体行动按用户当轮要求。历史授权仅适用于对应任务。用户说“写提示词”时交付可复制提示词和执行建议。

- **11 月 24 日右手组合快照**　小米 14 原版 rightpad + 当时正式 `.NET 8` Receiver，实测 **Windows 重启后登录自启、C-Z1 默认 250 Hz、手机自动重连**。11 月 24 日 23:34 复核时在用 **500 Hz**，当时设置保存 **C-Z1／C12、Tau 20 ms、灵敏度 10／10**。r4 试用已收尾，候选归档留存。见[第 8 节](#8-当前正式版本与现场快照)。
- **保留 C-Z1 档位切换**　用户于 11 月 24 日明确要求保留 250／500 Hz 手动切换，等以后明确不再需要时再删除。当前默认启动为 250 Hz。隔离回放、画图 A/B/A、真人游戏 A/B 及后续高报点轨迹为对比依据，其他 Motion 优化仍暂停。见[实验结果](#2026-11-24-c-z1-实验结果与暂停决定)。
- **换机与手机决定**　Windows 安装器负责 Receiver、随包运行时和两条防火墙规则。兼容 Virtual HID 驱动、Broker 和机器许可由用户提前准备。**Android 正式 APK 暂缓，用户不需要布局备份或导入功能，换新手机可从默认布局开始。** [安装说明](WINDOWS_INSTALLER.md) · [第 12 节](#12-迁移讨论换电脑重装-windows换手机)
- **源码与备份**　11 月 25 日的源码交付汇总 11 月 6 日及 11 月 8 日的 Receiver 修复、Windows 安装器、.NET 10 迁移、C-Z1 档位切换及双手机操作条件。具体提交以 `main` 上的 Git 历史为准。两轮安装器构建快照和 11 月 5 日项目备份见[第 8.2 节](#历史记录-82-git-与项目备份)。

下方按日期保留历史交付事实。实际操作前重新核对现场 PID、文件和设置。

#### 2026-11-24 C-Z1 实验结果与暂停决定

用户希望单指在竖屏小范围内操作时，各速度下的相对鼠标移动都更连续、平滑、均匀、稳定，镜头接近摇杆运镜的视觉连贯性。自然斜向往返即可取样，沿每趟自身方向分析，无需刻意画水平线。使用现有小米 14。真实画图和游戏操作由用户完成，H1 由用户亲自点击 **Diagnostics → Freeze Hitch Trace** 保存。

##### 250 Hz 与 500 Hz

- **当前使用方式**　在 **Motion → C-Z1 模式参数**点击 **250 Hz** 或 **500 Hz**。点击即请求切换，当前接触、待播释放和滑行结束后生效，无需 Save。所选档位仅对当前进程有效，重开默认 250 Hz。
- **隔离回放**　第一轮将 C-Z1 的 MotionClock 机会与积分步长从 4 ms 改为 2 ms，保留 C12 和参数。第二轮隔离候选让输入目标至少连续约 4 ms 未变时才允许低速吸附，用于控制缩短步长后慢移中过早归零的副作用。第二轮复核覆盖 16 个相同输入用例，各自重复导出 33 份文件一致。真人 A/B 使用第二轮 500 Hz 候选。两轮候选均保存在实验目录。[首轮验证](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261123-c500-offline-r1/verification.json) · [三路离线对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261123-c500-offline-r2/three-way.json)
- **画图 A/B/A**　250／500／250 Hz 的自然斜划中，B 的普通速度 6.94 ms 窗位移波动较低，16／32 ms 窗结果落在两次 A 之间。无合格的极慢配对，快速只有一组，自然手势之间也存在差异。[画图对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-paint-ab-r1/paint-comparison.csv)
- **真人游戏 A/B**　500 Hz 在部分短窗指标上较好。微调只有两组配对、普通扫视七组、快速无合格配对；H1 测到的是 Receiver 输出，实际游戏逐帧镜头变化未测。用户对普通扫视、快速短划后的停点和反向均反馈 **“暂时分不出来”**。当前实测不足以支持日常切换到 500 Hz。[游戏对比](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-game-ab-r1/game-comparison.csv)
- **此前两轮 A/B 的恢复**　两次 A/B 均恢复仓库原版和原设置，手机重连。用户确认移动、单击、双击拖动和抬手释放正常。每轮两条获授权的临时 UDP 50001 规则均已清理，临时保护任务已注销。[画图恢复](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-paint-ab-r1/postcheck.json) · [游戏恢复](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c500-game-ab-r1/postcheck.json)

##### 小米 14 原始触点与 250 Hz H1

13:21:12 +08:00 冻结的 H1 中，最长一段按住往返约 **15.405 秒**，手机内核与 Receiver 的 **1,831 个样本时间戳逐一匹配**。MOVE 间隔中位数 **4.227 ms**。样本晚于各自播放时刻 **0**，MotionClock **3,854** 次输出机会、漏拍 **0**，原生提交 **2,405** 次、失败 **0**、耗时 P99 **0.207 ms**。这些数据描述当次采样和 Receiver 路径，不能推算触控 IC 扫描率、绝对单向延迟或游戏实际帧输出。[原始 H1 摘要](C:/rightpad/windows/test-results/hitch/20261124-052112-195-45c1e52f/summary.txt) · [对齐结果](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/alignment.json)

各趟只取中间 60%，按 32 ms 窗评估沿滑动方向的速度波动。极慢一趟的手机报点间隔有 **31／207** 超过 20 ms，普通五趟 **0／470**，快速一趟 **0／31**。原始轨迹到实际鼠标输出的波动分别为 **77.5% → 53.9%**、**32.6% → 20.9%**、**13.4% → 6.6%**。极慢档有一处手机报点相隔 **87.9 ms**，C12 可用轨迹约 **75.2 ms** 没有下一点覆盖。长间隔已出现在手机内核，未独立测量手指实际运动，无法区分短暂停手和微小位移未及时形成报点。[对齐图](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/touch-alignment.png)

**暂停时保留的讨论**　计数密度 A/B 尚未执行，可在未来按用户要求用较高 Receiver 增益配合较低游戏鼠标灵敏度，校准实际转角后验证。固定 C16／C20 只做过离线估算，极慢中段超过 20 ms 的重建空档从 C12 的 **15 处**估算降至 **10／7 处**，最长仍约 **71／67 ms**。本次交接时这些方向均已暂停。[重建空档数据](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/coverage-gaps.csv)

#### 2026-11-08 Virtual HID 开机创建失败：部署记录

**23:12 部署完成。** 用户明确确认后，`20261108-vhid-startup-deploy-r2` 使用新计划和独立 guard，复用同一保护工具的 r1 隔离验证。Guard PID 4376 完成真实预检并发出 ready，确认同一 nonce 的 armed 后才停止旧 PID 19856。新 Receiver PID 9408／RunId 1 于 23:09:14.965 启动，手机自然心跳重连。部署侧观察 62.528 秒／19 次，guard 再观察 62.087 秒／25 次后于 23:11:23.069 放行。Guard 与宿主自行退出，临时任务已注销，未触发回退。正式 8 个文件匹配候选，设置与备份逐字节一致。该轮验证了普通启动和连接健康，后续开机观察见第 8 节。[交付报告](VHID_STARTUP_RECOVERY_20261108.md)

**23:06 首次尝试的历史记录。** `20261108-vhid-startup-deploy-r1` 的模拟正常发布与控制进程丢失后的独立回退均通过。真实 guard 已 ready，自动审批在 Deploy 执行前要求明确授权正式切换。该轮在 armed 前结束 guard 并注销临时任务，旧正式实例保持运行。之后用户明确确认，才使用 r2 新计划执行部署。[首次尝试收尾记录](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r1/evidence/cancelled-before-arm.json)

用户报告开机自启 Error。11:14:59 Windows Kernel-PnP 219 记录 `ROOT\LIBVIRTUALHID\0000` 的 WUDFRd 初始化失败；11:15:31 Receiver PID19856／Run1 因鼠标驱动节点不存在拒绝 SendInput 回退，未监听 UDP。底层触发原因仍属推断。新增普通 Start 的精确错误有限重试：2秒间隔、120秒截止、额外尝试上限60，等待时无UDP监听，UI可取消，Stop加入create并销毁取消候选；其他错误和设置Restart保持原处理。正式原生桥接、设置、Android均未改。

隔离 Release 0 警告／0 错误，启动专项 21/21，完整 Windows fake／回环 829/829。首轮两项导出测试因写产品诊断路径被沙箱拒绝，改用测试临时目录后重跑通过。8 个候选文件和日志归档在 `C:\rightpad-artifacts\test-results\20261108-vhid-startup-retry-r2`。11 月 8 日 18:38 的部署前快照仍为旧 DLL `73C97D0D…`，PID 19856／RunId 2，当晚 23:09 已由上述正式部署替换。[完整回归](C:/rightpad-artifacts/test-results/20261108-vhid-startup-retry-r2/evidence/windows-tests.log)

#### 2026-11-04 高采样率实际链路时序检查

已完成本人真实单指采集及既有 HitchTrace 对齐分析，见 [实测报告](SAMPLING_TIMING_EXPERIMENT_20261104.md)。有效完整接触 24.196312 秒／4671 样本，MOVE 中位间隔 4.195 ms；内核重叠前 12.746960 秒的 2491 个报告全部按原始时间戳在 Receiver 精确匹配。非 DOWN 样本相对固定 M8 映射播放点迟到 0，最小余量 7.619 ms；原生提交 18471 次、失败 0，耗时 P99 0.163 ms。长报告间隔仍存在；47 个大于 20 ms 的 Tick 间隔全部与缺少后续样本覆盖重叠，不能直接称为线程卡顿。不能由未同步时钟推导绝对单向延迟，也未区分人手暂停／手机报告策略。没有改 Motion 参数或生产代码／部署。工具箱恢复原 OFF，正式 rightpad 前台连接，Receiver PID10716／Runtime1及文件／设置不变，guard 完整恢复核对后退出0、临时任务注销。任务产物 `C:\rightpad-artifacts\test-results\20261104-sampling-timing-r1`；前两次无输入或错过60秒快照窗口的记录保留排除，详见报告。

#### 2026-11-03 Receiver I/O 中止异常取证（历史）

**11 月 3 日取证轮次的后续决定**　用户当时停止该轮复现测试，之后准备换手机。取证版本与恢复包保留。11 月 6 日用户针对自动熄屏后断连重新要求处理，已另行确认并部署 UDP 接收等待修复，见第 8.1 节。旧取证时点的根因判断和换机范围按当时记录理解。

用户报告再次断连并明确要求继续。原 Receiver PID **19808**／Runtime RunId **1** 于 **18:38:14.6663310 +08:00** 记录“由于线程退出或应用程序请求，已中止 I/O 操作。”；同 PID 后续已恢复到 RunId 2，该恢复不是本讨论代理触发。故障前仍在接收输入，原日志缺少堆栈及错误码，**根因仍未确认**，不能归因于 Wi-Fi、驱动、Moonlight 或已证实的取消竞态。此前“问题继续搁置”仅为旧任务状态，本轮已获明确继续授权。

已完成并正式发布**最小异常取证版本**：保留异常类型、原生/Socket 错误码、完整异常树与堆栈、接收/发现操作、取消状态、首次观察到完成的任务及清理前原异常。不吞错、不自动重试或重启，不改变 Motion、协议、输出、参数范围或正常取消行为。C 500 Hz 在该轮仍处于讨论阶段，后续隔离实验见 11 月 24 日记录。Release 0 错误/0 警告，Windows fake/回环完整 **813/813**，含五项新取证测试。

正式 Receiver 新 PID **30360**／创建 **23:08:05.0231386 +08:00**／Runtime RunId **1**，通过既有独立启动器运行，Session 1／Medium／Default。DLL SHA-256 **`EA8F079779F4494A9C675CA93EF3B18185FD13C00C6B9228B3143E8134B83D87`**；Sender **`D9D2A85B962AD219`** 自然接纳并 Connected。settings SHA-256 **`C9A8C991E8E0353CA668813F437562E7754D9F6F7D041C8AA347136F716E076E`** 前后相同；原生桥接哈希仍 `21A5556A…`。这些是本轮时点身份，不自动当作未来现场值。

独立 guard **31740** 在完整真实预检后 ready，并于 **23:07:54.771** 确认同一 nonce 的 armed 后才停止旧实例；部署观察 60 秒/19 次，独立发布后观察 **61.625814 秒/26 次**，**23:10:11.352** 健康放行，23:10:12.622 注销临时任务，无实际回退。两次前置工具预检问题（PowerShell 7 JSON 日期解析、桌面实例与陈旧 launcher 记录）均在停止程序前拦截，修正后才执行更新。正式任务继续运行；无游戏或生产输入注入，无 Android 更新、布局操作、驱动/许可或 Git 写入。真人使用由用户确认，**不能把取证发布说成断连根因已修复**。

本轮完整说明：[IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md](IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md)。原始故障冻结在 `C:\rightpad-artifacts\test-results\20261103-io-abort-recovery-r1\evidence\flight-recorder.previous.log`；独立故障片段、回归/保护/部署记录在 `C:\rightpad-artifacts\test-results\20261103-io-abort-diagnostics-r2\evidence`；恢复包为同任务 `recovery\backup-20261103-191352-192`。先前取证时“日志停写/故障记录缺失”的中间判断已撤回。

#### 2026-10-30 固定区域、反馈修正与仓库交付（历史）

用户当时授权更新交接文档，并将该轮源码、测试、文档和配套工具提交、普通推送到既有 `origin/main`。各开发报告中的“未执行 Git”属于各自轮次。11 月 5 日之后的 Git 状态见第 8.2 节。[10 月 30 日 Git 交付记录](GIT_DELIVERY_20261030.md)

**当前产品基线是固定三区域，禁止退回先前的相对 DOWN 设计。** 原地是原 Mode 矩形，一档紧接其右侧，二档紧接一档；两个设置值分别是独立区域宽度，不是相对落指的累计阈值，不要求二档宽于一档。没有斜向识别、回差、延迟确认或计时升档。旧对话中的相对距离演示仅是历史讨论，不能作为当前实现规范。只有原 Mode 内 DOWN 接纳；延伸区直接落指仍走原路由，Mode 接纳后保持所有权。

**当前反馈按每个 MOVE 的起点／最终区域变化提示。** 二档退回一档、后续反复跨档、回原地后重入均可再提示；同档移动、历史往返后最终同档、最终原地、任何永久无效及 UP 静默。全部历史样本仍顺序处理，不能为了合并反馈丢掉 entered／永久 invalid 事实。正常 UP 执行一次最终动作；入档后回原地 UP 取消，不补发原地，完整范围外永久取消。反馈只代表本地接纳／预选，不代表电脑成功。

**2026-10-30 17:54:34 +08:00 复核记录。** Receiver PID 20292／创建 11:23:35.456177 +08:00／Runtime RunId 1 仍为原实例，Running／Connected，Sender `55A60B1A1466E087`，LastError 为空，鼠标／手柄失败均为 0。正式 Receiver DLL 为 `8D5C9F4D8362D5E28E012EABA70DC80363417E35C8285D7BA5FB5C5E730DD4E5`；Android 新 APK 为 `EEC4D19C1B7ED24BCAAFBA36A7EAD52C5EA24E6508E5EDFA9CEEB935DFD33A2C`。这些身份和健康数据仅是该时点，不能套用于未来现场。

10 月 30 日当时读取的正式配置启用了手势用途，原地 **Q**／一档 **W**／二档 **E**，宽度 **22.5／20 dp**，settings SHA-256 为 `665E494B2229CCAD3C0F2A2820BCDBB3C355BA8BB2A633F91242C28F063F5F6F`。当前启用用途见第 8 节。713 字节布局保留证据在反馈交付轮次。两份 APK 的 ZIP 条目共 6 项，独立解压哈希比较仅 classes2.dex 改变，其余内容相同。

两轮工程交付已只读复核可接受：Windows 808/808 来自固定区域交付；Android 最新生产核心 346／生产 View 夹具 508 来自反馈修正。反馈轮次仅更新 Android，保留 Receiver 实例。固定区域首轮发生过保护工具误判并实际自动回退，独立审计恢复后才重新交付；反馈轮次没有实际回退。不能把两轮记录混写，也不能把自动化、Connected 或振动请求视为真人盲操／游戏验收。

**10 月 30 日时 I/O 中止问题处于搁置。** 已有两次旧 Receiver 实例的同类错误：2026-10-26 可定位 runtime_error 于 00:27:42.875；2026-10-29 仅可从快照推算最后输入约 19:07:25.697，保留日志从 19:48:07 已为 Error，不能编造精确故障时刻。两次底层根因均未确认，不能认定 Wi-Fi、驱动或某种取消竞态；后续 Connected 不证明已修复。原始证据分别保留于 `C:\rightpad-artifacts\test-results\20261026-receiver-disconnect-readonly-r1\evidence` 和 `C:\rightpad-artifacts\test-results\20261029-receiver-disconnect-readonly-r1\evidence`。11 月 6 日的修复范围见第 8.1 节。

外部 APK、正式设置、手机布局、日志、完整恢复包和运行目录继续留在本地产物根目录；源码仓库包含契约、交付记录、测试和专用恢复工具源码。无关 `pelican-bicycle.html` 原样保持本地未跟踪，不提交。本轮 Git 交付不产生新的真人验收结论。

**2026-10-30 Mode 档位反馈修正**：任务 `20261030-mode-region-feedback-r1`，Android 生产 `ModeFixedRegions` 已从整次接触每档一次，改为每个 MOVE 完整处理历史后比较事件前／最终区域；二档退一档、后续反复切换、回原地后重入均可请求短振。同档／历史往返最终同档、最终原地、永久无效、UP 静默。原 PRESS、固定几何、entered／invalid、Save 快照、所有权、协议和 Receiver 输出不变。完整 Android 主机入口通过，固定区域 **346**、生产 View 分派夹具 **508** 检查；assembleDebug/lintDebug 通过（0 错误／14 既有警告）。详情及正式更新证据见 [本轮交付报告](MODE_REGION_FEEDBACK_DELIVERY_20261030.md)。

本轮仅更新 Android，不构建／部署／重启 Receiver。现场 Receiver 为 PID **20292**／创建 **2026-10-30 11:23:35.456177 +08:00**／Runtime RunId **1**；启动器旧记录已陈旧，按真实进程、端口、上下文和快照核对，没有修改记录来掩盖现场。实际正式设置已由用户改为手势用途，宽度 **22.5／20 dp**，原地 Q／一档 W／二档 E；本轮原样保留。手机布局仍 **713 字节**、SHA-256 `C82C99AF…`，前后逐字节核对相同。新 APK `EEC4D19C…`；恢复包及独立 guard 在 `C:\rightpad-artifacts\test-results\20261030-mode-region-feedback-r1`。**已正式更新并自然重连**：Android PID **8119**、Sender **55A60B1A1466E087**；独立 guard **8788** 在完整真实预检／同一 armed 确认后保护安装，**60.684 秒／22 次**连续健康观察后自行退出，任务结果 0，临时任务已注销，无实际回退。没有 Git 写入、ADB 触摸或生产输入注入。实际短振、边界附近是否频繁以及游戏体验仍由用户正常使用确认；I/O 中止问题继续搁置。

**2026-10-29 固定区域实施轮次**：用户明确授权本机实现、隔离验证及独立保护下双端正式部署；这是本轮独立授权，不扩大其他历史权限。新的 Mode 第三用途为固定原矩形＋右侧两个独立 dp 宽度，UP-only，保留旧用途、正式值和布局，不自动启用。撤销的相对 DOWN 方案不恢复。契约见 [MODE_FIXED_REGIONS.md](MODE_FIXED_REGIONS.md)，本轮状态、精确验证和部署证据以 [交付报告](MODE_FIXED_REGIONS_DELIVERY_20261029.md) 为准。

本轮已正式更新两端：Receiver PID **19780**／Runtime RunId **1**／创建 **23:36:31.1978982 +08:00**；Android PID **18924**、Sender **E82B8B25C291BE40** 自然接纳。正式 DLL `8D5C9F4D…`、APK `D49E04B3…`，完整哈希见交付报告。Windows **808/808**、Android 新区域 **294**／生产 View **109** 检查、APK/lint 通过（14 既有警告）。第二个独立 guard PID **29916** 完整预检、同一 armed 确认、**61.986 秒／22 次**健康放行后自行退出，临时任务已注销。第一次因保护 Health 变量作用域错误误判，guard 已实际自动恢复旧组合；独立审计恢复后修正并重新受保护交付，两轮证据均保留。不是 Android 重连修复或故意回滚演练。

10 月 29 日部署时 Mode 为**单键／鼠标左键／普通按钮**；settings 哈希 `B8A9A60B…` 未变，手机布局 **713 字节原始字节相同**、哈希 `C82C99AF…`。实际 View **1200×2670**、density **3**、Mode **599,772,264,1881**、safe **0,134,1200,2670**，8/10 dp 草稿完整放得下。没有自动启用手势或改布局。真人盲操作、宽度体感、新反馈区分和游戏体验仍待用户正常使用确认。2026-10-26 I/O 中止底层根因仍未确认。最终证据 `C:\rightpad-artifacts\test-results\20261029-mode-fixed-regions-r2\evidence\attempt2`，恢复计划为同任务 `recovery\attempt2\plan.json`。本轮无 Git 写入。

#### 1. 新会话先记住的事项

**2026-10-24 Git 交付轮次**：用户已明确授权汇总当前源码、测试、工具和文档，
提交并普通推送到既有 `origin/main`；范围和既有验证边界见
[Git 交付记录](GIT_DELIVERY_20261024.md)。本轮不重新构建或部署，不改变运行输入链路。
无关 `pelican-bicycle.html` 保持本地未跟踪，历史资料与恢复包保留。
该授权仅限本轮，不构成以后自动提交／推送许可；各旧任务中的“未执行 Git”仍为历史事实。

**2026-10-24 Mode 本地 PRESS 交付记录**：用户当时明确授权给 Mode
增加与 B 相同的手机本地按下反馈。现 `TouchCaptureView` 只在原
`UdpTouchSender.modeDown()` 接纳 true 后，复用 `controls.feedback` 发出一次
PRESS／STRONG_ONE_SHOT（API 26+：10 ms／255；旧策略分支 legacy 10 ms，minSdk 仍 34）。
这只表示手机接纳接触，不表示 Receiver 已执行；未绑定单键及菜单打开／手动关闭
不需要 Android 镜像业务状态。MOVE／长按／UP／取消／重传／ACK／同步不新增反馈，
失败不重试、不阻挡接触。电脑声音保持彻底移除；B/X、Touchpad CONFIRM、Ring 两种
槽位确认、Mode 鼠标键、Motion 与布局保持原契约。

本轮 Android 主机入口 **27 个 main 测试类全部通过**，新增夹具直接提取生产 View
分派／收尾方法，在 fake Android 外壳中执行真实 router／ModeContactStream／反馈策略，
**94 项检查通过**。首次旧回归误定位新增 DOWN 分支，修正定位后通过，旧断言未删除。
assembleDebug／lintDebug 成功，lint 0 错误／14 项既有警告；未运行手机 instrumentation
或生产输入注入，未构建／部署 Windows 或原生组件。

Android 已保留数据覆盖安装，实际包哈希 `3DB4AC5581C2026147F55F9608626762F869D4BA3339178B089685C5418D8FE3`，
版本仍 0.1／versionCode 1；旧完整 base APK `493808D6852CC55EA624EDFB80095222B9C9085CE74D51FA29433CB916F4A898`，
现场无 splits，新旧签名一致。手机 PID 12662（时点值）；新 Sender `26649425012F37B3`
已自然 Connected；Receiver 仍 PID 31572、原创建时间、Runtime RunId 1，正式文件与设置
哈希保持。布局前后原始字节完全一致：696 字节，SHA-256
`0560DEA68780DDFF60249429A1EAB669CAF685E0719F2E4F61C38AB724F3A0CC`。

本轮独立 guard PID 31988，在真实 Task Scheduler／Limited／Session 1／Default 环境
完成非破坏预检；短启动进程退出后仍存活。已依次核对新 nonce、ready、armed 和同一
guard 确认后才安装。保护只恢复 Android，绝不重启 Receiver。已连续观察 62.29 秒／
25 次健康检查后放行，自行退出且 LastTaskResult=0，23:14:23 +08:00 注销本轮临时任务。
最终健康放行及收尾记录见 [本轮报告](MODE_LOCAL_PRESS_DELIVERY_20261024.md) 和
`C:\rightpad-artifacts\test-results\20261024-mode-local-press-r1\evidence` 为准。
完整旧 APK、原布局、候选与恢复脚本均保留在该任务目录。没有执行真实回滚；
Mode 振动体感、正常操作及真人游戏仍由用户验收，不把调用日志当作与 B 体感一致证明。

**2026-10-24 22:43 电脑声音移除记录**：用户实际体验后认为
“声音反馈不实用”，明确决定放弃并彻底移除。当前源码和正式运行包已删除电脑声音
设施、接线、配置类型、界面、音效与专属测试；不是关闭开关或默认静音，没有替代反馈。
不要再把声音列为待接入／待优化／默认开启功能。

新 Receiver PID **31572**，创建 `2026-10-24T14:42:13.9714541Z`（22:42:13 +08:00），
正式 DLL SHA-256 `CB6CD7423F9459E913200B2AC3DECE8BD9CC9D0D93AD32BF0947650345E26F81`。
这些是本轮时点记录，未来操作仍重新核对。新任务
`C:\rightpad-artifacts\test-results\20261024-mode-sound-removal`：Release 0 警告／0 错误，
完整 Windows 回归 **796/796**；专属声音测试组和入口已删除，原输入回归保留。

本轮独立 guard 20180 在真实 Limited 交互环境预检，启动进程退出后仍持续心跳；
新 nonce／PID／创建时间／ready 核对后 armed，同一 guard 确认后才停旧实例。完整候选
目录替换正式包，Android 自然重连，60 秒／19 次健康检查后独立放行，临时保护任务已
注销，正式 `Rightpad Receiver Dev` 保留运行。当前 Controls 没有声音面板或空面板。

正式 settings 原本没有 `modeSound`，实际未改写，SHA-256 仍为
`B02A5414C2FB2C8453DB77102821D9D9EEE9C8BEBD4C2058786BC03196B088D5`；保留鼠标左键／
Toggle、Ring 顶部 Esc、Sensitivity 12/12、C Amax 160000／Tau 30 及所有正式值。
用户已明确确认此前鼠标单键绑定通过；本轮保留这些接受行为，不重做输入功能。
未操作 Android／手机布局、驱动、Broker、许可及 Git 写入，既有未提交成果保留。

当前证据见 [移除交付报告](MODE_SOUND_REMOVAL_DELIVERY_20261024.md)。
[原声音交付报告](MODE_SOUND_DELIVERY_20261024.md) 保留当时成功事实，现仅为历史资料；
旧声音脚本、候选、恢复包、hold 和个人试听样例保留，不作为当前自动执行入口。
未执行真实回滚，未做真人游戏验收；本轮部署后的实际操作体验仍由用户确认。
本轮授权不构成以后部署许可。

1. 需求讨论、方案分析、写提示词和只读复核按用户当轮范围处理。用户明确交付实施、验证或部署时，由获授权的会话执行。
2. 用户说“写提示词”时，交付可复制提示词；**当前讨论助手不要自行实施**。
3. **每次写开发提示词，同时告诉用户建议使用什么执行者、模式、推理强度和速度。** 模式建议是针对任务的判断，不是永久固定偏好，也不自动扩大权限。
4. 用户自己做实际使用和游戏验收。不要擅自启动、操作或截图游戏，不要要求用户提前开游戏供代理操作。
5. 保留正式设置、手机布局、已接受手感、既有未提交/未跟踪工作、历史证据和恢复资料。
6. 用户最新明确取舍是：**只修明显影响使用的问题**。不要把 AI 审计报告整体变成整改任务。
7. 2026-10-23 的三项输入可靠性修复已经实现、构建、回归并部署到两端。**不要把它们重新列成未开发任务。**
8. 该轮真人双击拖动、实际取消释放及游戏体验按用户反馈记载，自动化或被动日志观察只支持相应的工程结论。
9. 新产物默认外置已经完成；异常 JSON 已处理；五批历史归档已经完成。没有新的清理或迁移授权。
10. Windows 安装器 0.1.0.1 和 0.1.0.2 已交付，用户在本机完成覆盖试装。Android 正式签名和 APK 发布暂缓。换机布局备份功能已从计划移除，Windows 设置导入导出仍停留在讨论。授权和验收均按各轮范围记录。
11. 2026-10-23 Mode 单键鼠标键轮次：P1 完成源码/构建/回归/候选/旧版备份/独立保护
    预检与演练；P2 修正保护缺陷后**已正式部署**（新实例 PID 10808，Receiver DLL
    `ADF44E…`，原生桥接 `21A555…`）。用户现已明确确认鼠标单键绑定通过；
    不要重复开发。§7A 的当时未验收状态仅为历史时点，不扩大为所有游戏验收。

#### 2. 用户的长期操作条件与产品要求

##### 2.1 实际操作方式

- **左手操作三星。** 左手只用一根手指，能单击、双击和按住，无法滑动。这三种动作都在同一块整屏触控区完成。
- **右手操作 rightpad。** 右手在另一部竖屏手机上只用一根手指，在很小的舒适范围内操作，负责鼠标移动、视角控制及 rightpad 的其他现有输入。
- **两手共用一个接收器。** 三星和小米都运行 rightpad。Windows 同时接收两部手机的输入，左手环形菜单和右手 Ring 同一时间只打开一个。旧 LeftPad 作为历史操作参考。
- 开发期间，用户只能用右手 rightpad 控制本机。涉及短暂断连的步骤，由执行者负责恢复右手控制。
- 开始前看一眼手机的连接状态，使用中只看电脑。手机上的操作位置与动作含义需要稳定。用户几乎不会主动退出 Windows 接收器，平时关闭窗口后让它留在托盘。
- rightpad 同时承担日常桌面控制和游戏输入，主要用于支持手柄的 Steam 游戏。
- **Steam Input 必须保持启用。** 用户依靠 Steam Input 的映射控制游戏。游戏测试、布局对照和新版左右手开发均以此为前提，包括临时排查。需要试验绑定时优先使用布局副本，保留可用布局和恢复入口。
- 用户关心小幅移动控制视角、微调、转向、停止、长时间舒适度，以及单指条件下完成不同动作。
- 新版用左手 MOVE 锁定共享 Xbox 360 的左摇杆方向，右手可同时移动视角或按键。左手 MOVE 的操作见[第 2.4 节](#历史记录-24-统一接收器与新版左手方案)。

##### 2.2 配置界面

- 重要设置尽量放在 Windows Receiver。
- 提供大按钮、清楚的选中状态、草稿值、正式值和运行状态。
- 通过左键完成，不依赖右键、滚轮、实体键盘快捷键或 Enter。
- 绑定选择提供可点击目录，不能要求手输扫描码、内部枚举或手改 JSON。
- 不要求用户自己在失去输入时运行 PowerShell、ADB 或恢复命令。
- 右手手机布局编辑采用电脑端完整、清晰、等比例的竖屏预览，用户接受独立大布局编辑窗口。新版左手的整个操作区就是一个键，无需布局编辑器。
- 用户不需要额外的局部放大和顶部/中部/底部定位功能。
- 不自行增加多指、陀螺仪、加速度计、自动游戏识别、账号或云同步。

##### 2.3 手感与算法边界

- 普通鼠标保留相对位移语义，不擅自变成摇杆速度控制。
- 不按速度、噪声、网络、FPS、游戏或负载动态调整灵敏度、增益、平滑、延迟或模式。
- 不未经批准增加预测、人工惯性、自动居中或新滑行。
- 固定重建完成已获得的真实位移，与额外制造距离的惯性不同。
- 已明确批准的例外要保留，尤其 C-Z1 的 true glide；不能用概括禁令删除已接受功能。
- 不能靠调 Motion 参数掩盖日志、资源争用、线程或协议问题。
- 用户重视稳定、可控、微调与长时间舒适度；不能只按最低延迟数字评判方案。
- 不因代码量、开发难度或价格直接否定有明确收益的方案；金钱成本、供应商许可、离线可用性、驱动维护和恢复依赖应分别评估。

##### 历史记录 2.4 统一接收器与新版左手方案

**2026-11-26，统一接收器与新版左手已上线。** `C:\leftpad` 仅用于参考功能和操作行为。新版左手功能按 `C:\rightpad` 的架构独立实现，禁止照搬旧实现或直接复制粘贴旧项目代码。两份源码和仓库地址见[第 5 节](#5-主要路径与运行依赖)。

- **电脑总览。** 「左手控制」的灯读取三星的左手会话，「右手触控」的灯读取小米的右手连接。灯旁文字说明对应手机的状态。卡片右上角的绿色电池图标与百分比在打开或切回前台总览时读取，也可点「刷新电量」再读一次。[实机总览](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png) · [接收器界面](RECEIVER_UI.md)
- **手机的角色。** 两部手机安装同一个 Android App。Android 14 及以上在 App 内选择左手或右手，Android 12／12L／13 直接进入左手模式。当前三星用左手，小米用右手。三星短按右上角红色电源键可退出。其余屏幕区域，包括电量显示，都用作同一个左手键，手指可始终停在同一位置。[三星顶栏与退出验收](C:/rightpad-artifacts/test-results/20261128-left-power-r1/evidence/final.json)
- **小米切换左右手。** 短按右手主屏右上角齿轮下方的「切换左手」，再选「切换为左手」或「保持右手」。进入左手后，按系统返回键，在菜单中选「切换为右手」。这次在小米实机点了「保持右手」，Windows 收到 410 像素的光标位移和一次完整的左键按下、松开。确认切到左手再切回右手的角色保存逻辑已在隔离测试中通过。[实机确认框](C:/rightpad-artifacts/test-results/20261127-right-switch-daily-r4/evidence/xiaomi-confirm.png) · [切换逻辑验证](C:/rightpad-artifacts/test-results/20261127-right-switch-daily-r4/evidence/role-flow.log)
- **左手「泊位灯」。** 用户在开始前看一眼连接状态，游戏中整屏盲操。发现电脑接收器后显示一条薄荷绿灯和「已连接电脑」，等待或丢失接收器时显示两段琥珀色空心灯和「未连接电脑」。按系统返回键仍可打开菜单。三星覆盖安装后，电脑总览从「等待左手机」切换到「左手机已连接」，三星前台也显示「已连接电脑」。[实机截图](C:/rightpad-artifacts/test-results/20261127-left-beacon-r1/evidence/samsung-beacon-connected.png) · [两端连接记录](C:/rightpad-artifacts/test-results/20261127-left-beacon-r1/evidence/verified.json)
- **电脑选左手用途。** 同一个 Windows Receiver 提供左手、右手两页设置。切换设置页面时两部手机仍可同时输入。左手页可选 A、B、X、Y、MOVE 或自定义按键。同页的「双击用途」可选「环形菜单」或「FN 切层」，两者共用双击间隔。旧设置默认环形菜单，本机已保存 FN。[双击设置与键位](RECEIVER_UI.md)
- **攀爬时三星发哪个键。** 在「左手 → 攀爬模式 → 三星攀爬时输出」选择游戏的跳跃键，当前为 Xbox A。先按住小米 M，再按三星即可边横移边跳。即使三星双击用来切 FN，也能在这里更换跳跃键。[攀爬开关及键位](RECEIVER_UI.md)
- **开始前看当前按键。** 三星「已连接电脑」下方的一行小字取自当前连接的接收器。面键显示「当前按键 B」等字样，MOVE 显示「MOVE · Xbox 360 左摇杆」或「MOVE · 键盘 WASD」，自定义按键显示设备和键名。电脑点「保存设置」后自动刷新。断开连接时清除旧提示，连接旧版接收器时仍可查看连接灯。[发现协议](DISCOVERY_PROTOCOL.md)

| 左手用途 | 整块触控区的操作 |
|---|---|
| Xbox 360 的 A、B、X、Y | 四项分别可选。第一次按下立即输出所选面键，按住期间持续输出，抬手释放。第一次短按后在设定间隔内再次按下时，触发已保存的 FN 切层或环形菜单，并消耗第二次触摸。 |
| MOVE | 左手按下时，以当时的 Windows 光标位置为中心。左手原地按住，右手滑动选向，由共享 Xbox 360 左摇杆或键盘 WASD 输出。松手后锁定最后选中的方向并持续行走。再次按住并选向可以转向，点一下且期间未选出方向则松手停车。连续两次点击均未选出方向时，第二次松手执行所选的 FN 切层或环形菜单。 |

在「左手 → MOVE 选向方式」可选「小米相对位移」或「Windows 系统光标」。小米相对位移沿用已有设置，以成功提交的鼠标位移为准，超过 2 个计数即推满，游戏锁住光标时也能选向。Windows 系统光标以按住三星时的实际光标位置为圆心；当前光标离圆心超过 2 个屏幕物理像素即推满，光标被游戏固定在圆心时保持原方向或中立。两种方式都按同一圆心换向，松开三星锁住最后选定的方向，原地点一下停车。只更改选向方式并保存，从下次按住 MOVE 生效。「环形菜单选槽方式」单独保存。[选向源码](../windows/Rightpad.Receiver/LeftMove.cs) · [设置页](RECEIVER_UI.md)

**2026-11-27 正式版新增自定义按键。** 在「左手 → 选择用途 → 自定义按键」中按分组选一个键，点 Save 后从下次按下起生效。可选 123 个键盘键、5 个鼠标键（含 X1、X2）和 17 个 Xbox 360 输入（含 Guide 和全按 LT、RT）。按住期间保存其他键，松手仍释放原键。双击沿用面键的开环操作。Windows 回归 872/872 和原生模拟设备 809 项检查均通过。本次实机验收保持日常 MOVE 配置，验证了小米的桌面移动和单击。[正式部署](#2026-11-27-日常版复核) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-single-binding-r3/evidence/windows-tests.log) · [原生检查](C:/rightpad-artifacts/test-results/20261127-left-single-binding-r3/evidence/native-tests.log)

**2026-11-27 左手选键列表精简。** `20261127-left-key-groups-r1` 最初作为候选保留，随后随 MOVE 输出模式一同升为日常版。「左手 → 自定义按键」移除了「系统键」「方向与导航」「功能键」，可新选 83 个键盘键、5 个鼠标键和 17 个 Xbox 360 输入。旧配置里已绑定的键继续生效，直到手动改选。[初版候选](C:/rightpad-artifacts/test-results/20261127-left-key-groups-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-key-groups-r1/evidence/windows-tests.log)

**2026-11-27 MOVE 输出模式已上线。** 在「左手 → 选择用途 → MOVE → MOVE 输出模式」选择「Xbox 360 左摇杆」或「键盘 WASD（八方向）」，点 Save。旧设置默认使用左摇杆。键盘模式下，向上、左、下、右分别按住 W、A、S、D，斜向同时按住两个键。两种模式均可松手锁定、原地点按停车、双击开环。切换输出模式并保存会停车，下次按住 MOVE 使用新模式。「当前用途」显示已保存的模式。新版 WASD 已通过模拟输出的双发送器回环，《瑞奇与叮当》和《地平线》的游戏表现待实机验证。[正式部署](#2026-11-27-日常版复核) · [Windows 回归](C:/rightpad-artifacts/test-results/20261127-left-move-output-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261127-left-move-output-r2/evidence/shared-phone-loopback.log)

菜单打开后，右手滑动选槽位，左手再按下确认并关闭菜单，松手释放所选动作。小米触控板单击也可关闭菜单，并照常发送一次鼠标左键。左手双击间隔在接收器设置，保存后应用到下一组双击。日常接收器在「左手」页提供「系统光标」和「相对位移」，默认使用系统光标，点 Save 后下次开菜单生效。

旧版行为参考取自 `feature/radial-action-press-release-v1` 的 `6dd1664`。[MOVE 选向与锁定](C:/leftpad/pc_ds4_server/PcDs4Server/VirtualJoystickController.cs) · [双击判定](C:/leftpad/pc_ds4_server/PcDs4Server/RadialTriggerRecognizers.cs) · [菜单动作按下与释放测试](C:/leftpad/pc_ds4_server/PcDs4Server.Tests/RadialActionPressSessionTests.cs)

**统一 Receiver 的手柄输出。** 两部手机各自维护本手正在按住的键和摇杆状态，Receiver 合并后向同一只 `libvirtualhid` Xbox 360 提交完整报告。左手 MOVE 锁定时，右手按键或松键均保留该方向；两手同时按住同一个键时，直到两手都松开才释放。一部手机断开时清除该手的输入，另一手继续工作。右手触控板沿用相对鼠标输出。Steam Input 保持开启，每款游戏可为这只手柄设置布局。

**共享方案的验收。** 《哈迪斯》已验证 MOVE 选向、松手锁定、右手动作、鼠标移动和点按停车。《赛博朋克 2077》已验证将共享 Xbox 的 X 映射为左摇杆前推时，右手跳跃和转视角能与持续前进配合。共享布局的保存与重启后加载，以及《地平线：西之绝境》在共享模式下的表现，仍待验证。

**按游戏记录的鼠标与手柄兼容性。** 用户目前在《瑞奇与叮当：时空跳转》和《地平线：西之绝境》中遇到鼠标与手柄同时使用时的冲突，其他玩过的游戏暂未发现同类问题。《地平线》的双手柄对照中，左手持续前进时移动鼠标会停步，鼠标静止后恢复。改用左手 W 扫描码、右手在 Steam 布局中绑定键盘空格后，已验证跳跃落地和鼠标转视角时都能持续前进。《瑞奇与叮当》已验证一种可用组合：左手 MOVE 用 W 扫描码锁定前进，右手跳跃和鼠标转视角均可继续操作。现有结果仅适用于各自实测的游戏、布局和输入组合。

**早期双手柄方案的背景。** 用户曾遇到共用手柄时前进被打断、Steam 布局无法保存，因此先测试了左 DS4 与右 Xbox 360。用户此前记得的一次成功组合是旧 LeftPad 的 DS4 配合 Moonlight 的 Xbox 360。以下按时间保留测试记录。

**2026-11-25《地平线：西之绝境》对照。** 右手固定使用 rightpad 的 Xbox 360 和鼠标。左手先用独立验证程序通过 libvirtualhid 创建 DS4，再换回旧 LeftPad 的 ViGEmBus DS4。Steam 两次均识别出 PS4 手柄。用户反馈两轮均可锁定前进，但前进时右手按键失效，移动鼠标时人物暂停，鼠标停下后又继续前进。第二轮右手成功提交手柄报告的时间集中在 MOVE 松开前，单独在松开后按键仍需复测。两只手柄重启后的布局持久性也待验证。[旧 LeftPad 接收器说明](C:/leftpad/README.txt) · [rightpad 手柄创建代码](../windows/native/Rightpad.VirtualHid/gamepad_session.hpp)

**Moonlight 对照与 MOVE 显示。** 同日在《地平线：西之绝境》换用 Moonlight 操作右手时，用户反馈按键与移动仍有相同现象。19:14 的 Steam 日志显示游戏同时加载了三只手柄：旧 LeftPad 的 DS4、Moonlight 的 Xbox 360 和仍在线的 rightpad Xbox 360。19:28:58 至 19:29:03，游戏保持前台，旧 LeftPad 的摇杆窗口在按住 MOVE 时可见约 5 秒，松手后隐藏。用户在电脑屏幕上看到了摇杆，并确认之前因图案较小而漏看。右手按键与鼠标移动对持续前进的影响仍待定位。

**跳跃键的静止／行走对照。** 19:32 的同一游戏场景中，人物静止时按 Moonlight 手柄的跳跃键可以起跳。旧 LeftPad 于 19:32:55 松开 MOVE、人物保持前进后，再按同一个键无法起跳。用户确认正常游玩时可以边前进边跳跃。19:33:05 单击 MOVE 停车。全程游戏在前台，rightpad 手机断开，接收器的手柄提交计数保持 4375。Steam 为该游戏加载了三只手柄，左手 DS4（1）的布局日志为 `uses xinput: true`，Moonlight Xbox 360（2）为 `mapping uses xinput: false`。这次对照确认了跳跃失效的触发条件，尚未定位输入在哪一层被忽略。

**同一只 DS4 的移动与跳跃对照通过。** 21:27 在《地平线：西之绝境》中，两次跳跃均由旧 LeftPad 的 DS4 × 发出。21:27:24 站立时点 ×，随后按住 MOVE 选向并松开，21:27:36 持续前进时再点 ×，21:27:39 点 MOVE 停车。用户确认这轮通过。19:32 和 21:27 两轮 Steam 均为该游戏加载三只手柄。在这组实测中，左 DS4 同时承担移动和跳跃可用，左 DS4 持续前进时由 Moonlight Xbox 360 发跳跃失败。Steam 映射、游戏对多手柄输入的处理和第三只手柄的影响尚未分开验证；鼠标移动打断前进仍是独立现象。

**移除第三只手柄后仍复现。** 21:36 临时停止 rightpad 接收服务，释放其 Xbox 360。21:36:44 Steam 给《地平线：西之绝境》仅加载旧 LeftPad DS4（1）和 Moonlight Xbox 360（2）。用户确认，站立时 Moonlight 跳跃生效；21:37:06 松开 MOVE、左手锁定前进后，同一个跳跃键失效。移动鼠标时前进中断，鼠标静止后又自行恢复前进。21:37:16 单击 MOVE 停车，随后 rightpad 服务和原 500 Hz 档位已恢复。两只手柄足以复现这两项现象。测试期间尚未同时采集 Windows 实际收到的 DS4 摇杆值和 Xbox 按键状态，输入在哪一层受到影响仍待确认。

**Windows 同时读到两只手柄的输入。** 21:44 在同一游戏前台，用后台非独占 DirectInput 读取旧 LeftPad DS4 和 Moonlight Xbox 360，并同步记录 Windows 光标位置。站立时 Xbox 多次出现按钮位 `0x0200`；松开 MOVE 后，同一按钮位仍多次按下和释放，此时 DS4 左摇杆保持在 (12288, 7168)。从松开到停车前选取的连续 262 条记录中，光标出现 24 个不同位置，左摇杆读数始终相同。21:44:49 单击 MOVE 停车，摇杆随后回中至 (32767, 32767)。用户确认同一轮游戏画面仍表现为前进时无法跳跃、移动鼠标时停步。Windows 设备层能同时观察到两个输入，Steam 映射和游戏如何处理它们仍待区分。正式 rightpad 已恢复 500 Hz。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-observe-1795614225571/input.csv)

**左手 × 映射 W 的对照。** 21:59，Steam Input 保持启用。用户把旧 LeftPad 的 DS4 × 映射为键盘 W。本轮只按住 ×，DS4 摇杆居中，右手仍用 Moonlight。用户确认，移动鼠标时可以继续前进，按右手跳跃键后人物成功起跳，落地后站住；左手仍按着 ×，人物也未自行恢复前进。Windows 读到右手在 21:59:23.007 按下跳跃对应的按钮位 `0x0200`，左手 DS4 的 × 持续按下至 21:59:36.928。本轮采集的是手柄和光标状态，落地时 Windows 的 W 键状态仍待复测。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-cross-w-1795615132623/input.csv)

**× → W 与右手跳跃的同步采样。** 22:19 的双手柄对照中，游戏保持前台。22:19:33.021 左手 DS4 × 与 Windows W 均为按下；22:19:34.499 右手 Xbox 跳跃按钮按下，22:19:34.530 松开。此后约 13.5 秒内，所有采样均显示 × 和 W 保持按下，直到 22:19:48.044 左手释放，两者一起归零。用户确认人物落地后仍站在原地。这次停步发生时，Windows 仍读到 W 持续按下。Steam 与游戏内部如何处理这段输入仍待区分。rightpad 接收服务已恢复 500 Hz。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-w-state-1795616344229/input.csv)

**W + Space 对照通过。** 22:26 在《地平线：西之绝境》中保持 Steam Input 启用，旧 LeftPad DS4 的 × 仍映射为 W，用户把 Moonlight Xbox 360 的同一个跳跃按钮从游戏“跳跃”动作改为键盘空格。Windows 记录到 W 持续按下约 15 秒，期间三次 Space 按下与释放，W 始终保持。用户确认人物能在前进中起跳，落地后继续前进。此结果对应左手按住 ×、右手使用 Moonlight 的组合；新版 MOVE 的模拟摇杆选向、松手锁定以及右手换回 rightpad 后的表现仍待验证。[原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-w-space-1795616715957/input.csv)

**旧 MOVE 锁定摇杆 + 右手 Space。** 22:29 同一游戏、同一双手柄组合，左手改回旧 MOVE 选向并松手锁定，右手保留 Moonlight 跳跃按钮到空格的映射。用户确认这时可以在前进中起跳，但移动鼠标仍会打断前进。停车前的 264 条采样中，DS4 摇杆保持同一前推值，W 始终未按下，Windows 记录到 5 次空格按下和释放。每次空格前后也有光标位置变化。结合 21:59 的 × → W 对照，目前在本游戏中，键盘前进与鼠标转视角可以并用，模拟摇杆锁定前进与鼠标转视角仍有冲突。右手换回 rightpad 以及用 Steam 布局把锁定摇杆映射成 WASD 均待实测。[本轮原始采样](C:/rightpad-artifacts/test-results/20261125-leftpad-move-space-1795616909573/input.csv)

**22:39 右手换回 rightpad。** Steam Input 开启，旧 LeftPad 输出 DS4，右手 rightpad 输出相对鼠标和 Xbox 360。用户已将 Xbox B 绑定为游戏原生「跳跃／抓钩」。22:39:51 松开 MOVE 后，rightpad 接收器记录到多次 B 键成功提交，游戏保持前台。用户确认持续前进时跳跃无效，移动鼠标仍会打断前进。本轮未取得 Windows 左摇杆轴采样。后续用 rightpad 测右手，保留左手任意角度模拟移动。键盘映射仅作既有排查记录。

用户确认，测试时右手 Xbox 360 在 Steam 界面里的「右摇杆行为」一直为「无」。此前根据布局文件中的 `Move` 条目推断右摇杆实际参与移动，证据不足。Steam 日志记录了该游戏的布局选择与激活，未记录本轮游戏实际采纳的摇杆动作。右摇杆保持现有设置。前进中右手原生跳跃无效、移动鼠标打断前进这两项现象均待定位。

**《赛博朋克 2077》普通按键对照，两轮通过（2026-11-25）。** 用户在窗口模式下开启 Steam Input，把旧 LeftPad 的 DS4 × 映射为左摇杆前推（`LSTICK_UP`）。右手使用 rightpad 的相对鼠标和独立 Xbox 360。23:07 和 23:09 两轮，Windows 均读到左手 × 持续按住约 12 秒。用户确认两次都能在前进中用右手跳跃，滑动右手转视角也能持续前进。这验证了本游戏中普通左手按键与右手可同时工作。用户通常在第一人称游戏中使用普通按键，本轮验收范围为按住 × 期间的配合；新版 MOVE 的任意角度选向、松手锁定和统一接收器仍待验证。《西之绝境》的结果单独保留，两款游戏使用了不同的左手操作和 Steam 布局。

**《哈迪斯》MOVE 配合测试通过（2026-11-25）。** Steam Input 开启，左手用旧 LeftPad 的 DS4，右手用 rightpad 的 Xbox 360 和相对鼠标。左手按住 MOVE 5 秒，右手滑动选向，松开 MOVE 后锁定行走，约 10 秒后单击 MOVE 停车。23:30 最后一轮，用户确认两个右手按键对应的动作均生效，动作结束后人物继续向左走，单独移动鼠标也未打断行走。Windows 在松手至停车采样窗口中记录到 220 次向左、1 次回中，以及两种右手按键状态；停车后 DS4 左摇杆回中。这组实测可作为统一接收器重写 MOVE 后在本游戏的验收基准。

**《赛博朋克 2077》左手切换为 libvirtualhid 后复测通过（2026-11-25）。** 23:39，旧左手机 App 连接独立验证程序 `LeftPadDs4Probe`，由 libvirtualhid 创建 DS4；右手继续使用 rightpad 的 libvirtualhid Xbox 360 和相对鼠标。沿用 23:07、23:09 两轮 ViGEmBus DS4 对照的 Steam Input 绑定，左手 × 映射为左摇杆前推。Windows 读到 × 持续按住约 12 秒，其间右手 Xbox 按键生效于设备层，最后 × 释放。用户确认游戏中能在前进时跳跃、落地后继续走，移动鼠标转视角也未打断前进。该结果验证了两个独立接收器下的普通按键配合。《哈迪斯》前述 MOVE 测试使用的是旧 LeftPad 的 ViGEmBus DS4；libvirtualhid DS4 的 MOVE 选向与松手锁定仍待在该游戏复测。

**《哈迪斯》左手 libvirtualhid DS4 的 MOVE 复测通过（2026-11-25）。** 23:46，旧左手机 App 连接独立验证程序 `LeftPadDs4Probe`，右手使用正式 rightpad 接收器的 Xbox 360 和相对鼠标，Steam Input 保持开启。用户确认：按住 MOVE 时用右手选方向，松手后人物持续沿该方向行走；行走中右手动作键生效；单独移动鼠标时人物继续走；最后单击 MOVE 能停车。松手后的 10 秒内，Windows 的 224 次采样均记录到同一左摇杆轴值 (65015, 27391)，期间也读到右手 Xbox 按键，停车后左摇杆回中至 (32767, 32767)。统一接收器接入左手功能后，可沿用这四项作为 MOVE 的游戏验收条件。

**《哈迪斯》共享一只 libvirtualhid Xbox 360 的对照通过（2026-11-25 23:55）。** 临时接收器同时接收两部手机，把左手 MOVE 的摇杆轴与右手按键合成一份完整报告。右手相对鼠标照常输出。Windows 在测试中枚举到一只 Xbox 360。MOVE 松手后的 221 次采样中，左摇杆始终为 (1024, 40310)，其中右手无键 189 次、按钮位 `0x0080` 26 次、`0x0400` 6 次。点 MOVE 后摇杆回中。用户确认游戏中右手两个动作均生效，动作结束后人物继续沿锁定方向行走，单独移动鼠标也未打断行走。共享设备的 Steam 布局保存与重启后是否保留仍待验证。试验后已恢复左 libvirtualhid DS4、右正式 Xbox 360 和 500 Hz，两部手机重连，设置文件哈希一致。

**11 月 26 日 00:00 共享手柄继续试用。** 用户要求保持共享模式，等其明确要求再恢复。两部手机已连接同一试验接收器，Windows 枚举到一只 libvirtualhid Xbox 360，右手保持 500 Hz。本轮《哈迪斯》MOVE 松手后的 223 次采样中，摇杆方向保持不变，期间出现两种右手按键状态，点 MOVE 后摇杆回中。此轮游戏画面待用户反馈。已取消健康运行时的定时回退，故障恢复保护仍运行。接手时先查实时状态；本轮独立恢复程序读取[本轮计划](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-bbdaf4d11a4049d089a093eeb1954422/plan.json)。

**11 月 26 日 00:09，《赛博朋克 2077》共享 Xbox 的左手 × 测试通过。** 临时共享接收器已从上一轮 MOVE 版直接切到支持普通 × 的版本。左手机 × 输出 Xbox X，当前游戏的 Xbox 布局将 X 映射为左摇杆前推，Y 映射为空格。Windows 仅枚举到一只 Xbox 360，读到 X 连续按住约 12 秒，其间有 11 条采样同时读到另一个手柄按键，最后 X 释放。用户确认前进中可以跳跃，落地后继续走，单独滑动右手转视角也能持续前进。继续保持共享模式及 500 Hz，用户要求恢复时使用[当前试验计划](C:/Users/zhq/AppData/Local/Temp/RightpadSharedTrial-8fe8bde765744a2896de522a43f8a9df/plan.json)。

#### 3. 协作、授权与提示词习惯

| 用户表达 | 应交付的内容 | 不自动包含的动作 |
|---|---|---|
| “先讨论”“不要执行” | 讨论与方案；只读调查也需符合当轮范围 | 文件修改、设备操作、部署 |
| “看看源码/项目/报告” | 相关只读调查与证据判断 | 顺手修复、重启、改参数 |
| “写提示词” | 可复制的完整任务提示词，并说明建议模式 | 本讨论助手自己执行提示词 |
| “总结成文档” | 读取必要资料并创建文档 | 改程序、运行工程测试、部署 |
| 交给开发会话实施 | 在明确范围内实现、验证与交付 | 无关重构、清理或架构扩张 |
| 明确授权部署 | 备份、保护、受控更新与控制恢复 | 顺便更新驱动、系统或其他设备 |
| 询问目录体积/能否外置 | 体积分析或存放方案 | 删除、迁移、压缩历史证据 |
| Git 提交/推送 | 只按本轮明确仓库与范围操作 | 此后永久拥有 Git 写权限 |

交流要求：先给直接结论，再解释实际影响和证据；区分事实、推断、建议和未知项。长任务提供简短实质更新。不要反复确认已经明确授权的常规步骤，也不要将可自动完成的操作推给用户。

##### 3.1 开发执行者和模式

- 用户使用过 DeepSeek Harness 和基于 `dsh-orb-cordis` 改造的电脑操作插件。插件第一版已开发完成，曾用于 rightpad 任务；这不等于当前会话可以修改 Harness 或插件。
- 用户也把范围明确的修复交给 Codex。
- 每次写提示词，应说明执行者、工作目录、执行模式、推理强度和速度建议，并解释必要取舍。
- 最近三项可靠性任务的建议是：**Codex / Local / 默认执行模式（非仅 Plan）/ High / 标准速度 / `C:\rightpad`**。
- 上一条是任务建议，不是永久锁定模型，也不是自动授予 Full Access 或切换权限的指令。
- DeepSeek 的具体模式应结合其实际界面与任务判断；不要凭空写一个未经核实的模式名。
- 不承诺某个额度必然能完成几小时任务。

##### 3.2 实际测试由用户完成

用户负责游戏内的实际操作和验收。普通开发、排查和阅读交接文档沿用这一约定。用户明确发起的倒计时对照采用第 3.3 节的分工，Codex 执行当轮约定的左手机动作。

优先用 fake 输出、隔离端口和回环通信验证故障。用户自然使用产生的日志用于只读分析，真人验收按用户实际反馈记录。故障复现不要求用户用第二根手指或切断正在使用的输入链路。

##### 历史记录 3.3 桌面倒计时游戏对照

倒计时用来提示双方何时操作。每轮的测试内容、倒计时长、按住多久、何时松开或单击、由谁操作及要观察什么，都可按用户最新要求随时调整，屏幕提示也随之更新。用户只说“再来一次”时，沿用上一轮安排；同时提出改动时，按新要求执行。用户玩窗口模式时偏好把提示放在桌面右上角，也接受屏幕中间。提示窗保持游戏焦点，开始前给用户留出切回游戏的时间。

**历史示例：《地平线》的 MOVE 对照。** 当时约定倒计时 10 秒、按住 5 秒、松开后等 10 秒再单击。该轮先核对左手机上的 MOVE 位置，等手机连接且游戏在前台后开始计时。Codex 通过 ADB 操作左手机，用户用右手选向、跳跃和转视角。下表记录该轮实际安排。

| 从倒计时开始 | Codex 与屏幕提示 | 用户操作与观察 |
|---|---|---|
| 0–10 秒 | 显示 10 秒倒计时。 | 切回后保持游戏在前台，让人物站定。 |
| 10–15 秒 | 按住左手 MOVE 5 秒，提示选方向。 | 看到虚拟摇杆后，用右手在 rightpad 上向上滑，选定前进方向。 |
| 15–20 秒 | 松开 MOVE，提示“测跳跃”。 | 先看松手后能否持续前进，再按一次右手跳跃，观察能否起跳、落地后是否继续走。 |
| 20–25 秒 | 提示“移动鼠标”。 | 单独用右手转视角，观察前进是否中断；若停步，留意鼠标静止后是否恢复。 |
| 约 25 秒 | 距松开 MOVE 已过 10 秒，单击一次 MOVE 停车。 | 观察人物是否停下。 |

普通 × 按键另按当轮指定时长按住再松开。例如《赛博朋克 2077》测的是按住 × 前进期间的右手动作。这类对照的起止点按普通按键记录，MOVE 的松手锁定和点按停车仅适用于 MOVE 轮次。

**记录和收尾。** 记下游戏、Steam Input 布局中的实际绑定、左右手输出方式，以及当轮所测动作的关键时间。例如测 MOVE 时记录按下、锁定和停车。测 W 与空格时，对齐两键的按下和释放，查看跳跃发生时 W 是否仍保持。日志说明接收器或 Windows 收到了什么，人物能否前进、跳跃落地、转视角和停车由用户看画面确认。若游戏失去焦点或连接中断，结束该轮并释放测试按键。若临时切换了左手接收器，结束后恢复原接收器，核对左手机重新连接和右手正式接收器状态。最近一次的[倒计时工具源码](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonMove-1795669785183/Program.cs)、[MOVE 日志](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/trace.log)和[W 与空格采样](C:/Users/zhq/AppData/Local/Temp/LeftPadHorizonSpace-1795670038244/key-states.log)可供参照。

**近期复测的程序路径。** 早期从不同临时目录启动测试接收器时，Windows 按 EXE 完整路径匹配防火墙规则，曾在倒计时前重复弹窗。11 月 26 日的统一版候选试用已在独立恢复保护下沿用正式 EXE 路径。每轮日志单独保存，按实际连接和进程身份确认就绪后再开菜单或开始倒计时。

#### 历史记录 4. 可能中断输入时的恢复要求

##### 4.1 影响输入前先准备

停止 Receiver、替换正式程序、更新 Android 或改变重要配置前，应按任务准备：

- 当前现场程序、依赖、APK、设置和布局的可用备份。
- 核对后的恢复路径、运行环境、脚本及依赖。
- 能独立于 Receiver、Android App、当前终端和 agent 会话继续工作的保护。
- 在真实独立环境中验证保护能启动并找到正确备份，之后才进入可能断开输入的窗口。

不能用“脚本写好了”“任务注册成功”代替独立环境验证。不能要求已经失去控制的用户再启动保护。

##### 4.2 证据强度要分开

| 实际完成的事情 | 可以声称的结论 |
|---|---|
| 语法、路径和哈希检查 | 离线预检满足条件 |
| 独立计划任务执行预检 | 该独立环境能启动并完成预检 |
| 用模拟条件测试恢复决策 | 决策分支符合设计 |
| 部署后独立检查健康并退出 | 健康放行分支成功 |
| 真正替换旧版、启动并恢复操作 | 对应场景的真实恢复成功 |

真实回滚只按实测记录。故障夹具和健康放行各有独立证据，可在正常控制链路之外验证恢复决策。

##### 4.3 运行实例与控制恢复

- 若开发中暂时断开右手 rightpad，执行者应在本轮结束前恢复右手手机与 Receiver 的连接及桌面输入。若候选版本无法恢复控制，使用已验证可用的版本恢复。用户重新能用右手移动光标、点击桌面，是实际控制恢复的判断依据。
- 持久 Receiver 应通过批准的独立启动方式运行，避免继承 agent shell 的终止生命周期。
- 日常版自带独立进程 `Rightpad.Recovery.exe`。维护时优先从托盘选择 **Exit**，在确认框里点「退出接收器」。若脚本需要强制停止某个日常实例，先核实正式路径、会话、PID 与创建时间，打开该实例的 `Local\rightpad.Receiver.PlannedExit.<PID>.<创建时间的 Windows FILETIME>` 事件并置位，停止接收器，等待其守护进程退出，再替换文件。主动终止接收器来测试崩溃恢复时保留守护。版本切换仍按本节建立独立的旧版恢复保护。
- 核对实际 PID、创建时间、EXE 路径、DLL 哈希、当前用户、与 explorer 对应的交互 Session、Medium 权限和 Default 桌面。
- 停止旧实例后核对退出及 UDP 50000／50001 释放，再核对新实例和监听归属。
- EXE apphost 哈希可能不随 C# 代码改变，必须核对 Receiver DLL。
- Connected、进程存在、窗口响应、零输出失败均不能单独证明用户已恢复实际控制。
- 涉及的正式设置、布局及临时绑定应恢复；临时观察器和保护任务按本轮范围收尾，恢复包保留。
- 如果真人操作由用户验收，明确写待验收，不把只读快照写成全面通过。

#### 5. 主要路径与运行依赖

两个项目的本地源码目录都直接位于 **C 盘根目录 `C:\`**。

| 项目 | 本地源码目录 | GitHub 仓库地址 |
|---|---|---|
| rightpad（两部手机与统一接收器） | `C:\rightpad` | [rightpad 仓库](https://github.com/zhqxbmgit/rightpad) |
| LeftPad（旧左手操作参考） | `C:\leftpad` | [LeftPad 仓库](https://github.com/zhqxbmgit/leftpad) |

| 类别 | 位置或说明 |
|---|---|
| 当前推荐开发入口 | `C:\rightpad\tools\Invoke-Development.ps1` |
| 外部产物根配置 | `C:\rightpad\artifact-root.txt`，当前默认 `C:\rightpad-artifacts` |
| Windows 安装版入口 | 安装完成后为 `C:\Program Files\rightpad Receiver\app\Rightpad.Receiver.exe`，从开始菜单打开 **rightpad Receiver** |
| 日常 Windows Receiver | `C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe`，实际使用 .NET 10，部署沿用原目录名 |
| 仓库版独立启动器 | `C:\rightpad\windows\tools\RightpadReceiverTask.ps1`，目标为上方正式 EXE |
| Windows 安装包构建入口 | `C:\rightpad\tools\Build-WindowsInstaller.ps1`，产物与重建步骤见 [Windows 安装说明](WINDOWS_INSTALLER.md) |
| 正式 Windows 设置 | `%LOCALAPPDATA%\rightpad\settings.json`；当前用户为 `C:\Users\zhq\AppData\Local\rightpad\settings.json` |
| Receiver 发现身份 | `%LOCALAPPDATA%\rightpad\receiver-id`，不是驱动许可 |
| 手机包名 | `com.rightpad.capture` |
| 手机主界面 | `com.rightpad.capture/.MainActivity` |
| 手机布局 | App 私有 `files/screen-controls.properties` |

核对 LeftPad 的实现时优先查看 `C:\leftpad`，版本以当轮分支和提交为准。用户指出 DeepSeek 不方便访问 GitHub。[LeftPad 连接说明](C:/leftpad/README.txt)

Windows 0.1.0.2 安装包随包提供 **.NET 10 Desktop 10.0.15**。目标电脑需由用户提前准备兼容的 libvirtualhid 驱动/Broker 和有效机器许可。仓库旧 .NET 8 包回退时使用其原有 Desktop Runtime。当前 Windows 源码目标是 `net10.0-windows`，构建基线由 `global.json` 固定到 SDK `10.0.404`。

当前工程以 Windows 11 x64 为目标。生产鼠标后端是 libvirtualhid Virtual HID Mouse；SendInput 仅为显式开发/诊断覆盖，不是生产自动降级。不能擅自升级驱动、Broker、许可组件或改变后端。

项目记载的已验证驱动/Broker 为 `2026.914.1218.10`，libvirtualhid 固定依赖为 `53e1a949fc0784af716b782ddfa6c647cafd1f05`。未来迁移或升级时重新做兼容性核对，不把此快照解释为“以后只要装最新版本即可”。

#### 6. 当前产品契约

##### 6.1 Mouse 与 M/C

- Android 采集原始触摸、历史样本和时间戳并传输。
- Receiver 拥有普通鼠标 Gesture、Motion、设置和输出。
- 新设置的默认模式为 M-R1，采用固定 M8 重建、直接重建位置、Q0-C 和 1 ms 输出机会，重建完成后释放，无 glide。1 ms 表示输出机会。
- 本机已保存 C-Z1。11 月 28 日 17:33 日常版实测为 C12、4 ms／250 Hz、Tau 20 ms、Amax 160000，使用既有 servo 与 true glide。[现场参数](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json)
- M-R1 的位置整形不使用保存的 Tau/Support；正式灵敏度按既有规则生效。
- Receiver 本地 M/C 选择与手机 Mode 按钮用途独立。
- 当前是可信局域网个人设备系统，不主动扩展认证、配对、PIN、账号、HMAC 等体系；现有报文格式、来源/run 关联与防卡住措施仍应保留。
- 触摸期间静止按住合法，不能用无 MOVE 超时自动释放。
- 普通 Touch DOWN/UP 原规则为三份，MOVE 一份；网络 UDP 不是必达传输。

##### 6.2 右手屏幕键与设置

- B 点按输出 B，上滑 Y，下滑 A。
- 原独立 X 区属于普通触控板，可点按或滑动。从这里落指后划过 M，仍然移动鼠标。旧布局中的 X 坐标可以保留，手机只加载 B、M。
- 已接受的阈值、反馈和现场个人参数保留；不拿文档默认值覆盖用户当前值。
- 普通 tap 的最小保持机制与真正取消时的安全释放是不同语义。
- 统一 Save 采用磁盘成功后再发布正式设置；失败保留原正式值并提示。
- 布局试用是电脑草稿 → 明确试用 → 手机 60 秒期限 → 明确保留；否则回原现场布局。
- B3 的 3 秒未确认请求寿命不是将手机试用期改成 3 秒。

##### 6.3 Mode 单键与 Ring 菜单

- Windows 接收器在通用按键表中登记「攀爬模式切换」为 `ModeBindingKind.Climb`，保存键名为 `toggle`。设置保存用户选的绑定，接收器管理本次是否正在攀爬。重启接收器或任一手机断连后，M 回到已保存的普通用途。[按键表](../windows/Rightpad.Receiver/ModeBinding.cs) · [攀爬与退出判定](../windows/Rightpad.Receiver/ModeSession.Climb.cs) · [各入口的操作方法](RECEIVER_UI.md)
- Mode 单键用途支持键盘、手柄和鼠标左／右／中键，保留普通按钮和切换按住。手机静态 M 标签与 Receiver 本地 M/C 分别对应不同功能。
- Mode 还支持固定三区域手势。原地、一档、二档在正常 UP 时提交对应动作，二档可绑定打开／关闭 Ring。档位反馈按每个 MOVE 的起点与最终区域判断。[固定区域契约](MODE_FIXED_REGIONS.md)
- 菜单使用透明中心的六向 Ring，槽位顺序为上、右上、右下、下、左下、左上。菜单大小 50%～100%，每次调 5 个百分点。仅保存尺寸时，下次打开使用新尺寸，两种菜单入口共用该设置。[Ring 契约](MODE_SHORTCUT_MENU.md)
- 六向独立大按钮/Islands 已删除，旧外观值兼容为 Ring。
- 快捷菜单用途在有效 Mode DOWN 打开，固定区域用途由绑定 Ring 的二档正常 UP 打开。菜单已打开时，有效 Mode DOWN 手动关闭。
- 使用真实 Windows 系统光标；打开不跳光标，打开位置是固定锚点。
- 包含边界的中央 12 DIP 为中性区，无外圈上限，装饰间隙不阻断方向选择。
- 菜单打开时，已接纳移动只进入原 Motion → 量化 → Virtual HID 路径一次。**用户接受游戏收到导航位移。**
- 菜单点按在普通鼠标按键事件产生前分流，不能向游戏泄漏普通左键或双击拖动。
- 已绑定方向有效点按：一次按下，25 ms 脉冲完成释放后，通过原 Haptic Feedback v1 提交一次普通点击确认，然后关闭菜单。
- 未绑定方向有效点按：不输出键盘/手柄/普通左键，提交同样确认后立即关闭；不伪造按下、不等 25 ms。
- 中央区域：无动作、无确认、不关闭。
- 一次打开最多接纳一个有效槽位选择，已绑定和未绑定共用限制；没有原来的串行动作队列。
- 反馈为尽力而为，不等手机确认执行才关闭，不因失败重放按键。
- Mode DOWN 接纳后可在手机发出本地 PRESS。槽位动作后的普通点击确认是独立事件，含义和发送路径各自保留。
- 隐藏或受 ClipCursor 约束的系统光标不是菜单可用性否决条件；实际读取失败、显示区域/DPI 改变、租约及原生命周期故障仍会安全关闭并隔离旧输入。
- 不调用 SetCursorPos/ShowCursor/ClipCursor 制造私有导航，不加入游戏 Hook、注入或强制解除游戏约束。
- 菜单显示真实光标位置的白色主体、黑色轮廓箭头；箭头只读显示，不是另一套位置状态。
- 当前只有菜单窗口使用 SoftwareOnly，保留实际绘制机会跟随与已有时间统计，不改变全局绘制或 Motion。

##### 6.4 已有游戏反馈

用户曾在以下无边框游戏报告菜单打不开：瑞奇与叮当：时空跳转、地平线：西之绝境、毁灭战士：黑暗时代。

后续修复后用户报告“桌面正常，游戏可以点开，但看不见鼠标难选”；高亮能够变化。可见箭头随后交付。呈现节奏修正后《地平线：西之绝境》仍卡；菜单窗口 SoftwareOnly 版本部署后，用户明确反馈 **“明显改善”**。

这是具体版本、具体游戏的真人反馈，不等于所有游戏、独占全屏、反作弊或所有 DPI/多显示器都已验收。不要沿用“箭头问题仍完全未解决”的旧状态，也不能说全部游戏已经流畅。

#### 7. 2026-10-23 三项输入可靠性修复（历史交付）

状态：**实现、隔离构建、适用回归、独立恢复保护下的两端部署完成；本讨论会话已只读复核，工程交付可接受。真人操作体验仍待用户日常确认。**

##### 7.1 普通接触明确取消

原缺口：ACTION_CANCEL 或 pointer 异常在手机本地结束接触，没有普通 Touch 取消线事件；Receiver 静默超时只诊断，heartbeat 可能维持旧拖动。

当前实现：

- `stopCapture`、ACTION_CANCEL、多指/pointer 异常、暂停、目标变化和关闭接入取消收尾。
- 新增 UDP 50000 上 22 字节 v2/type9；身份包含 sender run、session、原 DOWN sequence、取消 sequence 边界。
- type9/RPTC 是这轮明确授权并已部署的必要扩展；旧文档“普通 Touch 无取消线事件”的历史描述不构成回退新实现的理由。
- 取消边界取自原 Touch 顺序域；既有普通 Touch 与 heartbeat 的字节含义未改变。
- UDP 50002 新增独立 28 字节 `RPTC` ACK，精确回显取消身份；没有借用普通 UP 或 RPHF。
- Receiver 先推进顺序围栏，再清理对应 Motion、Gesture、双击资格、排队点击和已保持左键。
- 取消不生成普通 click、菜单槽位动作或点击确认；type9 对菜单只清该 Touch 资格，不自行执行槽位。Mode 本身的取消仍是独立生命周期。
- 重复取消幂等；旧 run、错误来源、旧接触、迟到取消不释放新接触；取消先于 DOWN 到达也能防止旧接触复活。
- Android 最多一项待确认取消，等待时禁止新 capture，每 100 ms 最多尝试一次，窗口 1500 ms。
- ACK 耗尽后停止旧路由流量，安排同目标新 sender run 并重置相关事务缓存；若 UI 或通信不能恢复，不再以旧 heartbeat 续命，由既有 2000 ms presence 超时收尾。
- 上述时间是机制配置，不是任意网络/系统调度下的硬实时保证。

**仍未解决：正常 UP 所有 UDP 副本在网络中丢失，而 Android 没有明确取消的情况。不能宣称本轮解决所有丢包或任意故障下立即释放。**

##### 7.2 共享反馈监听恢复

- 原监听线程在同目标、同 sender run 下重建 socket。
- 退避为 100/200/400/800/1600/2000 ms，封顶，不启用 SO_REUSEADDR。
- identity 和 socket 接收代次都校验；失败 socket 的旧 UI 工作作废。
- socket 重建不重配 HapticFeedbackGate，保留已消费点击去重与期望 UP 身份。
- 覆盖原 RPHF、Controls 配置、健康状态、布局、Mode 回复及新取消 ACK。

##### 7.3 heartbeat 失败后的 Touch

- 首次 heartbeat 尚未成功：保持原接入门槛，显式安全放弃旧队列，必要时建立取消围栏，不等网络恢复后补发旧动作。
- 至少成功一次后的周期性 heartbeat IOException：当前有效 Touch 仍尝试发送，保持 DOWN/UP 三份、MOVE 一份。
- 没有无限 Touch 缓存或新 Touch 重传队列；Touch 自己的发送失败仍为 best-effort。

##### 7.4 验证与部署

| 项目 | 实际记录 |
|---|---|
| Windows 最终 Release | 0 警告、0 错误 |
| Windows 全量回归 | 785/785，通过数是该版本结果 |
| Android 主机 | 26 个 main 测试类全部成功；新增可靠性故障组 3/3 |
| Android 构建/lint | assembleDebug、lintDebug 成功，0 error、14 warning |
| 故障验证 | fake 输出、隔离动态端口和 loopback，非生产故障注入 |
| 更新顺序 | 先 Receiver，确认旧 Android 自然重连，再更新 Android |
| 独立保护 | Task Scheduler 真实环境预检、布局临时夹具字节写回、五种决策演练、独立健康放行 |
| 实际双端回滚 | **未执行** |
| 控制观察 | 被动观察自然移动和点击确认；有效只读按键/XInput 快照无保持 |
| 真人验收 | 双击拖动、实际取消释放、反馈体感和游戏仍待确认 |

部署前旧 PID 19128 没有可用可见主窗口。执行者按进程身份精确核对后终止残留，再更新；报告没有声称优雅退出。正式旧目录保留为 hold。

保护 ready 早于 armed 和部署；三个本轮临时预检/决策/Guard 任务已撤销，正式 Receiver 独立任务继续运行。没有真实回滚，不把预检、夹具或健康放行冒充为真实恢复。

#### 7A. 2026-10-23 Mode 单键鼠标键：**已部署（P2）**

P2 交付时已完成实现、Release 构建、全量回归、原生隔离构建、旧版备份、独立保护预检、
部署演练与正式部署。P2 已停止当时的旧实例（PID 24940）并
由批准启动器启动新实例（PID 10808，Receiver DLL `ADF44E…`、原生桥接 `21A555…`）。
正式 `settings.json` 与手机布局未被改动。

范围：只给 Mode“单键绑定”增加鼠标左键、右键、中键（滚轮按下），普通按钮与切换
按住；Ring 六个槽位继续不接受鼠标；无协议/字段/端口/Android 改动。

关键实现：

- `ModeBindingKind.Mouse = 3`（只追加），稳定标识 `left`/`right`/`middle`；
  非法或含鼠标槽位的配置整体回退为未绑定，不误输出其他按钮。
- 新增 `MouseButtonMerge`：触摸板 Gesture 与 Mode 各自持有按键贡献，同一个生产
  Virtual HID Mouse 输出 OR 后的有效状态；只有有效状态变化才提交边沿；一方释放
  不解除另一方仍需要的键。左/右/中可同时保持；移动报告保留按键状态。
- 原生桥接增量 `rightpad_vhid_mouse_api_version=1` 与
  `rightpad_vhid_button(handle, button, down)`（0 左/1 右/2 中），旧左键与
  mouse/gamepad ABI2 入口不变；桥接缺少扩展时右键/中键明确报错，左键仍可用。
- 普通 Touch 取消只撤销触摸板贡献，不清除有效 Mode 切换保持；Mode 自身
  CANCEL/租约/presence/run 变化才清除。

验证数字（时点）：Windows Release 0 警告 0 错误；全量回归 **796/796**（新增 11 项）；
原生 `bridge_tests` **773** 项通过。P2 部署：guard 由部署脚本异步启动并 ready，
armed→停旧→完整包替换→批准启动器启动→自然重连→60 s soak（19 次复核）→release，
guard 健康放行后注销本轮 guard 任务；未触发回滚。真实桌面鼠标右键/中键输出、游戏
手感、真人盲操作与真实回滚仍未验证。

交付与证据入口：

- [鼠标键交付报告](C:/rightpad/docs/MODE_MOUSE_BUTTONS_DELIVERY_20261023.md)（含 §7A 修正与 §7B 实际部署）
- 任务目录：`C:\rightpad-artifacts\test-results\20261023-mode-mouse-buttons`
- 旧版完整备份（保留）：`…\recovery\backup-20261023-194403-146`
- 旧版运行包 hold：`C:\rightpad\windows\Rightpad.Receiver\bin\Release\.hold-mode-mouse-buttons-20261023200532643`
- 部署证据：`…\evidence\deployment-armed.json`、`deployment-release.json`、
  `guard-released.json`、`cleanup.json`、`post-deploy-verification.json`
- 部署脚本：`…\recovery\DeployRound.ps1`（默认 DryRun；`-StartGuard` 自启保护）
- 本轮 guard 任务已注销；`Rightpad Receiver Dev` 仍在运行。

用户后来明确确认鼠标单键绑定通过。真人验收记录以该反馈的具体范围为准。

#### 8. 当前正式版本与现场快照

##### 2026-12-04 左手 MOVE 三款去掉箭头背后的圆形光晕

19:23:12 核对，日常接收器 PID 14640 持有 UDP 50000 和 50001，恢复守护 PID 30344。用户当前选用 17 号极光双弧舵。两部手机在更新前后各完成一次同向右推，箭尖亮色区域均到达距圆心 80 像素处，Xbox 输出均为 (32767, 0)。箭头旁同一处 3×3 像素与桌面背景的最大 RGB 通道差从 31 降到 0。松开三星锁向、再次点按回中，以及小米移动 406 像素和普通单击均已实测，正式设置与升级前逐字节一致。连续观察 64.2 秒，鼠标和手柄输出失败均为零，临时恢复任务已注销。[日常版实测](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/final.json)

三款共 12 张更新前后画面中，所有变化都落在原圆形渐变范围内。Windows 回归 914/914 通过。[像素对照](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/no-halo/comparison.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261204-move-no-halo-r1/evidence/windows-tests.log)

##### 2026-12-04 左手 MOVE 三款 2.5× 箭头进入日常版

18:53:49 核对，日常接收器 PID 14808 持有 UDP 50000 和 50001，日常恢复守护 PID 27860。当前设置按 Windows 系统光标选向，使用 Xbox 左摇杆和默认的 13 号烟熏光锥环。正式配置与升级前逐字节一致。200% 缩放的桌面实测中，三星按住 MOVE、小米向右滑，Windows 光标移动 406 像素，菱形箭头指向右方，Xbox 读数为 (32767, 0)。松开三星后锁向，再点回中。小米随后移动桌面光标 406 像素并完成普通单击。连续观察 64 秒，鼠标和手柄输出失败均为零，临时恢复任务已注销。[日常版验收](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-daily-r1/final.json) · [桌面实拍](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-daily-r1/input-daily/move-active.png)

三款的静止、部分推量、满推和 WASD 斜向共 12 张原生画面已与浏览器定稿逐张对照。Windows 回归 914/914，通过了界面切换、磁盘保存与重载、按住时保存外观以及行走锁定测试。双发送器还分别走通了 C-Z1 和 M-R1。[12 张画面对照数据](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/move-canvas-comparison/comparison.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261204-move-three-arrows-r3/evidence/dual-phone-loopback.log)

##### 2026-12-04 左手 MOVE 新增 Windows 系统光标选向

12:45:43 核对，日常接收器 PID 20756 持有 UDP 50000 和 50001，守护 PID 17596。小米向左移动真实 Windows 光标 406 像素，同一份正式 DLL 的隔离测试读到位移 (−406, 0)、左摇杆 (−32768, 0)，松手锁向，原地点按回中。日常小米移动和普通单击通过，连续检查 64.5 秒，鼠标和手柄输出失败均为零，设置文件与升级前逐字节一致，临时保护任务已注销。[日常验收](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-daily-r2/final.json) · [Windows 回归 913/913](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-r2/evidence/windows-tests.log) · [双发送器回环](C:/rightpad-artifacts/test-results/20261204-left-move-cursor-r2/evidence/dual-phone-loopback.log)

##### 2026-12-04 左手 MOVE 缩短换向行程

00:37:48 核对，日常接收器 PID 15528 持有 UDP 50000 和 50001，日常恢复守护 PID 10100。三星按住 MOVE 时，小米向右滑 28 像素，再向右滑 19 像素，两次均测得摇杆头停在右侧 34 像素、Xbox 向右满幅。随后向左滑 17 像素，摇杆头到左侧 34 像素、Xbox 向左满幅，松开三星锁住向左，再点一次回中。小米随后正常移动光标 406 像素并完成普通单击。连续检查 64.6 秒，鼠标和手柄输出失败均为零，日常设置与更新前逐字节一致，临时任务均已注销。[正式验收](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-daily-r1/final.json) · [Windows 回归 914/914](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-r2/evidence/windows-tests.log) · [两种运动模式的双发送器回环](C:/rightpad-artifacts/test-results/20261204-left-move-short-throw-r2/evidence/dual-phone-loopback.log)

##### 2026-12-04 恢复 Rightpad 原尺寸摇杆

00:22:56 核对，日常接收器 PID 31592 持有 UDP 50000 和 50001，日常恢复守护 PID 30288。正式程序包与缩小前的备份逐字节一致。小米 14 移动光标 406 像素并完成一次普通左键单击。连续观察 64.6 秒，鼠标和手柄输出失败均为零。设置与恢复前逐字节一致，两部手机的应用和小米布局已核对，临时任务均已注销。[实机与程序包核对](C:/rightpad-artifacts/test-results/20261204-left-move-original-size-daily-r1/final.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261204-left-move-original-size-r1/evidence/windows-tests.log)

##### 2026-12-04 左手 MOVE 摇杆尺寸日常版

00:06:58 核对，正式接收器 PID 31120 持有 UDP 50000 和 50001，日常恢复守护 PID 30764。三星按住 MOVE 时已采集升级前后的实机画面。升级后小米移动了 406 像素并完成一次普通左键按下和松开。连续观察 64.1 秒，鼠标、手柄输出失败均为零。正式设置与升级前逐字节一致，两部手机的应用和小米布局已核对，本轮临时任务均已注销。[正式验收](C:/rightpad-artifacts/test-results/20261204-left-move-legacy-size-daily-r4/final.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261203-left-move-legacy-size-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261204-left-move-legacy-size-daily-r4/recovery/backup-20261204-000441-118/)

##### 2026-12-03 晚间左手「烟晶透镜」日常版

23:28 核对，正式接收器 PID 19296 以普通开机命令启动，日常恢复守护 PID 31032。正式 DLL 与已确认的试用版逐字节一致，SHA-256 以 `F1A81FD718D8` 开头。新实例使用原日常设置，小米 14 实测移动 406 像素并完成一次普通左键单击。连续观察 64.7 秒，鼠标和手柄输出失败均为零。两部手机的应用版本、小米布局和右手角色均已核对，试用和升级的临时计划任务已注销。[正式验收](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/final.json) · [已确认版本的双机开环实测](C:/rightpad-artifacts/test-results/20261203-left-ring-bright-face-hands-on-r1/input-trial/input-smoke.json) · [Windows 回归 912/912](C:/rightpad-artifacts/test-results/20261203-left-ring-bright-face-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-left-ring-night-neon-daily-r1/recovery/backup-20261203-232251-835/)

##### 2026-12-03 通用攀爬切换键日常版

12:23 验收时，正式实例 PID 21192、日常守护 PID 27072，两部手机已连接。旧 PID 32440 已退出并释放端口。正式 DLL 的 SHA-256 以 `F12B51D737AA` 开头，升级前后设置文件的 SHA-256 均以 `982CB29B4B32` 开头。正式实例连续观察 64.3 秒，鼠标与手柄输出失败均为零。本次升级保留用户已保存的全部键位和菜单槽位。[日常版验收](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/final.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261203-general-climb-output-r1/evidence/windows-tests.log) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-general-climb-daily-r1/recovery/backup-20261203-122016-567/)

##### 2026-12-03 左手菜单切换攀爬日常版

11:51 验收时，正式接收器 PID 32440、守护 PID 4248。正式 DLL 的 SHA-256 以 `4D76FCC9C76D` 开头，日常设置以 `9D99C0695F14` 开头。正式实例连续观察 64.3 秒，鼠标与手柄输出失败均为零。首次升级预检在切换前因空白窗未能确认光标位置而停止，调整测试窗定位后完成验收。旧版恢复包包含固定 M 左右攀爬时的程序与设置。[当前构建](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-r3/candidate/Release/) · [日常版验收](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-left-ring-climb-daily-r3/recovery/backup-20261203-114902-135/)

##### 2026-12-03 凌晨固定 M 左右攀爬日常版

验收通过的 Windows 构建为 `20261203-climb-horizontal-r1`，日常部署为 `20261203-climb-horizontal-daily-r1`。正式 DLL 的 SHA-256 以 `E87F10075F3B` 开头。需要复原此次升级前的版本时，恢复包对应 12 月 2 日的四向攀爬日常版。[当前构建](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-r1/candidate/Release/) · [日常版验收](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261203-climb-horizontal-daily-r1/recovery/backup-20261203-000539-706/)

##### 2026-12-01 驾驶模式日常版

23:54 核验时，接收器 PID 为 25488，日常守护 PID 为 27104，UDP 50000 和 50001 均由该接收器监听。正式 DLL 的 SHA-256 以 `D870B806633A` 开头，两机 APK 均以 `AFB6E5C8F7D9` 开头。连续观察期间取得 57 个独立快照，鼠标和手柄输出失败均为零。恢复目录保留升级前的 Windows 日常版、设置、手机安装包和小米布局。[验收记录](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/final.json) · [升级前恢复包](C:/rightpad-artifacts/test-results/20261201-silent-driving-daily-r1/recovery/)

##### 2026-11-29 右手移除独立 X 键

19:04 完成日常版验收。Windows 正式主 DLL 的 SHA-256 以 `FF43B847FE08` 开头，两部手机安装的 APK 均以 `07467C8EE828` 开头。升级前后接收器设置与小米布局逐字节一致。构建通过 887 项 Windows 回归、Android 单元测试和双手机隔离回环。[最终核对](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/final.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/android-jvm.log) · [双手机回环](C:/rightpad-artifacts/test-results/20261129-remove-right-x-r1/evidence/dual-phone-loopback.log)

在小米原 X 区内，从 `(254, 1653)` 向左滑到 `(235, 1653)`，Windows 光标向左移动 406 像素。随后轻点原位置，空白测试窗口收到一次鼠标左键按下和松开。期间 80 次手柄采样都没有按键，结束时左键已释放。[小米输入记录](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/input-daily/input-smoke.json) · [升级前画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-before.png) · [升级后画面](C:/rightpad-artifacts/test-results/20261129-remove-right-x-daily-r1/xiaomi-daily.png)

##### 2026-11-29 右手 Mode 按住开火滑动瞄准

16:58 完成日常版验收。正式设置仅将 `modeControl.purpose` 从 0 改为 3。原单键绑定 Xbox X 保留，左手仍用 B，双击间隔 300 毫秒。小米沿用原布局、横纵灵敏度 12 和 C-Z1 的 250 Hz 配置。两部手机安装相同 APK，SHA-256 以 `74DEA06B0F05` 开头。[最终核对](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/final.json) · [新旧包与设置备份](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/recovery/)

小米在空白测试窗口从 M 内横坐标 908 滑到 929，跨过右边界 913。鼠标左键保持 959.2 毫秒，按住期间光标移动 474 像素，抬手后释放。单点 M 收到一组按下、松开。普通触控板也完成移动 406 像素和一次完整单击。C-Z1 和 M-R1 的双发送器回环均已验证左手保持 W 时右手可开火跟瞄。游戏内的配合与手感留待真人验收。[小米桌面记录](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-daily-r1/input-daily/input-smoke.json) · [双发送器回环](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-r2/evidence/dual-phone-loopback.log) · [889 项 Windows 回归](C:/rightpad-artifacts/test-results/20261129-mode-fire-aim-r2/evidence/windows-tests.log)

##### 2026-11-28 总览双手机连接灯

23:46 完成日常 Windows 构建 `20261128-overview-phone-lights-r1` 的验收。两项独立任务在交互桌面核验备份和旧版小米输入，23:44:50 确认布防后才切换。新接收器 PID 19028。三星「左手控制」和小米「右手触控」卡片各有一盏绿灯，旁边分别显示「左手机已连接」「右手机已连接」。[日常总览实图](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/overview-live.png) · [布防回执](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/armed.json) · [Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-r1/candidate/Release/) · [887 项 Windows 回归](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-r1/evidence/windows-tests.log)

新版在空白测试窗口收到小米向左移动 **405 像素**，随后收到一次普通左键按下和松开。连续观察 60.3 秒、37 次采样，鼠标和手柄输出失败均为零。正式设置、小米 APK 和布局与备份一致。左手当前为 **B**，双击间隔 **300 毫秒**。两项临时保护任务已注销，日常守护进程运行中。[小米实测](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/input-daily/input-smoke.json) · [最终验收](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-phone-lights-daily-r1/recovery/backup-20261128-234200-029/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览绿色电池图标

Windows 构建 `20261128-overview-battery-icon-r5` 使用船坞主题的薄荷绿（`#81D6AF`）绘制电池轮廓和填充。百分比使用白字，电量未知时显示空轮廓和「—」。日常版打开总览和手动刷新时，均实测三星 32%、小米 96%，与两部手机当时的系统读数一致。[实机总览](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/overview-live.png) · [双机读数](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/features-accepted.json)

前两轮更新在总览验收时自动回退。修复百分比的辅助功能读取并通过 887 项 Windows 回归后，在独立保护下更新日常版。新实例 PID 18036，主 DLL 的 SHA-256 以 `BFA2199967E3` 开头。小米使光标左移 406 像素，普通左键按下、松开各一次。连续 60 秒连接正常，鼠标与手柄输出失败均为零。临时保护任务已注销。[Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-r5/candidate/Release/) · [回归结果](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-r5/evidence/windows-tests.log) · [日常版验收](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-battery-icon-daily-r3/recovery/backup-20261128-202339-151/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览按需读取电量

19:33 验收日常 Windows 构建 `20261128-battery-on-demand-r1`，主 DLL 的 SHA-256 以 `EC8E5D5041D8` 开头。打开、切回总览或点「刷新电量」时，接收器通过现有发现协议各取一次读数。实机三次均显示三星 38%、小米 85%，与当时两机的系统读数一致。切到左手页的 3 次探测、收至托盘后的 4 次探测均没有请求电量。[实机总览](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/overview-live.png) · [前台与切页核验](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/features-accepted.json) · [托盘核验](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/background-offers.json)

887 项 Windows 回归通过。前两次预检因 Windows 搜索占据前台，在停止旧实例前中止。第三轮在独立保护下实测小米移动和单击后切换，新实例 PID 26880。升级后小米令光标左移 406 像素，空白窗口收到一次普通左键按下与松开。连续 60.2 秒连接健康，鼠标与手柄输出失败均为零。接收器已收回托盘，临时保护任务均已注销。两机沿用原 APK，已核对正式设置、小米布局与登录启动项。[Windows 候选](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-r1/candidate/Release/) · [Windows 回归](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-r1/evidence/windows-tests.log) · [最终验收](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/final.json) · [升级前程序与设置](C:/rightpad-artifacts/test-results/20261128-battery-on-demand-daily-r3/recovery/backup-20261128-193126-979/) · [两机当前 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk)

##### 2026-11-28 总览实时电量

19:09（北京时间）收尾时，Windows 日常构建为 `20261128-overview-battery-r1`，主 DLL 的 SHA-256 以 `AE7F93B8BB19` 开头。三星左手和小米右手均已安装同一签名 APK，SHA-256 以 `6C19179F7E10` 开头。总览两张卡片分别显示「电量 41%」和「电量 80%」。数值是当时的系统读数。之前的电脑低电量弹窗已移除，托盘退出和诊断停止的确认继续生效。[Windows 构建](C:/rightpad-artifacts/test-results/20261128-overview-battery-r1/candidate/Release/) · [双机 APK](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/candidate/rightpad.apk) · [实机总览](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/overview-live.png)

验收时临时把三星读数设为 14%、小米设为 9%，总览分别更新，未出现桌面提醒，随后两部手机均恢复真实系统读数。三星离开前台后自己的卡片显示「电量 —」，小米仍显示「电量 80%」，三星返回后读数自动恢复。[两部手机与总览的对照](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/features-accepted.json)

切换前两个独立任务在交互桌面核对备份，并实测小米移动和普通单击后布防。更新后小米令 Windows 光标向左移动 406 像素，空白窗口收到一次左键按下和松开。新接收器 PID 10864，连续观察 61.6 秒，鼠标和手柄输出失败均为零。正式设置、300 毫秒双击间隔、小米布局和登录启动项核对通过。临时任务已注销。[最终验收](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/final.json) · [升级前 Windows 程序与设置](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/backup-20261128-190615-485/) · [三星原 APK 与配置](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/samsung/) · [小米原 APK 与布局](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r4/recovery/xiaomi/)

上一轮保护在实机总览截图时因旧脚本的弹窗尺寸限制触发回退。两机原 APK 和旧接收器恢复后，小米已通过移动和单击。最终轮次按实际窗口尺寸截图，并独立核验电量与输入。[实际回退记录](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r3/restored-both.json) · [回退后的小米输入](C:/rightpad-artifacts/test-results/20261128-overview-battery-daily-r3/restored-input.json)

##### 2026-11-28 停止确认与手机低电量提醒

本次 17:33 记录为上一版历史快照。停止接收器的确认继续使用，电量显示已在当日晚些时候移入总览。

11 月 28 日 17:33（北京时间）收尾时，正式接收器 PID 为 15924，守护进程 PID 为 23608。接收器在交互会话 3 的 Default 桌面持有 UDP 50000 和 50001。后续操作以当时正在运行的实例为准。日常 EXE 的固定位置见第 5 节。[正式路径](#5-主要路径与运行依赖) · [部署与文件校验记录](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json)

| 对象 | 本次验收的文件 | 升级前的恢复资料 |
|---|---|---|
| Windows 接收器 | 构建 `20261128-stop-battery-r1`，主 DLL 的 SHA-256 以 `44036676DEC3` 开头。[构建目录](C:/rightpad-artifacts/test-results/20261128-stop-battery-r1/candidate/Release/) | [旧程序、settings.json 与备份清单](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/backup-20261128-172609-773/) |
| 三星和小米 | 两机安装相同的 APK，SHA-256 以 `E98A81F7E241` 开头。[本次 APK](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/candidate/rightpad.apk) | [三星原 APK 与配置](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/samsung/) · [小米原 APK 与触控布局](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/xiaomi/) |

17:31 在日常接收器的「诊断」页打开停止确认框，焦点位于「继续运行」。弹窗打开时，小米在空白窗口将光标向左移动 405 像素并完成一次左键按下和松开。点「继续运行」后，Windows 进程与本次接收保持运行。在隔离环境明确点「停止」后，测试程序可以重新绑定原端口。885 项 Windows 回归通过。[弹窗实测](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/features-accepted.json) · [小米输入](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/input-daily/input-smoke.json) · [Windows 回归](C:/rightpad-artifacts/test-results/20261128-stop-battery-r1/evidence/windows-tests.log)

在两部实机上分别临时模拟三星 15% 和小米 14%，电脑显示对应手机名、左右手与百分比。提醒显示约 6 秒，可以点透，前台焦点保持不变。两机各观察超过 12 秒，均只提示一次。随后恢复系统电量读数（三星 51%、小米 77%）。此次在 Windows 桌面验收，独占全屏游戏中的可见性尚无实测记录。Android 全套 JVM 回归通过，其中发现协议检查 311 项。[三星提醒](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/samsung-warning.png) · [小米提醒](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/xiaomi-warning.png) · [Android 回归](C:/rightpad-artifacts/test-results/20261128-stop-battery-android-tests-r2/evidence/android-jvm.log)

升级前已验证独立恢复与小米输入。升级后两机安装同一签名、同一哈希的新版 APK，三星处于左手、小米处于右手。连续观察 61.7 秒、33 次采样，鼠标和手柄输出失败均为零。正式设置逐字节一致，保留 B、300 毫秒及小米原布局。两项临时恢复任务均已注销。[最终记录](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/final.json) · [升级前接收器、设置和两机备份](C:/rightpad-artifacts/test-results/20261128-stop-battery-daily-r1/recovery/)

##### 2026-11-28 三星泊位灯显示当前按键

16:43 更新日常 Windows 接收器和三星 Galaxy S21。电脑在「左手」页选中 MOVE、尚未保存时，三星继续显示「当前按键 B」。保存后手机自动显示「MOVE · Xbox 360 左摇杆」。再保存 B 后，两端恢复原设置。三星重新连接期间，同一 Windows 实例继续接收小米右手输入。[三星实机验收](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/beacon-accepted.json) · [Windows 883 项回归](C:/rightpad-artifacts/test-results/20261128-left-binding-r2/evidence/windows-tests.log) · [Android 回归](C:/rightpad-artifacts/test-results/20261128-left-binding-android-tests-r1/evidence/android-jvm.log)

两条独立任务在更新前核对备份并验证了小米移动和单击。升级后小米使 Windows 光标向左移动 406 像素，普通单击产生一次按下和松开。连续观察 61.6 秒，鼠标和手柄输出失败均为零。日常设置与升级前逐字节一致，双击间隔 300 毫秒。小米 APK、布局和 Windows 登录启动项均已核对，临时保护任务已注销。[最终记录](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/final.json) · [升级前接收器和手机备份](C:/rightpad-artifacts/test-results/20261128-left-binding-daily-r1/recovery/)

##### 2026-11-28 托盘退出确认

在两项独立回退保护下更新日常版后，从正式接收器的托盘菜单选 **Exit**，验证了隐藏主窗口时的真实弹窗。默认焦点落在「取消」，窗口打开期间，小米将 Windows 光标向左移动 **406 像素**，普通单击产生一次按下与松开。点「取消」后弹窗关闭，接收器与守护进程均继续运行。882 项 Windows 回归通过，包含真实 WPF 弹窗的默认回车、Esc、关闭、取消与明确退出路径。[弹窗确认记录](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/dialog-accepted.json) · [小米实测](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/input-daily/input-smoke.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/recovery/backup-20261128-161815-564/)

16:22 最终复核时，小米仍已连接，连续观察 60.26 秒，37 次采样中鼠标和手柄输出失败均为零。正式设置与升级前逐字节一致，两项临时回退任务均已注销。[最终验收](C:/rightpad-artifacts/test-results/20261128-tray-exit-daily-r1/final.json)

##### 2026-11-28 日常接收器自动恢复

16:03 在已布防的两项独立任务保护下，强制结束新版正式接收器 PID **34004**。它的产品守护进程 **16540** 是新接收器 **21376** 的父进程。55 毫秒后观察到新进程，1.544 秒后确认小米连接与输出后端正常。新实例收在托盘，由 **11616** 继续守护。实测小米一次滑动让 Windows 光标向右移动 **405 像素**，随后一次普通单击产生一对按下、松开事件。连续观察 **60.09 秒、37 次**，鼠标与手柄输出失败均为零。16:04 收尾时两项临时任务已注销，正式设置与切换前逐字节一致，登录启动项、小米 APK 与布局均已核对。[故障恢复时间线](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/product-recovery.json) · [小米输入](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/input-daily/input-smoke.json) · [最终复核](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/final.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-daily-recovery-deploy-r1/recovery/backup-20261128-160008-021/)

日常版每次意外退出后可自动重开一次。恢复后的实例连续运行满 60 秒即重新具备恢复资格。托盘 **Exit** 表示主动退出。普通关闭窗口收至托盘，小米单独断网按原流程重连。881 项 Windows 回归已通过，包含隔离进程连续崩溃、明确退出、维护停机和注销判断。[接收器行为](RECEIVER_UI.md) · [测试记录](C:/rightpad-artifacts/test-results/20261128-daily-recovery-r1/evidence/windows-tests.log)

##### 2026-11-28 舷标日常版

00:19:55，Windows 任务计划程序中的独立监护确认升级前小米移动和单击正常，备用恢复进程已就绪。00:20:26，接收器从 PID **11312** 切换到 **6712**。正式窗口返回的 32、64 像素图标与「舷标」逐像素一致。小米使 Windows 光标向左移动 **406 像素**，空白窗口随后收到一次左键按下和松开。连续观察 60.2 秒，鼠标和手柄输出错误均为 0。设置文件、登录启动项、小米 APK 和布局均与升级前一致。两个临时任务已注销，旧版恢复包已保留。[正式核对](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/final.json) · [小米实测](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/input-daily/input-smoke.json) · [旧版恢复包](C:/rightpad-artifacts/test-results/20261128-hullmark-daily-r1/recovery/backup-20261128-001857-765/)

##### 2026-11-27 日常版复核

**23:00 完成闭舱「分翼」与三视图升级。** 版本 `20261127-split-wing-r2` 通过 877 项 Windows 回归。第一次切换时，设置文件写出了三个原先省略的默认值，监护按文件哈希触发回退，恢复后小米移动和单击也已验证。逐项确认这三个值分别为 Xbox 360 左摇杆、自定义按键关闭、绑定为空后，使用新备份重新布防。22:58:57 从 PID **20220** 切至 **11312**。小米将 Windows 光标向右移动 **406 像素**，随后完成一次普通左键按下和松开。连续观察 **61.4 秒、35 次**，鼠标和手柄输出错误均为 **0**。临时任务已注销。最终设置文件与升级前逐字节一致，保留 MOVE、Xbox 360 左摇杆和 300 毫秒双击间隔。登录启动项、小米 APK 和手机布局均已核对。[正式核对](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/input-daily/input-smoke.json) · [首次回退后的小米验证](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r1/restored-input.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-split-wing-daily-r2/recovery/backup-20261127-225629-550/)

**17:00 完成总览飞船插画升级。** 版本 `20261127-surveyor-r1` 通过 877 项 Windows 回归。总览以外五页与上一版的渲染图逐张一致。16:58:30 确认独立恢复已布防，16:59 从 PID **6800** 切换至正式 PID **12888**，新窗口默认选中「总览」。小米将 Windows 光标向左移动 **406 像素**，随后完成一次左键按下和松开。连续观察 **60.2 秒、37 次**，鼠标和手柄输出错误均为 **0**。两项临时任务注销后，小米仍然在线。八个部署文件、正式设置、登录启动项和小米 APK、布局均已核对。左手继续用 MOVE、Xbox 360 左摇杆和 300 毫秒双击间隔。[正式核对](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/input-daily/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-surveyor-daily-r1/recovery/backup-20261127-164951-702/)

**16:30 完成「引力船坞」唯一界面版升级。** 独立恢复任务在 16:27:44 确认布防，正式接收器从 PID **11400** 切到 **6800**。八个部署文件均与 `20261127-dock-only-r1` 匹配，实机窗口显示六个一级入口，初始选中「总览」。小米在验证窗口向左移动光标 **406 像素**，随后完成一次普通左键按下和松开。连续观察 **60.8 秒、37 次**，鼠标和手柄输出失败均为 **0**。两项临时任务注销后，小米仍在线。日常设置与备份逐字节一致，保留 MOVE、Xbox 360 左摇杆、300 毫秒双击间隔和上方 Esc。新版通过 **877 项 Windows 回归**，六页截图与定版逐张一致。独立恢复包保存的是上一次通过实测的飞船版。[正式核对](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/input-daily/input-smoke.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261127-dock-only-daily-r1/recovery/backup-20261127-162325-944/) · [界面截图](C:/rightpad-artifacts/test-results/20261127-dock-only-r1/evidence/gravity-dock/)

**16:11 复核「引力船坞」日常版。** 两个独立计划任务分别在用户的交互桌面完成预检。16:10:05 确认布防后，接收器从试用配置切换到日常设置文件。正式 PID **11400** 接管 UDP 50000 和 50001，八个部署文件与 `20261127-gravity-dock-r4` 逐项匹配。小米在 Windows 空白窗口把光标向左移动 **404 像素**，随后完成一次左键按下和松开。连续观察 **61.5 秒、38 次**，鼠标和手柄输出失败各 **0**。三项临时任务注销后再次确认小米已连接。设置文件逐字节一致，保留 MOVE、Xbox 360 左摇杆、300 毫秒双击间隔和上方 Esc。[正式核对](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/final.json) · [小米输入](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/input-daily/input-smoke.json) · [上一日常版与设置备份](C:/rightpad-artifacts/test-results/20261127-gravity-dock-daily-r1/recovery/daily-before-ui/)

**13:41 复核 MOVE 输出模式日常版。** 独立计划任务在交互桌面完成实机预检，13:39:20 确认布防，13:39:49 才停止原 PID **472**。正式文件与通过 877 项 Windows 回归的 `20261127-left-move-output-r2` 逐项匹配。新 PID **12352** 接管 UDP 50000 和 50001。独立保护监测 **62.1 秒／31 次**后放行。注销临时任务后，小米连接正常，鼠标和手柄输出失败各 **0**。正式设置文件与备份逐字节相同，MOVE 使用 Xbox 左摇杆，双击间隔为 300 毫秒，环形菜单上方为 Esc。[正式核对](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/final.json) · [上一日常版与设置备份](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/recovery/backup-20261127-133804-008/)

本次小米实机滑动使 Windows 光标从 (3195, 1464) 移到 (2789, 1464)，向左 **406 像素**。随后小米单击空白窗口，Windows 收到一次左键按下和松开。[小米输入实测](C:/rightpad-artifacts/test-results/20261127-left-move-output-daily-r1/input-smoke.json)

**13:12 首版自定义按键复核（上一日常版）。**

13:09 独立计划任务完成实机健康预检并确认已布防。13:10 旧 PID **13860** 退出，UDP 50000 和 50001 释放，新 PID **472** 从原正式路径启动并接管两个端口。8 个正式文件的 SHA-256 与已测试候选逐项一致，设置文件与升级前逐字节一致。独立保护持续核对 **62.4 秒／31 次** 后放行。13:12 注销本轮临时任务后，小米仍为 Connected，鼠标和手柄输出失败均为 0。[正式核对](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/final.json) · [升级前程序与设置备份](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/recovery/backup-20261127-130605-237/)

通过 ADB 在小米实机触控区滑动，Windows 光标向左移动 **406 像素**。随后小米单击空白验证窗口，窗口收到一组左键按下和松开，复核时左键处于释放状态。[小米输入实测](C:/rightpad-artifacts/test-results/20261127-left-single-binding-daily-r1/input-smoke.json)

##### 2026-11-26 日常版复核

| 项目 | 核对结果 |
|---|---|
| 正式部署 | 23:49 完成 `20261126-left-ring-navigation-r1` 升级，独立保护在 **60.9 秒／30 次**持续健康检查后放行，临时保护任务已注销 |
| 进程与连接 | 23:54 只读复核 PID **21564**、`Connected`、鼠标输出失败 **0**。升级验收时同一 PID 持有 UDP **50000／50001**，处于 Session 1／Medium／Default 桌面 |
| 文件与设置 | Receiver DLL SHA-256 为 `6D96F6966F1920C0987916F51FDAF8D6E3942A10EA2AEDC52A1CFF3DAA08D099`，设置与部署前逐字节一致。运行配置为 `net10.0`，正式 EXE 路径见[第 5 节](#5-主要路径与运行依赖) |
| 验收 | Windows 回归 **867/867**，C-Z1 与 M-R1 双发送器回环通过。正式版实测三星 MOVE 按下、松开，小米移动、一次按下与松开组成的普通左键。Windows 检测到一只 Xbox 360 |
| 备份与恢复 | [升级前日常包和设置备份](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/recovery/backup-20261126-234737-883/) · [正式核对](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/final.json) · [两机输入](C:/rightpad-artifacts/test-results/20261126-left-ring-navigation-daily-r3/input-smoke.json) |

##### 2026-11-24 整机重启快照（历史）

- **登录自启已验证**　Windows `Kernel-General` 事件 12（RecordId **48832**）记录 **22:28:20 +08:00** 启动。**22:28:58**，`explorer.exe` 在 Session 1 启动正式路径下的 Receiver（PID **18976**），命令行与该用户的 HKCU 登录自启项一致。该 PID 首个保留快照显示 **C-Z1 4 ms／250 Hz**，**22:29:01** 已记录 `Running / Connected`，鼠标输出失败 **0**。本次开机另有一条 Virtual HID 的 `Kernel-PnP` 219 警告（22:28:23，RecordId **48861**，`0xC0000365`），约 35 秒后 Receiver 正常启动。事件与连接快照可确认本次启动成功，具体是否走过启动重试分支以该 PID 的取证日志为准。
- **23:34 只读复核**　正式 PID **18976** 持有 UDP **50000／50001**，EXE、托管 DLL 和 Virtual HID DLL 的 SHA-256 与下方 r3 部署快照逐项一致。Receiver 日志为 `Running / Connected`、**C-Z1 2 ms／500 Hz**、Tau **20 ms**、鼠标输出失败 **0**。当前正式 `settings.json` **1,740 字节**，SHA-256 `FE434737208D5D5477007BF81684B07E97F2AE7ADC28693550ABD04DF784403A`。逐字段对比部署前设置备份，只有 `cz1.tauMs` 从 **30** 改为 **20**。设置文件保存的是 Tau，档位仍按进程内选择生效。日志在 `%LOCALAPPDATA%\rightpad\diagnostics\flight-recorder.log` 及其轮转文件 `flight-recorder.previous.log`。

##### 2026-11-24 正式 .NET 8 切档版部署快照

**21:45 验收与收尾完成。** 已基于 2026-11-08 仓库正式 `.NET 8` 基线（含 11 月 6 日 UDP 接收等待修复与 11 月 8 日 Virtual HID 启动重试，不带入 `.NET 10` 或安装器工作树改动）仅叠入 C-Z1 250／500 Hz 手动切换与 H1／Diagnostics 同步，完成隔离 `.NET 8` Release 构建（0 警告／0 错误）、PE／SxS 清单离线启动校验、16 例历史离线对照（原版 250 Hz 16/16 与第二轮 500 Hz 16/16 逐行一致）及完整 Windows fake／回环回归 **843/843**。[最终候选清单](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/candidate.json) · [完整回归](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/windows-tests.log) · [历史对照](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/evidence/historical-parity.log)

| 项目 | **2026-11-24 21:45:01 +08:00** 核对结果 |
|---|---|
| 正式 EXE 路径 | `C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe`（裸路径启动，无 `--dev-*` 参数） |
| 当前进程 | PID **18144**，21:44:55 +08:00 重开创建，Session 3／Medium（`S-1-16-8192`）／`Default` 桌面 |
| Receiver DLL SHA-256 | `CDF01B0F4168E3221CC01E0CE6AE1A88F83C42C16BD7A00CF4B4F59DA1E27CE2` |
| Receiver EXE SHA-256 | `73C607B4CC828FD0B375F26447DADCA80B8946F280AF46426BE5ADD641AC63E3` |
| 原生 Virtual HID DLL | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721`（沿用原件） |
| UDP 与连接 | `0.0.0.0:50000`、`0.0.0.0:50001` 归属 PID **18144**；`Running / Connected`（`senderRunId = 43AC23834FBAD131`）；`libvirtualhid` 与 Xbox 360 手柄正常，鼠标输出失败 **0**，`LastError=null` |
| 切档与默认行为 | 默认启动 **`C-Z1 · Reconstruction 12 ms · ... · 4 ms / 250 Hz nominal`**；在 **Motion → C-Z1 模式参数**点 **250 Hz**／**500 Hz** 即提出请求无需 Save，忙时等待接触／待播释放／滑行结束，仅当前进程有效不写 `settings.json`；重开恢复 **250 Hz**（已由 PID 2152 切至 `2 ms / 500 Hz nominal` 后重开为 PID 18144 实测验证） |
| 正式 settings.json | 1,740 字节，SHA-256 `E2482CC2134C87D6D0AE4F7711DD3CB747ADE5FB6A8CDBFA736CD663D0ACCB90`（全程零改写，保留灵敏度 10/10、Tau 30 ms、Amax 160000 及全部按键设置） |
| Windows 登录自启项 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\rightpad Receiver` = `"C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows\Rightpad.Receiver.exe"`（部署时核对，22:28 整机重启后实测见上方） |
| 防火墙与试用清理 | 保留正式永久规则 `rightpad UDP 50000` 与 `Rightpad-Discovery-UDP50001-Private-Phone-20261010`；`r4` 临时规则 `Rightpad-Cz1Cadence-Trial-20261124-r1-Discovery` 已清理（`remaining=false`），旧辅助进程已退出，临时任务 `Rightpad-Cz1Cadence-Trial-20261124-r1` 与 `Rightpad-FormalNet8-Deploy-20261124-r2` 均已注销（剩余临时任务 0） |
| 回滚包与 r4 归档 | 正式回滚包（8 个 2026-11-08 原正式 `.NET 8` 文件，DLL `478653F2…` 及 `settings-original.json`）：[backup-formal-net8](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/backup-formal-net8)；`r4` `.NET 10` 候选与试用记录归档于 `C:\rightpad-artifacts\test-results\20261124-cz1-cadence-toggle-r4` 及 `20261124-cz1-cadence-toggle-trial-r1`，不再作为日常入口 |

**本轮部署留痕（含首轮真实回退）**　首轮正式部署（`20261124-formal-net8-cz1-cadence-r2`）因 PowerShell `>` 重定向使 `app.manifest` 写成 UTF-16 LE，触发 Windows 并行配置错误；独立部署 Guard（PID 32224）在 1 秒内自动回退恢复了 2026-11-08 原正式 `.NET 8` 包（PID 22096，`478653F2…`）并确认小米 14 重连，同时旧 `r4` 临时 UDP 50001 规则自动清除。随后改用原始字节提取纯 UTF-8 `app.manifest` 重建 `r3` 并加做部署前 PE／SxS 冒烟验证，由独立部署 Guard `r2`（PID 22540）完成受保护替换（PID 2152）。用户亲自用小米 14 验收通过（含 250／500 Hz 切换、Diagnostics 显示、移动、单击、双击拖动与抬手释放），随后执行重开默认 250 Hz 核对（新 PID 18144）并放行清理。[首轮自动回退记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r2/recovery/rolled-back.json) · [r3 部署记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/deployed.json) · [重开验证记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/restarted.json) · [放行记录](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/released.json)

##### 2026-11-24 仓库原版（2026-11-08 基线）恢复快照

下表保留画图和游戏 A/B 收尾后、部署本轮切档版之前的原 `.NET 8` 基线记录（完整 8 文件回滚包见上方 `backup-formal-net8`）。

| 项目 | 2026-11-24 核对结果 |
|---|---|
| Receiver | PID **29664**，13:06:01 +08:00 创建，路径见第 5 节。Receiver DLL SHA-256 `478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C` |
| 手机与连接 | 小米 14 原版 `com.rightpad.capture`。触点采集结束复核为 **Connected**，同一 Receiver 和 sender。临时原始触点记录已结束。[采集收尾](C:/Users/zhq/.codex/visualizations/2026/11/18/01a1edf9-4f7f-7ed0-91db-5d07370f20df/20261124-c250-touch-alignment-r1/postcheck.json) |
| 已保存的触控 | **C-Z1 250 Hz／C12**，灵敏度 **10／10**，Tau **30 ms**，Damping **1**，Amax **160000**，Vmax **15000**，GlideDeceleration **120000**，PositionThreshold **0.5**，VelocityThreshold **2** |
| settings.json | SHA-256 `E2482CC2134C87D6D0AE4F7711DD3CB747ADE5FB6A8CDBFA736CD663D0ACCB90`。与触点采集前一致 |

##### 2026-11-18 安装版与本机升级（历史）

用户手动完成了 0.1.0.1 的本机安装和联机，随后从已安装的 0.1.0.1 直接覆盖到 **0.1.0.2**。22:19:29 核对到手机重新 `Connected`，已有实际接收和 Virtual HID 鼠标、Xbox 360 手柄成功输出。升级前后 `settings.json` 的 SHA-256 一致。开始菜单指向安装后的 EXE，程序实际加载同目录的 CoreCLR、hostfxr 和 WPF，关键文件与 0.1.0.2 候选包匹配。

| 项目 | **2026-11-18 22:27:18 +08:00** 只读快照 |
|---|---|
| Receiver | **0.1.0.2**，PID **12060**，创建于 **22:17:28.933 +08:00**，Session 1。EXE 为 `C:\Program Files\rightpad Receiver\app\Rightpad.Receiver.exe` |
| UDP 与连接 | `0.0.0.0:50000` 和 `0.0.0.0:50001` 均归属 PID 12060。Runtime RunId **1**，`Running / Connected`，心跳 **1,136**，连接超时、鼠标输出失败及手柄输出失败均为 **0**，`LastError=null` |
| 防火墙 | 安装器拥有的本地规则仍为 `50000` 和 `50001` 两条，均绑定安装后的 EXE，UDP 入站、`Private`、`LocalSubnet`。仓库旧版已有的规则仍在。已核对本地规则配置，具体哪条活动规则放行本次连接尚未确认 |
| Receiver DLL SHA-256 | `3B601552497F81CB6B8E3A4BB02FDDE811D2C8A41D2195E6841D5BB0CE5A8469` |
| Receiver EXE SHA-256 | `8751C8EFB71ABF56D5355AD779C47FF8647DE838AB7E0323E9A7582368E15A22` |
| 原生 Virtual HID DLL SHA-256 | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721` |
| settings.json | **1,740 字节**，SHA-256 `752047FB654FB6A0435194A1549D67A705AA18FB274C4EC04E9748E56F5FA7E2`。运行 **M-R1**，保存灵敏度 **10／10**。Mode 为**单键／鼠标左键／普通按钮**。Ring **70%**、顶部 **Esc**，手势仍保存 **Q／W／E、22.5／20 dp** |
| Android | 现有 APK 与安装版自然联机。本轮通过 Receiver 日志核对连接。最近一次独立核对 APK 和布局字节仍是 [10 月 30 日交付](MODE_REGION_FEEDBACK_DELIVERY_20261030.md) |

###### 安装包与验证证据

| 候选 | 安装包 SHA-256 与验收范围 |
|---|---|
| **0.1.0.2** · .NET 10 Desktop 10.0.15 | `BF2C523E070649B8CB68C09547DE90D746F667227CBEA4CF5C2AF6C5BD5EBF0C`。独立 Release 和匹配载荷的自包含回归各 **829/829**，解包 **484** 个文件核对通过，独立重建 EXE 哈希一致。覆盖与恢复的文件夹具和防火墙内存替身 **26/26**。本机实际覆盖和联机已通过。[Setup](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/candidate/Installer/rightpad-Receiver-0.1.0.2-win-x64-Setup.exe) · [验证报告与清单入口](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/evidence/VERIFICATION.md) |
| **0.1.0.1** · .NET 8 Desktop 8.0.34 | `D7D26890EFB7A1C4ECAD0AD0D8416C6C29C0DE526C69BAB38FD3EB9B4E8B348F`。正常和自包含回归各 **829/829**，解包 **475** 个文件核对通过，本机安装、联机已通过。原包保留作升级起点和回退。两轮 Setup 均为未签名的本地试装包。[原始 Setup](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/candidate/Installer/rightpad-Receiver-0.1.0.1-win-x64-Setup.exe) · [验证报告](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/evidence/VERIFICATION.md) |

**实测边界**　0.1.0.2 在防火墙配置失败时尝试恢复旧应用目录，夹具已验证旧文件逐字节恢复，恢复载荷的启动专项 **21/21**。真实故障回退、干净 Windows 11 x64 首装、安装版卸载与自启清理、换网重连仍待各自实测。升级和回退前从托盘选择 **Exit** 释放两端口，再运行目标版本 Setup。也可使用仓库原正式包回退。流程与恢复入口见 [Windows 安装说明](WINDOWS_INSTALLER.md)。

现场以实际进程、端口和同 PID 的 `%LOCALAPPDATA%\rightpad\diagnostics\flight-recorder.log` 快照为准。11 月 18 日核对时，`C:\rightpad-artifacts\receiver-runtime\current.json` 指向当日 21:37 曾由独立启动器打开的仓库旧版。当天安装版通过开始菜单另行启动。[仓库旧版该次运行日志](C:/rightpad-artifacts/receiver-runtime/20261118-213702-811-13412/receiver.log)

##### 2026-11-12 仓库原正式包的历史快照

以下保留 **2026-11-12 17:22:38 +08:00** 的只读核对，用于辨认仓库原正式包及开机重试证据。

| 项目 | 本次核对值 |
|---|---|
| Receiver | PID **19876**，创建于 **2026-11-12 11:26:03.434 +08:00**，Session 1，正式 EXE 路径见第 5 节 |
| 启动来源证据 | 父进程 `explorer.exe` PID 9916。进程命令行和 HKCU `rightpad Receiver` 均指向同一正式 EXE，进程没有 `--dev-log-dir` 参数 |
| UDP 监听 | `0.0.0.0:50000` 和 `0.0.0.0:50001` 均归属 PID 19876 |
| 运行状态 | RunId **1**，`Running / Connected`，`LastError=null`，Sender `BD30AE3D0ECF15C5` |
| 累计计数 | 心跳 **36,166**，连接超时 **1**，鼠标和手柄输出失败 **0**。快照时连接健康，超时原因未调查 |
| Receiver DLL SHA-256 | `478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C` |
| Receiver EXE SHA-256 | `401302F79ABF875211ACDEF2E33CA7A9EE8E3F7986E6D8E9CD6AAAAD61671514` |
| 原生 VirtualHid DLL SHA-256 | `21A5556AF12F0FBF17085E23E59A4F97EBCBA883D6FFD8E5851EF5DD88E0F721` |
| settings.json | **1,740 字节**，SHA-256 `3ECD4D634A7F9C4E642DDBF3505315B47C133BF7BD937C2B2DC09955D8FCEA87`，与 11 月 8 日部署审计一致 |
| 已保存的触控与 Mode | **M-R1**，灵敏度 **12／12**。Mode 为**单键／鼠标左键／切换按住**。Ring 保存 **70%**，顶部为 **Esc**。手势保存 **Q／W／E、22.5／20 dp**，当前启用的是单键用途 |
| Android 包与布局 | 最近的交付校验记录为 10 月 30 日，APK SHA-256 `EEC4D19C1B7ED24BCAAFBA36A7EAD52C5EA24E6508E5EDFA9CEEB935DFD33A2C`，布局 713 字节、SHA-256 `C82C99AF3586141919D09757176FBC56BE93EBCE0BABADCFBB0329C03A65933C`。本次只读核对使用 Receiver 心跳，未重新读取手机 APK 或布局 |

本次按候选清单核对了 8 个正式文件的长度及 SHA-256，全部匹配 11 月 8 日启动重试候选。[候选清单](C:/rightpad-artifacts/test-results/20261108-vhid-startup-retry-r2/evidence/candidate.json) · [部署审计](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r2/evidence/final-audit.json) · [Android 交付证据](MODE_REGION_FEEDBACK_DELIVERY_20261030.md)

**开机验证边界**　Windows System 日志记录 11 月 12 日 **11:25:24** 系统启动（Kernel-General 12，RecordId 45244），**11:25:29** 对 `ROOT\LIBVIRTUALHID\0000` 报 WUDFRd 加载失败（Kernel-PnP 219，RecordId 45281，状态 `0xC0000365`）。约 34 秒后当时的正式 Receiver 启动，同一进程的 RunId 1 在复核时已连接。Flight Recorder 的启动时段已经滚动，无法确认这次是首尝试成功还是实际进入了 `mouse_startup_retry`，也无法从此快照得出首次连接时间。真人操作与复现后重试分支的验证按后续证据记录。

11 月 12 日复核时，独立启动器的 `current.json` 指向 11 月 8 日运行的 PID 9408，对应 [11 月 8 日启动器运行日志](C:/rightpad-artifacts/receiver-runtime/20261108-230914-902-24180/receiver.log)。

##### 8.1 近期正式交付记录

| 日期 | 内容与已验证范围 |
|---|---|
| 2026-11-24 | 正式 `.NET 8` Receiver 合入 C-Z1 250／500 Hz 手动切换（250 Hz 沿用原版 4 ms 立即吸附，500 Hz 沿用第二轮 2 ms + 4 ms 目标静止吸附；仅当前进程有效、重开默认 250 Hz、不写 `settings.json`；同步 Diagnostics 与 H1 跨切换分段）。基于 11 月 8 日 `.NET 8` 正式基线隔离构建（0 警告／0 错误），PE／SxS 冒烟通过，16 例历史离线对照 250/500 Hz 均 16/16 一致，完整 `.NET 8` fake／回环回归 **843/843**。首轮 `r2` 因清单编码触发独立 Guard 真实自动回退；修正 UTF-8 清单后 `r3` 经独立 Guard 正式部署、用户真机验收通过，并实测重开恢复 250 Hz（PID 18144，DLL `CDF01B0F…`）；旧 `r4` 试用任务与临时规则全部清理。回滚包位于 [backup-formal-net8](C:/rightpad-artifacts/test-results/20261124-formal-net8-cz1-cadence-r3/recovery/backup-formal-net8)。 |
| 2026-11-08 | Virtual HID 鼠标启动重试。仅匹配驱动节点缺失的特定创建错误，等待间隔 2 秒、截止 120 秒。启动专项 21/21，完整 Windows fake／回环 829/829，正式部署后独立 guard 放行。恢复包位于 `20261108-vhid-startup-deploy-r2\recovery\backup-20261108-230824-571`。[交付报告](VHID_STARTUP_RECOVERY_20261108.md) · [恢复包](C:/rightpad-artifacts/test-results/20261108-vhid-startup-deploy-r2/recovery/backup-20261108-230824-571) |
| 2026-11-06 | UDP 接收等待修复。此前自动熄屏后记录 `SocketException 995 / OperationAborted`，发生于 `touch_receive`，当时 Run 取消令牌未触发。现在本地计时到点只结束等待，保留同一个未完成 UDP 接收。真正非预期的接收失败仍进入故障路径。完整回归 819/819，正式 DLL `73C97D0D…` 后被 11 月 8 日版替换。用户随后确认可用手机触控板恢复亮屏。[部署记录](C:/rightpad-artifacts/test-results/20261106-udp-receive-deadline-deploy-r1/evidence/cleanup.json) · [回归记录](C:/rightpad-artifacts/test-results/20261106-udp-receive-deadline-deploy-r1/evidence/regression-identity.json) |
| 2026-11-05 | 透明中心六向 Ring 和 50%～100% 菜单大小。菜单大小首轮切换未获放行并实际恢复旧版，重新部署于 18:40:41 经独立 guard 放行，候选完整回归 817/817。该轮 DLL 为 `028EF2B2…`。[Ring 契约](MODE_SHORTCUT_MENU.md) · [重部署记录](C:/rightpad-artifacts/test-results/20261105-mode-ring-size-redeploy-r1/evidence/cleanup.json) |
| 2026-11-03 | 最小 I/O 异常取证已部署，记录 Socket 错误码、取消状态及异常树。该轮结论为取证功能交付，之后的故障处理见 11 月 6 日记录。[交付报告](IO_ABORT_DIAGNOSTICS_DELIVERY_20261103.md) |
| 2026-10-29～30 | Mode 固定三区域及每个 MOVE 的档位切换反馈已交付。[固定区域交付](MODE_FIXED_REGIONS_DELIVERY_20261029.md) · [反馈修正交付](MODE_REGION_FEEDBACK_DELIVERY_20261030.md) |
| 2026-10-23 | 普通 Touch 取消、反馈监听恢复、heartbeat 发送故障下的 Touch 处理，以及后续的 Mode 单键鼠标绑定已交付。P2 的 PID 10808／DLL `ADF44E…` 及当时的 APK、设置和布局哈希是该轮历史值。[可靠性交付](INPUT_RELIABILITY_DELIVERY_20261023.md) · [鼠标键交付](MODE_MOUSE_BUTTONS_DELIVERY_20261023.md) |

恢复目录中的旧 APK 和旧 Windows 包按各自备份时点使用。脚本依赖本机用户、路径、会话或设备地址，恢复前核对对应交付计划。[10 月 23 日证据索引](C:/rightpad-artifacts/test-results/20261023-input-reliability-r1/EVIDENCE_INDEX.md) · [10 月 23 日鼠标键部署后复核](C:/rightpad-artifacts/test-results/20261023-mode-mouse-buttons/evidence/post-deploy-verification.json)

##### 历史记录 8.2 Git 与项目备份

12 月 4 日晚的日常 MOVE 对应源码提交 `5f347c8`。提交包含 Windows 系统光标选向、三款可切换的 2.5× 箭头，以及去掉圆形光晕后的绘制与回归测试。日常接收器 DLL 的 SHA-256 为 `6ED5767ECE1958C74032CF395442E7BD0D539039BF8723C52699AF96B69270A0`。现场选用 17 号「极光双弧舵」，右手小米移动和单击已实测。升级前版本及当时的个人设置保存在本机恢复包中。[源码提交](https://github.com/zhqxbmgit/rightpad/commit/5f347c899209b783604b88851e0010a47522de8b) · [正式版验收](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/final.json) · [本轮恢复包](C:/rightpad-artifacts/test-results/20261204-move-no-halo-daily-r1/recovery/backup-20261204-191842-041/)

12 月 3 日晚的日常版源码对应 `main` 上的 `b2257dc`。该提交包含驾驶、通用攀爬切换、左手「烟晶透镜」菜单及橙色灯带资源，也包含对应的 Android 和 Windows 测试。第 8 节晚间记录链接了正式验收证据，以及用于回退到升级前版本的恢复包。[日常版源码提交](https://github.com/zhqxbmgit/rightpad/commit/b2257dc2f009ccca3aecd4af7c1ce75e5bbb59b1)

最近确认的整项目备份为 `rightpad-20261130-232840.zip`，覆盖到 11 月 30 日的 `baeca78`。电脑副本在 `C:\RightpadBackups`；三星、小米的副本当时均在「内部存储 → Download → Rightpad备份」完成校验。12 月 3 日重新计算的电脑 ZIP 哈希与配套校验文件一致。12 月的驾驶和攀爬更新晚于这份 ZIP。[电脑备份](C:/RightpadBackups/rightpad-20261130-232840.zip) · [SHA-256](C:/RightpadBackups/rightpad-20261130-232840.zip.sha256)

11 月 30 日的源码快照对应带青轴音效的日常构建 `20261129-fn-switch-sound-r2`。在 11 月 29 日的 FN 基础提交 `dcc3b1b` 上，这一版加入了切层播放代码、高低两段 WAV、素材许可及回归测试。日常接收器、手机 APK 和个人设置的恢复入口见[当前日常版与剩余验收](#当前日常版与剩余验收)。

11 月 29 日的源码交付对应 Windows 日常构建 `20261129-right-fn-layer-r3`。两部手机沿用 19:04 部署的 `20261129-remove-right-x-r1` APK。源码提交包含 Windows、Android、测试、界面资源、安装器脚本和文档。运行包与个人设置保存在本机恢复目录。[双机日常版验收](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/final.json) · [升级前备份](C:/rightpad-artifacts/test-results/20261129-right-fn-layer-daily-r4/recovery/)

11 月 28 日整理时，本机 `main` 与远端跟踪引用 `origin/main` 均指向 `47f779e33444793a69f35e48a936056c34a4c457`。此提交包含「引力船坞」和双手输入改造。其后日常版使用的意外退出恢复、托盘退出确认、三星当前按键提示、停止确认、按需读取电量、总览电池图标、双光环主图和双手机连接灯仍有本地未提交改动。复现本轮验收的运行组合可使用第 8 节列出的 Windows 构建与双机 APK。[已推送提交](https://github.com/zhqxbmgit/rightpad/commit/47f779e33444793a69f35e48a936056c34a4c457) · [日常构建与恢复资料](#2026-11-28-总览双手机连接灯)

11 月 26 日先后推送了统一双机和左手基础功能的 `60e0d8a`，以及左手环形菜单切换的 `79032b4`。后者对应当时的日常构建 `20261126-left-ring-navigation-r1`。[11 月 26 日提交](https://github.com/zhqxbmgit/rightpad/commit/79032b40367c879eb9fc9868f3a2b6d4eb9c0e27)

11 月 25 日源码交付的起点为 `7a894f2de7a04166dee175f64392aef87182695f`，该 11 月 5 日提交包含 Ring 大小和 I/O 取证。本次源码快照涵盖其后的 UDP 接收等待修复、Virtual HID 启动重试、Windows 安装器、.NET 10 迁移、C-Z1 250／500 Hz 手动切换及配套测试和文档。旧安装器的实际构建输入分别见 [0.1.0.1 源码快照](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc1-r3/evidence/build-source.zip) 和 [0.1.0.2 源码快照](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2-r3/evidence/build-source.zip)。恢复具体版本时核对对应源码快照、安装包和本机设置。

.NET 10 SDK 首次运行曾自动创建未受信任的 localhost 开发证书。开发轮次已撤回新增的证书条目，未处理私钥。打包入口在构建期间设置 `DOTNET_GENERATE_ASPNET_CERTIFICATE=false`，结束后恢复原环境值。[证书取证和收尾](C:/rightpad-artifacts/test-results/20261118-windows-installer-rc2/evidence/development-certificate-restoration.json)

11 月 5 日的两份历史备份最后一次确认可读取是在 11 月 18 日。11 月 28 日核对时，原目录 `C:\Users\zhq\AppData\Local\Temp\rightpad-project-backups` 仍在，以下两个文件均未在原位置找到。当前日常版的恢复文件见第 8 节。[11 月 28 日恢复资料](#2026-11-28-总览双手机连接灯)

| 备份 | 实际内容 |
|---|---|
| `rightpad-project-2026-11-05-191109.zip` | 基准为 `499b0f9`，包含基准之后当时的工作树项目文件，包括 Ring 大小和 I/O 取证。427 个项目文件，另有 `BACKUP-HANDOFF.md` 和 SHA-256 清单。范围为源码、测试、工具和交接文档。 |
| `rightpad-history-2026-11-05-192442.bundle` | `refs/heads/main` 与 `HEAD` 均指向 `7a894f2`，备份范围为该提交可达的 Git 历史。同期未提交的项目文件收在上面的 ZIP 中。 |

两份备份的截止时间均为 11 月 5 日，早于后续两次 Receiver 修复、Windows 安装器和 .NET 10 迁移。ZIP 的备份范围还排除了外部运行包、个人设置、手机私有数据、签名密钥和开发环境。移动硬盘或云盘副本情况未知。

#### 9. Android 详细录制问题：已修复默认开启，未证明改善手感

2026-10-22 已交付 Android 诊断录制改造，10 月 23 日可靠性 APK 继续保留该行为。

- 普通启动不创建 CSV、诊断队列或诊断 worker，不输出逐样本及逐包成功详细日志，也不先构造这些字符串。
- 生命周期、连接、错误和低频日志仍存在；不能说整个项目不记录日志。
- 开发者通过一次性 intent 参数 `rightpad.diagnostic.touch=true` 显式开启。
- 每次最多 60 秒或 10,000 条诊断尝试，样本和发送成功诊断共同计数；256 项有界队列。
- 真实 Touch 先按原路径提交；诊断文件和详细日志由独立 worker 处理，满时仅丢诊断。
- 暂停、目标变化或关闭终止本次诊断，Resume/Activity 重建不自动续录。
- 旧 82 个 CSV 及手机私有资料保留，没有因此获得清理授权。
- 没有端到端延迟/CPU 前后基准；用户当时反馈 **“感觉不到”**，不能写成用户已感到明显改善或卡顿根因已修复。

Windows 的 receiver.log、FlightRecorder、手动 Hitch 导出与 Android 详细触摸 CSV 是不同机制。用户问“什么时候录制”时应分别说明。

证据：[Android 诊断交付](C:/rightpad/docs/ANDROID_TOUCH_DIAGNOSTICS_DELIVERY_20261022.md)。旧任务证据仍在 `C:\rightpad\windows\test-results\android-touch-diagnostics-20261022`，属于保留恢复资料。

#### 10. 开发产物外置与历史归档：已经完成，不重新清理

##### 10.1 未来产物的默认位置

2026-10-22 已接入统一根目录。源码仍在 `C:\rightpad`：

| 类别 | `C:\rightpad-artifacts` 下的默认位置 |
|---|---|
| Windows 构建 | `builds\windows\<任务或local>\<项目>\bin\<配置>\…` |
| .NET 中间文件 | `builds\windows\<任务或local>\<项目>\obj\…` |
| 原生构建 | `builds\native\<任务或local>\<配置>\bin`、`obj` |
| Android 构建 | `builds\android\<任务或local>\app\build` |
| Android 项目缓存 | `builds\android\gradle-cache` |
| Android JVM 测试 | `builds\android\<任务或local>\jvm-tests` |
| 每轮证据/候选/恢复 | `test-results\<任务>\evidence`、`candidate`、`recovery` |
| 独立启动器实例日志 | `receiver-runtime\<时间-PID>`，登录启动的裸 EXE 日志核对见第 8 节 |
| 新手工导出约定 | `exports` 或本轮 evidence |

当前 .NET 实际出现 `obj\Release\Release\net8.0-windows`；这是已核实的冗余路径/文档准确性问题，没有证据显示它影响正常运行。本轮没有授权修它。

正式运行目录、设置和旧资料不因默认外置自动移动。构建生成候选不等于部署；Start 启动正式目录也是既定流程，不是应当偷偷自动部署的缺陷。

HitchTraceExport 的手动导出从 EXE 向上查找项目路径，在源码树内使用 `C:\rightpad\windows\test-results\hitch`，找不到项目时回落到 `%LOCALAPPDATA%\rightpad\diagnostics\hitch`。测试夹具的临时目录与产品导出路径分开。

文档：[开发产物流程](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS.md)、[外置交付](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS_DELIVERY_20261022.md)。

##### 10.2 异常 JSON 已处理

原问题是 PowerShell Get-Content 附加的 PSDrive/Provider 等元数据被递归序列化，产生数百 MiB 的 JSON。

本会话已按授权处理六份异常 JSON：约 917.5 MiB 精简为约 23.3 KiB；原始字节以 gzip 保存约 56 MiB，并保留哈希、说明和映射。对应 phone-verify.ps1 改用纯文本行读取及体积保护，离线检查通过。

这不是删除原始证据，后续没有重复压缩/解压/去重。维护资料随完整 `mode-ring-only-20261020` 历史任务归档，位置为：

`C:\rightpad-artifacts\archive\rightpad-history\windows\test-results\mode-ring-only-20261020\json-maintenance-20261022`

未来证据只序列化显式字符串、数值、布尔、数组和路径，生成后检查大小与解析性；不要把进程、文件、Provider 等扩展对象直接深度序列化。

##### 10.3 五批历史归档

每批均先建立源基线，复制到归档并验证，再同卷移动原件到 holds；旧路径实际移出。归档和 holds 各保留一套，不建立链接，不删除原件或失败证据。

| 批次 | 完成范围 | 文件数 | 逻辑字节 |
|---|---|---:|---:|
| `20261022-232846-history-archive-batch1` | 5 项，含两份源码导出等 | 77 | 12,836,179 |
| `20261022-235043-history-archive-batch2` | 6 项旧构建目录 | 324 | 81,970,403 |
| `20261023-001243-history-archive-batch3` | 28 个旧 Receiver run；1 个关联依赖项当时保留 | 104 | 111,831,622 |
| `20261023-003207-history-archive-batch4` | 6 个历史任务/预览目录 | 724 | 88,627,492 |
| `20261023-122435-history-archive-batch5-consolidated` | 21 个完整历史任务与关联旧 run，共 22 根 | 5,292 | 653,583,811 |

归档根：`C:\rightpad-artifacts\archive\rightpad-history`。  
原件 holds：`C:\rightpad-artifacts\migration-holds\<批次>`。  
两者均保留原项目相对层级。

第五批结束时，项目逻辑体积从 751.41 MiB 降至 **128.11 MiB**，减少约 82.95%。这是历史时点，不是最新可靠性部署后的实时体积；后来有新源码及正式旧版 hold。不能用这个数宣称当前目录一定仍为 128.11 MiB。

**同一 C 盘保留 archive 和 holds 两套资料，没有释放 C 盘总空间。** 用户原目标是项目目录整理，不能偷偷将其扩展为删除 holds 或全盘去重。

第五批仍原位保护 Hitch、旧运行记录、当前软件绘制版本恢复资料、Android 诊断恢复资料、固定原生依赖、measurements 等。Receiver 后来换成新实例，不自动解除这些文件的保留要求。

历史报告、脚本和 JSON 内的旧绝对路径保持原字节；追溯使用索引映射，不保证旧路径可直接重放。尤其恢复脚本可能存在包外依赖，不能只搬一个 recovery 子目录。

- [统一归档索引，包含前四批入口](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/archive-index.md)
- [第五批完整报告](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/README.md)
- [初始迁移调查](C:/rightpad-artifacts/test-results/20261022-history-migration-survey/README.md)

#### 11. AI 审计的筛选结果与尚未授权事项

用户陆续提供过多份 AI 审计。不能把“多人都这么说”当作正确证据；需要对照当前源码、固定依赖及当前契约。

##### 11.1 已修复，不要重复开发

- 普通取消缺少 Windows 收尾。
- 同身份反馈监听故障不恢复。
- 心跳失败主动吞掉已出队 Touch。

这些修复已在第 7 节所列的 10 月 23 日交付中完成。

##### 11.2 10 月审计留下的候选事项

下表保留当时的审计判断。后续如收到具体任务，先对照当前实现、交付记录和新证据。

| 候选 | 已知边界 |
|---|---|
| Mode 手柄暂未就绪被当作输出失败锁存 | 在恢复窗口操作手柄绑定可能阻断后续 Mode；应区分未尝试输出的暂不可用与结果不明的真实输出失败，不能全局清掉安全锁存 |
| 首次 Mode 键盘设备同步创建 | 在输入接收/Mode 锁路径内，有服务异常时阻塞风险；实际 5 秒/10 秒停顿未测，不是已确认正常卡顿根因 |
| Stop Receiver 界面 | 11 月 28 日已加入默认「继续运行」的停止确认。确认停止会切断 rightpad 输入。受保护重启或维护语义按单独任务讨论。 |
| 启动器 CloseMainWindow 与托盘隐藏 | 不能保证走正常退出清理；不等于已证明驱动残留按键；本轮部署已如实处理残留终止 |
| 日志异常隔离 | 同步日志及错误处理再次写日志可能妨碍故障收尾；不等于必须进行整套异步日志重构或已证明卡顿根因 |
| 后台 Mode CANCEL 持续重发 | 旧路径存在后台收尾问题；不保证系统任何后台状态都精确 50 Hz；不是本轮专门整改项目 |
| 普通 DOWN 多余 gamepad 安全中性 | 调用路径存在；不能断言每次必定三个包抢在 DOWN 前，更不能全局省略真正安全释放 |
| Type8 入口超时/收包统计遗漏 | 统计与短暂租约边界问题存在，非无限绕过超时；用户此前选择暂不纳入 |
| 布局合并 UI 投递竞态 | 有丢唤醒窗口，后续包可能重新唤醒；非所有情况永久失效；本轮按范围未改 |
| 序列上限、构建路径、签名/打包、文档漂移 | 属于边界、迁移或维护事项，不能自动扩展为整改 |

首次手柄 Neutral 提交失败后安装不可用对象的代码事实存在，但现有启动自动重试只允许一个已识别的创建错误。不能把实际输出失败的 fail-stop 策略一概判为错误，更不能无分类自动重试、重放旧按键。

##### 11.3 不应照单实施的审计结论

- **“Runtime::create 驱动失败返回 nullptr，键盘必然 Native AV”不成立。** 固定版本工厂使用 make_unique，返回对象或抛异常，桥接有异常边界。可讨论防御检查，不能据此宣称已确认崩溃。
- **“clock() 与 now 是不同生产时钟域”不成立。** 都以 Stopwatch 为基准；成功按下后再取时钟可避免输出调用耗时吃掉最小脉冲，不应统一改成更早的 now。
- **“布局前设 State 就一定首帧箭头错位”证据不足。** 现有 OnRenderSizeChanged 会重算；中间数值不等于已显示错误帧。
- **“Hitch 写旧目录违反已承诺外置范围”不成立。** 它已明确保留。
- **“未跟踪源码证明全新 clone 必然引用缺失新文件而构建失败”推导过头。** Git HEAD 不包含所有工作树新引用。正确结论是最新工作尚未全部通过 Git 交付。
- **“Start 不直接启动新 candidate 是缺陷”不成立。** 构建和部署刻意分开。
- 无测量依据不能将 GetDpiForMonitor、GC 分配、锁竞争或日志写入直接定为当前游戏卡顿根因。

用户于 11 月 24 日要求暂停优化。只有用户提出具体下一项时再展开调查、提示词、候选实现或真人测试。

#### 12. 迁移讨论：换电脑、重装 Windows、换手机

Windows 已有自包含安装包和本机覆盖实测。11 月 28 日的日常接收器部署在第 5 节列出的正式 EXE 路径。三星和小米已安装同一份 APK，三星进入左手「泊位灯」，小米使用右手。换机时可从本次归档取得该 APK，新机首装和换网重连仍待实机验收。Windows 设置目前可手动备份，导入导出仍是讨论方案。[日常构建与双机 APK](#2026-11-28-总览双手机连接灯)

##### 12.1 换电脑/重装系统

- 用户提前安装兼容的 Virtual HID 驱动/Broker 并激活机器许可。安装器负责 Receiver 和随包 .NET Desktop 运行时，驱动与激活向导已从需求中移除。日常使用从开始菜单启动，源码仓库和 SDK 用于开发。
- 原有许可在新电脑或重装后能否沿用，以用户账户的激活名额和厂商规则为准。
- `%LOCALAPPDATA%\rightpad\settings.json` 在项目目录外。需要带走灵敏度、绑定和 Ring 设置时，单独备份该文件。覆盖安装保留原文件。Start with Windows 由当前账户的 Receiver 开关控制，对应 HKCU Run，新系统需要时重新打开。
- 安装器管理绑定到已安装 EXE 的 UDP `50000`／`50001` 入站规则，仅允许 `Private` 和 `LocalSubnet`。换网时，两端接入可互通的同一可信局域网，新 Windows 网络若为公用则由用户确认后设为专用，安装器规则可沿用。UDP `50002` 的反馈方向为 Windows 到 Android。
- 自动发现通常无需固定原电脑 IP。新旧 Receiver 同一局域网同时运行时可能选到其中一个，当前没有手动主机选择器。
- 开发脚本、local.properties 和本轮恢复脚本存在本机路径、用户、会话、设备地址假设，不能原样当跨机安装器。
- 继续开发还需恢复 SDK/JDK/编译工具及相关路径；只运行现成版不需要完整开发环境。

用户曾说明新电脑有其他操作方法。当前开发用电脑只靠右手 rightpad 控制，本机切换前按第 4 节准备独立恢复入口。[Windows 安装、覆盖与恢复](WINDOWS_INSTALLER.md)

##### 12.2 换手机

- 当前仅 Android 客户端，没有 iPhone 版本。
- 统一 App 的 `minSdk=31`、`targetSdk=36`。三星 SM-G9910 使用 Android 12。Android 12／12L／13 直接进入左手模式，Android 14 及以上可选左右手。用户决定保留 Android 12 支持，等以后换新手机后再结束。正式右手旧 APK 的最低版本仍为 Android 14。
- 用户明确不需要保存或迁移布局。换新手机可从默认布局开始，布局导入导出已从计划移除。现用手机的布局由现有 App 正常保存。Manifest 当前为 `allowBackup=false`。
- **Android 正式签名与发布 APK 继续暂缓。** 原版调试签名 APK 曾与 0.1.0.2 在本机联机，最新运行组合见第 8 节。用户目前继续使用小米 14，暂不考虑换手机和 iPhone 移植。
- 触摸采样、密度和振动硬件可能不同，相同参数不保证完全相同体感；不因此自动改 Motion 或加补偿。

##### 12.3 容易遗漏的源码与签名

- .NET 10 源码、安装器和先前修复纳入 11 月 25 日源码交付。重建历史安装包时，使用第 8.2 节对应版本的构建输入快照。本机日常包使用 .NET 10，正式路径及独立启动入口见第 5 节。
- 当前 APK 是 debug 构建，项目没有专门的 signingConfig。换开发电脑/重装后可能生成不同 debug 签名，不能直接覆盖安装到旧手机。
- 未来若另获授权发布或换开发电脑后要继续覆盖现装 APK，再核对实际签名和 keystore 的可恢复性。调试 keystore 通常在开发用户 `.android\debug.keystore`，实际位置仍需核对。签名密钥盘点和备份尚未执行。
- 当前普通用户版本仍为 `0.1 / versionCode 1`，不能只按版本号区分 APK，应使用哈希与签名。

完整迁移包仍是讨论方案。第 8 节记录了 Windows 安装版从 0.1.0.1 覆盖升级到 0.1.0.2 的本机实测，也列出了 11 月 28 日验收的接收器构建、双机 APK 和升级前备份。后续涉及设备、系统重装、签名或 Git 写入时按各轮授权处理。

相关外部核对入口：

- [Android APK 签名说明](https://developer.android.com/studio/publish/app-signing.html)
- [Android API 等级对应](https://developer.android.com/guide/topics/manifest/uses-sdk-element)
- [上游 Windows 驱动、平台及机器许可说明](https://github.com/LizardByte/libvirtualhid/blob/master/docs/windows-driver.md)

#### 13. 证据、测试、Git 与工具约定

- 源码分析、构建、回归、部署、实际加载版本、生产链路、真人游戏和真实回滚分别报告。
- 测试结果按候选版本引用。安装版 0.1.0.2 的 .NET 10 回归及本机升级见第 8 节。11 月 8 日旧正式版的 829/829 和 21/21，以及 10 月 23 日的 785/785，分别属于各自交付。
- 不因用户问状态或文档整理重新全量构建、测试和部署。
- 故障回归优先 fake、替换接口、回环和独立端口，避免真实输入。
- 失败尝试与修正后重测都保留，不能只报成功摘要。
- 用户观察过构建/测试负载期间输入更容易卡，不等于正常游戏卡顿根因已经确认；避免无意义并行重负载，不擅自改进程优先级。
- PowerShell 5.1 与 7 的脚本、JSON 日期、编码及 stderr 行为有差别；按实际独立环境核对。
- 进程、端口、CIM 或计划任务只读查询若受限，先找安全替代并说明限制，不因补证据提权或改 ACL。
- 每轮 Git commit/push 单独授权；不要 reset、checkout 回退、改历史或 git clean，不为了“干净工作树”清掉真实工作。
- 不自动压缩、去重、迁移、删除归档、holds、失败记录、源码导出或恢复包。
- 没有新授权，不修改 DeepSeek Harness、电脑操作插件或 C:\leftpad。

#### 14. 新会话的推荐阅读顺序

1. 完整读本文件，重点看顶部的当前接手状态、第 2.4 节的统一方案、第 3.3 节的倒计时方法和第 8 节的正式版本及备份。
2. 根据用户当轮要求，依次读当前 AGENTS、架构、相关产品契约与交付记录。
3. 涉及旧证据时查历史交付和归档索引，按路径映射定位资料。

核心资料：

| 文件 | 用途 |
|---|---|
| [原用户约定](C:/rightpad/docs/USER_PREFERENCES_AND_WORKFLOW.md) | 长期条件与完整历史；个别状态滞后，结合本文件更新 |
| [AGENTS](C:/rightpad/AGENTS.md) | 当前工程约束；顶部覆盖说明优先于被替代旧段 |
| [架构](C:/rightpad/docs/ARCHITECTURE.md) | 模块职责及历史演进 |
| [接收器界面](RECEIVER_UI.md) | 引力船坞六个页面、两部手机的独立连接灯、按需查看电量、托盘与诊断确认 |
| [局域网发现](DISCOVERY_PROTOCOL.md) | 两机发现电脑、左手显示当前按键、电量的按需请求和离线过期 |
| [Motion](C:/rightpad/docs/MOTION_ENGINE.md) | M-R1/C-Z1 与固定算法 |
| [Receiver 本地 M/C](C:/rightpad/docs/RECEIVER_TOUCH_MODE.md) | 模式选择权威 |
| [Ring 菜单](C:/rightpad/docs/MODE_SHORTCUT_MENU.md) | 当前菜单交互 |
| [固定三区域](C:/rightpad/docs/MODE_FIXED_REGIONS.md) | 手势档位、UP 动作与 MOVE 反馈 |
| [Mode 接触协议](C:/rightpad/docs/MODE_CONTACT_PROTOCOL.md) | 与普通 Touch 取消分开的 Mode 生命周期 |
| [普通 Touch 取消](C:/rightpad/docs/TOUCH_CANCELLATION_PROTOCOL.md) | 最新 type9/RPTC |
| [触觉反馈](C:/rightpad/docs/HAPTIC_FEEDBACK_PROTOCOL.md) | 普通点击确认与去重 |
| [右手屏幕键](C:/rightpad/docs/SCREEN_CONTROLS.md) | 当前 B、M 及历次控件行为 |
| [远程布局协议](C:/rightpad/docs/REMOTE_LAYOUT_PROTOCOL.md) | 草稿/试用/保留/恢复 |
| [软件绘制真人反馈](C:/rightpad/docs/MODE_MENU_CURSOR_SOFTWARE_FOLLOWUP_20261022.md) | 用户“明显改善”及证据边界 |
| [Virtual HID 启动重试交付](C:/rightpad/docs/VHID_STARTUP_RECOVERY_20261108.md) | 仓库原正式包的修复、部署和恢复证据 |
| [Windows 安装说明](C:/rightpad/docs/WINDOWS_INSTALLER.md) | 0.1.0.2 自包含构建、覆盖升级和失败恢复 |
| [2026-10-23 可靠性交付](C:/rightpad/docs/INPUT_RELIABILITY_DELIVERY_20261023.md) | 三项已交付修复的历史记录 |
| [Mode 鼠标键交付（已部署 P2）](C:/rightpad/docs/MODE_MOUSE_BUTTONS_DELIVERY_20261023.md) | 鼠标键契约、验证数字、候选/备份、保护与部署（§7B） |
| [开发产物流程](C:/rightpad/docs/DEVELOPMENT_ARTIFACTS.md) | 当前构建/测试/备份入口 |
| [归档统一索引](C:/rightpad-artifacts/test-results/20261023-122435-history-archive-batch5-consolidated/archive-index.md) | 五批迁移及新旧路径映射 |

#### 15. 可直接贴给新对话的开场文字

现行开场文字见首页。[新对话提示词](#新对话提示词)

#### 16. 后续维护约定

- 本文件是项目内固定的交接入口；后续在用户授权的文档维护或任务交付范围内更新，不必为每轮重新建立一个主入口文件。
- 更新整理日期；长期偏好、当前实现、历史记录、待验收和建议分开维护。
- 完成的新任务以实际交付、源码或证据为依据同步；未实施的建议不能升级成已完成事实或自动授权。
- 运行快照必须注明核对时间，及时替换当前版本与证据入口；历史 PID、哈希和测试数不充当下一轮默认值。
- 用户的真人反馈按具体版本和场景记录；不能拿自动化通过覆盖未验收项。
- 已完成任务从待办中移出，避免新对话重复开发；尚未授权的候选仍保留授权边界。
- 历史交付报告、失败证据和归档索引保留原意；本文件只汇总当前理解，不倒改历史成功与恢复证明。
- 项目工程规则以当前 AGENTS 和相关任务契约为准，用户最新明确要求优先；本交接文件不自行扩大实施范围。
- 原用户约定文档保留长期背景并链接到这里；当前工作区日期版是 2026-10-23 的快照，后续以项目内本文件为持续维护版本。

---

本页是持续维护的交接入口。长期用户约定保留在原文档，具体操作以用户当轮要求和当前现场证据为准。
