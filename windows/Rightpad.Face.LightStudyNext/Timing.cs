using System.Diagnostics;
using Rightpad.Face.LightStudy;
using Rightpad.Face.Natural;
using static Rightpad.Face.LightStudyNext.Program;

namespace Rightpad.Face.LightStudyNext;

internal static class Timing
{
    internal static void Run()
    {
        using var file = Csv("timing", "scene,path,iterations,p50us,p95us,p99us,bytesPerPair,checksum");
        var source = new Scenes(false);
        var pixels = source.Pixels;
        var trial = new Trial("bright","still",Fault.Plain,Move.Still,1,1);
        // E rejects the normal-light texture. Keep that failure explicit,
        // then use a low-light surface all three can measure as the positive control.
        var bright = source.Draw(trial,0);
        Check(ContourMeter.Measure(pixels,bright.Left.Site,bright.Axis,Guard.Absolute).Height == null &&
            ContourMeter.Measure(pixels,bright.Left.Site,bright.Axis,Guard.Relative).Height > 0,
            "absolute guard rejects bright texture");
        var first = source.Draw(trial with { L = .182, R = .266 },0);
        CheckGeometry(pixels, first);
        foreach (var c in new[] { trial, new Trial("lowStress","lash",Fault.Lash,Move.Left,.157,.238),
            new Trial("lowStress","shade",Fault.Shade|Fault.Glint,Move.Right,.238,.157) })
        {
            var (l,r,axis,_,_,_) = source.Draw(c,12);
            var left = Comparison.Original(l.Site);
            var right = Comparison.Original(r.Site);
            var window = new TailMotion(true);
            long tick = 1_000_000;
            double Read(Test t, EyeSite? site) => (t switch
            {
                Test.D or Test.E or Test.F => ContourMeter.Measure(pixels, site, axis, GuardFor(t)).Height,
                Test.B7 => FactorProbe.Measure(pixels, site, axis, Method.GradientPair, out int count, out _)
                    .Center is {} b && count >= 7 ? b.Height : null,
                _ => Comparison.Read((Pathway)t, pixels, site, axis).Value
            }) ?? -1;
            foreach (var t in new[]{Test.Band, Test.Motion, Test.A, Test.B, Test.C, Test.B7, Test.D, Test.E, Test.F})
                Time(file,c.Name,t.ToString(),()=>Read(t,l.Site)+Read(t,r.Site));
            Time(file,c.Name,"OriginalWindow",()=>
            {
                tick += 21_000;
                return window.Observe(pixels,left,right,tick,tick+11_000)?.SpanMs ?? -1;
            });
        }
        Console.WriteLine("PASS contour invalid-input checks and one-thread timing");
    }

    private static void CheckGeometry(byte[] pixels, Picture pic)
    {
        EyeSite s = pic.Left.Site!.Value;
        var axis = pic.Axis;
        foreach (var guard in Enum.GetValues<Guard>())
        {
            var valid = ContourMeter.Measure(pixels,s,axis,guard);
            Check(valid.Height is > 0 &&
                ContourMeter.Measure(pixels,null,axis,guard).Status == Failure.Missing &&
                ContourMeter.Measure(pixels,s with { Width = double.NaN },axis,guard).Status == Failure.InvalidGeometry &&
                ContourMeter.Measure(pixels,s with { Width = 79 },axis,guard).Status == Failure.InvalidGeometry &&
                ContourMeter.Measure(pixels,s with { Width = 385 },axis,guard).Status == Failure.InvalidGeometry &&
                ContourMeter.Measure(pixels,s,default,guard).Status == Failure.InvalidGeometry &&
                ContourMeter.Measure(pixels.AsSpan(0,100),s,axis,guard).Status == Failure.InvalidGeometry &&
                ContourMeter.Measure(pixels,s with { X = 1 },axis,guard).Status == Failure.Bounds &&
                ContourMeter.Measure(pixels,s with { Y = 150 },axis,guard).Status == Failure.Clipped &&
                ContourMeter.Measure(pixels,s,axis,guard) == valid, $"contour contract {guard}, status {valid.Status}");
        }
    }

    private static void Time(StreamWriter file, string scene, string name, Func<double> read)
    {
        const int n = 320;
        double sum = 0;
        var times = new long[n];
        for (int i = 0; i < 64; i++) sum += read();
        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < n; i++)
        {
            long start = Stopwatch.GetTimestamp();
            sum += read();
            times[i] = Stopwatch.GetTimestamp()-start;
            if ((i&15)==15) Thread.Sleep(1);
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread()-startBytes;
        Array.Sort(times);
        string Quantile(double q) => F(times[(int)Math.Ceiling(q*n)-1]*1e6/Stopwatch.Frequency);
        file.WriteLine($"{scene},{name},{n},{Quantile(.5)},{Quantile(.95)},{Quantile(.99)},{F(bytes/(double)n)},{F(sum)}");
    }
}
