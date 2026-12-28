using System.Globalization;
using Rightpad.Face.Natural;

namespace Rightpad.Face.LightStudy;

internal sealed record Row(Scene Scene, int Index, long At, Pathway Method, bool Left, Truth Truth,
    Reading Result, double? Delta, double? Band)
{
    public double? Value => Result.Value;
    public double? Error => Value - Truth.Target;
    public bool Wrong => Math.Abs(Error ?? 0) > 2;
    public bool Static => Scene.Move == ActionShape.Still;
    public bool DarkSide => Left ? Scene.Left < Scene.Right : Scene.Right < Scene.Left;
}

internal static class Evaluation
{
    private static readonly Pathway[] Methods = Enum.GetValues<Pathway>();
    private static string F(double? n) => n?.ToString("0.######", CultureInfo.InvariantCulture) ?? "";
    private static string Ratio(int a, int n) => n == 0 ? "" : F(100d * a / n);
    private static string Mean(IEnumerable<double?> a) => F(a.Average());
    private static string Mae(IEnumerable<double?> a) => Mean(a.OfType<double>().Select(x => (double?)Math.Abs(x)));
    internal static double Percentile(double[] sorted, double p) => sorted[(int)Math.Ceiling(p * sorted.Length) - 1];
    private static string P95(IEnumerable<double?> values)
    {
        var x = values.OfType<double>().Select(Math.Abs).Order().ToArray();
        return x.Length == 0 ? "" : F(Percentile(x, .95));
    }
    private static StreamWriter Table(string name, string header)
    {
        var writer = new StreamWriter(new FileStream(name + ".csv", FileMode.CreateNew, FileAccess.Write));
        writer.WriteLine(header);
        return writer;
    }

