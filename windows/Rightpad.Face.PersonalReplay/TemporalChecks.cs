using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Hand-built, dimensionless changes. No sample files, UI or external clock.
internal static class TemporalChecks
{
    private static readonly long Begin=T(4000);
    private static long At(int ms)=>Begin+T(ms);
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("P3q temporal "+reason);
    }

    private static Sample[] Make(Func<int,(double L,double R)> change,int step=20)
    {
        List<Sample> data=[];
        for(int ms=step;ms<4300;ms+=step)
        {
            var (l,r)=change(ms);
            long at=At(ms);
            data.Add(new(data.Count+1,at,at+T(4),at+T(8),
                Fixtures.Eye(11+18*l,20-3*l,mask:0),Fixtures.Eye(24+18*r,23-3*r,mask:0)));
        }
        return data.ToArray();
    }

    private static double?[] RunOn(Sample[] data,bool changeReview=false)
    {
        var window=new Pair(At(changeReview?3520:3160),At(4500),changeReview?Side.Right:Side.None,
            PairState.Missing,0,null,null);
        var frames=data.Select(f=>new TrialFrame(f,default,default,BreakReason.None)).ToArray();
        var curves=new EyeCurves(changeReview?4:0,window,frames,Replay.Run(data),
            changeReview?Review.Followed:Review.Uncertain,Begin);
        return TemporalEvidence.Extract(curves);
    }

    internal static void Run()
    {
        static (double,double) Hold(int ms)=>ms is >=3300 and <3600?(2,1.25):(0,0);
        var data=Make(Hold);
        var trace=RunOn(data);
        int Index(int ms)=>Array.FindIndex(data,f=>f.At==At(ms));
        Need(trace.Length==data.Length && trace.Take(Index(3080)).All(x=>x==null) &&
            trace[Index(3080)]==0,"opening and observed rest");
        Need(trace[Index(3360)]==0 && trace[Index(3380)]==.75 && trace[Index(3600)]==0,
            "both narrow, smaller sustained lead, immediate loss");
        var mirror=RunOn(data.Select(f=>f with {Left=f.Right,Right=f.Left}).ToArray());
        Need(trace.Select(x=>-x).SequenceEqual(mirror),"mirror and unequal resting levels");
        Need(trace.SequenceEqual(RunOn(data,true)),"independent of answer, slot and prompt");
        foreach(int end in new[]{3060,3360,3380,3540,3600,3680})
        {
            int n=Index(end)+1;
            Need(RunOn(data[..n]).SequenceEqual(trace.Take(n)),"prefix changed");
        }
        foreach(int step in new[]{10,16,25,33,40,55,65})
        {
            var stream=Make(Hold,step);
            int first=Array.FindIndex(stream,f=>f.At>=At(3300));
            int expected=Array.FindIndex(stream,f=>f.At-stream[first].At>=T(80));
            Need(Array.FindIndex(RunOn(stream),x=>x>0)==expected,"capture span, not frame count");
        }

        // An equal ramp shifted by up to the observation span catches up
        // before there is a sustained lead. Offset reopening stays neutral.
        static double Ramp(int t)=>t<0?0:t<80?1+t/80.0:t<180?2:t<260?2-(t-180)/80.0:0;
        foreach(int lag in new[]{0,20,40,60,80})
        {
            var blink=RunOn(Make(ms=>(Ramp(ms-3300),Ramp(ms-3300-lag))));
            Need(blink.Skip(Index(3080)).All(x=>x==0),"shifted bilateral contraction");
        }
        var reopen=RunOn(Make(ms=>(ms is >=3300 and <3440?2:0,ms is >=3300 and <3740?2:0)));
        Need(reopen.Skip(Index(3080)).All(x=>x==0),"no lead during long asymmetric reopening");
        var conflict=RunOn(data.Select(f=>f.At>=At(3300) && f.At<At(3600)?
            f with {Right=f.Right with {BandPct=14}}:f).ToArray());
        Need(conflict.Skip(Index(3080)).All(x=>x==0),"opposite leads in two channels");
        var weak=RunOn(Make(ms=>ms is >=3300 and <3600?(.9,.1):(0,0)));
        Need(weak.Skip(Index(3080)).All(x=>x==0),"no over-line eye");
        var repeat=RunOn(Make(ms=>ms switch
        {
            >=3300 and <3420=>(2,1),
            >=3420 and <3460=>(1.25,1),
            >=3460 and <3660=>(2,1),
            >=3760 and <4000=>(1,2),
            _=>(0,0)
        }));
        Need(repeat[Index(3380)]==1 && repeat[Index(3420)..Index(3760)].All(x=>x==0) &&
            repeat[Index(3840)]==-1,"fall, incomplete recovery and new episode");

        var cold=Make(ms=>ms<3000?(3,3):Hold(ms));
        Need(RunOn(cold).All(x=>x==null),"reference unavailable");
        var loss=data.Select(f=>f.At==At(3360)?f with {Right=f.Right with {BandPct=null}}:f).ToArray();
        var skip=data.Select(f=>f.At>=At(3360)?f with {Seq=f.Seq+1}:f).ToArray();
        var gap=data.Where(f=>f.At<At(3360) || f.At>=At(3420))
            .Select((f,i)=>f with {Seq=i+1}).ToArray();
        var late=data.Select(f=>f.At>=At(3360)?f with
            {Measured=Math.Max(f.Measured,At(3460)),Received=Math.Max(f.Received,At(3460))}:f).ToArray();
        foreach(var interrupted in new[]{loss,skip,gap,late})
        {
            var values=RunOn(interrupted);
            int start=Array.FindIndex(interrupted,f=>f.At>=At(3360));
            int ready=Array.FindIndex(interrupted,f=>f.At==At(3680));
            Need(values[start..ready].All(x=>x==null) && values[ready]==0,"cut until fresh rest");
        }

        // Counterexample: a later catch-up is identical through the early
        // evidence. Keep the misleading prefix visible, never erase it.
        var delayed=RunOn(Make(ms=>ms is >=3440 and <3600?(2,2):Hold(ms)));
        int split=Index(3440);
        Need(delayed.Take(split).SequenceEqual(trace.Take(split)) && delayed[split-1]>0 &&
            delayed[split]==0,"unresolvable long lag and causal cancellation");
        Console.WriteLine("PASS P3q temporal: paired envelope, clocks, prefix, recovery, cuts, delayed counterexample");
    }
}
