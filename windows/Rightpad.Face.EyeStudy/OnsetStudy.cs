namespace Rightpad.Face.EyeStudy;

// Research only. No cue, phase, action label, later samples, wall clock or input sinks.
// Scores are on a 0..100 scale. Every pair belongs to this exact capture.
internal enum CheckSource { Geometry, MediaPipe, BlinkCnn, Intel, RelativeGeometry, RelativeSquint, RelativeJoint }
internal readonly record struct EyeScores(double L, double R)
{
    internal bool Valid => L is >= 0 and <= 100 && R is >= 0 and <= 100;
    internal double Gap => L - R;
}

internal readonly record struct OnsetFrame(long Seq, long Us, long AgeUs, Pair Eyes,
    EyeScores? MediaPipe = null, EyeScores? BlinkCnn = null, EyeScores? Intel = null, EyeScores? Squint = null,
    bool CaptureGap = false);

internal enum OnsetGate
{
    Waiting, Ready, Following, Weak, Unsupported, Reported, Locked,
    Missing, Interrupted, Reopening, Bilateral, Reversal, CatchUp, Expired
}

// Lead is an observation for the study, never a vote. Both fields are edge events.
internal readonly record struct OnsetResult(OnsetGate Gate, Side Lead = Side.None, Side Candidate = Side.None);

internal sealed class OnsetStudy
{
    internal static ReadOnlySpan<CheckSource> AbsoluteChecks =>
        [CheckSource.Geometry, CheckSource.MediaPipe, CheckSource.BlinkCnn, CheckSource.Intel];
    internal static ReadOnlySpan<CheckSource> RelativeChecks =>
        [CheckSource.RelativeGeometry, CheckSource.RelativeSquint, CheckSource.RelativeJoint];
    private readonly CheckSource source;
    private readonly NaturalCenter? center;
    private readonly long waitUs;
    private long lastUs = -1, lastSeq, startUs = -1, supportUs;
    private int support, sign;
    private bool ready, wasRelaxed, leadSeen;
    private double peakL, peakR, largestLead;
    private double gapArea, scoreArea, blinkArea, lastGap, lastScore, lastBlink;

    internal OnsetStudy(CheckSource source, int waitMs, NaturalCenter? center = null)
    {
        if (waitMs is < 30 or > 200) throw new ArgumentOutOfRangeException(nameof(waitMs));
        if (RelativeChecks.Contains(source) != (center != null))
            throw new ArgumentException("Reference and method do not match");
        this.source = source;
        this.center = center;
        waitUs = 1000L * waitMs;
    }

    private OnsetResult Reset(OnsetGate gate)
    {
        ready = wasRelaxed = leadSeen = false;
        startUs = -1;
        support = sign = 0;
        peakL = peakR = largestLead = gapArea = scoreArea = lastGap = lastScore = 0;
        blinkArea = lastBlink = 0;
        return new(gate);
    }

    private static bool Usable(Measurement m) =>
        (m.Status == Status.Full || (m.Status == Status.Partial && m.Quality.Negative != 0))
        && m.Quality.Axis && m.Quality.Missing == 0 && m.Quality.Over == 0
        && m.Closure is >= 0 and <= 100 && m.Low >= 0 && m.High <= 100 && m.Low <= m.High;

