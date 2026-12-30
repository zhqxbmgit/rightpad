#if !AUGMENT_CHECK
#error Generated-only checks
#endif
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.Binocular.EyeCrop;

namespace Rightpad.Face.Adapt;

internal static class Checks
{
    private static void Reject(Action attempt)
    {
        try { attempt(); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Expected rejection");
    }

    private static void VerifyScoring()
    {
        var n=Phase.Rest; var l=Phase.Left; var r=Phase.Right;
        SegmentScore Sim(Cue cue, params Phase[] phases)
        {
            var cycle=new Cycle();
            var pixels=new float[Pair];
            for(int i=0;i<Pair;i++) pixels[i]=(i%7)*.2f;
            var rows=phases.Select((p,i)=>EyeFrame.Normalized(600000+i*30000L,pixels)).ToArray();
            try
            {
                var steps=phases.Select((p,i)=>{
                    var d=cycle.Receive(rows[i].RelativeUs,p);
                    return new LampStep((int)d.Light,(int)d.Start,(int)p,1,0,0,1);
                }).ToArray();
                return SegmentScore.Measure(new(0,0,cue,false),rows,steps,cycle.Denied.Sum());
            }
            finally { foreach(var row in rows) row.Dispose(); }
        }
        int Metric(SegmentScore s,string name) =>
            SegmentScore.Totals([s])[Array.IndexOf(SegmentScore.Columns.Split(' '),name)];
        Require(!SegmentScore.Inside(599999) && SegmentScore.Inside(600000) &&
            SegmentScore.Inside(2899999) && !SegmentScore.Inside(2900000));
        Require(Sim(Cue.LR,n,n,l,l,l,n,n,r,r,r,n,n).Exact);
        Require(Sim(Cue.Blink,n,n,l,l,Phase.Block,r,r,r,n,n).Exact);
        Require(Metric(Sim(Cue.LR,n,n,r,r,r,n,n),"unclear")==2);
        Require(Metric(Sim(Cue.HoldRight,n,n,l,l,l,n,n),"wrong")==1);
        Require(Metric(Sim(Cue.Blink,n,n,l,l,l,n,n),"blink")==1);
        Require(Metric(Sim(Cue.HoldLeft,n,n,l,l,l,n,n,l,l,l,n,n),"repeat")==1);
        Require(Sim(Cue.HoldLeft,n,n,l,l,l,Phase.Uncertain,l,l,l,n,n).Interrupted);
        Require(Sim(Cue.HoldLeft,n,n,l,l,l,l,l).NoRest);
        Require(Sim(Cue.HoldLeft,n,n,l,l,l,n,n).Short);
        Require(Metric(Sim(Cue.HoldLeft,n,n,n,n,n),"silent")==1);
        Console.WriteLine("PASS time boundaries, order, ambiguous pair, wrong side, blink, veto, repeat, hold and recovery");
    }

    internal static void Verify(LocalStore store)
    {
        VerifyScoring();
        using var model=store.OpenCurrent(Family.Tcn);
        Guid id=Source(model.Info);
        Reject(()=>Source(model.Info with {Purpose="other"}));
        Reject(()=>Source(model.Info with {TrainingSessions=[]}));
        Reject(()=>Source(model.Info with {Parent=null}));
        var source=File.ReadAllBytes(@"C:\rightpad-artifacts\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin");
        Require(Convert.ToHexString(SHA256.HashData(source))==
            "1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D");
        // Same positive rehearsal as Keep r23, encoded as aligned gray.
        // This only changes a procedural fixture's injected unilateral event.
        EyeFrame Draw(int g,int n)
        {
            var gray=new double[Pair];
            int frame=g==3 && n is >=97 and <101?n-6:n;
            var a=MemoryMarshal.Cast<byte,short>(source.AsSpan((g*144+frame)*8192,8192));
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                int k=y*256+x*2;
                gray[k]=gray[k+1]=gray[k+128]=gray[k+129]=128+30*a[y*64+x]/8192d;
            }
            return EyeFrame.Aligned(12500+n*25000,gray);
        }
        IEnumerable<EyeFrame> Rows(int g)
        {
            for(int i=0;i<144;i++)
            {
                using var row=Draw(g,i);
                yield return row;
            }
        }
        store.PreviewSamples(id).Confirm(DateTime.UnixEpoch,"generated",Partition.Train,
            Recorder.Plan.Select(p=>new ClipInput(p.Group,Omission.None,Rows(p.Group))));
        var lesson=store.Inspect(id,false);
        Require(Complete(lesson) && !FirstLesson(lesson.CapturedUtc));
        Reject(()=>store.LoadClip(id,16,Partition.Train));
        using var data=new Examples();
        using var f=Draw(16,0);
        Reject(()=>data.Add(Recorder.Plan[16],Enumerable.Repeat(f,80).ToArray()));
        Reject(()=>Trainer.Train("mixed",new EyeFrame[24][],out _,out _));
        var old=new Study.Screen("old",true,120,19,35,8,30);
        var good=new Study.Screen("pass",true,185,0,0,1,0);
        var bad=good with {BaselineOK=false,Good=201};
        Require(Study.Select(old,[bad,good])==good && Study.Select(old,[bad,good with{Silent=1}])==null &&
            Study.Select(old,[good with{Breaks=9},good with{Control=20},good with{Hazard=40}])==null);
        Console.WriteLine("PASS role, source, 16-group limit, regression lock, selection and abstention");
    }

    internal static void Validate(string result)
    {
        using var doc=JsonDocument.Parse(result);
        var json=doc.RootElement;
        var runs=json.GetProperty("runs").EnumerateArray().ToArray();
        Require(runs.Length==4 && json.GetProperty("names").GetArrayLength()==64);
        foreach(var row in runs)
        {
            Require(row.GetProperty("verified").GetInt32()==3456 && row.GetProperty("per").GetArrayLength()==64 &&
                row.GetProperty("rounds").GetArrayLength()==3);
        }
        Require(runs.Skip(1).All(row=>row.GetProperty("Parity").GetDouble()<=.0003 &&
            row.GetProperty("Accepted").GetArrayLength()==8));
        Console.WriteLine("PASS 3 isolated GPU fits, CPU repeat parity, 3456 constructed frames x 64 conditions x 4 sequential passes");
    }
}
