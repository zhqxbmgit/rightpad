using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Local visual feedback only. All reference values and counters die with this window.
internal sealed partial class TailLamps(bool sustained,bool hybrid=false)
{
    internal const int Seconds=30;
    internal const int PrepareMs=3000;
    private const int HoldMs=90;
    // Overlap the direction check with the existing hold, never add it afterwards.
    private const int LeadMs=HoldMs*2/3;
    private readonly object gate=new();
    private readonly Histogram openL=new(),openR=new(),heightL=new(),heightR=new();
    private long origin,previous,firstQuiet,lastQuiet,leadSince;
    private double baseL,baseR,wideL,wideR;
    private int samples,left,right,missing,shortHolds,ambiguous;
    private bool primed,ready,valid,directionSet;
    private readonly Eye eyeL=new(),eyeR=new();
    private Side pending,lit;
    private long lastVote,lastMotion;
    private Side motionSide;
    private int votes,motionVotes,windows,strictWindows,assistedLeft,assistedRight;
    private static double Ms(long a,long b)=>Stopwatch.GetElapsedTime(a,b).TotalMilliseconds;

    private sealed class Eye
    {
        private double rest,peakRise;
        public double Fall,PeakFall;
        public long Since;
        public bool Closing,Recovered;

        public void Reset(double fall)
        {
            // A partly reopened eye can start a new movement from here.
            rest=fall<.18 ? 0 : fall;
            Fall=PeakFall=peakRise=0;
            Since=0;
            Closing=Recovered=false;
        }

        public void Observe(long at,double score,double rise,double fall,bool idle,bool relative)
        {
            if(Since==0) rest=fall<.18 ? 0 : Math.Min(rest,fall);
            Fall=Math.Max(0,fall-rest);
            Closing=(relative || score>=42) && rise>=15 && Fall>=.18;
            if(Since==0 && Closing) Since=at;
            PeakFall=idle ? Fall : Math.Max(PeakFall,Fall);
            peakRise=idle ? rise : Math.Max(peakRise,rise);
            Recovered=Since!=0 && (rise<12 || Fall<.14 || (PeakFall-Fall>=.12 && peakRise-rise>=8));
        }
    }

    private void Disarm()
    {
        if(pending!=Side.None && lit==Side.None) shortHolds++;
        primed=directionSet=false;
        lit=Side.None;
        ClearVotes();
    }

    private void ClearVotes()
    {
        pending=motionSide=Side.None;
        leadSince=lastVote=lastMotion=0;
        votes=motionVotes=0;
    }

    // The image must still be narrower on the proposed side. Motion can
    // support a smaller difference but cannot vote solely on relative speed.
    private bool HybridVote(long at,double lead,double peakLead,double fallL,double fallR,
        double riseLead,TailMotion.Result? motion)
    {
        if(lastVote!=0 && Ms(lastVote,at)>50) ClearVotes();
        bool isLeft=lead>0;
        Side side=isLeft ? Side.Left : Side.Right;
        Eye active=isLeft ? eyeL : eyeR;
        double sign=isLeft ? 1 : -1;
        // A following eye opening up cannot make the primary evidence any
        // stronger than the difference at the two deepest contractions.
        double advantage=Math.Min(sign*lead,sign*peakLead);
        // Do not classify a reopening difference, or a difference present
        // only because the previous movement ended with unequal openings.
        if(!active.Closing || advantage<.02 || sign*(fallL-fallR)<.02) return false;
        if(pending!=Side.None && pending!=side) { Restart(fallL,fallR); return false; }
        if(motion is {} flow)
        {
            double own=(isLeft ? flow.Left : flow.Right).Travel.Net;
            double other=(isLeft ? flow.Right : flow.Left).Travel.Net;
            if(own<=-1 && active.PeakFall-active.Fall>=.05)
            {
                Restart(fallL,fallR);
                return false;
            }
            // A stationary companion is fine. Substantial reopening of the
            // companion can imitate a strong lead in a relaxation period.
            if(other<-.5 || own<=-1 || flow.Leading!=Side.None && flow.Leading!=side)
                motionSide=Side.None;
            else if(flow.Leading==side && own>=2 && own-other>=1)
            {
                motionVotes=motionSide==side && Ms(lastMotion,at)<=50 ? motionVotes+1 : 1;
                motionSide=side;
                lastMotion=at;
            }
        }
        // Strong band evidence stands on its own when motion is unavailable.
        // Allow a brief plateau after two matching contraction measurements.
        bool primary=advantage>=.09 || advantage>=.05 && sign*riseLead>=5;
        bool supported=motionSide==side && Ms(lastMotion,at)<=HoldMs;
        if(!primary && !supported) return false;
        pending=side;
        if(leadSince==0) leadSince=at;
        lastVote=at;
        votes++;
        if(votes<3 || Ms(leadSince,at)<LeadMs || Ms(active.Since,at)<HoldMs) return false;
        if(!primary)
        {
            if(motionVotes<2) return false;
            if(isLeft) assistedLeft++; else assistedRight++;
        }
        return true;
    }

