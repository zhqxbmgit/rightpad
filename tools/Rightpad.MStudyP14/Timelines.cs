using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseFourteen
{
    // Synthetic trace for auditing clock order and the three components of T-I.
    // Every coordinate is relative to one DOWN. Do not export personal samples.
    private static object Timelines()
    {
        List<Input> motion=[D()];
        for(int t=8;t<=160;t+=8) motion.Add(M(t,t/8f,-t/16f));
        motion.Add(M(168,19.75f,-10));
        motion.Add(U(176,19.5f,-10));
        var path=motion.ToArray();
        HashSet<long> skip=[72000,73000,74000,75000,76000];
        var forward=new Point2(2/Math.Sqrt(5),-1/Math.Sqrt(5));
        string file=Evidence("p14-timeline.jsonl");
        int count=0;
        using(var writer=new StreamWriter(File.Open(file,FileMode.CreateNew,FileAccess.Write)))
        {
            void Save(string id,Frame14 f,ServoStep? servo=null)
            {
                var reconstruction=f.T-f.X;
                var tracking=f.X-f.P;
                var quantization=f.P-f.I;
                var total=f.T-f.I;
                Check(Axis(reconstruction+tracking+quantization-total)<1e-10,"position accounting");
                object Describe(Point2 d) => new {vector=d,norm=Length(d),along=d.Dot(forward),
                    side=d.Dot(new(-forward.Y,forward.X))};
                writer.WriteLine(JsonSerializer.Serialize(new {id,frame=f,servo,
                    reconstruction=Describe(reconstruction),tracking=Describe(tracking),
                    quantization=Describe(quantization),total=Describe(total)}));
                count++;
            }
            void Full(string id,FirSpec? fir=null)
            {
                List<Admission14> points=[];
                var trace=Replay14.Play(path,fir,cinematic:id=="C-Z1",missed:skip,admit:points.Add,
                    observe:f=>Save(id,f));
                int delay=id=="C-Z1" ? 12000 : 8000;
                Check(points.All(p=>p.MappedUs==p.StampUs+delay),"mapped clock");
                writer.WriteLine(JsonSerializer.Serialize(new {id,points,trace}));
            }
            Full("C-Z1");
            Full("M0");
            foreach(var spec in FirSpec.All) Full(spec.Id,spec);
            foreach(var spec in new HeldSpec[]{new(12,4),new(8,4),new(8,2),new(8,1)})
            {
                var held=Probe14.Held(path,spec,skip);
                var output=Probe14.Quantize(held,spec.DelayMs*1000L,spec.StepMs,false);
                int k=0;
                Point2 sent=default;
                foreach(var f in held)
                {
                    if(k<output.Length && output[k].AtUs==f.AtUs)
                    {
                        sent+=new Point2(output[k].X,output[k].Y);
                        k++;
                    }
                    Save($"held-{spec.DelayMs}-{spec.StepMs}",
                        new(f.AtUs,f.DueUs,true,false,f.T,f.X,f.Step.P,sent,f.Step.V,false,false,false),f.Step);
                }
                Check(k==output.Length,"held submission timeline");
            }
        }
        return new {file=Path.GetFileName(file),sha256=FileHash(file),frames=count,
            input=path,skippedUs=skip.Order().ToArray()};
    }
}
