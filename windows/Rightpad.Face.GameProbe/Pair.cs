using Rightpad.Face.LoadStudy;

namespace Rightpad.Face.GameProbe;

// Serial owner. A consumer keeps its own Counter for the life of a single
// source. Never redirect delayed events from that counter into the next one.
internal sealed class Pair(Target selected,Func<long> clock)
{
    private readonly Entrance entrance=new(selected);
    private readonly StreamMatch stream=new();
    private readonly Study study=new(clock,_=>throw new InvalidOperationException("No return channel"));
    internal Study Study=>study;
    internal Fault Failure { get; private set; }
    internal Counter? Source { get; private set; }

    internal void Begin()
    {
        study.Select(selected,1,1);
        study.Confirm();
    }

    private void Abort(Fault error)
    {
        if (Failure==Fault.None) Failure=error;
        study.Stop();
        if (Source==null) stream.Clear();
    }

    internal void Pulse(Target? focus,Cue cue,bool control)
    {
        if (study.Page is not (Page.Switch or Page.Active or Page.Saving or Page.Transition)) return;
        var issue=entrance.Check(clock(),focus,cue,control,out Safety sample);
        if (issue!=Fault.None) { Abort(issue); return; }
        if (Source is { Failure: not Fault.None } invalid) { Abort(invalid.Failure); return; }
        study.Pulse(sample);
        // Transition expiry belongs to Study. The preceding round can
        // already have ended cleanly while this independent limit expires.
        var reason=study.Page==Page.Stopped ? study.Failure : study.Current!.Reason;
        if (reason is not (End.None or End.Complete))
            Abort(reason switch
            {
                End.EntryTimeout or End.Timeout=>Fault.Deadline,
                End.Clock or End.Heartbeat=>Fault.Clock,
                _=>Fault.Cancelled
            });
    }

    internal void Ready(long frequency)
    {
        if (study.Page!=Page.Active || study.Current!.Phase!=Phase.Starting || Source!=null)
            throw new InvalidOperationException("No pending handoff");
        study.Ready();
        if (study.Current.Window is not Slice window) { Abort(Fault.Clock); return; }
        Source=new(window,frequency,stream);
    }

    internal void Drain(Receipt receipt)
    {
        if (study.Page!=Page.Saving) throw new InvalidOperationException("Still measuring");
        var owner=study.Current!;
        if (Source==null)
        {
            study.Released(receipt.SessionStopped && receipt.ReaderJoined,true);
        }
        else
        {
            var verdict=Source.Finish(owner,receipt,Failure);
            if (verdict.Failure!=Fault.None) Failure=verdict.Failure;
            study.Drained(owner,verdict.Submissions);
            Source=null;
        }
        if (study.Page!=Page.Transition) stream.Clear();
    }
}

