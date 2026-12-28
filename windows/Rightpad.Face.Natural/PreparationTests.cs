using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// No device or recorded user data. Exercise the same capture-time boundary
// as the RFJ1 observer, including replies arriving after a cue change.
internal static class PreparationTests
{
    private static void Check(bool ok,string why)
    {
        if(!ok) throw new InvalidDataException("preparation "+why);
    }

    internal enum Fault { None, Pair, OtherPair, Loss, BothLost, Conflict, Axis, Absent, Over, Age, Face, Blink, Squint, Closed }

    internal sealed class Sequence
    {
        internal readonly EyeStudy Guide;
        internal JointStudy Joint=>Guide.Joint!;
        private int step=-1,t=1000;
        private static long T(int ms)=>Stopwatch.Frequency*ms/1000;
        internal bool Next()
        {
            if(step>=0) t+=Guide.Cues[step].Seconds*1000;
            return Guide.Announce(++step,T(t));
        }
        internal void Feed(int ms,double l=0,double r=0,Fault fault=Fault.None,double? blinkL=null,double? blinkR=null)
        {
            double x=10-l/10,y=10-r/10;
            Gaps a=new(50,x,x,x);
            Gaps b=fault switch
            {
                Fault.Pair=>new(50,y,y,-1),
                Fault.OtherPair=>new(50,-1,y,y),
                Fault.Loss or Fault.BothLost=>new(50,-1,-1,-1),
                Fault.Conflict=>new(50,y,y+2,y),
                Fault.Axis=>default,
                Fault.Absent=>new(50,double.NaN,y,y),
                Fault.Over=>new(50,51,y,y),
                _=>new(50,y,y,y)
            };
            if(fault==Fault.BothLost) a=b;
            var reading=new Reading(T(t+ms),fault!=Fault.Face,[fault==Fault.Blink ? -1 : fault==Fault.Closed ? 60 : blinkL??l,blinkR??r,0,0,0]);
            var packet=new byte[23*8];
            foreach(int i in new[]{7,8,14,15})
                BitConverter.TryWriteBytes(packet.AsSpan(i*8),i==8 ? x : i==15 ? y : 50d);
            Guide.Record(reading,T(t+ms+(fault==Fault.Age ? 101 : 20)),packet,
                new JointReading(fault==Fault.Squint ? -1 : 36,25,a,b));
        }
        internal Sequence(int strict=3,int baseline=50,bool historicalFixture=true)
        {
            Guide=new(true,true,true,historicalFixture);
            Next();
            for(int i=0;i<baseline;i++) Feed(200+i*20);
            Next();
            for(int i=0;i<strict;i++)
            {
                int a=200+i*120;
                Feed(a); Feed(a+20,65,70);
                if(strict!=2 || i==0) Feed(a+40,86,91);
                Feed(a+60,40,44); Feed(a+80);
            }
        }
        internal void Rest(int end,int duration=100)
        {
            for(int i=end-duration;i<end;i+=20) Feed(i);
            Feed(end);
        }
        internal void Right(int from)
        {
            for(int i=0;i<=100;i+=20) Feed(from+i,48,92);
        }
        internal void Votes(string name,int expected,bool prior)
        {
            var trial=Joint.Comparison(name)!;
            Check(trial.Primed==prior && trial.Totals.All(x=>x==expected),name+" primed="+trial.Primed+
                " votes="+string.Join(',',trial.Totals));
        }
    }

