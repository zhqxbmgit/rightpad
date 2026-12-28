extern alias capture;
using System.Diagnostics;
using Rightpad.Face.ExposurePair;
using N=capture::Rightpad.Face.Natural;
using Stage=capture::Rightpad.Face.Camera.JointStage;

namespace Rightpad.Face.PairWatch;

internal enum NightPhase { Preview, Warmup, Timing, Switching, Releasing, Complete, Cancelled }
internal readonly record struct Progress(NightPhase Phase,int Leg,long Origin);
internal interface INightSession : IDisposable
{
    void Arm();
    void CheckHome();
    bool ExpectedTransfer(bool minimized)=>false;
    Task Start();
    Progress Status {get;}
    bool Preview(byte[] bgra,out long at);
    bool Confirm(out long origin);
    void Cancel();
    Comparison Finish();
}

// PairWatch has a waiting room before capture. Settings-only diagnostics
// share the controller but never enter this observation handshake.
internal sealed partial class Sentinel
{
    internal void BeginPreview()
    {
        CheckAlive();
        if(owner!=null) owner.BeginPreview();
        else Command("PREVIEW","READY");
    }
}

// Exactly one owner controls the two independent sessions. Never start a
// successor until both workers have stopped and the interval has passed review.
internal sealed class NightSession(string runtime,string work,NightPattern? pattern=null) : INightSession
{
    private readonly object gate=new();
    private readonly CancellationTokenSource stop=new();
    private Task? worker;
    private Segment? active;
    private Progress status=new(NightPhase.Preview,1,0);
    private Comparison? result;
    private bool disposed,armed;
    private readonly Sentinel guardian=new(pattern!=null);
    private readonly FocusTransfer transfer=new();
    internal void BindViewer(nint handle,Func<bool> resumed)=>transfer.Bind(handle,resumed);
    public bool ExpectedTransfer(bool minimized)=>pattern==null && transfer.Expected(Status,minimized);
    public Progress Status { get { lock(gate) return status; } }
    public void Arm()
    {
        lock(gate)
        {
            if(disposed || armed || stop.IsCancellationRequested) throw new InvalidOperationException();
            guardian.Arm();
            guardian.CheckAlive();
            armed=true;
        }
    }
    public void CheckHome()
    {
        lock(gate)
        {
            if(!armed || disposed || worker!=null || stop.IsCancellationRequested)
                throw new InvalidOperationException("Guard not available for preview");
            guardian.CheckAlive();
        }
    }
    public Task Start()
    {
        lock(gate)
        {
            CheckHome();
            return worker=Task.Run(Run);
        }
    }
    public bool Preview(byte[] bgra,out long at)
    {
        lock(gate)
        {
            at=0;
            if(active==null || active.Fps!=60 || stop.IsCancellationRequested ||
                status.Phase!=NightPhase.Preview || !active.Feed.Preview(bgra,out at)) return false;
            active.Feed.Ingress.Trace!.Mark(Stage.Preview);
            return true;
        }
    }
    public bool Confirm(out long origin)
    {
        lock(gate)
        {
            origin=0;
            if(active==null || active.Fps!=60 || stop.IsCancellationRequested ||
                status.Phase!=NightPhase.Preview || !active.Feed.Confirm(out origin)) return false;
            status=new(NightPhase.Warmup,1,origin);
            return true;
        }
    }
    public void Cancel()
    {
        lock(gate)
        {
            if(disposed) return;
            stop.Cancel();
            result?.Dispose();result=null;
            status=new(NightPhase.Cancelled,status.Leg,0);
        }
    }

