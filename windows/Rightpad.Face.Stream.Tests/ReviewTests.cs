using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static void ReviewTests()
    {
        Run("startup controls fence decisions without cancelling readiness", () =>
        {
            foreach (int sent in new[] {100,101,102})
            foreach (int command in new[] {0,1,2})
            {
                var s = new StreamSession(Limits,Ms(500),All(),Profile);
                var old = s.Version;
                s.AdvanceTo(Ms(101));
                Check(command switch {
                    0 => s.ReleaseAll(old),
                    1 => s.SetPaused(old,true),
                    _ => s.Reconfigure(old,false,All(Toggle))
                });
                s.AdvanceTo(Ms(102));
                Check(!s.Ready(old,Ms(sent)) && s.Ready(s.Version,Ms(sent)));
                Check(s.Paused == (command == 1) && !s.Ready(s.Version,Ms(102)));
                Check(!s.Capture(new(s.Version,1,Ms(101))));
                Check(s.Capture(new(s.Version,2,Ms(102))));
            }
            var stop = new StreamSession(Limits,Ms(500),All(),Profile);
            Check(stop.Stop(stop.Version.Run) && !stop.Ready(stop.Version,TimeSpan.Zero));
        });
        Run("quiet jaw never triggers and releases a directional hold", () =>
        {
            foreach (var mode in new[] { Hold,Toggle,Tap })
            foreach (bool left in new[] {true,false})
            foreach (var (trigger,release) in new[] {(10,5),(1,0),(15,0),(70,55)})
            {
                var rule = Key("X",mode) with { Trigger = trigger, Release = release };
                var s = Begin(All() with { JawLeft = rule, JawRight = rule });
                var quiet = Rest with { JawLeft = left ? .12 : .01, JawRight = left ? .01 : .12 };
                Sample(s,10,quiet);
                Check(s.Changes == 0);
                quiet = quiet with { JawLeft = left ? .15 : .01, JawRight = left ? .01 : .15,
                    JawOffset = left ? -.02 : .02 };
                Sample(s,15,quiet);
                Check(s.Changes == 0);
                Sample(s,20,left ? Jaw : JawR);
                Check(s.Held);
                Sample(s,25,quiet);
                Check(s.Held == (mode != Hold));
                Sample(s,50,quiet);
                Check(s.Held == (mode == Toggle) && s.Changes == (mode == Toggle ? 1 : 2));
            }
            Check(Profile.Convert(Rest with { JawLeft=.15, JawOffset=Math.BitIncrement(.02) }).JawLeft == 15);
        });
        Run("paused reacquisition before resume, calibration and fresh rest", () =>
        {
            foreach (bool edit in new[] { false,true })
            {
                var s = Begin(All());
                Sample(s,10,Brow);
                Check(s.SetPaused(s.Version,true) && !s.Held);
                if (edit) Check(s.Reconfigure(s.Version,false,All()));
                else Check(Send(s,12,default) == Admission.TargetLost);
                for (int i=15; i<20; i++) Send(s,i,Visible);
                Check(s.Paused && s.NeedsConfirmation && !s.Confirmed && s.Candidate != null);
                Check(s.Confirm(s.Candidate!) && s.Paused);
                Check(s.SetCalibration(s.Version,true) && s.SetCalibration(s.Version,false) && s.Paused);
                Send(s,24,Visible);
                Check(!s.HasFreshRest(FaceAction.Brows) && s.SetPaused(s.Version,false));
                Sample(s,25,Brow);
                Check(!s.Held);
                Sample(s,30,Rest);
                Sample(s,31,Brow);
                Check(s.Held);
            }
        });
        Run("late movement cannot press, grant rest or renew a target", () =>
        {
            foreach (var delay in new[] { Ms(100)-Tick,Ms(100),Ms(100)+Tick,Ms(567) })
            {
                var s = Single(All(),continuity:1500,timing:Limits with { Age=Ms(1500), Inference=Ms(950) });
                LockOn(s);
                Sample(s,100,Rest);
                var job = Start(s,133);
                s.AdvanceTo(Ms(133)+delay);
                var result = s.CompleteSingle(job,s.Now,s.Now,Visible with { Data=Brow });
                if (delay <= Ms(100)) Check(result == Admission.Applied && s.Held);
                else Check(result == Admission.Observed && s.Changes == 0 && s.LastApplied == null &&
                    s.NextDeadline == Ms(1050));
            }
            var slow = Single(All());
            LockOn(slow);
            var late = Start(slow,10);
            slow.AdvanceTo(Ms(111));
            Check(slow.CompleteSingle(late,Ms(11),Ms(12),Visible) == Admission.Observed);
            Check(slow.NextDeadline == Ms(503));
            Sample(slow,112,Brow);
            Check(!slow.Held);
        });
        Run("late result cannot cancel existing grace or mask loss", () =>
        {
            var s = Begin(All());
            Sample(s,10,Brow);
            Send(s,15,new(Sight.BriefCover));
            var job = Start(s,18);
            s.AdvanceTo(Ms(125));
            s.CompleteSingle(job,s.Now,s.Now,Visible with { Data=Brow });
            Check(s.Held && s.LossUntil == Ms(315));
            s.AdvanceTo(Ms(315));
            Check(!s.Held && s.LastStop == StopReason.LossTimeout);
            var j = Start(s,320);
            s.AdvanceTo(Ms(425));
            Check(s.CompleteSingle(j,s.Now,s.Now,default) == Admission.TargetLost && !s.Confirmed);
        });
        Run("persistent late frames, independent release and inference deadlines", () =>
        {
            foreach (var mode in new[] {Hold,Toggle,Tap})
            {
                var s = Single(All(mode),timing:Limits with { Inference=Ms(400) });
                LockOn(s);
                Sample(s,4,Rest);
                Sample(s,10,Brow);
                foreach (int at in new[] {20,135,250})
                {
                    var j = Start(s,at);
                    s.AdvanceTo(Ms(at+110));
                    // The third result crosses the 320 ms protection fence for
                    // hold/toggle. Tap had already expired without a fence.
                    bool crossed = mode != Tap && at == 250;
                    Check((j.Frame.Version != s.Version) == crossed);
                    Check(s.CompleteSingle(j,s.Now,s.Now,Visible with { Data=Brow }) ==
                        (crossed ? Admission.Ignored : Admission.Observed));
                    if (mode != Tap && at != 250) Check(s.LossUntil == Ms(320));
                }
                Check(!s.Held && s.Changes == 2 && s.NextDeadline == Ms(410));
                if (mode == Tap) Check(s.ReadChange(2)?.At == Ms(35));
                else Check(s.ReadChange(2)?.Reason == StopReason.LossTimeout);
                s.AdvanceTo(Ms(410));
                Check(!s.Active && s.Fault == ExampleFault.InferenceTimeout);
            }
        });
        Run("fresh opening paused before ready is not a source change", () =>
        {
            var s = new StreamSession(Limits,Ms(500),All(),Profile);
            Check(s.SetPaused(s.Version,true) && s.Ready(s.Version,s.Now));
            for (int i=1; i<=5; i++) Send(s,i,Visible);
            Check(!s.Confirmed && !s.NeedsConfirmation && s.Paused && s.Changes == 0);
            Check(s.SetPaused(s.Version,false));
            LockOn(s,6);
            Sample(s,9,Brow);
            Check(!s.Held);
            Sample(s,10,Rest);
            Sample(s,11,Brow);
            Check(s.Held);
        });
    }
}
