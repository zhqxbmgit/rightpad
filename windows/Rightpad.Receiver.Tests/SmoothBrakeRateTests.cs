using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class SmoothBrakeTests
{
    private static void Switching()
    {
        using var r=new Rig();
        var m=r.Motion;
        var basic=SmoothBrakeConfiguration.Default;
        var fast=new SmoothBrakeConfiguration(new(TauMs:24,Brake:1.75),Cz1Cadence.Hz500);
        foreach(var bad in new[]{basic with { Cadence=(Cz1Cadence)2 },new(new(Brake:double.NaN),Cz1Cadences.Default)})
        {
            bool rejected=false;
            try { m.RequestSmoothBrake(bad); } catch(ArgumentOutOfRangeException) { rejected=true; }
            Check(rejected && m.CaptureSmoothBrakeState()==(basic,basic,false),"invalid snapshot");
        }
        r.Send(TouchEventType.Down,0,0);
        m.RequestSmoothBrake(fast);
        r.Send(TouchEventType.Up,8,30.125f);
        r.Until(32);
        Equal((fast,basic,true),m.CaptureSmoothBrakeState(),"pending through release");
        r.Send(TouchEventType.Down,33,2);
        r.Until(250);
        Equal(4,m.PeriodMs,"re-touch stays on same clock");
        r.Send(TouchEventType.Up,251,2);
        r.Until(400);
        Equal((fast,fast,false),m.CaptureSmoothBrakeState(),"idle publishes once");
        Equal((.25,0d),m.SmoothCarry,"carry through retime");
        Equal((24d,12,2),(m.ActiveAlgorithm.TauMs,m.ReconstructionDelayMs,m.PeriodMs),"new timing");
        Check(m.ActiveAlgorithm.Algorithm.Contains("1.75 · 500 Hz"),"live diagnostics");
        r.Send(TouchEventType.Down,410,2);
        r.Send(TouchEventType.Up,418,2.125f);
        r.Until(600);
        Equal((303L,0L),m.SubmittedDisplacement(),"fraction reused once");
        int start=610;
        foreach(var profile in new[]{MotionProfile.SteadyFollow,MotionProfile.ReducedInertia})
        {
            m.RequestProfile(profile);
            Equal(4,m.PeriodMs,"fixed 250 Hz");
            r.Send(TouchEventType.Down,start,1);
            r.Send(TouchEventType.Up,start+8,2);
            m.RequestProfile(MotionProfile.SmoothBrake);
            r.Until(start+65);
            Equal((profile,4),(m.ActiveMotionProfile,m.PeriodMs),"no early Lake switch");
            r.Until(start+440);
            Equal((MotionProfile.SmoothBrake,2),(m.ActiveMotionProfile,m.PeriodMs),"M remembers 500 Hz");
            start+=450;
        }
        r.Send(TouchEventType.Down,1600,0);
        m.RequestSmoothBrake(basic);
        r.Until(3100);
        Check(m.CaptureSmoothBrakeState().Pending && m.PeriodMs==2,"still finger owns 500 Hz");
        m.Reset();
        Equal((basic,basic,false),m.CaptureSmoothBrakeState(),"reset ends pending state");
        using var fresh=new Rig();
        Equal(4,fresh.Motion.PeriodMs,"default process rate");
    }

    private static long Ms(long when)=>(when-1_000_000)/1000;

    private static void CompareRates()
    {
        foreach(var cadence in Enum.GetValues<Cz1Cadence>())
        {
            foreach(string path in new[]{"stop","reverse","micro","lift"})
            {
                using var r=new Rig(cadence);
                int dt=r.Motion.PeriodMs;
                r.Send(TouchEventType.Down,0,0);
                // Finger positions at 4 ms intervals, gain 10. Stop or turn at 240 ms.
                for(int i=1;i<=60;i++) r.Send(TouchEventType.Move,i*4,path=="micro" ? i/32f : 2*i);
                if(path=="reverse")
                    for(int i=1;i<=60;i++) r.Send(TouchEventType.Move,240+i*4,120-2*i);
                if(path=="lift") r.Send(TouchEventType.Up,241,120);
                r.Until(1000);
                if(path!="lift") r.Send(TouchEventType.Up,1001,path=="reverse"?0:path=="micro"?60/32f:120);
                r.Until(1300);
                int final=path=="micro"?19:path=="reverse"?0:1200;
                Equal(((long)final,0L),r.Motion.SubmittedDisplacement(),"earned endpoint");
                Check(r.Motion.Schedule.Deadline==null && r.Events.All(e=>Ms(e.When)%dt==0 && e.Y==0),"grid");
                int At(int t)=>r.Events.Where(e=>Ms(e.When)<=t).Sum(e=>e.X);
                long turn=r.Events.Where(e=>e.X<0).Select(e=>Ms(e.When)).DefaultIfEmpty(-1).First();
                if(path=="reverse") Check(turn>240 && r.Events.Where(e=>Ms(e.When)>=turn).All(e=>e.X<0),"one turn");
                else Check(turn==-1,"no backward output");
                long gap=r.Events.Zip(r.Events.Skip(1),(a,b)=>Ms(b.When)-Ms(a.When)).Max();
                if(path=="micro") Check(gap<=32 && r.Events.All(e=>e.X==1),"continuous single counts");
                Check(Ms(r.Events[^1].When)<800,"quiet stop");
                Console.WriteLine($"F3 {cadence} {path} firstMs={Ms(r.Events[0].When)} at120={At(120)} at240={At(240)} lastMs={Ms(r.Events[^1].When)} after240={r.Events.Where(e=>Ms(e.When)>240 && e.X>0).Sum(e=>e.X)} reverseMs={turn} maxGapMs={gap} final={final}");
            }
            using var late=new Rig(cadence);
            late.Send(TouchEventType.Down,0,0);
            late.Send(TouchEventType.Up,8,32);
            late.Late(100);
            Check(late.Motion.MissedTicks==88/late.Motion.PeriodMs && late.Events.Count==1 &&
                late.Motion.Schedule.Deadline>1_100_000,"no catch-up burst");
            late.Until(350);
            Equal((320L,0L),late.Motion.SubmittedDisplacement(),"late release");
        }
    }

    private static void Saturation()
    {
        foreach(var cadence in Enum.GetValues<Cz1Cadence>())
        foreach(double brake in new[]{1d,1.25,3d})
        {
            using var r=new Rig(cadence);
            r.Motion.RequestSmoothBrake(new(Stress with {Brake=brake},cadence));
            r.Send(TouchEventType.Down,0,0);
            for(int t=4;t<480;t+=4) r.Send(TouchEventType.Move,t,3*t,1.5f*t);
            r.Send(TouchEventType.Move,480,0);
            r.Until(42000);
            var turn=r.Events.First(e=>e.X<0);
            var last=r.Events[^1];
            Check(r.Motion.ActiveSessionId!=null && Ms(last.When)<4000 &&
                r.Events.Where(e=>e.When>=turn.When).All(e=>e.X<=0 && e.Y<=0),"no stationary reversal");
            Equal((0L,0L),r.Motion.SubmittedDisplacement(),"saturated return");
            r.Send(TouchEventType.Move,42001,20);
            r.Until(42040);
            Check(r.Events[^1].X>0 && Ms(r.Events[^1].When)>42000,"resume held motion");
            r.Send(TouchEventType.Up,42041,20);
            r.Until(42500);
            Equal((200L,0L),r.Motion.SubmittedDisplacement(),"resume then lift");
            Console.WriteLine($"F3 saturation {cadence} brake={brake} reverseMs={Ms(turn.When)} lastMs={Ms(last.When)}");
        }
    }

    private static void Timing()
    {
        foreach(var cadence in Enum.GetValues<Cz1Cadence>())
        {
            int dt=Cz1Cadences.PeriodMs(cadence);
            var cfg=new SmoothBrakeConfiguration(SmoothBrakeParameters.Default,cadence);
            var d=new SmoothBrakeDynamics(cfg);
            for(int t=0;t<=4;t+=dt)
            {
                d.Step(t,.001,0,.001,0);
                Equal(dt==4 || t==4,d.Position.X==.001,"stationary-target guard");
            }
            d.Reset();
            d.Lift(0);
            Check(!d.Step(0,100,0,100,0),"lift starts");
            Equal(100*(2d/(64/dt+1)),d.Position.X,"first release weight");

            var held=new SmoothBrakeDynamics(cfg);
            d.Reset();
            for(int t=dt;t<=160;t+=dt)
            {
                var before=d.Position.X;
                if(t==48) d.Lift(t);
                d.Step(t,100,0,100,0);
                held.Step(t,100,0,100,0);
                if(t==32+dt) Equal(before+(100-before)*(2d/(80/dt+1)),d.Position.X,"first hold weight");
                Equal(held.Position,d.Position,"lift inherits remaining weights");
                if(d.Position.X==100) break;
            }
            Equal(100d,d.Position.X,"taper completes");
            using var tap=new Rig(cadence);
            using var plain=new Rig(cadence);
            foreach(var r in new[]{tap,plain})
            {
                r.Send(TouchEventType.Down,0,0);
                r.Send(TouchEventType.Up,8,42,-14);
            }
            tap.Send(TouchEventType.Down,31,180,111);
            tap.Send(TouchEventType.Up,57,180,111);
            plain.Until(200); tap.Until(200);
            Check(tap.Events.SequenceEqual(plain.Events),"re-touch must not restart countdown");
        }
    }
}
