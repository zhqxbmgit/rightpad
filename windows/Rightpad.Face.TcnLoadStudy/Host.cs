using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

// No interactive entry point, caller-supplied file, device or target.
internal static class Host
{
    internal const string Runtime = @"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    private static readonly string Here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string TaskRoot = Directory.GetParent(Here)?.Parent?.FullName ?? "";
    internal static readonly string Output = Path.Combine(TaskRoot,"evidence");
    internal static readonly string Scratch = Path.Combine(TaskRoot,"scratch");
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };

    internal static void Save<T>(string file, T value)
    {
        using var stream = new FileStream(Path.Combine(Output,file),FileMode.CreateNew);
        JsonSerializer.Serialize(stream,value,Json);
    }

    private static void Verify(string leaf,string digest)
    {
        var file = new FileInfo(Path.Combine(Here,leaf));
        Require(!file.Attributes.HasFlag(FileAttributes.ReparsePoint),"Redirected dependency");
        using var source = file.OpenRead();
        Require(Convert.ToHexString(SHA256.HashData(source)) == digest,leaf);
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not ["--check" or "--pair" or "--short" or "--trend"] ||
            !Regex.IsMatch(TaskRoot,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z") ||
            Here != Path.Combine(TaskRoot,"candidate","Verify") ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1" ||
            !Console.IsOutputRedirected || !Environment.Is64BitProcess) return 64;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        try
        {
            foreach (string path in new[] { TaskRoot,Path.GetDirectoryName(Here)!,Here,Output,Scratch })
                Require(!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint),"Redirected task");
            Verify("locator.py","C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB");
            Verify("Rightpad.Face.Portable.dll","CAD024E9740E3883C25E07E816CB4EAF661713EEE66872D1397D9F4540188AF5");
            Verify("onnxruntime.dll","348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042");
            if (args[0]=="--check") Checks.All();
            else Run(args[0]);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    private static void Run(string stage)
    {
        // In-process resource control. No presentation timestamps are invented for this run.
        int seconds = stage switch { "--short"=>3, "--trend"=>180, _=>Study.MeasureSeconds };
        BenchResult? off = null;
        List<ProcessPoint>? trend = stage=="--trend" ? [] : null;
        if (trend==null)
        {
            off = Task.Run(new Bench(Mode.Off,seconds,[]).Run).GetAwaiter().GetResult();
            Save("off.json",off);
            Console.WriteLine($"PASS off {seconds}s cores={off.Resources.AverageLogicalCores:F3} no worker or inference");
        }
        var art = new List<byte[]>();
        try
        {
            var path = Directory.CreateDirectory(Path.Combine(Scratch,stage[2..])).FullName;
            for (int i=0;i<4;i++) art.Add(DrawnFace.Create(path,i));
            var on = Task.Run(new Bench(Mode.On,seconds,art.ToArray(),trend).Run).GetAwaiter().GetResult();
            if (trend!=null)
            {
                Require(trend.Count==7 && on.Resources.Samples==seconds+1 &&
                    trend.Select((p,i)=>Math.Abs(p.AtSeconds-30*i)<.2).All(x=>x),"Trend coverage");
                var start=trend[0];
                var minute=trend[2];
                var last=trend[^1];
                Save("trend.json",new {
                    Source="实钟插画诊断，主程序和 CPU 定位子进程。无游戏、摄像头或强制回收。",
                    Samples=trend, FirstMinuteHost=minute.HostHandles-start.HostHandles,
                    FirstMinuteLocator=minute.LocatorHandles-start.LocatorHandles,
                    LaterHost=last.HostHandles-minute.HostHandles,
                    LaterLocator=last.LocatorHandles-minute.LocatorHandles,
                    CheckHandles=on.Resources.HandlesEnd-on.Resources.HandlesStart>=100, On=on
                });
                Console.WriteLine($"PASS trend {seconds}s host={start.HostHandles}/{minute.HostHandles}/{last.HostHandles} "+
                    $"locator={start.LocatorHandles}/{minute.LocatorHandles}/{last.LocatorHandles}");
                return;
            }
            Save("on.json",on);
            var delta = Cost.Delta(off!.Resources,on.Resources);
            var flow = on.Flow!;
            Require(off.Resources.Samples == seconds+1 && on.Resources.Samples == seconds+1 &&
                off.Released && on.Released && delta.DedicatedPeakMiB == null,"Resource coverage");
            Save("cost.json",new {
                Source="本机实钟，插画源及 CPU 定位、构造 onset 时序流和内存动作。含造帧开销。",
                Scope="不含设备、个人模型、游戏及显卡采样。无真实游戏帧时间或操作评价。",
                WarmSeconds=Study.WarmSeconds, Seconds=seconds, OffToOn=delta,
                flow.EffectiveHz,flow.FreshAge,flow.MaxGapMs,flow.Stale,flow.Unusable,
                flow.EarlyHz,flow.LateHz,on.Actions
            });
            Console.WriteLine($"PASS on {seconds}s fresh={flow.Fresh} {flow.EffectiveHz:F2}Hz " +
                $"p95={flow.FreshAge!.P95Ms:F1}ms maxGap={flow.MaxGapMs:F1}ms cores={on.Resources.AverageLogicalCores:F3}");
        }
        finally { foreach (var pixels in art) Array.Clear(pixels); }
    }
}
