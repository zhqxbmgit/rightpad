namespace Rightpad.Receiver.Tests.MStudy;

internal readonly record struct Clock5(int DelayMs, int Limit)
{
    public static readonly Clock5 Reference = new(12,160000);
    public static readonly Clock5 Short = new(8,160000);
    public static readonly Clock5 Brake = new(12,240000);
    public static readonly Clock5 Upper = new(12,320000);
    public static readonly Clock5[] Matrix = [Reference,Short,Brake,Upper];
    public Cz1Parameters Parameters => Replay.Reference with { MaxAcceleration=Limit };
}

internal readonly record struct Step5(long Us,long Due,int Mask,Point2 T,Point2 X,Point2 P,
    Point2 I,Point2 V,Point2 Request,Point2 Clipped,Point2 Effective);
internal sealed record Result5(Clock5 Clock,Admission14[] Map,Step5[] Steps,Output[] Events,
    long Marker,long ExitUs,bool Completed,long Late,long Missed,long Duplicate,long Backwards)
{
    public long? LastOutput => Events.Length==0 ? null : Events[^1].AtUs;
}

internal static class Replay5
{
    internal const long Epoch=1_000_000;
    internal static void Require(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException(reason);
    }

    internal static StudyMotion5 Create(Clock5 clock, Func<long> now, Action<int,int> submit)
    {
        if(!Clock5.Matrix.Contains(clock)) throw new ArgumentOutOfRangeException(nameof(clock));
        var core=new StudyMotion5(submit,15,15,now,Epoch,finiteCriticalMode:MotionMode.M_R1,
            liveSensitivity:new LiveSensitivity(15,15)) { StudyDelayMs=clock.DelayMs };
        core.RequestCz1(clock.Parameters);
        core.RequestCz1Cadence(Cz1Cadence.Hz250);
        core.RequestProfile(MotionProfile.Cinematic);
        Require(core.ReconstructionDelayMs==clock.DelayMs && core.PeriodMs==4 &&
            core.CinematicDynamics.Parameters==clock.Parameters && core.ActiveMotionProfile==MotionProfile.Cinematic,
            "Incorrect C configuration");
        return core;
    }

    internal static TouchPacket Packet(Input e,uint seq,uint session=1)
    {
        var type=e.Kind switch {
            Contact.Down=>TouchEventType.Down, Contact.Move=>TouchEventType.Move,
            Contact.Up=>TouchEventType.Up, _=>throw new ArgumentException("Unsupported action")
        };
        return new(new(2,type,1,session,seq,e.Run),[new(checked((ulong)e.StampUs*1000),e.X,e.Y)]);
    }

    private static double Length(Point2 p)=>Math.Sqrt(p.Dot(p));

    // Record the actual production state. Derive the requested acceleration and
    // classification separately, before rounding. Glide has no servo request.
    private static Step5 Describe(long at,long due,StudyMotion5 core,Point2 target,Point2 sent,
        Point2 priorP,Point2 priorV,bool released)
    {
        var d=core.CinematicDynamics;
        var p=new Point2(d.Position.X,d.Position.Y);
        var v=new Point2(d.Velocity.X,d.Velocity.Y);
        var (x,y)=core.ReconstructedPosition;
        var aim=released?target:new Point2(x,y);
        bool glide=d.Gliding||released;
        Point2 error=aim-priorP;
        bool snap=!glide && Length(error)<d.Parameters.PositionThreshold &&
                  Length(priorV)<d.Parameters.VelocityThreshold;
        Point2 request=glide||snap ? default : error*50*50-priorV*2*50;
        double magnitude=Length(request);
        bool cap=magnitude>d.Parameters.MaxAcceleration;
        var clipped=cap?request*(d.Parameters.MaxAcceleration/magnitude):request;
        bool limit=!glide && !snap && Length(priorV+clipped*.004)>d.Parameters.MaxVelocity;
        int flags=(glide?1:0)|(released?2:0)|(snap?4:0)|(cap?8:0)|(limit?16:0);
        Require(d.LastSent==(sent.X,sent.Y) && Math.Abs(p.X-sent.X)<=.5000000001 &&
                Math.Abs(p.Y-sent.Y)<=.5000000001,"Submission or rounding mismatch");
        return new(at,due,flags,target,aim,p,sent,v,request,clipped,(v-priorV)*250);
    }

