using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

internal enum PersonalReviewKind { Whole, Candidates, Sides }

internal readonly record struct ObservationPeriod(DateTime Begin,DateTime End)
{
    internal static void Check(ObservationPeriod[] periods,DateTime now)
    {
        if(periods.Length!=3) throw new InvalidDataException("Three periods required");
        for(int i=0;i<periods.Length;i++)
        {
            var (from,to)=periods[i];
            if(from.Kind!=DateTimeKind.Utc || to.Kind!=DateTimeKind.Utc || from>=to ||
                to-from>TimeSpan.FromMinutes(15) || to>now || from.AddDays(7)<=now ||
                i>0 && periods[i-1].End>=from)
                throw new InvalidDataException("Unavailable range");
        }
    }
}

internal sealed partial class EyeVault
{
    // Same header/ACL/DPAPI verification as the original two-session inspector.
    // Only these file handles are locked. No sweep, sidecar, raw-output or UI path.
    private string[] Compare(ObservationPeriod[] periods,PersonalReviewKind kind)
    {
        if(!inspectOnly) throw new InvalidOperationException();
        ObservationPeriod.Check(periods,now());
        void Idle()
        {
            Boundary();
            if(File.Exists(Path.Combine(folder.FullName,"session.lock")))
                throw new IOException("Busy");
        }
        Idle();
        var matches=new FileInfo?[3];
        foreach(var f in folder.EnumerateFiles("*.rpe"))
        {
            int i=Array.FindIndex(periods,p=>f.CreationTimeUtc>=p.Begin && f.CreationTimeUtc<=p.End);
            if(i<0) continue;
            if(matches[i]!=null) throw new InvalidDataException("Ambiguous scope");
            matches[i]=f;
        }
        if(matches.Any(m=>m==null)) throw new InvalidDataException("Missing observation");
        var leases=new List<FileStream>();
        try
        {
            List<Action> verify=[];
            List<Func<PersonalTrial>> load=[];
            for(int i=0;i<3;i++)
            {
                var file=matches[i]!;
                var period=periods[i];
                int version=i==2?3:2;
                Verify(file,false);
                if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"N",out var id) ||
                    file.FullName!=FileName(id) || file.CreationTimeUtc<period.Begin || file.CreationTimeUtc>period.End ||
                    file.LastWriteTimeUtc<period.Begin || file.LastWriteTimeUtc>period.End ||
                    file.Length is <=0 or >8_000_000)
                    throw new InvalidDataException("Unverified selection");
                var created=file.CreationTimeUtc;
                var written=file.LastWriteTimeUtc;
                var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.None);
                leases.Add(stream);
                var length=file.Length;
                if(stream.Length!=length) throw new IOException("Changed length");
                load.Add(()=>
                {
                    var cipher=new byte[(int)length];
                    stream.ReadExactly(cipher);
                    var hash=SHA256.HashData(cipher);
                    var item=Decode(id,cipher);
                    var h=item.Header;
                    if(h.Version!=version || h.Created<period.Begin || h.Created>period.End || h.Expires<=now())
                        throw new InvalidDataException("Wrong scope");
                    verify.Add(()=>
                    {
                        Verify(file,false);
                        stream.Position=0;
                        if(file.Length!=length || file.CreationTimeUtc!=created || file.LastWriteTimeUtc!=written ||
                            !SHA256.HashData(stream).SequenceEqual(hash) || h.Expires<=now())
                            throw new InvalidDataException("Expired or changed");
                    });
                    return item.Trial;
                });
            }
            Idle();
            var trials=load.Select(open=>open()).ToArray();
            var result=kind switch
            {
                PersonalReviewKind.Whole=>WholeStudy.Describe(trials),
                PersonalReviewKind.Candidates=>CandidateReview.Describe(trials),
                PersonalReviewKind.Sides=>SideReview.Describe(trials),
                _=>throw new InvalidDataException("Unknown comparison")
            };
            foreach(var check in verify) check();
            Idle();
            ObservationPeriod.Check(periods,now());
            return result;
        }
        finally { foreach(var file in leases) file.Dispose(); }
    }

    internal static string[] CompareFixtures(string home,ObservationPeriod[] bounds,Func<DateTime> clock,PersonalReviewKind kind)
    {
        if(!home.EndsWith(Path.Combine("evidence","sample-pattern","profile"),StringComparison.Ordinal) ||
            Path.GetFullPath(home)!=home) throw new InvalidDataException("Isolated fixtures only");
        using var vault=new EyeVault(home,true,clock,true,true);
        return vault.Compare(bounds,kind);
    }

    private static void Regular(FileSystemInfo file)
    {
        file.Refresh();
        if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Unexpected link");
    }

    // No caller-selected dates, data paths or session identifiers. Check the
    // evidence from the three named tasks and the package actually running.
    private static (string Marker,ObservationPeriod[] Periods,string Stamp,string Stage,string Operation) Scope(PersonalReviewKind kind)
    {
        var (stage,operation)=kind switch
        {
            PersonalReviewKind.Whole=>("P3p","whole"),
            PersonalReviewKind.Candidates=>("P3q","candidates"),
            PersonalReviewKind.Sides=>("P3r","sides"),
            _=>throw new InvalidDataException("Unknown comparison")
        };
        var app=new DirectoryInfo(AppContext.BaseDirectory);
        var task=app.Parent!.Parent!;
        var root=task.Parent!;
        if(!root.FullName.Equals(@"C:\rightpad-artifacts\test-results",StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(task.Name,$"^20261226-face-personal-{stage.ToLowerInvariant()}-r[1-9][0-9]*$") ||
            app.Name!="curves" || app.Parent!.Name!="candidate") throw new IOException("Unverified package");
        for(DirectoryInfo? d=app;d!=null;d=d.Parent) Regular(d);
        var evidence=new DirectoryInfo(Path.Combine(task.FullName,"evidence"));
        Regular(evidence);
        var ready=new FileInfo(Path.Combine(evidence.FullName,operation+"-ready.json"));
        Regular(ready);
        using var proof=JsonDocument.Parse(File.ReadAllText(ready.FullName));
        void Check(FileInfo file)
        {
            Regular(file);
            var entry=proof.RootElement.EnumerateArray().Single(x=>string.Equals(x.GetProperty("Path").GetString(),
                file.FullName,StringComparison.OrdinalIgnoreCase));
            using var input=file.OpenRead();
            if(entry.GetProperty("Hash").GetString()!=Convert.ToHexString(SHA256.HashData(input)))
                throw new InvalidDataException("Changed component");
        }
        var files=app.GetFiles();
        if(files.Length!=8) throw new IOException("Wrong package");
        foreach(var f in files) Check(f);
        var log=new FileInfo(Path.Combine(evidence.FullName,operation+"-check.log"));
        Check(log);
        var checks=File.ReadAllLines(log.FullName);
        if(checks.LastOrDefault()!=$"PASS {stage} constructed only") throw new InvalidDataException("Fixture gate");
        if(kind==PersonalReviewKind.Sides)
        {
            // The direct once entry must require the same evidence as the script.
            foreach(string prefix in new[]{"PASS pooled ","PASS windows ","PASS protected ","PASS P3p constructed only",
                "PASS local shape","PASS P3q temporal","PASS P3q comparative","PASS P3q protected","PASS P3q constructed only",
                "PASS P3r integrated","PASS P3r paired","PASS P3r protected"})
                if(!checks.Any(line=>line.StartsWith(prefix,StringComparison.Ordinal)))
                    throw new InvalidDataException("Incomplete side comparison checks");
        }
        List<ObservationPeriod> periods=[];
        foreach(var (name,source) in new[]{("p3k-r1","P3k"),("p3l-r2","P3l"),("p3o-r1","P3o")})
        {
            var folder=new DirectoryInfo(Path.Combine(root.FullName,"20261226-face-personal-"+name,"evidence"));
            Regular(folder.Parent!);
            Regular(folder);
            var mark=new FileInfo(Path.Combine(folder.FullName,"sample-once","used"));
            var view=new FileInfo(Path.Combine(folder.FullName,"sample-view.log"));
            Regular(mark.Directory!);
            Check(mark);
            Check(view);
            if(mark.Length!=0 || mark.CreationTimeUtc.Date!=new DateTime(2026,12,26) ||
                File.ReadLines(view.FullName).Last()!=$"PASS {source} released retained=True state=Result")
                throw new InvalidDataException("Not a confirmed observation");
            periods.Add(new(mark.CreationTimeUtc,view.LastWriteTimeUtc));
        }
        ObservationPeriod.Check(periods.ToArray(),DateTime.UtcNow);
        // File hashes alone do not bind the historical marker creation clocks.
        // Link only technical metadata and the build proof, never sample data.
        string stamp=Samples.Hash(Samples.Encode(new {Periods=periods,Package=Samples.Hash(File.ReadAllBytes(ready.FullName))}));
        string marker=kind==PersonalReviewKind.Whole?Path.Combine(evidence.FullName,"whole-used"):
            Path.Combine(root.FullName,$"20261226-face-personal-{stage.ToLowerInvariant()}-used");
        return (marker,periods.ToArray(),stamp,stage,operation);
    }

    internal static int CheckScope(PersonalReviewKind kind)
    {
        try
        {
            var proof=Scope(kind);
            if(kind!=PersonalReviewKind.Whole) Console.WriteLine($"{proof.Stage} package and technical scope {proof.Stamp}");
            Console.WriteLine($"PASS {proof.Stage} technical bounds only");
            return 0;
        }
        catch(Exception ex) { Console.Error.WriteLine("STOP technical proof "+ex.GetType().Name);return 2; }
    }

    internal static int CompareOnce(PersonalReviewKind kind)
    {
        try
        {
            var (marker,periods,stamp,stage,operation)=Scope(kind);
            if(kind!=PersonalReviewKind.Whole)
            {
                var check=new FileInfo(Path.Combine(AppContext.BaseDirectory,"..","..","evidence",operation+"-scope.log"));
                Regular(check);
                if(!File.ReadAllLines(check.FullName).SequenceEqual(
                    new[]{$"{stage} package and technical scope {stamp}",$"PASS {stage} technical bounds only"}))
                    throw new InvalidDataException("Missing preflight");
            }
            // One empty consumption marker, outside the user's store. Nothing
            // about the existence, contents or outcome of any session is saved.
            using(new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
            string[] lines;
            using(var vault=new EyeVault(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                false,()=>DateTime.UtcNow,true,true))
                lines=vault.Compare(periods,kind);
            foreach(string line in lines) Console.WriteLine("LOCAL "+line);
            Console.WriteLine($"PASS {stage} protected comparison unchanged");
            return 0;
        }
        catch(Exception error)
        {
            Console.Error.WriteLine("STOP no export "+error.GetType().Name);
            return 2;
        }
    }
}
