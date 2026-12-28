using System.Diagnostics;
using System.Globalization;
using Rightpad.Face.Natural;

namespace Rightpad.Face.LightStudy;

internal static class Program
{
    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args is not ["--offline" or "--development"] ||
            new DirectoryInfo(Environment.CurrentDirectory) is not { Name: "synthetic", Parent.Name: "evidence" } ||
            Directory.EnumerateFileSystemEntries(".").Any())
            throw new InvalidOperationException("Use tools/Test-FaceLightStudy.ps1 in a fresh task");
        Checks.Run();
        Evaluation.Run(false);
        if (args[0] == "--offline") Evaluation.Run(true);
        Benchmark();
        Console.WriteLine("PASS LightStudy synthetic only");
    }

    private static void Benchmark()
    {
        var generator = new Patterns(false);
        const int runs = 600;
        var samples = new double[runs];
        using var output = new StreamWriter(new FileStream("performance.csv", FileMode.CreateNew, FileAccess.Write));
        output.WriteLine("scene,path,frames,meanUs,p50Us,p95Us,p99Us,maxUs,allocatedBytes,checksum");
        foreach (var scene in new[] { new Scene("bench", "normal", Width: 240),
            new Scene("bench", "dim", Left: .145, Right: .26, Width: 240),
            new Scene("bench", "wide", Width: 384, Noise: 7) })
        {
            var frame = generator.Draw(scene, 3);
            foreach (var method in Enum.GetValues<Pathway>())
            {
                double Once() => (Comparison.Read(method, generator.Pixels, frame.Left.Site, frame.Axis).Value ?? -1) +
                                 (Comparison.Read(method, generator.Pixels, frame.Right.Site, frame.Axis).Value ?? -1);
                double sum = 0;
                for (int i = 0; i < 128; i++) sum += Once();
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < runs; i++)
                {
                    long begin = Stopwatch.GetTimestamp();
                    sum += Once();
                    samples[i] = (Stopwatch.GetTimestamp() - begin) * (1e6 / Stopwatch.Frequency);
                }
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                Array.Sort(samples);
                double P(double p) => Evaluation.Percentile(samples, p);
                string line = $"{scene.Name},{method},{runs},{samples.Average():F3},{P(.5):F3},{P(.95):F3},{P(.99):F3},{samples[^1]:F3},{allocated},{sum:F4}";
                output.WriteLine(line);
                Console.WriteLine(line);
                Thread.Sleep(8);
            }
        }
    }
}