internal static partial class Fixtures
{
    private static object VerifyPair(string kind)
    {
        long now=400_000_000_000;
        var pair=new Pair(Sample,()=>now);
        var study=pair.Study;
        pair.Begin();
        long confirmed=now;
        if(kind is "longWait" or "expired")
        {
            for(int n=1;n<=1791;n++)
            {
                now+=100_000;
                if(n<=1200) pair.Pulse(null,Cue.Unknown,true);
                else pair.Pulse(Sample,Cue.MenuCandidate,true);
            }
            now+=kind=="longWait" ? 99_999 : 100_000;
            Need(pair.Source==null && study.Page==Page.Switch && study.Current!.Window==null &&
                study.Current.EntrySecondsLeft==1,"Measurements during entry");
        }
        for(int n=0;n<7;n++) { now+=50_000; pair.Pulse(Sample,Cue.MenuCandidate,true); }
        Need(study.Current!.Phase==Phase.Handoff,"Unconfirmed menu");
        for(int n=0;n<9;n++) { now+=50_000; pair.Pulse(Sample,Cue.PlayCandidate,true); }
        long waited=now-confirmed;
        if(kind=="expired")
        {
            Need(waited==180*Second && study.Page==Page.Saving && pair.Source==null &&
                study.Current.Window==null && study.Current.Reason==End.EntryTimeout,"Deadline accepted");
            pair.Drain(Clean);
            pair.Pulse(Sample,Cue.PlayCandidate,true);
            Need(study.Page==Page.Stopped && !study.Second && study.Before==null,"Late play restarted");
            VerdictIs("Paired-"+kind,pair.Failure,Fault.Deadline);
            return new { Starts=0, EntryUs=waited, study.Result, FeedbackSent=false };
        }
        Need(waited==(kind=="longWait" ? 179_999_999 : 800_000) && study.Page==Page.Active,
            "Did not start on first confirmed play signal");
        int starts=0;
        Counter? prior=null;
        while(study.Page==Page.Active)
        {
            Need(++starts<=2 && study.Second==(starts==2),"Unexpected mode change");
            bool on=study.Second;
            var owner=study.Current!;
            pair.Ready(10_000_000);
            var source=pair.Source!;
            var slice=owner.Window!.Value;
            Need(slice.From==now+4*Second && slice.Duration==60*Second,"One minute per mode");
            if (prior!=null) Need(!prior.Accept(default) && prior.Empty,"Old consumer reactivated");
            for(int i=1;now<slice.Until;i++)
            {
                now+=100_000;
                bool interrupt=kind=="menuAt50" && on && now==slice.From+50*Second;
                pair.Pulse(Sample,interrupt ? Cue.MenuCandidate : Cue.PlayCandidate,true);
                if (interrupt) break;
                if (on && now<slice.Until) study.Work(new(1,i,now-15_000,i,0),kind!="noWork");
                if (now==slice.From+30*Second)
                    Need(study.Page==Page.Active && study.Remaining==30,"Unexpected early cutoff");
            }
            Need(study.Page==Page.Saving && !owner.Usable,"Missing drain barrier");
            // A delayed batch includes an event pair that straddles the end.
            // Changing delivery time must not move it to the next sample.
            ulong chain=on && kind=="swap" ? 66UL : 88UL;
            uint flags=on && kind=="flags" ? 512u : 0;
            uint sync=on && kind=="vsync" ? 0u : 1;
            int n=0;
            for(long us=slice.From+9_800;us<now;)
            {
                if (Decode(42,us*10,out var head,chain:chain,flags:flags,sync:sync)!=1 ||
                    Decode(43,(us+600)*10,out var tail)!=1) throw new InvalidDataException("Pair ABI");
                if (!source.Accept(head) || !source.Accept(tail)) break;
                us+=on && kind=="spikes" && ++n%190==0 ? 70_000 : 10_000;
            }
            now+=50_000;
            pair.Pulse(Sample,kind=="lateMenu" ? Cue.MenuCandidate : Cue.PlayCandidate,true);
            var receipt=kind switch
            {
                "loss" when !on => Clean with {LostEvents=true},
                "lossOn" when on => Clean with {LostBuffers=true},
                "stuck" => Clean with {ReaderJoined=false},
                "rescued" => Clean with {Proof=(ReleaseProof)CheckGuard(1,out _)},
                "foreign" => Clean with {Proof=(ReleaseProof)CheckGuard(3,out _)},
                "unverified" when on => Clean with {Proof=(ReleaseProof)CheckGuard(7,out _)},
                _ => Clean
            };
            pair.Drain(receipt);
            prior=source;
            Need(source.Empty && !source.Accept(default),"Stale source");
            if (study.Page==Page.Transition)
            {
                Need(!on && study.Before is {Intervals:5999,Fps:100} && study.After==null,"First drain");
                now+=kind=="timeout" ? 450_000 : kind=="justInTime" ? 449_999 : 50_000;
                pair.Pulse(kind=="focusOut" ? null : Sample,Cue.PlayCandidate,kind!="controlLost");
            }
        }
        var expected=kind switch
        {
            "ok" or "longWait" or "justInTime" or "spikes" or "noWork"=>Fault.None,
            "swap" or "flags" or "vsync"=>Fault.Changed,
            "loss" or "lossOn"=>Fault.Loss,
            "stuck" or "rescued" or "foreign" or "unverified"=>Fault.Release,
            "lateMenu" or "menuAt50"=>Fault.Menu, "timeout"=>Fault.Clock,
            "focusOut"=>Fault.Window, "controlLost"=>Fault.Control,
            _=>throw new InvalidDataException("Unexpected case")
        };
        bool firstOnly=kind is "loss" or "stuck" or "lateMenu" or "timeout" or "focusOut" or "controlLost"
            or "rescued" or "foreign";
        Need(starts==(firstOnly ? 1 : 2),"Unexpected second start");
        VerdictIs("Paired-"+kind,pair.Failure,expected);
        if (expected!=Fault.None)
            Need(study.Page==Page.Stopped && study.After==null && study.Result.FpsPct==null,"Invalid pair scored");
        else
        {
            Need(study.Page==Page.Feedback && study.Before!.Fps==100 &&
                study.After!.Slice.From-study.Before.Slice.Until==(kind=="justInTime" ? 4_499_999 : 4_100_000),"Automatic pair");
            Need(study.Result.Advice==(kind=="noWork" ? Advice.Incomplete :
                kind=="spikes" ? Advice.CheckLoad : Advice.NeedFeel),"Invalid advice");
            if(kind=="spikes") Need(study.After!.Over50==30 && study.After.P99Ms==10,"Hidden tail");
        }
        return new { Starts=starts, EntryUs=waited, Before=study.Before?.Fps, After=study.After?.Fps,
            OffSeconds=study.Before?.Slice.Duration/Second, OnSeconds=study.After?.Slice.Duration/Second,
            SlowFrames=study.After?.Over50, study.Result, FeedbackSent=false };
    }

    private static Dictionary<string,object> Pairs()
    {
        var rows=new Dictionary<string,object>();
        foreach(string name in new[]{"ok","longWait","expired","spikes","noWork","swap","flags","vsync","loss","lossOn",
            "stuck","lateMenu","menuAt50","timeout","justInTime","focusOut","controlLost","rescued","foreign","unverified"})
            rows.Add(name,VerifyPair(name));
        Console.WriteLine("PASS one start, paired DXGI replay, late drain, stream identity, release and safety checks");
        return rows;
    }
}
