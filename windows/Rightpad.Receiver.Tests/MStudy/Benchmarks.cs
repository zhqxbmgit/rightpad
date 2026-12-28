namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private static Input Pt(int ms,Point2 p,Contact action=Contact.Move)
        => new(ms*1000L,ms*1000L,action,(float)p.X,(float)p.Y);

    private static (double First,double Ten,double Half,double Follow,double TurnFirst,double Turn,
        double Confirm,double OldWay,double Peak,double Back) TimingScores(Trace trace,
        long begin,long first,long reverse,Point2 u,double rate)
    {
        var steps=trace.Events;
        var dx=steps.Select(e=>Delta(e).Dot(u)).ToArray();
        var progress=new double[dx.Length];
        double back=0;
        for (int i=0;i<dx.Length;i++)
        {
            progress[i]=(i==0 ? 0 : progress[i-1])+dx[i];
            if (steps[i].AtUs<reverse && dx[i]<-1e-8) back-=dx[i];
        }
        double Cross(double durationMs)
        {
            int i=Array.FindIndex(progress,d=>d>=rate*durationMs-1e-8);
            Check(i>=0,"Missing pace marker");
            return steps[i].AtUs/1000d;
        }
        int pos=Array.FindIndex(dx,d=>d>1e-8);
        int start=Array.FindIndex(steps,e=>e.AtUs>=reverse);
        int neg=Array.FindIndex(dx,start,d=>d < -1e-8);
        int turn=neg;
        while (turn>=0 && turn+1<dx.Length && !(dx[turn]<-1e-8 && dx[turn+1]<-1e-8)) turn++;
        Check(neg>=0 && turn+1<dx.Length && start>0,"Unconfirmed reversal");
        double follow=Quantile(new[]{160,200,240,280,320}.Select(t=>Cross(t)-begin/1000d-t),.5);
        return ((steps[pos].AtUs-first)/1000d,Cross(6.4)-first/1000d,Cross(32)-first/1000d,follow,
            (steps[neg].AtUs-reverse)/1000d,(steps[turn].AtUs-reverse)/1000d,
            (steps[turn+1].AtUs-reverse)/1000d,Math.Max(0,progress.Skip(start).Max()-progress[start-1]),
            progress.Max(),back);
    }

    private static void Timing()
    {
        using var rows=new Rows("timing");
        foreach (int gain in Gains)
        foreach (int speed in Speeds.Append(500))
        for (int a=0;a<8;a++)
        for (int phase=0;phase<4;phase++)
        foreach (int burst in gain==18 ? Deliveries : new[]{0})
        {
            int begin=40+phase;
            var dir=Unit(a*Math.PI/4);
            double rate=gain*speed/1000d;
            List<Input> path=[Pt(0,default,Contact.Down)];
            for(int t=0;t<=800;t+=8) path.Add(Pt(begin+t,dir*(Math.Min(t,800-t)*speed/1000d)));
            var hold=Deliver([..path,Pt(begin+1100,default,Contact.Up)],burst);
            var lift=Deliver(path.ToArray(),burst);
            lift[^1]=lift[^1] with { Kind=Contact.Up };
            long start=hold[2].ArrivalUs,reverse=hold[52].ArrivalUs;
            long mEnd=0,liftEnd=0;
            foreach (var v in All)
            {
                bool limited=false;
                Point2 previous=default;
                void Observe(ZhqTrackpadDynamics c)
                {
                    if (c.Gliding) return;
                    var velocity=new Point2(c.Velocity.X,c.Velocity.Y);
                    if (Norm(velocity)>=c.Parameters.MaxVelocity-1e-6 ||
                        Norm(velocity-previous)/c.StepDt>=c.Parameters.MaxAcceleration-1e-6) limited=true;
                    previous=velocity;
                }
                var t=v.Apply(hold,gain,Observe);
                var abrupt=v.Apply(lift,gain);
                if (v.Id=="M0") {mEnd=t.CompletedUs.Single();liftEnd=abrupt.CompletedUs.Single();}
                CheckSingle(hold,gain,v,t,mEnd);
                CheckSingle(lift,gain,v,abrupt,liftEnd);
                var m=TimingScores(t,begin*1000L,start,reverse,dir,rate);
                rows.Add(new {gain,speed,angle=a*45,phase,burst,v.Id,limited,m.First,m.Ten,m.Half,m.Follow,
                    m.TurnFirst,m.Turn,m.Confirm,m.OldWay,m.Peak,m.Back,cut=400*rate-m.Peak,
                    hold=Tail(t.Events,hold[^2].ArrivalUs),lift=Tail(abrupt.Events,lift[^1].ArrivalUs),
                    errorHold=Norm(End(t)), errorLift=Norm(End(abrupt)), t.Late});
            }
        }
    }

    private static void Corners()
    {
        using var rows=new Rows("corners");
        foreach (int gain in Gains)
        for (int a=0;a<8;a++)
        {
            var direction=Unit(a*Math.PI/4);
            foreach (int duration in new[]{8,16,40,80})
            {
                List<Input> tap=[Pt(0,default,Contact.Down),Pt(40,default)];
                for(int t=8;t<=2*duration;t+=8)
                    tap.Add(Pt(40+t,direction*(.5*Math.Min(t,2*duration-t)/duration)));
                tap.Add(Pt(40+2*duration+64,default,Contact.Up));
                Inspect("short",duration,tap.ToArray(),direction,direction*(-1),.5,.5);
            }
            foreach (int speed in Speeds)
            {
                foreach (string turn in new[]{"right","fold","fine"})
                {
                    var u=turn=="fold" ? Unit(-Math.PI/6+a*Math.PI/4) : direction;
                    var w=turn=="fold" ? Unit(5*Math.PI/6-.36+a*Math.PI/4) : Normal(u);
                    double length=.16*speed;
                    List<Input> path=[Pt(0,default,Contact.Down),Pt(40,default)];
                    for (int t=8;t<=160;t+=8) path.Add(Pt(40+t,u*(t*speed/1000d)));
                    var pivot=u*length;
                    double returnLength=turn=="fine" ? 2.93 : length*.75;
                    if(turn=="fine")
                    {
                        foreach (var (ms,d) in new (int,double)[]{(16,.10),(40,.24),(225,.42),(248,.7),(320,1.50),(480,2.5),(622,2.93)})
                            path.Add(Pt(200+ms,pivot+w*d));
                    }
                    else for (int t=8;t<=120;t+=8)
                        path.Add(Pt(200+t,pivot+w*(t*speed/1000d)));
                    path.Add(Pt(turn=="fine" ? 930 : 420,pivot+w*returnLength,Contact.Up));
                    Inspect(turn,speed,path.ToArray(),u,w,length,returnLength);
                }
            }
            void Inspect(string type,int setting,Input[] path,Point2 u,Point2 w,double outbound,double inbound)
            {
                long mEnd=0;
                foreach (var v in All)
                {
                    var t=v.Apply(path,gain);
                    if(v.Id=="M0") mEnd=t.CompletedUs.Single();
                    CheckSingle(path,gain,v,t,mEnd);
                    Point2 pos=default, atCorner=default;
                    var pivot=u*(outbound*gain);
                    double closest=Norm(pivot),peak=0;
                    long best=0;
                    foreach(var e in t.Events)
                    {
                        pos+=Delta(e);
                        peak=Math.Max(peak,pos.Dot(u));
                        double d=Norm(pos-pivot);
                        if (d<closest) {closest=d;atCorner=pos;best=e.AtUs;}
                    }
                    rows.Add(new {gain,type,setting,angle=a*45,v.Id,peak,closest,atMs=best/1000.0,
                        second=(pos-atCorner).Dot(w),expected=inbound*gain,first=outbound*gain,
                        error=AxisError(pos-Position(path[^1])*gain)});
                }
            }
        }
    }

    private readonly record struct Station(Point2 Point, Point2 Tangent);

    // Arc length on the unit path is s. The S shape consists of two tangent arcs.
    private static Station At(string route,double s)
    {
        double k=route switch { "arc"=>Math.PI/2,"shallow"=>Math.PI/6,"S"=>Math.PI/2,_=>0 };
        if (k==0)
        {
            var dir=Unit(route switch { "x"=>0,"y"=>Math.PI/2,"ne"=>-Math.PI/4,"se"=>Math.PI/4,
                "oblique"=>.37,_=>throw new ArgumentException(route)});
            return new(dir*s,dir);
        }
        Point2 Arc(double t)=>new(Math.Sin(k*t)/k,(1-Math.Cos(k*t))/k);
        return route=="S" && s>.5
            ? new(Arc(.5)*2-Arc(1-s),Unit(k*(1-s))) : new(Arc(s),Unit(k*s));
    }

    // Work in space, not at equal wall times. Pure waiting must score exactly
    // the same as M0. Intersect the output polyline with the ordered normals.
    private static double[] Sample(Station[] stations,Output[] events,out double back)
    {
        double[] values=new double[stations.Length];
        int i=0;
        back=0;
        Point2 prev=default;
        for(int j=0;j<stations.Length;j++)
        {
            var (p,u)=stations[j];
            while(true)
            {
                if(i>=events.Length) throw new InvalidDataException($"Unreached station {j}");
                var d=Delta(events[i]);
                double along=d.Dot(u), gap=(p-prev).Dot(u);
                if (along>0 && along>=gap-1e-8)
                {
                    Check(gap>=-1e-7,"Ambiguous station order");
                    values[j]=(prev+d*Math.Clamp(gap/along,0,1)-p).Dot(Normal(u));
                    break;
                }
                if (along<0) back-=along;
                prev+=d;
                i++;
            }
        }
        return values;
    }

    private static void TestMetrics()
    {
        Station[] stations=Enumerable.Range(1,9).Select(i=>new Station(new(i,0),new(1,0))).ToArray();
        Output[] path=[new(1,0,3),new(2,6,0),new(3,-1,0),new(4,5,0)];
        var points=Sample(stations,path,out var back);
        Check(Rms(points)==3 && back==1 && Quantile([1,2,3,4],.5)==2.5,"Geometry control");
        foreach(string shape in new[]{"arc","shallow","S"})
        for(int i=1;i<100;i++)
        {
            double s=i/100d;
            var derivative=(At(shape,s+.000001).Point-At(shape,s-.000001).Point)*500000;
            Check(Norm(derivative-At(shape,s).Tangent)<1e-5,"Unit tangent");
        }
        var events=Enumerable.Range(1,800).Select(i=>new Output((i+20)*1000,i>400?-1:1,0)).ToArray();
        var m=TimingScores(new(events,[],0,0,0),0,8000,408000,new(1,0),1);
        Check(m.First==13 && m.Ten==19 && m.Half==44 && m.Follow==20 && m.Turn==13 &&
            m.Confirm==14 && m.OldWay==13 && m.Peak==400,"Latency control");
        Console.WriteLine("PASS normal intersections, arc tangents, quantiles, known latency");
    }

    private static IEnumerable<(string Mode,int Hz,double Amplitude)> Perturbations()
    {
        yield return ("clean",0,0);
        foreach (int hz in new[]{5,10,20,30})
        foreach (double a in new[]{.064,.305,.743}) yield return ("normal",hz,a);
        yield return ("pulse",0,.305);
        yield return ("along",20,.305);
        yield return ("mixed",20,.305);
    }

    private static void Corridors()
    {
        using var rows=new Rows("corridors");
        foreach(int gain in Gains)
        foreach(int speed in Speeds)
        foreach(string route in new[]{"x","y","ne","se","oblique","shallow","arc","S"})
        foreach(int burst in gain==18 ? Deliveries : new[]{0})
        {
            double length=speed*.8;
            var stations=Enumerable.Range(0,257).Select(i=>At(route,.05+.90*i/256))
                .Select(s=>s with {Point=s.Point*(length*gain)}).ToArray();
            Dictionary<string,double[]> clean=[];
            foreach(var (mode,hz,amplitude) in Perturbations())
            {
                List<Input> path=[Pt(0,default,Contact.Down)];
                for(int ms=0;ms<=800;ms+=8)
                {
                    var (p,u)=At(route,ms/800d);
                    double wave=ms==800 ? 0 : amplitude*Math.Sin(2*Math.PI*hz*ms/1000);
                    double lateral=mode switch { "pulse"=>ms==400 ? amplitude : 0, "along"=>0, _=>wave };
                    double forward=mode=="along" ? wave : mode=="mixed" ? amplitude*Math.Sin(2*Math.PI*10*ms/1000) : 0;
                    path.Add(Pt(40+ms,p*length+Normal(u)*lateral+u*forward));
                }
                path.Add(Pt(1140,Position(path[^1]),Contact.Up));
                var inputs=Deliver(path.ToArray(),burst);
                long mEnd=0;
                double[]? reference=null;
                Output[]? baseline=null;
                foreach(var v in All)
                {
                    var t=v.Apply(inputs,gain);
                    if(v.Id=="M0") {mEnd=t.CompletedUs.Single();baseline=t.Events;}
                    CheckSingle(inputs,gain,v,t,mEnd);
                    var deviations=Sample(stations,t.Events,out var back);
                    reference??=deviations;
                    if (mode=="clean") clean.Add(v.Id,deviations);
                    if (v.Shape?.Shape==Shape.Delay)
                    {
                        Check(deviations.SequenceEqual(reference) && t.Events.Length==baseline!.Length,
                            "Pure waiting changed geometry");
                        for(int i=0;i<t.Events.Length;i++)
                        {
                            var e=baseline![i];
                            Check(t.Events[i]==(e with {AtUs=e.AtUs+v.Wait*1000L}),"Waiting control timing");
                        }
                    }
                    var abs=deviations.Select(Math.Abs).ToArray();
                    int exits=0;
                    for (int i=0;i<abs.Length;i++) if (abs[i]>2 && (i==0 || abs[i-1]<=2)) exits++;
                    rows.Add(new {gain,speed,route,burst,mode,hz,amplitude,v.Id,rms=Rms(deviations),
                        paired=Rms(deviations.Zip(clean[v.Id],(x,y)=>x-y)),p95=Quantile(abs,.95),
                        max=abs.Max(),bias=deviations.Average(),exits,back,t.Late});
                }
            }
        }
    }
}
