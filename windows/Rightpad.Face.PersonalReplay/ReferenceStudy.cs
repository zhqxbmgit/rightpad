using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Synthetic-only sidecar. Track is a continuity generation, never an identity.
// Coordinates in native pixels. The model's left is on image-right.
internal readonly record struct Patch(double Mean, double Contrast, double Sharpness);
internal readonly record struct View(int Track, TailMotion.Site L, TailMotion.Site R,
    Patch Left, Patch Right, double Gaze)
{
    internal double Angle => Math.Atan2(L.Y-R.Y,L.X-R.X)*180/Math.PI;
    private static bool Inside(TailMotion.Site s) => s.Valid &&
        Math.Min(s.X,3840-s.X) >= s.Width*.5 && Math.Min(s.Y,2160-s.Y) >= s.Width*.5;
    internal string? Reject(Sample f)
    {
        if (Track <= 0) return "Lost";
        if (!Inside(L) || !Inside(R) || L.X <= R.X || Math.Abs(Angle)>50 ||
            Math.Sqrt(Math.Pow(L.X-R.X,2)+Math.Pow(L.Y-R.Y,2)) < Math.Max(L.Width,R.Width) ||
            L.Width/R.Width is <.7 or >1.43) return "Geometry";
        if (Left.Mean is not (>=35 and <=215) || Right.Mean is not (>=35 and <=215) ||
            Math.Abs(Left.Mean-Right.Mean)>40) return "Exposure";
        if (!(Left.Contrast>=20 && Right.Contrast>=20 && Left.Sharpness>=8 && Right.Sharpness>=8))
            return "Detail";
        if (!(Math.Abs(Gaze)<=.18)) return "Gaze";
        if (f.Left.Score==null || f.Right.Score==null || f.Left.BandPct==null || f.Right.BandPct==null ||
            f.Left.WidthPx!=L.Width || f.Right.WidthPx!=R.Width) return "Missing";
        return null;
    }

    internal string? Jump(View other, double factor=1)
    {
        if (Math.Abs(Angle-other.Angle)>6*factor) return "Axis";
        if (Math.Max(Math.Abs(L.Width/other.L.Width-1),Math.Abs(R.Width/other.R.Width-1))>.12*factor)
            return "Scale";
        if (Math.Max(Math.Abs(Left.Mean-other.Left.Mean),Math.Abs(Right.Mean-other.Right.Mean))>25*factor)
            return "Light";
        if (Math.Abs(Gaze-other.Gaze)>.12*factor) return "Gaze";
        if (Math.Max(Math.Abs(L.X+R.X-other.L.X-other.R.X),Math.Abs(L.Y+R.Y-other.L.Y-other.R.Y))
            >.45*factor*Math.Min(other.L.Width,other.R.Width)) return "Position";
        return null;
    }
}
internal readonly record struct Observation(Sample Frame, View Scene);

internal readonly record struct Rest(double L, double R, double BandL, double BandR)
{
    // Cold-start vetoes, not proof that the eyes are open.
    internal bool Plausible => Math.Max(L,R)<40 && Math.Min(BandL,BandR)>=10 &&
        Math.Abs(L-R)<=22 && Math.Min(BandL,BandR)>=.8*Math.Max(BandL,BandR) &&
        !(L>R+8 && BandL<BandR*.9 || R>L+8 && BandR<BandL*.9);

    internal bool NearOpen(Rest prior) => L<=prior.L+3 && R<=prior.R+3 &&
        BandL>=prior.BandL*.96 && BandR>=prior.BandR*.96;

    internal bool Narrower(Rest prior) => L>prior.L && BandL<prior.BandL ||
        R>prior.R && BandR<prior.BandR;

    internal bool CloseTo(Rest other, double score, double band) =>
        Math.Abs(L-other.L)<=score && Math.Abs(R-other.R)<=score &&
        Math.Abs(BandL-other.BandL)<=band && Math.Abs(BandR-other.BandR)<=band;
}

internal sealed partial class TailLamps
{
    // Construct a *different*, initially idle instance only in the offline assembly.
    // The original Replay, voting rules and timing are untouched.
    internal static TailLamps ForStudy(Rest r)
    {
        var copy = new TailLamps(true,true) {
            ready=true, baseL=r.L, baseR=r.R, wideL=r.BandL, wideR=r.BandR
        };
        copy.Restart(0,0);
        return copy;
    }
}

