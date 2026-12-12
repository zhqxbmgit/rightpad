> **历史快照** · 2026-12-12 文档重整前的版本。正文日期、命令和验收只对应原阶段，文内相对链接已按归档位置调整。[查看现行说明](../../windows/README.md) · [历史目录](../HISTORY.md)

# rightpad Receiver for Windows 11

Current build/task/output contract: [DEVELOPMENT_ARTIFACTS.md](../DEVELOPMENT_ARTIFACTS.md). Source remains `C:\rightpad`; future artifacts default to `C:\rightpad-artifacts`. Historical delivery results keep their original paths.

C#, .NET 10 and WPF. One GUI process owns UDP reception, the fixed Motion engine, Single Tap
and libvirtualhid Virtual HID Mouse plus an independent Xbox360 gamepad. No managed third-party packages, Core project
or new service/IPC layer. The existing native bridge requires the installed
libvirtualhid Driver/Broker and active machine license; see
[VIRTUAL_HID_MOUSE_POC.md](../VIRTUAL_HID_MOUSE_POC.md).

## Normal use

Double-click the built `Rightpad.Receiver.exe`. Gravity Dock opens on **总览**
and automatically listens on IPv4 `0.0.0.0:50000`. A matching .NET 10 Desktop Runtime
is required for this framework-dependent build; no SDK, PowerShell, Task Scheduler
or Codex is needed for daily use.

The sole production backend default is `MouseBackendDefaults.Production`:
libvirtualhid Virtual HID Mouse. Normal GUI and Start with Windows (quoted EXE
only) inherit it. `RightpadReceiverTask.ps1 -Mode Start` also inherits it by omitting
the backend argument. Explicit `-DevMouseBackend sendinput` or `virtualhid` passes
the corresponding `--dev-mouse-backend` override. SendInput remains a development/
diagnostic compatibility backend; there is no automatic fallback or user selector.
Virtual HID initialization failure becomes Runtime Error with LastError/diagnostics.

### Xbox 360 backend and Screen Controls (Phases 1–4 implemented)

Phase 3 now connects this backend to generic Android full-state packets through
an independent GamepadSessionProcessor. The shared UDP socket admits gamepad
input only from the established current sender/source; separate serial ordering
and a 300ms lease with 40ms maintenance protect held buttons. Touch/mouse wire
and sequence semantics remain unchanged. See [GAMEPAD_PROTOCOL.md](../GAMEPAD_PROTOCOL.md).

After mouse creation, each normal Receiver run independently attempts to create a
libvirtualhid Xbox 360 gamepad. A gamepad failure leaves the mouse runtime running;
Diagnostics and the flight recorder expose its backend, device identity,
availability, successful/failed submissions and last error separately from mouse
counters. Android full-state packets and the Receiver’s 右手 settings page are
integrated; [SCREEN_CONTROLS.md](../SCREEN_CONTROLS.md) is the current behavior,
layout, safety and human acceptance contract.

Type5 is exactly 30 bytes (v2 full state, minimumDwellMs, flags and zero reserved).
Tap B uses generic 25 ms minimum dwell; ordinary Neutral may wait, safety Neutral
and new non-Neutral replacement do not. Held state refreshes every 100 ms with a
300 ms Receiver lease. The deadline task is independent of the mouse MotionClock.
Touch types 1–4 bytes and sequence rules remain unchanged.

Controls defaults are Up 0.7 dp / Down 3.0 dp / Tap Hold 25 ms / Long Press 400 ms.
Successful disk Save publishes an epoch/revision snapshot through existing UDP
50002; failed Save publishes nothing. Android type6 requests on UDP 50000 recover
loss. Receiver is the only behavior source; Android caches behavior until the next
DOWN snapshot and persists layout separately. See
[CONTROL_CONFIG_PROTOCOL.md](../CONTROL_CONFIG_PROTOCOL.md).

