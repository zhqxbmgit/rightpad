using System.Diagnostics;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

internal enum TaskKind { Single, Hold, Twice, Natural, Blink }
internal readonly record struct Prompt(Intent Side,TaskKind Kind)
{
    internal static readonly Prompt[] Schedule =
    [
        new(Intent.None,TaskKind.Natural), new(Intent.Right,TaskKind.Single), new(Intent.Left,TaskKind.Single),
        new(Intent.None,TaskKind.Blink), new(Intent.Left,TaskKind.Hold), new(Intent.Right,TaskKind.Hold),
        new(Intent.None,TaskKind.Natural), new(Intent.Left,TaskKind.Single), new(Intent.Right,TaskKind.Single),
        new(Intent.None,TaskKind.Blink), new(Intent.Right,TaskKind.Twice), new(Intent.Left,TaskKind.Twice)
    ];
    internal long Length => Kind switch
    {
        TaskKind.Twice => 1_550_000,
        TaskKind.Natural => 3_000_000,
        _ => Lesson.Cue
    };
}

// Only prompts whose entire timeline survived the same acquisition checks
// are compared. Signals is the actual deployed two-frame state machine.
// No prompted response times are interpreted as physical motion timestamps.
internal sealed class Comparison : IDisposable
{
    private readonly SortedDictionary<int,Clip> events=[];
    internal bool Empty => events.Count==0;
    internal bool Complete => Prompt.Schedule.Distinct().All(p=>events.Keys.Any(k=>Prompt.Schedule[k]==p));
    internal void Add(int i,Clip clip)
    {
        if ((uint)i >= Prompt.Schedule.Length || !clip.Continuous || clip.Size==0 ||
            (Prompt.Schedule[i].Kind==TaskKind.Twice)!=(clip.Second>0) ||
            events.Count>0 && (events.Last().Key>=i || events.Last().Value.Frames[^1].Key.ArrivalUs>=clip.Frames[0].Key.ArrivalUs) ||
            !events.TryAdd(i,clip)) throw new InvalidDataException("Invalid verification event");
    }

    internal sealed class Report(Method method)
    {
        internal readonly Method Method=method;
        internal int Left, Right, TotalLeft, TotalRight, Wrong, RestLights, BlinkLights, Repeats, Interrupted, Sticky, Miss;
        internal int DiscreteErrors => Wrong + RestLights + BlinkLights + Repeats + Sticky;
        internal bool Eligible => DiscreteErrors==0 && Left*2>TotalLeft && Right*2>TotalRight;
        internal int WeakSide => Math.Min(Left,Right);
        internal int Clean => Left+Right;
        internal readonly List<long> Onset=[], Release=[], Inference=[], TimedCues=[];
        internal long CpuTicks;
        internal static double Median(List<long> data) => data.Count==0 ? double.NaN : data.Order().ElementAt(data.Count/2)/1000.0;

        internal void Record(Prompt p,Clip clip,IReadOnlyList<Intent> lights,(long? Start,long? Back) estimate)
        {
            if(lights.Count!=clip.Size) throw new InvalidDataException("Incomplete replay");
            long At(int i)=>clip.Frames[i].Key.ArrivalUs;
            List<(Intent Side,long At,long Off,int Raised,int Released)> pulses=[];
            for(int i=0;i<lights.Count;)
            {
                var side=lights[i];
                if(side==Intent.None) {i++; continue;}
                int raised=i;
                long began=At(i++);
                while(i<lights.Count && lights[i]==side) i++;
                pulses.Add((side,began,i==lights.Count ? long.MaxValue : At(i),raised,i));
            }
            if(p.Side==Intent.None)
            {
                if(p.Kind==TaskKind.Blink) BlinkLights+=pulses.Count;
                else RestLights+=pulses.Count;
                return;
            }
            // Penalise premature activation, switching sides, duplicate
            // activations, failed releases and unconfirmed holds separately.
            Wrong+=pulses.Count(x=>x.Side!=p.Side);
            var same=pulses.Where(x=>x.Side==p.Side).ToList();
            RestLights+=same.Count(x=>x.At<clip.Cue);
            int expected=p.Kind==TaskKind.Twice ? 2 : 1;
            for(int j=0;j<expected;j++)
            {
                long start=j==0 ? clip.Cue : clip.Second;
                long close=j==0 ? clip.Rest : clip.End;
                long limit=j==0 && expected==2 ? clip.Second : At(lights.Count-1)+1;
                if(p.Side==Intent.Left) TotalLeft++; else TotalRight++;
                var hits=same.Where(x=>x.At>=start && x.At<limit).ToList();
                Repeats+=Math.Max(0,hits.Count-1);
                RestLights+=hits.Count(x=>x.At>=close);
                if(hits.Count==0 || hits[0].At>=close) { Miss++; continue; }
                var hit=hits[0];
                bool hold=p.Kind==TaskKind.Hold &&
                    (hit.At>close-400_000 || hit.Off<close-120_000 || hits.Count>1);
                if(hold) Interrupted++;
                bool late=hits.Any(x=>x.Off>=limit || x.Off>close+850_000);
                if(late) Sticky++;
                if(hits.Count==1 && !hold && !late)
                {
                    if(p.Side==Intent.Left) Left++; else Right++;
                    if(estimate.Start is long startMotion && estimate.Back is long returned &&
                       hit.At>=startMotion-100_000 && hit.At<returned)
                    {
                        TimedCues.Add(clip.Cue);
                        Onset.Add(clip.Delivered(hit.Raised)-startMotion);
                        Release.Add(clip.Delivered(hit.Released)-returned);
                    }
                }
            }
        }
    }

