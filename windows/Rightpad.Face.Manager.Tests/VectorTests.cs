using Rightpad.Face.Core;
using Rightpad.Face.Stream;
using static Rightpad.Face.Core.ExampleFault;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Manager.Tests;

internal static partial class Program
{
    private static readonly SignalProfile Profile = new(new(1,1,1,640,480,50,new(0,0,1,1)));
    private static ActionRule Button(string name, TriggerMode mode = Hold) =>
        new(true,new(BindingKind.Xbox,name),mode);
    private static FacePlan Plan => new(Button("LT"),Button("RT"),Button("A"),Button("X"),Button("Y"));

    private static WorkerRun Vectors(VectorCase scenario, FacePlan? plan = null, WorkerManager? owner = null) =>
        (owner ?? new WorkerManager()).StartVectors(folder,scenario,plan ?? Plan,Profile,
            Limits with { Age = Ms(1500) }, Grace);

    private static async Task Clean(WorkerRun r)
    {
        r.Stop();
        Check(r.Simulation is { Held:false, Confirmed:false }, "stop failed to clear");
        Check(await Finish(r) is { Fault:None, Code:0, Acknowledged:true, Forced:false }, "abnormal exit");
    }

    private static async Task Five()
    {
        await using var r = Vectors(VectorCase.Sequence);
        await Until(() => r.State.Results >= 52 || !r.State.Active);
        Check(r.Simulation is { Confirmed:true, Changes:10, Held:false }, $"five movements {r.Simulation}");
        for (int i = 0; i < 5; i++)
        {
            var a = r.ReadChange(2*i+1)!.Value;
            var b = r.ReadChange(2*i+2)!.Value;
            Check(a.Action == (FaceAction)i && a.Down && !b.Down && a.Key == Plan[a.Action].Binding &&
                a.Holder == b.Holder && b.At > a.At && b.Remaining == 0, "lost ordered pair");
            Console.WriteLine($"  {a.Action} -> {a.Key.Key}, holder {a.Holder}, released");
        }
        await Clean(r);
    }

    private static async Task Interrupted(VectorCase scenario)
    {
        await using var r = Vectors(scenario);
        var end = await Finish(r);
        var fault = end.Fault;
        Check(fault == (scenario switch
        {
            VectorCase.Partial => HeartbeatTimeout,
            VectorCase.Stall => InferenceTimeout,
            VectorCase.Disconnect => ChannelLost,
            VectorCase.Exit when fault is WorkerExited or ChannelLost => fault,
            _ => IncompatibleProtocol
        }), $"wrong fault {fault}");
        if (scenario == VectorCase.Exit) Check(end.Code == 73, "exit not observed");
        if (scenario == VectorCase.OldCapability)
            Check(r.Simulation?.Changes == 0, "capability downgrade");
        else
            Check(r.Simulation is { Held:false, Changes:2 } &&
                r.ReadChange(1) is { Down:true, Action:Brows } &&
                r.ReadChange(2) is { Down:false, Reason:StopReason.Fault }, "fault failed to revoke");
    }

    private static async Task Timed(int duration)
    {
        await using var r = Vectors(VectorCase.Freeze,Plan with { Brows = Button("A",Tap) with { TapMs = duration } });
        await Until(() => r.Simulation?.Changes >= 1);
        // No UI, incoming samples or commands during this wait. Reads do not advance time.
        await Task.Delay(duration + 100);
        var release = r.ReadChange(2)!.Value;
        var start = r.ReadChange(1)!.Value;
        double late = (release.ProcessedAt - release.At).TotalMilliseconds;
        Console.WriteLine($"  tap={duration} ms, late={late:F3} ms, precise={r.PreciseDeadline}, results={r.State.Results}");
        Check(r.State is { Active:true, Results:7 } && r.Simulation is { Held:false, Changes:2 } &&
            release.At-start.At == Ms(duration) && late is >= 0 and < 100 &&
            release.Reason == StopReason.None, "tap relied on frame or timeout");
        Check((await Finish(r)).Fault == HeartbeatTimeout, "frozen worker");
    }

