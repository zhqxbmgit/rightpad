using System.Text;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// UI timestamps never enter the measurement stream. Only completed change
// summaries stay in memory for matching after the last input has arrived.
internal sealed class NearGuide
{
    internal const int Seconds=50;
    internal readonly record struct Prompt(long At,Side Target);
    private readonly Side[] plan=[Side.Left,Side.Right,Side.None,Side.Right,Side.Left,Side.None];
    private readonly List<Prompt> prompts=[];
    internal IReadOnlyList<Prompt> Prompts=>prompts;

    internal NearGuide() => Random.Shared.Shuffle(plan.AsSpan());

    internal string Show(long us)
    {
        if(us<20_000_000) return "自然看屏幕，正常眨眼";
        int slot=(int)((us-20_000_000)/5_000_000);
        if(slot>=plan.Length) return "正在结束…";
        if(slot==prompts.Count) prompts.Add(new(us,plan[slot]));
        if(slot!=prompts.Count-1) throw new InvalidOperationException("Missed prompt");
        if(us-prompts[slot].At>=2_700_000) return "放松，正常眨眼";
        return plan[slot] switch
        {
            Side.Left=>"轻闭左眼一次",
            Side.Right=>"轻闭右眼一次",
            _=>"继续自然看屏幕"
        };
    }
}

internal sealed class NearStudy(PersonalReference reference)
{
    private sealed record Change(UnpromptedChange Base,LidChange Lid,DiagnosticChange Diagnostic,
        StrategyTick? Extra,(Side Side,long Delay)[] Timing);
    // The other three 3Q clocks complement Geometry50/80 and Joint80.
    private readonly (string Name,OnsetStudy? Trial)[] timing=[
        ("Geometry100",new OnsetStudy(CheckSource.Geometry,100)),
        ("Joint50",reference.Center==null?null:new OnsetStudy(CheckSource.RelativeJoint,50,reference.Center)),
        ("Joint100",reference.Center==null?null:new OnsetStudy(CheckSource.RelativeJoint,100,reference.Center))];
    private (Side Side,long Delay)[] timingResults=new (Side,long)[3];
    private readonly List<Change> events=[];
    private readonly EarlyDiagnostics diagnostics=new(reference);
    private readonly EarlyStrategies strategies=new(reference);
    private readonly LidProfile profile=new(reference);
    private StrategyTick? extra;
    private readonly Histogram ages=new();
    private readonly List<long> cuts=[];
    private long previous=-1,sequence;
    private static readonly StudyMethod[] Original=UnpromptedStudy.Methods;
    private static readonly EarlyPolicy[] Policies=Enum.GetValues<EarlyPolicy>();

    private void Close(UnpromptedChange? change,DiagnosticChange? d,LidChange? lid)
    {
        if(change==null && d==null && lid==null) return;
        if(change==null || d is not {} diagnostic || lid==null || change.Start!=lid.Start ||
            diagnostic.Live?.Capture!=lid.Live?.Capture || diagnostic.AtScore?.Capture!=lid.AtScore?.Capture ||
            (extra!=null && extra.Start!=change.Start) || events.Count>=512)
            throw new InvalidDataException("Near change mismatch or capacity");
        events.Add(new(change,lid,diagnostic,extra,timingResults));
        timingResults=new (Side,long)[timing.Length];
        extra=null;
    }

    internal void Step(PersonalFrame f,StudyTick tick,UnpromptedChange? finished)
    {
        ages.Add(f.AgeUs/1000d);
        var pair=reference.Geometry.Read(f.SignalsAt(0).Frame,true);
        var onset=new OnsetFrame(f.Seq,f.Us,f.AgeUs,pair,f.Blink,Squint:f.Squint,CaptureGap:f.CaptureGap);
        for(int i=0;i<timing.Length;i++)
        {
            var side=timing[i].Trial?.Step(onset).Candidate??Side.None;
            if(side!=Side.None && tick.OnsetUs is long start && timingResults[i].Side==Side.None)
                timingResults[i]=(side,tick.ArrivalUs-start);
        }
        if(f.CaptureGap || f.AgeUs>100_000 || previous>=0 && (f.Us-previous>50_000 || f.Seq!=sequence+1)
            || !f.Blink.Valid || !f.Squint.Valid || !pair.Valid)
        {
            if(cuts.Count>=4096) throw new InvalidDataException("Near interruptions");
            cuts.Add(f.Us);
        }
        previous=f.Us;
        sequence=f.Seq;
        if(strategies.Observe(f,tick) is {} decision)
        {
            if(extra!=null) throw new InvalidDataException("Repeated score");
            extra=decision;
        }
        Close(finished,diagnostics.Observe(f,tick),profile.Observe(f,tick));
    }

    internal void Clear()
    {
        strategies.Stop();
        diagnostics.Cancel();
        profile.Cancel();
        events.Clear();
        cuts.Clear();
        extra=null;
    }

