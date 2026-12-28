namespace Rightpad.Receiver.Tests.MStudy;

// P7 fixtures and fields retained for paired comparisons. A contributes only held
// synthetic traces, never glide, full endpoint tests or measured user inputs.
internal static partial class Screening
{
    private static object Tail15(Output[] events,long from)
    {
        var tail=Residual(events,from);
        double After(long ms)=>events.Where(e=>e.AtUs>from+ms*1000).Sum(e=>Norm(Delta(e)));
        return new {tail.Distance,tail.Net,tail.T90,tail.Last,tail.MaxStep,
            t16=After(16),t32=After(32),t48=After(48)};
    }

    private static void Timing15(Path15[] methods)
    {
        using var rows=new Rows("timing");
        List<double> times=[];
        const int gain=Gain15;
        foreach(int burst in Deliveries)
        foreach(int speed in Speeds.Append(500))
        for(int a=0;a<8;a++)
        for(int phase=0;phase<4;phase++)
        {
            int begin=40+phase;
            var dir=Unit(a*Math.PI/4);
            double rate=gain*speed/1000d;
            var hold=Deliver(OutAndBack(begin,dir,speed),burst);
            var lift=hold[..^1];
            lift[^1]=lift[^1] with {Kind=Contact.Up};
            var brake=Deliver(OutAndBack(begin,dir,speed,slow:true),burst);
            var skew=Deliver(OutAndBack(begin,dir,speed,offset:true),burst);
            foreach(var v in methods)
            {
                var h=v.Play(hold,out var limited);
                bool limitLift=false;
                var l=v.Probe==null ? v.Play(lift,out limitLift) : null;
                var b=v.Play(brake,out var limitBrake);
                var s=v.Play(skew,out var limitSkew);
                var m=TimingScores(h,begin*1000L,hold[2].ArrivalUs,hold[52].ArrivalUs,dir,rate);
                if (v.C && !limited && gain==15 && speed!=500 && burst==0) times.Add(m.Follow);
                var clean=Start7(h,dir,rate,hold[2].ArrivalUs);
                var start=Start7(s,dir,rate,skew[2].ArrivalUs);
                rows.Add(new {gain,burst,speed,angle=a*45,phase,v.Id,limited,limitLift,limitBrake,limitSkew,
                    m.First,m.Ten,m.Half,m.Follow,m.TurnFirst,m.Turn,m.Confirm,m.OldWay,m.Back,m.Peak,
                    cleanSide=clean.Side,start.Side,start.Wrong,skewHalf=start.Half,
                    firstIdeal=m.First+hold[2].ArrivalUs/1000d-begin,
                    halfIdeal=m.Half+hold[2].ArrivalUs/1000d-begin,
                    turnIdeal=m.Turn+hold[52].ArrivalUs/1000d-begin-400,
                    hold=Tail15(h.Events,hold[^2].ArrivalUs),lift=l==null?null:Tail15(l.Events,lift[^1].ArrivalUs),
                    brake=Tail15(b.Events,brake[^2].ArrivalUs),late=v.Probe==null?(long?)h.Late:null,
                    errorHold=Norm(End(h)),errorLift=l==null?(double?)null:Norm(End(l)),errorBrake=Norm(End(b)-Position(brake[^1])*gain)});
            }
        }
        Check(times.Count==96 && Quantile(times,.5)==50,"Changed C alignment");
    }

