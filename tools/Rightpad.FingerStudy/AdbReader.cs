using System.Diagnostics;
using System.Globalization;

namespace Rightpad.FingerStudy;

// The only bridge to the phone. All arguments are fixed, numeric transport ids,
// or the validated event path. No adb connect, input, package or server commands.
internal sealed class AdbReader : IReader
{
    private readonly string adb;
    private string transport = "";
    private readonly Stopwatch clock = Stopwatch.StartNew();
    public double Now => clock.Elapsed.TotalMilliseconds;

    // The offline tests substitute their own console executable, never a device.
    internal AdbReader(string testExecutable) => adb = testExecutable;

    public AdbReader()
    {
        var sdk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Android", "Sdk");
        adb = new[] { sdk, Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                     Environment.GetEnvironmentVariable("ANDROID_HOME") }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => Path.Combine(p!, "platform-tools", "adb.exe"))
            .FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("找不到本机 Android SDK 的 adb.exe。");
    }

    private Process Open(params string[] args)
    {
        var start = new ProcessStartInfo(adb)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };
        if (transport.Length != 0)
        {
            start.ArgumentList.Add("-t");
            start.ArgumentList.Add(transport);
        }
        foreach (var arg in args) start.ArgumentList.Add(arg);
        return Process.Start(start) ?? throw new IOException("启动 ADB 读取失败。");
    }

    private static void StopReader(Process process)
    {
        try { if (!process.HasExited) process.Kill(); }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private async Task<string> Query(CancellationToken token, params string[] args)
    {
        token.ThrowIfCancellationRequested();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromSeconds(7));
        using var process = Open(args);
        using var reg = limit.Token.Register(() => StopReader(process));
        try
        {
            var err = process.StandardError.ReadToEndAsync(limit.Token);
            var read = process.StandardOutput.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            await err.ConfigureAwait(false);
            string text = await read.ConfigureAwait(false);
            limit.Token.ThrowIfCancellationRequested();
            if (process.ExitCode != 0) throw new IOException("ADB 读取失败，请确认小米的连接。");
            return text;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new IOException("等待小米响应超时。");
        }
    }

    public async Task CheckForeground(CancellationToken token)
    {
        string top = await Query(token, "shell", "dumpsys", "activity", "activities").ConfigureAwait(false);
        if (!DeviceInfo.IsForeground(top))
            throw new InvalidDataException("小米上的 rightpad 未处于前台，测量已暂停。");
    }

    public async Task<TouchDevice> Prepare(CancellationToken token)
    {
        int id = DeviceInfo.SelectTransport(await Query(token, "devices", "-l").ConfigureAwait(false));
        transport = id.ToString(CultureInfo.InvariantCulture);
        string model = (await Query(token, "shell", "getprop", "ro.product.device").ConfigureAwait(false)).Trim();
        if (model != "houji") throw new InvalidDataException("目标设备与小米 14 不符。");
        await CheckForeground(token).ConfigureAwait(false);
        string size = await Query(token, "shell", "wm", "size").ConfigureAwait(false);
        string caps = await Query(token, "shell", "getevent", "-lp").ConfigureAwait(false);
        return DeviceInfo.FindSurface(size, caps);
    }

    public async Task Stream(TouchDevice surface, Action<Touch> send, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (transport.Length == 0 || !System.Text.RegularExpressions.Regex.IsMatch(surface.Path, @"\A/dev/input/event[0-9]+\z"))
            throw new InvalidDataException("尚未验证触摸屏。");
        using var process = Open("shell", "-tt", "getevent", "-lt", surface.Path);
        try
        {
            using var reg = token.Register(() => StopReader(process));
            var errors = process.StandardError.ReadToEndAsync(token);
            var events = new DeviceEvents();
            while (await process.StandardOutput.ReadLineAsync(token).ConfigureAwait(false) is string line)
            {
                token.ThrowIfCancellationRequested();
                if (events.Read(line, Now) is { } sample) send(sample);
            }
            await errors.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            throw new IOException("小米的触点流已断开。已完成的记录会保留。");
        }
        finally { StopReader(process); }
    }
}
