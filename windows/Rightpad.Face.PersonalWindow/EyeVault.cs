using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

internal sealed record TrialHeader(Guid Id,int Version,string Source,string Purpose,DateTime Created,
    DateTime Expires,string Layout,long Frequency,string Units,string Methods,string Marker);
internal sealed record TrialEnvelope(TrialHeader Header,PersonalTrial Trial);

// One independently authenticated bundle per run. Coordinates, images and
// derived traces never enter the envelope. No plaintext file or backup.
internal sealed partial class EyeVault : RestrictedHome
{
    private readonly bool fixture;
    private readonly bool inspectOnly;
    private readonly Func<DateTime> now;
    internal static EyeVault Personal()=>new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        false,()=>DateTime.UtcNow);
    // No Sweep on inspection. It would delete temporary and expired files.
    internal static EyeVault ForCurves()=>new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        false,()=>DateTime.UtcNow,true);
    internal static EyeVault Isolated(string root,Func<DateTime> clock,bool inspectOnly=false)
    {
        if(!root.EndsWith(Path.Combine("evidence","sample-pattern","profile"),StringComparison.Ordinal) ||
            Path.GetFullPath(root)!=root) throw new IOException("Expected fixture home");
        return new(root,true,clock,inspectOnly);
    }
    private EyeVault(string home,bool fixture,Func<DateTime> clock,bool inspectOnly=false,bool lockFilesInstead=false)
        :base(home,fixture?"SampleFixture-v1":"Personal-v1",existingOnly:inspectOnly,lockFilesInstead:lockFilesInstead)
    {
        this.fixture=fixture;
        now=clock;
        this.inspectOnly=inspectOnly;
        if(inspectOnly) return;
        try { Sweep(); }
        catch { Dispose();throw; }
    }
    private TrialHeader Header(Guid id,DateTime begin,PersonalTrial trial)=>new(id,trial.Bounds!=null?3:trial.Skipped==null?1:2,fixture?"constructed":"Tail2S-4K60-FaceLandmarker1.4.0",
        "offline-comparison-only",begin,begin.AddDays(7),"subject-LR;3840x2160;unmirrored;-22deg;RFJ1;inner-center-outer;mask124",
        Stopwatch.Frequency,Samples.Units+";squint100;signed-gaps-and-width-1080px",Samples.Methods,
        trial.Bounds!=null?AdaptivePace.Marker:trial.Skipped==null?PersonalTrial.Marker:PersonalTrial.SegmentMarker);
    private string FileName(Guid id,string suffix=".rpe")=>Path.Combine(folder.FullName,id.ToString("N")+suffix);
    internal Func<bool> Retained(Guid id)
    {
        if(!inspectOnly) throw new InvalidOperationException();
        string path=FileName(id);
        return ()=>File.Exists(path);
    }
    private void Boundary()
    {
        Verify(folder.Parent!,true);
        Verify(folder,true);
    }
    private TrialEnvelope Open(Guid id,string suffix=".rpe")
    {
        Boundary();
        var file=new FileInfo(FileName(id,suffix));
        Verify(file,false);
        return Decode(id,Samples.Read(folder.FullName,file.Name,8_000_000));
    }
    private TrialEnvelope Decode(Guid id,byte[] cipher)
    {
        var bytes=ProtectedData.Unprotect(cipher,null,DataProtectionScope.CurrentUser);
        try
        {
            var bundle=Samples.Decode<TrialEnvelope>(bytes);
            var h=bundle.Header;
            if(h.Created.Kind!=DateTimeKind.Utc || h.Created>now() || h!=Header(id,h.Created,bundle.Trial) || bundle.Trial.Fixture!=fixture)
                throw new InvalidDataException("Unknown trial");
            return bundle;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
    internal TrialEnvelope Read(Guid id)
    {
        var bundle=Open(id);
        if(bundle.Header.Expires<=now()) throw new InvalidDataException("Expired");
        bundle.Trial.Analyze();
        return bundle;
    }
    // The selected observation must be unique inside its own technical
    // start/end interval. Validate the authenticated time as well as file time.
    internal TrialEnvelope? InPeriod(DateTime from,DateTime to)
    {
        if(!inspectOnly || from.Kind!=DateTimeKind.Utc || to.Kind!=DateTimeKind.Utc ||
            from>=to || to-from>TimeSpan.FromMinutes(15)) throw new InvalidDataException("Observation range");
        Boundary();
        var match=folder.EnumerateFiles("*.rpe").Where(f=>f.CreationTimeUtc>=from && f.CreationTimeUtc<=to)
            .Take(2).ToArray();
        if(match.Length==0) return null;
        if(match.Length!=1 || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(match[0].Name),"N",out var id))
            throw new InvalidDataException("Ambiguous observation");
        var bundle=Open(id);
        if(bundle.Header.Created<from || bundle.Header.Created>to || bundle.Header.Version is not (2 or 3))
            throw new InvalidDataException("Outside scope");
        return bundle.Header.Expires<=now()?null:bundle;
    }
    internal static bool Damaged(Exception ex)=>ex is InvalidDataException or CryptographicException or
        JsonException or ArgumentException;
    internal Guid[] Sweep()
    {
        if(inspectOnly) throw new InvalidOperationException();
        Boundary();
        List<Guid> keep=[];
        foreach(var entry in folder.GetFileSystemInfos())
        {
            if(entry.Name=="session.lock") continue;
            if(entry is not FileInfo file || file.Extension is not (".tmp" or ".rpe") ||
                !Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name),"N",out var id))
                throw new IOException("Unexpected entry");
            Verify(file,false);
            if(file.Extension==".tmp") { file.Delete();continue; }
            try
            {
                if(Open(id).Header.Expires<=now()) { Delete(id);continue; }
            }
            catch(Exception ex) when(Damaged(ex)) { /* Show as unreadable, allow explicit removal. */ }
            keep.Add(id);
        }
        return keep.OrderByDescending(Created).ToArray();
    }
    internal DateTime Created(Guid id)=>File.GetCreationTime(FileName(id));
    internal Guid Save(PersonalTrial trial)
    {
        if(inspectOnly) throw new InvalidOperationException();
        if(fixture!=trial.Fixture) throw new InvalidDataException("Source mismatch");
        var original=trial.Analyze();
        Boundary();
        var id=Guid.NewGuid();
        if(original.Trace.Length==0) throw new InvalidDataException("Empty trial");
        var clear=Samples.Encode(new TrialEnvelope(Header(id,now(),trial),trial));
        byte[] cipher;
        try { cipher=ProtectedData.Protect(clear,null,DataProtectionScope.CurrentUser); }
        finally { CryptographicOperations.ZeroMemory(clear); }
        if(cipher.Length>8_000_000) throw new InvalidDataException("Trial size");
        string scratch=FileName(id,".tmp");
        bool pending=false;
        try
        {
            using(var file=new FileStream(scratch,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                pending=true;
                file.Write(cipher);
                file.Flush(true);
            }
            var decoded=Open(id,".tmp");
            var replay=decoded.Trial.Analyze();
            if(!decoded.Trial.Frames.SequenceEqual(trial.Frames) || decoded.Trial.Labels.Answer!=trial.Labels.Answer ||
                !(decoded.Trial.Bounds??[]).SequenceEqual(trial.Bounds??[]) ||
                decoded.Trial.Skipped!=trial.Skipped || !decoded.Trial.Labels.Cues.SequenceEqual(trial.Labels.Cues) ||
                decoded.Trial.Labels.End!=trial.Labels.End || replay.Kept!=original.Kept ||
                !replay.Trace.SequenceEqual(original.Trace) || !replay.Windows.SequenceEqual(original.Windows) ||
                decoded.Header.Expires<=now()) throw new InvalidDataException("Replay mismatch");
            File.Move(scratch,FileName(id),false);
            pending=false;
            return id;
        }
        finally
        {
            if(pending) { Boundary();Verify(new FileInfo(scratch),false);File.Delete(scratch); }
        }
    }
    internal void Delete(Guid id)
    {
        if(inspectOnly) throw new InvalidOperationException();
        Boundary();
        var file=new FileInfo(FileName(id));
        Verify(file,false);
        file.Delete();
        file.Refresh();
        if(file.Exists) throw new IOException("Deletion incomplete");
    }
}
