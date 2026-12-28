using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.PreparationTests;

namespace Rightpad.Face.Natural;

internal static class RightComparisonTests
{
    private static void Check(bool ok,string name)
    {
        if(!ok) throw new InvalidDataException("right comparison "+name);
    }

    private static Sequence Watch()
    {
        var s=new Sequence(0,historicalFixture:false);
        for(int i=0;i<3;i++)
        {
            int a=200+i*200;
            s.Feed(a); s.Feed(a+20,65,70); s.Feed(a+40,86,91);
            s.Feed(a+60,40,44); s.Feed(a+80); s.Feed(a+100);
        }
        Check(s.Next() && s.Joint.Blink!.Ready,"independent reference");
        return s;
    }

    private static RightComparison Cue(Sequence s,string name,bool prime=true)
    {
        Check(s.Next(),"pause");
        if(prime) s.Rest(2990);
        Check(s.Next(),"cue");
        var parallel=s.Joint.Comparison(name)!;
        Check(!parallel.Primed && parallel.Right!.Rows==0,"wait for first capture");
        return parallel.Right!;
    }

    private static void Prefix(Sequence s,bool brief)
    {
        s.Feed(20,17,44,Fault.None,20,39);
        if(brief)
        {
            s.Feed(37,28,61,Fault.None,30,31);
            s.Feed(53,55.5,65,Fault.None,36,47);
        }
        else
        {
            s.Feed(37,24,61,Fault.None,29,50);
            s.Feed(53,40,74,Fault.None,36,54);
        }
        s.Feed(70,52,88,Fault.None,42,61);
        s.Feed(87,54,96,Fault.None,45,65);
        s.Feed(103,56,97,Fault.Loss,48,69);
    }

    private static void Guide()
    {
        var s=Watch();
        s.Feed(200); s.Feed(220,64,70); s.Feed(240,93,95); s.Feed(260);
        var watch=s.Joint.Comparison("watch")!.Right!;
        Check(watch.Rows==4 && watch.Attempts.Single().Methods.All(m=>m.At<0),"bilateral watch");
        foreach(bool brief in new[]{false,true})
        {
            string id=brief ? "2" : "1";
            var left=Cue(s,"left"+id);
            for(int i=10;i<=90;i+=20) s.Feed(i,92,48);
            Check(left.Attempts.Single().Methods.All(m=>m.Vote==Side.Left && m.At==90 &&
                m.Path==RightPath.Standard),"original left");
            var right=Cue(s,"right"+id);
            Prefix(s,brief);
            Check(s.Joint.Comparison("right"+id)!.Primed,"prior rest on first capture");
            var a=right.Attempts.Single();
            var confirm=a.Methods[(int)RightPlan.Confirm];
            Check(confirm.At<0 && confirm.Checks==1 && a.RestAt<0,"pending check");
            s.Feed(120,58,97,Fault.Loss,50,70);
            s.Feed(143,78,97,Fault.Loss,63,74);
            s.Feed(183,85,97,Fault.Loss,70,80);
            s.Feed(200,94,97,Fault.None,76,81);
            s.Feed(220);
            right.Report("synthetic-right"+id,11,1,0);
            Check(a.First60==37 && a.Loss==103 && a.BeforeSpan==(brief ? 17 : 50) &&
                a.Longest==a.BeforeSpan && a.RestAt==220,"geometry clock");
            Check(a.Methods.Select(m=>m.At).SequenceEqual(new long[]{-1,brief ? -1 : 87,brief ? 87 : 70,120}),
                "four times");
            Check(confirm.BeforeLoss==RightDetail.Ready && confirm.Detail==RightDetail.Confirmed &&
                confirm.Checks==2 && confirm.CheckMs==17 && confirm.Path==RightPath.Confirm,"independent check");
            Check(a.After.Select(x=>x.Scores).SequenceEqual([2,1,1]) && a.After[0].MeanDiff==20.5 &&
                a.Left60==143 && a.Left75==143 && a.LostLead==143 &&
                Math.Abs(a.LeftRate-24000d/56)<.01,"signed slices and following speed");
            Check(!confirm.HighAtVote && confirm.ClosedAtVote==null && confirm.BothScore==143 &&
                confirm.BothGeometry==200 && confirm.IncompleteGeometry && !confirm.Cut,"later bilateral");
            s.Feed(240,91,92); s.Feed(260);
            Check(right.Attempts.Count==2 && right.Attempts[1].Methods.All(m=>m.At<0) &&
                right.RightVotes(RightPlan.Confirm)==1,"next blink separated");
        }
        Check(s.Next() && s.Joint.Blink!.Records.Count==3,"frozen reference");
        Console.WriteLine("PASS right comparison guide, watch, LRLR, 50/17ms, independent confirmation, follow and rest");
    }

