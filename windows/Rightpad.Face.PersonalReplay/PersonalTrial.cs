using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// No landmarks, raster coordinates, UI state or decision results in the input.
internal readonly record struct Supplement(double? Squint,double? Width,double? A,double? B,double? C)
{
    internal void Validate()
    {
        static bool Gap(double? v)=>v is null or >=-2204 and <=2204;
        if(Squint is not (null or >=0 and <=100) || Width is not (null or >=4 and <=2204) ||
            !Gap(A) || !Gap(B) || !Gap(C) || Width==null && (A!=null || B!=null || C!=null))
            throw new InvalidDataException("Joint measurement");
    }
}
internal enum BreakReason { None, NoFace, Reacquiring, Excluded, NoSites }
internal sealed record TrialFrame(Sample Frame,Supplement Left,Supplement Right,BreakReason Gap);
internal sealed record Analysis(Tick[] Trace,Pair[] Windows,int? Kept=null)
{
    internal bool Included(int index)=>Kept==null || (Kept.Value & (1<<index))!=0;
    internal int Segments=>Enumerable.Range(0,8).Count(Included);
    internal IEnumerable<Pair> Quiet=>Windows.Where((w,i)=>w.Prompt==Side.None &&
        (Kept==null?i!=0:Included(i)));
    internal int Candidates=>Windows.Count(w=>w.State==PairState.Candidate);
    internal int Reports(int row,bool quietOnly)=>Trace.Count(t=>t.Row(row).Report!=Side.None &&
        (!quietOnly || Quiet.Any(w=>(Kept==null || t.At>=w.Start) && t.Delivered>=w.Start && t.Delivered<w.End)));
    internal string Totals(bool quietOnly)=>string.Join(" / ",Enumerable.Range(0,3).Select(i=>Reports(i,quietOnly)));
    internal string Summary=>Kept==null?$"{Trace.Length} 帧   ·   {Candidates} 个可配对候选（共 4 次动作提示）":
        $"完整 {Segments} / 8 段   ·   {Trace.Length} 帧   ·   {Candidates} 个可配对候选";
}

