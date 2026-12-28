namespace Rightpad.Face.Binocular;

internal enum Intent { None, Left, Right }
internal enum Disposition { Included, Skipped, Unconfirmed, Interrupted, Unclear, Multiple, WrongSide, Unrecovered }
internal readonly record struct Mark(Disposition Result, int Index = -1);
internal readonly record struct Change(double Left, double Right)
{
    internal double Peak => Math.Max(Left, Right);

    // Relative appearance change in aligned, independently normalized patches.
    // No generic blink score, dark band, lid distance or model prediction.
    internal static Change Between(ReadOnlySpan<float> baseline, ReadOnlySpan<float> pair) =>
        new(Distance(baseline[..EyeCrop.Size], pair[..EyeCrop.Size]),
            Distance(baseline[EyeCrop.Size..], pair[EyeCrop.Size..]));

    private static double Distance(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        double sum = 0;
        for (int i = 0; i < EyeCrop.Size; i++)
        {
            double diff = a[i] - b[i];
            sum += diff * diff;
        }
        return Math.Sqrt(sum / EyeCrop.Size);
    }
}

// A single bounded synthetic demonstration. Stamps are acquisition times.
// Keep the original cue separate from the image-change detector. No automatic
// inclusion until the entire run is confirmed. Transitions are never positives.
internal sealed class Segment(Intent intended, long run) : IDisposable
{
    private const int Limit = 160;
    private const long MaxGapUs = 65_000;
    private readonly List<(long At, float[] Pair)> frames = [];
    private Ticket last;
    private long cueUs, received;
    private bool invalid, skipped, closed;
    private Mark? verdict;
    internal Intent Intended => intended;
    internal Disposition? Exclusion => skipped ? Disposition.Skipped : invalid ? Disposition.Interrupted : null;
    internal int Count => frames.Count;
    internal ReadOnlySpan<float> Selected => !closed && verdict is { Result: Disposition.Included } ok
        ? frames[ok.Index].Pair : ReadOnlySpan<float>.Empty;
    internal Change? Comparison => Selected.IsEmpty ? null : Change.Between(frames[0].Pair, Selected);

    internal void Cue(long shownUs)
    {
        if (closed || verdict.HasValue || skipped || invalid) return;
        if (cueUs != 0 || frames.Count < 3 || shownUs < received || shownUs - last.ArrivalUs > MaxGapUs)
            Interrupt();
        else cueUs = shownUs;
    }

    internal void Add(Ticket key, long now, ReadOnlySpan<float> pair)
    {
        if (closed || verdict.HasValue || skipped || invalid) return;
        if (!key.Current(now) || key.Run != run || frames.Count >= Limit || !Contract.ValidImage(pair) ||
            now < received || frames.Count > 0 && (key.ArrivalUs <= last.ArrivalUs ||
            key.ArrivalUs - last.ArrivalUs > MaxGapUs || key.Source <= last.Source || key.Capture <= last.Capture))
        {
            Interrupt();
            return;
        }
        frames.Add((key.ArrivalUs, pair.ToArray()));
        last = key;
        received = now;
    }

    internal void Skip()
    {
        if (closed || verdict.HasValue) return;
        skipped = true;
        Clear();
    }

    internal void Interrupt()
    {
        if (closed || verdict.HasValue) return;
        invalid = true;
        Clear();
    }

    internal Mark Confirm(bool completed)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (verdict is { } final) return final;
        Mark answer = skipped ? new(Disposition.Skipped) : !completed ? new(Disposition.Unconfirmed)
            : invalid || cueUs == 0 || frames.Count < 7 ? new(Disposition.Interrupted) : Locate();
        verdict = answer;
        if (answer.Result != Disposition.Included) Clear();
        return answer;
    }

    private Mark Locate()
    {
        int first = frames.FindIndex(f => f.At >= cueUs);
        if (first < 3 || first > frames.Count - 4) return new(Disposition.Interrupted);
        var changes = new Change[frames.Count];
        int peak = first;
        double noise = 0;
        for (int i = 0; i < frames.Count; i++)
        {
            changes[i] = Change.Between(frames[0].Pair, frames[i].Pair);
            if (i < first) noise = Math.Max(noise, changes[i].Peak);
            else if (changes[i].Peak > changes[peak].Peak) peak = i;
        }
        // Natural controls include ordinary blinks. They never assert a specific
        // blink time. Choose one representative so long holds cannot dominate.
        if (intended == Intent.None)
            return new(Disposition.Included, changes[peak].Peak > noise + .15 ? peak : (first + frames.Count) / 2);

        double top = changes[peak].Peak;
        if (top < .18 || top < 4 * noise) return new(Disposition.Unclear);
        double quiet = Math.Max(1.5 * noise, .13 * top);
        int start = first, end = frames.Count - 1;
        while (start < peak && changes[start].Peak <= quiet) start++;
        while (end > peak && changes[end].Peak <= quiet) end--;
        if (start == first || end >= frames.Count - 2 || frames[start].At - cueUs > 2_000_000)
            return new(Disposition.Unrecovered);

        // Distance from the initial image can saturate during lid motion. Also
        // compare directly to the peak so a return partway towards rest followed
        // by renewed closure cannot be hidden inside an apparent plateau.
        double highest = 0, valley = top;
        bool falling = false, inCore = false, leftCore = false;
        int coreStart = peak, coreEnd = peak;
        for (int i = start; i <= end; i++)
        {
            var c = changes[i];
            if (c.Peak <= quiet) return new(Disposition.Multiple);
            highest = Math.Max(highest, c.Peak);
            if (highest - c.Peak > .22 * top) falling = true;
            if (falling)
            {
                valley = Math.Min(valley, c.Peak);
                if (c.Peak - valley > .22 * top) return new(Disposition.Multiple);
            }
            double fromPeak = Change.Between(frames[peak].Pair, frames[i].Pair).Peak;
            if (inCore && fromPeak > .35 * top) leftCore = true;
            if (c.Peak < .90 * top || fromPeak > .20 * top) continue;
            if (leftCore) return new(Disposition.Multiple);
            inCore = true;
            coreStart = Math.Min(coreStart, i);
            coreEnd = Math.Max(coreEnd, i);
            double signed = intended == Intent.Left ? c.Left - c.Right : c.Right - c.Left;
            if (signed < 0) return new(Disposition.WrongSide);
            if (signed < .04 * top) return new(Disposition.Unclear);
        }
        int index = (coreStart + coreEnd) / 2;
        if (coreEnd == coreStart || changes[index].Peak < .9 * top)
            return new(Disposition.Unclear);
        return new(Disposition.Included, index);
    }

    private void Clear()
    {
        foreach (var frame in frames) Array.Clear(frame.Pair);
        frames.Clear();
    }

    public void Dispose()
    {
        Clear();
        closed = true;
    }
}
