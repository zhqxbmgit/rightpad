using System.Globalization;
using Rightpad.Face.LightStudy;
using Rightpad.Face.Natural;

namespace Rightpad.Face.LightStudyNext;

internal enum Test { Band, Motion, A, B, C, B5, B7F, B7, V5F, V5, V7F, D, E, F }
internal readonly record struct Pair(double? L, double? R)
{
    internal bool Both => L.HasValue && R.HasValue;
    internal double? At(int side) => side == 0 ? L : R;
}
internal sealed record Sample(int Index, long Seq, long Capture, long Receipt, Pair Truth,
    Pair[] Values, bool OriginalWindow)
{
    internal Pair Get(Test t) => Values[(int)t];
    internal bool Follows(Sample p) => Seq == p.Seq + 1 && Capture - p.Capture is > 0 and <= 50_000 &&
        Receipt >= p.Receipt && Receipt - Capture is >= 0 and < 100_000 && p.Receipt - p.Capture is >= 0 and < 100_000;
}

internal static class Program
{
    internal static readonly Test[] All = Enum.GetValues<Test>();
    internal static string F(double? n) => n?.ToString("0.######", CultureInfo.InvariantCulture) ?? "";
    internal static StreamWriter Csv(string name, string header)
    {
        var f = new StreamWriter(new FileStream(name + ".csv", FileMode.CreateNew, FileAccess.Write));
        f.WriteLine(header);
        return f;
    }
    internal static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Check(args is ["--audit" or "--develop" or "--preflight" or "--full"] &&
            new DirectoryInfo(Environment.CurrentDirectory) is { Name: "synthetic", Parent.Name: "evidence" } &&
            !Directory.EnumerateFileSystemEntries(".").Any(), "Use Test-FaceLightStudyNext in a new task");
        if (args[0] != "--develop") Audit();
        if (args[0] != "--audit") Run(false);
        if (args[0] == "--full") Run(true);
        if (args[0] != "--audit") Timing.Run();
        Console.WriteLine("PASS LightStudyNext generated pixels only");
    }

    private static void Run(bool holdout)
    {
        var generator = new Scenes(holdout);
        string label = holdout ? "holdout" : "develop";
        using var report = new Report(label);
        Sample[]? twin = null;
        int count = 0;
        foreach (var trial in Trial.All(holdout))
        {
            var samples = new Sample[Trial.Frames];
            var motion = new TailMotion(true);
            for (int i = 0; i < samples.Length; i++)
            {
                var frame = generator.Draw(trial, i);
                var s = samples[i] = Measure(generator.Pixels, frame, i, motion);
                if (trial.Group == "twin")
                    Check(twin != null && twin[i].Values.SequenceEqual(s.Values) &&
                        twin[i].OriginalWindow == s.OriginalWindow, "ambiguous twin");
                if (trial.Group == "gap")
                {
                    if (i is 6 or 23) Check(s.Values.All(v => !v.Both) && !s.OriginalWindow, "invalid pair");
                    if (i is 14 or 24) Check(!s.Follows(samples[i-1]) && !s.OriginalWindow, "broken sequence");
                }
                count++;
                if ((i & 7) == 7) Thread.Sleep(2);
            }
            if (trial.Group == "low" && trial.Name == "Left-L") twin = samples;
            report.Record(trial.Group,trial.Name,trial.Move == Move.Still,samples);
        }
        Check(count == 91*Trial.Frames, "scene count");
        Console.WriteLine($"PASS {label}: {count} frames, gaps and indistinguishable twin checked");
    }

    internal static Guard GuardFor(Test t) => t switch
    {
        Test.D => Guard.None, Test.E => Guard.Absolute, Test.F => Guard.Relative,
        _ => throw new ArgumentOutOfRangeException(nameof(t))
    };

    // The probe only exposes the already-trimmed central count and flank check.
    // V means A's veto on each gradient pair, F means a matching flank is required.
    internal static double?[] Eye(ReadOnlySpan<byte> pixels, EyeSite? site, Axis axis)
    {
        double?[] v = new double?[All.Length];
        for (int i = 0; i <= (int)Test.C; i++)
            v[i] = Comparison.Read((Pathway)i, pixels, site, axis).Value;
        var b = FactorProbe.Measure(pixels, site, axis, Method.GradientPair, out int nb, out bool fb);
        var c = FactorProbe.Measure(pixels, site, axis, Method.CenterAgreement, out int nc, out bool fc);
        double? b5 = b.Center?.Height, v5 = c.Center?.Height;
        Check(v[(int)Test.B] == (fb ? b5 : null) && v[(int)Test.C] == (nc >= 7 ? v5 : null), "factor parity");
        v[(int)Test.B5] = b5;
        v[(int)Test.B7F] = nb >= 7 && fb ? b5 : null;
        v[(int)Test.B7] = nb >= 7 ? b5 : null;
        v[(int)Test.V5F] = fc ? v5 : null;
        v[(int)Test.V5] = v5;
        v[(int)Test.V7F] = nc >= 7 && fc ? v5 : null;
        var d = ContourMeter.Measure(pixels,site,axis,GuardFor(Test.D));
        var e = ContourMeter.Measure(pixels,site,axis,GuardFor(Test.E));
        var f = ContourMeter.Measure(pixels,site,axis,GuardFor(Test.F));
        Check(d.Height == null || d.Columns is >= 7 and <= 9, "contour support");
        Check(e.Height == null || d == e, "guard is a veto only");
        Check(f.Height == null || d == f, "relative guard is a veto only");
        v[(int)Test.D] = d.Height;
        v[(int)Test.E] = e.Height;
        v[(int)Test.F] = f.Height;
        return v;
    }

    internal static Sample Measure(byte[] raw, Picture frame, int i, TailMotion motion)
    {
        var (left, right, axis, seq, at, now) = frame;
        var window = motion.Observe(raw, Comparison.Original(left.Site), Comparison.Original(right.Site), at, now);
        var values = new Pair[All.Length];
        if (now - at is >= 0 and < 100_000)
        {
            var l = Eye(raw, left.Site, axis);
            var r = Eye(raw, right.Site, axis);
            for (int j = 0; j < All.Length; j++) values[j] = new(l[j], r[j]);
        }
        return new(i, seq, at, now, new(left.Target, right.Target), values, window.HasValue);
    }

    private static void Audit()
    {
        const string path = @"C:\rightpad-artifacts\test-results\20261226-face-lightstudy-r4\evidence\synthetic\";
        using var old = File.OpenText(path + "holdout-frames.csv");
        using var windows = File.OpenText(path + "holdout-original-window.csv");
        old.ReadLine();
        windows.ReadLine();
        var patterns = new Patterns(true);
        using var report = new Report("regression");
        int count = 0, extra = 0, withWindow = 0, dim = 0, streak = 0;
        foreach (var scene in Scene.Suite(true))
        {
            var run = new Sample[Scene.Frames];
            var motion = new TailMotion(true);
            for (int i = 0; i < run.Length; i++)
            {
                var pic = patterns.Draw(scene, i);
                var s = run[i] = Measure(patterns.Pixels, pic, i, motion);
                for (int side = 0; side < 2; side++)
                for (int method = 0; method < 5; method++)
                {
                    var line = old.ReadLine()!.Split(',');
                    Check(line[0] == scene.Group && line[1] == scene.Name && int.Parse(line[2]) == i &&
                        long.Parse(line[3]) == s.Seq && long.Parse(line[4]) == s.Capture && long.Parse(line[5]) == s.Receipt &&
                        line[6] == (side == 0 ? "L" : "R") && line[7] == ((Test)method).ToString() &&
                        line[8] == F(s.Truth.At(side)) && line[11] == F(s.Values[method].At(side)), "r4 observation");
                }
                var w = windows.ReadLine()!.Split(',');
                Check(w[0] == scene.Group && w[1] == scene.Name && int.Parse(w[2]) == i &&
                    (w[3].Length != 0) == s.OriginalWindow, "r4 window");
                if (s.Truth.Both && s.Get(Test.C).Both && !s.Get(Test.Band).Both)
                {
                    extra++;
                    if (s.OriginalWindow) withWindow++;
                }
                count++;
                if ((i & 7) == 7) Thread.Sleep(2);
            }
            report.Record(scene.Group, scene.Name, scene.Move == ActionShape.Still, run);
            if (scene.Group == "dimStress")
            {
                int n = 0;
                foreach (var s in run)
                {
                    if (s.Get(Test.C).Both) { dim++; if (++n >= 4) streak++; }
                    else n = 0;
                }
            }
        }
        Check(old.EndOfStream && windows.EndOfStream && count == 3328 && extra == 797 && withWindow == 0 &&
            dim == 30 && streak == 1, "r4 paired totals");
        Console.WriteLine($"PASS r4 exact 33280 rounded scalar observations, {count} motion window flags, C extras={extra}, overlap={withWindow}, dimStress={dim}, four={streak}");
    }
}
