namespace Rightpad.Face.Portable;

public sealed record ModelInfo(Family Family, Guid Id, DateTime CreatedUtc, string Contract,
    string PayloadSha256, Guid? Parent, Guid[] TrainingSessions, string Purpose);

public sealed record ModelRow(Family Family, Guid Id, DateTime? CreatedUtc, bool Current, bool Usable);
public sealed record LampStep(int Light, int Start, int Phase, double Rest, double Left, double Right, double Relax);

// This public surface never exposes graph bytes or an input device. Each replay
// starts a fresh cycle. Neither a score nor a lamp writes to the OS.
public sealed class CpuReplay : IDisposable
{
    private readonly Network? network;
    private readonly PersonalModel? legacy;
    private Cycle cycle = new();
    private Signals signals = new();
    private long previous, serial;
    public ModelInfo Info { get; }

    internal CpuReplay(ModelInfo info, byte[] data)
    {
        Info=info;
        Demand(info.Contract == LocalStore.ContractId(info.Family) && info.PayloadSha256 == Disk.Digest(data));
        try
        {
            if (info.Family == Family.Tcn)
            {
                network = Frozen.Restore(data);
                network.Probe();
            }
            else
            {
                Demand(data.Length is >= 1056 and <= 256032);
                byte[] bytes = data[32..];
                try { legacy = new PersonalModel(bytes, data[..32]); }
                finally { CryptographicOperations.ZeroMemory(bytes); }
                var probe = new float[EyeCrop.Pair];
                for (int i=0; i<probe.Length; i++) probe[i] = (i%17-8)*.12f;
                _ = Decisions.Decide(legacy.Predict(probe));
                Demand(legacy.Cleared);
            }
        }
        catch { Dispose(); throw; }
    }

    public void Reset()
    {
        previous=serial=0;
        network?.Cpu.Reset();
        cycle = new();
        signals = new();
    }

    // The original r4 Session already owns the lamp cycle. Give it only
    // observations from the current TCN, without running a second cycle.
    public sealed class TcnStream : IDisposable
    {
        private readonly CpuReplay owner;
        private bool disposed;
        internal TcnStream(LocalStore source)=>owner=source.OpenCurrent(Family.Tcn);
        public ModelInfo Info=>owner.Info;
        public bool Empty=>owner.network!.Cpu.Empty;
        public void Reset()=>owner.Reset();
        public (int Phase,double None,double Left,double Right,double Relax) Observe(ReadOnlySpan<float> pair,long us)
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            var p=owner.network!.Cpu.Predict(pair,us);
            var b=p.Baseline;
            return ((int)p.Phase,b.None,b.Left,b.Right,b.Relax);
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            owner.Dispose();
        }
    }

    public LampStep Replay(ReadOnlySpan<float> pair, long microseconds)
    {
        try
        {
            Demand(microseconds > previous && Contract.ValidImage(pair), "Replay order or pixels");
            if (previous != 0 && microseconds - previous >= Ticket.Deadline) Reset();
            previous = microseconds;
            if (network != null)
            {
                var p = network.Cpu.Predict(pair,microseconds);
                var d = cycle.Receive(microseconds,p.Phase);
                var b = p.Baseline;
                return new((int)d.Light,(int)d.Start,(int)p.Phase,b.None,b.Left,b.Right,b.Relax);
            }
            var bScore = legacy!.Predict(pair);
            var evidence = Decisions.Decide(bScore);
            int old = signals.Starts;
            var side = signals.Receive(new Ticket(1,++serial,microseconds,serial,0),microseconds,evidence).Side;
            return new((int)side,old==signals.Starts ? 0 : (int)side,(int)evidence,
                bScore.None,bScore.Left,bScore.Right,bScore.Relax);
        }
        catch { Reset(); throw; }
    }

    public void Dispose()
    {
        network?.Dispose();
        legacy?.Dispose();
    }
}

public sealed partial class LocalStore
{
    internal const string OldContract = "v1|RTX4080SUPER|CPU-1.32.0|3840x2160|parity-0.0002|screened|lights|" +
        PersonalModel.Format + "|" + PersonalModel.Classes + "|" + PersonalModel.Policy + "|" + EyeCrop.Version;
    internal static string ContractId(Family family) => family switch
    {
        Family.LegacyB => OldContract, Family.Tcn => Frozen.ContractId,
        _ => throw new InvalidDataException("Unknown model family")
    };

