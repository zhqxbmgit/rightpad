using System;
using System.IO;
using Rightpad.Face.ExposureStudy;
using Study=Rightpad.Face.LightStudy;

namespace Rightpad.Face.JointStudy;

internal static class ChecksSignals
{
    private static void Need(bool ok,string label)
    {
        if (!ok) throw new InvalidDataException("joint signals: "+label);
    }

    private static void Reject(Action action,string label)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("joint signals accepted "+label);
    }

    private static void Totals(SignalSide side,int both,int band,int c,int neither)
    {
        Need(side.Both==both && side.BandOnly==band && side.COnly==c && side.Neither==neither &&
            side.Count==both+band+c+neither && side.Band.Count==both+band && side.C.Count==both+c,
            "coverage denominator");
    }

    private static void Numeric()
    {
        static SignalEye E(double? b,double? c,int mask=0)=>
            new(b,c,mask,c.HasValue ? Study.Failure.None : Study.Failure.Weak);
        var s=new Signals();
        int n=0;
        void Push(SignalEye left,SignalEye right)=>s.Add(new(50,++n,n*20_000),new(left,right));
        Push(E(10,11),E(7,5));
        Push(E(12,null),E(8,9));
        Push(E(null,5,3),E(6,6,7));
        Push(E(6,6,3),E(null,3,6)); // only one common region
        Push(E(5,null),E(null,3)); // neither method has a complete pair
        Push(E(null,null),E(null,null));
        var t=s.Read();
        Totals(t.Left,2,2,1,1);
        Totals(t.Right,3,0,2,1);
        Totals(t.Pair,1,1,2,2);
        Need(t.COnlyTwoRegions==1 && t.Pair.DifferenceMedian==2 && t.Pair.DifferenceMax==2 &&
            t.Pair.Band==new SignalPath(2,0,1,2,2,20) &&
            t.Pair.C==new SignalPath(3,0,1,3,3,20),"independent steps and masks");
        s.Clear();
        Need(s.Read()==default,"clear");
        for(int i=0;i<=20;i++)
            s.Add(new(60,i+1,i*50_000),new(E(i==20?19:10+i%2,10),E(2,4)));
        // No bridge across 50.001 ms, or an explicit gap at a shorter interval.
        s.Add(new(60,22,1_050_001),new(E(4,4),E(4,4)));
        s.Break();
        s.Add(new(60,23,1_070_001),new(E(24,24),E(24,24)));
        var paired=s.Read().Pair;
        Need(paired.Band==new SignalPath(23,18,20,1,8,1000) &&
            paired.C==new SignalPath(23,18,20,0,0,1000) &&
            paired.DifferenceMedian==2 && paired.DifferenceMax==9,"step P95, run or gap");
        Reject(()=>s.Add(new(60,24,1_070_001),default),"duplicate time");
        Reject(()=>s.Add(new(60,24,1_090_001),new(E(double.NaN,3),default)),"nonfinite thickness");
        Reject(()=>s.Add(new(60,24,1_090_001),new(new(null,8,0,Study.Failure.Weak),default)),"rejected C value");
        s.Clear();
    }

    private static void Thresholds(byte[] raw)
    {
        var eye=new EyeSite(1920,1080,200);
        var sites=new Sites(new(50,1,1),2,eye,null,1,0);
        SignalEye Draw(int skin,int depth,int first=-62,int last=62)
        {
            for(int y=-52;y<=52;y++)
            for(int x=-62;x<=62;x++)
            {
                int p=4*((1080+y)*3840+1920+x);
                int value=skin-(x>=first && x<=last && Math.Abs(y)<=10 ? depth : 0);
                raw[p]=raw[p+1]=raw[p+2]=(byte)value;
                raw[p+3]=255;
            }
            return Signals.Measure(sites,raw).Left;
        }
        var low=Draw(23,14);
        Need(low.Band==null && Missing.Probe(raw,eye,1,0)==Limit.Reference,"reference 23");
        var weak=Draw(24,13);
        Need(weak.Band==null && Missing.Probe(raw,eye,1,0)==Limit.Contrast,"contrast 13");
        var good=Draw(24,14);
        Need(good.Band==10.5 && good.C.HasValue,"reference 24 contrast 14");
        Need(Draw(80,40,-6,6).Band==null && Missing.Probe(raw,eye,1,0)==Limit.Contrast,"three columns");
        Need(Draw(80,40,-6,11).Band.HasValue,"four columns");

        // Six central strips meet the local test. Center and Mask are populated
        // but the final seven-strip gate must withhold C.
        var rejected=Draw(80,40,-16,11);
        var detail=Study.LightMeter.Measure(raw,new Study.EyeSite(1920,1080,200,true),
            new(1,0),Study.Method.CenterAgreement);
        Need(detail.Supported==6 && detail.Mask==2 && detail.Center.HasValue &&
            detail.Status!=Study.Failure.None && rejected.Status==detail.Status &&
            rejected.C==null && rejected.Band.HasValue,"partial C leaked");

        var m=new Missing();
        var quality=new EyeQuality(50,10,20,0,0,1);
        m.Add(null,quality,good,default);
        m.Add(Limit.Reference,quality,low,new(8,null,null,null));
        m.Add(Limit.Contrast,quality,weak,new(null,400u,null,null));
        var thin=Draw(80,40,-1,1);
        m.Add(Limit.Contrast,quality,thin,new(12,800u,null,null));
        var summary=m.Read();
        Need(summary.Total==3 && summary.LowReference==1 && summary.LowContrast==2 &&
            summary.AlsoMeasured==2 && summary.Light.Count==3 && summary.Contrast.Count==3 &&
            summary.Time.Count==2 && summary.Iso.Count==2 && summary.BothReported==1,"miss denominators");
        Reject(()=>m.Add(Limit.Other,quality,good,default),"miss with a valid band");
        m.Clear();
        Need(m.Read()==default,"clear misses");
    }

    internal static void Run(byte[] raw)
    {
        Need(raw.Length==3840*2160*4,"fixture size");
        Numeric();
        try
        {
            Thresholds(raw);
            for(int variant=0;variant<=6;variant++)
            {
                var s=new Signals();
                for(int phase=0;phase<32;phase++)
                {
                    var key=new FrameKey(50,phase+1,1_000_000+phase*20_000);
                    var sites=Pattern.Draw(raw,key,key.ArrivalUs+10_000,phase,variant);
                    var sample=Signals.Measure(sites,raw);
                    s.Add(key,sample);
                    if (variant==6) continue; // observe reflections without asserting a winner
                    var (l,r)=sample;
                    Need(l.Band.HasValue==(variant is not (1 or 4)) && l.C.HasValue==(variant is not (3 or 4)) &&
                        r.Band.HasValue==(variant!=2) && r.C.HasValue,
                        $"variant {variant} phase {phase} L={l} R={r}");
                    if (variant is 1 or 2 or 4)
                    {
                        var dim=variant==2 ? sites.Right : sites.Left;
                        Need(Missing.Probe(raw,dim!.Value,sites.Dx,sites.Dy)==Limit.Reference,"low reference");
                    }
                    if (variant==4) Need(l.Status==Study.Failure.Clipped,"near black");
                }
                var pair=s.Read().Pair;
                if (variant==6)
                    Console.WriteLine($"OBS reflection pairs both={pair.Both} bandOnly={pair.BandOnly} cOnly={pair.COnly} neither={pair.Neither}");
                else Totals(pair,variant is 0 or 5 ? 32 : 0,variant==3?32:0,variant is 1 or 2 ? 32 : 0,variant==4?32:0);
                s.Clear();
            }
        }
        finally { Array.Clear(raw); }
        Console.WriteLine("PASS signals 7x32 generated pairs, wide stripe fooled both, local veto, 24/14, gaps and denominators");
    }
}