internal readonly record struct ObservationResult(bool Ready, Side Report, string Decision,
    string Reason, Rest? Before, Rest? After, bool Active);

internal sealed class ReferenceStudy(bool adapt, bool quickCheck=true)
{
    private readonly List<Rest> quiet = [];
    private long since, seq, at;
    private View? last, anchor, quietView;
    private int generation;
    private Rest? current, lastValue;
    private Rest spent;
    private TailMotion motion = new(true);
    private TailLamps? lamps;
    private long calmSince, holeAt;
    private bool rechecking, waitRelease;

    private void ClearQuiet()
    {
        quiet.Clear();
        quietView=null;
    }

    private ObservationResult Stop(string reason, bool lost=false)
    {
        var before=current;
        lamps=null;
        motion=new(true);
        ClearQuiet();
        anchor=last=null;
        calmSince=0;
        rechecking=false;
        current=null;
        if (lost) { lastValue=null; waitRelease=false; } // no transfer across generations
        return new(false,Side.None,"Off",reason,before,null,false);
    }

    // An isolated band miss during verified rest is not a loss of track.
    // Never reuse a vote, time window or motion history. Compare against
    // the very same reference on both sides of the hole, without updating it.
    private bool OneBandMissing(Sample f,View v)
    {
        if (!quickCheck || current is not {} r || calmSince==0 || Clock.Ms(at-calmSince)<400 ||
            last is not {} prev || anchor is not {} home || v.Jump(prev,.2)!=null || v.Jump(home)!=null ||
            f.Left.WidthPx!=v.L.Width || f.Right.WidthPx!=v.R.Width ||
            f.Left.Score is not {} l || f.Right.Score is not {} b ||
            (f.Left.BandPct==null)==(f.Right.BandPct==null)) return false;
        return new Rest(l,b,f.Left.BandPct??r.BandL,f.Right.BandPct??r.BandR).CloseTo(r,1.5,.6);
    }

    private static Rest Quantile(List<Rest> values, double q)
    {
        double Pick(Func<Rest,double> field) =>
            values.Select(field).Order().ElementAt((int)((values.Count-1)*q));
        return new(Pick(p=>p.L),Pick(p=>p.R),Pick(p=>p.BandL),Pick(p=>p.BandR));
    }

    // Deliberately one-sided. A gradual narrowing could itself be a held action.
    // Count total travel across all updates, including across re-preparations.
    private Rest Advance(Rest r, Rest median)
    {
        static double Move(double delta, double used, double step, double total) =>
            delta < step/4 ? 0 : Math.Max(0,Math.Min(delta,Math.Min(step,total-used)));
        double l=Move(r.L-median.L,spent.L,1,8), b=Move(r.R-median.R,spent.R,1,8);
        double dl=Move(median.BandL-r.BandL,spent.BandL,.25,2);
        double dr=Move(median.BandR-r.BandR,spent.BandR,.25,2);
        spent=new(spent.L+l,spent.R+b,spent.BandL+dl,spent.BandR+dr);
        return new(r.L-l,r.R-b,r.BandL+dl,r.BandR+dr);
    }

