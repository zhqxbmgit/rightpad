using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PersonalFit;

// Verification and consumption are deliberately separate. Only locally
// constructed paths are opened. No path supplied by a manifest is trusted.
internal static class Receipt
{
    private const string App = "Rightpad.Face.AutoFit";
    private const string Sdk = Entry.Results + @"\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe";
    private const string Core = Entry.Results + @"\20261227-face-guided-core-r1";
    private const string Root = Core + @"\candidate";
    private const string Baseline = Core + @"\evidence\baseline.json";
    private const string Pin = "C0F127778C1C2477074D99E02CB90D7176391C8C198F5B46AC0225CE4E1B3121";
    private static readonly string[] Common = [App+".dll", App+".deps.json", App+".runtimeconfig.json",
        "Microsoft.ML.OnnxRuntime.dll", "onnxruntime.dll", "onnxruntime_providers_shared.dll",
        "System.Numerics.Tensors.dll", "fit.py", "engine.py", "locator.py"];
    private static readonly string[] Logs = ["inputs.json", "check.json", "checks.log", "learn.log", "timed.log", "runtime.sha256",
        "seed.log", "rounds.log", "reopen.log", "reload-lamps.log", "wire.log", "wire-build.log", "camera-build.log", "built.json", "build.log"];
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("Personal fit verification");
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

    // Compare the Python/native modules with the exact local installation
    // used for the synthetic fit. Include importable bytecode and paths.
    private static string TrainingRuntime()
    {
        const string lib = Host.Results + @"\20261227-face-binocular-env-r1\venv\Lib\site-packages";
        DirectoryOk(lib);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int count = 0;
        foreach (var path in Tree(lib).Order(StringComparer.Ordinal))
        {
            if (Path.GetExtension(path).ToLowerInvariant() is not
                (".py" or ".pyc" or ".pyd" or ".dll" or ".zip" or ".pth")) continue;
            var key = Path.GetRelativePath(lib,path);
            digest.AppendData(System.Text.Encoding.UTF8.GetBytes(key+"\0"+Hash(path)+"\n"));
            count++;
        }
        Check(count > 0);
        return count+" "+Convert.ToHexString(digest.GetHashAndReset());
    }

