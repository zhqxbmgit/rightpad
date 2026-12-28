using System.Diagnostics;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

internal static partial class Checks
{
    // Clock compression exercises counters, cancellation boundaries and
    // rollover. It is neither eight hours of wall time nor a model test.
    private static void Endurance()
    {
        const long length=8*3600*1_000_000L, count=length/25_000;
        long now=100;
        var round=new Round(Fixtures.Target,1,Mode.On,0,length,()=>now);
        round.Observe(Fixtures.Active);
        round.Ready();
        Slice slice=round.Window!.Value;
        var metrics=new Metrics(slice);
        long allocated=GC.GetAllocatedBytesForCurrentThread();
        for (long n=1;n<=count;n++)
        {
            now=slice.From+(n-1)*25_000+20_000;
            if (n%4==0) round.Observe(Fixtures.Active);
            Ticket ticket=new(1,n,now-20_000,n,(int)(n%3));
            metrics.Taken(ticket);
            var result=round.FinishFrame(ticket,Evidence.Rest);
            Require(result.Count,"Early termination");
            metrics.Done(ticket,result.Now,true);
        }
        allocated=GC.GetAllocatedBytesForCurrentThread()-allocated;
        now=slice.Until;
        round.Watch();
        round.Released(true);
        var flow=metrics.Seal(count,count,count);
        Require(round.Usable && flow.Fresh==count && flow.EffectiveHz==40 &&
            flow.Interval?.N==count-1 && flow.MaxGapMs==25 && flow.Age!.P99Ms==20 &&
            flow.Gap100Ms==0 && allocated<1_000_000,"Eight-hour accounting");
        Console.WriteLine($"PASS virtual 8h {count} frames, hot loop allocated={allocated} bytes");

        slice=slice with { From=1, Until=1_000_001 };
        var mixed=new Metrics(slice);
        void Emit(long n,long at,long finish,bool ok)
        {
            var key=new Ticket(1,n,at,n,1);
            mixed.Taken(key);
            mixed.Done(key,finish,ok);
        }
        Emit(1,1,100_000,true);
        Emit(3,110_000,210_000,true);
        Emit(4,230_000,250_000,false);
        Emit(5,450_000,460_000,true);
        Emit(6,998_000,1_000_001,true);
        var part=mixed.Seal(9,7,7);
        Require(part is { Fresh:2, Unusable:1, Stale:1, Processed:4, IncompleteAtEnd:1,
            MissedAtSource:2, Superseded:1, WaitingAtEnd:1, Gap250Ms:2 } &&
            part.MaxGapMs==540.001 && part.Age!.MaxMs==100,"Mixed ledger");
        var tail=new Times();
        tail.Add(5_000_000);
        Require(tail.Summary() is { P99Ms:null, MaxMs:5000 },"Clipped outage");
        using var resources=new Resources(slice,null);
        resources.Add(new(1,new(0,1048576,8,10),default,1048576));
        resources.Add(new(500_001,new(4_000_000,2097152,8,10),default,2097152));
        resources.Add(new(1_000_001,new(6_000_000,3145728,8,11),new(4_000_000,0,0,1),1048576));
        var totals=resources.Summary();
        Require(totals is { AverageLogicalCores:1, PrivateDeltaMiB:2, SecondHalfDeltaMiB:1,
            DedicatedPeakMiB:2, HandlesPeak:12 },"Resource accounting");
        resources.Add(new(1_000_002,new(6_000_000,3145728,8,11),new(4_000_000,0,0,1),null));
        Require(resources.Summary().DedicatedPeakMiB==null,"Missing GPU reading");
        Host.Save("virtual.json",new { Hours=8,Clock="virtual",Flow=flow,HotLoopAllocated=allocated,Mixed=part });
        Console.WriteLine("PASS exact 100ms expiry, accounting, slow frame, terminal gap, CPU, memory and unknown GPU");
    }

    // Real synthetic locator round-trip. Interrupt while a request is outstanding
    // and again via an exception. Check that both leave the worker's owned job.
    private static void AbortChecks()
    {
        var raster=DrawnFace.Create(Host.Scratch);
        try
        {
            Task.Run(async () =>
            {
                using var cancel=new CancellationTokenSource();
                using var bridge=new FrameBridge();
                bool sent=false, received=false;
                try
                {
                    await Locator.Run(Host.Runtime,Host.Scratch,true,cancel.Token,async locator =>
                    {
                        Bench.Publish(bridge,raster,Stopwatch.GetTimestamp(),1);
                        bool held=await bridge.Take(locator,(_,_,_)=>received=true,cancel.Token,
                            ()=> { sent=true; cancel.Cancel(); });
                        Require(held,"No pending frame");
                    });
                }
                finally { LocalWorker.Forget(); }
                Require(sent && !received && bridge.Empty && !bridge.Slots.Take(out _,out _),"Late publish");
                bool failed=false;
                try
                {
                    await Locator.Run(Host.Runtime,Host.Scratch,true,CancellationToken.None,
                        _=>throw new EndOfStreamException("fixture interruption"));
                }
                catch (EndOfStreamException) { failed=true; }
                finally { LocalWorker.Forget(); }
                Require(failed,"Source fault hidden");
            }).GetAwaiter().GetResult();
        }
        finally { Array.Clear(raster); }
        Console.WriteLine("PASS cancelled pending locator and propagated source fault, no retained lease");
    }
}