    internal static void Run(bool holdout)
    {
        string prefix = holdout ? "holdout-" : "dev-";
        var patterns = new Patterns(holdout);
        var all = new List<Row>();
        using var actual = Table(prefix + "original-window", "group,scene,frame,historyMs,leftNet,rightNet,meanLead,leading");
        using var frames = Table(prefix + "frames",
            "group,scene,frame,seq,captureUs,receiptUs,side,path,targetPct,gain,estimatedWidth,valuePct,rawPct,deltaPct,mask,reason,support,background,roughness");
        foreach (var scene in Scene.Suite(holdout))
        {
            var streams = Enumerable.Range(0, Methods.Length * 2).Select(_ => new ConsecutiveChange()).ToArray();
            var window = new TailMotion(allowPartial: true);
            long priorReceipt = 0;
            for (int i = 0; i < Scene.Frames; i++)
            {
                var image = patterns.Draw(scene, i);
                var (l, r, axis, number, at, now) = image;
                if (now < at || now < priorReceipt) throw new InvalidDataException("fixture clock");
                priorReceipt = now;
                var motion = window.Observe(patterns.Pixels, Comparison.Original(l.Site), Comparison.Original(r.Site), at, now);
                actual.WriteLine($"{scene.Group},{scene.Name},{i},{F(motion?.SpanMs)},{F(motion?.Left.Travel.Net)},{F(motion?.Right.Travel.Net)},{F(motion?.MeanLead)},{motion?.Leading}");
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var truth = left ? l : r;
                    double? original = null;
                    foreach (var path in Methods)
                    {
                        var reading = now - at >= 100_000 ? new Reading(null, 0, "Late", null) :
                            Comparison.Read(path, patterns.Pixels, truth.Site, axis);
                        if (path == Pathway.Band) original = reading.Value;
                        double? delta = streams[2 * (int)path + side].Step(number, at, now, reading.Value);
                        var row = new Row(scene, i, at, path, left, truth, reading, delta, original);
                        if (reading.Value is {} v && !(v is > 0 and <= 40)) throw new InvalidDataException("invalid thickness");
                        if ((truth.Site == null || now - at >= 100_000) && (row.Value != null || delta != null))
                            throw new InvalidDataException("invented observation");
                        if (scene.Effect == Effect.Loss && i == 19 && delta.HasValue)
                            throw new InvalidDataException("bridged skipped requests");
                        all.Add(row);
                        frames.WriteLine($"{scene.Group},{scene.Name},{i},{number},{at},{now},{(left ? "L" : "R")},{path}," +
                            $"{F(truth.Target)},{F(truth.Gain)},{F(truth.Site?.Width)},{F(row.Value)},{F(reading.Raw)},{F(delta)}," +
                            $"{reading.Mask},{reading.Reason},{reading.Support},{F(reading.Background)},{F(reading.Roughness)}");
                    }
                }
                if (i % 8 == 7) Thread.Sleep(1);
            }
        }
        using var summary = Table(prefix + "summary",
            "group,path,total,valid,coveragePct,missingPct,maePP,p95AbsPP,biasPP,wrong,wrongOfValidPct,wrongOfTotalPct,commonBand,commonMaePP,bandCommonMaePP,extra,extraMaePP,extraWrong,lostBand,inner,center,outer,allRegions");
        using var cases = Table(prefix + "cases",
            "group,scene,side,path,n,valid,maePP,wrong,meanBiasPP,sdPP,rangePP,adjacent,p95StepPP,maxStepPP");
        using var delay = Table(prefix + "delay", "group,scene,side,path,trueIndex,firstIndex,delayMs,missing");
        using var recovery = Table(prefix + "recovery", "scene,side,path,lastGap,firstFresh,firstChange,bridged");
        foreach (var path in Methods)
        {
            var rows = all.Where(x => x.Method == path).ToArray();
            foreach (var group in rows.GroupBy(x => x.Scene.Group)) Summary(summary, group.Key, path, group.ToArray());
            Summary(summary, "darkSide", path, rows.Where(x => x.Scene.Group == "asymmetric" && x.DarkSide).ToArray());
            foreach (var group in rows.Where(x => x.Scene.Group == "asymmetric" && x.DarkSide).GroupBy(x => x.Truth.Gain))
                Summary(summary, "dim-" + group.Key, path, group.ToArray());
            foreach (var group in rows.GroupBy(x => (x.Scene, x.Left)))
                Sequence(cases, delay, recovery, group.ToArray());
            ComparePairs(prefix, path, rows);
        }
        Console.WriteLine($"PASS {prefix} {all.Count / (2 * Methods.Length)} frame pairs, {all.Count} side/path observations");
    }

    private static void Summary(StreamWriter writer, string group, Pathway method, Row[] rows)
    {
        var accepted = rows.Where(x => x.Value.HasValue).ToArray();
        var common = accepted.Where(x => x.Band.HasValue).ToArray();
        var extra = accepted.Where(x => !x.Band.HasValue).ToArray();
        int n = rows.Length, good = accepted.Length;
        bool negative = group == "absent";
        int wrong = negative ? good : accepted.Count(x => x.Wrong);
        int Count(int mask) => rows.Count(x => (x.Result.Mask & mask) == mask);
        writer.WriteLine($"{group},{method},{n},{good},{Ratio(good,n)},{Ratio(n-good,n)}," +
            $"{Mae(rows.Select(x => x.Error))},{P95(rows.Select(x => x.Error))},{Mean(rows.Select(x => x.Error))}," +
            $"{wrong},{Ratio(wrong,good)},{Ratio(wrong,n)},{common.Length},{Mae(common.Select(x => x.Error))}," +
            $"{Mae(common.Select(x => x.Band - x.Truth.Target))},{extra.Length},{Mae(extra.Select(x => x.Error))}," +
            $"{(negative ? extra.Length : extra.Count(x => x.Wrong))},{rows.Count(x => x.Band != null && x.Value == null)}," +
            $"{Count(1)},{Count(2)},{Count(4)},{Count(7)}");
    }

    private static void Sequence(StreamWriter cases, StreamWriter delay, StreamWriter recovery, Row[] a)
    {
        var row = a[0];
        var scene = row.Scene;
        string id = $"{scene.Name},{(row.Left ? "L" : "R")},{row.Method}";
        var values = a.Select(x => x.Value).OfType<double>().ToArray();
        var steps = a.Select(x => x.Delta).OfType<double>().Select(Math.Abs).ToArray();
        double? sd = null, range = null;
        if (row.Static && values.Length > 1)
        {
            double mu = values.Average();
            sd = Math.Sqrt(values.Average(x => (x - mu) * (x - mu)));
            range = values.Max() - values.Min();
        }
        int wrong = a.Count(x => x.Wrong || (x.Truth.Target == null && x.Value != null));
        cases.WriteLine($"{scene.Group},{id},{a.Length},{values.Length},{Mae(a.Select(x => x.Error))},{wrong}," +
            $"{Mean(a.Select(x => x.Error))},{F(sd)},{F(range)},{steps.Length},{P95(a.Select(x => x.Delta))},{F(steps.Length > 0 ? steps.Max() : null)}");

        if (scene.Group == "interrupt")
        {
            for (int i = 1; i < a.Length; i++)
            {
                if (a[i - 1].Value.HasValue || !a[i].Value.HasValue) continue;
                int j = i;
                while (j < a.Length && a[j].Value.HasValue && !a[j].Delta.HasValue) j++;
                if (j == a.Length || !a[j].Value.HasValue) j = -1;
                recovery.WriteLine($"{id},{i-1},{i},{F(j >= 0 ? j : null)},{a[i].Delta.HasValue}");
                if (a[i].Delta.HasValue) throw new InvalidDataException("carried value");
            }
            return;
        }
        if (row.Static || row.Truth.Target == null) return;
        // Compare the first observed crossing of 4 pp against the same
        // physical change. Only the contiguous prefix can generate this result.
        int target = Array.FindIndex(a, x => row.Truth.Target - x.Truth.Target >= 4);
        if (target < 0) return;
        int observed = -1;
        for (int i = 1; i < a.Length && a[i].Delta.HasValue; i++)
            if (row.Value - a[i].Value >= 4) { observed = i; break; }
        double? ms = observed < 0 ? null : (a[observed].At - a[target].At) / 1000d;
        delay.WriteLine($"{scene.Group},{id},{target},{observed},{F(ms)},{observed < 0}");
    }

    private static void ComparePairs(string prefix, Pathway p, Row[] rows)
    {
        using var output = Table(prefix + "pairs-" + p,
            "scene,both,expectedDirectional,measuredDirectional,reversed,ambiguous,equalMotionPairs,meanAbsFalseLeadPP,maxAbsFalseLeadPP,swappedComparable,swapMissingMismatch,swapMaxAbsPP,sameMotionCompared,sameMotionMissingMismatch,sameMotionMaxAbsPP");
        var groups = rows.Where(x => x.Scene.Group == "asymmetric").GroupBy(x => x.Scene.Name)
            .ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var (name, a) in groups)
        {
            var shape = a[0].Scene.Move;
            var opposite = shape switch { ActionShape.Follow => ActionShape.FollowRight,
                ActionShape.FollowRight => ActionShape.Follow, _ => shape };
            string partner = opposite + name[name.IndexOf('-')..^1] + (name.EndsWith('L') ? "R" : "L");
            var b = groups[partner];
            var changedLight = groups[name[..^1] + (name.EndsWith('L') ? "R" : "L")];
            int changedMissing = 0;
            var changed = new List<double>();
            int both = 0, expected = 0, measured = 0, reversed = 0, ambiguous = 0, mismatch = 0;
            var swap = new List<double>();
            var falseLead = new List<double>();
            bool contiguous = true;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i].Value is {} v && b[i ^ 1].Value is {} u) swap.Add(Math.Abs(v - u));
                else if (a[i].Value.HasValue != b[i ^ 1].Value.HasValue) mismatch++;
                if (a[i].Value is {} current && changedLight[i].Value is {} other) changed.Add(Math.Abs(current - other));
                else if (a[i].Value.HasValue != changedLight[i].Value.HasValue) changedMissing++;
                if (i % 2 != 0) continue;
                double? truth = (a[0].Truth.Target - a[i].Truth.Target) - (a[1].Truth.Target - a[i+1].Truth.Target);
                bool direction = Math.Abs(truth!.Value) >= 4;
                if (direction) expected++;
                bool valid = a[i].Value.HasValue && a[i+1].Value.HasValue;
                if (valid) both++;
                contiguous &= valid;
                if (!contiguous) continue;
                double lead = ((a[0].Value - a[i].Value) - (a[1].Value - a[i+1].Value))!.Value;
                if (direction)
                {
                    measured++;
                    if (Math.Abs(lead) < 1) ambiguous++;
                    else if (Math.Sign(lead) != Math.Sign(truth.Value)) reversed++;
                }
                else if (shape is ActionShape.Still or ActionShape.Blink) falseLead.Add(Math.Abs(lead));
            }
            output.WriteLine($"{name},{both},{expected},{measured},{reversed},{ambiguous},{falseLead.Count}," +
                $"{F(falseLead.Count > 0 ? falseLead.Average() : null)},{F(falseLead.Count > 0 ? falseLead.Max() : null)}," +
                $"{swap.Count},{mismatch},{F(swap.Count > 0 ? swap.Max() : null)}," +
                $"{changed.Count},{changedMissing},{F(changed.Count > 0 ? changed.Max() : null)}");
        }
    }
}