    private void Restart(double fallL,double fallR)
    {
        Disarm();
        eyeL.Reset(fallL);
        eyeR.Reset(fallR);
        primed=true;
    }

    internal void Add(long at,double l,double r,double? lh,double? rh,long now,TailMotion.Result? motion=null)
    {
        lock(gate)
        {
            if(origin==0) origin=at;
            if(at<=previous) throw new InvalidDataException("lamp frame order");
            double gap=previous==0 ? 0 : Ms(previous,at);
            if(gap>65) Disarm();
            previous=at;
            valid=now>=at && Ms(at,now)<100 && l is >=0 and <=100 && r is >=0 and <=100 &&
                lh is >0 and <=40 && rh is >0 and <=40;
            if(!valid) { missing++; Disarm(); return; }
            if(hybrid && motion is {} measured)
            {
                windows++;
                if(measured.StrictAvailable) strictWindows++;
            }
            double a=lh!.Value,b=rh!.Value;
            if(!ready)
            {
                // Robust open-side quartiles from paired, non-closed frames.
                if(Math.Max(l,r)<65)
                {
                    if(samples++==0) firstQuiet=at;
                    lastQuiet=at;
                    openL.Add(100-l); openR.Add(100-r);
                    heightL.Add(a); heightR.Add(b);
                }
                if(Ms(origin,at)<PrepareMs || samples<30 || Ms(firstQuiet,lastQuiet)<1000) return;
                baseL=100-openL.UpperQuartile; baseR=100-openR.UpperQuartile;
                wideL=heightL.UpperQuartile; wideR=heightR.UpperQuartile;
                if(wideL<5 || wideR<5) return;
                ready=true;
            }
            // Small natural openings are normal. Compare each eye to itself.
            double riseL=l-baseL,riseR=r-baseR;
            double fallL=1-a/wideL,fallR=1-b/wideR;
            if(!primed) { Restart(fallL,fallR); return; }
            bool idle=eyeL.Since==0 && eyeR.Since==0;
            eyeL.Observe(at,l,riseL,fallL,idle,hybrid);
            eyeR.Observe(at,r,riseR,fallR,idle,hybrid);
            double lead=eyeL.Fall-eyeR.Fall;
            if(!directionSet)
            {
                if(eyeL.Recovered || eyeR.Recovered)
                {
                    if(pending==Side.None) ambiguous++;
                    Restart(fallL,fallR);
                    return;
                }
                // Accept a later lead as the eye narrows. Asymmetric reopening
                // alone cannot create a lead in the deepest narrowing reached.
                double peakLead=eyeL.PeakFall-eyeR.PeakFall;
                double leftLead=Math.Min(lead,peakLead),rightLead=Math.Min(-lead,-peakLead);
                if(hybrid)
                {
                    if(!HybridVote(at,lead,peakLead,fallL,fallR,riseL-riseR,motion)) return;
                }
                else if(sustained)
                {
                    // A difference in how far the eyes reopened can create a
                    // local lead even when the original openings show a tie.
                    leftLead=Math.Min(leftLead,fallL-fallR);
                    rightLead=Math.Min(rightLead,fallR-fallL);
                    Side side=eyeL.Closing && leftLead>=.05 ? Side.Left :
                        eyeR.Closing && rightLead>=.05 ? Side.Right : Side.None;
                    if(side==Side.None)
                    {
                        pending=Side.None;
                        leadSince=0;
                        return;
                    }
                    if(pending!=Side.None && pending!=side) { Restart(fallL,fallR); return; }
                    pending=side;
                    if(leadSince==0 || gap>50) leadSince=at;
                    Eye active=side==Side.Left ? eyeL : eyeR;
                    if(Ms(leadSince,at)<LeadMs || Ms(active.Since,at)<HoldMs) return;
                    // Recheck at the actual lighting frame, including the score
                    // support for a weaker image difference.
                    double advantage=side==Side.Left ? leftLead : rightLead;
                    double scoreLead=side==Side.Left ? riseL-riseR : riseR-riseL;
                    if(advantage<.09 && scoreLead<5) return;
                }
                else
                {
                    // Original v3, retained for offline regression only.
                    Side vote=eyeL.Closing && (leftLead>=.09 || leftLead>=.05 && riseL-riseR>=5) ? Side.Left :
                        eyeR.Closing && (rightLead>=.09 || rightLead>=.05 && riseR-riseL>=5) ? Side.Right : Side.None;
                    if(vote==Side.None) { pending=Side.None; return; }
                    if(pending==Side.None) { pending=vote; return; }
                    if(pending!=vote) { Restart(fallL,fallR); return; }
                }
                directionSet=true;
            }
            // The companion may follow, but cannot contribute to the timer.
            bool isLeft=pending==Side.Left;
            double margin=isLeft ? lead : -lead;
            Eye target=isLeft ? eyeL : eyeR;
            if(target.Recovered || margin<-.10) { Restart(fallL,fallR); return; }
            if(lit!=Side.None || Ms(target.Since,at)<HoldMs) return;
            if(!target.Closing) { Restart(fallL,fallR); return; }
            lit=pending;
            if(isLeft) left++; else right++;
        }
    }
    internal readonly record struct State(bool Ready,bool Fresh,int Left,int Right,Side Lit);
    // Read-only diagnostics for the private instance in the guided comparison.
    // No cue, prompt time or expected side is supplied to Add.
    internal readonly record struct Trace(bool Ready,bool Valid,double WideL,double WideR,
        long Start,Side Locked,Side Lit,double Lead);
    internal Trace Inspect()
    {
        lock(gate)
        {
            long first=eyeL.Since==0 || eyeR.Since==0 ? Math.Max(eyeL.Since,eyeR.Since) : Math.Min(eyeL.Since,eyeR.Since);
            return new(ready,valid,wideL,wideR,primed ? first : 0,directionSet ? pending : Side.None,lit,
                primed ? 100*(eyeL.Fall-eyeR.Fall) : 0);
        }
    }
    internal State Read(long now)
    {
        lock(gate)
        {
            bool fresh=valid && Ms(previous,now)<100;
            return new(ready,fresh,left,right,fresh ? lit : Side.None);
        }
    }
    internal string Report()
    {
        lock(gate) return FormattableString.Invariant($"LAMPS v={(hybrid?5:sustained?4:3)} ready={ready} quiet={samples} holdMs={HoldMs} baseScore={baseL:F1},{baseR:F1} baseBand={wideL:F1},{wideR:F1} left={left} right={right} missing={missing} ambiguous={ambiguous} interrupted={shortHolds}")+
            (sustained ? $" leadMs={LeadMs}" : "")+
            (hybrid ? $" motionWindows={windows} strictWindows={strictWindows} assisted={assistedLeft},{assistedRight}" : "");
    }
}
