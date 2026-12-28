using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.PreparationTests;
using Result=Rightpad.Face.Natural.BlinkReference.Result;

namespace Rightpad.Face.Natural;

internal static class BlinkReferenceTests
{
    private static Sequence Begin()=>new(strict:0,historicalFixture:false);
    private static void Check(bool condition,string test)
    {
        if(!condition) throw new InvalidDataException("blink reference "+test);
    }

    // Scores and lid measurements intentionally vary independently. Never
    // derive the missing centre from neighbouring points or simulate a face.
    private static void Fast(Sequence s,int at,int step=17,int missing=4,bool widen=false)
    {
        s.Feed(at);
        s.Feed(at+=step,widen ? 49 : 66,72,Fault.None,43,49);
        s.Feed(at+=step,widen ? 66 : 84,91,Fault.None,61,70);
        for(int i=0;i<missing;i++) s.Feed(at+=step,94,99,Fault.BothLost,73,81);
        s.Feed(at+=step,55,61,Fault.None,42,48);
        s.Feed(at+=step);
        s.Feed(at+step);
    }

    private static void Guide()
    {
        var s=Begin();
        for(int i=0;i<3;i++) Fast(s,200+i*500,17,9);
        var b=s.Joint.Blink!;
        Check(!b.Ready && s.Next() && b.Ready && b.Records.Count==3 &&
            b.Records.All(x=>x.Reason==Result.Accepted && x.Bands==3 && x.Missing==9) &&
            b.Geometry.Cycles(0)==3 && b.Geometry.Cycles(1)==3 &&
            b.Early.Support(0)==3 && b.Early.Support(1)==3,"same-frame dual reference");
        Check(s.Joint.Added(0)==0 && s.Joint.Added(1)==0,"old learner not substituted");
        Fast(s,200);
        s.Votes("watch",0,false);
        Console.WriteLine("BLINK_FIXTURE fast bilateral score, missing centre, full return");
        b.Report();

        string[] keys=["left1","right1","left2","right2"];
        foreach(string key in keys)
        {
            Check(s.Next(),"pause"); s.Rest(2990);
            Check(s.Next(),"action");
            if(key=="left1") for(int ms=10;ms<=110;ms+=20) s.Feed(ms,92,48);
            if(key=="right1") s.Right(10);
            if(key=="left2")
            {
                s.Feed(10,48,92); s.Feed(45,48,92); s.Feed(79,48,92);
                s.Feed(90,95,98); s.Right(110);
            }
            if(key=="right2")
            {
                s.Feed(10,48,92); s.Feed(45,48,92); s.Feed(65,48,92,Fault.Loss); s.Right(85);
            }
            s.Votes(key,key.EndsWith('1') ? 1 : 0,true);
        }
        Check(s.Next() && b.Records.Count==3 && b.Geometry.Cycles(1)==3,"watch and LRLR frozen");
        bool blocked=false;
        try { b.Observe(default,default,null); } catch(InvalidOperationException) { blocked=true; }
        Check(blocked,"learning after freeze");

        // Existing geometric learners see three complete cycles. Deliberately
        // inconsistent blink scores must still stop this guide before watch.
        var conflict=Begin();
        for(int i=0;i<3;i++)
        {
            int t=200+i*140;
            conflict.Feed(t); conflict.Feed(t+20,65,70,Fault.None,68,12);
            conflict.Feed(t+40,85,91,Fault.None,73,17);
            conflict.Feed(t+60); conflict.Feed(t+80);
        }
        Check(!conflict.Next() && !conflict.Next() && conflict.Joint.Blink!.Count(Result.Asymmetric)==3,
            "no fallback to valid legacy reference");
        conflict.Joint.Blink!.Report();
        Console.WriteLine("PASS blink: complete guide, independent watch, LRLR, 69ms bilateral, interruption, freeze, stop without fallback");
    }

