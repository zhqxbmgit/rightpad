namespace Rightpad.Face.EyeActions;

// Called only under the session lock. The only output is a pair of immutable
// in-memory owners. History is a diagnostic ring, never an output queue.
internal sealed partial class Actions
{
    private readonly Owner?[] held=new Owner?[2];
    private readonly Change[] history=new Change[64];
#if !TCN_ACTIONS
    private Signals signals=new();
    private Intent direction;
    private long since;
    private bool consumed, recovering;
    internal Intent Light=>signals.State.Side;
#endif
    internal long CoverUntil { get; private set; }
    internal long Count { get; private set; }
    internal Owner? LeftOwner=>held[0];
    internal Owner? RightOwner=>held[1];
    internal Change? Recent(long sequence)=>sequence>0 && sequence<=Count && Count-sequence<history.Length
        ? history[sequence%history.Length] : null;

    private void Record(Owner holder,bool down,VersionTag version,long now,Cause cause)
    {
        long seq=++Count;
        history[seq%history.Length]=new(seq,version,holder.Id,holder.Eye,holder.Key,down,now,cause,holder.Since);
    }

    private void Up(int i,VersionTag version,long now,Cause cause)
    {
        if(held[i] is not { } owner) return;
        held[i]=null;
        Record(owner,false,version,now,cause);
        if(LeftOwner==null && RightOwner==null) CoverUntil=0;
    }

    private void ReleaseHoldsExcept(Intent side,VersionTag version,long now,Cause cause)
    {
        for(int i=0;i<held.Length;i++)
            if(held[i] is {Mode:Hold} h && h.Eye!=side) Up(i,version,now,cause);
    }

    internal void Clear(VersionTag version,long now,Cause cause)
    {
        Up(0,version,now,cause);
        Up(1,version,now,cause);
        CoverUntil=0;
        ResetGesture();
    }

    internal static long Earlier(long a,long b)=>a==0 || b!=0 && b<a ? b : a;
    private long Deadline(bool mouse)
    {
        long at=0;
        foreach(var owner in held)
            if(owner is { } h) at=Earlier(at,mouse?h.MouseUntil:h.TapUntil);
        return at;
    }
    internal long Next=>Earlier(CoverUntil,Earlier(Deadline(true),Deadline(false)));

    // An expired protection wins a tie with a tap. Process earlier taps
    // first, using the actual processing clock for the recorded release.
    internal Cause Settle(VersionTag version,long now)
    {
        long mouse=Deadline(true), protection=Earlier(CoverUntil,mouse);
        for(int i=0;i<held.Length;i++)
            if(held[i] is {TapUntil:>0} h && now>=h.TapUntil &&
                (protection==0 || h.TapUntil<protection)) Up(i,version,now,Cause.TapEnd);
        if(mouse>0 && now>=mouse && (CoverUntil==0 || mouse<=CoverUntil)) return Cause.MouseTimeout;
        if(CoverUntil>0 && now>=CoverUntil) return Cause.CoveredTooLong;
        return Cause.None;
    }

    private void Fire(Plan plan,Intent side,VersionTag version,long now)
    {
        int i=side==Left?0:1;
        Binding rule=plan[side];
        if(!rule.Enabled) return;
        if(held[i]!=null) {
            if(rule.Mode==Toggle) Up(i,version,now,Cause.Unlock);
            return;
        }
        FaceBinding key=rule.Key!.Value;
        long tap=rule.Mode==Tap ? now+1000L*rule.TapMs : 0;
        long mouse=key is {Kind:BindingKind.Mouse,Key:"Left" or "Right"}
            ? now+plan.Safety.MouseSeconds*1_000_000L : 0;
        var owner=new Owner(Count+1,side,key,rule.Mode,now,tap,mouse);
        held[i]=owner;
        Record(owner,true,version,now,Cause.Press);
    }

#if !TCN_ACTIONS
    private void ResetGesture()
    {
        direction=None;
        since=0;
        consumed=false;
        recovering=false;
        signals.Stop();
        signals=new();
    }

    internal void Cover(Plan plan,long capture)
    {
        if(!recovering) {
            ResetGesture();
            recovering=true;
        }
        if(CoverUntil==0 && (LeftOwner!=null || RightOwner!=null))
            CoverUntil=capture+plan.Safety.LossMs*1000L;
    }

    internal void Receive(Plan plan,VersionTag version,Ticket key,Evidence evidence,long now)
    {
        Intent side=evidence switch { Evidence.Left=>Left, Evidence.Right=>Right, _=>None };
        CoverUntil=0;
        ReleaseHoldsExcept(side,version,now,evidence==Evidence.Rest?Cause.Relaxed:Cause.Conflict);

        // During explicitly confirmed cover only the old holder may continue.
        // Recovery cannot establish a new gesture or flip an existing lock.
        if(recovering) {
            if(evidence!=Evidence.Rest) return;
            recovering=false;
        }
        // The original free trial owns recognition and rearming. In particular,
        // a brief undecided frame can drop a candidate without spending its rest.
        // Restart only the optional output delay when the raw direction changes.
        Light light=signals.Receive(key,now,evidence);
        if(side==None) { direction=None; return; }
        if(direction!=side) {
            direction=side;
            since=key.ArrivalUs;
            // Ignore a new gesture begun during an unfinished pulse, even
            // if the timer would expire before confirmation or optional delay.
            consumed=held[side==Left?0:1] is {Mode:Tap};
        }
        if(consumed || light.Side!=side || key.ArrivalUs-since<plan[side].DelayMs*1000L) return;
        consumed=true;
        Fire(plan,side,version,now);
    }
#endif
}
