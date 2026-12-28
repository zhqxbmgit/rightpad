namespace Rightpad.Face.EyeStudy;

internal sealed partial class PersonalReference
{
    internal PersonalReference(int cycles = 5, int rest = 60)
    {
        var calibration = EarlyChecks.Calibration(cycles);
        (Geometry, Standard) = EarlyChecks.Fit(calibration, rest);
        var complete = Fixtures.Rest(rest).Where(f =>
            f.Left.Inspect().Mask == 7 && f.Right.Inspect().Mask == 7).ToArray();
        static Gaps Point(Gaps g, int i) => new(g.Width, g[i], g[i], g[i]);
        points = Enumerable.Range(0, 3).Select(i => Aperture.Prepare(complete.Select(f =>
            new Frame(f.Ms, Point(f.Left, i), Point(f.Right, i))))).ToArray();

        // Same two closing samples per separate six-frame 3F preparation
        // cycle as OnsetMatrix.Relative. Never use the subsequent test stream.
        Center = NaturalCenter.Freeze(calibration.Chunk(6).Select(cycle =>
        {
            var high = cycle[2..4];
            double Difference(Signals s)
            {
                Pair p = Geometry.Read(s.Frame, false);
                return p.L.Closure - p.R.Closure;
            }
            return (high.Average(Difference), high.Average(s => s.Squint), high.Average(s => s.Blink));
        }));
    }
}

// DelayUs is the interval since the preceding capture, not a duration or a cue.
internal readonly record struct StudyPoint(Signals Value, long DelayUs = 20_000, long AgeUs = 6_000, int Advance = 1);
internal sealed record StudyEvent(string Name, Side Intent, StudyPoint[] Points, string? Family = null, Side? Cue = null)
{
    // Retain provenance even when a copy is renamed or relabelled.
    internal string Origin { get; } = Family ?? Name;
}
internal sealed record StudySession(int Day, string Id, StudyEvent[] Events, int Cycles = 5, int Rest = 60)
{
    internal PersonalFrame[] Stream(long offsetUs = 0)
    {
        long seq = 0, us = offsetUs;
        return Events.SelectMany(e => e.Points).Select(p =>
        {
            var s = p.Value;
            return new PersonalFrame(seq += p.Advance, us += p.DelayUs, p.AgeUs,
                s.Frame.Left, s.Frame.Right, new(s.BlinkL, s.BlinkR), new(s.SquintL, s.SquintR));
        }).ToArray();
    }
}

internal static class PersonalFixtures
{
    internal static StudyPoint Point(double left = 0, double right = 0, double blink = 0, double squint = 0) =>
        new(EarlyChecks.Input(0, left, right, blink, squint));

    internal static readonly StudyPoint Open = Point();
    internal static readonly StudyPoint Left = Point(89, 42, 42, 54);
    internal static readonly StudyPoint Right = Point(42, 89, -48, -36);
    internal static readonly StudyPoint Both = Point(91, 91);
    internal static StudyPoint[] Hold(StudyPoint p, int n = 7) => Enumerable.Repeat(p, n).ToArray();
    private static StudyEvent Event(string name, Side intent, StudyPoint[] points, string? family = null) =>
        new(name, intent, [.. points, Open, Open], family);

    // A and C have identical rest widths in each synthetic eye. Exchange their
    // excursions while keeping B unchanged. Even each site's time mean, the
    // endpoints, every aggregate and both auxiliary scores match across twins.
    internal static StudyPoint[] Local(int sign, double amplitude = 4)
    {
        int[] levels = [40, 48, 56, 64, 72];
        int[] path = [0, 1, 0, -1, 0];
        return levels.Select((level, i) =>
        {
            var p = Point(level, level);
            Frame f = p.Value.Frame;
            double shift = sign * amplitude * path[i] / 100;
            Gaps Move(Gaps g, double unit) => g with { A = g.A - unit * shift, C = g.C + unit * shift };
            return p with { Value = p.Value with { Frame = f with
                { Left = Move(f.Left, 8), Right = Move(f.Right, 12) } } };
        }).ToArray();
    }

    private static StudyPoint ChangeLeft(StudyPoint point, Gaps g) =>
        point with { Value = point.Value with { Frame = point.Value.Frame with { Left = g } } };

