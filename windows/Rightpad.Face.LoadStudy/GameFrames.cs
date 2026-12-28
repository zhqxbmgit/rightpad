namespace Rightpad.Face.LoadStudy;

// The analysis layer takes contiguous presentation timestamps for ONE
// already-selected stream. No event subscription, game handle or frame image.
internal enum Timeline { Unknown, Submitted, Displayed }
internal readonly record struct Present(Target Owner, int Stream, long Sequence, long Us,
    Timeline Basis=Timeline.Submitted, bool Generated=false, int Conditions=1);
internal sealed record Pacing(Slice Slice, int Stream, int Intervals, double Coverage, double Fps,
    double LowOne, double P50Ms, double P95Ms, double P99Ms, double WorstMs,
    int Over33, int Over50, int Over100, int LongestSlowRun, double StallsPerMinute,
    Timeline Basis, int Conditions, int GeneratedFrames);

internal sealed class GameFrames(Slice slice, int stream)
{
    private readonly SortedDictionary<long,int> histogram = [];
    private long first, last, sequence;
    private int count, slow, stalls, severe, run, worstRun;
    private int conditions, generated;
    private Timeline basis;
    private bool closed, invalid;
    internal bool Add(Present frame)
    {
        if (closed) throw new InvalidOperationException("Sealed");
        if (invalid) return false;
        if (frame.Owner != slice.Target || frame.Stream != stream || frame.Us < slice.From ||
            frame.Basis is not (Timeline.Submitted or Timeline.Displayed) || frame.Conditions<1 ||
            frame.Generated && frame.Basis!=Timeline.Displayed ||
            sequence!=0 && (frame.Basis!=basis || frame.Conditions!=conditions) ||
            frame.Us > slice.Until || frame.Sequence < 1 || count >= 100_000 ||
            sequence != 0 && (frame.Sequence != sequence+1 || frame.Us <= last))
        {
            invalid = true;
            return false;
        }
        if (frame.Generated) generated++;
        if (sequence == 0) (first,basis,conditions)=(frame.Us,frame.Basis,frame.Conditions);
        else
        {
            long dt = frame.Us-last;
            histogram[dt] = histogram.GetValueOrDefault(dt)+1;
            count++;
            if (dt > 33_333) slow++;
            if (dt > 50_000) { stalls++; worstRun = Math.Max(worstRun,++run); }
            else run = 0;
            if (dt > 100_000) severe++;
        }
        last = frame.Us;
        sequence = frame.Sequence;
        return true;
    }

    // Exact on the bounded comparison windows. 1% low is the reciprocal of
    // the MEAN duration of the slowest ceil(N/100) intervals, not p99 FPS.
    internal Pacing? Seal(Round owner, bool dropped = false)
    {
        if (closed) throw new InvalidOperationException("Sealed");
        closed = true;
        try
        {
            if (invalid || dropped || !owner.Usable || owner.Window != slice || stream <= 0 ||
                count < 100 || slice.Duration is < 10_000_000 or > 120_000_000 ||
                first-slice.From > 100_000 || slice.Until-last > 100_000) return null;
            long span = last-first;
            double coverage = (double)span/slice.Duration;
            if (coverage < .99) return null;
            double Quantile(int pct)
            {
                int wanted = (count*pct+99)/100;
                foreach (var (dt,n) in histogram)
                    if ((wanted -= n) <= 0) return dt/1000d;
                throw new InvalidDataException("Incomplete histogram");
            }
            int tail = (count+99)/100, need = tail;
            long sum = 0;
            foreach (var (dt,n) in histogram.Reverse())
            {
                int take = Math.Min(need,n);
                sum += dt*take;
                if ((need -= take) == 0) break;
            }
            return new(slice,stream,count,coverage,count*1e6/span,tail*1e6/sum,
                Quantile(50),Quantile(95),Quantile(99),Quantile(100),slow,stalls,severe,
                worstRun,stalls*60e6/span,basis,conditions,generated);
        }
        finally { histogram.Clear(); }
    }
}

internal enum Feel { Unknown, Same, Worse }
internal enum Advice { Incomplete, ControlFirst, CheckLoad, NeedFeel, Close, Variation }
internal sealed record Difference(Advice Advice, double? FpsPct = null, double? LowPct = null,
    double? P95Ms = null, double? P99Ms = null, double? StallsPerMinute = null)
{
    internal static Difference Compare(Pacing? off, Pacing? on, Feel cursor, Feel view, bool validWork)
    {
        bool discomfort = cursor == Feel.Worse || view == Feel.Worse;
        if (!validWork || off == null || on == null || off.Slice.Mode != Mode.Off || on.Slice.Mode != Mode.On ||
            off.Stream != on.Stream || off.Slice.Target != on.Slice.Target || off.Slice.Scene != on.Slice.Scene ||
            off.Basis != on.Basis || off.Conditions != on.Conditions ||
            off.Slice.Duration != on.Slice.Duration || off.Slice.Until > on.Slice.From)
            return new(discomfort ? Advice.ControlFirst : Advice.Incomplete);
        double fps = 100*(on.Fps/off.Fps-1), low = 100*(on.LowOne/off.LowOne-1);
        double p95 = on.P95Ms-off.P95Ms, p99 = on.P99Ms-off.P99Ms;
        double stalls = on.StallsPerMinute-off.StallsPerMinute;
        // Display hints for the fixture only. Never retune, change models or
        // declare causality based on a pair. Felt degradation takes priority.
        bool slower = fps <= -5 || low <= -10 || p95 >= 2 || p99 >= 3 ||
            on.Over50-off.Over50 >= 2 || on.Over100 > off.Over100;
        bool faster = fps >= 5 || low >= 10 || p95 <= -2 || p99 <= -3 ||
            off.Over50-on.Over50 >= 2 || off.Over100 > on.Over100;
        var result = discomfort ? Advice.ControlFirst : slower ? Advice.CheckLoad : faster ? Advice.Variation :
            cursor != Feel.Same || view != Feel.Same ? Advice.NeedFeel : Advice.Close;
        return new(result,fps,low,p95,p99,stalls);
    }
}
