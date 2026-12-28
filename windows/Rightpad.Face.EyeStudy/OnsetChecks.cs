using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.Fixtures;

namespace Rightpad.Face.EyeStudy;

internal static class OnsetChecks
{
    private static readonly (Aperture L, Aperture R) Model = Aperture.Prepare(Rest());

    private static OnsetFrame Make(int i, double l = 0, double r = 0)
    {
        var f = At(i * 20, l, r);
        var pair = new Pair(Model.L.Read(f.Left, true), Model.R.Read(f.Right, true));
        EyeScores score = new(10 + .6 * l, 10 + .6 * r);
        return new(i + 1, i * 20_000L, 20_000, pair, score, score, score);
    }

    private static OnsetStudy Primed(CheckSource source = CheckSource.MediaPipe, int wait = 80)
    {
        var s = new OnsetStudy(source, wait);
        Require(s.Step(Make(0)).Gate == OnsetGate.Waiting && s.Step(Make(1)).Gate == OnsetGate.Ready, "rest");
        return s;
    }

    private static void Boundaries()
    {
        OnsetFrame Strong(int i) => Make(i, 36, 79);
        var s = Primed();
        Require(s.Step(Strong(2)).Lead == Side.None, "one sample");
        Require(s.Step(Strong(3)).Lead == Side.Right, "separate lead");
        Require(s.Step(Strong(4)).Candidate == Side.None, "early");
        Require(s.Step(Strong(5) with { Us = 119_999 }).Candidate == Side.None, "one microsecond early");
        Require(s.Step(Strong(6) with { AgeUs = 100_000 }).Candidate == Side.Right, "exact wait and age");
        for (int i = 7; i <= 18; i++)
            Require(s.Step(i == 10 ? Make(i) : Strong(i)).Candidate == Side.None, "no repeat, one open frame");
        s.Step(Make(19));
        s.Step(Make(20));
        for (int i = 21; i < 26; i++)
            Require(s.Step(Make(i, 84, 51)).Candidate == (i == 25 ? Side.Left : Side.None), "new action after rest");

        foreach (var dt in new[] { 50_000, 50_001 })
        {
            s = Primed();
            s.Step(Strong(2));
            s.Step(Strong(3));
            var result = s.Step(Strong(4) with { Us = 60_000 + dt });
            Require((result.Gate == OnsetGate.Interrupted) == (dt > 50_000), "capture gap boundary");
        }

        var good = Strong(5);
        var raw = At(100, 36, 79).Right;
        OnsetFrame Change(Gaps g) => good with { Eyes = good.Eyes with { R = Model.R.Read(g, true) } };
        var faults = new[] {
            good with { AgeUs = 100_001 }, good with { AgeUs = -1 }, good with { Seq = 7 },
            good with { Eyes = default }, good with { MediaPipe = null },
            good with { MediaPipe = new(double.NaN, 99) }, good with { MediaPipe = new(5, 101) },
            Change(new(80, -.1, -.1, -.1)), Change(raw with { B = raw.B + 6 }),
            Change(raw with { C = double.NaN }), Change(raw with { C = 81 }),
            good with { Eyes = good.Eyes with { L = Aperture.Prepare(Rest(44)).Left.Read(At(0, 36, 79).Left, true) } }
        };
        foreach (var fault in faults)
        {
            s = Primed();
            for (int i = 2; i < 5; i++) s.Step(Strong(i));
            Require(s.Step(fault).Gate is OnsetGate.Interrupted or OnsetGate.Missing, "invalid capture");
            for (int i = 6; i < 14; i++)
            {
                var next = Strong(i) with { Seq = fault.Seq + i - 5 };
                Require(s.Step(next).Gate == OnsetGate.Locked, "no bridge");
            }
        }
        foreach (var bad in new[] { good with { Us = 80_000 }, good with { Us = 79_999 }, good with { Seq = 5 } })
        {
            s = Primed();
            for (int i = 2; i < 5; i++) s.Step(Strong(i));
            bool threw = false;
            try { s.Step(bad); } catch (InvalidDataException) { threw = true; }
            Require(threw && s.Step(Strong(5)).Gate == OnsetGate.Locked, "bad sequence resets state");
        }
        s = Primed();
        for (int i = 2; i <= 4; i++) s.Step(Strong(i));
        Require(s.Step(Change(raw with { C = -.1 })).Gate == OnsetGate.Following, "two consistent sites");
        Require(s.Step(Strong(6)).Candidate == Side.Right, "partial permitted");
        Console.WriteLine($"PASS P_CLOCK capture order, age, gap, isolated lead, paired rest, faults={faults.Length}");
    }

