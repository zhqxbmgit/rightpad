using System.Diagnostics;
using Rightpad.Face.EyeActions;

namespace Rightpad.Face.LoadStudy;

internal static class Fixtures
{
    internal static readonly Target Target = new(71,19,100,1);
    internal static readonly Safety Active = new(Target,View:GameView.Playing);
}

internal static class Checks
{
    internal static void Require(bool ok,string detail)
    {
        if (!ok) throw new InvalidDataException(detail);
    }

    internal static void All()
    {
        Presentation();
        Accounting();
        Interruptions();
        LongRun();
    }

    // Simulated scene and known intervals. No trace session or game process.
    private static void Presentation()
    {
        long now=1_000_000;
        int sends=0;
        var study=new Study(()=>now,_=>++sends==1);
        study.Select(Fixtures.Target,1,4);
        study.Confirm();
        study.Pulse(new(null));
        study.Pulse(Fixtures.Active with { View=GameView.Menu });
        Require(study.Page==Page.Switch && study.Current?.Window==null,"Menu entered");
        foreach(var mode in new[]{Mode.Off,Mode.On})
        {
            study.Pulse(Fixtures.Active);
            study.Ready();
            var round=study.Current!;
            var slice=round.Window!.Value;
            Require(round.Phase==Phase.Warming && slice.Mode==mode && slice.From==now+4_000_000 &&
                slice.Duration==60_000_000,"Window");
            int n=0;
            for(;now<slice.Until;now+=10_000)
            {
                study.Pulse(Fixtures.Active);
                // Work is required during warm-up as well, but is excluded from the report.
                if (mode==Mode.On && (now-slice.From)%50_000==0)
                    study.Work(new(1,now,now,now,0),true);
                if (now<slice.From) continue;
                // Two inserted 60 ms intervals in the second stream, identical overall coverage.
                long t=now-slice.From;
                if(mode==Mode.On && (t is >10_000_000 and <10_060_000 or >30_000_000 and <30_060_000)) continue;
                study.Present(new(Fixtures.Target,4,++n,now));
            }
            study.Pulse(Fixtures.Active);
            Require(study.Page==Page.Saving && !round.Usable,"No comparison before cleanup");
            study.Pulse(Fixtures.Active);
            Require(study.Current==round,"Advanced before release");
            study.Released(true);
            Require(round.Usable && study.Page==(mode==Mode.Off?Page.Transition:Page.Feedback),
                $"Release {mode} {round.Reason} {study.Page}");
        }
        var off=study.Before!;
        var on=study.After!;
        Difference Compare(Pacing? data,bool worked=true,Feel feel=Feel.Unknown) =>
            Difference.Compare(off,data,feel,Feel.Unknown,worked);
        Require(off is {Intervals:5999,Fps:100,LowOne:100,Over50:0} &&
            on is {Intervals:5989,P99Ms:10,WorstMs:60,Over50:2,Over100:0} &&
            Math.Abs(on.LowOne-60e6/700000)<1e-8 && study.Result.Advice==Advice.CheckLoad,
            "Slow frame calculation");
        var equal=off with {Slice=on.Slice};
        Require(Compare(equal).Advice==Advice.NeedFeel &&
            Compare(equal,true,Feel.Worse).Advice==Advice.ControlFirst &&
            Compare(null,false,Feel.Worse).Advice==Advice.ControlFirst &&
            Compare(on,false).Advice==Advice.Incomplete,"Feel and work priority");
        foreach (var wrong in new[] {on with {Stream=9},on with {Conditions=8},
            on with {Basis=Timeline.Displayed},on with {Slice=on.Slice with {Scene=2}},
            on with {Slice=on.Slice with {Target=Fixtures.Target with {Created=101}}}})
            Require(Compare(wrong).Advice==Advice.Incomplete,"Mismatched comparison");
        study.Close(true);
        Require(sends==0,"Premature delivery");
        study.Feedback(Feel.Unknown,Feel.Unknown);
        study.Close(true);
        study.Close(true);
        Require(sends==1 && !study.DeliveryFailed,"Single handoff");
        var invalid=new GameFrames(on.Slice,4);
        Require(invalid.Add(new(Fixtures.Target,4,1,on.Slice.From)) &&
            !invalid.Add(new(Fixtures.Target,4,3,on.Slice.From+10_000)) &&
            invalid.Seal(study.Current!)==null,"Dropped presentation");
        Host.Save("present.json",new {Source="构造游戏提交时间，非实际游戏。人工插入两个 60 ms 间隔。",
            Off=off,On=on,Comparison=study.Result,SameWithoutFeedback=Compare(equal),Deliveries=sends});
        Console.WriteLine("PASS simulated handoff, scene, warm-up, 60+60s, frame comparison, feedback and delivery");
    }