    internal sealed record Choice(Family Family, Guid Id, string VersionHash);
    private static void Validate(ModelInfo m, Family family, Guid id)
    {
        Demand(m.Id == id && id != Guid.Empty && m.Family == family && m.CreatedUtc.Kind == DateTimeKind.Utc &&
            m.CreatedUtc.Ticks > 0 && m.Parent != id && m.Parent != Guid.Empty && m.Contract == ContractId(family) &&
            m.TrainingSessions.Length <= 1024 && !m.TrainingSessions.Contains(Guid.Empty) &&
            m.TrainingSessions.Distinct().Count() == m.TrainingSessions.Length &&
            m.Purpose.Length is >= 1 and <= 256 && !m.Purpose.Any(char.IsControl), "Model contract");
    }

    private static string Name(string dir, Guid id) => Path.Combine(dir,Key(id));
    private string Selection(Family f) => Path.Combine(Models(f),"current.json");

    private Choice ReadChoice(Family f)
    {
        var selected = Disk.Read<Choice>(Selection(f));
        Demand(selected.Family==f && selected.Id!=Guid.Empty && selected.VersionHash.Length==64);
        return selected;
    }

    private static CpuReplay ReadModel(string path, Family f, Guid id, string? pinned = null)
    {
        Disk.AllFiles(path,["model.json","weights.rpm"]);
        byte[] meta = Disk.Read(Path.Combine(path,"model.json"));
        Demand(pinned==null || pinned==Disk.Digest(meta),"Changed version");
        var info = Disk.Decode<ModelInfo>(meta);
        Validate(info,f,id);
        byte[] data = Disk.Read(Path.Combine(path,"weights.rpm"), f==Family.Tcn ? Frozen.Maximum : 256032);
        try { return new CpuReplay(info,data); }
        finally { CryptographicOperations.ZeroMemory(data); }
    }

    public CpuReplay OpenCurrent(Family f)
    {
        var snapshot = ReadChoice(f);
        var cpu = ReadModel(Name(Models(f),snapshot.Id),f,snapshot.Id,snapshot.VersionHash);
        try { Demand(snapshot==ReadChoice(f),"Changed selection"); return cpu; }
        catch { cpu.Dispose(); throw; }
    }

    public CpuReplay OpenVersion(Family f, Guid id) => ReadModel(Name(Models(f),id),f,id);
    public CpuReplay.TcnStream OpenTcnStream()=>new(this);

    public ModelRow[] List(Family f)
    {
        Choice? active = null;
        try { active = ReadChoice(f); }
        catch(Exception e) when (Recoverable(e)) { } // Report no active version, never silently promote.
        var list = new List<ModelRow>();
        foreach (var id in Ids(Models(f)))
        {
            try
            {
                using var cpu = OpenVersion(f,id);
                bool selected = id == active?.Id && Disk.Digest(Disk.Encode(cpu.Info)) == active.VersionHash;
                list.Add(new(f,id,cpu.Info.CreatedUtc,selected,true));
            }
            catch(Exception e) when (Recoverable(e)) { list.Add(new(f,id,null,false,false)); }
        }
        return list.OrderByDescending(x => x.CreatedUtc).ToArray();
    }

    // A version is immutable. The only replacement is an explicit change of pointer.
    // A future trainer passes ONE Frozen.Seal payload after its r4 parity check,
    // not filenames or two independently chosen graphs. No implicit sample save.
    public Guid SaveCheckedTcn(ReadOnlySpan<byte> wholePair,DateTime trainedUtc,Guid? previous,
        Guid[] retainedTrainingSessions,string purpose,bool confirmed,CancellationToken stop=default)
    {
        Demand(confirmed && wholePair.Length is >= 2088 and <= Frozen.Maximum,
            "A checked pair and separate approval are required");
        stop.ThrowIfCancellationRequested();
        var id=Guid.NewGuid();
        var info=new ModelInfo(Family.Tcn,id,trainedUtc,ContractId(Family.Tcn),Disk.Digest(wholePair),
            previous,retainedTrainingSessions.ToArray(),purpose);
        Validate(info,Family.Tcn,id);
        if(previous!=null)
        {
            using var selected=OpenCurrent(Family.Tcn);
            Demand(selected.Info.Id==previous,"Previous selection changed");
        }
        foreach(var session in info.TrainingSessions)
            Demand(Inspect(session,true,stop).Clips.Any(c=>c.Count>0 && c.Split==Partition.Train),
                "No training clips in session");
        var data=wholePair.ToArray();
        try { AddModel(info,data,stop); }
        finally { CryptographicOperations.ZeroMemory(data); }
        return id;
    }

