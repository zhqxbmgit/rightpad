using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

// In this build only. The cropper's coarse range used to stay centred on
// frame one forever. The session's own (stricter) lock is NOT changed here.
internal sealed partial class BlinkGuard
{
    private Observation start;
    private long end;
    private int count;

#if DESK_CHECK
    internal bool Baseline { get; set; }
    internal int Rebased { get; private set; }
    internal int Discarded { get; private set; }
#endif

    private void ResetRange()
    {
        start = default;
        end = 0;
        count = 0;
    }

    // Run before the coarse gate, using the PREVIOUS frame only if the
    // session actually accepted it. Never slide an anchor through a gap.
    internal void RefreshRange(Ticket incoming, ref Position? origin)
    {
#if DESK_CHECK
        if (Baseline) return;
#endif
        var s = session.BlinkBoundary(incoming);
        var last = offered;
        if (!s.Fresh || !s.Eligible || s.Pending || !s.Locked.Valid || origin == null ||
            s.At != last.Key.ArrivalUs || s.Locked != last.Eyes || s.At <= end ||
            incoming.ArrivalUs - s.At >= Ticket.Deadline || last.Head is not {} h ||
            !Usable(last.Eyes,h))
        {
            ResetRange();
            return;
        }
        // Consecutive settled samples, with agreement away from the eyelids.
        if (count == 0 || s.At-end >= Ticket.Deadline ||
            !Quiet(start,last))
        {
            start = last;
            count = 1;
        }
        else count++;
        end = s.At;
        if (count < 3 || end - start.Key.ArrivalUs < 60_000) return;
        origin = last.Eyes;
#if DESK_CHECK
        Rebased++;
#endif
        ResetRange();
    }

    private static bool Quiet(Observation a, Observation b)
    {
        if (a.Head is not {} h || b.Head is not {} k) return false;
        double d = .08 * Math.Min(a.Eyes.Span,b.Eyes.Span);
        return Distance(a.Eyes.A,b.Eyes.A) <= d && Distance(a.Eyes.B,b.Eyes.B) <= d &&
               Distance(h.Bridge,k.Bridge) <= d && Distance(h.Top,k.Top) <= d &&
               Distance(h.Right,k.Right) <= d && Distance(h.Left,k.Left) <= d;
    }

    // Only after a loss. A small common motion of four non-eye landmarks
    // can coexist with an isolated eye error. Discard that crop completely.
    // Never use adjusted geometry as model input or as evidence to recover.
    private bool MovingEyeOutlier(Position locked, Position eyes, Supports prior, Supports current)
    {
#if DESK_CHECK
        if (Baseline) return false;
#endif
        double unit = Math.Min(locked.Span,eyes.Span);
        if (unit < .85 * Math.Max(locked.Span,eyes.Span)) return false;
        double dx = current.Bridge.X - prior.Bridge.X, dy = current.Bridge.Y - prior.Bridge.Y;
        double Residual(Pixel a,Pixel b) => double.Hypot(b.X - a.X - dx,b.Y - a.Y - dy);
        bool Matches(Pixel a,Pixel b) => Distance(a,b) <= .15 * unit && Residual(a,b) <= .04 * unit;
        if (!Matches(prior.Bridge,current.Bridge) || !Matches(prior.Top,current.Top) ||
            !Matches(prior.Left,current.Left) || !Matches(prior.Right,current.Right)) return false;
        double error = Math.Max(Residual(locked.A,eyes.A),Residual(locked.B,eyes.B));
        if (!(error > .08 * unit && error <= .20 * unit)) return false;
#if DESK_CHECK
        Discarded++;
#endif
        return true;
    }
}
