using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class MouseStartupRecoveryTests
{
    const string MissingNode = "mouse creation failed: driver-backed device node absent; libvirtualhid SendInput fallback rejected before input";
    static NativeVirtualHidMouseException Transient() => new(2, MissingNode, "create");
    public static readonly (string Name, Func<Task> Run)[] Cases =
    [
        ("mouse startup first success without wait", FirstSuccess),
        ("mouse startup exact classifier and permanent failures", Permanent),
        ("mouse startup recovery gates listeners and accepts fresh input", Recovery),
        ("mouse startup permanent error ends recovery", PermanentAfterWait),
        ("mouse startup deadline and hard attempt cap", Bounds),
        ("mouse startup late wake skips create", LateWake),
        ("mouse startup cancel and fresh run fence", CancelAndRestart),
        ("mouse startup Stop joins and disposes in-flight create", StopCreate),
        ("mouse startup UI cancellation usable", UiCancel),
        ("diagnostics start and confirmed stop of a running receiver", UiRunningStop),
        ("mouse startup settings Restart retains existing behavior", SettingsRestart)
    ];
    sealed record Wait(TimeSpan Duration, TaskCompletionSource<bool> Done);
    sealed class Harness : IAsyncDisposable
    {
        public readonly Channel<Wait> Waits = Channel.CreateUnbounded<Wait>();
        public readonly ConcurrentQueue<string> Log = new();
        public readonly VirtualHidTests.FakeNative Native = new();
        public readonly RuntimeSettingsStore Store = new();
        public readonly ReceiverRuntime Runtime;
        public int Calls, Delays;
        public long Ticks;
        public Harness(Func<Harness, int, IMouseOutput> factory, MouseBackend backend = MouseBackend.VirtualHid)
        {
            Runtime = new(Store, new QueueWriter(Log), backend, new(IPAddress.Loopback, 0),
                () => factory(this, Interlocked.Increment(ref Calls)),
                mouseStartupDelay: (duration, token) =>
                {
                    Interlocked.Increment(ref Delays);
                    var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    Waits.Writer.TryWrite(new(duration, done)); return done.Task.WaitAsync(token);
                }, mouseStartupTimestamp: () => Volatile.Read(ref Ticks));
        }
        public IMouseOutput Mouse() => new LibVirtualHidMouseOutput(Native);
        public Task<Wait> Next() => Waits.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        public void Complete(Wait wait, TimeSpan? elapsed = null)
        {
            Interlocked.Add(ref Ticks, (long)((elapsed ?? wait.Duration).TotalSeconds * Stopwatch.Frequency));
            wait.Done.TrySetResult(true);
        }
        public async ValueTask DisposeAsync() => await Runtime.StopAsync();
    }
    sealed class QueueWriter(ConcurrentQueue<string> log) : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public override void WriteLine(string? value) => log.Enqueue(value ?? "");
    }
    static async Task FirstSuccess()
    {
        await using var h = new Harness((h, _) => h.Mouse()); await h.Runtime.StartAsync();
        Equal(ReceiverState.Running, h.Runtime.CaptureSnapshot().RuntimeState, "Start awaits ordinary success");
        Equal(1, h.Calls, "one create"); Equal(0, h.Delays, "no delay");
    }
    static async Task Permanent()
    {
        Check(Transient().IsStartupReadinessTransient, "exact result eligible");
        foreach (var error in new NativeVirtualHidMouseException[] { new(3, MissingNode, "create"),
            new(2, MissingNode, "output"), new(2, MissingNode + ".", "create"), new(2, "broker unavailable", "create") })
        {
            Check(!error.IsStartupReadinessTransient, "other status/operation/text excluded");
            await using var h = new Harness((_, _) => throw error); await h.Runtime.StartAsync();
            Equal(ReceiverState.Error, h.Runtime.CaptureSnapshot().RuntimeState, "failure visible");
            Equal(1, h.Calls, "one create"); Equal(0, h.Delays, "no retry");
        }
        await using var other = new Harness((_, _) => throw Transient(), MouseBackend.SendInput);
        await other.Runtime.StartAsync(); Equal(0, other.Delays, "other backend excluded");
    }
    static async Task Recovery()
    {
        await using var h = new Harness((h, n) => n < 3 ? throw Transient() : h.Mouse());
        await h.Runtime.StartAsync().WaitAsync(TimeSpan.FromSeconds(5)); var first = await h.Next();
        Equal(ReceiverState.Starting, h.Runtime.CaptureSnapshot().RuntimeState, "waiting state");
        Check(h.Runtime.LocalEndpoint is null && h.Runtime.DiscoveryEndpoint is null, "no listeners before device");
        Check(h.Native.Events.IsEmpty, "no output before device");
        h.Complete(first); h.Complete(await h.Next());
        await RuntimeTests.Until(() => h.Runtime.CaptureSnapshot().RuntimeState == ReceiverState.Running);
        Check(h.Runtime.CaptureSnapshot().LastError is null, "transient not latched"); Equal(3, h.Calls, "serial attempts");
        Check(h.Log.Any(x => x.StartsWith("mouse_startup_recovered:")), "recovery logged");
        using var sender = new UdpClient();
        await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Down, 3, 0, new TouchSample(0, 0, 0)), h.Runtime.LocalEndpoint!);
        await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Move, 3, 1, new TouchSample(1, 10, 0)), h.Runtime.LocalEndpoint!);
        await RuntimeTests.Until(() => h.Native.Events.Any(e => e.Kind == "move"));
        Equal(0L, h.Runtime.CaptureSnapshot().MouseOutputFailures, "fake output healthy");
    }
    static async Task PermanentAfterWait()
    {
        await using var h = new Harness((_, n) => n == 1 ? throw Transient() : throw new IOException("permanent"));
        await h.Runtime.StartAsync(); h.Complete(await h.Next()); await h.Runtime.Completion;
        Equal("permanent", h.Runtime.CaptureSnapshot().LastError!, "actual final error retained"); Equal(2, h.Calls, "stops retrying");
    }
    static async Task Bounds()
    {
        foreach (bool advance in new[] { true, false })
        {
            await using var h = new Harness((_, _) => throw Transient()); await h.Runtime.StartAsync();
            for (int i = 0; i < 60; i++)
            { var wait = await h.Next(); Equal(TimeSpan.FromSeconds(2), wait.Duration, "fixed interval"); h.Complete(wait, advance ? null : TimeSpan.Zero); }
            await h.Runtime.Completion.WaitAsync(TimeSpan.FromSeconds(5));
            Equal(advance ? 60 : 61, h.Calls, "deadline excludes create at 120s; hard cap handles static clock");
            Equal(ReceiverState.Error, h.Runtime.CaptureSnapshot().RuntimeState, "timeout error");
            Equal(Transient().Message, h.Runtime.CaptureSnapshot().LastError!, "native error retained");
            Check(h.Log.Any(x => x.StartsWith("mouse_startup_retry_timeout:")), "timeout recorded");
        }
    }
    static async Task LateWake()
    {
        await using var h = new Harness((_, _) => throw Transient()); await h.Runtime.StartAsync();
        h.Complete(await h.Next(), TimeSpan.FromMinutes(3)); await h.Runtime.Completion;
        Equal(1, h.Calls, "expired create skipped");
    }
    static async Task CancelAndRestart()
    {
        await using var h = new Harness((_, _) => throw Transient()); await h.Runtime.StartAsync(); var old = await h.Next();
        await h.Runtime.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
        Equal(ReceiverState.Stopped, h.Runtime.CaptureSnapshot().RuntimeState, "cancel is clean");
        Check(h.Runtime.CaptureSnapshot().LastError is null, "no cancellation error");
        await h.Runtime.StartAsync(); var fresh = await h.Next();
        h.Complete(old); Equal(2, h.Calls, "old wait fenced");
        h.Complete(fresh); _ = await h.Next(); Equal(3, h.Calls, "fresh budget works");
    }
    static async Task StopCreate()
    {
        using var entered = new ManualResetEventSlim(); using var release = new ManualResetEventSlim();
        await using var h = new Harness((h, n) =>
        { if (n == 1) throw Transient(); entered.Set(); Check(release.Wait(5000), "create released"); return h.Mouse(); });
        try
        {
            await h.Runtime.StartAsync(); h.Complete(await h.Next());
            Check(await Task.Run(() => entered.Wait(5000)), "create entered");
            var stop = h.Runtime.StopAsync();
            await RuntimeTests.Until(() => h.Runtime.CaptureSnapshot().RuntimeState == ReceiverState.Stopping);
            Check(!stop.IsCompleted, "Stop joins create"); release.Set(); await stop;
            Equal(1, h.Native.Events.Count(e => e.Kind == "dispose"), "candidate disposed once");
            Check(h.Runtime.LocalEndpoint is null && !h.Native.Events.Any(e => e.Kind == "move"), "never published canceled candidate");
        }
        finally { release.Set(); }
    }
    sealed class StartupMemory : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name, string command) => throw new InvalidOperationException("no startup writes");
        public void Delete(string name) => throw new InvalidOperationException("no startup writes");
    }
    static async Task UiCancel()
    {
        await using var h = new Harness((_, _) => throw Transient());
        var file = new SettingsFileStore(Path.Combine(Path.GetTempPath(), "unused-" + Guid.NewGuid() + ".json"));
        var vm = new MainViewModel(h.Runtime, new(h.Store, file), new(new(new StartupMemory(), @"C:\fake\Receiver.exe")));
        await vm.StartAsync(); _ = await h.Next(); vm.Refresh();
        Equal("取消启动", vm.ActionText, "cancel label"); Check(vm.CanToggle, "cancel enabled");
        await vm.ToggleAsync(() => false).WaitAsync(TimeSpan.FromSeconds(5));
        Equal(ReceiverState.Starting, h.Runtime.CaptureSnapshot().RuntimeState, "safe default preserves the starting run");
        await vm.ToggleAsync(() => true).WaitAsync(TimeSpan.FromSeconds(5));
        Equal("启动接收器", vm.ActionText, "start restored"); Check(vm.CanToggle && vm.IsStopped, "UI stopped");
    }
    static async Task UiRunningStop()
    {
        await using var h = new Harness((state, _) => state.Mouse());
        var file = new SettingsFileStore(Path.Combine(Path.GetTempPath(), "unused-" + Guid.NewGuid() + ".json"));
        var vm = new MainViewModel(h.Runtime, new(h.Store, file), new(new(new StartupMemory(), @"C:\fake\Receiver.exe")));
        await vm.ToggleAsync(() => throw new Exception("Starting must not ask for stop confirmation"));
        var running = h.Runtime.CaptureSnapshot();
        var endpoint = h.Runtime.LocalEndpoint!;
        Equal(ReceiverState.Running, running.RuntimeState, "started");
        await vm.ToggleAsync(() => false);
        Equal(ReceiverState.Running, h.Runtime.CaptureSnapshot().RuntimeState, "continue keeps listening");
        Equal(running.RunId, h.Runtime.CaptureSnapshot().RunId, "same run after continue");
        await vm.ToggleAsync(() => true);
        Equal(ReceiverState.Stopped, h.Runtime.CaptureSnapshot().RuntimeState, "explicit stop reaches runtime");
        using var rebound = new UdpClient(endpoint);
        Equal(endpoint, rebound.Client.LocalEndPoint, "confirmed stop released the test port");
    }
    static async Task SettingsRestart()
    {
        await using var h = new Harness((h, n) => n == 1 ? h.Mouse() : throw Transient()); await h.Runtime.StartAsync();
        var result = await h.Runtime.RestartAsync(); Check(!result.Succeeded && !result.Restored, "restart failure visible");
        Equal(4, h.Calls, "existing two target/one recovery attempts"); Equal(0, h.Delays, "restart never mistakes Starting for success");
    }
}
