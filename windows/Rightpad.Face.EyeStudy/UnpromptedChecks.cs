using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.PersonalFixtures;
using static Rightpad.Face.EyeStudy.StudyMethod;

namespace Rightpad.Face.EyeStudy;

internal static class UnpromptedChecks
{
    private static readonly PersonalReference Prepared = new();

    private static PersonalFrame[] Frames(params StudyPoint[] points) =>
        new StudySession(0, "unused", [new("unused", Side.None, points)]).Stream();

    private static (UnpromptedStudy Study, List<UnpromptedChange> Items) Observe(
        UnpromptedReport report, string name, IEnumerable<PersonalFrame> frames, PersonalReference? reference = null)
    {
        var study = new UnpromptedStudy(reference ?? Prepared);
        List<UnpromptedChange> items = [];
        foreach (var frame in frames)
            if (study.Step(frame) is { } change) items.Add(change);
        if (study.Stop() is { } tail) items.Add(tail);
        Require(study.Stop() == null, "single stop");
        report.Add(name, study, items);
        return (study, items);
    }

    private static void Controls(UnpromptedReport report)
    {
        var (still, _) = Observe(report, "still", Frames(Hold(Open, 3001)));
        Require(still.SpanUs == 60_000_000 && still.CommonUs == still.SpanUs && still.Changes == 0 &&
            still.Background.Count == 750 && still.Background.P95 == 0 && still.Counts.All(x => x.Total == 0),
            "uninterrupted background and tail");

        // Local motion without a qualifying onset is background only.
        var low = Enumerable.Range(0, 100).Select(i =>
        {
            double shift = 4 * ReliabilityInputs.Wave(i%5*20,80);
            var f = new Frame(0, ReliabilityInputs.Eye(true,54,32,shift), ReliabilityInputs.Eye(false,54,32,shift));
            return new StudyPoint(new Signals(f,20,20,15,15), AgeUs: 0);
        });
        var (weak, _) = Observe(report, "below-onset", Frames(low.ToArray()));
        Require(weak.Changes == 0 && weak.Background.Count == 20 && weak.Background.P95 == 1 &&
            weak.Counts.All(t => t.Total == 0), "background order is not a vote");

        var skew = Point(68,38,25,48);
        var (blink, changes) = Observe(report, "closing", Frames([Open, Open,
            skew, skew, Point(70,65), Both, Open, Open,
            Both, Both, Open, Both, Both, Open, Open,
            Both, Open, Open, Both, Open, Open,
            Point(38,38), Point(45,45), Point(52,52), Point(60,60), Point(68,68), Both, Open, Open,
            .. Hold(Right,3), Both, Both, Open, Open]));
        Require(blink.Changes == 6 && blink.Recovered == 6 && changes[0].Gate == "CatchUp" &&
            changes[1].Gate == "Bilateral" && blink.Counts.All(t => t.Total == 0), "rapid follow and double closure");

        // Everything here is unprompted. Even a correct directional reading is
        // a false activation if used as a command. Later closure cannot erase it.
        var (risk, items) = Observe(report, "mimics", Frames([Open, Open,
            .. Local(1), Open, Open, .. Local(-1), Open, Open, .. Local(0), Open, Open,
            .. Hold(Right,5), Both, Both, Open, Open,
            .. Hold(Left), Open, .. Hold(Left), Open, Open, .. Hold(Right,20), Open, Open]));
        Require(items.Count == 6 && risk.Recovered == 6 && items[0].Order > .99 && items[1].Order < -.99 &&
            items[2].Votes.All(v => v == 0) && items[3].Bilateral > items[3].Received &&
            items[3].Votes.All(v => v == 1) && risk.Counts[(int)Standard70].Repeats == 1 &&
            risk.Counts[(int)LinearLocal].Total == 5 && risk.Counts[(int)LinearLocal].Repeats == 0, "retained false votes");

        var (longRun, _) = Observe(report, "many", Frames([Open, Open,
            .. Enumerable.Range(0,100).SelectMany(_ => new[] { Both, Open, Open })]));
        Require(longRun.Changes == 100 && longRun.Recovered == 100, "no history limit");
        var (shortPrep, _) = Observe(report, "no-reference", Frames([Open, Open, .. Hold(Left), Open, Open]),
            new PersonalReference(cycles:2));
        Require(shortPrep.CommonUs == 0 && shortPrep.Scored.Count == 0 && !shortPrep.HasCenter &&
            shortPrep.RawUs == shortPrep.SpanUs && shortPrep.Early.Count == 1 &&
            shortPrep.Counts[(int)Geometry80].Total == 1 && shortPrep.Counts[(int)LinearLocal].AvailableUs == 0,
            "failed preparation does not count as quiet exposure");
        var (noBase, _) = Observe(report, "no-baseline", Frames([Open, Open, .. Local(1), Open, Open]),
            new PersonalReference(rest:44));
        Require(noBase.NoBaseline == noBase.Frames && noBase.RawUs == 0 && noBase.Changes == 0 &&
            noBase.Early.Count == 0 && noBase.Background.Count == 0, "no measurements without baseline");
    }

