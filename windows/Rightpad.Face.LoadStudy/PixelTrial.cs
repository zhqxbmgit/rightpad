using Rightpad.Face.Binocular;
using Rightpad.Face.Camera;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

internal static class PixelTrial
{
    private static void Exact(byte[][] drawings)
    {
        var raw=new byte[EyeCrop.Bytes];
        var baseline=new byte[FrameBridge.Reduced];
        var reduced=new byte[FrameBridge.Reduced];
        var reference=new VideoRotation(1920,1080);
        var candidate=new PixelKernel();
        int cases=0;
        void AssertImage(byte[] source) {
            FrameBridge.Reduce(source,baseline);
            PixelKernel.Reduce(source,reduced);
            Require(baseline.AsSpan().SequenceEqual(reduced),"Reduction mismatch");
            var expected=reference.Apply(baseline,EyeCrop.Angle);
            var actual=candidate.Rotate(reduced);
            Require(expected.AsSpan().SequenceEqual(actual),"Rotation mismatch");
            reference.Clear();candidate.Clear();
            Require(candidate.Empty,"Pixel cleanup");
            cases++;
        }
        try {
            foreach(var picture in drawings) AssertImage(picture);
            AssertImage(raw);
            Array.Fill(raw,(byte)255);
            AssertImage(raw);
            for(int i=0;i<raw.Length;i++) raw[i]=(byte)((i/4+i/15360)%2==0 ? 255 : i%4);
            AssertImage(raw);
            var random=new Random(206);
            for(int n=0;n<8;n++) { random.NextBytes(raw); AssertImage(raw); }
            bool Denied(Span<byte> input,Span<byte> output) {
                try { PixelKernel.Reduce(input,output); return false; }
                catch (InvalidDataException) { return true; }
            }
            Require(Denied(raw.AsSpan(4),reduced) && Denied(raw,reduced.AsSpan(4)) &&
                Denied(raw,raw.AsSpan(0,reduced.Length)),"Geometry validation");
            Console.WriteLine($"PASS {cases} exact UHD reductions and rotations, 2 x {reduced.Length} bytes each, overlap, lengths and clearing");
        } finally {
            Array.Clear(raw); Array.Clear(baseline); Array.Clear(reduced); reference.Clear();candidate.Clear();
        }
    }

    internal static async Task Run(byte[][] drawings)
    {
        Exact(drawings);
        var rows=new List<object>();
        // Reverse the sequence in the second half, with a fresh CPU session
        // and fresh worker each time. Report elapsed CPU separately from rate.
        foreach(string name in new[]{"reference","vector","vector40","vector40","vector","reference"})
        {
            var bench=new Bench(Mode.On,12,drawings,vector:name!="reference",fixed40:name=="vector40");
            var run=await bench.Run();
            var flow=run.Flow!;
            double cost=(run.Resources.HostCpuMs+run.Resources.LocatorCpuMs)/flow.Fresh;
            Require(run.Released && flow.Fresh>0 && flow.Classifier!=null,"Invalid work");
            rows.Add(new {Name=name,Run=run,CpuMsPerFresh=cost});
            Console.WriteLine($"DRAWING {name} hz={flow.EffectiveHz:F2} cores={run.Resources.AverageLogicalCores:F3} "+
                $"cpuMs={cost:F3} pixelsMs={flow.ResizeRotate!.MeanMs:F3} ageP95Ms={flow.Age!.P95Ms:F1} "+
                $"maxGapMs={flow.MaxGapMs:F1} stalls={flow.Gap100Ms}");
        }
        Host.Save("pixels.json",new {
            Scope="非个人绘图，固定 60 Hz 构造源，预热 4 秒，每段测量 12 秒。未测游戏、摄像头和本人模型。",
            Rows=rows
        });
    }
}
