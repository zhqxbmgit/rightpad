using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Xml.Linq;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class Cz1CadenceSwitchTests
{
    private static Func<Task> S(Action a) => () => { a(); return Task.CompletedTask; };

    public static IEnumerable<(string Name, Func<Task> Run)> Cases =>
    [
        ("C-Z1 cadence 250 Hz exact parity with original 4 ms oracle (normal/micro/reversal/glide)", S(() => DeterministicOracle(Cz1Cadence.Hz250))),
        ("C-Z1 cadence 500 Hz exact parity with round-2 2 ms + 4 ms stationary-target snap oracle", S(() => DeterministicOracle(Cz1Cadence.Hz500))),
        ("C-Z1 cadence 500 Hz micro-movement 4 ms stationary snap gate vs 250 Hz immediate snap", S(StationarySnapGate)),
        ("C-Z1 cadence idle switch immediate effect and unified deadline/step snapshot", S(IdleSwitchAndSnapshot)),
        ("C-Z1 cadence busy touching / UP release-pending / glide defer until natural stop", S(BusyDeferStages)),
        ("C-Z1 cadence new DOWN interrupting glide retains old cadence until busy chain ends", S(InterruptedGlideRetainsOldCadence)),
        ("C-Z1 cadence repeated clicks last-wins and clicking back cancels pending without carry loss", S(CancelPendingAndRepeatedClicks)),
        ("C-Z1 cadence back-and-forth switching without stale tick bleed or duplicate displacement", S(BackAndForthNoBleed)),
        ("C-Z1 cadence M-R1 round-trip preserves selection and isolates M-R1 rhythm", S(Mr1RoundTripIsolation)),
        ("C-Z1 cadence process-local only / never written to settings.json / restart defaults 250 Hz", ProcessLocalPersistence),
        ("C-Z1 cadence same-process fake Runtime keeps MotionClock/UDP/HID/connection alive", RuntimeSameProcessSwitch),
        ("C-Z1 cadence UI ViewModel / Diagnostics / MotionTrace / FlightRecorder truth", DiagnosticsAndViewModels),
        ("C-Z1 cadence H1 single-cadence 500 Hz and cross-switch segmented evidence", S(H1SingleAndCrossSwitch)),
        ("smooth M cadence XAML markup bindings and automation IDs", S(Markup))
    ];

    private const long Origin = 100_000;
    private const long Freq = 1_000_000;
    private const long Ms = 1_000;
    private static readonly Cz1Parameters TrialParams = new(160000, 15000, 30, 1, 120000, .5, 2);

    // Independent reference oracle implementing exact historical 250 Hz (original)
    // and exact historical round-2 500 Hz (2 ms step + 4 ms / 2-step unchanged target gate).
    private sealed class ReferenceOracle(Cz1Parameters parameters, Cz1Cadence cadence)
    {
        public double X, Y, Vx, Vy, Tx, Ty, Ix, Iy, Cx, Cy;
        public bool Glide;
        private int unchangedSteps;
        private readonly double dt = cadence == Cz1Cadence.Hz500 ? 2 / 1000.0 : 0.004;
        private readonly int requiredUnchanged = cadence == Cz1Cadence.Hz500 ? 2 : 0;

        public void Down()
        {
            X = Tx = Cx; Y = Ty = Cy;
            Vx = Vy = Ix = Iy = 0;
            Glide = false;
            unchangedSteps = 0;
        }

        public void SetTarget(double x, double y)
        {
            if (x != Tx || y != Ty) unchangedSteps = 0;
            Tx = x; Ty = y;
        }

        public bool Step()
        {
            if (Glide)
            {
                double s = Math.Sqrt(Vx * Vx + Vy * Vy);
                double decel = parameters.GlideDeceleration * dt;
                if (s <= decel + parameters.VelocityThreshold) { Vx = Vy = 0; return true; }
                double k = (s - decel) / s;
                Vx *= k; Vy *= k;
                X += Vx * dt; Y += Vy * dt;
                return false;
            }
            double dx = Tx - X, dy = Ty - Y;
            double d = Math.Sqrt(dx * dx + dy * dy);
            double v = Math.Sqrt(Vx * Vx + Vy * Vy);
            bool still = unchangedSteps >= requiredUnchanged;
            if (!still) unchangedSteps++;
            if (still && d < parameters.PositionThreshold && v < parameters.VelocityThreshold)
            {
                X = Tx; Y = Ty; Vx = Vy = 0;
                return false;
            }
            double w = 1.0 / parameters.TauSeconds;
            double ax = dx * w * w - Vx * 2.0 * parameters.DampingRatio * w;
            double ay = dy * w * w - Vy * 2.0 * parameters.DampingRatio * w;
            double a = Math.Sqrt(ax * ax + ay * ay);
            if (a > parameters.MaxAcceleration) { double k = parameters.MaxAcceleration / a; ax *= k; ay *= k; }
            Vx += ax * dt; Vy += ay * dt;
            v = Math.Sqrt(Vx * Vx + Vy * Vy);
            if (v > parameters.MaxVelocity) { double k = parameters.MaxVelocity / v; Vx *= k; Vy *= k; }
            X += Vx * dt; Y += Vy * dt;
            return false;
        }

        public (int X, int Y) Emit()
        {
            int dx = ZhqTrackpadDynamics.JavaRound(X - Ix);
            int dy = ZhqTrackpadDynamics.JavaRound(Y - Iy);
            Ix += dx; Iy += dy;
            return (dx, dy);
        }

        public void SaveCarry() { Cx = X - Ix; Cy = Y - Iy; }
    }

    private sealed class H : IDisposable
    {
        public long Now = Origin;
        public readonly List<(long At, int X, int Y)> Output = [];
        public readonly ResampledMotion M;
        private uint sequence;

        public H(bool c = true, Cz1Cadence cadence = Cz1Cadence.Hz250, Cz1Parameters? parameters = null,
            double gain = 1, HitchTraceRecorder? hitch = null, long runtimeRun = 1)
        {
            M = new((x, y) => Output.Add((Now, x, y)), gain, gain, () => Now, Freq,
                finiteCriticalMode: MotionMode.M_R1, liveSensitivity: new(gain, gain),
                hitchTrace: hitch, runtimeRun: runtimeRun);
            if (parameters is not null) M.RequestCz1(parameters);
            M.RequestCz1Cadence(cadence);
            if (c) M.RequestProfile(MotionProfile.Cinematic);
        }

        public void Touch(TouchEventType e, int tMs, float x, float y = 0, uint session = 1, ulong run = 1)
        {
            Now = Origin + tMs * Ms;
            M.Process(new(new(2, e, 1, session, sequence++, run), [new((ulong)tMs * 1_000_000, x, y)]));
        }

        public void Tick(int tMs, long? generation = null)
        {
            Now = Origin + tMs * Ms;
            M.Tick(Now, generation ?? M.Schedule.Generation);
        }

        public void StepDeadlines(int maxMs = 4000)
        {
            while (M.Schedule.Deadline is long deadline && deadline <= Origin + maxMs * Ms)
            {
                Now = deadline;
                M.Tick(Now, M.Schedule.Generation);
            }
        }

        public void Dispose() => M.Dispose();
    }

    internal sealed record OraclePath(string Name, IReadOnlyList<(long T, TouchEventType Type, float X, float Y)> InputsMs,
        IReadOnlyList<(long At, int X, int Y)> OutputsUs, long CompletionUs);

    internal static void DeterministicOracle(Cz1Cadence cadence, Cz1Parameters? parameters = null,
        Action<OraclePath>? verify = null)
    {
        int periodMs = Cz1Cadences.PeriodMs(cadence);
        // Four scenarios: very slow micro (180 counts/s), normal swipe (1200), fast reversal (6200), short fast flick + glide.
        var scenarios = new (string Name, int DurationMs, int? TurnMs, double SpeedCountsPerS)[]
        {
            ("micro-180", 1200, 600, 180),
            ("normal-1200", 1200, 600, 1200),
            ("fast-reversal-6200", 1200, 600, 6200),
            ("short-flick-glide", 140, null, 5000)
        };
        foreach (var sc in scenarios)
        {
            using var h = new H(c: true, cadence: cadence, parameters: parameters ?? TrialParams, gain: 10);
            Equal(periodMs, h.M.PeriodMs, $"{sc.Name} period");
            Equal(12, h.M.ReconstructionDelayMs, $"{sc.Name} C12");
            var oracle = new ReferenceOracle(parameters ?? TrialParams, cadence);
            var expected = new List<(long At, int X, int Y)>();
            var points = new List<(long T, double X, double Y)>();
            double rawX = 0, rawY = 0, tx = 0, ty = 0;
            long? releaseMarker = null;

            double CountsAt(double sec) => sc.TurnMs is int turn
                ? sc.SpeedCountsPerS * Math.Min(sec, 2 * (turn / 1000.0) - sec)
                : sc.SpeedCountsPerS * sec;

            var inputEvents = new List<(long T, TouchEventType Type, float X, float Y)>();
            inputEvents.Add((0, TouchEventType.Down, 0, 0));
            for (long t = 8; t < sc.DurationMs; t += 8)
            {
                double distPx = CountsAt(t / 1000.0) / 10.0;
                inputEvents.Add((t, TouchEventType.Move, (float)(.8 * distPx), (float)(-.6 * distPx)));
            }
            {
                double distPx = CountsAt(sc.DurationMs / 1000.0) / 10.0;
                inputEvents.Add((sc.DurationMs, TouchEventType.Up, (float)(.8 * distPx), (float)(-.6 * distPx)));
            }

            int nextInput = 0;
            uint seq = 0;
            long? prevTick = null;
            int nonZeroInternalVelocity = 0;
            int activeTicks = 0;
            while (nextInput < inputEvents.Count || h.M.Schedule.Deadline is not null)
            {
                long arrival = nextInput < inputEvents.Count ? Origin + inputEvents[nextInput].T * Ms : long.MaxValue;
                var schedule = h.M.Schedule;
                long deadline = schedule.Deadline ?? long.MaxValue;
                if (arrival <= deadline)
                {
                    var ev = inputEvents[nextInput++];
                    h.Now = arrival;
                    h.M.Process(new(new(2, ev.Type, 1, 1, seq++, 1), [new((ulong)ev.T * 1_000_000, ev.X, ev.Y)]));
                    if (ev.Type == TouchEventType.Down)
                    {
                        oracle.Down();
                        rawX = ev.X; rawY = ev.Y; tx = ty = 0;
                        points.Clear();
                        points.Add((Origin + 12 * Ms, 0, 0));
                    }
                    else
                    {
                        tx += ((double)ev.X - rawX) * 10.0;
                        ty += ((double)ev.Y - rawY) * 10.0;
                        rawX = ev.X; rawY = ev.Y;
                        long mapped = Math.Max(points[^1].T, Origin + (ev.T + 12) * Ms);
                        if (points[^1].T == mapped) points[^1] = (mapped, tx, ty);
                        else points.Add((mapped, tx, ty));
                        if (ev.Type == TouchEventType.Up) releaseMarker = mapped;
                    }
                }
                else
                {
                    if (prevTick is long prior) Equal(periodMs * Ms, deadline - prior, $"{sc.Name} exact cadence spacing");
                    prevTick = deadline;
                    h.Now = deadline;
                    var left = points.Last(p => p.T <= deadline);
                    var right = points.FirstOrDefault(p => p.T > deadline);
                    double rx = right.T == 0 ? left.X : left.X + (right.X - left.X) * ((deadline - left.T) / (double)(right.T - left.T));
                    double ry = right.T == 0 ? left.Y : left.Y + (right.Y - left.Y) * ((deadline - left.T) / (double)(right.T - left.T));
                    if (releaseMarker is long marker && deadline >= marker && !oracle.Glide) oracle.Glide = true;
                    if (!oracle.Glide) oracle.SetTarget(rx, ry);
                    bool stop = oracle.Step();
                    var delta = oracle.Emit();
                    if (delta != (0, 0)) expected.Add((deadline, delta.X, delta.Y));
                    h.M.Tick(deadline, schedule.Generation);
                    if (deadline >= Origin + 200 * Ms && deadline <= Origin + 500 * Ms)
                    {
                        activeTicks++;
                        if (h.M.CinematicDynamics.Velocity != (0d, 0d)) nonZeroInternalVelocity++;
                    }
                    if (stop)
                    {
                        oracle.SaveCarry();
                        Check(h.M.Schedule.Deadline is null, $"{sc.Name} stops on exact same tick");
                        Equal((oracle.Cx, oracle.Cy), h.M.CinematicDynamics.CarryOver, $"{sc.Name} exact carry");
                        break;
                    }
                    Equal((oracle.X, oracle.Y), h.M.CinematicDynamics.Position, $"{sc.Name} exact position");
                    Equal((oracle.Vx, oracle.Vy), h.M.CinematicDynamics.Velocity, $"{sc.Name} exact velocity");
                    Equal((oracle.Ix, oracle.Iy), h.M.CinematicDynamics.LastSent, $"{sc.Name} exact ledger");
                }
            }
            Check(expected.Count > 0 && expected.SequenceEqual(h.Output), $"{sc.Name} every native output and timestamp exact");
            verify?.Invoke(new(sc.Name, inputEvents,
                expected.Select(e => (e.At - Origin, e.X, e.Y)).ToArray(), h.Now - Origin));
            if (sc.Name == "micro-180")
                Equal(activeTicks, nonZeroInternalVelocity, "micro-180 never suffers round-1 premature zero-velocity snap");
        }
    }

    private static void StationarySnapGate()
    {
        // Original 250 Hz snaps immediately on step 1 for sub-threshold target.
        var d250 = new ZhqTrackpadDynamics();
        d250.Configure(Cz1Parameters.Default, Cz1Cadence.Hz250);
        d250.Down();
        d250.SetTarget(0.4, 0);
        d250.Step();
        Equal((0.4, 0.0), d250.Position, "250 Hz retains original immediate low-speed snap");
        Equal((0.0, 0.0), d250.Velocity, "250 Hz zeroes velocity on snap");

        // Round-2 500 Hz requires 2 unchanged steps (~4 ms) before allowing snap.
        var d500 = new ZhqTrackpadDynamics();
        d500.Configure(Cz1Parameters.Default, Cz1Cadence.Hz500);
        d500.Down();
        for (int i = 1; i <= 300; i++)
        {
            d500.SetTarget(0.36 * i, 0);
            d500.Step();
        }
        Check(d500.Velocity.X > 170 && d500.Velocity.X < 190, "500 Hz 180 counts/s engages follower instead of snapping every step");
        for (int i = 0; i < 512; i++) d500.Step();
        Check(d500.Position == d500.Target && d500.Velocity == (0d, 0d), "500 Hz static held target settles cleanly");

        d500.Reset();
        d500.Down();
        d500.SetTarget(0.4, 0);
        d500.Step();
        Check(d500.Position.X is > 0 and < 0.4, "500 Hz step 1 (2 ms) does not snap early");
        d500.Step();
        Check(d500.Position.X < 0.4, "500 Hz step 2 (4 ms) completes unchanged window before snap");
        d500.Step();
        Check(d500.Position == d500.Target && d500.Velocity == (0d, 0d), "500 Hz snaps once target stayed unchanged for 4 ms");
    }

    private static void IdleSwitchAndSnapshot()
    {
        using var h = new H(c: true, cadence: Cz1Cadence.Hz250);
        Equal((Cz1Cadence.Hz250, Cz1Cadence.Hz250, false), h.M.CaptureCz1CadenceState(), "default 250 Hz");
        Equal(4, h.M.PeriodMs, "250 Hz period 4 ms");
        Equal("250 Hz", h.M.NativeOutputCadence, "250 Hz native cadence");
        Equal(0.004, h.M.CinematicDynamics.StepDt, "250 Hz dt 4 ms");

        h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz500, false), h.M.CaptureCz1CadenceState(), "idle 500 Hz immediate");
        Equal(2, h.M.PeriodMs, "500 Hz period 2 ms");
        Equal("500 Hz", h.M.NativeOutputCadence, "500 Hz native cadence");
        Equal(0.002, h.M.CinematicDynamics.StepDt, "500 Hz dt 2 ms");

        // Verify actual first tick advances deadline by 2 ms AND integrates by 0.002 s (unified snapshot).
        h.Touch(TouchEventType.Down, 0, 0);
        h.Touch(TouchEventType.Move, 2, 100000);
        Equal(Origin + 12 * Ms, h.M.Schedule.Deadline, "C12 first deadline");
        h.Tick(12);
        Equal(Origin + 14 * Ms, h.M.Schedule.Deadline, "500 Hz next deadline +2 ms");
        h.Tick(14);
        Equal(Origin + 16 * Ms, h.M.Schedule.Deadline, "500 Hz next deadline +2 ms");
        Equal(80000 * 0.002, h.M.CinematicDynamics.Velocity.X, "500 Hz integration step uses exact 0.002 s");
        h.Touch(TouchEventType.Up, 15, 100000);
        h.StepDeadlines();

        // Switch back to 250 Hz while idle.
        h.M.RequestCz1Cadence(Cz1Cadence.Hz250);
        Equal((Cz1Cadence.Hz250, Cz1Cadence.Hz250, false), h.M.CaptureCz1CadenceState(), "idle back to 250 Hz");
        Equal(4, h.M.PeriodMs, "250 Hz restored 4 ms");
        Equal(0.004, h.M.CinematicDynamics.StepDt, "250 Hz restored 0.004 s");
    }

    private static void BusyDeferStages()
    {
        foreach (var initial in new[] { Cz1Cadence.Hz250, Cz1Cadence.Hz500 })
        foreach (string stage in new[] { "touching", "pending", "glide" })
        {
            var next = initial == Cz1Cadence.Hz250 ? Cz1Cadence.Hz500 : Cz1Cadence.Hz250;
            int step = Cz1Cadences.PeriodMs(initial);
            using var candidate = new H(c: true, cadence: initial);
            using var reference = new H(c: true, cadence: initial);

            void Feed(H x)
            {
                x.Touch(TouchEventType.Down, 0, 0);
                x.Touch(TouchEventType.Move, 4, 100000);
                for (int t = 12; t <= 100; t += step) x.Tick(t);
            }
            Feed(candidate); Feed(reference);
            if (stage != "touching")
            {
                candidate.Touch(TouchEventType.Up, 101, 100000);
                reference.Touch(TouchEventType.Up, 101, 100000);
            }
            if (stage == "glide")
            {
                for (int t = 100 + step; t <= 116; t += step) { candidate.Tick(t); reference.Tick(t); }
                Check(candidate.M.CinematicDynamics.Gliding, $"{initial}/{stage} entered glide");
            }
            var beforeSchedule = candidate.M.Schedule;
            candidate.M.RequestCz1Cadence(next);
            Equal(beforeSchedule, candidate.M.Schedule, $"{initial}/{stage} request does not retime or fence busy chain");
            Equal((next, initial, true), candidate.M.CaptureCz1CadenceState(), $"{initial}/{stage} pending truthful");
            Equal(step, candidate.M.PeriodMs, $"{initial}/{stage} active period unchanged while busy");
            Equal(Cz1Cadences.DtSeconds(initial), candidate.M.CinematicDynamics.StepDt, $"{initial}/{stage} active dt unchanged while busy");

            if (stage == "touching")
            {
                candidate.Touch(TouchEventType.Up, 101, 100000);
                reference.Touch(TouchEventType.Up, 101, 100000);
            }
            int start = stage == "glide" ? 116 + step : 100 + step;
            for (int t = start; t < 2000; t += step)
            {
                candidate.Tick(t); reference.Tick(t);
                Check(candidate.Output.SequenceEqual(reference.Output), $"{initial}/{stage} busy output exact");
                if (candidate.M.Schedule.Deadline is null) break;
                Equal(initial, candidate.M.CaptureCz1CadenceState().Active, $"{initial}/{stage} active stays old until stop");
            }
            Check(candidate.M.Schedule.Deadline is null, $"{initial}/{stage} natural stop");
            Equal((next, next, false), candidate.M.CaptureCz1CadenceState(), $"{initial}/{stage} switched atomically at idle");
            Equal(Cz1Cadences.PeriodMs(next), candidate.M.PeriodMs, $"{initial}/{stage} new period active");
            Equal(Cz1Cadences.DtSeconds(next), candidate.M.CinematicDynamics.StepDt, $"{initial}/{stage} new dt active");
            Equal((0d, 0d), candidate.M.CinematicDynamics.CarryOver, $"{initial}/{stage} cross-cadence carry cleared");
        }
    }

    private static void InterruptedGlideRetainsOldCadence()
    {
        using var h = new H(c: true, cadence: Cz1Cadence.Hz250);
        h.Touch(TouchEventType.Down, 0, 0);
        h.Touch(TouchEventType.Move, 4, 100000);
        for (int t = 12; t <= 100; t += 4) h.Tick(t);
        h.Touch(TouchEventType.Up, 101, 100000);
        for (int t = 104; t <= 116; t += 4) h.Tick(t);
        Check(h.M.CinematicDynamics.Gliding, "in glide");

        h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz250, true), h.M.CaptureCz1CadenceState(), "pending 500 Hz during glide");

        long staleGeneration = h.M.Schedule.Generation;
        h.Touch(TouchEventType.Down, 118, 500, session: 2);
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz250, true), h.M.CaptureCz1CadenceState(), "new DOWN interrupting glide keeps old 250 Hz cadence");
        Equal(4, h.M.PeriodMs, "interrupted chain keeps 4 ms period");
        Equal(0.004, h.M.CinematicDynamics.StepDt, "interrupted chain keeps 4 ms dt");
        Equal(Origin + 130 * Ms, h.M.Schedule.Deadline, "new contact C12 deadline");

        int countBeforeStale = h.Output.Count;
        h.Tick(150, staleGeneration);
        Equal(countBeforeStale, h.Output.Count, "stale glide generation emits nothing");

        h.Touch(TouchEventType.Move, 122, 10500, session: 2);
        h.Tick(130);
        Equal(Origin + 134 * Ms, h.M.Schedule.Deadline, "interrupted chain still steps at 4 ms");
        h.Tick(134);
        Equal(80000 * 0.004, h.M.CinematicDynamics.Velocity.X, "interrupted chain still integrates with 4 ms dt");

        h.Touch(TouchEventType.Up, 135, 10500, session: 2);
        h.StepDeadlines();
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz500, false), h.M.CaptureCz1CadenceState(), "applies 500 Hz once full busy chain reaches idle");
        Equal(2, h.M.PeriodMs, "new 2 ms period after full busy chain ends");
    }

    private static void CancelPendingAndRepeatedClicks()
    {
        using var h = new H(c: true, cadence: Cz1Cadence.Hz250);
        h.Touch(TouchEventType.Down, 0, 0);
        h.Touch(TouchEventType.Move, 4, 0.3f);
        h.Tick(16);

        // Request 500 -> back to 250 -> cancels pending cleanly.
        h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz250, true), h.M.CaptureCz1CadenceState(), "pending 500");
        h.M.RequestCz1Cadence(Cz1Cadence.Hz250);
        Equal((Cz1Cadence.Hz250, Cz1Cadence.Hz250, false), h.M.CaptureCz1CadenceState(), "clicking active 250 cancels pending");

        h.Touch(TouchEventType.Up, 17, 0.3f);
        h.StepDeadlines();
        Equal((Cz1Cadence.Hz250, Cz1Cadence.Hz250, false), h.M.CaptureCz1CadenceState(), "remains 250 Hz at idle");
        Check(h.M.CinematicDynamics.CarryOver.X != 0, "cancelled switch preserves natural carry");

        // Repeated clicks while busy: 500 -> 250 -> 500 => last click wins.
        h.Touch(TouchEventType.Down, 100, 0, session: 2);
        h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        h.M.RequestCz1Cadence(Cz1Cadence.Hz250);
        h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz250, true), h.M.CaptureCz1CadenceState(), "last click 500 wins");
        h.Touch(TouchEventType.Up, 104, 0, session: 2);
        h.StepDeadlines();
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz500, false), h.M.CaptureCz1CadenceState(), "last click applied at idle");
    }

    private static void BackAndForthNoBleed()
    {
        using var switching = new H(c: true, cadence: Cz1Cadence.Hz250, parameters: TrialParams, gain: 10);
        using var fresh250 = new H(c: true, cadence: Cz1Cadence.Hz250, parameters: TrialParams, gain: 10);
        using var fresh500 = new H(c: true, cadence: Cz1Cadence.Hz500, parameters: TrialParams, gain: 10);

        List<(long RelAt, int X, int Y)> RunStroke(H target, int baseMs, uint session)
        {
            int startCount = target.Output.Count;
            long baseQpc = Origin + baseMs * Ms;
            target.Touch(TouchEventType.Down, baseMs, 0, 0, session: session);
            for (int dt = 8; dt < 120; dt += 8)
                target.Touch(TouchEventType.Move, baseMs + dt, dt * 1.5f, -dt * 0.75f, session: session);
            target.Touch(TouchEventType.Up, baseMs + 120, 180f, -90f, session: session);
            target.StepDeadlines(baseMs + 1000);
            return target.Output.Skip(startCount).Select(o => (o.At - baseQpc, o.X, o.Y)).ToList();
        }

        var expected250 = RunStroke(fresh250, 0, 1);
        var expected500 = RunStroke(fresh500, 0, 1);

        // Stroke 1 at 250 Hz
        var s1 = RunStroke(switching, 0, 1);
        long genAfter1 = switching.M.Schedule.Generation;
        Check(s1.SequenceEqual(expected250), "stroke 1 matches fresh 250 Hz");

        // Switch 250 -> 500, try firing stale generation from stroke 1 -> zero output!
        switching.M.RequestCz1Cadence(Cz1Cadence.Hz500);
        int countBeforeStale = switching.Output.Count;
        switching.Tick(1500, genAfter1 - 1);
        Equal(countBeforeStale, switching.Output.Count, "no stale tick bleeds across 250->500 boundary");

        // Stroke 2 at 500 Hz
        var s2 = RunStroke(switching, 2000, 2);
        long genAfter2 = switching.M.Schedule.Generation;
        Check(s2.SequenceEqual(expected500), "stroke 2 matches fresh 500 Hz with zero duplicate displacement");

        // Switch 500 -> 250, try stale tick -> zero output!
        switching.M.RequestCz1Cadence(Cz1Cadence.Hz250);
        countBeforeStale = switching.Output.Count;
        switching.Tick(3500, genAfter2 - 1);
        Equal(countBeforeStale, switching.Output.Count, "no stale tick bleeds across 500->250 boundary");

        // Stroke 3 back at 250 Hz -> exact parity with fresh 250 Hz!
        var s3 = RunStroke(switching, 4000, 3);
        Check(s3.SequenceEqual(expected250), "stroke 3 back at 250 Hz matches fresh 250 Hz exactly");
    }

    private static void Mr1RoundTripIsolation()
    {
        using var h = new H(c: true, cadence: Cz1Cadence.Hz500);
        Equal(2, h.M.PeriodMs, "starts C-Z1 500 Hz");

        // Switch to M-R1
        h.M.RequestProfile(MotionProfile.Normal);
        Equal(MotionProfile.Normal, h.M.ActiveMotionProfile, "switched to M-R1");
        Equal(1, h.M.PeriodMs, "M-R1 keeps 1 ms period");
        Equal(8, h.M.ReconstructionDelayMs, "M-R1 keeps M8");
        Equal("1000 Hz", h.M.NativeOutputCadence, "M-R1 keeps 1000 Hz");

        // Run a busy M-R1 stroke while toggling C-Z1 cadence 250 -> 500; compare against untouched M-R1.
        using var refMr1 = new H(c: false, cadence: Cz1Cadence.Hz250);
        for (int t = 0; t <= 250; t++)
        {
            if (t <= 80 && t % 4 == 0)
            {
                float x = t < 40 ? t * 10 : (80 - t) * 10;
                var ev = t == 0 ? TouchEventType.Down : t == 80 ? TouchEventType.Up : TouchEventType.Move;
                h.Touch(ev, t, x);
                refMr1.Touch(ev, t, x);
            }
            if (t == 12) h.M.RequestCz1Cadence(Cz1Cadence.Hz250);
            if (t == 36) h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
            h.Tick(t);
            refMr1.Tick(t);
            Equal(refMr1.M.Position, h.M.Position, "M-R1 position unaffected by C cadence clicks");
            Equal(refMr1.M.Schedule, h.M.Schedule, "M-R1 schedule unaffected by C cadence clicks");
            Check(h.Output.SequenceEqual(refMr1.Output), "M-R1 output unaffected by C cadence clicks");
        }

        // Return to C-Z1 -> resumes 500 Hz!
        h.M.RequestProfile(MotionProfile.Cinematic);
        Equal(MotionProfile.Cinematic, h.M.ActiveMotionProfile, "returned to C-Z1");
        Equal((Cz1Cadence.Hz500, Cz1Cadence.Hz500, false), h.M.CaptureCz1CadenceState(), "C-Z1 remembers 500 Hz across M-R1 round-trip");
        Equal(2, h.M.PeriodMs, "C-Z1 2 ms restored");
        Equal(12, h.M.ReconstructionDelayMs, "C12 restored");
    }

    private static async Task ProcessLocalPersistence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "rightpad-c-cadence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string settingsPath = Path.Combine(dir, "settings.json");
            var initial = RuntimeSettings.Default with { TouchMode = TouchMode.SmoothBrake, SensitivityX = 10, SensitivityY = 10 };
            var file = new SettingsFileStore(settingsPath);
            Check(await file.SaveNowAsync(initial), "initial save");
            string beforeJson = File.ReadAllText(settingsPath);

            var store = new RuntimeSettingsStore(SettingsFileStore.Load(settingsPath).Settings);
            var vm = new SettingsViewModel(store, file);
            Equal(Cz1Cadence.Hz250, store.RequestedCz1Cadence, "fresh process defaults to 250 Hz");
            Equal(Cz1Cadence.Hz250, vm.Cz1.ActiveCadence, "VM defaults to 250 Hz");

            // Click 500 Hz: takes effect in memory without dirtying Save or writing settings.json!
            vm.Cz1.SelectCadence(Cz1Cadence.Hz500);
            Equal(Cz1Cadence.Hz500, store.RequestedCz1Cadence, "500 Hz selected in process");
            Check(!vm.HasUnsavedChanges && !vm.CanSave, "cadence click does not require or dirty general Save");
            Check(!vm.Cz1.CanSave && !vm.Cz1.CanApply, "cadence click does not require C Save/Apply");
            Equal(beforeJson, File.ReadAllText(settingsPath), "cadence click never touches settings.json");

            // Even after saving an unrelated setting AND saving C parameters, cadence is NOT written to settings.json!
            vm.SensitivityX.Text = "11";
            Check(await vm.SaveAsync(), "unrelated sensitivity save");
            vm.Cz1.Amax.Text = "160000";
            Check(await vm.Cz1.SaveAsync(), "C parameter save");
            Equal(Cz1Cadence.Hz500, store.RequestedCz1Cadence, "saving settings preserves in-process 500 Hz");

            string savedJson = File.ReadAllText(settingsPath);
            Check(!savedJson.Contains("cadence", StringComparison.OrdinalIgnoreCase), "no cadence field in settings.json");
            using (var doc = JsonDocument.Parse(savedJson))
            {
                var cz1Props = doc.RootElement.GetProperty("cz1").EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();
                var expectedCz1Props = new[] { "dampingRatio", "glideDeceleration", "maxAcceleration", "maxVelocity", "positionThreshold", "tauMs", "velocityThreshold" };
                Check(cz1Props.SequenceEqual(expectedCz1Props), "cz1 JSON contains only the original seven fields");
                Check(!doc.RootElement.EnumerateObject().Any(p => p.Name.Contains("cadence", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("hz", StringComparison.OrdinalIgnoreCase)), "no root cadence/hz field written");
            }

            // Simulate Receiver restart (new process store loaded from settings.json) -> defaults back to 250 Hz!
            var restartedStore = new RuntimeSettingsStore(SettingsFileStore.Load(settingsPath).Settings);
            Equal(Cz1Cadence.Hz250, restartedStore.RequestedCz1Cadence, "restarted Receiver defaults to 250 Hz");
            Equal(160000d, restartedStore.Current.Cz1.MaxAcceleration, "persisted C parameters still loaded");
            await file.FlushAsync();
        }
        finally { Directory.Delete(dir, true); }
    }

    private sealed class StartupMemory : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name, string command) => throw new InvalidOperationException("no startup mutation");
        public void Delete(string name) => throw new InvalidOperationException("no startup mutation");
    }

    private static async Task RuntimeSameProcessSwitch()
    {
        string dir = Path.Combine(Path.GetTempPath(), "rightpad-c-runtime-cadence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var settingsPath = Path.Combine(dir, "settings.json");
            var store = new RuntimeSettingsStore(RuntimeSettings.Default with { TouchMode = TouchMode.C_Z1, SensitivityX = 10, SensitivityY = 10 });
            var file = new SettingsFileStore(settingsPath);
            var fake = new VirtualHidTests.FakeNative();
            int creates = 0;
            var runtime = new ReceiverRuntime(store, TextWriter.Null, MouseBackend.VirtualHid,
                new(IPAddress.Loopback, 0), () => { creates++; return new LibVirtualHidMouseOutput(fake); },
                motionMode: MotionMode.M_R1, useProductMotionSettings: true);
            var gui = new MainViewModel(runtime, new(store, file), new(new(new StartupMemory(), @"C:\rightpad\fake.exe")));
            using var sender = new UdpClient();
            try
            {
                await runtime.StartAsync();
                var endpoint = runtime.LocalEndpoint!;
                long runId = runtime.CaptureSnapshot().RunId;
                await sender.SendAsync(PresenceTests.Heartbeat(1), endpoint);
                await RuntimeTests.Until(() => runtime.CaptureSnapshot().Presence?.Connected == true);

                gui.Refresh();
                Equal("250 Hz", runtime.CaptureSnapshot().NativeOutputCadence, "initial C-Z1 250 Hz");
                Equal(Cz1Cadence.Hz250, runtime.CaptureCz1CadenceState()!.Value.Active, "active 250 Hz");

                // Idle switch to 500 Hz in same Runtime!
                gui.SelectCz1Cadence(Cz1Cadence.Hz500);
                var snap500 = runtime.CaptureSnapshot();
                Equal(runId, snap500.RunId, "same Runtime run");
                Equal(endpoint, runtime.LocalEndpoint, "same UDP listener");
                Equal(1, creates, "same Virtual HID device");
                Check(snap500.Presence?.Connected == true, "phone stays Connected");
                Equal("500 Hz", snap500.NativeOutputCadence, "live NativeOutputCadence 500 Hz");
                Equal(Cz1Cadence.Hz500, snap500.ActiveCz1Cadence, "snapshot active 500 Hz");
                Check(snap500.MotionModeName.Contains("2 ms / 500 Hz"), "FlightRecorder/snapshot mode reports 2 ms / 500 Hz");

                // Start a live contact at 500 Hz, request switch back to 250 Hz while busy!
                await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Down, 1, 0, new TouchSample(0, 0, 0)), endpoint);
                await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Move, 1, 1, new TouchSample(4_000_000, 10000, 0)), endpoint);
                await RuntimeTests.Until(() => runtime.CaptureSnapshot().MotionOutputEvents >= 5);

                gui.SelectCz1Cadence(Cz1Cadence.Hz250);
                gui.Refresh();
                Equal(Cz1Cadence.Hz500, runtime.CaptureCz1CadenceState()!.Value.Active, "busy contact keeps 500 Hz");
                Check(runtime.CaptureCz1CadenceState()!.Value.Pending, "pending switch to 250 Hz");
                Check(gui.Settings.Cz1.ActiveCadenceText.Contains("500 Hz"), "UI active still shows old 500 Hz");
                Check(gui.Settings.Cz1.PendingCadenceText.Contains("等待当前滑动结束") && gui.Settings.Cz1.PendingCadenceText.Contains("250 Hz"), "UI shows pending hint");
                Equal("500 Hz", gui.Stats.NativeOutputCadence, "Diagnostics keeps old 500 Hz while busy");

                // Release contact -> natural stop -> applies 250 Hz automatically!
                await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Up, 1, 2, new TouchSample(8_000_000, 10000, 0)), endpoint);
                await RuntimeTests.Until(() => runtime.CaptureCz1CadenceState()?.Active == Cz1Cadence.Hz250);
                gui.Refresh();
                Equal(Cz1Cadence.Hz250, runtime.CaptureCz1CadenceState()!.Value.Active, "switched to 250 Hz after idle");
                Check(!runtime.CaptureCz1CadenceState()!.Value.Pending, "pending cleared");
                Equal("", gui.Settings.Cz1.PendingCadenceText, "pending hint cleared");
                Equal("250 Hz", gui.Stats.NativeOutputCadence, "Diagnostics updated to 250 Hz");
                Equal(1, creates, "still same Virtual HID device");
                Equal(runId, runtime.CaptureSnapshot().RunId, "still same Runtime run");

                // Stop and Start inside the SAME process remembers last selected cadence (500 Hz).
                gui.SelectCz1Cadence(Cz1Cadence.Hz500);
                await runtime.StopAsync();
                await runtime.StartAsync();
                await RuntimeTests.Until(() => runtime.CaptureCz1CadenceState()?.Active == Cz1Cadence.Hz500);
                Equal("500 Hz", runtime.CaptureSnapshot().NativeOutputCadence, "same process remembers 500 Hz across runtime stop/start");
            }
            finally { await runtime.StopAsync(); await file.FlushAsync(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    private sealed class MemoryStorage : IFlightRecordStorage
    {
        public readonly List<string> Lines = [];
        public void WriteLine(string line) { lock (Lines) Lines.Add(line); }
        public void Dispose() { }
    }

    private static async Task DiagnosticsAndViewModels()
    {
        string dir = Path.Combine(Path.GetTempPath(), "rightpad-c-diag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            using (var trace = new MotionTrace(dir, MotionMode.M_R1, 128))
            {
                using var m = new ResampledMotion((_, _) => { }, trace: trace, clockFrequency: Freq, finiteCriticalMode: MotionMode.M_R1);
                m.RequestProfile(MotionProfile.Cinematic);
                m.RequestCz1Cadence(Cz1Cadence.Hz500);
                Equal(2, m.PeriodMs, "Active 500 Hz period is 2 ms");
                Equal("500 Hz", m.NativeOutputCadence, "Active 500 Hz NativeOutputCadence");
                Check(!m.ActiveAlgorithm.Algorithm.Contains("4 ms"), "ActiveAlgorithm has no hardcoded 4 ms in 500 Hz mode");
                trace.Freeze();
            }
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "metadata.json")));
            Equal(2, doc.RootElement.GetProperty("PeriodMs").GetInt32(), "MotionTrace PeriodMs=2 for 500 Hz");
            Equal(500, doc.RootElement.GetProperty("CadenceHz").GetInt32(), "MotionTrace CadenceHz=500");
            Equal("500 Hz", doc.RootElement.GetProperty("Cz1Cadence").GetString(), "MotionTrace Cz1Cadence=500 Hz");
            Check(doc.RootElement.GetProperty("ProfileSegments").GetArrayLength() >= 3, "cadence change creates separate MotionTrace segment");
            var active = doc.RootElement.GetProperty("ProfileSegments").EnumerateArray().Last();
            foreach (string field in new[] { "Algorithm", "Cz1", "Cz1Cadence", "Quantizer", "PeriodMs", "CadenceHz", "PlayoutDelayMs" })
                Check(JsonElement.DeepEquals(doc.RootElement.GetProperty(field), active.GetProperty(field)),
                    $"MotionTrace summary agrees with active segment for {field}");

            // Check MainViewModel, RuntimeStatsViewModel, and FlightRecorder all report 2 ms / 500 Hz accurately.
            var store = new RuntimeSettingsStore(RuntimeSettings.Default with { TouchMode = TouchMode.C_Z1 });
            var file = new SettingsFileStore(Path.Combine(dir, "settings.json"));
            var storage = new MemoryStorage();
            using var flight = new FlightRecorder(storage);
            var runtime = new ReceiverRuntime(store, TextWriter.Null, MouseBackend.VirtualHid,
                new(IPAddress.Loopback, 0), () => new LibVirtualHidMouseOutput(new VirtualHidTests.FakeNative()),
                flightRecorder: flight, motionMode: MotionMode.M_R1, useProductMotionSettings: true);
            var gui = new MainViewModel(runtime, new(store, file), new(new(new StartupMemory(), @"C:\rightpad\fake.exe")));
            try
            {
                await runtime.StartAsync();
                gui.SelectCz1Cadence(Cz1Cadence.Hz500);
                gui.Refresh();
                Check(gui.ActiveMotionText.Contains("2 ms / 500 Hz") && !gui.ActiveMotionText.Contains("4 ms"), "MainViewModel ActiveMotionText 500 Hz");
                Check(gui.MotionModeName.Contains("2 ms / 500 Hz") && !gui.MotionModeName.Contains("4 ms"), "MainViewModel MotionModeName 500 Hz");
                Check(gui.MotionExplanation.Contains("2 ms / 500 Hz") && gui.MotionExplanation.Contains("4 ms stationary-target snap"), "MainViewModel MotionExplanation 500 Hz");
                Equal("500 Hz", gui.Stats.NativeOutputCadence, "Diagnostics NativeOutputCadence 500 Hz");
                Check(gui.Stats.ActiveCz1Cadence.Contains("500 Hz (2 ms)"), "Diagnostics ActiveCz1Cadence 500 Hz (2 ms)");
                Check(gui.Stats.ActiveMotionKernel.Contains("2 ms / 500 Hz") && !gui.Stats.ActiveMotionKernel.Contains("4 ms"), "Diagnostics ActiveMotionKernel 500 Hz");

                flight.Snapshot(runtime.CaptureSnapshot());
                await RuntimeTests.Until(() => { lock (storage.Lines) return storage.Lines.Any(l => l.Contains("\"type\":\"snapshot\"")); });
                string snapshotLine;
                lock (storage.Lines) snapshotLine = storage.Lines.Last(l => l.Contains("\"type\":\"snapshot\""));
                using var flightDoc = JsonDocument.Parse(snapshotLine);
                string motionMode = flightDoc.RootElement.GetProperty("motionMode").GetString()!;
                Check(motionMode.Contains("2 ms / 500 Hz") && !motionMode.Contains("4 ms"), "FlightRecorder snapshot motionMode 2 ms / 500 Hz");
            }
            finally { await runtime.StopAsync(); await file.FlushAsync(); }
        }
        finally { Directory.Delete(dir, true); }
    }

    private static void H1SingleAndCrossSwitch()
    {
        string exportRoot = Path.Combine(Path.GetTempPath(), "rightpad-h1-cadence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(exportRoot);
        try
        {
            // 1. Single-cadence 500 Hz H1: recognizes 500 Hz (2 ms), never hardcoded 4 ms.
            var trace500 = new HitchTraceRecorder(4096);
            using (var h = new H(c: true, cadence: Cz1Cadence.Hz500, hitch: trace500, runtimeRun: 7))
            {
                h.Touch(TouchEventType.Down, 0, 0);
                h.Touch(TouchEventType.Move, 4, 200);
                for (int t = 12; t <= 40; t += 2) h.Tick(t);
                h.Touch(TouchEventType.Up, 41, 200);
                h.StepDeadlines(500);
            }
            var snap500 = trace500.Snapshot();
            var segs500 = HitchTraceExport.MotionSegments(snap500);
            // Note: constructor records initial M-R1 before RequestProfile(Cinematic) activates Cz1_500Hz.
            Check(segs500.Any(s => s.Motion == HitchMotionKind.Cz1_500Hz && s.PeriodMs == 2 && s.CadenceHz == 500 && s.TickCount > 0),
                "H1 identifies active C-Z1 500 Hz (2 ms) ticks");
            var res500 = HitchTraceExport.Save(snap500, exportRoot);
            Check(res500.Error is null, "H1 500 Hz export succeeds");
            string summary500 = File.ReadAllText(Path.Combine(res500.Directory!, "summary.txt"));
            Check(summary500.Contains("C-Z1 500 Hz (2 ms)"), "H1 summary identifies C-Z1 500 Hz (2 ms)");
            string[] csv500 = File.ReadAllLines(Path.Combine(res500.Directory!, "trace.csv"));
            Check(csv500[0].EndsWith(",motionState,periodMs,cadenceHz"), "H1 trace.csv header includes motionState,periodMs,cadenceHz");
            Check(csv500.Skip(1).Any(l => l.Contains(",Tick,") && l.EndsWith(",Cz1_500Hz,2,500")), "H1 Tick rows carry Cz1_500Hz,2,500");
            Check(csv500.Skip(1).Any(l => l.Contains(",Output,") && l.EndsWith(",Cz1_500Hz,2,500")), "H1 Output rows carry Cz1_500Hz,2,500");

            // 2. Single H1 crossing 250 Hz -> 500 Hz -> 250 Hz switch: distinguishes every span!
            var traceMixed = new HitchTraceRecorder(8192);
            using (var h = new H(c: true, cadence: Cz1Cadence.Hz250, hitch: traceMixed, runtimeRun: 8))
            {
                // Span A: 250 Hz
                h.Touch(TouchEventType.Down, 0, 0, session: 1);
                h.Touch(TouchEventType.Move, 4, 200, session: 1);
                for (int t = 12; t <= 40; t += 4) h.Tick(t);
                h.Touch(TouchEventType.Up, 41, 200, session: 1);
                h.StepDeadlines(400);

                // Switch to 500 Hz -> Span B
                h.M.RequestCz1Cadence(Cz1Cadence.Hz500);
                h.Touch(TouchEventType.Down, 500, 0, session: 2);
                h.Touch(TouchEventType.Move, 504, 200, session: 2);
                for (int t = 512; t <= 540; t += 2) h.Tick(t);
                h.Touch(TouchEventType.Up, 541, 200, session: 2);
                h.StepDeadlines(900);

                // Switch back to 250 Hz -> Span C
                h.M.RequestCz1Cadence(Cz1Cadence.Hz250);
                h.Touch(TouchEventType.Down, 1000, 0, session: 3);
                h.Touch(TouchEventType.Move, 1004, 200, session: 3);
                for (int t = 1012; t <= 1040; t += 4) h.Tick(t);
                h.Touch(TouchEventType.Up, 1041, 200, session: 3);
                h.StepDeadlines(1500);
            }
            var snapMixed = traceMixed.Snapshot();
            var segsMixed = HitchTraceExport.MotionSegments(snapMixed).Where(s => s.TickCount > 0).ToArray();
            Equal(3, segsMixed.Length, "three distinct active tick segments across 250 -> 500 -> 250");
            Equal(HitchMotionKind.Cz1_250Hz, segsMixed[0].Motion, "segment 0 is 250 Hz");
            Equal(HitchMotionKind.Cz1_500Hz, segsMixed[1].Motion, "segment 1 is 500 Hz");
            Equal(HitchMotionKind.Cz1_250Hz, segsMixed[2].Motion, "segment 2 is 250 Hz");
            Check(segsMixed[0].LastOrdinal < segsMixed[1].FirstOrdinal && segsMixed[1].LastOrdinal < segsMixed[2].FirstOrdinal,
                "segment ordinal ranges are strictly ordered and non-overlapping");
            var resMixed = HitchTraceExport.Save(snapMixed, exportRoot);
            Check(resMixed.Error is null, "mixed H1 export succeeds");
            string summaryMixed = File.ReadAllText(Path.Combine(resMixed.Directory!, "summary.txt"));
            Check(summaryMixed.Contains("Mixed motion cadences in snapshot:"), "summary flags mixed cadences");
            Check(summaryMixed.Contains("C-Z1 250 Hz (4 ms)") && summaryMixed.Contains("C-Z1 500 Hz (2 ms)"),
                "summary distinguishes both 250 Hz (4 ms) and 500 Hz (2 ms) spans");

            // 3. Idle H1 after long silence (old MotionConfig aged out of 60s retention) still reports CurrentMotion!
            long fakeNow = 0;
            var traceIdle = new HitchTraceRecorder(16, () => fakeNow, 1000);
            traceIdle.RecordMotionConfig(9, HitchMotionKind.Cz1_500Hz, 2, 500);
            fakeNow = 120_000; // 120s later: old record outside 60s retention
            var snapIdle = traceIdle.Snapshot();
            Equal(0, snapIdle.Count, "old record aged out");
            string summaryIdle = HitchTraceExport.Summary(snapIdle, HitchTraceExport.Intervals(snapIdle));
            Check(summaryIdle.Contains("C-Z1 500 Hz (2 ms)"), "idle snapshot still reports active 500 Hz cadence");
        }
        finally { Directory.Delete(exportRoot, true); }
    }

    private static void Markup()
    {
        string source = Path.Combine(TestPaths.SourceRoot, "windows", "Rightpad.Receiver");
        var motion = XDocument.Load(Path.Combine(source, "Views", "MotionView.xaml"));
        string motionText = motion.ToString();
        foreach (string binding in new[] { "CanEdit", "Selected250", "Selected500", "PendingTouchModeText", "ActiveTouchModeText" })
            Check(motionText.Contains("{Binding " + binding + "}"), "M cadence bound: " + binding);
        foreach (var rate in new[]{"250","500"})
            Check(motion.Descendants().Any(e => (string?)e.Attribute("Click") == "Select"+rate), "M manual rate "+rate);
        Check(!motionText.Contains("Restart") && !motionText.Contains("Cz1"), "no obsolete switches");
        var diag = File.ReadAllText(Path.Combine(source, "Views", "DiagnosticsView.xaml"));
        Check(diag.Contains("{Binding Stats.NativeOutputCadence}") && !diag.Contains("C-Z1"), "diagnostic rate");
    }

    // Runs all historical *.input.csv cases through one single ResampledMotion instance
    // switching between 250 Hz and 500 Hz, and asserts byte-for-byte identical output CSV
    // against both historical reference directories (original 250 Hz and round-2 500 Hz).
    public static void CompareHistoricalReplay(string ref250Dir, string ref500Dir)
    {
        const long replayFreq = 1_000_000_000;
        const long replayOrigin = 10 * replayFreq;
        const long replayMs = replayFreq / 1000;
        var manifest250 = JsonDocument.Parse(File.ReadAllText(Path.Combine(ref250Dir, "manifest.json")));
        var caseNames = manifest250.RootElement.GetProperty("cases").EnumerateArray()
            .Select(c => c.GetProperty("Name").GetString()!).ToArray();

        long now = replayOrigin, x = 0, y = 0;
        using var motion = new ResampledMotion((dx, dy) => { x += dx; y += dy; }, 10, 10,
            () => now, replayFreq, finiteCriticalMode: MotionMode.M_R1,
            configuration: new(MotionMode.M_R1, 24, 120), liveSensitivity: new(10, 10));
        motion.RequestProfile(MotionProfile.Cinematic);
        motion.RequestCz1(TrialParams);

        uint sessionId = 1;
        int verified250 = 0, verified500 = 0;
        foreach (string name in caseNames)
        {
            string inputPath = Path.Combine(ref250Dir, name + ".input.csv");
            var points = File.ReadLines(inputPath).Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l =>
            {
                var cols = l.Split(',');
                long timeNs = (long)Math.Round(double.Parse(cols[0], System.Globalization.CultureInfo.InvariantCulture) * replayMs);
                float px = float.Parse(cols[1], System.Globalization.CultureInfo.InvariantCulture);
                float py = float.Parse(cols[2], System.Globalization.CultureInfo.InvariantCulture);
                var action = Enum.Parse<TouchEventType>(cols[3]);
                return (Time: timeNs, X: px, Y: py, Action: action);
            }).ToArray();

            foreach (var (cadence, refDir) in new[] { (Cz1Cadence.Hz250, ref250Dir), (Cz1Cadence.Hz500, ref500Dir) })
            {
                motion.RequestCz1Cadence(cadence);
                // Reset between independent replay cases (each historical run started from a fresh engine).
                motion.Reset();
                Equal(cadence, motion.CaptureCz1CadenceState().Active, $"{name} active cadence");
                int periodMs = Cz1Cadences.PeriodMs(cadence);
                Equal(periodMs, motion.PeriodMs, $"{name} active period");

                x = 0; y = 0;
                long oldX = 0, oldY = 0;
                int next = 0;
                uint seq = 0;
                var lines = new List<string> { "t_ms,x,y,dx,dy,position_x,position_y,vx,vy,gliding" };
                while (next < points.Length || motion.Schedule.Deadline is not null)
                {
                    long arrival = next < points.Length ? replayOrigin + points[next].Time : long.MaxValue;
                    var schedule = motion.Schedule;
                    long deadline = schedule.Deadline ?? long.MaxValue;
                    if (arrival <= deadline)
                    {
                        var pt = points[next++];
                        now = arrival;
                        motion.Process(new(new(2, pt.Action, 1, sessionId, seq++, 1),
                            [new((ulong)pt.Time, pt.X, pt.Y)]));
                    }
                    else
                    {
                        now = deadline;
                        motion.Tick(now, schedule.Generation);
                        var d = motion.CinematicDynamics;
                        lines.Add(FormattableString.Invariant(
                            $"{(now - replayOrigin) / (double)replayMs:R},{x},{y},{x - oldX},{y - oldY},{d.Position.X:R},{d.Position.Y:R},{d.Velocity.X:R},{d.Velocity.Y:R},{(d.Gliding ? 1 : 0)}"));
                        oldX = x; oldY = y;
                    }
                }
                sessionId++;
                var expected = File.ReadAllLines(Path.Combine(refDir, name + ".output.csv"));
                Equal(expected.Length, lines.Count, $"{name} ({cadence}) row count matches historical reference");
                for (int i = 0; i < expected.Length; i++)
                {
                    if (expected[i] != lines[i])
                        throw new InvalidOperationException($"{name} ({cadence}) mismatch at line {i + 1}: expected={expected[i]} actual={lines[i]}");
                }
                if (cadence == Cz1Cadence.Hz250) verified250++; else verified500++;
            }
        }
        Console.WriteLine($"PASS historical 16-case exact parity: 250Hz={verified250}/{caseNames.Length} EXACT, 500Hz_r2={verified500}/{caseNames.Length} EXACT (single switching ResampledMotion)");
    }
}
