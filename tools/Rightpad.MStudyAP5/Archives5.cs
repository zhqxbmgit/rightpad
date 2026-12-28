using System.IO.Compression;
using System.Text.Json;
using static Rightpad.Receiver.Tests.MStudy.Replay5;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseAP5
{
    private static string Evidence=>TestPaths.EvidenceDirectory;
    private static string Prior(string task,string file)=>Path.GetFullPath(Path.Combine(Evidence,
        "..","..","20261224-m-study-"+task,"evidence",file));
    private static Stream Open(string task,string file)=>
        new GZipStream(File.OpenRead(Prior(task,file)),CompressionMode.Decompress);
    private static Point2 ReadPoint(BinaryReader reader)=>new(reader.ReadDouble(),reader.ReadDouble());
    private static void Skip(BinaryReader reader,long count,byte[] scratch)
    {
        Require(count>=0,"Nonmonotone record index");
        while(count>0)
        {
            int size=(int)Math.Min(count,scratch.Length);
            reader.BaseStream.ReadExactly(scratch,0,size);
            count-=size;
        }
    }

    private sealed record Fixture15(string name,string Id,long first,int count,Input[] input,
        Admission14[] admitted,Trace trace);

    // Exact, 1 ms original-C replay vs the first four complete timing quartets.
    private static object Original15()
    {
        using var input=new StreamReader(Open("p15-t1","recordings.jsonl.gz"));
        using var binary=new BinaryReader(Open("p15-t1","frames.bin.gz"));
        var scratch=new byte[65536];
        long cursor=0;
        int samples=0,frames=0,events=0;
        List<string> names=[];
        while(names.Count<16 && input.ReadLine() is string line)
        {
            var old=JsonSerializer.Deserialize<Fixture15>(line)!;
            if(old.Id!="C-Z1")continue;
            names.Add(old.name);
            Skip(binary,(old.first-cursor)*98,scratch);
            int n=0;
            List<Admission14> map=[];
            void Observe(Frame14 f)
            {
                long at=binary.ReadInt64(),due=binary.ReadInt64();
                int flags=binary.ReadUInt16();
                int state=(f.CoreRan?1:0)|(f.MissedWake?2:0)|(f.Glide?4:0)|(f.Released?8:0)|(f.Done?16:0);
                Require(f.AtUs==at && (f.CoreDueUs??long.MinValue)==due && state==(flags&31) &&
                    f.T==ReadPoint(binary) && f.X==ReadPoint(binary) && f.P==ReadPoint(binary) &&
                    f.I==ReadPoint(binary) && f.Velocity==ReadPoint(binary),"P15 frame mismatch");
                n++;
            }
            var trace=Replay14.Play(old.input,cinematic:true,observe:Observe,admit:map.Add);
            var copy=Play(old.input,Clock5.Reference,complete:true);
            Require(n==old.count && map.SequenceEqual(old.admitted) && copy.Map.SequenceEqual(map) &&
                trace.Events.SequenceEqual(old.trace.Events) && copy.Events.SequenceEqual(trace.Events) &&
                trace.CompletedUs.SequenceEqual(old.trace.CompletedUs) && trace.CompletedUs.Single()==copy.ExitUs &&
                trace.Missed==old.trace.Missed && trace.Late==old.trace.Late &&
                trace.Duplicates==old.trace.Duplicates,"P15 record mismatch");
            samples+=map.Count; frames+=n; events+=trace.Events.Length;
            cursor=old.first+old.count;
        }
        Require(names.Count==16 && new[]{"hold","lift","brake","skew"}.All(k=>names.Count(v=>v==k)==4),
            "Missing P15 quartets");
        Console.WriteLine($"PASS P15 original C: {names.Count} traces, {frames} frames, {events} events");
        return new {names,samples,frames,events};
    }

    private sealed record Run3(string name,long first,int count,int aCount,int vCount,
        long Missed,long Late,long Duplicates,long done);
    private sealed record Fixture3(string id,Input[] input,Admission14[] mapped,long[] missed,Run3[] runs);

    // The first 4,098 records cover all synthetic fixtures, including 1,600
    // and the two quantizer probes. Stop before the first personal record.
    private static object Synthetic3()
    {
        using var input=new StreamReader(Open("a-p3-r3","cases.jsonl.gz"));
        using var binary=new BinaryReader(Open("a-p3-r3","steps.bin.gz"));
        var scratch=new byte[65536];
        long cursor=0;
        int steps=0,events=0,uncapped=0;
        for(int index=0;index<4098;index++)
        {
            var x=JsonSerializer.Deserialize<Fixture3>(input.ReadLine()!)!;
            Require(x.id is "line" or "fixed" or "dither" &&
                x.runs.Select(r=>r.name).SequenceEqual(["C","A","V"]),"Unexpected A-P3 data");
            Result5? original=null;
            foreach(var r in x.runs)
            {
                Require(r.first==cursor,"A-P3 offsets");
                cursor+=r.count;
                if(r.name=="V")
                {
                    Skip(binary,164L*r.count,scratch);
                    continue;
                }
                var res=Play(x.input,r.name=="C"?Clock5.Reference:Clock5.Upper,x.missed.ToHashSet(),true);
                Require(res.Completed && res.ExitUs==r.done && res.Steps.Length==r.count &&
                    res.Map.SequenceEqual(x.mapped) && res.Missed==r.Missed && res.Late==r.Late &&
                    res.Duplicate==r.Duplicates,"A-P3 map or completion mismatch");
                var q=new CanonicalPositionQuantizer();
                int a=0,v=0,submitted=0;
                Point2 prev=default;
                foreach(var step in res.Steps)
                {
                    long t=binary.ReadInt64(),due=binary.ReadInt64();
                    int flags=binary.ReadInt32();
                    q.Submit(step.P.X,step.P.Y,(_,_)=>{});
                    if((flags&8)!=0)a++;
                    if((flags&16)!=0)v++;
                    Require(t==step.Us && due==step.Due && flags==step.Mask &&
                        step.T==ReadPoint(binary) && step.X==ReadPoint(binary) && step.P==ReadPoint(binary) &&
                        step.I==ReadPoint(binary) && step.V==ReadPoint(binary) &&
                        new Point2(q.EmittedX,q.EmittedY)==ReadPoint(binary) &&
                        step.Request==ReadPoint(binary) && step.Clipped==ReadPoint(binary) &&
                        step.Effective==ReadPoint(binary),$"A-P3 frame {index}/{r.name}/{t}");
                    if(step.I!=prev)
                    {
                        Point2 delta=step.I-prev;
                        Require(res.Events[submitted++]==new Output(t,(int)delta.X,(int)delta.Y),"A-P3 event delta");
                    }
                    prev=step.I;
                }
                Require(a==r.aCount && v==r.vCount && submitted==res.Events.Length,"A-P3 limit/event count");
                events+=submitted; steps+=res.Steps.Length;
                if(original==null) original=res;
                else if(x.runs[0].aCount==0)
                {
                    Require(res.Steps.SequenceEqual(original.Steps) && res.Events.SequenceEqual(original.Events),
                        "A-P3 uncapped divergence");
                    uncapped++;
                }
            }
        }
        Console.WriteLine($"PASS A-P3 C and upper: 4098 synthetic pairs, {steps} steps, {events} events, {uncapped} unchanged pairs");
        return new {pairs=4098,steps,events,uncapped};
    }
}
