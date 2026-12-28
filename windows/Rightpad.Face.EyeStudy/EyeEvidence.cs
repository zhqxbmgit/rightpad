using System.Security.Cryptography;
using System.Text;
using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

// Opt-in reproduction using fixed, local, numeric artifacts. No model or image loader.
internal static class EyeEvidence
{
    internal static int Run(string root)
    {
        string[] Read(string task, string file, string expected)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, "test-results", task, "evidence", file));
            var digest = Convert.ToHexString(SHA256.HashData(bytes));
            Require(digest == expected, "Unexpected historical input " + file);
            Console.WriteLine($"P_INPUT {task} {file} sha256={digest}");
            return Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        }

        JointSummaries("3E", Read("20261215-231448-425-face-t10-3e-r3", "eyejoint-view.log",
            "1648F59638928E92D1B9B8B688D74CBFB8C91B1986477D6AEF568EFF88B7153D"));
        JointSummaries("3G", Read("20261216-003043-633-face-t10-3g-r3", "eyeparallel-view.log",
            "011863B96B951B624A93FFD1618CF0F43462E7DBCFAF0E80780AF10C57005C4B"));
        JointSummaries("3I", Read("20261216-130649-201-face-t10-3i-i3", "eyeparallel-view.log",
            "8B6B78501516F090A24881276AE9193E3B017412F1D63761CC3F6996419FAA50"));
        JointSummaries("3K", Read("20261216-133342-606-face-t10-3k-r4", "eyeparallel-view.log",
            "B46AA6371C8F6D9F1E18B4F1B1135570B11FA934156446F9179CFF094A7897A4"));
        Summaries(Read("20261216-153055-211-face-t10-3o-r4", "eyeguide-view.log",
            "BB08F1D121E2275122C6C882EE924E9D9602B9F9EC7C21A867BDE7D313330446"));
        SyntheticReplay(Read("20261216-141811-925-face-t10-3n-r2", "video.csv",
            "519718E591CEF589EFCFF448F0D77DD714D862C7AE9ED3F03A674B12C5C6A919"));
        OnsetMatrix.MeasureCost();
        Console.WriteLine("PASS evidence");
        return 0;
    }

    private sealed record Window(string Block, int Start, int Frames, int Pairs, double Gap,
        double Blink, double Squint, double Cnn, double Intel);

    private static string Field(string row, string key) =>
        row.Split(' ').Single(x => x.StartsWith(key + "=", StringComparison.Ordinal))[(key.Length + 1)..];

    private static Window Parse(string row)
    {
        double Difference(string key)
        {
            var parts = Field(row, key).Split(',', '/');
            return double.Parse(parts[0]) - double.Parse(parts[1]);
        }
        return new(row.Split(' ')[1], int.Parse(Field(row, "startMs")), int.Parse(Field(row, "n")),
            int.Parse(Field(row, "closure").Split('/')[1]), Difference("closure"),
            100 * Difference("blink"), 100 * Difference("squint"), 100 * Difference("blinkcnn"), 100 * Difference("intel"));
    }

    private static void JointSummaries(string session, string[] rows)
    {
        string block = "";
        int start = -1;
        List<Window> data = [];
        foreach (string line in rows)
        {
            if (line.StartsWith("JOINT_BLOCK ")) block = line.Split(' ')[1];
            if (line.StartsWith("JOINT_PULSE ")) start = int.Parse(Field(line, "startMs"));
            if (!line.StartsWith("  riseOrHold ") || block == "rest") continue;
            string means = Field(line, "meanDiffBlinkSquintClosure");
            int[] counts = Field(line, "joint").Split('/').Select(int.Parse).ToArray();
            double[] x = means == "?" ? [double.NaN, double.NaN, double.NaN] : means.Split(',').Select(double.Parse).ToArray();
            data.Add(new(block, start, counts[1], counts[0], x[2], x[0], x[1], double.NaN, double.NaN));
        }
        var peaks = rows.Where(x => x.StartsWith("MOTION left") && x.Contains(" score "))
            .Select(x => Field(x, "maxLeadLR").Split(',')[0]).ToArray();
        Require(peaks.Length == 2 && data.Count > 0, "historical coverage");
        Console.WriteLine($"P_OLD {session} leftPromptPeakScores={string.Join('/', peaks)} riseOrHold={data.Count}");
        Contrast(session, data, false);
    }

    // Unlike the older joint stages, the 3O means can have different denominators.
    // Only compare those rows when both channels have all pairs.
    private static void Contrast(string session, IEnumerable<Window> windows, bool needFull)
    {
        var all = windows.ToArray();
        var eligible = all.Where(x => x.Pairs >= 2 && (!needFull || x.Pairs == x.Frames)).ToArray();
        var reference = eligible.Where(x => x.Block == "natural").Select(x => (x.Gap, x.Squint, x.Blink)).ToArray();
        var center = NaturalCenter.Freeze(reference) ?? throw new InvalidDataException("No natural changes");
        var test = eligible.Where(x => x.Block != "natural").ToArray();
        Console.WriteLine($"P_CENTER {session} natural={reference.Length} compare={test.Length} excluded={all.Length-eligible.Length} gap={center.Gap:F3} squint={center.Squint:F2} blink={center.Blink:F2}");
        foreach (var source in OnsetStudy.RelativeChecks)
        {
            // No final sample is recoverable. This checks only the inequalities on means.
            var matches = test.Where(x => center.HasLead(x.Gap, Math.Sign(x.Gap)) &&
                center.Corroborates(source, Math.Sign(x.Gap), x.Squint, x.Blink)).ToArray();
            string Describe(Window x) => $"{x.Block}+{x.Start}={(x.Gap > 0 ? 'L' : 'R')}({x.Pairs}/{x.Frames})";
            Console.WriteLine($"P_CONTRAST {session} {source} n={matches.Length} {string.Join(' ', matches.Select(Describe))}");
        }
    }

    // Aggregate-only sensitivity check. No interpolation, fictitious frames or calls to Step.
    private static void Summaries(string[] rows)
    {
        var all = rows.Where(x => x.StartsWith("PAIRED ")).Select(Parse).ToArray();
        int changes = rows.Where(x => x.StartsWith("CHANGES blinkcnn ")).Sum(x => int.Parse(Field(x, "total")));
        Require(all.Length == 35 && changes == 45 && all.All(x => x.Frames == 10 && x.Pairs is >= 1 and <= 10),
            "summary coverage");
        Console.WriteLine($"P_WINDOWS changes={changes} retained={all.Length} missingWindows={changes - all.Length} complete={all.Count(x => x.Pairs == x.Frames)}");
        // Apply the same descriptive cut to every window before matching any prompt.
        var cut = all.Where(x => x.Pairs == x.Frames && Math.Abs(x.Gap) >= 20).ToArray();
        Console.WriteLine($"P_SCREEN allCompleteAbs20={cut.Length} otherIncompleteOver20={all.Count(x => x.Pairs < x.Frames && Math.Abs(x.Gap) >= 20)}");
        foreach (var x in all.Where(x => x.Pairs < x.Frames))
        {
            // The unknown pairs could have any signed difference in [-100, 100].
            double center = x.Gap * x.Pairs / x.Frames, error = (x.Frames - x.Pairs) * 100d / x.Frames;
            Console.WriteLine($"P_INCOMPLETE {x.Block} at={x.Start} n={x.Pairs} availableGap={x.Gap:F3} possibleRange={center-error:F3}/{center+error:F3}");
        }

        // Reproduce the *old descriptive grouping*, independent of measured side. Duration
        // is only available after recovery. It must never reach the streaming algorithm.
        var selected = new List<Window>();
        foreach (string block in new[] { "left1", "right1", "left2", "right2" })
        {
            var longest = rows.Where(x => x.StartsWith($"EVENT intel {block} ") && Field(x, "end") == "back")
                .Select(x => (Start: int.Parse(Field(x, "startMs")), Back: int.Parse(Field(x, "backMs"))))
                .MaxBy(x => x.Back - x.Start);
            var item = all.Single(x => x.Block == block && x.Start <= longest.Start && longest.Start < x.Start + 160);
            selected.Add(item);
            int faceStart = rows.Where(x => x.StartsWith($"EVENT blink {block} "))
                .Select(x => int.Parse(Field(x, "startMs"))).Single(t => t >= item.Start && t < longest.Back);
            Console.WriteLine($"P_MATCH {block} at={item.Start} intelDuration={longest.Back-longest.Start} deltaStartIntel={longest.Start-item.Start} deltaStartFace={faceStart-item.Start} gap={item.Gap:F3} mp={item.Blink:F1} cnn={item.Cnn:F1} intel={item.Intel:F1}");
        }
        var others = all.Except(selected).ToArray();
        Require(cut.ToHashSet().SetEquals(selected) && others.Length == 31, "reproduce descriptive grouping");
        void Compare(string name, Func<Window, double> value)
        {
            double Directional(Window x) => (x.Block.StartsWith("left") ? 1 : -1) * value(x);
            var largest = others.MaxBy(x => Math.Abs(value(x)))!;
            double weakest = selected.Min(Directional);
            double other = Math.Abs(value(largest));
            Console.WriteLine($"P_MARGIN {name} minSigned4={weakest:F3} maxAbs31={other:F3} separation={weakest-other:F3} peak={largest.Block}+{largest.Start} agreeAt5={selected.Count(x => Directional(x) >= 5)}/4");
        }
        Compare("Geometry", x => x.Gap);
        Compare("MediaPipe", x => x.Blink);
        Compare("BlinkCnn", x => x.Cnn);
        Compare("Intel", x => x.Intel);
        Contrast("3O", all, true);
        foreach (var model in new[] { "blink", "blinkcnn", "intel" })
        {
            var reference = rows.Single(x => x.StartsWith($"REFERENCE {model} "));
            double bias = 100 * (double.Parse(Field(reference, "L")) - double.Parse(Field(reference, "R")));
            Compare(model + "-relative", x => (model == "blink" ? x.Blink : model == "blinkcnn" ? x.Cnn : x.Intel) - bias);
        }
        Console.WriteLine("PASS retained means only, no personal frame replay or accuracy estimate");
    }

    // Recalculate geometry from raw projections, not labels or exported closure. As in
    // 3N, the first 1.25 s supplies a frozen rest reference. Score labels only afterwards.
    private static void SyntheticReplay(string[] csv)
    {
        string[] header = csv[0].Split(',');
        var rows = csv.Skip(1).Select(line => header.Zip(line.Split(',')).ToDictionary()).ToArray();
        Require(rows.Length == 585, "3N length");
        static Gaps Eye(Dictionary<string, string> r, string side) => new(double.Parse(r[side + "width"]),
            double.Parse(r[side + "a"]), double.Parse(r[side + "b"]), double.Parse(r[side + "c"]));
        var prep = new Aperture.Preparation();
        foreach (var r in rows.TakeWhile(r => long.Parse(r["us"]) < 1_250_000))
            prep.Add(Eye(r, "L"), Eye(r, "R"));
        Require(prep.Count == 75, "3N rest");
        var l = prep.Build(0);
        var right = prep.Build(1);
        var input = new List<OnsetFrame>();
        foreach (var r in rows)
        {
            var p = new Pair(l.Read(Eye(r, "L"), true), right.Read(Eye(r, "R"), true));
            Require(r["status"] == "ok" && r["group"] == "1" && p.Valid &&
                Math.Abs(p.L.Closure - double.Parse(r["Lclosure"])) < 1e-8 &&
                Math.Abs(p.R.Closure - double.Parse(r["Rclosure"])) < 1e-8, "3N geometry parity");
            EyeScores Scores(string name) => new(100 * double.Parse(r["L" + name]), 100 * double.Parse(r["R" + name]));
            input.Add(new(long.Parse(r["seq"]), long.Parse(r["us"]), (long)Math.Ceiling(1000 * double.Parse(r["ageMs"])),
                p, Scores("blink"), Scores("blinkcnn"), Scores("intel")));
        }
        // Only the last two open samples are used to arm after the reference is frozen.
        foreach (var source in OnsetStudy.AbsoluteChecks)
        foreach (int wait in new[] { 50, 80, 100, 120, 160 })
        {
            var trial = new OnsetStudy(source, wait);
            List<(long Seq, Side Side)> votes = [];
            int leads = 0;
            foreach (var f in input.Skip(prep.Count - 2))
            {
                var d = trial.Step(f);
                if (d.Lead != Side.None) leads++;
                if (d.Candidate != Side.None) votes.Add((f.Seq, d.Candidate));
            }
            var seen = new HashSet<(string Trial, Side Side)>();
            List<long> delays = [];
            foreach (var (seq, side) in votes)
            {
                int i = checked((int)seq - 1);
                var r = rows[i];
                string phase = r["phase"];
                Require(phase == (side == Side.Left ? "closed_image_right" : "closed_image_left") &&
                    seen.Add((r["trial"], side)), "synthetic side, quiet and uniqueness");
                int start = i;
                while (start > 0 && rows[start - 1]["phase"] == phase) start--;
                delays.Add(input[i].Us - input[start].Us);
            }
            Require(seen.Count == 6 && leads == 6, "3N synthetic transitions");
            Console.WriteLine($"P_3N source={source} wait={wait} leads={leads} votes={votes.Count}/6 firstUs={delays.Min()} lastUs={delays.Max()}");
        }
        Console.WriteLine("PASS 3N synthetic numeric replay and projection parity");
    }
}
