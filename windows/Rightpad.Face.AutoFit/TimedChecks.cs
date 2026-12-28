using System.Diagnostics;
using System.Windows.Threading;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using static Rightpad.Face.PersonalFit.LogicChecks;

namespace Rightpad.Face.PersonalFit;

// The producer supplies only pixels and source time. The final pass has
// no prompts. The lamp fixture never sets a lamp or injects a prediction.
internal static class TimedChecks
{
    // Independent ground truth owned exclusively by the drawing producer.
    // No predictions, prompts or poses are sent to the network.
    private sealed class Audit
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<long,(int Pose,long Elapsed)> events = new();
        private readonly HashSet<int> holds = [];
        private readonly HashSet<int> blinks = [];
        private readonly List<long> onsets = [], releases = [];
        private Intent prior;
        private int unexpected, broken;
        internal void Published(long n, int pose, View view)
        {
            if (view.Stage == Stage.Lighting) events[n] = (pose,view.Now-view.Began);
        }
        internal void Seen(Ticket key, Light signal,long age)
        {
            if (!events.TryGetValue(key.Source,out var draw)) return;
            int cycle = (int)(draw.Elapsed/8_000_000);
            long phase = draw.Elapsed%8_000_000;
            int slot = 2*cycle+(phase<4_000_000 ? 0 : 1);
            Intent target = draw.Pose is 1 or 2 ? (Intent)draw.Pose : Intent.None;
            if (draw.Pose==3) blinks.Add(slot);
            if (signal.Side != Intent.None && signal.Side != target) unexpected++;
            if (signal.Side != prior)
            {
                if (signal.Side != Intent.None)
                {
                    if (!holds.Add(slot)) broken++;
                    long at = phase - (draw.Pose==2 ? 1_200_000 : 4_700_000);
                    onsets.Add(at+age);
                }
                else if (prior != Intent.None)
                {
                    if (target==prior) broken++;
                    releases.Add(phase-(prior==Intent.Right ? 2_500_000 : 6_000_000)+age);
                }
                prior = signal.Side;
            }
        }
        internal void Verify(bool minute, int starts)
        {
            int count = minute ? 15 : 2;
            Require(holds.Count>0 && releases.Count>0, "No complete event");
            Console.WriteLine($"EVENTS expected={count} holds={holds.Count} releases={releases.Count} blinks={blinks.Count} wrong={unexpected} breaks={broken}");
            Console.WriteLine($"ONSET {Latencies(onsets)}");
            Console.WriteLine($"RELEASE {Latencies(releases)}");
            Require(holds.Count==count && releases.Count==count && starts==count &&
                blinks.Count==count && unexpected==0 && broken==0 && prior==Intent.None &&
                onsets.All(t=>t>0) && releases.All(t=>t>0), "Drawn hold, blink or release violation");
        }
    }

    private static int Draw(View v)
    {
        long elapsed = v.Now-v.Began;
        if (v.Stage == Stage.Lighting)
        {
            return (elapsed % 8_000_000) switch
            {
                >= 1_200_000 and < 2_500_000 => 2,
                >= 3_450_000 and < 3_750_000 => 3,
                >= 4_700_000 and < 6_000_000 => 1,
                >= 7_050_000 and < 7_350_000 => 3,
                _ => 0
            };
        }
        if (v.Stage != Stage.Cue) return 0;
        if (v.Exam && v.Question.Kind==TaskKind.Hold) return elapsed>=520_000 ? (int)v.Target : 0;
        if (v.Target == Intent.None) return elapsed is >= 550_000 and < 740_000 ? 3 : 0;
        return elapsed is >= 520_000 and < 1_090_000 ? (int)v.Target : 0;
    }

    private static void Publish(FrameBridge bridge,byte[] pixels,long source)
    {
        long at=Stopwatch.GetTimestamp();
        long n=bridge.Slots.Published+1;
        byte[] packet = Readings.Pack(new(60,n,Time.Us(at)),
            new FrameInfo(new(3840,2160,60,1,"NV12"),source,default));
        bridge.Slots.PublishFixture(pixels,at,slot => bridge.Slots.Metadata(slot,n,at,source,packet,null));
    }

    private static string Latencies(List<long> times)
    {
        var sorted = times.Order().ToArray();
        double Ms(double f) => sorted[(int)Math.Ceiling(f*sorted.Length)-1]/1000.0;
        return $"samples={times.Count} medianMs={Ms(.5):F3} p95Ms={Ms(.95):F3} p99Ms={Ms(.99):F3} maxMs={Ms(1):F3}";
    }

    // This process can only use pictures produced by DrawnFace. It runs
    // before the timed session and closes its trainer and encrypted file.
    internal static async Task Seed()
    {
        Require(!Host.Claimed,"Drawing seed only");
        var vault=Vault.Fixture();
        Require(vault.List().Length==0,"Existing synthetic reference");
        string dir=Directory.CreateDirectory(Path.Combine(Host.Evidence,"reference")).FullName;
        var art=Enumerable.Range(0,4).Select(k=>DrawnFace.Create(dir,k)).ToArray();
        using var set=new TrainingSet();
        try
        {
            string work=Directory.CreateDirectory(Path.Combine(Host.TaskPath,"scratch","drawings")).FullName;
            await Locator.Run(Host.Runtime,work,true,default,async locator=>
            {
                using var bridge=new FrameBridge();
                long seq=0;
                async Task Input(int pose,int group=-1)
                {
                    for(int j=0;j<6;j++)
                    {
                        bool good=false;
                        Publish(bridge,art[pose],++seq);
                        await bridge.Take(locator,(k,site,pixels)=>
                        {
                            if(!Contract.ValidImage(pixels)) return;
                            if(group>=0) set.Add(group,Lesson.At(group),k,pixels);
                            good=true;
                        },default);
                        if(good) return;
                    }
                    throw new InvalidDataException("Reference crop");
                }
                for(int i=0;i<Lesson.Count;i++)
                {
                    if(Lesson.At(i)==Intent.None)
                    {
                        for(int j=0;j<48;j++) await Input(j is >=14 and <18 ? 3 : 0,i);
                    }
                    else
                    {
                        for(int j=0;j<5;j++) await Input(0);
                        for(int j=0;j<6;j++) await Input((int)Lesson.At(i));
                        await Input((int)Lesson.At(i),i);
                    }
                }
            });
        }
        finally { foreach(var raw in art) Array.Clear(raw); }
        Require(set.Freeze() && set.Method==Method.Automatic,"Reference split");
        using var trained=await Trainer.Fit(set,default,retain:true);
        using var retained=trained.Take()!;
        vault.Save(retained);
        Require(vault.List().Single().Current,"Synthetic publication");
        Console.WriteLine("PASS encrypted reference from isolated drawings");
    }

    internal static void Run(bool minute)
    {
        Require(!Host.Claimed,"Drawings only");
        var drawings = Enumerable.Range(0,4).Select(k=>DrawnFace.Create(Host.Evidence,k)).ToArray();
        try { Exercise(drawings,minute); }
        finally { foreach (var row in drawings) Array.Clear(row); }
        Console.WriteLine("PASS timed local workflow, zero retained samples, zero desktop windows");
    }

    internal static void Reload()
    {
        Require(!Host.Claimed,"Drawings only");
        string dir = Directory.CreateDirectory(Path.Combine(Host.Evidence,"reloaded")).FullName;
        var art = Enumerable.Range(0,4).Select(k=>DrawnFace.Create(dir,k)).ToArray();
        var vault = Vault.Fixture();
        var existing = vault.List().Single();
        try { Exercise(art,false,true); }
        finally { foreach (var row in art) Array.Clear(row); }
        Require(vault.List().Single()==existing,"Lamps changed version");
        vault.Delete(existing.Id);
        Require(!Path.Exists(vault.FixturePath),"Generated cleanup");
        LibraryChecks.CheckCpu();
        Console.WriteLine("PASS independent CPU lamps from encrypted graph; no fit");
    }

    private static void Exercise(byte[][] drawings,bool minute,bool load=false)
    {
        int started = 0, ended = 0, checkedPoses = 0;
        var prep = new List<long>();
        var lamps = new List<long>();
        var cpu = new List<long>();
        var audit = new Audit();
        var source = new List<int> { -1 };
        async Task Produce(FitRun run, bool lighting, FrameBridge bridge, CancellationToken stop)
        {
            long n=0;
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var view = run.Snapshot;
                    int pose = Draw(view);
                    if (!lighting) source.Add(pose);
                    else audit.Published(n+1,pose,view);
                    Publish(bridge,drawings[pose],++n);
                    await Task.Delay(12,stop);
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        }
        async Task Observe(FitRun run,bool lighting,CancellationToken stop)
        {
            Require(Interlocked.Increment(ref started) == (load ? 1 : lighting ? 3 : run.Exam ? 2 : 1) && (!load || lighting),"Capture count");
            await Source.Stream(run,lighting,(bridge,ct)=>Produce(run,lighting,bridge,ct),stop);
            Interlocked.Increment(ref ended);
        }

        using var process = Process.GetCurrentProcess();
        var vault = Vault.Fixture();
        var frozen=File.ReadAllBytes(vault.FixturePath);
        using var session = new FitRun(Observe,true,compare:load ? null : vault,allowSave:!load,loaded:load ? vault.Current() : null);
        session.InspectSignal = audit.Seen;
        session.InspectTime = (age,cost,light) =>
        {
            if (light) { lamps.Add(age); cpu.Add(cost); } else prep.Add(age);
        };
        session.InspectScores = rows =>
        {
            Require(ended==2 && started==2 && rows.Length==3,"Comparison outcome");
            foreach(var r in rows)
            {
                Console.WriteLine($"DRAWN {r.Method} left={r.Left} right={r.Right} missed={r.Miss} holdBreaks={r.Interrupted} errors={r.DiscreteErrors} onsetMs={Comparison.Report.Median(r.Onset):F2} releaseMs={Comparison.Report.Median(r.Release):F2} inferenceUs={Comparison.Report.Median(r.Inference)*1000:F2} cpuMs={r.CpuTicks/10000}");
                Require(r.Left==5 && r.Right==5 && r.Eligible && r.Inference.Count==rows[0].Inference.Count,"Replay mismatch");
            }
            Require(Comparison.Decide(rows,true).Pick==Method.Original,"Tie must keep original");
            Console.WriteLine("PASS independent prompts=12 scored=3 selected=1");
        };
        session.InspectDrawing = sets =>
        {
            var batch=sets[0];
            Require(sets.Length==2 && sets[1].Fit.Count>sets[0].Fit.Count && sets.All(x=>x.Fit.Concat(x.Check).All(y=>
                y.Side==Intent.None || source[(int)y.Source.Source]==(int)y.Side)),"Mislabeled gesture");
            Require(ended == 1 && started == 1,"Premature training");
            var all = batch.Fit.Concat(batch.Check).ToArray();
            foreach (var sample in all.Where(x => x.Side != Intent.None))
            {
                Require(source[(int)sample.Source.Source] == (int)sample.Side,"Wrong drawn action");
                checkedPoses++;
            }
            var natural = all.Where(x => x.Side == Intent.None).GroupBy(x => x.Segment).ToArray();
            Require(checkedPoses == 10 && natural.Length == 3 &&
                natural.All(g => g.Any(x=>source[(int)x.Source.Source]==3) &&
                                 g.Any(x=>source[(int)x.Source.Source]==0)), "Control events incomplete");
            Require(!batch.Check.Any(x=>batch.Fit.Any(t=>t.Segment==x.Segment)), "Segment leak");
            Console.WriteLine($"DRAWN train={batch.Fit.Count} withheld={batch.Check.Count} actionSources={checkedPoses} naturalWithBlink={natural.Length}");
        };
        var w = new FitWindow(session);
        Require(started==0 && w.Empty && session.Standalone==load,"Auto-start");
        if (load) Save(w,"independent");
        var timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
        var loop = new DispatcherFrame();
        long start = Time.Now, collect = 0, finish = 0, lit = 0, lightsEnd = 0;
        long collectCpu = 0, lightCpu = 0, beforeCpu = 0;
        int prompts = 0, wrong = 0, missed = 0, observed = 0, blink = 0, right = 0, left = 0;
        Exception? error = null;
        Stage beforeStage = Stage.Welcome;
        timer.Tick += (_,_) =>
        {
            try
            {
                w.Refresh();
                var v = w.Shown;
                Require(v.Now-start < 335_000_000 && !w.IsVisible, "Timed workflow");
                long dt = v.Now-v.Began;
                if (v.Stage != beforeStage && !v.Running)
                    Console.WriteLine($"DRAWN phase={v.Stage} elapsedMs={(v.Now-start)/1000}");
                beforeStage = v.Stage;
                switch(v.Stage)
                {
                    case Stage.Preview:
                        Require(v.Reason=="" && (collect==0 || v.Exam),"Guide interrupted at segment "+(v.Index+1)+" "+v.Reason);
                        if (!v.Stable || dt<500_000) break;
                        Save(w,"located-preview");
                        w.TestClick(-2);
                        if (w.Shown.Running && !v.Exam)
                        {
                            collect=w.Shown.Began;
                            beforeCpu=process.TotalProcessorTime.Ticks;
                        }
                        break;
                    case Stage.Cue:
                        if(v.Exam) Save(w,"exam-"+v.Question.Kind+(v.Pass==2 ? "-again" : ""));
                        else prompts |= 1 << v.Index;
                        goto case Stage.Settle;
                    case Stage.Settle:
                    case Stage.Relax:
                        Require(w.Empty,"Preview during cue");
                        break;
                    case Stage.Releasing:
                        if (finish == 0)
                        {
                            finish=v.Began;
                            collectCpu=process.TotalProcessorTime.Ticks-beforeCpu;
                            Save(w,"releasing");
                        }
                        break;
                    case Stage.Review:
                        Require(ended==1 && prompts==8191 && w.FixtureWiped && session.Counts()==(5,5,3,true),"Review missing trial");
                        if (dt<650_000) break;
                        Save(w,"located-review");
                        w.TestClick(-2);
                        Require(w.Shown.Stage==Stage.Training,"Training not started");
                        break;
                    case Stage.Training:
                        Require(started==1 && ended==1 && w.Empty, "Source active during fit");
                        Save(w,"training");
                        break;
                    case Stage.ExamReady:
                        Require(ended==1 && started==1 && checkedPoses==10 && !session.Pending && w.Empty,"Unexpected exam");
                        if(dt<650_000) break;
                        Save(w,"validation");
                        w.TestClick(-2);
                        break;
                    case Stage.Ranking:
                        Require(ended==2 && started==2 && w.Empty,"Open capture at replay");
                        Save(w,"ranking");
                        break;
                    case Stage.Trained:
                        Require(v.Winner==Method.Original && !session.Pending && ended==2 && started==2 && checkedPoses == 10 && w.Empty,"Preview auto-start");
                        if (dt<650_000) break;
                        Console.WriteLine($"DRAWN held-out evaluation={v.Check}");
                        Save(w,"trained");
                        w.TestClick(-2);
                        break;
                    case Stage.LampPreview:
                        if (!v.Stable || dt < 550_000) break;
                        Save(w,load ? "independent-preview" : "lamp-preview");
                        w.TestClick(-2);
                        if (w.Shown.Stage == Stage.Lighting)
                        {
                            lit=w.Shown.Began;
                            beforeCpu=process.TotalProcessorTime.Ticks;
                        }
                        break;
                    case Stage.Lighting:
                        int pose=Draw(v);
                        long phase = dt % 8_000_000;
                        bool stable = phase is >= 350_000 and < 1_200_000 or >= 1_500_000 and < 2_500_000
                            or >= 2_800_000 and < 3_450_000 or >= 3_600_000 and < 3_750_000
                            or >= 4_100_000 and < 4_700_000 or >= 5_000_000 and < 6_000_000
                            or >= 6_300_000 and < 7_050_000 or >= 7_200_000 and < 7_350_000 or >= 7_700_000;
                        if (stable)
                        {
                            var expected = pose is 0 or 3 ? Intent.None : (Intent)pose;
                            observed++;
                            if (v.Light.Side != expected)
                            {
                                if (v.Light.Side != Intent.None) wrong++;
                                else missed++;
                            }
                            else
                            {
                                if (pose==1) left++;
                                if (pose==2) right++;
                                if (pose==3) blink++;
                                Save(w,(load ? "independent-" : "lamp-")+pose);
                            }
                        }
                        if (!minute && dt>=9_000_000) w.TestClick(-2);
                        break;
                    case Stage.Finishing:
                        lightsEnd = v.Began;
                        lightCpu = process.TotalProcessorTime.Ticks-beforeCpu;
                        break;
                    case Stage.ConfirmSave:
                        throw new InvalidDataException("Duplicate save");
                    case Stage.Done when load:
                        Require(started==1 && ended==1 && session.Clear && w.FixtureWiped &&
                            v.Check==null && w.Shared==null && !session.CanSave,"Standalone end");
                        Save(w,"independent-done");
                        w.TestClick(-1);
                        Require(w.Ended && !w.Failed,"Standalone close");
                        loop.Continue=false;
                        break;
                    case Stage.Done:
                        Require(session.Saved==null && !session.Pending && v.Winner==Method.Original &&
                                vault.List().Single().Current,"Old model must never be saved a second time");
                        Require(ended == 3 && started == 3 && w.FixtureWiped && v.Check != null &&
                            v.Light.Side == Intent.None, "Completion");
                        if (dt < 630_000) break;
                        Save(w,"done");
                        Require(session.Clear && w.Shared==null,"Result before opt-in");
                        w.TestClick(-2);
                        Require(w.Ended && w.Shared == "RESULT PICK=Original OLD=Close SINGLE=Close" && !w.Failed, "Opt in");
                        loop.Continue=false;
                        break;
                    default: throw new InvalidDataException($"Unexpected step {v.Stage} {v.Reason}");
                }
            }
            catch (Exception ex) { error=ex; loop.Continue=false; }
        };
        w.TestClick(-2);
        timer.Start();
        try { Dispatcher.PushFrame(loop); }
        finally { timer.Stop(); }
        if (error != null) throw new InvalidDataException("Timed fixture stopped",error);
        Require(File.ReadAllBytes(vault.FixturePath).AsSpan().SequenceEqual(frozen),"Published data changed");
        if(!load) Console.WriteLine("PASS read-only current retained after tie");
        if (!load) Console.WriteLine($"PROMPTS ms={(finish-collect)/1000} segments=13 choices=0 heldout=True");
        Console.WriteLine($"FREE ms={(lightsEnd-lit)/1000} left={left} right={right} blinks={blink} observed={observed} missed={missed} wrong={wrong} starts={session.FixtureStarts}");
        if (!load) Console.WriteLine($"COLLECT {Latencies(prep)} cpuMs={collectCpu/10000}");
        Console.WriteLine($"LIGHTING {Latencies(lamps)} cpuMs={lightCpu/10000}");
        Console.WriteLine($"INFERENCE {Latencies(cpu)} hostPeakMiB={process.PeakWorkingSet64/1048576}");
        audit.Verify(minute,session.FixtureStarts);
        Require((load || finish-collect is >= 58_500_000 and < 63_000_000) && left>10 && right>10 && blink>1 &&
            wrong==0 && missed < observed/10 && session.FixtureStarts >= 2 && session.Clear &&
            lightsEnd-lit >= (minute ? FitRun.LampLimit : 9_000_000), "Timed source or lamp behaviour");
    }
}
