using System;
using System.IO;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.Natural;
using Study=Rightpad.Face.LightStudy;

namespace Rightpad.Face.JointStudy;

internal readonly record struct SignalEye(double? Band,double? C,int MotionMask,Study.Failure Status);
internal readonly record struct SignalPair(SignalEye Left,SignalEye Right);
internal readonly record struct SignalPath(int Count,int Four,int Steps,double? StepP95,double? StepMax,double LongestMs);
internal readonly record struct SignalSide(int Both,int BandOnly,int COnly,int Neither,
    double? DifferenceMedian,double? DifferenceMax,SignalPath Band,SignalPath C)
{
    internal int Count=>Both+BandOnly+COnly+Neither;
}
internal readonly record struct SignalStats(SignalSide Left,SignalSide Right,SignalSide Pair,int COnlyTwoRegions);

// The caller owns the validated UHD lease, frame identity and receipt deadline.
// Measure synchronously; call Add only after rechecking age and cancellation.
internal sealed class Signals
{
    internal static SignalPair Measure(Sites sites,ReadOnlySpan<byte> pixels)
    {
        double dx=sites.Dx,dy=sites.Dy;
        if (pixels.Length!=3840*2160*4 || !(Math.Abs(dx*dx+dy*dy-1)<.001) ||
            (sites.Left is {} l && sites.Right is {} r && !((l.X-r.X)*dx+(l.Y-r.Y)*dy>0)))
            throw new InvalidDataException("UHD raster or eye orientation");
        return new(Eye(pixels,sites.Left,true,dx,dy),Eye(pixels,sites.Right,false,dx,dy));
    }

    private static SignalEye Eye(ReadOnlySpan<byte> pixels,EyeSite? eye,bool left,double dx,double dy)
    {
        if (eye is not {} s) return new(null,null,0,Study.Failure.Missing);
        var site=new TailMotion.Site(s.X,s.Y,s.Width);
        if (!site.Valid) return new(null,null,0,Study.Failure.InvalidGeometry);
        double? band=TailPixels.Measure(pixels,s.X,s.Y,dx,dy,s.Width);
        int mask=TailMotion.Measure(pixels,site,dx,dy,left,partial:true)?.Mask??0;
        var c=Study.LightMeter.Measure(pixels,new Study.EyeSite(s.X,s.Y,s.Width,left),
            new Study.Axis(dx,dy),Study.Method.CenterAgreement);
        // A rejected column group may still have Center or supporting columns.
        // Only Height has passed the complete C acceptance test.
        return new(band,c.Height,mask,c.Status);
    }

    // Scalar streams use just X. A paired stream requires both eyes; its error
    // and step are the larger absolute per-eye values, never a change of side.
    private readonly record struct Value(double X,double Y)
    {
        internal static Value? Single(double? a)=>a is double x ? new(x,0) : null;
        internal static Value? Pair(double? a,double? b)=>a is double x && b is double y ? new(x,y) : null;
        internal double Distance(Value b)=>Math.Max(Math.Abs(X-b.X),Math.Abs(Y-b.Y));
    }

    private sealed class PathStats
    {
        private readonly Samples steps=new();
        private Value? previous;
        private int count,four,run;
        private long start,longest;
        private double? max;

        internal void Add(long at,Value? value)
        {
            if (value is not {} v) { Break(); return; }
            if (previous is {} p)
            {
                double change=v.Distance(p);
                steps.Add(change);
                if (!max.HasValue || change>max.Value) max=change;
                longest=Math.Max(longest,at-start);
            }
            else start=at;
            previous=v;
            count++;
            if (++run>=4) four++;
        }
        internal SignalPath Read()
        {
            var s=steps.Read();
            return new(count,four,s.Count,s.P95,max,longest/1000d);
        }
        internal void Break() { previous=null; start=0; run=0; }
        internal void Clear() { Break(); steps.Clear(); count=four=0; longest=0; max=null; }
    }

    private sealed class SideStats
    {
        private readonly PathStats band=new(),c=new();
        private readonly Samples differences=new();
        private double? max;
        private int both,bandOnly,cOnly,neither;

        internal void Add(long at,Value? original,Value? candidate)
        {
            if (original is {} a && candidate is {} b)
            {
                double diff=a.Distance(b);
                differences.Add(diff);
                if (!max.HasValue || diff>max.Value) max=diff;
                both++;
            }
            else if (original.HasValue) bandOnly++;
            else if (candidate.HasValue) cOnly++;
            else neither++;
            band.Add(at,original);
            c.Add(at,candidate);
        }
        internal SignalSide Read()=>new(both,bandOnly,cOnly,neither,differences.Read().Median,max,band.Read(),c.Read());
        internal void Break() { band.Break(); c.Break(); }
        internal void Clear()
        {
            band.Clear(); c.Clear(); differences.Clear();
            both=bandOnly=cOnly=neither=0;
            max=null;
        }
    }

    private readonly SideStats left=new(),right=new(),pair=new();
    private long last=-1;
    private int observed,two;

    private static bool Valid(SignalEye s)=>
        s.Band is null or (>0 and <=40) && s.C is null or (>0 and <=40) &&
        (s.C.HasValue==(s.Status==Study.Failure.None)) && Enum.IsDefined(s.Status) &&
        s.MotionMask is 0 or 3 or 5 or 6 or 7;

    internal void Add(FrameKey key,SignalPair sample)
    {
        long at=key.ArrivalUs;
        var (l,r)=sample;
        if (at<=last || observed>=1024 || !Valid(l) || !Valid(r))
        {
            Break();
            throw new InvalidDataException("Signal order, size or value");
        }
        if (last>=0 && at-last>50_000) Break();
        last=at;
        observed++;
        left.Add(at,Value.Single(l.Band),Value.Single(l.C));
        right.Add(at,Value.Single(r.Band),Value.Single(r.C));
        Value? original=Value.Pair(l.Band,r.Band),candidate=Value.Pair(l.C,r.C);
        pair.Add(at,original,candidate);
        // Frame-local shared regions only; this does not certify a motion window.
        if (candidate.HasValue && !original.HasValue && (l.MotionMask&r.MotionMask) is 3 or 5 or 6 or 7)
            two++;
    }

    internal SignalStats Read()=>new(left.Read(),right.Read(),pair.Read(),two);
    // Unscheduled localization need not interrupt a run. The caller explicitly
    // breaks it for capture gaps, skipped requests, stale replies and lost sites.
    internal void Break() { left.Break(); right.Break(); pair.Break(); }
    internal void Clear() { left.Clear(); right.Clear(); pair.Clear(); last=-1; observed=two=0; }
}
