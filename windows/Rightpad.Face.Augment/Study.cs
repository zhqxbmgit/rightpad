using System.Text.Json;
using static Rightpad.Face.Binocular.EyeCrop;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.Adapt;

// No model references retained between passes. Store only scores and event
// times. The training worker does not receive this grid or its output.
internal sealed class Study(string name)
{
    private static readonly Condition[] Plan = [
        ..Condition.Plan,
        new("slant1",Vertical:-.17,Horizontal:.12),
        new("slant2",Vertical:.17,Horizontal:-.12),
        new("slant3",Vertical:-.26,Horizontal:-.14),
        new("slant4",Vertical:.26,Horizontal:.14),
        new("leftShade",Side:0,Vertical:.14,Band:-.22),
        new("rightShade",Side:1,Vertical:-.14,Band:-.22),
        new("leftShine",Side:0,Horizontal:-.13,Band:.12),
        new("rightShine",Side:1,Horizontal:.13,Band:.12),
        new("view1",X:-2,Y:1,Angle:-3,Scale:1.04,Vertical:-.16),
        new("view2",X:2,Y:-1,Angle:3,Scale:.96,Vertical:.16),
        new("view3",Y:-3,Angle:-4,Scale:.95,Horizontal:.17,Band:-.12),
        new("view4",Y:3,Angle:4,Scale:1.05,Horizontal:-.17,Band:.09)
    ];
    private static readonly Challenge[] Challenges=Plan.Select(c=>new Challenge(c)).ToArray();
    private readonly List<SegmentScore>[] cells=Plan.Select(_=>new List<SegmentScore>()).ToArray();
    private readonly List<long[]> events=[];
    private readonly string recipe=name;
    private int verified;
    internal float Parity;
    internal int[] Accepted=[];
    internal int Weak;

    internal static Study Evaluate(string name,EyeFrame[][] clips,CpuReplay? current,Neural? cpu)
    {
        Require((current is null)!=(cpu is null) && (name=="current")==(cpu is null));
        var result=new Study(name);
        Require(Condition.Plan.Length==52 && Plan.Length==64 && Plan.DistinctBy(c=>c.Name).Count()==64);
        foreach(var p in Recorder.Plan)
        {
            Trainer.NoGame();
            result.Clip(p,clips[p.Group],current,cpu);
        }
        Require(result.verified==clips.Sum(c=>c.Length) &&
            result.cells.All(row=>row.Select(s=>s.Cue).SequenceEqual(Recorder.Plan) &&
            row.Sum(s=>s.Frames)==result.verified));
        return result;
    }

    private void Clip(Prompt p,EyeFrame[] rows,CpuReplay? current,Neural? cpu)
    {
        var pair=new float[Pair];
        var raw=new double[Pair];
        var scratch=new double[Size];
        var source=new float[Pair];
        var steps=new LampStep[rows.Length];
        var original=new LampStep[rows.Length];
        void Reset()
        {
            current?.Reset();
            cpu?.Reset();
            Require(cpu==null || cpu.Empty);
        }
        try
        {
            for(int k=0;k<=Plan.Length;k++)
            {
                Reset();
                bool repeat=k==Plan.Length;
                var cycle=new Cycle();
                for(int i=0;i<rows.Length;i++)
                {
                    var row=rows[i];
                    if(k==0 || repeat)row.ToNetwork(pair);
                    else
                    {
                        Challenges[k].Render(row.Values.Span,raw,scratch);
                        using var transformed=EyeFrame.Aligned(row.RelativeUs,raw);
                        transformed.ToNetwork(pair);
                        if(Plan[k].Side>=0)
                        {
                            row.ToNetwork(source);
                            int other=(1-Plan[k].Side)*Size;
                            source.AsSpan(other,Size).CopyTo(pair.AsSpan(other));
                        }
                    }
                    LampStep s;
                    if(current!=null)
                    {
                        s=current.Replay(pair,row.RelativeUs);
                        var check=cycle.Receive(row.RelativeUs,(Phase)s.Phase);
                        Require(s.Light==(int)check.Light && s.Start==(int)check.Start);
                    }
                    else
                    {
                        var prediction=cpu!.Predict(pair,row.RelativeUs);
                        var b=prediction.Baseline;
                        var d=cycle.Receive(row.RelativeUs,prediction.Phase);
                        s=new((int)d.Light,(int)d.Start,(int)prediction.Phase,b.None,b.Left,b.Right,b.Relax);
                    }
                    if(repeat) { Require(s==original[i]); verified++; }
                    else
                    {
                        if(k==0)original[i]=s;
                        steps[i]=s;
                    }
                }
                if(!repeat)
                {
                    var score=SegmentScore.Measure(p,rows,steps,cycle.Denied.Sum());
                    cells[k].Add(score);
                    if(k==0) events.Add(Enumerable.Range(0,steps.Length)
                        .Where(i=>steps[i].Start!=0 && SegmentScore.Inside(rows[i].RelativeUs))
                        .Select(i=>rows[i].RelativeUs).ToArray());
                }
            }
        }
        finally
        {
            Array.Clear(steps);Array.Clear(original);Array.Clear(pair);Array.Clear(raw);
            Array.Clear(source);Array.Clear(scratch);
            Reset();
        }
    }

