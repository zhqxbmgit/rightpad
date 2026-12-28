namespace Rightpad.Receiver.Tests.MStudy;

internal sealed record Candidate(string Id, int TauMs, int WindowMs, bool Discrete = false)
{
    public static readonly Candidate[] All =
    [
        new("M-A", 10, 40), new("M-B", 12, 50), new("M-C", 12, 60),
        new("M-D", 15, 60), new("M-E", 17, 70),
        new("Z-12", 12, 48, true), new("Z-14", 14, 56, true), new("Z-16", 16, 64, true)
    ];

    public Trace Play(IReadOnlyList<Input> inputs, double gain, IReadOnlySet<long>? missedUs = null,
        Action<int,int>? beforeCommit = null, Action<long,Point2,Point2>? observe = null)
    {
        // Match Replay.Play's microsecond timeline, admission order and 1 ms wake grid.
        // For the continuous family the actual receiver maintains the causal integral
        // at packet boundaries, including arrivals between two scheduled ticks.
        const long origin = 1_000_000;
        long now = origin, last = 0;
        static bool ValidGain(double value) => value is > 0 and <= 30;
        if (inputs.Count == 0 || !ValidGain(gain)) throw new ArgumentException("Invalid replay");
        foreach (var e in inputs)
        {
            if (e.ArrivalUs < last || e.ArrivalUs > 600_000_000 || e.Run == 0 ||
                e.StampUs is < 0 or > long.MaxValue / 1000 || !float.IsFinite(e.X) ||
                !float.IsFinite(e.Y) || (e.Gain is double g && !ValidGain(g)))
                throw new ArgumentException("Invalid input");
            last = e.ArrivalUs;
        }
        List<Output> events = [];
        List<long> completed = [];
        void Submit(int x, int y)
        {
            beforeCommit?.Invoke(x, y);
            events.Add(new(now - origin, x, y));
        }

        var sensitivity = new LiveSensitivity(gain, gain);
        var follower = Discrete ? new FiniteFollower(TauMs) : null;
        var ledger = new CanonicalPositionQuantizer();
        var config = Discrete ? MotionModes.FixedConfiguration(MotionMode.M_R1)
            : new MotionConfiguration(MotionModes.ProductionMode, TauMs, WindowMs);
        using var core = new ResampledMotion(Discrete ? static (_, _) => { } : Submit,
            gain, gain, () => now, origin, finiteCriticalMode: config.Mode,
            configuration: config, liveSensitivity: sensitivity);
        if (core.PeriodMs != 1 || core.ReconstructionDelayMs != 8 || !config.UsesCanonicalQuantizer ||
            !config.WaitsForPlayout || (follower != null ? follower.WindowMs != WindowMs :
            core.KernelTauMs != TauMs || core.KernelSupportMs != WindowMs))
            throw new InvalidDataException("Unexpected M8 path");

        ulong run = 0;
        uint session = 0, sequence = 0;
        int next = 0;
        bool touching = false, busy = false;
        Point2 raw = default, earned = default, offset = default;
        bool Idle() => core.ActiveSessionId == null && core.Schedule.Deadline == null;
        void ClearChain()
        {
            follower?.Clear();
            ledger.Reset();
            busy = touching = false;
            raw = earned = offset = default;
        }
        for (long t = inputs[0].ArrivalUs; t <= last + 5_000_000; t += 1000)
        {
            while (next < inputs.Count && inputs[next].ArrivalUs <= t)
            {
                var e = inputs[next++];
                now = origin + e.ArrivalUs;
                if (e.Kind == Contact.Cancel || run != e.Run || (touching && e.Kind == Contact.Down))
                {
                    core.Reset();
                    ClearChain();
                    run = e.Run;
                    if (e.Kind == Contact.Cancel) continue;
                }
                if (e.Gain is double g) sensitivity.Publish(g, g);
                var point = new Point2(e.X, e.Y);
                if (e.Kind == Contact.Down)
                {
                    // A new raw M8 chain may start while Z still drains. It begins at
                    // the prior earned endpoint, with the existing history and ledger.
                    if (Idle()) { offset += earned; earned = default; }
                    busy = touching = true;
                    session++;
                }
                else
                {
                    if (!touching) throw new InvalidDataException("Missing DOWN");
                    earned += (point - raw) * sensitivity.Current.X;
                    if (e.Kind == Contact.Up) touching = false;
                }
                raw = point;
                var kind = e.Kind switch
                {
                    Contact.Down => TouchEventType.Down,
                    Contact.Move => TouchEventType.Move,
                    Contact.Up => TouchEventType.Up,
                    _ => throw new InvalidDataException("Unknown event")
                };
                core.Process(new(new(2, kind, 1, session, sequence++, run),
                    [new(checked((ulong)e.StampUs * 1000), e.X, e.Y)]));
            }
            now = origin + t;
            bool wake = missedUs?.Contains(t) != true;
            var (generation, due) = core.Schedule;
            if (wake && due <= now) core.Tick(now, generation);
            if (busy)
            {
                bool released = !touching && Idle();
                var (x,y) = core.ReconstructedPosition;
                // The core clears its position exactly on completion. Never expose
                // the target from a queued UP before its reconstruction has finished.
                var target = offset + (released ? earned : new Point2(x,y));
                Point2 position;
                bool done = released;
                if (follower != null)
                {
                    var step = follower.Step(t, wake ? target : null);
                    position = step.Position;
                    done &= step.Settled;
                    if (wake) ledger.Submit(position.X, position.Y, Submit);
                }
                else
                {
                    var (px,py) = core.Position;
                    position = released ? target : new(px,py);
                }
                if (wake) observe?.Invoke(t, target, position);
                if (done && wake)
                {
                    completed.Add(t);
                    ClearChain();
                }
            }
            if (next == inputs.Count && !busy)
            {
                if (core.BufferOverflows != 0) throw new InvalidDataException("Lost path");
                return new(events.ToArray(), completed.ToArray(), core.LateSamples,
                    core.MissedTicks, core.DuplicateTimestamps);
            }
        }
        throw new InvalidDataException("Unterminated replay");
    }
}