    private static async Task<int> VectorTests()
    {
        await Test("five named gestures, anchors, reversed category order", Five);
        if (passed == 0) return 1;
        foreach (var scenario in new[] { VectorCase.QuietJaw, VectorCase.LateBrow })
            await Test($"no press from {scenario}", async () =>
            {
                await using var r = Vectors(scenario,Plan with { JawLeft = Button("X") with { Trigger=10, Release=5 } });
                await Until(() => r.State.Results >= 15 || !r.State.Active);
                Check(r.Simulation is { Confirmed:true, Changes:0, Held:false } &&
                    r.State.Results >= 15, "spurious press or stalled session");
                await Clean(r);
            });
        await Test("reopen on capture change retains only pause and confirmation requirement", async () =>
        {
            var owner = new WorkerManager();
            await using var first = Vectors(VectorCase.Jump,owner:owner);
            await Until(() => first.Simulation?.Candidate != null);
            var before = first.Simulation!.Value;
            await Clean(first);
            await using var r = owner.StartVectors(folder,VectorCase.Hold,Plan,Profile,Limits,Grace,
                requireReconfirmation:true);
            var v = r.Simulation!.Value.Version;
            Check(!r.ReleaseAll(before.Version) && r.ReleaseAll(v), "stale command or startup release");
            await Until(() => r.Simulation?.Candidate != null);
            var s = r.Simulation!.Value;
            Check(s is { Paused:true, NeedsConfirmation:true, Changes:0 } &&
                !r.SetPaused(s.Version,false) && !r.Confirm(s.Version,before.Candidate!) &&
                r.Confirm(s.Version,s.Candidate!), "old confirmation or blocked reacquisition");
            Check(r.Simulation is { Paused:true, Confirmed:true, NeedsConfirmation:false }, "auto resume");
            await Until(() => r.State.Results >= 12);
            Check(r.SetPaused(s.Version,false), "explicit resume failed");
            long n = r.State.Results;
            await Until(() => r.State.Results >= n+6);
            Check(r.Simulation is { Changes:0, Confirmed:true, Paused:false }, "replayed motion");
            await Clean(r);
        });
        foreach (var scenario in new[] { VectorCase.Blink, VectorCase.Mask })
            await Test(scenario.ToString(),async () =>
            {
                await using var r = Vectors(scenario);
                await Until(() => r.State.Results >= 18);
                Check(r.Simulation?.Changes == (scenario == VectorCase.Mask ? 2 : 0) &&
                    (scenario != VectorCase.Mask || r.ReadChange(1)?.Action == Brows), "spurious input");
                await Clean(r);
            });
        await Test("jump and explicit reconfirmation without pre-held press", async () =>
        {
            await using var r = Vectors(VectorCase.Jump);
            await Until(() => r.Simulation?.Candidate != null);
            var state = r.Simulation!.Value;
            Check(!state.Held && r.ReadChange(2)?.Reason == StopReason.TargetLost, "jump kept hold");
            Check(r.Confirm(state.Version,state.Candidate!), "confirmation failed");
            long n = r.State.Results;
            await Until(() => r.State.Results >= n+5);
            Check(r.Simulation is { Confirmed:true, Changes:2, Held:false }, "replayed held gesture");
            await Clean(r);
        });
        await Test("cover grace during active inference", async () =>
        {
            await using var r = Vectors(VectorCase.Cover);
            await Until(() => r.Simulation?.LossUntil != null);
            var due = r.Simulation!.Value.LossUntil;
            await Until(() => r.Simulation?.Held == false);
            Check(r.ReadChange(2) is { Reason:StopReason.LossTimeout } e && e.At >= due &&
                r.Simulation!.Value.Confirmed, "grace did not settle");
            await Clean(r);
        });
        await Test("release, old decision, pause and calibration", async () =>
        {
            await using var r = Vectors(VectorCase.Hold);
            await Until(() => r.Simulation?.Held == true);
            StreamVersion Version() => r.Simulation!.Value.Version;
            var before = Version();
            Check(r.ReleaseAll(before) && !r.ReleaseAll(before) && !r.ResetCapture(1), "source fence");
            Check(r.SetPaused(Version(),true) && r.SetCalibration(Version(),true) &&
                !r.SetPaused(Version(),false) && r.SetCalibration(Version(),false) && r.SetPaused(Version(),false),
                "pause bypass");
            long previous = r.State.Results;
            await Until(() => r.State.Results > previous+8 || !r.State.Active);
            Check(r.Simulation is { Held:false, Confirmed:true, Changes:2 }, "old motion replay");
            await Clean(r);
        });
        await Test("continuous simulated left mouse timeout and no rearm", async () =>
        {
            var mouse = Plan with { Brows = new(true,new(BindingKind.Mouse,"Left")), Safety = new(300,1) };
            await using var r = Vectors(VectorCase.Hold,mouse);
            await Until(() => r.Simulation?.Changes >= 2);
            long n = r.State.Results;
            await Until(() => r.State.Results >= n+5);
            Check(r.ReadChange(2) is { Reason:StopReason.MouseTimeout, Down:false } up &&
                up.At - r.ReadChange(1)!.Value.At >= Ms(1000) &&
                r.Simulation is { Confirmed:true, Changes:2, Held:false }, "mouse protection");
            await Clean(r);
        });
        await Test("plan swap releases original key and requires new confirmation", async () =>
        {
            await using var r = Vectors(VectorCase.Hold);
            await Until(() => r.Simulation?.Held == true);
            var v = r.Simulation!.Value.Version;
            Check(!r.ChangePlan(v, Plan with { Brows = new(true) }) && r.Simulation?.Held == true,
                "invalid draft changed a live plan");
            Check(r.ChangePlan(v, Plan with { Brows = Button("B") }) && !r.ChangePlan(v, Plan),
                "stale change");
            await Until(() => r.Simulation?.Candidate != null);
            Check(r.Simulation is { Confirmed:false, Held:false, Changes:2 } &&
                r.ReadChange(2) is { Reason:StopReason.Reconfigured, Key.Key:"A", Down:false },
                "lost original holder");
            await Clean(r);
        });
        foreach (int ms in new[] {1,25,200}) await Test($"unattended tap {ms}", () => Timed(ms));
        foreach (var fault in new[] { VectorCase.OldCapability, VectorCase.BadValue, VectorCase.BadFlags,
            VectorCase.MissingFlag, VectorCase.BadFrame, VectorCase.Replay, VectorCase.OldResult,
            VectorCase.Partial, VectorCase.Stall, VectorCase.Disconnect, VectorCase.Exit })
            await Test($"reject {fault}", () => Interrupted(fault));
        await Test("slow shutdown releases immediately, clean restart", async () =>
        {
            var owner = new WorkerManager();
            await using var r = Vectors(VectorCase.SlowClose,Plan with { Brows = Button("B",Toggle) },owner);
            await Until(() => r.Simulation?.Held == true);
            var old = r.Simulation!.Value.Version;
            r.Stop();
            Check(!r.Completion.IsCompleted && r.ReadChange(2)?.Reason == StopReason.Closed, "blocked stop");
            Check((await Finish(r)).Forced, "slow close");
            await using var next = Vectors(VectorCase.Hold,owner:owner);
            await Until(() => next.Simulation?.Held == true);
            Check(!next.ReleaseAll(old) && next.Simulation?.Held == true, "stale command");
            await Clean(next);
        });
        Console.WriteLine($"{passed}/{total} passed");
        return passed == total ? 0 : 1;
    }
}