The native bridge ABI is **2**. Both managed mouse and gamepad wrappers check this
version before creation; deploy the matching Receiver and DLL together. The pinned
libvirtualhid revision remains `53e1a949fc0784af716b782ddfa6c647cafd1f05`.
The gamepad uses `lvh::profiles::xbox_360()` and
`lvh::GamepadStateAdapter::create/set_state`, with metadata stable ID
`rightpad.gamepad.xbox360`, Xbox client type and indices 0/0. Diagnostics report the
actual driver device node separately from this stable metadata ID.

`IVirtualGamepad` accepts an immutable `XboxGamepadState`: logical 16-bit button
flags, two 8-bit triggers and four signed 16-bit thumb axes. Its 12-byte native
layout uses 2-byte alignment. The bridge maps logical flags explicitly to
`lvh::GamepadButton`; these flags are not XInput wire masks. Every call replaces
the full state, so B to Y clears B in the same report that sets Y.

Creation starts Neutral. Stop and Safe Restart neutralize and dispose the old
gamepad before disposing the mouse; a new run creates a fresh Neutral device.
A failed report marks only the gamepad unavailable and attempts Neutral followed
by device removal. Neutral/destroy failures are recorded without skipping mouse
cleanup. The native destroy consumes its handle even when cleanup reports an error.
The separately compiled native test executable uses only the fake gamepad backend;
the production DLL contains no fake-backend switch. Managed tests inject fake
devices and do not create Windows input devices.

Adoption follows human A/B without obvious feel degradation, Raw Input visibility,
Medium Receiver → High foreground success, the measured SendInput limitation there,
and verified POC/build/runtime plus Driver/Broker/Lifetime license. No objective
latency benchmark or higher polling rate claim is made.

After Touch runtime startup, the independent Receiver Discovery v1 responder
listens on `0.0.0.0:50001`. Its 40-byte OFFER echoes the 16-byte DISCOVER nonce
and includes stable opaque receiverId, Touch port 50000 and protocol version 2.
It contains no IP; Android selects the received source IPv4. Windows never picks
a first NIC/address, including Mihomo/TUN. Runtime Stop/Error releases both ports.
Identity lives in `%LocalAppData%\rightpad\receiver-id` (32 hex characters),
atomically created/repaired and retained across restarts and DHCP changes.

Add separate inbound Allow UDP rules for 50000 and 50001, **Private profile only**;
the discovery rule name is `rightpad Receiver Discovery UDP 50001`. Do not open
Public (including a Public Mihomo adapter). This is trusted-LAN operation for one
phone and two PCs in separate locations, normally not simultaneously on one LAN.
There is no manual host selector, cloud or fixed Android IP. See
[DISCOVERY_PROTOCOL.md](../DISCOVERY_PROTOCOL.md) for layout, first-valid
selection, liveness, clean sender transitions and Android 16 permission caveat.

- **总览** shows the two input devices and saved settings, with direct links to each hand.
- **左手** includes the left-hand purpose, MOVE output, double-tap interval and six ring slots.
- **右手** includes the four touchpad parameters alongside B, X and Mode bindings.
- **运动** includes M/C selection, sensitivity and C-Z1 tuning.
- **布局** edits the phone layout. Expanding the editor keeps the same draft and controls.
- **诊断** shows connection and output counters, Receiver Start/Stop and Start with Windows.
- Minimize keeps receiving and remains a normal taskbar minimize. The title-bar X
  hides MainWindow to the system tray without stopping ReceiverRuntime or releasing
  UDP 50000. Double-click the tray icon or choose **Open rightpad Receiver** to
  restore and activate the window. Tray **Exit** stops input, releases buttons
  best-effort, flushes pending settings, disposes the tray icon and exits. Page
  changes never restart input.

Full UI contract: [RECEIVER_UI.md](../RECEIVER_UI.md).

