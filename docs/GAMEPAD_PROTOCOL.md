# 共享 Xbox 360 与左手接触协议

[协议目录](README.md#协议速查) · [共享输出与释放](INPUT_STATE_TRANSITIONS.md#共享输出) · [左手设置](RECEIVER_UI.md)

右手屏幕手柄状态用 type 5，三星接触用 type 11。两条序列独立。M、Ring、驾驶、攀爬的绑定由 Windows 解释。旧文中的 B/X 表示包含兼容字段的阶段，当前手机只有 B、M 和普通触控板。

## Left-hand contact stream (2026-11-26)

Both roles use the same Android package, discovery responder and UDP 50000.
On Android 12 and 13 (API 31–33), the App opens directly in left-hand mode.
The Back menu offers continue and exit. On Android 14 and later, a fresh
installation waits for role selection before discovery. An existing
right-hand layout selects the right-hand startup path on upgrade. Role choice
is local to the phone. Right-hand Settings and the left-hand system Back menu
allow changing it on Android 14 and later. In the Receiver's left-hand page,
Save selects Xbox A, B, X, Y, MOVE or a custom binding for the full-screen button. The default is
X. Each accepted face press keeps its binding until release. Page navigation is
independent of either phone's input.

The left-hand role sends only its contact stream after discovery. Each datagram
is 19 bytes, little-endian, with unsigned fields:

| Offset | Bytes | Value |
|---|---|---|
| 0 | 1 | Version 2 |
| 1 | 1 | Type 11, left-hand contact |
| 2 | 8 | Random sender run for this route |
| 10 | 4 | Serial, advancing for every new state or refresh |
| 14 | 4 | Contact number, incremented on DOWN |
| 18 | 1 | Idle (0), down (1), held refresh (2), end route (3), confirmed UP (4) |

Edges use three identical datagrams. The worker refreshes a held contact every
100 ms and idle presence every 500 ms. The receiver uses a separate left-hand
run, source address, uint32 serial window and 300 ms hold lease. It admits idle
or DOWN for a new run. A held refresh can sustain an admitted contact. After
expiry a new DOWN is needed to press again. Explicit retirement or replacement
releases the left contribution and fences that run. Idle presence expires after
two seconds. Backgrounding, target loss and role changes retire the old route.
As with other UDP edges, delivery of a short tap is best effort.

Receiver combines the left button with the existing right Screen Controls and
Mode contributions under the same device lock. A release affects only its source.
The right-hand presence, touch, feedback, relative mouse and type5 paths retain
their independent identities. The cross-language isolated fixture is available
via the Windows test executable's `--shared-phone-loopback <java> <jvm-tests-dir>`
after the Android host suite compiles the two production senders.

### Left-hand MOVE

The Receiver's **左手 → MOVE → MOVE 输出模式** setting selects the shared Xbox 360
left stick (default for existing files) or the shared HID keyboard's WASD keys.
Both use the same contact packets. The Receiver anchors its non-activating overlay at the real Windows cursor on
DOWN. The saved direction source applies at the next DOWN. The default uses the
difference in cumulative submitted mouse counts since DOWN, even if a game pins
the cursor. The system cursor option uses physical screen pixels from the anchor
and depends on actual cursor movement. The receiver samples at up to 60 Hz and
once more on confirmed UP. The mouse continues to receive its normal relative reports.
Beyond a radius of two counts or two physical pixels, stick mode writes a full-magnitude
direction (positive Y is up). Keyboard mode selects one of eight equal sectors.
Up, left, down and right hold W, A, S and D respectively. A diagonal holds its two
adjacent keys. Turning releases obsolete keys before pressing new ones. A key also
held by the other hand stays down until its final owner releases it.
Returning to the neutral circle after a selection centers the stick or releases
the movement keys while held. On UP it locks the last selected direction. A new
hold retains the old lock until a direction is selected or a stationary tap
releases it. Right-hand buttons and relative mouse continue independently.

The new left sender emits phase 4 for a normal UP and then immediately sends
the legacy idle edge for face-only receivers. Both edges carry the same contact
number and distinct advancing serials. Cancellation retires the run. Only an
UP matching an admitted, unexpired MOVE contact may lock it. A legacy idle
can release a face or cancel a selection, and idle heartbeats after a confirmed
UP preserve the lock. A lost hold lease, lost left presence, run retirement,
cursor failure, or switching away from MOVE clears the left contribution. Saving a
different output mode stops the previous movement and cancels a steering contact
on the receive loop. A fresh DOWN uses the new output mode.
Left-stick ownership returns to the right report when MOVE is neutral.
The saved face selection is preserved separately from the MOVE option.

### Left-hand Ring

The saved double-tap action selects either Ring or [FN](SCREEN_CONTROLS.md).
The following describes Ring. Ordinary custom buttons follow the face button timing.
For driving and climbing switches, a short first tap waits for the double-tap window.

- With **A, B, X or Y**, the first DOWN presses the face button immediately.
  Its matching UP releases it. If the first press lasted at most 300 ms and
  the next DOWN is within the double-tap interval, the second DOWN opens the
  Ring. The Ring consumes that whole contact, including its UP.
- With **MOVE**, both contacts must stay within the two-count neutral radius
  and last at most 300 ms each. The first UP stops movement immediately. The
  second confirmed UP opens the Ring. A direction sampled during either contact
  uses the ordinary MOVE selection and lock behavior.

The **左手双击间隔** setting on the **左手** page measures the gap from the first
UP to the second DOWN. The range is 50 to 1000 whole milliseconds, with 150 ms
by default. Save uses the existing `leftMoveDoubleTapIntervalMs` field and
applies the new interval to fresh pairs. An open Ring or a held slot can finish
normally. A contact gap, canceled or expired hold, invalid MOVE sample,
connection loss, saved purpose change, or opening the right Ring clears the
incomplete pair.

The slot editor is shared across left-hand purposes. A slot may be unbound
or select a keyboard key, Xbox action including stick directions, driving or climbing. The common Save persists
the slots, size and navigation mode under `leftRing`. Old standalone menu
settings keep their slots, size and saved face selection. The retired `enabled`
flag is removed on Save.

The left Ring anchors at the current system cursor and starts at its center.
The Receiver's left-hand page offers a choice of system cursor or relative
displacement. System cursor is the default for old settings and uses the actual
Windows position. Relative displacement starts at the anchor and uses mouse
counts submitted since opening, at one DIP per count. This can select a slot
while a game pins the Windows cursor. The Ring arrow and highlight follow the
chosen source. A successful Save applies the choice on the next opening, for
both face buttons and MOVE. Right Touch keeps sending ordinary mouse movement
through the selected Motion engine in either mode. A fresh left DOWN samples
the chosen source, closes the Ring and presses the selected binding. A matching
UP releases that binding.
Confirming within the inclusive 12 DIP center or on an unbound slot just closes
the Ring. The right-hand Mode Ring still selects by the system cursor.

The receiver grants menu ownership to the first hand to open it. The left
hand confirms its own slot. A fresh tap on the right touchpad also closes the
left Ring from any cursor position and sends the ordinary Windows left click.
The tap closes the menu without executing the highlighted slot. Tap duration
and movement use the receiver's normal right touchpad limits. A swipe
continues to navigate. A contact already in progress when the menu opens
cannot dismiss it. The following fresh contact starts ordinary right touchpad
input.
Right screen buttons keep contributing to the shared Xbox. Both hands can hold
the same output until its final owner releases it. Changing slots or size takes
effect on the next opening. Changing the saved left purpose, losing the left
lease or retiring its route clears the pending menu or held left action. Both
entries use the existing type 11 phases.

### Earlier two-source integration (2026-10-17)

At that stage, Receiver-local Mode contributes independently to the same
single Xbox360 device. Android type5 remains the original complete Screen
Controls state; Mode contact facts arrive in independent type8. Runtime unions
buttons and takes the maximum LT/RT values from the two contributions before
submitting. Releasing Mode does not remove B/X contributions and vice versa.
Type5 ordering, minimum dwell, FORCE_NEUTRAL and lease are unchanged; Mode has
its own lease and safety generation. See [MODE_CONTROL.md](MODE_CONTROL.md).

This approved extension carries generic full Xbox logical state on the existing
Android -> Windows UDP 50000 socket. Touch types 1/2/3 and heartbeat type 4 retain
every existing byte and all their admission/sequence semantics. There is no ACK,
new Android socket/thread or native ABI change in type5. Receiver Controls settings
and configuration sync are implemented separately in
[CONTROL_CONFIG_PROTOCOL.md](CONTROL_CONFIG_PROTOCOL.md), using the existing
workers/ports. Control and layout behavior is specified in
[SCREEN_CONTROLS.md](SCREEN_CONTROLS.md).

## Bounded startup readiness recovery (FIX-1, 2026-10-04)

Mouse creation and the ordinary Receiver/Touch/Discovery startup continue after
an unsuccessful initial Xbox360 create. Only native create status 8 with the exact
vendor error `Polar validation is unavailable; the one-device fallback is already
in use.` permits asynchronous startup recovery. The native wrapper exposes typed
status, native error, operation and `IsStartupReadinessTransient`; Runtime does
not parse a formatted exception message. Other create/ABI/load/license errors,
initial neutral/report failures and later SetState failures do not enter recovery.

Recovery waits a cancellable fixed 2 seconds between attempts. Its monotonic
deadline is 120 seconds from the initial attempt, with an independent hard cap of
60 recovery attempts. A wake at or beyond the deadline cannot begin a create;
with ideal 2-second timing this permits 59 recoveries before expiry. Expiry retains
the last actual error and leaves Mouse, Touch and Receiver running.

Each attempt belongs to one Run. GamepadGate reserves one create and protects
candidate installation, while native create runs outside that gate. Stop cancels
the delay, fences installation and joins any in-flight create before a new Run
can begin. A rejected candidate is disposed. Recovery installs a neutral backend
and releases only the startup submission-failure latch atomically with the
GamepadSessionProcessor gate, preserving sender authority and serial watermarks.
It does not replay an old held state; the next fresh state can submit normally.

While recovering, existing diagnostics show unavailable and the last create
error. Successful recovery clears that error and removes only recovered startup
failures from the current GamepadFailures health count, so RPST XBOX health can
become GOOD. Runtime output/cleanup failures remain failures. Original startup
attempt errors remain in `gamepad_unavailable`; `gamepad_backend` remains the
backend result. Minimal additional events are `gamepad_startup_retry`,
`gamepad_startup_recovered` and `gamepad_startup_retry_timeout`, carrying RunId,
attempt, elapsedMs, last error, identity and historical startup failure count.

This changes no wire bytes, Motion configuration, Android behavior, HKCU startup
or production Motion default. Deterministic fake-clock/factory tests validate
recovery and cancellation; natural cold-boot validation is still required.

## Exact wire format (unchanged)

All fields are little endian; datagram length must be exactly **30 bytes**.
The prior uncommitted 26-byte type5 format is superseded and rejected. Touch and
heartbeat formats are unchanged; Android and Receiver must be updated together.

| Offset | Bytes | Field |
|---:|---:|---|
| 0 | 1 | version = 2 |
| 1 | 1 | type = 5 (GAMEPAD_STATE) |
| 2 | 8 | uint64 senderRunId |
| 10 | 4 | uint32 gamepadSequence |
| 14 | 2 | uint16 logical buttons |
| 16 | 1 | uint8 leftTrigger |
| 17 | 1 | uint8 rightTrigger |
| 18 | 2 | int16 leftThumbX |
| 20 | 2 | int16 leftThumbY |
| 22 | 2 | int16 rightThumbX |
| 24 | 2 | int16 rightThumbY |
| 26 | 2 | uint16 minimumDwellMs |
| 28 | 1 | uint8 flags: bit0 = FORCE_NEUTRAL |
| 29 | 1 | uint8 reserved = 0 |

Unknown flag bits and nonzero reserved are rejected. Dwell uses the entire uint16
range (0..65535ms); Neutral must carry zero dwell. FORCE_NEUTRAL must carry a fully
Neutral state (including all analog fields), and bypasses dwell only after normal
authority and sequence validation. Stale/duplicate FORCE_NEUTRAL is still rejected.

Button bits are ABI-2 `XboxGamepadButtons`: A=bit0, B=bit1, X=bit2, Y=bit3,
Back=4, Start=5, Guide=6, LeftStick=7, RightStick=8, LeftShoulder=9,
RightShoulder=10, DpadUp=11, Down=12, Left=13, Right=14. Reserved bit15 is rejected;
unknown future bits require an explicit protocol revision. These are not XInput
wire masks. Both languages share a golden all-field byte vector in tests.
Every 64-bit senderRunId pattern (including zero) is valid; identity ownership is
checked after structural decoding. Triggers and axes use their entire integer ranges.

## Android state and scheduling

`GamepadState` is an immutable complete value. Definitions map logical control
actions to button contributions; `GamepadAggregator` unions contributions by ID.
Phase 3 analog values are all zero. `xbox.b.slide` maps BASE=B, SLIDE_UP=Y,
SLIDE_DOWN=A, NEUTRAL=none. Phase 6B adds `xbox.x.slide_lr`: BASE=X (logical
0x0004), LEFT=DpadLeft (0x2000), RIGHT=DpadRight (0x4000), UP=DpadUp (0x0800).
The existing native mapping yields XInput X=0x4000, D-pad Left=0x0004,
Right=0x0008 and Up=0x0001; axes remain zero. No packet, bit assignment, decoder,
ABI or native production change is needed. The packet/sender/receiver do not know
which control contributed these buttons.

One touch callback or gesture deadline is one aggregator transaction. This
preserves Phase 1's logical release-before-direction events but publishes a single
B -> Y/A and X -> D-pad full replacements. Each control releases only its own
stable-ID contribution; B+X or B+D-pad unions retain the other control's buttons.
Global safety cleanup cancels all controls then publishes FORCE_NEUTRAL.
The existing 25ms Tap pulse scheduler and Receiver dwell apply to X exactly as B.
Directions carry zero dwell and release normally on UP. LR config remains local
fixed defaults in Phase 6B; Phase 6C now supplies Receiver-owned RPCT v2 config
snapshotted at DOWN. This changes neither this 30-byte gamepad protocol nor dwell.

Gamepad ordering is independent of Touch ordering. Each state change consumes a
new uint32 gamepadSequence and requests three identical copies. A held non-Neutral
state refreshes approximately every 100ms with a new sequence and one copy.
Neutral does not refresh. Gamepad sequence wraps modulo 2^32; Touch's existing
non-wrapping behavior is unchanged.

The existing UdpTouchSender worker/socket/Route/runId are reused. A coalesced
latest-state slot is separate from the eight-entry Touch queue. Each worker pass
services at most one gamepad version, then one queued Touch packet; the poll wakes
on the earliest heartbeat/refresh/minimum-hold deadline or a gamepad transition.
Ordinary state changes can coalesce under congestion. Tap submissions preserve
one current pulse as described below; this remains best-effort UDP, with no pulse
replay queue or catch-up refresh burst.

### Local minimum wire hold (Phase 3.5)

`GamepadStateSubmission` carries full state, `minimumWireHoldMs` and a safety-Neutral
flag. Phase 3.6 also encodes these as minimumDwellMs and FORCE_NEUTRAL. A Tap
pressed transition supplies its gesture snapshot's TapHoldMs; long press, slide,
ordinary Neutral and refresh do not request a minimum hold. No button is special.

The coalesced sender retains at most one protected pulse. Even if ordinary logical
Neutral arrives before that pulse is sent, the worker sends the pressed version
first. Immediately after the first successful `DatagramSocket.send`, monotonic
`System.nanoTime()` starts its minimum hold. Later redundant copies do not restart
the hold. Ordinary Neutral is eligible only after that deadline. A failed first
send does not start the hold and may retry the same current pulse after 100ms,
without a busy loop or catch-up burst. Replacement/safety still supersedes it.

The existing worker polls until the earliest deadline and continues servicing
Touch during the hold. No sleep, new transport thread or socket is added. A generic
hold longer than the refresh interval keeps refreshing; deferred Neutral receives
a sequence newer than those refreshes. A new non-Neutral full state supersedes the
old pulse immediately, so Design A B-to-Y/A is unaffected. Stale send completion
cannot restore a canceled or replaced pulse.

Control cancel/stop, entering the editor and Activity pause request Neutral.
These safety Neutrals clear the pending hold even when logical Neutral was already
published. Foreground false, target/run replacement and close likewise bypass it.
Receiver disconnect/lease safety is unchanged and independent of Android's hold.
Safety submissions always encode FORCE_NEUTRAL, including when upgrading an
already queued ordinary Neutral. Retired-route and close Neutral also set the flag.
Foreground false prevents further held output/refresh but permits the final Neutral.
Target/run replacement retires the old state, resets gamepad sequence and starts
Neutral. A single old-route final-Neutral slot is the only allowed retired-route
traffic; ordinary Touch and held gamepad packets cannot use the old route.
Close requests a final best-effort Neutral; the same worker sends it and then
closes its socket. No UDP operation runs on Android's UI thread.
If a final packet is lost or an old route is unavailable, the receiver lease clears it.

## Receiver authority and lease

Type5 can never establish a sender or renew presence. Only existing valid
HEARTBEAT/DOWN admission establishes a run. Gamepad packets must match the current
connected presence's runId and source IPv4. Port is not an identity; Touch source
admission remains unchanged, with no authentication or first-sender locking.
A same-run source transition neutralizes gamepad state before adopting the source
already accepted by the Touch/heartbeat presence logic.

GamepadSessionProcessor owns its own serial watermark. `delta = uint32(new-old)`:
0 is duplicate; 1..0x7fffffff is newer; 0x80000000..0xffffffff is stale/ambiguous.
Duplicates, stale packets, invalid packets and rejected sources neither submit
HID state nor extend the lease. A valid newer full state renews the lease even
when its values are unchanged; unchanged values need no extra HID report.

A non-Neutral state expires after **300ms** without a newer valid sequence.
The independent maintenance task checks lease at intervals no longer than **40ms**
and wakes earlier for pending dwell deadlines; no MotionClock integration or WPF
polling is involved. Expiry requests Neutral and records
`gamepad_lease_expired` with the measured elapsed time. Timer scheduling adds
normal OS scheduling margin; this is not a hard real-time guarantee.

Lease expiry and same-run presence disconnect retain the sequence watermark, so
late duplicates/stale packets cannot restore a held state. An admitted new run
immediately neutralizes the old state and resets only gamepad sequence ownership.
Stop joins maintenance and neutralizes before backend disposal. Restart creates
a fresh processor/device. Cleanup leaves cancellation callback threads before
ReceiverRuntime joins the dedicated Motion writer.

Malformed type5 datagrams increment InvalidPackets. All datagrams still count
toward ReceivedPackets; gamepad traffic never changes Touch accepted-sample,
sequence, gap, duplicate or old counters. Phase-2 gamepad backend errors remain
separate from Runtime/mouse errors; its failure cleanup neutralizes/removes the
gamepad without stopping mouse input.

## Receiver minimum dwell (Phase 3.6)

The processor knows only full states and generic transport metadata, never Tap,
SlideControl or any button-specific rule. A non-Neutral state is submitted
immediately. Positive minimumDwellMs establishes a monotonic minimumDwellUntil;
an ordinary Neutral received before it is retained as the single pendingState.
At/after the deadline that Neutral is submitted even if no more UDP packets arrive.
Neutral received after the deadline is immediate. Dwell alone does not invent a
Neutral: without a received release the existing lease remains the safety limit.

Acceptance includes successful backend submission. The deadline is no earlier
than either receive-time + dwell or successful backend-completion-time + dwell,
so backend call time cannot consume the requested visible hold. It never adapts
to network jitter. Deadline arithmetic rounds fractional Stopwatch ticks upward.
The maintenance task waits with a capped SemaphoreSlim timeout, rounding wait
milliseconds upward and rechecking the monotonic deadline under the processor
lock on every wake. There is no busy wait, per-pulse thread or 1000Hz MotionClock use.
Normal timer/system scheduling can make release late; it cannot authorize an
early ordinary release.

A newer non-Neutral full state immediately cancels pending Neutral and uses its
own dwell. A zero-dwell same-state refresh renews the lease without clearing or
restarting the original minimum. A positive dwell on a newer same-state packet
starts a new constraint. Pending Neutral consumes its sequence on receipt; stale,
duplicate and half-range ambiguous packets cannot modify it. A later valid packet
can supersede it, including uint32 wrap under the existing serial arithmetic.

FORCE_NEUTRAL, presence/run/source change, lease expiry, Stop and Dispose clear
pending/deadline before releasing immediately. Restart stops the old processor
and creates a fresh one. Timer wakes cannot replay an old state after cancellation
or failure. All state/output/deadline changes share the existing processor lock.

Diagnostics distinguish `gamepad_received` (valid packet receive timestamp and
metadata) from `gamepad_output` (successful backend submission start/completion).
These are host API timestamps, not an instrumented hardware report timestamp.

## Verification boundary

Automated tests cover wire, serial wrap, authority, coalescing, refresh, idle lease,
restart and output failure isolation. Real XInput verification uses the installed
Android controls and the production Receiver. ADB injection proves the functional
path only; it is not human game-feel or latency-quality evidence.

The logical Tap lifetime and Phase 3.5 minimum socket-send spacing remain on
Android. Phase 3.6 additionally transmits generic minimum dwell and protects its
Receiver output locally. Successful socket-send completion is not a NIC
transmission or remote delivery timestamp. Verification separately records logical,
send, valid receive, backend output and XInput timing; no shared clock is assumed.

### Historical Phase 3.5 evidence (before Receiver dwell)

On 2026-09-19, all eight 25ms Tap trials had successful-send spacing >=25ms, but
seven XInput pulses were compressed to 8-15ms. Maximum XInput polling gap was
0.861ms. XInput tracked Receiver valid-receive spacing within that gap, while
send/receive spacing differed substantially. The sender scheduling requirement
passed; the Phase 3.5 end-to-end timing acceptance **was BLOCKED**. This evidence
does not isolate the remaining variation to a particular network/OS component.
No extra padding, Receiver scheduler, wire change or Motion change was introduced.

| Tap | Logical ms | Successful-send ms | Valid-receive ms | XInput ms |
| --- | ---: | ---: | ---: | ---: |
| 1 | 25.413 | 25.593 | 10.284 | 10.386 |
| 2 | 25.662 | 25.881 | 14.201 | 14.144 |
| 3 | 24.968 | 25.515 | 8.566 | 8.143 |
| 4 | 26.043 | 26.291 | 14.597 | 14.688 |
| 5 | 25.006 | 25.574 | 13.766 | 13.970 |
| 6 | 25.173 | 25.538 | 14.660 | 14.591 |
| 7 | 25.517 | 25.970 | 26.044 | 26.278 |
| 8 | 25.534 | 25.726 | 14.053 | 13.683 |

Ignored evidence lives in `windows/test-results/gamepad-phase35/`: `tap-timing.json`
contains raw monotonic timestamps and correlated sequences; `android-e2e.txt`,
`receiver-e2e.txt`, `xinput-transitions.json` and `xinput-e2e.txt` preserve source
records. The E2E harness's PASS lines assert state transitions and regressions,
not the failed wire-to-XInput timing acceptance; `Correlate.ps1` checks that separately.

### Phase 3.6 acceptance, 2026-09-19

Eight real Android taps through the production libvirtualhid Xbox360 Receiver
passed: successful sender spacing, conservative backend hold (B completion to
Neutral submission start), and observed XInput duration were all >=25ms. Receive
spacing was still only 15.108..20.800ms; local dwell protected output despite that
compression. XInput polling max gap was 0.814ms. Timer scheduling produced positive
overshoot up to approximately 15.4ms; this is not hard-real-time 25.000ms output.

Times below are milliseconds. Receive columns share the first B receive as zero;
HID duration is between successful backend submission completions, not a hardware
timestamp. Absolute monotonic timestamps, both backend call boundaries and sequence
correlation are saved in `windows/test-results/gamepad-phase36/tap-timing.json`.

| Tap | Logical | Send interval | B receive | Neutral receive | HID duration | XInput duration |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 25.505 | 25.710 | 0.000 | 16.173 | 29.989 | 29.834 |
| 2 | 25.255 | 25.699 | 266.851 | 287.017 | 26.799 | 26.453 |
| 3 | 25.349 | 25.732 | 522.568 | 537.981 | 36.948 | 36.715 |
| 4 | 24.831 | 25.679 | 783.120 | 799.068 | 40.028 | 40.322 |
| 5 | 24.506 | 25.681 | 1040.065 | 1057.088 | 33.007 | 32.912 |
| 6 | 24.994 | 25.813 | 1295.495 | 1316.295 | 40.259 | 40.430 |
| 7 | 25.813 | 26.553 | 1569.191 | 1584.299 | 29.262 | 29.285 |
| 8 | 25.341 | 25.643 | 1826.489 | 1843.914 | 32.212 | 32.499 |

Debug and Release each passed 502/502 tests (489 existing cases plus 13 dwell
cases), including deterministic early/late release, full-state replacement,
safety, serial ordering/wrap, backend-call duration and real idle UDP release.
Android JVM tests passed, including 97 gamepad checks and 49 control tests; device
instrumentation passed 49 checks including actual ACTION_CANCEL. Its force Neutral
reached backend completion 0.351ms after valid receive. Long press >1.3s, both
slides, both Design A replacements, lease (322.962ms), mouse move, single click and
click haptic passed through the production path.

Receiver was independently restarted from PID 26892 to 10080, then stayed at
PID 10080 / Runtime RunId 1 through Android deployment and sender recovery.
MainActivity foreground, Connected, new sender admission/Touch sequence zero,
unchanged settings/layout and zero mouse/gamepad output failures were verified.
Evidence and repeatable observer scripts are in the ignored Phase 3.6 directory.

### Phase 5A fresh integration recheck, 2026-09-19

The protocol/production implementation was unchanged in this audit. All 511
Windows tests passed in both Debug and isolated Release, including the Phase 3/3.6
sequence, lease, deadline, replacement and safety regressions. New observations
from the production Xbox360 controller, XInput slot 0, are shown below (ms).
Receiver times are relative to the first valid B receive; HID duration measures
backend completion to completion, not a hardware timestamp.

| Tap | Logical | Send interval | B receive | Neutral receive | HID duration | XInput duration |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 24.959 | 25.671 | 0.000 | 12.004 | 29.604 | 29.560 |
| 2 | 25.714 | 25.558 | 260.367 | 276.902 | 34.338 | 34.369 |
| 3 | 26.089 | 25.566 | 530.154 | 544.185 | 28.557 | 28.295 |
| 4 | 24.323 | 25.600 | 786.018 | 812.035 | 26.063 | 26.035 |
| 5 | 25.483 | 25.585 | 1055.844 | 1071.295 | 32.873 | 32.784 |
| 6 | 25.001 | 25.547 | 1301.847 | 1328.232 | 26.452 | 26.126 |
| 7 | 25.217 | 25.623 | 1577.167 | 1591.258 | 39.375 | 39.819 |
| 8 | 25.113 | 25.559 | 1838.437 | 1855.529 | 26.861 | 26.637 |

All eight successful-send intervals, conservative backend holds (B completion to
Neutral submission start), and observed XInput holds were >=25 ms. Polling max gap
was 1.724 ms. LongPress 1.312 s, both slides, both immediate Design A replacements,
ACTION_CANCEL instrumentation, lease release at 324.493 ms from last accepted
state, mouse move/click and Android click haptic passed. No 8–15 ms XInput pulse
was observed. This permits positive timer/sampling overshoot; it does not claim
25.000 ms precision. Exact unrounded data and raw timestamps are in ignored
`windows/test-results/gamepad-phase5a/tap-timing.json`.

See [SCREEN_CONTROLS.md](SCREEN_CONTROLS.md) for the safety audit and
**MANUAL HUMAN ACCEPTANCE REQUIRED** checklist. Functional automation does not
establish real-finger/game feel or simultaneous Leftpad coexistence.
