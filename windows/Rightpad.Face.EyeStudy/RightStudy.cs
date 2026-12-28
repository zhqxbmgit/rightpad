namespace Rightpad.Face.EyeStudy;

// Shared by the synthetic study and the observation-only comparison.
// Every plan keeps the existing left path and one vote per rest-to-rest cycle.
internal enum RightPlan { Standard70, Short, Joint, Confirm }
internal enum RightPath { None, Standard, Short, Joint, Confirm }
internal enum RightDetail
{
    None, NoRest, StandardGate, Partial, GapMargin, ScoreMargin, TooBrief,
    GapLead, BlinkLead, Ready, Clock, InvalidBlink, Missing, NoPriorEvidence,
    Expired, NotNegative, LeftMissing, LeftFollow, LeftOpening, RightOpening,
    BlinkFollow, CheckPending, Confirmed
}

internal sealed class RightStudy
{
    private readonly DirectionStudy geometry;
    private readonly EarlyStudy.Trial standard;
    private readonly EarlyStudy.Trial? shorter;
    private readonly RightPlan plan;
    private readonly int leadMs,checkMs;
    private long previous=-1, rightGap=-1, leftGap=-1, rightBlink=-1, leftBlink=-1;
    private long start=-1,confirmStart=-1,first60=-1,confirmedThrough=-1;
    private bool reported,ready,confirming,blocked=true;
    private double priorLeft,priorRightScore;

    internal RightPath Path { get; private set; }
    internal long StrongSpan { get; private set; }
    internal long CheckSpan { get; private set; }
    internal int ConfirmSamples { get; private set; }
    internal long Steps { get; private set; }
    internal Gate StandardGate { get; private set; }
    internal Side EvidenceSide=>standard.EvidenceSide;
    internal RightDetail Detail { get; private set; }=RightDetail.NoRest;
    internal long BranchStopMs { get; private set; }=-1;

    internal void PrimeRest()
    {
        if(previous>=0) throw new InvalidOperationException("Late right preparation");
        standard.PrimeRest();
        shorter?.PrimeRest();
        Rest();
    }

    internal RightStudy(DirectionStudy geometry, EarlyStudy reference, RightPlan plan,
        int shortMs=35,int leadMs=20,int checkMs=15)
    {
        this.geometry=geometry;
        this.plan=plan;
        this.leadMs=leadMs;
        this.checkMs=checkMs;
        standard=reference.Start(Variant.SquintAssist);
        if(plan==RightPlan.Short) shorter=reference.Start(Variant.SquintAssist,shortMs);
    }

    private Side Vote(Side side,RightPath path)
    {
        reported=true;
        Path=path;
        return side;
    }

    private Side Stop(RightDetail reason=RightDetail.Clock)
    {
        Detail=reason;
        BranchStopMs=previous;
        blocked=true;
        ready=false;
        return Side.None;
    }

    private void Rest()
    {
        reported=ready=confirming=blocked=false;
        start=confirmStart=rightGap=leftGap=rightBlink=leftBlink=first60=confirmedThrough=-1;
        StrongSpan=CheckSpan=ConfirmSamples=0;
        BranchStopMs=-1;
        Path=RightPath.None;
        Detail=RightDetail.None;
    }

