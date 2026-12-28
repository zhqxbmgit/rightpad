using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace Rightpad.Face.Binocular;

// A quiet lead-in, cue, reaction time, one move, return, and a quiet tail.
// The demo and the synthetic training corpus use the same segment path.
internal sealed class Example : IDisposable
{
    internal const int Length = 22, CueFrame = 4;
    internal const long StepUs = 50_000;
    internal readonly float[] Open, Moving, Target;

    internal Example(Patterns fixture, Scene scene, Lids lids)
    {
        Open = fixture.Pair(scene, Lids.Open);
        Moving = fixture.Pair(scene, lids.Approach(.3));
        Target = fixture.Pair(scene, lids);
    }

    internal float[] At(int index) => index switch
    {
        9 or 16 => Moving,
        >= 10 and <= 15 => Target,
        _ => Open
    };

    internal static Ticket Key(int index, long run = 1) => new(run, index + 1, (index + 1) * StepUs, index, index % 3);

    internal static void Push(Segment segment, int index, ReadOnlySpan<float> image, long run = 1)
    {
        Ticket key = Key(index, run);
        if (index == CueFrame) segment.Cue(key.ArrivalUs);
        segment.Add(key, key.ArrivalUs + 1000, image);
    }

    public void Dispose()
    {
        Array.Clear(Open);
        Array.Clear(Moving);
        Array.Clear(Target);
    }
}

internal static class Examples
{
    private sealed record Row(int Event, int Session, int Scene, string Split, int Label, int Relaxed, Change? Numeric);

    internal static void Generate(string folder)
    {
        var rows = new List<Row>();
        string file = Path.Combine(folder, "patterns.f32");
        using var fixture = new Patterns();
        using (var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
        {
            for (int session = 0; session < 16; session++)
            {
                string split = session < 12 ? "train" : "check"; // Assign before making any crops.
                for (int view = 0; view < 5; view++)
                {
                    int id = session * 5 + view;
                    var scene = Scene.Make(2311 + 37 * id);
                    var random = new Random(id * 967 + 141);
                    double closed = random.NextDouble() * .075;
                    double following = .53 + random.NextDouble() * .47;
                    var trials = new (Intent Label, bool Relaxed, Lids Lids)[]
                    {
                        (Intent.None, true, Lids.Open),
                        (Intent.Left, false, new(closed, following)),
                        (Intent.Right, false, new(following, closed)),
                        (Intent.None, false, new(closed, closed))
                    };
                    foreach (var (label, relaxed, lids) in trials)
                    {
                        using var example = new Example(fixture, scene, lids);
                        using var segment = new Segment(label, 1);
                        for (int i = 0; i < Example.Length; i++) Example.Push(segment, i, example.At(i));
                        Mark mark = segment.Confirm(true);
                        if (mark.Result != Disposition.Included ||
                            !segment.Selected.SequenceEqual(example.Target))
                            throw new InvalidDataException($"Fixture pairing {id} {label} {mark}");
                        // Deliberately remove a few numeric measurements. Images remain eligible.
                        int number = rows.Count;
                        rows.Add(new(number, session, id, split, (int)label, relaxed ? 1 : 0,
                            number % 29 == 3 ? null : segment.Comparison));
                        stream.Write(MemoryMarshal.AsBytes(segment.Selected));
                    }
                }
            }

            // Unlabelled ambiguous examples. Only for comparing rejection after freezing.
            for (int i = 1; i < 40; i++)
            {
                float[] image = fixture.Pair(Scene.Make(954), new(.79, i / 40d));
                stream.Write(MemoryMarshal.AsBytes<float>(image));
                Array.Clear(image);
            }
        }
        fixture.Dispose();
        if (!fixture.Cleared) throw new InvalidOperationException("Sensor not released");
        var data = new
        {
            Format = Contract.Format, Preprocess = EyeCrop.Version, Contract.Classes, Contract.Policy,
            Rows = rows, Probes = 39, Sha256 = Files.Hash(file)
        };
        Files.WriteJson(Path.Combine(folder, "patterns.json"), data);
        Console.WriteLine($"PASS synthetic 4K -> 2x64x128. {rows.Count} events, 39 separate probes, sensor cleared.");
    }
}

internal static class Files
{
    internal static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    internal static void WriteJson<T>(string path, T data)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(stream, data, new JsonSerializerOptions { WriteIndented = true });
    }
}
