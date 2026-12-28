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

    internal static CpuModel Model(string? profile = null)
    {
        var bytes = File.ReadAllBytes(Path.Combine(Here,"synthetic.onnx"));
        var manifest = CpuModel.ReadManifest(Here);
        Require(manifest.Sha256 == "2B203C530557AE716DB08C1E4782A8A626904E61229BE9B29580CF22B543B427",
            "Only approved drawings");
        try { return new(bytes,manifest,profile); }
        finally { Array.Clear(bytes); }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not ["--checks" or "--off" or "--locate" or "--on" or "--soak" or "--report" or "--memory" or "--auto" or "--pixels" or "--restart"] ||
            !Regex.IsMatch(TaskRoot,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-load-r[1-9][0-9]*\z") ||
            Here != Path.Combine(TaskRoot,"candidate","check") ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1" ||
            !Environment.Is64BitProcess) return 64;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        try
        {
            foreach (string path in new[] { TaskRoot,Path.GetDirectoryName(Here)!,Here,Output,Scratch })
                Require(!File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint),"Redirected task");
            Verify("locator.py","C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB");
            Verify("model.json","727C46FDD9D578CBA58C9935F1D172A01F6EBB1993D4A89C936874E2C3743AA0");
            Verify("onnxruntime.dll","348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042");
            if (args[0] == "--checks") { Checks.All(); return 0; }
            if (args[0] == "--report") { Report(); return 0; }
            var mode = args[0] switch { "--off" => Mode.Off, "--locate" => Mode.Locate, _ => Mode.On };
            int seconds = args[0] == "--soak" ? 300 : 20;
            var drawings = new List<byte[]>();
            var name = args[0][2..];
            try
            {
                if (mode != Mode.Off)
                {
                    var folder = Directory.CreateDirectory(Path.Combine(Scratch,name));
                    for (int i=0; i<4; i++) drawings.Add(DrawnFace.Create(folder.FullName,i));
                }
                if (name=="restart")
                {
                    Task.Run(()=>MemoryCheck.Restart(drawings.ToArray())).GetAwaiter().GetResult();
                    return 0;
                }
                if (name=="pixels")
                {
                    Task.Run(()=>PixelTrial.Run(drawings.ToArray())).GetAwaiter().GetResult();
                    return 0;
                }
                if (name=="memory")
                {
                    Task.Run(()=>MemoryCheck.Run(drawings.ToArray())).GetAwaiter().GetResult();
                    return 0;
                }
                if (name=="auto")
                {
                    Task.Run(()=>AutomaticTrial.Run(drawings.ToArray())).GetAwaiter().GetResult();
                    return 0;
                }
                var run = new Bench(mode,seconds,drawings.ToArray());
                BenchResult result = Task.Run(run.Run).GetAwaiter().GetResult();
                Save(name+".json",result);
                Console.WriteLine($"PASS {name} seconds={seconds} cores={result.Resources.AverageLogicalCores:F3} "+
                    $"fresh={result.Flow?.Fresh} hz={result.Flow?.EffectiveHz:F2} p95ms={result.Flow?.Age?.P95Ms:F2}");
            }
            finally { foreach (byte[] image in drawings) Array.Clear(image); }
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void Report()
    {
        static BenchResult Load(string name, Mode mode, int length)
        {
            var data = JsonSerializer.Deserialize<BenchResult>(
                File.ReadAllBytes(Path.Combine(Output,name+".json")),Json)!;
            Require(data.Released && data.Mode == mode && data.Seconds == length &&
                data.WarmSeconds == 4 && (mode == Mode.Off) == (data.Flow == null) &&
                (mode == Mode.On) == (data.Classifier == "synthetic-v1 CPU"),"Unmatched runs");
            return data;
        }
        var off=Load("off",Mode.Off,20);
        var locate=Load("locate",Mode.Locate,20);
        var on=Load("on",Mode.On,20);
        var soak=Load("soak",Mode.On,300);
        var run = soak.Flow!;
        var costs = new Dictionary<string,double> {
            ["缩图和旋转"]=run.ResizeRotate!.MeanMs, ["定位和进程通信"]=run.LocatorIpc!.MeanMs,
            ["双眼裁切"]=run.Crop!.MeanMs, ["构造模型判定"]=run.Classifier!.MeanMs
        };
        var most = costs.MaxBy(x=>x.Value);
        var result = new
        {
            Scope = "仅程序绘图，三段独立进程和一次持续运行",
            OnMinusOffCores = on.Resources.AverageLogicalCores-off.Resources.AverageLogicalCores,
            LocateMinusOffCores = locate.Resources.AverageLogicalCores-off.Resources.AverageLogicalCores,
            OnMinusLocateCores = on.Resources.AverageLogicalCores-locate.Resources.AverageLogicalCores,
            MeanMs = costs, LargestMeasuredStage = most.Key,
            Sustained = soak, NotMeasured = new[] { "本人模型","取景","显存","游戏帧时间","鼠标和视角手感" }
        };
        Save("summary.json",result);
        using var file = new StreamWriter(new FileStream(Path.Combine(Output,"summary.txt"),FileMode.CreateNew));
        file.WriteLine("第六阶段 · 无输出构造验证    |    游戏和真人未测");
        file.WriteLine($"20 秒分段平均逻辑核当量    关闭 {off.Resources.AverageLogicalCores:F2}    "+
            $"定位含裁切 {locate.Resources.AverageLogicalCores:F2}    完整 {on.Resources.AverageLogicalCores:F2}");
        file.WriteLine($"5 分钟绘图    有效 {run.EffectiveHz:F2} 次/秒    完成帧龄 P95 {run.Age!.P95Ms:F1} ms    "+
            $"最久无新判定 {run.MaxGapMs:F1} ms    过期 {run.Stale} 帧");
        file.WriteLine($"分段内平均耗时最长的是{most.Key}，为 {most.Value:F2} ms。");
        file.WriteLine($"合计私有内存变化 {soak.Resources.PrivateDeltaMiB:+0.0;-0.0;0} MiB，"+
            $"后半段变化 {soak.Resources.SecondHalfDeltaMiB:+0.0;-0.0;0} MiB。");
        file.WriteLine("包含绘图、传输和统计成本。显存未测。不能推断游戏影响、手感、识别准确率或长期无泄漏。");
        Console.WriteLine("PASS matched windows and separate sustained report");
    }
}
