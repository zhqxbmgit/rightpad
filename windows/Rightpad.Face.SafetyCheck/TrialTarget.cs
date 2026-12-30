using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// The receiver supplies either a constructed observation or the identity of
// the one dedicated blank HWND. Face reports cannot select an input target.
internal readonly record struct TrialTarget(nint Window, int Process, long Created, bool OnDesktop,
    bool Foreground, bool Open, bool ModifiersClear)
{
    internal FaceStopReason Check(TrialTarget expected)
    {
        if (!OnDesktop) return FaceStopReason.DesktopLost;
        if (!Open || Window == 0 || Process <= 0 || Created <= 0 ||
            Window != expected.Window || Process != expected.Process || Created != expected.Created)
            return FaceStopReason.TargetClosed;
        return Foreground && ModifiersClear ? FaceStopReason.None : FaceStopReason.FocusLost;
    }
}

internal sealed class FirstTap
{
    internal const long DurationUs = 20_000_000;
    internal const int WidthMs = 25;
    private readonly TrialTarget target;
    private readonly Func<TrialTarget> observe;
    private long pressed, due = long.MaxValue;
    private long rested, revision;
    internal readonly Routes Approved;
    internal readonly RuntimeSettings Phone;
    internal BlankIdentity? Desktop { get; }
    internal TrialReadback? Window { get; }
    internal long LimitUs { get; }
    internal ModeKey Key => KeyMap.Get((Approved.Left ?? Approved.Right)!.Key);
    internal long Due => Volatile.Read(ref due);

    internal FirstTap(Routes routes, RuntimeSettings phone, TrialTarget target, Func<TrialTarget> observe,
        BlankIdentity? desktop = null, long limitUs = DurationUs, TrialReadback? window = null)
    {
        if (!routes.Valid || (routes.Left == null) == (routes.Right == null) ||
            (routes.Left ?? routes.Right) is not { Mode: Tap, TapMs: WidthMs,
                Key: { Kind: BindingKind.Keyboard, Key: [>= 'A' and <= 'Z'] } } ||
            !phone.IsProductValid || BindingReview.Find(phone, routes).Sum(d => d.Positions.Length)
                != BindingReview.Find(phone, null).Sum(d => d.Positions.Length) ||
            target.Check(target) != FaceStopReason.None || limitUs is <= 0 or > DurationUs ||
            desktop != null && (target!=desktop.Target || !desktop.Admit()))
            throw new InvalidOperationException("One unused letter, one eye and the blank trial target are required");
        Approved = routes;
        if (window!=null && !window.Bind(target,Key)) throw new InvalidOperationException("Wrong or reused window");
        Window=window;
        Phone = phone;
        Desktop = desktop;
        LimitUs = limitUs;
        this.target = target;
        this.observe = observe;
    }

    internal FaceStopReason TargetStatus()
    {
        try
        {
            if (Desktop!=null && Desktop.Observe().Check(target) is var lost && lost!=FaceStopReason.None) return lost;
            var cause=observe().Check(target);
            return cause!=FaceStopReason.None || Window==null ? cause : Window.Observe().Check(target);
        }
        catch { return FaceStopReason.TargetClosed; }
    }

    internal FaceStopReason Check(long now)
    {
        var cause=TargetStatus();
        if (cause!=FaceStopReason.None) return cause;
        return now>=Volatile.Read(ref due) ? FaceStopReason.SingleTapComplete : FaceStopReason.None;
    }

    // Wait only after the actual UP call has returned. A slow or missing
    // dispatcher cannot extend the original independent guard's deadline.
    internal async Task<bool> VerifyWindow(long until,CancellationToken stop)
    {
        if (Window==null) return false;
        while (Report.Micros()<until && TargetStatus()==FaceStopReason.None)
        {
            bool ready=Window.Released();
            await Task.Delay(2,stop);
            if (ready) return Report.Micros()<until && TargetStatus()==FaceStopReason.None && Window.Released();
        }
        return false;
    }

    // The trial starts with a post-arm, no-owner observation. Renewals of
    // the one accepted owner cannot start a second tap or extend the cutoff.
    internal bool Accept(Report report, long began)
    {
        if (report.Barrier) { rested = 0; revision = report.Revision; return true; }
        var owner = report.Left.Id != 0 ? report.Left : report.Right;
        if (owner == default)
        {
            if (report.Arrival > began && report.Revision == revision) rested = report.Arrival;
            return true;
        }
        if (pressed != 0) return owner.Id == pressed;
        if (rested == 0 || report.Arrival <= rested || owner.Since <= rested) return false;
        pressed = owner.Id;
        return true;
    }
    internal void Submitted(long at)
    {
        if (at > 0) Interlocked.CompareExchange(ref due, at + 1000 * WidthMs, long.MaxValue);
    }
}
