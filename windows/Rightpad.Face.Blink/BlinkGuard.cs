using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

// Only hold back a crop. Never move an eye, fabricate a missing mesh, label a
// blink, generate a neutral phase or grant a lock. The ordinary session still
// requires a complete run of new positions, and new neutral observations.
internal sealed class BlinkGuard(Session session)
{
    private readonly record struct Observation(Ticket Key,Position Eyes,Supports? Head);
    private Observation offered,reference;
    internal int BeforeGap {get; private set;}
    internal int Returning {get; private set;}
    internal int Adjacent {get; private set;}
    internal int WithoutSupport {get; private set;}
    internal int HeadMoved {get; private set;}
    internal int Large {get; private set;}

    private static double Distance(Pixel a,Pixel b) => double.Hypot(a.X-b.X,a.Y-b.Y);
    private static bool Usable(Position eyes,Supports head)
    {
        static bool Inside(Pixel p)=>p.X is >=0 and <1920 && p.Y is >=0 and <1080;
        double width=Distance(head.Left,head.Right);
        double height=head.Bridge.Y-head.Top.Y;
        return Inside(head.Right) && Inside(head.Left) && Inside(head.Bridge) && Inside(head.Top) &&
            head.Right.X<eyes.A.X && eyes.B.X<head.Left.X &&
            head.Bridge.X>eyes.A.X && head.Bridge.X<eyes.B.X &&
            width>eyes.Span && width<2.6*eyes.Span && height>.2*width && height<width;
    }

    internal bool Withhold(Ticket key,Position eyes,Supports? marks)
    {
        var s=session.BlinkBoundary(key);
        if(!s.Fresh || !eyes.Valid) return false;
        // A trial observation is NOT an anchor. Promote it only if Session
        // actually locked that exact sample, including a successful click.
        if(offered.Key.ArrivalUs==s.At && offered.Eyes==s.Locked)
            reference=offered;
        offered=new(key,eyes,marks);
        if(!s.Eligible || !s.Locked.Valid) return false;
        var atLock=eyes.Continuous(s.Locked);
        var adjacent=s.Previous is not {} prior || eyes.Continuous(prior);
        if(atLock && adjacent) return false;

        // The normal hard jump checks run first. Do not mask a new or shifted
        // head. Only an isolated eye disagreement with four independently
        // stable non-lid landmarks can be discarded as an unreliable crop.
        double span=Math.Min(eyes.Span,s.Locked.Span);
        if(Math.Max(Distance(eyes.A,s.Locked.A),Distance(eyes.B,s.Locked.B))>.30*span ||
            span<.75*Math.Max(eyes.Span,s.Locked.Span))
        { Large++; return false; }
        if(reference.Key.ArrivalUs!=s.At || reference.Eyes!=s.Locked ||
            reference.Head is not {} earlier || marks is not {} now ||
            !Usable(s.Locked,earlier) || !Usable(eyes,now))
        { WithoutSupport++; return false; }
        double limit=.08*span;
        if(Distance(earlier.Bridge,now.Bridge)>limit || Distance(earlier.Top,now.Top)>limit ||
           Distance(earlier.Right,now.Right)>limit || Distance(earlier.Left,now.Left)>limit)
        { HeadMoved++; return false; }

        if(!s.Pending) BeforeGap++;
        else if(!atLock) Returning++;
        else Adjacent++;
        offered=default;
        return true;
    }

    internal void Clear()=>offered=reference=default;
}

internal sealed partial class Session
{
    // Snapshot only, under the same lock as the deadline. A race can only
    // discard a frame: Tracking.End and Present still check the original epoch.
    internal (bool Fresh,bool Eligible,bool Pending,long At,Position Locked,Position? Previous)
        BlinkBoundary(Ticket key)
    {
        lock(sync)
        {
            var r=recovery??throw new InvalidOperationException();
            bool freshKey=phase==Phase.Running && key.Run==1 && key.Slot is >=0 and <3 &&
                key.ArrivalUs>barrier && key.ArrivalUs>lastArrival &&
                key.Capture>lastCapture && key.Source>lastSource;
            bool eligible=(target!=0 || r.Pending && !r.Blocked) &&
                key.ArrivalUs>r.LastGood && key.ArrivalUs-r.LastGood<Continuity.Limit;
            return (freshKey,eligible,r.Pending,r.LastGood,r.Locked,
                r.Pending && r.CandidateAt!=0 ? r.CandidateSpot:null);
        }
    }
}
