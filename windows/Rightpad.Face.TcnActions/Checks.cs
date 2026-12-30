using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

internal static class Checks
{
    internal static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Plan Pair(TriggerMode mode) => new(
        Plan.DefaultTaps.LeftEye with { Mode = mode }, Plan.DefaultTaps.RightEye with { Mode = mode }, new());

    private const string Symbols = "NLRXabm?";
    private sealed class Rig : IDisposable
    {
        internal long At = 1_000_000, N;
        internal readonly Session S;
        internal View V => S.Read();

        internal Rig(Plan? plan = null)
        {
            S = new Session(() => At);
            Assert(S.Apply(V.Version, plan ?? Plan.DefaultTaps) && S.Resume(V.Version), "Setup");
            Walk("NNN");
            Assert(V.Target == 1 && !V.Any, "Acquire, no warm start");
        }

        internal Frame Next(char symbol, int step = 20_000, int age = 0)
        {
            At += step;
            S.Pulse(V.Version);
            return Examples.Generate(V.Version, new(1, ++N, At - age, N, (int)(N % 3)),
                (Step)Symbols.IndexOf(symbol));
        }

        internal void Walk(string sequence, int step = 20_000)
        {
            foreach (char ch in sequence) S.Submit(Next(ch, step));
        }

        internal void Wait(long us) { At += us; S.Tick(); }
        public void Dispose() => S.Dispose();
    }

    // Check both lamps and owners, including the exact frame and eye of each edge.
    // The reference gets phases directly; the panel side must decode seven scores first.
    private static void Compare(ReadOnlySpan<char> stream, int dt, TriggerMode mode, string? expected = null)
    {
        using var r = new Rig(Pair(mode));
        var reference = new Tcn.Cycle();
        bool left = false, right = false;
        int starts = 0;
        long changes = 0;
        foreach (char ch in stream)
        {
            var frame = r.Next(ch, dt);
            Step input = (Step)Symbols.IndexOf(ch);
            var d = reference.Receive(r.At, input);
            r.S.Submit(frame);
            var v = r.V;
            Assert(frame.Prediction == input && v.Light == d.Light && v.Version == frame.Version, "Phase / lamp mismatch");
            bool wasHeld = left || right;
            if (mode == Hold) { left = d.Light == Left; right = d.Light == Right; }
            if (d.Start != None)
            {
                if (expected != null)
                    Assert(starts < expected.Length && expected[starts] == (d.Start == Left ? 'L' : 'R'), "Unexpected start");
                starts++;
                if (mode == Toggle)
                {
                    if (d.Start == Left) left = !left;
                    else right = !right;
                }
                Assert(v.Last is { } edge && edge.Eye == d.Start && edge.At == r.At &&
                    edge.Down == (mode != Toggle || (d.Start == Left ? left : right)), "Wrong edge or added latency");
            }
            if (mode == Tap)
            {
                // The selected intervals never overlap two starts within a 25 ms click.
                Assert(v.Changes + (v.Any ? 1 : 0) == 2 * starts, "Missing or repeated click");
            }
            else
            {
                Assert(v.LeftOwner.HasValue == left && v.RightOwner.HasValue == right, "Hold or toggle state");
                bool changed = mode == Toggle ? d.Start != None : wasHeld != (d.Light != None);
                Assert(v.Changes == changes + (changed ? 1 : 0), "Repeated edge");
            }
            changes = v.Changes;
        }
        Assert(expected == null || starts == expected.Length, "Missing start");
        r.S.Interrupt(Cause.ReleasedAll);
        Assert(!r.V.Any && r.V.Light == None && r.V.Changes % 2 == 0, "Unbalanced stream");
    }