    // One contact per ledger. Only the two archived reference paths may exercise
    // C's complete release. A held diagnostic stops BEFORE the first glide step.
    internal static Result5 Play(Input[] path,Clock5 clock,IReadOnlySet<long>? missed=null,bool complete=false)
    {
        if(complete && clock!=Clock5.Reference && clock!=Clock5.Upper)
            throw new ArgumentException("No candidate release in A-P5");
        if(path.Length<2 || path[0].Kind!=Contact.Down || path[^1].Kind!=Contact.Up ||
           path.Skip(1).SkipLast(1).Any(p=>p.Kind!=Contact.Move) ||
           path.Any(e=>e.Run!=path[0].Run || e.Run==0 || e.ArrivalUs is <0 or >600_000_000 ||
             e.StampUs is <0 or >600_000_000 || !float.IsFinite(e.X) || !float.IsFinite(e.Y) || e.Gain!=null) ||
           path.Zip(path.Skip(1)).Any(pair=>pair.First.ArrivalUs>pair.Second.ArrivalUs))
            throw new ArgumentException("Expected ordered single-contact input");
        long now=Epoch,marker=long.MaxValue;
        List<Step5> frames=[];
        List<Output> events=[];
        List<Admission14> map=[];
        Point2 total=default,previous=default,target=default,p=default,v=default;
        using var core=Create(clock,()=>now,(dx,dy)=>{
            Require((dx,dy)!=(0,0),"Empty submission");
            total+=new Point2(dx,dy);
            events.Add(new(now-Epoch,dx,dy));
        });
        Result5 Finish(long at,bool done)
        {
            Require(map.Count==path.Length && marker!=long.MaxValue && core.BufferOverflows==0 &&
                core.OutputEvents==events.Count && core.SubmittedDisplacement()==((long)total.X,(long)total.Y),
                "Incomplete contact");
            return new(clock,map.ToArray(),frames.ToArray(),events.ToArray(),marker,at,done,
                core.LateSamples,core.MissedTicks,core.DuplicateTimestamps,core.NonMonotonicTimestamps);
        }

        int next=0;
        for(long t=path[0].ArrivalUs;t<=path[^1].ArrivalUs+5_000_000;t+=1000)
        {
            while(next<path.Length && path[next].ArrivalUs<=t)
            {
                var input=path[next];
                now=Epoch+input.ArrivalUs;
                var xy=new Point2(input.X,input.Y);
                if(next!=0) target+=(xy-previous)*15;
                previous=xy;
                core.Process(Packet(input,(uint)next));
                Require(core.Earned==(target.X,target.Y),"Earned-distance mismatch");
                map.Add(new(input.ArrivalUs,input.StampUs,input.Kind,core.MappedUs-Epoch));
                if(input.Kind==Contact.Up)
                {
                    marker=core.ReleaseMarker!.Value-Epoch;
                    Require(marker==map[^1].MappedUs,"UP mapping mismatch");
                }
                next++;
            }
            now=Epoch+t;
            if(!complete && t>=marker) return Finish(t,false);
            var (generation,due)=core.Schedule;
            if(missed?.Contains(t)==true || due==null || due>now)continue;
            core.Tick(now,generation);
            bool done=core.Schedule.Deadline==null;
            var f=Describe(t,due.Value-Epoch,core,target,total,p,v,done);
            Require(complete || (f.Mask&3)==0,"Held path crossed release");
            frames.Add(f);
            p=f.P; v=f.V;
            if(done)return Finish(t,true);
        }
        throw new InvalidDataException("Playback did not terminate");
    }
}