Header states are Receiver Stopped, Starting…, Waiting for Android, Connected,
Disconnected, Stopping… and Error. Connected is green and stays stable during
touch or idle heartbeats; Disconnected/Error are red, other states gray.
Current-run heartbeat or accepted Touch renews a local monotonic 2000 ms presence
deadline. Expiry clears old input once, while retaining senderRunId/sequence.
The independent two-second Touch silence timeout remains diagnostic only.
Last Seen in 诊断 shows the presence age when available.

Runtime defaults are 7/7 sensitivity, Single Tap 300 ms / 8 px / 25 ms, and Double Tap Interval 130 ms.
Edits remain drafts until explicit Save succeeds. Committed Sensitivity X/Y
apply atomically to new real sample displacement, including mid-contact, without
rescaling existing targets or pending motion. Saved Tau/Support apply when the
next Receiver run starts; the current run's kernel remains frozen.
Duration/threshold are captured at DOWN; each click request owns its hold.
Small tap motion remains normal product Motion. No 1:1 desktop-pixel claim.

Explicit Save writes `%LocalAppData%\rightpad\settings.json` before publishing
the committed settings, including sensitivity, Tau/Support, tap/drag timing and
B/X Controls behavior. B/X configuration synchronizes to Android and is captured
at the next control DOWN. Missing/bad fields fall back to defaults; file errors
do not stop input. Save failure is nonmodal and preserves the previous committed
settings without applying or publishing the draft.

## Intermittent input-loss Flight Recorder

The Receiver continuously keeps diagnostic-only JSONL history under
`%LocalAppData%\rightpad\diagnostics\flight-recorder.log`, rotating the older
half to `flight-recorder.previous.log`. Each file is capped at approximately
8 MiB (approximately 16 MiB total). A 1 Hz snapshot records the existing runtime,
connection, transport, session, motion and SendInput counters plus monotonic ages;
low-frequency lifecycle boundaries are event records. Individual MOVE samples
and per-sample dx/dy trajectories are never persisted. The bounded queue and background
writer never block input; queue overflow drops diagnostics, and a storage failure
disables recording without changing ReceiverRuntime state.

The 2026-09-10 real CASE 5 capture established ongoing Touch, acceptance, Motion
and successful SendInput calls while the user reported a visible, immobile cursor.
Historical Windows logs did not identify a root cause. No bug fix attempted.
Root cause remains unconfirmed.

To distinguish SendInput accepted from actual cursor effect on the next incident,
the existing 1 Hz snapshot task now adds these read-only witnesses:

- `cursorReadSucceeded`, `cursorX/Y`, `cursorReadError` from GetCursorPos.
- `clipReadSucceeded`, `clipLeft/Top/Right/Bottom`, `clipReadError` from GetClipCursor.
- `virtualScreenLeft/Top/Width/Height` from GetSystemMetrics (76/77/78/79).
- `foregroundPid` and cached `foregroundProcessName/Path/Integrity`. Process details
  refresh only on PID changes; inaccessible values remain `Unavailable`, including
  cached failures. This does not detect a PID reused entirely between samples.
- `inputDesktopReadSucceeded`, `inputDesktopName`, `inputDesktopReadError` via
  OpenInputDesktop/GetUserObjectInformation/CloseDesktop; `activeConsoleSessionId`
  via WTSGetActiveConsoleSessionId, with `receiverSessionId` cached on first snapshot.
- `intendedRelativeDxTotal/DyTotal` and `intendedAbsDxTotal/DyTotal`: four
  Interlocked.Add operations immediately before a nonzero relative SendInput call.
  Buttons and zero movement do not increment them. Failed attempts do; successes
  and failures remain separate. Abs values widen to long before taking magnitude.

Read failures leave null values and diagnostic errors (native Win32 error numbers
where available); they neither stop input nor disable subsequent snapshots. No
cursor visibility field, input hook, Raw Input, ETW, desktop switch, state mutation,
retry loop or per-SendInput environment read is added. WPF does not query this helper.
FreezeRightpadFlightRecorder.ps1 copies the expanded rolling log without changes.

