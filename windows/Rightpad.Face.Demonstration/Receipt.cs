using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rightpad.Face.Demonstration;

// Verification and consumption are deliberately separate. Only locally
// constructed paths are opened. No path supplied by a manifest is trusted.
internal static class Receipt
{
    internal const string Marker = Entry.Results + @"\20261227-face-choices-used";
    private const string App = "Rightpad.Face.Demonstration";
    private const string Sdk = Entry.Results + @"\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe";
    private const string Core = Entry.Results + @"\20261227-face-guided-core-r1";
    private const string Root = Core + @"\candidate";
    private const string Baseline = Core + @"\evidence\baseline.json";
    private const string Pin = "C0F127778C1C2477074D99E02CB90D7176391C8C198F5B46AC0225CE4E1B3121";
    private static readonly string[] Common = [App+".dll", App+".deps.json", App+".runtimeconfig.json", "locator.py"];
    private static readonly string[] Logs = ["inputs.json", "check.json", "checks.log", "locator.log",
        "wire.log", "wire-build.log", "camera-build.log", "built.json", "build.log"];
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("Guided release verification");
    }

    private static void DirectoryOk(string path)
    {
        for (DirectoryInfo? d = new(path); d != null; d = d.Parent)
            Check(d.Exists && (d.Attributes & FileAttributes.ReparsePoint) == 0);
    }
    private static void Plain(string file) =>
        Check((File.GetAttributes(file) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == 0);

    private static string Hash(string path)
    {
        Plain(path);
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static IEnumerable<string> Tree(string path)
    {
        foreach (var item in new DirectoryInfo(path).EnumerateFileSystemInfos())
        {
            Check((item.Attributes & FileAttributes.ReparsePoint) == 0);
            if (item is DirectoryInfo dir)
            {
                foreach (var name in Tree(dir.FullName)) yield return name;
            }
            else yield return item.FullName;
        }
    }

    private static void RuntimeOk()
    {
        DirectoryOk(Root);
        DirectoryOk(Path.GetDirectoryName(Baseline)!);
        Check(Hash(Baseline) == Pin);
        using var json = JsonDocument.Parse(File.ReadAllText(Baseline));
        var keys = json.RootElement;
        int count = 0;
        foreach (string path in Tree(Root))
        {
            string name = Path.GetRelativePath(Root, path).Replace('\\', '/');
            Check(Hash(path).Equals(keys.GetProperty(name).GetString(), StringComparison.OrdinalIgnoreCase));
            count++;
        }
        Check(count == 3206 && keys.EnumerateObject().Count() == count);
    }

    private static Dictionary<string,string> Manifest(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);
        var set = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var path = item.GetProperty("Path").GetString() ?? "";
            var hash = item.GetProperty("Hash").GetString() ?? "";
            Check(item.EnumerateObject().Count() == 3 && item.GetProperty("Algorithm").GetString() == "SHA256" &&
                Path.IsPathFullyQualified(path) && Regex.IsMatch(hash, @"\A[A-F0-9]{64}\z") && set.TryAdd(path, hash));
        }
        Check(set.Count != 0);
        return set;
    }

    private static void Verify(Dictionary<string,string> entries, params string[] paths)
    {
        Check(entries.Count == paths.Length && paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() == paths.Length);
        foreach (var path in paths) Check(entries.TryGetValue(path, out string? sum) && sum == Hash(path));
    }

    private static void Package(string path, string[] names)
    {
        DirectoryOk(path);
        var allowed = names.Select(n => Path.Combine(path, n)).ToHashSet(StringComparer.Ordinal);
        foreach (string actual in Directory.EnumerateFileSystemEntries(path))
        {
            Plain(actual);
            Check(allowed.Remove(actual));
        }
        Check(allowed.Count == 0);
    }

    private static string Evidence(string file) => Path.Combine(Entry.Evidence, file);
    private static string Proof(byte[] bytes) => "PASS guided offline " + Convert.ToHexString(SHA256.HashData(bytes));

    internal static string VerifyPackage()
    {
        const string previous = Entry.Results + @"\20261227-face-guided-used";
        Plain(previous);
        Check(new FileInfo(previous).Length == 0);
        const string steady = Entry.Results + @"\20261227-face-steady-used";
        Plain(steady);
        Check(new FileInfo(steady).Length == 0);
        const string again = Entry.Results + @"\20261227-face-steadyagain-used";
        Plain(again);
        Check(new FileInfo(again).Length == 0);
        const string events = Entry.Results + @"\20261227-face-events-used";
        Plain(events);
        Check(new FileInfo(events).Length == 0);
        const string readback = Entry.Results + @"\20261227-face-readback-used";
        Plain(readback);
        Check(new FileInfo(readback).Length == 0);
        Check(Entry.Here == Path.Combine(Entry.TaskPath, "candidate", "once") &&
            typeof(Entry).Assembly.Location == Path.Combine(Entry.Here, App+".dll") &&
            Environment.ProcessPath == Sdk && Environment.Is64BitProcess &&
            !Path.Exists(Marker) && !Path.Exists(Path.Combine(Entry.TaskPath, "scratch", "session")));
        DirectoryOk(Entry.Evidence);
        DirectoryOk(Path.Combine(Entry.TaskPath, "scratch"));
        string check = Path.Combine(Entry.TaskPath, "candidate", "check");
        string[] names = [..Common, "TinyVideo.exe"];
        Package(Entry.Here, names);
        Package(check, Common);
        string ticket = Evidence("ready.json");
        Plain(ticket);
        var bytes = File.ReadAllBytes(ticket);
        var ready = Manifest(bytes);
        Verify(ready, [..names.Select(n => Path.Combine(Entry.Here,n)), ..Logs.Select(Evidence)]);
        var tested = Manifest(File.ReadAllBytes(Evidence("check.json")));
        Verify(tested, Common.Select(n => Path.Combine(check, n)).ToArray());
        foreach (var name in Common) Check(ready[Path.Combine(Entry.Here, name)] == tested[Path.Combine(check, name)]);
        var inputs = Manifest(File.ReadAllBytes(Evidence("inputs.json")));
        foreach (var file in new[] { Sdk, @"C:\rightpad\tools\Start-FaceDemonstration.ps1",
            @"C:\rightpad\tools\Test-FaceDemonstration.ps1", @"C:\rightpad\tools\Rightpad.Face.Demonstration\Guard.ps1",
            @"C:\rightpad\tools\Rightpad.Face.Demonstration\locator.py" })
            Check(inputs[file] == Hash(file));
        Check(inputs[@"C:\rightpad\tools\Rightpad.Face.Demonstration\locator.py"] == ready[Path.Combine(Entry.Here, "locator.py")]);
        string build = Path.Combine(@"C:\rightpad-artifacts\builds\windows", Path.GetFileName(Entry.TaskPath));
        var built = Manifest(File.ReadAllBytes(Evidence("built.json")));
        foreach (string name in names.Where(n => n != "locator.py"))
        {
            string original = name == "TinyVideo.exe" ? Path.Combine(build,"Capture",name)
                : Path.Combine(build,App,"bin","Release","net10.0-windows",name);
            Check(built[original] == ready[Path.Combine(Entry.Here, name)] && built[original] == Hash(original));
        }
        string[] phases = File.ReadAllLines(Evidence("checks.log")), pipe = File.ReadAllLines(Evidence("locator.log"));
        string[] wire = File.ReadAllLines(Evidence("wire.log"));
        Check(phases.Any(s => s.StartsWith("PASS generated contract checks=")) &&
            phases.Contains("STORIES events=144 matched=144 controls=240 unexpected=0") &&
            phases.Contains("TEMPO cases=72 exact=24 unexpected=0") &&
            phases.Contains("VARIED synthetic cases=120 matched=48 ambiguous=0 unexpected=0") &&
            phases.Contains("PASS separate attempt reasons with no retained images") &&
            phases.Contains("PASS optional visible result only, after release and wipe") &&
            phases.Contains("PASS choice source, blink alternatives, short and repeated movement, no defaults") &&
            phases.Contains("PASS visual review, paging, reselection, stale press, abandonment and bitmap wipe") &&
            phases.Contains("EVENT peak-after-cue Unrecovered index=-1") &&
            phases.Contains("EVENT incomplete-at-cue Unrecovered index=-1") &&
            phases.Any(s => s.StartsWith("BOUNDED input=1800 matches=6 ") && s.EndsWith(" cleared=True")) &&
            phases[^1].StartsWith("PASS detached UI checks=") && phases[^1].EndsWith("desktop=0") &&
            wire.Length == 2 && wire[1] == "PASS joint wire generated only" &&
            Convert.FromBase64String(wire[0]).Length == 455 &&
            pipe[^1] == "PASS generated locator checks" &&
            pipe.Contains("PASS same-frame alignment recovered=45 rejected=13 bounded=True pixels=exact") &&
            pipe.Contains("PASS injected geometry recovered across six prompts") &&
            pipe.Contains("PASS four explicit drawn choices after release") &&
            pipe.Contains("PASS original source poses verified for all six labels") &&
            pipe.Count(s => s.StartsWith("COUNTER None ") && s.EndsWith("issue=Together")) == 2 &&
            pipe.Count(s => s.StartsWith("COUNTER ") && s.EndsWith("issue=Opposite")) == 2 &&
            pipe.Count(s => s.StartsWith("MIXED ") && s.Contains("Result = Included")) == 2 &&
            phases.Contains("PASS preview and cue gaps bounded by last good ticket") &&
            pipe.Any(s => s.StartsWith("PASS generated timed checks=")) &&
            pipe.Any(s => s.EndsWith("matched=6 prompts=6 roles=3 previewCleared=True released=True retained=0")) &&
            pipe.Count(s => s.StartsWith("DRAWN ") && s.Contains("Result = Included")) == 3 &&
            pipe.Contains("PASS injected source failure, locator released") &&
            pipe.Contains("PASS preview focus loss, locator released") &&
            pipe.Count(s => Regex.IsMatch(s, @"\AMODEL_EXIT pid=\d+ ack=True forced=False code=0\z")) == 4 &&
            pipe.All(s => !s.StartsWith("PATTERN_DROP") && !s.Contains("ack=False") && !s.Contains("forced=True")));
        RuntimeOk();
        return Proof(bytes);
    }

    private static void Use(string marker, string receipt, string[] proof)
    {
        Check(proof.Length == 1 && proof[0] == receipt);
        using var claim = File.Open(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }

    internal static void Authorize(string receipt)
    {
        Check(Environment.UserInteractive && Environment.GetEnvironmentVariable("RIGHTPAD_GUIDED_ONCE") == receipt &&
            Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE") ?? "", @"\A[A-Za-z0-9&_%.-]+\z"));
        string proof = Evidence("proof.log");
        Plain(proof);
        Use(Marker, receipt, File.ReadAllLines(proof));
        Environment.SetEnvironmentVariable("RIGHTPAD_GUIDED_ONCE", null);
    }

    internal static void Test()
    {
        string file = Evidence("check.json");
        string path = Path.Combine(Entry.TaskPath,"scratch","simulated-claim");
        var item = new { Path = file, Algorithm = "SHA256", Hash = Hash(file) };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new[]{item});
        string proof = Proof(bytes);
        Verify(Manifest(bytes), file);
        static void Reject(Action attempt)
        {
            try { attempt(); }
            catch (Exception e) when (e is InvalidDataException or IOException) { return; }
            throw new InvalidDataException("Invalid proof accepted");
        }
        Reject(() => Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{item, item})));
        Reject(() => Verify(Manifest(bytes), file, path));
        Reject(() => Verify(Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{item with {Hash=new string('0',64)}})), file));
        Reject(() => Use(path, proof, []));
        Reject(() => Use(path, proof, [proof+" altered"]));
        Reject(() => Use(path, proof, [proof,proof]));
        Check(!Path.Exists(path));
        Use(path, proof, [proof]);
        Reject(() => Use(path, proof, [proof]));
        Check(new FileInfo(path).Length == 0);
        Console.WriteLine("PASS simulated claim, simulated proof and file checks");
    }
}
