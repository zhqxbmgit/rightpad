using Rightpad.Face.Binocular;
using static Rightpad.Face.Binocular.Intent;

namespace Rightpad.Face.PersonalFit;

// Only two one-dimensional histograms from reliable preview frames.
// Never update the reference with gestures or carry it into another run.
internal sealed class NaturalReference
{
    private readonly int[] normal=new int[51],relaxed=new int[51];
    private double minNone,minRelax;
    private long first,last;
    internal int Frames { get; private set; }
    internal int Candidates { get; private set; }
    internal bool Adapted { get; private set; }
    internal bool Frozen { get; private set; }
    internal bool Empty=>!Frozen && Frames==0 && minNone==0 && minRelax==0 &&
        normal.All(i=>i==0) && relaxed.All(i=>i==0);

    internal void Clear()
    {
        Frames=Candidates=0;
        Adapted=Frozen=false;
        minNone=minRelax=0;
        first=last=0;
        Array.Clear(normal);
        Array.Clear(relaxed);
    }

    internal void Preview(long at,Scores s,Evidence e)
    {
        if(Frozen) return;
        Frames++;
        if(e is not (Evidence.Rest or Evidence.Reject) ||
            s.None<.45 || s.Relax<.38 || s.None-Math.Max(s.Left,s.Right)<.12) return;
        if(Candidates++==0) first=at;
        last=at;
        normal[(int)(s.None*50)]++;
        relaxed[(int)(s.Relax*50)]++;
    }

    private double Median(int[] bins)
    {
        int n=0;
        for(int i=0;i<bins.Length;i++)
            if((n+=bins[i])*2>=Candidates) return i/50.0;
        throw new InvalidOperationException("Missing neutral sample");
    }

    internal void Freeze()
    {
        if(Frozen) return;
        Adapted=Candidates>=5 && last-first>=80_000 && Candidates*3>=Frames;
        if(Adapted)
        {
            minNone=Math.Clamp(Median(normal)-.14,.46,.59);
            minRelax=Math.Clamp(Median(relaxed)-.16,.38,.56);
        }
        // A preview with no trustworthy reference cannot relax any threshold.
        Array.Clear(normal);
        Array.Clear(relaxed);
        first=last=0;
        Frozen=true;
    }

    internal bool Near(Scores s,Evidence e)=>Adapted && e==Evidence.Reject &&
        s.None>=minNone && s.Relax>=minRelax && s.None-Math.Max(s.Left,s.Right)>=.12;
}

internal enum RecoveryBlock { Initial, NoReturn, Timeout, Veto, Conflict, Gap, TooClose, Other }

// A steady return and a new two-frame side onset are separate requirements.
// Time alone cannot authorize an action and a veto cannot count as open.
internal sealed class Recovery
{
    private Intent pending,active,peakSide,lastLit,previousSide,trend;
    private double peak,peakRelax;
    private int strong,near,fall;
    private long nearAt,fallAt,openAt,lastLitAt,firstSide;
    private bool ready,afterVeto;
    private RecoveryBlock blocked,entry;
    internal readonly int[] Denied=new int[8];
    internal int Starts,Returned,Relative,Extended;
    internal Intent Light=>active;

    private void ForgetPeak()
    {
        peakSide=None;
        peak=peakRelax=0;
    }

    private void ClearOpen()
    {
        strong=near=fall=0;
        nearAt=fallAt=0;
    }

    private void Disarm(RecoveryBlock reason)
    {
        ready=false;
        active=pending=trend=None;
        openAt=0;
        blocked=reason;
    }

    internal void Break()
    {
        Disarm(RecoveryBlock.Gap);
        ClearOpen();
        ForgetPeak();
        afterVeto=false;
        previousSide=lastLit=None;
        lastLitAt=firstSide=0;
    }

    private void Remember(Intent side,Scores s)
    {
        double value=side==Left?s.Left:s.Right;
        if(peakSide!=side || value>peak) {peakSide=side;peak=value;peakRelax=s.Relax;}
    }