Interpret adjacent snapshots within one Receiver PID/RuntimeRunId. Growing absolute
intended counts avoid cancellation during back-and-forth motion; counts are requested
relative input units, not measured cursor pixels. Compare clip left/top/right/bottom
with virtual left/top/(left+width)/(top+height) during analysis. A narrow clip while
sampled positions stay fixed is evidence to investigate, not automatic attribution.
Normal sampled clip bounds and stable foreground lower that specific suspicion;
desktop/console-session changes provide a different concrete lead. Positions that
change establish sampled Windows coordinate movement, not its input source or visual
rendering. These fields are sequential observations, not an atomic system snapshot,
and use the snapshot thread's existing DPI context without changing it.
**1 Hz cannot rule out subsecond repositioning**, including move-then-return between
samples. Unchanged coordinates do not prove no movement occurred within that second;
unchanged virtual bounds do not exclude all monitor layout changes. No software,
device or Windows component is automatically blamed by the recorder.

After an incident, the user need not operate Windows within 60 seconds:
once control is available, report the approximate time and run
`windows/tools/FreezeRightpadFlightRecorder.ps1` first. It copies rolling logs to
`C:\rightpad-artifacts\test-results\<timestamp>-failure-capture\evidence\` and captures read-only process,
session/integrity/desktop, UDP, foreground process, Mouse/HID, Sunshine and Android
ADB/logcat state. It does not restart, inject input, modify Bluetooth/network/
Registry, or run an active probe.

Start with Windows writes the current executable as a quoted command to
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value name
`rightpad Receiver`. Registry is the source of truth; an absent, malformed,
stale or different executable displays Off. Enabling repairs the value and
disabling deletes only this value. Failures are nonmodal and never stop input.
The setting is not stored in settings.json. A GUI-only named Mutex prevents a
second manual GUI launch from creating another runtime or binding UDP 50000.
Hiding to the tray retains that mutex. Start with Windows remains independent:
login startup continues to show MainWindow normally rather than starting hidden.
The 2026-09-09 implementation check passed a warning-free Release build and all
110 Windows tests, real WPF Enable/Disable/Enable with final On, GUI Stop/Start,
200% DPI minimum layout, second-instance rejection, Protocol v2 recovery and
native Android RAW/Single Tap smoke. Three real Windows reboot/login validations
then passed. One transient input-loss observation during the first run recovered
without restarting either side, did not recur in the next two runs, and has no
confirmed root cause; no speculative workaround was added.

## Build and development launch

```powershell
dotnet build C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release
dotnet run --project C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release --no-build
```

The test executable is dependency-free and returns nonzero on failure. Ordinary
tests use fake mouse output and temporary loopback ports; they do not inject input.

Persistent Receiver launched by Codex must use the independent project launcher:

```powershell
& C:\rightpad\windows\tools\RightpadReceiverTask.ps1 -Mode Stop
# This lifecycle example requires separate deployment authorization and recovery protection.
# Build/test the external candidate before entering the deployment window.
& C:\rightpad\windows\tools\RightpadReceiverTask.ps1 -Mode Start
& C:\rightpad\windows\tools\RightpadReceiverTask.ps1 -Mode Status
```

Ordinary builds now write external outputs and do not require stopping the deployed Receiver. Only a separately authorized deployment replaces formal Release files. Start
ensures the fixed `Rightpad Receiver Dev` task and starts the **WPF GUI**, passing
`--dev-log-dir`. The GUI reads the normal user settings file; authorized temporary tuning checks must restore the exact live values captured before that task, never historical defaults.
Use `tools/Invoke-Development.ps1 -Action BuildWindows -Task <fresh-date-task>` for isolated outputs, evidence and a candidate manifest. Build success does not authorize deployment. Only after separate authorization and independent recovery protection should a deployment stop the old process, replace formal Release files and Start through the launcher.

The task uses current-user InteractiveToken, Limited/LUA, no triggers, no stored
password, no time limit and no automatic restart. The Receiver must match the
current user's explorer SessionId, Medium integrity and Default desktop.
Persistent Receiver must not be a direct or indirect Codex-shell child: the
previous launch method inherited KILL_ON_JOB_CLOSE. There is no fallback child
launch, product service or watchdog.

This `Rightpad Receiver Dev` Scheduled Task remains a Codex-only development
harness. Product login startup uses only the HKCU Run value; the WPF application
does not call the launcher or modify the development task.

The independent wrapper explicitly retains/waits for the WinExe process handle.
It writes receiver.log, start.json, receiver.json and exit evidence under ignored
`C:\rightpad-artifacts\receiver-runtime\` for future authorized new runs. The current legacy instance keeps its original logs; Status checks both old and new records. Status returns RuntimeLog, identity,
PID and UDP ownership. Stop requests the verified WPF window to close normally
before stopping the task/forcing only a verified residual. Use it with input idle;
forced termination cannot guarantee LEFT UP or final settings/log flush.
Ensure/Start/Stop/Status remain public modes; Run is scheduler-internal.

## Explicit development CLI

No arguments now means GUI. Protocol diagnostics must be explicitly selected:

```powershell
# Human-owned interactive console only; stop any listener first.
.\Rightpad.Receiver.exe --diagnostics --dev-log-dir C:\rightpad-artifacts\test-results\<date-task>\evidence\protocol
.\Rightpad.Receiver.exe --raw-mouse --sensitivity-x 5 --sensitivity-y 6 --tap-max-duration-ms 300 --tap-movement-threshold-px 8 --click-hold-ms 25 --double-tap-interval-ms 130 --dev-log-dir C:\rightpad-artifacts\test-results\<date-task>\evidence\raw
```

These modes reuse ReceiverRuntime without a WPF window. WinExe does not imply a
console: a parent console is attached when available for Ctrl+C, while diagnostics
are explicitly written to receiver.log. The default dev log directory is
`%LocalAppData%\rightpad\diagnostics`. Use a waiting process API when automating a
bounded dev run; do not rely on shell GUI-process wait/redirection behavior.
`--dev-settings-path <path>` optionally isolates GUI persistence for tests.
It is not a profile feature. Dev RAW options do not write user settings.

The dev CLI retains finite-positive gains/thresholds and positive int32 duration
values. GUI/JSON product ranges are sensitivity .1..30, duration 50..1500 ms,
threshold .5..100 px, hold 1..200 ms. Errors in dev runtime return nonzero;
GUI errors stop only the internal runtime and leave an Error/retry view.

## Frozen input behavior

[INPUT_PROTOCOL.md](../INPUT_PROTOCOL.md) is authoritative:
UDP 50000, version 2 only, DOWN=1/MOVE=2/UP=3, little-endian 20-byte header plus
16 bytes per sample. senderRunId is uint64 at offset 2, count/session/sequence
at offsets 10/12/16. DOWN/UP have one sample, MOVE has one or more. HEARTBEAT=4
is exactly 10 bytes (version/type/runId), sent once every 500 ms while foreground.
No CANCEL wire event, handshake, reorder buffer or generic reconnect framework.
The decoder rejects malformed lengths, version/events/counts and non-finite
coordinates; original sample order and uint64 nanoseconds are retained.

Sequence ordering is ordinary uint32 comparison across touch sessions:
first valid current-run Touch establishes baseline, greater is accepted, forward gaps accumulate
delta-1, equal is duplicate, lower is old. No wraparound support. Only accepted
packets enter motion/gesture. Remote addresses are diagnostics only, with no
sender locking or source authentication.

Unknown senderRunId switches only on fully validated HEARTBEAT/DOWN. A runtime-local
HashSet permanently retires previous IDs for that runtime. Switching clears input
and Touch sequence baseline; new sequence 0 is accepted without restarting WPF,
ReceiverRuntime or socket. Counters/settings survive. Retired packets cannot alter
presence, IP, sequence or output. Presence timeout preserves the sequence baseline;
subsequent orphan MOVE/UP can prove presence but cannot move/click until a new DOWN.

| Counter | Meaning |
|---|---|
| receivedPackets | All datagrams, including rejected and duplicate |
| invalidPackets | Rejected by decoder |
| acceptedPackets / acceptedSamples | Valid baseline/in-order/gap input |
| sequenceGapEstimate | Cumulative forward gaps, not final loss |
| duplicatePackets / oldPackets | Equal / lower than last accepted sequence |
| inputTimeouts | Once after each rearmed two-second accepted-input silence |
| heartbeatPackets | Valid current-run heartbeats; no Touch/sample/sequence contribution |
| outdatedRunPackets | Decoded datagrams from a retired run |
| presenceTimeouts | Once per current-run presence expiry, independently of inputTimeouts |

UI Hz uses counter deltas over real Stopwatch time, sampled at 5 Hz with an
approximately one-second history. This is received throughput, not hardware scan
rate or one-way latency. UI never dispatches per sample or locks input processing.

RAW: matching DOWN resets the baseline/residual without output; MOVE/UP samples
produce ordered absolute-position differences, fixed axis gain and truncation
toward zero with independent residuals. Final UP delta is processed; residual
is discarded at session end. Wrong/orphan sessions have no motion effect.
No sample merging, output ticker, clamping, synthetic split, acceleration or filter.
An unrepresentable int32 output stops the runtime.

Single Tap: each raw sample is tested relative to DOWN per axis (inclusive);
once outside either bound, the candidate stays rejected even if it returns.
Matching UP must also be within bounds and event-time duration nonnegative and
within the DOWN snapshot. A valid tap requests one LEFT DOWN then locally timed
LEFT UP. Overlapping requests are serialized with their own hold durations.
System timer scheduling can release later than requested. Motion is independent.

Double Tap Drag: a valid first tap still clicks immediately, with no double-tap wait.
One next DOWN within the inclusive 130 ms interval holds LEFT immediately, using
Android `TouchSample.TimestampNs`, not arrival time. Landing positions are unrestricted.
The drag contact has no tap duration/movement limit and uses unchanged RAW motion.
UP releases and rearms from that UP's Android `TouchSample.TimestampNs`, matching the
reference Moonlight `TrackpadContext`; a direct next DOWN within the inclusive interval
continues a drag chain without an intermediate Single Tap, even when the prior drag had
no MOVE. A replacement DOWN that ends a lost-UP drag does not rearm. An expired next
contact remains a normal tap candidate.
Input timeout is diagnostic only; heartbeat-backed stationary drag survives. Sender
change, presence timeout, Stop, Dispose and output failure clear input and release LEFT.
Debug/Release builds and 182/182 tests per configuration passed on 2026-09-12;
five native automatic scenarios and human A–E passed. The scoped Discovery receive-loop
fix tolerates only non-cancelled ConnectionReset (UDP 10054); other socket errors propagate.
Production rearm follow-up also passed two-/three-drag automatic chains and a 306 ms
negative. Human Raw Input recorded 35 direct rearm hits at 25.760–126.367 ms, a
longest nine-drag chain, balanced 138 DOWN / 138 UP and final neutral; the user felt
no perceptible subjective difference, so no interval or Android change was bundled.
The existing development log reports drag start/end/cleanup and first-UP-to-next-DOWN
nanoseconds. See [GESTURE_ENGINE.md](../GESTURE_ENGINE.md).

`--double-tap-interval-ms` requires `--raw-mouse` and an integer in 50–1000; the old
`--double-tap-interval` spelling is rejected. Older settings files missing the new
field load silently with 130; present invalid fields warn and fall back independently.
The next save persists the field and keeps existing user tuning.

Every SendInput call checks the actual inserted count and available Win32 error.
Failure stops input, clears pending clicks and best-effort releases LEFT UP.
Timer failures cancel idle receive too. Forced kill or persistent native failure
cannot guarantee release. Windows pointer settings and app behavior can still
affect output; rightpad never changes them automatically.

## Native and Android smoke

Run native checks in the current interactive user context, outside the restricted
Codex SendInput sandbox. The default test suite never calls native SendInput.

```powershell
dotnet run --project C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release --no-build -- --sendinput-smoke
dotnet run --project C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release --no-build -- --sendinput-button-smoke
dotnet run --project C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release --no-build -- --android-mouse-smoke
dotnet run --project C:\rightpad\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj -c Release --no-build -- --android-tap-smoke
```

Move smoke submits +8/-8 counts and checks inserted=1, not cursor displacement.
Button smoke uses an inert test window and validates native DOWN/UP. Android
mouse/tap checks own UDP 50000 for bounded 15/25-second runs, so stop the GUI
listener first. Start the unchanged phone app and inject a small swipe/tap after
the readiness signal. These verify plumbing, not human gaming feel.

For GUI E2E, `Rightpad.Receiver.Tests.exe --gui-android-smoke` uses the already-running GUI and an inert click target for a 10 px swipe and one tap. A test-only native hook verifies injected movement and exactly one LEFT DOWN/UP without stopping the Receiver. It owns no UDP listener. Android must be awake with rightpad foreground. Development touch_start/touch_end log lines also expose sender sequence and cumulative RAW/click counters.

For GUI E2E, use the independent launcher, edit real controls, verify settings
round-trip/default restoration, exercise GUI Stop/Start and inspect per-run
motion/button summaries. A small native UI Automation check needs no added
framework. Real-finger RAW and Single Tap human validation passed before WPF;
this UI migration still awaits user visual/live-tuning/feel acceptance.

After Android Sender restart or reinstall, keep the existing v2 WPF Receiver
running. Verify Disconnected/Connected, a new senderRunId and sequence 0 acceptance,
unchanged WPF PID/Runtime RunId, foreground Android, no Sender error/overflow,
UDP and native RAW/Single Tap. Pause/resume keeps the same Sender run and sequence.
Use the independent launcher if Windows itself needs to be started or updated.

## Implementation files

Phase 6C Controls adds separate `controls.x` / `SlideControlLRSettings` with
Left/Right/Up thresholds and Tap Hold/Long Press, defaulting to 12/3/2 dp and
25/400 ms. Registry ID 2 / kind 2 joins B ID 1 / kind 1. The common explicit Save
commits disk before publication and pushes one complete RPCT v2 snapshot:
36-byte header + 12-byte B + 14-byte X = 62 bytes. Failed Save never publishes.
Android uses an atomic runtime cache and per-DOWN snapshots; local B/X geometry,
30-byte GAMEPAD_STATE, dwell and haptics remain unchanged. See
[CONTROL_CONFIG_PROTOCOL.md](../CONTROL_CONFIG_PROTOCOL.md) for framing,
v1 transition, validation and actual GUI Save/XInput evidence.

- Existing decoder, packet models, statistics, UDP, motion, gesture, buttons and
  SendInput classes remain in Rightpad.Receiver.
- Runtime/ReceiverRuntime.cs owns runs; RuntimeStatsSnapshot is the UI read model.
- Settings contains immutable settings/store and explicit disk-first JSON Save.
- Startup contains the small HKCU Run access boundary and source-of-truth logic.
- App/MainWindow, the framework-provided WinForms NotifyIcon, five Views,
  NumericEditor and DarkTheme form the WPF surface.
- MainViewModel, SettingsViewModel, StartupViewModel and RuntimeStatsViewModel share page state.
- Existing tests remain, plus settings/runtime/settings-boundary regression files.

No right click, scroll, profiles/multi-device management, generic reconnect
frameworks, cloud/accounts/plugins, tray notifications, automatic updates,
graphs/log viewer, theme selector or custom title bar. The approved fixed Motion
engine, Virtual HID mouse, Xbox360 backend and explicit runtime controls are
implemented; this list does not describe them as future work.
