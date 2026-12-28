using System.Diagnostics;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

internal enum Difference { Unknown, Better, Close, Worse, Neither }

internal readonly record struct Outcome(Method? Pick, Difference Old, Difference Single)
{
    internal string Share => $"RESULT PICK={Pick?.ToString() ?? "None"} OLD={Old} SINGLE={Single}";
    internal string Summary
    {
        get
        {
            static string Label(Difference difference)=>difference switch
            {
                Difference.Better=>"更好",
                Difference.Close=>"接近",
                Difference.Worse=>"较弱",
                Difference.Neither=>"都未通过",
                _=>"无法判断"
            };
            return $"D 对旧 B  {Label(Old)}　　 D 对新 B  {Label(Single)}";
        }
    }
}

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

    // Compare individual events on an identical time line. A small discrete
    // fluctuation (one success) is not enough to retire a working baseline.
    private static Difference Compare(Report a,Report b)
    {
        if(!a.Eligible || !b.Eligible) return a.Eligible ? Difference.Better :
            b.Eligible ? Difference.Worse : Difference.Neither;

        static bool Wins(Report x, Report y)
        {
            if(x.WeakSide<y.WeakSide || x.Interrupted>y.Interrupted || x.Clean<y.Clean) return false;
            if(x.Interrupted<y.Interrupted || x.Clean>=y.Clean+2 || x.WeakSide>=y.WeakSide+2) return true;
            if(x.Left!=y.Left || x.Right!=y.Right || x.Onset.Count<4 ||
                !x.TimedCues.SequenceEqual(y.TimedCues)) return false;
            double onset=Report.Median(y.Onset)-Report.Median(x.Onset);
            double release=Report.Median(y.Release)-Report.Median(x.Release);
            // Tiny timing and CPU differences are mostly scheduling noise.
            bool faster=onset>50 && release>=-25 || release>50 && onset>=-25;
            double cpu=Report.Median(x.Inference), other=Report.Median(y.Inference);
            return faster && cpu<=other+1 || cpu+1<other && onset>=-25 && release>=-25;
        }
        bool better=Wins(a,b), worse=Wins(b,a);
        return better==worse ? Difference.Close : better ? Difference.Better : Difference.Worse;
    }

    internal static Outcome Decide(Report[] rows,bool added)
    {
        if(rows.Length!=3 || !rows.Select(r=>r.Method).SequenceEqual(Enum.GetValues<Method>()) ||
            rows.Any(r=>r.TotalLeft is <4 or >5 || r.TotalRight is <4 or >5 ||
                r.TotalLeft!=rows[0].TotalLeft || r.TotalRight!=rows[0].TotalRight ||
                r.Inference.Count!=rows[0].Inference.Count)) return default;

        var old=rows[0]; var single=rows[1]; var multi=rows[2];
        var vsOld=added ? Compare(multi,old) : Difference.Unknown;
        var vsSingle=added ? Compare(multi,single) : Difference.Unknown;
        bool useSingle=single.Eligible && Compare(single,old)==Difference.Better;
        bool useMulti=added && multi.Eligible && vsOld==Difference.Better;
        Method? best=useMulti && (!useSingle || vsSingle==Difference.Better) ? Method.Neighbours :
            useSingle ? Method.Automatic : old.Eligible ? Method.Original : null;
        return new(best,vsOld,vsSingle);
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