    private static void Accounting()
    {
        var slice = new Slice(Mode.On,Fixtures.Target,1,1_000_000,2_000_000);
        var stats = new Metrics(slice);
        void Frame(int n,long arrival,long cost,bool good)
        {
            var key = new Ticket(1,n,slice.From+arrival,n,0);
            stats.Taken(key);
            stats.Done(key,key.ArrivalUs+cost,good);
        }
        Frame(1,0,20_000,true);
        Frame(3,100_000,100_000,true);
        Frame(4,300_000,20_000,false);
        Frame(5,990_000,10_000,true);
        Require(stats.Seal(7,6,6) is {MissedAtSource:1,Superseded:1,WaitingAtEnd:1,
            IncompleteAtEnd:1,Fresh:1,Stale:1,Unusable:1,MaxGapMs:980},"Frame accounting");
        using var usage=new Resources(slice,null);
        var c=new Counters(0,1048576,1048576,1);
        usage.Add(new(slice.From,c,c,1048576));
        usage.Add(new(slice.From+500_000,c,c,null));
        usage.Add(new(slice.Until,c,c,2097152));
        var r=usage.Summary();
        var off=r with {DedicatedPeakMiB=5};
        Require(r.DedicatedPeakMiB==null && Cost.Delta(off,r).DedicatedPeakMiB==null &&
            Cost.Delta(off,r with {DedicatedPeakMiB=7}).DedicatedPeakMiB==2,"Missing GPU data");
        long now=1_000_000;
        var empty=new Round(Fixtures.Target,1,Mode.Off,0,1_000_000,()=>now);
        empty.Observe(Fixtures.Active);
        empty.Ready();
        empty.FinishFrame(new(1,1,now,1,0),Evidence.Reject);
        Require(empty.Reason==End.Fault,"Off accepted inference");
        empty.Released(true);
        var pending=new Round(Fixtures.Target,1,Mode.On,0,1_000_000,()=>now);
        for(int i=0;i<=Round.Handoff/100_000;i++,now+=100_000) pending.Observe(new(null));
        Require(pending.Reason==End.EntryTimeout,"Entry timeout");
        pending.Released(true);
        Console.WriteLine("PASS ledger, 100ms edge, missing GPU, illegal off work, menu timeout");
    }

    private static void Pattern(Span<float> pixels,int index,Intent side)
    {
        for(int j=0;j<pixels.Length;j++) pixels[j]=((index+j)%19-9)*.125f;
        pixels[0]=side==Left?1:-1;
        pixels[EyeCrop.Size]=side==Right?1:-1;
    }

    private static void Interruptions()
    {
        var plan=Plan.DefaultTaps.Set(Left,Plan.DefaultTaps.LeftEye with {Mode=Hold})
            .Set(Right,Plan.DefaultTaps.RightEye with {Mode=Toggle});
        var outcomes=new List<object>();
        foreach(var (scenario,why) in new (string,End)[] {
            ("focus",End.Target),("recycled",End.Target),("menu",End.Menu),("unknown",End.Unknown),
            ("hidden",End.Hidden),("control",End.Control),("heartbeat",End.Heartbeat),("device",End.Device),
            ("clock",End.Clock),("stop",End.User),("loss",End.Device),("stale",End.Device),
            ("closing",End.Target),("cleanup",End.Cleanup) })
        {
            long now=1_000_000;
            var round=new Round(Fixtures.Target,1,Mode.On,0,
                scenario is "closing" or "cleanup"?1_600_000:Endurance.Seconds*1_000_000L,()=>now);
            round.Observe(Fixtures.Active);
            using var path=new OnsetStream(round,plan,()=>now);
            round.Ready();
            int n=0;
            var pixels=new float[EyeCrop.Pair];
            void Send(Intent side,bool valid=true)
            {
                now+=25_000;
                path.Guard(Fixtures.Active);
                Pattern(pixels,++n,side);
                path.Observe(new(1,n,now,n,n%3),pixels,valid);
                Array.Clear(pixels);
            }
            for(int i=0;i<63;i++) Send(i<24?None:i<36?Right:i<48?None:Left);
            Require(path.State is { LeftOwner.Mode:Hold,RightOwner.Mode:Toggle },"Holders "+scenario);
            Safety active=Fixtures.Active;
            switch(scenario)
            {
                case "focus": path.Guard(active with {Foreground=null}); break;
                case "recycled": path.Guard(active with {Foreground=Fixtures.Target with {Created=101}}); break;
                case "menu": path.Guard(active with { View=GameView.Menu }); break;
                case "unknown": path.Guard(active with { View=GameView.Unknown }); break;
                case "hidden": path.Guard(active with { Minimized=true }); break;
                case "control": path.Guard(active with { Connected=false }); break;
                case "device": path.Guard(active with { Healthy=false }); break;
                case "heartbeat": now+=Round.Heartbeat; path.Guard(); break;
                case "clock": now--; path.Guard(); break;
                case "stop": path.Stop(); break;
                case "stale":
                case "loss":
                    if(scenario=="loss") Send(None,false);
                    else { now+=Ticket.Deadline; path.Guard(); }
                    Require(path.State is {Any:false,NeedConfirmation:true},"No hold on loss");
                    for(int i=0;i<6;i++) Send(Left);
                    Require(path.State is {Any:false,Confirmation:not null},"No auto-confirmation");
                    for(int i=0;i<100 && !round.Ending;i++) Send(Left);
                    break;
                default:
                    now+=25_000;
                    path.Guard();
                    Require(round.Reason==End.Complete && !path.State.Any,"Final deadline");
                    if(scenario=="closing") path.Guard(active with {Foreground=null});
                    break;
            }
            Require(round.Ending && !path.State.Any && path.State.Light==None,"Immediate release "+scenario);
            long changes=path.State.Changes;
            Send(Left);
            Require(path.State.Changes==changes && !path.State.Any,"Late result "+scenario);
            path.Dispose();
            round.Released(path.Clean && scenario!="cleanup");
            var totals=path.Totals;
            Require(path.Clean && !round.Usable && round.Reason==why && totals.Complete &&
                totals.L is {Holds:1,Released:1} && totals.R is {Locks:1,Released:1},
                "Stop reason or owner "+scenario+" "+round.Reason);
            outcomes.Add(new {scenario,round.Reason,round.Usable,path.Clean,
                Left=ActionsByEye.Of(totals.L),Right=ActionsByEye.Of(totals.R)});
        }
        Host.Save("guard.json",outcomes);
        Console.WriteLine($"PASS {outcomes.Count} interruptions during hold + toggle, no late reactivation");
    }

