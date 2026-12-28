using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.ExampleFault;

namespace Rightpad.Face.Manager.Tests;

internal static partial class Program
{
    private static TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);
    private static readonly ExampleLimits Limits = new(Ms(900), Ms(2500), Ms(550), Ms(750), Ms(950));
    private static readonly TimeSpan Grace = Ms(600);
    private static string folder = "", evidence = "";
    private static int total, passed;

    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new InvalidOperationException(reason);
    }

    private static async Task Until(Func<bool> done, int limit = 4000)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            if (watch.ElapsedMilliseconds > limit) throw new TimeoutException("Condition not reached");
            await Task.Delay(10);
        }
    }

    private static async Task Test(string name, Func<Task> test)
    {
        total++;
        try
        {
            await test();
            Console.WriteLine($"PASS {name}");
            passed++;
        }
        catch (Exception e) { Console.WriteLine($"FAIL {name}: {e}"); }
    }

    private static WorkerRun Start(Fixture mode, WorkerManager? owner = null) =>
        (owner ?? new WorkerManager()).StartFixture(folder, mode, Limits, Grace);

    private static async Task<WorkerExit> Finish(WorkerRun r)
    {
        var result = await r.Completion.WaitAsync(Ms(6000));
        Console.WriteLine($"  {result} {r.State}");
        Check(!r.State.Active && !r.State.Ready && r.Pid == result.Pid, "not stopped");
        return result;
    }

    private static async Task ExpectFault(Fixture mode, ExampleFault expected)
    {
        await using var r = Start(mode);
        var exit = await Finish(r);
        Check(exit.Fault == expected, $"expected {expected}");
        if (mode == Fixture.NoInference)
            Check(r.State.Captures >= 2 && r.State.Heartbeats >= 2 && r.State.Results == 0, "not independent");
        if (mode == Fixture.NoCapture)
            Check(r.State.Captures == 0 && r.State.Heartbeats >= 2, "no capture fixture");
        if (mode == Fixture.NoHeartbeat)
            Check(r.State.Captures >= 2 && r.State.Results >= 2 && r.State.Heartbeats == 0, "heartbeat fixture");
        if (mode is Fixture.NoConnect or Fixture.NotReady or Fixture.Hang or Fixture.Partial)
            Check(exit.Forced, "unresponsive process escaped forced cleanup");
    }

    private static async Task Normal(Fixture mode, WorkerManager? manager = null)
    {
        await using var r = Start(mode, manager);
        await Until(() => r.State.Results >= 5 || !r.State.Active);
        var state = r.State;
        r.Stop();
        Check(!r.State.Active, "stop waited for graceful shutdown");
        r.Stop();
        var result = await Finish(r);
        Check(state.Ready && state.Observing && state.Heartbeats > 0 && state.Captures >= state.Results &&
            state.Results >= 5 && result.ClockRoundTripMs > 0, "handshake or progress");
        Check(result is { Fault: None, Code: 0, Forced: false, Acknowledged: true, Detail: null }, "unclean shutdown");
    }

    private static async Task Reset(Fixture mode)
    {
        await using var r = Start(mode);
        await Until(() => r.State.Captures >= 2);
        Check(!r.ResetCapture(0) && r.ResetCapture(1) && !r.ResetCapture(1), "old request");
        if (mode == Fixture.Delayed)
        {
            await Until(() => r.State.Results >= 2 || !r.State.Active);
            var before = r.State;
            r.Stop();
            var exit = await Finish(r);
            Check(before is { Drained: 1, Acknowledged: 2, Generation: 2, Replaced: > 0 } &&
                before.Results >= 2 && exit.Acknowledged && !exit.Forced, "old result or reset");
        }
        else
        {
            var result = await Finish(r);
            Check(result.Fault == IncompatibleProtocol, "invalid or missing ack accepted");
            if (mode == Fixture.OldStamp)
                Check(r.State.Acknowledged == 2 && result.Detail == "Before generation acknowledgement", "pre-ack frame");
            else
                Check(r.State.Acknowledged == 1 && (mode != Fixture.NoAck ||
                    result.Detail == "Reset acknowledgement timeout"), "missing ACK misclassified");
        }
    }

    private static async Task SlowClose()
    {
        var owner = new WorkerManager();
        await using var r = Start(Fixture.SlowClose, owner);
        await Until(() => r.State.Results > 0);
        var watch = Stopwatch.StartNew();
        r.Stop();
        var local = watch.Elapsed.TotalMilliseconds;
        Check(!r.State.Active && !r.Completion.IsCompleted, "release behind close");
        try
        {
            await using var duplicate = Start(Fixture.Normal, owner);
            throw new Exception("overlapping launch");
        }
        catch (InvalidOperationException) { }
        var result = await Finish(r);
        Console.WriteLine($"  local stop={local:F3} ms, verified exit={watch.Elapsed.TotalMilliseconds:F1} ms");
        Check(result is { Forced: true, Fault: None, Closing: true, Acknowledged: false } &&
            watch.Elapsed >= Grace && watch.Elapsed < Ms(3500), "unbounded slow close");
        await Normal(Fixture.Normal, owner);
    }

    private static async Task StopDuringReset()
    {
        await using var r = Start(Fixture.StopDuringReset);
        await Until(() => r.State.Observing);
        Check(r.ResetCapture(1) && !r.State.Observing, "reset retained prior progress");
        await Task.Delay(30);
        r.Stop();
        var exit = await Finish(r);
        Check(exit is { Fault: None, Acknowledged: true, Forced: false } &&
            !r.State.Observing && !r.State.Active, "late acknowledgement restarted stream");
    }

    private static async Task ExitAfterBye()
    {
        await using var r = Start(Fixture.HangAfterBye);
        await Until(() => r.State.Observing);
        r.Stop();
        var exit = await Finish(r);
        Check(exit is { Forced: true, Closing: true, Acknowledged: true }, "ack mistaken for exit");
    }

    private static async Task SilentManager(bool disconnect)
    {
        string name = "rpadface-" + Guid.NewGuid().ToString("N");
        using var server = LocalWorker.Server(name);
        using var child = new OwnedChild(Path.Combine(folder, "python.exe"), folder, "-I", "-B", "-S",
            Path.Combine(folder, "fixture.py"), name, Environment.ProcessId.ToString(), "Normal");
        using var limit = new CancellationTokenSource(Ms(2500));
        var run = Guid.NewGuid();
        await server.WaitForConnectionAsync(limit.Token);
        Check(LocalWorker.Matches(server, child), "unexpected worker");
        var hello = new Packet(Kind.Hello, Environment.ProcessId, Stopwatch.GetTimestamp(), Stopwatch.Frequency, 1);
        await server.WriteAsync(hello.Encode(run), limit.Token);
        Check((await Packet.ReadAsync(server, run, limit.Token)).Kind == Kind.Peer &&
            (await Packet.ReadAsync(server, run, limit.Token)).Kind == Kind.Ready, "not ready");
        if (disconnect) server.Dispose();
        var watch = Stopwatch.StartNew();
        await Until(() => child.Exited, 6000);
        Console.WriteLine($"  silent supervisor, disconnected={disconnect}, code={child.ExitCode}, {watch.ElapsedMilliseconds} ms");
        Check(child.ExitCode == (disconnect ? 71 : 74), "worker failed to exit independently");
    }

    private static async Task IndependentJobs()
    {
        await using var other = Start(Fixture.Normal);
        await Until(() => other.State.Observing);
        long before = other.State.Results;
        await ExpectFault(Fixture.Hang, HeartbeatTimeout);
        Check(other.State.Observing && other.State.Results > before, "unrelated fixture interrupted");
        other.Stop();
        Check((await Finish(other)).Acknowledged, "second job failed to stop");
    }

    private static async Task UnexpectedExit()
    {
        await using var r = Start(Fixture.Exit);
        var exit = await Finish(r);
        Check(exit.Fault is WorkerExited or ChannelLost && exit.Code == 73, "unexpected process exit");
    }

    private static async Task EarlyStop()
    {
        await using var r = Start(Fixture.NoConnect);
        r.Stop();
        Check(!r.State.Active, "startup stop");
        var result = await Finish(r);
        Check(result is { Forced: true, Fault: None }, "startup leak");
    }

    private static async Task WrongClient()
    {
        var name = "rpadface-" + Guid.NewGuid().ToString("N");
        using var server = LocalWorker.Server(name);
        using var child = new OwnedChild(Path.Combine(folder, "python.exe"), folder, "-I", "-B", "-S",
            Path.Combine(folder, "fixture.py"), name, Environment.ProcessId.ToString(), "NoConnect");
        using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var limit = new CancellationTokenSource(Ms(2000));
        var accept = server.WaitForConnectionAsync(limit.Token);
        await client.ConnectAsync(limit.Token);
        await accept;
        Check(!child.Exited && !LocalWorker.Matches(server, child), "foreign client accepted");
        child.CloseJob();
        await Until(() => child.Exited);
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(SafeProcessHandle process, int exitCode);

    private static async Task Orphan(bool early)
    {
        // Kill only the nested test manager, while the outer test job stays open.
        // Check the exact worker handle acquired while both processes are alive.
        string flag = early ? "--startup" : "--nested";
        var marker = Path.Combine(evidence, flag + ".txt");
        var app = Path.Combine(AppContext.BaseDirectory, "Rightpad.Face.Manager.Tests.exe");
        using var manager = new OwnedChild(app, evidence, folder, evidence, flag);
        await Until(() => File.Exists(marker) || manager.Exited);
        Check(!manager.Exited, "nested manager failed");
        int pid = int.Parse(File.ReadAllText(marker));
        using var worker = Process.GetProcessById(pid);
        Check(manager.Contains(worker.SafeHandle) && !worker.HasExited, "foreign worker");
        var watch = Stopwatch.StartNew();
        Check(TerminateProcess(manager.Handle, 73), "could not stop test manager");
        await Until(() => manager.Exited && worker.HasExited);
        Check(manager.ExitCode == 73, "manager injection");
        Console.WriteLine($"  manager={manager.Pid} worker={pid} exit verified in {watch.ElapsedMilliseconds} ms");
    }

    private static async Task Reopen()
    {
        var owner = new WorkerManager();
        WorkerRun? previous = null;
        for (int i = 0; i < 8; i++)
        {
            await using var r = Start(Fixture.Normal, owner);
            await Until(() => r.State.Observing);
            previous?.Stop();
            Check(r.State.Active && r.PipeName != previous?.PipeName, "stale owner affected new run");
            Check(r.ResetCapture(1), "reset rejected");
            await Until(() => r.State is { Acknowledged: 2, Observing: true });
            r.Stop();
            var end = await Finish(r);
            Check(end is { Forced: false, Acknowledged: true, Fault: None, Code: 0 }, "bad restart");
            // FILE_FLAG_FIRST_PIPE_INSTANCE cannot succeed if the old server survived.
            using var probe = LocalWorker.Server(r.PipeName);
            previous = r;
        }
    }

    private static async Task<int> Main(string[] args)
    {
        folder = args[0];
        evidence = args[1];
        if (args.Length == 3 && args[2] == "--vectors") return await VectorTests();
        if (args.Length == 3 && args[2] == "--synthetic-model") return await ModelTests();
        if (args.Length == 3 && args[2] is "--nested" or "--startup")
        {
            var longLimits = new ExampleLimits(Ms(10000), Ms(5000), Ms(15000), Ms(15000), Ms(15000));
            bool early = args[2] == "--startup";
            await using var run = new WorkerManager().StartFixture(folder,
                early ? Fixture.NoConnect : Fixture.Hang, longLimits, Grace);
            if (!early) await Until(() => run.State.Ready);
            var tmp = Path.Combine(evidence, "pid.tmp");
            File.WriteAllText(tmp, run.Pid.ToString());
            File.Move(tmp, Path.Combine(evidence, args[2] + ".txt"));
            await run.Completion;
            return 2;
        }

        await Test("normal", () => Normal(Fixture.Normal));
        if (passed == 0) return 1;
        await Test("fragmented messages", () => Normal(Fixture.Split));
        await Test("wrong pipe client", WrongClient);
        await Test("stop during connection", EarlyStop);
        await Test("old generation drains across reset", () => Reset(Fixture.Delayed));
        await Test("reject stale ack", () => Reset(Fixture.BadAck));
        await Test("missing ack cannot keep alive", () => Reset(Fixture.NoAck));
        await Test("frame before reset acknowledgement", () => Reset(Fixture.OldStamp));
        await Test("stop while resetting", StopDuringReset);
        foreach (var mode in new[] { Fixture.Version, Fixture.Nonce, Fixture.Pid, Fixture.Frequency, Fixture.Origin,
            Fixture.Capability, Fixture.Future, Fixture.Replay, Fixture.WrongFrame, Fixture.WrongStamp,
            Fixture.BeforeDispatch, Fixture.UnknownKind, Fixture.ResultReplay })
            await Test(mode.ToString(), () => ExpectFault(mode, IncompatibleProtocol));
        foreach (var mode in new[] { Fixture.Partial, Fixture.NoConnect, Fixture.NotReady })
            await Test(mode.ToString(), () => ExpectFault(mode, StartupTimeout));
        await Test("heartbeat only missing", () => ExpectFault(Fixture.NoHeartbeat, HeartbeatTimeout));
        await Test("capture only missing", () => ExpectFault(Fixture.NoCapture, CaptureTimeout));
        await Test("inference only missing", () => ExpectFault(Fixture.NoInference, InferenceTimeout));
        await Test("worker hung", () => ExpectFault(Fixture.Hang, HeartbeatTimeout));
        await Test("pipe disconnected, child alive", () => ExpectFault(Fixture.Disconnect, ChannelLost));
        await Test("abrupt exit", UnexpectedExit);
        await Test("seven second close, no overlap, restart", SlowClose);
        await Test("exit acknowledgement is not process exit", ExitAfterBye);
        await Test("unrelated job survives fault", IndependentJobs);
        await Test("worker detects loss of pipe", () => SilentManager(true));
        await Test("worker detects unresponsive manager", () => SilentManager(false));
        await Test("abrupt manager death", () => Orphan(false));
        await Test("manager death before connect", () => Orphan(true));
        await Test("eight restarts with live resets and endpoint release", Reopen);
        await Test("clean restart after faults", () => Normal(Fixture.Normal));
        Console.WriteLine($"{passed}/{total} passed");
        return passed == total ? 0 : 1;
    }
}
