using System.Runtime.InteropServices;
using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.GameProbe;

[StructLayout(LayoutKind.Sequential)]
internal readonly record struct Packet(long Ticks, ulong Chain, uint Thread, uint Id,
    uint Flags,uint Sync,uint Result,uint Reserved);

internal enum Cue { Unknown, MenuCandidate, PlayCandidate }
internal enum Fault { None, NoSignal, Clock, Window, Menu, Control, Cancelled, Deadline, Malformed,
    Sequence, MultipleStreams, Changed, Rejected, Loss, Coverage, Release, Permission }

// Is the existing menu -> resume route distinguishable without input monitoring?
// Treat the two cues only as candidates. Never diagnose a menu from stillness.
internal sealed class Entrance(Target selected)
{
    private long last=-1, began=-1;
    private Cue previous;
    private bool menu, focused, started;

    internal Fault Check(long at,Target? foreground,Cue cue,bool reliable,out Safety sample)
    {
        sample=new(null);
        if (!reliable) return Fault.Control;
        if (at<0 || at<last || last>=0 && at-last>=Round.Heartbeat) return Fault.Clock;
        last=at;
        if (!focused && foreground==null) return Fault.None;
        if (foreground!=selected) return Fault.Window;
        focused=true;
        if (cue!=previous) { previous=cue; began=at; }
        if (started && cue!=Cue.PlayCandidate)
            return cue==Cue.MenuCandidate ? Fault.Menu : Fault.NoSignal;
        if (!started)
        {
            if (cue==Cue.MenuCandidate && at-began>=250_000) menu=true;
            started=menu && cue==Cue.PlayCandidate && at-began>=400_000;
        }
        sample=new(selected,View:started ? GameView.Playing : GameView.Menu);
        return Fault.None;
    }
}

internal sealed class Handoff(Target selected, Func<long> now)
{
    internal readonly Round Trial=new(selected,1,Mode.Off,1_000_000,10_000_000,now);
    private readonly Entrance entrance=new(selected);
    internal Fault Failure { get; private set; }
    internal bool Started => Trial.Window.HasValue;
    internal void Cancel(Fault why)
    {
        if (Failure==Fault.None) Failure=why;
        Trial.Stop();
    }

    internal void Update(Target? foreground, Cue cue, bool reliable)
    {
        if (Failure!=Fault.None || Trial.Phase==Phase.Finished) return;
        Fault issue=entrance.Check(now(),foreground,cue,reliable,out var sample);
        if (issue!=Fault.None) { Cancel(issue); return; }
        Trial.Observe(sample);
        if (!Started)
        {
            if (Trial.Phase==Phase.Starting) Trial.Ready();
            if (Trial.Ending) Cancel(Fault.Deadline);
        }
    }
}

// Mirrors Watch in SessionGuard.h. Even successful emergency recovery is
// an interrupted measurement. Only normal verified closure can advance.
internal enum ReleaseProof { Active, Released, Recovered, Foreign, Unconfirmed }
internal readonly record struct Receipt(ReleaseProof Proof, bool ReaderJoined,
    bool TargetUnchanged, bool LostEvents, bool LostBuffers, bool ConsumerFailed)
{
    internal bool SessionStopped => Proof==ReleaseProof.Released;
    internal Fault Failure => !SessionStopped || !ReaderJoined ? Fault.Release :
        !TargetUnchanged ? Fault.Window : LostEvents || LostBuffers || ConsumerFailed ? Fault.Loss : Fault.None;
}

internal sealed record Verdict(Fault Failure, Pacing? Submissions, int TestCalls);

// Scoped to one run only. Never serialise a chain address, PID or thread.
internal sealed class StreamMatch
{
    private (ulong Chain,uint Sync,uint Family,uint Flags)? first;
    internal bool Same(Packet p)
    {
        var key=(p.Chain,p.Sync,p.Id,p.Flags);
        first??=key;
        return first.Value==key;
    }
    internal void Clear() => first=null;
}

