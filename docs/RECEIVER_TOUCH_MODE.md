# 接收器本地触控模式选择

[文档目录](README.md) · [运动引擎](MOTION_ENGINE.md) · [历史 C 参数与频率](C_Z1_RECEIVER_PARAMETERS.md)

**2026-12-24 正式部署。** 「运动」页按顺序提供 M — 平滑轻刹（`SmoothBrake`）、03 — 稳速跟手（`SteadyFollow`）、01 — 适度减惯性原版（`ReducedInertia`）。选择只提交 `touchMode`，保留其他草稿。写盘成功后发布，等原接触和待释放输出结束再生效。金色表示选择，绿色表示正在使用。手机 M 的用途独立，旧 Android type 7 只作遥测。

新设置默认 M。原 M_R1 和 C_Z1 读取为 M 推荐值，原 03 和 01 保持选择。加载不写盘，首次保存旧格式时保留原文件。回退时使用配套设置。见[设置读写](../windows/Rightpad.Receiver/Settings/SettingsFileStore.cs)和[迁移回归](../windows/Rightpad.Receiver.Tests/SmoothBrakeMigrationTests.cs)。

M 使用[七项参数](../windows/Rightpad.Receiver/Settings/SmoothBrakeParameters.cs)。临时应用仅在本进程生效，「保存 M 参数」单独写盘，「恢复推荐值」只填入草稿。手动 250／500 Hz 在本进程记忆，重开默认 250 Hz。03 和 01 固定 250 Hz。灵敏度使用页脚「保存设置」。

| M 参数 | 推荐值 | 可调范围 |
|---|---:|---:|
| 最大加速度 | 160000 | 20000～320000 |
| 最大速度 | 15000 | 100～30000 |
| 平滑时间 | 16 ms | 8～100 ms |
| 阻尼比 | 1 | 0.25～2 |
| 制动力度 | 1.25 | 1～3 |
| 位置停止阈值 | 0.5 | 0.01～2 |
| 速度停止阈值 | 2 | 0.1～10 |

固定重建时间为 12 ms。16 ms 指平滑时间常数。制动力度只增强沿原运动方向的减速分量。抬指后允许完成已经产生的位移，不增加滑行。普通鼠标和游戏视角都遵守这一规则。

以下四模式、旧 M/C 和滑行说明仅对应此前版本。

## 版本背景

2026-10-17 update: the screen region `rightpad.input.mode` now has an independent
single-key binding; it still cannot select Motion. Receiver-local M/C authority
and persistence described here are unchanged. Historical reserved-no-op wording
below records the earlier stage. See [MODE_CONTROL.md](MODE_CONTROL.md).

Delivery status at the 2026-10-16 audit: Receiver-local selection was deployed
on 2026-10-10; the Android reserved no-op control was deployed with remote layout
on 2026-10-15. The implementation and deferred-deployment sections below record
their original 2026-10-08 stage. The historical layout coordinates are test
fixtures, not the phone's current authoritative layout. No deployment or user
data change accompanies this Git delivery. See
[GIT_DELIVERY_20261016.md](GIT_DELIVERY_20261016.md).

## Audited old control chain

Android ScreenControlRouter began NORMAL/M in Activity memory. Matching Mode UP
toggled M/C without Android mode persistence. TouchCaptureView published the
profile to UdpTouchSender; the existing Sender sent three type7 copies after
heartbeat/admission, resume and target/run changes, using independent sequence
ordering. UdpReceiver validated/de-duplicated those packets, called RequestProfile
and reset the request to M on a new admitted sender run. ResampledMotion selected
M-R1 or C-Z1 only at its idle boundary before submitting through libvirtualhid.
Receiver GUI only displayed Requested/Active; SettingsFileStore had no mode field.
Both Android modes already shared raw capture, samples/format and fixed unbuffered
Mouse DOWN acquisition. Mode had no gamepad/haptic mapping, although its common
DOWN/cancel lifecycle path could emit safety Neutral.

## Local authority and persistence

Normal GUI still selects the M_R1 container, without consulting historical
MotionModes.ProductionMode (M-F1). RuntimeSettings adds only `touchMode`, serialized
as the exact string `M_R1` or `C_Z1`. Missing field/no file defaults to M_R1;
unknown, non-string or illegal values fall back only that field to M_R1 and retain
the existing settings warning. Existing sensitivity, Tau/Support, Tap, B/X Controls
and other formal fields retain their values and validation.

Motion-page M/C buttons call MainViewModel.SelectTouchModeAsync and
SettingsViewModel.SelectTouchModeAsync. The latter snapshots current committed
settings, changes only TouchMode, awaits successful disk SaveNowAsync, then
publishes. It retains other numeric/Controls drafts without silently saving them.
Failed Save cannot update Selected/Pending/Active. An ordinary later Save retains
the selected mode. There is no runtime restart, reconnect, new HID or Xbox device.
Explicit development motion overrides remain authoritative and disable the
production mode selector with a visible explanation; legacy research identities
and fingerprints are not redefined.

