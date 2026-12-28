using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static readonly SignalBasis Basis = new(1, 1, 1, 640, 480, 30, new(0, 0, 1, 1));
    private static readonly SignalProfile Profile = new(Basis);
    private static readonly Features Rest = new(0, 0, 0, 0, 0, 0, 0, 0, true, true, true);
    private static readonly Features Brow = Rest with { InnerUp = .9, OuterLeft = .95, OuterRight = .98 };
    private static readonly Features Jaw = Rest with { JawLeft = .85, JawOffset = .1 };
    private static readonly SingleFace Visible = new(Sight.Visible, new(.5, .5, .25), Rest);

    private static StreamSession Single(FacePlan? plan = null, SignalProfile? profile = null, int continuity = 500,
        ExampleLimits? timing = null)
    {
        var s = new StreamSession(timing ?? Limits, Ms(continuity), plan ?? FacePlan.Demo, profile ?? Profile);
        Check(s.Ready(s.Version, s.Now));
        return s;
    }

    private static Admission Send(StreamSession s, int at, SingleFace face)
    {
        var job = Start(s, at);
        return s.CompleteSingle(job, s.Now, s.Now, face);
    }

    private static void LockOn(StreamSession s, int first = 1)
    {
        for (int i = 0; i < 3; i++)
        {
            Check(Send(s, first + i, Visible) == Admission.Observed);
            Check(s.Confirmed == (i == 2));
        }
        Check(s.LastApplied == null);
    }

    private static void SingleTests()
    {
        Run("single open, no fabricated whole count, post-acquisition rest", () =>
        {
            var s = Single();
            Check(Send(s, 0, default) == Admission.Observed);
            LockOn(s);
            Check(s.LastInference!.Value.Scene.Whole == null && !s.NeedsConfirmation);
            Check(Send(s, 4, Visible with { Data = Brow }) == Admission.Applied && !s.HasFreshRest(FaceAction.Brows));
            Check(Send(s, 5, Visible) == Admission.Applied && s.HasFreshRest(FaceAction.Brows));
        });
        Run("single rejects injected count path and vice versa", () =>
        {
            var s = Single();
            var work = Start(s,1);
            Check(s.Complete(work,s.Now,s.Now,Person) == Admission.Ignored && s.Running == work);
            Check(s.CompleteSingle(work,s.Now,s.Now,Visible) == Admission.Observed);
            s = Open();
            work = Start(s,1);
            Check(s.CompleteSingle(work,s.Now,s.Now,Visible) == Admission.Ignored);
        });
        Run("absence, uncertainty, jump, scale and bounds revoke without transfer", () =>
        {
            foreach (var loss in new[] { new SingleFace(Sight.Absent), new SingleFace(Sight.Uncertain),
                Visible with { Center = new(.62,.5,.25) }, Visible with { Center = new(.5,.5,.45) },
                Visible with { Center = new(.6,.5,.25) } })
            {
                var s = Single(profile: Profile with { Basis = Basis with { Area = new(.2,.2,.6,.8) } });
                LockOn(s);
                Check(Send(s,4,loss) == Admission.TargetLost && s.NeedsConfirmation);
                for (int i = 5; i < 10; i++) Send(s,i,Visible);
                Check(!s.Confirmed && s.Candidate != null);
                var old = s.Candidate!;
                Send(s,10,default);
                for (int i = 11; i < 14; i++) Send(s,i,Visible);
                Check(!s.Confirm(old) && s.Confirm(s.Candidate!) && !s.NeedsConfirmation);
                Check(s.LastApplied == null);
            }
        });
        Run("single unstable startup, coverage and expiry without frames", () =>
        {
            var s = Single();
            Send(s,1,Visible);
            Send(s,2,Visible);
            Send(s,104,Visible);
            Check(!s.Confirmed);
            Send(s,105,Visible);
            Send(s,106,Visible);
            Check(s.Confirmed && Send(s,110,new(Sight.BriefCover)) == Admission.Obscured);
            Check(Send(s,200,Visible with { Center = new(.51,.5,.25) }) == Admission.Applied);
            s.AdvanceTo(Ms(700));
            Check(!s.Confirmed && s.NeedsConfirmation);
        });
        Run("pending click expires on stalled stream before health deadline", () =>
        {
            var s = Single();
            LockOn(s);
            Send(s,4,default);
            for (int i = 5; i <= 7; i++) Send(s,i,Visible);
            var old = s.Candidate!;
            s.AdvanceTo(Ms(107));
            Check(old != null && s.Candidate == old);
            s.AdvanceTo(Ms(107)+Tick);
            Check(s.Active && s.Candidate == null && !s.Confirm(old!));
            for (int i = 108; i <= 110; i++) Send(s,i,Visible);
            Check(!s.Confirm(old!) && s.Confirm(s.Candidate!));
        });
        Run("delayed third acquisition cannot lock on", () =>
        {
            var s = Single();
            Send(s,1,Visible);
            Send(s,2,Visible);
            var job = Start(s,3);
            s.AdvanceTo(Ms(104));
            Check(s.CompleteSingle(job,Ms(100),Ms(104),Visible) == Admission.Observed);
            Check(!s.Confirmed && s.Candidate == null);
            LockOn(s,105);
        });
        Run("single action scope rejects other gestures", () =>
        {
            var s = Begin(All() with { Only = FaceAction.Brows });
            Sample(s,10,Jaw);
            Check(!s.Held && s.Status(FaceAction.JawLeft).Reason == DecisionReason.OutsideScope);
            Sample(s,15,Rest);
            Sample(s,20,Brow);
            Check(s.Held && s.ReadChange(1)?.Action == FaceAction.Brows);
        });
        Run("single pending loss survives manual clear", () =>
        {
            var s = Single();
            LockOn(s);
            var work = Start(s,4);
            Check(s.ReleaseAll(s.Version));
            Check(s.CompleteSingle(work,s.Now,s.Now,default) == Admission.TargetLost && !s.Confirmed);
            Check(s.LastInference == null);
        });
        Run("units and subject direction", () =>
        {
            Check(Profile.Convert(Rest) == FaceSignals.Natural);
            Check(Profile.Convert(Rest with { BlinkLeft = .95, BlinkRight = .52 }) == new FaceSignals(95,52,0,0,0));
            Check(Profile.Convert(Jaw) == new FaceSignals(0,0,0,85,0));
            Check(Profile.Convert(Rest with { JawRight = .8, JawOffset = -.11 }) == new FaceSignals(0,0,0,0,80));
            Check(Profile.Convert(Brow).Brows == 90);
        });
        Run("missing companion never converts to rest", () =>
        {
            var f = Profile.Convert(Brow with { BlinkRight = null, JawLeft = null });
            Check(f == new FaceSignals(null,null,90,null,null));
            Check(Profile.Convert(Brow with { EyesReliable = false, BrowsReliable = false }).LeftEye == null);
            Check(Profile.Convert(Brow with { OuterLeft = 0 }).Brows == null);
            Check(Profile.Convert(Brow with { InnerUp = null }).Brows == null);
        });
        Run("mask, passive motion, contradiction and ambiguous direction", () =>
        {
            foreach (var bad in new[] { Jaw with { JawVisible = false }, Jaw with { JawOffset = null },
                Jaw with { JawOffset = -.25 }, Jaw with { JawRight = .82 }, Rest with { JawOffset = .15 } })
                Check(Profile.Convert(bad) == new FaceSignals(0,0,0,null,null));
        });
        Run("independent compatible endpoints and no double scaling", () =>
        {
            var p = Profile with { Left = new(new(Basis,10),new(Basis,80)), Right = new(null,new(Basis,80)) };
            var f = Rest with { BlinkLeft = .59, BlinkRight = .4 };
            var scaled = p.Convert(f);
            Check(scaled.LeftEye == 70 && scaled.RightEye == 50);
            Check(p.Convert(f with { BlinkLeft = null }).LeftEye == null);
            Check(p.Convert(f with { BlinkLeft = 1 }).LeftEye == 100);
            Check((p with { Left = new(new(Basis,10),new(Basis,9)) }).Convert(f with { BlinkLeft = .1 }).LeftEye == 0);
            foreach (var mismatch in new[] { Basis with { Algorithm = 2 }, Basis with { Width = 1280 },
                Basis with { Area = new(0,.1,1,1) }, Basis with { Source = 2 }, Basis with { Model = 2 } })
                Check(Math.Abs((p with { Basis = mismatch }).Convert(f).LeftEye!.Value - 59) < .0001);
        });
        Run("per-side calibration never inverts jaw or amplifies quiet noise into motion", () =>
        {
            var p = Profile with { JawRight = new(null,new(Basis,30)) };
            foreach (var input in new[] { Jaw with { JawRight = .4 }, Rest with { JawRight = .1 } })
            {
                var f = p.Convert(input);
                Check(f.JawLeft == null && f.JawRight == null && f.Brows == 0);
            }
            var s = Single(All(),p);
            LockOn(s);
            Sample(s,4,Rest);
            Sample(s,10,Jaw with { JawRight = .4 });
            Check(!s.Held);
            Sample(s,15,Brow);
            Check(s.Status(FaceAction.Brows).Contributing);
            Check(Profile.Convert(Jaw with { JawLeft = .9, JawRight = .8 }).JawLeft == 90);
        });
        Run("invalid source, geometry or coefficient rejected", () =>
        {
            foreach (double x in new[] { double.PositiveInfinity, double.NaN, 1.001, -.01 })
            {
                Check(!(Visible with { Center = new(x, .1, .2) }).Valid);
                Check(!(Visible with { Data = Rest with { JawLeft = x } }).Valid);
            }
            Check(!(Visible with { State = Sight.Absent }).Valid);
            Check(!default(SignalBasis).Valid);
        });
    }
}
