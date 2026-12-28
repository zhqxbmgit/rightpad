namespace Rightpad.Face.EyeActions;

// One classification, two consumers. The reference is the unchanged AutoFit
// lamp latch. It has no bindings and cannot confirm a target or affect actions.
internal readonly record struct LampReport(
    int LeftStarts,int RightStarts,int Matched,int Blocked,int OtherStarts,int ActionOnly,
    int Losses,int Expiries,long ReadyUs,long SearchUs,long ConfirmUs,long PausedUs,
    int Frames,int LeftRuns,int RightRuns,int LeftPairs,int RightPairs,bool Changed)
{
    internal int Starts=>LeftStarts+RightStarts;
    internal bool Valid(long presses)=>Starts==Matched+Blocked+OtherStarts &&
        presses==Matched+ActionOnly && LeftPairs<=LeftRuns && RightPairs<=RightRuns;

    internal string Note=>Changed?"设置有调整，按当前设置统计":
        Blocked>0?$"找回目标或等待确认时，原试灯另亮了 {Blocked} 次":
        OtherStarts+ActionOnly>0?"两路有差异，需核对触发时机":
        Starts==0?"两路都未触发，无法判断漏触发次数":
        "两路逐次一致，实际手感以本人体验为准";
    internal string Totals()=>
        $" lamps={LeftStarts},{RightStarts} matches={Matched} gated={Blocked} other={OtherStarts},{ActionOnly}"+
        $" losses={Losses},{Expiries} ms={ReadyUs/1000},{SearchUs/1000},{ConfirmUs/1000},{PausedUs/1000}"+
        $" frames={Frames} runs={LeftRuns},{RightRuns} pairs={LeftPairs},{RightPairs} changed={(Changed?1:0)}";
}

internal sealed partial class Session
{
    private FourWays? study;
    private FreeStudy? free;

    internal void Attach(FourWays guided)
    {
        lock(sync) {
            if(study!=null || free!=null || phase!=Phase.Paused || interval!=Interval.Before || plan!=Plan.DefaultTaps)
                throw new InvalidOperationException("Comparison must start with default taps");
            study=guided;
        }
    }

    internal void AttachFree(FreeStudy selfPaced)
    {
        lock(sync) {
            if(study!=null || free!=null || phase!=Phase.Paused || interval!=Interval.Before || plan!=Plan.DefaultTaps)
                throw new InvalidOperationException("Free comparison must start with default taps");
            free=selfPaced;
        }
    }

    internal FreeStep FreeProgress()
    {
        lock(sync) {
            if(phase!=Phase.Running || target==0 || free==null) return default;
            return free.Advance(clock());
        }
    }

    internal GuideStep Guide()
    {
        lock(sync) {
            if(phase!=Phase.Running || target==0 || study==null) return default;
            return study.Advance(clock());
        }
    }

    private enum Interval { Before, Ready, Searching, Confirming, Paused, Finished }
    private Interval interval;
    private long intervalStart;
    private VersionTag observed;
    private bool acquired;
    private Signals? reference;
    private LampReport report;
    private Intent streak;
    private bool paired;

    private void Account(long at)
    {
        long us=Math.Max(0,at-intervalStart);
        intervalStart=at;
        report=interval switch {
            Interval.Ready=>report with {ReadyUs=report.ReadyUs+us},
            Interval.Searching=>report with {SearchUs=report.SearchUs+us},
            Interval.Confirming=>report with {ConfirmUs=report.ConfirmUs+us},
            Interval.Paused=>report with {PausedUs=report.PausedUs+us},
            _=>report
        };
    }

    partial void ObserveTransition()
    {
        if(interval==Interval.Finished || interval==Interval.Before && phase!=Phase.Running) return;
        var next=phase switch {
            Phase.Paused=>Interval.Paused,
            Phase.Running when target!=0=>Interval.Ready,
            Phase.Running when request!=null=>Interval.Confirming,
            Phase.Running=>Interval.Searching,
            _=>Interval.Finished
        };
        bool wasReady=interval==Interval.Ready;
        bool confirming=interval==Interval.Confirming && next==Interval.Ready && reason==Cause.Ready;
        if(next!=interval) {
            Account(now);
            if(interval==Interval.Ready && next==Interval.Searching)
                report=report with {Losses=report.Losses+1,Expiries=report.Expiries+(reason==Cause.Expired?1:0)};
            interval=next;
        }
        if(next==Interval.Ready) acquired=true;
        if(next==Interval.Ready && plan!=Plan.DefaultTaps) report=report with {Changed=true};
        if(observed==version) return;
        // A missing/expired frame, manual release or pause cancels the old
        // candidate too. It can rearm from new rest frames during confirmation.
        observed=version;
        if(wasReady) free?.Break();
        study?.Break();
        if(confirming) return; // The original lamp has no second confirmation.
        reference?.Stop();
        reference=null;
        streak=None;
        paired=false;
    }

    partial void ObserveVisible(Ticket key,Evidence evidence,bool admitted,long priorChanges)
    {
        // Both start immediately after the same initial target acquisition.
        // After loss keep observing fresh classifications, even while the action
        // path is waiting for the user's confirmation. Never replay a blocked hit.
        if(!acquired || interval==Interval.Finished) return;
        reference??=new Signals();
        var prior=reference.Starts;
        var light=reference.Receive(key,now,evidence);
        bool start=reference.Starts!=prior;
        var press=actions.Count>priorChanges && actions.Recent(actions.Count) is {Down:true} hit
            ?hit.Eye:None;
        if(admitted) {
            study?.Sample(key,evidence,actions.Light,press);
            free?.Sample(key,evidence,actions.Light,press);
        }
        report=report with {Frames=report.Frames+1};
        if(start) {
            report=light.Side==Left ? report with {LeftStarts=report.LeftStarts+1} :
                report with {RightStarts=report.RightStarts+1};
            report=press==light.Side ? report with {Matched=report.Matched+1} :
                !admitted ? report with {Blocked=report.Blocked+1} :
                report with {OtherStarts=report.OtherStarts+1};
        }
        if(press!=None && (!start || press!=light.Side))
            report=report with {ActionOnly=report.ActionOnly+1};

        // Runs are evidence, not attempts. Count one uninterrupted same-side
        // streak once, and whether it ever reached two samples. No score history.
        Intent side=evidence switch {Evidence.Left=>Left,Evidence.Right=>Right,_=>None};
        if(side!=streak) {
            streak=side;
            paired=false;
            if(side==Left) report=report with {LeftRuns=report.LeftRuns+1};
            if(side==Right) report=report with {RightRuns=report.RightRuns+1};
        } else if(side!=None && !paired) {
            paired=true;
            report=side==Left ? report with {LeftPairs=report.LeftPairs+1} :
                report with {RightPairs=report.RightPairs+1};
        }
    }

    internal LampReport Comparison { get { lock(sync) return report; } }

    internal void FinishComparison()
    {
        lock(sync) {
            // Seal the last candidate and release atomically. Deliberately
            // stopping is not an interruption of a free sequence.
            free?.Finish();
            if(phase==Phase.Running) Interrupt(Cause.Paused);
            study?.Finish();
            if(interval==Interval.Finished) return;
            Account(Math.Max(now,clock()));
            interval=Interval.Finished;
            reference?.Stop();
            reference=null;
        }
    }
}
