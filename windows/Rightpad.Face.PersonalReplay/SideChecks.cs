using static Rightpad.Face.Natural.Clock;
using static Rightpad.Face.Natural.Candidate;
using static Rightpad.Face.Natural.CandidateChecks;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

internal static class SideChecks
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("P3r integrated "+reason);
    }

    private static ScanResult Scan(EyeCurves block)=>CandidateScan.Run(block,new SideScan(block));
    private static bool Identical(CandidateStream a,CandidateStream b)=>a.Reports.SequenceEqual(b.Reports) &&
        a.Observed.SequenceEqual(b.Observed) && a.Available.SequenceEqual(b.Available);
    private static void Conflicts()
    {
        foreach(int sign in new[]{1,-1})
        {
            var s=new SideDecision(0);
            SideDecision.Votes Step(int ms,int dir)=>s.Step(T(ms),2,2,true,true,dir*10,dir);
            Step(0,sign);
            Step(25,-sign);
            Step(50,-sign);
            var last=Step(125,-sign);
            Need(last.Split==-sign && last.Guarded==0 && last.Confirmed==0 &&
                (sign>0?s.LeftThenRight:s.RightThenLeft),"no change of target");
        }
        var clash=new SideDecision(0);
        clash.Step(0,2,2,false,false,10,-1);
        clash.Step(T(25),2,2,false,false,10,null);
        clash.Step(T(50),2,2,false,false,10,0);
        var after=clash.Step(T(100),2,2,true,true,10,0);
        Need(clash.Conflict && after.Split==1 && after.Guarded==0,"missing value cannot resolve a conflict");
        var late=new SideDecision(0);
        late.Step(0,2,2,false,false,0,0);
        late.Step(T(91),2,2,true,true,10,0);
        Need(late.Step(T(116),2,2,true,true,10,0).Guarded==0 && late.Late,"late lead");
        var edge=new SideDecision(0);
        edge.Step(0,2,2,false,false,0,0);
        edge.Step(T(90),2,2,true,true,10,0);
        Need(edge.Step(T(115),2,2,true,true,10,0).Guarded==1 &&
            edge.Step(T(140)-1,2,2,true,true,10,0).Confirmed==0 &&
            edge.Step(T(140),2,2,true,true,10,0).Confirmed==1,"inclusive confirmation boundary");
    }

    internal static void Run(PersonalTrial[] trials)
    {
        LeftContrastChecks.Run();
        RightConfirmChecks.Run();
        SidePairChecks.Run();
        Conflicts();
        Candidate[] both=[LeftSwap,Split,Guarded,Confirmed];
        Candidate[] all=[LeftRelative,RightLead,..both];
        foreach(var eye in new[]{Side.Left,Side.Right})
        {
            (double,double) Pair(double self,double other)=>eye==Side.Left?(self,other):(other,self);
            (double,double) Wink(int ms)=>ms is >=3500 and <3800?Pair(2,1.25):default;
            var b=Block(Wink);
            var s=Scan(b);
            var old=CandidateScan.Run(b);
            var changed=Scan(Block(Wink,mislabeled:280));
            var cutoff=Scan(Block(Wink,end:3625));
            var disrupted=Scan(Block(Wink,loss:3575));
            var missing=Scan(Block(Wink,noGaps:true));
            var late=Scan(Block(ms=>ms is >=3650 and <3800?(2,2):Wink(ms)));
            int opening=Array.FindIndex(b.Ticks,t=>t.At==T(3000));
            Need(s[RightLead].Observed[opening] && !s[RightLead].Available[opening] &&
                s[Confirmed].Observed[opening] && !s[Confirmed].Available[opening],
                "measurement before rearm is not a decision opportunity");
            foreach(var m in Enum.GetValues<Candidate>().Where(x=>x<=Agreement))
                Need(Identical(s[m],old[m]),"old replay changed "+m);
            foreach(var m in all)
            {
                Need(Identical(s[m],changed[m]),"labels entered detector "+m);
                Need(s[m].Reports.SequenceEqual(cutoff[m].Reports) &&
                    s[m].Reports.SequenceEqual(late[m].Reports),"shared prefix "+m);
                Need(disrupted[m].Reports.Length==0 && missing[m].Reports.Length==0 &&
                    !missing[m].Observed.Any(x=>x),"interrupted or missing geometry "+m);
                bool applicable=m!=LeftRelative && m!=RightLead || (m==LeftRelative)==(eye==Side.Left);
                var hits=s[m].Reports;
                Need(hits.Length==(applicable?1:0) && hits.All(p=>p.Side==eye && p.Origin==T(3500) &&
                    b.Ticks[p.Index].At==T(m==Confirmed?3625:3600)),"parallel hold and short confirmation "+m);
            }
            // An abrupt catch-up at 125 ms must cancel the first proposal.
            // If it recovers, neither a later peak nor the other side can replace it.
            var cancelled=Scan(Block(ms=>ms==3625?(2,2):Wink(ms)));
            Need(cancelled[Guarded].Reports.Single().Side==eye && cancelled[Confirmed].Reports.Length==0,
                "withdrawal during confirmation");
            Need(late[Confirmed].Reports.Single().Side==eye,"unresolvable catch-up after last evidence");
            foreach(int onset in new[]{50,125})
            {
                var reopening=Scan(Block(ms=>ms<3500 || ms>=3800?default:
                    ms<3500+onset?(2,2):Pair(2,1.4)));
                Need(reopening[Aperture].Reports.Single().Side==eye &&
                    (eye!=Side.Right || reopening[LeftSwap].Reports.Single().Side==eye &&
                        reopening[Split].Reports.Length==0) &&
                    reopening[Guarded].Reports.Length==0 && reopening[Confirmed].Reports.Length==0,
                    "70 percent reopening");
                // A brief lead vanishes when the other eye catches up.
                // The same sign appears again only as the other eye reopens.
                var flash=Scan(Block(ms=>ms<3500 || ms>=3800?default:ms==3500?Wink(ms):
                    ms<3500+onset?(2,2):Pair(2,1.4)));
                Need(flash[Aperture].Reports.Single().Side==eye &&
                    flash[Guarded].Reports.Length==0 && flash[Confirmed].Reports.Length==0,
                    "early flash cannot validate later reopening");
            }
            var fresh=Scan(Block(ms=>ms is >=4050 and <4300?Pair(1.25,2):Wink(ms)));
            Need(fresh[Confirmed].Reports is [var first,var next] &&
                first.Side==eye && next.Side!=eye,"rearm after rest");
            foreach(int step in new[]{16,20,25,33,40,50})
            {
                var data=Block(Wink,step);
                var scan=Scan(data);
                var a=scan[Guarded].Reports.Single();
                var c=scan[Confirmed].Reports.Single();
                long wait=data.Ticks[c.Index].At-data.Ticks[a.Index].At;
                Need(a.Side==eye && c.Side==eye && wait>=T(25) && wait<T(25+step) &&
                    c.Origin==a.Origin,"cadence");
            }
        }
        var summary=SideReview.Describe(trials);
        Need(summary.Length==29 && summary[0].Contains("uncertain=4 skipped=1 damaged=1") &&
            summary.Count(x=>x.StartsWith("paired "))==15 && !summary.Any(x=>x.Contains("2026")) &&
            summary.Single(x=>x.StartsWith("Confirmed ")).Contains("fullControl="),"aggregate only");
        Console.WriteLine("PASS P3r integrated branches, frozen P3q, conflict, withdrawal, flash, late catch-up, deadline and rearm");
    }
}
