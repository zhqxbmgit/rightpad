namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    // P7/Paths.cs is outside the A-P5 test target. Keep its interpolation here.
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

    // Identical route generator and ordered normal intersections to P15.
    private static void Routes6()
    {
        const int gain=15;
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
                object Score(string id,Output[] events,bool limited)
                {
                    var deviation=Sample(stations,events,out double back);
                    if(mode=="clean")
                    {
                        double us=PassAt(events,At(route,.8),counts)-PassAt(events,At(route,.2),counts);
                        Check(us>0,"rate");
                        clean.Add(id,(deviation,counts*.6e6/us,limited));
                    }
                    var baseline=clean[id];
                    var abs=deviation.Select(Math.Abs).ToArray();
                    return new {limited,rate=baseline.Rate,cleanLimited=baseline.Limited,
                        rms=Rms(deviation),paired=Rms(deviation.Zip(baseline.Clean,(x,y)=>x-y)),
                        p95=Quantile(abs,.95),max=abs.Max(),bias=deviation.Average(),back};
                }
                Capture6("route",new{speed,burst,route,mode,hz,amplitude},inputs,m0:true,evaluate:Score);
            }
        }
        Console.WriteLine("PASS P15 spatial fixtures");
    }

    private static void Micro6()
    {
        // P16 translations, including its unsnapped sin/cos at cardinal headings.
        foreach(int speed in new[]{40,100,220})
        for(int a=0;a<8;a++)
        for(int index=0;index<20;index++)
        foreach(double size in new[]{.25,.5,1,2.93})
        foreach(int rest in size==.25 ? new[]{-1,0,40,80} : new[]{-1})
        {
            // Move the plateau by [0,0.95] count per active axis, with exact P15 fixtures at index 0.
            double radians=a*Math.PI/4;
            Point2 u=new(Math.Cos(radians),Math.Sin(radians));
            double offset=index/20d/15/Math.Max(Math.Abs(u.X),Math.Abs(u.Y));
            List<Input> input=[Pt(0,default,Contact.Down)];
            for(int t=8;t<=320;t+=8) input.Add(Pt(t,u*(speed*t/1000d+offset*t/320)));
            var origin=Position(input[^1]);
            input.Add(Pt(620,origin));
            for(int t=8;t<=40;t+=8) input.Add(Pt(620+t,origin-u*(size*t/40)));
            var target=Position(input[^1]);
            if(rest>=0)
            {
                if(rest!=0) input.Add(Pt(660+rest,target));
                for(int t=8;t<=40;t+=8) input.Add(Pt(660+rest+t,target+(origin-target)*(t/40d)));
            }
            input.Add(Pt((int)(input[^1].StampUs/1000)+300,Position(input[^1]),Contact.Up));
            Capture6("micro",new{speed,axis=a,index,size,rest,u,w=u*(-1),pivot=620},input.ToArray(),m0:true);
        }
        Console.WriteLine("PASS P16 translated returns");
    }

    private static void Shapes6()
    {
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
                Capture6("shape",new{type,setting,axis=a,u,w,outbound,inbound},path,m0:true);
            }
        }
        foreach(int speed in Speeds)
        for(int axis=0;axis<8;axis++)
        foreach(double size in new[]{.25,.5,1,2.93})
        foreach(bool normal in new[]{false,true})
        foreach(int rest in new[]{0,300})
        foreach(bool lift in new[]{false,true})
        {
            var u=Unit(axis*Math.PI/4);
            var w=normal?Normal(u):u*(-1);
            int pivot=320+rest;
            List<Input> path=[Pt(0,default,Contact.Down)];
            for(int t=8;t<=320;t+=8) path.Add(Pt(t,u*(speed*t/1000d)));
            Point2 turn=Position(path[^1]);
            if(rest>0) path.Add(Pt(pivot,turn));
            for(int t=8;t<=40;t+=8) path.Add(Pt(pivot+t,turn+w*(size*t/40)));
            if(lift) path[^1]=path[^1] with {Kind=Contact.Up};
            else path.Add(Pt(pivot+340,Position(path[^1]),Contact.Up));
            var input=path.ToArray();
            Capture6("adjust",new{speed,axis,size,normal,rest,lift,u,w,pivot},input,release:lift);
        }
        foreach(int sign in new[]{-1,1})
        foreach(string type in new[]{"zero","resume","multiple","sparseVertical"})
        {
            Point2 u=new(sign,0),v=new(0,sign);
            List<Input> path=[Pt(0,default,Contact.Down),Pt(40,default)];
            for(int ms=8;ms<=320;ms+=8)path.Add(Pt(40+ms,u*(type=="zero"?0:ms*.1)));
            Point2 origin=Position(path[^1]);
            if(type=="resume" || type=="multiple")
            {
                double total=0;
                int start=660;
                foreach(double change in type=="resume"?new[]{12.0}:new[]{-.25,.5,-1,.25,-.5,2.93})
                {
                    path.Add(Pt(start,origin+u*total));
                    for(int t=8;t<=40;t+=8)path.Add(Pt(start+t,origin+u*(total+change*t/40)));
                    total+=change; start+=340;
                }
            }
            if(type=="sparseVertical")
                foreach(var (time,d) in new (int,double)[]{(16,.10),(40,.24),(225,.42),(248,.7),(320,1.50),(480,2.5),(622,2.93)})
                    path.Add(Pt(360+time,origin+v*d));
            path.Add(Pt((int)(path[^1].StampUs/1000)+800,Position(path[^1]),Contact.Up));
            Capture6("extra",new{type,sign},path.ToArray());
        }
        Console.WriteLine("PASS P15 shapes, repeated adjustments, stationary and restart");
    }
}
