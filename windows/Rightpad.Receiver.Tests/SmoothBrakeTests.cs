using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class SmoothBrakeTests
{
    public static IEnumerable<(string Name, Action Run)> Cases =>
    [
        ("SmoothBrake: local profile, fixed timing, C settings isolated", Configuration),
        ("SmoothBrake: gain, held stop, re-touch and release", Release),
        ("SmoothBrake: axis bounds and protection at brake 1.00", Protection),
        ("SmoothBrake: idle switching, fractional carry, session and fault reset", Boundaries),
        ("SmoothBrake: validated range and dual-rate corner matrix", Matrix),
        ("SmoothBrake: active rate, carry and pending configuration", Switching),
        ("SmoothBrake: rate comparison and missed wake", CompareRates),
        ("SmoothBrake: held reversal under acceleration saturation", Saturation),
        ("SmoothBrake: snap, taper inheritance and step limits", Timing)
    ];

    private sealed class Rig : IDisposable
    {
        public readonly ResampledMotion Motion;
        public readonly List<(long When, int X, int Y)> Events = [];
        public bool Fail;
        private long now=1_000_000;
        private uint seq, session;
        public Rig(Cz1Cadence cadence=Cz1Cadences.Default)
        {
            Motion=new((x,y)=>{
                if(Fail)throw new IOException("test output");
                Events.Add((now,x,y));
            },10,10,()=>now,1_000_000,finiteCriticalMode:MotionMode.M_R1);
            Motion.RequestProfile(MotionProfile.SmoothBrake);
            if (cadence!=Cz1Cadences.Default)
                Motion.RequestSmoothBrake(new(SmoothBrakeParameters.Default,cadence));
        }
        public void Late(int ms)
        {
            now=1_000_000+ms*1000L;
            Motion.Tick(now,Motion.Schedule.Generation);
        }
        public void Until(int ms)
        {
            long end=1_000_000+ms*1000L;
            while(Motion.Schedule.Deadline is long at && at<=end)
            {
                Check(at>=now && Events.Count<10000,"monotonic clock");
                now=at;
                Motion.Tick(now,Motion.Schedule.Generation);
                Check(Motion.Schedule.Deadline is not long next || next>at,"clock must advance");
            }
            now=end;
        }
        public void Send(TouchEventType kind,int ms,float x,float y=0,ulong run=1)
        {
            Until(ms);
            if(kind==TouchEventType.Down)session++;
            Motion.Process(new(new(2,kind,1,session,seq++,run),[new((ulong)ms*1_000_000,x,y)]));
        }
        public void Dispose()=>Motion.Dispose();
    }

    private static void Configuration()
    {
        using var rig=new Rig();
        var m=rig.Motion;
        m.RequestCz1(Cz1Parameters.Default with {TauMs=80});
        m.RequestCz1Cadence(Cz1Cadence.Hz500);
        Equal((MotionProfile.SmoothBrake,16d,12,4),
            (m.ActiveMotionProfile,m.ActiveAlgorithm.TauMs,m.ReconstructionDelayMs,m.PeriodMs),"profile");
        var wire=new byte[16];
        wire[0]=2;wire[1]=7;wire[14]=(byte)MotionProfile.SmoothBrake;
        Check(!PacketDecoder.TryDecodeMotionProfile(wire,out _),"local only");
        rig.Send(TouchEventType.Down,0,0);
        rig.Send(TouchEventType.Move,8,1);
        rig.Until(20);
        Check(rig.Events.Count>0,"movement before UP");
        m.RequestProfile(MotionProfile.Cinematic);
        rig.Send(TouchEventType.Up,25,1);
        rig.Until(300);
        Equal((MotionProfile.Cinematic,80d,2),(m.ActiveMotionProfile,m.ActiveAlgorithm.TauMs,m.PeriodMs),"independent C");
    }

    private static void Release()
    {
        using var plain=new Rig();
        using var tap=new Rig();
        foreach(var r in new[]{plain,tap})
        {
            r.Send(TouchEventType.Down,0,0);
            r.Send(TouchEventType.Up,8,42,-14);
        }
        tap.Send(TouchEventType.Down,31,180,111);
        tap.Send(TouchEventType.Up,57,180,111);
        plain.Until(200);tap.Until(200);
        Check(tap.Events.SequenceEqual(plain.Events),"tap restarted countdown");
        Equal((420L,-140L),tap.Motion.SubmittedDisplacement(),"earned only");

        using var held=new Rig();
        held.Send(TouchEventType.Down,0,0);
        held.Send(TouchEventType.Move,8,12);
        held.Until(2500);
        Check(held.Motion.ActiveSessionId!=null && held.Events[^1].When<1_300_000,"quiet held contact");
        held.Send(TouchEventType.Move,2501,14);
        held.Send(TouchEventType.Up,2509,14);
        held.Until(2800);
        Equal((140L,0L),held.Motion.SubmittedDisplacement(),"resume after hold");
    }

    private static void Protection()
    {
        foreach(double brake in new[]{1.0,1.25})
        foreach(int sign in new[]{1,-1})
        foreach(int rate in new[]{1,4,16,32,60})
        {
            var d=new SmoothBrakeDynamics(new(new(Brake:brake),Cz1Cadence.Hz250));
            double x=0,y=0;
            for(int i=1;i<=250;i++)
            {
                var before=d.Position;
                x=sign*rate*Math.Min(20,i);
                y=-sign*rate*Math.Min(12,i);
                d.Step(i*4000,x,y,x,y);
                Check(sign*d.Position.X<=sign*x && sign*d.Position.Y>=sign*y &&
                    sign*(d.Position.X-before.X)>=0 && sign*(d.Position.Y-before.Y)<=0,"axis stop");
            }
            Equal((x,y),d.Position,"finite held stop");
            d.Step(1_004_000,x-sign*8,y,x-sign*8,y);
            Check(sign*(d.Position.X-x)<0,"intentional reversal");
        }
    }

    private static void Boundaries()
    {
        using var r=new Rig();
        var m=r.Motion;
        r.Send(TouchEventType.Down,0,0);
        r.Send(TouchEventType.Up,8,.125f);
        r.Until(200);
        Equal((.25,0d),m.SmoothCarry,"natural fractional carry");
        r.Send(TouchEventType.Down,210,0);
        r.Send(TouchEventType.Up,218,32);
        r.Until(245);
        m.RequestProfile(MotionProfile.SteadyFollow);
        Equal(MotionProfile.SmoothBrake,m.ActiveMotionProfile,"do not retime tail");
        r.Until(500);
        Equal(MotionProfile.SteadyFollow,m.ActiveMotionProfile,"switch after release");
        Equal((0d,0d),m.SmoothCarry,"no carry into another profile");
        r.Send(TouchEventType.Down,510,4);
        m.RequestProfile(MotionProfile.SmoothBrake);
        r.Send(TouchEventType.Up,518,5);
        r.Until(710);
        Equal(MotionProfile.SteadyFollow,m.ActiveMotionProfile,"03 tail");
        r.Until(960);
        Equal(MotionProfile.SmoothBrake,m.ActiveMotionProfile,"back to M");
        r.Send(TouchEventType.Down,970,0);
        r.Send(TouchEventType.Up,978,12);
        r.Fail=true;
        bool caught=false;
        try { r.Until(1100); }catch(IOException){ caught=true; }
        Check(caught && m.ActiveSessionId==null && m.Schedule.Deadline==null &&
            m.SmoothCarry==default,"fault clears pending state");
        r.Fail=false;
        var before=m.SubmittedDisplacement();
        r.Send(TouchEventType.Down,1110,800,run:2);
        r.Send(TouchEventType.Up,1118,802,run:2);
        r.Until(1300);
        Equal((before.X+20,before.Y),m.SubmittedDisplacement(),"fresh session");
    }
}
