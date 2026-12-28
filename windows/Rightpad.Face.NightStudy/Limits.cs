using System;
using System.IO;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

internal readonly record struct LimitStats(int Paired,int NearPeriod,int BothHigh,int OverPeriod,
    string Mode,string Finding);

// One four-second interval. The caller excludes warmup and duplicate or absent
// source timestamps. No poll, previous frame or separate percentile can form a pair.
internal sealed class Limits
{
    private const long Seconds=Interval.Duration/1_000_000;
    private const uint IsoReference=6400; // Comparison point only, never an inferred device limit.
    private int fresh,paired,near,both,over,missingTime;
    private double period;

    internal static bool Enough(int count,RateReport rate)=>
        count*10L*rate.Denominator>=7*Seconds*rate.Numerator && count*10L>=7L*rate.Frames;

    internal void Add(FrameExposure frame,double periodMs)
    {
        if(fresh>=1024 || !double.IsFinite(periodMs) || periodMs<=0 ||
           fresh>0 && periodMs!=period || frame.Iso is 0 or uint.MaxValue ||
           frame.ExposureMs is double ms && !(ms>0 && ms<=1000))
            throw new InvalidDataException("invalid night exposure or period");
        period=periodMs;
        fresh++;
        if(frame.ExposureMs is not double time) { missingTime++;return; }
        if(frame.Iso.HasValue) paired++;
        if(time>periodMs+.1) over++;
        // 0.9 * (1000/60) rounds above exactly 15 ms. Scale both sides.
        else if(time*10>=periodMs*9)
        {
            near++;
            if(frame.Iso>=IsoReference) both++;
        }
    }

    private static string ExposureMode(ReadOnlySpan<ControlExposure> polls)
    {
        // A change needs two readings of the same control. A disagreement
        // between APIs alone cannot establish a change over time.
        bool? basic=null,extended=null;
        bool changed=false;
        foreach(var poll in polls)
        {
            if(poll.RawAuto is bool a && poll.Auto is bool b && a!=b) return "冲突";
            if(poll.RawAuto is bool raw)
            {
                changed|=basic.HasValue && basic!=raw;
                basic=raw;
            }
            if(poll.Auto is bool auto)
            {
                changed|=extended.HasValue && extended!=auto;
                extended=auto;
            }
        }
        if(changed) return "更改";
        if(basic.HasValue && extended.HasValue && basic!=extended) return "冲突";
        return (basic??extended) switch {true=>"自动",false=>"手动",null=>"未知"};
    }

    internal LimitStats Read(RateReport rate,ReadOnlySpan<ControlExposure> polls)
    {
        if(!RateStudy.Matches(rate.RequestedFps,3840,2160,rate.Numerator,rate.Denominator) ||
           rate.MissingSource<0 || rate.RepeatedSource<0 || rate.Frames<fresh ||
           rate.FreshFrames!=fresh || fresh>0 && period!=rate.FrameMs)
            throw new InvalidDataException("exposure and frame accounting differ");

        // Require 70% of both expected and delivered frames. Count majority
        // against all fresh frames, including those missing a metadata field.
        bool enough=Enough(paired,rate);
        string finding=(enough,over>0) switch
        {
            (false,true)=>"曝光超期且同帧读数不足",
            (false,false)=>"同帧曝光与 ISO 覆盖不足",
            (true,true)=>"有曝光时间超过帧周期",
            _ when both*2>fresh=>"多数帧曝光接近帧周期且 ISO 高",
            _ when near*2>fresh=>"多数帧曝光接近帧周期",
            _ when (near+missingTime)*2>fresh=>"时长有缺失，无法判断是否过半",
            _=>"曝光接近帧周期的帧未过半"
        };
        return new(paired,near,both,over,ExposureMode(polls),finding);
    }

    internal void Clear()
    {
        period=0;
        fresh=paired=near=both=over=missingTime=0;
    }
}
