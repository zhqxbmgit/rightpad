using System;
using System.Collections.Generic;
using System.IO;

namespace Rightpad.Face.ExposureStudy;

internal readonly record struct RateCadence(int Intervals, double? Hz, double? MedianMs, double? P95Ms,
    double? MaxMs, double? JitterMs, int Gaps);

internal readonly record struct RateReport(int RequestedFps, uint Numerator, uint Denominator, int Frames,
    int MissingSource, int RepeatedSource, RateCadence Source, RateCadence Delivery)
{
    public double FormatHz => (double)Numerator / Denominator;
    public double FrameMs => 1000d * Denominator / Numerator;
    public int FreshFrames => Frames - MissingSource - RepeatedSource;
}

// One instance per negotiated stream. Source time is SystemRelativeTime.Ticks;
// delivery can use another clock. Never subtract one clock from the other.
internal sealed class RateStudy
{
    private readonly int requested;
    private readonly uint num, den;
    private readonly long frequency;
    private readonly List<long> source = [], delivery = [];
    private long lastSource = -1, lastDelivery = -1;
    private int frames, missing, repeated;
    private bool previousFresh, closed;

    internal static bool Matches(int requestedFps, int width, int height, uint numerator, uint denominator)
    {
        if (requestedFps is not (60 or 50 or 30) || width != 3840 || height != 2160 || denominator == 0)
            return false;
        ulong nominal = (ulong)requestedFps * denominator;
        // Some format descriptors round 60000/1001 and 30000/1001 to two decimals.
        return numerator == nominal || requestedFps != 50 &&
            (numerator * 1001UL == nominal * 1000 || numerator * 1000UL == nominal * 999);
    }

    internal RateStudy(int requestedFps, int width, int height, uint numerator, uint denominator, long deliveryFrequency)
    {
        if (!Matches(requestedFps, width, height, numerator, denominator))
            throw new InvalidDataException("Unexpected UHD format or frame rate");
        if (deliveryFrequency <= 0) throw new InvalidDataException("Invalid delivery clock");
        (requested, num, den, frequency) = (requestedFps, numerator, denominator, deliveryFrequency);
    }

    // A warmup timestamp is used for deduplication only, never for an interval.
    internal void Seed(long stamp)
    {
        if (closed || frames!=0 || stamp<0 || stamp<lastSource)
            throw new InvalidDataException("Invalid warmup timestamp");
        lastSource=stamp;
    }

    // A delivery is observable even when the source stamp is missing or repeated.
    // Return false to keep such frames out of downstream content measurements.
    internal bool Add(long? sourceTicks, long deliveryTicks)
    {
        if (closed) throw new InvalidOperationException("Rate study ended");
        if (frames >= 32768 || deliveryTicks <= lastDelivery || sourceTicks is < 0 || sourceTicks < lastSource)
        {
            Clear();
            throw new InvalidDataException("Invalid frame clock or frame limit exceeded");
        }
        if (frames++ != 0) delivery.Add(deliveryTicks - lastDelivery);
        lastDelivery = deliveryTicks;
        if (sourceTicks is not long stamp || stamp == lastSource)
        {
            if (sourceTicks.HasValue) repeated++;
            else missing++;
            previousFresh = false;
            return false;
        }
        if (previousFresh) source.Add(stamp - lastSource);
        lastSource = stamp;
        previousFresh = true;
        return true;
    }

    private RateCadence Summarize(List<long> intervals, long ticksPerSecond)
    {
        int n = intervals.Count;
        if (n == 0) return default;
        intervals.Sort();
        int gaps = 0;
        double mean = 0, sumSquared = 0;
        for (int i = 0; i < n; i++)
        {
            // Strictly over 1.5 negotiated periods. No inference of lost frame count.
            if ((UInt128)intervals[i] * 2 * num > (UInt128)ticksPerSecond * 3 * den) gaps++;
            double delta = intervals[i] - mean;
            mean += delta / (i + 1);
            sumSquared += delta * (intervals[i] - mean);
        }
        double ms = 1000d / ticksPerSecond;
        double median = ((double)intervals[(n - 1) / 2] + intervals[n / 2]) / 2;
        return new(n, ticksPerSecond / mean, median * ms, intervals[(95 * n - 1) / 100] * ms,
            intervals[^1] * ms, Math.Sqrt(sumSquared / n) * ms, gaps);
    }

    internal RateReport Finish()
    {
        if (closed) throw new InvalidOperationException("Rate study ended");
        try
        {
            return new(requested, num, den, frames, missing, repeated,
                Summarize(source, TimeSpan.TicksPerSecond), Summarize(delivery, frequency));
        }
        finally { Clear(); }
    }

    internal void Clear()
    {
        closed = true;
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(source).Clear();
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(delivery).Clear();
        source.Clear();
        delivery.Clear();
        lastSource = lastDelivery = -1;
    }
}