internal sealed partial record PersonalTrial(bool Fixture,TrialFrame[] Frames,Notes Labels,int? Skipped=null)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public long[]? Bounds { get; init; }
    internal long Boundary(int i)=>Bounds==null?Begin(i):Bounds[i];
    internal int Part(long at)=>Bounds==null?Slot(at):Array.FindLastIndex(Bounds,b=>b<=at);
    internal const string Marker="opening-median-iqr/2;explicit-breaks";
    internal static readonly EyeData Empty=new(null,null,null,null);
    internal int Missing=>Frames.Count(f=>f.Gap==BreakReason.NoFace);
    internal int Recovering=>Frames.Count(f=>f.Gap==BreakReason.Reacquiring);
    private static bool Fresh(Sample f)=>f.Received-f.At<T(100) && f.Left.Score!=null && f.Right.Score!=null;
    internal static bool Complete(Sample f)=>Fresh(f) && f.Left.BandPct!=null && f.Right.BandPct!=null;
    internal Analysis Analyze()
    {
        if(Frames.Length is <1 or >4096 || Frames.Any(x=>x==null || x.Frame==null) ||
            Labels.Answer is not (Review.Followed or Review.Uncertain) || Labels.Cues.Length!=6 ||
            Labels.End<T(50000) || Labels.End>T(Bounds==null?50160:AdaptivePace.LimitMs) || Frames[0].Frame.At>T(500) ||
            Frames[^1].Frame.Received>Labels.End || Labels.End-Frames[^1].Frame.At>=(Skipped==null?T(100):T(500)))
            throw new InvalidDataException("Incomplete trial");
        foreach(var side in new[]{Side.Left,Side.Right,Side.None})
            if(Labels.Cues.Count(c=>c.Task==side)!=2) throw new InvalidDataException("Unbalanced prompts");
        if(Bounds!=null)
        {
            if(Skipped==null) throw new InvalidDataException("Missing segment flags");
            AdaptivePace.Verify(Bounds,Labels,Skipped.Value);
        }
        else for(int i=0;i<6;i++)
        {
            long lag=Labels.Cues[i].Shown-(Skipped==null?T(20000+5000*i):PromptAt(i+2));
            if(lag<0 || lag>T(160)) throw new InvalidDataException("Display time");
        }
        if(Skipped!=null) return AnalyzeSegments();
        long control=0,brokenAt=0;
        Sample? prior=null;
        foreach(var row in Frames)
        {
            var f=row.Frame;
            Samples.ValidateFrame(f,prior);
            row.Left.Validate();
            row.Right.Validate();
            if(row.Gap is not (BreakReason.None or BreakReason.NoFace or BreakReason.Reacquiring) || brokenAt!=0 && f.At-brokenAt>=T(750))
                throw new InvalidDataException("Extended loss");
            if(row.Gap!=BreakReason.None)
            {
                if(f.Left!=Empty || f.Right!=Empty || row.Left!=default || row.Right!=default ||
                    brokenAt==0 && row.Gap!=BreakReason.NoFace) throw new InvalidDataException("Gap data");
                if(brokenAt==0) brokenAt=f.At;
            }
            else
            {
                if(f.Left.WidthPx==null || f.Right.WidthPx==null || brokenAt!=0 && !Complete(f))
                    throw new InvalidDataException("Invalid reacquisition");
                brokenAt=0;
            }
            if(f.Seq!=(prior?.Seq??0)+1 || prior!=null && f.At-prior.At>T(250))
                throw new InvalidDataException("Sequence gap");
            if(prior!=null && prior.At>=T(15000) && f.At<=T(20000) && f.Received<=Labels.Cues[0].Shown &&
                f.At-prior.At<=T(50) && Complete(prior) && Complete(f)) control+=f.At-prior.At;
            prior=f;
        }
        if(control<T(1000) || brokenAt!=0) throw new InvalidDataException("Missing control or incomplete end");
        var data=Frames.Select(r=>r.Frame).ToArray();
        var trace=Replay.Run(data);
        var changes=Scan(data);
        return new(trace,Pairing.Match(changes,Labels));
    }

    // A conservative, direction-free change marker for retrospective pairing.
    // Freeze per-eye noise scales before 3 s. No prompts, signed gaps, winner
    // selection or lookahead. A crossing marks a possible change, never a key.
    internal readonly record struct Level(double Median,double Scale)
    {
        internal static Level Fit(IEnumerable<double> values,double floor)
        {
            var x=values.Order().ToArray();
            return new(x[x.Length/2],Math.Max(floor,3*(x[x.Length*3/4]-x[x.Length/4])));
        }
    }
    internal static ChangeSpan[] Scan(Sample[] data,long origin=0)
    {
        var initial=data.Where(f=>f.Received<origin+T(3000) && Complete(f)).ToArray();
        if(initial.Length<20) return [new(0,long.MaxValue,true)];
        Func<EyeData,double> Eye(Func<Sample,EyeData> side)
        {
            var score=Level.Fit(initial.Select(f=>side(f).Score!.Value),18);
            var band=Level.Fit(initial.Select(f=>side(f).BandPct!.Value),3);
            return e=>Math.Max((e.Score!.Value-score.Median)/score.Scale,
                (band.Median-(e.BandPct??band.Median))/band.Scale);
        }
        var left=Eye(f=>f.Left);
        var right=Eye(f=>f.Right);
        List<ChangeSpan> spans=[];
        long last=0;
        long? start=null,broken=0;
        int relaxed=0;
        foreach(var f in data.Where(f=>f.At>=origin+T(3000)))
        {
            if(!Fresh(f) || last!=0 && f.At-last>T(65))
            {
                broken??=start??last+1;
                relaxed=0;
                start=null;
            }
            last=f.At;
            if(!Fresh(f)) continue;
            double size=Math.Max(left(f.Left),right(f.Right));
            relaxed=size<=.5 && Complete(f)?relaxed+1:0;
            if(relaxed==2)
            {
                if((broken??start) is {} since) spans.Add(new(since,f.At,broken!=null));
                broken=start=null;
            }
            if(broken==null && size>=1) start??=f.At;
        }
        if((broken??start) is {} pending) spans.Add(new(pending,long.MaxValue,true));
        return spans.ToArray();
    }
}
