#if !DESK_LIVE
#error No device discovery in fixture builds.
#endif
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Rightpad.Face.EyeActions;

// Same instance and name checks as the SingleTrial launcher. TinyVideo checks
// the association again against the actual WinRT source before using it.
internal static class TailDevice
{
    internal static bool Missing { get; private set; }
    internal static void Bind()
    {
        const string key = "RIGHTPAD_TAIL_INSTANCE";
        Missing = true;
        Environment.SetEnvironmentVariable(key, null);
        using var process = Process.Start(new ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "pnputil.exe"), "/enum-devices /connected /class Camera")
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true, RedirectStandardError = true
        }) ?? throw new IOException();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(5000))
        {
            if (!process.HasExited) process.Kill();
            process.WaitForExit();
            throw new TimeoutException();
        }
        var lines = stdout.GetAwaiter().GetResult().Split('\n');
        if (process.ExitCode != 0 || stderr.GetAwaiter().GetResult().Length != 0 ||
            lines.Count(x => x.TrimEnd().EndsWith("OBSBOT Tail 2S Camera", StringComparison.OrdinalIgnoreCase)) != 1)
            throw new IOException();
        var instance = lines.Select(x => Regex.Match(x, @"USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).Single(x => x.Success);
        Environment.SetEnvironmentVariable(key, instance.Groups[1].Value);
        Missing = false;
    }
}
