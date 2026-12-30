using Rightpad.Face.Binocular;
#if !TCN_ACTIONS
using Rightpad.Face.PersonalFit;
#endif

namespace Rightpad.Face.LoadStudy;

internal enum Mode { Off, Locate, On }
internal enum Phase { Handoff, Starting, Warming, Measuring, Releasing, Finished }
internal enum End { None, Complete, User, Control, Target, Hidden, Timeout, Device, Heartbeat, Fault, Clock, Cleanup, Menu, Unknown, EntryTimeout }
internal enum GameView { Unknown, Playing, Menu }

// Values supplied by the fixture. There is no desktop, phone or game probe.
internal readonly record struct Target(long Window, int Pid, long Created, int Session)
{
    internal bool Valid => Window > 0 && Pid > 0 && Created > 0 && Session > 0;
}
internal readonly record struct Safety(Target? Foreground, bool Reachable = true, bool Connected = true,
    bool Responsive = true, bool Healthy = true, bool Minimized = false, GameView View = GameView.Unknown)
{
    // Reachable means the existing menu exit remains usable. No cursor movement
    // is required in play, and a stationary pointer is not evidence of failure.
    internal End CheckTarget(Target target, bool handoff)
    {
        if (!Connected || !Responsive) return End.Control;
        if (!Reachable || Minimized) return End.Hidden;
        if (!Healthy) return End.Device;
        if (Foreground != target) return handoff && Foreground == null ? End.None : End.Target;
        if (View == GameView.Menu) return handoff ? End.None : End.Menu;
        return View == GameView.Playing ? End.None : End.Unknown;
    }
}

internal readonly record struct Slice(Mode Mode, Target Target, int Scene, long From, long Until)
{
    internal long Duration => Until-From;
}

// One serialised round. A new round needs a separate explicit confirmation.
// The monotonic clock is read *inside* the lock, including on worker callbacks.
internal sealed class Round
{
    private readonly object sync = new();
    private readonly Func<long> clock;
#if !TCN_ACTIONS
    private readonly Signals signals = new();
    internal Light State { get { lock (sync) return signals.State; } }
#endif
    private readonly Target target;
    private readonly Mode mode;
    private readonly long warm, length;
    private readonly int scene;
    private long last, pulse, limit, progress;
    private bool targetSeen;
    private Phase phase;
    private End reason;
    private Slice? window;
    internal Phase Phase { get { lock (sync) return phase; } }
    internal End Reason { get { lock (sync) return reason; } }
    internal Slice? Window { get { lock (sync) return window; } }
    internal bool Ending => Phase >= Phase.Releasing;
    internal bool Usable => Phase == Phase.Finished && Reason == End.Complete;
    internal const int EntryMinutes=3;
    internal const long Heartbeat = 500_000, NoFrame = 2_500_000, Handoff = EntryMinutes*60_000_000L;
    internal long EntrySecondsLeft
    {
        get
        {
            lock (sync) return phase==Phase.Handoff
                ? Math.Clamp(limit-clock()+999_999,0,Handoff)/1_000_000 : 0;
        }
    }

    internal Round(Target selected, int scene, Mode mode, long warmUs, long durationUs, Func<long> clock)
    {
        if (!selected.Valid || scene < 1 || !Enum.IsDefined(mode) ||
            warmUs is < 0 or > 30_000_000 || durationUs is <= 0 or > 28_800_000_000)
            throw new ArgumentException("Invalid run");
        (target,this.scene,this.mode,warm,length,this.clock) = (selected,scene,mode,warmUs,durationUs,clock);
        pulse = last = clock();
        limit = checked(last+Handoff);
    }

    private void EndRound(End why)
    {
        // If the watchdog saw the deadline before the last focus event,
        // invalidate completion until the owner's release is acknowledged.
        if (phase==Phase.Releasing && reason==End.Complete) reason=why;
        if (phase >= Phase.Releasing) return;
        phase = Phase.Releasing;
        reason = why;
#if !TCN_ACTIONS
        signals.Stop();
#endif
    }

    private long Check()
    {
        long now = clock();
        if (phase >= Phase.Releasing) return now;
        if (now < last) EndRound(End.Clock);
        else if (now-pulse >= Heartbeat) EndRound(End.Heartbeat);
        else if (phase==Phase.Handoff && now>=limit) EndRound(End.EntryTimeout);
        else if (phase==Phase.Starting && now>=limit) EndRound(End.Timeout);
        else if (phase is Phase.Warming or Phase.Measuring)
        {
            // A missing result cannot be disguised by a fresh UI heartbeat.
            if (mode != Mode.Off && now-progress >= NoFrame) EndRound(End.Device);
            else if (now >= window!.Value.Until) EndRound(End.Complete);
            else if (now >= window.Value.From) phase = Phase.Measuring;
        }
        last = now;
#if !TCN_ACTIONS
        signals.Poll(now);
#endif
        return now;
    }

    // Null denotes the still-focused controller during handoff only.
    internal void Observe(Safety sample)
    {
        lock (sync)
        {
            if (phase==Phase.Finished) return;
            // Waiting on the controller and then in the game menu shares
            // one budget. Losing the game again is still an interruption.
            var status = sample.CheckTarget(target,phase==Phase.Handoff);
            if (status==End.None && targetSeen && sample.Foreground==null) status=End.Target;
            if (sample.Foreground==target) targetSeen=true;
            if (status!=End.None) EndRound(status);
            long now = Check();
            if (phase >= Phase.Releasing) return;
            pulse = now;
            if (phase == Phase.Handoff && sample.Foreground == target && sample.View==GameView.Playing)
            {
                phase = Phase.Starting;
                limit = checked(now+25_000_000);
            }
        }
    }

    internal void Ready()
    {
        lock (sync)
        {
            long now = Check();
            if (phase >= Phase.Releasing) return;
            if (phase != Phase.Starting) { EndRound(End.Fault); return; }
            progress = now;
            window = new(mode,target,scene,checked(now+warm),checked(now+warm+length));
            phase = warm > 0 ? Phase.Warming : Phase.Measuring;
        }
    }

    internal void Watch() { lock (sync) Check(); }
    internal void Stop() { lock (sync) EndRound(End.User); }
    internal void Fault() { lock (sync) EndRound(End.Fault); }

    // Never run native code under this lock. Do not count a warm-up frame
    // arriving late, or a completion returned after cancellation / timeout.
    internal (bool Count, long Now) FinishFrame(Ticket key, Evidence value)
    {
        lock (sync)
        {
            long now = Check();
            if (phase is not (Phase.Measuring or Phase.Warming)) return (false,now);
            if (mode == Mode.Off) { EndRound(End.Fault); return (false,now); }
#if TCN_ACTIONS
            // In this build the existing TCN action session owns the lamps.
            // A live producer alone must not extend the inference watchdog.
            if (value != Evidence.Missing && key.Current(now)) progress = now;
#else
            progress = now;
            if (mode == Mode.On) signals.Receive(key,now,value);
#endif
            return (phase == Phase.Measuring && key.ArrivalUs >= window!.Value.From,now);
        }
    }

    internal void Released(bool clean)
    {
        lock (sync)
        {
            if (phase != Phase.Releasing) throw new InvalidOperationException("No pending release");
            if (!clean) reason = End.Cleanup;
            phase = Phase.Finished;
        }
    }
}
