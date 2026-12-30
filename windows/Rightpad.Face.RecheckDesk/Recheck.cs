using Rightpad.Face.Demonstration;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

// This path is only for one-person use. A nearby head is not an identity.
// Never move the reference while unlocked. A hard veto lasts until a real
// manual lock or a new session, even if the next images look perfect.
internal sealed partial class Session
{
    internal bool Reviewing
    {
        get { lock(sync) return phase==Phase.Running && recovery is { Reviewing:true }; }
    }

#if DESK_CHECK
    internal void UsePreviousWait()
    {
        lock(sync) recovery!.PreviousWait=true;
    }
#endif

    private sealed partial class Continuity
    {
        internal Supports? Head, LockedHead, CandidateHead;
        internal int Reviewed;
        internal bool Reviewing;
        internal bool Probe => Reviewing && aligned>=3;
#if DESK_CHECK
        internal bool PreviousWait;
#endif
        private bool possible;
        private int aligned, relaxed;
        private long starting, neutral;
        private Position eyes;
        private Supports basis;

        private void RestartReview()
        {
            aligned=relaxed=0;
            starting=neutral=0;
            eyes=default;
            basis=default;
        }

        internal void CancelReview()
        {
            possible=Reviewing=false;
            RestartReview();
        }

        internal void LossBoundary(Loss loss,bool fromLock)
        {
            RestartReview();
            if(fromLock)
            {
                Reviewing=false;
                possible=LockedHead!=null;
#if DESK_CHECK
                possible &= !PreviousWait;
#endif
            }
            if(loss is not (Loss.NoFace or Loss.Crop or Loss.Expired)) CancelReview();
        }

        // Only a positional disagreement during a short loss may enter
        // review. Block() without this exception always revokes permission.
        internal void PositionDoubt()
        {
            bool allow=possible && Pending && (!Blocked || Reviewing && !Probe);
            Block(Recheck.Continuity);
            possible=Reviewing=allow;
        }

        private static double Distance(Pixel a,Pixel b) => double.Hypot(a.X-b.X,a.Y-b.Y);

        // Compare all four non-lid landmarks to the last accepted frame.
        // Limit translation and residual shape change separately. Large
        // eye excursions and changes of scale cannot be explained away.
        private bool Nearby(Supports a,Supports b)
        {
            if(!BlinkGuard.Usable(Locked,a) || !BlinkGuard.Usable(Spot,b)) return false;
            double unit=Math.Min(Locked.Span,Spot.Span);
            if(unit<.85*Math.Max(Locked.Span,Spot.Span)) return false;
            double dx=b.Bridge.X-a.Bridge.X,dy=b.Bridge.Y-a.Bridge.Y;
            double Residual(Pixel x,Pixel y)=>double.Hypot(y.X-x.X-dx,y.Y-x.Y-dy);
            bool Fits(Pixel x,Pixel y)=>Distance(x,y)<=.20*unit && Residual(x,y)<=.04*unit;
            return Fits(a.Bridge,b.Bridge) && Fits(a.Top,b.Top) && Fits(a.Left,b.Left) && Fits(a.Right,b.Right) &&
                Distance(Locked.A,Spot.A)<=.30*unit && Distance(Locked.B,Spot.B)<=.30*unit &&
                Residual(Locked.A,Spot.A)<=.12*unit && Residual(Locked.B,Spot.B)<=.12*unit;
        }

        private bool Settled(Supports h)
        {
            double limit=.08*Math.Min(eyes.Span,Spot.Span);
            return Distance(eyes.A,Spot.A)<=limit && Distance(eyes.B,Spot.B)<=limit &&
                Distance(basis.Right,h.Right)<=limit && Distance(basis.Left,h.Left)<=limit &&
                Distance(basis.Top,h.Top)<=limit && Distance(basis.Bridge,h.Bridge)<=limit;
        }

        // Called only for current, ordered, visible submissions. Nonmatching
        // candidates can never grant time, extend the 500 ms deadline or
        // lend their predictions to the neutral sequence.
        internal bool ReviewCandidate(long id,long now)
        {
            if(!possible) return false;
            if(!Pending || id!=LockedId || Fault!=Loss.None || LockedHead is not {} anchor ||
                Head is not {} head || !Nearby(anchor,head) || !Probe && now-LastGood>=Limit)
            {
                CancelReview();
                return false;
            }
            if(!Reviewing) return false;
            if(!Spot.Continuous(Locked) || aligned>0 && !Settled(head))
            {
                if(Probe) CancelReview();
                else RestartReview();
                return false;
            }

            long at=Incoming.Key.ArrivalUs;
            if(aligned++==0)
            {
                eyes=Spot;
                basis=head;
                starting=at;
            }
            // The first three matching observations are position-only.
            // Probe predictions never go through Actions.Receive.
            if(aligned<=3 || Incoming.Prediction!=Step.Rest)
            {
                relaxed=0;
                neutral=0;
                return false;
            }
            if(relaxed++==0) neutral=at;
            if(aligned<6 || at-starting<200_000 || relaxed<5 || at-neutral<120_000) return false;
            Reviewed++;
            Blocked=false; // Finish must not count an automatic return as a click.
            return true;
        }
    }

    private void RestoreAutomatic(Continuity r)
    {
        r.Automatic++;
        r.MaxRecovery=Math.Max(r.MaxRecovery,now-r.LastGood);
        // Consumes the accepting neutral frame. Also invalidates old
        // confirmation tokens, the temporal stream and the action cycle.
        LockTarget();
    }
}
