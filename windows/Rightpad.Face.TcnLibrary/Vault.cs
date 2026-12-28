using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

// The index and each graph pair are separately sealed. A broken version can be
// explicitly replaced by a different one without loading the broken graph.
// The complete selection and all versions change in ONE same-volume rename.
internal sealed partial class Vault
{
    private const int Limit = 64;
    private const string FileName = "tcn.rpt";
    private const uint Magic = 0x31544352; // RCT1
    private const int BlobLimit = Frozen.Maximum + 4096;
    private sealed record Entry(Guid Id, long Created, byte[] Digest, byte[] Cipher);
    private sealed record State(Guid Current, List<Entry> Items, byte[] Stamp);
    internal readonly record struct Version(Guid Id, DateTime When, bool Current)
    {
        internal string Caption => $"{When:yyyy-MM-dd  HH:mm:ss}   ·   {Id.ToString("N")[..6]}";
    }

    private readonly string directory, file;
    private readonly Host ownerSession;
    private byte[]? shown;
    private readonly SecurityIdentifier owner;
    private static void Check(bool ok)
    {
        if (!ok) throw new InvalidDataException("Model store");
    }

    internal Vault()
    {
        ownerSession = Host.Current;
        Check(Host.Mode is Use.Train or Use.Lamps or Use.Manage);
        using var identity = WindowsIdentity.GetCurrent();
        owner = identity.User ?? throw new UnauthorizedAccessException();
        directory = Host.Store;
        Check(Path.IsPathFullyQualified(directory) && Path.GetPathRoot(directory) == @"C:\");
        file = Path.Combine(directory,FileName);
    }

    private void Require(Use purpose) => Check(ownerSession == Host.Current && ownerSession.Purpose == purpose);
    private static byte[] Purpose(string content) => Encoding.UTF8.GetBytes("Rightpad.TCN.1|" +
        (Host.Claimed ? "local" : "generated") + "|" + content);
    private static string Binding(Guid id) => Frozen.ContractId + "|" + id.ToString("N");
    private static byte[] Seal(byte[] bytes,string content) =>
        ProtectedData.Protect(bytes,Purpose(content),DataProtectionScope.CurrentUser);
    private static byte[] Open(byte[] bytes,string content) =>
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
        Check(ownerSession == Host.Current && (!create || ownerSession.Purpose is Use.Train or Use.Manage));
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
        if (!Ready(false) || !File.Exists(file)) return new(Guid.Empty,[],[]);
        return Decode(file);
    }

