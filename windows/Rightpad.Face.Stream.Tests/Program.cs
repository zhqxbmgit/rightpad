using System;
using System.Runtime.CompilerServices;
using Rightpad.Face.Core;
using static Rightpad.Face.Stream.Admission;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);
    private static readonly TimeSpan Tick = TimeSpan.FromTicks(1);
    private static readonly ExampleLimits Limits = new(Ms(500), Ms(2000), Ms(2000), Ms(2000), Ms(2000));
    private static readonly Scene Person = new(1, 1, 41, true, FaceSignals.Natural);
    private static readonly Scene Two = Person with { Whole = 2 };
    private static readonly Scene Nobody = new(0, 0, 0, false, default);
    private static readonly Scene Covered = new(null, 0, 0, false, default, true);
    private static readonly Scene Wink = Person with { Signals = FaceSignals.Natural with { LeftEye = 95 } };

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? message = null)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static StreamSession Open(ExampleLimits? limits = null, int continuity = 500)
    {
        var s = new StreamSession(limits ?? Limits, Ms(continuity), FacePlan.Demo);
        Check(s.Ready(s.Version, TimeSpan.Zero));
        return s;
    }

    private static Inference Start(StreamSession s, int ms)
    {
        s.AdvanceTo(Ms(ms));
        Check(s.Capture(new(s.Version, (s.LastCapture?.Number ?? 0) + 1, s.Now)));
        return s.StartLatest() ?? throw new InvalidOperationException("No dispatch");
    }

    private static void Feed(StreamSession s, int ms, Scene scene, Admission expected = Observed)
    {
        var job = Start(s, ms);
        Check(s.Complete(job, s.Now, s.Now, scene) == expected);
    }

    private static Candidate Show(StreamSession s, int at = 1)
    {
        Feed(s, at, Person);
        return s.Candidate ?? throw new InvalidOperationException("No candidate");
    }

    private static StreamSession Confirmed()
    {
        var s = Open();
        Check(s.Confirm(Show(s)));
        Feed(s, 2, Person, Applied);
        Check(s.HasFreshRest(FaceAction.LeftEye));
        return s;
    }

    private static int passed, count;
    private static void Run(string name, Action test)
    {
        count++;
        try
        {
            test();
            Console.WriteLine($"PASS {name}");
            passed++;
        }
        catch (Exception e) { Console.WriteLine($"FAIL {name} {e}"); }
    }

    private static int Main()
    {
        foreach (int hz in new[] { 30, 60, 120 })
            foreach (int cost in new[] { 15, 25, 40 })
                Run($"rate {hz} fps / {cost} ms", () => Rates(hz, cost));
        Run("one in flight, latest waiting, completed loss not hidden", Overlap);
        Run("foreign, duplicated and replayed jobs", Replay);
        Run("duplicate, backward, future and cross-run captures", CaptureOrder);
        Run("VIDEO milliseconds never fabricated", Video);
        Run("integer counter normalization and invalid clocks", Clock);
        Run("independent capture, completion, receipt and application", Times);
        Run("fresh at receipt, expired at decision", Expiry);
        Run("stale waiting frame never starts", StaleWaiting);
        Run("click may span many refreshes", Click);
        Run("old click across replacement and return", Replacement);
        Run("full-image check, unknown, absent and ambiguous", Ambiguous);
        Run("confirmed target, bystander, original leaves", Bystander);
        Run("obscured is distinct from confirmed loss", Obstruction);
        Run("identity lifetime independent of capture and heartbeat", Continuity);
        Run("already too old for continuity on arrival", OldIdentity);
        Run("pre-click frame cannot grant natural evidence", PreClick);
        Run("pre-click loss must still revoke confirmation", PreClickLoss);
        Run("late evidence of multiple or obscured faces during click", LateAmbiguity);
        Run("clear and pause cannot mask a pending target loss", LossAcrossFence);
        Run("pending work cannot mask a break in continuity during click", WaitingAtClick);
        Run("decision edits cannot erase capture sequence or refresh identity", Fences);
        Run("required signals missing, no invented rest", Missing);
        Run("fresh rest cannot bridge sample gaps", SampleGap);
        Run("duplicate completion timestamp is not new progress", DuplicateTime);
        Run("new capture does not cancel an already evaluated result", FreshResult);
        Run("command wins over a pending result at the same timestamp", StopBeforeApply);
        Run("clearing drains running and pending work", Clear);
        Run("pause, resume and stale commands", Pause);
        Run("capture and decision version scopes", Versions);
        Run("clean restart, old run callbacks and idempotent stop", Restart);
        Run("startup and readiness", Startup);
        Run("heartbeat timeout despite results", Heartbeat);
        Run("capture timeout anchored at acquisition", Capture);
        Run("stalled inference despite captures and heartbeat", InferenceStall);
        Run("late wake and health precedence", Deadlines);
        Run("neither changes nor delayed receipt extend health", NoRenewal);
        Run("fresh no-face proves progress but not rest", Empty);
        Run("malformed next observation cannot bridge continuity", InvalidScenes);
        Run("impossible times and invalid completion consume only their ticket", InvalidTimes);
        SingleTests();
        ActionTests();
        ReleaseTests();
        ReviewTests();
        Run("managed isolation", Dependencies);
        Console.WriteLine($"{passed}/{count} passed");
        return passed == count ? 0 : 1;
    }

    // One second of synthetic acquisition, then drain. Capture first on ties.
    private static void Rates(int hz, int cost)
    {
        var s = Open();
        int captured = 0, finished = 0;
        long previous = 0;
        TimeSpan worst = default;
        while (captured < hz || s.Running != null)
        {
            var next = captured < hz ? TimeSpan.FromTicks(TimeSpan.TicksPerSecond * captured / hz) : TimeSpan.MaxValue;
            var due = s.Running?.Started + Ms(cost) ?? TimeSpan.MaxValue;
            s.AdvanceTo(next <= due ? next : due);
            if (next == s.Now) Check(s.Capture(new(s.Version, ++captured, next)));
            if (due == s.Now)
            {
                var job = s.Running!;
                Check(s.StartLatest() == null && job.Frame.Number > previous);
                previous = job.Frame.Number;
                var outcome = s.Complete(job, due, due, Person);
                if (finished++ == 0) Check(outcome == Observed && s.Confirm(s.Candidate!));
                else if (job.Frame.Taken > Ms(cost))
                    Check(outcome == Applied && s.LastApplied?.Frame == job.Frame);
                else Check(outcome == Observed);
                Check(s.LastInference?.Frame == job.Frame && s.LastCapture?.Number == captured);
                var age = s.Now - job.Frame.Taken;
                if (age > worst) worst = age;
            }
            if (s.Running == null && s.Waiting != null)
                Check(s.StartLatest()?.Frame.Number == captured);
        }
        Check(s.Confirmed && s.HasFreshRest(FaceAction.LeftEye) && s.LastApplied?.Frame.Number == hz);
        Check(finished + s.Replaced == hz && finished >= Math.Min(hz, 1000 / cost) && worst <= Ms(cost * 2));
        Console.WriteLine($"  captured={hz}, completed={finished}, replaced={s.Replaced}, max synthetic age={worst.TotalMilliseconds:F4} ms");
    }

    private static void Overlap()
    {
        var s = Confirmed();
        var job = Start(s, 10);
        s.AdvanceTo(Ms(40));
        Check(s.Capture(new(s.Version, 4, Ms(20))) && s.Capture(new(s.Version, 5, Ms(30))));
        Check(s.StartLatest() == null && s.Replaced == 1);
        Check(s.Complete(job, Ms(35), Ms(39), Nobody) == TargetLost);
        Check(!s.Confirmed && s.LastApplied == null && s.LastCapture?.Number == 5);
        var next = s.StartLatest()!;
        Check(next.Frame.Number == 5 && s.Complete(next, Ms(40), Ms(40), Person) == Observed);
        Check(!s.Confirmed && s.Candidate != null);
    }

    private static void Replay()
    {
        var s = Open();
        var a = Start(s, 1);
        var other = Start(Open(), 1);
        Check(s.Complete(other, s.Now, s.Now, Person) == Ignored && s.Running == a);
        Check(s.Complete(a, s.Now, s.Now, Person) == Observed && s.Confirm(s.Candidate!));
        var b = Start(s, 2);
        Check(s.Complete(a, s.Now, s.Now, Nobody) == Ignored && s.Running == b);
        Check(s.Complete(b, s.Now, s.Now, Person) == Applied);
        Check(s.Complete(b, s.Now, s.Now, Nobody) == Ignored && s.Confirmed);
    }

    private static void CaptureOrder()
    {
        var s = Open();
        s.AdvanceTo(Ms(5));
        var stamp = new CaptureStamp(s.Version, 5, Ms(4));
        Check(s.Capture(stamp));
        Check(!s.Capture(stamp) && !s.Capture(new(s.Version, 4, Ms(5))));
        Check(!s.Capture(new(s.Version, 6, Ms(4))) && !s.Capture(new(s.Version, 6, Ms(3))));
        Check(!s.Capture(new(s.Version, 6, Ms(6))) && !s.Capture(new(Open().Version, 6, Ms(5))));
        Check(s.Waiting == stamp && s.LastCapture == stamp && s.Replaced == 0);
        try { s.AdvanceTo(Ms(4)); throw new Exception("time reversed"); }
        catch (ArgumentOutOfRangeException) { Check(s.Now == Ms(5)); }
    }

    private static void Video()
    {
        var s = Open();
        Feed(s, 0, Person);
        s.AdvanceTo(Ms(1) - Tick);
        Check(s.Capture(new(s.Version, 2, s.Now)) && s.StartLatest() == null);
        Check(Start(s, 1).VideoMilliseconds == 1);
    }

    private static void Clock()
    {
        var clock = new StreamClock(7000, 3_000_000);
        Check(clock.TryElapsed(7001, clock.Frequency, out var t) && t.Ticks == 3);
        Check(clock.TryElapsed(7000 + 3_000_000L * 86400 * 20, clock.Frequency, out t) && t == TimeSpan.FromDays(20));
        Check(!clock.TryElapsed(6999, clock.Frequency, out _) && !clock.TryElapsed(7001, 1, out _));
        Check(!new StreamClock(0, 1).TryElapsed(long.MaxValue, 1, out _));
        Check(!new StreamClock(0, 0).TryElapsed(1, 0, out _));
    }

    private static void Times()
    {
        var s = Confirmed();
        var job = Start(s, 10);
        s.AdvanceTo(Ms(55));
        Check(s.Capture(new(s.Version, 4, Ms(45))));
        Check(s.Complete(job, Ms(35), Ms(42), Person) == Applied);
        Check(s.LastApplied == new Observation(job.Frame, Ms(35), Ms(42), Ms(55), Person));
        Check(s.LastCapture?.Taken == Ms(45) && s.LastInference == s.LastApplied);
    }

    private static void Expiry()
    {
        foreach (int offset in new[] { -1, 0, 1 })
        {
            var s = Open();
            var job = Start(s, 1);
            s.AdvanceTo(Ms(501) + Tick * offset);
            Check(s.Complete(job, Ms(4), Ms(6), Person) == (offset < 0 ? Observed : Expired));
            Check((s.Candidate != null) == (offset < 0) && (s.LastInference != null) == (offset < 0));
        }
    }

    private static void StaleWaiting()
    {
        var s = Open();
        Check(s.Capture(new(s.Version, 1, s.Now)));
        s.AdvanceTo(Ms(500));
        Check(s.StartLatest() == null && s.Waiting == null && s.Running == null);
    }

    private static void SampleGap()
    {
        var s = Confirmed();
        s.AdvanceTo(Ms(102));
        Check(s.HasFreshRest(FaceAction.LeftEye));
        s.AdvanceTo(Ms(102) + Tick);
        Check(!s.HasFreshRest(FaceAction.LeftEye) && s.Confirmed);
        Feed(s, 103, Wink, Applied);
        Check(!s.HasFreshRest(FaceAction.LeftEye) && s.HasFreshRest(FaceAction.Brows));
        Feed(s, 105, Person, Applied);
        Check(s.HasFreshRest(FaceAction.LeftEye));
    }

    private static void DuplicateTime()
    {
        var s = Confirmed();
        var job = Start(s, 3);
        s.AdvanceTo(Ms(20));
        Check(s.Complete(job, s.Now, s.Now, Person) == Applied);
        var last = s.LastInference;
        Feed(s, 20, Person, Invalid);
        Check(!s.Confirmed && s.LastInference == last && s.LastApplied == null);
    }

    private static void FreshResult()
    {
        var s = Confirmed();
        var evaluated = s.LastApplied;
        var job = Start(s, 10);
        s.AdvanceTo(Ms(27));
        Check(s.Capture(new(s.Version, 4, s.Now)));
        Check(s.LastApplied == evaluated && s.HasFreshRest(FaceAction.LeftEye));
        s.AdvanceTo(Ms(35));
        Check(s.Complete(job, s.Now, s.Now, Wink) == Applied);
        Check(s.LastCapture?.Number == 4 && s.LastApplied?.Frame == job.Frame);
    }

    private static void StopBeforeApply()
    {
        var s = Confirmed();
        var job = Start(s, 3);
        s.AdvanceTo(Ms(20));
        Check(s.Stop(s.Version.Run));
        Check(s.Complete(job, Ms(19), Ms(20), Wink) == Ignored);
        Check(s.LastInference == null && s.LastApplied == null && s.Fault == ExampleFault.None);
    }
}