    // Never select a model because it never activates. No averaging a
    // wrong-side or blink trigger away with easy successes. Stable ordering
    // resolves marginal timing differences in favour of the manual baseline.
    internal static Report? Recommend(Report[] rows)
    {
        if(rows.Length!=3 || rows.Select(x=>x.Method).Distinct().Count()!=3 ||
           rows.Any(r=>r.TotalLeft<4 || r.TotalRight<4 || r.TotalLeft!=rows[0].TotalLeft || r.TotalRight!=rows[0].TotalRight))
            return null;
        var eligible=rows.Where(r=>r.Eligible).OrderByDescending(r=>r.WeakSide)
            .ThenBy(r=>r.Interrupted).ThenByDescending(r=>r.Clean).ThenBy(r=>r.Method).ToArray();
        if(eligible.Length==0) return null;
        var first=eligible[0];
        // Small latency differences are not enough evidence of an improvement.
        var tied=eligible.Where(r=>r.WeakSide==first.WeakSide && r.Clean==first.Clean &&
            r.Interrupted==first.Interrupted).ToArray();
        if(tied.Length>1 && tied.All(r=>r.Onset.Count>=4 && r.TimedCues.SequenceEqual(first.TimedCues)))
        {
            var quick=tied.MinBy(r=>Report.Median(r.Onset))!;
            if(Report.Median(first.Onset)-Report.Median(quick.Onset)>50 &&
                Report.Median(quick.Release)<=Report.Median(first.Release)+25) return quick;
        }
        return first;
    }

    internal Report[] Replay(FitProduct[] variants,CancellationToken stop)
    {
        if(!Complete || variants.Length!=3) throw new InvalidOperationException("Incomplete comparison");
        var reports=Enum.GetValues<Method>().Select(m=>new Report(m)).ToArray();
        using var process=Process.GetCurrentProcess();
        foreach (var (index,clip) in events)
        {
            stop.ThrowIfCancellationRequested();
            var p=Prompt.Schedule[index];
            var timing=p.Kind is TaskKind.Single or TaskKind.Hold ? clip.Estimate((int)p.Side-1) : default;
            for(int n=0;n<3;n++)
            {
                int k=(n+index)%3;
                var stats=reports[k];
                var cpu=variants[k].Model;
                var signals=new Signals();
                var results=new Intent[clip.Size];
                long begin=process.TotalProcessorTime.Ticks;
                try
                {
                    for(int i=0;i<results.Length;i++)
                    {
                        stop.ThrowIfCancellationRequested();
                        var (key,pair)=clip.Frames[i];
                        long t=Stopwatch.GetTimestamp();
                        var decision=Decisions.Decide(cpu.Predict(pair));
                        stats.Inference.Add(Stopwatch.GetElapsedTime(t).Ticks/10);
                        results[i]=signals.Receive(key,clip.Delivered(i),decision).Side;
                    }
                    stats.CpuTicks+=process.TotalProcessorTime.Ticks-begin;
                    stats.Record(p,clip,results,timing);
                }
                finally { signals.Stop(); Array.Clear(results); }
            }
        }
        return reports;
    }
    public void Dispose() { foreach(var clip in events.Values) clip.Dispose(); events.Clear(); }
}
