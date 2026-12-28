using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;
using Block=Rightpad.Face.Natural.WholeStudy.Block;

namespace Rightpad.Face.Natural;

// The detector sees neither the instruction clock nor any expected side.
// Only this second pass selects the evaluation windows. Never choose a
// matching peak out of a burst. Keep wrong-first, extra and missing reports.
internal static class CandidateReview
{
    internal sealed record Row(Block Block,ScanResult Scan);
    internal enum Outcome { Silent, SingleSame, SingleOther, RepeatSame, RepeatOther, Mixed }
    internal readonly record struct Pulse(Side Side,long At,long Delivered,long? Origin);

    internal sealed record View(Row Source,Candidate Id,long From,long To)
    {
        internal Block Block=>Source.Block;
        private Tick[] Ticks=>Block.Data.Ticks;
        private CandidateStream Data=>Source.Scan[Id];
        internal long Width=>To-From;
        internal Pulse[] All=>Data.Reports.Select(p=>
            new Pulse(p.Side,Ticks[p.Index].At,Ticks[p.Index].Delivered,p.Origin)).ToArray();
        internal Pulse[] Inside=>All.Where(p=>p.At>=From && p.Delivered<To).ToArray();
        internal int Carry=>All.Count(p=>p.Delivered>=From && p.Delivered<To && p.At<From);
        internal int InFlight=>All.Count(p=>p.At>=From && p.At<To && p.Delivered>=To);
        internal Outcome Kind=>Classify(Inside,Block.Group);
        internal bool WrongFirst=>Inside is [var first,..] && first.Side!=Block.Group;
        internal bool StartsBefore=>Inside.Any(p=>p.Origin<From);
        internal bool Sole=>Kind==Outcome.SingleSame && !StartsBefore && Carry==0;
        internal bool Early=>Sole && Inside[0].Origin is {} at && Inside[0].Delivered-at<=T(180);

        // Physical observation time and decision opportunity at the deadline
        // are kept separate. No post-deadline imputation, even at the last sample.
        internal long Time(bool usable,bool requireDelivered)
        {
            bool[] flags=usable?Data.Available:Data.Observed;
            long total=0;
            for(int i=1;i<Ticks.Length;i++)
            {
                var a=Ticks[i-1];
                var b=Ticks[i];
                if(b.At>=To || requireDelivered && b.Delivered>=To) break;
                if(a.At>=From && b.Seq==a.Seq+1 && b.At-a.At<=T(65) && flags[i-1] && flags[i])
                    total+=b.At-a.At;
            }
            return total;
        }
    }

    internal static Outcome Classify(Pulse[] items,Side expected)
    {
        if(items.Length==0) return Outcome.Silent;
        int same=items.Count(p=>p.Side==expected);
        if(items.Length==1) return same==1?Outcome.SingleSame:Outcome.SingleOther;
        return same==0?Outcome.RepeatOther:same==items.Length?Outcome.RepeatSame:Outcome.Mixed;
    }

    private static string SideLine(View[] all,View[] controls,Side target)
    {
        var g=all.Where(x=>x.Block.Group==target).ToArray();
        string counts=string.Join("/",Enum.GetValues<Outcome>().Select(k=>g.Count(x=>x.Kind==k)));
        bool both=g.Where(x=>x.Sole).Select(x=>x.Block.Session).Distinct().Count()==2;
        var matched=g.Where(x=>x.Sole && controls.Any(y=>Matched(x,y))).ToArray();
        bool bothMatched=matched.Select(x=>x.Block.Session).Distinct().Count()==2;
        int By(int ms)=>g.Count(x=>x.Sole && x.Inside[0].Delivered-x.From<T(ms));
        return $"{target}={counts} wrongFirst={g.Count(x=>x.WrongFirst)} sole={g.Count(x=>x.Sole)} "+
            $"anySoleBoth={both} soleMatched={matched.Length} bothMatched={bothMatched} by800/1500={By(800)}/{By(1500)}";
    }

    private static string Exposure(View[] views)
    {
        long width=views.Sum(x=>x.Width);
        long seen=views.Sum(x=>x.Time(false,false));
        long arrived=views.Sum(x=>x.Time(false,true));
        long ready=views.Sum(x=>x.Time(true,true));
        if(ready>arrived || arrived>seen || seen>width) throw new InvalidDataException("Exposure accounting");
        return $"{Ms(width):F0}/{Ms(seen):F0}/{Ms(arrived):F0}/{Ms(ready):F0}";
    }

