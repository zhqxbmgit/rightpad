using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal static class TailLampTests
{
    internal static void Check()
    {
        Check(false);
        Check(true);
        CheckDirection();
        Console.WriteLine("PASS lamps v4 sustained direction, final check, partial reopening, late lead, gap, original timer");
        Check(true,true);
        CheckHybrid();
        CheckTrio();
    }

    private static void CheckTrio()
    {
        static void Expect(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0)
        {
            if(!ok) throw new InvalidDataException("trio case "+line);
        }
        var old=new SimpleComparison(ScoreStudy.Left);
        var v5=new TailLamps(true,true);
        var trio=new TailTrio();
        long ms=1000,seq=0;
        long T(long value)=>value*Stopwatch.Frequency/1000;
        TailTrio.State Read(int delay=0)=>trio.Read(T(ms+10+delay));
        void Feed(double l=10,double r=10,double? a=20,double? b=20,int step=20,int skip=0,int age=10)
        {
            ms+=step;
            long at=T(ms),now=T(ms+age);
            v5.Add(at,l,r,a,b,now);
            var other=v5.Read(now);
            seq+=1+skip;
            trio.Add(seq,new(at,true,[l,r]),now,other);
            if(ms==4020) old.Reset(T(4000));
            old.Observe(new(at,true,[l/100,r/100]),now,step>50 || skip!=0);
            var state=trio.Read(now);
            if(!state.Started) { Expect(state.Rows.All(x=>x==default)); return; }
            var expected=old.Snapshot(now);
            Expect(state.Rows[0]==expected[0] && state.Rows[1]==expected[3] &&
                state.Rows[2].L==other.Left && state.Rows[2].R==other.Right);
        }
        void Rest(int count=13) { for(int i=0;i<count;i++) Feed(); }
        Rest(137);
        Feed(70,40,12,17); Feed(70,40,12,17);
        Rest(11);
        Expect(!Read().Started);
        Feed();
        Expect(Read().Ready && Read().Rows.All(x=>x==default));
        // L3 only. Reverse the identical scores and the original right must reject.
        Feed(44,38); Feed(44,38,step:12);
        Expect(Read().Rows[1] is {L:1,LitL:true} && Read().Rows[0]==default);
        Rest();
        Feed(38,44); Feed(38,44);
        Rest();
        for(int i=0;i<7;i++) Feed(82,82,9,9);
        Rest();
        Expect(Read().Rows.All(x=>x.R==0));
        // Both originals can report without bands. First 18 ms, never at 17.
        Feed(45,70,null,null); Feed(45,70,null,null,17);
        Expect(Read().Rows.All(x=>x.R==0));
        Feed(45,70,null,null,1);
        Expect(Read().Rows[0].R==1 && Read().Rows[1].R==1 && Read().Rows[2].R==0);
        Rest();
        for(int i=0;i<7;i++) Feed(34,32,12,17);
        Expect(Read().Rows[2] is {L:1,LitL:true} && Read().Rows[0].L==0);
        Rest();
        for(int i=0;i<6;i++) Feed(48,70,17,11);
        Expect(Read().Rows.All(x=>x.LitR) && Read(1199).Rows[2].LitR && !Read(1200).Rows[2].LitR);
        Rest();
        foreach(var (step,skip,age) in new[]{(51,0,10),(20,1,10),(20,0,101)})
        {
            Feed(70,45); Feed(70,45,step:step,skip:skip,age:age);
            Rest();
        }
        Feed(70,45); Feed(70,45,step:50,age:100);
        Rest();
        string report=trio.Report();
        Expect(report==trio.Report() && report.Contains("ROW A4 left=1 right=2") &&
            report.Contains("ROW L3 left=2 right=2") && report.Contains("ROW V5 left=1 right=1") &&
            report.Contains("allLeft=0 allRight=1 bothOldOnly=2 v5Only=1 other=1 split=0"));
        Console.WriteLine("PASS Tail trio original rows, shared frames, warmup, blink, follow, missing bands, edges, gaps, groups");
    }

    private static void Check(bool sustained,bool hybrid=false)
    {
        static void Require(bool ok,string step)
        {
            if(!ok) throw new InvalidDataException("lamp test "+step);
        }
        var lamps=new TailLamps(sustained,hybrid);
        long ms=1000;
        long Tick(long value)=>value*Stopwatch.Frequency/1000;
        TailLamps.State Read(int delay=0)=>lamps.Read(Tick(ms+delay));
        void Send(int count,double l,double r,double? a,double? b,int age=35,int step=20)
        {
            for(int i=0;i<count;i++)
            {
                ms+=step;
                lamps.Add(Tick(ms),l,r,a,b,Tick(ms+age));
            }
        }
        void Relax()=>Send(10,28,38,20,16);
        // Strongly unequal natural openings and an ordinary blink during setup.
        Send(80,28,38,20,16);
        Send(6,82,87,9,7);
        Send(60,28,38,20,16);
        Require(!Read().Ready,"early");
        Relax();
        Require(Read().Ready && Read().Lit==Side.None,"reference");
        // Equal relative narrowing, followed by an asymmetric reopening.
        Send(9,80,82,10,8);
        Send(10,40,76,18,7);
        Relax();
        Send(5,75,73,8,10);
        Relax();
        Send(12,80,80,19,16);
        Relax();
        Send(12,29,40,7,11);
        Relax();
        Require(Read().Left==0 && Read().Right==0,"blink, tail, short or one signal");
        Send(5,75,78,8,10);
        Require(Read().Lit==Side.None,"80ms");
        Send(1,75,78,8,10,step:10);
        Require(Read().Lit==Side.Left && Read().Left==1,"left at 90ms, other score higher");
        Send(20,82,83,9,7);
        Require(Read().Lit==Side.Left && Read().Left==1,"follow without repeat");
        Send(1,28,38,20,16);
        Require(Read().Lit==Side.None,"released");
        Relax();
        Send(9,65,84,14,5);
        Require(Read().Lit==Side.Right && Read().Right==1,"right");
        Require(Read(101).Lit==Side.None,"expired display");
        ms+=110;
        Send(10,65,84,14,5);
        Require(Read().Lit==Side.None && Read().Right==1,"gap");
        Relax();
        Send(4,75,78,8,10);
        Send(1,75,78,8,null);
        Send(10,75,78,8,10);
        Require(Read().Lit==Side.None && Read().Left==1,"missing while pending");
        Relax();
        Send(4,75,78,8,10);
        Send(10,65,84,14,5);
        Require(Read().Lit==Side.None && Read().Right==1,"reverse");
        Relax();
        Send(8,65,84,14,5);
        Require(Read().Right==2 && Read().Lit==Side.Right,"rearm");
        Send(1,65,84,14,5,101);
        Require(!Read().Fresh && Read().Lit==Side.None,"aged response");
        // Test the changes separately from the large, sustained signals above.
        // A smaller movement with a short lead. The companion eye catches up
        // before the timer expires. Both final scores favor the companion.
        Relax();
        Send(2,46,50,15.2,14.2,step:23);
        Send(2,66,72,11,8.8,step:23);
        Require(Read().Lit==Side.None,"lead cannot skip duration");
        Send(1,66,72,11,8.8,step:23);
        int expectedLeft=sustained ? 1 : 2;
        Require(Read().Lit==(sustained ? Side.None : Side.Left) && Read().Left==expectedLeft,"early lead gone at 92ms");
        // High resting score on one side despite the band reopening. Two
        // relaxed samples suffice. Both signals agree on a small right change.
        Send(2,32,60,19,15);
        Require(Read().Lit==Side.None,"natural release");
        Send(5,40,56,16,11.7,step:23);
        Require(Read().Lit==Side.Right && Read().Right==3,"right weak agreement after two samples");
        Relax();
        Send(1,70,70,9,12);
        Send(8,80,82,10,8);
        Relax();
        Send(4,65,69,13,10.4);
        Send(8,75,61,10,13);
        Relax();
        Send(3,46,50,15.2,14.2);
        Send(1,46,50,15.2,14.2,step:70);
        Send(8,46,50,15.2,14.2);
        Require(Read().Left==expectedLeft && Read().Right==3,"isolated lead, reopening, capture gap");
        if(!sustained) Console.WriteLine("PASS lamps v2 early lead, follow before confirmation, weak right, natural recovery, symmetric and short rejection");
        // Both bands remain narrower than the original reference even at
        // rest. Reopening only partway must allow either side to move again.
        lamps=new TailLamps(sustained,hybrid);
        Send(160,16,13,24,24);
        Send(10,80,82,10,10);
        Send(8,38,40,18.5,18.5);
        Require(Read().Left==0 && Read().Right==0,"symmetric partial recovery");
        Send(6,74,76,10.5,13.5);
        Require(Read().Lit==Side.Left && Read().Left==1,"left from partial recovery");
        Send(4,38,40,18.5,18.5);
        Require(Read().Lit==Side.None,"partial release");
        Send(6,70,78,14,9);
        Require(Read().Lit==Side.Right && Read().Right==1,"right from partial recovery");
        Send(8,16,13,24,24);
        // Both are already closing for 100ms when a side starts to lead.
        Send(6,60,60,17,17);
        Send(1,76,74,10,14);
        Require(Read().Lit==Side.None,"late single vote");
        Send(3,76,74,10,14);
        Require(Read().Lit==Side.Left && Read().Left==2,"late deepening");
        Send(8,16,13,24,24);
        Send(9,80,82,10,10);
        Send(8,80,79,10,13);
        Send(6,80,40,10,18);
        Require(Read().Lit==Side.None && Read().Left==2 && Read().Right==1,"late reopening alone");
        Send(8,16,13,24,24);
        // A later target cannot use time accumulated by the companion eye.
        Send(6,55,hybrid ? 25 : 39,18,18);
        Send(5,56,72,18,12);
        Require(Read().Lit==Side.None,"own timer at 80ms");
        Send(1,56,72,18,12,step:10);
        Require(Read().Lit==Side.Right && Read().Right==2,"own timer at 90ms");
        Require(lamps.Report().StartsWith(hybrid ? "LAMPS v=5 ready=True" : sustained ? "LAMPS v=4 ready=True" : "LAMPS v=3 ready=True",StringComparison.Ordinal),"version");
        if(!sustained) Console.WriteLine("PASS lamps v3 partial recovery, late deepening, reopening rejected, independent timing");
        lamps=new TailLamps(sustained,hybrid);
        Send(200,85,86,8,9);
        Require(!Read().Ready && Read().Lit==Side.None,"no reference");
        if(sustained && !hybrid) Console.WriteLine("PASS dual lamps, small eyes, follow, blink tail, duration, both signals, reversal, stale, missing, rearm");
    }

    private static void CheckHybrid()
    {
        // Controlled relative openings and signed travel, not personal frames.
        static TailMotion.Motion Move(double net)
        {
            var t=new TailMotion.Travel(net,0);
            var d=new TailMotion.Change(t,t,t);
            return new(d,d,10*net,null);
        }
        static TailMotion.Result Flow(double left,double right)=>new(100,Move(left),Move(right));
        var v4=new TailLamps(true);
        var v5=new TailLamps(true,true);
        long ms=1000;
        long Tick(long n)=>n*Stopwatch.Frequency/1000;
        void Send(int n,double a,double? b,TailMotion.Result? flow=null,double l=34,double r=32,int step=23)
        {
            for(int i=0;i<n;i++)
            {
                ms+=step;
                v4.Add(Tick(ms),l,r,a,b,Tick(ms+35));
                v5.Add(Tick(ms),l,r,a,b,Tick(ms+35),flow);
            }
        }
        void Rest(int count=6)=>Send(count,20,20,l:12,r:9);
        void CheckState(Side light,int left,int right,string name)
        {
            var state=v5.Read(Tick(ms));
            if(state.Lit!=light || state.Left!=left || state.Right!=right)
                throw new InvalidDataException("hybrid "+name+" "+v5.Report());
        }
        Rest(145);
        Send(7,15,14.2); // Insufficient difference without corroboration.
        Rest();
        Send(8,15,14.2,Flow(-2.5,6.5)); // The other eye is reopening.
        Rest();
        Send(4,12,11.4,Flow(2,2));
        Send(6,14,11.4,Flow(-2,3)); // Reopening magnifies a tiny initial difference.
        Rest();
        Send(8,15,14.2,Flow(6,2)); // Motion contradicts the band.
        Rest();
        Send(1,15,14.2,Flow(2,6));
        Send(8,15,14.2); // One outlier cannot initiate a light.
        Rest();
        Send(7,20,20,Flow(0,6),65,68); // No band change.
        Rest();
        Send(7,15,14.2,Flow(2,6),13,10); // No score change.
        Rest();
        Send(4,15,14.2,Flow(2,6));
        Send(6,10,10,Flow(3,8)); // A staggered blink catches up.
        Send(6,10,14,Flow(0,-4));
        Rest();
        Send(4,15,14.2,Flow(2,6));
        Send(1,15,null);
        Send(7,15,14.2);
        Rest();
        Send(4,15,14.2,Flow(2,6));
        Send(1,14.2,15,Flow(6,2));
        Rest();
        CheckState(Side.None,0,0,"ambiguous, blink, reversal, missing and reopening");
        Send(2,15,14.2,Flow(2,6));
        Send(2,15,14.2);
        CheckState(Side.None,0,0,"only 69ms");
        Send(1,15,14.2);
        CheckState(Side.Right,0,1,"weak right with following eye, plateau");
        Send(10,12,12);
        CheckState(Side.Right,0,1,"one light while held");
        Rest();
        Send(5,14.2,15,Flow(5,0));
        CheckState(Side.Left,1,1,"weak left, quiet companion");
        if(!v5.Report().Contains("assisted=1,1")) throw new InvalidDataException("assist summary");
        Rest();
        Send(3,13,16);
        Send(1,13,13);
        Send(1,12,15);
        CheckState(Side.None,1,1,"lead mainly caused by companion reopening");
        Rest();
        Send(3,13,16);
        Send(1,15,15);
        Send(1,12,15);
        CheckState(Side.Left,2,1,"one brief tie, no motion");
        Rest();
        Send(3,13,16);
        Send(1,13,16,step:51);
        CheckState(Side.None,2,1,"direction gap");
        Rest();
        Send(4,15,11);
        Send(1,15,12.2,Flow(0,-3));
        CheckState(Side.None,2,1,"target reopening at decision");
        if(v4.Read(Tick(ms)) is not {Left:0,Right:0}) throw new InvalidDataException("unexpected v4");
        Console.WriteLine("PASS lamps v5 hybrid, weak left and right vs v4, plateau, no motion fallback, blink, reopening, reversal, gaps");
    }

    // Identical constructed inputs for both versions. No recorded trajectories.
    private static void CheckDirection()
    {
        var old=new TailLamps(sustained:false);
        var current=new TailLamps(sustained:true);
        long ms=1000;
        long Tick(long value)=>value*Stopwatch.Frequency/1000;
        void Send(int count,double a,double b,int step=20,double l=75,double r=75)
        {
            for(int i=0;i<count;i++)
            {
                ms+=step;
                old.Add(Tick(ms),l,r,a,b,Tick(ms+35));
                current.Add(Tick(ms),l,r,a,b,Tick(ms+35));
            }
        }
        void Rest(int count=5)=>Send(count,20,20,l:15,r:15);
        void Expect(Side before,Side after,string step)
        {
            if(old.Read(Tick(ms)).Lit!=before || current.Read(Tick(ms)).Lit!=after)
                throw new InvalidDataException("direction test "+step);
        }
        Rest(160);
        // Enough early direction, but a slight reversal on the actual decision frame.
        Send(4,10,13);
        Send(1,10,9.6,30);
        Expect(Side.Left,Side.None,"reversed at 90ms");
        Rest();
        Send(4,13,10);
        Send(1,10.1,10,30);
        Expect(Side.Right,Side.None,"near tie at 90ms");
        Rest();
        // A local lead caused entirely by unequal partial reopening.
        Send(9,8,8);
        Send(3,15,12,l:38,r:40);
        Send(8,8,8);
        Expect(Side.Left,Side.None,"absolute tie");
        if(current.Read(Tick(ms)) is not {Left:0,Right:0}) throw new InvalidDataException("unwanted light");
        Rest();
        // Late evidence needs its own continuous span, not another 90ms hold.
        Send(6,14,14);
        Send(3,14,10,25);
        Expect(Side.Right,Side.None,"only 50ms of lead");
        Send(1,14,10,10);
        Expect(Side.Right,Side.Right,"60ms of lead");
        Rest();
        // A 51ms frame interval breaks direction continuity even though the
        // existing 65ms full reset limit has not been crossed.
        Send(3,10,14);
        Send(1,10,14,51);
        Expect(Side.Left,Side.None,"gap during support");
        Send(3,10,14);
        Expect(Side.Left,Side.Left,"fresh direction after gap");
        Rest();
        // Weak right differences need score agreement on the final frame.
        Send(4,12,10.7,l:62,r:72);
        Send(1,12,10.7,30);
        Expect(Side.Right,Side.None,"weak without score at 90ms");
        Send(1,12,10.7,l:62,r:72);
        Expect(Side.Right,Side.Right,"weak with score");
        Rest();
        // Time on either side of a tie must not be joined.
        Send(3,11,14);
        Send(1,11,11);
        Send(3,8,11);
        Expect(Side.Left,Side.None,"split run");
        Send(1,8,11);
        Expect(Side.Left,Side.Left,"sustained again");
    }
}
