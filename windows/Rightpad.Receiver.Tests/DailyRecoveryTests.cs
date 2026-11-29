using System.Diagnostics;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class DailyRecoveryTests
{
    private const string Fixture = "RIGHTPAD_TEST_RECOVERY_FIXTURE";
    internal static readonly (string Name, Func<Task> Run)[] Cases =
    [
        ("daily recovery relaunches a killed process once", () => RunCase("crash")),
        ("daily recovery respects immediate deliberate exit", () => RunCase("exit")),
        ("daily recovery respects a planned maintenance stop", () => RunCase("maintenance")),
        ("daily recovery respects session shutdown and the stability boundary", Boundaries)
    ];

    // A copy of the tests apphost stands in for the receiver in a private directory.
    // Its sibling watcher is the product apphost. Neither process opens a window or an input device.
    internal static bool IsFixture => Path.GetFileName(Environment.ProcessPath) == DailyReceiverRecovery.ReceiverName &&
        Guid.TryParseExact(Environment.GetEnvironmentVariable(Fixture), "N", out _);

    internal static int RunFixture()
    {
        bool recovered = DailyReceiverRecovery.TakeRestartFlag();
        using var watch = DailyReceiverRecovery.TryStart(recovered, out string? error);
        if (watch is null) throw new InvalidOperationException(error);
        string dir = AppContext.BaseDirectory;
        bool immediateExit = File.Exists(Path.Combine(dir, "exit"));
        if (immediateExit) watch.PlannedExit();
        string attempt = Path.Combine(dir, $"start-{Environment.ProcessId}");
        File.WriteAllText(attempt + ".tmp", watch.WatcherId.ToString());
        File.Move(attempt + ".tmp", attempt);
        if (!immediateExit)
        {
            using var finish = EventWaitHandle.OpenExisting(@"Local\rightpad.Tests." + Environment.GetEnvironmentVariable(Fixture));
            finish.WaitOne(TimeSpan.FromSeconds(25));
            watch.PlannedExit();
        }
        return 0;
    }

    private static Task Boundaries()
    {
        Check(DailyReceiverRecovery.CanRestart(false, 0, false), "first startup crash is recoverable");
        Check(!DailyReceiverRecovery.CanRestart(true, 59_999, false), "quick repeat stops");
        Check(DailyReceiverRecovery.CanRestart(true, 60_000, false), "stable replacement is protected again");
        Check(!DailyReceiverRecovery.CanRestart(false, 100_000, true), "shutdown wins over first restart");
        Check(!DailyReceiverRecovery.CanRestart(true, 100_000, true), "shutdown wins over rearmed restart");
        return Task.CompletedTask;
    }

    private static async Task RunCase(string mode)
    {
        string id = Guid.NewGuid().ToString("N");
        string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "rightpad-recovery-" + id)).FullName;
        using var finish = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\rightpad.Tests." + id);
        foreach (var name in new[] { "Rightpad.Receiver", "Rightpad.Receiver.Tests" })
            foreach (var ext in new[] { ".dll", ".deps.json", ".runtimeconfig.json" })
                File.Copy(Path.Combine(AppContext.BaseDirectory, name + ext), Path.Combine(dir, name + ext));
        string receiver = Path.Combine(dir, DailyReceiverRecovery.ReceiverName);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Rightpad.Receiver.Tests.exe"), receiver);
        File.Copy(Path.Combine(AppContext.BaseDirectory, DailyReceiverRecovery.ReceiverName),
            Path.Combine(dir, DailyReceiverRecovery.WatcherName));
        if (mode == "exit") File.WriteAllText(Path.Combine(dir, mode), "");
        var start = new ProcessStartInfo(receiver) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir };
        start.Environment[Fixture] = id;
        start.Environment.Remove(DailyReceiverRecovery.RestartEnvironment);
        using var owner = Process.Start(start)!;
        try
        {
            string marker = Path.Combine(dir, $"start-{owner.Id}");
            await Until(() => File.Exists(marker));
            using var watcher = GetIfAlive(int.Parse(File.ReadAllText(marker)));
            if (mode == "maintenance")
            {
                EventWaitHandle? planned = null;
                await Until(() => EventWaitHandle.TryOpenExisting(
                    DailyReceiverRecovery.PlannedExitEvent(owner.Id, owner.StartTime.ToFileTimeUtc()), out planned));
                using (planned) { planned!.Set(); owner.Kill(); }
            }
            if (mode == "crash") owner.Kill();
            await AwaitExit(owner);
            if (watcher is not null) await AwaitExit(watcher);
            if (mode == "crash")
            {
                await Until(() => Markers(dir).Length >= 2);
                string second = Markers(dir).Single(file => file != marker);
                using var replacement = Process.GetProcessById(int.Parse(Path.GetFileName(second)[6..]));
                using var nextWatcher = Process.GetProcessById(int.Parse(File.ReadAllText(second)));
                Check(replacement.MainModule?.FileName == receiver, "replacement uses the fixture path");
                replacement.Kill();
                await AwaitExit(replacement);
                await AwaitExit(nextWatcher);
            }
            // Allow a wrongly launched child enough time to enter the fixture after its parent exited.
            await Task.Delay(650);
            Equal(mode == "crash" ? 2 : 1, Markers(dir).Length, "number of receiver starts");
        }
        finally
        {
            finish.Set();
            await AwaitExit(owner);
            for (int i = 0; i < 40; i++)
            {
                try { Directory.Delete(dir, true); break; }
                catch (IOException) when (i < 39) { await Task.Delay(100); }
                catch (UnauthorizedAccessException) when (i < 39) { await Task.Delay(100); }
            }
        }
    }

    private static string[] Markers(string dir) => Directory.GetFiles(dir, "start-*").Where(f => !f.EndsWith(".tmp")).ToArray();
    private static Process? GetIfAlive(int pid)
    {
        try { return Process.GetProcessById(pid); }
        catch (ArgumentException) { return null; }
    }
    private static async Task Until(Func<bool> test)
    {
        var timer = Stopwatch.StartNew();
        while (!test())
        {
            if (timer.Elapsed.TotalSeconds >= 8) throw new TimeoutException("Recovery fixture did not reach the expected state.");
            await Task.Delay(30);
        }
    }
    private static Task AwaitExit(Process process) => process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));
}
