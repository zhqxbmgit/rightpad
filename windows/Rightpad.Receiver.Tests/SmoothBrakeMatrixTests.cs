using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class SmoothBrakeTests
{
    private static readonly SmoothBrakeParameters Stress = new(20000,30000,10,.25,1,.01,.1);

    private static IEnumerable<SmoothBrakeParameters> Parameters()
    {
        double[] min = [20000,100,8,.25,1,.01,.1], max = [320000,30000,100,2,3,2,10];
        double[] defaults = [160000,15000,16,1,1.25,.5,2];
        static SmoothBrakeParameters From(double[] a) => new(a[0],a[1],a[2],a[3],a[4],a[5],a[6]);
        Equal(From(defaults), SmoothBrakeParameters.Default, "recommendation");
        yield return From(defaults);
        for (int i=0;i<7;i++)
        {
            double[] a = [..defaults];
            foreach (double bad in new[]{Math.BitDecrement(min[i]),Math.BitIncrement(max[i]),0,-1,
                double.NaN,double.PositiveInfinity,double.NegativeInfinity})
            {
                a[i]=bad;
                Check(!From(a).IsValid, "invalid setting");
            }
            a[i]=min[i]; yield return From(a);
            a[i]=max[i]; yield return From(a);
        }
        for (int mask=0;mask<128;mask++)
            yield return From(min.Select((v,i)=>(mask & (1<<i))==0 ? v : max[i]).ToArray());
        yield return Stress;
        yield return Stress with { Brake=3 };
        yield return new(TauMs:8,DampingRatio:2);
    }

    private static void Matrix()
    {
        int errors=0;
        foreach (var cadence in Enum.GetValues<Cz1Cadence>())
        {
            int cases=0, failures=0, longest=0;
            foreach (var p in Parameters())
            foreach (string path in new[]{"stop","slow","reverse","lift"})
            {
                cases++;
                var d=new SmoothBrakeDynamics(new(p,cadence));
                int dt=d.PeriodMs, settled=0, xSum=0, ySum=0;
                bool returningX=false, returningY=false, rejected=false;
                // A 3:1 diagonal with half-count ties, then a held stop, reversal or UP.
                double end=path=="slow" ? 1.5 : 150.5;
                double final=path=="reverse" ? -31.5 : end;
                for(int ms=dt;ms<=6000;ms+=dt)
                {
                    double x=ms<120 ? end*ms/120 : final;
                    var old=d.Position;
                    if(path=="lift" && ms==120) d.Lift(ms);
                    bool done=d.Step(ms,x,-x/3,x,-x/3);
                    var delta=d.Delta();
                    d.Commit(delta.X,delta.Y);
                    xSum+=delta.X; ySum+=delta.Y;
                    double dx=d.Position.X-old.X, dy=d.Position.Y-old.Y;
                    bool forward=path!="reverse" || ms<120;
                    // The two axis stops are independent. Check each axis from
                    // its own first reverse step, including the integer output.
                    if(!forward && dx<0) returningX=true;
                    if(!forward && dy>0) returningY=true;
                    bool failed = !double.IsFinite(dx+dy) ||
                        Math.Sqrt(dx*dx+dy*dy)>p.MaxVelocity*dt/1000+1e-9 ||
                        (forward && (dx < -1e-10 || dy>1e-10 || d.Position.X>x+1e-10 || d.Position.Y < -x/3-1e-10)) ||
                        (returningX && (dx>1e-10 || delta.X>0 || d.Position.X<final-1e-10)) ||
                        (returningY && (dy< -1e-10 || delta.Y<0 || d.Position.Y> -final/3+1e-10)) ||
                        (settled!=0 && (delta!=(0,0) || d.Position!=old));
                    if(failed)
                    {
                        failures++; rejected=true;
                        Console.WriteLine($"F3 FAIL {cadence} {p} {path} t={ms} before={old} after={d.Position} target={x}");
                        break;
                    }
                    if(ms>=120 && d.Position==(final,-final/3) && (path!="lift" || done))
                    {
                        if(settled==0) settled=ms;
                        if(done || ms>=settled+200) break;
                    }
                }
                if(rejected) continue;
                if(settled==0 || xSum!=ZhqTrackpadDynamics.JavaRound(final) || ySum!=ZhqTrackpadDynamics.JavaRound(-final/3))
                {
                    failures++;
                    Console.WriteLine($"F3 END {cadence} {p} {path} {d.Position} {xSum} {ySum}");
                }
                longest=Math.Max(longest,settled);
            }
            Console.WriteLine($"F3 matrix {cadence} cases={cases} errors={failures} latestEndpointMs={longest}");
            errors+=failures;
        }
        Equal(0,errors,"corner guards and final quantization");
    }

}
