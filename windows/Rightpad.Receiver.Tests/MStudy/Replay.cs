using System.Reflection;

namespace Rightpad.Receiver.Tests.MStudy;

internal enum Contact { Down, Move, Up, Cancel }
internal readonly record struct Input(long ArrivalUs, long StampUs, Contact Kind, float X, float Y,
    ulong Run = 1, double? Gain = null);
internal readonly record struct Output(long AtUs, int X, int Y);
internal sealed record Trace(Output[] Events, long[] CompletedUs, long Late, long Missed, long Duplicates);

// Simulated 1 ms opportunities. The production scheduler still decides whether a tick
// is due (1 ms M, 4 ms C). At equal times, admit packets first. No system clock or HID.
internal static class Replay
{
    internal static readonly Cz1Parameters Reference = new(160000, 15000, 20, 1, 120000, .5, 2);
    private const long Origin = 1_000_000;
    // Only read after Process(DOWN) on this single simulated clock. Reading the
    // receiver's actual fence avoids reimplementing its timestamp fallback rules.
    private static readonly FieldInfo MappedTime = typeof(ResampledMotion)
        .GetField("lastPointTime", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingFieldException(nameof(ResampledMotion), "lastPointTime");

    internal static Trace Play(IReadOnlyList<Input> inputs, double gain, bool cinematic = false,
        Kernel? filter = null, IReadOnlySet<long>? missedUs = null, Action<ZhqTrackpadDynamics>? afterCStep = null)
    {
        if (inputs.Count == 0 || gain is <= 0 or > 30 || !double.IsFinite(gain) || (cinematic && filter != null))
            throw new ArgumentException("Invalid study input");
        long last = 0;
        foreach (var e in inputs)
        {
            if (e.ArrivalUs < last || e.ArrivalUs > 600_000_000 || e.StampUs < 0 || e.StampUs > long.MaxValue / 1000 ||
                !float.IsFinite(e.X) || !float.IsFinite(e.Y) || e.Run == 0 ||
                (e.Gain is double g && (g is <= 0 or > 30 || !double.IsFinite(g))))
                throw new ArgumentException("Invalid study event");
            last = e.ArrivalUs;
        }
        List<Output> output = [];
        List<long> completed = [];
        long now = Origin;
        void Submit(int x, int y) => output.Add(new(now - Origin, x, y));
        var sensitivity = new LiveSensitivity(gain, gain);
        var stage = filter == null ? null : new FilterStage(filter);
        using var motion = new ResampledMotion((x,y) => { if (stage == null) Submit(x, y); },
            gain, gain, () => now, Origin, finiteCriticalMode: MotionMode.M_R1, liveSensitivity: sensitivity);
        if (cinematic)
        {
            motion.RequestCz1(Reference);
            motion.RequestCz1Cadence(Cz1Cadence.Hz250);
            motion.RequestProfile(MotionProfile.Cinematic);
        }
        if (motion.PeriodMs != (cinematic ? 4 : 1) || motion.ReconstructionDelayMs != (cinematic ? 12 : 8))
            throw new InvalidOperationException("Unexpected receiver configuration");

        int next = 0;
        uint session = 0, sequence = 0;
        ulong run = 0;
        bool touching = false, busy = false;
        Point2 raw = default, earned = default;
        // A fresh production M chain can start while a study filter still drains.
        Point2 offset = default;
        bool Idle() => motion.ActiveSessionId == null && motion.Schedule.Deadline == null;

        for (long t = inputs[0].ArrivalUs; t <= last + 5_000_000; t += 1000)
        {
            while (next < inputs.Count && inputs[next].ArrivalUs <= t)
            {
                var e = inputs[next++];
                now = Origin + e.ArrivalUs;
                if (e.Kind == Contact.Cancel || run != e.Run || (touching && e.Kind == Contact.Down))
                {
                    motion.Reset();
                    stage?.Clear();
                    touching = busy = false;
                    run = e.Run;
                    earned = offset = default;
                    if (e.Kind == Contact.Cancel) continue;
                }
                if (e.Gain.HasValue) sensitivity.Publish(e.Gain.Value, e.Gain.Value);
                var position = new Point2(e.X, e.Y);
                if (e.Kind == Contact.Down)
                {
                    if (!busy) earned = offset = default;
                    if (Idle()) { offset += earned; earned = default; }
                    touching = busy = true;
                    session++;
                }
                else
                {
                    if (!touching) throw new InvalidDataException("Missing DOWN");
                    earned += (position - raw) * sensitivity.Current.X;
                    if (e.Kind == Contact.Up) touching = false;
                }
                raw = position;
                var kind = e.Kind switch
                {
                    Contact.Down => TouchEventType.Down,
                    Contact.Move => TouchEventType.Move,
                    Contact.Up => TouchEventType.Up,
                    _ => throw new InvalidDataException()
                };
                motion.Process(new(new(2, kind, 1, session, sequence++, run),
                    [new(checked((ulong)e.StampUs * 1000), e.X, e.Y)]));
                if (e.Kind == Contact.Down && stage != null)
                    stage.Begin((long)MappedTime.GetValue(motion)! - Origin, offset + earned);
            }

            now = Origin + t;
            bool skip = missedUs?.Contains(t) == true;
            var (generation, due) = motion.Schedule;
            if (!skip && due <= now)
            {
                motion.Tick(now, generation);
                if (cinematic && !Idle()) afterCStep?.Invoke(motion.CinematicDynamics);
            }
            if (busy)
            {
                bool released = !touching && Idle();
                // M clears Position on its exact completion tick. Restore the endpoint
                // from the independently accumulated, already scaled input only then.
                var p = motion.Position;
                var played = offset + (released ? earned : new Point2(p.X, p.Y));
                bool drained = stage?.Step(t, played, released, !skip, Submit) ?? released;
                if (drained && !skip)
                {
                    completed.Add(t);
                    stage?.Clear();
                    busy = false;
                }
            }
            if (next == inputs.Count && !busy)
            {
                if (motion.BufferOverflows != 0) throw new InvalidDataException("Lost path");
                return new(output.ToArray(), completed.ToArray(), motion.LateSamples,
                    motion.MissedTicks, motion.DuplicateTimestamps);
            }
        }
        throw new InvalidDataException("Unterminated input or excessive tail");
    }
}

// Split at the next DOWN's mapped M8 origin. Each contact has an independent
// directional history. Overlapping tails share one Q0-C ledger and output tick.
internal sealed class FilterStage(Kernel kernel)
{
    private sealed class Stroke(long start, Point2 origin, int width)
    {
        public readonly long Start = start;
        public readonly Point2 Origin = origin;
        public readonly Point2[] History = new Point2[width + 1];
        public int Remaining = width;
        public Point2 Sample(Point2 absolute, bool ended, bool observed, Kernel shape)
        {
            Array.Copy(History, 1, History, 0, History.Length - 1);
            // A skipped wake cannot reveal even an already queued contact boundary.
            if (observed) History[^1] = absolute - Origin;
            if (ended && (observed || Remaining < shape.SpanMs)) Remaining--;
            return shape.Evaluate(History);
        }
    }

    private readonly List<Stroke> strokes = [];
    private readonly CanonicalPositionQuantizer ledger = new();

    public void Begin(long start, Point2 origin) => strokes.Add(new(start, origin, kernel.SpanMs));

    public bool Step(long time, Point2 played, bool released, bool emit, Action<int,int> submit)
    {
        var sum = strokes[0].Origin;
        for (int i = 0; i < strokes.Count; i++)
        {
            var s = strokes[i];
            if (time < s.Start) break;
            bool superseded = i + 1 < strokes.Count && time >= strokes[i+1].Start;
            Point2 end = superseded ? strokes[i+1].Origin : played;
            sum += s.Sample(end, superseded || released, emit, kernel);
        }
        while (strokes.Count > 1 && strokes[0].Remaining < 0) strokes.RemoveAt(0);
        bool done = released && strokes[^1].Remaining < 0;
        // Avoid rounding across an integer at the final recombination of rapid strokes.
        if (done) sum = played;
        if (emit)
        {
            try { ledger.Submit(sum.X, sum.Y, submit); }
            catch { Clear(); throw; }
        }
        return done;
    }

    public void Clear()
    {
        strokes.Clear();
        ledger.Reset();
    }
}