    private static void Turns15()
    {
        using var rows=new Rows("corners");
        const int gain=Gain15;
        for(int a=0;a<8;a++)
        {
            var direction=Unit(a*Math.PI/4);
            foreach(int duration in new[]{8,16,40,80})
            {
                List<Input> tap=[Pt(0,default,Contact.Down),Pt(40,default)];
                for(int t=8;t<=2*duration;t+=8)
                    tap.Add(Pt(40+t,direction*(.5*Math.Min(t,2*duration-t)/duration)));
                tap.Add(Pt(40+2*duration+64,default,Contact.Up));
                Inspect("short",duration,tap.ToArray(),direction,direction*(-1),.5,.5);
            }
            Inspect("trim",0,[Pt(0,default,Contact.Down),Pt(40,default),
                Pt(48,direction*.25),Pt(180,direction*.25,Contact.Up)],direction,direction,.25,0);
            foreach(int speed in Speeds)
            foreach(string turn in new[]{"right","fold","fine"})
            {
                var u=turn=="fold"?Unit(-Math.PI/6+a*Math.PI/4):direction;
                var w=turn=="fold"?Unit(5*Math.PI/6-.36+a*Math.PI/4):Normal(u);
                double length=.16*speed;
                List<Input> path=[Pt(0,default,Contact.Down),Pt(40,default)];
                for(int t=8;t<=160;t+=8) path.Add(Pt(40+t,u*(t*speed/1000d)));
                var pivot=u*length;
                double second=turn=="fine"?2.93:length*.75;
                if(turn=="fine")
                {
                    foreach(var (ms,d) in new (int,double)[]{(16,.10),(40,.24),(225,.42),(248,.7),(320,1.50),(480,2.5),(622,2.93)})
                        path.Add(Pt(200+ms,pivot+w*d));
                }
                else for (int t=8;t<=120;t+=8) path.Add(Pt(200+t,pivot+w*(t*speed/1000d)));
                path.Add(Pt(turn=="fine"?930:420,pivot+w*second,Contact.Up));
                Inspect(turn,speed,path.ToArray(),u,w,length,second);
            }
            void Inspect(string type,int setting,Input[] path,Point2 u,Point2 w,double outbound,double inbound)
            {
                foreach(var v in Complete15)
                {
                    var t=v.Play(path,out var limited);
                    Point2 pos=default, closestPoint=default;
                    var pivot=u*(outbound*gain);
                    double closest=Norm(pivot),peak=0,earlyFine=0;
                    bool returning=false;
                    foreach(var e in t.Events)
                    {
                        pos+=Delta(e);
                        peak=Math.Max(peak,pos.Dot(u));
                        double d=Norm(pos-pivot);
                        if (d<closest) {closest=d;closestPoint=pos;}
                        if (e.AtUs>=200000 && Delta(e).Dot(w)>.001) returning=true;
                        if (e.AtUs<425000) earlyFine=pos.Dot(w);
                    }
                    rows.Add(new {gain,type,setting,angle=a*45,v.Id,limited,peak,closest,
                        second=(pos-closestPoint).Dot(w),expected=inbound*gain,first=outbound*gain,
                        earlyFine,returning,error=AxisError(pos-Position(path[^1])*gain)});
                }
            }
        }
    }

