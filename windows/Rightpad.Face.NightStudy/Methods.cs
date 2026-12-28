using System;
using System.IO;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Rightpad.Face.LightStudyNext;
using Light=Rightpad.Face.LightStudy;

namespace Rightpad.Face.NightStudy;

internal readonly record struct MethodRow(int Left,int Right,int Both,int Four,double LongestMs);
internal readonly record struct MethodStats(int Count,MethodRow Original,MethodRow C,MethodRow F);

// Offline availability only. A height from another method or frame must never
// complete a pair. Count includes eligible pairs even if all methods abstained.
internal sealed class Methods
{
    private struct Counter
    {
        private int left,right,both,four,run;
        private long start,longest;

        internal void Add(long at,bool l,bool r)
        {
            if(l) left++;
            if(r) right++;
            if(!l || !r) { Break();return; }
            both++;
            if(run==0) start=at;
            if(++run>=4) four++;
            longest=Math.Max(longest,at-start);
        }

        internal readonly MethodRow Read()=>new(left,right,both,four,longest/1000d);
        internal void Break() { run=0;start=0; }
    }

    private Counter original,c,f;
    private int count;
    private FrameKey prior;

    private static bool Relative(ReadOnlySpan<byte> pixels,EyeSite eye,bool left,Light.Axis axis)=>
        ContourMeter.Measure(pixels,new Light.EyeSite(eye.X,eye.Y,eye.Width,left),axis,Guard.Relative)
            .Height.HasValue;

    // The caller validates both quality regions, source freshness and the
    // interval deadline, and calls Break for any discontinuity or lost site.
    internal void Add(FrameKey key,Sites sites,ReadOnlySpan<byte> pixels)
    {
        long at=key.ArrivalUs;
        if(count>=1024 || key.Stage is not (60 or 50 or 30) || key.Number<=prior.Number ||
            at<0 || count>0 && (key.Stage!=prior.Stage || at<=prior.ArrivalUs) ||
            key!=sites.Key || sites.ReceivedUs<at || sites.ReceivedUs-at>=100_000 ||
            sites.Left is not {} left || sites.Right is not {} right)
            throw new InvalidDataException("night method pair or order");

        var (l,r)=Signals.Measure(sites,pixels);
        var axis=new Light.Axis(sites.Dx,sites.Dy);
        bool fl=Relative(pixels,left,true,axis),fr=Relative(pixels,right,false,axis);
        if(count>0 && at-prior.ArrivalUs>50_000) Break();
        original.Add(at,l.Band.HasValue,r.Band.HasValue);
        c.Add(at,l.C.HasValue,r.C.HasValue);
        f.Add(at,fl,fr);
        prior=key;
        count++;
    }

    internal MethodStats Read()=>new(count,original.Read(),c.Read(),f.Read());
    internal void Break() { original.Break();c.Break();f.Break(); }
    internal void Clear() { original=c=f=default;prior=default;count=0; }
}