    private static void Temporal()
    {
        // A left-leaning but undecided score breaks the candidate. Strong
        // bilateral evidence also revokes the preparation until recovery.
        foreach (var (scores, expected) in new (float[], Step)[] {
            ([0, 2, 0, 0, 0, 0, 0], Step.Uncertain),
            ([-8, 2, -8, 1, -8, -8, -8], Step.Uncertain),
            ([0, 2, 0, 4, 0, 0, 0], Step.Block) })
        {
            using var r = new Rig();
            r.Walk("NNLL");
            var f = r.Next('L');
            var mixed = Frame.FromLogits(f.Version, f.Key, f.Target, f.Sight, scores);
            Assert(mixed.Prediction == expected, "Mixed scores");
            r.S.Submit(mixed);
            r.Walk("LL");
            Assert(!r.V.Any && r.V.Changes == 0, "Weak or blocked cannot complete a start");
            r.Walk("L");
            Assert(r.V.Changes == (expected == Step.Uncertain ? 1 : 0), "Preserve original veto");
        }
        var modes = new[] { Tap, Hold, Toggle };
        void Check(string stream, string starts, int dt = 23_000)
        {
            foreach (var mode in modes) Compare(stream, dt, mode, starts);
        }
        Check("LLLNNRRR", "R");
        Check("NNLLLaaammmLLL", "LL");
        Check("NNRRRbbmmRRRbbmmLLLaammRRR", "RRLR");
        Check("NNLLLaaaNmmRRRbbb?NmmLLL", "LRL");
        Check("NNmXm?LLL?LaaaammmmRRRRbbbbmLLLLLL", "RL");
        Check("NNXLLLaaammLLL", "L");
        foreach (var s in new[] { "NNXLLLaammRRR", "NNXLLLaaaRRRRR", "NNXLLLaaam?mRRR", "NNXLLLaaammXRRR",
            "NNLLXRRRR", "NNRXLL", "NNLL?LL", "NNLLRRRR", "NNXXXLLL", "NNLLmLL", "NNRRbbRR" }) Check(s, "");
        Check("NNLLLRRRR", "L");
        Check("NNRRRbbmmRRR", "R", 17_142);
        Check("NNRRRbbmmRRR", "RR", 17_143);
        Check("NNRRRbbmmLLL", "RL", 16_000);
        Check("NNLLLNNLLL", "L", 24_000);
        Check("NNLLLNNLLL", "LL", 24_001);
        Check("NNmmmLLL", "L", 70_000);
        Check("NNmmmLLL", "", 70_001);
        Check("NNLLLaaa" + new string('m', 24) + "RRR", "L");
        Check("NNLLL" + new string('L', 5000), "L");
        int sequences = 0;
        Span<char> stream = stackalloc char[10];
        foreach (int dt in new[] { 16_667, 25_000, 40_000 })
        foreach (var mode in modes)
        {
            "NNLLL".AsSpan().CopyTo(stream);
            for (int code = 0; code < 32768; code++)
            {
                for (int i = 0; i < 5; i++) stream[i + 5] = Symbols[(code >> (3 * i)) & 7];
                Compare(stream, dt, mode);
                sequences++;
            }
        }
        Console.WriteLine($"PASS temporal parity {sequences} sequence/mode runs plus fixed regression streams");
    }

    private static void Catalog()
    {
        Assert(FaceBinding.All.Count == 145 && FaceBinding.All.Distinct().Count() == 145, "Catalog");
        foreach (var key in FaceBinding.All)
        foreach (var side in new[] { Left, Right })
        foreach (var mode in new[] { Tap, Hold, Toggle })
        {
            using var r = new Rig(Plan.Empty.Set(side, new(key, true, mode)));
            var phones = new SimulatedInputs();
            string gesture = side == Left ? "NNLLL" : "NNRRR";
            r.Walk(gesture, 30_000);
            var state = phones.Read(r.S, key);
            Assert(r.V.Changes == 1 && r.V.Owned(side) is { } h && h.Key == key && h.Mode == mode &&
                state.Down && state.FaceHolders == 1 && state.TriggerPressure ==
                    (key is { Kind: BindingKind.Xbox, Key: "LT" or "RT" } ? 255 : 0), "Binding or pressure");
            phones.Set(ExamplePhone.Xiaomi, key, true);
            phones.Set(ExamplePhone.Samsung, key, true);
            r.Walk("X?N", 30_000);
            Assert(r.V.Any == (mode == Toggle), "Ambiguity cannot flip lock");
            if (mode == Toggle) r.Walk(gesture, 30_000);
            Assert(r.V.Changes == 2 && !r.V.Any && phones.Read(r.S, key) is
                { FaceHolders: 0, Xiaomi: true, Samsung: true, Down: true }, "Other holders");
            phones.Set(ExamplePhone.Xiaomi, key, false);
            Assert(phones.Read(r.S, key).Down, "Second phone");
            phones.Set(ExamplePhone.Samsung, key, false);
            Assert(phones.Read(r.S, key) is { Down: false, TriggerPressure: 0 }, "Final release");
        }
        using var off = new Rig(Plan.Empty);
        off.Walk("NNLLLNNRRR");
        Assert(off.V.Light == Right && off.V.Changes == 0 &&
            !off.S.Apply(off.V.Version, Plan.DefaultTaps.Set(Left, Plan.DefaultTaps.RightEye)), "Disabled / duplicate");
        Console.WriteLine("PASS 145 bindings x 2 eyes x 3 modes, two simulated phones, disabled and duplicate bindings");
    }

