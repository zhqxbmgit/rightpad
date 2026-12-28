using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PairWatch;

// No package preparation here. A separate, authorized step must supply the
// checked workers, their generated-input results and the exact launch inventory.
internal static class SingleUse
{
    private const string Results=@"C:\rightpad-artifacts\test-results";
    // One independent night observation, shared across all of its build revisions.
    internal const string Series="20261227-face-pairnight";
    private const string App="Rightpad.Face.PairWatch";
    private static readonly string[] Evidence=[
        "watch-files.json","watch-inputs.json","watch-check.log","wire-check.log","night-baseline.json"
    ];

    private static void Require(bool valid)
    {
        if(!valid) throw new InvalidDataException("Night watch verification failed");
    }

    private static bool TaskRoot(string path)=>Path.GetDirectoryName(path)==Results &&
        Regex.IsMatch(Path.GetFileName(path),@"\A"+Series+@"-r[1-9][0-9]*\z");

    private static bool Identity(string task,string package,string work,bool proofOnly)=>
        TaskRoot(task) && package==Path.Combine(task,"candidate","night-once") &&
        work==(proofOnly?Path.Combine(task,"evidence"):Path.Combine(task,"evidence","night-once"));

    private static void PlainDirectory(string path)
    {
        for(DirectoryInfo? d=new(path);d!=null;d=d.Parent)
            Require(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)==0);
    }

    private static void PlainFile(string path)=>
        Require((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))==0);

    private static IEnumerable<string> Files(string directory,bool recursive)
    {
        foreach(var item in new DirectoryInfo(directory).EnumerateFileSystemInfos())
        {
            Require((item.Attributes&FileAttributes.ReparsePoint)==0);
            if(item is DirectoryInfo child)
            {
                Require(recursive);
                foreach(string file in Files(child.FullName,true)) yield return file;
            }
            else yield return item.FullName;
        }
    }

    // Read the standard Get-FileHash array. Never open a path taken from JSON.
    private static Dictionary<string,string> Manifest(byte[] bytes)
    {
        int offset=bytes.AsSpan().StartsWith("\uFEFF"u8)?3:0;
        using var json=JsonDocument.Parse(bytes.AsMemory(offset));
        var entries=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach(var entry in json.RootElement.EnumerateArray())
        {
            string path=entry.GetProperty("Path").GetString()??"";
            string hash=entry.GetProperty("Hash").GetString()??"";
            Require(entry.EnumerateObject().Count()==3 && entry.GetProperty("Algorithm").GetString()=="SHA256" &&
                Path.IsPathFullyQualified(path) && Regex.IsMatch(hash,@"\A[A-F0-9]{64}\z") && entries.TryAdd(path,hash));
        }
        Require(entries.Count>0);
        return entries;
    }

    private static void Verify(Dictionary<string,string> entries,string[] files)
    {
        Require(entries.Count==files.Length && files.All(entries.ContainsKey));
        foreach(string file in files)
        {
            PlainFile(file);
            using var stream=File.OpenRead(file);
            Require(entries[file]==Convert.ToHexString(SHA256.HashData(stream)));
        }
    }

    private static void VerifyTask(string task,string package,string runtime,string evidence,
        Dictionary<string,string> ticket,bool pattern=false)
    {
        string model=Path.Combine(task,"candidate","natural","model");
        PlainDirectory(runtime);
        PlainDirectory(model);
        var bundle=Files(package,false).ToArray();
        foreach(string path in bundle)
            Require(Regex.IsMatch(Path.GetFileName(path),
                @"\A(TinyVideo\.exe|Rightpad\.Face\.(PairWatch|Natural)\.(dll|pdb|deps\.json|runtimeconfig\.json))\z"));
        foreach(string name in new[]{App+".dll",App+".deps.json",App+".runtimeconfig.json","Rightpad.Face.Natural.dll"})
            Require(bundle.Contains(Path.Combine(package,name)));
        Require(bundle.Length==(pattern?4:5) && bundle.Contains(Path.Combine(package,"TinyVideo.exe"))==!pattern);
        var modelPath=Path.Combine(model,"face_landmarker.task");
        Require(Files(model,false).SequenceEqual([modelPath]));
        var engine=Files(runtime,true).ToArray();
        var library=Path.Combine(runtime,"packages","mediapipe","tasks","c","libmediapipe.dll");
        Require(engine.Contains(Path.Combine(runtime,"natural.py")) && engine.Contains(Path.Combine(runtime,"python.exe")) &&
            engine.Contains(library));
        var logs=Evidence.Select(name=>Path.Combine(evidence,name)).ToList();
        if(!pattern) logs.AddRange([Path.Combine(evidence,"night-check.json"),Path.Combine(evidence,"night-pattern.log")]);
        Verify(ticket,[..bundle,..engine,modelPath,..logs]);

        // Pin the entire local distribution, including Python and all dependencies.
        // The extra natural.py is verified against this task's checked input below.
        string baseline=Path.Combine(evidence,"night-baseline.json");
        Require(ticket[baseline]=="C0F127778C1C2477074D99E02CB90D7176391C8C198F5B46AC0225CE4E1B3121" &&
            engine.Length==3206);
        using var document=JsonDocument.Parse(File.ReadAllText(baseline));
        foreach(var item in document.RootElement.EnumerateObject())
        {
            string file=Path.Combine(task,"candidate","natural",item.Name.Replace('/','\\'));
            Require(ticket.TryGetValue(file,out var h) && h.Equals(item.Value.GetString(),StringComparison.OrdinalIgnoreCase));
        }
        Require(ticket[modelPath]=="64184E229B263107BC2B804C6625DB1341FF2BB731874B0BCC2FE6544E0BC9FF" &&
            ticket[library]=="AC9D4A1FD9869DFCE2D66CCCA5BB6F658C0B66421D75A9226D8364C28021AF3D");
        var built=Manifest(File.ReadAllBytes(Path.Combine(evidence,"watch-files.json")));
        var inputs=Manifest(File.ReadAllBytes(Path.Combine(evidence,"watch-inputs.json")));
        Require(inputs.All(x=>built.TryGetValue(x.Key,out var hash) && hash==x.Value));
        string sdk=Path.Combine(Results,"20261118-windows-installer-rc2","tools","dotnet-10.0.404","dotnet.exe");
        Require(Environment.ProcessPath==sdk);
        Verify(new Dictionary<string,string>{{sdk,inputs[sdk]}},[sdk]);
        Require(inputs.TryGetValue(@"C:\rightpad\tools\Rightpad.Face.Worker\natural.py",out var workerHash) &&
            workerHash==ticket[Path.Combine(runtime,"natural.py")]);
        var build=Path.Combine(@"C:\rightpad-artifacts\builds\windows",Path.GetFileName(task));
        foreach(string file in bundle)
        {
            string name=Path.GetFileName(file);
            string original=name=="TinyVideo.exe"?Path.Combine(build,"NightCapture",name):
                Path.Combine(build,App,"bin","Release","net10.0-windows",name);
            Require(built.TryGetValue(original,out var hash) && hash==ticket[file]);
        }
        var checks=File.ReadAllLines(Path.Combine(evidence,"watch-check.log"));
        Require(checks.LastOrDefault()=="PASS pair watch fixtures" &&
            checks.Count(line=>line==WindowChecks.Receipt)==1 &&
            checks.Count(line=>line==ForegroundChecks.Receipt)==1 &&
            File.ReadAllLines(Path.Combine(evidence,"wire-check.log")).SequenceEqual(["PASS night wire generated only"]));
        if(pattern) return;
        var tested=Manifest(File.ReadAllBytes(Path.Combine(evidence,"night-check.json")));
        Require(tested.Count==ticket.Count-3);
        foreach(string file in ticket.Keys.Except([Path.Combine(package,"TinyVideo.exe"),
            Path.Combine(evidence,"night-check.json"),Path.Combine(evidence,"night-pattern.log")]))
        {
            string prior=bundle.Contains(file)?Path.Combine(task,"candidate","night-check",Path.GetFileName(file)):file;
            Require(tested.TryGetValue(prior,out var h) && h==ticket[file]);
        }
        var steps=File.ReadAllLines(Path.Combine(evidence,"night-pattern.log"));
        Require(steps.LastOrDefault()=="PASS pair watch pattern only" &&
            steps.Count(s=>s=="PASS source failure preserved and model closed normally")==1 &&
            steps.Count(s=>s=="PASS full 60 60 released without measurements")==1);
        // Check the five generated cases in order. In particular, two
        // distinct worker lifetimes must have finished before the full PASS.
        string[] trials=["PreviewStop","PendingStop","SourceFault","SwitchStop","Full"];
        int trial=0,exits=0;
        string? expected=null;
        foreach(string line in steps)
        {
            if(line.StartsWith("MODEL ",StringComparison.Ordinal))
            {
                var match=Regex.Match(line,@"\AMODEL pid=([1-9][0-9]*) official=1\.4\.0 VIDEO=1 CPU=1 ");
                Require(expected==null && trial<trials.Length && match.Success && int.TryParse(match.Groups[1].Value,out _));
                expected="MODEL_EXIT pid="+match.Groups[1].Value+" ack=True forced=False code=0";
            }
            else if(line.StartsWith("MODEL_EXIT ",StringComparison.Ordinal))
            {
                Require(line==expected);
                expected=null;
                exits++;
            }
            else if(line.StartsWith("PASS night generated ",StringComparison.Ordinal))
            {
                Require(trial<trials.Length && line=="PASS night generated "+trials[trial] &&
                    expected==null && exits==(trial==4?2:1));
                trial++;
                exits=0;
            }
            else Require(!Regex.IsMatch(line,@"\A(FAIL|READY|EXIT|LOCAL|VIDEO|CAPTURE_ERROR)\b"));
        }
        Require(trial==trials.Length && exits==0 && expected==null);
    }

    internal static int RunPattern(string work)
    {
        var package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        var task=Directory.GetParent(package)?.Parent?.FullName;
        if(task==null || !TaskRoot(task) || package!=Path.Combine(task,"candidate","night-check") ||
            work!=Path.Combine(task,"evidence","night-pattern") ||
            typeof(SingleUse).Assembly.Location!=Path.Combine(package,App+".dll")) return 64;
        PlainDirectory(package);
        PlainDirectory(work);
        Require(!Path.Exists(Path.Combine(Results,Series+"-used")));
        Require(!Directory.EnumerateFileSystemEntries(work).Any() &&
            !Directory.Exists(Path.Combine(task,"candidate","night-once")));
        string evidence=Path.Combine(task,"evidence");
        string claim=Path.Combine(evidence,"night-check.json");
        PlainFile(claim);
        string runtime=Path.Combine(task,"candidate","natural","runtime");
        VerifyTask(task,package,runtime,evidence,Manifest(File.ReadAllBytes(claim)),pattern:true);
        return NightPattern.Run(runtime,work);
    }

    private static string Receipt(byte[] bytes)=>"PASS pair watch verified offline "+Convert.ToHexString(SHA256.HashData(bytes));

    private static void Claim(string marker,string receipt,string[] proof)
    {
        Require(proof.Length==1 && proof[0]==receipt);
        using var used=new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
    }

    internal static int Open(string work,bool proofOnly,Func<string,string,int> show)
    {
        string runtime;
        try
        {
            var package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
            var task=Directory.GetParent(package)?.Parent?.FullName;
            if(task==null || !Identity(task,package,work,proofOnly) ||
                typeof(SingleUse).Assembly.Location!=Path.Combine(package,App+".dll")) return 64;
            string marker=Path.Combine(Results,Series+"-used");
            if(File.Exists(marker) || Directory.Exists(marker)) return 64;
            PlainDirectory(package);
            PlainDirectory(work);
            string evidence=Path.Combine(task,"evidence");
            string ticket=Path.Combine(evidence,"night-ready.json");
            string proof=Path.Combine(evidence,"proof.log");
            if(!proofOnly)
            {
                Require(Environment.UserInteractive && Regex.IsMatch(
                    Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"", @"\A[A-Za-z0-9&_%.-]+\z") &&
                    !Directory.EnumerateFileSystemEntries(work).Any());
                PlainFile(proof);
            }
            PlainFile(ticket);
            byte[] bytes=File.ReadAllBytes(ticket);
            string receipt=Receipt(bytes);
            runtime=Path.Combine(task,"candidate","natural","runtime");
            VerifyTask(task,package,runtime,evidence,Manifest(bytes));
            if(proofOnly)
            {
                // The separate launcher records this one line as evidence\proof.log.
                Console.WriteLine(receipt);
                return 0;
            }
            Require(!Directory.EnumerateFileSystemEntries(work).Any());
            Claim(marker,receipt,File.ReadAllLines(proof));
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or
            JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException) { return 64; }
        // Never remove the marker, including cancellation or failure before the first frame.
        return show(runtime,work);
    }

    internal static bool GuardClaim()
    {
        string package=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        string? task=Directory.GetParent(package)?.Parent?.FullName;
        if(task==null || !TaskRoot(task) || package!=Path.Combine(task,"candidate","night-once") ||
            typeof(SingleUse).Assembly.Location!=Path.Combine(package,App+".dll")) return false;
        string work=Path.Combine(task,"evidence","night-once");
        PlainDirectory(work);
        PlainFile(Path.Combine(Results,Series+"-used"));
        using var file=new FileStream(Path.Combine(work,"protection.claim"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        return true;
    }

    internal static void Check(string folder)
    {
        string task=Directory.GetParent(folder)?.Parent?.FullName??"";
        Require(TaskRoot(task) && folder==Path.Combine(task,"evidence","patterns") &&
            !TaskRoot(Path.Combine(Results,"20261227-face-pairwatch-r11")));
        PlainDirectory(folder);
        string fake=Path.Combine(folder,"guard-test");
        Require(!Directory.Exists(fake));
        Directory.CreateDirectory(fake);
        PlainDirectory(fake);
        string file=Path.Combine(fake,"mock-package");
        string marker=Path.Combine(fake,"mock-lock");
        using(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
        var entry=new {Path=file,Algorithm="SHA256",Hash=Convert.ToHexString(SHA256.HashData(Array.Empty<byte>()))};
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(new[]{entry});
        string receipt=Receipt(bytes);
        var manifest=Manifest(bytes);
        Verify(manifest,[file]);
        static void Reject(Action attempt)
        {
            try { attempt(); }
            catch(Exception ex) when(ex is IOException or InvalidDataException) { return; }
            throw new InvalidOperationException("Simulated guard accepted invalid input");
        }
        string package=Path.Combine(task,"candidate","night-once"),work=Path.Combine(task,"evidence","night-once");
        Require(Identity(task,package,work,false) && Identity(task,package,Path.Combine(task,"evidence"),true) &&
            !Identity(task,package,folder,false) && !Identity(task,fake,work,false) && !TaskRoot(fake));
        Reject(()=>Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{entry,entry})));
        Reject(()=>Verify(manifest,[file,marker]));
        Reject(()=>Verify(manifest,[marker]));
        Reject(()=>Verify(Manifest(JsonSerializer.SerializeToUtf8Bytes(new[]{entry with {Hash=new string('0',64)}})),[file]));
        Reject(()=>Claim(marker,receipt,[]));
        Reject(()=>Claim(marker,receipt,[receipt+" changed"]));
        Reject(()=>Claim(marker,receipt,[receipt,receipt]));
        Require(!File.Exists(marker));
        Claim(marker,receipt,[receipt]);
        Reject(()=>Claim(marker,receipt,[receipt]));
        Require(new FileInfo(marker).Length==0 && new FileInfo(file).Length==0);
        Console.WriteLine("PASS pair watch simulated guard");
    }
}
