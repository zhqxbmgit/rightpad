using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rightpad.FingerStudy;

internal sealed class Records(string root, bool synthetic = false, bool directions = false)
{
    private readonly string source = synthetic ? "synthetic-v1" : "Xiaomi14-getevent-v1";
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };
    private sealed record Record(string Source, DateTimeOffset SavedAt, Trial Trial);
    public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Rightpad", "FingerStudy");
    public Records Directions() => new(root + "-Directions", synthetic, true);
    public bool IsDirectional => directions;

    public static void SaveNumbered<T>(string folder, int number, T record)
    {
        Directory.CreateDirectory(folder);
        var final = Path.Combine(folder, $"{number:00}.json");
        var temp = final + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(record, Json));
            File.Move(temp, final);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public string NewSession() => Path.Combine(root, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",
        CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8]);

    // Each attempt is immutable. Publish the complete folder in one rename.
    public string Save(string session, Trial trial)
    {
        var analysis = new Analysis(trial);
        if (Plan.IsDirection(trial.Lesson) != directions ||
            !string.Equals(Path.GetDirectoryName(Path.GetFullPath(session)), Path.GetFullPath(root),
                           StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("测量阶段与记录目录不匹配。");
        var now = DateTimeOffset.Now;
        var id = $"{now:yyyyMMdd-HHmmss-fffffff}-{Plan.Number(trial.Lesson)}-{Plan.For(trial.Lesson).Name}-{Guid.NewGuid().ToString("N")[..6]}";
        string dest = Path.Combine(session, id);
        string staging = dest + ".partial";
        Directory.CreateDirectory(staging);
        File.WriteAllText(Path.Combine(staging, "trial.json"), JsonSerializer.Serialize(new Record(source, now, trial), Json));
        using (var w = new StreamWriter(Path.Combine(staging, "samples.csv"), false, new UTF8Encoding(true)))
        {
            w.WriteLine("source,lesson,action,kernel_us,relative_ms,received_ms,arrival_delta_ms,raw_x,raw_y,right_px,up_px,cue,in_hold_window");
            foreach (var p in trial.Samples)
            {
                double t = trial.Time(p);
                var xy = Analysis.Relative(trial, p);
                bool held = p.Action != ActionKind.Up && t >= analysis.StartMs && t <= analysis.EndMs;
                w.WriteLine(FormattableString.Invariant($"{source},{trial.Lesson},{p.Action},{p.TimeUs},{t:F3},{p.HostMs:F3},{trial.TransportDelta(p):F3},{p.X},{p.Y},{xy.X:F6},{xy.Y:F6},{trial.Cues.At(t)},{(held ? 1 : 0)}"));
            }
        }
        File.WriteAllText(Path.Combine(staging, "说明.txt"), Describe(analysis), new UTF8Encoding(true));
        Directory.Move(staging, dest);
        return dest;
    }

    private string Describe(Analysis a)
    {
        var t = a.Trial;
        var lines = new List<string>
        {
            $"第 {Plan.Number(t.Lesson)} 项   {Plan.For(t.Lesson).Name}",
            source == "synthetic-v1" ? "离线合成样本，未连接手机。" : "小米 14 触摸屏报告。",
            "以落指为原点，向右和向上为正。距离按竖屏尺寸估算，单位为手机像素。",
            $"屏幕 {t.Screen.Width} × {t.Screen.Height}    触点报告 {t.Samples.Length} 条（含落指和抬指）",
            $"保持提示 {t.Cues.HoldMs:0} ms    抬指提示 {t.Cues.LiftMs:0} ms    实际抬指 {t.Time(t.Samples[^1]):0} ms",
            $"保持统计区间 {a.StartMs:0} 至 {a.EndMs:0} ms    期间坐标更新 {a.HoldReports} 次",
            $"保持净变化    {a.HoldChange}    最大偏离 {a.MaxExcursion:0.00}    上下范围 {a.VerticalSpan:0.00}",
            $"最长报告间隔 {a.MaxGapMs:0.0} ms    相对落指的送达时间最大变化 {a.TimingVariationMs:0.0} ms",
            a.Caution
        };
        if (directions)
        {
            string Angle(double? degrees) => degrees.HasValue ? $"{degrees:0.0}°" : "—";
            lines.Add("以右为 0°，上为 90°，左为 180°，下为 270°。斜向以两轴中间方向作对照。");
            lines.Add($"提示保持时相对起点    {a.AtHold}    直线距离 {a.AtHold.Length:0.00}");
            lines.Add($"提示方向 {Plan.For(t.Lesson).TargetDegrees}°    实际方向 {Angle(a.AtHold.Degrees)}    夹角 {Angle(a.Separation)}");
            lines.Add("以下为首次达到各距离的实报点。没到达的距离不列出。");
            foreach (int radius in new[] { 2, 5, 10, 20, 40 })
                if (a.FirstAt(radius) is { } r)
                    lines.Add($"{radius} px    {r.Ms:0.0} ms    {r.Position}    距离 {r.Position.Length:0.00}    方向 {Angle(r.Position.Degrees)}");
        }
        else if (t.Lesson != Lesson.Still)
        {
            string Mark(Reading? r) => r == null ? "无独立读数" : $"{r.Position}    {r.Ms:0.0} ms";
            lines.Add($"首次达到水平位移的 50% 附近    {Mark(a.Halfway)}");
            lines.Add($"首次达到水平位移的 90%    {Mark(a.NearEnd)}");
            lines.Add($"提示保持时相对起点    {a.AtHold}");
            if (a.NearEnd is { } n) lines.Add($"达到 90% 后至保持提示前的变化    {a.AtHold - n.Position}");
        }
        if (a.Adjustment is { } adjustment) lines.Add($"向上提示 {t.Cues.AdjustMs:0} ms    此后净变化 {adjustment}");
        lines.Add("只记录观察值。提示时间按电脑收到落指后的经过时间估计。抬指提示之后的点保留在 CSV，未计入统计。");
        return string.Join(Environment.NewLine, lines);
    }

    public (string Directory, Trial[] Trials)? Latest()
    {
        if (!Directory.Exists(root)) return null;
        foreach (string session in Directory.EnumerateDirectories(root).OrderDescending(StringComparer.Ordinal))
        {
            var list = new List<Trial>();
            foreach (string dir in Directory.EnumerateDirectories(session).Order(StringComparer.Ordinal))
            {
                if (dir.EndsWith(".partial", StringComparison.OrdinalIgnoreCase)) continue;
                string path = Path.Combine(dir, "trial.json");
                if (!File.Exists(path)) continue;
                if (new FileInfo(path).Length > 8_000_000) throw new InvalidDataException("记录文件过大。");
                var record = JsonSerializer.Deserialize<Record>(File.ReadAllText(path), Json);
                if (record?.Trial == null || record.Source != source) throw new InvalidDataException("测量记录格式不符。");
                record.Trial.Validate();
                if (Plan.IsDirection(record.Trial.Lesson) != directions) throw new InvalidDataException("本轮包含其他阶段的项目。");
                list.Add(record.Trial);
            }
            if (list.Count > 0) return (session, list.ToArray());
        }
        return null;
    }
}
