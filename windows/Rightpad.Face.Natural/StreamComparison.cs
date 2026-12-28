using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Continuously evaluate the same RFJ1 samples. Only the reporter reads cue names.
// No image or frame history. The old cue-scoped comparator runs separately.
internal sealed class StreamComparison
{
    private readonly List<(long Us, string Name)> marks = [];
    private readonly List<OnsetStudy> trials = [];
    private readonly List<string> names = [];
    private readonly List<Attempt> history = [];
    private readonly int[] left = new int[7], right = new int[7];
    private DirectionStudy? geometry;
    private RightStudy? standard;
    private Attempt? current;
    private long origin, previousUs = -1, previousSeq;
    private int resting, total, breaks, invalid, missing;
    private bool evaluating, done;
    internal readonly ChangeReference Reference = new();
    internal NaturalCenter? Center { get; private set; }
    internal int Rows { get; private set; }
    internal int Overflow => total - history.Count;
    internal bool LegacyReady => standard != null;
    internal IReadOnlyList<Attempt> Attempts => history;

    internal sealed class Trace
    {
        internal long Lead = -1, Vote = -1;
        internal Side Early, Side;
        internal int Votes;
        internal string Reason = "pending";
        internal void Record(long us, Side side)
        {
            if (side == Side.None) return;
            if (++Votes == 1) { Side = side; Vote = us; }
            Reason = "reported";
        }
    }

    internal sealed class Attempt(long start, bool armed)
    {
        internal readonly long Start = start;
        internal readonly bool Armed = armed;
        internal long First60 = -1, Loss = -1, Left60 = -1, Right60 = -1, Both75 = -1, Back = -1;
        internal string End = "cut";
        internal readonly Trace[] Traces = Enumerable.Range(0, 7).Select(_ => new Trace()).ToArray();
    }

    private long Us(long time) => Stopwatch.GetElapsedTime(origin, time).Ticks / 10;

    internal void Announce(int step, long at, string? label, BlinkReference? legacy)
    {
        if (step == 0) origin = at;
        marks.Add((Us(at), label ?? $"rest{step}"));
        if (step == 1) geometry = legacy!.Geometry;
        if (step != 2) return;
        Center = Reference.Freeze();
        evaluating = true;
        if (legacy!.Ready) standard = new(legacy.Geometry, legacy.Early, RightPlan.Standard70);
        names.Add("Standard70");
        foreach (int wait in new[] { 50, 80, 100 })
        {
            trials.Add(new(CheckSource.Geometry, wait));
            names.Add($"Geometry{wait}");
            if (Center == null) continue;
            trials.Add(new(CheckSource.RelativeJoint, wait, Center));
            names.Add($"Joint{wait}");
        }
    }

    internal int Votes(string name, Side side)
    {
        int i = names.IndexOf(name);
        if (i < 0 || (i == 0 && standard == null)) return -1;
        return (side == Side.Left ? left : right)[i];
    }

