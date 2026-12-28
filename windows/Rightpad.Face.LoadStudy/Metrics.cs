using Rightpad.Face.Binocular;

namespace Rightpad.Face.LoadStudy;

internal sealed record Distribution(long N, double MeanMs, double? MedianMs, double? P95Ms, double? P99Ms, double MaxMs);

// Constant space even in the multi-hour fixture. Nearest-rank percentiles
// use the bin upper edge (0.1 ms), maximum and mean use actual microseconds.
internal sealed class Times
{
    private readonly int[] bins = new int[25_001];
    private long sum, max;
    internal long Count { get; private set; }
    internal void Add(long us)
    {
        if (us < 0) throw new InvalidDataException("Invalid duration");
        if (us <= Round.NoFrame) bins[(us+99)/100]++;
        Count++;
        sum += us;
        max = Math.Max(max, us);
    }

    internal Distribution? Summary()
    {
        if (Count == 0) return null;
        double? P(int pct)
        {
            long rank = (Count*pct+99)/100;
            for (int i=0; i<bins.Length; i++)
                if ((rank -= bins[i]) <= 0) return Math.Min(max/1000d,i/10d);
            // Long periods without usable eyes can exceed the histogram range.
            // Preserve their full mean and max. Never report a clipped quantile.
            return null;
        }
        return new(Count, sum/(Count*1000d), P(50), P(95), P(99), max/1000d);
    }
}

internal sealed record Flow(long Scheduled, long MissedAtSource, long Published, long Superseded, long WaitingAtEnd,
    long IncompleteAtEnd, long Processed, long Stale, long Unusable, long Fresh, double EffectiveHz,
    double EarlyHz, double LateHz, long Gap100Ms, long Gap250Ms, double MaxGapMs,
    Distribution? Age, Distribution? FreshAge, Distribution? Interval, Distribution? WaitAndCopy,
    Distribution? ResizeRotate, Distribution? LocatorIpc, Distribution? Crop, Distribution? Classifier);

internal sealed class Metrics(Slice window)
{
    internal readonly Times Wait = new(), Resize = new(), Locate = new(), Crop = new(), Predict = new();
    private readonly Times ages = new(), freshAges = new(), gaps = new();
    private long previous = window.From, gap100, gap250, worst, missing, stale, early;
    private long taken, incomplete, previousNumber;
    private bool sealedReport;
    internal void Taken(Ticket key)
    {
        if (sealedReport || key.Capture <= previousNumber ||
            key.ArrivalUs < window.From || key.ArrivalUs >= window.Until)
            throw new InvalidDataException("Unexpected lease");
        previousNumber = key.Capture;
        taken++;
    }

    private void Gap(long us)
    {
        if (us >= 100_000) gap100++;
        if (us >= 250_000) gap250++;
        worst = Math.Max(worst,us);
    }

    internal void Done(Ticket key, long now, bool valid)
    {
        if (sealedReport || key.Capture != previousNumber || taken != ages.Count+1 || now < key.ArrivalUs)
            throw new InvalidDataException("Unmatched completion");
        if (now >= window.Until) { incomplete++; return; }
        long age = now-key.ArrivalUs;
        ages.Add(age);
        if (!key.Current(now)) { stale++; return; }
        if (!valid) { missing++; return; }
        Gap(now-previous);
        if (freshAges.Count > 0) gaps.Add(now-previous);
        previous = now;
        freshAges.Add(age);
        if (now-window.From < window.Duration/2) early++;
    }

    internal Flow Seal(long scheduled, long published, long lastPublishedNumber)
    {
        long waiting = published > 0 && lastPublishedNumber > previousNumber ? 1 : 0;
        if (sealedReport || scheduled < published || published < taken+waiting || lastPublishedNumber < previousNumber ||
            ages.Count+incomplete != taken || ages.Count != stale+missing+freshAges.Count)
            throw new InvalidDataException("Frame ledger");
        sealedReport = true;
        Gap(window.Until-previous);
        double hz = 1e6/window.Duration;
        return new(scheduled,scheduled-published,published,published-taken-waiting,waiting,incomplete,ages.Count,
            stale,missing,freshAges.Count,freshAges.Count*hz,early*2*hz,(freshAges.Count-early)*2*hz,
            gap100,gap250,worst/1000d,ages.Summary(),freshAges.Summary(),gaps.Summary(),
            Wait.Summary(),Resize.Summary(),Locate.Summary(),Crop.Summary(),Predict.Summary());
    }
}
