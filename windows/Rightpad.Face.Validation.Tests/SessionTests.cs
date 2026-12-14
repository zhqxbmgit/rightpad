using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);
    private static ExampleLimits Limits => new(Age, Ms(800), Ms(5000), Ms(3000), Ms(4000));

    private static ExampleObservation Sample(ExampleSession s, int ms, bool closed = false) =>
        new(new(s.Version, ms + 1, Ms(ms)), Ms(ms), 1, 1, 7, true,
            FaceSignals.Natural with { LeftEye = closed ? 100 : 0 });

    private static ExampleSession Start()
    {
        // T02's single-sample fixtures isolate the transport and health contract.
        var s = new ExampleSession(Limits, FacePlan.Demo with
        {
            LeftProfile = new(ObserveMs: 0), MaxSampleGap = Limits.Capture
        });
        Check(s.Heartbeat(s.Version, s.Now), "startup");
        return s;
    }

    private static ExampleSession Ready()
    {
        var s = Start();
        var first = Sample(s, 0);
        Check(s.Observe(first) == HoldChange.None && s.ConfirmExample(first.Frame), "example confirmation");
        return s;
    }

    private static ExampleSession Holding()
    {
        var s = Ready();
        Check(Send(s, 0, false) == HoldChange.None && Send(s, 1, true) == HoldChange.Pressed, "initial hold");
        return s;
    }

    private static void ArtificialTime()
    {
        var s = Holding();
        try { s.AdvanceTo(Ms(1)); throw new InvalidOperationException("clock went backwards"); }
        catch (ArgumentOutOfRangeException) { }
        Check(s.Now == Ms(2) && s.IsHeld, "clock rollback mutated state");
        var release = Sample(s, 3);
        s.AdvanceTo(Ms(3) + Age - TimeSpan.FromTicks(1));
        Check(s.Observe(release) == HoldChange.Released, "last valid tick");
        var close = Sample(s, 4, true);
        s.AdvanceTo(Ms(4) + Age);
        Check(s.Observe(close) == HoldChange.Expired, "equal boundary");
        s.AdvanceTo(s.Now + TimeSpan.FromTicks(1));
        Check(s.Observe(close) == HoldChange.Expired && !s.IsHeld && s.LastInference == release, "late tick");
    }

    private static void BadObservations()
    {
        var s = Holding();
        s.AdvanceTo(Ms(10));
        var good = Sample(s, 9);
        var frame = good.Frame;
        var previous = s.LastInference;
        void Reject(ExampleObservation bad)
        {
            Check(s.Observe(bad) == HoldChange.Ignored && s.LastInference == previous &&
                  s.LastCapture == previous?.Frame && s.LastHeartbeat == Ms(0) && s.IsHeld && s.Confirmed,
                  $"bad observation had side effects: {bad}");
        }
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.01, 100.01 })
            Reject(good with { Signals = FaceSignals.Natural with { LeftEye = invalid } });
        Reject(good with { WholeCount = -1 });
        Reject(good with { RegionCount = -1 });
        Reject(good with { RegionCount = 2 });
        Reject(good with { Track = 0 });
        Reject(good with { Frame = frame with { Number = 0 } });
        Reject(good with { Frame = frame with { Number = 3 } });
        Reject(good with { Frame = frame with { Number = 2 } });
        foreach (int time in new[] { -1, 1, 2, 11 })
            Reject(good with { Frame = frame with { CapturedAt = Ms(time) } });
        Reject(good with { CompletedAt = Ms(8) });
        Reject(good with { CompletedAt = Ms(11) });
        Check(s.Observe(good with { CompletedAt = Ms(10) }) == HoldChange.Released, "bad frame consumed number");
        s.AdvanceTo(Ms(11));
        Check(s.Observe(Sample(s, 10, true)) == HoldChange.Ignored, "duplicate completion");
        Check(s.Observe(Sample(s, 11, true)) == HoldChange.Pressed, "recovery after invalid message");

        var empty = Ready();
        empty.AdvanceTo(Ms(1));
        empty.Observe(Sample(empty, 1) with { Signals = default });
        Check(Send(empty, 1, true) == HoldChange.Ignored && !empty.IsHeld, "missing eye used as zero");
        Check(Send(empty, 2, false) == HoldChange.None && Send(empty, 3, true) == HoldChange.Pressed,
              "valid zero ignored");
    }

    private static void Versions()
    {
        var s = Holding();
        s.AdvanceTo(Ms(3));
        void Reject(ExampleVersion old)
        {
            var sample = Sample(s, 3);
            var stale = sample.Frame with { Version = old };
            Check(!s.Heartbeat(old, s.Now) && !s.Capture(stale) && !s.ConfirmExample(stale) &&
                  s.Observe(sample with { Frame = stale }) == HoldChange.Ignored &&
                  s.Fail(old, ExampleFault.ChannelLost) == HoldChange.Ignored &&
                  s.Reconfigure(old, true) == HoldChange.Ignored && s.End(old) == HoldChange.Ignored &&
                  s.Active && s.IsHeld && s.LastHeartbeat == Ms(0) && s.LastCapture?.CapturedAt == Ms(2),
                  "stale version affected current run");
        }
        Reject(Start().Version);
        Reject(s.Version with { Capture = 0 });
        Reject(s.Version with { Decision = 0 });
        var first = s.Version;
        Check(s.Reconfigure(first, false) == HoldChange.Released && !s.Confirmed &&
              s.Version.Capture == first.Capture && s.Version.Decision > first.Decision, "decision change");
        Check(s.Observe(Sample(s, 3)) == HoldChange.Ignored, "relabelled old frame");
        var second = s.Version;
        Check(s.Reconfigure(second, true) == HoldChange.None && s.Version.Capture > second.Capture &&
              s.Version.Decision > second.Decision, "capture change");
        s.AdvanceTo(Ms(4));
        var next = Sample(s, 4);
        s.Observe(next);
        Check(!s.ConfirmExample(next.Frame with { Version = second }) && s.ConfirmExample(next.Frame), "old consent");
        Check(Send(s, 4, true) == HoldChange.Ignored && Send(s, 5, false) == HoldChange.None &&
              Send(s, 6, true) == HoldChange.Pressed, "natural evidence reused");
    }

    private static void Progress()
    {
        var cold = new ExampleSession(Limits);
        Check(!cold.Capture(Sample(cold, 0).Frame) && cold.Observe(Sample(cold, 0)) == HoldChange.Ignored,
              "frame started worker");
        cold.AdvanceTo(Limits.Startup);
        Check(!cold.Heartbeat(cold.Version, cold.Now) && cold.Fault == ExampleFault.StartupTimeout, "late startup");

        foreach (var (reason, deadline) in new[] {
            (ExampleFault.CaptureTimeout, 3002), (ExampleFault.InferenceTimeout, 4002),
            (ExampleFault.HeartbeatTimeout, 5000) })
        {
            var s = Holding();
            for (int time = 1000; time < deadline; time += 1000)
            {
                s.AdvanceTo(Ms(time));
                if (reason != ExampleFault.HeartbeatTimeout)
                    Check(s.Heartbeat(s.Version, s.Now), "heartbeat");
                if (reason == ExampleFault.InferenceTimeout)
                    Check(s.Capture(Sample(s, time).Frame), "capture");
                if (reason == ExampleFault.HeartbeatTimeout)
                    Check(s.Observe(Sample(s, time, true)) == HoldChange.None, "still processing");
            }
            s.AdvanceTo(Ms(deadline) - TimeSpan.FromTicks(1));
            Check(s.Active && s.IsHeld, $"early {reason}");
            Check(s.AdvanceTo(Ms(deadline)) == HoldChange.Released && s.Fault == reason &&
                  !s.IsHeld && !s.Confirmed && !s.Heartbeat(s.Version, s.Now) &&
                  s.Observe(Sample(s, deadline, true)) == HoldChange.Ignored, $"late {reason}");
            Console.WriteLine($"  {reason} at {deadline} ms, released once");
        }
        var jump = Holding();
        Check(jump.AdvanceTo(TimeSpan.FromSeconds(60)) == HoldChange.Released &&
              jump.Fault == ExampleFault.CaptureTimeout, "earliest deadline skipped");
    }

    private static void Delays()
    {
        var s = Holding();
        s.AdvanceTo(Ms(400));
        var capture = Sample(s, 10).Frame;
        Check(s.Capture(capture) && !s.Capture(capture) && !s.Capture(Sample(s, 9).Frame) &&
              !s.Capture(Sample(s, 401).Frame), "capture order");
        Check(s.Observe(Sample(s, 9)) == HoldChange.Ignored && s.IsHeld, "superseded result");
        Check(s.Observe(Sample(s, 10, true) with { CompletedAt = Ms(12) }) == HoldChange.None, "matched capture");
        s.AdvanceTo(Ms(3000));
        Check(!s.Capture(Sample(s, 2500).Frame) && !s.Heartbeat(s.Version, Ms(0)) &&
              !s.Heartbeat(s.Version, Ms(2500)) &&
              !s.Heartbeat(s.Version, Ms(3001)) && s.Heartbeat(s.Version, Ms(2999)), "bad progress");
        Check(s.Observe(Sample(s, 3000) with { Signals = FaceSignals.Natural with { LeftEye = double.NaN } }) == HoldChange.Ignored &&
              s.Observe(Sample(s, 2500)) == HoldChange.Expired, "bad late messages");
        s.AdvanceTo(Ms(3010));
        Check(s.Fault == ExampleFault.CaptureTimeout, "receipt extended capture deadline");
    }

    private static void ChangeWhileStalled()
    {
        foreach (bool acquisitionStalled in new[] { true, false })
        {
            var s = Holding();
            s.AdvanceTo(Ms(400));
            s.Observe(Sample(s, 10, true) with { CompletedAt = Ms(12) });
            s.AdvanceTo(Ms(3000));
            var old = s.Version;
            Check(s.Reconfigure(old, acquisitionStalled) == HoldChange.Released &&
                  s.LastCapture is null && s.LastInference is null && !s.Confirmed, "old evidence visible");
            s.AdvanceTo(Ms(3001));
            var restarted = new ExampleFrame(s.Version, 1, s.Now);
            Check(!s.Capture(restarted with { Version = old }), "stale capture after change");
            if (!acquisitionStalled)
            {
                Check(!s.Capture(restarted), "decision change reset frame counter");
                Check(s.Capture(Sample(s, 3001).Frame), "fresh capture rejected");
            }
            s.AdvanceTo(Ms(acquisitionStalled ? 3010 : 4012));
            Check(s.Fault == (acquisitionStalled ? ExampleFault.CaptureTimeout : ExampleFault.InferenceTimeout),
                  "version change or receipt extended deadline");
        }
    }

    private static void Failures()
    {
        foreach (var fault in new[] { ExampleFault.WorkerExited, ExampleFault.ChannelLost,
                 ExampleFault.DeviceDisconnected, ExampleFault.DeviceBusy, ExampleFault.NoDevice,
                 ExampleFault.AccessDenied, ExampleFault.InvalidModel, ExampleFault.IncompatibleProtocol })
        {
            var s = Holding();
            var old = s.Version;
            Check(s.Fail(old, fault) == HoldChange.Released && s.Fault == fault && !s.Active &&
                  !s.Confirmed && !s.IsHeld && s.LastInference is null && s.LastCapture is null &&
                  s.LastHeartbeat is null, $"cleanup {fault}");
            s.AdvanceTo(Ms(9000));
            Check(s.Fail(old, ExampleFault.WorkerExited) == HoldChange.Ignored &&
                  s.End(old) == HoldChange.Ignored && !s.Heartbeat(old, s.Now) &&
                  s.Observe(Sample(s, 9000)) == HoldChange.Ignored && s.Fault == fault, $"revived {fault}");
            var fresh = Start();
            var first = Sample(fresh, 0, true);
            Check(fresh.Version.Run != old.Run && fresh.Observe(first) == HoldChange.None &&
                  !fresh.IsHeld && !fresh.Confirmed && fresh.ConfirmExample(first.Frame) &&
                  Send(fresh, 0, true) == HoldChange.Ignored && Send(fresh, 1, false) == HoldChange.None &&
                  Send(fresh, 2, true) == HoldChange.Pressed, $"restart {fault}");
        }
    }

    private static void Stillness()
    {
        var s = Holding();
        for (int t = 1000; t <= 60000; t += 1000)
        {
            s.AdvanceTo(Ms(t));
            Check(s.Heartbeat(s.Version, s.Now), "heartbeat stopped");
            var signal = Sample(s, t, true);
            if (t > 30000)
                signal = signal with { WholeCount = 0, RegionCount = 0, Track = 0, Continuous = false, Signals = default };
            Check(s.Observe(signal) == (t == 31000 ? HoldChange.Released : HoldChange.None) &&
                  s.Active && s.IsHeld == (t <= 30000) && s.LastInference == signal, $"stillness {t}");
        }
    }

    private static void WholeFrame()
    {
        foreach (var count in new int?[] { null, 0, 1, 2, 3 })
        {
            var s = Start();
            bool inside = count is not (0 or 1);
            var frame = Sample(s, 0, true) with { WholeCount = count, RegionCount = inside ? 1 : 0,
                Track = inside ? 7 : 0, Continuous = false, Signals = default };
            Check(s.Observe(frame) == HoldChange.None && !s.ConfirmExample(frame.Frame) &&
                  !s.IsHeld && s.LastInference == frame, $"unsafe initial target {count}");
        }
        var bad = Start();
        var inconsistent = Sample(bad, 0) with { WholeCount = 0 };
        Check(bad.Observe(inconsistent) == HoldChange.Ignored && !bad.ConfirmExample(inconsistent.Frame),
              "inconsistent counts");
    }

    private static void Confirmation()
    {
        var s = Start();
        s.Observe(Sample(s, 0) with { WholeCount = 2 });
        s.AdvanceTo(Ms(1));
        var first = Sample(s, 1, true);
        s.Observe(first);
        Check(!s.Confirmed && !s.IsHeld, "automatic selection");
        s.AdvanceTo(Ms(2));
        var other = Sample(s, 2, true) with { Track = 8 };
        s.Observe(other);
        Check(!s.ConfirmExample(first.Frame) && !s.Confirmed && !s.IsHeld, "old confirmation");
        s.AdvanceTo(Ms(2) + Age);
        Check(!s.ConfirmExample(other.Frame), "expired confirmation");
        var latest = Sample(s, 502);
        s.Observe(latest);
        s.End(s.Version);
        Check(!s.ConfirmExample(latest.Frame), "confirmation after cancel");

        var delayed = Start();
        var candidate = Sample(delayed, 0);
        delayed.Observe(candidate);
        delayed.AdvanceTo(Ms(20));
        Check(delayed.ConfirmExample(candidate.Frame) && !delayed.ConfirmExample(candidate.Frame), "duplicate confirm");
        Check(delayed.Observe(Sample(delayed, 10)) == HoldChange.Ignored &&
              Send(delayed, 20, true) == HoldChange.Ignored && !delayed.IsHeld, "pre-confirmation natural state");
    }

    private static void Continuity()
    {
        foreach (var (count, track, same) in new (int?, long, bool)[] {
            (1, 8, true), (2, 7, false), (null, 7, true) })
        {
            var s = Holding();
            s.AdvanceTo(Ms(3));
            Check(s.Observe(Sample(s, 3, true) with { WholeCount = 2 }) == HoldChange.None && s.IsHeld,
                  "passerby interrupted original");
            s.AdvanceTo(Ms(4));
            var changed = Sample(s, 4, true) with { WholeCount = count, Track = track, Continuous = same };
            Check(s.Observe(changed) == HoldChange.Released && !s.IsHeld && !s.Confirmed, "target retained");
            s.AdvanceTo(Ms(5));
            s.Observe(Sample(s, 5, true) with { Track = track });
            Check(!s.Confirmed && !s.IsHeld, "transferred automatically");
        }
    }
}
