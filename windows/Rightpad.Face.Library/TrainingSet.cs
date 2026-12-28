using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

// One event owns both eyes. Natural viewing includes ordinary blinks.
// For either action only the exact manually selected pair can reach this class.
internal sealed class Example(int segment, Intent side, Ticket source, ReadOnlySpan<float> image) : IDisposable
{
    internal int Segment { get; } = segment;
    internal Intent Side { get; } = side;
    internal Ticket Source { get; } = source;
    internal float[] Pixels { get; } = image.ToArray();
    public void Dispose() => Array.Clear(Pixels);
}

internal sealed class TrainingSet : IDisposable
{
    internal const int NaturalLimit = 48, MaxRounds = 3;
    internal int Rounds { get; private set; }
    internal int Kept(Intent side) => pending.Where(e => e.Side == side).Select(e => e.Segment).Distinct().Count();
    internal void NextRound()
    {
        if (locked || Rounds >= MaxRounds) throw new InvalidOperationException("No next round");
        Rounds++;
    }
    private readonly List<Example> pending = [];
    internal List<Example> Fit { get; } = [];
    internal List<Example> Check { get; } = [];
    private bool locked;
    internal bool Empty => pending.Count + Fit.Count + Check.Count == 0;
    internal bool Ready => locked && Fit.Count > 0 && Check.Count > 0;

    internal void Add(int segment, Intent role, Ticket source, ReadOnlySpan<float> pixels)
    {
        int offset = Rounds * Lesson.Count;
        if (Rounds >= MaxRounds || locked || (uint)segment >= Lesson.Count || Lesson.At(segment) != role ||
            source.Run != 1 || !source.Current(source.ArrivalUs) || !Contract.ValidImage(pixels) ||
            pending.Count(t => t.Segment == offset+segment) >= (role == Intent.None ? NaturalLimit : 1) ||
            pending.Any(t => t.Segment >= offset && (t.Source.Capture == source.Capture || t.Source.Source == source.Source ||
                             t.Source.ArrivalUs == source.ArrivalUs)))
            throw new InvalidDataException("Training event");
        pending.Add(new(offset+segment, role, source, pixels));
    }

    // Split by entire demonstration BEFORE any reference estimation, weighting
    // or augmentation. Check images and labels are unavailable during fitting.
    internal bool Freeze()
    {
        if (locked) throw new InvalidOperationException("Already frozen");
        locked = true;
        var groups = pending.GroupBy(t => t.Segment).OrderBy(g => g.Key).ToArray();
        var held = new HashSet<int>();
        foreach (var role in Enum.GetValues<Intent>())
        {
            var ids = groups.Where(g => Lesson.At(g.Key % Lesson.Count) == role).ToArray();
            if (ids.Length < (role == Intent.None ? 2 : 4) ||
                role == Intent.None && ids.Any(g => g.Count() < 3))
            {
                Dispose();
                return false;
            }
            // Each new preview has a fresh frame counter. Reserve one whole
            // event of each type per round, subject to the original minimum.
            int budget = ids.Length - (role == Intent.None ? 1 : 3);
            foreach (var round in ids.GroupBy(g => g.Key / Lesson.Count).Reverse().Take(budget))
                held.Add(round.Last().Key);
        }
        foreach (var item in pending) (held.Contains(item.Segment) ? Check : Fit).Add(item);
        pending.Clear();
        return true;
    }

    public void Dispose()
    {
        locked = true;
        foreach (var list in new[] { pending, Fit, Check })
        {
            foreach (var sample in list) sample.Dispose();
            list.Clear();
        }
    }
}

internal sealed class Lesson : IDisposable
{
    private static readonly Intent[] schedule =
    [
        Intent.None, Intent.Right, Intent.Left, Intent.Left, Intent.Right,
        Intent.None, Intent.Right, Intent.Left, Intent.Right, Intent.Left,
        Intent.None, Intent.Left, Intent.Right
    ];
    internal static int Count => schedule.Length;
    internal static Intent At(int segment) => schedule[segment];
    internal const long Settle = 950_000, Cue = 2_300_000, Relax = 1_250_000;
    private readonly Trial?[] clips = new Trial[Count];
    private readonly List<(Ticket Key, float[] Pair)>[] natural =
        Enumerable.Range(0,Count).Select(_ => new List<(Ticket, float[])>()).ToArray();
    private long cue, relax;
    internal int Index { get; private set; }
    internal Trial Current => clips[Index] ?? throw new InvalidOperationException("Missing trial");
    internal Trial Row(int i) => clips[i] ?? throw new InvalidOperationException("Missing row");
    internal bool Empty => clips.All(t => t == null) && natural.All(g => g.Count == 0);
    internal bool Prepared { get; private set; }