    private State Decode(string path)
    {
        Restricted(new FileInfo(path));
        using var input = File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        using var stream = new BinaryReader(input);
        Check(input.Length is > 40 and <= (Limit * BlobLimit + 16040) && stream.ReadUInt32() == Magic);
        int size = stream.ReadInt32();
        Check(size is > 0 and <= 16000 && size <= input.Length-input.Position-32);
        // Check every byte of the stored envelope, including its framing,
        // independently of whether the OS can still unprotect the contents.
        byte[] cipher = stream.ReadBytes(size);
        Check(SHA256.HashData(cipher).AsSpan().SequenceEqual(stream.ReadBytes(32)));
        byte[] header = Open(cipher,"index");
        try
        {
            using var meta = new BinaryReader(new MemoryStream(header,false));
            var active = new Guid(meta.ReadBytes(16));
            int count = meta.ReadInt32();
            Check(count is >= 0 and <= Limit && header.Length == 20+60*count);
            List<Entry> items = [];
            for (int i=0; i<count; i++)
            {
                var id = new Guid(meta.ReadBytes(16));
                long ticks = meta.ReadInt64();
                int length = meta.ReadInt32();
                byte[] digest = meta.ReadBytes(32);
                Check(id != Guid.Empty && !items.Any(e => e.Id==id) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks &&
                    digest.Length == 32 && length is > 2048 and <= BlobLimit && length <= input.Length-input.Position);
                items.Add(new(id,ticks,digest,stream.ReadBytes(length)));
            }
            Check(input.Position == input.Length && (active==Guid.Empty || items.Any(e=>e.Id==active)));
            input.Position = 0;
            return new(active,items,SHA256.HashData(input));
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

    private static Entry Pack(Frozen pair)
    {
        Guid id = Guid.NewGuid();
        var blob = pair.Seal(data => Seal(data,Binding(id)));
        return new(id,DateTime.UtcNow.Ticks,SHA256.HashData(blob),blob);
    }

    private static Network Load(Entry entry)
    {
        Check(SHA256.HashData(entry.Cipher).AsSpan().SequenceEqual(entry.Digest));
        byte[] plain = Open(entry.Cipher,Binding(entry.Id));
        try
        {
            var model = Frozen.Restore(plain);
            try { model.Probe(); return model; }
            catch { model.Dispose(); throw; }
        }
        finally { CryptographicOperations.ZeroMemory(plain); }
    }

    private static Version Describe(Entry e, Guid current) =>
        new(e.Id, new DateTime(e.Created,DateTimeKind.Utc).ToLocalTime(), e.Id == current);

    internal Version[] List()
    {
        Require(Use.Manage);
        var state = Read();
        shown = state.Stamp;
        return state.Items.Select(e => Describe(e,state.Current)).ToArray();
    }

    // Asking to retain the model can read the current TCN selection. No directory
    // is created, even on first use, until the second, explicit confirmation.
    internal Version? PreviewSave()
    {
        Require(Use.Train);
        var state = Read();
        Check(state.Items.Count < Limit);
        shown = state.Stamp;
        return state.Current == Guid.Empty ? null :
            Describe(state.Items.Single(e => e.Id == state.Current),state.Current);
    }

    internal (Network Model, Version Version) Current()
    {
        Require(Use.Lamps);
        var state = Read();
        var entry = state.Items.Single(e => e.Id == state.Current);
        return (Load(entry), Describe(entry,state.Current));
    }

    // Consume exactly one snapshot. A second click, an outdated page, or a
    // modification since the confirmation page was prepared cannot publish.
    private State Confirmed(Use purpose)
    {
        Require(purpose);
        var expected = Interlocked.Exchange(ref shown,null);
        var state = Read();
        Check(expected != null && state.Stamp.AsSpan().SequenceEqual(expected));
        return state;
    }

    private void Commit(State state, Guid verify, CancellationToken stop = default)
    {
        stop.ThrowIfCancellationRequested();
        Check(Ready(true));
        string next = Path.Combine(directory,Guid.NewGuid().ToString("N")+".pending");
        bool staged = false;
        try
        {
            using (var stream = File.Open(next,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                staged = true;
                using var writer = new BinaryWriter(stream,Encoding.UTF8,true);
                byte[] header = Index(state);
                writer.Write(Magic);
                writer.Write(header.Length);
                writer.Write(header);
                writer.Write(SHA256.HashData(header));
                foreach (var e in state.Items) writer.Write(e.Cipher);
                writer.Flush();
                stream.Flush(true);
            }
            var check = Decode(next);
            Check(check.Current == state.Current && check.Items.Count == state.Items.Count &&
                check.Items.Zip(state.Items).All(x => x.First.Id == x.Second.Id && x.First.Created == x.Second.Created &&
                    x.First.Digest.AsSpan().SequenceEqual(x.Second.Digest) &&
                    x.First.Cipher.AsSpan().SequenceEqual(x.Second.Cipher)));
            if (verify != Guid.Empty) Load(check.Items.Single(e=>e.Id==verify)).Dispose();
#if TCN_FIXTURE
            BeforePublish?.Invoke(next);
#endif
            Check(Read().Stamp.AsSpan().SequenceEqual(state.Stamp));
            using (var input = File.OpenRead(next))
                Check(SHA256.HashData(input).AsSpan().SequenceEqual(check.Stamp));
            stop.ThrowIfCancellationRequested();
            File.Move(next,file,true);
            staged = false;
        }
        finally { if (staged) File.Delete(next); }
    }

    internal Version Save(Frozen candidate, CancellationToken stop)
    {
        var state = Confirmed(Use.Train);
        Check(state.Items.Count < Limit);
        var record = Pack(candidate);
        state.Items.Insert(0,record);
        Commit(state with { Current=record.Id },record.Id,stop);
        return Describe(record,record.Id);
    }

    internal void Choose(Guid target)
    {
        var state = Confirmed(Use.Manage);
        Check(target != Guid.Empty && state.Current != target && state.Items.Any(e=>e.Id==target));
        Commit(state with { Current=target },target);
    }

    internal void Delete(Guid target)
    {
        var state = Confirmed(Use.Manage);
        Check(target != Guid.Empty && state.Items.RemoveAll(e=>e.Id==target)==1);
        Commit(state with { Current=state.Current==target ? Guid.Empty : state.Current },Guid.Empty);
    }
}
