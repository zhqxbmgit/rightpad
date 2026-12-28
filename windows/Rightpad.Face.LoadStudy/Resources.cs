using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

internal readonly record struct Counters(long CpuTicks, long Private, long Working, int Handles);
internal readonly record struct Sample(long At, Counters Host, Counters Locator, long? DedicatedBytes);
internal sealed record Checkpoint(int Second, double AverageLogicalCores, double HostPrivateMiB,
    double LocatorPrivateMiB, int Handles);
internal sealed record ResourcesReport(int Samples, double SpanSeconds, double HostCpuMs, double LocatorCpuMs,
    double AverageLogicalCores, double PrivateStartMiB, double PrivateEndMiB, double PrivatePeakMiB,
    double PrivateDeltaMiB, double SecondHalfDeltaMiB, double WorkingSetPeakSumMiB,
    int HandlesStart, int HandlesEnd, int HandlesPeak, double? DedicatedPeakMiB, Checkpoint[] Progress);

internal sealed class Resources : IDisposable
{
    // Win64 PROCESS_MEMORY_COUNTERS_EX. Only query this host and its verified child.
    [StructLayout(LayoutKind.Explicit, Size=80)]
    private struct Memory
    {
        [FieldOffset(0)] public uint Size;
        [FieldOffset(16)] public long Working;
        [FieldOffset(72)] public long Private;
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetProcessTimes(SafeProcessHandle h, out long created, out long exit,
        out long kernel, out long user);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool K32GetProcessMemoryInfo(SafeProcessHandle h, ref Memory data, uint size);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetProcessHandleCount(SafeProcessHandle h, out int count);

    private readonly Process self = Process.GetCurrentProcess();
    private readonly SafeProcessHandle? child;
    private readonly long midpoint;
    private long privatePeak, workingPeak, middle, gpuPeak;
    private bool gpuKnown = true;
    private int count, handlesPeak;
    private Sample first, last;
    private readonly List<Checkpoint> progress = [];
    private readonly long start;
    private Sample checkpoint;

    internal Resources(Slice window, SafeProcessHandle? child)
    {
        this.child = child;
        start = window.From;
        midpoint = window.From + window.Duration/2;
    }

    internal static Counters Read(SafeProcessHandle handle)
    {
        Memory m = new() { Size=80 };
        if (!GetProcessTimes(handle,out _,out _,out long k,out long u) ||
            !K32GetProcessMemoryInfo(handle,ref m,m.Size) || !GetProcessHandleCount(handle,out int n))
            throw new Win32Exception();
        return new(k+u,m.Private,m.Working,n);
    }

    // No system-wide counters or GPU tracking. An unavailable reading must
    // stay unavailable throughout the report even if other samples exist.
    internal void Take() => Add(new(Time.Now,Read(self.SafeHandle),child == null ? default : Read(child),null));

    internal void Add(Sample point)
    {
        if (count > 0 && (point.At <= last.At || point.Host.CpuTicks < last.Host.CpuTicks ||
            point.Locator.CpuTicks < last.Locator.CpuTicks) || point.DedicatedBytes < 0)
            throw new InvalidDataException("Resource clock");
        if (count++ == 0) first = checkpoint = point;
        last = point;
        if (point.At <= midpoint) middle = Private(point);
        privatePeak = Math.Max(privatePeak,Private(point));
        workingPeak = Math.Max(workingPeak,point.Host.Working+point.Locator.Working);
        handlesPeak = Math.Max(handlesPeak,Handles(point));
        gpuKnown &= point.DedicatedBytes.HasValue;
        gpuPeak = Math.Max(gpuPeak,point.DedicatedBytes ?? 0);
        if (point.At-start >= (progress.Count+1)*60_000_000L)
        {
            double cpuTicks = point.Host.CpuTicks-checkpoint.Host.CpuTicks +
                point.Locator.CpuTicks-checkpoint.Locator.CpuTicks;
            progress.Add(new((int)((point.At-start)/1e6),cpuTicks/((point.At-checkpoint.At)*10d),
                point.Host.Private/1048576d,point.Locator.Private/1048576d,Handles(point)));
            checkpoint=point;
        }
    }

    private static long Private(Sample s) => s.Host.Private+s.Locator.Private;
    private static int Handles(Sample s) => s.Host.Handles+s.Locator.Handles;

    internal ResourcesReport Summary()
    {
        if (count < 2 || middle == 0) throw new InvalidDataException("Incomplete resource sampling");
        double duration = (last.At-first.At)/1e6;
        double host = (last.Host.CpuTicks-first.Host.CpuTicks)/1e4;
        double locator = (last.Locator.CpuTicks-first.Locator.CpuTicks)/1e4;
        const double mb = 1024*1024;
        return new(count,duration,host,locator,(host+locator)/(1000*duration),
            Private(first)/mb,Private(last)/mb,privatePeak/mb,
            (Private(last)-Private(first))/mb,(Private(last)-middle)/mb,workingPeak/mb,
            Handles(first),Handles(last),handlesPeak,gpuKnown ? gpuPeak/mb : null,progress.ToArray());
    }
    public void Dispose() => self.Dispose();
}