    internal static StudySession[] Cases()
    {
        var a = Left.Value.Frame.Left;
        var absent = ChangeLeft(Left, default);
        var partial = ChangeLeft(Left, a with { A = -.1 });
        var switched = ChangeLeft(Left, a with { C = -.1 });
        var noBlink = Left with { Value = Left.Value with { BlinkR = double.NaN } };
        var skew = Point(68, 38, 25, 48);
        var uneven = Hold(Left, 5);
        uneven[4] = Left with { DelayUs = 23_125 };
        var early = Point(42, 42);
        var shared = Hold(Point(56, 56), 5);
        var ready = new StudyEvent("quiet", Side.None, Hold(Open, 3));
        return
        [
            new(1, "order",
            [
                ready,
                Event("inner-first", Side.Left, Local(1), "local"),
                Event("outer-first", Side.Right, Local(-1), "local"),
                Event("no-order", Side.None, Local(0), "local"),
                Event("weak-order", Side.Left, Local(1, 1), "local"),
                Event("same-start-left", Side.Left, [early, early, .. Hold(Point(91, 42, 54, 70))], "fork"),
                Event("same-start-right", Side.Right, [early, early, .. Hold(Point(42, 91, -54, -60))], "fork"),
                Event("late-left", Side.Left, [.. shared, .. Hold(Point(92, 56, 42, 54))], "late"),
                Event("late-right", Side.Right, [.. shared, .. Hold(Point(56, 92, -48, -36))], "late"),
                Event("no-crossing", Side.Left, Hold(Point(32, 22))),
                Event("uneven", Side.Left, uneven),
                Event("left", Side.Left, Hold(Left), "hold"),
                Event("right", Side.Right, Hold(Right), "hold"),
                Event("identical-unintended", Side.None, Hold(Left), "hold"),
                Event("natural-left", Side.None, [skew, skew, Point(70, 65), Both, Both]),
                Event("fast-follow", Side.Left, [Left, Left, Both, Both, Both]),
                Event("stagger-60", Side.None, [.. Hold(Right, 3), .. Hold(Both, 4)], "hold"),
                Event("stagger-100", Side.None, [.. Hold(Right, 5), Both, Both], "hold"),
                Event("symmetric", Side.None, Hold(Both)),
                Event("reverse", Side.None, [early, skew, skew, Point(66, 94)]),
                Event("reopen", Side.None, [Left, Left, Point(68, 40), .. Hold(Right)]),
                Event("single-rest", Side.Left, [.. Hold(Left), Open, .. Hold(Left)], "hold"),
                Event("continued", Side.Right, Hold(Right, 20), "hold")
            ]),
            new(2, "integrity",
            [
                Event("start-closed", Side.Left, Hold(Left), "hold"),
                Event("loss", Side.Left, [Left, Left, absent, .. Hold(Left)]),
                Event("site-switch", Side.Left, [Left, partial, switched, .. Hold(Left)]),
                Event("nonfinite", Side.Left, [Left, ChangeLeft(Left, a with { B = double.NaN }), .. Hold(Left)]),
                Event("disagree", Side.Left, [Left, ChangeLeft(Left, a with { A = 5 }), .. Hold(Left)]),
                Event("lost-blink", Side.Left, [Left, noBlink, .. Hold(Left)]),
                Event("gap", Side.Left, [Left, Left, Left with { DelayUs = 50_001 }, .. Hold(Left)]),
                Event("skipped", Side.Left, [Left, Left, Left with { Advance = 2 }, .. Hold(Left)]),
                Event("old", Side.Left, [Left, Left, Left with { AgeUs = 100_001 },
                    .. Hold(Left, 5).Select((p, i) => p with { AgeUs = 100_001 - 19_000 * (i + 1) })]),
                Event("after-rest", Side.Right, Hold(Right), "hold")
            ]),
            new(3, "short-prep", [Event("two-cycles", Side.Right, [Open, Open, .. Hold(Right)], "hold")], Cycles: 2),
            new(4, "no-baseline", [Event("short-rest", Side.Left, [Open, Open, .. Hold(Left)], "hold")], Rest: 44),
            new(5, "independent",
            [
                Event("rise-a", Side.Right, [Open, Open, Point(23, 39, -18), Point(32, 55, -26), .. Hold(Point(39, 88, -49, -20), 6)]),
                Event("rise-b", Side.Left, [Point(40, 25, 20), Point(58, 30, 24), .. Hold(Point(87, 39, 38, 50), 6)]),
                Event("ordinary", Side.None, [Point(41, 43), Point(64, 69), Point(78, 83), Point(32, 50)])
            ])
        ];
    }

    // Group whole synthetic sessions and any named variants together. This
    // checks the partition contract only. There is no training or holdout claim.
    internal static void CheckSplit(StudySession[] earlier, StudySession[] later)
    {
        static IEnumerable<string> Families(IEnumerable<StudySession> sessions) =>
            sessions.SelectMany(s => s.Events).Select(e => e.Origin);
        if (earlier.Length == 0 || later.Length == 0 || earlier.Max(s => s.Day) >= later.Min(s => s.Day) ||
            earlier.Select(s => s.Id).Intersect(later.Select(s => s.Id)).Any() ||
            Families(earlier).Intersect(Families(later)).Any())
            throw new InvalidDataException("Date, session or event family leaks across groups");
    }
}