    internal static bool Intact(SegmentScore t)=>t.Exact && !t.Interrupted && !t.Short && !t.NoRest;

    private sealed class Totals(List<SegmentScore> rows)
    {
        private static readonly string[] Labels=SegmentScore.Columns.Split(' ');
        private readonly int[] counts=SegmentScore.Totals(rows);
        internal int Get(string field)=>counts[Array.IndexOf(Labels,field)];
        internal int Good=>rows.Count(s=>Intact(s) && s.Active>0);
        internal int Control=>Get("watch")+Get("blink");
        internal int Hazard=>Get("wrong")+Get("extra")+Get("repeat");
        internal int Breaks=>Get("interrupt")+Get("short")+Get("stuck");
        internal int[] Export()=>[..counts,Good,rows.Count(s=>s.Active>0 && s.Starts.Length==0),
            rows.Count(s=>s.Active>0 && Intact(s) && s.Cue.Cue is Cue.HoldLeft or Cue.HoldRight)];
    }

    private Totals Range(int first,int count,bool? check=null) =>
        new(cells.Skip(first).Take(count).SelectMany(x=>x)
            .Where(t=>!check.HasValue || t.Cue.Check==check.Value).ToList());

    // Explicit development-only view, even though all recipes are evaluated in
    // one pass per model to avoid retaining or recreating any candidate.
    internal sealed record Screen(string Name,bool BaselineOK,int Good,int Control,int Hazard,int Breaks,int Silent);
    private Screen Development(Study previous)
    {
        var a=Range(0,1,false);
        var b=Range(1,51,false);
        var original=cells[0].Take(16).Zip(previous.cells[0].Take(16));
        bool ok=original.All(pair=>!Intact(pair.Second) || Intact(pair.First)) &&
            a.Hazard==0 && a.Breaks==0 && a.Get("unclear")==0;
        return new(recipe,ok,b.Good,b.Control,b.Hazard,b.Breaks,b.Get("silent"));
    }
    internal static Screen? Select(Screen baseline,IEnumerable<Screen> candidates) =>
        candidates.Where(x=>x.BaselineOK && x.Good>baseline.Good && x.Control<=baseline.Control &&
            x.Hazard<=baseline.Hazard && x.Breaks<=baseline.Breaks && x.Silent==0)
            .OrderByDescending(x=>x.Good).ThenBy(x=>x.Hazard).ThenBy(x=>x.Breaks).FirstOrDefault();

    private bool Confirm(Study baseline)
    {
        var r=Range(0,1,true);
        var old=baseline.Range(1,51,true);
        var check=Range(1,51,true);
        var fresh=Range(52,12,true);
        var prior=baseline.Range(52,12,true);
        bool Better(Totals n,Totals o)=>n.Good>o.Good && n.Control<=o.Control && n.Hazard<=o.Hazard &&
            n.Breaks<=o.Breaks && n.Get("silent")==0;
        return r.Good==6 && r.Get("exact")==8 && r.Breaks==0 && Better(check,old) && Better(fresh,prior) &&
            Range(52,12).Get("silent")==0;
    }

    private object Timing(Study current)
    {
        var differences=new List<long>();
        for(int i=0;i<24;i++)
        {
            if(!Intact(cells[0][i]) || !Intact(current.cells[0][i]))continue;
            Require(events[i].Length==current.events[i].Length);
            differences.AddRange(events[i].Zip(current.events[i],(a,b)=>a-b));
        }
        differences.Sort();
        int n=differences.Count;
        return new {n,earlier=differences.Count(d=>d<0),later=differences.Count(d=>d>0),
            medianMs=n==0?0:Math.Round((differences[(n-1)/2]+differences[n/2])/2000d,3)};
    }

    private object Export(Study baseline)=>new {
        recipe,verified,Parity,Accepted,Weak,timing=Timing(baseline),
        raw=cells[0].Select(x=>new {x.Starts,x.Outside,x.Lit,x.Interrupted,x.Short,x.NoRest}),
        rounds=Enumerable.Range(0,3).Select(i=>new Totals(cells[0].Skip(8*i).Take(8).ToList()).Export()),
        per=cells.Select(x=>new Totals(x).Export()),
        dev=Range(1,51,false).Export(),reg=Range(1,51,true).Export(),
        freshDev=Range(52,12,false).Export(),freshReg=Range(52,12,true).Export()
    };

    internal static string Report(List<Study> runs)
    {
        Require(runs.Count==4 && runs.All(x=>x.verified==runs[0].verified));
        var baseline=runs[0];
        var ratings=runs.Select(s=>s.Development(baseline)).ToArray();
        var locked=Select(ratings[0],ratings.Skip(1));
        bool confirmed=locked!=null && runs.Single(x=>x.recipe==locked.Name).Confirm(baseline);
        return JsonSerializer.Serialize(new {
            names=Plan.Select(p=>p.Name),columns=SegmentScore.Columns+" intact empty held",
            ratings,leader=locked?.Name??"none",confirmed,
            runs=runs.Select(r=>r.Export(baseline))
        }).Replace(@"\u002B","+");
    }
}
