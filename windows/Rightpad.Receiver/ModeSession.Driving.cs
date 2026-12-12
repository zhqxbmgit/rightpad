using System.Diagnostics;
using System.Net;

namespace Rightpad.Receiver;

internal sealed partial class ModeSession
{
    private readonly record struct SteeringContact(uint Session, uint Down, float Origin, float Density);
    private readonly long[] drivingQueries = new long[8];
    private int queryIndex;
    private ulong drivingCookie;
    private long lastQuery, lastReport;
    private DrivingContactReport contactReport;
    // Current is published before this session receives its settings callback.
    // Use only the configuration admitted under gate for both the axis and scaling.
    private RuntimeSettings drivingConfiguration = RuntimeSettings.Default;
    private bool drivingConfigured, driving, ownsSteeringAxis;
    private long? pendingDriving;
    private bool DrivingOrPending => driving || pendingDriving.HasValue;
    private int drivingKeyboardGeneration;
    private SteeringContact? steeringContact;
    private uint? rawWatermark, drivingFence;
    private short steeringValue;
    private readonly Func<short?, bool>? steeringAxis;
    internal Action? DrivingBoundary { get; set; }
    internal bool DrivingActive { get { lock (gate) return driving; } }
    private static readonly ModeKey steerLeft = ModeKeys.All.Single(k => k.Kind == ModeBindingKind.Keyboard && k.Id == "A");
    private static readonly ModeKey steerRight = ModeKeys.All.Single(k => k.Kind == ModeBindingKind.Keyboard && k.Id == "D");

    private static bool HasDrivingSlot(ModeMenuSlots slots) =>
        Enumerable.Range(0, 6).Any(i => slots[i].Kind == ModeBindingKind.Driving);

    private void ConfigureDriving(RuntimeSettings next)
    {
        var old = drivingConfiguration;
        if (old.Driving != next.Driving || old.ModeControl.Purpose != next.ModeControl.Purpose ||
            old.ModeControl.Kind != next.ModeControl.Kind || old.ModeControl.Gesture != next.ModeControl.Gesture ||
            old.ModeControl.Slots != next.ModeControl.Slots || old.LeftPurpose != next.LeftPurpose ||
            old.LeftCustomBinding != next.LeftCustomBinding || old.LeftRing.Slots != next.LeftRing.Slots ||
            old.LeftDoubleTapAction != next.LeftDoubleTapAction)
        {
            EndDriving("configuration");
            delayedLeftSwitch = null;
        }
        drivingConfiguration = next;
        var m = next.ModeControl;
        drivingConfigured = (next.LeftPurpose == LeftPurpose.Custom && next.LeftCustomBinding.Kind == ModeBindingKind.Driving) ||
            (next.LeftDoubleTapAction == LeftDoubleTapAction.Ring && HasDrivingSlot(next.LeftRing.Slots)) ||
            (m.Purpose switch {
                ModePurpose.SingleBinding => m.Kind == ModeBindingKind.Driving,
                ModePurpose.ShortcutMenu => HasDrivingSlot(m.Slots),
                ModePurpose.GestureBinding => Enumerable.Range(0, 3).Any(i => m.Gesture[i].Kind == ModeBindingKind.Driving) ||
                    (m.Gesture.Second.Menu && HasDrivingSlot(m.Slots)),
                _ => false
            });
    }

    private void ResetDrivingPeer()
    {
        EndDriving("peer");
        drivingCookie = (ulong)Interlocked.Increment(ref generationSource);
        lastQuery = lastReport = 0;
        Array.Clear(drivingQueries);
        rawWatermark = drivingFence = null;
        contactReport = default;
        delayedLeftSwitch = null;
    }

    private static bool FreshReport(long stamp, long now) =>
        stamp > 0 && now >= stamp && Stopwatch.GetElapsedTime(stamp, now) < Lease;

    private void PollDriving(long now)
    {
        if (!drivingConfigured || !presence.Connected || presence.RunId is not ulong run || presence.RemoteIp == null) return;
        long interval = Stopwatch.Frequency / (DrivingOrPending ? 10 : 3);
        if (lastQuery != 0 && now - lastQuery < interval) return;
        lastQuery = Math.Max(1, now);
        drivingQueries[queryIndex] = lastQuery;
        queryIndex = (queryIndex + 1) % drivingQueries.Length;
        send(IPAddress.Parse(presence.RemoteIp), DrivingContactProtocol.Query(run, drivingCookie, lastQuery));
    }

    internal void ObserveDriving(DrivingContactReport report, IPAddress source, long now)
    {
        lock (gate)
        {
            if (stopped || !drivingConfigured || !presence.IsConnectedSender(report.Run, source) ||
                report.Cookie != drivingCookie || report.Stamp <= lastReport ||
                !FreshReport(report.Stamp, now) || !drivingQueries.Contains(report.Stamp)) return;
            if (contactReport.Phase != 0 && (report.Phase == 0 || report.Sequence < contactReport.Sequence ||
                (report.Sequence == contactReport.Sequence && (report.Session != contactReport.Session || report.Phase != contactReport.Phase)))) return;
            if (driving && !FreshReport(lastReport, now)) EndDriving("report_timeout");
            lastReport = report.Stamp;
            contactReport = report;
            if (pendingDriving is long until)
            {
                if (now >= until) EndDriving("sync_timeout");
                else ActivateDriving();
            }
            if (steeringContact is { } contact && report.Phase != 0 && report.Sequence >= contact.Down &&
                (report.Phase == 2 || report.Session != contact.Session || report.Sequence > contact.Down))
                CenterSteering();
            if (driving && report.Phase == 2) FenceThrough(report.Sequence);
            else if (driving && report.Phase == 1 && report.Sequence > 0) FenceThrough(report.Sequence - 1);
        }
    }

