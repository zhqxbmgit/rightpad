# 右手屏幕控件与 FN

[文档目录](README.md) · [输入状态](INPUT_STATE_TRANSITIONS.md) · [控件配置协议](CONTROL_CONFIG_PROTOCOL.md)

## 当前操作

FN 切层由统一接收器处理。「左手 → 双击用途」将三星双击分配给环形菜单或 FN。面键和自定义键在第二次按下时切层。MOVE 在两次都未选出方向时，于第二次松手切层。FN 只改变右手 B 和 M 的手柄输出。

| 小米操作 | 普通层 | FN 层 |
|---|---|---|
| 按 M | 当前保存的 M 用途 | LB，按住保持，松手释放 |
| 点按／按住 B | B | RB |
| B 上滑／下滑 | Y／A | 十字键 ↑／↓ |
| 触控板（含原 X 区） | 移动、单击、双击按住拖动 | 同普通层 |

**[攀爬层候选](RECEIVER_UI.md#攀爬层)（2026-12-12，未部署）** 独占 B、M 和三星整屏。M 按下左移，上滑退出。B 的 B／Y／A 动作在 Windows 映射为左摇杆右／上／下。三星跳跃独立，按住期间换方向不会释放跳跃。手动进入和退出分别播放两声高音和两声低音，沿用下文两段青轴声及幅度，两次之间静音 35 ms。断连复位不播放退出音。

切层沿用两部手机现有协议。M 以此次按下时的层处理至抬手。B 以手机首次提交点按、长按或滑动动作时的层处理，后续长按转滑动仍沿用该层。普通层 M 的「切换按住」若已锁定，进入 FN 时释放。接收器保存双击用途，重新启动或任一手机断开后从普通层开始。

三星双击成功切层时，Windows 接收器向默认音频输出播放一次青轴声。进入 FN 用原调的 135 毫秒录音，手动退回普通层用同一录音降低七个半音的 170 毫秒版本。两段均按 30% 幅度播放。单击、重复包、开关环形菜单、保存设置和断连复位均静音。接收器在后台提交声音，音频设备出错时游戏输入继续工作。选定录音来自 TypeLouder 的 Cherry MX Blue 素材，原作者为 Hai Nguyen。两段 WAV 及 MIT 许可随接收器嵌入分发。[录音来源](https://typelouder.app/cherry-mx-blue-sound/) · [原许可](../windows/Rightpad.Receiver/Resources/FnLayerSound/LICENSE-source.txt)

2026-11-29 日常版的右手游戏输入只有 B、M 和普通触控板。B 点按输出 B，上滑 Y，下滑 A。B 和 M 按原稳定 ID 加载位置与尺寸。旧 `xbox.x.slide_lr` 区域并回触控板，从这里落指后划过 M 仍走普通鼠标移动。手机绘制、命中、本地编辑和电脑布局试用共用 B、M 两个定义。旧布局可直接打开。Xbox X 仍可用于左手、M 或环形菜单的手柄绑定。[日常版验收](NEW_CHAT_HANDOFF.md#2026-11-29-右手移除独立-x-键)

当前源码中，旧 X 的[左右滑动识别](../android/app/src/androidTest/java/com/rightpad/capture/SlideControlLRGesture.java)、[定义](../android/app/src/androidTest/java/com/rightpad/capture/SlideControlLRDefinition.java)和[调度](../android/app/src/androidTest/java/com/rightpad/capture/SlideControlLRInstance.java)只供设备测试与主机兼容测试共用。应用仍按[控件配置协议](CONTROL_CONFIG_PROTOCOL.md)校验 B 与旧 X 的完整快照，保存个人布局时保留未启用控件的记录。旧 X 的手势测试通过只说明兼容用例正常，不能据此判断当前 App 显示 X。

## 分阶段实现与验证

后文保留原阶段的控件名称、设备和验收。独立 X 区和 LR 用例属于旧界面或兼容测试。应用支持 API 31 起的左手路径，右手需要 API 34。布局保存另见[试用与校验边界](INPUT_STATE_TRANSITIONS.md#待验证边界)。

2026-10-30 Mode 限定反馈修正：固定三区域每个 MOVE 完整处理历史后，比较事件前与最终区域；最终进入不同的一档／二档时最多请求一次原 B STRONG_ONE_SHOT，包括二档退一档、再次切换、回原地后重入。同档／历史往返最终同档、最终原地、任何永久无效和 UP 不提示。原接纳 DOWN PRESS、B/X 自身的 first-commit 规则、Touchpad CONFIRM 和 Ring 确认保持。此条只替代 Mode 旧“整次接触每档一次”规则；详见 [固定区域契约](MODE_FIXED_REGIONS.md)。

2026-10-29：Mode 新增固定三区域手势用途。Android 纯区域识别和有限预选短振是本轮限定例外；不改变 B/X、普通 Touch 或布局格式。旧 Mode 用途及新用途契约见 [MODE_FIXED_REGIONS.md](MODE_FIXED_REGIONS.md)。

2026-10-24 approved exception: Mode 新增 Android 本地、接纳后的一次 PRESS 振动，
复用 B 的 10 ms／255 策略；不代表 Receiver 执行成功。
`TouchCaptureView` calls the existing `controls.feedback.emit(PRESS, STRONG_ONE_SHOT)`
only when `udpSender.modeDown()` returns true. API 26+ requests oneShot(10,255);
the existing pre-26 policy requests legacy(10), with minSdk still 34. This applies
to every admitted fresh contact without mirroring binding, Toggle or menu state.
Rejection, MOVE/hold, UP/CANCEL, pointer faults, editor/tools, lifecycle, retry,
ACK and resync add no feedback. Failures never replay or alter transport. Mode
retains MODE ownership and never enters B/X gesture/gamepad or ordinary Touch.
This replaces only the older Mode-local-haptic prohibition below. B/X feedback,
Touchpad CONFIRM and bound/unbound Ring-slot confirmations remain independent.
See [delivery evidence](MODE_LOCAL_PRESS_DELIVERY_20261024.md).

2026-10-17 update: the existing `rightpad.input.mode` is now a Receiver-configured
single keyboard/gamepad button with Momentary or Toggle behavior. It retains
the exact layout/stable ID and emits no mouse Touch packets. Its local PRESS
feedback now follows the 2026-10-24 exception above. Binding,
output state, lifecycle and the full supported key list are specified in
[MODE_CONTROL.md](MODE_CONTROL.md); reliable contact facts use
[type8/RPMD](MODE_CONTACT_PROTOCOL.md). B/X gesture engines and accepted feedback
remain unchanged. The dated Phase 6C/C1 sections below are historical; their
Mode-as-M/C or no-gamepad descriptions do not describe the new Mode binding.

Updated: 2026-09-20. Phases 1–6C are implemented. Automated functional verification
and final real-person acceptance are complete. The user explicitly reported
"通过" for the final Screen Controls/Xbox/SlideControlLR functionality before
authorizing the combined commit and push. This confirmation is human evidence;
the ADB/XInput checks below remain separate functional evidence. Earlier phase
entries preserve their historical observations and do not override final acceptance.

## Control, appearance and ownership

### Cinematic Profile C1 manual M/C shell (2026-09-27)

The production registry retains exactly one entry with stable ID
`rightpad.input.mode` and label `Mode`. Its normalized X/Y/W/H values load and
save through `files/screen-controls.properties`, and the generic editor can move,
edge/corner-resize, numerically edit, Save, Cancel and Reset it. Existing values
are never migrated to a new ID or replaced merely because the active experiments
were removed.

Runtime drawing shows M (NORMAL) or C (CINEMATIC); the editor label remains Mode.
ScreenControlRouter owns this UI-thread, Activity-lifetime state. A fresh Activity
starts M, and ordinary pause/resume or cancellation does not reset the profile.
DOWN in the existing rectangle locks MODE ownership even when MOVE leaves it.
One matching UP toggles once and clears ownership. CANCEL, a second pointer,
pointer mismatch, lifecycle stop or editor entry clears ownership without toggling.
The existing global safety cancellation remains in place, including FORCE_NEUTRAL;
Mode itself never contributes gamepad state, requests config or emits haptics/Touch.

This explicit manual experiment shell is user-approved. **Cinematic Motion is not
implemented:** both M and C enter the same existing MOUSE captureEvent →
UdpTouchSender → ProtocolV2Encoder path, with unchanged history/timestamps and
Windows production Motion. No profile is persisted. C2A adds independent type7
profile transport and read-only Windows Diagnostics observation; see
[MOTION_PROFILE_PROTOCOL.md](MOTION_PROFILE_PROTOCOL.md). No new
thread, timer, socket, sensitivity/filter setting or automatic adaptation is added.
The only gameplay paths remain Touchpad Mouse plus B/X through Xbox360.

C1 verification extends the JVM router checks and guarded ScreenControlsSmoke.
Real MotionEvent dispatch through a test View/Sender and loopback socket compares
M/C encoded DOWN, historical MOVE and UP packets byte-for-byte after normalizing
only run/session identity and sequence origin. It also checks cancellation, owner
lock, zero Mode Touch packets, zero gamepad contributions and zero local haptics.
LayoutTestFileGuard continues to restore the exact pre-test layout bytes.

### Phase 6A reusable LR gesture, Phase 6B production integration

`SlideControlLRGesture` is independent of the existing B `SlideControlGesture`,
which is unchanged. `SlideControlLRDefinition.phaseSix()` declares stable ID
`xbox.x.slide_lr`, label X and SYSTEM_CLICK feedback. Phase 6B adds it to the
production visible registry, normalized layout persistence and existing editor.
The saved B rectangle remains untouched. X uses the same solid green/red/white
visual contract and one rectangle for drawing, hit testing and editing, with no
invisible hit slop. Gesture `active()` expresses red while pending/held/directional,
and idle green after release, including during the remaining logical Tap pulse.

Defaults match the inspected Moonlight `moonlight-noir` branch:
Left 12.0 dp, Right 3.0 dp, Up 2.0 dp, Tap Hold 25 ms, Long Press 400 ms.
Config validates finite thresholds 0.1..50.0 dp, Tap Hold 1..200 ms and Long Press
50..2000 ms. An immutable config is captured at DOWN; density converts thresholds
once, and runtime config replacement applies only to the next DOWN.

DOWN enters pending with no BASE output, saves downX/downY, emits one PRESS
feedback and schedules LongPress. A short UP produces BASE then NEUTRAL after the
snapshot Tap Hold, measured from actual output time; no sleep or pulse queue is
used. The gesture hold is logical intent; Phase 6B also carries the existing
minimumDwellMs metadata so Receiver/backend dwell is enforced independently.
LongPress emits BASE at its deadline, with no haptic. UP/CANCEL release held state;
pending CANCEL never produces Tap. New DOWN cancels an unfinished prior pulse.

Only MOVE detects directions. For dx < 0 use Left threshold, otherwise Right;
if abs(dx) reaches that threshold, commit LEFT/RIGHT **before** considering UP.
Only when horizontal has not reached threshold, dy < 0 and abs(dy) >= Up may
commit UP. Thus dx=+4 dp, dy=-10 dp commits RIGHT at defaults. First commit wins
until UP/CANCEL; no angle, ratio or largest-displacement selection is used.
There is no DOWN direction or movement-slop cancellation: even large downward
movement remains eligible for Tap or LongPress. After BASE LongPress, Design A
emits NEUTRAL (BASE release) before the new direction; BASE is never combined
with a direction. UP itself does not create a new direction.

The standalone `SlideControlLRInstance` separates feedback and scheduling from logical gesture
state. Its one removable deadline callback uses the existing postDelayed/
removeCallbacks model; callbacks call `advance(now)`. It schedules state before
requesting best-effort feedback. Production Phase 6B uses `ScreenControlInstance`
to bridge either independent engine to `ScreenControls`' existing shared UI
deadline callback and transaction boundary. DOWN requests PRESS once; the first MOVE commit
requests DIRECTION_COMMIT once. LongPress, Tap pulse, UP, CANCEL and repeated MOVE
request no extra haptic, including Design A. Hardware/service/vibration exceptions
cannot change gesture state or timing, and do not select another effect or retry.

Feedback is selected by definition policy, never ID or label:

| Style | API >=29 | API 26–28 | API <26 |
|---|---|---|---|
| STRONG_ONE_SHOT (existing B) | oneShot(10, 255) | oneShot(10, 255) | vibrate(10) |
| SYSTEM_CLICK (LR) | createPredefined(EFFECT_CLICK) | oneShot(20, 120) | vibrate(20) |

Production minSdk remains 34; older branches are covered by injected API policy
tests. Touchpad remains a separate system CONFIRM path. VIBRATE remains declared.

Reference inspected: [SlideButtonLR.java](https://github.com/zhqxbmgit/zhq/blob/moonlight-noir/app/src/main/java/com/limelight/binding/input/virtual_controller/SlideButtonLR.java),
blob `ac47b7f9e437c2995b0792ea0f5133f1b81333a7`; defaults checked in
[PreferenceConfiguration.java](https://github.com/zhqxbmgit/zhq/blob/moonlight-noir/app/src/main/java/com/limelight/preferences/PreferenceConfiguration.java).
Reference settings, preference gates and visuals are not copied into Rightpad.

Phase 6B mapping belongs to `ScreenControlDefinition`, never the LR engine:
BASE=X, LEFT=D-pad Left, RIGHT=D-pad Right, UP=D-pad Up. The existing stable-ID
aggregator unions B and X contributions, including synthetic concurrent
contributors; releasing X never removes B. Design A is batched into one full
gamepad replacement. X Tap requests the existing 25 ms minimum dwell; directions
have zero dwell. GAMEPAD_STATE remains 30 bytes (v2/type5), reusing existing bits.
One existing Xbox360 device produces real XInput flags; no second controller,
keyboard, stick or mouse mapping is used. All lifecycle safety paths apply to LR.

X default geometry uses the existing definition placement: square 64 dp, origin
15% of View width and 55% of View height, clamped to View bounds, minimum 20 px.
On the current 1200×2670 View at density 3 this is X=180, Y=1469, W=192, H=192.
Normalized geometry is x=0.15, y=1469/2670, width=0.16, height=192/2670.
Missing X geometry is loaded from this default without writing the layout file.
User Save persists X under its own stable ID through the existing generic editor;
B's stored geometry is never replaced by an X default or historical fixture.
DOWN chooses B/X/Mouse ownership once, and crossing rectangles never reroutes;
second pointer continues global safe cancellation.

**Phase 6C:** Receiver Controls now edits LR Left/Right/Up, Tap Hold and Long Press
through the common explicit Save. Separate `controls.x` settings default to
12/3/2 dp and 25/400 ms; thresholds accept 0.1..50.0 dp in tenths, Tap Hold
1..200 ms and Long Press 50..2000 ms. Direct integer Long Press values such as
437 are valid; excess threshold precision is invalid without rounding.
Registry protocol ID 2 / behavior kind 2 identifies X. RPCT v2 includes complete
B+X in one 62-byte snapshot; Android commits it atomically, keeps behavior only
in memory and snapshots it at DOWN. Active gestures keep old configuration.
Controls Save never changes layout/haptics or requires Receiver restart.
See CONTROL_CONFIG_PROTOCOL.md and PROJECT_STATE.md for protocol and acceptance.

### Existing production B control

The existing B registration is stable ID `xbox.b.slide`, protocol ID 1, label B.
It uses reusable definitions, instances, router, SlideControl state machine,
aggregator, layout editor and store. No B-specific code exists in the transport
or Receiver dwell processor; those consume complete generic state and metadata.

| Gesture | Logical/full Xbox output | Release |
|---|---|---|
| Short Tap | B pulse, default 25 ms minimum dwell | Ordinary Neutral after pulse |
| LongPress, default 400 ms | Held B | Neutral on UP |
| Slide Up, default 0.7 dp | Held Y | Neutral on UP |
| Slide Down, default 3.0 dp | Held A | Neutral on UP |
| LongPress B then Up/Down (Design A) | Immediate full B→Y/A replacement | Neutral on UP |

Only one finger is supported. DOWN chooses one owner; crossing the rectangle never
transfers a contact between mouse and control. Additional/missing pointers cancel.
Once a slide direction is selected, it remains selected until UP/CANCEL.

Idle is solid green `#00C853`, active contact solid red `#FF3B30`, with white B.
Visual Rect equals Hit Rect: the same integer ControlRect, no gameplay hit slop.
The default is a 64 dp square, clamped to bounds; saved rectangles are supported.
UP restores idle appearance even while a Tap output pulse completes.

## Layout editor and persistence

Settings → Edit Controls Layout supports body move, four edges, four corners,
integer X/Y/W/H px input, Save, Cancel and Reset. One draft drives fields and
preview. Dragging clamps to the screen; invalid numeric input retains the last
valid preview and disables Save. Minimum size is 20×20 px. Save validates and
atomically persists before committing; failed persistence retains the draft.
Cancel/back discards it. Reset affects only the draft until Save. Editor entry
neutralizes gameplay and prevents mouse/control input during editing.

Android stores normalized geometry by stable ID in
`files/screen-controls.properties`, independently of behavior. Load converts to
integer View coordinates and validates/clamps. The current test phone's saved
rectangle at the Phase 5A audit was **X=100, Y=600, W=240, H=160 px** on its
1200×2670 View. This is historical evidence, not a forced product layout. At the
Phase 5A.1 start the user had saved X=1059/Y=700/W=141/H=1970. Preserve the actual
current file; instrumentation now restores its exact initial contents in finally
after exercising the temporary editor fixture. Never restore a historical or
default rectangle over a newer user layout.

## Behavior settings and transport

### Current local Screen Control feedback (Phase 5A.2)

The UI adapter emits generic `PRESS` once after a control DOWN and
`DIRECTION_COMMIT` once after the first MOVE that commits Up/Down, including
Design A after held B. Direction locking prevents repetition. LongPress, UP,
CANCEL and Tap pulse/expiry emit no feedback; a direction resolved only during
UP does not vibrate. Mouse ownership, editor operations, Settings and Power never
enter this feedback path. SlideControlGesture remains pure logic and unchanged.

`ScreenControlFeedback` applies a best-effort policy through an injectable backend;
`ScreenControlHapticFeedback` implements local Android vibration. API 26+ uses
exactly `createOneShot(10, 255)`, older APIs `vibrate(10)`, matching the fixed
Moonlight SlideButton parameters explicitly supplied by the user. HEAVY_CLICK
and its capability query are removed. No retry, duration increase or stronger
alternate effect is selected on failure. Product minSdk is unchanged. Missing vibrator/service and vibration
exceptions never alter logical/gamepad state, transport or mouse processing.
The manifest declares `android.permission.VIBRATE`; no runtime permission dialog
is added. Logs report the requested event/API path, not perceived strength.

Touchpad click still uses the existing Windows RPHF confirmation. Phase 5A.4
restores only its accepted-feedback execution to system CONFIRM, with no Touchpad
one-shot fallback. Screen Control source and its 10 ms / 255 policy remain unchanged.
The Screen Control path is local and independent, with no wire/Receiver/config
change. Actual strength depends on the device: **manual comparison of Touchpad vs Screen Control
10 ms / 255 is required**, including a second vibration on Up/Down and none at
LongPress recognition. API success alone cannot establish blind distinguishability.

**Phase 5A.4 — RIGHTPAD DISTINCT HAPTIC IDENTITIES COMPLETE (2026-09-20).**
After overwrite deployment the user confirmed **"A–D 全部满意，盲操作能明显区分"**:
Touchpad system CONFIRM crispness, stronger Screen Control DOWN, blind distinction
by haptic type, and a clear second Slide-commit 10 ms / 255. Screen Control source
and parameters were unchanged. This closes this specific haptic comparison; it
does not replace broader real-game Screen Controls acceptance.

Phase 5A.3's 6 ms / 120 Touchpad effect did not pass human crispness/satisfaction
acceptance ("Touchpad 不够清脆，或仍不满意"). Screen Control 10 ms / 255 was not
changed. See [HAPTIC_FEEDBACK_PROTOCOL.md](HAPTIC_FEEDBACK_PROTOCOL.md) for the
accepted-CLICK-only execution contract and regression evidence.

**Phase 5A.2 COMPLETE — human acceptance passed (2026-09-19).** The user tested
the installed 10 ms / 255 version and answered **"四项都符合，能明显区分"**:
Touchpad click retained its original feel, control DOWN was noticeably stronger,
the two could be distinguished without looking, and the second Slide-commit
vibration was clearly felt. This confirms the specified haptic comparison on
this device; it does not replace other outstanding game-feel acceptance items.

Phase 5A.2 verification: feedback policy tests 30, all previous Android JVM suites,
and device instrumentation 72 passed. Builds/lint passed with zero errors and the
same 14 warnings. Windows final full run passed 511/511. Its first run had a
Discovery test observation race: the client received the fifth OFFER before the
server's post-SendAsync counter increment was observed (expected 5, actual 4).
The unchanged binary passed the independent full rerun; the first failure log is
retained, and Windows production code was not changed in this phase.

Actual device logs show PRESS and DIRECTION_COMMIT using ONE_SHOT_10_255, with
the unchanged mouse CONFIRM performed=true. Eight XInput B holds (ms): 25.585,
25.652, 25.765, 27.814, 26.621, 38.830, 31.421, 31.205. All sender/backend minimum
holds stayed >=25 ms. B/Y/A, both Design A replacements, LongPress 1.306 s, lease,
Controls Save/current-DOWN snapshot, mouse movement and single click passed.
Config revision 7→8→9 restored 0.7/3.0/25/400. Current user layout and all saved
settings were preserved. Evidence: ignored `windows/test-results/gamepad-phase5a2/`.

Historical Phase 5A.1 automatic verification: 19 feedback policy checks passed (predefined,
unsupported/exception fallback, API 26/29/pre-26 paths, missing vibrator/service,
failure containment), all existing Android JVM suites passed, and real View
instrumentation passed 72 checks including event counts, both Design A directions,
Mouse/Power/Settings/editor isolation and failed-feedback logical/full-state Y.
The device used HEAVY_CLICK; fallback execution is verified through the injected
backend, not claimed as the actual device path. APK/test APK/lint builds passed
with the same 14 warnings and zero errors. Windows regression passed 511/511.

Eight fresh production XInput Tap durations with strong haptics enabled (ms):
34.428, 26.842, 25.522, 35.054, 26.324, 25.442, 26.674, 33.370; all sender/backend
minimum holds also stayed >=25 ms. LongPress 1.303 s, B/Y/A, both Design A
replacements, lease and Controls Save/snapshot/recovery passed. Config revision
5→6→7 restored 0.7/3.0/25/400; original settings and current user layout were
preserved. Mouse movement, one DOWN/UP and the unchanged CONFIRM path passed.
Evidence: ignored `windows/test-results/gamepad-phase5a1/`.

**Phase 5A.1 human acceptance: BLOCKED (2026-09-19).** After installing and testing
the actual phone (Android API 36), the user reported **"振动太轻了"**. The device
executed HEAVY_CLICK, not the fallback. The required noticeably stronger/blindly
distinguishable Screen Control feedback is therefore not accepted. This answer
does not establish separate human passes for all A–E event rules. Automated event
counts and input regressions remain passes, but cannot override the human result.
Further strength tuning needs another fixed-effect comparison and human acceptance;
no increased duration/amplitude or alternate pattern was silently introduced.

Receiver Controls is the sole behavior source. Defaults/current accepted values:
Up **0.7 dp**, Down **3.0 dp**, Tap Hold **25 ms**, Long Press **400 ms**.
Draft editing has no transport effect. Successful disk Save publishes one immutable
config epoch/revision; failed Save publishes nothing. Android stores behavior only
in a runtime cache, converting dp to px and copying the current snapshot at DOWN.
Changes during contact take effect on the next DOWN. Layout Save never stores
behavior. Epoch/revision validation prevents stale rollback; periodic type6
requests recover lost pushes on existing ports/workers.

GAMEPAD_STATE is v2 type5, exactly 30 bytes: full logical Xbox state plus generic
minimumDwellMs, flags and zero reserved. Touch types 1–4 bytes remain unchanged.
State changes request three identical copies; held state refreshes every 100 ms
with a newer sequence. Receiver independently applies serial ordering, 300 ms
lease and local monotonic minimum dwell. Its low-overhead deadline task is separate
from the mouse MotionClock. No network-jitter adaptation or B-specific dwell exists.

Tap supplies the DOWN snapshot's TapHoldMs. The Sender minimum wire hold remains
as an additional protection. LongPress/Slide supply zero dwell. Ordinary Neutral
can wait; a newer non-Neutral full state immediately replaces old state/pending
release. FORCE_NEUTRAL immediately clears pending/deadline after normal authority
and sequence validation. Duplicate/stale packets cannot mutate pending release.
The independent libvirtualhid `xbox_360` backend uses ABI2 and explicit logical
button mapping (B→XInput 0x2000, Y→0x8000, A→0x1000).

See [GAMEPAD_PROTOCOL.md](GAMEPAD_PROTOCOL.md) and
[CONTROL_CONFIG_PROTOCOL.md](CONTROL_CONFIG_PROTOCOL.md) for exact wire formats.

## Neutral/lifecycle audit

| Path | Mechanism reviewed and regression coverage |
|---|---|
| Tap expiry | UI pulse deadline → ordinary Neutral; sender hold and Receiver dwell protect it |
| LongPress/Slide UP | Complete Neutral, zero dwell; held refresh stops |
| ACTION_CANCEL / extra or lost pointer | stopCapture → gesture cancel + aggregator safetyClear → FORCE_NEUTRAL |
| Pause / foreground false | Cancel contact/deadline, clear Touch queue; final FORCE_NEUTRAL permitted |
| Target/run change | Cancel old state; old-route forced Neutral, clear hold/queue, new run starts Neutral |
| Editor/settings / View detach | stopCapture cancels callbacks and routes safety Neutral; editor consumes input |
| Sender close | Same worker attempts final forced Neutral before socket close; lease covers lost delivery |
| Presence disconnect / source or run replacement | Processor lock clears pending/dwell and neutralizes immediately |
| Lease expiry | Independent task clears held state after 300 ms without valid newer state |
| Receiver Stop / Safe Restart / Dispose | Stop processor/join maintenance, Neutral and destroy gamepad before mouse cleanup |
| Gamepad error | Clear processor pending state; backend attempts Neutral and destroys device; mouse remains active |

Source audit covered lifecycle callback invalidation, Sender sendGate/version
checks, late send completion, pending sequence consumption, timer/output locking,
config listener identity recheck after UI posting, channel disposal and disk-first
publication. Tests cover duplicate/stale/wrap, early/late Neutral, FORCE_NEUTRAL,
replacement, lease, restart and backend failure isolation. No correctness defect
requiring production code changes was found in Phase 5A. Failed native cleanup
remains a visible error/best-effort device-removal boundary, not a claim of immunity
to arbitrary driver or OS failure.

## Phase 5A automated and device evidence

Fresh Windows Debug and isolated Release each passed **511/511**, zero warnings
and errors. Native Debug and Release `bridge_fake_api` each passed; production
bridge matches the ABI2 Release build. All Android JVM suites passed: encoder 16,
Sender 4, UI/power 36, discovery 166, haptic 85 plus real UDP listener suite,
ScreenControls 49, gamepad 97 and config 84 checks. Instrumentation passed 49.
assembleDebug/assembleDebugAndroidTest/lintDebug succeeded; lint retained the same
14 existing warnings, zero errors and no new categories.

APK reinstall and instrumentation preserved the saved rectangle. Receiver remained
PID 23096 / Runtime RunId 1 on the current user's interactive Medium/Default desktop,
owning 0.0.0.0:50000 throughout Android recovery. The new Sender was admitted with
Touch sequence 0. Real Controls Save advanced revision 3→4 (Up 1.5 dp)→5 (restored
0.7 dp), epoch 06DA73520047E304, without Receiver restart. A 3 px movement retained
the old 2.1 px threshold during contact; the next DOWN used 4.5 px. Failed Save and
dropped-push recovery passed deterministic/integration tests.

Eight fresh production XInput Tap durations (ms): **29.560, 34.369, 28.295,
26.035, 32.784, 26.126, 39.819, 26.637**. Sender intervals and conservative backend
holds were all >=25 ms, despite valid-receive spacing as short as 12.004 ms.
Maximum observer polling gap was 1.724 ms. LongPress held for 1.312 s; Up Y, Down A,
both Design A replacements and release passed. Suspended Sender traffic caused
lease release at 324.493 ms after the last accepted state. Mouse moved and produced
exactly one LEFT DOWN/UP; Android logged click haptic `performed=true`. These are measured
functional observations, not a hard-real-time or subjective game-feel claim.

Read-only coexistence inventory found the Rightpad libvirtualhid Xbox360 device,
XInput slot 0, and no running Leftpad process or present DS4. No conflict was
observed in this state; simultaneous Leftpad/Rightpad coexistence was not exercised.
Leftpad was neither started nor modified.

Raw logs, exact monotonic timestamps/sequence correlation, observer, build/test
outputs and final diff inventory are under ignored
`windows/test-results/gamepad-phase5a/`. Generated APK/bin/obj/logs remain ignored.

A later repeated mouse observation missed window events; further retries found
Android no longer foreground and the PC pointer outside the test target. Those
attempts are not passes. After the user restored the phone and left input idle,
a guarded smoke verified MainActivity RESUMED, WindowFromPoint matching the inert
target, actual movement and exactly one DOWN/UP. Only the ignored observer script
was strengthened; no production input code changed to accommodate the test.

## Human acceptance — final user confirmation passed

The user confirmed final real-person testing passed for Phases 1–6C. The original
B/mouse/layout checklist below is retained as the covered acceptance scope;
the confirmation also includes X/LR and the frozen haptic identities. No game
title, quantitative comfort score or per-trial timing was supplied by the user.
Automated ADB results do not substitute for that explicit human confirmation.

| Item | Real operation | Required observation | Status |
|---|---|---|---|
| A | Short Tap B repeatedly | Each Tap recognized once, no missing or extra action | Covered by final user pass |
| B | Hold B >400 ms, then release | B remains held; release clears B without a stuck button | Covered by final user pass |
| C | Slide Up | Y held, no unintended B; UP clears Y | Covered by final user pass |
| D | Slide Down | A held, no unintended B; UP clears A | Covered by final user pass |
| E | Establish long-held B, then slide Up | Immediate B→Y replacement, no combined held state | Covered by final user pass |
| F | Establish long-held B, then slide Down | Immediate B→A replacement, no combined held state | Covered by final user pass |
| G | Normal mouse area movement/click/drag | Existing mouse operation and feel remain unaffected | Covered by final user pass |
| H | Open layout editor; numeric fields and mouse dragging | Move/edge/corner/numeric behavior and Save/Cancel/Reset are usable and bounded | Covered by final user pass |

For H, prefer Cancel after exploratory changes. If testing Save, restore the
user's starting geometry before finishing. Verify green idle/red active/white B and
that visual edges match touch edges. The final separate user instruction explicitly
authorizes committing and normally pushing the audited Phases 1–6C implementation.
