using static Rightpad.Face.EyeStudy.Fixtures;
using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

// Two different endings for the very same prefix. Time is varied independently
// of sampling. The same test matrix is replayed at each observation duration.
internal static class Ambiguity
{
    private static IEnumerable<Frame> Trace(int step, int offset, int mask, bool mirror, int plateau, bool intentional)
    {
        int split = 100 + plateau;
        for (int t = offset, i = 0; t <= split + 270; t += step, i++)
        {
            double rise = Math.Min(t / 100d, 1);
            double main = 94 * rise, other = 60 * rise;
            if (t > split && !intentional)
                other += 34 * Math.Min(1, (t-split)/40d);
            double release = Math.Clamp(1 - (t-split-(intentional ? 0 : 120))/100d, 0, 1);
            if (mirror) (main, other) = (other, main);
            yield return Mask(At(t, main*release, other*release), mask, i);
        }
    }

    public static void CompareWaits()
    {
        var study = new DirectionStudy(Rest(), Reference());
        int previousHit=int.MaxValue, previousFalse=int.MaxValue;
        foreach (int wait in new[] { 70, 100, 130 })
        {
            int hit=0, falseVotes=0, pairs=0;
            List<long> latency = [];
            foreach (int step in new[] { 10, 17, 33 })
            foreach (int offset in new[] { 0, step/3, 2*step/3 })
            foreach (int mask in new[] { 0, 3 })
            foreach (bool mirror in new[] { false, true })
            for (int plateau=0; plateau<=160; plateau+=20)
            {
                pairs++;
                foreach (bool intentional in new[] { false,true })
                {
                    var trial = study.Start(Method.Personal, wait);
                    long first=-1;
                    bool seen=false;
                    foreach (var f in Trace(step,offset,mask,mirror,plateau,intentional))
                    {
                        var o = trial.Step(f);
                        Require(o.Pair.Valid, "stress measurement");
                        if (first<0 && o.Pair.Peak>=60) first=f.Ms;
                        if (o.Candidate==Side.None) continue;
                        Require(!seen && first>=0 && f.Ms-first>=wait &&
                            o.Candidate==(mirror ? Side.Right : Side.Left), "stress order or direction");
                        seen=true;
                        if (intentional) { hit++; latency.Add(f.Ms-first); }
                        else falseVotes++;
                    }
                }
            }
            Require(pairs==324 && hit>0 && falseVotes>0 && hit<previousHit && falseVotes<previousFalse,
                "longer observation trades sensitivity for fewer false votes");
            previousHit=hit;
            previousFalse=falseVotes;
            latency.Sort();
            Console.WriteLine($"STRESS waitMs={wait} intentional={hit}/{pairs} delayedBilateralFalse={falseVotes}/{pairs} medianMs={latency[latency.Count/2]}");
        }
    }
}
