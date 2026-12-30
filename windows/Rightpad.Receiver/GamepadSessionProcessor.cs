using System.Diagnostics;
using System.Net;

namespace Rightpad.Receiver;

internal readonly record struct GamepadSessionStats(long Accepted, long Duplicates, long Stale, long Rejected, long LeaseExpirations);

/// <summary>Independent full-state ordering, minimum dwell and lease. No gesture or Motion ownership.</summary>
internal sealed class GamepadSessionProcessor(Func<XboxGamepadState, bool> submit, Action<string>? log = null,
    Func<long>? timestamp = null)
{
    public static readonly TimeSpan Lease = TimeSpan.FromMilliseconds(300);
    public static readonly TimeSpan MaintenancePeriod = TimeSpan.FromMilliseconds(40);
    private readonly object gate = new();
    private SenderPresence authority = new();
    private uint? sequence;
    private XboxGamepadState state;
    private long refreshedAt;
    private long minimumDwellUntil;
    private XboxGamepadState? pendingState;
    private readonly SemaphoreSlim deadlineChanged = new(0, 1);
    private readonly Func<long> clock = timestamp ?? Stopwatch.GetTimestamp;
    private bool failed, stopped;
    private bool inputModal, awaitingNeutral, climbLayer;
    private bool? screenContactFn;
#if FACE_OUTPUT_CHECK
    private PhoneCheckpoint? resume;
    private bool needRelease;
    internal uint? LastSerial { get { lock (gate) return sequence; } }
    internal void ResumePhones(PhoneCheckpoint checkpoint)
    {
        resume = checkpoint;
        needRelease = true;
    }
#endif
    internal void SetClimbLayer(bool active)
    {
        lock (gate)
        {
            if (climbLayer == active) return;
            // A committed B action can keep refreshing after either transition.
            // Wait for its actual release, except when only minimum dwell remains.
            awaitingNeutral |= screenContactFn.HasValue;
            screenContactFn = null;
            climbLayer = active;
            Neutral(active ? "climb_enter" : "climb_exit");
        }
    }

    internal void SetInputModal(bool active)
    {
        lock(gate) {
            if(active) awaitingNeutral=state!=XboxGamepadState.Neutral;
            screenContactFn = null;
            inputModal=active;Neutral(active?"menu_enter":"menu_exit");
        }
    }
    private GamepadSessionStats stats;
    public GamepadSessionStats Stats { get { lock (gate) return stats; } }
    internal XboxGamepadState State { get { lock (gate) return state; } }

    public void UpdatePresence(SenderPresence presence)
    {
        lock (gate)
        {
            bool newRun = authority.RunId != presence.RunId;
            if (newRun || !presence.Connected || authority.RemoteIp != presence.RemoteIp)
            {
                if (climbLayer && screenContactFn.HasValue) awaitingNeutral = true;
                screenContactFn = null;
                Neutral("presence_change");
            }
            if (newRun) {sequence = null;awaitingNeutral=false;}
#if FACE_OUTPUT_CHECK
            if (newRun && resume != null)
            {
                sequence = presence.RunId == resume.Right ? resume.Pad : null;
                needRelease = true;
            }
#endif
            // Disconnect/reconnect of the same run retains its watermark: late duplicates cannot re-press.
            authority = presence;
        }
    }
    public bool Process(GamepadStatePacket packet, IPAddress source, long now, bool fnActive = false)
    {
        lock (gate)
        {
            CheckLeaseLocked(now);
            if (stopped || failed || !authority.IsConnectedSender(packet.SenderRunId, source))
            { stats = stats with { Rejected = stats.Rejected + 1 }; return false; }
            if (sequence is uint previous)
            {
                uint delta = unchecked(packet.Sequence - previous);
                if (delta == 0) { stats = stats with { Duplicates = stats.Duplicates + 1 }; return false; }
                // Serial-number arithmetic: exactly half the range is ambiguous and rejected too.
                if (delta >= 0x80000000U) { stats = stats with { Stale = stats.Stale + 1 }; return false; }
            }
            sequence = packet.Sequence;
            refreshedAt = now;
#if FACE_OUTPUT_CHECK
            // A 100ms Android refresh and a new held B have the same shape.
            // A heartbeat or silence cannot prove release. Consume serials
            // until a real ordered neutral, independently of touch and Mode.
            if (needRelease)
            {
                if (packet.State == XboxGamepadState.Neutral) needRelease = false;
                return true;
            }
#endif
            // Consume serials while modal. A refresh of a pre-menu held B/X state
            // cannot revive it after closing; require a new neutral boundary first.
            if(inputModal || awaitingNeutral) {
                if(inputModal) awaitingNeutral=packet.State!=XboxGamepadState.Neutral;
                else if(packet.State==XboxGamepadState.Neutral) awaitingNeutral=false;
                Neutral("input_modal");return !failed;
            }
            stats = stats with { Accepted = stats.Accepted + 1 };
            log?.Invoke($"gamepad_received: senderRunId={packet.SenderRunId:X16} sequence={packet.Sequence} buttons={(ushort)packet.State.Buttons} minimumDwellMs={packet.MinimumDwellMs} forceNeutral={packet.ForceNeutral} atTicks={now}");
            if (packet.ForceNeutral) { screenContactFn = null; Neutral("force_neutral"); return !failed; }
            var next = MapScreenState(packet.State, fnActive);
            if (next == XboxGamepadState.Neutral && now < minimumDwellUntil)
            {
                pendingState = next;
                WakeDeadline();
                return true;
            }
            pendingState = null;
            // Zero-dwell same-state refresh renews the lease, not the original dwell deadline.
            // A changed state or a new explicit dwell replaces the previous constraint.
            if (next != state || packet.MinimumDwellMs != 0)
                minimumDwellUntil = now + (long)Math.Ceiling(packet.MinimumDwellMs * (double)Stopwatch.Frequency / 1000);
            if (next == XboxGamepadState.Neutral) minimumDwellUntil = 0;
            WakeDeadline();
            if (next != state && !Output(next)) return false;
            if (packet.MinimumDwellMs != 0)
            {
                // Acceptance includes successful backend submission. Backend call time must not
                // consume the requested visible dwell; this also enforces the receive-time bound.
                minimumDwellUntil = Math.Max(minimumDwellUntil, clock() +
                    (long)Math.Ceiling(packet.MinimumDwellMs * (double)Stopwatch.Frequency / 1000));
                WakeDeadline();
            }
            return true;
        }
    }
    private XboxGamepadState MapScreenState(XboxGamepadState raw, bool fnActive)
    {
        // The phone reports B's first committed action, possible slide takeover, then neutral.
        // Lock the layer across refreshes and takeover, independent of deferred HID release.
        const XboxGamepadButtons bActions = XboxGamepadButtons.B | XboxGamepadButtons.Y | XboxGamepadButtons.A;
        var actions = raw.Buttons & bActions;
        if (actions == 0) { screenContactFn = null; return raw; }
        screenContactFn ??= fnActive;
        var buttons = raw.Buttons & ~bActions;
        if (climbLayer)
        {
            // The existing B recognizer commits one of B, Y or A. Map the
            // complete vector so a slide takeover cannot leave right held.
            short x = actions == XboxGamepadButtons.B ? short.MaxValue : (short)0;
            short y = actions switch
            {
                XboxGamepadButtons.Y => short.MaxValue,
                XboxGamepadButtons.A => short.MinValue,
                _ => 0
            };
            return raw with { Buttons = buttons, LeftThumbX = x, LeftThumbY = y };
        }
        if (!screenContactFn.Value) return raw;
        if ((actions & XboxGamepadButtons.B) != 0) buttons |= XboxGamepadButtons.RightShoulder;
        if ((actions & XboxGamepadButtons.Y) != 0) buttons |= XboxGamepadButtons.DpadUp;
        if ((actions & XboxGamepadButtons.A) != 0) buttons |= XboxGamepadButtons.DpadDown;
        return raw with { Buttons = buttons };
    }
    private bool Output(XboxGamepadState next)
    {
        long submittedAt = clock();
        try {
            if (submit(next)) {
                state = next;
                log?.Invoke($"gamepad_output: senderRunId={authority.RunId:X16} sequence={sequence} buttons={(ushort)next.Buttons} submittedAtTicks={submittedAt} completedAtTicks={clock()}");
                return true;
            }
        }
        catch (Exception e) { log?.Invoke($"gamepad_processor_error: {e.Message}"); }
        failed = true;
        state = XboxGamepadState.Neutral;
        ClearDwell();
        // Phase-2 backend handles ambiguous report failure by neutralizing and destroying its device.
        log?.Invoke("gamepad_processor_unavailable");
        return false;
    }
    public void CheckLease(long now) { lock (gate) CheckLeaseLocked(now); }
    internal void CheckDeadlines(long now)
    {
        lock (gate)
        {
            CheckLeaseLocked(now); // Safety always wins over an ordinary deferred release.
            if (!stopped && !failed && pendingState.HasValue && now >= minimumDwellUntil)
                Neutral("minimum_dwell_complete");
        }
    }
    private void WakeDeadline() { if (deadlineChanged.CurrentCount == 0) deadlineChanged.Release(); }
    private void ClearDwell() { pendingState = null; minimumDwellUntil = 0; WakeDeadline(); }
    private void CheckLeaseLocked(long now)
    {
        if (state == XboxGamepadState.Neutral || Stopwatch.GetElapsedTime(refreshedAt, now) < Lease) return;
        stats = stats with { LeaseExpirations = stats.LeaseExpirations + 1 };
        log?.Invoke($"gamepad_lease_expired: sequence={sequence} elapsedMs={Stopwatch.GetElapsedTime(refreshedAt, now).TotalMilliseconds:F3}");
        Neutral("lease_expired"); // Keep sequence: an expired duplicate cannot revive a held state.
    }
    private void Neutral(string reason)
    {
        ClearDwell();
        if (state == XboxGamepadState.Neutral) return;
        Output(XboxGamepadState.Neutral);
        state = XboxGamepadState.Neutral;
        log?.Invoke($"gamepad_neutral: reason={reason}");
    }
    public void Stop()
    {
        lock (gate) { stopped = true; Neutral("stop"); }
    }
    // Only a recovered startup create may reopen this latch. Never replay an old held state,
    // reset sender authority/sequence, or reopen a backend after a runtime output failure.
    internal bool StartupBackendRecovered(Func<bool> install)
    {
        lock (gate)
        {
            if (stopped || !install()) return false;
            failed = false;
            screenContactFn = null;
            state = XboxGamepadState.Neutral;
            ClearDwell();
            return true;
        }
    }
    public async Task MaintainAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int waitMs;
                lock (gate)
                {
                    if (stopped) return;
                    long now = clock();
                    CheckDeadlines(now);
                    // Ceiling avoids truncating a fractional millisecond into an early/busy wake.
                    // Every wake rechecks monotonic time; timer imprecision never permits early output.
                    waitMs = pendingState.HasValue
                        ? (int)Math.Clamp(Math.Ceiling((minimumDwellUntil - now) * 1000.0 / Stopwatch.Frequency), 1, MaintenancePeriod.TotalMilliseconds)
                        : (int)MaintenancePeriod.TotalMilliseconds;
                }
                await deadlineChanged.WaitAsync(waitMs, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }
}
