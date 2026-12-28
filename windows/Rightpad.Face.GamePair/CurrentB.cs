using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Rightpad.Face.Binocular;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.PersonalFit;

// PersonalModel consults this before allowing any profiling. Never enable
// profiling in this project, even during an offline check.
internal static class Host
{
    internal static bool Claimed => true;
}

// Read only the active entry in the existing v1 store. The legacy envelope
// has no method label. Bind to the previously confirmed save session as well.
internal static class CurrentB
{
    private const string ContractId="v1|RTX4080SUPER|CPU-1.32.0|3840x2160|parity-0.0002|screened|lights|"
        + PersonalModel.Format + "|" + PersonalModel.Classes + "|" + PersonalModel.Policy + "|" + EyeCrop.Version;
    private static readonly long Begin=new DateTimeOffset(2026,12,27,23,23,13,TimeSpan.FromHours(8)).UtcTicks;
    private static readonly long End=new DateTimeOffset(2026,12,27,23,30,33,TimeSpan.FromHours(8)).UtcTicks;

    private static byte[] Open(byte[] bytes,string part)=>ProtectedData.Unprotect(bytes,
        Encoding.UTF8.GetBytes("Rightpad.Eyes.1|local|"+part),DataProtectionScope.CurrentUser);

    private static void Verify(FileSystemInfo item,SecurityIdentifier owner)
    {
        Require(item.Exists && !item.Attributes.HasFlag(FileAttributes.ReparsePoint),"Model location");
        FileSystemSecurity rules=item is DirectoryInfo folder ? folder.GetAccessControl() :
            ((FileInfo)item).GetAccessControl();
        var list=rules.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        Require(owner.Equals(rules.GetOwner(typeof(SecurityIdentifier))) && list.Length>0 &&
            list.All(x=>x.IdentityReference.Equals(owner) && x.AccessControlType==AccessControlType.Allow) &&
            (item is not DirectoryInfo || rules.AreAccessRulesProtected),"Model ownership");
    }

    private static (Guid Id,long Offset,int Size,byte[] Digest) Select(byte[] meta,long total)
    {
        using var index=new BinaryReader(new MemoryStream(meta,false));
        var current=new Guid(index.ReadBytes(16));
        int n=index.ReadInt32();
        Require(current!=Guid.Empty && n is >0 and <=64 && meta.Length==20+n*60,"No current model");
        HashSet<Guid> seen=[];
        long at=0;
        (Guid Id,long Offset,int Size,byte[] Digest)? picked=null;
        for(int i=0;i<n;i++)
        {
            var id=new Guid(index.ReadBytes(16));
            long when=index.ReadInt64();
            int size=index.ReadInt32();
            byte[] digest=index.ReadBytes(32);
            Require(id!=Guid.Empty && seen.Add(id) && size is >1024 and <270000 && at+size<=total,"Model entry");
            if(id==current) {
                Require(when>=Begin && when<End,"Current version differs");
                picked=(id,at,size,digest);
            }
            at+=size;
        }
        Require(at==total,"Model size");
        return picked ?? throw new InvalidDataException("Active version missing");
    }

    internal static PersonalModel Read()
    {
        Require(GameCheck.PairWindow.Claimed && GameCheck.Vision.Granted,"No second stage");
        using var identity=WindowsIdentity.GetCurrent();
        var owner=identity.User ?? throw new InvalidDataException("No owner");
        var dir=new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Rightpad.EyeModels"));
        for(var p=dir.Parent;p!=null;p=p.Parent)
            Require(p.Exists && !p.Attributes.HasFlag(FileAttributes.ReparsePoint),"Model path");
        var file=new FileInfo(Path.Combine(dir.FullName,"models.rpe"));
        Verify(dir,owner);
        Verify(file,owner);
        using var input=File.Open(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var reader=new BinaryReader(input);
        Require(input.Length is >20 and <=18_000_000 && reader.ReadUInt32()==0x31455052,"Model format");
        int length=reader.ReadInt32();
        Require(length is >0 and <=16000 && length<=input.Length-input.Position,"Header size");
        byte[] header=Open(reader.ReadBytes(length),"index");
        try
        {
            var selected=Select(header,input.Length-input.Position);
            input.Position+=selected.Offset;
            byte[] sealedGraph=reader.ReadBytes(selected.Size);
            Require(SHA256.HashData(sealedGraph).AsSpan().SequenceEqual(selected.Digest),"Model digest");
            byte[] graph=Open(sealedGraph,ContractId+selected.Id);
            try
            {
                Require(graph.Length is >=1056 and <=256032,"Invalid graph");
                byte[] bytes=graph[32..],hash=graph[..32];
                try { return new PersonalModel(bytes,hash); }
                finally { CryptographicOperations.ZeroMemory(bytes); CryptographicOperations.ZeroMemory(hash); }
            }
            finally { CryptographicOperations.ZeroMemory(graph); }
        }
        finally { CryptographicOperations.ZeroMemory(header); }
    }

    internal static void Test()
    {
        var id=Guid.NewGuid();
        byte[] h=new byte[80];
        id.TryWriteBytes(h);BitConverter.TryWriteBytes(h.AsSpan(16),1);
        id.TryWriteBytes(h.AsSpan(20));BitConverter.TryWriteBytes(h.AsSpan(44),4096);
        bool Allowed(long ticks,int size=4096)
        {
            BitConverter.TryWriteBytes(h.AsSpan(36),ticks);
            try { return Select(h,size).Id==id; } catch (InvalidDataException) { return false; }
        }
        Require(!Allowed(Begin-1) && Allowed(Begin) && Allowed(End-1) && !Allowed(End) &&
            !Allowed(Begin,4095) && !Allowed(Begin,4097),"Version boundaries");
        Guid.NewGuid().TryWriteBytes(h);
        Require(!Allowed(Begin),"Wrong active version");
        try { using var unexpected=Read(); } catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Unapproved read");
    }
}
