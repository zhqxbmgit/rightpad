extern alias capture;
using System.Diagnostics;
using Rightpad.Face.NightStudy;
using N=capture::Rightpad.Face.Natural;
using Stage=capture::Rightpad.Face.Camera.JointStage;

namespace Rightpad.Face.NightWatch;

internal enum NightPhase { Preview, Warmup, Timing, Switching, Releasing, Complete, Cancelled }
internal readonly record struct Progress(NightPhase Phase,int Fps,long Origin);
internal interface INightSession : IDisposable
{
    Task Start();
    Progress Status {get;}
    bool Preview(byte[] bgra,out long at);
    bool Confirm(out long origin);
    void Cancel();
    Results Finish();
}

// Exactly one owner controls the three independent sessions. Never start a
// successor until both workers have stopped and the interval has passed review.
internal sealed class NightSession(string runtime,string work,NightPattern? pattern=null) : INightSession
{
    private readonly object gate=new();
    private readonly CancellationTokenSource stop=new();
    private Task? worker;
    private NightSegment? active;
    private Progress status=new(NightPhase.Preview,60,0);
    private Results? result;
    private bool disposed;
    public Progress Status { get { lock(gate) return status; } }
    public Task Start()
    {
        lock(gate)
        {
            if(disposed || worker!=null || stop.IsCancellationRequested)
                throw new InvalidOperationException("night already started");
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
            status=new(NightPhase.Warmup,60,origin);
            return true;
        }
    }
    public void Cancel()
    {
        lock(gate)
        {
            if(disposed) return;
            stop.Cancel();
            result=null;
            status=new(NightPhase.Cancelled,status.Fps,0);
        }
    }

    private async Task Run()
    {
        var completed=new StageResult[3];
        try
        {
            for(int i=0;i<3;i++)
            {
                int fps=i switch {0=>60,1=>50,_=>30};
                if(stop.IsCancellationRequested) return;
                using var part=new NightSegment(fps,Stopwatch.GetTimestamp);
                using var lifetime=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                lock(gate)
                {
                    if(stop.IsCancellationRequested) return;
                    if(status.Fps!=fps || status.Phase!=(i==0?NightPhase.Preview:NightPhase.Switching))
                        throw new InvalidDataException("unexpected transition");
                    active=part;
                }
                var ingress=part.Feed.Ingress;
                var trace=ingress.Trace!;
                try
                {
                    var producer=pattern?.Open(fps);
                    long began=Stopwatch.GetTimestamp(),stopped=0;
                    var task=producer==null?N.Session.ObservePersonal(runtime,work,ingress,lifetime.Token):
                        N.Session.TestJointWorker(runtime,work,ingress,producer,lifetime.Token);
                    try
                    {
                        // First stage waits for the user. Later stages validate
                        // a fresh raster internally under the original consent.
                        while(!stop.IsCancellationRequested && !task.IsCompleted)
                        {
                            var info=Status;
                            if(info.Origin==0)
                            {
                                if(Stopwatch.GetElapsedTime(began).TotalSeconds>(i==0?62:25))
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
                                    Set(new(NightPhase.Releasing,fps,0));
                                    break;
                                }
                                if(elapsed>=Stopwatch.Frequency && info.Phase==NightPhase.Warmup)
                                {
                                    trace.Mark(Stage.Timing);
                                    Set(new(NightPhase.Timing,fps,info.Origin));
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
                    completed[i]=part.Finish(stopped);
                    producer?.Check(completed[i]);
                    if(i<2)
                    {
                        Set(new(NightPhase.Switching,i==0?50:30,0));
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
            lock(gate)
            {
                if(stop.IsCancellationRequested) return;
                result=new(completed[0],completed[1],completed[2]);
                status=new(NightPhase.Complete,30,0);
            }
        }
        catch(OperationCanceledException) when(stop.IsCancellationRequested) { }
        finally { Array.Clear(completed); }
    }

    private readonly byte[] unseen=new byte[640*360*4];
    private void AutoConfirm(NightSegment part)
    {
        try
        {
            if(!part.Feed.Preview(unseen,out _)) return;
            lock(gate)
            {
                if(stop.IsCancellationRequested || status.Phase!=NightPhase.Switching || part.Fps==60) return;
                part.Feed.Ingress.Trace!.Mark(Stage.Preview);
                if(part.Feed.Confirm(out long origin))
                    status=new(NightPhase.Warmup,part.Fps,origin);
            }
        }
        finally { Array.Clear(unseen); }
    }
    private void Set(Progress next)
    {
        lock(gate) if(!stop.IsCancellationRequested) status=next;
    }
    public Results Finish()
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
            result=null;
            Array.Clear(unseen);
            stop.Dispose();
        }
    }
}
