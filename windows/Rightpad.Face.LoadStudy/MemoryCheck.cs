using System.Diagnostics;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

// A separate diagnostic run only. Never force collection in the timed
// comparison or interpret throughput in this run as performance evidence.
internal static class MemoryCheck
{
    private sealed record Point(double PrivateMiB, int HostHandles, double LocatorMiB, int LocatorHandles,
        double ManagedMiB, double AllocatedMiB, double CommittedMiB, double HeapMiB, double FragmentedMiB,
        int Gen0, int Gen1, int Gen2, long PendingFinalizers, int PoolThreads);

    private sealed record Cycle(int Seconds, Point Before, Point After, double DiagnosticMs);

    private static Point Take(Process host,bool withChild)
    {
        Counters main = Resources.Read(host.SafeHandle);
        Counters worker = withChild ? Resources.Read(LocalWorker.Peer.Handle) : default;
        const double mb = 1<<20;
        var gc = GC.GetGCMemoryInfo();
        return new(main.Private/mb,main.Handles,worker.Private/mb,worker.Handles,
            GC.GetTotalMemory(false)/mb,GC.GetTotalAllocatedBytes(true)/mb,
            gc.TotalCommittedBytes/mb,gc.HeapSizeBytes/mb,gc.FragmentedBytes/mb,
            GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2),gc.FinalizationPendingCount,
            ThreadPool.ThreadCount);
    }

    private static Cycle Probe(Process host,int second,bool active)
    {
        var before=Take(host,active);
        var timer=Stopwatch.StartNew();
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,false);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration,GCCollectionMode.Forced,true,false);
        var after=Take(host,active);
        return new(second,before,after,timer.Elapsed.TotalMilliseconds);
    }

    // Repeat the same startup and shutdown while holding the drawing set
    // constant. Keep forced collections out of all timed windows.
    internal static async Task Restart(byte[][] drawings)
    {
        using var host=Process.GetCurrentProcess();
        var rows=new List<Cycle>{Probe(host,0,false)};
        for(int i=1;i<=6;i++)
        {
            var trial=await new Bench(Mode.On,5,drawings,vector:true,fixed40:true).Run();
            Require(trial.Released && trial.Flow?.Fresh>0,"Incomplete cleanup");
            var row=Probe(host,i*5,false);
            rows.Add(row);
            var a=row.After;
            Console.WriteLine($"CYCLE {i} managed={row.Before.ManagedMiB:F2}->{a.ManagedMiB:F2} private={a.PrivateMiB:F2} "+
                $"committed={a.CommittedMiB:F2} handles={a.HostHandles}");
        }
        Require(rows.All(x=>x.After.Gen2>=x.Before.Gen2+2),"Missing collection");
        Host.Save("restart.json",new {
            Purpose="构造进程六次启停。Seconds 为累计有效测量秒数，不含预热。每段结束并退出定位后再诊断回收，插画常驻。",
            Samples=rows
        });
        GC.KeepAlive(drawings);
    }

    internal static async Task Run(byte[][] drawings)
    {
        const int seconds=190;
        var bench=new Bench(Mode.On,seconds,drawings);
        var results=new List<Cycle>();
        using var host=Process.GetCurrentProcess();
        var task=bench.Run();
        try
        {
            while (!task.IsCompleted && bench.Window==null) await Task.Delay(20);
            if (bench.Window is Slice window)
            {
                foreach (int second in new[] {5,65,125,185})
                {
                    long due=window.From+second*1_000_000L;
                    while (!task.IsCompleted && Time.Now<due)
                        await Task.WhenAny(task,Task.Delay(200));
                    if (task.IsCompleted) break;
                    Require(Time.Now-due<500_000,"Missed diagnostic boundary");
                    results.Add(Probe(host,second,true));
                }
            }
        }
        finally { await task; }
        var run=await task;
        Require(run.Released && results.Count==4 && results.All(x=>x.After.Gen2>=x.Before.Gen2+2),
            "Incomplete collection control");
        var closed=Probe(host,seconds,false);
        var a=results[0].After;
        var b=results[^1].After;
        Host.Save("memory.json",new {
            Purpose="仅用于构造进程内存归因，主动回收影响这段计时", Seconds=seconds,
            Samples=results,AfterShutdown=closed,
            RetainedManagedDeltaMiB=b.ManagedMiB-a.ManagedMiB, PrivateDeltaMiB=b.PrivateMiB-a.PrivateMiB,
            LocatorDeltaMiB=b.LocatorMiB-a.LocatorMiB, HostHandleDelta=b.HostHandles-a.HostHandles,
            LocatorHandleDelta=b.LocatorHandles-a.LocatorHandles, run.Released
        });
        Console.WriteLine($"PASS four diagnostic collections, retained delta={b.ManagedMiB-a.ManagedMiB:F2} MiB "+
            $"host={b.PrivateMiB-a.PrivateMiB:F2} MiB locator={b.LocatorMiB-a.LocatorMiB:F2} MiB");
        GC.KeepAlive(drawings);
    }
}
