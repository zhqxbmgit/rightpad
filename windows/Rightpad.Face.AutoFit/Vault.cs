using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.PersonalFit;

// The index and each graph are separately sealed. A broken graph can be
// explicitly replaced by a different one without loading the broken graph.
// The complete selection and all versions change in ONE same-volume rename.
internal sealed class Vault
{
    private const int Limit = 64;
    private const string FileName = "models.rpe";
    private const string ContractId = "v1|RTX4080SUPER|CPU-1.32.0|3840x2160|parity-0.0002|screened|lights|"
        + PersonalModel.Format + "|" + PersonalModel.Classes + "|" + PersonalModel.Policy + "|" + EyeCrop.Version;
    private sealed record Entry(Guid Id, long Created, byte[] Digest, byte[] Cipher);
    private sealed record State(Guid Current, List<Entry> Items);
    internal readonly record struct Version(Guid Id, DateTime When, bool Current)
    {
        internal string Caption => $"{When:yyyy-MM-dd  HH:mm:ss}   ·   {Id.ToString("N")[..6]}";
    }

    private readonly string directory, file;
    private readonly bool generated;
    private readonly SecurityIdentifier owner;
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("Model store");
    }

    private Vault(string baseDir, bool generated)
    {
        this.generated = generated;
        using var identity = WindowsIdentity.GetCurrent();
        owner = identity.User ?? throw new UnauthorizedAccessException();
        Check(Path.IsPathFullyQualified(baseDir) && Path.GetPathRoot(baseDir) == @"C:\");
        directory = Path.Combine(baseDir, generated ? "generated-vault" : "Rightpad.EyeModels");
        file = Path.Combine(directory,FileName);
    }

    internal static Vault Local()
    {
        Check(Host.Claimed && Host.Mode is Use.Train or Use.Lamps or Use.Manage);
        return new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),false);
    }

    internal static Vault Fixture()
    {
        Check(!Host.Claimed && Host.Here == Path.Combine(Host.TaskPath,"candidate","check") &&
            !Path.Exists(Path.Combine(Host.Here,"TinyVideo.exe")));
        return new(Path.Combine(Host.TaskPath,"scratch"),true);
    }
    internal string FixturePath => !Host.Claimed && generated ? file : throw new InvalidOperationException();

    private byte[] Purpose(string content) => Encoding.UTF8.GetBytes("Rightpad.Eyes.1|" +
        (generated ? "generated" : "local") + "|" + content);
    private byte[] Seal(byte[] bytes,string content) =>
        ProtectedData.Protect(bytes,Purpose(content),DataProtectionScope.CurrentUser);
    private byte[] Open(byte[] bytes,string content) =>
        ProtectedData.Unprotect(bytes,Purpose(content),DataProtectionScope.CurrentUser);

    private void Restricted(FileSystemInfo info)
    {
        info.Refresh();
        Check(info.Exists && (info.Attributes & FileAttributes.ReparsePoint)==0);
        FileSystemSecurity rules = info is DirectoryInfo d ? d.GetAccessControl() : ((FileInfo)info).GetAccessControl();
        var access = rules.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        Check(owner.Equals(rules.GetOwner(typeof(SecurityIdentifier))) && access.Length > 0 &&
            access.All(r => r.IdentityReference.Equals(owner) && r.AccessControlType == AccessControlType.Allow) &&
            (info is not DirectoryInfo || rules.AreAccessRulesProtected));
    }

    private bool Ready(bool create)
    {
        Check(generated != Host.Claimed);
        var d = new DirectoryInfo(directory);
        for (var p = d.Parent; p != null; p = p.Parent)
            Check(p.Exists && (p.Attributes & FileAttributes.ReparsePoint)==0);
        if (!d.Exists)
        {
            if (!create) { Check(!Path.Exists(directory)); return false; }
            var rules = new DirectorySecurity();
            rules.SetOwner(owner);
            rules.SetAccessRuleProtection(true,false);
            rules.AddAccessRule(new FileSystemAccessRule(owner,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None,AccessControlType.Allow));
            d.Create(rules);
        }
        Restricted(d);
        foreach (var item in d.EnumerateFileSystemInfos())
        {
            Check(item is FileInfo);
            Restricted(item);
            if (item.Name == FileName) continue;
            // A power loss may leave the encrypted staging file behind.
            // It can never become current. Clean it on the next authorised
            // mutation only, not in the read-only CPU preview path.
            Check(item.Name.Length==40 && item.Name.EndsWith(".pending",StringComparison.Ordinal) &&
                Guid.TryParseExact(item.Name[..32],"N",out _));
            if (create) File.Delete(item.FullName);
        }
        return true;
    }

    private State Read()
    {
        if (!Ready(false) || !File.Exists(file)) return new(Guid.Empty,[]);
        return Decode(file);
    }

    private State Decode(string path)
    {
        Restricted(new FileInfo(path));
        using var input = File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var stream = new BinaryReader(input);
        Check(input.Length is > 20 and <= 18_000_000 && stream.ReadUInt32() == 0x31455052);
        int size = stream.ReadInt32();
        Check(size is > 0 and <= 16000 && size <= input.Length-input.Position);
        byte[] header = Open(stream.ReadBytes(size),"index");
        try
        {
            using var meta = new BinaryReader(new MemoryStream(header,false));
            var active = new Guid(meta.ReadBytes(16));
            int count = meta.ReadInt32();
            Check(count is > 0 and <= Limit && header.Length == 20+60*count);
            List<Entry> items = [];
            for (int i=0; i<count; i++)
            {
                var id = new Guid(meta.ReadBytes(16));
                long ticks = meta.ReadInt64();
                int length = meta.ReadInt32();
                byte[] digest = meta.ReadBytes(32);
                Check(id != Guid.Empty && !items.Any(e => e.Id==id) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks &&
                    digest.Length == 32 && length is > 1024 and < 270000 && length <= input.Length-input.Position);
                items.Add(new(id,ticks,digest,stream.ReadBytes(length)));
            }
            Check(input.Position == input.Length && (active==Guid.Empty || items.Any(e=>e.Id==active)));
            return new(active,items);
        }
        finally { CryptographicOperations.ZeroMemory(header); }
    }

    private byte[] Index(State state)
    {
        byte[] header = new byte[20+60*state.Items.Count];
        try
        {
            using var meta = new BinaryWriter(new MemoryStream(header,true));
            meta.Write(state.Current.ToByteArray());
            meta.Write(state.Items.Count);
            foreach (var e in state.Items)
            {
                meta.Write(e.Id.ToByteArray());
                meta.Write(e.Created);
                meta.Write(e.Cipher.Length);
                meta.Write(e.Digest);
            }
            meta.Flush();
            return Seal(header,"index");
        }
        finally { CryptographicOperations.ZeroMemory(header); }
    }

    private Entry Pack(VerifiedGraph graph)
    {
        Check(graph.Bytes.Length is >= 1024 and <= 256000 && graph.Hash.Length == 32 &&
            SHA256.HashData(graph.Bytes).AsSpan().SequenceEqual(graph.Hash));
        Guid id = Guid.NewGuid();
        byte[] plain = new byte[32+graph.Bytes.Length];
        try
        {
            graph.Hash.CopyTo(plain,0);
            graph.Bytes.CopyTo(plain,32);
            var blob = Seal(plain,ContractId+id);
            return new(id,DateTime.UtcNow.Ticks,SHA256.HashData(blob),blob);
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    private PersonalModel Load(Entry entry)
    {
        Check(SHA256.HashData(entry.Cipher).AsSpan().SequenceEqual(entry.Digest));
        byte[] plain = Open(entry.Cipher,ContractId+entry.Id);
        try
        {
            Check(plain.Length is >= 1056 and <= 256032);
            using var graph = new VerifiedGraph(plain[32..],plain[..32]);
            var cpu = new PersonalModel(graph.Bytes,graph.Hash);
            try
            {
                var probe = new float[EyeCrop.Pair];
                for (int i=0; i<probe.Length; i++) probe[i] = (i%17-8)*.12f;
                _ = Decisions.Decide(cpu.Predict(probe));
                Check(cpu.Cleared);
                return cpu;
            }
            catch { cpu.Dispose(); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    internal Version[] List()
    {
        var state = Read();
        return state.Items.Select(e => new Version(e.Id,new DateTime(e.Created,DateTimeKind.Utc).ToLocalTime(),
            state.Current==e.Id)).ToArray();
    }

    internal PersonalModel Current()
    {
        Check(generated || Host.Mode == Use.Lamps);
        var state = Read();
        return Load(state.Items.Single(e => e.Id==state.Current));
    }

    // The legacy file has no training-method tag. Bind the comparison to
    // the exact current version shown on the welcome page, never to "latest".
    private Guid pinned;
    private byte[]? stamp;
    internal string Caption { get; private set; } = "";

    private byte[] FileDigest()
    {
        Restricted(new FileInfo(file));
        using var input=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);
        return SHA256.HashData(input);
    }

    internal PersonalModel OpenBaseline()
    {
        Check(pinned==Guid.Empty && (generated || Host.Mode==Use.Train));
        Check(Ready(false));
        var before=FileDigest();
        var state=Read();
        var current=state.Items.Single(e=>e.Id==state.Current);
        var model=Load(current);
        try
        {
            Check(FileDigest().AsSpan().SequenceEqual(before));
            stamp=before;
            pinned=current.Id;
            Caption=new Version(pinned,new DateTime(current.Created,DateTimeKind.Utc).ToLocalTime(),true).Caption;
            return model;
        }
        catch { model.Dispose(); throw; }
    }

    private void SameBase()
    {
        Check(pinned!=Guid.Empty && stamp!=null && Ready(false) && FileDigest().AsSpan().SequenceEqual(stamp));
    }

    private void Commit(State state, Guid verify, bool simulateFailure = false, bool comparing = false)
    {
        Check(generated || !simulateFailure);
        Check(Ready(true));
        if (state.Items.Count == 0) { File.Delete(file); return; }
        string next = Path.Combine(directory,Guid.NewGuid().ToString("N")+".pending");
        bool staged = false;
        try
        {
            using (var stream = File.Open(next,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                staged = true;
                using var writer = new BinaryWriter(stream,Encoding.UTF8,true);
                byte[] header = Index(state);
                writer.Write(0x31455052u);
                writer.Write(header.Length);
                writer.Write(header);
                foreach (var e in state.Items) writer.Write(e.Cipher);
                writer.Flush();
                stream.Flush(true);
            }
            var check = Decode(next);
            Check(check.Current == state.Current && check.Items.Count == state.Items.Count &&
                check.Items.Zip(state.Items).All(x => x.First.Id == x.Second.Id &&
                    x.First.Cipher.AsSpan().SequenceEqual(x.Second.Cipher)));
            if (verify != Guid.Empty) Load(check.Items.Single(e=>e.Id==verify)).Dispose();
            if (simulateFailure) throw new IOException("Simulated failure before publication");
            if (comparing)
            {
                Check(state.Items.Any(e=>e.Id==pinned) && verify!=pinned);
                SameBase();
            }
            File.Move(next,file,true);
            staged = false;
        }
        finally { if (staged) File.Delete(next); }
    }

    // Host holds the exclusive session lock through the last confirmation.
    internal Guid SaveNew(VerifiedGraph candidate,Method winner)
    {
        Check(winner is Method.Automatic or Method.Neighbours &&
            (generated || Host.Mode==Use.Train && Host.AllowSave));
        SameBase();
        var state=Read();
        Check(state.Current==pinned && state.Items.Count<Limit);
        var next=Pack(candidate);
        state.Items.Insert(0,next);
        Commit(state with {Current=next.Id},next.Id,comparing:true);
        stamp=null;
        return next.Id;
    }

    // Only a drawing fixture can create a library from scratch.
    internal Guid Save(VerifiedGraph candidate, bool simulateFailure = false)
    {
        Check(generated && !Host.Claimed);
        var state = Read();
        Check(state.Items.Count < Limit);
        var record = Pack(candidate);
        state.Items.Insert(0,record);
        Commit(state with { Current=record.Id },record.Id,simulateFailure);
        return record.Id;
    }

    internal void Choose(Guid target)
    {
        Check(generated || Host.Mode == Use.Manage);
        var state = Read();
        Check(target != Guid.Empty && state.Current != target && state.Items.Any(e=>e.Id==target));
        Commit(state with { Current=target },target);
    }

    internal void Delete(Guid target)
    {
        Check(generated || Host.Mode == Use.Manage);
        var state = Read();
        Check(target != Guid.Empty && state.Items.RemoveAll(e=>e.Id==target)==1);
        Commit(state with { Current=state.Current==target ? Guid.Empty : state.Current },Guid.Empty);
    }
}
