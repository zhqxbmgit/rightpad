using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// Order original pairs for inspection. There is no classification here.
// Neither a quiet fellow eye nor a second agreeing frame is required.
internal static class CandidatePicker
{
    internal const int PageSize = 3;
    private const int Limit = 2 * PageSize;

    internal static int[] Rank(List<(Ticket Key, float[] Pair)> frames, bool[] gapBefore,
        int first, int back, Intent prompt)
    {
        using var images = new Appearance(frames.Count);
        images.Measure(frames, first);
        int side = prompt == Intent.Left ? 0 : 1;
        Span<double> weight = stackalloc double[back];
        var result = new List<int>(Limit);
        try
        {
            // A modest preference for changes on the prompted side. A blink
            // or a single sharp movement can still appear as an alternative.
            for (int i = first; i < back; i++)
            {
                var target = images.Read(i, side);
                var other = images.Read(i, 1-side);
                double primary = target.Amount + .08*target.Reach;
                double fellow = other.Amount + .08*other.Reach;
                weight[i] = primary + .12*fellow + .85*Math.Max(0, primary-fellow);
            }
            while (result.Count < Limit)
            {
                double best = 0;
                int chosen = -1;
                for (int i = first; i < back; i++)
                {
                    double change = weight[i];
                    if (change <= 0 || result.Contains(i)) continue;
                    double neighbour = 0;
                    if (i > first && !gapBefore[i]) neighbour = weight[i-1];
                    if (i+1 < back && !gapBefore[i+1]) neighbour = Math.Max(neighbour, weight[i+1]);
                    double novelty = 1, separation = 1;
                    foreach (int j in result)
                    {
                        double different = images.Between(i,j).Peak;
                        novelty = Math.Min(novelty, different / Math.Max(change, weight[j]));
                        long apart = Math.Abs(frames[i].Key.ArrivalUs - frames[j].Key.ArrivalUs);
                        separation = Math.Min(separation, apart / 350_000d);
                    }
                    // Avoid a page of near-identical views of the same instant.
                    if (novelty < .075) continue;
                    double score = (change + .2*Math.Min(change, neighbour)) *
                        (.15 + .85*novelty) * (.55 + .45*separation);
                    if (score > best) { chosen = i; best = score; }
                }
                if (chosen < 0) break;
                result.Add(chosen);
            }
            return result.ToArray();
        }
        finally { weight.Clear(); }
    }
}
