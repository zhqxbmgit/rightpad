using static Rightpad.Face.EyeStudy.StudyMethod;

namespace Rightpad.Face.EyeStudy;

// An observational prefix. Only measurements already delivered by 80 ms
// contribute. Never extend through a missing site or past the first full rest.
internal sealed class OrderPrefix(long start)
{
    private PersonalWindow.Integral inner, outer;
    private int count;
    private bool closed;
    internal long Start => start;
    internal long? Capture { get; private set; }
    internal long? Delivery { get; private set; }
    internal double? Order { get; private set; }

    internal void Add(PersonalFrame frame, (double Inner, double Outer)? contrast)
    {
        if (closed) return;
        if (contrast is not { } x || frame.ArrivalUs - start > 80_000)
        {
            closed = true;
            return;
        }
        double t = (frame.Us-start)/1000d, dt = (frame.Us-(Capture ?? start))/1000d;
        inner.Add(t, dt, x.Inner);
        outer.Add(t, dt, x.Outer);
        Capture = frame.Us;
        Delivery = frame.ArrivalUs;
        if (++count < 3 || t < 50) return;
        static double Bound(double slope) => Math.Clamp(-slope*80/12, -1, 1);
        Order = (Bound(inner.Slope(t)) + Bound(outer.Slope(t)))/2;
    }
}

internal sealed class OrderDistribution
{
    private readonly int[] bins = new int[1001];
    internal int Count { get; private set; }
    internal int Left { get; private set; }
    internal int Right { get; private set; }
    internal void Add(double? order)
    {
        if (order is not double value) return;
        Count++;
        if (value > 1e-8) Left++;
        if (value < -1e-8) Right++;
        bins[(int)Math.Round(Math.Abs(value)*1000)]++;
    }

    internal double? P95
    {
        get
        {
            if (Count == 0) return null;
            int rank = (int)Math.Ceiling(Count*.95);
            for (int i = 0; i < bins.Length; i++)
                if ((rank -= bins[i]) <= 0) return i/1000d;
            throw new InvalidDataException("Order histogram");
        }
    }
}

internal sealed class UnpromptedChange(long start, bool ready)
{
    internal long Start => start;
    internal bool Ready => ready;
    internal readonly OrderPrefix Prefix = new(start);
    internal readonly int[] Votes = new int[UnpromptedStudy.Methods.Length];
    internal readonly (Side Side, long Capture, long Arrival)[] First = new (Side, long, long)[UnpromptedStudy.Methods.Length];
    internal bool Common = true;
    internal long? Conflict, Loss, Cut, Bilateral, Relaxed, Scored, Received, StopUs;
    internal double? Order;
    internal string Gate = ready ? "Pending" : "Unarmed";
    internal long End;
    internal bool Recovered;

    internal void Observe(PersonalFrame frame, StudyTick tick, Pair pair, bool cut, bool conflict,
        (double Inner, double Outer)? contrast)
    {
        Common &= tick.Common;
        if (cut) Cut ??= tick.Us;
        if (conflict) Conflict ??= tick.Us;
        if (contrast == null) Loss ??= tick.Us;
        if (!cut && pair.Valid && Math.Min(pair.L.Closure, pair.R.Closure) >= 75) Bilateral ??= tick.Us;
        if (contrast != null && pair.Relaxed) Relaxed ??= tick.Us;
        Prefix.Add(frame, pair.Relaxed ? null : contrast);

        if (tick.Features is { } f)
        {
            Order = (f.Inner + f.Outer)/2;
            Scored = tick.Us;
            Received = tick.ArrivalUs;
            Gate = "Scored";
            StopUs = tick.Us;
        }
        else if (StopUs == null && (tick[LinearLocal].Terminal || Relaxed != null))
        {
            StopUs = tick.Us;
            Gate = Relaxed != null ? (Ready ? "Relaxed" : "Unarmed") : tick[LinearLocal].State;
        }
    }
}

internal sealed class UnpromptedMethod
{
    private bool lastAvailable;
    internal long AvailableUs;
    internal int Frames, Left, Right, Changes, Repeats, CommonChanges, Delivered80;
    internal int Total => Left + Right;

    internal void Observe(StudyMethod method, StudyTick tick, long dt, UnpromptedChange? change)
    {
        var d = tick[method];
        if (d.Available)
        {
            Frames++;
            if (lastAvailable) AvailableUs += dt;
        }
        lastAvailable = d.Available;
        if (d.Vote == Side.None) return;
        if (change == null || !d.Available) throw new InvalidDataException("Unattributed candidate");
        if (d.Vote == Side.Left) Left++; else Right++;
        if (change.Votes[(int)method]++ == 0)
        {
            Changes++;
            change.First[(int)method] = (d.Vote, tick.Us, tick.ArrivalUs);
        }
        else Repeats++;
        if (tick.ArrivalUs-change.Start <= 80_000) Delivered80++;
    }
}

