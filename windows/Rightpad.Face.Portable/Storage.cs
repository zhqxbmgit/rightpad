using System.Text.Json;
using System.Text.Json.Serialization;

namespace Rightpad.Face.Portable;

// Typed data only. No path coming from a document is used as a file name.
internal static class Disk
{
    private sealed record Document<T>(string Format, string Audience, T Data);
    private sealed record Checked<T>(Document<T> Content, string Sha256);
    private static readonly JsonSerializerOptions Settings = new()
    {
        MaxDepth = 12, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(null, false) }
    };

    internal static string Digest(ReadOnlySpan<byte> data) => Convert.ToHexString(SHA256.HashData(data));
    internal static byte[] Encode<T>(T value)
    {
        var data = new Document<T>("rightpad-" + typeof(T).Name + "-1", Origin, value);
        return JsonSerializer.SerializeToUtf8Bytes(
            new Checked<T>(data, Digest(JsonSerializer.SerializeToUtf8Bytes(data,Settings))), Settings);
    }

    internal static T Decode<T>(byte[] bytes)
    {
        var packet = JsonSerializer.Deserialize<Checked<T>>(bytes,Settings);
        if (packet is null || packet.Content is null || packet.Content.Data is not T data ||
            !Encode(data).AsSpan().SequenceEqual(bytes))
            throw new InvalidDataException("Invalid document, origin or checksum");
        return data;
    }

    internal static byte[] Read(string path, int limit = 131072)
    {
        NoLinks(path);
        using var stream = File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        Demand(stream.Length > 0 && stream.Length <= limit, "File size");
        byte[] data = new byte[checked((int)stream.Length)];
        stream.ReadExactly(data);
        return data;
    }

    internal static T Read<T>(string path) => Decode<T>(Read(path));
    internal static void New(string path, ReadOnlySpan<byte> bytes)
    {
        NoLinks(path);
        using var file = File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        file.Write(bytes);
        file.Flush(true);
    }

    internal static void Folder(string path)
    {
        NoLinks(path);
        Directory.CreateDirectory(path);
        NoLinks(path);
    }

    internal static void AllFiles(string path, IEnumerable<string> expected)
    {
        NoLinks(path);
        var remaining = expected.ToHashSet(StringComparer.Ordinal);
        foreach (var item in new DirectoryInfo(path).EnumerateFileSystemInfos())
            Demand(item is FileInfo && !item.Attributes.HasFlag(FileAttributes.ReparsePoint) && remaining.Remove(item.Name),
                "Unexpected entry");
        Demand(remaining.Count == 0, "Incomplete version");
    }

    // A stage contains only files produced by this operation. Never recursively
    // delete a user-supplied directory. An interrupted stage is never selected.
    internal static void Publish(string destination, Action<string> write, Action<string> verify,
        CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var parent = Path.GetDirectoryName(destination)!;
        Folder(parent);
        NoLinks(destination);
        if (Path.Exists(destination)) throw new IOException("Destination already exists");
        string temp = Path.Combine(parent, Guid.NewGuid().ToString("N") + ".pending");
        Demand(!Path.Exists(temp));
        Folder(temp);
        try
        {
            write(temp);
            stop.ThrowIfCancellationRequested();
            verify(temp);
            stop.ThrowIfCancellationRequested();
            Directory.Move(temp,destination);
        }
        catch
        {
            NoLinks(temp);
            if (Directory.Exists(temp))
            {
                foreach (string file in Directory.EnumerateFiles(temp)) { NoLinks(file); File.Delete(file); }
                Directory.Delete(temp);
            }
            throw;
        }
    }
}

public sealed partial class LocalStore
{
    public string Root { get; }
    private LocalStore(string path) { Root = path; }

    private static string Local(string path)
    {
        Demand(Path.IsPathFullyQualified(path) && path.Length > 3 && char.IsAsciiLetter(path[0]) &&
            path[1] == ':' && path[2] == '\\' && !path[2..].Contains(':') && !path.Contains('/') &&
            !path.Contains('~') && !path.Any(char.IsControl), "Absolute local path required");
        var full = Path.TrimEndingDirectorySeparator(path);
        Demand(full == Path.GetFullPath(full) && full.Length > 3 &&
            full[3..].Split('\\').All(n => n.Length > 0 && n == n.Trim() && !n.EndsWith('.') &&
            n.IndexOfAny(Path.GetInvalidFileNameChars())<0 &&
            !n.EndsWith(".pending",StringComparison.OrdinalIgnoreCase)), "Path alias");
        return full;
    }

    internal static bool Under(string file, string parent) =>
        file.Equals(parent,StringComparison.OrdinalIgnoreCase) ||
        file.StartsWith(parent + "\\",StringComparison.OrdinalIgnoreCase);

    internal static void Outside(string path, params string[] blocked)
    {
        foreach (var dir in blocked)
        {
            string other = Local(dir);
            Demand(!Under(path,other) && !Under(other,path), "Keep personal files outside project and build trees");
        }
    }

#if PORTABLE_TEST
    internal static LocalStore Generated(string path)
    {
        var full = Local(path);
        Demand(Under(full,Path.Combine(Scratch,"copies")), "Fixture workspace only");
        NoLinks(full);
        return new(full);
    }
#else
    // These roots must be supplied by the host, not by the imported document.
    // No auto-discovery or access to either protected library on construction.
    public static LocalStore Open(string path, string projectRoot, string artifactRoot)
    {
        var full = Local(path);
        Outside(full,projectRoot,artifactRoot,@"C:\rightpad",@"C:\rightpad-artifacts");
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Outside(full,Path.Combine(local,"Rightpad.EyeTcn"),Path.Combine(local,"Rightpad.EyeModels"));
        foreach(var key in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"})
            if(Environment.GetEnvironmentVariable(key) is {Length:>0} sync) Outside(full,sync);
        Demand(new DriveInfo(full[..3]).DriveType == DriveType.Fixed, "Use a local disk");
        NoLinks(full);
        for (var p = new DirectoryInfo(full); p != null; p=p.Parent)
            Demand(!Path.Exists(Path.Combine(p.FullName,".git")), "Repository directory");
        return new(full);
    }
#endif
    internal static string Key(Guid id) => id != Guid.Empty ? id.ToString("N") :
        throw new InvalidDataException("Empty identity");

    internal static string Kind(Family family) => family switch
    {
        Family.LegacyB => "legacy-b", Family.Tcn => "tcn", _ => throw new InvalidDataException("Family")
    };
    internal string Models(Family family) => Path.Combine(Root,"models",Kind(family));

    internal static bool Recoverable(Exception e) => e is InvalidDataException or IOException or
        UnauthorizedAccessException or JsonException or CryptographicException or
        Microsoft.ML.OnnxRuntime.OnnxRuntimeException or InvalidOperationException or ArgumentException or
        KeyNotFoundException or OverflowException;

    internal static IEnumerable<Guid> Ids(string path)
    {
        NoLinks(path);
        if (!Path.Exists(path)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(path))
        {
            string name = Path.GetFileName(dir);
            if (name.EndsWith(".pending",StringComparison.Ordinal)) continue;
            Demand(Guid.TryParseExact(name,"N",out var id) && Key(id)==name, "Unexpected version folder");
            yield return id;
        }
    }
}
