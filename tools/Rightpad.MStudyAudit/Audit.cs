using System.Globalization;

namespace Rightpad.Receiver.Tests.MStudy;

internal static class Audit
{
    public static int Main(string[] args)
    {
        if (args is not ["--m-study-p8"]) return 2;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            Screening.AuditFrozenSet();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

// Share the frozen replay engines and P3 input definitions. No P7 measurement
// code is compiled. Reconstruct displacement from submitted integer events.
internal static partial class Screening
{
    private const int Gain8 = 15;
    private static readonly string[] ShortList = ["M0","M5-L24","C-Z1","M-C","Z-16"];
    private static readonly string[] Field8 = [..ShortList,"M-A","M-B","M-D","M-E","Z-12","Z-14"];
    private static Trace Run8(string id, Input[] input, out bool clipped)
    {
        bool limit = false;
        Point2 prior = default;
        void Watch(ZhqTrackpadDynamics model)
        {
            if (model.Gliding) return;
            var speed = new Point2(model.Velocity.X, model.Velocity.Y);
            double maxDelta = model.StepDt * (Replay.Reference.MaxAcceleration - 1e-6);
            limit |= Norm(speed) >= Replay.Reference.MaxVelocity - 1e-6 || Norm(speed-prior) >= maxDelta;
            prior = speed;
        }
        var trace = id switch
        {
            "M0" => Replay.Play(input,Gain8),
            "M5-L24" => Replay.Play(input,Gain8,filter:Kernel.Candidates.Single(x=>x.Id==id)),
            "C-Z1" => Replay.Play(input,Gain8,cinematic:true,afterCStep:Watch),
            _ => Candidate.All.Single(x=>x.Id==id).Play(input,Gain8)
        };
        clipped = limit;
        long last=-1;
        foreach(var e in trace.Events)
        {
            Check(e.AtUs>last && (e.X!=0 || e.Y!=0),"Event order or empty output");
            last=e.AtUs;
        }
        Check(trace.CompletedUs.Length==input.Count(x=>x.Kind==Contact.Up) &&
              last<=trace.CompletedUs[^1],"Expected independent completion");
        if(id!="C-Z1" && trace.CompletedUs.Length==1)
        {
            Point2 target=(Position(input[^1])-Position(input[0]))*Gain8;
            Check(AxisError(target-End(trace))<1,"Endpoint "+id);
        }
        return trace;
    }

    private sealed record Tail8(double Distance,double Net,double? T90,double Last,double MaxStep,
        double After16,double After32,double After48,double After64);
    private static Tail8 Remaining(Output[] steps,long cutoff)
    {
        // Accumulate backwards from the settled point. AfterN excludes the
        // output exactly at N ms. Total includes the sample at cutoff.
        var path=steps.Where(e=>e.AtUs>=cutoff).ToArray();
        if(path.Length==0) return new(0,0,null,0,0,0,0,0,0);
        double[] remaining=new double[path.Length+1];
        Point2 net=default;
        double largest=0;
        for(int i=path.Length-1;i>=0;i--)
        {
            var move=Delta(path[i]);
            remaining[i]=remaining[i+1]+Norm(move);
            net+=move;
            largest=Math.Max(largest,Norm(move));
        }
        double After(int ms)=>remaining[Array.FindLastIndex(path,e=>e.AtUs<=cutoff+ms*1000L)+1];
        int done=Array.FindIndex(remaining,d=>d<=remaining[0]*.1+1e-10)-1;
        return new(remaining[0],Norm(net),(path[done].AtUs-cutoff)/1000d,(path[^1].AtUs-cutoff)/1000d,
            largest,After(16),After(32),After(48),After(64));
    }

    private static Input[] Sweep8(int begin,int speed,Point2 dir,int burst,string end)
    {
        List<Input> path=[Pt(0,default,Contact.Down)];
        for(int i=0;i<=100;i++)
        {
            int t=8*i;
            double dt=400-Math.Abs(400-t);
            if(end=="brake" && t>720) dt+=((t-720)*(t-720))/160d;
            var position=dir*(dt*speed/1000d);
            if(end=="side" && (i==1 || i==2)) position+=Normal(dir)*.305;
            path.Add(Pt(begin+t,position,i==100 && end=="lift"?Contact.Up:Contact.Move));
        }
        if(end!="lift") path.Add(Pt(begin+1100,Position(path[^1]),Contact.Up));
        return Deliver(path.ToArray(),burst);
    }

    private static void AuditTimes()
    {
        using var output=new Rows("time8");
        foreach(int burst in Deliveries)
        foreach(int speed in Speeds.Append(500))
        foreach(int angle in Enumerable.Range(0,8).Select(i=>i*45))
        for(int phase=0;phase<4;phase++)
        {
            var dir=Unit(angle/45*Math.PI/4);
            int begin=40+phase;
            Input[] PathFor(string type)=>Sweep8(begin,speed,dir,burst,type);
            var holdPath=PathFor("hold");
            var brakePath=PathFor("brake");
            var liftPath=PathFor("lift");
            var sidePath=PathFor("side");
            foreach(string Id in burst==0?Field8:ShortList)
            {
                var hold=Run8(Id,holdPath,out bool limited);
                var lift=Run8(Id,liftPath,out _);
                var brake=Run8(Id,brakePath,out _);
                var skew=Run8(Id,sidePath,out _);
                double rate=speed*Gain8/1000d;
                long first=holdPath[2].ArrivalUs, reverse=holdPath[52].ArrivalUs;
                var events=hold.Events;
                Point2 pos=default;
                long beforeX=0,beforeY=0;
                double[] marks=[6.4,32,160,200,240,280,320];
                double[] reached=new double[marks.Length];
                int index=0, sequence=0;
                long start=-1, turn=-1, confirmation=-1;
                double extra=0,back=0;
                foreach(var e in events)
                {
                    double projection=Delta(e).Dot(dir);
                    pos+=Delta(e);
                    double along=pos.Dot(dir);
                    while(index<marks.Length && along>=rate*marks[index]-1e-8)
                        reached[index++]=e.AtUs/1000d;
                    if(start<0 && projection>1e-8) start=e.AtUs;
                    if(e.AtUs<reverse)
                    {
                        beforeX+=e.X;
                        beforeY+=e.Y;
                        if(projection< -1e-8) back-=projection;
                        continue;
                    }
                    extra=Math.Max(extra,(pos-new Point2(beforeX,beforeY)).Dot(dir));
                    if(confirmation>=0) continue;
                    sequence=projection< -1e-8?sequence+1:0;
                    if(sequence==1) turn=e.AtUs;
                    if(sequence==2) confirmation=e.AtUs;
                }
                Check(index==7 && start>=0 && confirmation>turn && turn>=reverse,"Missing time marker");
                double side=0;
                Point2 shifted=default;
                foreach(var e in skew.Events)
                {
                    shifted+=Delta(e);
                    side=Math.Max(side,Math.Abs(shifted.Dot(Normal(dir))));
                    if(shifted.Dot(dir)>=rate*32-1e-8) break;
                }
                output.Add(new {burst,speed,angle,phase,Id,limited,
                    First=(start-first)/1000d,Ten=reached[0]-first/1000d,Half=reached[1]-first/1000d,
                    Follow=reached.Zip(marks,(a,b)=>a-b-begin).Skip(2).Order().ElementAt(2),
                    Turn=(turn-reverse)/1000d,Confirm=(confirmation-reverse)/1000d,OldWay=extra,Back=back,Side=side,
                    hold=Remaining(events,holdPath[^2].ArrivalUs),
                    brake=Remaining(brake.Events,brakePath[^2].ArrivalUs),
                    lift=Remaining(lift.Events,liftPath[^1].ArrivalUs),
                    errorHold=Norm(pos),errorLift=Norm(End(lift)),
                    errorBrake=Norm(End(brake)-Position(brakePath[^1])*Gain8)});
            }
        }
    }

    internal static void AuditFrozenSet()
    {
        var probe=Remaining([new(999,0,12),new(1000,3,0),new(17000,0,6),new(50000,-1,0)],1000);
        Check(probe.Distance==10 && probe.T90==16 && probe.Last==49 && probe.After16==1 &&
              probe.After48==1 && probe.After64==0 && Remaining([],0).T90==null,"Tail control");
        Console.WriteLine("PASS event boundary probes");
        AuditTimes();
        AuditGeometry();
        AuditTurns();
        AuditPersonal();
        Console.WriteLine("PASS P8 independent output measurements");
    }
}