    private static void Calibration()
    {
        var low=new Sequence(2);
        Check(!low.Next() && !low.Next() && !low.Joint.ReferenceReady,"2/1 must end before watch");
        var baseline=new Sequence(3,44);
        Check(!baseline.Next(),"short baseline");
        var noSquint=new Sequence(0);
        for(int i=0;i<3;i++)
        {
            int a=200+i*120;
            noSquint.Feed(a); noSquint.Feed(a+20,65,70);
            noSquint.Feed(a+40,85,90,Fault.Squint); noSquint.Feed(a+60);
        }
        Check(!noSquint.Next(),"independent early support");
        var s=new Sequence(2);
        s.Feed(500); s.Feed(520,65,70); s.Feed(540,85,90);
        s.Feed(560,90,97,Fault.Loss); s.Feed(580,45,49); s.Feed(600);
        Check(s.Joint.Added(0)==0,"single return insufficient");
        s.Feed(620); s.Feed(640);
        Check(s.Joint.Added(0)==1 && s.Joint.Added(1)==1,"first recovered cycle");
        s.Feed(660,84,89); s.Feed(680,87,93); s.Feed(700,91,96,Fault.Loss);
        s.Feed(720); s.Feed(740);
        Check(s.Next() && s.Joint.Added(0)==1 && s.Joint.Added(1)==2,"2/1 plus 1/2");
        s.Feed(200);
        for(int i=220;i<=340;i+=20) s.Feed(i,85,90);
        s.Feed(360);
        s.Votes("watch",0,false);
        Check(s.Joint.Added(0)==1 && s.Joint.Added(1)==2,"frozen watch");
        Console.WriteLine("PASS preparation: stop on 2/1, 44 baseline, missing squint, recover to 3/3, independent quiet watch");

        var paired=new Sequence(0);
        paired.Feed(200); paired.Feed(220,64,70);
        paired.Feed(240,81,90,Fault.Pair); paired.Feed(260,84,94,Fault.Pair);
        paired.Feed(280); paired.Feed(300);
        Check(paired.Joint.Added(0)==1 && paired.Joint.Added(1)==1,"stable pair");
        var one=new Sequence(0);
        one.Feed(200); one.Feed(220,64,70); one.Feed(240,81,90,Fault.Pair);
        one.Feed(260); one.Feed(280);
        Check(one.Joint.Added(1)==0,"one partial high cannot qualify");
        var changed=new Sequence(0);
        changed.Feed(200); changed.Feed(220,64,70); changed.Feed(240,81,90,Fault.Pair);
        changed.Feed(260,84,94,Fault.OtherPair); changed.Feed(280); changed.Feed(300);
        Check(changed.Joint.Added(0)==0 && changed.Joint.Added(1)==0,"unstable sites");
        foreach(var fault in new[]{Fault.Conflict,Fault.Absent,Fault.Axis,Fault.Over,Fault.Age,Fault.Face,Fault.Blink,Fault.Squint})
        {
            var a=new Sequence(0);
            a.Feed(200); a.Feed(220,64,70); a.Feed(240,81,90);
            a.Feed(260,89,96,Fault.Loss); a.Feed(280,84,93,fault);
            a.Feed(300); a.Feed(320);
            Check(a.Joint.Added(0)+a.Joint.Added(1)==0,"reject "+fault);
        }
        foreach(int span in new[]{150,151})
        {
            var a=new Sequence(0);
            a.Feed(200); a.Feed(220,64,70); a.Feed(240,66,72);
            for(int i=260;i<=380;i+=30) a.Feed(i,89,96,Fault.Loss);
            a.Feed(260+span); a.Feed(280+span);
            Check(a.Joint.Added(0)==(span==150 ? 1 : 0),"return 150/151");
        }
        var cut=new Sequence(0);
        cut.Feed(200); cut.Feed(220,64,70); cut.Feed(240,81,90);
        cut.Feed(260,89,96,Fault.Loss); cut.Feed(280);
        Check(!cut.Next() && cut.Joint.Added(0)==0,"unfinished cycle discarded");
        Console.WriteLine("PASS preparation: full prefix, repeatable pair, site changes, quality and timing rejects, cut at freeze");
    }

