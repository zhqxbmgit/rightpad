namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private static Input[] OutAndBack(int begin,Point2 u,int speed,bool slow=false,bool offset=false)
    {
        List<Input> path=[Pt(0,default,Contact.Down)];
        for(int t=0;t<=800;t+=8)
        {
            double units=Math.Min(t,800-t);
            if (slow && t>720) units+=Math.Pow(t-720,2)/160;
            var p=u*(units*speed/1000d);
            if (offset && t is 8 or 16) p+=Normal(u)*.305;
            path.Add(Pt(begin+t,p));
        }
        path.Add(Pt(begin+1100,Position(path[^1]),Contact.Up));
        return path.ToArray();
    }

    private static int CAlignment()
    {
        var c=Paths7.Single(v=>v.C);
        List<double> times=[];
        foreach(int speed in Speeds)
        for(int a=0;a<8;a++)
        for(int phase=0;phase<4;phase++)
        {
            var u=Unit(a*Math.PI/4);
            var p=OutAndBack(40+phase,u,speed);
            var t=c.Play(p,15,out bool limited);
            if (!limited) times.Add(TimingScores(t,p[1].ArrivalUs,p[2].ArrivalUs,p[52].ArrivalUs,u,
                15*speed/1000d).Follow);
        }
        return (int)Math.Round(Quantile(times,.5));
    }

    private static (double Side,double Wrong,double Half) Start7(Trace t,Point2 u,double rate,long first)
    {
        Point2 p=default;
        double side=0,wrong=0;
        foreach (var e in t.Events)
        {
            p+=Delta(e);
            side=Math.Max(side,Math.Abs(p.Dot(Normal(u))));
            wrong=Math.Max(wrong,-p.Dot(u));
            if(p.Dot(u)>=32*rate-1e-8) return (side,wrong,(e.AtUs-first)/1000d);
        }
        throw new InvalidDataException("Missing half-distance marker");
    }

    private static int Timing7()
    {
        using var rows=new Rows("timing");
        List<double> times=[];
        foreach(var (gain,burst) in Conditions())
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
            foreach(var v in Paths7)
            {
                var h=v.Play(hold,gain,out var limited);
                var l=v.Play(lift,gain,out var limitLift);
                var b=v.Play(brake,gain,out var limitBrake);
                var s=v.Play(skew,gain,out var limitSkew);
                var m=TimingScores(h,begin*1000L,hold[2].ArrivalUs,hold[52].ArrivalUs,dir,rate);
                if (v.C && !limited && gain==15 && speed!=500 && burst==0) times.Add(m.Follow);
                var clean=Start7(h,dir,rate,hold[2].ArrivalUs);
                var start=Start7(s,dir,rate,skew[2].ArrivalUs);
                rows.Add(new {gain,burst,speed,angle=a*45,phase,v.Id,limited,limitLift,limitBrake,limitSkew,
                    m.First,m.Ten,m.Half,m.Follow,m.TurnFirst,m.Turn,m.Confirm,m.OldWay,m.Back,m.Peak,
                    cleanSide=clean.Side,start.Side,start.Wrong,skewHalf=start.Half,
                    hold=Residual(h.Events,hold[^2].ArrivalUs),lift=Residual(l.Events,lift[^1].ArrivalUs),
                    brake=Residual(b.Events,brake[^2].ArrivalUs),h.Late,
                    errorHold=Norm(End(h)),errorLift=Norm(End(l)),errorBrake=Norm(End(b)-Position(brake[^1])*gain)});
            }
        }
        return (int)Math.Round(Quantile(times,.5));
    }

    private static void Turns7()
    {
        using var rows=new Rows("corners");
        foreach(int gain in new[]{15,18})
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
                foreach(var v in Paths7)
                {
                    var t=v.Play(path,gain,out var limited);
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
}
