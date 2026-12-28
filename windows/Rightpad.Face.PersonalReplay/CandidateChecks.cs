using static Rightpad.Face.Natural.Clock;
using static Rightpad.Face.Natural.CandidateReview;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

internal static class CandidateChecks
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("Candidate comparison "+reason);
    }

    internal static EyeCurves Block(Func<int,(double Left,double Right)> pair,int step=25,int age=38,
        int end=4900,int loss=-1,int mislabeled=0,bool noShape=false,bool noGaps=false)
    {
        var frames=new List<TrialFrame>();
        EyeData Eye(double depth)=>Fixtures.Eye(12+18*depth,21-3*depth,3*depth,mask:noShape?0:7);
        Supplement Extra(double depth)=>noGaps?default:new(10+12*depth,100,9-3*depth,10-3*depth,8-3*depth);
        for(int ms=step;ms<=end;ms+=step)
        {
            var (l,r)=pair(ms);
            var a=Eye(l);
            if(ms==loss) a=a with {BandPct=null};
            var t=T(ms);
            var f=new Sample(frames.Count+1,t,t+T(Math.Max(4,age-step)),t+T(age),a,Eye(r));
            Samples.ValidateFrame(f,frames.LastOrDefault()?.Frame);
            frames.Add(new(f,Extra(l),Extra(r),BreakReason.None));
        }
        var w=new Pair(T(3300+mislabeled),T(5500),mislabeled==0?Side.Right:Side.Left,PairState.Missing,0,null,null);
        return new(2,w,frames.ToArray(),Replay.Run(frames.Select(f=>f.Frame)),
            mislabeled==0?Review.Followed:Review.Uncertain,0);
    }

    private static readonly Candidate[] Methods=[Candidate.Duration,Candidate.Envelope,Candidate.Shape,
        Candidate.Aperture,Candidate.Agreement];
    internal static void Run(PersonalTrial[] trials)
    {
        static (double,double) Wink(int ms)=>ms is >=3500 and <3800?(1.25,2):(0,0);
        static ScanResult Scan(EyeCurves b)=>CandidateScan.Run(b);
        var sample=Block(Wink);
        var scan=Scan(sample);
        var mirror=Scan(Block(ms=>{var (l,r)=Wink(ms);return (r,l);}));
        var changed=Scan(Block(Wink,mislabeled:280));
        var delayed=Scan(Block(ms=>ms is >=3650 and <3800?(2,2):Wink(ms)));
        var prefix=Scan(Block(Wink,end:3600));
        foreach(var m in Methods)
        {
            var s=scan[m];
            Need(s.Reports.SequenceEqual(changed[m].Reports) && s.Observed.SequenceEqual(changed[m].Observed) &&
                s.Available.SequenceEqual(changed[m].Available),"hidden prompt and answer "+m);
            Need(s.Reports.Select(p=>p with {Side=Side.Left}).SequenceEqual(mirror[m].Reports),"mirror "+m);
            Need(s.Reports.SequenceEqual(prefix[m].Reports) && prefix[m].Reports.SequenceEqual(delayed[m].Reports),
                "future cannot change prefix "+m);
            Need(s.Reports.Length==(m==Candidate.Duration?0:1) && s.Reports.All(p=>p.Side==Side.Right &&
                p.Origin==T(3500) && sample.Ticks[p.Index].At==T(3600)),"natural follow "+m);
        }
        Need(scan[Candidate.Agreement].Reports.Length==1 && delayed[Candidate.Agreement].Reports.Length==1,
            "late equal closure remains an observable false positive");
        foreach(double other in new[]{0,1.1})
        {
            var reopening=Scan(Block(ms=>ms switch
            {
                >=3500 and <3625=>(2,2),
                >=3625 and <3775=>(2,other),
                >=3775 and <3875=>(2,2),
                _=>(0,0)
            }));
            Need(Methods.All(m=>reopening[m].Reports.Length==0),"reopening and narrowing again");
        }
        var interrupted=Scan(Block(Wink,loss:3575));
        Need(Methods.All(m=>interrupted[m].Reports.Length==0) && interrupted.Broken==1,"loss cannot join runs");
        var shortBlink=Scan(Block(ms=>ms is >=3500 and <3575?(0,2):(0,0)));
        Need(shortBlink.FellBeforeHold==1 && Methods.All(m=>shortBlink[m].Reports.Length==0),"brief narrowing");
        var repeated=Scan(Block(ms=>ms is >=4050 and <4275?(2,0):Wink(ms)));
        Need(repeated[Candidate.Agreement].Reports is [{Side:Side.Right},{Side:Side.Left}],"rearm");
        var missing=Scan(Block(Wink,noShape:true,noGaps:true));
        Need(missing[Candidate.Envelope].Reports.Length==1 &&
            missing[Candidate.Agreement].Reports.Length==0 && !missing[Candidate.Agreement].Observed.Any(x=>x),
            "missing channels cannot agree");
        var shift=Block(ms=>ms>=3500?(0,-.5):(0,0));
        Need(CandidateScan.Aperture(shift,shift.Ticks.Length-1)==0,"widening companion");
        var support=new CandidateScan.Support();
        Need(support.Vote(2,T(0),1)==0 && support.Vote(2,T(20),5)==0 &&
             support.Vote(2,T(40),4)==0 && support.Vote(2,T(65),4)==1,"no spliced regions");
        Need(CandidateScan.Agree(1,-1,1)==0 && CandidateScan.Agree(-1,-1,0)==-1,"conflict");
        var late=Scan(Block(ms=>ms is >=3500 and <3600?(2,0):Wink(ms)));
        Need(late[Candidate.Agreement].Reports.Length==0,"direction reversal");
        foreach(int step in new[]{16,20,25,33,40,50})
        {
            var b=Block(Wink,step);
            var p=Scan(b)[Candidate.Agreement].Reports.Single();
            Need(b.Ticks[p.Index].At-p.Origin>=T(90) && b.Ticks[p.Index].At-p.Origin<T(90+step),
                "time instead of sample count");
        }
        Console.WriteLine("PASS P3q comparative prefix, failed late catch-up, common reopening, recovery, masks, gaps, mirror");

        var row=new Row(new(1,Side.Right,sample),scan);
        CandidateReview.View Span(long from,long to)=>new(row,Candidate.Agreement,from,to);
        Need(Span(T(3300),T(3638)).InFlight==1 && Span(T(3300),T(3638)).Kind==Outcome.Silent &&
            Span(T(3300),T(3638)+1).Early && Span(T(3300),T(3638)-1).Kind==Outcome.Silent,
            "half-open delivery deadline");
        Need(Span(T(3550),T(3900)).StartsBefore && !Span(T(3550),T(3900)).Sole &&
            Span(T(3610),T(3900)).Carry==1,"no reset at cue");
        var brief=Span(T(3500),T(3680));
        Need(brief.Time(false,false)==T(175) && brief.Time(false,true)==T(125) && brief.Early,
            "180ms prefix, observation and delivery kept distinct");
        Pulse l=new(Side.Left,1,2,null),r=new(Side.Right,3,4,null);
        Need(Classify([l,r],Side.Right)==Outcome.Mixed && Classify([l,l],Side.Right)==Outcome.RepeatOther &&
            Classify([r,r],Side.Right)==Outcome.RepeatSame && Classify([l],Side.Right)==Outcome.SingleOther,
            "no cherry picking");
        var same=brief with {Source=row with {Block=row.Block with {Group=Side.None}}};
        Need(!Matched(brief,same) && Matched(brief with {To=T(4200)},same with {To=T(4200)}) &&
            !Matched(brief with {To=T(4200)},same with {To=T(4200),Source=same.Source with {
                Block=same.Block with {Session=0}}}),"matched delivered coverage");
        var report=Describe(trials);
        Need(report.Length==12 && report[0].Contains("uncertain=4 skipped=1 damaged=1") &&
            report[^1].Contains("fullControl=") && !report.Any(x=>x.Contains("2026")),"aggregate only");
        Console.WriteLine("PASS candidate outcomes, matching, late crossing, deadlines, coverage and no recovery of wrong-first");
    }
}
