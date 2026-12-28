using static Rightpad.Face.Natural.Clock;
using Size=Rightpad.Face.Natural.CandidateScan.Size;

namespace Rightpad.Face.Natural;

// P3r right branch. Preserve both signs so the caller can see conflicts.
// The P3q Aperture magnitude bounds this contrast in percentage points
// of eye width. No added confirmation delay here.
internal static class RightConfirm
{
    internal readonly record struct Depth(double Center,double Flank,double Joint)
    {
        internal Depth Peak(Depth x)=>new(Math.Max(Center,x.Center),Math.Max(Flank,x.Flank),Math.Max(Joint,x.Joint));
    }

    private static Size? Read(EyeCurves b,int i,int eye,OpeningEye basis)
    {
        if(b.Line(Signal.Score,eye).Raw[i] is not {} s || b.Line(Signal.Band,eye).Raw[i] is not {} band)
            return null;
        return new Size((s-basis.Score)/basis.Rise,(basis.Band-band)/basis.Drop);
    }

    // Called only after Aperture confirms paired availability of all three
    // projections. A/C order is not an anatomical correspondence.
    private static Depth Measure(EyeCurves b,int i,int eye,Size size)
    {
        double D(Signal s)=>Math.Max(0,b.Line(s,eye).Delta(i)!.Value);
        return new(D(Signal.GapB),(D(Signal.GapA)+D(Signal.GapC))/2,Math.Max(0,size.Level));
    }

    private readonly record struct Point(long At,Depth L,Depth R,Depth PeakL,Depth PeakR);

    // Losing a lead to a closing companion is different from narrowing in
    // parallel. Count only newly reached depths, beyond the target's own
    // concurrent advance. Never infer a future sample or scale by frame rate.
    private static double Lost(double own,double peak,double oldOwn,double oldPeak)=>
        Math.Max(0,peak-oldPeak-Math.Max(0,own-oldOwn));

    private static double Margin(Depth own,Depth peak,Depth oldOwn,Depth oldPeak)
    {
        if(own.Joint<1) return 0;
        // The score/band joint may veto a lead being erased. Do not require
        // a permanent score or band advantage over a stable squint.
        double lost=Lost(own.Joint,peak.Joint,oldOwn.Joint,oldPeak.Joint);
        if(peak.Joint>=1 && oldOwn.Joint>oldPeak.Joint && lost>0 && lost>=own.Joint-peak.Joint)
            return 0;
        // A companion opening up cannot create a new geometric advantage.
        double center=own.Center-peak.Center-Lost(own.Center,peak.Center,oldOwn.Center,oldPeak.Center);
        double flank=own.Flank-peak.Flank-Lost(own.Flank,peak.Flank,oldOwn.Flank,oldPeak.Flank);
        return Math.Max(0,Math.Min(center,flank));
    }

    internal sealed class Episode
    {
        private readonly List<Point> history=[];
        private int first;
        private Depth peakL,peakR;
        private bool returning,caughtL,caughtR;

        internal double Add(long at,Depth l,Depth r,double aperture)
        {
            static bool Reopening(double depth,double peak)=>peak>=1 && (depth<1 || depth<.65*peak);
            returning|=Reopening(l.Joint,peakL.Joint) || Reopening(r.Joint,peakR.Joint);
            if(returning) return 0;
            peakL=peakL.Peak(l);
            peakR=peakR.Peak(r);
            // Once a measured joint lead disappears through companion
            // closure, a static geometry bias cannot restore that direction.
            // A new joint lead over the companion's peak can still support it.
            if(history.Count>0)
            {
                var p=history[^1];
                static bool Caught(double was,double now,double oldOther,double other)=>
                    was>=1 && was>oldOther && other>oldOther && other>=1 && other>=now;
                caughtL|=Caught(p.L.Joint,l.Joint,p.PeakR.Joint,peakR.Joint);
                caughtR|=Caught(p.R.Joint,r.Joint,p.PeakL.Joint,peakL.Joint);
            }
            history.Add(new(at,l,r,peakL,peakR));
            // Use the latest sample at least 25 ms back, or onset if
            // younger. The caller runs its existing 25/90 ms clocks in parallel.
            while(first+1<history.Count && at-history[first+1].At>=T(25)) first++;
            var prior=history[first];
            if(aperture<0 && (!caughtR || r.Joint>peakL.Joint))
                return -Math.Min(-aperture,Margin(r,peakL,prior.R,prior.PeakL));
            if(aperture>0 && (!caughtL || l.Joint>peakR.Joint))
                return Math.Min(aperture,Margin(l,peakR,prior.L,prior.PeakR));
            return 0;
        }
    }

    internal static double?[] Extract(EyeCurves b)
    {
        var result=new double?[b.Ticks.Length];
        if(b.Reviewed.Scan.Rest is not {} rest) return result;
        bool ready=false;
        long? calm=null;
        Episode? active=null;
        for(int i=0;i<result.Length;i++)
        {
            var t=b.Ticks[i];
            if(t.At<b.Begin+T(3000)) continue;
            if(t.Delivered<t.At || t.Delivered-t.At>=T(100) ||
                i>0 && (t.Seq!=b.Ticks[i-1].Seq+1 || t.At-b.Ticks[i-1].At>T(65)) ||
                Read(b,i,0,rest.Left) is not {} l || Read(b,i,1,rest.Right) is not {} r)
            {
                ready=false;
                active=null;
                calm=null;
                continue;
            }
            if(l.Relaxed && r.Relaxed)
            {
                calm??=t.At;
                if(t.At-calm>=T(80))
                {
                    ready=true;
                    active=null;
                }
            }
            else calm=null;
            if(!ready) continue;
            if(l.Level>=1 || r.Level>=1) active??=new Episode();
            if(CandidateScan.Aperture(b,i) is not {} gap)
            {
                // Unknown opposing peak during an active contraction.
                // Never stitch geometry across an unobserved interval.
                if(active!=null)
                {
                    active=null;
                    ready=false;
                }
                continue;
            }
            result[i]=active?.Add(t.At,Measure(b,i,0,l),Measure(b,i,1,r),gap)??0;
        }
        return result;
    }
}
