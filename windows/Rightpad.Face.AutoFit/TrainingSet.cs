using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.PersonalFit;

// A single event has a label and a common split across all methods.
internal enum Method { Original, Automatic, Neighbours }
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
    internal const int NaturalLimit = 48, MaxRounds = 6, SpanLimit = 5;
    internal Method Method { get; init; } = Method.Automatic;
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
        if (Method==Method.Original || Rounds >= MaxRounds || locked || (uint)segment >= Lesson.Count || Lesson.At(segment) != role ||
            source.Run != 1 || !source.Current(source.ArrivalUs) || !Contract.ValidImage(pixels) ||
            pending.Count(t => t.Segment == offset+segment) >= (role == Intent.None ? NaturalLimit : Method == Method.Neighbours ? SpanLimit : 1) ||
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
        foreach (var item in pending)
        {
            if (!held.Contains(item.Segment)) Fit.Add(item);
            else if (item.Side == Intent.None || !Check.Any(e=>e.Segment==item.Segment)) Check.Add(item);
            else item.Dispose();
        }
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


// Original is CPU-only. Both fresh fits see the identical first-ranked
// pair, folds and natural frames. No sibling enters a held-out event.
internal sealed class Demonstrations : IDisposable
{
    private readonly List<Selection> items = [];
    internal int Kept(Intent side) => items.Count(e=>e.Side==side);
    internal bool Enough => Kept(Intent.Left)>=4 && Kept(Intent.Right)>=4 && Kept(Intent.None)>=2;
    internal bool Empty => items.Count==0;
    internal void Include(Selection s)
    {
        if (s.Round is <1 or >TrainingSet.MaxRounds || s.Side!=Lesson.At(s.Number) ||
            items.Any(e=>e.Round==s.Round && e.Number==s.Number))
            throw new InvalidOperationException("Duplicate event");
        items.Add(s);
    }

    internal TrainingSet[] Split()
    {
        if (!Enough) throw new InvalidOperationException("Missing groups");
        TrainingSet[] result=[new() { Method=Method.Automatic }, new() { Method=Method.Neighbours }];
        try
        {
            // First split event ids; no sample-based training operations precede this.
            var single=result[0];
            foreach(var set in result)
            {
                int round=1;
                foreach(var e in items.OrderBy(t=>t.Round).ThenBy(t=>t.Number))
                {
                    while(round<e.Round) { set.NextRound(); round++; }
                    int id = (round-1)*Lesson.Count+e.Number;
                    bool held = set!=single && single.Check.Any(x=>x.Segment==id);
                    foreach (var (key,pixels) in e.For(held ? Method.Automatic : set.Method))
                        set.Add(e.Number,e.Side,key,pixels);
                }
                set.NextRound();
                if(!set.Freeze() || !set.Check.Select(x=>(x.Segment,x.Source)).SequenceEqual(
                    single.Check.Select(x=>(x.Segment,x.Source))) ||
                    !set.Fit.Select(x=>x.Segment).Distinct().SequenceEqual(single.Fit.Select(x=>x.Segment).Distinct()))
                    throw new InvalidDataException("Split disagreement");
            }
            var primary=result[1].Fit.DistinctBy(x=>x.Segment);
            if(!primary.Select(x=>(x.Segment,x.Source)).SequenceEqual(single.Fit.DistinctBy(x=>x.Segment)
                .Select(x=>(x.Segment,x.Source))) ||
                !single.Fit.Where(x=>x.Side==Intent.None).Select(x=>x.Source)
                    .SequenceEqual(result[1].Fit.Where(x=>x.Side==Intent.None).Select(x=>x.Source)))
                throw new InvalidDataException("Unmatched anchors");
            return result;
        }
        catch { foreach (var set in result) set.Dispose(); throw; }
        finally { Dispose(); }
    }
    public void Dispose() { foreach (var item in items) item.Dispose(); items.Clear(); }
}

internal sealed class Selection(int round,int number,
    (Ticket Key,float[] Pair)[] frames) : IDisposable
{
    internal int Round => round;
    internal int Number => number;
    internal Intent Side => Lesson.At(Number);
    internal IEnumerable<(Ticket Key,float[] Pair)> For(Method kind)
    {
        if(kind is not (Method.Automatic or Method.Neighbours)) throw new InvalidOperationException("Frozen reference");
        return Side==Intent.None || kind==Method.Neighbours ? frames : frames.Take(1);
    }
    public void Dispose() { foreach (var (_,pair) in frames) Array.Clear(pair); }
}