    private static void Integrity(UnpromptedReport report)
    {
        var a = Left.Value.Frame.Left;
        StudyPoint With(Gaps g) => Left with { Value = Left.Value with { Frame = Left.Value.Frame with { Left = g } } };
        var faults = new[] { With(a with { A = -.1 }), With(a with { C = -.1 }), With(a with { A = 5 }),
            With(default), Left with { Value = Left.Value with { BlinkR = double.NaN } },
            Left with { Advance = 2 }, Left with { DelayUs = 50_001 } };
        List<StudyPoint> points = [Open, Open];
        foreach (var fault in faults)
            points.AddRange([Left, Left, fault, .. Hold(Left), Open, Open]);
        points.AddRange([Left, Left, Left with { AgeUs = 100_001 },
            .. Hold(Left,5).Select((p,i) => p with { AgeUs = 100_001-19_000*(i+1) }), Open, Open]);
        points.AddRange([.. Local(1), With(a with { A = 5 }), Open, Open, .. Hold(Left), Open, Open]);
        var (s, events) = Observe(report, "faults", Frames(points.ToArray()));
        Require(s.Interruptions == 3 && s.Stale == 1 && s.Skips == 1 && s.Gaps == 1 &&
            s.Partial == 2 && s.MissingScores == 1 && s.MissingPair == 1 && s.Conflicts == 2 &&
            s.ConflictLeft == 2 && s.ConflictRight == 0 && s.Changes == 10 && s.Recovered == 10 &&
            s.CommonChanges == 1 && s.InterruptedChanges == 3, "failure breakdown");
        Require(s.ConflictAfterScore == 1 && s.FullyObservedScores == 1 &&
            events.Take(8).All(e => e.Prefix.Order == null && e.Order == null) &&
            events[8].Conflict > events[8].Scored && s.Counts[(int)LinearLocal].Total == 2 &&
            s.Counts[(int)LinearLocal].CommonChanges == 1, "conflict before and after decision");

        var (time, _) = Observe(report, "time", Frames(Open, Open, Open with { Advance = 2 }, Open, Open));
        Require(time.SpanUs == 80_000 && time.CommonUs == 40_000 && time.CommonFrames == 4 &&
            time.Counts.All(t => t.AvailableUs == 40_000), "no interpolation through lost interval");
        var (_, tail) = Observe(report, "stopped", Frames([Open, Open, .. Local(1)]));
        Require(tail.Count == 1 && !tail[0].Recovered && tail[0].Order != null, "unfinished candidate retained");
        var (restart, _) = Observe(report, "restart", Frames([.. Hold(Left), Open, Open, .. Hold(Right), Open, Open]));
        Require(restart.Changes == 2 && restart.Armed == 1 && restart.Counts.All(t => t.Left == 0 && t.Right == 1),
            "no arming inherited");
        var f = Frames(Open,Open,Left);
        var observer = new UnpromptedStudy(Prepared);
        observer.Step(f[0]);
        try { observer.Step(f[0]); throw new Exception("duplicate accepted"); }
        catch (InvalidDataException) { }
        try { observer.Step(f[1]); throw new Exception("terminated session resumed"); }
        catch (InvalidOperationException) { }
    }

