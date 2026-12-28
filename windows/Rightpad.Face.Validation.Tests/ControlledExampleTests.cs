using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private sealed class ProbeFixture : IDisposable
    {
        internal readonly ManualClock Clock = new();
        internal readonly ValidationWorkspace Owner;
        internal readonly ScheduledSimulation Sim;
        internal readonly ExamplePattern Pattern;

        internal ProbeFixture(ExamplePattern pattern, ActionRule rule, int? rate = null,
            CalibrationSet? levels = null, int deadline = 3000)
        {
            Pattern = pattern;
            var settings = TrialSettings.Empty.WithRule(pattern.Action,rule) with { RecognitionLimit=rate };
            Owner = new(new MemoryValidationStore(Initial with { Settings=settings, Calibration=levels ?? new() }));
            Sim = Owner.StartExample(Limits with { Inference=Ms(deadline) }, pattern.Action, Clock);
            var token = Sim.Snapshot.Version;
            Check(Sim.Heartbeat(token,Ms(0)), "startup");
            var candidate = new ExampleFrame(token,1,Ms(0));
            Sim.Observe(ExampleDevices.Observe(candidate,settings.Capture,null,Neutral,false));
            Check(Owner.BeginProbe(pattern) == null && Sim.Confirm(candidate), "candidate auto-confirmed");
            Check(Owner.BeginProbe(pattern) == null, "used stale natural");
            SendRest();
        }

        internal void SendRest(long track = 1)
        {
            Clock.Advance(1);
            var snapshot = Sim.Snapshot;
            var frame = new ExampleFrame(snapshot.Version,(snapshot.Observation?.Frame.Number ?? 0)+1,Sim.Elapsed);
            Sim.Observe(new(frame,frame.CapturedAt,1,1,track,true,Neutral));
        }

        internal ProbeId Start() => Owner.BeginProbe(Pattern) ?? throw new InvalidOperationException("probe refused");

        internal void Play(ProbeId id, int count = 7)
        {
            int[] deltas = [1,100,50,50,50,45,100];
            for (int i = 0; i < count; i++)
            {
                Clock.Advance(deltas[i]);
                Check(Sim.SupplyProbe(id,i), "sample refused " + i);
            }
        }

        internal ProbeId Complete()
        {
            var id = Start();
            Play(id);
            Check(Sim.Snapshot.Probe.Phase == ProbePhase.Finished, "not a complete example");
            return id;
        }

        public void Dispose() => Owner.Dispose();
    }

    private static void ProbeEye()
    {
        var basis = new CalibrationBasis(1,1,new());
        var levels = new CalibrationSet(new(LeftEye:new(basis,10)),LeftEye:new(basis,60));
        foreach (bool calibrated in new[] { false,true })
        {
            using var f = new ProbeFixture(new(LeftEye,calibrated ? 43 : 66,20),
                Rule("A"),calibrated ? 15 : null,calibrated ? levels : null);
            var first = f.Complete();
            var before = f.Sim.Snapshot;
            Check(before.Facts.Last is { Result:RoundResult.NotTriggered, Peak:66,
                Reason:DecisionReason.BelowTrigger } && !before.Held, "wrong original peak");
            var suggested = f.Owner.Draft.LeftEye.AdjustSensitivity(true);
            var id = f.Owner.TryReplay(first,suggested)!;
            var boundary = f.Sim.Snapshot;
            Check(id != null && boundary.Confirmed && boundary.TargetRevision == before.TargetRevision &&
                boundary.Version == (before.Version with { Decision=before.Version.Decision+1 }) &&
                boundary.Observation == null && boundary.Facts.Evaluated == null && !boundary.Held &&
                boundary.Probe.Phase == ProbePhase.WaitingForNatural && boundary.Next == before.Next &&
                f.Owner.Saved.LeftEye.Trigger == 70 && f.Owner.Draft.LeftEye == suggested &&
                f.Owner.Dirty && f.Owner.Changes.Length == 1, "trial boundary");
            Check(!f.Sim.SupplyProbe(id!,0) && !f.Sim.SupplyProbe(id!,1) &&
                f.Sim.Observe(before.Observation!.Value) == HoldChange.Ignored &&
                !f.Sim.Confirm(before.Observation.Value.Frame), "reused confirmation or old natural");
            f.Play(id!);
            var after = f.Sim.Snapshot;
            Check(after.Facts.Last is { Result:RoundResult.Completed, Peak:66,
                Decision.Signals.RightEye:20, Contribution.Active:false } &&
                after.Facts.Last.Decision.Frame.Number > before.Observation!.Value.Frame.Number &&
                after.Facts.Last.Id.Number > before.Facts.Last!.Id.Number &&
                after.Probe.Phase == ProbePhase.Finished && after.Probe.Trial &&
                after.Probe.Admitted == before.Probe.Admitted && after.Probe.Skipped == (calibrated ? 2 : 0) &&
                after.Confirmed && !after.Held && f.Owner.Confirmed == (calibrated ? levels : new CalibrationSet()),
                "wrong identity, scale, filtering or result");
            var eye = after.Facts.Last!;
            Check(eye.FinishedAt == eye.RelaxedAt && eye.FinishedAt == eye.Contribution!.RemovedAt &&
                eye.FinishedAt == after.Now && before.Facts.Last!.FinishedAt == before.Now, "eye completion");
            Console.WriteLine($"  Eye raw {f.Pattern.Strength}, calibrated peak {eye.Peak}, 70/55 missed -> 65/50 completed, " +
                $"decision {before.Version.Decision}->{after.Version.Decision}, admitted {after.Probe.Admitted}, " +
                $"skipped {after.Probe.Skipped}, target revision {after.TargetRevision}, saved 70/55, " +
                $"press +{(eye.Decision!.At-eye.Started).TotalMilliseconds} ms, " +
                $"release and finish +{(eye.FinishedAt-eye.Started)?.TotalMilliseconds} ms");
        }
    }

    private static void ProbePersonalRule()
    {
        var rule = Rule("B") with { Trigger=78, Release=52, DelayMs=125 };
        using var f = new ProbeFixture(new(LeftEye,75,18), rule);
        var first = f.Complete();
        var before = f.Sim.Snapshot;
        Check(before.Facts.Last?.Result == RoundResult.NotTriggered &&
            before.Facts.Last.Peak == 75, "custom threshold ignored");
        var proposed = rule with { Trigger=73, Release=47 };
        var replay = f.Owner.TryReplay(first,proposed);
        Check(replay != null, "custom gap refused");
        f.Play(replay!);
        var after = f.Sim.Snapshot;
        Check(after.Facts.Last is { Result:RoundResult.Completed } result &&
            result.Plan.LeftEye == proposed && result.SpanAtLine == Ms(150) &&
            result.Decision?.Signals.RightEye == 18 && result.FinishedAt == after.Now &&
            f.Owner.Draft.LeftEye == proposed && f.Owner.Saved.LeftEye == rule && !after.Held,
            "personal gap, delay, binding or baseline changed");
        Console.WriteLine($"  Eye 75, 78/52 missed -> 73/47 completed, gap 26, delay 125 ms, " +
            $"first qualifying sample at 150 ms, versions {before.Version.Decision}->{after.Version.Decision}");
    }

    private static void ProbeTiming()
    {
        foreach (int? rate in new int?[] { null,15,16,19,20,90 })
        {
            using var f = new ProbeFixture(new(Brows,88),Rule("Y",Tap,200),rate);
            var first = f.Start();
            f.Play(first);
            var before = f.Sim.Snapshot;
            if (rate == 20)
            {
                Check(before.Probe.Phase == ProbePhase.Interrupted && before.Facts.Last == null &&
                    before.Facts.LastStop == StopReason.Gap && !f.Owner.Dirty, "invented final sample");
                Console.WriteLine($"  {rate} FPS filtered evidence, no completed timing claim");
                continue;
            }
            Check(before.Facts.Last is { Result:RoundResult.NotTriggered, Reason:DecisionReason.WaitingDelay }
                original && original.SpanAtLine == Ms(195) && original.FinishedAt == before.Now &&
                original.RelaxedAt == before.Now, "tail credited as duration");
            var id = f.Owner.TryReplay(first,f.Owner.Draft.Brows with { DelayMs=190 })!;
            f.Play(id);
            var after = f.Sim.Snapshot;
            Check(after.Facts.Last is { Result:RoundResult.Completed, Contribution.Expired:true } done &&
                done.SpanAtLine == Ms(195) && done.Decision?.Signals.Brows == 88 &&
                done.Plan.Brows == Rule("Y",Tap,190) && done.Contribution.RemovedAt < done.RelaxedAt &&
                after.Probe.Admitted == before.Probe.Admitted && f.Owner.Saved.Brows.DelayMs == 200,
                "wrong timing under " + rate);
            var replay = after.Facts.Last!;
            Check(replay.FinishedAt == replay.RelaxedAt && replay.FinishedAt == after.Now &&
                replay.Contribution!.RemovedAt - replay.Since == Ms(220), "wrong completion time");
            Console.WriteLine($"  Brows cap {rate?.ToString() ?? "follow"}, effective {replay.SpanAtLine?.TotalMilliseconds} ms, " +
                $"200 missed -> 190 tapped Y and relaxed, versions {before.Version.Decision}->{after.Version.Decision}, " +
                $"admitted {after.Probe.Admitted}, skipped {after.Probe.Skipped}, from onset " +
                $"press +{(replay.Decision!.At-replay.Since)?.TotalMilliseconds} ms, " +
                $"expiry +{(replay.Contribution!.RemovedAt-replay.Since)?.TotalMilliseconds} ms, " +
                $"finish +{(replay.FinishedAt-replay.Since)?.TotalMilliseconds} ms");
        }
    }

    private static void ProbeGuards()
    {
        foreach (string change in new[] { "target","rate","scope","pause","edit","calibrate",
            "clear","stale","capture","worker","save","lost","prior" })
        {
            using var f = new ProbeFixture(new(Brows,66),Rule("Y"));
            var w = f.Owner;
            var sim = f.Sim;
            if (change == "save") w.Edit(w.Draft with { Preview=false });
            var first = f.Complete();
            var version = sim.Snapshot.Version;
            switch (change)
            {
                case "target": f.SendRest(9); break;
                case "rate": w.Edit(w.Draft with { RecognitionLimit=15 }); w.Discard(); break;
                case "scope": w.SetScope(null); break;
                case "pause": sim.Pause(version); break;
                case "edit":
                    w.Edit(w.Draft with { Brows = Rule("Y",delay:50) });
                    Check(!sim.Snapshot.Confirmed, "ordinary edit kept consent");
                    break;
                case "calibrate": w.BeginCalibration(); break;
                case "clear": sim.ReleaseAll(version); break;
                case "stale": f.Clock.Advance(500); break;
                case "capture": w.Edit(w.Draft with { Capture=new(Fps:60) }); break;
                case "worker": sim.Fail(version,ExampleFault.WorkerExited); break;
                case "save": Commit(w,w.Save()); break;
                case "lost":
                    f.Clock.Advance(1);
                    sim.Observe(new(new(version,100,sim.Elapsed),sim.Elapsed,null,0,0,false,default,true));
                    f.SendRest();
                    break;
                case "prior": f.Complete(); break;
            }
            var draft = w.Draft;
            Check(w.TryReplay(first,draft.Brows.AdjustSensitivity(true)) == null && w.Draft == draft,
                "stale trial " + change);
        }
        using var locked = new ProbeFixture(new(Brows,90),Rule("X",Toggle));
        var source = locked.Complete();
        Check(locked.Owner.TryReplay(source,Rule("X",Toggle).AdjustSensitivity(false)) == null &&
            locked.Sim.Snapshot.Brows.Contributing && !locked.Owner.Dirty, "lock copied or cleared");
    }

    private static void ProbeCancellation()
    {
        using var f = new ProbeFixture(new(Brows,66),Rule("Y"));
        var first = f.Complete();
        var w = f.Owner;
        var old = w.Draft.Brows;
        foreach (var invalid in new[] { old, Rule("X"), Rule("Y",Toggle), old with { Enabled=false },
            old with { TapMs=50 }, old with { Release=20 }, old.AdjustSensitivity(true) with { DelayMs=10 } })
            Check(w.TryReplay(first,invalid) == null && !w.Dirty, "foreign fields accepted");
        var next = old.AdjustSensitivity(true);
        var id = w.TryReplay(first,next)!;
        Check(id != null && w.TryReplay(first,next) == null && !f.Sim.CancelProbe(first) &&
            !f.Sim.SupplyProbe(first,0), "duplicate action");
        f.Play(id!,2);
        var before = f.Sim.Snapshot;
        Check(before.Held && f.Sim.CancelProbe(id!) && !f.Sim.CancelProbe(id!) &&
            !f.Sim.SupplyProbe(id!,2) && f.Sim.Snapshot.Held && w.Draft.Brows == next &&
            w.Saved.Brows == old, "cancellation undid trial or managed key");
        f.SendRest();
        Check(!f.Sim.Snapshot.Held && f.Sim.Snapshot.Facts.Last == before.Facts.Last &&
            f.Sim.Snapshot.Probe.Phase == ProbePhase.Cancelled, "replaced original summary");
    }

    private static void ProbeInterruption()
    {
        foreach (string reason in new[] { "manual", "pause", "clear", "timing", "change", "target" })
        {
            using var f = new ProbeFixture(new(Brows,66),Rule("Y"));
            var first = f.Complete();
            var prior = f.Sim.Snapshot.Facts.Last;
            var next = f.Owner.Draft.Brows.AdjustSensitivity(true);
            var trial = f.Owner.TryReplay(first,next)!;
            f.Play(trial,2);
            var sim = f.Sim;
            var version = sim.Snapshot.Version;
            Check(sim.Snapshot.Held && !sim.SupplyProbe(trial,1), "duplicate or setup");
            switch (reason)
            {
                case "manual":
                    f.SendRest();
                    Check(!sim.Snapshot.Held && sim.Snapshot.Facts.LastStop == StopReason.Incomparable,
                        "manual input suppressed or misattributed");
                    break;
                case "pause": sim.Pause(version); break;
                case "clear": sim.ReleaseAll(version); break;
                case "timing":
                    f.Clock.Advance(51);
                    Check(!sim.SupplyProbe(trial,2), "timestamp changed to fit recipe");
                    break;
                case "change": f.Owner.Edit(f.Owner.Draft with { RecognitionLimit=19 }); break;
                case "target": f.SendRest(4); break;
            }
            Check(sim.Snapshot.Probe.Phase == ProbePhase.Interrupted &&
                sim.Snapshot.Facts.Last == prior && !sim.SupplyProbe(trial,2) &&
                f.Owner.Draft.Brows == next && f.Owner.Dirty && !sim.CancelProbe(trial),
                "interrupted sample replaced summary or draft: " + reason);
        }
    }

    private static void ProbePendingTap()
    {
        var rule = Rule("Y",Tap,190) with { TapMs=200 };
        using var f = new ProbeFixture(new(Brows,88),rule);
        var id = f.Start();
        f.Play(id);
        var sim = f.Sim;
        var state = sim.Snapshot;
        Check(state.Held && state.Facts.Current?.RelaxedAt != null && state.Facts.Last == null &&
            state.Probe.Phase == ProbePhase.Playing && f.Owner.TryReplay(id,rule.AdjustSensitivity(true)) == null,
            "held tap replayed");
        f.Clock.Advance(100);
        Check(!sim.CancelProbe(id) && sim.Snapshot.Facts.Last?.Contribution?.Expired == true &&
            sim.Snapshot.Probe.Phase == ProbePhase.Finished && !sim.Snapshot.Held, "cancel beat prior expiry");
        Check(f.Owner.TryReplay(id,rule.AdjustSensitivity(false)) != null, "released tap not eligible");
    }

    private static void ProbeContinuity()
    {
        foreach (int gap in new[] { 100,101 })
        {
            using var f = new ProbeFixture(new(Brows,66), Rule("Y"));
            var source = f.Complete();
            var prior = f.Sim.Snapshot.Facts.Last;
            f.Clock.Advance(60);
            var trial = f.Owner.TryReplay(source, Rule("Y").AdjustSensitivity(true));
            Check(trial != null, "rejected fresh source");
            f.Clock.Advance(gap-60);
            Check(f.Sim.SupplyProbe(trial!,0) == (gap == 100), "lost pre-trial interval");
            var state = f.Sim.Snapshot;
            Check(state.Probe.Phase == (gap == 100 ? ProbePhase.Playing : ProbePhase.Interrupted) &&
                state.Facts.Last == prior && !state.Held && f.Owner.Dirty &&
                (state.Observation != null) == (gap == 100), "untrusted boundary accepted");
        }
        using var other = new ProbeFixture(new(Brows,66), Rule("Y"));
        var snapshot = other.Sim.Snapshot;
        var probe = other.Start();
        Check(other.Sim.BeginObservation(snapshot.Version,snapshot.TargetRevision,0,Brows) == null,
            "another observation claimed the initial rest");
        other.Play(probe);
        Check(other.Sim.Snapshot.Probe.Phase == ProbePhase.Finished, "lost probe ownership");
    }

    private static void ProbeDeadlines()
    {
        foreach (int delta in new[] { -1,0,1 })
        {
            using var f = new ProbeFixture(new(Brows,66),Rule("Y"),deadline:101);
            var first = f.Complete();
            f.Clock.Advance(101+delta);
            var trial = f.Owner.TryReplay(first,Rule("Y").AdjustSensitivity(true));
            Check((trial != null) == (delta < 0) && f.Owner.Dirty == (delta < 0), "boundary " + delta);
            if (delta < 0)
            {
                f.Clock.Advance(1);
                Check(!f.Sim.SupplyProbe(trial!,0), "trial renewed health");
            }
            Check(!f.Sim.Snapshot.Active && f.Sim.Snapshot.Fault == ExampleFault.InferenceTimeout &&
                !f.Sim.Snapshot.Held && f.Sim.Snapshot.Probe.Phase == ProbePhase.Interrupted,
                "missed exact expiry");
        }
    }
}
