extern alias capture;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.Natural;
using Rightpad.Face.JointStudy;
using N=capture::Rightpad.Face.Natural;
using Aperture=capture::Rightpad.Face.EyeStudy.Aperture;

namespace Rightpad.Face.JointWatch;

internal enum Signal { Preparing, Insufficient, Missing, Ready, Left, Right }

// Single producer under WatchFeed's slot lock. The UI can read only this
// immutable, expiring state. No images or lists escape into the window.
internal sealed class TrialLights : ILightObserver
{
    private sealed record Display(long AtUs,Signal State);
    private volatile Display last=new(0,Signal.Preparing);
    private readonly List<double> sl=[],sr=[],hl=[],hr=[];
    private readonly LampMotion motion=new(),scores=new();
    private Aperture.Preparation? opening=new();
    private Aperture? lidL,lidR;
    private bool frozen,usingScores,waitForRest;
    private Side active;
    private double left,right,wideL,wideR;
    private static double Baseline(List<double> values,double fraction)
    {
        values.Sort();
        double result=values.Count<30 ? double.NaN : values[(int)Math.Ceiling(fraction*values.Count)-1];
        values.Clear();
        return result;
    }
    public void Observe(N.PersonalReading p,Sites sites,ReadOnlySpan<byte> raw,ExposureSlot frame,
        long startUs,Func<long> clock)
    {
        long at=frame.Key.ArrivalUs;
        double? a=null,b=null;
        bool tracked=frame.Fresh && !p.Missing && !p.NoSites && sites.Left!=null && sites.Right!=null;
        if(tracked && sites.Left is {} l && sites.Right is {} r &&
            WatchFeed.Us(clock())-at<100_000)
        {
            a=TailPixels.Measure(raw,l.X,l.Y,sites.Dx,sites.Dy,l.Width);
            b=TailPixels.Measure(raw,r.X,r.Y,sites.Dx,sites.Dy,r.Width);
        }
        // A video cadence break can be a single skipped 60 Hz delivery.
        // Use the actual paired sample times in LampMotion for continuity.
        Sample(startUs,at,WatchFeed.Us(clock()),p.Left,p.Right,a,b,tracked,p.Joint);
    }
    internal void Sample(long start,long at,long now,double l,double r,double? a,double? b,
        bool tracked=true,N.JointReading joint=default)
    {
        bool valid=tracked && at>=start && now>=at && now-at<100_000 &&
            l is >=0 and <=100 && r is >=0 and <=100;
        bool bands=a is >0 and <=40 && b is >0 and <=40;
        if(at-start<3_000_000)
        {
            if(valid && Math.Max(l,r)<65)
            {
                sl.Add(l);sr.Add(r);
                opening!.Add(joint.Left,joint.Right);
                if(bands) { hl.Add(a!.Value);hr.Add(b!.Value); }
            }
            return;
        }
        if(!frozen)
        {
            left=Baseline(sl,.25);right=Baseline(sr,.25);
            wideL=Baseline(hl,.75);wideR=Baseline(hr,.75);
            lidL=opening!.Build(0);lidR=opening.Build(1);
            opening=null;
            frozen=true;
        }
        if(!double.IsFinite(left) || !double.IsFinite(right)) { last=new(at,Signal.Insufficient);return; }
        if(!valid) { ResetMotion();last=new(at,Signal.Missing);return; }

        // A closed eyelid can erase a dark strip while both model scores
        // remain valid. Keep the score history even while pixels are usable.
        var pair=new Pair((int)((at-start)/1000),(int)((now-start)/1000),true,
            new(l-left,null),new(r-right,null));
        var byScore=scores.Feed(pair);
        Side byBand=Side.None;
        bool paired=bands && wideL>=5 && wideR>=5;
        if(paired)
        {
            // Each side uses its own matching subset of open-eye distances.
            // Disagreement or bad landmarks restore the original pixel path.
            var dl=lidL!.Read(joint.Left,allowPartial:true);
            var dr=lidR!.Read(joint.Right,allowPartial:true);
            bool usable=dl.Valid && dr.Valid;
            pair=pair with {
                L=new(l-left,1-a!.Value/wideL,usable?dl.Closure/100:null),
                R=new(r-right,1-b!.Value/wideR,usable?dr.Closure/100:null)
            };
            byBand=motion.Feed(pair);
        }
        else motion.Reset();
        if(pair.L.Relaxed && pair.R.Relaxed)
        {
            usingScores=false;
            waitForRest=false;
            active=Side.None;
        }
        // Stay with one path until relaxation. Never switch sides or
        // restart an interrupted hold simply because a strip reappeared.
        if(!paired) usingScores=true;
        var lit=usingScores?byScore:byBand;
        if(active!=Side.None && active!=lit) waitForRest=true;
        if(waitForRest) lit=Side.None;
        active=lit;
        last=new(at,lit switch { Side.Left=>Signal.Left,Side.Right=>Signal.Right,_=>Signal.Ready });
    }
    internal Signal Read(long nowUs)
    {
        var reading=last;
        if(reading.State==Signal.Insufficient) return reading.State;
        return reading.AtUs>0 && reading.AtUs<=nowUs && nowUs-reading.AtUs<100_000
            ? reading.State : Signal.Missing;
    }
    private void ResetMotion()
    {
        motion.Reset();scores.Reset();
        usingScores=waitForRest=false;
        active=Side.None;
    }
    public void Clear()
    {
        last=new(0,Signal.Preparing);
        ResetMotion();
        sl.Clear();sr.Clear();hl.Clear();hr.Clear();
        lidL=lidR=null;
        opening=new();
        left=right=wideL=wideR=0;
        frozen=false;
    }
}