    private static void Rejections()
    {
        foreach(var (fault,expected) in new[]{
            (Fault.Age,Result.Age),(Fault.Face,Result.Face),(Fault.Blink,Result.Blink),
            (Fault.Squint,Result.Squint),(Fault.Axis,Result.Axis),(Fault.Absent,Result.InvalidSite),
            (Fault.Over,Result.InvalidSite),(Fault.Conflict,Result.Conflict)})
        {
            var s=Begin();
            s.Feed(200); s.Feed(220,62,70); s.Feed(240,86,91);
            s.Feed(260,90,96,fault); s.Feed(280); s.Feed(300);
            var b=s.Joint.Blink!;
            Check(b.Records.Single().Reason==expected && b.Geometry.Cycles(0)==0 && b.Early.Support(1)==0,
                "reject "+fault);
        }

        var a=Begin();
        a.Feed(200,66,70); a.Feed(220); a.Feed(240);
        a.Feed(260,66,70); a.Feed(280); a.Feed(300);
        a.Feed(320,66,70); a.Feed(340,0,0,Fault.None,75,80); a.Feed(360); a.Feed(380);
        a.Feed(400,66,70); a.Feed(420,88,90); a.Feed(440,41,43);
        a.Feed(460,77,80); a.Feed(480); a.Feed(500);
        a.Feed(520,66,70); a.Feed(540,89,90); a.Feed(560); a.Feed(580,76,80);
        a.Feed(600); a.Feed(620);
        a.Feed(640,72,78,Fault.BothLost); a.Feed(660,78,80,Fault.BothLost);
        a.Feed(680); a.Feed(700);
        a.Feed(720,72,78,Fault.Loss); a.Feed(740,78,80,Fault.Loss);
        a.Feed(760,71,76,Fault.None,49,54); a.Feed(780); a.Feed(800);
        a.Feed(820,70,78); a.Feed(840,80,84); a.Feed(860);
        var log=a.Joint.Blink!;
        Check(!a.Next() && log.Records.Select(x=>x.Reason).SequenceEqual(new[]{Result.NoRest,Result.Weak,
            Result.ScoreConflict,Result.Repeated,Result.Unconfirmed,Result.NoGeometry,Result.NoRise,Result.Unconfirmed}),
            "rebound, merged events, weak, missing, incomplete return");
        log.Report();
        var cut=Begin();
        cut.Feed(200); cut.Feed(220,66,70); cut.Feed(240,85,90);
        Check(!cut.Next() && cut.Joint.Blink!.Count(Result.Cut)==1,"cut while closing");

        var wink=Begin();
        wink.Feed(200); wink.Feed(220,84,12,Fault.None,65,68);
        wink.Feed(240,92,14,Fault.None,73,77); wink.Feed(260); wink.Feed(280);
        Check(wink.Joint.Blink!.Records.Single().Reason==Result.Asymmetric,"unilateral geometry with bilateral scores");
        var open=Begin();
        open.Feed(200); open.Feed(220,64,70); open.Feed(240,85,90);
        open.Feed(260,0,0,Fault.BothLost); open.Feed(280); open.Feed(300);
        Check(open.Joint.Blink!.Records.Single().Reason==Result.ScoreConflict,"negative sites with open scores");
        var noBase=new Sequence(0,44,historicalFixture:false);
        Fast(noBase,200);
        Check(!noBase.Next() && !noBase.Joint.ReferenceReady,"baseline required");

        foreach(int step in new[]{50,51})
        {
            var s=Begin();
            s.Feed(200); s.Feed(220,66,70); s.Feed(240,86,90); s.Feed(240+step); s.Feed(260+step);
            Check(s.Joint.Blink!.Records.Single().Reason==(step==50 ? Result.Accepted : Result.Gap),"50/51ms step");
        }
        foreach(int duration in new[]{500,501})
        {
            var s=Begin();
            s.Feed(200); s.Feed(220,66,70);
            for(int ms=240;ms<=700;ms+=20) s.Feed(ms,84,90,Fault.Loss);
            s.Feed(220+duration); s.Feed(240+duration);
            Check(s.Joint.Blink!.Records.Single().Reason==(duration==500 ? Result.Accepted : Result.Long),"500/501ms duration");
        }
        Console.WriteLine("PASS blink: age, face, score, squint, axis, invalid site, conflict, clock, repeated, weak, prolonged, cut and score-only rejection");
    }

