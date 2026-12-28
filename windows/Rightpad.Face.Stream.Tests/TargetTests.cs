using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Stream.Admission;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static void Click()
    {
        var s = Open();
        var down = Show(s);
        for (int i = 2; i <= 101; i++) Check(Show(s, i * 16) == down);
        Check(s.Confirm(down) && s.Confirmed && !s.Confirm(down));
        Check(s.LastApplied == null && !s.HasFreshRest(FaceAction.LeftEye));
    }

    private static void Replacement()
    {
        foreach (var replacement in new[] { Person with { Association = 70 }, Person with { Continuous = false },
                     Nobody, Covered, Two, Person with { Inside = 0, Association = 0, Continuous = false, Signals = default } })
        {
            var s = Open();
            var down = Show(s);
            Feed(s, 2, replacement);
            var latest = Show(s, 3);
            Check(latest != down && !s.Confirm(down) && s.Confirm(latest));
        }
    }

    private static void Ambiguous()
    {
        var s = Open();
        foreach (var scene in new[] { Two, Two with { Inside = 2 }, Nobody, Nobody with { Whole = null },
                     Covered, Nobody with { Whole = 1, Inside = 1 } })
        {
            Feed(s, (int)s.Now.TotalMilliseconds + 1, scene);
            Check(!s.Confirmed && s.Candidate == null && s.LastApplied == null);
        }
    }

    private static void Bystander()
    {
        var s = Confirmed();
        long original = s.TargetRevision;
        Feed(s, 5, Two, Applied);
        Check(s.Confirmed && s.TargetRevision == original);
        Feed(s, 6, Person with { Association = 2 }, TargetLost);
        Check(s.TargetRevision > original && !s.Confirmed && s.Candidate == null);
        Check(!s.HasFreshRest(FaceAction.LeftEye) && s.LastApplied == null);
        Feed(s, 7, Person with { Association = 2 });
        Check(!s.Confirmed);
        var crossing = Confirmed();
        Feed(crossing, 10, Two with { Continuous = false }, TargetLost);
        Check(!crossing.Confirmed);
    }

    private static void Obstruction()
    {
        var s = Confirmed();
        Feed(s, 30, Covered, Obscured);
        Check(s.Confirmed && s.LastApplied == null && !s.HasFreshRest(FaceAction.LeftEye));
        Feed(s, 80, Person, Applied);
        Feed(s, 300, Covered, Obscured);
        Feed(s, 570, Covered, Obscured);
        Check(s.NextDeadline == Ms(580));
        s.AdvanceTo(Ms(580));
        Check(!s.Confirmed);
    }

    private static void Continuity()
    {
        var s = Open(continuity: 100);
        var click = Show(s);
        var job = Start(s, 50);
        s.AdvanceTo(Ms(101) - Tick);
        Check(s.Heartbeat(s.Version, s.Now) && s.Candidate == click);
        s.AdvanceTo(Ms(101));
        Check(!s.Confirm(click) && s.Active && s.Candidate == null);
        Check(s.Complete(job, Ms(80), Ms(90), Person) == Observed && s.Candidate != click);
        Check(!s.Confirm(click) && s.Confirm(s.Candidate!));
        s.AdvanceTo(Ms(150));
        Check(!s.Confirmed);
    }

    private static void OldIdentity()
    {
        var s = Open(continuity: 100);
        var job = Start(s, 10);
        s.AdvanceTo(Ms(110));
        Check(s.Complete(job, Ms(15), Ms(20), Person) == Observed);
        Check(s.Candidate == null && s.LastInference?.Frame == job.Frame);
    }

    private static void PreClick()
    {
        var s = Open();
        var click = Show(s);
        var job = Start(s, 10);
        s.AdvanceTo(Ms(20));
        Check(s.Confirm(click));
        Check(s.Complete(job, Ms(19), Ms(20), Person) == Observed && s.LastApplied == null);
        Feed(s, 20, Person);
        Feed(s, 21, Wink, Applied);
        Check(!s.HasFreshRest(FaceAction.LeftEye));
        Feed(s, 22, Person, Applied);
        Check(s.HasFreshRest(FaceAction.LeftEye));
    }

    private static void PreClickLoss()
    {
        var s = Open();
        var click = Show(s);
        var job = Start(s, 10);
        Check(s.Confirm(click));
        Check(s.Complete(job, s.Now, s.Now, Nobody) == TargetLost && !s.Confirmed);
    }

    private static void LateAmbiguity()
    {
        foreach (var scene in new[] { Two, Covered })
        {
            var s = Open();
            var click = Show(s);
            var job = Start(s, 10);
            s.AdvanceTo(Ms(15));
            Check(s.Confirm(click));
            s.AdvanceTo(Ms(30));
            Check(s.Complete(job, Ms(25), Ms(29), scene) == TargetLost);
            Check(!s.Confirmed && !s.Confirm(click) && s.LastApplied == null);
        }
    }

    private static void LossAcrossFence()
    {
        foreach (bool pause in new[] { true, false })
        {
            var s = Confirmed();
            var job = Start(s, 3);
            if (pause) Check(s.SetPaused(s.Version, true) && s.SetPaused(s.Version, false));
            else Check(s.ReleaseAll(s.Version));
            s.AdvanceTo(Ms(20));
            Check(s.Complete(job, Ms(14), Ms(18), Nobody) == TargetLost);
            Check(!s.Confirmed && s.LastInference == null && s.LastApplied == null);
            Feed(s, 25, Person);
            Check(!s.Confirmed && !s.HasFreshRest(FaceAction.LeftEye));
        }
    }

    private static void WaitingAtClick()
    {
        var s = Open();
        var down = Show(s);
        var a = Start(s, 2);
        s.AdvanceTo(Ms(10));
        Check(s.Capture(new(s.Version, 3, Ms(9))) && s.Confirm(down));
        Check(s.Complete(a, Ms(8), Ms(10), Person) == Observed);
        var b = s.StartLatest()!;
        s.AdvanceTo(Ms(15));
        Check(s.Complete(b, Ms(14), Ms(15), Two) == TargetLost && !s.Confirmed);
    }

    private static void Fences()
    {
        var s = Confirmed();
        var job = Start(s, 3);
        s.AdvanceTo(Ms(40));
        Check(s.ReleaseAll(s.Version));
        s.AdvanceTo(Ms(60));
        Check(s.Complete(job, Ms(50), Ms(55), Person) == Ignored);
        Check(s.NextDeadline == Ms(502) && s.LastInference == null);
        Check(!s.Capture(new(s.Version, 3, Ms(59))));
        Check(!s.Capture(new(s.Version, 4, Ms(40))));
        s.AdvanceTo(Ms(502));
        Check(!s.Confirmed && s.Active);
    }

    private static void Missing()
    {
        var s = Confirmed();
        Feed(s, 5, Person with { Signals = new(0, null, 0, null, 0) }, Applied);
        Check(!s.HasFreshRest(FaceAction.LeftEye) && !s.HasFreshRest(FaceAction.JawRight));
        Check(s.HasFreshRest(FaceAction.Brows));
        Feed(s, 6, Person with { Signals = new(55, 0, 0, 0, 0) }, Applied);
        Check(s.HasFreshRest(FaceAction.LeftEye));
    }

    private static void Clear()
    {
        var s = Confirmed();
        var job = Start(s, 3);
        var old = s.Version;
        s.AdvanceTo(Ms(4));
        Check(s.Capture(new(old, 4, s.Now)) && s.ReleaseAll(old));
        Check(s.Waiting == null && s.LastApplied == null && s.Confirmed && !s.HasFreshRest(FaceAction.LeftEye));
        Check(!s.ReleaseAll(old) && !s.Capture(new(s.Version, 5, s.Now)));
        s.AdvanceTo(Ms(5));
        Check(!s.Capture(new(old, 5, s.Now)) && s.Capture(new(s.Version, 5, s.Now)));
        Check(s.StartLatest() == null);
        Check(s.Complete(job, s.Now, s.Now, Person) == Ignored && s.LastInference == null);
        Check(s.Complete(s.StartLatest()!, s.Now, s.Now, Wink) == Applied);
        Check(!s.HasFreshRest(FaceAction.LeftEye));
        Feed(s, 6, Person, Applied);
        Check(s.HasFreshRest(FaceAction.LeftEye));
    }

    private static void Pause()
    {
        var s = Confirmed();
        var old = s.Version;
        Check(s.SetPaused(old, true) && s.ReleaseAll(s.Version) && s.Paused);
        Check(!s.SetPaused(old, false));
        Feed(s, 5, Person);
        Check(s.Confirmed && s.LastApplied == null && !s.HasFreshRest(FaceAction.LeftEye));
        var job = Start(s, 6);
        Check(s.SetPaused(s.Version, false));
        Check(s.Complete(job, s.Now, s.Now, Person) == Ignored);
        Feed(s, 7, Wink, Applied);
        Check(!s.HasFreshRest(FaceAction.LeftEye));
        Check(s.SetPaused(s.Version, true));
        Feed(s, 8, Nobody, TargetLost);
        Feed(s, 9, Person);
        Check(!s.Confirmed && s.Candidate == null);
    }

    private static void Versions()
    {
        var s = Open();
        var click = Show(s);
        var old = s.Version;
        var job = Start(s, 2);
        Check(!s.Reconfigure(old, false, s.Plan with { MaxSampleGap = default }) && s.Version == old);
        Check(s.Reconfigure(old, false, s.Plan));
        Check(!s.Confirm(click) && !s.Reconfigure(old, true, s.Plan));
        Check(s.Version.Capture == old.Capture && s.Version.Decision > old.Decision);
        s.AdvanceTo(Ms(3));
        Check(!s.Capture(new(s.Version, 1, s.Now)));
        Check(s.Complete(job, s.Now, s.Now, Person) == Ignored);
        Check(s.Confirm(Show(s, 4)) && s.Reconfigure(s.Version, true, s.Plan));
        Check(!s.Confirmed && s.LastCapture == null && s.Version.Capture > old.Capture);
        Feed(s, 5, Person);
        Check(s.LastCapture?.Number == 1);
    }

    private static void Restart()
    {
        var s = Confirmed();
        var run = s.Version.Run;
        var job = Start(s, 9);
        Check(s.ReleaseAll(s.Version) && s.Stop(run, ExampleFault.WorkerExited));
        Check(!s.Active && !s.Confirmed && s.NextDeadline == null && !s.Stop(run));
        Check(!s.ReleaseAll(s.Version) && !s.Ready(s.Version, s.Now));
        Check(s.Complete(job, s.Now, s.Now, Person) == Ignored && s.Fault == ExampleFault.WorkerExited);
        var fresh = Open();
        var other = Start(fresh, 9);
        Check(!fresh.Stop(run) && !fresh.Heartbeat(s.Version, fresh.Now));
        Check(fresh.Complete(job, fresh.Now, fresh.Now, Person) == Ignored && fresh.Running == other);
    }
}
