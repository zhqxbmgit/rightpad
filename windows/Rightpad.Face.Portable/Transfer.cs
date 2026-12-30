using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Rightpad.Face.Portable;

public sealed record SourceVersion(Family Family,Guid Id,DateTime CreatedUtc,bool Current);

// Only the two fixed legacy formats. No directory enumeration or creation on
// the source side, no DPAPI data in the copy, no fallback to another account.
internal sealed partial class ProtectedSource : IDisposable
{
    private sealed record Chunk(SourceVersion Version, long Offset, int Length, byte[] Hash);
    private readonly FileStream source;
    private readonly List<Chunk> chunks = [];
    private readonly Family family;
    internal readonly string Stamp;
    internal SourceVersion[] Versions => chunks.Select(c=>c.Version).ToArray();

    internal ProtectedSource(Family f)
    {
        family=f;
        bool tcn=f==Family.Tcn;
        _=LocalStore.Kind(f);
        string directory=SourceDirectory(f);
        string path=Path.Combine(directory,tcn ? "tcn.rpt" : "models.rpe");
        Demand(Path.IsPathFullyQualified(path));
        NoLinks(path);
        using var user=WindowsIdentity.GetCurrent();
        void OwnerOnly(FileSystemSecurity acl)
        {
            var rules=acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
            Demand(user.User!=null && user.User.Equals(acl.GetOwner(typeof(SecurityIdentifier))) && rules.Length>0 &&
                rules.All(r=>r.AccessControlType==AccessControlType.Allow && user.User.Equals(r.IdentityReference)));
        }
        var dir=new DirectoryInfo(directory).GetAccessControl();
        Demand(dir.AreAccessRulesProtected);
        OwnerOnly(dir);
        OwnerOnly(new FileInfo(path).GetAccessControl());
        source=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        try
        {
            using var stream=new BinaryReader(source,Encoding.UTF8,true);
            int max=tcn ? Frozen.Maximum+4096 : 269999;
            Demand(source.Length>40 && source.Length<=(tcn ? 64*max+16040 : 18_000_000) &&
                stream.ReadUInt32()==(tcn ? 0x31544352u : 0x31455052u));
            int n=stream.ReadInt32();
            Demand(n is >0 and <=16000 && n<=source.Length-source.Position);
            var cipher=stream.ReadBytes(n);
            if(tcn) Demand(SHA256.HashData(cipher).AsSpan().SequenceEqual(stream.ReadBytes(32)));
            var header=Unseal(cipher,"index");
            try
            {
                using var meta=new BinaryReader(new MemoryStream(header,false));
                Guid active=new(meta.ReadBytes(16));
                int count=meta.ReadInt32();
                Demand(count is >=0 and <=64 && (tcn || count>0) && header.Length==20+60*count);
                for(int i=0;i<count;i++)
                {
                    Guid id=new(meta.ReadBytes(16));
                    long ticks=meta.ReadInt64();
                    int length=meta.ReadInt32();
                    byte[] hash=meta.ReadBytes(32);
                    Demand(id!=Guid.Empty && !chunks.Any(c=>c.Version.Id==id) && ticks>0 &&
                        ticks<=DateTime.MaxValue.Ticks && hash.Length==32 && length>(tcn?2048:1024) &&
                        length<=max && length<=source.Length-source.Position);
                    chunks.Add(new(new(f,id,new(ticks,DateTimeKind.Utc),id==active),source.Position,length,hash));
                    source.Position+=length;
                }
                Demand(source.Position==source.Length && (active==Guid.Empty || chunks.Any(x=>x.Version.Current)));
                source.Position=0;
                Stamp=Convert.ToHexString(SHA256.HashData(source));
            }
            finally { CryptographicOperations.ZeroMemory(header); }
        }
        catch { source.Dispose(); throw; }
    }

    private byte[] Unseal(byte[] data,string binding)
    {
        string prefix=family==Family.Tcn ? "Rightpad.TCN.1|" : "Rightpad.Eyes.1|";
        return ProtectedData.Unprotect(data,Encoding.UTF8.GetBytes(prefix+SourceRole+"|"+binding),DataProtectionScope.CurrentUser);
    }

