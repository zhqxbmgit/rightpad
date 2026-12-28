using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Rightpad.Face.Manager;

// A local one-shot wait only. No change to the system timer resolution.
// A stale callback can only ask the manager to recheck its own clock under gate.
internal sealed class DeadlineWake : WaitHandle
{
    private readonly RegisteredWaitHandle? registration;
    private readonly Timer fallback;
    private bool precise;
    public bool Precise => Volatile.Read(ref precise);

    public DeadlineWake(TimerCallback wake)
    {
        fallback = new Timer(wake);
        SafeWaitHandle = CreateWaitableTimerExW(0, 0, 2, 0x100002);
        if (SafeWaitHandle.IsInvalid) return;
        registration = ThreadPool.RegisterWaitForSingleObject(this, (_, _) => wake(null),
            null, Timeout.Infinite, false);
        precise = true;
    }

    public void Arm(TimeSpan remaining)
    {
        if (precise)
        {
            long relative = -Math.Max(1, remaining.Ticks);
            if (SetWaitableTimer(SafeWaitHandle, ref relative, 0, 0, 0, false)) return;
            Volatile.Write(ref precise, false);
        }
        fallback.Change((int)Math.Clamp(Math.Ceiling(remaining.TotalMilliseconds), 1, int.MaxValue),
            Timeout.Infinite);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            registration?.Unregister(null);
            fallback.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint attrs, nint name, uint flags, uint access);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle handle, ref long due, int period,
        nint callback, nint arg, [MarshalAs(UnmanagedType.Bool)] bool resume);
}
