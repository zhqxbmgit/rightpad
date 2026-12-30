using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rightpad.Face.EyeActions;

// Only action preferences. No session state, recognition settings, model path or activity.
internal sealed class ActionSettings(string directory)
{
    private sealed record Document(int Version, Binding Left, Binding Right, int MouseSeconds);
    private static readonly JsonSerializerOptions Json = new()
    {
        MaxDepth = 6, IgnoreReadOnlyProperties = true, AllowDuplicateProperties = false,
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(null, false) }
    };
    private readonly string file = Path.Combine(directory, "actions.json");
    internal Plan? Saved { get; private set; }
    internal bool HasFile => loaded != null;
    private byte[]? loaded;

    private static void NoLinks(string path)
    {
        for (string? node = path; node != null; node = Path.GetDirectoryName(node))
        {
            try
            {
                if ((File.GetAttributes(node) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Redirected settings");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    private static byte[]? Read(string path)
    {
        NoLinks(path);
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length is < 1 or > 4096) throw new InvalidDataException("Settings size");
            var data = new byte[(int)stream.Length];
            stream.ReadExactly(data);
            return data;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static byte[] Encode(Plan plan)
    {
        if (!plan.Valid || plan.Safety.LossMs != Plan.DefaultTaps.Safety.LossMs)
            throw new InvalidDataException("Invalid actions");
        return JsonSerializer.SerializeToUtf8Bytes(
            new Document(1, plan.LeftEye, plan.RightEye, plan.Safety.MouseSeconds), Json);
    }

    private static Plan Decode(byte[] data)
    {
        var doc = JsonSerializer.Deserialize<Document>(data, Json) ?? throw new InvalidDataException();
        var plan = new Plan(doc.Left, doc.Right, new FaceSafety(MouseSeconds: doc.MouseSeconds));
        if (doc.Version != 1 || !Encode(plan).AsSpan().SequenceEqual(data))
            throw new InvalidDataException("Unknown or incomplete settings");
        return plan;
    }

    internal Plan Load()
    {
        Saved = null;
        loaded = Read(file);
        return Saved = loaded == null ? Plan.DefaultTaps : Decode(loaded);
    }

    internal void Save(Plan draft)
    {
        if (Saved == null) throw new InvalidOperationException("No valid baseline");
        var bytes = Encode(draft);
        NoLinks(directory);
        Directory.CreateDirectory(directory);
        NoLinks(directory);
        string temp = Path.Combine(directory, $"{Guid.NewGuid():N}.pending");
        bool created = false;
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (Decode(Read(temp)!) != draft) throw new InvalidDataException("Verify write");
            var previous = Read(file);
            if ((loaded == null) != (previous == null) || !loaded.AsSpan().SequenceEqual(previous))
                throw new IOException("Settings changed");
            if (loaded == null) File.Move(temp, file);
            else File.Replace(temp, file, null);
            created = false;
            loaded = bytes;
            Saved = draft;
        }
        finally
        {
            if (created) File.Delete(temp);
        }
    }
}
