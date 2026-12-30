using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.GameCheck;

namespace Rightpad.Face.LocatorPair;

internal sealed class Session : IDisposable
{
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    private readonly CancellationTokenSource stop=new();
    internal readonly Measure Results=new();
    internal readonly Schedule Cues=new();
    internal readonly Task Work;
    private readonly long opened=Time.Now;
    private long pulse;
    private int started;
    private string? reason;
    internal string Ended=>Volatile.Read(ref reason)??"";
    internal bool Started=>Volatile.Read(ref started)!=0;

#if PAIR_CHECK
    private const bool Pattern=true;
#else
    private const bool Pattern=false;
#endif
    internal Session()
    {
        pulse=opened;
        Work=Task.Run(Observe);
    }

    internal void Pulse()=>Interlocked.Exchange(ref pulse,Time.Now);
    internal void Finish(string why)
    {
        if(Interlocked.CompareExchange(ref reason,why,null)==null)stop.Cancel();
    }
    private void Guard(object? _)
    {
        try
        {
            if(stop.IsCancellationRequested)return;
            long now=Time.Now;
            if(now-Interlocked.Read(ref pulse)>3_000_000 || now-opened>75_000_000)
                Finish("timeout");
#if PAIR_LIVE
            if(!Desktop.Available())Finish("desktop");
#endif
        }
        catch{Finish("desktop");}
    }

    private async Task Observe()
    {
        using var clock=new System.Threading.Timer(Guard,null,0,150);
        var token=stop.Token;
        string step="locator";
        try
        {
            await Locator.Run(Runtime,Program.Scratch,Pattern,token,async locator=>
            {
                token.ThrowIfCancellationRequested();
                using var bridge=new FrameBridge();
                using var source=CancellationTokenSource.CreateLinkedTokenSource(token);
                step="camera";
#if PAIR_CHECK
                var pump=Task.Factory.StartNew(()=>Checks.Generate(bridge,source.Token),CancellationToken.None,
                    TaskCreationOptions.LongRunning,TaskScheduler.Default);
#else
                var pump=Camera.Program.Capture("TailUhd60",Camera.Program.TailCaptureLimit,
                    new Camera.Frames(2160,raw:true,transport:bridge.Slots),source.Token,compare:true,requireClean:true);
#endif
                try
                {
                    await Consume(bridge,locator,pump,token);
                    if(!token.IsCancellationRequested)Finish("camera");
                }
                finally
                {
                    source.Cancel();
                    await pump;
                    if(!bridge.Empty)throw new InvalidDataException("buffers");
                    step="locator";
                }
            });
        }
        catch(OperationCanceledException) when(token.IsCancellationRequested && !Started) {}
        catch(Exception e)
        {
#if PAIR_CHECK
            Console.Error.WriteLine(e);
#else
            _=e;
#endif
            Interlocked.Exchange(ref reason,step);
            stop.Cancel();
        }
        finally
        {
            await clock.DisposeAsync();
            Results.Clear();
            Demonstration.LocalWorker.Forget();
            Finish("ended");
        }
    }

    private async Task Consume(FrameBridge bridge,Locator locator,Task pump,CancellationToken token)
    {
        var kernel=new PixelKernel();
        var reduced=new byte[FrameBridge.Reduced];
        long last=Time.Now,stamp=-1;
        while(!token.IsCancellationRequested && !pump.IsCompleted)
        {
            if(Time.Now-last>(Started?3_500_000:15_000_000)){Finish("timeout");break;}
            if(!bridge.Slots.Take(out var raw,out long at))
            {
                await bridge.Slots.WaitNext().ConfigureAwait(false);
                continue;
            }
            try
            {
                var key=bridge.Held(raw.Span,at,out bool fresh);
                if(!fresh || key.ArrivalUs/1000<=stamp){Results.SourceGaps++;continue;}
                if(!key.Current(Time.Now)){Results.Skipped++;continue;}
                PixelKernel.Reduce(raw.Span,reduced);
                var upright=kernel.Rotate(reduced);
                if(token.IsCancellationRequested)break;
                if(!key.Current(Time.Now)){Results.Skipped++;continue;}
                stamp=key.ArrivalUs/1000;
                var result=await locator.Compare(key,at,upright);
                if(bridge.Slots.HeldSlot(key.Capture,at,raw.Span)!=key.Slot)
                    throw new InvalidDataException("slot mismatch");
                last=Time.Now;
                Results.Add(Cues.At(key.ArrivalUs),result,!key.Current(last));
                Volatile.Write(ref started,1);
            }
            finally
            {
                kernel.Clear();
                Array.Clear(reduced);
                bridge.Slots.Release(at);
            }
        }
        if(!kernel.Empty || reduced.AsSpan().IndexOfAnyExcept((byte)0)>=0)
            throw new InvalidDataException("frame not cleared");
    }
    public void Dispose()
    {
        Finish("closed");
        Work.GetAwaiter().GetResult();
        stop.Dispose();
    }
}
