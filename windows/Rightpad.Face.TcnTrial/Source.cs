using System.Diagnostics;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Binocular;
using Rightpad.Face.Camera;
using Rightpad.Face.Demonstration;
using CaptureProgram = Rightpad.Face.Camera.Program;

using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

internal sealed partial class Trial
{
    private readonly record struct Anchor(double X, double Y, double Size)
    {
        internal static Anchor Of(Location location)
        {
            Pixel a = location.Right.A, b = location.Left.B;
            return new((a.X+b.X)/2,(a.Y+b.Y)/2,double.Hypot(a.X-b.X,a.Y-b.Y));
        }

        internal bool Near(Anchor other) => Size > 0 && Size >= .75*other.Size && other.Size >= .75*Size &&
            double.Hypot(X-other.X,Y-other.Y) <= .45*Math.Min(Size,other.Size);
    }

    private readonly EyeAlignment alignment=new();
    private Anchor? recent,origin;
    private long high,source=-1,arrival;
    private Ticket accepted;
    private bool CameraOn=>page is Page.Preview or Page.Prepare or Page.Demo or Page.Check or Page.Lights;

    private void ClearTracking()
    {
        recent=origin=null;
        high=arrival=0;
        source=-1;
        accepted=default;
        stable=0;
        alignment.Reset();
        Array.Clear(preview);
    }

    internal bool Crop(scoped HeldFrame frame,Mesh mesh,Span<float> pixels,out Location site)
    {
        lock(gate)
        {
            site=mesh.Eyes;
            if(!CameraOn || token.IsCancellationRequested)
            {pixels.Clear();return false;}
            return alignment.Crop(frame,mesh,clock(),pixels,out site,out _);
        }
    }
    internal void Receive(Ticket key,Location site,ReadOnlySpan<float> pair)
    {
        Session? current;
        bool valid;
        lock(gate)
        {
            long now=clock();
            if(!CameraOn || token.IsCancellationRequested || key.ArrivalUs<=began)return;
            valid=key.Run==1 && key.Capture>high && key.Source>source && key.ArrivalUs>arrival &&
                key.Current(now) && site.Key==key && site.Angle==EyeCrop.Angle && !site.MirroredPreview &&
                site.SingleFace && site.BothReliable && Contract.ValidImage(pair);
            high=Math.Max(key.Capture,high);
            source=Math.Max(key.Source,source);
            if(key.ArrivalUs<=now)arrival=Math.Max(key.ArrivalUs,arrival);
            var anchor=Anchor.Of(site);
            valid &= anchor.Size>0 && (!recent.HasValue || anchor.Near(recent.Value)) &&
                (!origin.HasValue || anchor.Near(origin.Value));
            if(!valid)
            {
                if(page is Page.Preview or Page.Check)
                {
                    if(stable>0)serial++;
                    stable=0;
                    accepted=default;
                    recent=origin=null;
                    Array.Clear(preview);
                }
                alignment.Reset();
            }
            else
            {
                if(page is Page.Preview or Page.Check)
                {
                    if(accepted!=default && !accepted.Current(now))
                    {
                        serial++;
                        stable=0;
                    }
                    if(stable++==0){since=key.ArrivalUs;origin=anchor;}
                    if(page==Page.Preview)pair.CopyTo(preview);
                }
                accepted=key;
                recent=anchor;
            }
            if(page==Page.Demo)
            {
                recorder!.Add(key,now,valid?pair:default);
                return;
            }
            if(page is not (Page.Check or Page.Lights))return;
            current=lights;
        }
        current?.Feed(key,pair,valid);
    }
}

internal static class Source
{
    internal delegate Task Publish(FrameBridge bridge,CancellationToken stop);

    internal static Task Device(Trial run, bool lighting, CancellationToken stop)
    {
        if (!PairWindow.Claimed || !run.Allowed(lighting))
            throw new InvalidOperationException("No capture grant");
        return Stream(run,lighting,(bridge,cancel) =>
        {
            cancel.ThrowIfCancellationRequested();
            var frames = new Frames(2160,raw:true,transport:bridge.Slots);
            return CaptureProgram.Capture("TailUhd60",CaptureProgram.TailCaptureLimit,frames,cancel,
                compare:true,requireClean:true);
        },stop,generated:false);
    }

    internal static Task Stream(Trial run, bool lighting, Publish publish, CancellationToken stop, bool generated = true)
    {
        if (generated == PairWindow.Claimed) throw new InvalidOperationException("Source mismatch");
        string work = Path.Combine(PairWindow.Scratch,generated ? "drawings" : lighting ? "lighting" : "teaching");
        Directory.CreateDirectory(work);
        if (new DirectoryInfo(work).Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException("Working directory");
        return Locator.Run(PairWindow.Runtime,work,generated,stop,async locator =>
        {
            using var bridge = new FrameBridge(run);
            using var end = CancellationTokenSource.CreateLinkedTokenSource(stop);
            Task pump = publish(bridge,end.Token);
            try
            {
                long last = 0;
                while (!stop.IsCancellationRequested && !pump.IsCompleted)
                {
                    if (await bridge.Take(locator,run.Receive,stop)) last = Stopwatch.GetTimestamp();
                    else
                    {
                        if (last != 0 && Stopwatch.GetElapsedTime(last).TotalSeconds >= 2.5)
                            throw new TimeoutException("Stalled source");
                        await Task.Delay(2);
                    }
                }
                if (!stop.IsCancellationRequested) throw new EndOfStreamException("Early source exit");
            }
            finally
            {
                end.Cancel();
                await pump;
                if(!bridge.Empty) throw new InvalidDataException("Frame cleanup");
            }
        });
    }
}
