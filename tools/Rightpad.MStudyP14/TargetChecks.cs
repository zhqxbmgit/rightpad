namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseFourteen
{
    private sealed record Correction14(double Before, bool Already, long? FirstUs,
        long? ReachUs, double? Overshoot, double? Shortfall, double OldWay, double FinalError)
    {
        public bool WithinOneBelow => Shortfall is > 0 and < 1;
        public long? FirstFromSampleUs => FirstUs-8000;
    }

    // Strict crossing of the real-valued goal and integer representability are
    // separate facts. Do not round d or count a missing crossing as zero overshoot.
    private static Correction14 MeasureCorrection(IEnumerable<Output> events,long start,
        Point2 pivot,Point2 direction,double goal)
    {
        Point2 pos=default;
        foreach(var o in events.Where(o=>o.AtUs<start)) pos+=new Point2(o.X,o.Y);
        var origin=pos;
        double Projection()=>(pos-pivot).Dot(direction);
        double before=Projection(),peak=before,oldWay=0;
        long? first=null,reached=null;
        foreach(var o in events.Where(o=>o.AtUs>=start))
        {
            Point2 delta=new(o.X,o.Y);
            pos+=delta;
            if(delta.Dot(direction)>0) first??=o.AtUs;
            if(Projection()>=goal) reached??=o.AtUs;
            peak=Math.Max(peak,Projection());
            oldWay=Math.Max(oldWay,pos.X-origin.X);
        }
        bool already=before>=goal;
        return new(before,already,first-start,already ? null : reached-start,
            already || reached==null ? null : peak-goal,
            !already && reached==null ? goal-peak : null,oldWay,Projection()-goal);
    }

    private static object Corrections()
    {
        Correction14 Known(double goal,params Output[] data) =>
            MeasureCorrection(data,10000,new(10,0),new(-1,0),goal);
        Check(Known(3,new Output(0,10,0),new(11000,2,0),new(18000,-5,0),new(21000,-2,0)) is
            {FirstUs:8000,FirstFromSampleUs:0,ReachUs:8000,OldWay:2,Overshoot:2,Shortfall:null},
            "known overshoot");
        Check(Known(3.75,new Output(0,10,0),new(18000,-3,0)) is
            {WithinOneBelow:true,Shortfall:.75,Overshoot:null,ReachUs:null},"fractional boundary");
        Check(Known(3,new Output(0,8,0)) is {WithinOneBelow:false,Shortfall:1,Overshoot:null},
            "one whole count missing");
        Check(Known(3,new Output(0,6,0)) is {Already:true,Shortfall:null,Overshoot:null,ReachUs:null},
            "before correction");
        List<object> slow=[],trim=[],shortTurns=[];
        // Anchor timing for the eight previously fragile P8 positions. Check coverage,
        // not the P15 eligibility thresholds or an aggregate score.
        foreach(int axis in Enumerable.Range(0,4))
        foreach(int phase in new[]{2,3})
        {
            var path=Screening.Slow14(axis,phase,0);
            var dir=new Point2(Math.Round(Math.Cos(axis*Math.PI/2)),Math.Round(Math.Sin(axis*Math.PI/2)));
            long firstReverse=path[52].ArrivalUs;
            void Capture(string id,Trace trace)
            {
                var steps=trace.Events.Where(o=>o.AtUs>=firstReverse).ToArray();
                bool Back(Output o)=>new Point2(o.X,o.Y).Dot(dir)<0;
                int i=Array.FindIndex(steps,o=>Back(o));
                Check(i>=0 && i+1<steps.Length && Back(steps[i+1]),"unconfirmed axial reversal "+id);
                slow.Add(new {axis,phase,id,turnUs=steps[i].AtUs-firstReverse,
                    fromPivotUs=steps[i].AtUs-path[51].StampUs,output=Digest(trace)});
            }
            Capture("C-Z1",Replay14.Play(path,cinematic:true));
            Capture("M-E",Candidate.All.Single(c=>c.Id=="M-E").Play(path,15));
            foreach(var spec in FirSpec.All) Capture(spec.Id,Replay14.Play(path,spec));
        }

        // 1.0 gives exactly 15 counts, unlike 3.75, 7.5 and ~43.95.
        foreach (float d in new[]{.25f,.5f,2.93f,1f})
        foreach (bool normal in new[]{false,true})
        foreach (int rest in new[]{0,300})
        foreach (bool lift in new[]{false,true})
        {
            // Requested end point relative to the *input* pivot; keep positions in counts.
            int pivot=320+rest;
            List<Input> line=[D()];
            for(int t=8;t<=320;t+=8) line.Add(M(t,t/8f));
            if (rest>0) line.Add(M(pivot,40));
            Point2 w=normal ? new(0,1) : new(-1,0);
            for(int t=8;t<=40;t+=8)
                line.Add(M(pivot+t,(float)(40+w.X*d*t/40),(float)(w.Y*d*t/40)));
            if (lift) line[^1]=line[^1] with {Kind=Contact.Up};
            else line.Add(U(pivot+340,line[^1].X,line[^1].Y));
            double goal=(new Point2(line[^1].X,line[^1].Y)-new Point2(40,0)).Dot(w)*15;
            void Inspect(string id,Trace t)
            {
                var score=MeasureCorrection(t.Events,pivot*1000L,new(600,0),w,goal);
                Check((score.Overshoot==null)==(score.Already || score.Shortfall!=null),id+" correction accounting");
                if(id!="C-Z1")
                {
                    Check(Axis(Total(t)-new Point2(600,0)-w*goal)<1,id+" trim endpoint");
                    if(d==1) Check(score.FinalError==0 && (score.Already || score.ReachUs!=null),
                        id+" integral target");
                }
                trim.Add(new {id,d,normal,rest,lift,goal,score,output=Digest(t)});
            }
            var path=line.ToArray();
            Inspect("C-Z1",Replay14.Play(path,cinematic:true));
            foreach(var spec in FirSpec.All) Inspect(spec.Id,Replay14.Play(path,spec));
        }

        foreach(int duration in new[]{8,16,40,80})
        {
            List<Input> path=[D(),M(40,0)];
            for(int t=8;t<=duration*2;t+=8)
                path.Add(M(40+t,.5f*Math.Min(t,2*duration-t)/duration));
            path.Add(U(40+2*duration+64));
            int Peak(Trace trace)
            {
                int x=0,peak=0;
                foreach(var e in trace.Events) {x+=e.X;peak=Math.Max(peak,x);}
                Check(x==0,"short return endpoint");
                return peak;
            }
            int baseline=Peak(Replay14.Play(path));
            foreach(var spec in FirSpec.All)
            {
                int peak=Peak(Replay14.Play(path,spec));
                shortTurns.Add(new {spec.Id,duration,peak,baseline,retained=peak/(double)baseline});
            }
        }
        Console.WriteLine($"PASS reversal coverage: {slow.Count} axial rows, {trim.Count} correction rows, {shortTurns.Count} short-turn probes");
        return new {slow,trim,shortTurns};
    }

    private static object Clicks()
    {
        // Production gesture decision, deterministic memory-only button schedule.
        // One qualified tap per fixture. No timer, actual Windows message or HID.
        var fixtures=new List<(string Name,Input[] Data)>
        {
            ("immediate",[D(),M(40,10),U(48,12),D(49,100),U(73,100)]),
            ("wait",[D(),M(40,10),U(48,12),D(250,100),U(274,100)]),
            ("still",[D(),U(24)]),
            ("offset",[D(),M(8,1),U(24,1)]),
            ("return",[D(),M(8,1),U(24)]),
            ("up-only",[D(),U(24,1)]),
            ("long-before-tap",[D(),M(40,10),U(48,12),D(49,100),U(249,100)])
        };
        // Matched 320 ms stroke, every 8 ms, no in-tap movement. Vary only
        // the gap before a new 48 ms tap. Keep a pure-move reference too.
        var move=new List<Input>{D()};
        for(int ms=8;ms<320;ms+=8) move.Add(M(ms,ms/10f));
        move.Add(U(320,32));
        foreach(int gap in new[]{8,32,64,160})
            fixtures.Add(("gap-"+gap,[..move,D(320+gap,100),U(368+gap,100)]));
        List<object> rows=[];
        foreach(var (name,path) in fixtures)
        {
            void Inspect(string id,FirSpec? spec=null)
            {
                List<Admission14> samples=[];
                List<Frame14> frames=[];
                long now=0;
                List<(long At,int Hold)> requests=[];
                void NoDrag() => throw new InvalidDataException("Unexpected drag");
                var gesture=new GestureProcessor((int hold)=>requests.Add((now,hold)),
                    new RuntimeSettings(15,15,300,8,25),NoDrag,NoDrag);
                var trace=Replay14.Play(path,spec,cinematic:id=="C-Z1",admit:samples.Add,observe:frames.Add,
                    gesture:(packet,time)=>{ now=time;gesture.Process(packet,300,8,25,130); });
                var request=requests.Single();
                long press=request.At, release=press+request.Hold*1000L;
                Check(press==path[^1].ArrivalUs && request.Hold==25 && gesture.ClicksTriggered==1 &&
                    samples.Count==path.Length && samples[^1].MappedUs.HasValue,id+" gesture "+name);
                var overlap=trace.Events.Where(o=>o.AtUs>=press && o.AtUs<release).ToArray();
                if(name.StartsWith("gap-",StringComparison.Ordinal) && spec!=null)
                {
                    var control=Replay14.Play(move,spec);
                    Check(trace.Events.SequenceEqual(control.Events),id+" stationary re-touch changed earned motion");
                    if(name=="gap-160") Check(overlap.Length==0,"motion after full settle");
                }
                if(name is "still" or "wait" or "long-before-tap")
                    Check(!trace.Events.Any(o=>o.AtUs>=press),id+" stationary tap moved");
                if(name=="immediate" && spec!=null) Check(overlap.Length>0,"B tail overlap missing");
                if(name=="up-only" && spec!=null) Check(Total(trace)==new Point2(15,0),id+" up-only earned");
                if(name=="return" && spec!=null) Check(Total(trace)==default,id+" return net");
                var glide=frames.FirstOrDefault(f=>f.AtUs>=press&&f.Glide);
                rows.Add(new {id,name,touchUpUs=path[^1].ArrivalUs,mappedUpUs=samples[^1].MappedUs,
                    glideUs=glide.Glide ? (long?)glide.AtUs : null,requestUs=request.At,
                    simulatedDownUs=press,simulatedUpUs=release,overlapEvents=overlap.Length,
                    movementDuringHold=overlap.Sum(o=>Length(new(o.X,o.Y))),
                    strictlyInsideHold=overlap.Where(o=>o.AtUs>press).Sum(o=>Length(new(o.X,o.Y))),
                    afterHold=trace.Events.Where(o=>o.AtUs>=release).Sum(o=>Length(new(o.X,o.Y))),
                    netX=overlap.Sum(o=>o.X),lastOutputUs=trace.Events.Length>0?(long?)trace.Events[^1].AtUs:null,
                    trace.CompletedUs,total=Total(trace)});
            }
            Inspect("M0");
            Inspect("C-Z1");
            foreach(var spec in FirSpec.All) Inspect(spec.Id,spec);
        }
        Console.WriteLine($"PASS ordinary gesture + simulated 25 ms hold: {rows.Count} timelines");
        return rows;
    }
}