// A single continuous no-command stream. No instructions, event labels,
// phase names, wall clock or input sinks. Only the current change is retained.
// Completed changes are returned to the synthetic checks for auditing.
internal sealed class UnpromptedStudy
{
    internal static readonly StudyMethod[] Methods = Enum.GetValues<StudyMethod>();
    internal readonly UnpromptedMethod[] Counts = Methods.Select(_ => new UnpromptedMethod()).ToArray();
    internal readonly OrderDistribution Background = new(), Early = new(), Scored = new();
    private readonly PersonalReference reference;
    private readonly PersonalComparison comparison;
    private UnpromptedChange? current;
    private OrderPrefix? background;
    private bool stopped, ready, lastCommon, lastRaw;
    private long lastUs = -1, lastSeq;
    internal long SpanUs, CommonUs, RawUs;
    internal int RawFrames, NoBaseline;
    internal int PairedOrders, SignReversals, ConflictAfterScore, FullyObservedScores;
    internal bool HasCenter => reference.Center != null;
    internal int Frames, CommonFrames, Interruptions, Stale, Skips, Gaps, MissingScores, MissingPair,
        Partial, Conflicts, ConflictLeft, ConflictRight, Changes, Recovered, CommonChanges,
        InterruptedChanges, ConflictChanges, Armed, BackgroundWindows, BackgroundFrames;

    internal UnpromptedStudy(PersonalReference reference)
    {
        this.reference = reference;
        comparison = new(reference);
    }

    private void FlushBackground()
    {
        if (background == null) return;
        BackgroundWindows++;
        Background.Add(background.Order);
        background = null;
    }

    private UnpromptedChange? Finish(bool recovered)
    {
        var item = current;
        current = null;
        if (item == null) return null;
        item.End = lastUs;
        item.Recovered = recovered;
        if (recovered) Recovered++;
        if (item.Ready) Armed++;
        if (item.Cut != null) InterruptedChanges++;
        if (item.Conflict != null) ConflictChanges++;
        if (item.Conflict > item.Scored) ConflictAfterScore++;
        if (item.Prefix.Order is double early && item.Order is double later)
        {
            PairedOrders++;
            if (Math.Abs(early) > 1e-8 && Math.Abs(later) > 1e-8 && Math.Sign(early) != Math.Sign(later))
                SignReversals++;
        }
        if (item.Common)
        {
            CommonChanges++;
            if (item.Order != null) FullyObservedScores++;
            foreach (var m in Methods)
                if (item.Votes[(int)m] != 0) Counts[(int)m].CommonChanges++;
        }
        Early.Add(item.Prefix.Order);
        Scored.Add(item.Order);
        return item;
    }

    internal UnpromptedChange? Step(PersonalFrame frame) => Step(frame,out _);

    internal UnpromptedChange? Step(PersonalFrame frame,out StudyTick tick)
    {
        if (stopped) throw new InvalidOperationException("Observation ended");
        try { tick = comparison.Step(frame); }
        catch (InvalidDataException)
        {
            stopped = true;
            current = null;
            background = null;
            throw;
        }

        long dt = lastUs < 0 ? 0 : frame.Us-lastUs;
        bool skip = lastUs >= 0 && frame.Seq != lastSeq+1;
        bool cut = frame.CaptureGap || skip || dt > 50_000 || frame.AgeUs > 100_000;
        if (skip) Skips++;
        if (frame.CaptureGap || dt > 50_000) Gaps++;
        if (frame.AgeUs > 100_000) Stale++;
        if (cut) Interruptions++;
        SpanUs += dt;
        Frames++;
        if (tick.Common)
        {
            CommonFrames++;
            if (lastCommon) CommonUs += dt;
        }
        lastCommon = tick.Common;
        lastUs = frame.Us;
        lastSeq = frame.Seq;

        var f = frame.SignalsAt(0).Frame;
        var pair = reference.Geometry.Read(f, true);
        bool conflict = pair.L.Status == Status.Disagreement || pair.R.Status == Status.Disagreement;
        bool partial = pair.L.Status == Status.Partial || pair.R.Status == Status.Partial;
        if (conflict) Conflicts++;
        if (pair.L.Status == Status.Disagreement) ConflictLeft++;
        if (pair.R.Status == Status.Disagreement) ConflictRight++;
        if (pair.L.Status == Status.NoReference || pair.R.Status == Status.NoReference) NoBaseline++;
        else if (!pair.Valid && !conflict) MissingPair++;
        if (partial) Partial++;
        if (!frame.Blink.Valid || !frame.Squint.Valid) MissingScores++;
        // A missing natural-cycle center disables the examples. Full local
        // measurements can still be studied against a valid resting baseline.
        bool raw = !cut && pair.L.Status == Status.Full && pair.R.Status == Status.Full &&
            frame.Blink.Valid && frame.Squint.Valid;
        if (raw)
        {
            RawFrames++;
            if (lastRaw) RawUs += dt;
        }
        lastRaw = raw;
        (double Inner, double Outer)? local = raw ? reference.Contrasts(f) : null;

        // One onset until two full relaxed measurements. A cut seals the
        // prefix and invalidates coverage. It never invents a new blink.
        if (current == null && tick.OnsetUs is long start)
        {
            current = new(start, ready);
            Changes++;
        }
        if (current != null)
        {
            FlushBackground();
            current.Observe(frame, tick, pair, cut, conflict, local);
        }
        else if (local == null) FlushBackground();
        else
        {
            BackgroundFrames++;
            if (background != null && frame.ArrivalUs-background.Start > 80_000) FlushBackground();
            background ??= new(frame.Us);
            background.Add(frame, local);
        }

        foreach (var m in Methods) Counts[(int)m].Observe(m, tick, dt, current);
        ready = tick[LinearLocal].State == "Ready";
        return tick.Recovered ? Finish(true) : null;
    }

    internal UnpromptedChange? Stop()
    {
        if (stopped) return null;
        stopped = true;
        comparison.Stop();
        FlushBackground();
        return Finish(false);
    }
}