    // A weak, necessary screen only. Check BOTH collections independently.
    // Too little opportunity, an absent scheduled control, or no example
    // for a side makes the comparison incomplete rather than successful.
    internal static bool Matched(View x,View y)
    {
        if(x.Block.Session!=y.Block.Session || y.Block.Data.Slot<2 || y.Block.Group!=Side.None ||
            x.Width!=y.Width || x.Id!=y.Id) return false;
        var a=x.Time(false,true);
        var b=y.Time(false,true);
        return Math.Min(a,b)>=.70*x.Width && Math.Abs(a-b)<=.1*x.Width;
    }

    internal static string Describe(Candidate id,Row[] active,Row[] quiet)
    {
        View Standard(Row r)=>new(r,id,r.Block.Start,r.Block.Start+T(2500));
        var a=active.Select(Standard).ToArray();
        var q=quiet.Select(Standard).ToArray();
        var all=quiet.Select(r=>new View(r,id,r.Block.Gate,r.Block.End)).ToArray();
        var whole=active.Select(r=>new View(r,id,r.Block.Start,r.Block.End)).ToArray();
        var neutral=all.SelectMany(v=>v.Inside).ToArray();
        string Count(View[] g)=>$"{g.Count(x=>x.Inside.Length>0)}/{g.Length}";
        bool old=id<=Candidate.V5;
        string early=old?"-":a.Count(x=>x.Early).ToString();
        string natural=$"controlInitial={Count(q.Where(x=>x.Block.Data.Slot<2).ToArray())} "+
            $"controlScheduled={Count(q.Where(x=>x.Block.Data.Slot>=2).ToArray())} fullControl={Count(all)} "+
            $"reportsLR={neutral.Count(x=>x.Side==Side.Left)}/{neutral.Count(x=>x.Side==Side.Right)} "+
            $"controlLate={all.Sum(x=>x.InFlight)}";
        return $"{id} {SideLine(a,q,Side.Left)} {SideLine(a,q,Side.Right)} earlySole={early} "+
            $"matched={a.Count(x=>q.Any(y=>Matched(x,y)))}/{a.Length} carry/originBefore/inflight="+
            $"{a.Sum(x=>x.Carry)}/{a.Count(x=>x.StartsBefore)}/{a.Sum(x=>x.InFlight)} "+
            $"fullSole={whole.Count(x=>x.Sole)} lostLater={a.Zip(whole).Count(v=>v.First.Sole && !v.Second.Sole)} "+
            $"activeMs={Exposure(a)} {natural} naturalMs={Exposure(all)}";
    }

    internal static string[] Describe(PersonalTrial[] trials)
    {
        var p=WholeStudy.Population.Collect(trials);
        static Row Run(Block b)=>new(b,CandidateScan.Run(b.Data));
        var a=p.Active.Select(Run).ToArray();
        var q=p.Quiet.Select(Run).ToArray();
        if(a.Concat(q).Any(x=>x.Block.End-x.Block.Start<T(2500))) throw new InvalidDataException("Short cue");
        string Stages(Row[] group)
        {
            int changes=group.Sum(x=>x.Scan.Changes),held=group.Sum(x=>x.Scan.Held);
            return $"blocks={group.Length} noRest={group.Count(x=>!x.Block.Ready)} changes={changes} "+
                $"held={held} returnBeforeHold={group.Sum(x=>x.Scan.FellBeforeHold)} "+
                $"interrupted={group.Sum(x=>x.Scan.Broken)} notRearmed={group.Sum(x=>x.Scan.Unarmed)}";
        }
        List<string> result=[
            $"pooled excluded uncertain={p.Unconfirmed} skipped={p.Skipped} damaged={p.Damaged}",
            "capturedAfterReference active "+Stages(a),"capturedAfterReference natural "+Stages(q),
            "outcomes silent/singleSame/singleOther/repeatSame/repeatOther/mixed; ms total/seen/delivered/available"
        ];
        result.AddRange(Enum.GetValues<Candidate>().Where(m=>m<=Candidate.Agreement).Select(m=>Describe(m,a,q)));
        return result.ToArray();
    }
}
