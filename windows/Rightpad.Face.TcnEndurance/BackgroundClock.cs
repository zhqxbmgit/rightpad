using Rightpad.Face.Binocular;
using Rightpad.Face.EyeActions;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.LoadStudy;

// The desk observation has no game, focus or presentation timeline. The
// stopwatch keeps counting gaps even while the action session is disarmed.
internal sealed class BackgroundClock
{
#if TCN_SHORT
    internal const int Seconds=180, CaptureLimit=360;
    internal const string Grant="OnsetContinuity180";
#else
    internal const int Seconds=1800, CaptureLimit=1850;
    internal const string Grant="OnsetContinuity1800";
#endif
    internal const int Minutes=Seconds/60;
    internal const long Warm=4_000_000;
    private readonly object gate=new();
    private readonly Func<long> clock;
    private readonly long opened;
    private long last,beat,source=-1,progress,delivery,waitSince,waitUs;
    private int losses;
    private Slice? window;
    private End reason;
    private Cutoff? cutoff;
    internal Cutoff? CutShort { get { lock(gate) return reason==End.Timeout ? cutoff : null; } }
    internal bool Releasing { get { lock(gate) return reason==End.Complete || CutShort!=null; } }
    internal Slice? Window { get { lock(gate) return window; } }
    internal End Reason { get { lock(gate) return reason; } }
    internal bool Ending=>Reason!=End.None;
    internal Continuity? Stats { get; private set; }

    internal BackgroundClock(Func<long> clock)
    {
        this.clock=clock;
        opened=last=beat=clock();
    }

    private long Check()
    {
        long now=clock();
        if(reason!=End.None) return now;
        if(now<last) reason=End.Clock;
        else if(now-beat>=Round.Heartbeat) reason=End.Heartbeat;
        else if(delivery>0 && now-delivery>=Round.NoFrame) reason=End.Device;
        // A wait can start before the first prediction or during warm-up.
        // Stop it on the same deadline, without fabricating measured time.
        else if(waitSince>0 && (window==null || waitSince<window.Value.From) &&
            now-waitSince>=Round.NoFrame)
        {
            cutoff=new("Setup",window is Slice s ? Math.Max(0,now-s.From) : 0,0,now-waitSince);
            reason=End.Timeout;
        }
        else if(window is not Slice run)
        {
            if(now-opened>=25_000_000) reason=End.Timeout;
        }
        else if((cutoff=Stats!.CheckCoverage(now))!=null) reason=End.Timeout;
        else if(waitSince==0 && now-progress>=Round.NoFrame) reason=End.Device;
        else if(now>=run.Until) reason=End.Complete;
        last=now;
        return now;
    }

    internal Slice Begin(int seconds)
    {
        lock(gate)
        {
            long now=Check();
            Require(window==null && reason==End.None && progress>0 && now-progress<Round.NoFrame &&
#if TCN_GAME_FIXTURE
                seconds is 1800 or 60 or 180,"Start");
#else
                seconds==Seconds,"Start");
#endif
            long start=now+Warm;
            var bounds=new Slice(Mode.On,default,0,start,start+seconds*1_000_000L);
            Stats=new(bounds);
            window=bounds;
            return bounds;
        }
    }
    internal void Watch() { lock(gate) Check(); }
    internal void Observe(Safety desktop)
    {
        lock(gate)
        {
            long now=Check();
            if(reason!=End.None) return;
            if(!desktop.Healthy || !desktop.Responsive || !desktop.Connected || !desktop.Reachable)
                reason=End.Control;
            else beat=now;
        }
    }
    internal void Fault() { lock(gate) reason=End.Fault; }
    internal void Stop() { lock(gate) reason=End.User; }

    // No automatic re-entry. No prediction or action is attributed to
    // this gap. Source, UI and absolute deadlines remain live throughout.
    internal void TrackTarget(bool needsConfirmation)
    {
        lock(gate)
        {
            long now=Check();
            if(reason!=End.None || !needsConfirmation || waitSince!=0) return;
            waitSince=now;
            if(window is Slice run && now>=run.From) losses++;
        }
    }
    internal void Confirmed()
    {
        lock(gate)
        {
            long now=Check();
            if(reason!=End.None) return;
            Require(waitSince!=0,"No pending target");
            if(window is Slice run) waitUs+=Math.Max(0,now-Math.Max(waitSince,run.From));
            waitSince=0;
            // A new explicitly armed interval gets its own progress deadline.
            // No synthetic measurement or observation at this boundary.
            progress=now;
        }
    }
    internal (int Losses,long WaitingUs) Waiting
    {
        get
        {
            lock(gate)
            {
                var run=window!.Value;
                long tail=waitSince>0?Math.Max(0,Math.Min(last,run.Until)-Math.Max(waitSince,run.From)):0;
                return (losses,waitUs+tail);
            }
        }
    }
    internal (bool Count,long Now) FinishFrame(Ticket key,Evidence value)
    {
        lock(gate)
        {
            long now=Check();
            if(reason!=End.None) return (false,now);
            if(key.Source>source) { source=key.Source; delivery=now; }
            bool valid=value!=Evidence.Missing && key.Current(now) && waitSince==0;
            if(valid) progress=now;
            Stats?.Record(key,now,valid);
            return (window is Slice run && key.ArrivalUs>=run.From,now);
        }
    }
}

internal sealed partial class OnsetStream
{
    private (VersionTag Version,long At)? clicked;
    internal bool WaitingForFreshFrame { get { lock(gate) return clicked.HasValue; } }
    // Bind the click to a single continuously tracked candidate. Committing
    // immediately on a stale button frame can leave almost no capture budget.
    internal bool Confirm(VersionTag shown)
    {
        lock(gate)
        {
            if(disposed || stopped) return false;
            round.Watch();
            if(!Running()) return false;
            var current=State;
            if(!current.NeedConfirmation || current.Version!=shown || current.Confirmation==null ||
                clicked.HasValue) return false;
            clicked=(shown,clock());
            return true;
        }
    }
    private void ApplyUserConfirmation(Ticket key,bool good)
    {
        if(clicked is not { } click) return;
        var current=State;
        long t=clock();
        if(!good || !current.NeedConfirmation || current.Version!=click.Version ||
            current.Confirmation is not Request request || t-click.At>=Ticket.Deadline ||
            !key.Current(t) || stopped || round.Ending)
        {
            clicked=null;
            return;
        }
        if(key.ArrivalUs<=click.At) return;
        clicked=null;
        if(session.Confirm(request)) round.Confirmed();
    }
}