    private static void Interruptions()
    {
        foreach(var (fault,ms,l,bl,br) in new (Fault,int,int,int,int)[]{
            (Fault.Age,120,58,50,70),(Fault.Face,120,58,50,70),(Fault.Blink,120,58,50,70),
            (Fault.Loss,154,58,50,70),(Fault.BothLost,120,58,50,70),(Fault.None,120,58,50,70),
            (Fault.Loss,120,82,50,70),(Fault.Loss,120,58,59,70),(Fault.Loss,120,58,48,56),
            (Fault.Loss,120,38,48,70),(Fault.Absent,120,58,50,70)})
        {
            var s=Watch();
            var c=Cue(s,"left1");
            Prefix(s,true);
            s.Feed(ms,l,97,fault,bl,br);
            s.Feed(ms+17,78,97,Fault.Loss,65,80);
            s.Feed(ms+34,95,98);
            var a=c.Attempts.Single();
            var confirm=a.Methods[(int)RightPlan.Confirm];
            Check(confirm.At<0 && confirm.Checks==1 && confirm.BeforeLoss==RightDetail.Ready &&
                confirm.Detail!=RightDetail.CheckPending && confirm.BranchStopAt==ms,
                "blocked "+fault+" "+ms+" "+confirm.Detail);
            if(fault==Fault.Loss && bl==59)
            {
                Check(confirm.Detail==RightDetail.BlinkFollow,"lost score lead");
                c.Report("synthetic-follow",9,1,0);
            }
            if(fault is Fault.Age or Fault.Face or Fault.Blink || ms==154)
            {
                var joint=a.Methods[(int)RightPlan.Joint];
                Check(a.Cut!=null && joint.Cut && joint.BothScore<0 && joint.BothGeometry<0 &&
                    a.LastLoss==103,"follow cut "+fault);
            }
            if(fault==Fault.BothLost)
                Check(a.LeftMissing && double.IsNaN(a.LeftRate),"no inferred speed");
        }
        var unarmed=Watch();
        var first=Cue(unarmed,"left1",false);
        Prefix(unarmed,false);
        unarmed.Feed(120,58,97,Fault.Loss,50,70);
        Check(!unarmed.Joint.Comparison("left1")!.Primed && first.Attempts.Single().Methods.All(m=>m.At<0),"unarmed");
        var many=Watch();
        for(int i=0;i<65;i++)
        {
            int t=200+i*60;
            many.Feed(t); many.Feed(t+20,65,70); many.Feed(t+40);
        }
        var watch=many.Joint.Comparison("watch")!.Right!;
        Check(watch.Rows==195 && watch.Attempts.Count==64 && watch.Overflow==1 &&
            Enum.GetValues<RightPlan>().All(p=>watch.RightVotes(p)==0),"bounded watch");
        Console.WriteLine("PASS right comparison 11 interruptions and disqualifiers, unarmed cue, bounded summaries");
    }

    internal static void Run()
    {
        Guide();
        Interruptions();
    }
}
