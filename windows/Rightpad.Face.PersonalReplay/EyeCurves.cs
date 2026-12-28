using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

// Retrospective descriptions only. No learned parameters, decisions or sample writer.
internal enum Signal { Score,Band,Upper,Lower,Center,Inner,Outer,Motion,Squint,GapA,GapB,GapC }
internal sealed record Series(double?[] Raw,double? Reference,double? Scale,bool Decreasing)
{
    // Positive is an increase in closure, narrowing or squint, depending on channel.
    internal double? Delta(int i)=>Decreasing?Reference-Raw[i]:Raw[i]-Reference;
    internal double? Median3(int i)
    {
        if(i<2 || Delta(i-2) is not {} a || Delta(i-1) is not {} b || Delta(i) is not {} c) return null;
        return Math.Max(Math.Min(a,b),Math.Min(Math.Max(a,b),c));
    }
}

internal sealed class EyeCurves
{
    internal readonly int Slot;
    internal readonly Pair Window;
    internal readonly Tick[] Ticks;
    internal readonly TailLamps.Trace[] Lamps;
    internal readonly ChangeSpan[] Changes;
    internal readonly SegmentReview Reviewed;
    private readonly Series[,] series=new Series[Enum.GetValues<Signal>().Length,2];
    internal Series Line(Signal signal,int eye)=>series[(int)signal,eye];
    internal long Begin { get; }
    internal double Relative(long at)=>Ms(at-Window.Start);
    internal double At(int i)=>Relative(Ticks[i].At);
    internal bool After(int i)=>Ticks[i].At>=Window.Start && Ticks[i].Delivered<Window.End;
    internal IEnumerable<int> Post=>Enumerable.Range(0,Ticks.Length).Where(After);
    internal IEnumerable<int> Edges(int row)=>Enumerable.Range(0,Ticks.Length).Where(i=>Ticks[i].Row(row).Report!=Side.None);
    internal IEnumerable<int> InWindow(int row)=>Edges(row).Where(After);
    // Scan can start on ANY one of the four crossings. Never clamp the
    // original scale here. A band is strictly positive, the score can be 100.
    internal double? Crossing(Signal signal,int eye)
    {
        var s=Line(signal,eye);
        return signal==Signal.Score?s.Reference+s.Scale:signal==Signal.Band?s.Reference-s.Scale:null;
    }
    internal int Unreachable=>Enumerable.Range(0,2).Sum(e=>
        (Crossing(Signal.Score,e)>100?1:0)+(Crossing(Signal.Band,e)<=0?1:0));

    private static double? Value(Signal s,EyeData d,Supplement j,TailMotion.Motion? flow)
    {
        TailMotion.Edges? Region(int mask)=>d.Regions is {} p && (p.Mask&mask)!=0?
            mask==1?p.Inner:mask==2?p.Center:p.Outer:null;
        double? Span(int mask)=>Region(mask) is {} e?e.Bottom-e.Top:null;
        return s switch
        {
            Signal.Score=>d.Score,Signal.Band=>d.BandPct,Signal.Squint=>j.Squint,
            Signal.Inner=>Span(1),Signal.Center=>Span(2),Signal.Outer=>Span(4),
            Signal.Upper=>Region(2)?.Top,Signal.Lower=>Region(2)?.Bottom,
            Signal.Motion=>flow?.Travel.Net,
            Signal.GapA=>100*j.A/j.Width,Signal.GapB=>100*j.B/j.Width,Signal.GapC=>100*j.C/j.Width,
            _=>throw new ArgumentOutOfRangeException(nameof(s))
        };
    }

