namespace Rightpad.Face.EyeActions;

// A virtual clock isolates the loss policy from the image experiment.
// Never turn an early stop into evidence that the last recovery failed.
internal static class StopStudy
{
    // Inject only validated outer corners or a genuinely empty mesh. All good
    // frames receive the same invented Rest. The scene and pose are unknown
    // here. Stop sampling the UI at its first stop and observe what the
    // independent recovery session could do with the remaining input.
    internal static (int Losses,int BeforeStop,Early Stop,int Completed) Replay(IEnumerable<Position?> observations)
    {
        long now=1_000_000,n=0;
        using var session=new Session(()=>now);
        session.EnableContinuity();
        if(!session.Apply(session.Read().Version,Plan.DefaultTaps) || !session.Resume(session.Read().Version))
            throw new InvalidOperationException("replay setup");
        var timer=new Retest();
        Early stop=Early.None;
        int recovered=0;
        foreach(var site in observations)
        {
            now+=20_000;
            session.Pulse(session.Read().Version);
            var key=new Ticket(1,++n,now,n,0);
            var frame=new Frame(session.Read().Version,key,1,Sight.Visible,site.HasValue?Tcn.Phase.Rest:null);
            session.Present(frame,site??default,site.HasValue?Loss.None:Loss.NoFace);
            var report=session.ContinuityReport();
            var view=session.Read();
            if(view.Any || !site.HasValue && view.Target!=0 || report.Manual!=0 || report.Requests!=0)
                throw new InvalidOperationException("unexpected replay state");
            if(stop!=Early.None)continue;
            recovered=report.Automatic;
            stop=timer.Tick(now,true,true,view.Target!=0,report.Episodes,report.Manual);
        }
        var final=session.ContinuityReport();
        if(session.Read().Target==0 || final.Episodes!=final.ByEpisode[(int)Loss.NoFace])
            throw new InvalidOperationException("replay continuity");
        return (final.Episodes,recovered,stop,final.Automatic);
    }

    internal static void Verify()
    {
        long now=1_000_000,n=0;
        using var old=new Session(()=>now);
        using var current=new Session(()=>now);
        current.EnableContinuity();
        foreach(var s in new[]{old,current})
            if(!s.Apply(s.Read().Version,Plan.DefaultTaps) || !s.Resume(s.Read().Version))
                throw new InvalidOperationException("virtual session setup");
        var timer=new Retest();
        var site=new Position(new(800,500),new(1100,500));
        Early stop=Early.None;
        int recoveredAtStop=-1;
        void Offer(bool gap)
        {
            now+=20_000;
            var key=new Ticket(1,++n,now,n,0);
            old.Pulse(old.Read().Version);
            current.Pulse(current.Read().Version);
            var frame=new Frame(current.Read().Version,key,1,Sight.Visible,Tcn.Phase.Rest);
            old.Submit(frame with { Version=old.Read().Version, Sight=gap?Sight.Unreliable:Sight.Visible,
                Prediction=gap?null:Tcn.Phase.Rest });
            current.Present(frame,site,gap?Loss.NoFace:Loss.None);
            var status=current.ContinuityReport();
            if(stop==Early.None)
            {
                stop=timer.Tick(now,true,true,current.Read().Target!=0,status.Episodes,status.Manual);
                if(stop!=Early.None)recoveredAtStop=status.Automatic;
            }
            if(current.Read().Any || old.Read().Any || gap && current.Read().Target!=0)
                throw new InvalidOperationException("unexpected hold");
        }
        for(int i=0;i<10;i++)Offer(false);
        if(old.Read().Target==0 || current.Read().Target==0)throw new InvalidOperationException("initial lock");
        for(int j=1;j<=4;j++)
        {
            Offer(true);
            if((j==4?Early.Repeated:Early.None)!=stop)throw new InvalidOperationException("stop boundary");
            // Only the virtual session continues beyond the observed stop.
            for(int i=0;i<20;i++)Offer(false);
            if(old.Read().Confirmation==null || current.Read().Target==0 || current.ContinuityReport().Automatic!=j)
                throw new InvalidOperationException("virtual gap");
        }
        var report=current.ContinuityReport();
        if(report.Episodes!=4 || report.Manual!=0 || report.Requests!=0 || recoveredAtStop!=3)
            throw new InvalidOperationException("recovered gaps miscounted");
        Console.WriteLine($"PASS stop same 4 one-frame gaps: old waiting without a click, recovered at stop={recoveredAtStop}, reason={stop}, virtual continuation={report.Automatic}, manual={report.Manual}");
    }
}
