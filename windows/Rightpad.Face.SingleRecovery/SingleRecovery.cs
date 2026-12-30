using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

// One stream for one user. The locator reports at most one face. It cannot
// identify somebody or establish that the rest of the image is empty.
internal sealed class SingleRecovery : IDisposable
{
    private readonly Session session;
    private readonly Tracking stream;
    private readonly TrackedCrop crop;
    private readonly float[] pixels=new float[EyeCrop.Pair];
    private readonly object gate=new();
    private (Request Request,long At)? pending;
    private readonly Func<long> clock;
    internal readonly BlinkGuard Guard;
    internal long Now=>clock();

    internal SingleRecovery(Session session,PhaseReader predict,Action reset,Func<long> clock)
    {
        this.session=session;
        this.clock=clock;
        session.EnableContinuity();
        Guard=new BlinkGuard(session);
        crop=new TrackedCrop {Guard=Guard,Single=this};
        stream=new Tracking(session,predict,reset,clock);
    }

    // Called after the original hard checks and BlinkGuard, before updating
    // the accepted crop geometry. A single-result tracker can switch faces
    // without a blank frame. Reuse the existing recovery displacement test.
    internal bool Discontinuous(Ticket key,Position p)
    {
        var v=session.BlinkBoundary(key);
        return v.Fresh && v.Eligible && !v.Pending && v.Locked.Valid && !p.Continuous(v.Locked);
    }

    internal Admission Begin()=>stream.Begin();

    // UI thread. A click can only be spent on one later checked frame.
    internal bool Select(Request shown)
    {
        lock(gate)
        {
            if(pending!=null || session.Read().Confirmation!=shown)return false;
            pending=(shown,clock());
            return true;
        }
    }

    internal Loss Complete(Admission work,scoped HeldFrame frame,bool fresh,Mesh mesh)
    {
        var key=frame.Key;
        try
        {
            if(!work.Running || session.Read().Phase!=Phase.Running || key.ArrivalUs<=work.Barrier)
            {
                crop.Lost();
                lock(gate)pending=null;
                return Loss.Stale;
            }
            var loss=crop.Read(frame,fresh,mesh,pixels,out var spot);
            stream.End(work,key,spot,loss,pixels);
            if(loss!=Loss.None || !key.Current(clock()))crop.Lost();
            lock(gate)
            {
                if(pending is {} click)
                {
                    if(loss!=Loss.None || session.Read().Confirmation!=click.Request ||
                        clock()-click.At>=Ticket.Deadline)pending=null;
                    else if(key.ArrivalUs>click.At)
                    {
                        pending=null;
                        stream.Confirm(click.Request,click.At,key);
                    }
                }
            }
            return loss;
        }
        catch
        {
            session.Interrupt(Cause.Worker);
            throw;
        }
        finally {Array.Clear(pixels);}
    }

    internal bool Empty=>pixels.AsSpan().IndexOfAnyExcept(0f)<0;
    public void Dispose()
    {
        lock(gate)pending=null;
        stream.Dispose();
        crop.Clear();
        Array.Clear(pixels);
    }
}

// The existing panel keeps the same button mounted through a manual wait.
// The visible button is not authority to confirm a missing or changed target.
internal sealed class ConfirmationNotice
{
    internal bool Visible {get;private set;}
    private Request? displayed,pressed;

    // Returns true only on a change of visibility, never for a new token.
    internal bool Refresh(View view)
    {
        bool show=view.Phase==Phase.Running && view.NeedConfirmation && view.Target==0 &&
            (view.Confirmation!=null || Visible);
        displayed=show?view.Confirmation:null;
        if(pressed!=displayed)pressed=null;
        if(show==Visible)return false;
        Visible=show;
        return true;
    }
    internal void Press()=>pressed=displayed;
    internal bool Release(SingleRecovery stream)
    {
        var choice=pressed;
        pressed=null;
        return choice is {} request && request==displayed && stream.Select(request);
    }
}