    private static void Timing(UnpromptedReport report)
    {
        var aligned = Frames([Open, Open, .. Local(1), Open, Open]);
        var (_, onTime) = Observe(report,"exact80",aligned.Select(f => f with { AgeUs = 0 }));
        var (_, delayed) = Observe(report,"delay1us",aligned.Select(f => f with { AgeUs = 1 }));
        Require(onTime[0].Prefix.Capture == onTime[0].Scored && onTime[0].Prefix.Order == onTime[0].Order &&
            delayed[0].Prefix.Capture-delayed[0].Start == 60_000 &&
            delayed[0].Received-delayed[0].Start == 80_001, "arrival boundary");
        var local = Local(-1);
        var points = Frames([Open, Open, .. local, local[^1], Open, Open]);
        var (_, uneven) = Observe(report, "cadence", points.Select(f => f with { Us = f.Seq*16_667 }));
        Require(uneven[0].Prefix.Capture-uneven[0].Start == 66_668 && uneven[0].Scored-uneven[0].Start == 83_335 &&
            uneven[0].Received-uneven[0].Start == 89_335, "no backdating");

        var (_, fork) = Observe(report, "changed-tail", Frames([Open, Open, .. Local(1)[..4], Both, Open, Open]));
        Require(fork[0].Prefix.Order == delayed[0].Prefix.Order && fork[0].Order == null &&
            fork[0].Gate == "Bilateral", "later frames cannot rewrite prefix");
    }

    // Concatenate only zero-order 3U controls, with their actual irregular
    // capture gaps. No boundary or generator identity enters the observer.
    private static IEnumerable<PersonalFrame> Continuous(Condition c)
    {
        long seq = 0, us = 0;
        for (int phase = 0; phase < ReliabilityInputs.Phases; phase++)
        for (int seed = 0; seed < ReliabilityInputs.Seeds(c); seed++)
        {
            long? previous = null;
            foreach (var f in ReliabilityInputs.Generate(c, phase, seed, 0))
            {
                us += previous == null ? c.Sampling.StepUs : f.Us-previous.Value;
                previous = f.Us;
                yield return f with { Seq = ++seq, Us = us };
            }
        }
    }

    internal static int Run()
    {
        Console.WriteLine("T10-3V continuous synthetic no-command streams only, no observation or training");
        var report = new UnpromptedReport();
        Controls(report);
        Integrity(report);
        Timing(report);
        foreach (var c in ReliabilityInputs.Conditions().Where(c => c.Width == 54 && c.Sampling.StepUs == 16_667 &&
            (c.Repeat && c.Noise == Disturbance.Landmarks || !c.Repeat && c.Noise == Disturbance.Opposed && c.BoundPx == .4)))
        {
            var (s, _) = Observe(report, $"{c.Noise}-{c.BoundPx}-{c.Sampling.JitterUs}", Continuous(c));
            Require(s.Changes == ReliabilityInputs.Phases * ReliabilityInputs.Seeds(c) &&
                s.Changes == s.Recovered && s.SpanUs > 0, "continuous controls");
            if (c.Noise == Disturbance.Landmarks)
                Require(s.SignReversals > 0 && s.Counts.All(x => x.Total == 0),
                    "unstable signs are not votes");
            if (c.Noise == Disturbance.Opposed && c.Sampling.JitterUs == 0)
                Require(s.Counts[(int)LinearLocal].Total == 16 && s.Counts[(int)TemplateLocal].Total == 16,
                    "structured error cannot disappear at session level");
        }
        report.Finish();
        Console.WriteLine("PASS unprompted");
        return 0;
    }
}