    internal static void Stamp()
    {
        Check(!Host.Claimed && Entry.Here == Path.Combine(Entry.TaskPath,"candidate","check"));
        using var file = new FileStream(Evidence("runtime.sha256"),FileMode.CreateNew,FileAccess.Write);
        using var writer = new StreamWriter(file);
        writer.WriteLine(TrainingRuntime());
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
    private static string Proof(byte[] bytes) => "PASS fit offline " + Convert.ToHexString(SHA256.HashData(bytes));

    internal static string VerifyPackage(bool training)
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
        const string choices = Entry.Results + @"\20261227-face-choices-used";
        Plain(choices);
        Check(new FileInfo(choices).Length == 0);
        foreach (var id in new[] { "fit", "fitagain" })
        {
            string path = Path.Combine(Entry.Results,"20261227-face-"+id+"-used");
            Plain(path);
            Check(new FileInfo(path).Length==0);
        }
        foreach (var id in new[] { "001","002" })
        {
            string path=Path.Combine(Entry.Results,"face-library-20261227-"+id+"-used");
            Plain(path);
            Check(new FileInfo(path).Length==0);
        }
        const string previousComparison=Entry.Results+@"\face-compare-20261227-003-used";
        Plain(previousComparison);
        Check(new FileInfo(previousComparison).Length==0);
        Check(Entry.Here == Path.Combine(Entry.TaskPath, "candidate", "once") &&
            typeof(Entry).Assembly.Location == Path.Combine(Entry.Here, App+".dll") &&
            Environment.ProcessPath == Sdk && Environment.Is64BitProcess);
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
        foreach (var file in new[] { Sdk, @"C:\rightpad\tools\Start-FaceAutoFit.ps1",
            @"C:\rightpad\tools\Test-FaceAutoFit.ps1", @"C:\rightpad\tools\Rightpad.Face.AutoFit\Guard.ps1",
            @"C:\rightpad\tools\Rightpad.Face.Compare\Guard.ps1", @"C:\rightpad\tools\Rightpad.Face.Library\Guard.ps1", @"C:\rightpad\tools\Rightpad.Face.Demonstration\Guard.ps1", @"C:\rightpad\tools\Rightpad.Face.Compare\fit.py",
            @"C:\rightpad\tools\Rightpad.Face.Demonstration\locator.py" })
            Check(inputs[file] == Hash(file));
        Check(inputs[@"C:\rightpad\tools\Rightpad.Face.Demonstration\locator.py"] == ready[Path.Combine(Entry.Here, "locator.py")] &&
              inputs[@"C:\rightpad\tools\Rightpad.Face.Compare\fit.py"] == ready[Path.Combine(Entry.Here, "fit.py")]);
        Check(inputs[@"C:\rightpad\tools\Rightpad.Face.PersonalFit\fit.py"] == ready[Path.Combine(Entry.Here,"engine.py")]);
        string build = Path.Combine(@"C:\rightpad-artifacts\builds\windows", Path.GetFileName(Entry.TaskPath));
        var built = Manifest(File.ReadAllBytes(Evidence("built.json")));
        var binaries = names.Where(n => !n.EndsWith(".py",StringComparison.Ordinal)).ToArray();
        string wireTest = Path.Combine(build,"Generated","WireTest.exe");
        Check(built.Count == binaries.Length+1 && built[wireTest] == Hash(wireTest));
        foreach (string name in binaries)
        {
            string original = name == "TinyVideo.exe" ? Path.Combine(build,"Capture",name)
                : Path.Combine(build,App,"bin","Release","net10.0-windows","win-x64",name);
            Check(built[original] == ready[Path.Combine(Entry.Here, name)] && built[original] == Hash(original));
        }
        string[] phases = File.ReadAllLines(Evidence("checks.log")), learn = File.ReadAllLines(Evidence("learn.log"));
        string[] timed = File.ReadAllLines(Evidence("timed.log")), wire = File.ReadAllLines(Evidence("wire.log"));
        var seed=File.ReadAllLines(Evidence("seed.log"));
        Check(seed[^1]=="PASS encrypted reference from isolated drawings" &&
            seed.Count(s=>s.StartsWith("TRAINER_EXIT ") && s.EndsWith("ack=True forced=False code=0"))==1 &&
            seed.Count(s=>s.StartsWith("MODEL_EXIT ") && s.EndsWith("ack=True forced=False code=0"))==1 &&
            phases.Contains("PASS automatic anchor, neighbour bounds, retry and no manual picks") &&
            phases.Contains("PASS rest, lighting, release, no switch, veto, lost or repeated source and exact age") &&
            phases.Contains("PASS whole-event split, duplicate refusal, invalid data and shortage wipe") &&
            phases.Contains("PASS simulated claim, simulated proof and file checks") &&
            phases.Contains("PASS comparison, exclusions, tie, missed, hold, repeat, blink, wrong, incomplete, reset and wipe") &&
            phases[^1].StartsWith("PASS logic checks=") && phases[^1].EndsWith("desktop=0") &&
            wire.Length == 2 && wire[1] == "PASS joint wire generated only" &&
            Convert.FromBase64String(wire[0]).Length == 455 &&
            learn[^1] == "PASS in-memory synthetic GPU fit and CPU inference" &&
            learn.Any(s => s.StartsWith("CPU nodes=") && s.Contains(" only=CPUExecutionProvider ")) &&
            learn.Contains("PASS cancelled jobs, no surviving trainer or retained images") &&
            learn.Count(s => s.StartsWith("FIT synthetic ") && s.Contains(" steps=150 tensors=12 cuda=4080-SUPER ")) == 7 &&
            learn.Count(s => s.StartsWith("TRANSFER synthetic ") && s.EndsWith("opposite=0 falseSide=0")) == 7 &&
            timed[^1] == "PASS timed local workflow, zero retained samples, zero desktop windows" &&
            timed.Any(s => s.StartsWith("PROMPTS ms=") && s.EndsWith("segments=13 choices=0 heldout=True")) &&
            timed.Any(s => Regex.IsMatch(s,@"\AFREE ms=60\d{3} .* wrong=0 starts=\d+\z")) &&
            timed.Contains("EVENTS expected=15 holds=15 releases=15 blinks=15 wrong=0 breaks=0") &&
            timed.Contains("PASS independent prompts=12 scored=3 selected=1") &&
            timed.Contains("DRAWN train=104 withheld=50 actionSources=10 naturalWithBlink=3") &&
            timed.Count(s => Regex.IsMatch(s,@"\AMODEL_EXIT pid=\d+ ack=True forced=False code=0\z")) == 3 &&
            timed.Count(s => Regex.IsMatch(s,@"\ATRAINER_EXIT pid=\d+ ack=True forced=False code=0\z")) == 2 &&
            timed.All(s => !s.Contains("ack=False") && !s.Contains("forced=True") && !s.StartsWith("CAMERA ")));
        var rounds = File.ReadAllLines(Evidence("rounds.log"));
        var restart = File.ReadAllLines(Evidence("reopen.log"));
        var lamps = File.ReadAllLines(Evidence("reload-lamps.log"));
        Check(rounds.Contains("PASS rounds=6 train=624 held=300 left=24 right=24 natural=12 noLeak=True") &&
            rounds.Contains("PASS preserved original, rejected stale writes and no duplicate save") &&
            timed.Contains("PASS read-only current retained after tie") &&
            rounds[^1]=="PASS synthetic encrypted versions, multi-round UI and cancellation" &&
            restart[^1]=="PASS separate process, CPU, rollback, failure, corruption and deletion" &&
            lamps[^1]=="PASS independent CPU lamps from encrypted graph; no fit" &&
            lamps.Contains("EVENTS expected=2 holds=2 releases=2 blinks=2 wrong=0 breaks=0") &&
            lamps.Count(s=>s.StartsWith("MODEL_EXIT ") && s.EndsWith("ack=True forced=False code=0"))==1 &&
            lamps.Concat(restart).All(s=>!s.StartsWith("TRAINER") && !s.StartsWith("CAMERA ")));
        RuntimeOk();
        if (training) Check(File.ReadAllLines(Evidence("runtime.sha256")).SequenceEqual([TrainingRuntime()]));
        return Proof(bytes);
    }

