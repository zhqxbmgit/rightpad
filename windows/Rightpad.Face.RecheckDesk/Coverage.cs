namespace Rightpad.Face.EyeActions;

internal readonly record struct TimespanSummary(long ElapsedUs,long RunningUs,long CoveredUs,
    long WaitingUs,long LongestUs,int Reviewed)
{
    internal string Pack() => string.Join(',',RunningUs,CoveredUs,WaitingUs,LongestUs,Reviewed);
    internal string Line =>
        $"有效判定 {CoveredUs/1e6:F2} 秒    等待确认 {WaitingUs/1e6:F2} 秒    最长中断 {LongestUs/1e6:F2} 秒";
}

// Session clock only. Neither UI repaint frequency nor model frame rate is
// a clock. Charge the interval which just ended to the PREVIOUS state.
internal sealed partial class Session
{
    private Coverage coverage;

    private struct Coverage
    {
        private long start,last,validUntil,gap;
        private long running,covered,waiting,longest;
        private bool active,needsClick;

        private void Advance(long at)
        {
            if(active && at>last)
            {
                running+=at-last;
                if(needsClick) waiting+=at-last;
                if(validUntil>last)
                {
                    covered+=Math.Min(at,validUntil)-last;
                    // Even a late timer cannot extend a stale decision.
                    if(at>=validUntil) gap=validUntil;
                }
                if(gap!=0) longest=Math.Max(longest,at-gap);
            }
            last=at;
        }

        internal void Transition(long at,bool on,bool canDecide,bool wait,bool loss,long acceptedUntil)
        {
            Advance(at);
            active=on;
            if(on && start==0) start=at;
            needsClick=on && !canDecide && wait;
            if(!on)
            {
                validUntil=gap=0;
                return;
            }
            if(acceptedUntil>at)
            {
                gap=0;
                validUntil=acceptedUntil;
            }
            else if(!canDecide)
            {
                if(gap==0 && (loss || validUntil>0)) gap=at;
                validUntil=0;
            }
        }

        internal TimespanSummary ReadAt(long at,int reviewed)
        {
            if(active) Advance(at);
            return new(start==0 ? 0 : last-start,running,covered,waiting,longest,reviewed);
        }
    }

    private void ObserveTiming()
    {
        // Same admission as Comparison.Frames, sampled before its observer
        // consumes lastCapture. Lock, review and confirmation give NO credit.
        bool on=phase==Phase.Running;
        bool locked=on && target!=0;
        bool accepted=locked && version==observedVersion && lastCapture!=observedCapture;
        bool loss=version!=observedVersion && recovery is {Pending:true} &&
            reason is Cause.Missing or Cause.InvalidFrame or Cause.TargetLost or Cause.Expired;
        if(request!=null) timingWait=true;
        if(!on || !requireConfirmation || locked) timingWait=false;
        coverage.Transition(now,on,locked,timingWait,loss,accepted?fresh:0);
    }
    // Same latch as ConfirmationNotice. Do not split a wait on token churn.
    private bool timingWait;

    internal TimespanSummary Times()
    {
        lock(sync)
        {
            var copy=coverage;
            return copy.ReadAt(phase==Phase.Running ? Math.Max(now,clock()) : now,recovery?.Reviewed??0);
        }
    }
}
