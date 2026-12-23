using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Receiver;

// Run-local worker. Disabled at startup means no thread and no Windows sampling.
// When switched off the worker parks without a timer. No UIA, hooks or input injection.
internal sealed class WindowsViewObserver : IDisposable
{
    private readonly RuntimeSettingsStore store;
    private readonly Func<long> pad;
    private readonly ViewFeed feed;
    private readonly AutoResetEvent change = new(false);
    private readonly object gate = new();
    private volatile bool closed;
    private Thread? worker;
    private object? activation;
    private readonly Func<long,ViewFrame> read;
    public WindowsViewObserver(RuntimeSettingsStore store, ViewFeed feed, Func<long> pad,
        Func<long,ViewFrame>? read = null)
    {
        this.store = store;
        this.pad = pad;
        this.feed = feed;
        this.read = read ?? Sample;
        store.Published += Update;
        Update();
    }
    private void Update()
    {
        lock (gate)
        {
            var next = store.Sensitivity.Settings.Activation;
            if (closed || activation == next) return;
            activation = next;
            feed.Publish(null);
            if (worker != null) { change.Set(); return; }
            if (next == null) return;
            try
            {
                worker = new Thread(Loop) { IsBackground = true, Name = "rightpad view observer" };
                worker.Start();
            }
            catch (Exception) { worker = null; }
        }
    }
    private void Loop()
    {
        try
        {
            while (!closed)
            {
                var token = store.Sensitivity.Settings.Activation;
                if (token == null) { change.WaitOne(); continue; }
                var logic = new ViewRecognition(token, Stopwatch.Frequency);
                try
                {
                    using var timer = new EventWaitHandle(false, EventResetMode.AutoReset);
                    using var handle = MotionClock.CreateWaitableTimerExW(0, null, 2, 0x1F0003);
                    if (handle.IsInvalid) throw new InvalidOperationException();
                    timer.SafeWaitHandle.Dispose();
                    timer.SafeWaitHandle = handle;
                    WaitHandle[] waits = [change,timer];
                    long due = -40_000;
                    if (!MotionClock.SetWaitableTimer(handle, ref due, 4, 0, 0, false)) throw new InvalidOperationException();
                    while (!closed && store.Sensitivity.Settings.Activation == token)
                    {
                        long start = Stopwatch.GetTimestamp();
                        var frame = read(start);
                        var result = logic.Observe(frame, frame.Mouse < 0);
                        feed.Publish(result);
                        if (WaitHandle.WaitAny(waits) == 0) break;
                    }
                }
                catch (Exception)
                {
                    feed.Publish(null);
                    change.WaitOne(1000);
                }
            }
        }
        finally
        {
            feed.Publish(null);
            lock (gate) change.Dispose();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (closed) return;
            store.Published -= Update;
            closed = true;
            if (worker == null) change.Dispose();
            else change.Set();
        }
        worker?.Join(300);
        feed.Publish(null);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X,Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Cursor { public int Size,Flags; public nint Handle; public Point Point; }
    private const string User = "user32.dll";
    [DllImport(User)] private static extern nint GetForegroundWindow();
    [DllImport(User)] private static extern nint GetShellWindow();
    [DllImport(User)] private static extern nint GetDesktopWindow();
    [DllImport(User)] private static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport(User)] private static extern bool GetClientRect(nint h, out ViewRect rect);
    [DllImport(User)] private static extern bool ClientToScreen(nint h, ref Point point);
    [DllImport(User)] private static extern bool GetCursorInfo(ref Cursor cursor);
    [DllImport(User)] private static extern bool GetClipCursor(out ViewRect rect);
    [DllImport(User)] private static extern int GetSystemMetrics(int id);
    [DllImport(User)] private static extern short GetAsyncKeyState(int key);
    [DllImport(User,CharSet=CharSet.Unicode)] private static extern int GetClassNameW(nint hwnd, [Out] char[] name, int size);
    private readonly char[] className = new char[256];
    private static bool Down(int key) => GetAsyncKeyState(key) < 0;

    private ViewFrame Sample(long start)
    {
        ViewFrame Off(bool fault=false) => new(start,Stopwatch.GetTimestamp(),default,PointerArea.Unknown,false,fault ? -1 : 0,-1);
        var h = GetForegroundWindow();
        if (h == 0 || h == GetDesktopWindow() || h == GetShellWindow()) return Off();
        uint thread = GetWindowThreadProcessId(h, out uint pid);
        if (thread == 0) return Off(true);
        if (pid == Environment.ProcessId) return Off();
        int n = GetClassNameW(h, className, className.Length);
        if (n == 0) return Off(true);
        if (className.AsSpan(0,n) is "WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return Off();
        Point origin = default;
        Cursor cursor = new() { Size = Marshal.SizeOf<Cursor>() };
        if (!GetClientRect(h,out var bounds) || !ClientToScreen(h,ref origin) ||
            !GetCursorInfo(ref cursor) || cursor.Flags is not (0 or 1) || !GetClipCursor(out var clip)) return Off(true);
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77);
        ViewWindow window = new(h,pid,thread,
            new(origin.X,origin.Y,origin.X + bounds.Right,origin.Y + bounds.Bottom),
            new(left,top,left + GetSystemMetrics(78),top + GetSystemMetrics(79)));
        int mouse = Down(2) || Down(4) || Down(5) || Down(6) ? 2 : Down(1) ? 1 : 0;
        long stamp = pad();
        if (GetForegroundWindow()!=h || GetWindowThreadProcessId(h,out uint endPid)!=thread || endPid!=pid) return Off();
        return new(start,Stopwatch.GetTimestamp(),window,window.Area(clip),cursor.Flags==1,mouse,stamp);
    }
}
