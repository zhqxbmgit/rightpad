using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static class Capture15
{
    public static int Main(string[] args) => Screening.Record15(args);
}

internal static partial class Screening
{
    private static readonly Dictionary<string,int> Serial = new();
    private static long frames, unclassified;
    private static Stream records = Stream.Null, binary = Stream.Null;

    internal static int Record15(string[] args)
    {
        Stream Open(string name) => new GZipStream(
            File.Open(Path.Combine(Evidence,name),FileMode.CreateNew,FileAccess.Write),CompressionLevel.Fastest);
        using (records=Open("recordings.jsonl.gz"))
        using (binary=Open("frames.bin.gz"))
        {
            int result=PhaseFifteen.Main(args);
            if (result!=0) return result;
        }
        Check(frames>0,"empty trace");
        string counts=JsonSerializer.Serialize(new {Serial,frames,unclassified,frameBytes=98});
        File.WriteAllText(Path.Combine(Evidence,"counts.json"),counts);
        Console.WriteLine(counts);
        return 0;
    }

    private static void WriteFrame(Frame14 f,int flags)
    {
        Span<byte> data=stackalloc byte[98];
        BinaryPrimitives.WriteInt64LittleEndian(data,f.AtUs);
        BinaryPrimitives.WriteInt64LittleEndian(data[8..],f.CoreDueUs ?? long.MinValue);
        BinaryPrimitives.WriteUInt16LittleEndian(data[16..], (ushort)(flags | (f.CoreRan?1:0) |
            (f.MissedWake?2:0) | (f.Glide?4:0) | (f.Released?8:0) | (f.Done?16:0)));
        static void Put(Span<byte> b,Point2 pt)
        {
            BinaryPrimitives.WriteDoubleLittleEndian(b,pt.X);
            BinaryPrimitives.WriteDoubleLittleEndian(b[8..],pt.Y);
        }
        Put(data[18..],f.T);
        Put(data[34..],f.X);
        Put(data[50..],f.P);
        Put(data[66..],f.I);
        Put(data[82..],f.Velocity);
        binary.Write(data);
        frames++;
    }

    private static void Capture(string name,Path15 path,Input[] input,Trace trace,HashSet<long>? missed=null)
    {
        int row=Serial.GetValueOrDefault(name)+1;
        Serial[name]=row;
        long first=frames;
        List<Admission14> admitted=[];
        static int Flags(bool a,bool v,bool snap) => 32 | (a?64:0) | (v?128:0) | (snap?256:0);
        if (path.Probe is HeldSpec spec)
        {
            Replay14.Play(input,admit:admitted.Add);
            var held=Probe14.Held(input,spec);
            var output=Probe14.Quantize(held,input[0].ArrivalUs+spec.DelayMs*1000L,spec.StepMs,false);
            Check(trace.Events.SequenceEqual(output),"diagnostic trace");
            int i=0;
            Point2 sent=default;
            foreach(var f in held)
            {
                if(i<output.Length && output[i].AtUs==f.AtUs) sent+=Delta(output[i++]);
                WriteFrame(new(f.AtUs,f.DueUs,true,false,f.T,f.X,f.Step.P,sent,f.Step.V,false,false,false),
                    Flags(f.Step.CappedA,f.Step.CappedV,f.Step.Snap));
            }
            Check(i==output.Length,"diagnostic integer events");
        }
        else
        {
            Point2 previousP=default,previousV=default;
            void Observe(Frame14 f)
            {
                int flags=0;
                if (path.C && f.CoreRan && !f.Glide && !f.Released)
                {
                    // Classify only 250 Hz held steps. Skip any state discontinuity at a new DOWN.
                    var e=f.X-previousP;
                    bool snap=Norm(e)<Replay.Reference.PositionThreshold &&
                        Norm(previousV)<Replay.Reference.VelocityThreshold;
                    var a=e*50*50-previousV*2*50;
                    bool capA=!snap && Norm(a)>Replay.Reference.MaxAcceleration;
                    if(capA) a*=Replay.Reference.MaxAcceleration/Norm(a);
                    Point2 v=snap?default:previousV+a*.004;
                    bool capV=Norm(v)>Replay.Reference.MaxVelocity;
                    if(capV) v*=Replay.Reference.MaxVelocity/Norm(v);
                    var p=snap?f.X:previousP+v*.004;
                    if(p==f.P && v==f.Velocity) flags=Flags(capA,capV,snap);
                    else unclassified++;
                }
                previousP=f.P;
                previousV=f.Velocity;
                WriteFrame(f,flags);
            }
            var saved=Replay14.Play(input,path.Fir,cinematic:path.C,missed:missed,observe:Observe,admit:admitted.Add);
            Check(trace.Events.SequenceEqual(saved.Events) && trace.CompletedUs.SequenceEqual(saved.CompletedUs),
                $"capture output {name} {row} {path.Id}");
        }
        Check(admitted.Count==input.Length,"mapped samples");
        JsonSerializer.Serialize(records,new {name,row,path.Id,first,count=frames-first,input,admitted,trace});
        records.WriteByte(10);
    }
}
