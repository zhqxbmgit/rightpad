using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Rightpad.Face.Portable;

public enum Partition { Train = 1, Comparison, Independent }
public enum Omission { None, NotRequested, Uncertain, Quality, Interrupted, Skipped }
public enum Pixels { NormalizedFloat = 1, AlignedGrayFloat }
public sealed record ClipInfo(int Group,int Round,string Cue,Partition Split,Omission Excluded,
    int Count,Pixels Encoding,string Sha256);
public sealed record LessonInfo(Guid Id, DateTime CapturedUtc,string Conditions,string Protocol,
    string Preprocess,string LabelSource,ClipInfo[] Clips);
public sealed record ClipInput(int Group, Omission Excluded, IEnumerable<EyeFrame> Frames);

// Pixel order is always anatomical left, right. Source pixels belong to the caller.
// The two means/scales retain the pre-rounding moments used by EyeCrop.Sample.
public sealed class EyeFrame : IDisposable
{
    public long RelativeUs { get; }
    public Pixels Encoding { get; }
    private bool disposed;
    public ReadOnlyMemory<float> Values
    {
        get{ ObjectDisposedException.ThrowIf(disposed,this); return values; }
    }
    private readonly float[] values;
    private readonly double[] moments;
    private EyeFrame(long us,Pixels encoding,float[] samples,double[] stats) =>
        (RelativeUs,Encoding,values,moments)=(us,encoding,samples,stats);

    public static EyeFrame Normalized(long us,ReadOnlySpan<float> pair)
    {
        Demand(Contract.ValidImage(pair),"Invalid r4 input");
        return new(us,Pixels.NormalizedFloat,pair.ToArray(),[]);
    }

    public static EyeFrame Aligned(long us,ReadOnlySpan<double> gray)
    {
        Demand(gray.Length==EyeCrop.Pair);
        var values=new float[EyeCrop.Pair];
        var stats=new double[4];
        for(int e=0;e<2;e++)
        {
            double sum=0, squares=0;
            for(int i=e*EyeCrop.Size;i<(e+1)*EyeCrop.Size;i++)
            {
                double g=gray[i];
                Demand(g is >=0 and <=255.000001,"Raw intensity");
                values[i]=(float)g;
                sum+=g;
                squares+=g*g;
            }
            double avg=sum/EyeCrop.Size, variance=squares/EyeCrop.Size-avg*avg;
            Demand(variance>=4,"Unusable contrast");
            stats[e*2]=avg;
            stats[e*2+1]=1/Math.Sqrt(variance);
        }
        return new(us,Pixels.AlignedGrayFloat,values,stats);
    }

    public void ToNetwork(Span<float> destination)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        Demand(destination.Length==EyeCrop.Pair);
        if (Encoding==Pixels.NormalizedFloat) values.CopyTo(destination);
        else for(int e=0;e<2;e++)
        {
            double mean=moments[e*2],scale=moments[e*2+1];
            Demand(mean is >=0 and <=255.000001 && scale is >0 and <=.5);
            for(int i=e*EyeCrop.Size;i<(e+1)*EyeCrop.Size;i++)
            {
                Demand(values[i] is >=0 and <=255);
                destination[i]=(float)Math.Clamp((values[i]-mean)*scale,-3,3);
            }
        }
        Demand(Contract.ValidImage(destination));
    }

    internal void Write(BinaryWriter writer)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        writer.Write(RelativeUs);
        foreach(double m in moments) writer.Write(m);
        writer.Write(MemoryMarshal.AsBytes(values.AsSpan()));
    }

    public void Dispose()
    {
        disposed=true;
        Array.Clear(values);
        Array.Clear(moments);
    }

    internal static EyeFrame Read(BinaryReader reader,Pixels encoding)
    {
        long us=reader.ReadInt64();
        var stats=new double[encoding==Pixels.AlignedGrayFloat?4:0];
        for(int i=0;i<stats.Length;i++) stats[i]=reader.ReadDouble();
        var data=new float[EyeCrop.Pair];
        reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
        return new(us,encoding,data,stats);
    }
}

public sealed partial class LocalStore
{
    private const string Protocol="r4-24x3600ms|lead600-action2300-rest700|relative-us|lr-f32-le|gzip-v1";
    private static readonly Prompt[] Schedule=Prompt.Plan();
    private static string ClipFile(int group)=>FormattableString.Invariant($"clip-{group:00}.gz");
    private string Samples=>Path.Combine(Root,"samples");
    private static Partition Split(Prompt prompt,Partition requested) =>
        requested==Partition.Train && prompt.Check ? Partition.Independent : requested;
    private static void Validate(LessonInfo lesson, Guid id)
    {
        Demand(lesson.Id==id && id!=Guid.Empty && lesson.CapturedUtc.Kind==DateTimeKind.Utc &&
            lesson.CapturedUtc.Ticks>0 && lesson.Conditions.Length<=256 && !lesson.Conditions.Any(char.IsControl) &&
            lesson.Protocol==Protocol && lesson.Preprocess==EyeCrop.Version &&
            lesson.LabelSource=="prompt-window-only" && lesson.Clips.Length==Schedule.Length &&
            lesson.Clips.All(x=>x!=null) && lesson.Clips.Any(c=>c.Count>0),"Lesson contract");
        var policy=lesson.Clips[0].Split;
        foreach(var p in Schedule)
        {
            var c=lesson.Clips[p.Group];
            Demand(c.Group==p.Group && c.Round==p.Pass+1 && c.Cue==p.Cue.ToString() &&
                Enum.IsDefined(c.Excluded) && Enum.IsDefined(c.Encoding) && Enum.IsDefined(c.Split) &&
                c.Split==Split(p,policy) && (c.Excluded==Omission.None ?
                    c.Count is >=72 and <=256 && c.Sha256.Length==64 : c.Count==0 && c.Sha256==""),
                "Prompt or partition");
        }
    }

