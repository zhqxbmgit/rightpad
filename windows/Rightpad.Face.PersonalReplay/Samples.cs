using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Ticks are relative to the session, never wall time. At > 0 because the original
// lamps use 0 as a sentinel. Null means unmeasured, including on just one side.
internal sealed record EyeData(double? Score, double? WidthPx, double? BandPct, TailMotion.Profile? Regions);
internal sealed record Sample(long Seq, long At, long Measured, long Received, EyeData Left, EyeData Right);
internal sealed record Recording(int Id, Sample[] Frames);
internal sealed record Mark(int Session, string Name, Side Intent, long First, long Last);
internal sealed record Index(int Version, string Source, string Purpose, long Frequency, string Units,
    string Layout, string Methods, int Sessions, int Frames, int Marks, string DataHash, string LabelHash);

internal static class Samples
{
    internal const string Methods = "TailTrio/A4+LeftL3_RightA4+TailV5/P1-1";
    internal const string Units = "qpc-ticks;score100;native-width-px;band,edges-pct-width";
    internal const string Layout = "synthetic-3840x2160;subject-LR;unmirrored;-22deg;inner-center-outer;mask124";
    private static readonly JsonSerializerOptions Options = new()
    {
        RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false,
        MaxDepth = 16, Converters = { new JsonStringEnumConverter<Side>(allowIntegerValues:false) }
    };
    internal static byte[] Encode<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Options);
    internal static T Decode<T>(byte[] bytes) where T : class =>
        JsonSerializer.Deserialize<T>(bytes, Options) ?? throw new InvalidDataException("Empty object");
    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static void Need(bool pass, string message)
    {
        if (!pass) throw new InvalidDataException(message);
    }

    private static void CheckEye(EyeData eye)
    {
        Need(eye.Score is null or >= 0 and <= 100, "Score range");
        Need(eye.WidthPx is null or >= 8 and <= 3840, "Eye width");
        Need(eye.BandPct is null or > 0 and <= 40, "Band range");
        if (eye.BandPct != null || eye.Regions != null)
            Need(eye.WidthPx is >= 80 and <= 384, "Local measure without usable width");
        if (eye.Regions is not {} p) return;
        Need(p.Mask is 3 or 5 or 6 or 7, "Region mask");
        void Check(int bit, TailMotion.Edges edges)
        {
            Need((p.Mask & bit) == 0 ? edges == default :
                edges.Top >= -27 && edges.Bottom <= 27 && edges.Top < edges.Bottom,
                "Region mask or edge order");
        }
        Check(1, p.Inner);
        Check(2, p.Center);
        Check(4, p.Outer);
    }

    internal static void ValidateFrame(Sample f, Sample? prior)
    {
        if (f == null || f.Left == null || f.Right == null) throw new InvalidDataException("Missing frame");
        long at=prior?.At??0;
        Need(f.Seq > (prior?.Seq??0) && f.Seq <= 1_000_000, "Sequence order");
        Need(f.At > at && f.At <= 90 * Stopwatch.Frequency &&
            Clock.Us(f.At) > Clock.Us(at), "Capture order");
        Need(f.Measured >= f.At && f.Measured >= (prior?.Received??0) && f.Received >= f.Measured &&
            f.Received <= f.At + Stopwatch.Frequency, "Delivery order");
        CheckEye(f.Left);
        CheckEye(f.Right);
    }

    internal static void Validate(Recording[] recordings)
    {
        Need(recordings.Length is > 0 and <= 16 && recordings.All(r => r != null) &&
            recordings.Select(r => r.Id).Distinct().Count() == recordings.Length, "Session identity");
        foreach (var r in recordings)
        {
            Need(r.Id > 0 && r.Frames.Length is > 0 and <= 4096, "Session size");
            Sample? prior=null;
            foreach (var f in r.Frames)
            {
                ValidateFrame(f,prior);
                prior=f;
            }
        }
    }

    internal static void Create(string dir, Recording[] recordings, Mark[] labels)
    {
        Validate(recordings);
        byte[] frames = Encode(recordings), marks = Encode(labels);
        var index = new Index(1, "constructed", "offline-comparison-only", Stopwatch.Frequency, Units,
            Layout, Methods, recordings.Length, recordings.Sum(r => r.Frames.Length), labels.Length,
            Hash(frames), Hash(marks));
        void Save(string name, byte[] data)
        {
            using var file = new FileStream(Path.Combine(dir, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            file.Write(data);
        }
        Save("frames.json", frames);
        Save("labels.json", marks);
        Save("index.json", Encode(index));
    }

    internal static byte[] Read(string dir, string name, int limit)
    {
        using var file = File.OpenRead(Path.Combine(dir, name));
        Need(file.Length > 0 && file.Length <= limit, "File size");
        var data = new byte[(int)file.Length];
        file.ReadExactly(data);
        return data;
    }

    internal static (Index Meta, Recording[] Runs) Load(string dir) =>
        Parse(Read(dir,"index.json",4096), Read(dir,"frames.json",8_000_000));

    internal static (Index Meta, Recording[] Runs) Parse(byte[] header, byte[] data)
    {
        var i = Decode<Index>(header);
        Need(i.Version == 1 && i.Source == "constructed" && i.Purpose == "offline-comparison-only", "Version or source");
        Need(i.Units == Units && i.Frequency == Stopwatch.Frequency && i.Layout == Layout && i.Methods == Methods,
            "Units, clock or method mismatch");
        Need(Hash(data) == i.DataHash, "Damaged frame file");
        var runs = Decode<Recording[]>(data);
        Validate(runs);
        Need(i.Sessions == runs.Length && i.Frames == runs.Sum(r => r.Frames.Length), "Incomplete session");
        return (i, runs);
    }

    // Only used after the event stream is frozen.
    internal static Mark[] Labels(Index i, Recording[] runs, byte[] bytes)
    {
        Need(Hash(bytes) == i.LabelHash, "Damaged labels");
        var labels = Decode<Mark[]>(bytes);
        Need(labels.Length == i.Marks && labels.Length is > 0 and <= 512 &&
            labels.All(m => m != null) && labels.Select(m => m.Name).Distinct().Count() == labels.Length, "Label index");
        foreach (var m in labels)
        {
            var r = runs.SingleOrDefault(r => r.Id == m.Session);
            Need(m.Name.Length is > 0 and <= 48 && char.IsAsciiLetter(m.Name[0]) &&
                m.Name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') && m.Last >= m.First &&
                r != null && r.Frames.Any(f => f.Seq == m.First) && r.Frames.Any(f => f.Seq == m.Last),
                "Invalid label range");
        }
        foreach (var g in labels.GroupBy(m => m.Session))
        {
            long prior = 0;
            foreach (var m in g.OrderBy(m => m.First))
            {
                Need(m.First > prior, "Overlapping labels");
                prior = m.Last;
            }
        }
        return labels;
    }
}

internal static class Clock
{
    internal static long Us(long ticks) => Stopwatch.GetElapsedTime(0, ticks).Ticks / 10;
    internal static long T(long ms) => (long)((Int128)ms * Stopwatch.Frequency / 1000);
    internal static double Ms(long ticks) => Stopwatch.GetElapsedTime(0, ticks).TotalMilliseconds;
}
