using static Rightpad.Face.Natural.CandidateReview;
using static Rightpad.Face.Natural.Candidate;
using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;
using Block=Rightpad.Face.Natural.WholeStudy.Block;

namespace Rightpad.Face.Natural;

internal static class SideReview
{
    private sealed record ReplayRow(Row Row,SideScan Trace);
    private static ReplayRow Run(Block b)
    {
        var trace=new SideScan(b.Data);
        var scan=CandidateScan.Run(b.Data,trace);
        if(scan.Changes!=trace.Decisions.Count || b.End-b.Start<T(2500))
            throw new InvalidDataException("Inconsistent side replay");
        return new(new(b,scan),trace);
    }

    // Count episodes over the entire observed suffix. These flags can overlap
    // and can include evidence that arrived AFTER the first report.
    private static string History(string group,ReplayRow[] runs)
    {
        var e=runs.SelectMany(x=>x.Trace.Decisions).ToArray();
        var dropped=e.Where(x=>x.Sent(Split) && !x.Sent(Guarded)).ToArray();
        var withheld=e.Where(x=>x.Sent(Guarded) && !x.Sent(Confirmed)).ToArray();
        return $"{group} crossings={e.Length} clash/LR/RL={e.Count(x=>x.Conflict)}/"+
            $"{e.Count(x=>x.LeftThenRight)}/{e.Count(x=>x.RightThenLeft)} "+
            $"lateLead/reopening={e.Count(x=>x.Late)}/{e.Count(x=>x.Reopening)} "+
            $"splitWithoutGuard={dropped.Length} guardWithoutConfirm={withheld.Length} "+
            $"includingLossOfDirection={withheld.Count(x=>x.Lost)}";
    }

    // Diagnostics on the same event, independent of direction selection in
    // the combined rule. Never count a different contraction as a retention.
    private static string Branch(Row[] active,Row[] quiet,Side side,Candidate branch)
    {
        string Changes(Row[] rows,bool natural)
        {
            int total=0,kept=0,added=0,unavailable=0;
            foreach(var row in rows)
            {
                var block=row.Block;
                long from=natural?block.Gate:block.Start,to=natural?block.End:block.Start+T(2500);
                ObservationPulse[] Hits(Candidate id)=>row.Scan[id].Reports.Where(p=>
                    p.Side==side && block.Data.Ticks[p.Index].At>=from &&
                    block.Data.Ticks[p.Index].Delivered<to).ToArray();
                var old=Hits(Aperture);
                var current=Hits(branch);
                int paired=old.Count(x=>current.Any(y=>y.Origin==x.Origin));
                total+=old.Length;
                kept+=paired;
                added+=current.Length-paired;
                unavailable+=old.Count(x=>!row.Scan[branch].Observed[x.Index]);
            }
            return $"{total}/{kept}/{added}/{unavailable}";
        }
        return $"{branch} original/retained/added/unmeasuredAtOriginal same="+
            Changes(active.Where(x=>x.Block.Group==side).ToArray(),false)+" opposite="+
            Changes(active.Where(x=>x.Block.Group!=side).ToArray(),false)+" natural="+Changes(quiet,true);
    }

    internal static string[] Describe(PersonalTrial[] trials)
    {
        var p=WholeStudy.Population.Collect(trials);
        var active=p.Active.Select(Run).ToArray();
        var quiet=p.Quiet.Select(Run).ToArray();
        Row[] a=active.Select(x=>x.Row).ToArray(),q=quiet.Select(x=>x.Row).ToArray();
        List<string> lines=[
            $"pooled left={a.Count(x=>x.Block.Group==Side.Left)} right={a.Count(x=>x.Block.Group==Side.Right)} "+
            $"quiet={q.Length} uncertain={p.Unconfirmed} skipped={p.Skipped} damaged={p.Damaged}",
            "counts silent/singleSame/singleOther/repeatSame/repeatOther/mixed; ms total/seen/delivered/available",
            History("active",active),History("natural",quiet),
            Branch(a,q,Side.Left,LeftRelative),Branch(a,q,Side.Right,RightLead)
        ];
        foreach(var id in new[]{Agreement,Aperture,LeftRelative,RightLead,LeftSwap,Split,Guarded,Confirmed})
            lines.Add(CandidateReview.Describe(id,a,q));
        foreach(var (before,after) in new[]{(Aperture,LeftSwap),(LeftSwap,Split),(Split,Guarded),
            (Guarded,Confirmed),(Aperture,Confirmed)})
            lines.AddRange(SidePairs.Describe(a,q,before,after));
        return lines.ToArray();
    }
}
