using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Rightpad.Receiver;

internal sealed class DailyReceiverRecovery : IDisposable
{
    internal const string WatcherName = "Rightpad.Recovery.exe";
    internal const string ReceiverName = "Rightpad.Receiver.exe";
    internal const string RestartEnvironment = "RIGHTPAD_RECEIVER_RECOVERED";
    internal const long StableMilliseconds = 60_000;
    private readonly Process watcher;
    private bool stopped;

    private DailyReceiverRecovery(Process watcher) => this.watcher = watcher;
    internal int WatcherId => watcher.Id;

    internal static bool TakeRestartFlag()
    {
        bool recovered = Environment.GetEnvironmentVariable(RestartEnvironment) == "1";
        if (recovered) Environment.SetEnvironmentVariable(RestartEnvironment, null);
        return recovered;
    }

    internal static DailyReceiverRecovery? TryStart(bool recovered, out string? error)
    {
        error = null;
        try
        {
            using var owner = Process.GetCurrentProcess();
            var start = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, WatcherName))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
                StandardInputEncoding = new UTF8Encoding(false), WorkingDirectory = AppContext.BaseDirectory
            };
            start.ArgumentList.Add(owner.Id.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(owner.StartTime.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(Environment.TickCount64.ToString(CultureInfo.InvariantCulture));
            start.ArgumentList.Add(recovered ? "recovered" : "initial");
            return new(Process.Start(start)!);
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            error = ex.Message;
            return null;
        }
    }

    internal void PlannedExit()
    {
        if (stopped) return;
        stopped = true;
        try
        {
            // A byte survives an early intentional exit, even before the watcher starts reading.
            watcher.StandardInput.BaseStream.WriteByte(1);
            watcher.StandardInput.BaseStream.Flush();
        }
        catch (IOException) { } // The watcher may have already ended with the Windows session.
    }

    public void Dispose()
    {
        try { watcher.StandardInput.Close(); }
        catch (IOException) { }
        finally { watcher.Dispose(); }
    }

    // This per-instance event also lets a verified maintenance tool disarm a planned replacement.
    internal static string PlannedExitEvent(int pid, long creation) =>
        FormattableString.Invariant($@"Local\rightpad.Receiver.PlannedExit.{pid}.{creation}");

    internal static bool CanRestart(bool recovered, long uptimeMs, bool shuttingDown) =>
        !shuttingDown && (!recovered || uptimeMs >= StableMilliseconds);

    internal static int RunWatcher(string[] args)
    {
        if (args.Length != 4 || !int.TryParse(args[0], out int pid) || pid <= 0 ||
            !long.TryParse(args[1], out long creation) || creation <= 0 ||
            !long.TryParse(args[2], out long startTick) || startTick < 0 || startTick > Environment.TickCount64 ||
            args[3] is not ("initial" or "recovered") || !Console.IsInputRedirected) return 1;
        try
        {
            string executable = Path.Combine(AppContext.BaseDirectory, ReceiverName);
            using var planned = new EventWaitHandle(false, EventResetMode.ManualReset, PlannedExitEvent(pid, creation));
            using var owner = OpenOwner(pid, creation, executable);
            using var input = Console.OpenStandardInput();
            // The receiver alone owns the writer. An abrupt exit closes it even during GUI startup.
            if (input.ReadByte() != -1 || planned.WaitOne(0)) return 0;
            owner?.WaitForExit(); // A managed exception may unwind before Windows releases the process.
            if (planned.WaitOne(0) || !CanRestart(args[3] == "recovered",
                    Environment.TickCount64 - startTick, GetSystemMetrics(SmShuttingDown) != 0)) return 0;
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
            start.Environment[RestartEnvironment] = "1";
            using var replacement = Process.Start(start);
            return replacement is null ? 1 : 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception or UnauthorizedAccessException)
        {
            return 1;
        }
    }

    private static Process? OpenOwner(int pid, long creation, string executable)
    {
        Process? owner = null;
        try
        {
            owner = Process.GetProcessById(pid);
            _ = owner.SafeHandle;
            if (!owner.HasExited && owner.StartTime.ToFileTimeUtc() == creation)
            {
                if (!string.Equals(owner.MainModule?.FileName, executable, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unexpected receiver executable.");
                return owner;
            }
        }
        catch (ArgumentException) { } // Already gone when the helper initialized.
        catch (InvalidOperationException) when (owner?.HasExited == true) { }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 87) { } // PID disappeared while opening its handle.
        catch { owner?.Dispose(); throw; }
        owner?.Dispose();
        return null;
    }

    private const int SmShuttingDown = 0x2000;
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
