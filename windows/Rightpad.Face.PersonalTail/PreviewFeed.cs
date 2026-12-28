extern alias capture;
using System.Diagnostics;
using System.IO;
using N=capture::Rightpad.Face.Natural;
using Video=capture::Rightpad.Face.Camera;

namespace Rightpad.Face.PersonalTail;

// No model, sample writer or action evaluator. Only one worker and one
// replaceable preview. The UHD lease ends before taking another image.
internal static class PreviewFeed
{
    internal static async Task Run(N.TailFraming preview,bool synthetic,CancellationToken stop)
    {
        if(preview.Confirmed!=0 || preview.Angle!=-22)
            throw new InvalidDataException("preview direction");
        if(stop.IsCancellationRequested) return;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(48000);
        using var slots=new N.UhdSlots();
        var mailbox=new Video.Frames(2160,raw:true,transport:slots);
        var rotation=new Video.VideoRotation(1920,1080);
        var hd=new byte[1920*1080*4];
        var small=new byte[640*360*4];
        string source=synthetic?"PatternBenchRate60":"TailUhd60";
        Console.WriteLine($"PREVIEW source={source} shared=True angle=-22 mirror=False model=False");
        var captureTask=Video.Program.Capture(source,Video.Program.TailCaptureLimit,mailbox,
            limit.Token,compare:true,requireClean:true);
        try
        {
            while(!captureTask.IsCompleted && !limit.IsCancellationRequested)
            {
                if(!slots.Take(out var raw,out long at))
                {
                    await Task.Delay(3);
                    continue;
                }
                using var lease=new N.UhdLease(slots,at);
                if(Stopwatch.GetElapsedTime(at).TotalMilliseconds>=250) continue;
                N.TailResolution.Reduce(raw,hd);
                var upright=rotation.Apply(hd,-22);
                if(limit.IsCancellationRequested) break;
                if(preview.Confirmed!=0 || preview.Measuring(at,-22,upright,small))
                    throw new InvalidDataException("unexpected measurement");
            }
        }
        finally
        {
            limit.Cancel();
            rotation.Clear();
            Array.Clear(hd);
            Array.Clear(small);
            preview.Clear();
            try { await captureTask; }
            catch(Video.Program.CaptureError e)
            {
                Console.WriteLine($"CAPTURE_ERROR {e.Message}");
                throw;
            }
            finally { mailbox.Close(); }
        }
    }
}