    internal void Start(long now)
    {
        if (Prepared || clips[Index] != null) throw new InvalidOperationException("Trial already active");
        cue = relax = 0;
        clips[Index] = new(At(Index), now);
    }
    internal void Prompt(long now) => Current.Cue(cue = now);
    internal void Release(long now) => Current.Relax(relax = now);

    internal void Receive(Ticket key, long now, ReadOnlySpan<float> pair)
    {
        Current.Add(key, now, pair);
        if (At(Index) == Intent.None && Current.Exclusion == null && cue != 0 &&
            key.ArrivalUs >= cue && (relax == 0 || key.ArrivalUs < relax))
            natural[Index].Add((key,pair.ToArray()));
    }

    private void ClearNatural(int i)
    {
        foreach (var row in natural[i]) Array.Clear(row.Pair);
        natural[i].Clear();
    }

    internal void Retry()
    {
        Current.Dispose();
        clips[Index] = null;
        ClearNatural(Index);
    }

    internal void Advance(long now, bool skip, bool lost)
    {
        if (lost) Current.Interrupt();
        else if (skip) Current.Skip();
        else Current.End(now);
        if (Current.Exclusion != null) ClearNatural(Index);
        Index++;
    }

    internal void Prepare()
    {
        if (Index != Count || Prepared) throw new InvalidOperationException("Incomplete set");
        for (int i=0; i<Count; i++) Row(i).Prepare();
        Prepared = true;
    }

    internal int Next()
    {
        for (int i=0; i<Count; i++)
            if (Row(i) is { Offers: > 0, Chosen: < 0 }) return i;
        return Count;
    }

    internal void Omit(int i) { Row(i).Skip(); ClearNatural(i); }
    internal int Kept(Intent role) => Enumerable.Range(0, Count).Count(i =>
        At(i) == role && Row(i).Exclusion == null && (role == Intent.None || Row(i).Chosen >= 0));
    internal bool Complete => Prepared && Next() == Count;

    // A natural segment is a 'no action' interval, not a sequence of
    // certified open eyes. Include the representative chosen by Trial plus
    // a bounded uniform sample. A long interval is still only ONE event.
    private void Controls(TrainingSet set, int i, Ticket selected)
    {
        var frames = natural[i];
        int focus = frames.FindIndex(p => p.Key == selected);
        if (focus < 0) throw new InvalidDataException("Natural source");
        int n = Math.Min(TrainingSet.NaturalLimit, frames.Count);
        var ids = Enumerable.Range(0,n).Select(j => j*(frames.Count-1)/(n-1)).ToArray();
        int near = Array.IndexOf(ids, ids.MinBy(j => Math.Abs(j-focus)));
        ids[near] = focus;
        foreach (int k in ids) set.Add(i,Intent.None,frames[k].Key,frames[k].Pair);
    }

    internal void AppendTo(TrainingSet set)
    {
        try
        {
            if (!Complete) throw new InvalidOperationException("Incomplete confirmation");
            for (int i = 0; i < Count; i++)
            {
                var row = Row(i);
                if (row.Exclusion != null) continue;
                if (row.Confirm(true).Result != Disposition.Included ||
                    row.Label is not { } label || label.Confirmed != At(i) ||
                    label.Source != row.SelectedTicket || !Contract.ValidImage(row.Selected))
                    throw new InvalidDataException("Unconfirmed example");
                if (At(i) == Intent.None) Controls(set,i,label.Source);
                else if (row.Chosen >= 0 && label.Support == null)
                    set.Add(i,At(i),label.Source,row.Selected);
                else throw new InvalidDataException("No choice");
            }
            set.NextRound();
        }
        catch { set.Dispose(); throw; }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        for (int i=0; i<Count; i++)
        {
            clips[i]?.Dispose();
            clips[i] = null;
            ClearNatural(i);
        }
        Prepared = false;
    }
}
