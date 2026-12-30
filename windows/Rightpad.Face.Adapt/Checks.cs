#if !ADAPT_CHECK
#error Constructed workflow only.
#endif
using System.Text.Json;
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

    // Artificial moving patterns only, no camera or previously retained pixels.
    private static IEnumerable<EyeFrame> Draw(int group)
    {
        var gray=new double[Pair];
        for (int k=0;k<80;k++)
        {
            for (int i=0;i<Size;i++)
            {
                int x=i%Width,y=i/Width;
                gray[i]=20+(3*x+5*y+group*7+k)%90;
                gray[i+Size]=140+(5*x+2*y+group*3-k+80)%90;
            }
            using var frame=EyeFrame.Aligned(22000+k*45000L,gray);
            yield return frame;
        }
    }

    private static void VerifyGeometry()
    {
        using var drawings=Draw(0).GetEnumerator();
        Require(drawings.MoveNext());
        var row=drawings.Current;
        var src=row.Values.ToArray();
        var dst=new double[Pair];
        var tmp=new double[Size];
        foreach (var test in Condition.Plan)
        {
            new Challenge(test).Render(row.Values.Span,dst,tmp);
            Require(row.Values.Span.SequenceEqual(src) && dst.All(x=>x is >=0 and <=255));
            if (test.Name=="original") Require(dst.SequenceEqual(src.Select(x=>(double)x)));
            if (test.Name=="x+4") Require(dst[0]==src[0] && dst[4]==src[0] && dst[Size+20]==src[Size+16]);
            if (test.Name=="y-2") Require(dst[0]==src[2*Width] && dst[Size-1]==src[Size-1]);
            if (test.Side>=0)
            {
                int offset=Size*(1-test.Side);
                Require(Enumerable.Range(offset,Size).All(i=>dst[i]==src[i]));
            }
            if (test.Name is "small" or "angle-10" or "blur7" or "large")
                Require(dst[..Size].Max()<110 && dst[Size..].Min()>=140);
            if (test.Name=="vertical+40")
                Require(dst[0]<src[0] && dst[Size-1]>src[Size-1]);
            if (test.Name=="shade50") Require(dst[32*Width]<.51*src[32*Width]);
            if (test.Name=="glare30") Require(dst[32*Width]>src[32*Width]);
        }
        Console.WriteLine("PASS geometry, eye isolation, bounds, illumination direction and immutable source");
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

    internal static void Verify(string path)
    {
        VerifyGeometry();
        VerifyScoring();
        var store=LocalStore.Generated(path);
        using var model=store.OpenCurrent(Family.Tcn);
        var source=Source(model.Info);
        Reject(()=>Source(model.Info with {Purpose="other"}));
        Reject(()=>Source(model.Info with {Parent=null}));
        Reject(()=>Source(model.Info with {TrainingSessions=[source,Guid.NewGuid()]}));
        Require(!FirstLesson(DateTime.UnixEpoch) && !FirstLesson(DateTime.UtcNow.AddYears(10)));
        // Under scratch/copies only, using constructed-only library and model.
        store.PreviewSamples(source).Confirm(DateTime.UnixEpoch,"constructed",Partition.Train,
            Prompt.Plan().Select(p=>new ClipInput(p.Group,Omission.None,Draw(p.Group))));
        var lesson=store.Inspect(source,false);
        var changed=lesson.Clips.ToArray();
        changed[16]=changed[16] with {Split=Partition.Train};
        Reject(()=>Run(store,model,lesson with {Clips=changed}));
        changed[16]=lesson.Clips[16] with {Excluded=Omission.Quality};
        Reject(()=>Run(store,model,lesson with {Clips=changed}));
        Reject(()=>Run(store,model,lesson with {Id=Guid.NewGuid()}));
        Reject(()=>store.LoadClip(source,16,Partition.Train));
        Console.WriteLine("PASS constructed archive, version, source, omitted segment and regression partition rejection");
        string generated=Run(store,model,lesson);
        using var report=JsonDocument.Parse(generated);
        var json=report.RootElement;
        Require(json.GetProperty("frames").GetInt32()==1920 && json.GetProperty("verified").GetInt32()==1920 &&
            json.GetProperty("rounds").GetArrayLength()==3 && json.GetProperty("controlError").GetDouble()<1e-5 &&
            json.GetProperty("scores").GetArrayLength()==Condition.Plan.Length &&
            json.GetProperty("scores").EnumerateArray().All(s=>
                s.GetProperty("stats").GetArrayLength()==SegmentScore.Columns.Split(' ').Length));
        Console.WriteLine("GENERATED "+generated);
        Console.WriteLine($"PASS CPU only, 24 synthetic clips, 1920 frames x {Condition.Plan.Length} conditions, original replay identical");
    }
}
