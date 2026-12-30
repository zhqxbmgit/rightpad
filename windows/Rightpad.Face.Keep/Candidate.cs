global using Rightpad.Face.Binocular;
global using Rightpad.Face.Tcn;
global using Rightpad.Face.TcnTrial;
global using Rightpad.Face.Portable;
global using static Rightpad.Face.PersonalFit.Host;
using System.Security.Cryptography;

namespace Rightpad.Face.TcnTrial
{
    internal sealed class Review
    {
        internal int Complete,CheckClips,Reason,Weak;
        internal readonly int[] Accepted=new int[8];
        internal bool Verified {get;private set;}
        internal void Evaluate(Examples set,Neural cpu,CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            Require(Complete==16 && set.FitCount==16 && CheckClips==0 && set.CheckCount==0 &&
                Reason==0 && cpu.Empty && cpu.LargestError<=.0003f && Accepted.Sum()>=8);
            Verified=true;
        }
    }

    internal sealed class Trial : IDisposable
    {
        internal readonly Network Model;
        internal readonly Frozen Pair;
        internal Trial(Network model,Frozen? keep,Review review)
        {
            Require(review.Verified && model.Cpu.Empty);
            Pair=keep??throw new InvalidDataException();
            Model=model;
        }
        public void Dispose(){Pair.Dispose();Model.Dispose();}
    }
}

namespace Rightpad.Face.PersonalFit
{
    // The only training path is the accepted onset recipe. The replay pass
    // happens after the worker is gone. The third round is regression only.
    internal sealed class Candidate : IDisposable
    {
        private const string Purpose="TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
        private readonly LocalStore store;
        private readonly LessonInfo lesson;
        private readonly ModelInfo prior;
        private readonly DateTime trained=DateTime.UtcNow;
        private readonly Trial trial;
        private readonly byte[] replay;
        private LocalStore.Change? next;
        private int consumed;
        internal Guid? Saved {get;private set;}
        internal bool Enabled {get;private set;}
        internal bool Cleared=>trial.Pair.Cleared;
        internal string Previous=>prior.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        internal string Created=>trained.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        internal string? Receipt {get;private set;}

