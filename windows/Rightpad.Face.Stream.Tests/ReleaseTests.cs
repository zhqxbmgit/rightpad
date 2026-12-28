using System;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;
using static Rightpad.Face.Core.StopReason;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static void ReleaseTests()
    {
        Run("same timestamp tap expiry precedes new tap despite existing lock", () =>
        {
            var s = Begin(All() with { JawLeft = Key("X", Toggle), Brows = Key("A",Tap) });
            Sample(s,10,Jaw);
            Sample(s,15,Rest);
            Sample(s,20,Brow);
            Sample(s,21,Rest);
            s.AdvanceTo(Ms(45)-Tick);
            Check(s.Changes == 2);
            Sample(s,45,Brow);
            Check(s.Held && s.Changes == 4 && s.ReadChange(3) is { Holder: 2, Down: false } a &&
                s.ReadChange(4) is { Holder: 4, Down: true } b && a.At == b.At);
            s.AdvanceTo(Ms(70));
            Check(s.Changes == 5 && s.Status(JawLeft).Contributing);
        });
        Run("tap limits, actual simulated start and no extension", () =>
        {
            foreach (int duration in new[] { 1,25,200 })
            {
                var s = Begin(All() with { Brows = Key("A",Tap) with { TapMs = duration } });
                var job = Start(s,10);
                s.AdvanceTo(Ms(60));
                Check(s.CompleteSingle(job,Ms(45),Ms(55),Visible with { Data = Brow }) == Admission.Applied);
                var due = Ms(60+duration);
                if (duration > 10) { Sample(s,61,Rest); Sample(s,62,Brow); }
                s.AdvanceTo(due-Tick);
                Check(s.Held && s.NextDeadline == due);
                s.AdvanceTo(due);
                Check(!s.Held && s.ReadChange(2)?.At == due);
            }
        });
        Run("mask loss shared across parts, short pulse expires, stale frames drain", () =>
        {
            var s = Begin(All(Toggle) with { JawRight = Key("B",Tap) });
            Sample(s,10,Brow);
            Sample(s,15,Rest);
            Sample(s,20,JawR);
            Sample(s,25,Rest with { JawVisible = false });
            Check(s.LossUntil == Ms(325));
            Sample(s,35,Rest with { BrowsReliable = false });
            Send(s,190,new(Sight.BriefCover));
            Check(s.LossUntil == Ms(325) && s.Changes == 3);
            var job = Start(s,300);
            s.AdvanceTo(Ms(325)-Tick);
            Check(s.Held);
            s.AdvanceTo(Ms(325));
            Check(!s.Held && s.LastStop == LossTimeout && s.Confirmed && s.LossUntil == null);
            Check(s.CompleteSingle(job,s.Now,s.Now,Visible) == Admission.Ignored);
            Sample(s,340,Brow);
            Check(!s.Held);
            Sample(s,350,Rest);
            Sample(s,360,Brow);
            Check(s.Held);
        });
        Run("delayed cover anchored to acquisition, zero and elapsed grace", () =>
        {
            foreach (int grace in new[] {0,300})
            {
                var s = Begin(All() with { Safety = new(grace) });
                Sample(s,10,Brow);
                var job = Start(s,20);
                s.AdvanceTo(Ms(20+grace));
                Check(s.CompleteSingle(job,s.Now,s.Now,new(Sight.BriefCover)) == Admission.Obscured);
                Check(!s.Held && s.LastStop == LossTimeout && s.Confirmed);
            }
        });
        Run("cover recovery reconciles, suppresses new action and cancels candidates", () =>
        {
            var s = Begin(All());
            Sample(s,10,WinkL);
            Send(s,40,new(Sight.BriefCover));
            Sample(s,80,WinkL);
            Check(!s.Held && s.Status(LeftEye).CandidateSince == null);
            Sample(s,90,Rest);
            Sample(s,95,Brow);
            Send(s,100,new(Sight.BriefCover));
            Sample(s,180,Brow);
            Check(s.Held && s.Changes == 1);
            Send(s,200,new(Sight.BriefCover));
            Sample(s,225,Jaw);
            Sample(s,230,Jaw);
            Check(!s.Held && s.Changes == 2);
        });
        Run("target expiry before longer grace, new confirmation and fresh rest", () =>
        {
            var s = Single(All() with { Safety = new(2000) }, continuity: 200);
            LockOn(s);
            Sample(s,4,Rest);
            Sample(s,10,Brow);
            Send(s,50,new(Sight.BriefCover));
            Check(s.NextDeadline == Ms(210) && s.LossUntil == Ms(2050));
            s.AdvanceTo(Ms(210));
            Check(!s.Held && !s.Confirmed && s.LastStop == TargetLost);
            for (int i = 211; i < 214; i++) Send(s,i,Visible);
            Check(s.Confirm(s.Candidate!));
            Sample(s,215,Brow);
            Check(!s.Held);
        });
        Run("mouse sides and both phone sources, independent old wake", () =>
        {
            var s = Begin(All(Toggle) with { JawLeft = new(true,MouseL,Toggle),
                JawRight = new(true,MouseR,Toggle), Safety = new(300,1) });
            var phones = new SimulatedInputs();
            foreach (var p in Enum.GetValues<ExamplePhone>()) phones.Set(p,MouseL,true);
            Sample(s,10,Jaw);
            Sample(s,20,Rest);
            Sample(s,30,JawR);
            Sample(s,40,Rest);
            Sample(s,50,Brow);
            Check(s.LeftUntil == Ms(1010) && s.RightUntil == Ms(1030));
            for (int i = 100; i <= 1000; i += 100) Sample(s,i,Rest);
            s.AdvanceTo(Ms(1010)-Tick);
            Check(s.Held);
            s.AdvanceTo(Ms(1010));
            Check(!s.Held && s.LastStop == MouseTimeout && s.Changes == 6 &&
                phones.Read(s,MouseL) is { FaceHolders:0, Xiaomi:true, Samsung:true, Down:true });
            Sample(s,1011,Rest);
            Sample(s,1012,JawR);
            s.AdvanceTo(Ms(1030));
            Check(s.Held && s.RightUntil == Ms(2012));
        });
        Run("same key aggregate and lifetime belongs to first holder", () =>
        {
            var s = Begin(All() with { Brows = new(true,MouseL,Toggle), JawLeft = new(true,MouseL,Tap) });
            Sample(s,10,Brow);
            Sample(s,20,Rest);
            Sample(s,30,Jaw);
            Check(s.FaceHolders(MouseL) == 2);
            s.AdvanceTo(Ms(55));
            Check(s.FaceHolders(MouseL) == 1 && s.ReadChange(3)?.Remaining == 1 && s.LeftUntil == Ms(30010));
        });
        Run("pause, release, calibration, reconfigure and old deadlines", () =>
        {
            var s = Begin(All(Toggle));
            Sample(s,10,Brow);
            var prior = s.Version;
            Check(s.SetCalibration(prior,true) && !s.Held && s.Paused);
            Check(!s.SetPaused(s.Version,false) && !s.ReleaseAll(prior));
            Check(s.ReleaseAll(s.Version) && s.Calibrating);
            Check(s.SetCalibration(s.Version,false) && s.Paused);
            Check(s.SetPaused(s.Version,false));
            Sample(s,20,Brow);
            Check(!s.Held);
            Sample(s,21,Rest);
            Sample(s,22,Brow);
            Check(s.Held && s.Reconfigure(s.Version,false,All()));
            Check(!s.Held && !s.Confirmed && s.NeedsConfirmation && s.ReadChange(4)?.Reason == Reconfigured);
        });
        Run("health wins against target and protection expiry", () =>
        {
            var s = Single(All(),continuity:310,timing:Limits with { Heartbeat = Ms(320) });
            LockOn(s);
            Sample(s,4,Rest);
            Sample(s,10,Brow);
            Send(s,20,new(Sight.BriefCover));
            s.AdvanceTo(Ms(320));
            Check(!s.Active && !s.Held && s.Fault == ExampleFault.HeartbeatTimeout && s.LastStop == Fault);
        });
        Run("bounded event history detects overwrite", () =>
        {
            var s = Begin(All());
            for (int i = 10; i < 90; i++) Sample(s,i,i%2==0 ? Brow : Rest);
            Check(s.Changes == 80 && s.ReadChange(16) == null && s.ReadChange(17)?.Sequence == 17 &&
                s.ReadChange(81) == null && !s.Held);
        });
        Run("adjacent readings do not inherit exact 55 percent", () =>
        {
            var s = Begin(All());
            Sample(s,10,Brow);
            Sample(s,11,Brow with { InnerUp = Math.BitIncrement(.55) });
            Check(s.Held);
            Sample(s,12,Brow with { InnerUp = .55 });
            Check(!s.Held);
        });
    }
}
