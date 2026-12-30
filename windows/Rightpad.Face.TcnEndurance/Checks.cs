using Rightpad.Face.EyeActions;
using Rightpad.Face.Camera;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.Portable;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal sealed partial class PairWindow
{
    private static CpuReplay.TcnStream Fixture()=>
        LocalStore.Generated(Path.Combine(Scratch,"copies","onset")).OpenTcnStream();

    private static void Pattern(Span<float> pair,int n,Intent side)
    {
        for(int j=0;j<pair.Length;j++) pair[j]=((n+j)%19-9)*.125f;
        pair[0]=side==Left?1:-1;
        pair[EyeCrop.Size]=side==Right?1:-1;
    }

    // Virtual observation time, actual CPU inference, synthetic resources.
    private static Report Virtual()
    {
        long now=1_000_000;
        int n=0;
        var clock=new BackgroundClock(()=>now);
        var timing=new Timing();
        using var cpu=Fixture();
        using var path=new OnsetStream(clock,Plan.DefaultTaps,cpu,()=>now);
        var pair=new float[EyeCrop.Pair];
        void Send(long stamp,Intent side,long delay=7000)
        {
            now=stamp;
            path.Guard(new Safety(null));
            Pattern(pair,++n,side);
            var key=new Ticket(1,n,stamp,n,n%3);
            now+=delay;
            var obs=path.Observe(key,pair,true);
            // Synthetic phase lengths sum to 7 ms. Exercise the full-duration
            // return format with the actual acceptance and end fences.
            timing.Record(new(stamp,stamp+500,stamp+1000,stamp+1100,stamp+1300,stamp+1700,
                stamp+2200,stamp+4800,stamp+5200,stamp+5900,obs.At,500,0),obs.Accepted,path.State);
            Array.Clear(pair);
        }
        for(int j=1;j<=40;j++) Send(1_000_000+j*25_000,None);
        const int seconds=BackgroundClock.Seconds;
        var window=clock.Begin(seconds);
        timing.Begin(window);
        using var sample=new Sampler(window);
        void Add(int t)
        {
            const long mb=1048576;
            sample.Add(window.From+t*1_000_000L,new(
                new(t*3_000_000L,150*mb,160*mb,310),
                new(t*5_000_000L,(120+t/(seconds/6))*mb,140*mb,411),
                new(t*2_000_000L,80*mb,90*mb,115)));
        }
        for(int i=-159;i<seconds*40;i++)
        {
            if(i>=0 && i%40==0) Add(i/40);
            Send(window.From+i*25_000L,(i%80) switch {
                >=12 and <22=>Left, >=42 and <53=>Right, _=>None });
        }
        Send(window.Until-10_000,None,10_000);
        Require(clock.Reason==End.Complete && !path.ConfirmationRequired && path.State.NeedConfirmation &&
            !path.State.Any,"Fence at cutoff");
        Add(seconds);
        path.Dispose();
        var report=sample.Seal(clock,path) with {Diagnostics=timing.Summary()};
        Require(report.Diagnostics.StartsWith($" timings={seconds*40},{seconds*40-1},0/") &&
            report.Diagnostics.Count(ch=>ch=='/')==15 &&
            report.Diagnostics.Contains("/32000,32000,32000,32000 peak=25000,") &&
            report.Diagnostics.EndsWith(",500,600"),"Virtual phase and pair ledger");
        Require(report is {Hz:40,Advice:"Complete",Usage.AverageLogicalCores:1,
                Usage.SecondHalfDeltaMiB:3,Frames.Worst:25,Frames.Age.P95Ms:7} &&
            report.Usage.Samples==seconds+1 &&
            new[]{report.LeftEye,report.RightEye}.All(e=>e.Lights==seconds/2 && e.Released==seconds/2) &&
            report.Cpu.All(x=>x==1) && report.Frames.Fresh.All(x=>x==seconds*40/6) &&
            report.Points[1].All.Handles==836 && report.Points[^1].All.Private==356*1048576L,"Virtual ledger");
        Require((report with {Usage=report.Usage with {HandlesEnd=999}}).Advice=="Review" &&
            (report with {Usage=report.Usage with {SecondHalfDeltaMiB=64}}).Advice=="Review" &&
            (report with {Frames=report.Frames with {Worst=2500}}).Advice=="Coverage" &&
            (report with {LeftEye=report.LeftEye with {Missed=1}}).Advice=="Actions","Review thresholds");
        Console.WriteLine("VIRTUAL "+report.Summary());
        return report;
    }

    private static void Loss()
    {
        // Previously, clicking 55 ms into a 100 ms frame would set a fence
        // immediately. Even a 30 ms old response could then miss that lease.
        long t=1_000_000;
        using(var oldPath=new EyeActions.Session(()=>t))
        {
            Require(oldPath.Resume(oldPath.Read().Version),"Legacy resume");
            void Visible(int id,long at)=>oldPath.Submit(new(oldPath.Read().Version,
                new(1,id,at,id,id%3),1,Sight.Visible,Tcn.Phase.Uncertain));
            for(int i=1;i<=3;i++) { t+=25_000; Visible(i,t); }
            oldPath.Interrupt(Cause.TargetLost);
            for(int i=4;i<=6;i++) { t+=25_000; Visible(i,t); }
            t+=55_000;
            Require(oldPath.Confirm(oldPath.Read().Confirmation!.Value),"Legacy click");
            t+=35_000;
            Visible(7,t-40_000); // Still in flight when clicked, correctly fenced.
            t+=25_000;
            Visible(8,t-30_000);
            Require(oldPath.Read() is { NeedConfirmation:true,Reason:Cause.Expired },"Old expiry");
        }
        long now=1_000_000;
        var owner=new BackgroundClock(()=>now);
        using var cpu=Fixture();
        var plan=Plan.DefaultTaps.Set(Left,Plan.DefaultTaps.LeftEye with { Mode=Hold });
        using var path=new OnsetStream(owner,plan,cpu,()=>now);
        var pixels=new float[EyeCrop.Pair];
        int n=0;
        void Send(Intent side,bool good=true)
        {
            now+=25_000;
            path.Guard(new Safety(null));
            Pattern(pixels,++n,side);
            var k=new Ticket(1,n,now,n,n%3);
            path.Observe(k,pixels,good);
            Array.Clear(pixels);
        }
        for(int i=0;i<40;i++) Send(None);
        owner.Begin(60);
        for(int i=0;i<166;i++) Send(None);
        for(int i=0;i<16;i++) Send(Left);
        Require(path.State.Any,"Missing hold");
        var old=path.State.Version;
        Send(None,false);
        int accepted=path.Totals.Frames;
        for(int i=0;i<65;i++) Send(Left);
        Require(path.ConfirmationRequired && !path.State.Any && path.State.Confirmation!=null &&
            path.Totals.Frames==accepted && !path.Confirm(old),"Unexpected reactivation");
        now+=55_000;
        Require(path.Confirm(path.State.Version) && !path.Confirm(path.State.Version) &&
            path.State.NeedConfirmation,"Manual confirmation only");
        long clicked=now;
        now+=35_000;
        Pattern(pixels,++n,None);
        var fresh=new Ticket(1,n,clicked+5_000,n,n%3);
        var first=path.Observe(fresh,pixels,true);
        Array.Clear(pixels);
        Require(!path.ConfirmationRequired && !first.Accepted && !path.State.Any,"Post-click acquisition");
        for(int i=0;i<20;i++) Send(None);
        Require(!path.State.Any && path.Totals.Frames>accepted && owner.Waiting is (1,1_715_000),"Gap ledger");
        now+=Ticket.Deadline;
        path.Guard(new Safety(null));
        Require(path.ConfirmationRequired && !path.State.Any,"Expired lease");
        for(int i=0;i<5;i++) Send(None);
        Require(path.Confirm(path.State.Version),"Pending second confirmation");
        Send(None,false);
        for(int i=0;i<6;i++) Send(Left);
        Require(path.ConfirmationRequired && !path.WaitingForFreshFrame && !path.State.Any,
            "A loss must invalidate a pending click");
        path.Stop();
        path.Dispose();
        Require(owner.Reason==End.User && path.Clean && path.Totals.L is {Holds:1,Released:1},"Lost hold");
        // A live UI alone cannot sustain a frozen source or missing work.
        foreach(bool freeze in new[]{true,false})
        {
            var b=new BackgroundClock(()=>now);
            b.FinishFrame(new(1,1,now,1,0),Evidence.Reject);
            b.Begin(60);
            for(int i=1;i<=25;i++)
            {
                now+=100_000;
                b.Observe(new Safety(null));
                b.FinishFrame(new(1,i+1,now,freeze?1:i+1,0),Evidence.Missing);
            }
            Require(b.Reason==End.Device,"No progress");
        }
        Console.WriteLine("PASS manual re-confirmation, old expiry, post-click fresh frame, 1.715s gap, revoked click, release, frozen source, no accepted work");
    }

    private static void TestCoverage()
    {
        // r52 was a drawing. Reproduce the original edge with the very
        // same Session code, then vary source spacing and processing alone.
        foreach(var (spacing,age,expires) in new (long,long,bool)[] {
            (49_923,51_366,true), (49_923,50_076,false), (49_923,50_077,true),
            (33_333,51_366,false), (49_923,31_000,false), (70_000,30_000,true) })
        foreach(bool tick in new[]{false,true})
        {
            long time=1_000_000;
            using var session=new EyeActions.Session(()=>time);
            Require(session.Resume(session.Read().Version),"Resume expiry case");
            void Visible(int index,long arrival,VersionTag version) =>
                session.Submit(new(version,new(1,index,arrival,index,index%3),1,Sight.Visible,Tcn.Phase.Uncertain));
            for(int j=1;j<=8;j++)
            {
                time+=25_000;
                Visible(j,time-10_000,session.Read().Version);
            }
            var current=session.Read();
            var prior=session.Summary().Frames;
            Require(current.Target==1 && !current.NeedConfirmation && prior>0,"No initial target");
            long capture=time-10_000+spacing;
            time=capture+age;
            if(tick) session.Tick();
            Visible(9,capture,current.Version);
            var after=session.Read();
            Require(age<Ticket.Deadline && after.NeedConfirmation==expires &&
                (after.Reason==Cause.Expired)==expires && !after.Any &&
                session.Summary().Frames==prior+(expires?0:1),"Two-frame expiry boundary");
            Console.WriteLine($"REPLAY source={spacing} age={age} total={spacing+age} tick={tick} expired={expires}");
        }
        Console.WriteLine("PASS r52 and 99999/100000 two-frame deadline, independent wake and submit");
        // No target confirmation for the whole gap. Delivery and heartbeat
        // stay healthy. A late click must not move the gap's starting point.
        foreach(bool click in new[]{false,true})
        {
            long t=1_000_000;
            var c=new BackgroundClock(()=>t);
            int i=1;
            void Step(long at,bool valid)
            {
                t=at;
                c.Observe(new Safety(null));
                i++;
                c.FinishFrame(new(1,i,t,i,i%3),valid?Evidence.Reject:Evidence.Missing);
            }
            Step(t,true);
            var span=c.Begin(1800);
            for(int j=0;j<40;j++) Step(t+100_000,true);
            long recent=t;
            Require(recent==span.From,"Window");
            c.TrackTarget(true);
            for(int j=0;j<24;j++) Step(t+100_000,false);
            if(click) c.Confirmed();
            Step(recent+2_499_999,false);
            Require(!c.Ending,"Stopped before threshold");
            Step(recent+2_500_000,true);
            Require(c.Releasing && c.Reason!=End.Complete &&
                c.CutShort is {Kind:"Gap",Elapsed:2_500_000,Gap:2_500_000,Valid:1},
                "A new frame at deadline cannot erase a gap");
            Step(span.Until,true);
            Require(c.CutShort!=null && c.Reason!=End.Complete,"Partial became complete");
        }
        var bounds=new Slice(Mode.On,default,0,1_000_000,1_801_000_000);
        var start=bounds.From;
        long limit=start+300_000_000;
        foreach(bool recover in new[]{false,true})
        {
            var ledger=new Continuity(bounds);
            for(int j=1;j<300;j++)
            {
                long at=start+j*1_000_000;
                ledger.Record(new(1,j,at,j,0),at,true);
            }
            Require(ledger.CheckCoverage(limit+99_999)==null,"In-flight frame still eligible");
            if(recover) ledger.Record(new(1,300,limit-1,300,0),limit+99_998,true);
            var cut=ledger.CheckCoverage(limit+100_000);
            Require(recover ? cut==null : cut is {Kind:"Block",Valid:299},"Final block count");
        }
        var tail=new Continuity(bounds);
        long n=0;
        for(long a=start;a<bounds.Until-2_500_000;a+=500_000)
        {
            n++;
            tail.Record(new(1,n,a,n,0),a,true);
        }
        long last=bounds.Until-2_499_999;
        tail.Record(new(1,n+1,last,n+1,0),last,true);
        Require(tail.CheckCoverage(bounds.Until+500_000)==null,"Shutdown lag must be excluded");
        Console.WriteLine("PASS coverage gap 2499999/2500000, late click, no restart, block 299/300, late publication, tail cap");
    }

    private static async Task Exercise(byte[] drawing,string mode)
    {
        var run=new Run();
        var ticks=new List<int>();
        bool stall=mode=="--watch";
        bool study=mode is "--study" or "--probe";
        int seconds=Vision.DrawingSeconds=mode switch {
            "--study" or "--cutoff" or "--setup"=>BackgroundClock.Seconds,
            "--verify" or "--probe"=>180,_=>60 };
        Vision.ExerciseCutoff=mode=="--cutoff";
        int attempts=0;
        VersionTag? pending=null;
        bool stopped=false;
        Vision.ExerciseFirstLoss=mode is "--stop" or "--setup";
        bool clicked=false,resumed=false;
        void SimulatedButton(bool waiting,VersionTag? shown)
        {
            if(study)
            {
                // Only the constructed lab can play the role of a person
                // clicking the unchanged stable-candidate button.
                pending=waiting ? shown : null;
                if(pending is VersionTag tag) { run.Confirm(tag); attempts++; }
                return;
            }
            if(mode!="--stop") return;
            if(waiting && shown is VersionTag version && !clicked)
            {
                clicked=true;
                run.Confirm(version);
            }
            else if(!waiting && clicked) resumed=true;
        }
        try
        {
            var result=await run.Start(n=>{
                ticks.Add(n);
                if(study)
                {
                    if(n%30==0)
                        File.AppendAllText(Path.Combine(Root,"evidence","progress.log"),
                            $"seconds={seconds-n} simulated={attempts}\n");
                    if(pending is VersionTag tag) { run.Confirm(tag); attempts++; }
                    return;
                }
                if(n!=seconds) return;
                if(stall) Thread.Sleep(850);
                else if(mode=="--stop") run.Stop();
            },SimulatedButton,drawing);
            Require((mode=="--verify" || study) && result.Seconds==seconds && result.Usage.Samples==seconds+1 &&
                ticks.SequenceEqual(Enumerable.Range(0,seconds+1).Reverse()) && result.Hz>=1 &&
                result.Frames.Fresh.All(x=>x>0) && result.Usage.LocatorCpuMs>0 &&
                result.LeftEye.Balanced && result.RightEye.Balanced &&
                (study ? result.Advice is "Complete" or "Review" : result.Waiting==0),"Drawing coverage");
            if(study) Console.WriteLine($"LAB seconds={seconds} simulated={attempts}");
            if(mode=="--verify")
            {
                long valid=result.Frames.Fresh.Sum();
                Require(result.Seconds==180 && result.Usage.Samples==181 && result.Losses==0 &&
                    result.Diagnostics.StartsWith($" timings={valid},{valid-1},") &&
                    result.Diagnostics.Count(ch=>ch=='/')==15 && !result.Diagnostics.EndsWith("none"),
                    "Measured phase timing coverage");
                Console.WriteLine("PASS 180 seconds, 181 resource points, six blocks, measured stage and pair counts");
                Console.WriteLine($"PASS protocol {BackgroundClock.Seconds} measured diagnostics");
            }
            Console.WriteLine("DRAWING "+result.Summary());
        }
        catch(Incomplete setup) when(mode=="--setup")
        {
            Require(!Vision.ExerciseFirstLoss && setup.Stop is {Kind:"Setup",Valid:0,Elapsed:0,
                Gap:>=2_500_000 and <3_000_000} && ticks.SequenceEqual(new[]{0}) &&
                setup.Summary().Contains("usage=none") && setup.Summary().Contains("timings=0,0,0/") &&
                run.Diagnostic=="incomplete","Setup cutoff");
            Console.WriteLine(setup.Summary());
            Console.WriteLine("PASS setup wait stopped, no measured samples, no confirmation");
            stopped=true;
        }
        catch(Incomplete partial) when(mode=="--cutoff")
        {
            Require(!Vision.ExerciseCutoff && partial.Stop is {Kind:"Gap",Gap:>=2_500_000 and <3_000_000,
                Elapsed:>=4_500_000 and <5_200_000,Valid:>0} && ticks.Count is >=5 and <=7 &&
                ticks.First()==BackgroundClock.Seconds && ticks.Last()==0 && run.Diagnostic=="incomplete" &&
                partial.Summary().Contains("lastLoss=Expired source="),"Early gap stop");
            Console.WriteLine(partial.Summary());
            Console.WriteLine("PASS early cutoff after actual expiry, no confirmation, no complete report");
            stopped=true;
        }
        catch(InvalidDataException) when(mode is "--stop" or "--watch" && ticks.Count==1)
        {
            stopped=run.Diagnostic==(stall?"watch":"cancelled");
        }
        Require(mode=="--verify" || study || stopped,"Early stop");
        if(mode=="--stop")
        {
            Require(clicked && resumed && !Vision.ExerciseFirstLoss,"Missing startup recovery");
            Console.WriteLine("PASS single simulated confirmation before warm-up");
        }
        bool refused=false;
        try { await run.Start(_=>{},(_,_)=>{},drawing); }
        catch(InvalidDataException) { refused=true; }
        Require(refused,"Second start allowed");
        Console.WriteLine("PASS "+mode+" no reentry");
    }

    // Repeat the reference byte comparisons inside the actual endurance build.
    private static void Exact(byte[][] drawings)
    {
        var raw=new byte[EyeCrop.Bytes];
        var baseline=new byte[FrameBridge.Reduced];
        var reduced=new byte[FrameBridge.Reduced];
        var reference=new VideoRotation(1920,1080);
        var candidate=new PixelKernel();
        int cases=0;
        void AssertImage(byte[] source) {
            FrameBridge.Reduce(source,baseline);
            PixelKernel.Reduce(source,reduced);
            Require(baseline.AsSpan().SequenceEqual(reduced),"Reduction mismatch");
            var expected=reference.Apply(baseline,EyeCrop.Angle);
            var actual=candidate.Rotate(reduced);
            Require(expected.AsSpan().SequenceEqual(actual),"Rotation mismatch");
            reference.Clear();candidate.Clear();
            Require(candidate.Empty,"Pixel cleanup");
            cases++;
        }
        try {
            foreach(var picture in drawings) AssertImage(picture);
            AssertImage(raw);
            Array.Fill(raw,(byte)255);
            AssertImage(raw);
            for(int i=0;i<raw.Length;i++) raw[i]=(byte)((i/4+i/15360)%2==0 ? 255 : i%4);
            AssertImage(raw);
            var random=new Random(206);
            for(int n=0;n<8;n++) { random.NextBytes(raw); AssertImage(raw); }
            bool Denied(Span<byte> input,Span<byte> output) {
                try { PixelKernel.Reduce(input,output); return false; }
                catch (InvalidDataException) { return true; }
            }
            Require(Denied(raw.AsSpan(4),reduced) && Denied(raw,reduced.AsSpan(4)) &&
                Denied(raw,raw.AsSpan(0,reduced.Length)),"Geometry validation");
            Console.WriteLine($"PASS {cases} exact UHD reductions and rotations, 2 x {reduced.Length} bytes each, overlap, lengths and clearing");
        } finally {
            Array.Clear(raw); Array.Clear(baseline); Array.Clear(reduced); reference.Clear();candidate.Clear();
        }
    }

    private void Verify(string evidence,string mode)
    {
        if(mode=="--verify")
        {
            var folder=Directory.CreateDirectory(Path.Combine(Scratch,"pixel-check")).FullName;
            var drawings=Enumerable.Range(0,4).Select(i=>DrawnFace.Create(folder,i)).ToArray();
            try { Exact(drawings); }
            finally { foreach(var raw in drawings) Array.Clear(raw); }
            void Shot(string title)=>Snap(Path.Combine(evidence,title+".png"));
            Loss();
            TestCoverage();
            var report=Virtual();
            Welcome(); Shot("01-ready");
            current=new();
            Running(false,null); Remaining(BackgroundClock.Seconds); Shot("02-active");
            Running(true,new VersionTag(1,2)); Shot("03-confirm");
            current=null;
            Problem("watch"); Shot("04-stop");
            Result(report); Shot("05-result");
            Interrupted(new Incomplete(new("Gap",19_000_000,640,2_500_000),null));
            Shot("06-interrupted");
            Interrupted(new Incomplete(new("Setup",0,0,2_500_000),null));
            Shot("07-setup");
        }
        var data=Demonstration.DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Scratch,mode[2..])).FullName);
        try { Task.Run(()=>Exercise(data,mode)).GetAwaiter().GetResult(); }
        finally { Array.Clear(data); }
    }
}
