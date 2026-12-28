using System;
using System.IO;

namespace Rightpad.Face.ExposureStudy;

internal static class RateChecks
{
    private static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidDataException("Rate fixture: " + name);
    }

    private static bool Near(double? actual, double expected) =>
        actual is double x && Math.Abs(x - expected) < 1e-6;

    private static void Reject<T>(Action test) where T : Exception
    {
        try { test(); }
        catch (T) { return; }
        throw new InvalidDataException("Rate fixture accepted invalid input");
    }

    internal static void Run()
    {
        static RateStudy Fifty() => new(50, 3840, 2160, 50, 1, 1000);
        foreach (int fps in new[] { 60, 50, 30 })
        {
            var rate = new RateStudy(fps, 3840, 2160, (uint)fps * 2, 2, 90000);
            for (int i = 0; i <= fps; i++)
                Require(rate.Add(long.MaxValue - TimeSpan.TicksPerSecond + i * TimeSpan.TicksPerSecond / fps,
                    i * 90000L / fps), "fresh");
            var r = rate.Finish();
            Require(r.RequestedFps == fps && r.Numerator == fps * 2 && r.Denominator == 2 &&
                Near(r.FormatHz, fps) && Near(r.FrameMs, 1000d / fps) && r.FreshFrames == fps + 1 &&
                r.Source.Intervals == fps && Near(r.Source.Hz, fps) && Near(r.Delivery.Hz, fps) &&
                r.Source.Gaps == 0 && r.Delivery.Gaps == 0, "UHD rate and clock units");
            Reject<InvalidOperationException>(() => rate.Add(0, 0));
            Reject<InvalidOperationException>(() => rate.Finish());
        }
        foreach (int fps in new[] { 60, 30 })
        {
            var r = new RateStudy(fps, 3840, 2160, (uint)fps * 1000, 1001, 1000).Finish();
            Require(r.RequestedFps == fps && Near(r.FormatHz, fps / 1.001) &&
                Near(r.FrameMs, 1001d / fps) && r.Source == default && r.Delivery == default,
                "fractional format retained without synthetic samples");
            Require(RateStudy.Matches(fps, 3840, 2160, (uint)fps * 999, 1000), "rounded fraction");
        }
        Reject<InvalidDataException>(() => new RateStudy(60, 3840, 2160, 30, 1, 1000));
        Reject<InvalidDataException>(() => new RateStudy(50, 3840, 2160, 50, 1, 0));
        Require(!RateStudy.Matches(60, 1920, 1080, 60, 1) &&
            !RateStudy.Matches(50, 3840, 2160, 50000, 1001) &&
            !RateStudy.Matches(30, 3840, 2160, 2999, 100) &&
            !RateStudy.Matches(30, 3840, 2160, 29, 1) &&
            !RateStudy.Matches(60, 3840, 2160, 0, 0) &&
            !RateStudy.Matches(60, 3840, 2160, 0, 1) &&
            !RateStudy.Matches(25, 3840, 2160, 25, 1), "fallback or invalid ratio");

        var patchy = Fifty();
        Require(patchy.Add(0, 10) && !patchy.Add(0, 30) && patchy.Add(400000, 50) &&
            !patchy.Add(null, 70) && patchy.Add(800000, 90), "repeat and missing");
        var sparse = patchy.Finish();
        Require(sparse.Frames == 5 && sparse.FreshFrames == 3 && sparse.MissingSource == 1 &&
            sparse.RepeatedSource == 1 && sparse.Source == default && Near(sparse.Delivery.Hz, 50),
            "do not bridge missing or duplicate source timestamps");
        var varied = Fifty();
        varied.Add(0, 0);
        varied.Add(300000, 20);
        varied.Add(400000, 40);
        var c = varied.Finish();
        Require(c.Source.Gaps == 0 && Near(c.Source.MedianMs, 20) && Near(c.Source.P95Ms, 30) &&
            Near(c.Source.MaxMs, 30) && Near(c.Source.JitterMs, 10) && Near(c.Delivery.JitterMs, 0),
            "strict gap cutoff, jitter and median");
        var delayed = Fifty();
        for (int i = 0; i <= 20; i++) delayed.Add(i * 200000L, i * 20 + (i == 20 ? 11 : 0));
        var separate = delayed.Finish();
        Require(separate.Source.Gaps == 0 && separate.Delivery.Gaps == 1 &&
            Near(separate.Delivery.P95Ms, 20) && Near(separate.Delivery.MaxMs, 31) &&
            Near(separate.Delivery.Hz, 20000d / 411) && Near(separate.Source.Hz, 50),
            "delivery gap is not a source gap");

        var rollback = Fifty();
        rollback.Add(10, 10);
        rollback.Add(null, 20);
        Reject<InvalidDataException>(() => rollback.Add(9, 30));
        Reject<InvalidOperationException>(() => rollback.Finish());
        Reject<InvalidDataException>(() => Fifty().Add(-1, 0));
        Reject<InvalidDataException>(() => Fifty().Add(0, -1));
        foreach (int bad in new[] { 20, 19 })
        {
            var badClock = Fifty();
            badClock.Add(10, 20);
            Reject<InvalidDataException>(() => badClock.Add(11, bad));
        }
    }
}
