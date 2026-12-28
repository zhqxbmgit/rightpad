using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Interpret a completed scan only. No side prediction or training label.
internal enum MatchStatus { NoReference,Unconfirmed,Control,Interrupted,Crossing,Missing,Multiple,Complex,Brief,Outside,Candidate }
internal sealed record SegmentReview(ChangeScan Scan,Movement[] Overlap,MatchStatus Status)
{
    internal static SegmentReview Join(ChangeScan scan,Pair window,Review answer)
    {
        var spans=scan.Spans.Where(x=>x.Overlaps(window.Start,window.End)).ToArray();
        MatchStatus State()
        {
            if(scan.Rest==null) return MatchStatus.NoReference;
            if(window.Prompt==Side.None) return MatchStatus.Control;
            if(answer!=Review.Followed) return MatchStatus.Unconfirmed;
            if(spans.Any(s=>s.Kind is Shape.Cut or Shape.Initial or Shape.Unsettled || s.Settled==long.MaxValue))
                return MatchStatus.Interrupted;
            if(spans.Any(s=>s.Start<window.Start || s.Settled>=window.End)) return MatchStatus.Crossing;
            if(spans.Length==0) return MatchStatus.Missing;
            if(spans.Length>1) return MatchStatus.Multiple;
            if(spans[0].Kind==Shape.Reclosed) return MatchStatus.Complex;
            if(spans[0].Kind==Shape.Brief) return MatchStatus.Brief;
            // Preserve the original inclusive onset interval and strict end.
            var result=Pairing.Join([new(spans[0].Start,spans[0].Settled,false)],answer,
                window.Start,window.End,window.Prompt);
            return result.State switch
            {
                PairState.Outside=>MatchStatus.Outside,
                PairState.Candidate=>MatchStatus.Candidate,
                _=>throw new InvalidDataException("Unexpected unique movement")
            };
        }
        return new(scan,spans,State());
    }

    // Negative control: could an unprompted window pass the structural and
    // timing requirements alone? No synthetic side, answer or label is assigned.
    internal bool IsolatedInTime(Pair window)=>Overlap is [{Kind:Shape.Single} m] &&
        m.Start-window.Start>=T(200) && m.Start-window.Start<=T(2000) && m.Settled<window.End;
    internal string Caption=>Status switch
    {
        MatchStatus.NoReference=>"稳定参考不足",
        MatchStatus.Control=>"自然观看，未指定动作",
        MatchStatus.Unconfirmed=>"本人未确认，不配对",
        MatchStatus.Interrupted when Overlap.Count(x=>x.Kind is not (Shape.Initial or Shape.Cut))>=2=>"多处变化，未完整恢复",
        MatchStatus.Interrupted=>"中断或没有完整恢复",
        MatchStatus.Crossing=>"变化跨过提示边界",
        MatchStatus.Missing=>"没找到双信号变化",
        MatchStatus.Multiple=>"多段变化，保留歧义",
        MatchStatus.Complex=>"回落后再收窄，保留歧义",
        MatchStatus.Brief=>"变化过短，保留歧义",
        MatchStatus.Outside=>"起点超出配对时限",
        MatchStatus.Candidate=>"单段候选，仍需复核",
        _=>throw new InvalidDataException()
    };

    // Aggregates for the local session only. A lamp report is never a marker.
    internal static IEnumerable<string> Summary(CurveRun run)
    {
        var controls=run.Blocks.Where(b=>b.Window.Prompt==Side.None).ToArray();
        var ready=controls.Where(b=>b.Reviewed.Scan.Rest!=null).ToArray();
        yield return $"P3n {run.Answer} blocks={run.Blocks.Length} old={run.Result.Candidates} "+
            $"new={run.Blocks.Count(b=>b.Reviewed.Status==MatchStatus.Candidate)} "+
            $"controlReady={ready.Length}/{controls.Length} "+
            $"controlMs={ready.Sum(b=>Ms(b.Window.End-b.Window.Start)):F0} isolatedTiming={ready.Count(b=>b.Reviewed.IsolatedInTime(b.Window))} "+
            $"controlStarts={ready.Sum(b=>b.Reviewed.Overlap.Count(x=>x.Start>=b.Window.Start && x.Kind is not (Shape.Initial or Shape.Cut)))}";
        foreach(var b in run.Blocks)
        {
            var result=b.Reviewed;
            string Point(long t)=>t==long.MaxValue?"?":b.Relative(t).ToString("F0");
            string Describe(Movement m)=>$"{m.Kind}[{Point(m.Start)}..{Point(m.Settled)}]";
            string gate(OpeningEye e)=>$"{e.Rise:F1}/{e.Drop:F1}";
            string basis=result.Scan.Rest is {} r?$"n={r.Count} delta={gate(r.Left)}|{gate(r.Right)}":"none";
            var changes=string.Join(" ",result.Overlap.Select(Describe));
            var support=string.Join(" ",result.Scan.Evidence.Where(e=>e.Last>=b.Window.Start && e.First<b.Window.End)
                .Select(e=>$"[{Point(e.First)}..{Point(e.Last)}]"));
            string hits=string.Join(" ",b.InWindow(2).Select(i=>{
                var tick=b.Ticks[i];
                int index=Array.FindIndex(result.Overlap,x=>x.Contains(tick.At));
                return $"{Point(tick.At)}->{(index<0?"out":(index+1).ToString())}";
            }));
            yield return $"#{b.Slot+1} task={b.Window.Prompt} old={b.Window.State} oldBlocked={b.Unreachable} "+
                $"stable={basis} result={result.Status} {changes} joint={support} V5capture->span={hits}";
        }
    }
}
