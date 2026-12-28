using System.Globalization;
using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.Fixtures;

namespace Rightpad.Face.EyeStudy;

internal static class Program
{
    private sealed record Case(string Name, Side Intent, double L, double R, int HoldMs);
    private static readonly Case[] Cases =
    [
        new("ordinary", Side.None, 75, 90, 180),
        new("quick", Side.None, 75, 90, 12),
        new("shallow", Side.None, 61, 69, 145),
        new("symmetric", Side.None, 94, 94, 160),
        new("reopen", Side.None, 76, 91, 30),
        new("left", Side.Left, 92, 59, 164),
        new("right", Side.Right, 59, 92, 164),
        new("soft-left", Side.Left, 88, 78, 164),
        new("ambiguous-right", Side.Right, 71, 90, 164),
        new("brief-left", Side.Left, 91, 58, 15)
    ];

    // Independent evaluation traces. Staggered recovery, variable cadence,
    // changing scale and small per-point perturbations. No stored user signal.
    private static IEnumerable<Frame> Trace(Case c, int step, int mask, int seed)
    {
        int end = 90 + c.HoldMs;
        var rng = new Random(seed);
        double Noise() => .04 * (rng.NextDouble() - .5);
        Gaps Perturb(Gaps g) => new(g.Width, g.A+Noise(), g.B+Noise(), g.C+Noise());
        int i = 0;
        for (int t = 0; t < end + 220; t += step + rng.Next(-2, 3))
        {
            double level = Math.Min(t / 90d, 1);
            double l = c.L * level * Math.Clamp(1 - (t-end)/70d, 0, 1);
            double r = c.R * level * Math.Clamp(1 - (t-end)/154d, 0, 1);
            var f = At(t, l, r, .9 + .2 * rng.NextDouble());
            f = new(t, Perturb(f.Left), Perturb(f.Right));
            yield return t >= 47 && t < end + 40 ? Mask(f, mask, i++) : f;
        }
    }

    private static void Compare()
    {
        var study = new DirectionStudy(Rest(), Reference());
        foreach (var method in Enum.GetValues<Method>())
        {
            int valid=0, frames=0, partial=0, errors=0, falseVotes=0, hits=0, pending=0, none=0;
            int leftOnly=0, rightOnly=0, both=0;
            List<long> delays = [];
            foreach (var c in Cases)
            {
                int resolved=0, unknown=0, negative=0, wrong=0, missed=0;
                foreach (int step in new[] { 10, 17, 33 })
                for (int mask=0; mask<4; mask++)
                for (int seed=0; seed<10; seed++)
                {
                    var t = study.Start(method);
                    Side result = Side.None;
                    long first = -1;
                    bool interrupted = false;
                    foreach (var frame in Trace(c,step,mask,seed))
                    {
                        var obs = t.Step(frame);
                        frames++;
                        if (obs.Pair.Valid)
                        {
                            valid++;
                            bool l = obs.Pair.L.Status==Status.Partial, r = obs.Pair.R.Status==Status.Partial;
                            if (l || r) partial++;
                            if (l && r) both++;
                            else if (l) leftOnly++;
                            else if (r) rightOnly++;
                            if (first<0 && obs.Pair.Peak>=60) first=frame.Ms;
                        }
                        else interrupted=true;
                        if (obs.Candidate == Side.None) continue;
                        Require(first>=0 && result==Side.None && obs.Phase==Phase.Closing, "one causal candidate");
                        result=obs.Candidate;
                        if (result==c.Intent) delays.Add(frame.Ms-first);
                    }
                    if (c.Intent==Side.None)
                    {
                        if (result!=Side.None) negative++;
                    }
                    else if (result==c.Intent) resolved++;
                    else if (result!=Side.None) wrong++;
                    else if (interrupted) unknown++;
                    else missed++;

                    if (method==Method.Personal)
                    {
                        Side expected=c.Name is "left" or "right" or "soft-left" ? c.Intent : Side.None;
                        Require(result==expected, $"personal {c.Name} {step}/{mask}/{seed} got {result}");
                    }
                }
                Console.WriteLine($"TRACE {method} {c.Name} n=120 hit={resolved} wrong={wrong} gap={unknown} abstain={missed} false={negative}");
                hits+=resolved; errors+=wrong; pending+=unknown; none+=missed; falseVotes+=negative;
            }
            Require(errors==0 && hits+errors+pending+none==600, "accounting and direction");
            Require(method==Method.ThreeOnly ? partial==0 && valid<frames : valid==frames && partial>0,
                "pair coverage");
            Require(leftOnly+rightOnly+both==partial, "partial accounting");
            Console.WriteLine($"PARTIAL {method} onlyL={leftOnly} onlyR={rightOnly} both={both}");
            delays.Sort();
            Console.WriteLine($"TOTAL {method} pairs={valid}/{frames} partial={partial} hit={hits}/600 wrong={errors} gap={pending} abstain={none} false={falseVotes}/600 firstMs={delays[0]}/{delays[delays.Count/2]}/{delays[^1]}");
        }
    }

    private static void Limits()
    {
        // Identical prefixes: an eventual bilateral closure cannot be predicted.
        var study = new DirectionStudy(Rest(), Reference());
        var trial = study.Start(Method.Personal);
        trial.Step(At(0,0,0));
        var candidate = Hold(91,60,6).Select(f=>trial.Step(f).Candidate).ToArray();
        Require(candidate.Count(c=>c==Side.Left)==1, "delayed follower prefix");
        var later = trial.Step(At(119,95,96));
        Require(later.Candidate==Side.None, "no second candidate");
        Console.WriteLine("LIMIT delayed bilateral: prefix 91/60 through 102ms gives Left before both close at 119ms.");
    }

    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        if (args is ["--personal"]) return PersonalChecks.Run();
        if (args is ["--reliability"]) return LocalReliability.Run();
        if (args is ["--unprompted"]) return UnpromptedChecks.Run();
        if (args is ["--early-coverage"]) return EarlyCoverage.Run();
        if (args is ["--early-diagnostics"]) return EarlyDiagnosticChecks.Run();
        if (args is ["--early-strategies"]) return EarlyStrategyChecks.Run();
        if (args is ["--lid-profile"]) return LidProfileChecks.Run();
        if (args is ["--evidence", var root]) return EyeEvidence.Run(root);
        if (args.Length!=0) return 2;
        Console.WriteLine("T10-3D synthetic projections only. No real signals, camera, inference or key output.");
        Geometry();
        Timing();
        Compare();
        Limits();
        Ambiguity.CompareWaits();
        Console.WriteLine("T10-3F synthetic early direction study");
        EarlyChecks.Run();
        EarlyMatrix.Run();
        Console.WriteLine("T10-3J synthetic right-eye timing and missing projections");
        RightChecks.Run();
        RightMatrix.Run();
        Console.WriteLine("T10-3P synthetic early bilateral differences, no observer or output");
        OnsetChecks.Run();
        OnsetMatrix.Run();
        Console.WriteLine("PASS offline");
        return 0;
    }
}