    private static string Value(double? n)=>n?.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)??"-";
    private static string Range(IEnumerable<double> values)
    {
        var v=values.ToArray();
        return v.Length==0?"0/-/-":$"{v.Length}/{Value(v.Min())}/{Value(v.Max())}";
    }

    internal string Finish(UnpromptedChange? tail,NearGuide guide)
    {
        Close(tail,diagnostics.Complete(),profile.Complete());
        var cues=guide.Prompts;
        if(cues.Count!=6) throw new InvalidDataException("Missing guide timing");
        var output=new StringBuilder();
        output.AppendLine("NEAR version=1 duration=50 reference=15 "+ages.SummaryText("evalAgeMs"));
        // The first block and two no-action cues are independent controls.
        for(int slot=-1;slot<cues.Count;slot++)
        {
            long begin=slot<0?15_000_000:cues[slot].At;
            long end=slot+1<cues.Count?cues[slot+1].At:50_000_000;
            Side target=slot<0?Side.None:cues[slot].Target;
            var block=events.Where(e=>e.Base.Start>=begin && e.Base.Start<end).ToArray();
            var pool=block.Where(e=>e.Base.Start-begin is >=200_000 and <=2_000_000).ToArray();
            bool crossing=events.Any(e=>e.Base.Start<begin && e.Base.End>=begin);
            bool broken=cuts.Any(t=>t>=begin && t<end);
            bool incomplete=block.Any(e=>!e.Base.Recovered || e.Base.End>=end || e.Base.Cut!=null);
            bool uncertain=crossing || incomplete || broken;
            string status=target==Side.None ? (uncertain?"ControlPartial":"Control") :
                uncertain?"Uncertain":pool.Length switch { 0=>"NoOnset",1=>"Unique",_=>"Multiple" };
            Change? first=target==Side.None?null:pool.FirstOrDefault();
            var eligible=block.Where(e=>e.Base.Recovered && e.Base.End<end && e.Base.Cut==null);
            var values=eligible.Select(e=>e.Lid.Live).OfType<LidSlope>().ToArray();
            output.AppendLine($"BLOCK {slot+1} target={target} atUs={begin} spanUs={end-begin} status={status} "+
                $"changes={block.Length} pool={pool.Length} crossing={crossing} cut={broken} incomplete={incomplete} "+
                $"C={Range(values.Select(v=>v.C))} E={Range(values.Select(v=>v.E))} "+
                $"supplements={block.Count(e=>e.Diagnostic.Added)} flips={block.Count(e=>e.Diagnostic.Flipped)}");
            if(first is {} x)
                output.AppendLine($"FIRST onlyApproximate=True onsetUs={x.Base.Start-begin} spanUs={x.Base.End-x.Base.Start} "+
                    $"prefix={x.Diagnostic.Prefix} score={x.Diagnostic.Score} C={Value(x.Lid.Live?.C)} E={Value(x.Lid.Live?.E)} "+
                    $"atScoreC={Value(x.Lid.AtScore?.C)} earlyOrder={Value(x.Diagnostic.Live?.Order)} finalOrder={Value(x.Diagnostic.Final?.Order)}");
            foreach(var m in Original)
            {
                int i=(int)m;
                var stop=first?.Lid.Stop(m);
                var vote=first?.Base.First[i]??default;
                string latency=vote.Side==Side.None?"-":(vote.Arrival-first!.Base.Start).ToString();
                int left=block.Count(e=>e.Base.First[i].Side==Side.Left);
                int right=block.Count(e=>e.Base.First[i].Side==Side.Right);
                int repeats=block.Sum(e=>Math.Max(0,e.Base.Votes[i]-1));
                output.AppendLine($"{m} first={vote.Side} deliveryUs={latency} L={left} R={right} repeats={repeats} "+
                    $"stop={stop?.State??"-"} beforeC={Value(stop?.Before.Live?.C)} beforePoints={stop?.Before.Count} "+
                    $"beforeSpanUs={stop?.Before.Span} firstC={Value(stop?.Before.FirstC)} lastC={Value(stop?.Before.LastC)}");
            }
            for(int i=0;i<timing.Length;i++)
            {
                var v=first?.Timing[i]??default;
                int left=block.Count(e=>e.Timing[i].Side==Side.Left);
                int right=block.Count(e=>e.Timing[i].Side==Side.Right);
                string delay=v.Side==Side.None?"-":v.Delay.ToString();
                output.AppendLine($"{timing[i].Name} ready={timing[i].Trial!=null} first={v.Side} deliveryUs={delay} L={left} R={right}");
            }
            foreach(var policy in Policies)
            {
                int i=(int)policy;
                var v=first?.Extra?.Votes[i];
                int left=block.Count(e=>e.Extra?.Votes[i].Side==Side.Left);
                int right=block.Count(e=>e.Extra?.Votes[i].Side==Side.Right);
                string delay=v is { Side:not Side.None } ? (first!.Extra!.Arrival-first.Base.Start).ToString() : "-";
                output.AppendLine($"{policy} first={v?.Side??Side.None} state={v?.State??Evaluation.NoScore} deliveryUs={delay} "+
                    $"L={left} R={right} scores={block.Count(e=>e.Extra!=null)}");
            }
        }
        return output.ToString();
    }
}