    internal void WithVersion(Guid id, Action<ModelInfo,byte[]> consume)
    {
        var c=chunks.Single(x=>x.Version.Id==id);
        var cipher=new byte[c.Length];
        source.Position=c.Offset;
        source.ReadExactly(cipher);
        Demand(SHA256.HashData(cipher).AsSpan().SequenceEqual(c.Hash));
        string contract=LocalStore.ContractId(family);
        string binding=family==Family.Tcn ? contract+"|"+id.ToString("N") : contract+id;
        byte[] bytes=Unseal(cipher,binding);
        try
        {
            var info=new ModelInfo(family,id,c.Version.CreatedUtc,contract,Disk.Digest(bytes),null,[],
                "original-vault-no-retained-samples");
            consume(info,bytes);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public void Dispose()=>source.Dispose();
}

public sealed partial class LocalStore
{
    public sealed class ExportSelection
    {
        internal readonly Family Family;
        internal readonly string Stamp;
        private readonly SourceVersion[] versions;
        public SourceVersion[] Versions => versions.ToArray();
        internal ExportSelection(Family family)
        {
            using var source=new ProtectedSource(family);
            Family=family;
            Stamp=source.Stamp;
            versions=source.Versions;
        }
    }

    // Must be called explicitly by a host granted read access to this family.
    public static ExportSelection PreviewOriginal(Family family)=>new(family);

    // Export into a NEW, separate directory. A selection is copied only when
    // explicitly included and active in the source. No in-place merge.
    public void Export(IReadOnlyList<(ExportSelection Source, Guid[] Versions)> requests,
        CancellationToken stop = default) => WriteExport(requests,false,stop);

    internal void WriteExport(IReadOnlyList<(ExportSelection Source, Guid[] Versions)> requests,
        bool includeCheck, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var jobs=requests.Select(r=>(r.Source,Ids:r.Versions.ToArray())).ToArray();
        Demand(jobs.Length is 1 or 2 && jobs.Select(x=>x.Source.Family).Distinct().Count()==jobs.Length);
        foreach(var (selection,ids) in jobs)
            Demand(ids.Length is >=1 and <=64 && ids.Distinct().Count()==ids.Length &&
                ids.All(id=>selection.Versions.Any(v=>v.Id==id)), "Select explicit original versions");
        NoLinks(Root);
        if(Path.Exists(Root)) throw new IOException("Choose a new folder");
        var parent=Path.GetDirectoryName(Root)!;
        Disk.Folder(parent);
        string staging=Path.Combine(parent,Guid.NewGuid().ToString("N")+".pending");
        Demand(!Path.Exists(staging));
        CreatePrivate(staging);
        var next=new LocalStore(staging);
        try
        {
            foreach(var (selection,ids) in jobs)
            {
                using var source=new ProtectedSource(selection.Family);
                Demand(source.Stamp==selection.Stamp,"Source changed since selection");
                foreach(var id in ids)
                {
                    stop.ThrowIfCancellationRequested();
                    source.WithVersion(id,(info,bytes)=>next.AddModel(info,bytes,stop));
                }
                var current=source.Versions.SingleOrDefault(v=>v.Current && ids.Contains(v.Id));
                if(current!=null) next.PreviewChange(selection.Family,current.Id).Confirm(stop);
                next.VerifyOriginal(selection,ids);
            }
            if(includeCheck)
            {
                next.RecordForBackup(next.CheckBackup(stop),true,stop);
                CurrentPair.CheckCopy(next);
            }
            stop.ThrowIfCancellationRequested();
            NoLinks(Root);
            Directory.Move(staging,Root);
        }
        catch
        {
            // Only this job's known output files, never the source or destination.
            foreach(var (selection,ids) in jobs)
            {
                var directory=next.Models(selection.Family);
                NoLinks(directory);
                foreach(var id in ids)
                {
                    string path=Name(directory,id);
                    NoLinks(path);
                    if(!Directory.Exists(path)) continue;
                    File.Delete(Path.Combine(path,"weights.rpm"));
                    File.Delete(Path.Combine(path,"model.json"));
                    Directory.Delete(path);
                }
                if(Directory.Exists(directory)) { File.Delete(next.Selection(selection.Family)); Directory.Delete(directory); }
            }
            var models=Path.Combine(staging,"models");
            if(Directory.Exists(models)) Directory.Delete(models);
            if(includeCheck) File.Delete(next.BackupFile);
            Directory.Delete(staging);
            throw;
        }
    }

    // Protect the staging directory from its first write. The portable data
    // itself contains no machine keys or SIDs. Do not change existing ACLs.
    internal static void CreatePrivate(string path)
    {
        NoLinks(path);
        Demand(!Path.Exists(path),"Choose a new directory");
        using var identity=WindowsIdentity.GetCurrent();
        var user=identity.User ?? throw new UnauthorizedAccessException();
        var acl=new DirectorySecurity();
        acl.SetOwner(user);
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new FileSystemAccessRule(user,FileSystemRights.FullControl,
            InheritanceFlags.ObjectInherit|InheritanceFlags.ContainerInherit,PropagationFlags.None,
            AccessControlType.Allow));
        new DirectoryInfo(path).Create(acl);
        CheckPrivate(path);
    }

    internal static void CheckPrivate(string path)
    {
        NoLinks(path);
        using var user=WindowsIdentity.GetCurrent();
        var acl=new DirectoryInfo(path).GetAccessControl();
        var access=acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        Demand(user.User!=null && user.User.Equals(acl.GetOwner(typeof(SecurityIdentifier))) &&
            acl.AreAccessRulesProtected && access.Length>0 && access.All(r=>
                user.User.Equals(r.IdentityReference) && r.AccessControlType==AccessControlType.Allow &&
                r.InheritanceFlags.HasFlag(InheritanceFlags.ObjectInherit|InheritanceFlags.ContainerInherit)));
    }

    // Can be invoked again in a cold process on the original machine only.
    public void VerifyOriginal(ExportSelection selection, Guid[] ids)
    {
        Demand(ids.Length is >0 and <=64 && ids.Distinct().Count()==ids.Length);
        using var source=new ProtectedSource(selection.Family);
        Demand(source.Stamp==selection.Stamp,"Original has changed");
        foreach(var id in ids)
        {
            source.WithVersion(id,(info,bytes)=>
            {
                using var original=new CpuReplay(info,bytes);
                using var restored=OpenVersion(selection.Family,id);
                Demand(Disk.Encode(info).AsSpan().SequenceEqual(Disk.Encode(restored.Info)));
                EqualPredictions(original,restored);
            });
        }
        var chosen=selection.Versions.SingleOrDefault(v=>v.Current && ids.Contains(v.Id));
        if(chosen==null) Demand(!Path.Exists(Selection(selection.Family)));
        else { using var current=OpenCurrent(selection.Family); Demand(current.Info.Id==chosen.Id); }
    }
}
