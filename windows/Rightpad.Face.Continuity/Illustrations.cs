using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.EyeActions.Checks;

namespace Rightpad.Face.EyeActions;

internal static class Illustrations
{
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";

    // In a separate fixture, drive the real CPU locator, original rotation,
    // alignment and sampling. Only the TCN phases are synthetic.
    internal static void Verify(string root)
    {
        var scratch=Path.Combine(root,"scratch");
        var raw=DrawnFace.Create(Path.Combine(root,"evidence"));
        var blank=new byte[FrameBridge.Reduced];
        var two=new byte[FrameBridge.Reduced];
        var small=new byte[FrameBridge.Reduced];
        var kernel=new PixelKernel();
        var pixels=new float[EyeCrop.Pair];
        var crop=new TrackedCrop();
        try
        {
            PixelKernel.Reduce(raw,small);
            var one=kernel.Rotate(small);
            for(int i=3;i<blank.Length;i+=4) blank[i]=255;
            for(int y=0;y<1080;y++)
            {
                var row=one.AsSpan((y*1920+480)*4,960*4);
                row.CopyTo(two.AsSpan(y*1920*4));
                row.CopyTo(two.AsSpan((y*1920+960)*4));
            }
            Task.Run(()=>Locator.Run(Runtime,scratch,true,CancellationToken.None,async locator=>
            {
                long n=0;
                async Task<(Loss Why,Position Where,long Age)> Locate(byte[] source)
                {
                    long ticks=Stopwatch.GetTimestamp();
                    var key=new Ticket(1,++n,Time.Us(ticks),n,0);
                    var mesh=await locator.Ask(key,ticks,source);
                    // Never pair a missing or ambiguous image with the
                    // original raster. Only the single-face case has UHD.
                    var why=crop.Read(new HeldFrame(key,ReferenceEquals(source,one)?raw:[],false),
                        true,mesh,pixels,out var position);
                    Assert(why==Loss.None || pixels.AsSpan().IndexOfAnyExcept(0f)<0,"failed crop clears pixels");
                    return (why,position,Time.Now-key.ArrivalUs);
                }
                async Task<Position> Obtain(byte[] image,Loss wanted)
                {
                    Loss last=Loss.None;
                    for(int i=0;i<12;i++)
                    {
                        var found=await Locate(image);
                        if(found.Why==wanted) return found.Where;
                        last=found.Why;
                    }
                    throw new InvalidOperationException($"drawing expected {wanted}, got {last}");
                }
                await Obtain(one,Loss.None);
                var times=new List<long>();
                long at=1_000_000,seq=0;
                using var session=new Session(()=>at);
                session.EnableContinuity();
                Assert(session.Apply(session.Read().Version,Plan.DefaultTaps) &&
                    session.Resume(session.Read().Version),"illustration setup");
                using var run=new Tracking(session,(_,_)=>Tcn.Phase.Rest,()=>{},()=>at);
                async Task Send(byte[] image,Loss kind)
                {
                    var job=run.Begin();
                    var pos=await Obtain(image,kind);
                    at+=25_000;
                    session.Pulse(job.Version);
                    run.End(job,new Ticket(1,++seq,at,seq,0),pos,kind,pixels);
                }
                for(int i=0;i<6;i++) await Send(one,Loss.None);
                Assert(session.Read().Target==1,"locked");
                await Send(blank,Loss.NoFace);
                for(int i=0;i<6;i++) await Send(one,Loss.None);
                Assert(session.ContinuityReport() is {Automatic:1,Requests:0},"blank followed by stable return");
                await Send(two,Loss.Ambiguous);
                for(int i=0;i<6;i++) await Send(one,Loss.None);
                Assert(session.ContinuityReport() is {Automatic:1,Manual:1,Requests:1} &&
                    session.ContinuityReport().ManualCauses[(int)Recheck.Ambiguous]==1 &&
                    session.Read() is {Target:0,Confirmation:not null,Any:false},"two illustrated faces require confirmation");
                int good=0;
                for(int i=0;i<100;i++)
                {
                    var result=await Locate(one);
                    times.Add(result.Age);
                    if(result.Why==Loss.None) good++;
                }
                times.Sort();
                Assert(good>=95,"illustration localization coverage");
                Console.WriteLine("PASS real CPU locator, illustrated single, missing, return, two faces, manual lock");
                Console.WriteLine($"ILLUSTRATION good={good}/100 locatorAndCropUs median={times[49]} p95={times[94]} max={times[^1]}");
            })).GetAwaiter().GetResult();
        }
        finally
        {
            Array.Clear(blank); Array.Clear(two); Array.Clear(raw); Array.Clear(pixels);
            Array.Clear(small); kernel.Clear(); crop.Clear();
        }
    }
}