    private static void Limits()
    {
        foreach(int step in new[]{50,51})
        {
            var a=new Sequence(0);
            a.Feed(200); a.Feed(220,64,70); a.Feed(240,66,72);
            a.Feed(240+step,89,96,Fault.Loss);
            a.Feed(260+step,85,95); a.Feed(280+step); a.Feed(300+step);
            Check(a.Joint.Added(0)==(step==50 ? 1 : 0) && a.Joint.Added(1)==0,
                "reference gap 50/51 and no new band beyond loss");
        }
        foreach(int length in new[]{500,501})
        {
            var a=new Sequence(0);
            a.Feed(200);
            for(int i=220;i<=660;i+=20) a.Feed(i,74,80);
            a.Feed(680,87,95,Fault.Loss); a.Feed(700); a.Feed(220+length);
            int n=length==500 ? 1 : 0;
            Check(a.Joint.Added(0)==n && a.Joint.Added(1)==n,"500/501 and overlap counted once");
        }
        var b=new Sequence(0);
        b.Feed(200); b.Feed(220,60,70); b.Feed(240,85,90);
        b.Feed(260,89,96,Fault.Loss); b.Feed(280,fault:Fault.Closed); b.Feed(300); b.Feed(320);
        Check(b.Joint.Added(0)==0 && b.Joint.Added(1)==0,"blink contradicts recovery");

        // This asymmetry is outside the strict envelope. Supplementing it
        // must widen both learners' ranges, not merely increment the counts.
        foreach(bool recover in new[]{false,true})
        {
            var a=new Sequence();
            if(recover)
            {
                a.Feed(700); a.Feed(720,47,70); a.Feed(740,62,92);
                a.Feed(760,85,98,Fault.Loss); a.Feed(780); a.Feed(800);
            }
            Check(a.Next(),"watch available");
            a.Feed(200);
            for(int i=220;i<=320;i+=20) a.Feed(i,62,92);
            a.Votes("watch",recover ? 0 : 1,false);
            a.Feed(340); a.Right(360);
            a.Votes("watch",recover ? 1 : 2,false);
        }
        Console.WriteLine("PASS preparation: 50/51 step, 150/151 return, 500/501 duration, overlap, no post-loss learning, blink contradiction and wider ranges");
    }

    private static void Timing()
    {
        var s=new Sequence();
        Check(s.Next(),"strict readiness");
        s.Next(); s.Rest(2970);
        s.Next(); s.Feed(-10); s.Right(10);
        s.Votes("left1",1,true);
        s.Next(); s.Rest(2970);
        s.Next(); s.Feed(-10,65,90); s.Right(10);
        s.Votes("right1",0,false);
        s.Feed(130); s.Right(150);
        s.Votes("right1",1,false);
        s.Next(); s.Rest(2990);
        s.Next(); s.Feed(10,48,92); s.Feed(40,48,92); s.Feed(79,48,92);
        s.Feed(90,96,98); s.Right(110);
        s.Votes("left2",0,true);
        s.Next(); s.Rest(2990);
        s.Next(); s.Feed(10,48,92); s.Feed(30,48,92); s.Feed(50,48,92,Fault.Loss);
        s.Right(70);
        s.Votes("right2",0,true);
        s.Next();
        Check(s.Joint.Added(0)==0 && s.Joint.Added(1)==0,"no strict duplicate");
        Console.WriteLine("PASS preparation: prompt 10ms, delayed pre-cue reply, no old direction, rearm, 69ms bilateral, missing breaks all methods");

        foreach(var (duration,gap,expected) in new[]{(100,50,true),(100,51,false),(99,50,false)})
        {
            var a=new Sequence();
            a.Next(); a.Next(); a.Rest(3010-gap,duration); a.Next(); a.Right(10);
            a.Votes("left1",expected ? 1 : 0,expected);
        }
        foreach(var bad in new[]{Fault.Loss,Fault.Pair,Fault.Age,Fault.Face,Fault.Blink,Fault.Conflict,Fault.Closed})
        {
            var a=new Sequence();
            a.Next(); a.Next(); a.Rest(2970);
            a.Next(); a.Feed(-10,fault:bad); a.Right(10);
            a.Votes("left1",0,false);
        }
        Console.WriteLine("PASS preparation: rest 99/100ms, cue gap 50/51ms, pre-cue loss, partial, age, face, invalid blink and conflict");
    }

    internal static void Run()
    {
        Calibration();
        Limits();
        Timing();
    }
}
