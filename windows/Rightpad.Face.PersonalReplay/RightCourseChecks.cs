using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal static class RightCourseChecks
{
    private static void Need(bool ok,string message)
    {
        if(!ok) throw new InvalidDataException("Right course "+message);
    }
    private static TrialFrame Fixture(int ms,double l,double r,bool missing=false,int age=10)
    {
        static EyeData Eye(double d)=>Fixtures.Eye(12+18*d,21-3*d,mask:0);
        static Supplement Gaps(double d)=>new(null,100,10-3*d,12-3*d,9-3*d);
        var data=new Sample((ms+10)/20,T(ms),T(ms+5),T(ms+age),Eye(l),Eye(r));
        if(missing) return new(data with {Left=PersonalTrial.Empty,Right=PersonalTrial.Empty},
            default,default,BreakReason.NoFace);
        return new(data,Gaps(l),Gaps(r),BreakReason.None);
    }
    internal static void Run()
    {
        Side[] order=[Side.Right,Side.None,Side.Left,Side.Right];
        foreach(var mode in new[]{"steady","multiple","delayed","skip","bad","thin","deadline","quiet",
            "old-flash","carry","no-opportunity"})
        {
            var course=new RightCourse();
            long[] cues=new long[5];
            int lit=0;
            bool prior=false;
            for(int ms=10;ms<RightCourse.DurationMs;ms+=20)
            {
                int slot=ms<8000?0:1+(ms-8000)/7500;
                int age=ms-(slot==0?0:8000+7500*(slot-1));
                bool train=slot==1 && (mode=="delayed" && age is >=3010 and <3810 ||
                    mode=="skip" && age is >=3010 and <4590);
                // With 20 ms sampling, the first crossing at 5690 ms
                // qualifies at 5790, received exactly at the 5800 deadline.
                int onset=slot==1 && mode=="deadline"?5690:slot==1 && mode=="delayed"?4200:3650;
                bool signal=age>=onset && age<onset+200 ||
                    mode=="multiple" && slot==4 && age is >=4510 and <4710;
                bool right=mode=="multiple" || slot is 1 or 4;
                double l=signal?(right?1.25:2):0,r=signal?(right?2:1.25):0;
                if(train) l=r=2;
                if(mode=="quiet") l=r=0;
                if(mode=="old-flash" && slot==1 && age is >=3110 and <3250) (l,r)=(1.25,2);
                if(mode=="no-opportunity" && slot==0 && age>=3000) l=r=2;
                if(mode=="carry" && slot==3 && age is >=3290 and <3510) (l,r)=(1.25,2);
                bool inFlight=mode=="carry" && slot==3 && age==3290;
                if(inFlight) Need(course.Poll(T(ms+10)).Cue==T(ms+10),"cue before receipt");
                var row=Fixture(ms,l,r,mode=="bad" && slot==4 && age==3950,inFlight?20:10);
                if(mode=="thin" && slot==4 && age is >=4050 and <5500)
                    row=row with {Right=default};
                course.Add(row);
                var p=course.Poll(row.Frame.Received);
                if(p.Done) break;
                if(p.Cue!=0) cues[p.Slot]=p.Cue;
                if(p.Flash && !prior) lit++;
                prior=p.Flash;
                if(mode=="bad" && slot==4 && age==3950) Need(p.Skip && !p.Flash,"cancel flash on loss");
                if(mode=="old-flash" && slot==1 && age==3310)
                    Need(p.Flash && p.Cue==0,"signal before recovery");
                if(mode=="old-flash" && slot==1 && age==3370)
                    Need(!p.Flash && p.Cue==T(ms+10),"clear previous lamp without delaying cue");
            }
            Need(course.Poll(T(38000)).Done,"hard end");
            var result=course.Finish(order);
            Need(result.NaturalWindows==2 && result.NaturalTime==T(9500) &&
                result.SeenTime<=result.NaturalTime && result.LeadTime<=result.SeenTime &&
                result.OriginalTime<=result.SeenTime && cues[2]==T(18800) && cues[3]==T(26300),
                "same schedule and natural exposure "+mode);
            if(mode=="multiple")
            {
                Need(result.Lead is {Sole:1,Multiple:1,Natural:2,Left:1} && lit==6,
                    "include interference, repeats and every natural report");
                var relabeled=course.Finish([Side.None,Side.Right,Side.Right,Side.Left]);
                Need(relabeled.Lead is {Sole:2,Multiple:0,Left:2,Natural:2},"instructions only in evaluation");
            }
            else if(mode=="deadline") Need(result.Lead is {Sole:1,Outside:1},"delivery cutoff");
            else if(mode=="delayed") Need(cues[1]>T(11800) && result.Lead.Sole==2,"wait for recovery");
            else if(mode=="skip") Need(cues[1]==0 && result.Skipped==1 && result.RightWindows==1,"skip");
            else if(mode=="bad") Need(result.Broken==1 && result.AlertsOutsideComparison==1,"damaged after report");
            else if(mode=="thin") Need(result.Incomplete==1 && result.AlertsOutsideComparison==1,"unobservable");
            else if(mode=="quiet") Need(result.Lead==default && lit==0,"never invent a signal");
            else if(mode=="old-flash") Need(result.Lead is {Sole:2,Outside:1},"keep old flash outside cue");
            else if(mode=="carry") Need(result.Lead is {Left:0,Outside:1},"crossing belongs outside left cue");
            else if(mode=="no-opportunity") Need(result.SeenTime>T(9000) && result.LeadTime<T(4500),
                "no rest is not missing coverage");
            else Need(result.Lead==new RightTotals(2,2,0,0,0,0) && result.Original==result.Lead && lit==2,
                "regular leads and no cross-block duplicates");
        }
        var miss=new RightCourse();
        for(int i=10;i<7990;i+=20) miss.Add(Fixture(i,0,0));
        miss.Poll(T(8120));
        miss.Add(Fixture(7990,0,2,age:140));
        Need(miss.Poll(T(8140)) is {Slot:1,Ready:false,Fresh:false,Flash:false},"late previous block");
        Console.WriteLine("PASS P3s course independent cues, delivery edge, repeat, missing, recovery, time coverage, skip and reordering");
    }
}