    // Only a right-side negative projection can open this check. The original
    // geometric run has already ended. New scores may confirm a fixed earlier
    // direction, never originate one or add time to the geometric run.
    private Side Confirm(Signals s,Pair p)
    {
        long now=s.Frame.Ms;
        var q=p.R.Quality;
        if(!ready) return Stop(RightDetail.NoPriorEvidence);
        if(now-confirmedThrough>80 || now-first60>180) return Stop(RightDetail.Expired);
        if(p.R.Status!=Status.Insufficient || !q.Axis || q.Negative==0 || q.Missing!=0 || q.Over!=0)
            return Stop(RightDetail.NotNegative);
        if(p.L.Status!=Status.Full) return Stop(RightDetail.LeftMissing);
        if(p.L.High>=75) return Stop(RightDetail.LeftFollow);
        if(p.L.Low<priorLeft-5) return Stop(RightDetail.LeftOpening);
        if(!s.BlinkValid) return Stop(RightDetail.InvalidBlink);
        if(s.BlinkR<60 || s.BlinkR<priorRightScore-5) return Stop(RightDetail.RightOpening);
        if(s.BlinkL>=60 || -s.Blink<15) return Stop(RightDetail.BlinkFollow);
        if(!confirming)
        {
            confirming=true;
            confirmStart=now;
        }
        ConfirmSamples++;
        CheckSpan=now-confirmStart;
        if(ConfirmSamples<2 || CheckSpan<checkMs)
        {
            Detail=RightDetail.CheckPending;
            return Side.None;
        }
        Detail=RightDetail.Confirmed;
        return Vote(Side.Right,RightPath.Confirm);
    }

    internal Side Step(Signals s)
    {
        long now=s.Frame.Ms;
        if(now<=previous)
        {
            Stop();
            throw new InvalidDataException("right study order");
        }
        long dt=previous<0 ? 0 : now-previous;
        previous=now;
        var d=standard.Step(s);
        StandardGate=d.Reason;
        Steps++;
        var fast=shorter?.Step(s);
        if(d.Reason==Gate.Rest)
        {
            Rest();
            return Side.None;
        }
        if(reported) return Side.None;
        if(d.Candidate!=Side.None) return Vote(d.Candidate,RightPath.Standard);
        if(fast?.Candidate==Side.Right) return Vote(Side.Right,RightPath.Short);
        if(plan is RightPlan.Standard70 or RightPlan.Short || blocked) return Side.None;
        if(dt>50 || !s.BlinkValid) return Stop(dt>50 ? RightDetail.Clock : RightDetail.InvalidBlink);

        Pair p=geometry.Read(s.Frame,true);
        if(!p.Valid || confirming)
            return plan==RightPlan.Confirm ? Confirm(s,p) : Stop(RightDetail.Missing);

        if(d.Reason is Gate.Reversal or Gate.BothClosed or Gate.NoBaseline or Gate.NoReference
            or Gate.Gap or Gate.Reopening or Gate.Expired or Gate.NoRest or Gate.InvalidBlink)
            return Stop(RightDetail.StandardGate);
        if(first60<0 && p.Peak>=60) first60=now;
        if(rightGap<0 && p.R.Low>=35) rightGap=now;
        if(leftGap<0 && p.L.High>=35) leftGap=now;
        if(rightBlink<0 && s.BlinkR>=35) rightBlink=now;
        if(leftBlink<0 && s.BlinkL>=35) leftBlink=now;

        // The old trial must actually be accumulating outside the personal
        // range. Require direct, full, same-capture evidence on both sides.
        Detail=d.Reason!=Gate.Accumulating ? RightDetail.StandardGate :
            p.L.Status!=Status.Full || p.R.Status!=Status.Full ? RightDetail.Partial :
            p.R.Low<70 || -p.MaxDifference<30 ? RightDetail.GapMargin :
            -s.Blink<15 || s.BlinkR<50 || s.BlinkL>=60 ? RightDetail.ScoreMargin : RightDetail.None;
        if(Detail!=RightDetail.None)
        {
            ready=false;
            start=-1;
            return Side.None;
        }
        if(start<0) start=now;
        StrongSpan=now-start;
        Detail=StrongSpan<15 ? RightDetail.TooBrief :
            rightGap<0 || leftGap-rightGap<leadMs ? RightDetail.GapLead :
            rightBlink<0 || leftBlink-rightBlink<leadMs ? RightDetail.BlinkLead : RightDetail.Ready;
        ready=Detail==RightDetail.Ready;
        if(!ready) return Side.None;
        confirmedThrough=now;
        priorLeft=p.L.Low;
        priorRightScore=s.BlinkR;
        return plan==RightPlan.Joint ? Vote(Side.Right,RightPath.Joint) : Side.None;
    }
}