    // No future samples, labels or elapsed wall time are inputs.
    internal ObservationResult Step(Observation obs)
    {
        var (f,v)=obs;
        bool changed=generation!=0 && generation!=v.Track;
        generation=v.Track;
        string? cut = v.Track<=0 ? "Lost" : changed ? "NewTrack" :
            seq!=0 && seq+1!=f.Seq ? "Sequence" :
            at!=0 && (f.At<=at || Clock.Ms(f.At-at)>50) ? "Gap" :
            Clock.Ms(f.Received-f.At)>=100 ? "Late" : v.Reject(f) ??
            (last is {} prev ? v.Jump(prev) : null) ?? (anchor is {} home ? v.Jump(home) : null);
        (seq,at)=(f.Seq,f.At);
        if (cut=="Missing" && OneBandMissing(f,v))
        {
            var homeBefore=anchor;
            var stop=Stop("IsolatedBand");
            rechecking=true;
            holeAt=at;
            anchor=homeBefore;
            last=v;
            return stop;
        }
        if (cut!=null) return Stop(cut,changed || v.Track<=0);
        if (rechecking && Clock.Ms(at-holeAt)>500) return Stop("RecheckExpired");
        bool moving=last is {} prevView && v.Jump(prevView,.2)!=null;
        last=v;
        anchor??=v;
        var flow=motion.ObserveProfiles(f.Left.Regions,f.Right.Regions,Clock.Us(at),Clock.Us(f.Measured));
        Rest x=new(f.Left.Score!.Value,f.Right.Score!.Value,f.Left.BandPct!.Value,f.Right.BandPct!.Value);
        var before=current;
        Side report=Side.None;
        Probe probe=default;
        if (lamps!=null)
        {
            var start=lamps.Read(f.Received);
            lamps.Add(at,x.L,x.R,x.BandL,x.BandR,f.Received,flow);
            var end=lamps.Read(f.Received);
            probe=lamps.InspectReplay(null);
            if (end.Left>start.Left) report=Side.Left;
            if (end.Right>start.Right) report=Side.Right;
        }
        ObservationResult Result(string reason) => new(current!=null,report,probe.State??"Prepare",
            reason,before,current,probe.Active);

        // Freeze learning independently of the classifier. A valid strong
        // band can still vote without a usable motion window.
        string? freeze=probe.Active ? "Action" : !x.Plausible ? "NotOpen" :
            lastValue is {} guard && (!x.NearOpen(guard) || waitRelease && x.Narrower(guard)) ? "NotRelaxed" :
            moving || quietView is {} startView && v.Jump(startView,.4)!=null ? "Moving" :
            flow==null ? "NoFlow" :
            !Still(flow.Value.Left.Travel) || !Still(flow.Value.Right.Travel) ? "Motion" : null;
        if (freeze!=null)
        {
            calmSince=0;
            if (rechecking && (freeze!="NoFlow" || !x.CloseTo(lastValue!.Value,1.5,.6) ||
                f.Left.Regions==null || f.Right.Regions==null)) rechecking=false;
            ClearQuiet();
            return Result(freeze);
        }
        waitRelease=false;
        if (rechecking)
        {
            if (!x.CloseTo(lastValue!.Value,1.5,.6))
            {
                rechecking=false;
                ClearQuiet();
                return Result("RecheckFailed");
            }
            if (quiet.Count==0) { since=at; quietView=v; }
            quiet.Add(x);
            if (Clock.Ms(at-since)<300) return Result("Recheck");
            current=lastValue;
            lamps=TailLamps.ForStudy(current!.Value);
            rechecking=false;
            ClearQuiet();
            return Result("Resumed");
        }
        if (calmSince==0) calmSince=at;
        if (current!=null && !adapt) return Result("Fixed");
        if (quiet.Count==0) { since=at; quietView=v; }
        quiet.Add(x);
        bool preparing=current==null;
        if (Clock.Ms(at-since)<(preparing ? TailLamps.PrepareMs : 1000) || quiet.Count<20)
            return Result(preparing ? "Preparing" : "Collect");
        int half=quiet.Count/2;
        var median=Quantile(quiet,.5);
        bool stable=median.Plausible && Quantile(quiet,.1).CloseTo(Quantile(quiet,.9),4,1.2) &&
            Quantile(quiet[..half],.5).CloseTo(Quantile(quiet[half..],.5),1.5,.6);
        ClearQuiet();
        if (!stable) return Result("Unstable");
        // One noisy sample is not enough to block preparation. A whole stable
        // window with two agreeing signs of closure must never replace the
        // prior, even if each change fits inside its individual tolerance.
        if (preparing && lastValue is {} old && median.Narrower(old))
        {
            waitRelease=true;
            return Result("SustainedNarrowing");
        }
        var next=preparing ? median : Advance(current!.Value,median);
        if (next==current) return Result("Unchanged");
        current=lastValue=next;
        calmSince=0;
        lamps=TailLamps.ForStudy(next);
        return Result(preparing ? "Prepared" : "Updated");
    }

    private static bool Still(TailMotion.Change c)
    {
        static bool Low(TailMotion.Travel t) => Math.Max(Math.Abs(t.Down),Math.Abs(t.Up))<=.5;
        return Low(c.Inner) && Low(c.Center) && Low(c.Outer);
    }
}
