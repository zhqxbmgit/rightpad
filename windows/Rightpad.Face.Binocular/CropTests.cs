using System.Diagnostics;

namespace Rightpad.Face.Binocular;

internal static partial class Checks
{
    private static Timings CropTests(CpuModel model)
    {
        using var fixture = new Patterns();
        Scene center = Scene.Make(42) with { X = 1919.5, Y = 1079.5, Width = 140, Tilt = 0,
            Gaze = 0, Aperture = 1, LeftLight = 1, RightLight = .48, Mirror = false };
        var key = Example.Key(5);
        var left = new Lids(.02, .63);
        var right = new Lids(.61, .02);
        var pair = fixture.Pair(center, left);
        const int pupil = 31 * EyeCrop.Width + 64;
        Require(pair[pupil] > -.5 && pair[pupil + EyeCrop.Size] < -1.5, "Anatomical crop order");
        Require(pair[7 * EyeCrop.Width + 64] < -1, "Brow must remain above pupil");
        var mirror = fixture.Pair(center with { Mirror = true }, left);
        Require(pair.Zip(mirror, (a, b) => Math.Abs(a - b)).Max() < .0001, "Mirror undone once");
        var swapped = center with { LeftLight = .48, RightLight = 1 };
        var darker = fixture.Pair(swapped, left);
        Require(Change.Between(pair, darker).Peak < .05, "Separate light normalization");
        Array.Clear(darker);
        Array.Clear(mirror);

        var sites = fixture.Draw(center, left, key);
        Require(Math.Abs(sites.Left.A.X - (959.5 + 70 * .62)) < .001 &&
            Math.Abs(sites.Left.A.Y - 539.5) < .001 && sites.Right.A.X < 959.5, "Preview projection");
        var reversed = sites with { Left = new(sites.Left.B, sites.Left.A) };
        Require(fixture.Consume(reversed, key.ArrivalUs + 99_999, pair), "Endpoint order");
        Require(!fixture.Consume(sites, key.ArrivalUs, pair) && Zero(pair), "No slot reuse");
        void Reject(Location invalid, long? now = null)
        {
            fixture.Draw(center, left, key);
            Array.Fill(pair, 1f);
            Require(!fixture.Consume(invalid, now ?? key.ArrivalUs, pair) && Zero(pair), "Invalid crop " + invalid);
        }

        Reject(sites with { Key = key with { Run = 2 } });
        Reject(sites with { Key = key with { Slot = 0 } });
        Reject(sites with { Key = key with { Capture = 1 } });
        Reject(sites with { Key = key with { ArrivalUs = 100 } });
        Reject(sites with { Key = key with { Source = 1 } });
        Reject(sites with { Left = sites.Right, Right = sites.Left });
        Reject(sites with { Left = sites.Right });
        Reject(sites with { Angle = 0 });
        Reject(sites with { Angle = 22 });
        Reject(sites with { MirroredPreview = true });
        Reject(sites with { SingleFace = false });
        Reject(sites with { BothReliable = false });
        Reject(sites with { Right = default });
        Reject(sites with { Right = new(new(double.NaN, 500), sites.Right.B) });
        Reject(sites with { Right = new(new(-1, 40), new(69, 40)) });
        Reject(sites with { Right = new(new(30, 12), new(100, 12)), Left = new(new(200, 12), new(270, 12)) });
        Reject(sites, key.ArrivalUs - 1);
        Reject(sites, key.ArrivalUs + 100_000);
        Require(!EyeCrop.TryPair(new(key, ReadOnlySpan<byte>.Empty, false), sites, key.ArrivalUs, pair),
            "Truncated raster");
        Require(!EyeCrop.TryPair(new(key, new byte[EyeCrop.Bytes], false), sites, key.ArrivalUs, pair)
            && Zero(pair), "Blank raster");

        // The renderer is excluded from this timing. Crop, check, inference and decision are included.
        var cases = new (Lids Pose, Evidence Expected)[] {
            (Lids.Open, Evidence.Rest), (right, Evidence.Right), (left, Evidence.Left), (Lids.Blink, Evidence.Veto)
        };
        var times = new double[200];
        var latch = new Lamps(1);
        for (int i = 0; i < times.Length; i++)
        {
            var (pose, expected) = cases[i % cases.Length];
            var scene = Scene.Make(781 + i / 4) with { Mirror = (i / 4 & 1) == 0 };
            Ticket frame = Example.Key(i);
            Location measured = fixture.Draw(scene, pose, frame);
            long tick = Stopwatch.GetTimestamp();
            bool ok = fixture.Consume(measured, frame.ArrivalUs, pair);
            Evidence actual = ok ? model.Predict(pair).Decide() : Evidence.Missing;
            times[i] = Stopwatch.GetElapsedTime(tick).TotalMilliseconds;
            Require(actual == expected, $"Pose {i} {expected} got {actual}");
            Light light = latch.Receive(frame, frame.ArrivalUs + 1000, actual);
            Require(light.Side == Intent.None, "No action without two relaxed frames");
        }
        Array.Clear(pair);
        fixture.Dispose();
        Require(fixture.Cleared, "4K release");
        var summary = Summary(times);
        Console.WriteLine($"PASS geometry, held slot, mirror, dark side and following eye. Crop + CPU {summary}");
        return summary;
    }

    private static bool Zero(float[] values) => values.AsSpan().IndexOfAnyExcept(0f) < 0;
}