    private static void Timing()
    {
        var tap = Plan.DefaultTaps.LeftEye;
        foreach (int ms in new[] { 1, 25, 200 })
        {
            using var r = new Rig(Plan.DefaultTaps.Set(Left, tap with { TapMs = ms }));
            r.Walk("NNLLL");
            long due = r.At + ms * 1000;
            while (due - r.At > 50_000) r.Walk("L", 50_000);
            r.Wait(due - r.At - 1);
            Assert(r.V.Any && r.V.Due == due, "Early release");
            r.Wait(1);
            Assert(!r.V.Any && r.V.Light == Left && r.V.Last?.Cause == Cause.TapEnd, "Exact pulse end");
            r.Walk("LLLLLL");
            Assert(r.V.Changes == 2, "No repeat");
        }
        foreach (int lag in new[] { 0, 30_000 })
        {
            using var r = new Rig(Plan.DefaultTaps.Set(Left, tap with { TapMs = 200 }));
            r.Walk("NNLLL");
            r.Walk("NNNN", 40_000);
            // Captured at +180 ms (still down), delivered either before or after the +200 ms up.
            r.S.Submit(r.Next('L', 20_000 + lag, lag));
            r.Walk("LLLLL");
            Assert(r.V.Changes == 2 && !r.V.Any && r.V.Light == Left, $"Never queue overlapping taps, lag={lag}");
            r.Walk("NNLLL", 30_000);
            Assert(r.V.Changes == 3, "Fresh click after overlap");
        }
        using (var r = new Rig(Plan.DefaultTaps.Set(Left, tap with { TapMs = 200 })))
        {
            r.Walk("NNLLL");
            r.Walk("NNNNLLL", 40_000);
            Assert(r.V.Changes == 3 && r.V.LeftOwner != null, "New gesture at exact previous deadline");
        }
        using (var r = new Rig(Plan.DefaultTaps.Set(Left, tap with { TapMs = 200 })))
        {
            r.Walk("NNLLLNNRRR");
            Assert(r.V.LeftOwner != null && r.V.RightOwner != null, "Other eye can tap during a pulse");
            r.Wait(25_000);
            Assert(r.V.LeftOwner != null && r.V.RightOwner == null, "Only right expires");
            r.Walk("NNN", 25_000);
            Assert(!r.V.Any && r.V.Changes == 4 && r.V.Last is { Eye: Left, Cause: Cause.TapEnd },
                "Independent pulse ends");
        }
        var delay = Plan.DefaultTaps.Set(Left, tap with { DelayMs = 60 });
        using (var r = new Rig(delay))
        {
            r.Walk("NNLLL");
            Assert(!r.V.Any && r.V.Light == Left, "Delay and onset");
            r.Wait(30_000);
            Assert(!r.V.Any, "No timer press");
            r.S.Submit(r.Next('L', 1, 10_002));
            Assert(!r.V.Any, "Delay uses capture time");
            r.S.Submit(r.Next('L', 1, 10_002));
            Assert(r.V.Any && r.V.Last?.At == r.At, "Delay ends on fresh frame");
        }
        foreach (char stop in "NRXabm?")
        {
            using var r = new Rig(delay);
            r.Walk("NNLLL" + stop + "LLLLL");
            Assert(r.V.Changes == 0, "Cancelled delay");
        }
        using (var r = new Rig(delay))
        {
            r.Walk("NNLLL");
            r.S.Interrupt(Cause.ReleasedAll);
            r.Walk("LLLLL");
            Assert(r.V.Changes == 0, "Stale delayed press");
        }
        using (var r = new Rig(new(new(new(BindingKind.Mouse, "Left"), true, Toggle),
            new(new(BindingKind.Mouse, "Right"), true, Toggle), new(MouseSeconds: 1))))
        {
            r.Walk("NNLLL");
            long due = r.At + 1_000_000;
            r.Walk("NNRRR");
            while (due - r.At > 50_000) r.Walk("R", 50_000);
            r.Wait(due - r.At - 1);
            Assert(r.V.LeftOwner != null && r.V.RightOwner != null, "Mouse guard early");
            r.Wait(1);
            r.Walk("RRRR");
            Assert(!r.V.Any && r.V.Changes == 4 && r.V.Last?.Cause == Cause.MouseTimeout, "Mouse guard");
        }
        Console.WriteLine("PASS pulse boundaries, late overlap, independent eyes, explicit delay, cancellation and mouse guard");
    }

