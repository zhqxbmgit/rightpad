using System.Diagnostics;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Binocular;
using Rightpad.Face.Camera;
using Rightpad.Face.Demonstration;
using CaptureProgram = Rightpad.Face.Camera.Program;

namespace Rightpad.Face.PersonalFit;

// All transformations and the sole outstanding locator request use the
// previously checked bridge. No earlier session can publish into a new one.
internal sealed partial class FitRun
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

    internal bool Crop(scoped HeldFrame frame, Mesh mesh, Span<float> pixels, out Location site)
    {
        lock (gate)
        {
            long now = Check();
            site = mesh.Eyes;
            if (!Live || Preview && frame.Key.ArrivalUs <= began)
            {
                pixels.Clear();
                return false;
            }
            if (frame.Key.ArrivalUs <= confirmed) return EyeCrop.TryPair(frame,site,now,pixels);
            return alignment.Crop(frame,mesh,now,pixels,out site,out _);
        }
    }

    private void Lost(Ticket key, long now, string message)
    {
        if (Preview) InvalidatePreview();
        else if (page == Stage.Lighting)
        {
            alignment.Reset();
            signals.Receive(key,now,Evidence.Missing);
            Stats.Lost(!key.Current(now));
            Comparison.Lost(!key.Current(now));
        }
    }

    internal void Receive(Ticket key, Location site, ReadOnlySpan<float> pair)
    {
        PersonalModel? cpu;
        long stamp;
        bool previewing;
        lock (gate)
        {
            long now = Check();
            if (!Live || key.ArrivalUs <= confirmed || Preview && key.ArrivalUs <= began) return;
            bool ordered = key.Run == 1 && key.Capture > last.Capture && key.ArrivalUs > last.ArrivalUs &&
                           (last == default || key.Source > last.Source);
            if (key.Capture > last.Capture && key.ArrivalUs > last.ArrivalUs)
                last = key with { Source = Math.Max(last == default ? -1 : last.Source,key.Source) };
            if (!ordered || !key.Current(now) || key != site.Key || site.Angle != EyeCrop.Angle ||
                site.MirroredPreview || !site.SingleFace || !site.BothReliable)
            {
                Lost(key,now,!key.Current(now) ? "画面更新超时" : "双眼定位中断");
                return;
            }
            var anchor = Anchor.Of(site);
            if (anchor.Size <= 0 || recent.HasValue && !anchor.Near(recent.Value) ||
                origin.HasValue && !anchor.Near(origin.Value))
            {
                Lost(key,now,"位置变化较大");
                return;
            }
            if (!Contract.ValidImage(pair))
            {
                if (page != Stage.Lighting && pair.IsEmpty && recent.HasValue && accepted.Current(now))
                {
                    // Same anchor but no pixels. Never use the missing frame
                    // or renew the 100 ms lease with it.
                    Array.Clear(preview);
                    alignment.Reset();
                    if (Preview) token++;
                    Comparison.Reference.Clear();
                    return;
                }
                Lost(key,now,"双眼画面不清");
                return;
            }

            accepted = key;
            recent = anchor;
            if (Preview)
            {
                if (stable == 0) { stableSince = key.ArrivalUs; origin = anchor; }
                stable++;
                pair.CopyTo(preview);
            }
            previewing=Preview;
            if (key.ArrivalUs <= confirmed) return;
            if (!Live || predicting || product == null && fixture == null)
                throw new InvalidOperationException("Missing CPU model");
            cpu = product;
            stamp = token;
            predicting = true;
        }
        // The guard can cancel the light even if native execution stalls.
        try
        {
            var scores = cpu != null ? cpu.Predict(pair) : fixture!(pair);
            var decision = Decisions.Decide(scores);
            lock (gate)
            {
                long now = Check();
                if (previewing)
                {
                    // A result in flight during confirmation cannot seed or
                    // trigger the live session, even when it is the same face.
                    if (Preview && token==stamp && key.Current(now))
                        Comparison.Reference.Preview(key.ArrivalUs,scores,decision);
                }
                else if (page == Stage.Lighting && token == stamp)
                {
                    int before=signals.Starts;
                    signals.Receive(key,now,decision);
                    Stats.Observe(key, now, scores, decision, signals.State, signals.Starts);
                    if (signals.State.Missing || !key.Current(now)) Comparison.Lost(!key.Current(now));
                    else Comparison.Observe(key,now,scores,decision,Stats,signals.Starts!=before);
                }
            }
        }
        finally
        {
            lock (gate)
            {
                predicting = false;
                if (Ended) ReleaseModel();
            }
        }
    }
}

internal static class Source
{
    internal delegate Task Publish(FrameBridge bridge,CancellationToken stop);

    internal static Task Device(FitRun run, bool lighting, CancellationToken stop)
    {
        if (!PairWindow.Claimed || !Vision.Granted || !lighting)
            throw new InvalidOperationException("No capture grant");
        return Stream(run,lighting,(bridge,cancel) =>
        {
            cancel.ThrowIfCancellationRequested();
            var frames = new Frames(2160,raw:true,transport:bridge.Slots);
            return CaptureProgram.Capture("TailUhd60",CaptureProgram.TailCaptureLimit,frames,cancel,
                compare:true,requireClean:true);
        },stop,generated:false);
    }

    internal static Task Stream(FitRun run, bool lighting, Publish publish, CancellationToken stop, bool generated = true)
    {
        if (!lighting || generated == PairWindow.Claimed) throw new InvalidOperationException("Source mismatch");
        string work = Path.Combine(PairWindow.Scratch,generated ? "drawings" : "lighting");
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