    private static void LongRun()
    {
        var watch=Stopwatch.StartNew();
        long now=1_000_000;
        var owner=new Round(Fixtures.Target,1,Mode.On,Study.WarmUs,Endurance.Seconds*1_000_000L,()=>now);
        owner.Observe(Fixtures.Active);
        using var stream=new OnsetStream(owner,Plan.DefaultTaps,()=>now);
        owner.Ready();
        var slice=owner.Window!.Value;
        var recorder=new Endurance(slice);
        using var usage=new Resources(slice,null);
        // Synthetic resource counters and clock. Only the CPU model and action code execute for real.
        void SampleAt(int second) => usage.Add(new(slice.From+second*1_000_000L,
            new(second*3_000_000L,120L<<20,100L<<20,100),
            new(second*5_000_000L,200L<<20,150L<<20,80),null));
        var pixels=new float[EyeCrop.Pair];
        const int hz=40;
        const int count=Endurance.Seconds*hz;
        int n=0;
        for(int i=-Study.WarmSeconds*hz;i<count;i++)
        {
            long at=slice.From+i*25_000L;
            now=at;
            if(i>=0 && i%hz==0) SampleAt(i/hz);
            stream.Guard(Fixtures.Active);
            Require(!owner.Ending,"Unexpected interruption at "+i);
            int step=i%80;
            Pattern(pixels,++n,step is >=12 and <22?Left:step is >=42 and <53?Right:None);
            var key=new Ticket(1,n,at,n,n%3);
            now+=7_000; // deterministic latency for histogram and boundary assertions
            var result=stream.Observe(key,pixels,true);
            Array.Clear(pixels);
            recorder.Record(key,result.At,result.Accepted);
        }
        now=slice.Until;
        stream.Guard();
        SampleAt(Endurance.Seconds);
        Require(owner.Reason==End.Complete && !stream.State.Any,"End of virtual 30 minutes");
        stream.Dispose();
        owner.Released(stream.Clean);
        var data=usage.Summary();
        var report=recorder.Seal(owner,count,count,n,data,stream);
        var a=report.Actions;
        Require(report.Review=="Complete" && report.Flow is {Fresh:count,Stale:0,Unusable:0,MaxGapMs:25} &&
            report.Periods.All(p=>p is {Fresh:12000,Processed:12000,FreshP95Ms:7}) &&
            a is {LeftLights:900,RightLights:900,LeftTaps:900,RightTaps:900,Losses:0,Matched:true,Cleared:true} &&
            a.SessionLeft.Releases==900 && a.SessionRight.Releases==900 &&
            data.AverageLogicalCores==.8 && data.SecondHalfDeltaMiB==0,"Long report "+a);
        string Review(ResourcesReport r,SegmentReport[]? parts=null,ActionReport? actions=null) =>
            Endurance.Review(parts??report.Periods,r,report.Flow,actions??a);
        var degraded=report.Periods.ToArray();
        degraded[5]=degraded[5] with {Fresh=9000};
        Require(Review(data,degraded)=="Review" && Review(data with {SecondHalfDeltaMiB=64})=="Review" &&
            Review(data with {HandlesEnd=data.HandlesStart+100})=="Review" &&
            Review(data with {Samples=1800})=="Coverage" && Review(data,actions:a with {Matched=false})=="Actions",
            "Long run review conditions");
        watch.Stop();
        Host.Save("long.json",new {
            Source="30 分钟虚拟时钟，输入、延迟、资源点均为构造。实际执行单个构造 TCN 的 CPU 推理和内存动作。",
            Clock="simulated",Resources="simulated",WallSeconds=watch.Elapsed.TotalSeconds,
            WarmSeconds=Study.WarmSeconds,Seconds=Endurance.Seconds,Result=report
        });
        Console.WriteLine($"PASS simulated 1800s 6x12000 predictions 900+900 taps released; wall={watch.Elapsed.TotalSeconds:F2}s");
    }
}
