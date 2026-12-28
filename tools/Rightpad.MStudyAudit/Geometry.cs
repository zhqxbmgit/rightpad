namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    // Project absolute integer output points into the coordinate frame of
    // each station. Crossing times interpolate the two surrounding events.
    private static (double side,double us,long discrete) Intersect8(
        Station frame,Point2[] pos,long[] time,ref int cursor)
    {
        var a=frame.Tangent;
        while(cursor<pos.Length)
        {
            var left=pos[cursor-1]-frame.Point;
            var right=pos[cursor]-frame.Point;
            double l=left.Dot(a),r=right.Dot(a);
            if(r>l && r>=-1e-8 && l<=1e-7)
            {
                double part=Math.Clamp(-l/(r-l),0,1);
                var p=left*(1-part)+right*part;
                return (p.Y*a.X-p.X*a.Y,time[cursor-1]*(1-part)+time[cursor]*part,time[cursor]);
            }
            cursor++;
        }
        throw new InvalidDataException("No directed intersection");
    }

    private static void AuditGeometry()
    {
        using var results=new Rows("spatial8");
        foreach(int speed in Speeds)
        foreach(string route in new[]{"x","y","ne","se","oblique","shallow","arc","S"})
        {
            double length=speed*.8;
            Station Frame(double fraction)
            {
                var (p,a)=At(route,fraction);
                return new(p*(length*Gain8),a);
            }
            var planes=Enumerable.Range(0,257).Select(i=>Frame(.05+.9*i/256)).ToArray();
            Dictionary<string,(double[] raw,double rate,double stepped)> control=[];
            foreach(int hz in new[]{0,5,10,15,20,30})
            foreach(double amplitude in hz==0?new[]{0d}:new[]{.064,.305,.743})
            {
                List<Input> samples=[Pt(0,default,Contact.Down)];
                for(int t=0;t<=800;t+=8)
                {
                    var (p,a)=At(route,t/800d);
                    double wave=t==800?0:Math.Sin(2*Math.PI*hz*t/1000)*amplitude;
                    samples.Add(Pt(t+40,p*length+Normal(a)*wave));
                }
                samples.Add(Pt(1140,Position(samples[^1]),Contact.Up));
                foreach(string Id in Field8)
                {
                    var events=Run8(Id,samples.ToArray(),out bool limited).Events;
                    Point2[] pos=new Point2[events.Length+1];
                    long[] time=new long[pos.Length];
                    for(int i=1;i<pos.Length;i++)
                    {
                        pos[i]=pos[i-1]+Delta(events[i-1]);
                        time[i]=events[i-1].AtUs;
                    }
                    int cursor=1;
                    var offsets=new double[planes.Length];
                    for(int j=0;j<planes.Length;j++)
                        offsets[j]=Intersect8(planes[j],pos,time,ref cursor).side;
                    if(hz==0)
                    {
                        int k=1;
                        var start=Intersect8(Frame(.2),pos,time,ref k);
                        var finish=Intersect8(Frame(.8),pos,time,ref k);
                        double distance=length*Gain8*.6e6;
                        control[Id]=(offsets,distance/(finish.us-start.us),distance/(finish.discrete-start.discrete));
                    }
                    var baseline=control[Id];
                    double Square(double x)=>x*x;
                    results.Add(new {speed,route,hz,amplitude,Id,limited,baseline.rate,baseline.stepped,
                        rms=Math.Sqrt(offsets.Average(Square)),
                        paired=Math.Sqrt(offsets.Zip(baseline.raw,(x,y)=>Square(x-y)).Average())});
                }
            }
        }
    }

    private static void AuditTurns()
    {
        using var results=new Rows("turns8");
        for(int i=0;i<8;i++)
        {
            int angle=i*45;
            double rotation=i*Math.PI/4;
            var dir=Unit(rotation);
            void Inspect(string type,int setting,List<Input> samples,Point2 before,Point2 after,double length)
            {
                var pivot=before*(length*Gain8);
                foreach(string Id in Field8)
                {
                    var trace=Run8(Id,samples.ToArray(),out _);
                    Point2 position=default;
                    var points=trace.Events.Select(e=>position+=Delta(e)).Prepend(default).ToArray();
                    var nearest=points.MinBy(p=>Norm(p-pivot));
                    double peak=points.Max(p=>p.Dot(before));
                    bool returning=trace.Events.Any(e=>e.AtUs>=200000 && Delta(e).Dot(after)>.001);
                    results.Add(new {angle,Id,type,setting,peak,returning,closest=Norm(nearest-pivot),
                        second=(points[^1]-nearest).Dot(after),
                        error=AxisError(points[^1]-Position(samples[^1])*Gain8)});
                }
            }
            foreach(int ms in new[]{8,16,40,80})
            {
                List<Input> roundtrip=[Pt(0,default,Contact.Down),Pt(40,default)];
                for(int t=8;t<=ms*2;t+=8)
                    roundtrip.Add(Pt(40+t,dir*(.5*(ms-Math.Abs(t-ms))/ms)));
                roundtrip.Add(Pt(104+ms*2,default,Contact.Up));
                Inspect("short",ms,roundtrip,dir,dir*(-1),.5);
            }
            Inspect("trim",0,[Pt(0,default,Contact.Down),Pt(40,default),Pt(48,dir*.25),
                Pt(180,dir*.25,Contact.Up)],dir,dir,.25);
            foreach(int speed in Speeds)
            foreach(string kind in new[]{"right","fold","fine"})
            {
                var before=kind=="fold"?Unit(rotation-Math.PI/6):dir;
                var after=kind=="fold"?Unit(5*Math.PI/6-.36+rotation):Normal(dir);
                double length=.16*speed;
                List<Input> samples=[Pt(0,default,Contact.Down)];
                for(int t=0;t<=160;t+=8) samples.Add(Pt(40+t,before*(t*speed/1000d)));
                var corner=before*length;
                if(kind=="fine")
                {
                    foreach(var (ms,d) in new[]{(16,.1),(40,.24),(225,.42),(248,.7),(320,1.5),(480,2.5),(622,2.93)})
                        samples.Add(Pt(200+ms,corner+after*d));
                }
                else for(int t=8;t<=120;t+=8) samples.Add(Pt(200+t,corner+after*(t*speed/1000d)));
                samples.Add(Pt(kind=="fine"?930:420,corner+after*(kind=="fine"?2.93:length*.75),Contact.Up));
                Inspect(kind,speed,samples,before,after,length);
            }
        }
    }
}