    private static void Timing(long us,long previous)
    {
        Demand(us>previous && us<Prompt.SpanMs*1000L && us-previous<Ticket.Deadline,"Gap or reversed clock");
    }

    private static ClipInfo WriteClip(string path,Prompt p,Partition policy,ClipInput? input,CancellationToken stop)
    {
        var skip=input?.Excluded??Omission.NotRequested;
        var info=new ClipInfo(p.Group,p.Pass+1,p.Cue.ToString(),Split(p,policy),skip,0,Pixels.NormalizedFloat,"");
        if(skip!=Omission.None)
        {
            Demand(input==null || !input.Frames.Any(),"Do not persist rejected frames");
            return info;
        }
        int count=0;
        long previous=0;
        var pixels=new float[EyeCrop.Pair];
        string file=Path.Combine(path,ClipFile(p.Group));
        using(var stream=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            using(var gzip=new GZipStream(stream,CompressionLevel.Fastest,true))
            using(var writer=new BinaryWriter(gzip))
            {
                foreach(var frame in input!.Frames)
                {
                    stop.ThrowIfCancellationRequested();
                    if(count==0) info=info with {Encoding=frame.Encoding};
                    Demand(++count<=256 && frame.Encoding==info.Encoding);
                    Timing(frame.RelativeUs,previous);
                    previous=frame.RelativeUs;
                    frame.ToNetwork(pixels);
                    frame.Write(writer);
                }
            }
            stream.Flush(true);
        }
        Demand(count>=72 && Prompt.SpanMs*1000L-previous<Ticket.Deadline,"Incomplete clip");
        return info with {Count=count,Sha256=Disk.Digest(Disk.Read(file,18_000_000))};
    }

    // The entire clip is checked before any frame is made available for replay.
    // A bad archive can never send a valid-looking prefix to the trainer.
    private static EyeFrame[] ReadClip(string directory,ClipInfo c,CancellationToken stop)
    {
        Demand(c.Excluded==Omission.None);
        var encoded=Disk.Read(Path.Combine(directory,ClipFile(c.Group)),18_000_000);
        Demand(Disk.Digest(encoded)==c.Sha256,"Damaged clip");
        using var zip=new GZipStream(new MemoryStream(encoded,false),CompressionMode.Decompress);
        using var reader=new BinaryReader(zip);
        var result=new EyeFrame[c.Count];
        var pixels=new float[EyeCrop.Pair];
        long last=0;
        for(int i=0;i<c.Count;i++)
        {
            stop.ThrowIfCancellationRequested();
            var frame=EyeFrame.Read(reader,c.Encoding);
            Timing(frame.RelativeUs,last);
            last=frame.RelativeUs;
            frame.ToNetwork(pixels);
            result[i]=frame;
        }
        Demand(zip.ReadByte()==-1 && Prompt.SpanMs*1000L-last<Ticket.Deadline,"End of prompt");
        return result;
    }

    private static LessonInfo InspectLesson(string path,Guid id,bool full,CancellationToken stop)
    {
        var info=Disk.Read<LessonInfo>(Path.Combine(path,"lesson.json"));
        Validate(info,id);
        var clips=info.Clips.Where(c=>c.Count>0);
        Disk.AllFiles(path,clips.Select(c=>ClipFile(c.Group)).Append("lesson.json"));
        if(full) foreach(var clip in clips)
            foreach(var frame in ReadClip(path,clip,stop))frame.Dispose();
        return info;
    }

    public sealed class SampleApproval
    {
        private int used;
        private readonly LocalStore owner;
        private readonly Guid id;
        internal SampleApproval(LocalStore store,Guid session) => (owner,id)=(store,session);
        public void Confirm(DateTime capturedUtc,string conditions,Partition purpose,
            IEnumerable<ClipInput> groups,CancellationToken stop=default)
        {
            Demand(Interlocked.Exchange(ref used,1)==0 && Enum.IsDefined(purpose) && capturedUtc.Kind==DateTimeKind.Utc);
            stop.ThrowIfCancellationRequested();
            var index=groups.Take(25).ToDictionary(g=>g.Group);
            Demand(index.Count<=24 && index.Keys.All(i=>i is >=0 and <24));
            Disk.Publish(Name(owner.Samples,id),stage=>
            {
                var clips=Schedule.Select(p=>WriteClip(stage,p,purpose,index.GetValueOrDefault(p.Group),stop)).ToArray();
                var info=new LessonInfo(id,capturedUtc,conditions,Protocol,EyeCrop.Version,"prompt-window-only",clips);
                Validate(info,id);
                Disk.New(Path.Combine(stage,"lesson.json"),Disk.Encode(info));
            },stage=>InspectLesson(stage,id,true,stop),stop);
        }
    }

    // Call once per capture identity. Unconfirmed / memory-only paths perform no I/O.
    public SampleApproval PreviewSamples(Guid session)
    {
        _=Key(session);
        return new(this,session);
    }
    public Guid[] Sessions() => Ids(Samples).ToArray();
    public LessonInfo Inspect(Guid session,bool verifyAll=true,CancellationToken stop=default) =>
        InspectLesson(Name(Samples,session),session,verifyAll,stop);
    public EyeFrame[] LoadClip(Guid session,int group,Partition required,CancellationToken stop=default)
    {
        var lesson=Inspect(session,false,stop);
        Demand(group is >=0 and <24 && lesson.Clips[group].Split==required,"Wrong partition");
        return ReadClip(Name(Samples,session),lesson.Clips[group],stop);
    }
}