    internal EyeCurves(int slot,Pair window,TrialFrame[] frames,Tick[] ticks,Review answer,long begin)
    {
        Slot=slot;
        Begin=begin;
        Window=window;
        Ticks=ticks;
        if(frames.Length==0 || frames.Length!=ticks.Length || frames.Any(x=>x.Gap!=BreakReason.None ||
            x.Frame.At<begin || x.Frame.At>=window.End)) throw new InvalidDataException("Unusable segment");
        var data=frames.Select(f=>f.Frame).ToArray();
        // Replay again with the original private lamp probe for reference/lead diagnostics.
        // Require exact agreement with the saved-version replay before exposing results.
        var engine=new Replay();
        Lamps=new TailLamps.Trace[data.Length];
        for(int i=0;i<data.Length;i++)
        {
            if(engine.Step(data[i])!=ticks[i]) throw new InvalidDataException("Curve replay mismatch");
            Lamps[i]=engine.LampState;
        }
        Changes=PersonalTrial.Scan(data,Begin);
        var scan=ChangeScan.Measure(data,Begin);
        Reviewed=SegmentReview.Join(scan,window,answer);
        var reference=Enumerable.Range(0,data.Length).Where(i=>data[i].Received<Begin+T(3000) &&
            PersonalTrial.Complete(data[i])).ToArray();
        for(int e=0;e<2;e++)
        foreach(var signal in Enum.GetValues<Signal>())
        {
            var raw=frames.Select((r,i)=>e==0?Value(signal,r.Frame.Left,r.Left,ticks[i].Motion?.Left):
                Value(signal,r.Frame.Right,r.Right,ticks[i].Motion?.Right)).ToArray();
            double? baseline=null,scale=null;
            var trainingFree=reference.Select(i=>raw[i]).OfType<double>().ToArray();
            if(signal==Signal.Motion) baseline=0;
            else if(trainingFree.Length>=20)
            {
                var level=PersonalTrial.Level.Fit(trainingFree,signal==Signal.Score?18:signal==Signal.Band?3:0);
                baseline=level.Median;
                if(signal is Signal.Score or Signal.Band) scale=level.Scale;
            }
            series[(int)signal,e]=new(raw,baseline,scale,signal is Signal.Band or Signal.Lower or
                Signal.Inner or Signal.Center or Signal.Outer or Signal.GapA or Signal.GapB or Signal.GapC);
        }
    }

    // Equal handling of both sides. A descriptive landmark for examining
    // unmatched windows, not an inferred intent, onset, new match or latency.
    // Rank by the weaker of two concurrent changes in the same eye, with
    // fixed units (18 score points and 3 percentage points of eye width).
    internal double? Joint(int i,int eye)
    {
        if(i<2 || Ticks[i].At-Ticks[i-1].At>T(50) || Ticks[i-1].At-Ticks[i-2].At>T(50) ||
            Line(Signal.Score,eye).Median3(i) is not {} s || Line(Signal.Band,eye).Median3(i) is not {} b)
            return null;
        return Math.Min(s/18,b/3);
    }
    internal int? Strongest(IEnumerable<int> indices)
    {
        int? best=null;
        double maximum=0;
        foreach(int i in indices)
            if(i>=2 && After(i-2) && Joint(i,0) is {} a && Joint(i,1) is {} b && Math.Max(a,b)>maximum)
            {
                maximum=Math.Max(a,b);
                best=i;
            }
        return best;
    }

    // Covered time is the sum between two successive usable results.
    // Do not extrapolate across a break or beyond the edge of a window.
    internal double Covered(int row)
    {
        bool Valid(Tick x)=>row<0?x.Common:x.Row(row).Probe.Available;
        long time=0;
        foreach(var i in Post)
            if(i>0 && After(i-1) && Valid(Ticks[i-1]) && Valid(Ticks[i]) &&
                Ticks[i].At-Ticks[i-1].At<=T(50))
                time+=Ticks[i].At-Ticks[i-1].At;
        return Ms(time);
    }
}

internal sealed record CurveRun(Review Answer,Analysis Result,EyeCurves[] Blocks)
{
    internal static CurveRun Read(PersonalTrial trial)
    {
        if(trial.Skipped==null) throw new InvalidDataException("Segmented trial required");
        var result=trial.Analyze();
        if(result.Trace.Length==0) throw new InvalidDataException("No complete blocks");
        var kept=Enumerable.Range(0,8).Where(result.Included).Select(i=>new EyeCurves(i,result.Windows[i],
            trial.Frames.Where(f=>trial.Part(f.Frame.At)==i).ToArray(),
            result.Trace.Where(t=>trial.Part(t.At)==i).ToArray(),trial.Labels.Answer,trial.Boundary(i))).ToArray();
        for(int row=0;row<3;row++)
            if(kept.Sum(b=>b.Edges(row).Count())!=result.Reports(row,false) ||
                kept.Where(b=>b.Window.Prompt==Side.None).Sum(b=>b.InWindow(row).Count())!=result.Reports(row,true))
                throw new InvalidDataException("Window accounting mismatch");
        return new(trial.Labels.Answer,result,kept);
    }
}
