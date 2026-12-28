using static Rightpad.Face.Natural.Clock;
using Eye=Rightpad.Face.Natural.LeftMechanism.Eye;
using Frame=Rightpad.Face.Natural.LeftMechanism.Frame;
using Result=Rightpad.Face.Natural.LeftMechanism.Result;
using OrderState=Rightpad.Face.Natural.LeftMechanism.Status;

namespace Rightpad.Face.Natural;

internal static class LeftMechanismChecks
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("P3s left "+reason);
    }

    private static Eye E(double s=0,double n=0)=>new(10+20*s,20-8*n);
    private static Frame[] Make(Func<int,Eye> left,Func<int,Eye> right,int count=8,int step=20)
    {
        return Enumerable.Range(0,count).Select(i=>
        {
            long at=T(1000+i*step);
            return new Frame(i+1,at,at+T(8),left(i),right(i));
        }).ToArray();
    }

    private static Result[] Trace(Frame[] frames)
    {
        var study=new LeftMechanism();
        return frames.Select(study.Step).ToArray();
    }

    internal static void Run()
    {
        // Two curves with equal sums, extremes and endpoints. Exchange only
        // which signal gets which curve. The companion follows in both cases.
        static double Split(int i)=>i<2?0:i<6?0.75:1;
        static double Step(int i)=>i<3?0:1;
        static Eye Follow(int i)=>E(Step(i)/2,Step(i)/2);
        var a=Make(i=>E(Split(i),Step(i)),Follow);
        var b=Make(i=>E(Step(i),Split(i)),Follow);
        Need(a.Sum(f=>f.Left.Squint)==b.Sum(f=>f.Left.Squint) &&
            a.Sum(f=>f.Left.Band)==b.Sum(f=>f.Left.Band) && a[0]==b[0] && a[^1]==b[^1],"matched construction");
        var trace=Trace(a);
        var final=trace[^1];
        Need(final.Left.Index==.5 && final.Right.Index==0 && final.Contrast==.25 &&
            Trace(b)[^1].Contrast==-.25,"different order despite identical means");
        var mirror=Trace(a.Select(f=>f with {Left=f.Right,Right=f.Left}).ToArray());
        Need(trace.Select(x=>-x.Contrast).SequenceEqual(mirror.Select(x=>x.Contrast)),"mirror");
        Need(Trace(Make(i=>new(28+4*Split(i),16-2*Step(i)),Follow,step:25))[^1]==final,
            "rescaled channels and still-observed order");

        var common=Trace(Make(i=>E(Split(i),Step(i)),i=>E(Split(i)/2,Step(i)/2)));
        Need(common[^1].Contrast==0,"common blink at unequal amplitudes");
        var down=Trace(Make(i=>E(0,Step(i)),i=>E(0,Step(i)/2)));
        Need(down[^1].Left.State==OrderState.NoProgress && down[^1].Contrast==null,"downward-looking proxy");
        var still=Trace(Make(i=>E(Split(i),Step(i)),_=>E()));
        Need(still[^1].Left.Index==.5 && still[^1].Contrast==null,"quiet opposite eye");

        // Late bilateral catch-up can share the entire available prefix.
        var twin=Trace(Make(i=>E(Split(i),Step(i)),i=>i<6?Follow(i):E(1,1)));
        Need(twin[..6].SequenceEqual(trace[..6]) && Trace(a[..6]).SequenceEqual(trace[..6]) &&
            trace[5].Contrast==.5 && twin[^1].Contrast==.25,"shared prefix and unequal order after catch-up");
        var returning=Trace(Make(i=>E(Split(i),Step(i)),i=>i==6?E(.5,.375):Follow(i)));
        Need(returning[6].Right.State==OrderState.Reversal && returning[7].Contrast==null,
            "partial reopening and renewed narrowing");
        var spike=Trace(Make(i=>E(i==2?1:0,Step(i)),Follow));
        Need(spike[^1].Left.State==OrderState.NoProgress,"single spike");
        var tiny=Trace(Make(i=>new(10+Split(i)/1024,20-Step(i)/1024),Follow));
        Need(tiny[^1].Contrast==final.Contrast,"tiny ordered noise can imitate a large signal");

        foreach(var bad in new[]{a[4] with {Left=new(null,12)},a[4] with {Right=new(15,null)},
            a[4] with {Left=new(double.NaN,18)},a[4] with {Delivered=a[4].At+T(100)},
            a[4] with {Delivered=a[4].At-1},a[4] with {Seq=9}})
        {
            var copy=a.ToArray();
            copy[4]=bad;
            var cut=Trace(copy);
            Need(cut[4].Left.State==OrderState.Interrupted && cut[^1].Left.State==OrderState.Warming &&
                cut[^1].Contrast==null,"no bridging missing, stale or skipped data");
        }
        var last=a[4];
        Result AfterGap(int gap)=>Trace([..a[..4],last with {
            At=a[3].At+T(gap),Delivered=a[3].Delivered+T(gap)}])[^1];
        Need(AfterGap(65).Left.State==OrderState.Measured && AfterGap(66).Left.State==OrderState.Interrupted,
            "capture interval");
        var edge=Trace(Make(i=>E(i>=1?1:0,Step(i)),Follow,count:11));
        Need(edge[9].Left.Index==1 && edge[10].Left.State==OrderState.NoProgress,"rolling 180 ms boundary");
        Console.WriteLine("PASS P3s left signal order, follow, blink, gaze proxy, catch-up, noise, loss and timing");
    }
}