    private static void Consume(string marker, string receipt, string[] proof)
    {
        Check(proof.Length == 1 && proof[0] == receipt);
        using var claim = File.Open(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    }

    internal sealed record Grant(Use Mode,string Id,int Rounds,bool Lights,bool Save);
    internal static Grant Scope()
    {
        var raw = Environment.GetEnvironmentVariable("RIGHTPAD_AUTOFIT_SCOPE") ?? "";
        return Parse(raw);
    }

    private static Grant Parse(string raw)
    {
        Check(Regex.IsMatch(raw,@"\A(Train|Lamps|Manage)/[0-9]{8}-[0-9]{3}/[1-6]/[01]/[01]/[01]/[01]\z"));
        var p = raw.Split('/');
        var request = new Grant(Enum.Parse<Use>(p[0]),p[1],p[2][0]-'0',p[3]=="1",p[4]=="1");
        Check(request.Mode switch
        {
            Use.Train => request.Lights && p[5]=="1" && p[6]=="1",
            Use.Lamps => p[6]=="0" && p[5]=="0" && request.Rounds==1 && request.Lights && !request.Save,
            Use.Manage => p[6]=="0" && p[5]=="0" && request.Rounds==1 && !request.Lights && !request.Save,
            _ => false
        });
        return request;
    }

    internal static void Authorize(string receipt,Grant grant)
    {
        string? instance = Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE");
        Check(Environment.UserInteractive && Environment.GetEnvironmentVariable("RIGHTPAD_AUTOFIT_ONCE")==receipt &&
            (grant.Mode==Use.Manage ? string.IsNullOrEmpty(instance) :
                Regex.IsMatch(instance ?? "",@"\A[A-Za-z0-9&_%.-]+\z")));
        string proof = Evidence("proof.log");
        Plain(proof);
        string marker=Path.Combine(Entry.Results,"face-autofit-"+grant.Id+"-used");
        Check(!Path.Exists(Path.Combine(Entry.TaskPath,"scratch",grant.Id)));
        Consume(marker,receipt,File.ReadAllLines(proof));
        Environment.SetEnvironmentVariable("RIGHTPAD_AUTOFIT_ONCE",null);
        Environment.SetEnvironmentVariable("RIGHTPAD_AUTOFIT_SCOPE",null);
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
        Check(Parse("Train/20261227-101/3/1/1/1/1")==new Grant(Use.Train,"20261227-101",3,true,true));
        Check(Parse("Lamps/20261227-102/1/1/0/0/0").Mode==Use.Lamps);
        Check(Parse("Manage/20261227-103/1/0/0/0/0").Mode==Use.Manage);
        Check(Parse("Train/20261227-104/6/1/0/1/1").Rounds==6);
        foreach (var bad in new[] { "Train/20261227-104/6/1/1/1/0","Train/20261227-104/6/0/1/1/1",
            "Train/20261227-104/6/1/1/0/1", "Train/20261227-104/6/1/1/1", "Train/20261227-104/7/1/1/1/1",
            "Manage/20261227-104/1/0/0/0/1","Lamps/20261227-104/1/1/0/0/1", "Train/20261227-104/6/1/0/0","Train/20261227-104/7/1/0/1",
            "Train/20261227-104/6/0/1/1","Manage/20261227-104/1/0/0/1","Lamps/20261227-107/1/1/0/1", "Train/20261227-104/2/0/1", "Train/20261227-105/4/1/1",
            "Manage/20261227-106/1/1/0", "Lamps/20261227-107/1/1/1", "Lamps/20261227-107/2/1/0",
            "Train/../1/1/1", "Train/20261227-101/1/1/0\n" })
            Reject(()=>Parse(bad));
        Reject(() => Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{item, item})));
        Reject(() => Verify(Manifest(bytes), file, path));
        Reject(() => Verify(Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{item with {Hash=new string('0',64)}})), file));
        Reject(() => Consume(path, proof, []));
        Reject(() => Consume(path, proof, [proof+" altered"]));
        Reject(() => Consume(path, proof, [proof,proof]));
        Check(!Path.Exists(path));
        Consume(path, proof, [proof]);
        Reject(() => Consume(path, proof, [proof]));
        Check(new FileInfo(path).Length == 0);
        Console.WriteLine("PASS simulated claim, simulated proof and file checks");
    }
}
