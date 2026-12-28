using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal sealed record ConstructedIndex(int Version,Guid Id,string Source,string Purpose,int Day,int Expires,
    long Frequency,string Units,string Layout,string Algorithm,string Rule,int Count,string Raw,string Labels,string Derived);
internal sealed record StoredTrial(Observation[] Input,Notes Labels,Pair[] Pairs);
internal enum WriteFault { None, Full, Interrupted, Corrupt, BeforePublish, CleanupBlocked }
internal sealed class SimulatedInterruption : IOException;

// Constructed measurements only. Single owner. No external import.
internal sealed class ConstructedStore
{
    private static readonly string[] Files=["measurements.json","notes.json","pairs.json","index.json"];
    private readonly string root;
    internal int Day { get; set; }=1;
    internal WriteFault Fault;
    internal Guid? NextId;
    internal ConstructedStore(string evidence)
    {
        if (!Path.IsPathFullyQualified(evidence) ||
            !evidence.EndsWith(Path.Combine("evidence","management"),StringComparison.Ordinal) ||
            Directory.EnumerateFileSystemEntries(evidence).Any()) throw new IOException("New management task required");
        CheckFolder(evidence);
        root=Path.Combine(evidence,"constructed-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
    }
    // The demo supplies an already private, exclusively leased directory.
    internal ConstructedStore(DirectoryInfo demo,int day)
    {
        if (demo.Name!="Constructed-v1" || demo.Parent?.Name!="Rightpad.Face.Personal" || day<1)
            throw new IOException("Wrong constructed area");
        CheckFolder(demo.FullName);
        root=demo.FullName;
        Day=day;
    }
    private static void CheckFolder(string path)
    {
        if ((File.GetAttributes(path)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=FileAttributes.Directory)
            throw new IOException("Unsafe test directory");
    }
    private string Location(Guid id,string prefix)
    {
        CheckFolder(root);
        return Path.Combine(root,prefix+id.ToString("N"));
    }
    internal string Saved(Guid id) => Location(id,"saved-");
    internal bool Pending(Guid id) => Directory.Exists(Location(id,"pending-"));
    internal string[] Inspect(Guid id) => Inventory(Saved(id));
    internal bool Empty => !Directory.EnumerateFileSystemEntries(root).Any();
    internal void Finish() { CheckFolder(root); Directory.Delete(root,false); }

    private static string[] Inventory(string path)
    {
        CheckFolder(path);
        var names=new List<string>();
        foreach(var item in Directory.EnumerateFileSystemEntries(path))
        {
            string name=Path.GetFileName(item);
            if (!Files.Contains(name) || (File.GetAttributes(item)&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new IOException("Unexpected entry; removal refused");
            names.Add(name);
        }
        return names.Order().ToArray();
    }
    // No recursion. An open file or an unexpected entry must surface as a
    // failure, not as successful deletion. Pending removals cannot be loaded.
    private static void RemoveBundle(string path)
    {
        var names=Inventory(path);
        List<string> failed=[];
        foreach(string file in names)
        {
            try { File.Delete(Path.Combine(path,file)); }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException) { failed.Add(file); }
        }
        if (failed.Count!=0) throw new IOException("Pending removal: "+string.Join(",",failed));
        Directory.Delete(path,false);
    }
    internal void Delete(Guid id)
    {
        string saved=Saved(id),deleting=Location(id,"removing-");
        if (Directory.Exists(saved))
        {
            Inventory(saved);
            Directory.Move(saved,deleting);
        }
        if (Directory.Exists(deleting)) RemoveBundle(deleting);
    }
    // Unpublished transactions are discarded even when all four files exist.
    internal void Recover()
    {
        CheckFolder(root);
        foreach(string path in Directory.GetDirectories(root))
        {
            string name=Path.GetFileName(path);
            if (name.Split('-') is not [var kind,var token] || !Guid.TryParseExact(token,"N",out var id) ||
                name!=kind+"-"+id.ToString("N")) throw new IOException("Unknown test entry");
            CheckFolder(path);
            if (kind is "pending" or "removing") RemoveBundle(path);
            else if (kind!="saved") throw new IOException("Unexpected transaction state");
        }
    }

    private ConstructedIndex Meta(Guid id,int day,int count,byte[] raw,byte[] labels,byte[] derived) =>
        new(1,id,"constructed","offline-comparison-only",day,checked(day+1),Stopwatch.Frequency,
            Samples.Units,Samples.Layout,Samples.Methods+"+P2-r4",Pairing.Rule,count,
            Samples.Hash(raw),Samples.Hash(labels),Samples.Hash(derived));

    internal Guid Commit(ManagedObservation session)
    {
        var (rows,notes)=session.TakeForStorage();
        Pairing.Validate(rows,notes);
        var id=NextId??Guid.NewGuid();
        NextId=null;
        string pending=Location(id,"pending-"),dest=Saved(id);
        if (Directory.Exists(pending) || Directory.Exists(dest) || Directory.Exists(Location(id,"removing-")))
            throw new IOException("Session collision");
        byte[] raw=Samples.Encode(rows),labels=Samples.Encode(notes),
            derived=Samples.Encode(Pairing.Match(Pairing.Scan(rows),notes));
        var meta=Meta(id,Day,rows.Length,raw,labels,derived);
        void Write(int file,byte[] data)
        {
            using var stream=new FileStream(Path.Combine(pending,Files[file]),FileMode.CreateNew,FileAccess.Write,FileShare.None);
            if (file==0 && Fault==WriteFault.Full)
            {
                stream.Write(data.AsSpan(0,128));
                throw new IOException("Simulated capacity failure");
            }
            stream.Write(data);
            stream.Flush(true);
        }
        Directory.CreateDirectory(pending);
        try
        {
            CheckFolder(pending);
            Write(0,raw);
            Write(1,labels);
            Write(2,derived);
            Write(3,Samples.Encode(meta));
            if (Fault==WriteFault.Interrupted) throw new SimulatedInterruption();
            if (Fault==WriteFault.Corrupt) File.AppendAllText(Path.Combine(pending,Files[0])," ");
            var verified=ReadBundle(pending,id);
            if (!verified.Input.SequenceEqual(rows) || !Samples.Encode(verified.Labels).SequenceEqual(labels))
                throw new InvalidDataException("Readback mismatch");
            if (Fault is WriteFault.BeforePublish or WriteFault.CleanupBlocked)
                throw new IOException("Simulated publish failure");
            Directory.Move(pending,dest);
            return id;
        }
        catch(SimulatedInterruption) { throw; } // exercise the next recovery pass
        catch
        {
            if (Fault==WriteFault.CleanupBlocked) throw new IOException("Pending cleanup of unpublished bundle");
            RemoveBundle(pending);
            throw;
        }
    }

    internal void PurgeExpired(Guid id)
    {
        var path=Saved(id);
        if (Inventory(path).Length!=Files.Length) throw new InvalidDataException("Incomplete bundle");
        var info=Samples.Decode<ConstructedIndex>(Samples.Read(path,Files[3],4096));
        if (info.Day<1 || info.Expires>Day || info.Expires!=(long)info.Day+1 ||
            info!=Meta(id,info.Day,info.Count,Samples.Read(path,Files[0],8_000_000),
                Samples.Read(path,Files[1],8192),Samples.Read(path,Files[2],16384)))
            throw new InvalidDataException("Not a verified expired test bundle");
        Delete(id);
    }
    private StoredTrial ReadBundle(string path,Guid id)
    {
        if (Inventory(path).Length!=Files.Length) throw new InvalidDataException("Incomplete bundle");
        var info=Samples.Decode<ConstructedIndex>(Samples.Read(path,Files[3],4096));
        if (info.Day<1 || info.Day>Day || info.Expires<=Day || info.Expires!=(long)info.Day+1)
            throw new InvalidDataException("Expired or invalid retention");
        byte[] raw=Samples.Read(path,Files[0],8_000_000),labels=Samples.Read(path,Files[1],8192),
            derived=Samples.Read(path,Files[2],16384);
        if (info!=Meta(id,info.Day,info.Count,raw,labels,derived))
            throw new InvalidDataException("Incompatible or damaged bundle");
        var rows=Samples.Decode<Observation[]>(raw);
        if (info.Count!=rows.Length || !Samples.Encode(rows).SequenceEqual(raw))
            throw new InvalidDataException("Measurement layout");
        Samples.Validate([new Recording(1,rows.Select(o=>o.Frame).ToArray())]);
        var spans=Pairing.Scan(rows);
        var notes=Samples.Decode<Notes>(labels);
        Pairing.Validate(rows,notes);
        var pairs=Pairing.Match(spans,notes);
        if (!Samples.Encode(pairs).SequenceEqual(derived)) throw new InvalidDataException("Derived labels disagree");
        return new(rows,notes,pairs);
    }
    internal StoredTrial Read(Guid id) => ReadBundle(Saved(id),id);
}
