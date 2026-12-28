extern alias capture;
using System.Diagnostics;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.JointWatch;

// Sole production driver. Creation is idle. Only the checked foreground
// window's explicit preview click starts the original managed worker pair.
internal sealed class WatchSession(string runtime,string work,JointPattern? pattern=null) : IWatchSession
{
    private readonly WatchFeed feed=new(Stopwatch.GetTimestamp)
        { Lights=new TrialLights() };
    public Signal Display(long now)=>((TrialLights)feed.Lights!).Read(WatchFeed.Us(now));
    private readonly CancellationTokenSource cancel=new();
    private Task? worker;
    private bool disposed,released;
    public ReplyTimes Replies=>feed.Replies;
    public capture::Rightpad.Face.Camera.JointTrace Trace=>feed.Ingress.Trace!;

    public Task Start()
    {
        if(worker!=null || disposed || cancel.IsCancellationRequested)
            throw new InvalidOperationException("single session");
        return worker=Task.Run(async ()=>
        {
            try
            {
                if(pattern==null) await N.Session.ObservePersonal(runtime,work,feed.Ingress,cancel.Token);
                else await N.Session.TestJointWorker(runtime,work,feed.Ingress,pattern,cancel.Token);
            }
            catch(Exception ex)
            {
                Trace.Fail(capture::Rightpad.Face.Camera.JointStage.Session,ex);
                throw;
            }
            // Successful completion requires both acknowledged exits. No
            // turnaround back to preview or recovery of a cancelled run.
            released=cancel.IsCancellationRequested;
        });
    }
    public bool Preview(byte[] bgra,out long at)=>feed.Preview(bgra,out at);
    public bool Confirm(out long origin)
    {
        origin=0;
        return !disposed && worker is {IsCompleted:false} && !cancel.IsCancellationRequested &&
            feed.Confirm(out origin);
    }
    public void Cancel()=>cancel.Cancel();
    public void Finish(long stopped)
    {
        if(disposed || worker is not {IsCompletedSuccessfully:true} || !released)
            throw new InvalidOperationException("unverified release");
        var final=Display(stopped);
        feed.Finish(stopped);
        pattern?.Check(final);
    }
    public void Dispose()
    {
        if(disposed) return;
        if(worker is {IsCompleted:false}) throw new InvalidOperationException("pending workers");
        disposed=true;
        feed.Dispose();
        cancel.Dispose();
    }
}