    internal void AddModel(ModelInfo info,byte[] data,CancellationToken stop)
    {
        Validate(info,info.Family,info.Id);
        string destination = Name(Models(info.Family),info.Id);
        var meta = Disk.Encode(info);
        using var source = new CpuReplay(info,data);
        Disk.Publish(destination, stage =>
        {
            Disk.New(Path.Combine(stage,"model.json"),meta);
            Disk.New(Path.Combine(stage,"weights.rpm"),data);
        }, stage =>
        {
            using var restored = ReadModel(stage,info.Family,info.Id,Disk.Digest(meta));
            EqualPredictions(source,restored);
        }, stop);
    }

    internal static void EqualPredictions(CpuReplay original, CpuReplay restored)
    {
        var pair = new float[EyeCrop.Pair];
        for (int i=0;i<36;i++)
        {
            for (int k=0;k<pair.Length;k++) pair[k]=((k+i)%17-8)*.12f;
            pair[0] = i is >=6 and <12 ? 1 : -1;
            pair[EyeCrop.Size] = i is >=20 and <26 ? 1 : -1;
            long time=(i+1)*25000L;
            Demand(original.Replay(pair,time)==restored.Replay(pair,time),"CPU output changed");
        }
        original.Reset();
        restored.Reset();
    }

    public sealed class Change
    {
        private readonly LocalStore owner;
        private readonly Choice next;
        private readonly string snapshot;
        private int consumed;
        internal Change(LocalStore target, Choice next, string snapshot) =>
            (owner,this.next,this.snapshot)=(target,next,snapshot);
        public Family Family => next.Family;
        public Guid Id => next.Id;
        public void Confirm(CancellationToken stop = default)
        {
            Demand(Interlocked.Exchange(ref consumed,1)==0,"Expired confirmation");
            owner.Commit(next,snapshot,stop);
        }
    }

    private static string Stamp(string path)
    {
        NoLinks(path);
        if(!File.Exists(path)) return "";
        // An empty, interrupted selection still has a distinct identity. The
        // user may explicitly repair it after checking a healthy version.
        using var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        Demand(file.Length<=131072,"Unexpected selection file");
        return Convert.ToHexString(SHA256.HashData(file));
    }

    public Change PreviewChange(Family family, Guid id)
    {
        string snapshot = Stamp(Selection(family));
        using var cpu = OpenVersion(family,id);
        return new(this,new(family,id,Disk.Digest(Disk.Encode(cpu.Info))),snapshot);
    }

#if PORTABLE_TEST
    internal Action<string>? BeforePublish;
#endif
    private void Commit(Choice choice, string snapshot, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var folder = Models(choice.Family);
        var file = Selection(choice.Family);
        NoLinks(folder);
        string mutex = Path.Combine(folder,"selection.lock");
        NoLinks(mutex);
        using var lease = new FileStream(mutex,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
        Demand(snapshot==Stamp(file),"Outdated confirmation");
        var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".pending");
        var bytes=Disk.Encode(choice);
        try
        {
            Disk.New(temp,bytes);
#if PORTABLE_TEST
            BeforePublish?.Invoke(temp);
#endif
            Demand(Disk.Read<Choice>(temp)==choice);
            using var cpu=ReadModel(Name(folder,choice.Id),choice.Family,choice.Id,choice.VersionHash);
            Demand(snapshot==Stamp(file) && Disk.Read(temp).AsSpan().SequenceEqual(bytes));
            stop.ThrowIfCancellationRequested();
            File.Move(temp,file,true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