    internal void Add(Reading r, long received, JointReading? detail, long sequence)
    {
        if (done || geometry == null) return;
        long us = Us(r.At);
        // Do not classify a late prep/reference reply as an evaluation observation.
        if (us < marks[evaluating ? 2 : 1].Us) return;
        if (us <= previousUs || sequence <= previousSeq) throw new InvalidDataException("comparison order");
        long age = (long)Math.Ceiling(Stopwatch.GetElapsedTime(r.At, received).TotalMicroseconds);
        bool gap = previousUs >= 0 && (us - previousUs > 50_000 || sequence != previousSeq + 1);
        previousUs = us;
        previousSeq = sequence;
        bool bad = age is < 0 or > 100_000 || !EyeStudy.Pair(r) || detail == null;
        var j = detail.GetValueOrDefault();
        long ms = (us + 500) / 1000;
        var frame = bad ? new Frame(ms, default, default) : new Frame(ms, j.Left, j.Right);
        Pair pair = geometry.Read(frame, true);
        var sample = new OnsetFrame(sequence, us, age, pair,
            bad ? null : new(r.Values[0], r.Values[1]), Squint: bad ? null : new(j.SquintL, j.SquintR));
        if (!evaluating)
        {
            Reference.Observe(sample, gap || bad);
            return;
        }
        Rows++;
        if (gap) breaks++;
        if (bad) invalid++;
        else if (!pair.Valid) missing++;
        if (gap || bad)
        {
            if (current != null) current.End = gap ? "gap" : "invalid";
            current = null;
            resting = 0;
        }
        else
        {
            if (pair.Relaxed && pair.L.Status == Status.Full && pair.R.Status == Status.Full)
            {
                if (++resting >= 2 && current != null)
                {
                    current.Back = us;
                    current.End = "rest";
                    current = null;
                }
            }
            else
            {
                if (pair.Valid && pair.Peak >= 35 && current == null)
                {
                    current = new(us, resting >= 2);
                    total++;
                    if (history.Count < 64) history.Add(current);
                }
                if (resting < 2 || !pair.Valid || pair.Peak >= 35) resting = 0;
            }
            if (current is {} a)
            {
                if (!pair.Valid && a.Loss < 0) a.Loss = us;
                if (pair.Valid)
                {
                    if (a.First60 < 0 && pair.Peak >= 60) a.First60 = us;
                    if (a.Left60 < 0 && pair.L.Closure >= 60) a.Left60 = us;
                    if (a.Right60 < 0 && pair.R.Closure >= 60) a.Right60 = us;
                    if (a.Both75 < 0 && Math.Min(pair.L.Closure, pair.R.Closure) >= 75) a.Both75 = us;
                }
            }
        }

        if (standard != null)
        {
            var s = bad || gap ? new Signals(new(ms, default, default), -1, -1, -1, -1)
                : new Signals(frame, r.Values[0], r.Values[1], j.SquintL, j.SquintR);
            var side = standard.Step(s);
            Record(0, us, side);
            if (current is {} a && a.Traces[0].Votes == 0 && !pair.Relaxed)
                a.Traces[0].Reason = standard.StandardGate.ToString();
        }
        for (int i = 0; i < trials.Count; i++)
        {
            var d = trials[i].Step(sample);
            Record(i + 1, us, d.Candidate);
            if (current == null) continue;
            var trace = current.Traces[i + 1];
            if (d.Lead != Side.None) { trace.Lead = us; trace.Early = d.Lead; }
            if (trace.Votes == 0 && d.Gate is not (OnsetGate.Waiting or OnsetGate.Ready) &&
                (d.Gate != OnsetGate.Locked || trace.Reason == "pending"))
                trace.Reason = d.Gate.ToString();
        }
    }

    private void Record(int i, long us, Side side)
    {
        if (side == Side.None) return;
        if (current == null) throw new InvalidDataException("unattributed vote");
        if (side == Side.Left) left[i]++; else right[i]++;
        current.Traces[i].Record(us, side);
    }

    internal void Finish(bool complete)
    {
        if (done) return;
        done = true;
        if (!complete)
        {
            history.Clear();
            total = 0;
            current = null;
            Array.Clear(left);
            Array.Clear(right);
            Console.WriteLine("STOP comparison discarded");
            return;
        }
        if (!evaluating || marks.Count != 12 || Rows == 0 || (standard != null && standard.Steps != Rows))
            throw new InvalidDataException("comparison incomplete");
        Console.WriteLine($"Q_REFERENCE n={Reference.Count} rejected={Reference.Reasons} standard={LegacyReady} joint={Center != null}");
        if (Center != null) Console.WriteLine($"Q_CENTER gap={Center.Gap:F2} blink={Center.Blink:F2} squint={Center.Squint:F2}");
        Console.WriteLine($"Q_STREAM rowsEach={Rows} gaps={breaks} invalid={invalid} geometryMissing={missing} attempts={total} overflow={Overflow}");
        for (int i = LegacyReady ? 0 : 1; i < names.Count; i++)
            Console.WriteLine($"Q_TOTAL {names[i]} L={left[i]} R={right[i]}");
        foreach (var a in history)
        {
            var m = marks.Last(x => x.Us <= a.Start);
            string Time(long us) => us < 0 ? "?" : ((us - m.Us) / 1000d).ToString("F1");
            Console.WriteLine($"Q_EVENT {m.Name} start={Time(a.Start)} armed={a.Armed} first60={Time(a.First60)} loss={Time(a.Loss)} L60={Time(a.Left60)} R60={Time(a.Right60)} both75={Time(a.Both75)} back={Time(a.Back)} end={a.End}");
            for (int i = LegacyReady ? 0 : 1; i < names.Count; i++)
            {
                var t = a.Traces[i];
                Console.WriteLine($"  Q_PLAN {names[i]} lead={t.Early}@{Time(t.Lead)} candidate={t.Side}@{Time(t.Vote)} count={t.Votes} reason={t.Reason}");
            }
        }
    }
}