    private static Rig Locked()
    {
        var r = new Rig(Pair(Toggle));
        r.Walk("NNLLLNNRRR");
        Assert(r.V.LeftOwner != null && r.V.RightOwner != null, "Lock both");
        return r;
    }

    private static void Safety()
    {
        void Release(Cause cause, Action<Rig> act, bool fault = false)
        {
            using var r = Locked();
            var old = r.Next('R');
            var phones = new SimulatedInputs();
            var key = r.V.LeftOwner!.Value.Key;
            phones.Set(ExamplePhone.Xiaomi, key, true);
            act(r);
            r.S.Submit(old);
            Assert(!r.V.Any && r.V.Light == None && r.V.Last?.Cause == cause && r.V.Changes == 4 &&
                r.V.Version != old.Version && (r.V.Phase == Phase.Faulted) == fault &&
                phones.Read(r.S, key) is { Down: true, FaceHolders: 0 }, $"Release {cause}");
        }
        foreach (var cause in new[] { Cause.FocusLost, Cause.Paused, Cause.ReleasedAll, Cause.TargetLost,
            Cause.Worker, Cause.Channel, Cause.Device, Cause.Control })
            Release(cause, r => r.S.Interrupt(cause), cause is Cause.Worker or Cause.Channel or Cause.Device or Cause.Control);
        Release(Cause.Closed, r => r.Dispose());
        Release(Cause.Rebound, r => Assert(r.S.Apply(r.V.Version, Plan.DefaultTaps), "Rebind"));
        Release(Cause.Missing, r => r.S.Submit(r.Next('N') with { Sight = Sight.Covered }));
        Release(Cause.Missing, r => r.S.Submit(r.Next('N') with { Sight = Sight.Unreliable }));
        Release(Cause.TargetLost, r => r.S.Submit(r.Next('N') with { Target = 2 }));
        Release(Cause.TargetLost, r => r.S.Submit(r.Next('N') with { Sight = Sight.Lost }));
        foreach (var edit in new Func<Ticket, Ticket>[] {
            t => t with { Run = 2 }, t => t with { Slot = -1 }, t => t with { Capture = t.Capture - 2 },
            t => t with { Source = t.Source - 2 }, t => t with { ArrivalUs = t.ArrivalUs - 40_000 },
            t => t with { ArrivalUs = t.ArrivalUs + 1 }, t => t with { ArrivalUs = t.ArrivalUs - Ticket.Deadline } })
            Release(Cause.InvalidFrame, r => {
                var f = r.Next('L');
                r.S.Submit(f with { Key = edit(f.Key) });
            });
        foreach (float[] values in new float[][] { [], new float[8], [0,0,0,0,float.NaN,0,0], [0,float.PositiveInfinity,0,0,0,0,0] })
            Release(Cause.Prediction, r => {
                var f = r.Next('R');
                r.S.Submit(Frame.FromLogits(f.Version, f.Key, 1, Sight.Visible, values));
            }, true);
        Release(Cause.Prediction, r => r.S.Submit(r.Next('R') with { Prediction = (Step)99 }), true);
        Release(Cause.Clock, r => r.Wait(-1), true);
        Release(Cause.Heartbeat, r => r.Wait(Session.Heartbeat), true);
        using (var r = Locked())
        {
            // Keep the control heartbeat alive. A missing stream first releases
            // the owners at 100 ms, then faults at 2.5 s without releasing twice.
            for (long t = Ticket.Deadline; t < Session.Progress; t += Ticket.Deadline)
            {
                r.At += Ticket.Deadline;
                r.S.Pulse(r.V.Version);
                Assert(!r.V.Any && r.V.Phase == Phase.Running && r.V.Last?.Cause == Cause.Expired, "Frame loss first");
            }
            r.Wait(Ticket.Deadline);
            Assert(r.V.Phase == Phase.Faulted && r.V.Reason == Cause.NoProgress && r.V.Changes == 4 &&
                r.V.Last?.Cause == Cause.Expired, "No second release on progress failure");
        }
        Release(Cause.Expired, r => {
            r.Wait(Ticket.Deadline - 20_001);
            Assert(r.V.Any, "Fresh until deadline");
            r.Wait(1);
        });
        using (var r = Locked())
        {
            var old = r.Next('L');
            r.S.Interrupt(Cause.TargetLost);
            r.Walk("NNN");
            var request = r.V.Confirmation!.Value;
            r.S.Submit(r.Next('L') with { Target = 2 });
            r.Walk("LLL");
            Assert(!r.S.Confirm(request) && r.S.Confirm(r.V.Confirmation!.Value), "Fresh confirmation required");
            r.S.Submit(old with { Prediction = null });
            r.S.Submit(old with { Version = r.V.Version, Prediction = null });
            r.Walk("LLL");
            Assert(r.V.Phase == Phase.Running && !r.V.Any && r.V.Changes == 4, "No old work after confirmation");
            r.Walk("NNLLL");
            Assert(r.V.Changes == 5 && r.V.LeftOwner != null, "Fresh rest after confirmation");
        }
        using (var r = new Rig())
        {
            for (int i = 0; i < 500; i++) r.Walk("NNLLLNNRRR", 30_000);
            r.Wait(25_000);
            Assert(!r.V.Any && r.V.Changes == 2000 && r.S.History(1936) == null &&
                r.S.History(1937)?.Sequence == 1937, "Bounded history");
        }
        for (int i = 0; i < 128; i++)
        {
            using var r = new Rig(Pair(Hold));
            r.Walk("NNLL");
            var f = r.Next('L');
            Parallel.Invoke(() => r.S.Submit(f), () => r.S.Interrupt(Cause.FocusLost), r.Dispose);
            Assert(r.V.Phase == Phase.Closed && !r.V.Any && r.V.Changes is 0 or 2, "Close race");
        }
        Console.WriteLine("PASS safety and holders, version and target fences, invalid results, stale work and 128 close races");
    }

