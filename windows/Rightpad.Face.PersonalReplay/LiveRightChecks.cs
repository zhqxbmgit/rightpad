using System.Diagnostics;
using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// The offline oracle and all timing measurements use hand-built data.
internal static class LiveRightChecks
{
    private static readonly long Begin=T(6100);
    private static long At(int ms)=>Begin+T(ms);
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("P3s live "+reason);
    }

    private static Supplement Gaps(double d,double width=100)=>
        new(null,width,(10-3*d)*width/100,(12-3*d)*width/100,(9-3*d)*width/100);
    private static (double,double) Wink(int ms)=>ms is >=3500 and <3800?(1.25,2):default;

    private static TrialFrame[] Make(Func<int,(double L,double R)> action,int step=25,
        Func<int,TrialFrame,TrialFrame>? edit=null,int end=4650)
    {
        var data=new List<TrialFrame>();
        Sample? prior=null;
        for(int ms=step;ms<=end;ms+=step)
        {
            var (l,r)=action(ms);
            long t=At(ms);
            var sample=new Sample(data.Count+1,t,t+T(10),t+T(20),
                Fixtures.Eye(11+18*l,20-3*l,mask:0),Fixtures.Eye(24+18*r,23-3*r,mask:0));
            var row=new TrialFrame(sample,Gaps(l),Gaps(r),BreakReason.None);
            if(edit!=null) row=edit(ms,row);
            var s=row.Frame;
            long measured=Math.Max(s.Measured,prior?.Received??0);
            s=s with {Measured=measured,Received=Math.Max(s.Received,measured)};
            Samples.ValidateFrame(s,prior);
            row.Left.Validate();
            row.Right.Validate();
            data.Add(row with {Frame=s});
            prior=s;
        }
        return data.ToArray();
    }

    private static LiveRightResult[] Compare(string name,TrialFrame[] rows)
    {
        // EyeCurves accepts no explicit breaks. Represent them as absent
        // measurements at exactly the original capture and delivery times.
        var replay=rows.Select(f=>f.Gap==BreakReason.None?f:new TrialFrame(
            f.Frame with {Left=PersonalTrial.Empty,Right=PersonalTrial.Empty},
            default,default,BreakReason.None)).ToArray();
        var window=new Pair(At(3300),rows[^1].Frame.Received+T(1000),Side.None,PairState.Missing,0,null,null);
        var block=new EyeCurves(0,window,replay,Replay.Run(replay.Select(f=>f.Frame)),Review.Uncertain,Begin);
        var scan=CandidateScan.Run(block,new SideScan(block));
        var lead=scan[Candidate.RightLead];
        var raw=scan[Candidate.Aperture];
        static Dictionary<int,long?> Right(CandidateStream s)=>
            s.Reports.Where(p=>p.Side==Side.Right).ToDictionary(p=>p.Index,p=>p.Origin);
        var hits=Right(lead);
        var old=Right(raw);
        var basis=block.Reviewed.Scan.Rest;
        bool references=basis!=null && new[]{Signal.GapA,Signal.GapB,Signal.GapC}
            .All(s=>block.Line(s,0).Reference!=null && block.Line(s,1).Reference!=null);
        var live=new LiveRight(Begin);
        var trace=new LiveRightResult[rows.Length];
        for(int i=0;i<rows.Length;i++)
        {
            var f=replay[i].Frame;
            var ready=f.At>=At(3000) && references;
            var relaxed=ready && lead.Observed[i] && basis!.Left.Size(f.Left).Any<=.65 &&
                basis.Right.Size(f.Right).Any<=.65;
            bool a=hits.TryGetValue(i,out long? start);
            bool b=old.TryGetValue(i,out long? prior);
            Need(!a || !b || start==prior,"shared crossing");
            var expected=new LiveRightResult(ready,lead.Available[i],a,b,relaxed,raw.Available[i],start??prior);
            trace[i]=live.Step(rows[i]);
            if(trace[i]!=expected) throw new InvalidDataException(
                $"P3s live fixture {name} #{i} got {trace[i]} expected {expected}");
        }
        return trace;
    }

    internal static void Run()
    {
        int cases=0,frames=0;
        LiveRightResult[] Check(string name,TrialFrame[] rows)
        {
            cases++;
            frames+=rows.Length;
            return Compare(name,rows);
        }
        var sample=Make(Wink);
        int Index(int ms)=>Array.FindIndex(sample,f=>f.Frame.At==At(ms));
        var trace=Check("steady",sample);
        Need(trace[Index(3000)] is {Ready:true,Relaxed:true,Available:false} &&
            trace[Index(3100)].Available && trace[Index(3600)]==
            new LiveRightResult(true,true,true,true,false,true,At(3500)) &&
            trace[Index(3625)] is {Available:false,OriginalAvailable:false} &&
            trace[Index(3800)] is {Relaxed:true,Available:false} && trace[Index(3900)].Available,
            "parallel clocks and availability before reporting");
        foreach(int step in new[]{10,16,20,30,33,40,50,65})
        {
            var rows=Make(Wink,step);
            var run=Check("cadence",rows);
            int hit=Array.FindIndex(run,x=>x.Lead);
            Need(hit>=0 && run[hit].Original && rows[hit].Frame.At-run[hit].Origin>=T(90) &&
                rows[hit].Frame.At-run[hit].Origin<T(90+step),"no additional confirmation clock");
        }
        var late=Check("abrupt late catch-up",Make(ms=>ms is >=3650 and <3800?(2,2):Wink(ms)));
        Need(late.Take(Index(3650)).SequenceEqual(trace.Take(Index(3650))) &&
            late[Index(3600)].Lead,"unobservable future catch-up");
        var opening=Check("70 percent reopening",Make(ms=>ms switch
        {
            >=3500 and <3600=>(2,2),
            >=3600 and <3800=>(1.4,2),
            _=>default
        }));
        var chase=Check("observed catch-up",Make(ms=>ms switch
        {
            >=3500 and <3600=>(1,2),
            >=3600 and <3625=>(1.5,2),
            >=3625 and <3800=>(2,2),
            _=>default
        }));
        Need(new[]{opening,chase}.All(run=>run.Count(x=>x.Original)==1 && !run.Any(x=>x.Lead)),
            "keep the two methods distinct");
        var both=Check("shared old lock",Make(ms=>ms is >=3500 and <3800?(2,2):default,
            edit:(ms,f)=>ms switch
            {
                >=3500 and <3625=>f with {Right=Gaps(1)},
                >=3625 and <3800=>f with {Right=Gaps(3)},
                _=>f
            }));
        Need(!both.Any(x=>x.Original) && both[Index(3625)] is {OriginalAvailable:false,Available:true} &&
            both[Index(3650)].Lead,"an old left pulse consumes only the old opportunity");
        foreach(int delay in new[]{210,220})
        {
            var edge=Check("deadline",Make(ms=>ms is >=3500 and <3800?(2,2):default,10,
                (ms,f)=>ms>=3500+delay && ms<3800?f with {Right=Gaps(3)}:f));
            Need(edge.Any(x=>x.Lead)==(delay==210),"240 ms inclusive deadline");
        }
        var two=Check("rearm",Make(ms=>ms is >=4100 and <4300?(0,2):Wink(ms)));
        Need(two.Count(x=>x.Lead)==2 && two.Count(x=>x.Original)==2,"rearm after fresh rest");
        var missing=Check("partial active gap",Make(Wink,edit:(ms,f)=>ms==3575?
            f with {Left=f.Left with {B=null}}:f));
        Need(!missing.Any(x=>x.Lead) && missing[Index(3625)].Original,"old may resume after geometry loss");
        foreach(var cut in new[]{"sequence","time","band","score","explicit","late","fresh"})
        {
            var rows=Make(Wink,edit:(ms,f)=>cut switch
            {
                "sequence" when ms>=3575=>f with {Frame=f.Frame with {Seq=f.Frame.Seq+1}},
                "band" when ms==3575=>f with {Frame=f.Frame with {Left=f.Frame.Left with {BandPct=null}}},
                "score" when ms==3575=>f with {Frame=f.Frame with {Right=f.Frame.Right with {Score=null}}},
                "explicit" when ms==3575=>f with {Gap=BreakReason.NoFace},
                "late" or "fresh" when ms==3575=>f with {Frame=f.Frame with {
                    Received=f.Frame.At+T(cut=="late"?100:99)}},
                _=>f
            });
            if(cut=="time") rows=rows.Where(f=>f.Frame.At<At(3575) || f.Frame.At>=At(3625))
                .Select((f,i)=>f with {Frame=f.Frame with {Seq=i+1}}).ToArray();
            var run=Check(cut,rows);
            Need(run.Any(x=>x.Lead)==(cut=="fresh") && run.Any(x=>x.Original)==(cut=="fresh"),
                "continuity and age boundary");
        }
        var noRest=Check("no rest",Make(ms=>ms<3000?(3,3):Wink(ms)));
        var scarce=Check("nineteen points",Make(Wink,edit:(ms,f)=>ms is >=500 and <2975?
            f with {Right=f.Right with {C=null}}:ms==2975?
            f with {Frame=f.Frame with {Received=At(3000)}}:f));
        Need(!noRest.Any(x=>x.Ready) && !scarce.Any(x=>x.Ready),"no late repair of absent reference");
        var rotating=Check("separate projection medians",Make(Wink,edit:(ms,f)=>ms>=3000?f:
            f with {Left=((ms/25)%3) switch
            {
                0=>f.Left with {A=null},
                1=>f.Left with {B=null},
                _=>f.Left with {C=null}
            }}));
        Need(rotating.Any(x=>x.Lead),"valid per-projection opening");
        Check("uneven preparation",Make(ms=>ms<3000 && ms%400<150?(3,3):Wink(ms),
            edit:(ms,f)=>f with {Left=Gaps(ms>=3000?Wink(ms).Item1:0,83+ms%17)}));
        Measure(sample,cases,frames);
    }

    // Wall time for constructed digit streams only. Separate the one-time
    // preparation cost from the steady-state incremental work.
    private static void Measure(TrialFrame[] sample,int cases,int frames)
    {
        const int rounds=64;
        int first=Array.FindIndex(sample,x=>x.Frame.At>=At(3000));
        long startup=0,steps=0,bytes=0;
        int lead=0;
        for(int k=0;k<rounds;k++)
        {
            var live=new LiveRight(Begin);
            for(int i=0;i<first;i++) live.Step(sample[i]);
            long start=Stopwatch.GetTimestamp();
            live.Step(sample[first]);
            startup+=Stopwatch.GetTimestamp()-start;
            long memory=GC.GetAllocatedBytesForCurrentThread();
            start=Stopwatch.GetTimestamp();
            for(int i=first+1;i<sample.Length;i++) if(live.Step(sample[i]).Lead) lead++;
            steps+=Stopwatch.GetTimestamp()-start;
            bytes+=GC.GetAllocatedBytesForCurrentThread()-memory;
        }
        Need(lead==rounds,"fixture repetitions");
        int count=rounds*(sample.Length-first-1);
        Console.WriteLine($"PASS P3s live fixtures={cases} frames={frames} repeats={rounds} "+
            $"freezeMeanMs={Ms(startup)/rounds:F4} steadySteps={count} "+
            $"steadyMeanUs={1000*Ms(steps)/count:F4} steadyBytesPerStep={(double)bytes/count:F2}");
    }
}