ReceiverRuntime subscribes the current production run to settings publication,
applies the saved selection before input/clock startup and unsubscribes/joins the
handler before disposing motion. The handler serializes reading the newest
committed setting and requesting its profile. Type7 is validated telemetry only;
its profile is never copied into this selection. Android startup, retransmission,
value changes, new run, pause/reconnect and presence expiry cannot replace it.
Receiver restart reads SettingsFileStore and restores the local selection.

## Selected, Pending, Active and safe switching

Selected is the successfully persisted local choice. Active is the actual current
ResampledMotion profile while Running; stopped/starting states are displayed
without claiming an active production engine. Pending is Selected when it differs
from Active. A single motion-lock capture observes Selected, Active and algorithm
together; GUI never uses Android telemetry to populate those states.

RequestProfile retains the old Active through touching, M reconstruction-completion
release, and C release/glide. M joining DOWN and C interrupted DOWN keep the same
old chain. Existing Clear finishes/aborts according to the existing lifecycle,
clears reconstruction/ledgers and applies the most recent request at safe idle.
Cross-mode ApplyRequestedProfile clears C velocity/carry. Missed wakes retain
the original skip/no-catch-up rules. No motion writer, engine or protocol is added.

M-R1 uses direct M8, Q0-C and 1 ms output opportunities. C-Z1 uses C12
and true glide. Its manually selected 250 Hz or 500 Hz cadence applies at
safe idle and lasts for this process only. Saved C parameters are separate.

## Android reserved control and user layout

The original definition, stable ID `rightpad.input.mode`, static M drawing identity,
green/white appearance, Mode editor label, rectangular hit area, drag/resize and
normalized persistence remain. Router has no mutable selected mode. Matching UP
only clears ownership. DOWN remains consumed, MOVE never transfers it, and
CANCEL/wrong/second pointer clears it. Orphan events after reserved release/cancel
are consumed until the next DOWN, avoiding indirect safety packets.

The idle reserved contact emits no type7, Mouse, Xbox, haptic or other control
action and does not cancel an X/B tap pulse. A malformed replacement of an actually
live input owner retains existing safety cancellation. X/B definitions, gesture
engines, mappings, feedback policies and gamepad transport are unchanged. The same
control hit helper is used for the no-op check and actual router selection,
preserving overlap order and Settings/Power priority. No mapping framework is added.

Accepted user geometry at View 1200x2670 remains M=(513,772,264,1881),
X=(0,636,68,2034), B=(1041,506,159,2164). Left-side X is intentional.
No code migrates, initializes or writes this layout. LayoutStore and Editor are
unchanged. The complete source/backup SHA256 before work was
`d133f20e7a2fac6a886028af8f7679c23a25ea0149c4e305f5737c82ed68c522`.
Backup: `C:\RightpadBackups\rightpad-layout-20261008-172148.properties`.

## Historical offline verification and deferred deployment

ReceiverTouchModeTests covers strict schema/fallback, disk-first failure handling,
other draft preservation, real fake-backed runtime/GUI selection, restart, old
type7 in both directions, new-run reconnect, held-contact Pending/Active,
unchanged device creation counts, shared raw input to native Mouse, X/B full-state
output, exact old-chain output/timing through M completion or C glide, fresh
new-mode reconstruction/ledger equality and finite parking without drift.

Android's formal JVM entry includes ReservedControlTests with the exact accepted
layout fixture in a temporary directory, untouched source bytes, no-op owner and
pointer cleanup, generic drag/numeric resize/Cancel and unchanged X/B mappings.
Existing protocol/sender/config/haptic/gesture and fixed unbuffered regressions
remain. ScreenControlsSmoke now asserts no-op tap/hold/fault cleanup, no actual
type7/Mouse/Xbox packets or local haptics, and static identity. It is compiled but
not run on the user's phone in this stage.

Old tests that reset engine selection to M on sender-run change conflict with the
new local-authority requirement; they now retain local C12 while still asserting
abort/no output and stale-generation fences. The C runtime cleanup/failure test
selects C through local settings instead of type7, retaining its output/Stop/error
assertions. JSON field-count tests now require the additional explicit touchMode.
All independent M-R1/M-F1/M12 goldens and C oracle expectations are unchanged.

Evidence/build outputs: `windows/test-results/receiver-owned-mode-20261008/`.
Windows managed Release build uses `--artifacts-path` and a task-local target
override that copies the existing native bridge without rebuilding/publishing it.
Default test execution uses fake backends and temporary loopback endpoints.
Real ADB/instrumentation/input/HID smoke is excluded to preserve current usage.

Only after explicit deployment authorization: snapshot/re-hash phone layout and
Receiver settings, safely update Android in place without clear/uninstall, stop
the Receiver at an agreed idle point, replace its binaries, start normal GUI,
verify restored Selected/Active, then exercise both modes/no-op button/Xbox and
confirm exact layout bytes and INPUT/XBOX/CONFIG health. No Broker/driver/license
change is needed. The current task does not perform any of those steps.