internal static class Checks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException(label);
        Console.WriteLine("PASS " + label);
    }

    internal static void Run()
    {
        var raw = new byte[UhdSlots.Bytes];
        EyeSite site = new(1900, 1000, 200, true);
        var original = Comparison.Original(site);
        Axis axis = new(1, 0);
        void Paint(int level, int contrast, bool highlight = false, bool mask = false)
        {
            for (int y = -60; y <= 60; y++)
            for (int x = -80; x <= 80; x++)
            {
                int pixel = ((y + 1000) * 3840 + x + 1900) * 4;
                int value = Math.Abs(y) <= 10 && !(mask && x < -21) ? level - contrast : level;
                if (highlight && y is >= 17 and <= 21) value = level + 50;
                raw[pixel] = raw[pixel + 1] = raw[pixel + 2] = (byte)value;
            }
        }
        double? Band() => TailPixels.Measure(raw, 1900, 1000, 1, 0, 200);
        TailMotion.Profile? Profile(bool left = true, bool partial = true) =>
            TailMotion.Measure(raw, original, 1, 0, left, partial);
        foreach (var (level, contrast, band, motion) in new[]
        {
            (23, 17, false, false), (24, 13, false, false), (24, 14, true, true),
            (104, 14, true, true), (105, 14, true, false), (105, 15, true, true)
        })
        {
            Paint(level, contrast);
            Check(Band().HasValue == band && Profile().HasValue == motion, $"original level={level} contrast={contrast}");
        }
        Paint(124, 60);
        Check(Band() == 10.5 && Profile()?.Center == new TailMotion.Edges(-5, 5), "21 samples vs 20 center span");
        Paint(124, 60, true);
        Check(Band() == 10.5 && Profile()?.Center.Bottom == 10.5, "separated 5-row highlight shifts lower edge by 11px");
        Paint(124, 60, mask: true);
        Check(Profile()?.Mask == 6 && Profile(false)?.Mask == 3 && Profile(true, false) == null,
            "partial nasal/temporal masks and strict rejection");
        Check((Profile()!.Value.Mask & Profile(false)!.Value.Mask) == 2, "two per side can leave only one common region");
        var (sin, cos) = Math.SinCos(-22 * Math.PI / 180);
        var pos = TailPixels.Site(1111, 575, 200, sin, cos);
        Check(Math.Abs(959.5 + ((pos.X - 1919.5) * cos - (pos.Y - 1079.5) * sin) / 2 - 1111) < 1e-8 &&
              Math.Abs(539.5 + ((pos.X - 1919.5) * sin + (pos.Y - 1079.5) * cos) / 2 - 575) < 1e-8, "pixel center round trip");
        foreach (var method in Enum.GetValues<Method>())
        {
            Measurement Read() => LightMeter.Measure(raw, site, axis, method);
            Check(Read().Mask == 6 && LightMeter.Measure(raw, site with { ModelLeft = false }, axis, method).Mask == 3,
                method + " side mapping");
            Paint(17, 10);
            Check(Math.Abs((Read().Height ?? 0) - 10.5) < .4 && Band() == null && Profile() == null, method + " dim evidence");
            var before = Read();
            Paint(85, 50);
            Check(Math.Abs((Read().Height ?? 0) - before.Height!.Value) < .01, method + " uniform gain");
            Paint(120, 0);
            Check(Read().Height == null, method + " no contrast");
            Paint(0, 0);
            Check(Read().Height == null, method + " black");
            Paint(255, 0);
            Check(Read().Height == null, method + " saturated");
            Check(LightMeter.Measure(raw, null, axis, method).Status == Failure.Missing &&
                LightMeter.Measure(raw, site with { X = 2 }, axis, method).Status == Failure.Bounds &&
                LightMeter.Measure(raw, site with { Width = 385 }, axis, method).Status == Failure.InvalidGeometry &&
                LightMeter.Measure(raw, site with { X = double.NaN }, axis, method).Status == Failure.InvalidGeometry &&
                LightMeter.Measure(raw, site, default, method).Status == Failure.InvalidGeometry &&
                LightMeter.Measure(raw.AsSpan(1), site, axis, method).Status == Failure.InvalidGeometry,
                method + " missing, bounds, width, NaN, axis, stride");
            Paint(124, 60, mask: true);
        }
        var clock = new ConsecutiveChange();
        Check(clock.Step(1, 1, 1, 20) == null && clock.Step(2, 50_001, 50_001, 16) == 4 &&
            clock.Step(3, 100_002, 100_002, 12) == null && clock.Step(4, 120_002, 120_002, null) == null &&
            clock.Step(5, 140_002, 140_002, 12) == null && clock.Step(6, 160_002, 160_002, 13) == -1 &&
            clock.Step(8, 180_002, 180_002, 11) == null && clock.Step(8, 180_002, 180_002, 11) == null &&
            clock.Step(9, 200_002, 200_002, 14) == null && clock.Step(10, 220_002, 320_002, 14) == null &&
            clock.Step(11, 240_002, 240_002, 20) == null && clock.Step(12, 260_002, 310_002, 17) == null &&
            clock.Step(13, 280_002, 321_002, 13) == null && clock.Step(14, 300_002, 322_002, 12) == 1,
            "continuity, 50/100ms, duplicate, dropout, receipt reversal after stale, gap and recovery");
        clock.Reset();
        Check(clock.Step(1, 1, 1, 20) == null && clock.Step(2, 2, 2, 18) == 2, "independent restart");
        var history = new TailMotion(allowPartial: true);
        var rightSite = original with { X = 1500 };
        Paint(124, 60);
        for (int y = 940; y <= 1060; y++)
            Buffer.BlockCopy(raw, (y * 3840 + 1820) * 4, raw, (y * 3840 + 1420) * 4, 161 * 4);
        TailMotion.Result? Push(long t, bool gap = false) =>
            history.Observe(raw, gap ? default : original, rightSite, t, t + 1_000);
        Check(Push(10_000) == null && Push(35_000) == null && Push(60_000)?.SpanMs == 50 &&
            Push(85_000, true) == null && Push(110_000) == null && Push(135_000) == null &&
            Push(160_000)?.SpanMs == 50 && Push(210_001) == null, "original motion warm-up, missing site, 50ms boundary");
    }
}
