using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal enum Use { Memory, Train, Lamps, Manage }

// One scope per foreground application. A future interactive launcher must
// verify its approved one-shot purpose. This assembly never issues grants.
internal sealed class Host : IDisposable
{
    private static Host? active;
    private static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string TaskPath = Directory.GetParent(Here)!.Parent!.FullName;
    internal static string Scratch => Path.Combine(TaskPath, "scratch");
    internal static Use Mode => Current.Purpose;
    internal static Host Current => active ?? throw new InvalidOperationException("No TCN session");
    internal Use Purpose { get; }
    private readonly Mutex exclusive;
    private bool disposed;
#if TCN_FIXTURE
    internal static bool Claimed => false;
    internal static string Store => Path.Combine(Scratch, "generated-tcn");
    internal static string Evidence => Path.Combine(TaskPath, "evidence");
    internal static bool ScopeValid => Here == Path.Combine(TaskPath, "candidate", "check") &&
        !Path.Exists(Path.Combine(Here, "TinyVideo.exe")) &&
        string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE"));
    private static string LockName => @"Global\Rightpad.GeneratedTcn." + Path.GetFileName(TaskPath);
#else
    internal static bool Claimed => active != null;
    internal static string Store => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rightpad.EyeTcn");
    private static bool ScopeValid => Here == Path.Combine(TaskPath, "candidate", "once") &&
        !Path.Exists(Path.Combine(Here, "drawings.bin"));
    private static string LockName => @"Global\Rightpad.EyeTcn.v1";
#endif
    internal static bool ValidPath()
    {
        if (!Environment.Is64BitProcess || Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1" ||
            !Regex.IsMatch(TaskPath, @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-tcnlibrary-r[1-9][0-9]*\z"))
            return false;
        foreach (string path in new[] { Here, Scratch, Path.Combine(TaskPath, "evidence") })
            for (var p = new DirectoryInfo(path); p != null; p = p.Parent)
                if (!p.Exists || p.Attributes.HasFlag(FileAttributes.ReparsePoint)) return false;
        return ScopeValid;
    }

    internal Host(Use purpose)
    {
        if (!ValidPath() || !Enum.IsDefined(purpose) || active != null)
            throw new InvalidOperationException("TCN scope");
#if !TCN_FIXTURE
        if (!Environment.UserInteractive || Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA ||
            Environment.GetEnvironmentVariable("RIGHTPAD_TCNLIBRARY_ONCE")!="TCN_"+purpose)
            throw new InvalidOperationException("Missing one-shot scope");
#endif
        Purpose = purpose;
        exclusive = new Mutex(false, LockName);
        try
        {
            try { if (!exclusive.WaitOne(0)) throw new IOException("TCN already open"); }
            catch (AbandonedMutexException) { }
        }
        catch { exclusive.Dispose(); throw; }
#if !TCN_FIXTURE
        try
        {
            using var claim = File.Open(Path.Combine(TaskPath,"evidence","claimed"),FileMode.CreateNew);
            Environment.SetEnvironmentVariable("RIGHTPAD_TCNLIBRARY_ONCE",null);
        }
        catch { exclusive.ReleaseMutex(); exclusive.Dispose(); throw; }
#endif
        active = this;
    }

    internal VersionWindow Manage(Func<long>? clock = null)
    {
        if (this != Current || Purpose != Use.Manage) throw new InvalidOperationException();
        return Versions(new Vault(),clock);
    }

    // Failure stops before creating a stream. No auto-selection or other model family.
    internal Window OpenCurrent(Trial.Stream stream)
    {
        if (this != Current || Purpose != Use.Lamps) throw new InvalidOperationException();
        Trial run;
        try { run = Trial.Load(); }
        catch { return Versions(null,null); }
        try { return new FitWindow(run,stream); }
        catch { run.Dispose(); throw; }
    }

    private static VersionWindow Versions(Vault? vault, Func<long>? clock)
    {
        var window = new VersionWindow(vault,clock) { Title = "rightpad · 双眼辅助 · TCN 版本管理" };
        window.Board.Children.Add(new TextBlock {
            Text = vault == null ? "TCN 未启用    ·    旧 B 独立保留" : "仅管理 TCN    ·    旧 B 独立保留",
            FontSize = 21, FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(143,207,255)),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0,36,44,0), IsHitTestVisible = false
        });
        return window;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        active = null;
        exclusive.ReleaseMutex();
        exclusive.Dispose();
    }
}