    private async Task Run()
    {
        Result? first=null,second=null;
        bool switched=false;
        void Exchange(bool restore)
        {
            // Cancellation must never cancel the return to automatic exposure.
            var token=restore?CancellationToken.None:stop.Token;
            void Apply()
            {
                if(restore) { switched=false;guardian.Restore(); }
                else { guardian.Manual();switched=true; }
            }
            if(pattern==null) transfer.Exchange(Apply,token);
            else transfer.Simulate(Apply,token,restore);
        }
        try
        {
            guardian.BeginPreview();
            if(stop.IsCancellationRequested) return;
            if(pattern==null) transfer.Pin();
            for(int i=0;i<2;i++)
            {
                int leg=i+1;
                if(stop.IsCancellationRequested) return;
                using var part=new Segment(i==0,Stopwatch.GetTimestamp);
                using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                lock(gate)
                {
                    if(stop.IsCancellationRequested) return;
                    if(status.Leg!=leg || status.Phase!=(i==0?NightPhase.Preview:NightPhase.Switching))
                        throw new InvalidDataException("unexpected transition");
                    active=part;
                }
                var ingress=part.Feed.Ingress;
                var trace=ingress.Trace!;
                try
                {
                    var producer=pattern?.Open(leg);
                    long began=Stopwatch.GetTimestamp(),stopped=0;
                    var task=producer==null?N.Session.ObservePersonal(runtime,work,ingress,lifetime.Token):
                        N.Session.TestJointWorker(runtime,work,ingress,producer,lifetime.Token);
                    try
                    {
                        // First stage waits for the user. Later stages validate
                        // a fresh raster internally under the original consent.
                        while(!stop.IsCancellationRequested && !task.IsCompleted)
                        {
                            guardian.CheckAlive();
                            var info=Status;
                            if(info.Origin==0)
                            {
                                if(Stopwatch.GetElapsedTime(began).TotalSeconds>(i==0?WatchTiming.Preview+2:25))
                                    throw new TimeoutException("preview");
                                if(i!=0) AutoConfirm(part);
                            }
                            else
                            {
                                long now=Stopwatch.GetTimestamp();
                                long elapsed=now-info.Origin;
                                if(elapsed<0) throw new InvalidDataException("reversed clock");
                                if(elapsed>=Stopwatch.Frequency*5)
                                {
                                    stopped=now;
                                    Set(new(NightPhase.Releasing,leg,0));
                                    break;
                                }
                                if(elapsed>=Stopwatch.Frequency && info.Phase==NightPhase.Warmup)
                                {
                                    trace.Mark(Stage.Timing);
                                    Set(new(NightPhase.Timing,leg,info.Origin));
                                }
                            }
                            await Task.WhenAny(task,Task.Delay(12)).ConfigureAwait(false);
                        }
                    }
                    finally
                    {
                        // Even cancellation and an unresponsive UI must await
                        // release. Session checks both acknowledgements and exits.
                        lifetime.Cancel();
                        await task.ConfigureAwait(false);
                    }
                    if(stop.IsCancellationRequested) return;
                    if(stopped==0 || trace.First!=null)
                        throw new InvalidDataException("interrupted night segment");
                    var ended=part.Finish(stopped);
                    if(i==0) first=ended;else second=ended;
                    producer?.Check(ended);
                    if(i==0)
                    {
                        Set(new(NightPhase.Switching,2,0));
                        if(stop.IsCancellationRequested) return;
                        Exchange(false);
                        if(pattern?.StopAtSwitch==true) { Cancel();return; }
                    }
                }
                catch(Exception failure)
                {
                    trace.Fail(Stage.Session,failure);
                    throw;
                }
                finally { lock(gate) active=null; }
            }
            if(!switched || stop.IsCancellationRequested) return;
            Exchange(true);
            new Comparison(first!,second!).Verify();
            lock(gate)
            {
                if(stop.IsCancellationRequested) return;
                result=new(first!,second!);
                first=second=null;
                status=new(NightPhase.Complete,2,0);
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { }
        finally
        {
            first?.Dispose();second?.Dispose();
            try
            {
                if(switched && (pattern!=null || transfer.ViewerInFront)) Exchange(true);
            }
            finally { guardian.Restore(); }
        }
    }

    private readonly byte[] unseen=new byte[640*360*4];
    private void AutoConfirm(Segment part)
    {
        try
        {
            if(!part.Feed.Preview(unseen,out _)) return;
            lock(gate)
            {
                if(stop.IsCancellationRequested || status.Phase!=NightPhase.Switching || status.Leg!=2) return;
                part.Feed.Ingress.Trace!.Mark(Stage.Preview);
                if(part.Feed.Confirm(out long origin))
                    status=new(NightPhase.Warmup,2,origin);
            }
        }
        finally { Array.Clear(unseen); }
    }
    private void Set(Progress next)
    {
        lock(gate) if(!stop.IsCancellationRequested) status=next;
    }
    public Comparison Finish()
    {
        lock(gate)
        {
            if(disposed || worker is not {IsCompletedSuccessfully:true} || status.Phase!=NightPhase.Complete ||
                result is not {} data || stop.IsCancellationRequested) throw new InvalidOperationException("no complete result");
            result=null;
            return data;
        }
    }
    public void Dispose()
    {
        lock(gate)
        {
            if(disposed) return;
            if(worker is { IsCompleted:false } || active!=null) throw new InvalidOperationException("night still active");
            disposed=true;
            result?.Dispose();result=null;
            Array.Clear(unseen);
            stop.Dispose();
        }
        // Home close, idle timeout or window construction failure have no
        // worker finally block. They still own a verified protection exit.
        guardian.Dispose();
    }
}
