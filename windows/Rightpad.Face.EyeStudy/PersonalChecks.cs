using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.PersonalFixtures;
using static Rightpad.Face.EyeStudy.PersonalReport;
using static Rightpad.Face.EyeStudy.StudyMethod;

namespace Rightpad.Face.EyeStudy;

internal static class PersonalChecks
{
    private static readonly StudyMethod[] Examples = [Template, Linear, TemplateLocal, LinearLocal];

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidDataException($"Expected {typeof(T).Name}");
    }

    private static void Same(StudyTick a, StudyTick b, long offset = 0)
    {
        Require(a.Seq == b.Seq && a.Us + offset == b.Us && a.ArrivalUs + offset == b.ArrivalUs &&
            a.OnsetUs + offset == b.OnsetUs && a.Recovered == b.Recovered &&
            a.Features == b.Features && a.Readings.SequenceEqual(b.Readings), $"causality at seq {a.Seq}");
    }

    private static PersonalFrame[] Frames(params StudyPoint[] points) =>
        new StudySession(1, "fixture", [new("fixture", Side.None, points)]).Stream();

    private static void Location(PersonalReference reference)
    {
        var a = Local(1);
        var b = Local(-1);
        static bool Close(double x, double y) => Math.Abs(x - y) < 1e-8;
        for (int i = 0; i < a.Length; i++)
        {
            var x = a[i].Value;
            var y = b[i].Value;
            var p = reference.Geometry.Read(x.Frame, false);
            var q = reference.Geometry.Read(y.Frame, false);
            Require(p.Valid && q.Valid && x.Blink == y.Blink && x.Squint == y.Squint, "same channels");
            foreach (var (l, r) in new[] { (p.L, q.L), (p.R, q.R) })
                Require(Close(l.Closure, r.Closure) && Close(l.Low, r.Low) && Close(l.High, r.High), "aggregate twins");
        }
        for (int i = 0; i < 3; i++)
        {
            Require(Close(a.Average(p => p.Value.Frame.Left[i]), b.Average(p => p.Value.Frame.Left[i])) &&
                Close(a.Average(p => p.Value.Frame.Right[i]), b.Average(p => p.Value.Frame.Right[i])), "equal site means");
        }
        Require(a[0] == b[0] && a[^1] == b[^1] && a[1] != b[1], "path only");
        var xTicks = PersonalReport.Run(Frames([Open, Open, .. a]), reference);
        var yTicks = PersonalReport.Run(Frames([Open, Open, .. b]), reference);
        for (int i = 0; i < xTicks.Length; i++)
            Require(xTicks[i].Readings.Take(6).SequenceEqual(yTicks[i].Readings.Take(6)), "no aggregate shortcut");
        foreach (int sign in new[] { 1, -1 })
        {
            var points = Local(sign, 2);
            var mid = points[0];
            var prev = mid.Value.Frame;
            var next = points[1].Value.Frame;
            static Gaps Between(Gaps p, Gaps q) => new(p.Width, .75*p.A+.25*q.A, .75*p.B+.25*q.B, .75*p.C+.25*q.C);
            var f = new Frame(0, Between(prev.Left, next.Left), Between(prev.Right, next.Right));
            mid = mid with { DelayUs = 5_000, Value = mid.Value with { Frame = f } };
            var split = Frames([Open, Open, points[0], mid, points[1] with { DelayUs = 15_000 }, .. points[2..]]);
            var result = PersonalReport.Run(split, reference)[^1].Features;
            Require(result is { } z && Close(z.Inner, sign * .5) && Close(z.Outer, sign * .5),
                "uneven time, known slope and anatomical order");
        }
        Console.WriteLine("PASS local order, same aggregates, bounds, endpoints and site means, irregular sampling");
    }

    private static void Grouping(StudySession[] sessions)
    {
        var first = sessions[0];
        var last = sessions[^1];
        CheckSplit(sessions[..^1], [last]);
        Reject<InvalidDataException>(() => CheckSplit([first], [last with { Day = first.Day }]));
        Reject<InvalidDataException>(() => CheckSplit([first], [last with { Id = first.Id }]));
        var copy = first.Events[1] with { Name = "augmented", Intent = Side.Right };
        Reject<InvalidDataException>(() => CheckSplit([first], [last with { Events = [copy] }]));
        var renamed = first.Events[0] with { Name = "neighbour" };
        Reject<InvalidDataException>(() => CheckSplit([first], [last with { Events = [renamed] }]));

        var changed = first with
        {
            Day = 23, Id = "permuted", Events = first.Events.Select((e, i) => e with
            {
                Cue = first.Events[^(i+1)].Intent, Intent = Side.None, Name = $"hidden-{i}"
            }).ToArray()
        };
        var a = PersonalReport.Run(first.Stream(), new());
        var b = PersonalReport.Run(changed.Stream(9_000_777), new());
        Require(a.Length == b.Length && changed.Events.Where((e,i) => e.Cue != first.Events[i].Intent).Any(),
            "different prompts");
        for (int i = 0; i < a.Length; i++) Same(a[i], b[i], 9_000_777);
        var before = Evaluate(last).Select(x => x.Csv()).ToArray();
        Evaluate(sessions[^2]);
        Require(before.SequenceEqual(Evaluate(last).Select(x => x.Csv())), "other preparation cannot contaminate next session");
        Console.WriteLine($"PASS cue permutation, removed labels, shifted clocks on {a.Length} frames, date/session/family isolation");
    }

    private static void Discontinuity(PersonalReference reference)
    {
        var frames = Frames(Open, Open, Left, Left, Left, Left, Left);
        var sample = frames[3];
        foreach (var bad in new[]
        {
            sample with { Seq = sample.Seq - 1 }, sample with { Seq = 1 },
            sample with { Us = frames[2].Us }, sample with { Us = 1 },
            sample with { AgeUs = -1 }, sample with { Us = long.MaxValue },
            sample with { Us = frames[2].Us + 1, AgeUs = 0 }
        })
        {
            var trial = new PersonalComparison(reference);
            foreach (var f in frames[..3]) trial.Step(f);
            Reject<InvalidDataException>(() => trial.Step(bad));
            Reject<InvalidOperationException>(() => trial.Step(sample));
        }
        var stopped = new PersonalComparison(reference);
        foreach (var f in frames[..^1]) stopped.Step(f);
        stopped.Stop();
        Reject<InvalidOperationException>(() => stopped.Step(frames[^1]));
        var restarted = PersonalReport.Run(Frames([.. Hold(Left), Open, Open, .. Hold(Right)]), new());
        foreach (StudyMethod m in Enum.GetValues<StudyMethod>())
            Require(restarted.Where(t => t[m].Vote != Side.None).Select(t => t[m].Vote).SequenceEqual([Side.Right]),
                $"fresh rest and independent restart {m}");

        var edge = Frames(Open, Open, Left, Left with { DelayUs = 50_000 }, Left with { DelayUs = 30_000 });
        foreach (long age in new long[] { 0, 100_000, 100_001 })
        {
            var end = PersonalReport.Run(edge.Select(f => f with { AgeUs = age }).ToArray(), reference)[^1];
            Require(end[Linear].Vote == (age <= 100_000 ? Side.Left : Side.None) &&
                end.ArrivalUs - end.Us == age, "age and 50ms boundary");
        }
        var missing = Open with { Value = Open.Value with { SquintR = double.NaN } };
        var interrupted = PersonalReport.Run(Frames([Open, missing, Open, .. Hold(Left)]), reference);
        Require(interrupted.All(t => Examples.All(m => t[m].Vote == Side.None)), "incomplete release cannot arm");
        Console.WriteLine("PASS interruption, stop, restart, invalid clocks, 50000us interval and 100000us age limits");
    }

    private static void Prefix(PersonalReference reference)
    {
        // Reuse the independent 3J cadence, phase and noise matrix. Change only
        // the suffix. Compare all states, abstentions and scores, not just hits.
        var methods = Enum.GetValues<StudyMethod>();
        int pairs = 0, checkedTicks = 0, rows = 0;
        const int originMs = 100;
        const int secondRestMs = 90;
        int[] hits = new int[methods.Length], shared = new int[methods.Length], after = new int[methods.Length];
        Console.WriteLine($"PAIR,{PersonalResult.Header}");
        (PersonalFrame[], StudyTick[]) Generate(int step, int offset, int seed, int split)
        {
            var shape = RightMatrix.Typical with { Fault = RightMatrix.Fault.None, CatchUp = split };
            var raw = RightMatrix.Generate(shape, step, offset, seed);
            // Match OnsetMatrix's 70/90/100 ms prelude. Even the 32 ms
            // phase must start without an artificial capture interruption.
            var rest = new StudyPoint(RightChecks.Sample(0, 0, 0, 15, 15));
            var points = raw.Select((s, i) => new StudyPoint(s,
                1000 * (i == 0 ? originMs + s.Frame.Ms - secondRestMs : s.Frame.Ms - raw[i-1].Frame.Ms)));
            string family = $"step{step}-offset{offset}-seed{seed}";
            var e = new StudyEvent(split == 0 ? "right" : $"catch{split}",
                split == 0 ? Side.Right : Side.None,
                [rest with { DelayUs = (secondRestMs - 20) * 1000 }, rest, .. points], family);
            var session = new StudySession(0, family, [e]);
            var frames = session.Stream();
            var ticks = PersonalReport.Run(frames, reference);
            Require(ticks.All(t => t.Common), "complete prefix traces must not have incidental gaps");
            foreach (var m in methods)
            {
                var result = new PersonalResult(session, e, m, ticks);
                Require(result.Votes.Length <= 1, "one vote per 3J trace");
                if (result.Hit) hits[(int)m]++;
                Console.WriteLine($"PAIR,{result.Csv()}");
                rows++;
            }
            return (frames, ticks);
        }
        foreach (var (step, offset, seed) in RightMatrix.Samples())
        {
            var (a, x) = Generate(step, offset, seed, 0);
            foreach (int split in new[] { 95, 140, 200 })
            {
                var (b, y) = Generate(step, offset, seed, split);
                int common = a.TakeWhile(t => t.Us <= (originMs + split)*1000).Count();
                Require(a[..common].SequenceEqual(b[..common]) && a[common] != b[common], "split construction");
                for (int i = 0; i < common; i++) Same(x[i], y[i]);
                foreach (var m in methods)
                {
                    int first = Array.FindIndex(y, t => t[m].Vote != Side.None);
                    if (first < 0) continue;
                    if (first < common) shared[(int)m]++;
                    else after[(int)m]++;
                }
                checkedTicks += common;
                pairs++;
            }
        }
        Require(pairs == 540 && rows == 720 * methods.Length && shared[(int)Geometry80] > 0, "prefix coverage");
        Console.WriteLine($"PAIRS {rows}");
        foreach (var m in methods)
            Console.WriteLine($"PREFIX {m} rightHits={hits[(int)m]}/180 delayed={pairs} falseShared={shared[(int)m]} falseAfter={after[(int)m]}");
        var late = Cases()[0].Events.Where(e => e.Family == "late").ToArray();
        var l = PersonalReport.Run(Frames([Open, Open, .. late[0].Points]), reference);
        var r = PersonalReport.Run(Frames([Open, Open, .. late[1].Points]), reference);
        for (int i = 0; i < 7; i++)
        {
            Same(l[i], r[i]);
            Require(l[i].Readings.All(x => x.Vote == Side.None), "no direction through 80ms");
        }
        Require(l[7].Us - l[7].OnsetUs == 100_000 &&
            l.Any(t => t[Standard70].Vote == Side.Left) && r.Any(t => t[Standard70].Vote == Side.Right),
            "later evidence can separate opposite intentions");
        Console.WriteLine($"PASS paired prefixes pairs={pairs} ticks={checkedTicks}");
    }

    private static void Outcomes(PersonalResult[] rows)
    {
        PersonalResult Row(string name, StudyMethod method) => rows.Single(r => r.Event.Name == name && r.Method == method);
        foreach (var m in Examples)
        {
            foreach (string name in new[] { "left", "right", "same-start-left", "same-start-right", "continued", "after-rest", "single-rest" })
                Require(Row(name,m).Hit && Row(name,m).Recovery != null, $"{name} {m}");
            foreach (string name in new[] { "inner-first", "outer-first" })
                Require(Row(name,m).Outcome == (m is TemplateLocal or LinearLocal ? "Hit" : "Refused"), $"{name} {m}");
            foreach (string name in new[] { "no-order", "weak-order", "fast-follow", "stagger-60", "natural-left",
                         "symmetric", "reverse", "reopen", "start-closed" })
                Require(Row(name,m).Vote == Side.None, $"{name} {m}");
            foreach (string name in new[] { "loss", "site-switch", "nonfinite", "disagree", "lost-blink", "gap",
                         "skipped", "old", "two-cycles", "short-rest" })
                Require(Row(name,m).Outcome == "Unavailable" && !Row(name,m).Common, $"{name} {m}");
            Require(Row("no-crossing",m).Outcome == "Missed" && Row("no-crossing",m).Decision == null, "no onset retained");
            Require(Row("two-cycles",m).Decision == null && Row("short-rest",m).Decision == null,
                "do not turn preparation into action evidence");
            foreach (string name in new[] { "late-left", "late-right" })
                Require(Row(name,m).Reason == "Abstain" && Row(name,m).Evidence!.Us - Row(name,m).Onset == 80_000,
                    "identical until after budget");
            foreach (string name in new[] { "old", "skipped", "gap", "loss", "site-switch" })
                Require(Row(name,m).Evidence!.Us < Row(name,m).Decision!.Us, "invalid sample cannot extend evidence");
            Require(Row("natural-left",m).Reason == "CatchUp" && Row("fast-follow",m).Reason == "Bilateral" &&
                Row("reverse",m).Reason == "Reversal" && Row("reopen",m).Reason == "Reopening", "specific barriers");
            var late = Row("uneven",m);
            Require(late.Hit && late.Decision!.Us - late.Onset == 83_125 &&
                late.Decision.ArrivalUs - late.Onset == 89_125, "do not backdate late evidence");
            var follower = Row("stagger-100",m);
            Require(follower.Outcome == "False" && follower.Decision!.Us - follower.Onset == 80_000 &&
                Row("identical-unintended",m).Outcome == "False", "unavoidable ambiguity stays visible");
        }
        Require(Row("stagger-60", Geometry50).Vote == Side.None && Row("single-rest", Standard70).Outcome == "Repeated" &&
            Row("site-switch",Geometry80).Hit && Row("site-switch",Geometry80).Common == false, "native method differences");
        var left = Row("left", LinearLocal);
        var wrong = new PersonalResult(left.Session, left.Event with { Intent = Side.Right }, left.Method, left.Ticks);
        Require(wrong.Outcome == "Wrong" && wrong.Vote == Side.Left, "retrospective wrong-side accounting");
        var local = Row("inner-first", LinearLocal);
        var unintended = new PersonalResult(local.Session, local.Event with { Intent = Side.None }, local.Method, local.Ticks);
        Require(unintended.Outcome == "False" && unintended.Decision == local.Decision,
            "identical local shape cannot establish intent");
        Console.WriteLine("LIMIT same local path relabelled as unintended gives a false vote at the same time, excluded from totals");
        Console.WriteLine("PASS event accounting, guarded abstention, missing coverage, repeat and deliberate false-positive controls");
    }

    internal static int Run()
    {
        Console.WriteLine("T10-3T v1 synthetic only, fixed example parameters, no personal observations or training");
        var reference = new PersonalReference();
        var sessions = Cases();
        Location(reference);
        Grouping(sessions);
        Discontinuity(reference);
        Prefix(reference);
        var rows = sessions.SelectMany(Evaluate).ToArray();
        Print(rows);
        Outcomes(rows);
        Console.WriteLine("PASS personal");
        return 0;
    }
}