        internal static Candidate Prepare(LocalStore store)
        {
            using var previous=store.OpenCurrent(Family.Tcn);
            var lesson=store.Inspect(store.Sessions().Single(),false);
#if !KEEP_CHECK
            Require(lesson.CapturedUtc>=new DateTime(2026,12,29,3,20,28,DateTimeKind.Utc) &&
                lesson.CapturedUtc<=new DateTime(2026,12,29,3,22,06,DateTimeKind.Utc));
#endif
            Require(previous.Info.Purpose!=Purpose);
            using var data=new Examples();
            Visit(store,lesson,false,data.Add);
            Require(data.FitCount==16 && data.CheckCount==0);
            Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE","onset");
            Trial trial;
            try
            {
                trial=Teach.Run(data,new TcnTrial.Review(),CancellationToken.None).GetAwaiter().GetResult()
                    ??throw new InvalidDataException();
            }
            finally{Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE",null);}
            try
            {
                Require(data.Empty);
                return new Candidate(store,lesson,previous.Info,trial);
            }
            catch{trial.Dispose();throw;}
        }

        private Candidate(LocalStore owner,LessonInfo source,ModelInfo original,Trial trainedPair)
        {
            (store,lesson,prior,trial)=(owner,source,original,trainedPair);
            replay=Replay(null);
            Unchanged();
        }
        private static void Visit(LocalStore owner,LessonInfo lesson,bool check,GuideClip.Consume take)
        {
            var pixels=new float[EyeCrop.Pair];
            try
            {
                foreach(var q in Recorder.Plan.Where(p=>p.Check==check))
                {
                    var split=check?Partition.Independent:Partition.Train;
                    var c=lesson.Clips[q.Group];
                    Require((q.Group>=16)==check && c.Cue==q.Cue.ToString() && c.Split==split &&
                        c.Excluded==Omission.None && c.Group==q.Group);
#if !KEEP_CHECK
                    Require(c.Encoding==Pixels.AlignedGrayFloat);
#endif
                    var frames=owner.LoadClip(lesson.Id,q.Group,split);
                    try
                    {
                        foreach(var f in frames)
                        {
                            f.ToNetwork(pixels);
                            take(q,f.RelativeUs,pixels);
                        }
                    }
                    finally{foreach(var f in frames)f.Dispose();}
                }
            }
            finally{Array.Clear(pixels);}
        }

        private void Unchanged()
        {
            Require(store.Inspect(lesson.Id,false).Clips.SequenceEqual(lesson.Clips));
            using var current=store.OpenCurrent(Family.Tcn);
            Require(current.Info.Id==prior.Id && current.Info.PayloadSha256==prior.PayloadSha256);
        }

        private static void Hash(IncrementalHash h,LampStep v,long us)
        {
            Span<byte> bytes=stackalloc byte[43];
            BitConverter.TryWriteBytes(bytes,us);
            bytes[8]=(byte)v.Phase;bytes[9]=(byte)v.Start;bytes[10]=(byte)v.Light;
            BitConverter.TryWriteBytes(bytes[11..],v.Rest);
            BitConverter.TryWriteBytes(bytes[19..],v.Left);
            BitConverter.TryWriteBytes(bytes[27..],v.Right);
            BitConverter.TryWriteBytes(bytes[35..],v.Relax);
            h.AppendData(bytes);
        }
        private byte[] Replay(CpuReplay? loaded)
        {
            var net=trial.Model.Cpu;
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            int[] passed=new int[3];
            string[] actions=new string[24];
            var cycle=new Cycle();
            int last=-1;
            void Step(Prompt q,long us,ReadOnlySpan<float> pixels)
            {
                if(last!=q.Group)
                {
                    Require(q.Group==last+1);
                    last=q.Group;
                    actions[last]="";
                    cycle=new Cycle();net.Reset();loaded?.Reset();
                    h.AppendData([(byte)last]);
                }
                LampStep v;
                if(loaded!=null)v=loaded.Replay(pixels,us);
                else
                {
                    var p=net.Predict(pixels,us);
                    var d=cycle.Receive(us,p.Phase);
                    var b=p.Baseline;
                    v=new((int)d.Light,(int)d.Start,(int)p.Phase,b.None,b.Left,b.Right,b.Relax);
                }
                Hash(h,v,us);
                if(v.Start==0)return;
                Require(us>=Prompt.LeadMs*1000L && us<(Prompt.LeadMs+Prompt.ActionMs)*1000L);
                actions[last]+=v.Start==(int)Intent.Left?'L':'R';
            }
            try
            {
                Visit(store,lesson,false,Step);
                Visit(store,lesson,true,Step);
                Require(last==23);
                foreach(var p in Recorder.Plan)
                {
                    string target=p.Cue switch { Cue.Watch or Cue.Blink=>"",Cue.HoldLeft=>"L",
                        Cue.HoldRight=>"R",_=>p.Cue.ToString() };
                    var found=actions[p.Group];
#if KEEP_CHECK
                    if(found!=target)Console.WriteLine($"generated cue {p.Group} {p.Cue} [{found}]");
#endif
                    if(found==target)passed[p.Pass]++;
                    else Require(!p.Check && found.Length<target.Length && target.Contains(found));
                }
#if KEEP_CHECK
                Console.WriteLine($"generated complete prompts {string.Join('/',passed)}");
#endif
                Require(passed[0]+passed[1]>=15 && passed[2]==8);
                return h.GetHashAndReset();
            }
            finally{net.Reset();loaded?.Reset();}
        }

        // Called only from the explicit save button. No selection change.
        internal void Save(CancellationToken stop)
        {
            Require(Interlocked.Exchange(ref consumed,1)==0);
            stop.ThrowIfCancellationRequested();
            Unchanged();
            try
            {
                trial.Pair.Seal(bytes=>{
                    Saved=store.SaveCheckedTcn(bytes,trained,prior.Id,[lesson.Id],Purpose,true,stop);
                    using var copy=store.OpenVersion(Family.Tcn,Saved.Value);
                    Require(copy.Info.PayloadSha256==Convert.ToHexString(SHA256.HashData(bytes)) &&
                        copy.Info.Parent==prior.Id && copy.Info.TrainingSessions.SequenceEqual(new[]{lesson.Id}) &&
                        copy.Info.Purpose==Purpose && copy.Info.CreatedUtc==trained);
                    Require(replay.AsSpan().SequenceEqual(Replay(copy)));
                    Receipt=Proof(copy,prior);
                    return Array.Empty<byte>();
                });
            }
            finally{trial.Pair.Dispose();}
            next=store.PreviewChange(Family.Tcn,Saved??throw new InvalidDataException());
            Unchanged();
        }

        // A new click is required after the full saved replay and prior check.
        internal void Enable(CancellationToken stop)
        {
            var change=Interlocked.Exchange(ref next,null)??throw new InvalidOperationException();
            Require(Receipt!=null && Saved==change.Id && change.Family==Family.Tcn);
            Unchanged();
            change.Confirm(stop);
            Enabled=true;
        }

        // A new process can check selection, both versions and CPU outputs
        // without the training images, the trainer or any personal result file.
        private static string Proof(CpuReplay cpu,ModelInfo parent)
        {
            var v=cpu.Info;
            Require(v.Parent==parent.Id && v.Purpose==Purpose && v.TrainingSessions.Length==1 &&
                v.Family==Family.Tcn && parent.Family==Family.Tcn);
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            h.AppendData(v.Id.ToByteArray());h.AppendData(parent.Id.ToByteArray());
            h.AppendData(v.TrainingSessions.Single().ToByteArray());
            h.AppendData(Convert.FromHexString(parent.PayloadSha256));
            h.AppendData(Convert.FromHexString(v.PayloadSha256));
            h.AppendData(BitConverter.GetBytes(v.CreatedUtc.Ticks));
            var x=new float[EyeCrop.Pair];
            cpu.Reset();
            for(int i=0;i<48;i++)
            {
                for(int j=0;j<x.Length;j++)x[j]=((j+i)%17-8)*.12f;
                long us=(i+1)*25000L;
                Hash(h,cpu.Replay(x,us),us);
            }
            cpu.Reset();
            return Convert.ToHexString(h.GetHashAndReset());
        }
        internal static void Reload(LocalStore store,string proof)
        {
            using var current=store.OpenCurrent(Family.Tcn);
            using var prior=store.OpenVersion(Family.Tcn,current.Info.Parent??throw new InvalidDataException());
            Require(proof==Proof(current,prior.Info));
            using var again=store.OpenCurrent(Family.Tcn);
            Require(again.Info.Id==current.Info.Id && prior.Info.Id!=again.Info.Id);
        }
        public void Dispose()
        {
            next=null;
            Array.Clear(replay);
            trial.Dispose();
        }
    }
}