    private static void Adversarial()
    {
        foreach (var source in OnsetStudy.AbsoluteChecks)
        {
            var trial = new OnsetStudy(source, 80);
            for (int i = 0; i < 10; i++) Require(trial.Step(Make(i, 78, 40)).Gate == OnsetGate.Locked, "start closed");
            trial = Primed(source);
            for (int i = 2; i < 14; i++)
            {
                // Deliberately strong classifier bias without a geometric lead.
                var f = Make(i, 43, 41) with { BlinkCnn = new(98, 12), Intel = new(99, 0), MediaPipe = new(85, 10) };
                var decision = trial.Step(f);
                Require(decision.Candidate == Side.None && decision.Lead == Side.None, "one-sided score");
                if (i == 13) Require(decision.Gate == OnsetGate.Expired, "opportunity ends");
            }
            trial = Primed(source);
            trial.Step(Make(2, 81, 81));
            for (int i = 3; i < 10; i++) Require(trial.Step(Make(i, 80, 40)).Gate == OnsetGate.Locked, "asymmetric return");
            trial.Step(Make(10));
            trial.Step(Make(11));
            for (int i = 12; i <= 16; i++)
            {
                var d = trial.Step(Make(i, 40, 80) with { BlinkCnn = new(98, 98), Intel = new(95, 15) });
                bool expected = i == 16 && source is CheckSource.Geometry or CheckSource.MediaPipe;
                Require(d.Candidate == (expected ? Side.Right : Side.None), "saturation and disagreement");
            }
            trial = Primed(source);
            for (int i = 2; i <= 6; i++)
            {
                var d = trial.Step(Make(i, 58, 87) with { MediaPipe = new(38, 40) });
                Require(d.Candidate == (i == 6 && source != CheckSource.MediaPipe ? Side.Right : Side.None),
                    "cost of weak corroboration");
            }
        }

        foreach (var (a, b, gate) in new[] { (72, 81, OnsetGate.CatchUp), (83, 85, OnsetGate.Bilateral),
            (94, 74, OnsetGate.Reversal), (38, 63, OnsetGate.Reopening) })
        {
            var t = Primed();
            t.Step(Make(2, 37, 78));
            t.Step(Make(3, 39, 79));
            Require(t.Step(Make(4, a, b)).Gate == gate, gate.ToString());
            for (int i = 5; i < 12; i++) Require(t.Step(Make(i, 43, 81)).Gate == OnsetGate.Locked, "no rebound");
        }

        // Identical two-eye means and identical score means, different paths.
        // Reordering does not change a mean but it can move the catch-up before the vote.
        int[] other = [28, 28, 28, 28, 28, 66, 66, 66, 66, 66];
        var early = Primed();
        var late = Primed();
        int votesA = 0, votesB = 0;
        for (int i = 0; i < other.Length; i++)
        {
            if (early.Step(Make(i + 2, 79, other[i])).Candidate == Side.Left) votesA++;
            if (late.Step(Make(i + 2, 79, other[^(i + 1)])).Candidate != Side.None) votesB++;
        }
        Require(votesA == 1 && votesB == 0, "identical means cannot replay timing");
        Console.WriteLine("PASS P_CONFLICT bilateral, saturation, score bias, companion, reversal, reopening, identical means 79/47 votes=1/0");
    }

    private static void Relative()
    {
        Require(NaturalCenter.Freeze([(0, 1, 0), (0, 2, 0)]) == null &&
            NaturalCenter.Freeze([(0, 1, 0), (double.NaN, 1, 0), (0, 2, 0)]) == null, "invalid center");
        bool threw = false;
        try { _ = new OnsetStudy(CheckSource.RelativeSquint, 80); } catch (ArgumentException) { threw = true; }
        Require(threw, "cannot silently use absolute rules");
        foreach (int sign in new[] { 1, -1 })
        {
            var center = NaturalCenter.Freeze([(-6 * sign, 28 * sign, 0), (-8 * sign, 30 * sign, 0),
                (-10 * sign, 32 * sign, 0), (-90 * sign, 92 * sign, 0)])!;
            Require(center.Gap == -9 * sign && center.Squint == 31 * sign, "median with outlier");
            Side Run(int jump, int loss = -1, int follow = -1)
            {
                var study = new OnsetStudy(CheckSource.RelativeSquint, 80, center);
                Side seen = Side.None;
                for (int i = 0; i < 14; i++)
                {
                    int l = i < 2 ? 0 : 74, r = i < 2 ? 0 : i >= follow && follow >= 0 ? 74 : 62;
                    int q = 31 + (i < 2 ? 0 : jump);
                    var f = sign > 0 ? Make(i, l, r) : Make(i, r, l);
                    EyeScores scores = sign > 0 ? new(30 + q, 30) : new(30, 30 + q);
                    var d = study.Step(f with { Squint = i == loss ? null : scores });
                    if (d.Candidate == Side.None) continue;
                    Require(i == 6 && seen == Side.None, "one centered candidate");
                    seen = d.Candidate;
                }
                return seen;
            }
            var expected = sign > 0 ? Side.Left : Side.Right;
            Require(Run(10) == expected && Run(7) == Side.None && Run(-10) == Side.None, "contrast, offset and sign");
            Require(Run(10, loss: 4) == Side.None && Run(10, follow: 6) == Side.None, "no rescue");
            Require(Run(10, follow: 7) == expected, "same prefix risk");
            bool Check(int q, int b, int nowQ, int nowB) => center.Corroborates(CheckSource.RelativeJoint,
                sign, (31 + q) * sign, b * sign, (31 + nowQ) * sign, nowB * sign);
            Require(Check(8, 0, 1, 0) && Check(0, 5, 0, 1), "either relative support");
            Require(!Check(8, -5, 1, 0) && !Check(-8, 5, 0, 1) && !Check(8, 0, 0, 0) &&
                !Check(8, 0, 1, -5) && !Check(0, 5, -8, 1), "mean and current veto");
            var joint = new OnsetStudy(CheckSource.RelativeJoint, 80, center);
            for (int i = 0; i < 10; i++)
            {
                var f = i < 2 ? Make(i) : sign > 0 ? Make(i, 74, 62) : Make(i, 62, 74);
                var d = joint.Step(f with { MediaPipe = i == 4 ? null : f.MediaPipe, Squint = new(40, 40) });
                Require(d.Candidate == Side.None && (i != 4 || d.Gate == OnsetGate.Missing), "joint signal dropout");
            }
        }
        Console.WriteLine("PASS P_RELATIVE frozen median, weak geometry, both sides, dropout, follower before/after vote");
    }

    internal static void Run()
    {
        Boundaries();
        Adversarial();
        Relative();
    }
}