    private static void Routes15(Path15[] methods)
    {
        using var rows=new Rows("corridors");
        const int gain=Gain15;
        foreach(int burst in Deliveries)
        foreach(int speed in Speeds)
        foreach(string route in new[]{"x","y","ne","se","oblique","shallow","arc","S"})
        {
            double length=speed*.8,counts=length*gain;
            var stations=Enumerable.Range(0,257).Select(i=>At(route,.05+.9*i/256))
                .Select(s=>s with {Point=s.Point*counts}).ToArray();
            Dictionary<string,(double[] Clean,double Rate,bool Limited)> clean=[];
            var modes=Perturbations().Concat(new[]{.064,.305,.743}.Select(a=>("normal",15,a)));
            foreach(var (mode,hz,amplitude) in modes)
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
                foreach(var v in methods)
                {
                    var t=v.Play(inputs,out var limited);
                    var deviation=Sample(stations,t.Events,out var back);
                    if (mode=="clean")
                    {
                        double us=PassAt(t.Events,At(route,.8),counts)-PassAt(t.Events,At(route,.2),counts);
                        Check(us>0,"Non-monotone speed markers");
                        clean.Add(v.Id,(deviation,counts*.6e6/us,limited));
                    }
                    var baseline=clean[v.Id];
                    var abs=deviation.Select(Math.Abs).ToArray();
                    int exits=0;
                    for (int i=0;i<abs.Length;i++) if(abs[i]>2 && (i==0 || abs[i-1]<=2)) exits++;
                    rows.Add(new {gain,burst,speed,route,mode,hz,amplitude,v.Id,limited,
                        rate=baseline.Rate,cleanLimited=baseline.Limited,rms=Rms(deviation),
                        paired=Rms(deviation.Zip(baseline.Clean,(x,y)=>x-y)),p95=Quantile(abs,.95),
                        max=abs.Max(),bias=deviation.Average(),exits,back,late=v.Probe==null?(long?)t.Late:null});
                }
            }
        }
    }

    private static void Archive15(bool confirm,Path15[] methods)
    {
        using var history=new Rows("observed");
        using var tasks=new Rows("tasks");
        using var strokes=new Rows("strokes");
        foreach(var a in Archives.Where(a=>(a.Round is 3 or 4 or 6)==confirm))
        foreach(var data in ReadRound(a))
        {
            string key=$"{a.Round}-{data.Number:D2}";
            var raw=ConvertPath(data);
            history.Add(History(key,data,raw));
            Window[] windows=Windows(raw);
            const int gain=Gain15;
            foreach(int burst in Deliveries)
            {
                var path=Deliver(raw,burst);
                foreach(var v in methods)
                {
                    var trace=v.Play(path,out _,single:false);
                    var line=Timeline(trace);
                    int align=v.Align;
                    long lag=align*1000L;
                    Point2 Q(int index)=>Read(line,path[index].StampUs+lag);
                    double? Local(int shift)
                    {
                        Point2 AtIndex(int i)=>Read(line,path[i].StampUs+lag+shift*1000L);
                        var offsets=windows.Select(w=>(AtIndex(w.Middle)-AtIndex(w.Left)*(1-w.Fraction)
                            -AtIndex(w.Right)*w.Fraction).Dot(w.Normal)).ToArray();
                        return offsets.Length<3?null:Rms(offsets);
                    }
                    tasks.Add(new {key,gain,burst,v.Id,n=windows.Length,align,
                        local=Local(0),early=Local(-4),later=Local(4),trace.Late,trace.Missed,
                        trace.Duplicates,contacts=data.Contacts,chains=trace.CompletedUs.Length,
                        lastLift=Tail15(trace.Events,path[^1].ArrivalUs),events=trace.Events.Length,
                        dx=line[^1].X,dy=line[^1].Y,signature=Digest(trace)});
                    if (trace.CompletedUs.Length!=data.Contacts) continue;
                    int first=0,contact=0;
                    for(int j=0;j<path.Length;j++)
                    {
                        if(path[j].Kind==Contact.Down) {first=j;continue;}
                        if(path[j].Kind!=Contact.Up) continue;
                        int last=j;
                        while(last>first && Position(path[last])==Position(path[last-1])) last--;
                        long start=path[first].ArrivalUs, end=trace.CompletedUs[contact++];
                        var events=trace.Events.Where(e=>e.AtUs>=start && e.AtUs<=end).ToArray();
                        var target=(Position(path[j])-Position(path[first]))*gain;
                        Point2 pos=default;
                        double px=0,py=0,nx=0,ny=0,maxStep=0;
                        foreach(var e in events)
                        {
                            pos+=Delta(e);
                            px=Math.Max(px,pos.X); py=Math.Max(py,pos.Y);
                            nx=Math.Min(nx,pos.X); ny=Math.Min(ny,pos.Y);
                            maxStep=Math.Max(maxStep,Norm(Delta(e)));
                        }
                        double err=AxisError(pos-target);
                        if(!v.C) Check(err<1,$"{key} {v.Id} endpoint {contact} {err}");
                        int k=last;
                        while(k>first && path[k-1].X==path[last].X) k--;
                        var aligned=Q(k)-Read(line,start-1);
                        strokes.Add(new {key,contact,gain,burst,v.Id,dx=pos.X,dy=pos.Y,err,px,py,nx,ny,
                            maxStep,hold=Tail15(events,path[last].ArrivalUs),lift=Tail15(events,path[j].ArrivalUs),
                            wait=(path[j].StampUs-path[last].StampUs)/1000d,
                            untilClear=(end-path[j].ArrivalUs)/1000d,
                            tailRaw=(path[last].Y-path[k].Y)*gain,tailX=pos.X-aligned.X,tailY=pos.Y-aligned.Y,
                            afterX=events.Where(e=>e.AtUs>path[k].StampUs+lag).Sum(e=>Math.Abs(e.X))});
                    }
                }
            }
        }
    }
}
