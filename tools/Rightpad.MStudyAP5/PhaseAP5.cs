using System.IO.Compression;
using System.Text.Json;
using static Rightpad.Receiver.Tests.MStudy.Replay5;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseAP5
{
    private sealed record Probe(string Label,Input[] Path,bool Settled=true,long[]? Missed=null);
    private static Input At(int ms,double x=0,double y=0,int? arrival=null,Contact kind=Contact.Move)=>
        new((arrival??ms)*1000L,ms*1000L,kind,(float)x,(float)y);

    private static IEnumerable<Probe> Fixtures()
    {
        var d=At(0,kind:Contact.Down);
        static Input Finish(Input p)=>p with {Kind=Contact.Up,StampUs=1_000_000,ArrivalUs=1_000_000};
        static Probe Held(string label,params Input[] seq)=>new(label,[..seq,Finish(seq[^1])]);
        yield return Held("zero",d,At(8),At(16));
        yield return Held("plateau",d,At(40,3,-2),At(80,3,-2),At(220,3,-2));
        yield return Held("round-positive",d,At(8,.5,.5));
        yield return Held("round-negative",d,At(8,-.5,-.5));
        // Deliberate large step, not a user-speed estimate. Both components
        // together must exhaust the single vector budget, then settle.
        yield return Held("vector-cap",d,At(8,-160,120));
        yield return Held("quarter",d,At(16,8),At(360,8),At(400,7.75));
        yield return Held("sparse",d,At(8,3.09,.68),At(193,3.09,1.0),At(630,3.09,3.61));
        yield return Held("duplicate",d,At(8,1),At(8,2),At(16,4),At(16,5,1,31));
        yield return Held("backward",d,At(12,1),At(9,-3,1,18),At(20,-1,2,34));
        yield return Held("late",d,At(8,1,0,24),At(16,2,0,35),At(24,4,0,35));
        yield return Held("exact-deadline",d,At(8,3,0,16),At(16,5,0,28));
        yield return Held("absent-right",d,At(8,1),At(36,4,1,48),At(80,6));
        yield return Held("changed-future",d,At(8,1),At(36,-30,12,48),At(80,6));
        yield return Held("same-batch",d,At(8,1,0,16),At(16,2),At(24,3,0,32),At(32,4));
        yield return Held("fractional",d,At(8,3) with {StampUs=8419,ArrivalUs=8419},
            At(17,5) with {StampUs=16812,ArrivalUs=17105},At(34,-1,2) with {StampUs=33800});
        yield return new("missed", [d,At(8,2),At(16,4),At(24,6),Finish(At(24,6))],true,
            Enumerable.Range(16,13).Select(t=>t*1000L).ToArray());
        yield return new("up-only",[d,At(40,3,-1,kind:Contact.Up)],false);
        yield return new("late-up",[d,At(8,2),At(16,5,1,51,Contact.Up)],false);
        yield return new("simultaneous-up",[d,At(0,kind:Contact.Up)],false);
        yield return new("fractional-up",[d,At(8,2),At(25,3,kind:Contact.Up)
            with {StampUs=24501,ArrivalUs=24501}],false);
        yield return new("direct-up",[d,At(8,-6,5),At(16,-9,7,kind:Contact.Up)],false);
        for(int axis=0;axis<8;axis++)
        {
            double angle=axis*Math.PI/4;
            static double Clean(double x)=>Math.Abs(x)<1e-10?0:x;
            double x=Clean(Math.Cos(angle)), y=Clean(Math.Sin(angle));
            yield return Held($"step-{axis}",d,At(8,x*55,y*55));
            int phase=axis%4;
            List<Input> path=[d];
            for(int ms=0;ms<=160;ms+=8)path.Add(At(40+phase+ms,x*ms*.4,y*ms*.4));
            yield return Held($"ramp-{axis}",path.ToArray());
            for(int ms=8;ms<=120;ms+=8)
                path.Add(At(200+phase+ms,x*(64-ms*.6),y*(64-ms*.6)));
            int burst=axis%2==0?8:16;
            long grid=burst*1000L;
            yield return Held($"reverse-batch{burst}-{axis}",path.Select(q=>
                q with {ArrivalUs=(q.StampUs+grid-1)/grid*grid}).ToArray());
        }
    }

    private static void OriginalParity(Probe probe,Result5 copy,Result5 held)
    {
        int index=0;
        List<Admission14> map=[];
        void Compare(Frame14 f)
        {
            if(!f.CoreRan)return;
            var s=copy.Steps[index++];
            Require(s.Us==f.AtUs && s.Due==f.CoreDueUs && s.T==f.T && s.X==f.X && s.P==f.P &&
                s.I==f.I && s.V==f.Velocity && ((s.Mask&1)!=0)==(f.Glide||f.Released) &&
                ((s.Mask&2)!=0)==f.Done,"Original C state discrepancy: "+probe.Label);
        }
        var trace=Replay14.Play(probe.Path,cinematic:true,missed:probe.Missed?.ToHashSet(),
            observe:Compare,admit:map.Add);
        Require(index==copy.Steps.Length && copy.Map.SequenceEqual(map) && copy.Events.SequenceEqual(trace.Events) &&
            copy.Completed && trace.CompletedUs.Single()==copy.ExitUs && copy.Late==trace.Late &&
            copy.Missed==trace.Missed && copy.Duplicate==trace.Duplicates,"Original C trace discrepancy: "+probe.Label);
        Require(held.Steps.SequenceEqual(copy.Steps.Where(s=>(s.Mask&1)==0)) &&
            held.Events.SequenceEqual(trace.Events.Where(s=>s.AtUs<held.ExitUs)),
            "Release boundary: "+probe.Label);
    }

    private static object Smoke()
    {
        using var stream=new GZipStream(File.Open(Path.Combine(Evidence,"traces.jsonl.gz"),
            FileMode.CreateNew,FileAccess.Write),CompressionLevel.Fastest);
        int cases=0,paths=0,steps=0,events=0,unchanged=0,settled=0;
        foreach(var fixture in Fixtures())
        {
            cases++;
            var path=fixture.Path;
            var missed=fixture.Missed?.ToHashSet();
            List<Result5> runs=[];
            foreach(var c in Clock5.Matrix)
            {
                Result5 r=Play(path,c,missed), again=Play(path,c,missed);
                // A late UP was not known at its mapped time. Already issued
                // ticks stay in the ledger. Never execute the first glide step.
                long stop=Math.Max(path[^1].ArrivalUs,r.Marker);
                Require(!r.Completed && r.ExitUs>=stop && r.ExitUs<stop+1000 &&
                    r.Steps.All(s=>s.Us<stop && (s.Mask&3)==0),"Unexpected release: "+fixture.Label);
                if(fixture.Label=="late-up")
                    Require(r.Steps.Any(s=>s.Us>=r.Marker && s.Us<stop),"Retroactive truncation");
                Require(r.Map.SequenceEqual(again.Map) && r.Steps.SequenceEqual(again.Steps) &&
                    r.Events.SequenceEqual(again.Events) && r.ExitUs==again.ExitUs && r.Marker==again.Marker &&
                    (r.Missed,r.Duplicate,r.Late,r.Backwards)==(again.Missed,again.Duplicate,again.Late,again.Backwards),
                    "Nondeterministic trace");
                if(c==Clock5.Reference)OriginalParity(fixture,Play(path,c,missed,true),r);
                if(fixture.Settled)
                {
                    var end=r.Steps[^1];
                    Require(end.P==end.T && end.V==default,"Unsettled: "+fixture.Label);
                    settled++;
                }
                if(c.Limit!=160000)
                {
                    var b=runs[0];
                    Require(r.Map.SequenceEqual(b.Map) && r.Steps.Length==b.Steps.Length &&
                        r.Steps.Zip(b.Steps).All(p=>(p.First.Us,p.First.Due,p.First.T,p.First.X)==
                            (p.Second.Us,p.Second.Due,p.Second.T,p.Second.X)),"Parameter isolation");
                    if(!b.Steps.Any(f=>(f.Mask&8)!=0))
                    {
                        Require(r.Steps.SequenceEqual(b.Steps) && r.Events.SequenceEqual(b.Events),"Uncapped change");
                        unchanged++;
                    }
                }
                if(c==Clock5.Short)
                    Require(r.Map.Zip(runs[0].Map).All(pair=>pair.First.MappedUs+4000==pair.Second.MappedUs),
                        "Unexpected delay shift");
                paths++; steps+=r.Steps.Length; events+=r.Events.Length;
                runs.Add(r);
            }
            JsonSerializer.Serialize(stream,new {fixture.Label,fixture.Settled,path,missed=fixture.Missed??[],runs});
            stream.WriteByte(10);
        }
        Console.WriteLine($"PASS {cases} synthetic probes, {paths} twice, {steps} held steps, {events} events");
        return new {cases,paths,steps,events,unchanged,settled};
    }

    public static int Main(string[] args)
    {
        if(args is not ["--m-study-a-p5"])return 2;
        try
        {
            Require(File.Exists(Path.Combine(Evidence,"preflight.json")),"No preflight");
            var p15=Original15();
            var a3=Synthetic3();
            var smoke=Smoke();
            var boundaries=Lifecycle();
            using var output=File.Open(Path.Combine(Evidence,"ap5.json"),FileMode.CreateNew,FileAccess.Write);
            JsonSerializer.Serialize(output,new {p15,a3,smoke,boundaries});
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
