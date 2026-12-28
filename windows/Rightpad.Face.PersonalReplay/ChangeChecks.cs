using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal static class ChangeChecks
{
    private static void Need(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException("P3n "+message);
    }
    private static Sample[] Make(Func<int,double> curve,int step=20)
    {
        var data=new List<Sample>();
        for(int ms=step;ms<6000;ms+=step)
        {
            double d=curve(ms);
            // A noisy opening with several substantial bilateral changes.
            if(ms<3000) d=(ms/400)%2;
            long at=T(ms);
            data.Add(new(data.Count+1,at,at+T(5),at+T(9),
                Fixtures.Eye(25+45*d,23-12*d),Fixtures.Eye(34+35*d,21-9*d)));
        }
        return data.ToArray();
    }
    private static readonly Pair Window=new(T(3300),T(6000),Side.Right,PairState.Missing,0,null,null);
    private static SegmentReview Check(Sample[] data,MatchStatus state)
    {
        var scan=ChangeScan.Measure(data,0);
        var result=SegmentReview.Join(scan,Window,Review.Followed);
        Need(result.Status==state,$"expected {state}, got {result.Status}");
        var swap=ChangeScan.Measure(data.Select(f=>f with { Left=f.Right,Right=f.Left }).ToArray(),0);
        Need(swap.Spans.SequenceEqual(scan.Spans) && swap.Evidence.SequenceEqual(scan.Evidence),"mirror invariance");
        return result;
    }

    internal static void Run()
    {
        static double Single(int ms)=>ms is >=3800 and <4200?1:0;
        var one=Make(Single);
        Need(Pairing.Join(PersonalTrial.Scan(one,0),Review.Followed,Window.Start,Window.End,Window.Prompt)
            .State==PairState.Missing,"legacy out-of-range fixture");
        var ok=Check(one,MatchStatus.Candidate);
        var span=ok.Overlap.Single();
        Need(ok.Scan.Evidence.Single()==new Narrowing(T(3800),T(4180)),"sustained run limits");
        Need(span.Start==T(3800) && span.Settled==T(4280) && ok.Scan.Rest is {} r &&
            r.Left.Score==25 && r.Right.Band==21 && r.Left.Reachable && r.Right.Reachable,"fixed reference and clock");
        foreach(int step in new[]{10,16,25,33,40})
        {
            var e=Check(Make(Single,step),MatchStatus.Candidate).Overlap.Single();
            Need(e.Start>=T(3800) && e.Start<T(3800+step),"different clocks");
        }
        foreach(int stop in new[]{3800,3840,4130,4260,4350})
        {
            var prefix=ChangeScan.Measure(one.Where(f=>f.At<=T(stop)).ToArray(),0);
            Need(prefix.Rest==ok.Scan.Rest && prefix.Spans.Last().Start==span.Start,"no future onset");
        }
        foreach(var (lag,status) in new[]{(T(200)-1,MatchStatus.Outside),(T(200),MatchStatus.Candidate),
            (T(2000),MatchStatus.Candidate),(T(2000)+1,MatchStatus.Outside)})
        {
            var m=span with {Start=Window.Start+lag,Settled=Window.Start+lag+T(400)};
            Need(SegmentReview.Join(ok.Scan with { Spans=[m] },Window,Review.Followed).Status==status,"inclusive timing");
        }

        Check(Make(_=>0),MatchStatus.Missing);
        Check(Make(ms=>ms==3800?1:0),MatchStatus.Brief);
        Check(Make(ms=>ms>=3800?1:0),MatchStatus.Interrupted);
        Check(Make(ms=>ms is >=3200 and <3700?1:0),MatchStatus.Crossing);
        Check(Make(ms=>ms is >=5400 and <5700?1:0),MatchStatus.Outside);
        Check(Make(ms=>ms is >=3800 and <4000 or >=4180 and <4490?1:0),MatchStatus.Multiple);
        Check(Make(ms=>ms is >=3800 and <4000 or >=4060 and <4490?1:0),MatchStatus.Complex);
        Check(Make(ms=>ms is >=3800 and <4000 or >=4200 and <4490?1:
            ms is >=4000 and <4200?.38:0),MatchStatus.Complex);
        Check(Make(ms=>ms==3920?0:Single(ms)),MatchStatus.Candidate);
        Check(Make(ms=>ms is >=3800 and <4200?.50:0),MatchStatus.Candidate);
        var gap=Check(one.Select(f=>f.At==T(3960)?f with {Left=f.Left with {BandPct=null}}:f).ToArray(),MatchStatus.Interrupted);
        Need(gap.Scan.Evidence.SequenceEqual([new Narrowing(T(3800),T(3940)),new Narrowing(T(3980),T(4180))]),
            "never merge across missing measures");
        Check(one.Where(f=>f.At<T(3900) || f.At>=T(3980)).ToArray(),MatchStatus.Interrupted);
        Check(one.Select(f=>f.At==T(4100)?f with {Received=f.At+T(100)}:f).ToArray(),MatchStatus.Interrupted);
        Check(one.Select(f=>f.At>=T(3000)?f with {Left=f.Left with {Score=25},Right=f.Right with {BandPct=21}}:f)
            .ToArray(),MatchStatus.Missing); // No crossing from opposite eyes.
        Check(one.Select(f=>f.At<T(3000)?f with {Right=Fixtures.Eye(81,8)}:f).ToArray(),MatchStatus.NoReference);
        Check(one.Select(f=>f.At<T(3000)?f with {Right=Fixtures.Eye(30,((f.Seq/30)%2==0?10:30))}:f)
            .ToArray(),MatchStatus.NoReference); // Stable islands but impossible band threshold.
        var pre=Check(one.Select(f=>f.At>=T(3000) && f.At<T(4200)?f with {Left=Fixtures.Eye(80,5)}:f)
            .ToArray(),MatchStatus.Interrupted);
        Need(pre.Scan.Evidence.Single().First==T(3000) && !pre.IsolatedInTime(Window),"unsettled evidence");
        var passive=Window with {Prompt=Side.None};
        Need(SegmentReview.Join(ok.Scan,passive,Review.Uncertain).IsolatedInTime(passive),"incidental isolated movement");
        Need(SegmentReview.Join(ok.Scan,Window,Review.Uncertain).Status==MatchStatus.Unconfirmed &&
            SegmentReview.Join(ok.Scan,Window with {Prompt=Side.None},Review.Followed).Status==MatchStatus.Control,
            "unconfirmed and control never candidates");
        Console.WriteLine("PASS P3n independent changes, stable opening, timing, prefix, mirror, reclosure, interruptions, no labels");
    }
}
