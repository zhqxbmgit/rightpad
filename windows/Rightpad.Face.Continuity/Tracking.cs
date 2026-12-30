using Rightpad.Face.Demonstration;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

// The adapter reports the earliest failed stage, not "no direction" for
// unreadable images. One single-consumer stream and one session per run.
internal sealed class TrackedCrop
{
    private readonly EyeAlignment alignment=new();
    private Position? first,recent;

    private static bool Near(Position a,Position b)
    {
        double unit=Math.Min(a.Span,b.Span);
        return unit>=.75*Math.Max(a.Span,b.Span) &&
            double.Hypot(a.A.X+a.B.X-b.A.X-b.B.X,a.A.Y+a.B.Y-b.A.Y-b.B.Y)<=.90*unit;
    }

    internal Loss Read(scoped HeldFrame frame,bool fresh,Mesh mesh,Span<float> pair,out Position position)
    {
        position=default;
        var site=mesh.Eyes;
        // RBC3 status 1 also carries rejected/multiple results. Never interpret
        // the SingleFace bit alone as evidence of a unique usable face.
        Loss loss;
        if(site.Key==frame.Key && !site.BothReliable && site.SingleFace) loss=Loss.Ambiguous;
        else if(!fresh) loss=Loss.SourceGap;
        else if(site.Key!=frame.Key) loss=Loss.Invalid;
        else if(!frame.Key.Current(Time.Now)) loss=Loss.Stale;
        else if(!site.SingleFace && !site.BothReliable) loss=Loss.NoFace;
        else if(!site.SingleFace || site.MirroredPreview || site.Angle!=EyeCrop.Angle) loss=Loss.Ambiguous;
        else if(!alignment.Crop(frame,mesh,Time.Now,pair,out var eye,out _) || !Contract.ValidImage(pair))
            loss=frame.Key.Current(Time.Now)?Loss.Crop:Loss.Stale;
        else
        {
            var p=new Position(eye.Right.A,eye.Left.B);
            if(!p.Valid || first is { } origin && !Near(origin,p) || recent is { } prev && !Near(prev,p))
                loss=Loss.Jump;
            else
            {
                first??=p;
                recent=p;
                position=p;
                return Loss.None;
            }
        }
        pair.Clear();
        alignment.Reset();
        return loss;
    }
    internal void Lost()=>alignment.Reset();
    internal void Clear() { alignment.Reset(); first=recent=null; }
}

internal delegate Step PhaseReader(ReadOnlySpan<float> pixels,long at);
internal readonly record struct Admission(VersionTag Version,long Barrier,bool Predict,bool Running);

// The existing 100 ms deadline is enforced both before prediction and by
// Session on submission. The UI never gets a provisional manual request.
internal sealed class Tracking(Session session,PhaseReader predict,Action reset,Func<long> clock) : IDisposable
{
    private VersionTag epoch;
    private bool disposed;
    internal Admission Begin()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var (v,barrier,canPredict)=session.BeforeTracking();
        if(v.Version!=epoch) { reset(); epoch=v.Version; }
        return new(v.Version,barrier,canPredict,v.Phase==Phase.Running);
    }

    internal void End(Admission work,Ticket key,Position spot,Loss loss,ReadOnlySpan<float> pair)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!work.Running || key.ArrivalUs<=work.Barrier) return;
        if(loss==Loss.None)
        {
            if(!spot.Valid) loss=Loss.Invalid;
            else if(!key.Current(clock())) loss=Loss.Stale;
            else if(!Contract.ValidImage(pair)) loss=Loss.Crop;
        }
        var phase=Step.Uncertain;
        try
        {
            if(loss==Loss.None && work.Predict && work.Version==session.Read().Version)
                phase=predict(pair,key.ArrivalUs);
            session.Present(new(work.Version,key,1,Sight.Visible,phase),spot,loss);
        }
        catch
        {
            session.Interrupt(Cause.Worker);
            throw;
        }
        finally
        {
            if(loss!=Loss.None || work.Version!=session.Read().Version) reset();
        }
    }

    // Only for an explicit UI request. The application passes the request and
    // click stamp once, after submitting the first new checked frame.
    internal bool Confirm(Request shown,long clicked,Ticket key)
    {
        long now=clock();
        return key.ArrivalUs>clicked && clicked>0 && now-clicked<Ticket.Deadline &&
            key.Current(now) && session.ConfirmFresh(shown,key);
    }

    public void Dispose()
    {
        if(disposed) return;
        disposed=true;
        session.Dispose();
        reset();
    }
}

internal sealed partial class Session
{
    internal bool ConfirmFresh(Request shown,Ticket key)
    {
        lock(sync)
        {
            return key.Run==1 && lastCapture==key.Capture && lastArrival==key.ArrivalUs &&
                lastSource==key.Source && recovery is { CandidateAt:>0 } r && r.CandidateAt==key.ArrivalUs &&
                Confirm(shown);
        }
    }
}
