namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private static void Corrections15()
    {
        using var rows=new Rows("corrections");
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
            long start=pivot*1000L;
            List<Input> path=[Pt(0,default,Contact.Down)];
            for(int t=8;t<=320;t+=8) path.Add(Pt(t,u*(speed*t/1000d)));
            Point2 turn=Position(path[^1]);
            if(rest>0) path.Add(Pt(pivot,turn));
            for(int t=8;t<=40;t+=8) path.Add(Pt(pivot+t,turn+w*(size*t/40)));
            if(lift) path[^1]=path[^1] with {Kind=Contact.Up};
            else path.Add(Pt(pivot+340,Position(path[^1]),Contact.Up));
            var input=path.ToArray();
            double goal=(Position(path[^1])-turn).Dot(w)*Gain15;
            foreach(var v in Complete15)
            {
                var trace=v.Play(input,out bool limited);
                Point2 pos=default;
                foreach(var e in trace.Events.Where(o=>o.AtUs<start)) pos+=Delta(e);
                Point2 origin=pos;
                double Project()=>(pos-turn*Gain15).Dot(w);
                double before=Project(),peak=before,oldWay=0;
                long? first=null,reach=null;
                foreach(var e in trace.Events.Where(o=>o.AtUs>=start))
                {
                    var d=Delta(e);
                    pos+=d;
                    if(d.Dot(w)>1e-8) first??=e.AtUs;
                    if(Project()>=goal-1e-8) reach??=e.AtUs;
                    peak=Math.Max(peak,Project());
                    oldWay=Math.Max(oldWay,(pos-origin).Dot(u));
                }
                bool already=before>=goal-1e-8;
                double? shortfall=already || reach!=null ? null : goal-peak;
                double? overshoot=already || reach==null ? null : Math.Max(0,peak-goal);
                Check((already?1:0)+(shortfall.HasValue?1:0)+(overshoot.HasValue?1:0)==1,"correction class");
                var error=pos-Position(path[^1])*Gain15;
                rows.Add(new {v.Id,speed,angle=axis*45,size,normal,rest,lift,limited,goal,before,already,
                    shortfall,overshoot,oldWay,firstIdeal=(first-start)/1000d,first=(first-start-8000)/1000d,
                    reachMs=already?null:(reach-start)/1000d,final=Project()-goal,axisError=AxisError(error),
                    crossError=error.Dot(Normal(w)),last=Tail15(trace.Events,path[^1].ArrivalUs)});
            }
        }
    }

    private static void Clicks15()
    {
        using var rows=new Rows("clicks");
        using var faults=new Rows("interruptions");
        foreach(int speed in Speeds)
        for(int axis=0;axis<8;axis++)
        {
            Point2 u=Unit(axis*Math.PI/4);
            List<Input> move=[Pt(0,default,Contact.Down)];
            for(int t=8;t<=320;t+=8) move.Add(Pt(t,u*(speed*t/1000d),t==320?Contact.Up:Contact.Move));
            var landing=new Point2(100,100);
            foreach(var v in Complete15)
            {
                var plain=v.Play(move.ToArray(),out var limited);
                foreach(int gap in new[]{8,32,64,160})
                {
                    Input[] input=[..move,Pt(320+gap,landing,Contact.Down),Pt(368+gap,landing,Contact.Up)];
                    long now=0,press=-1,release=-1;
                    void NoDrag()=>throw new InvalidDataException("unexpected drag");
                    var gesture=new GestureProcessor((int hold)=>{press=now;release=now+hold*1000L;},
                        new RuntimeSettings(15,15,300,8,25),NoDrag,NoDrag);
                    var trace=Replay14.Play(input,v.Fir,cinematic:v.C,
                        gesture:(packet,at)=>{now=at;gesture.Process(packet,300,8,25,130);});
                    Check(gesture.ClicksTriggered==1 && press==input[^1].ArrivalUs && release-press==25000,"tap clock");
                    var overlap=trace.Events.Where(e=>e.AtUs>=press && e.AtUs<release).ToArray();
                    bool same=trace.Events.SequenceEqual(plain.Events);
                    if(!v.C) Check(same,"tap changed M displacement");
                    rows.Add(new {v.Id,speed,angle=axis*45,gap,limited,press,release,same,
                        length=overlap.Sum(e=>Norm(Delta(e))),inside=overlap.Where(e=>e.AtUs>press).Sum(e=>Norm(Delta(e))),
                        after=trace.Events.Where(e=>e.AtUs>=release).Sum(e=>Norm(Delta(e))),
                        error=AxisError(End(trace)-Position(move[^1])*Gain15)});
                }
                foreach(int gap in new[]{4,24,80})
                {
                    Input[] input=[..move,Pt(320+gap,landing,Contact.Down),Pt(328+gap,landing-u,Contact.Up)];
                    HashSet<long> missed=[316000,317000,318000,319000,320000,324000,328000];
                    var t=Replay14.Play(input,v.Fir,cinematic:v.C,missed:missed);
                    var expected=(Position(move[^1])+Position(input[^1])-landing)*Gain15;
                    var err=AxisError(End(t)-expected);
                    if(!v.C) Check(err<t.CompletedUs.Length && !t.Events.Any(e=>missed.Contains(e.AtUs)),"missed rejoin");
                    faults.Add(new {v.Id,speed,angle=axis*45,gap,err,t.Missed,chains=t.CompletedUs.Length,trace=Digest(t)});
                }
            }
        }
    }
}