    private static void Bands()
    {
        foreach(int late in new[]{0,1,2})
        {
            var s=Begin();
            s.Feed(200); s.Feed(220,66,70); s.Feed(240,80,85,Fault.BothLost);
            for(int i=0;i<late;i++) s.Feed(260+20*i,85,90,Fault.None,55,62);
            s.Feed(260+20*late); s.Feed(280+20*late);
            var b=s.Joint.Blink!;
            Check(b.Geometry.Cycles(0)==1 && b.Geometry.Cycles(1)==(late==2 ? 1 : 0),"late band "+late);
        }
        var partial=Begin();
        partial.Feed(200); partial.Feed(220,66,70); partial.Feed(240,85,90,Fault.Pair);
        partial.Feed(260,85,90,Fault.Pair); partial.Feed(280); partial.Feed(300);
        Check(partial.Joint.Blink!.Records.Single() is {Bands:1,Partial:2},"two-site data never invents high support");

        var one=Begin();
        for(int i=0;i<3;i++)
        {
            int t=200+i*180;
            one.Feed(t); one.Feed(t+20,66,70); one.Feed(t+40,86,90,Fault.BothLost);
            one.Feed(t+60); one.Feed(t+80);
        }
        Check(!one.Next() && one.Joint.Blink!.Geometry.Cycles(0)==3 && one.Joint.Blink.Geometry.Cycles(1)==0,
            "one band still insufficient");
        foreach(bool wide in new[]{false,true})
        {
            var s=Begin();
            for(int i=0;i<3;i++) Fast(s,200+i*250,widen:wide);
            Check(s.Next(),"watch");
            s.Feed(200);
            for(int i=220;i<=320;i+=20) s.Feed(i,66,91);
            s.Votes("watch",wide ? 0 : 1,false);
        }
        var identical=Begin();
        for(int i=0;i<3;i++) Fast(identical,200+i*250,missing:0);
        Check(!identical.Next() && !identical.Joint.ReferenceReady,"single strong sample");
        var intact=Begin();
        for(int i=0;i<3;i++)
        {
            int t=200+i*150;
            intact.Feed(t); intact.Feed(t+20,66,70); intact.Feed(t+40,84,90);
            intact.Feed(t+60,49,55); intact.Feed(t+80); intact.Feed(t+100);
        }
        Check(intact.Next() && intact.Joint.Blink!.Geometry.Cycles(0)==3 &&
            intact.Joint.Blink.Early.Support(1)==3,"no duplicate with strict reference");
        Console.WriteLine("PASS blink: measured bands only, recovery support, partial excluded, single-band stop, learned asymmetry changes all four results");
    }

    private static void Sweep()
    {
        int accepted=0;
        foreach(int step in new[]{8,16,17,20,33})
        foreach(int loss in new[]{1,2,4,8,10})
        {
            var s=Begin();
            Fast(s,200,step,loss);
            Check(s.Joint.Blink!.Records.Single() is {Reason:Result.Accepted,Bands:3},"cadence "+step+"/"+loss);
            accepted++;
        }
        var seq=Begin();
        seq.Feed(200);
        for(int i=0;i<70;i++)
        {
            int t=220+i*80;
            seq.Feed(t,73,80); seq.Feed(t+20,74,80); seq.Feed(t+40); seq.Feed(t+60);
        }
        var b=seq.Joint.Blink!;
        Check(seq.Next() && b.Records.Count==64 && b.Count(Result.Accepted)==70 &&
            b.Geometry.Cycles(0)==70 && b.Geometry.Cycles(1)==70,"summary cap and single count per band");
        Console.WriteLine($"PASS blink: {accepted} cadence/loss combinations, 70 separate cycles, 64 summaries, totals retained");
    }

    internal static void Run()
    {
        Guide();
        Rejections();
        Bands();
        Sweep();
    }
}
