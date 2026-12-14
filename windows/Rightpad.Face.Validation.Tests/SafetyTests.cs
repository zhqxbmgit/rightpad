using System;
using System.Threading;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static FaceBinding Mouse(string key) => new(BindingKind.Mouse, key);
    private static FaceSignals LeftJaw => Neutral with { JawLeft = 90 };
    private static FaceSignals RightJaw => Neutral with { JawRight = 90 };
    private static FaceSignals LostBrow => Neutral with { Brows = null };

    private static ExampleSession MouseSession(string first = "Left", string second = "Right", int seconds = 30)
    {
        var plan = Five with
        {
            Brows = Rule("LB", Toggle), JawLeft = new(true, Mouse(first), Toggle),
            JawRight = new(true, Mouse(second), Toggle), Safety = new(MouseSeconds: seconds)
        };
        var s = OpenActions(plan);
        Feed(s, 2, Raised(90));
        Feed(s, 3, Neutral);
        Feed(s, 10, LeftJaw);
        Feed(s, 11, Neutral);
        Check(s.Status(Brows).Contributing && s.Status(JawLeft).Contributing, "lock setup");
        return s;
    }

    private static void StreamUntil(ExampleSession s, int until, FaceSignals signals)
    {
        for (int time = (int)s.Now.TotalMilliseconds + 50; time < until; time += 50)
        {
            Feed(s, time, signals);
            Check(s.Heartbeat(s.Version, s.Now), "heartbeat dropped during artificial stream");
        }
    }

    private static HoldChange Obscure(ExampleSession s, int at, int? received = null)
    {
        s.AdvanceTo(Ms(received ?? at));
        return s.Observe(Sample(s, at) with { WholeCount = null, RegionCount = 0, Continuous = false,
            Track = 0, Signals = default, Obscured = true });
    }

    private static void SafetySettings()
    {
        var safety = Five.Safety;
        Check(safety == new FaceSafety(300, 30) && safety.AdjustLoss(true).LossMs == 310 &&
              safety.AdjustLoss(false, true).LossMs == 200 && safety.AdjustMouse(false).MouseSeconds == 29 &&
              safety.AdjustMouse(true, true).MouseSeconds == 40, "defaults or increments");
        var low = new FaceSafety(0, 1);
        var high = new FaceSafety(2000, 120);
        Check(low.Valid && high.Valid && low.AdjustMouse(false).AdjustLoss(false) == low &&
              high.AdjustMouse(true).AdjustLoss(true) == high, "edges");
        var s = MouseSession();
        foreach (var bad in new FaceSafety[] { new(-1), new(2001), new(0, 0), new(0, 121) })
            Check(s.Reconfigure(s.Version, false, Five with { Safety = bad }) == HoldChange.Ignored &&
                  s.LeftUntil == Ms(30010) && s.IsHeld, "unsafe settings accepted");
    }

    private static void Recovery()
    {
        var s = OpenActions(Five);
        Feed(s, 10, Raised(90));
        Feed(s, 20, LostBrow);
        Check(s.IsHeld && s.LossUntil == Ms(320) && s.NextDeadline == Ms(320), "did not protect");
        Feed(s, 160, LostBrow with { JawLeft = 90 });
        Feed(s, 170, Raised(85) with { JawLeft = 90 });
        Check(s.LossUntil == null && s.IsHeld && s.LastTriggered == null, "resumed as a new action");
        Feed(s, 180, LostBrow);
        Check(Feed(s, 250, LeftJaw) == HoldChange.Released && !s.IsHeld, "relaxed during interruption");
        Feed(s, 270, LeftJaw);
        Check(!s.IsHeld, "transferred to hidden gesture");
        Feed(s, 280, Neutral);
        Feed(s, 281, LeftJaw);
        Check(s.LastTriggered == JawLeft, "new action blocked");
    }

    private static void UnifiedLoss()
    {
        var s = MouseSession();
        Feed(s, 20, Neutral with { LeftEye = null });
        Check(s.LossUntil == null && s.IsHeld, "unrelated missing part affected holds");
        Feed(s, 30, LostBrow);
        Feed(s, 100, Neutral with { JawRight = null });
        Feed(s, 329, LostBrow);
        Check(s.LossUntil == Ms(330) && s.LeftUntil.HasValue && s.Status(Brows).Contributing,
              "missing parts renewed grace");
        Check(s.AdvanceTo(Ms(330)) == HoldChange.Released && !s.IsHeld && s.Confirmed &&
              s.LeftUntil == null && s.LossUntil == null && s.Active, "not cleared together");
        Feed(s, 330, LeftJaw);
        Feed(s, 340, LeftJaw);
        Check(!s.IsHeld, "re-press without neutral");
        Feed(s, 350, Neutral);
        Feed(s, 351, LeftJaw);
        Check(s.IsHeld, "rearm failed");

        var noGrace = OpenActions(Five with { Safety = new(0) });
        Feed(noGrace, 10, Raised(90));
        Check(Obscure(noGrace, 11) == HoldChange.Released && !noGrace.IsHeld, "zero grace");
    }

    private static void WholeLoss()
    {
        var s = OpenActions(Five);
        Feed(s, 10, Raised(85));
        Obscure(s, 20, 110);
        Check(s.LossUntil == Ms(320) && s.Confirmed, "receipt renewed grace");
        Obscure(s, 150);
        Feed(s, 319, Raised(90));
        Check(s.IsHeld && s.LossUntil == null && s.LastTriggered == null, "original not recovered");
        Obscure(s, 320);
        s.AdvanceTo(Ms(350));
        Check(s.Observe(Sample(s, 350) with { Track = 42 }) == HoldChange.Released &&
              !s.Confirmed && !s.IsHeld, "passed control to replacement");
        Confirm(s, 360);
        Feed(s, 370, Raised(85));
        Check(Obscure(s, 380, 680) == HoldChange.Released && !s.IsHeld, "old loss extended");
        Feed(s, 681, Neutral);
        Feed(s, 682, Raised(85));
        Obscure(s, 690);
        Check(s.Fail(s.Version, ExampleFault.DeviceDisconnected) == HoldChange.Released &&
              !s.Active && !s.IsHeld && s.NextDeadline == null, "fault waited for grace");
    }

    private static void PersistentLoss()
    {
        var s = OpenActions(Five with { Brows = Rule("LB", Toggle) });
        Feed(s, 10, Raised(90));
        Feed(s, 11, Neutral);
        var eye = Neutral with { LeftEye = 95 };
        Feed(s, 20, eye);
        Check(s.Status(LeftEye).CandidateSince == Ms(20), "candidate missing");
        Obscure(s, 30);
        Check(s.Status(LeftEye).CandidateSince == null, "candidate survived loss");
        for (int time = 80; time <= 1080; time += 50)
        {
            Obscure(s, time);
            Check(s.LossUntil == (time < 330 ? Ms(330) : null) && s.IsHeld == (time < 330),
                  "re-armed outage after expiry");
        }
        Feed(s, 1090, eye);
        Feed(s, 1150, eye);
        Check(!s.IsHeld, "replayed after long outage");
        Feed(s, 1160, Neutral);
        Feed(s, 1170, eye);
        Feed(s, 1230, eye);
        Check(s.Status(LeftEye).Contributing && !s.Status(Brows).Contributing, "new action or old lock");
    }

    private static void LossAndTap()
    {
        var s = OpenActions(Five with { Brows = Rule("LB", Toggle), JawRight = Rule("B", Tap) });
        Feed(s, 2, Raised(90));
        Feed(s, 3, Neutral);
        Feed(s, 10, RightJaw);
        Obscure(s, 20);
        Check(s.NextDeadline == Ms(35), "tap not first");
        s.AdvanceTo(Ms(35));
        Check(!s.Status(JawRight).Contributing && s.Status(Brows).Contributing && s.LossUntil == Ms(320),
              "shortened lock or extended tap");
        Feed(s, 80, Raised(90));
        Feed(s, 90, Raised(90));
        Check(s.Status(Brows).Contributing && s.LastTriggered == null, "unintended toggle");
        Feed(s, 100, Neutral);
        Feed(s, 110, RightJaw);
        Feed(s, 111, Neutral with { JawLeft = null });
        s.AdvanceTo(Ms(450));
        Check(s.IsHeld && s.LossUntil == null, "expired tap kept an unrelated loss armed");
    }

    private static void AllOff()
    {
        var s = OpenActions(Five with { Brows = Rule("LB", Toggle), JawLeft = Rule("X", Tap) });
        Feed(s, 2, Raised(90));
        Feed(s, 3, Neutral);
        Feed(s, 4, LeftJaw);
        Feed(s, 5, Neutral);
        var eye = Neutral with { LeftEye = 90 };
        Feed(s, 6, eye);
        var old = s.Version;
        Check(s.Status(LeftEye).CandidateSince != null && s.Status(JawLeft).TapUntil.HasValue, "setup");
        var stale = Sample(s, 7);
        Check(s.ReleaseAll(old) == HoldChange.Released && !s.IsHeld && s.Confirmed &&
              s.Status(LeftEye).CandidateSince == null && s.Status(JawLeft).TapUntil == null, "manual clear");
        s.AdvanceTo(Ms(7));
        Check(s.Observe(stale) == HoldChange.Ignored, "stale natural accepted");
        Feed(s, 10, eye);
        Feed(s, 70, eye);
        Check(!s.IsHeld, "held gesture came back");
        Feed(s, 71, Neutral);
        Feed(s, 72, eye);
        Feed(s, 132, eye);
        Check(s.IsHeld && s.ReleaseAll(old) == HoldChange.Ignored && s.IsHeld, "late release");
        Check(s.ReleaseAll(s.Version) == HoldChange.Released && s.Active && !s.IsHeld, "hold clear");
    }

    private static void ControlModes()
    {
        var s = MouseSession();
        Check(s.Pause(s.Version) == HoldChange.Released && s.LeftUntil == null, "pause");
        s.ReleaseAll(s.Version);
        Feed(s, 20, Neutral);
        Feed(s, 30, Raised(85));
        Check(!s.IsHeld && s.Mode == SimulationMode.Paused && s.LastInference?.CompletedAt == Ms(30),
              "pause lost recognition or reactivated");
        s.Resume(s.Version);
        Feed(s, 40, Raised(85));
        Check(!s.IsHeld, "old gesture after resume");
        Feed(s, 41, Neutral);
        Feed(s, 42, Raised(85));
        Check(s.BeginCalibration(s.Version) == HoldChange.Released, "calibration did not clear");
        s.ReleaseAll(s.Version);
        Check(s.Resume(s.Version) == HoldChange.Ignored && s.Mode == SimulationMode.Calibrating, "bypassed calibration");
        s.FinishCalibration(s.Version);
        Check(s.Mode == SimulationMode.Paused, "auto resume after calibration");
        s.Fail(s.Version, ExampleFault.ChannelLost);
        Check(s.ReleaseAll(s.Version) == HoldChange.Ignored && s.Resume(s.Version) == HoldChange.Ignored &&
              !s.Active && s.Fault == ExampleFault.ChannelLost, "fault bypassed");
        var closed = MouseSession();
        Check(closed.End(closed.Version) == HoldChange.Released && closed.NextDeadline == null, "closed timer");
    }

    private static void PhoneIsolation()
    {
        foreach (var key in new[] { Mouse("Left"), new FaceBinding(BindingKind.Keyboard, "Space"),
                     new FaceBinding(BindingKind.Xbox, "LB"), new FaceBinding(BindingKind.Xbox, "RT") })
        foreach (var phone in Enum.GetValues<ExamplePhone>())
        {
            var phones = new SimulatedInputs();
            var s = OpenActions(Five with { Brows = new(true, key) });
            phones.Set(phone, key, true);
            Feed(s, 10, Raised(85));
            Check(phones.Read(s, key).FaceHolders == 1, "face not present");
            if (key.Key == "RT") Check(phones.Read(s, key).TriggerPressure == 255, "partial trigger");
            phones.Set(phone, key, false);
            Check(phones.Read(s, key).Down, "phone cleared face");
            phones.Set(phone, key, true);
            Feed(s, 11, Neutral);
            Check(phones.Read(s, key).Down && !s.IsHeld, "normal release cleared phone");
            Feed(s, 12, Raised(80));
            s.ReleaseAll(s.Version);
            Check(phones.Read(s, key).Down && s.LeftUntil == null, "manual clear touched phone");
            Feed(s, 13, Neutral);
            Feed(s, 14, Raised(80));
            s.Fail(s.Version, ExampleFault.WorkerExited);
            Check(phones.Read(s, key).Down && !s.IsHeld, "worker failure touched phone");
            phones.Set(phone, key, false);
            Check(!phones.Read(s, key).Down && phones.Read(s, key).TriggerPressure == 0, "stale phone");
        }
    }

    private static void HolderOverlap()
    {
        var s = MouseSession("Left", "Left", 1);
        var key = Mouse("Left");
        var phones = new SimulatedInputs();
        phones.Set(ExamplePhone.Samsung, key, true);
        StreamUntil(s, 500, Neutral);
        Feed(s, 500, RightJaw);
        Check(s.FaceHolders(key) == 2 && s.LeftUntil == Ms(1010), "second holder reset timer");
        Feed(s, 510, Neutral);
        Feed(s, 520, LeftJaw);
        Check(s.FaceHolders(key) == 1 && s.LeftUntil == Ms(1010), "first holder reset timer");
        Check(s.AdvanceTo(Ms(1010)) == HoldChange.Released && !s.IsHeld &&
              phones.Read(s, key).Samsung && phones.Read(s, key).Down, "overlap timeout");

        var shared = OpenActions(Five with { Brows = Rule("A", Toggle), JawLeft = Rule("A", Tap) });
        Feed(shared, 2, Raised(80));
        Feed(shared, 3, Neutral);
        Feed(shared, 4, LeftJaw);
        var a = new FaceBinding(BindingKind.Xbox, "A");
        Check(shared.FaceHolders(a) == 2, "missing tap");
        shared.AdvanceTo(Ms(29));
        Check(shared.FaceHolders(a) == 1 && shared.Status(Brows).Contributing, "tap released toggle");
    }

    private static void MouseTimelines()
    {
        foreach (bool reversed in new[] { false, true })
        foreach (bool earlyRelease in new[] { false, true })
        {
            string first = reversed ? "Right" : "Left", second = reversed ? "Left" : "Right";
            var s = MouseSession(first, second);
            var phones = new SimulatedInputs();
            phones.Set(ExamplePhone.Xiaomi, Mouse(first), true);
            // Zero is the first face mouse press, 10 ms after session startup.
            StreamUntil(s, 20010, Neutral);
            Feed(s, 20010, RightJaw);
            Check(s.LeftUntil == Ms(reversed ? 50010 : 30010) &&
                  s.RightUntil == Ms(reversed ? 30010 : 50010), "independent starts");
            if (earlyRelease)
            {
                StreamUntil(s, 25010, Neutral);
                Feed(s, 25010, LeftJaw);
                Check(s.FaceHolders(Mouse(first)) == 0 && phones.Read(s, Mouse(first)).Down,
                      "phone kept a face deadline alive");
                StreamUntil(s, 30010, Neutral);
                s.AdvanceTo(Ms(30010));
                Check(s.Status(Brows).Contributing && s.Status(JawRight).Contributing, "old deadline cleared new key");
            }
            int deadline = earlyRelease ? 50010 : 30010;
            StreamUntil(s, deadline, Neutral);
            s.AdvanceTo(Ms(deadline) - TimeSpan.FromTicks(1));
            Check(s.IsHeld && s.NextDeadline == Ms(deadline), "early expiry");
            Check(s.AdvanceTo(Ms(deadline)) == HoldChange.Released && !s.IsHeld && s.Active &&
                  s.LeftUntil == null && s.RightUntil == null && phones.Read(s, Mouse(first)).Down,
                  "global expiry or phone isolation");
            Console.WriteLine($"  {first} 0 s, {second} 20 s, release-first-at-25={earlyRelease}, all face off at {(deadline-10)/1000} s");
        }
    }

    private static void PersistentMouse()
    {
        foreach (var button in new[] { "Left", "Right" })
        foreach (var mode in new[] { Hold, Toggle })
        {
            var s = OpenActions(Five with { Brows = new(true, Mouse(button), mode), Safety = new(300, 1) });
            Feed(s, 10, Raised(90));
            StreamUntil(s, 1010, Raised(90));
            Check(s.AdvanceTo(Ms(1010)) == HoldChange.Released && !s.IsHeld, "stationary hold never expired");
            Feed(s, 1011, Raised(90));
            Check(!s.IsHeld && s.LastTriggered == null, "automatic repeat after timeout");
            Feed(s, 1012, Neutral);
            Feed(s, 1013, Raised(90));
            Check(s.IsHeld && s.NextDeadline == Ms(2013), "fresh hold lost");
        }
    }

    private static void ExcludedKeys()
    {
        foreach (var key in new[] { Mouse("Middle"), Mouse("X1"), Mouse("X2"),
            new FaceBinding(BindingKind.Keyboard, "A"), new FaceBinding(BindingKind.Xbox, "LB"),
            new FaceBinding(BindingKind.Xbox, "LT") })
        {
            var s = OpenActions(Five with { Brows = new(true, key, Toggle), Safety = new(300, 1) });
            var phones = new SimulatedInputs();
            phones.Set(ExamplePhone.Xiaomi, Mouse("Left"), true);
            phones.Set(ExamplePhone.Samsung, Mouse("Right"), true);
            Feed(s, 10, Raised(80));
            StreamUntil(s, 1500, Neutral);
            Check(s.LeftUntil == null && s.RightUntil == null && s.IsHeld, "wrong source armed timeout");
        }
    }

    private static void StaleWake()
    {
        var s = MouseSession(seconds: 1);
        Feed(s, 20, LeftJaw);
        Feed(s, 21, Neutral);
        Feed(s, 30, LeftJaw);
        s.AdvanceTo(Ms(1010));
        Check(s.LeftUntil == Ms(1030) && s.IsHeld, "previous deadline released new hold");
        var old = s.Version;
        s.Reconfigure(old, false, Five);
        Confirm(s, 1011);
        Feed(s, 1020, Raised(85));
        s.AdvanceTo(Ms(1030));
        Check(s.IsHeld && s.LeftUntil == null && s.Pause(old) == HoldChange.Ignored, "stale command");
    }

    private static void DeadlinePriority()
    {
        var s = MouseSession(seconds: 1);
        StreamUntil(s, 710, Neutral);
        Obscure(s, 710);
        Check(s.LossUntil == s.LeftUntil && s.NextDeadline == Ms(1010), "tie setup");
        Check(s.AdvanceTo(Ms(1010)) == HoldChange.Released && s.AdvanceTo(Ms(1010)) == HoldChange.None,
              "double release");
        var faulty = new ExampleSession(Limits with { Heartbeat = Ms(320) }, Five);
        faulty.Heartbeat(faulty.Version, Ms(0));
        Confirm(faulty, 0);
        Feed(faulty, 10, Raised(90));
        Obscure(faulty, 20);
        Check(faulty.AdvanceTo(Ms(320)) == HoldChange.Released && !faulty.Active &&
              faulty.Fault == ExampleFault.HeartbeatTimeout, "timeout hid health fault");
    }

    private static ExampleObservation TimedInput(ScheduledSimulation driver, long number, FaceSignals signals)
    {
        var version = driver.Snapshot.Version;
        var at = driver.Elapsed;
        return new(new(version, number, at), at, 1, 1, 7, true, signals);
    }

    private static void StartTimed(ScheduledSimulation driver)
    {
        Check(driver.Heartbeat(driver.Snapshot.Version, driver.Elapsed), "start timer");
        var candidate = TimedInput(driver, 1, Neutral);
        driver.Observe(candidate);
        Check(driver.Confirm(candidate.Frame), "confirmation timer");
        driver.Observe(TimedInput(driver, 2, Neutral));
    }

    private static void ScheduledReset()
    {
        using var driver = new ScheduledSimulation(Limits, Five with
        {
            Brows = Rule("LB", Toggle), JawLeft = Rule("X", Tap) with { TapMs = 150 },
            MaxSampleGap = Ms(500)
        });
        StartTimed(driver);
        var before = driver.Snapshot.Version;
        driver.Observe(TimedInput(driver, 3, LeftJaw));
        Check(driver.ReleaseAll(before) == HoldChange.Released, "clear live tap");
        driver.Observe(TimedInput(driver, 4, Neutral));
        driver.Observe(TimedInput(driver, 5, Raised(80)));
        Check(driver.Pause(before) == HoldChange.Ignored, "old pause");
        Thread.Sleep(220);
        Check(driver.Snapshot.Held && driver.Snapshot.Active, "old tap wake cleared lock");
        Check(driver.Pause(driver.Snapshot.Version) == HoldChange.Released, "live pause");
        driver.Resume(driver.Snapshot.Version);
        driver.Observe(TimedInput(driver, 6, Neutral));
        driver.Observe(TimedInput(driver, 7, LeftJaw));
        Check(driver.Snapshot.Held, "reopened tap");
        driver.Dispose();
        Thread.Sleep(200);
        Check(!driver.Snapshot.Held && !driver.Snapshot.Active && driver.Snapshot.Next == null, "revived disposed timer");
    }

    private static void IndependentTimers()
    {
        // This STA deliberately runs no Dispatcher loop and sends no frames after the setup.
        // Read-only snapshots cannot drive expiration. The separate clock must do all work.
        foreach (var test in new[] { "tap", "loss", "mouse", "health" })
        {
            var plan = Five with { MaxSampleGap = Ms(500), Safety = new(300, 1),
                Brows = test == "tap" ? Rule("A", Tap) : new(true, Mouse("Left")) };
            using var driver = new ScheduledSimulation(test == "health" ? Limits with { Inference = Ms(200) } : Limits, plan);
            StartTimed(driver);
            Check(driver.Observe(TimedInput(driver, 3, Raised(90))) == HoldChange.Pressed, "scheduled press");
            if (test == "loss") driver.Observe(TimedInput(driver, 4, LostBrow));
            var due = driver.Snapshot.Next ?? throw new InvalidOperationException("no scheduled deadline");
            int expected = test switch { "tap" => 25, "mouse" => 1000, "loss" => 300, _ => 200 };
            Thread.Sleep(expected + 75);
            var snapshot = driver.Snapshot;
            Check(!snapshot.Held && snapshot.Active == (test != "health") &&
                  (test != "health" || snapshot.Fault == ExampleFault.InferenceTimeout), $"blocked {test}");
            Check(snapshot.Now >= due, "early timer");
            Console.WriteLine($"  {test}: requested {expected} ms, wake {(snapshot.Now-due).TotalMilliseconds:F2} ms after deadline, dispatcher idle");
        }
    }
}