    internal OnsetResult Step(OnsetFrame f)
    {
        if (f.Us <= lastUs || f.Seq <= lastSeq)
        {
            Reset(OnsetGate.Interrupted);
            throw new InvalidDataException("Out of order eye measurement");
        }
        long dt = f.Us - lastUs;
        bool gap = f.CaptureGap || lastUs >= 0 && (dt > 50_000 || f.Seq != lastSeq + 1);
        lastUs = f.Us;
        lastSeq = f.Seq;
        if (gap || f.AgeUs is < 0 or > 100_000) return Reset(OnsetGate.Interrupted);

        Pair p = f.Eyes;
        EyeScores? check = source switch
        {
            CheckSource.Geometry or CheckSource.RelativeGeometry => null,
            CheckSource.MediaPipe => f.MediaPipe,
            CheckSource.BlinkCnn => f.BlinkCnn,
            CheckSource.Intel => f.Intel,
            CheckSource.RelativeSquint or CheckSource.RelativeJoint => f.Squint,
            _ => throw new ArgumentException("Unknown study source")
        };
        if (!Usable(p.L) || !Usable(p.R) ||
            (source == CheckSource.RelativeJoint && f.MediaPipe is not { Valid: true }) ||
            (source is not (CheckSource.Geometry or CheckSource.RelativeGeometry) && check is not { Valid: true }))
            return Reset(OnsetGate.Missing);

        // A single lucky relaxed measurement cannot split a long blink into two actions.
        if (p.Relaxed && p.L.Status == Status.Full && p.R.Status == Status.Full)
        {
            bool consecutive = wasRelaxed;
            Reset(OnsetGate.Waiting);
            wasRelaxed = true;
            ready = consecutive;
            return new(ready ? OnsetGate.Ready : OnsetGate.Waiting);
        }
        wasRelaxed = false;
        if (!ready) return new(OnsetGate.Locked);
        if (startUs < 0)
        {
            if (p.Peak < 35) return new(OnsetGate.Ready);
            startUs = f.Us;
        }

        long elapsed = f.Us - startUs;
        if (elapsed > 200_000) return Reset(OnsetGate.Expired);
        if (Math.Min(p.L.Closure, p.R.Closure) >= 75) return Reset(OnsetGate.Bilateral);
        peakL = Math.Max(peakL, p.L.Closure);
        peakR = Math.Max(peakR, p.R.Closure);
        if (peakL - p.L.Closure > 8 || peakR - p.R.Closure > 8) return Reset(OnsetGate.Reopening);

        // Keep even weak and opposing samples in the time-weighted mean from onset.
        // Point bounds independently guard the direction of each supporting frame.
        double diff = p.L.Closure - p.R.Closure;
        double score = check?.Gap ?? 0;
        double blink = source == CheckSource.RelativeJoint ? f.MediaPipe!.Value.Gap : 0;
        if (elapsed > 0)
        {
            gapArea += (lastGap + diff) * 0.5 * dt;
            scoreArea += (lastScore + score) * 0.5 * dt;
            blinkArea += (lastBlink + blink) * 0.5 * dt;
        }
        lastGap = diff;
        lastScore = score;
        lastBlink = blink;
        double floor = center == null ? 12 : 6;
        int direction = p.MinDifference >= floor ? 1 : p.MaxDifference <= -floor ? -1 : 0;
        if (sign != 0 && direction == -sign) return Reset(OnsetGate.Reversal);
        if (sign != 0 && (direction == 0 || largestLead - sign * diff > 8))
            return Reset(OnsetGate.CatchUp);
        if (direction == 0) return new(OnsetGate.Following);
        sign = direction;
        largestLead = Math.Max(largestLead, sign * diff);
        if (support++ == 0) supportUs = f.Us;
        long span = f.Us - supportUs;
        if (support < 2 || span < 15_000 || p.Peak < 50) return new(OnsetGate.Weak);
        if (center == null ? sign * gapArea < 20 * elapsed : !center.HasLead(gapArea / elapsed, sign))
            return new(OnsetGate.Weak);

        Side side = sign > 0 ? Side.Left : Side.Right;
        Side lead = leadSeen ? Side.None : side;
        leadSeen = true;
        if (support < 3 || span < 30_000 || elapsed < waitUs || p.Peak < 55)
            return new(OnsetGate.Following, lead);
        if (check.HasValue && (center == null
            ? sign * score <= 0 || sign * scoreArea < 5 * elapsed
            : !center.Corroborates(source, sign, scoreArea / elapsed, blinkArea / elapsed, score, blink)))
            return new(OnsetGate.Unsupported, lead);
        Reset(OnsetGate.Reported);
        return new(OnsetGate.Reported, lead, side);
    }
}