    private void FenceThrough(uint sequence)
    {
        if (drivingFence == null || sequence > drivingFence) drivingFence = sequence;
    }
    private void FenceDrivingContact()
    {
        if (rawWatermark is uint raw) FenceThrough(raw);
        if (contactReport.Phase != 0) FenceThrough(contactReport.Sequence);
        freshTouch = true;
    }

    private void ToggleDriving()
    {
        if (DrivingOrPending) { EndDriving("switch"); return; }
        if (stopped || !drivingConfigured || !presence.Connected) return;
        if (climbMode) Reset(ResetReason.DrivingSwitch);
        long now = clock();
        ClearDrivingInput();
        if (FreshReport(lastReport, now)) ActivateDriving();
        else
        {
            pendingDriving = now + (long)(Lease.TotalSeconds * Stopwatch.Frequency);
            PollDriving(now);
        }
    }

    private void ActivateDriving()
    {
        pendingDriving = null;
        FenceDrivingContact();
        driving = true;
        drivingKeyboardGeneration = keyboardGeneration;
        if (drivingConfiguration.Driving.Output == DrivingOutput.XboxLeftStickX)
        {
            ownsSteeringAxis = true;
            if (!TrySteering(0, true)) return;
        }
        log?.Invoke("driving: active");
    }

    private void ClearDrivingInput()
    {
        if (aimOwnsMotion) Reset(ResetReason.DrivingAimConflict);
        FenceDrivingContact();
        DrivingBoundary?.Invoke();
    }

    private void EndDriving(string reason)
    {
        if (!DrivingOrPending) return;
        driving = false;
        pendingDriving = null;
        steeringContact = null;
        try
        {
            if (ownsSteeringAxis)
            {
                if (steeringAxis?.Invoke(null) != true) log?.Invoke("driving_release_error: Xbox 转向输出不可用");
            }
            else if (steeringValue != 0) SetKeyboard(steeringValue < 0 ? steerLeft : steerRight, false, KeyboardOwner.Driving);
        }
        catch (Exception e) { log?.Invoke("driving_release_error: " + e.Message); }
        ownsSteeringAxis = false;
        steeringValue = 0;
        ClearDrivingInput();
        log?.Invoke("driving: inactive reason=" + reason);
    }

    private bool TrySteering(short next, bool force = false)
    {
        if (!force && next == steeringValue) return true;
        try
        {
            if (ownsSteeringAxis)
            {
                if (steeringAxis?.Invoke(next) != true) throw new IOException("Xbox 转向输出不可用");
            }
            else
            {
                if (steeringValue != 0) SetKeyboard(steeringValue < 0 ? steerLeft : steerRight, false, KeyboardOwner.Driving);
                if (next != 0) SetKeyboard(next < 0 ? steerLeft : steerRight, true, KeyboardOwner.Driving);
            }
            steeringValue = next;
            return true;
        }
        catch (Exception e)
        {
            log?.Invoke("driving_output_error: " + e.Message);
            EndDriving("output_error");
            return false;
        }
    }

    private void PauseSteeringForMenu()
    {
        if (!driving) return;
        CenterSteering();
        FenceDrivingContact();
    }

    private void CenterSteering()
    {
        steeringContact = null;
        if (driving) TrySteering(0);
    }

    private void DriveTouch(TouchPacket packet)
    {
        var h = packet.Header;
        if (drivingFence is uint floor && h.Sequence <= floor) return;
        if (h.EventType == TouchEventType.Down)
        {
            CenterSteering();
            if (driving) steeringContact = new(h.SessionId, h.Sequence, packet.Samples[0].X, contactReport.Density);
            return;
        }
        if (steeringContact is not { } c) return;
        if (c.Session != h.SessionId)
        {
            CenterSteering();
            return;
        }
        if (h.EventType == TouchEventType.Up) { FenceThrough(h.Sequence); CenterSteering(); return; }
        var config = drivingConfiguration.Driving;
        double dx = ((double)packet.Samples[^1].X - c.Origin) / c.Density;
        double travel = Math.Abs(dx) - config.DeadZoneDp;
        short value = 0;
        if (travel > 0)
        {
            if (!ownsSteeringAxis) value = (short)Math.Sign(dx);
            else
            {
                double fraction = Math.Min(1, travel / (config.FullTravelDp - config.DeadZoneDp));
                value = (short)Math.Round(fraction * (dx < 0 ? short.MinValue : short.MaxValue), MidpointRounding.AwayFromZero);
            }
        }
        TrySteering(value);
    }

    private void MaintainDriving(long now)
    {
        if (pendingDriving is long until && now >= until) EndDriving("sync_timeout");
        if (driving && (!FreshReport(lastReport, now) || (ownsSteeringAxis ? !gamepadReady() : drivingKeyboardGeneration != keyboardGeneration)))
            EndDriving("lease_or_output");
        PollDriving(now);
    }
}
