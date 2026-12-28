using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Separate calibration period only. Keep one bounded, early mean per recovered
// change. A lost projection ends the usable prefix, never extends its duration.
internal sealed class ChangeReference
{
    private readonly List<(double Gap, double Squint, double Blink)> means = [];
    private readonly Dictionary<string,int> dropped = [];
    private int rest, pairs;
    private long start = -1, lastPair;
    private double gap, squint, blink, high;
    private bool sealedPrefix, bilateral, returning, frozen;
    private string? reject;
    internal int Count => means.Count;
    internal int Rejected(string name) => dropped.GetValueOrDefault(name);
    internal string Reasons => string.Join(',', dropped.Select(x => $"{x.Key}:{x.Value}"));

    private void End(string? reason = null)
    {
        if (start < 0) return;
        reason ??= reject ?? (pairs < 2 || lastPair - start < 12_000 ? "short" :
            !bilateral ? "weak" : Count >= 64 ? "overflow" : null);
        if (reason != null) dropped[reason] = Rejected(reason) + 1;
        else means.Add((gap / pairs, squint / pairs, blink / pairs));
        start = -1;
        pairs = 0;
        gap = squint = blink = high = 0;
        sealedPrefix = bilateral = returning = false;
        reject = null;
    }

    private static bool Projected(Measurement m) => m.Quality.Axis && m.Quality.Over == 0 &&
        m.Quality.Missing == 0 && (m.Valid || (m.Status == Status.Insufficient && m.Quality.Negative != 0));

    internal void Observe(OnsetFrame f, bool interrupted)
    {
        if (frozen) throw new InvalidOperationException("Frozen natural reference");
        var p = f.Eyes;
        if (interrupted || f.MediaPipe is not { Valid: true } b || f.Squint is not { Valid: true } q ||
            !Projected(p.L) || !Projected(p.R))
        {
            End(interrupted ? "gap" : "invalid");
            rest = 0;
            return;
        }
        bool full = p.L.Status == Status.Full && p.R.Status == Status.Full;
        if (full && p.Relaxed && Math.Max(b.L, b.R) < 30)
        {
            if (++rest >= 2) End();
            else if (start >= 0 && f.Us - start > 500_000) reject ??= "long";
            return;
        }
        if (start < 0)
        {
            if (!full) { rest = 0; return; }
            if (p.Peak < 35)
            {
                if (rest < 2) rest = 0;
                return;
            }
            if (rest < 2) { rest = 0; return; }
            start = f.Us;
        }
        else if (rest == 1) reject ??= "unconfirmed";
        rest = 0;
        if (f.Us - start > 500_000) reject ??= "long";
        if (!full || f.Us - start >= 160_000) sealedPrefix = true;
        if (!p.Valid) return;
        if (high - p.Peak > 8) { sealedPrefix = true; returning = true; }
        if (returning && p.Peak >= high - 3) reject ??= "repeated";
        high = Math.Max(high, p.Peak);
        if (sealedPrefix) return;
        if (p.Peak >= 55 && Math.Min(p.L.Closure, p.R.Closure) >= 30 && Math.Max(b.L, b.R) >= 35)
            bilateral = true;
        gap += p.L.Closure - p.R.Closure;
        squint += q.Gap;
        blink += b.Gap;
        pairs++;
        lastPair = f.Us;
    }

    internal NaturalCenter? Freeze()
    {
        if (frozen) throw new InvalidOperationException("Repeated freeze");
        frozen = true;
        End("cut");
        return NaturalCenter.Freeze(means);
    }
}
