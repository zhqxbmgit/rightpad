using System.IO.Compression;
using System.Text.Json;
using static Rightpad.Receiver.Tests.MStudy.Replay5;

namespace Rightpad.Receiver.Tests.MStudy;

internal static class PhaseAP6
{
    private static void Gestures()
    {
        Action[] checks = [
            GestureProcessorTests.Stationary, GestureProcessorTests.SmallMovement,
            GestureProcessorTests.XExceeded, GestureProcessorTests.YExceeded,
            GestureProcessorTests.ReturnToOrigin, GestureProcessorTests.Duration,
            GestureProcessorTests.UpExceeded, GestureProcessorTests.WrongMove,
            GestureProcessorTests.WrongUp, GestureProcessorTests.NewDown, GestureProcessorTests.MiddleSample,
            DoubleTapDragTests.ImmediateTap, DoubleTapDragTests.IntervalInclusive,
            DoubleTapDragTests.MovementInclusive, DoubleTapDragTests.HistoricalExcursion,
            DoubleTapDragTests.UnlimitedDrag, DoubleTapDragTests.StationaryThreeSeconds,
            DoubleTapDragTests.ContinuousChain, DoubleTapDragTests.Reset
        ];
        foreach(var check in checks) check();
        Console.WriteLine($"PASS {checks.Length} in-memory tap, hold and drag cases");
    }

    public static int Main(string[] args)
    {
        if(args is not ["--m-study-a-p6"])return 2;
        try
        {
            Require(File.Exists(Path.Combine(TestPaths.EvidenceDirectory,"study6.json")),"Preflight");
            Gestures();
            Screening.RunA6();
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}

internal static partial class Screening
{
    private static StreamWriter index6=null!;
    private static BinaryWriter frames6=null!;
    private static long frame6;
    private static int cases6,paths6;
    private static readonly (string Id,Clock5 Clock)[] Config6=[
        ("C",Clock5.Reference),("U",Clock5.Upper),("D",Clock5.Short),("B",Clock5.Brake)
    ];

    private static Stream New6(string name)=>new GZipStream(
        File.Open(Path.Combine(Evidence,name),FileMode.CreateNew,FileAccess.Write),CompressionLevel.Fastest);

    // Compact step ledger. M0 is only used for the P15 and P16 controls.
    private static void Save6(long t,long due,int flags,Point2 target,Point2 x,Point2 p,Point2 i,Point2 v)
    {
        void Put(Point2 a){frames6.Write(a.X);frames6.Write(a.Y);}
        frames6.Write(checked((int)t));frames6.Write(checked((int)due));frames6.Write(flags);
        Put(target);Put(x);Put(p);
        frames6.Write(checked((int)i.X));frames6.Write(checked((int)i.Y));Put(v);
        frame6++;
    }

    private static void Capture6(string suite,object parameters,Input[] input,HashSet<long>? skip=null,
        bool release=false, bool m0=false,Func<string,Output[],bool,object>? evaluate=null)
    {
        List<object> runs=[];
        var common=Math.Max(input[^1].StampUs+8000,input[^1].ArrivalUs);
        Result5? baseline=null;
        foreach(var (name,clock) in Config6)
        {
            if(release && name!="C")continue;
            var r=Replay5.Play(input,clock,skip,release);
            Require(release==r.Completed && r.Duplicate==0 && r.Backwards==0,"clock or completion");
            if(!release)
            {
                Require(r.Marker==input[^1].StampUs+clock.DelayMs*1000L &&
                    r.ExitUs==Math.Max(input[^1].ArrivalUs,r.Marker) &&
                    r.Steps.All(f=>(f.Mask&3)==0),"unexpected release");
                if(suite=="line" || suite=="edge")
                {
                    var last=r.Steps.Last(f=>f.Us<common);
                    Require(last.P==last.T && last.V==default,"unsettled line");
                }
            }
            if(name=="C")baseline=r;
            else
            {
                int offset=name=="D"?4000:0;
                Require(r.Map.Zip(baseline!.Map).All(pair=>pair.First.MappedUs+offset==pair.Second.MappedUs),
                    "mapped input");
                if(name!="D" && baseline.Steps.All(f=>(f.Mask&8)==0))
                    Require(r.Steps.SequenceEqual(baseline.Steps),"nonbinding limit changed motion");
            }
            long first=frame6;
            foreach(var f in r.Steps)Save6(f.Us,f.Due,f.Mask,f.T,f.X,f.P,f.I,f.V);
            bool cap=r.Steps.Any(f=>(f.Mask&24)!=0);
            runs.Add(new{name,clock,first,count=frame6-first,r.Marker,r.ExitUs,r.Missed,r.Late,
                map=r.Map.Select(a=>a.MappedUs),events=r.Events,score=evaluate?.Invoke(name,r.Events,cap)});
        }
        if(m0)
        {
            long first=frame6;
            var t=Replay14.Play(input,observe:f=>{
                if(f.AtUs<common && f.CoreRan)
                    Save6(f.AtUs,f.CoreDueUs!.Value,0,f.T,f.X,f.P,f.I,default);
            });
            Require(t.CompletedUs.Length==1 && t.Events.All(e=>e.AtUs<common),"M0 ledger");
            runs.Add(new{name="M0",first,count=frame6-first,events=t.Events,score=evaluate?.Invoke("M0",t.Events,false)});
        }
        index6.WriteLine(JsonSerializer.Serialize(new{key=cases6,suite,parameters,input,skip,runs}));
        cases6++;paths6+=runs.Count;
    }

    private sealed record Line6(string id,int speed,int axis,int phase,int batch,string mode,string stress,
        int pivot,int stop,Input[] input,long[] missed);

    private static void Lines6()
    {
        string prior=Path.GetFullPath(Path.Combine(Evidence,"..","..","20261224-m-study-a-p3-r3",
            "evidence","cases.jsonl.gz"));
        using var reader=new StreamReader(new GZipStream(File.OpenRead(prior),CompressionMode.Decompress));
        // The next record after these 4,098 is outside this synthetic study.
        for(int n=0;n<4098;n++)
        {
            var x=JsonSerializer.Deserialize<Line6>(reader.ReadLine()!)!;
            Require(x.id is "line" or "fixed" or "dither","synthetic scope");
            Capture6(x.id=="line"?"line":"edge",
                new{x.id,x.speed,x.axis,x.phase,x.batch,x.mode,x.stress,x.pivot,x.stop},
                x.input,x.missed.ToHashSet(),release:x.mode=="up");
        }
        Require(paths6==13704,"matrix count");
        Console.WriteLine($"PASS {cases6} historical inputs, {paths6} replays including C UP");
    }

    internal static void RunA6()
    {
        TestMetrics();
        using var sw=new StreamWriter(New6("cases6.jsonl.gz"));
        using var bw=new BinaryWriter(New6("steps6.bin.gz"));
        index6=sw;frames6=bw;
        Lines6();
        Routes6();
        Micro6();
        Shapes6();
        Console.WriteLine($"PASS A-P6 {cases6} cases, {paths6} runs, {frame6} frames");
    }
}