    private bool Falling(Scores s,Evidence e,NaturalReference reference)
    {
        if(!reference.Adapted || afterVeto || peakSide==None || e!=Evidence.Reject) return false;
        double side=peakSide==Left?s.Left:s.Right;
        // Weak, but sustained, returns only count with reciprocal evidence
        // from the same CNN. Neither a one-sided dip nor the other eye suffices.
        return peak-side>=.38 && s.Relax-peakRelax>=.14 && s.Relax>=.38 &&
            s.None>=.45 && s.None-Math.Max(s.Left,s.Right)>=.10;
    }

    private void Open(long t,Scores s,Evidence e,bool closeToNormal,NaturalReference reference)
    {
        active=None;
        bool exact=e==Evidence.Rest;
        bool soft=exact || closeToNormal;
        bool relative=Falling(s,e,reference);
        strong=exact?strong+1:0;
        if(soft) { if(near++==0) nearAt=t; } else near=0;
        if(relative || soft) { if(fall++==0) fallAt=t; } else fall=0;
        bool trusted=strong>=2 || near>=3 && t-nearAt>=40_000;
        bool recovered=!trusted && relative && fall>=4 && t-fallAt>=65_000;
        if(trusted || recovered)
        {
            if(!ready) { Returned++; if(recovered) Relative++; }
            ready=true;
            openAt=t;
            pending=trend=None;
            afterVeto=false;
            ForgetPeak();
        }
        else if(ready)
        {
            // A tentative onset may be interrupted, never bridged.
            pending=None;
            if(soft) { openAt=t;trend=None; }
            if(t-openAt>200_000)
            {
                // Only a consistent approach to one eye can extend the
                // original transition window. A flat uncertain run cannot.
                var lead=s.Left>=.45 && s.Left-Math.Max(s.Right,s.None)>=.12?Left:
                    s.Right>=.45 && s.Right-Math.Max(s.Left,s.None)>=.12?Right:None;
                if(lead==None || t-openAt>420_000) Disarm(RecoveryBlock.Timeout);
                else if(trend!=None && trend!=lead) Disarm(RecoveryBlock.Conflict);
                else trend=lead;
            }
        }
    }

    internal void Next(long t,Scores s,Evidence e,bool nearOpen,NaturalReference reference)
    {
        Intent side=e==Evidence.Left?Left:e==Evidence.Right?Right:None;
        bool first=side!=previousSide;
        previousSide=side;
        if(e is Evidence.Veto or Evidence.Missing)
        {
            Disarm(RecoveryBlock.Veto);
            afterVeto=true;
            ClearOpen();
            ForgetPeak();
            return;
        }
        if(side==None)
        {
            Open(t,s,e,nearOpen,reference);
            return;
        }
        ClearOpen();
        if(active==side) { lastLitAt=t;Remember(side,s);return; }
        if(first)
        {
            firstSide=t;
            if(active!=None || pending!=None && pending!=side || trend!=None && trend!=side)
            {
                Disarm(RecoveryBlock.Conflict);
                afterVeto=true;
                ForgetPeak();
            }
            // Do not let a paused long closure fire later as the guard expires.
            if(ready && side==lastLit && t-lastLitAt<=120_000)
                Disarm(RecoveryBlock.TooClose);
            if(ready && (t-openAt>420_000 || t-openAt>250_000 && trend!=side))
                Disarm(RecoveryBlock.Timeout);
            entry=ready?RecoveryBlock.Other:blocked;
            pending=ready?side:None;
            Remember(side,s);
            return;
        }
        if(!ready || pending!=side)
        {
            if(firstSide!=0) { Denied[(int)entry]++;firstSide=0; }
            if(side==lastLit) lastLitAt=t;
            Remember(side,s);
            return;
        }
        if(firstSide-openAt>250_000) Extended++;
        Starts++;
        Disarm(RecoveryBlock.NoReturn);
        active=lastLit=side;
        lastLitAt=t;
        Remember(side,s);
    }
}
