using System.Diagnostics;
using Rightpad.Face.LightStudy;
using Rightpad.Face.LightStudyNext;
using Rightpad.Face.Natural;
using static Rightpad.Face.MotionStudyNext.Program;

namespace Rightpad.Face.MotionStudyNext;

internal static class Checks
{
    internal static void Tests()
    {
        // A tiny numeric contract independent of the raster generator and event scorer.
        static Eye Sample(double d,int mask=7)
        {
            Boundary b=new(-10+.65*d,10-.35*d);
            return new(b.Height,b,(mask&1)>0?b:null,(mask&4)>0?b:null,b);
        }
        var quiet=new Pair(Sample(0),Sample(0),7,7,false,0);
        var close=quiet with {L=Sample(8)};
        foreach(var t in Evaluation.Routes.Skip(1))
        {
            var decision=new Decision(t);
            long time=0;
            Output Next(Pair p,Stop stop=Stop.None)
            {
                time+=21_000;
                return decision.Step(p,time,time+60_000,stop);
            }
            foreach(var stop in new[]{Stop.None,Stop.Age,Stop.Clock,Stop.Geometry,Stop.Jump,Stop.Timeout})
            {
                decision.Reset();
                for(int i=0;i<6;i++)Require(Next(quiet).Direction==0,"rest");
                for(int i=0;i<6;i++)Next(close);
                var on=Next(close);
                Require(on.At(time+59_999)==1&&on.At(time+60_000)==0,"no-frame expiry");
                Require(Next(default,stop).Direction==0,"cut");
                for(int i=0;i<7;i++)Require(Next(close).Direction==0,"no carry");
                Require(Next(quiet).Direction==0,"reopening");
            }
            decision.Reset();
            for(int i=0;i<6;i++)Next(quiet);
            for(int i=0;i<9;i++)Require(Next(close with {R=Sample(7)}).Direction==0,"blink");
            decision.Reset();
            for(int i=0;i<6;i++)Next(quiet);
            for(int i=0;i<7;i++)Next(close);
            Require(Next(quiet with {L=Sample(5)}).Direction==0,"reversal");
            if(t==Route.Zones)
            {
                decision.Reset();
                for(int i=0;i<6;i++)Next(quiet with {L=Sample(0,3)});
                Require(Next(close with {L=Sample(8,6)}).State==Stop.Mask,"changing support");
            }
        }
        Console.WriteLine("PASS non-raster state contracts, gaps at active state, loss, expiry, reverse, blink, flank switch");
    }

    internal static void Timing()
    {
        using var file=Csv("timing","surface,path,n,p50us,p95us,p99us,allocBytesPerPair,sum");
        var g=new Surfaces(false);
        foreach(int level in new[]{0,1})
        {
            var s=new Scene("bench","bench",level,Effect.Plain,[]);
            var (a,b,_,_)=g.Paint(s,0,0,false);
            var l=a!.Value;var r=b!.Value;
            var (dy,dx)=Math.SinCos(Math.Atan2(l.Y-r.Y,l.X-r.X));
            Axis axis=new(dx,dy);
            var x=Comparison.Original(l);var y=Comparison.Original(r);
            var m=new TailMotion(true);
            long tick=1_000_000;
            Measure("Original",()=>m.Observe(g.Raw,x,y,tick+=22_000,tick+12_000)?.SpanMs??-1);
            foreach(var t in new[]{Route.Band,Route.C,Route.F})
            {
                double Read(EyeSite site)=>(t switch
                {
                    Route.Band=>TailPixels.Measure(g.Raw,site.X,site.Y,dx,dy,site.Width),
                    Route.C=>LightMeter.Measure(g.Raw,site,axis,Method.CenterAgreement).Height,
                    _=>ContourMeter.Measure(g.Raw,site,axis,Guard.Relative).Height
                })??-1;
                Measure(t.ToString(),()=>Read(l)+Read(r));
            }
            var reader=new Reader();
            int n=0;
            var routes=Evaluation.Routes.Select(t=>new Decision(t)).ToArray();
            Measure("All",()=>
            {
                var c=new Clock(++n,tick+=22_000,tick+31_000,tick+12_000);
                var (p,cut)=reader.Read(g.Raw,c,l,r);
                double sum=0;
                foreach(var d in routes)sum+=d.Step(p,c.Capture,c.Until,cut).Ready?1:0;
                return sum;
            });
            void Measure(string name,Func<double> read)
            {
                const int count=300;
                long[] times=new long[count];
                double sum=0;
                for(int i=0;i<60;i++)sum+=read();
                long startBytes=GC.GetAllocatedBytesForCurrentThread();
                for(int j=0;j<count;j++)
                {
                    long at=Stopwatch.GetTimestamp();
                    sum+=read();
                    times[j]=Stopwatch.GetTimestamp()-at;
                    if(j%12==11)Thread.Sleep(2);
                }
                double bytes=(GC.GetAllocatedBytesForCurrentThread()-startBytes)/(double)count;
                Array.Sort(times);
                string Q(int p)=>F(1e6*times[count*p/100-1]/Stopwatch.Frequency);
                file.WriteLine($"{level},{name},{count},{Q(50)},{Q(95)},{Q(99)},{F(bytes)},{F(sum)}");
            }
        }
        Console.WriteLine("PASS one-thread timing");
    }
}
