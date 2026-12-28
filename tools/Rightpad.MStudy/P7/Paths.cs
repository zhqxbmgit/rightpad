namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private static double PassAt(Output[] output,Station s,double length)
    {
        Point2 p=default;
        long previous=0;
        foreach(var e in output)
        {
            double gap=(s.Point*length-p).Dot(s.Tangent), step=Delta(e).Dot(s.Tangent);
            if (step>0 && step>=gap-1e-8)
                return previous+(e.AtUs-previous)*Math.Clamp(gap/step,0,1);
            p+=Delta(e);
            previous=e.AtUs;
        }
        throw new InvalidDataException("Clean route missed a speed marker");
    }

    private static void Routes7()
    {
        using var rows=new Rows("corridors");
        foreach(var (gain,burst) in Conditions())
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
                foreach(var v in Paths7)
                {
                    var t=v.Play(inputs,gain,out var limited);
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
                        max=abs.Max(),bias=deviation.Average(),exits,back,t.Late});
                }
            }
        }
    }

    private static int Shift(Path7 v,int cShift)
    {
        if (v.C) return cShift;
        if (v.Spec is not Candidate spec) return v.Id=="M0" ? 8 : 20;
        if (spec.Discrete)
        {
            var model=new HeldFollower(spec.TauMs,1,false,false,false);
            double area=0,moment=0;
            for(int i=0;i<=spec.WindowMs;i++)
            {
                double w=model.Step(i==0?new(1,0):default).X;
                area+=w;
                moment+=i*w;
            }
            return 8+(int)Math.Round(moment/area);
        }
        double r=spec.WindowMs/(double)spec.TauMs;
        return 8+(int)Math.Round(spec.TauMs*(2-r*r/(Math.Exp(r)-1-r)));
    }

    private static void Archive7(bool confirm,Path7[] methods,int cShift)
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
            foreach(var (gain,burst) in Conditions())
            {
                var path=Deliver(raw,burst);
                foreach(var v in methods)
                {
                    var trace=v.Play(path,gain,out _,single:false);
                    var line=Timeline(trace);
                    int align=Shift(v,cShift);
                    long lag=align*1000L;
                    Point2 Q(int index)=>Read(line,path[index].StampUs+lag);
                    var deviations=windows.Select(w=>
                        (Q(w.Middle)-Q(w.Left)*(1-w.Fraction)-Q(w.Right)*w.Fraction).Dot(w.Normal)).ToArray();
                    tasks.Add(new {key,gain,burst,v.Id,n=deviations.Length,align,
                        local=deviations.Length<3?(double?)null:Rms(deviations),trace.Late,trace.Missed,
                        trace.Duplicates,contacts=data.Contacts,chains=trace.CompletedUs.Length,
                        lastLift=Residual(trace.Events,path[^1].ArrivalUs),events=trace.Events.Length,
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
                            maxStep,hold=Residual(events,path[last].ArrivalUs),lift=Residual(events,path[j].ArrivalUs),
                            wait=(path[j].ArrivalUs-path[last].ArrivalUs)/1000d,
                            tailRaw=(path[last].Y-path[k].Y)*gain,tailX=pos.X-aligned.X,tailY=pos.Y-aligned.Y,
                            afterX=events.Where(e=>e.AtUs>path[k].StampUs+lag).Sum(e=>Math.Abs(e.X))});
                    }
                }
            }
        }
    }
}