// A single serial consumer, joined before Finish. Use the QPC at entry of a
// successful Present call, not completion, buffer delivery or detection time.
internal sealed class Counter
{
    private readonly Slice window;
    private readonly long frequency;
    private readonly GameFrames frames;
    private readonly StreamMatch stream;
    private readonly bool ownStream;
    private readonly object sync=new();
    private long lastQpc, sequence;
    private ulong chain;
    private Packet start;
    private int tests;
    private bool closed;
    private volatile Fault failure;
    internal Fault Failure => failure;
    internal bool Empty { get { lock(sync) return start==default && chain==0; } }

    internal Counter(Slice window,long frequency,StreamMatch? pair=null)
    {
        if (!window.Target.Valid || frequency<=0 || (pair==null ?
            window.Mode!=Mode.Off || window.Duration!=10_000_000 :
            window.Mode is not (Mode.Off or Mode.On) || window.Duration!=Study.MeasureUs))
            throw new ArgumentException("Probe window");
        stream=pair ?? new();
        ownStream=pair==null;
        this.window=window;
        this.frequency=frequency;
        frames=new(window,1);
    }

    internal bool Reject(Fault why)
    {
        lock(sync) if (!closed && failure==Fault.None) failure=why;
        return false;
    }

    private long TimeUs(long ticks)
    {
        Int128 value=(Int128)ticks*1_000_000/frequency;
        return value>0 && value<=long.MaxValue ? (long)value : -1;
    }

    internal bool Accept(Packet packet)
    {
        lock(sync) return Capture(packet);
    }

    private bool Capture(Packet packet)
    {
        if (closed || Failure!=Fault.None) return false;
        long at=TimeUs(packet.Ticks);
        if (at<=0 || packet.Ticks<lastQpc) return Reject(Fault.Clock);
        lastQpc=packet.Ticks;
        if (packet.Reserved!=0 || packet.Thread==0) return Reject(Fault.Malformed);
        // The session may already be running during warm-up. Ignore whole
        // out-of-window calls. A final in-window start still needs its stop.
        if (at>=window.Until && start==default) return true;
        if (packet.Id is 42 or 55)
        {
            if (start!=default) return Reject(Fault.Sequence);
            if (packet.Chain==0 || packet.Sync>4 || packet.Result!=0) return Reject(Fault.Malformed);
            start=packet;
            return true;
        }
        if (packet.Id is not (43 or 56)) return Reject(Fault.Malformed);
        // A stop before measurement can belong to an earlier call. Once
        // inside the window, even the first stop must have a known start.
        if (start==default) return at<window.From || Reject(Fault.Sequence);
        Packet head=start;
        start=default;
        if (packet.Id!=head.Id+1 || packet.Thread!=head.Thread) return Reject(Fault.Sequence);
        if (TimeUs(head.Ticks)<window.From) return true;
        if ((head.Flags&1)!=0) { tests++; return true; }
        if (packet.Result!=0 || (head.Flags&4)!=0) return Reject(Fault.Rejected);
        if (chain==0) chain=head.Chain;
        if (head.Chain!=chain) return Reject(Fault.MultipleStreams);
        if (!stream.Same(head)) return Reject(Fault.Changed);
        return frames.Add(new(window.Target,1,++sequence,TimeUs(head.Ticks),Timeline.Submitted)) ||
            Reject(Fault.Sequence);
    }

    internal Verdict Finish(Round owner,Receipt receipt,Fault reason=Fault.None)
    {
        lock(sync) return Complete(owner,receipt,reason);
    }

    private Verdict Complete(Round owner,Receipt receipt,Fault reason)
    {
        if (closed) throw new InvalidOperationException("Closed");
        try
        {
            if (start!=default) Reject(Fault.Sequence);
            if (reason!=Fault.None) Reject(reason);
            if (owner.Window!=window) throw new InvalidOperationException("Wrong window");
            if (!owner.Ending) { owner.Stop(); Reject(Fault.Cancelled); }
            if (owner.Reason!=End.Complete) Reject(Fault.Cancelled);
            if (receipt.Failure!=Fault.None) failure=receipt.Failure;
            owner.Released(receipt.SessionStopped && receipt.ReaderJoined);
            Pacing? data=frames.Seal(owner,Failure!=Fault.None);
            if (data==null) Reject(Fault.Coverage);
            return new(Failure,data,tests);
        }
        finally { closed=true; start=default; chain=0; lastQpc=0; if (ownStream) stream.Clear(); }
    }
}