    private static void Independent()
    {
        // No dispatcher and no manual Tick. Read and History never advance time.
        foreach (int ms in new[] { 1, 25, 200, 0 })
        {
            using var s = new Session();
            long number = 0, at = 0;
            var plan = ms == 0 ? Pair(Hold) :
                Plan.DefaultTaps.Set(Left, Plan.DefaultTaps.LeftEye with { TapMs = ms });
            Assert(s.Apply(s.Read().Version, plan) && s.Resume(s.Read().Version), "Live clock start");
            void Feed(Step phase)
            {
                var version = s.Read().Version;
                s.Pulse(version);
                Thread.Sleep(2);
                at = Session.Micros();
                s.Submit(Examples.Generate(version, new(1, ++number, at, number, 0), phase));
            }
            for (int i = 0; i < 5; i++) Feed(Step.Rest);
            for (int i = 0; i < 3; i++) Feed(Step.Left);
            var down = s.History(1) ?? throw new Exception("Live press missing");
            long due = ms == 0 ? at + Ticket.Deadline : down.At + 1000L * ms;
            if (ms == 200)
                while (Session.Micros() < due - 55_000) { Thread.Sleep(12); Feed(Step.Rest); }
            while (s.History(2) == null && Session.Micros() < due + 100_000) Thread.Sleep(5);
            var up = s.History(2) ?? throw new Exception("Live release missing");
            Assert(!s.Read().Any && up.Holder == down.Holder && !up.Down &&
                up.Cause == (ms == 0 ? Cause.Expired : Cause.TapEnd) && up.At >= due &&
                up.At - due < 100_000, "Independent deadline");
            Console.WriteLine($"TIMER mode={up.Cause} ms={(ms == 0 ? 100 : ms)} delayUs={up.At - due} precise={s.Precise}");
        }
    }

    internal static void Run()
    {
        Temporal();
        Catalog();
        Timing();
        Safety();
        Independent();
    }
}
