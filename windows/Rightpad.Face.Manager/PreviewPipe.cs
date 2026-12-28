using System.Buffers.Binary;
using System.Diagnostics;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

public sealed partial class WorkerRun
{
    private const int TicketBytes = 72;
    private static readonly int[] Layout = [640,480,PreviewStamp.Width,PreviewStamp.Height,
        PreviewStamp.Stride,PreviewStamp.Bytes];

    private byte[] Request(PreviewStamp stamp, long takenAt)
    {
        byte[] data = new byte[TicketBytes];
        BinaryPrimitives.WriteUInt32LittleEndian(data,0x56505252);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4),1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(6),1); // top-down, unmirrored BGRX
        run.TryWriteBytes(data.AsSpan(8,16));
        void Put(int offset, long value) => BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(offset),value);
        Put(24,++requests);
        Put(32,stamp.Frame.Number);
        Put(40,takenAt);
        Put(48,stamp.Frame.Version.Capture);
        Put(56,stamp.Frame.Version.Decision);
        Put(64,stamp.View);
        return data;
    }

    private async Task<bool> ReceivePicture(byte[] request, byte[] pixels, CancellationToken token)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(750);
        var response = new byte[TicketBytes];
        await pictures!.WriteAsync(request,limit.Token);
        await pictures.ReadExactlyAsync(response,limit.Token);
        bool missed = response[6] == 0;
        if (missed) response[6] = 1;
        Require(response.AsSpan().SequenceEqual(request),"Preview ticket");
        if (missed) return false;
        var layout = new byte[Layout.Length * 4];
        await pictures.ReadExactlyAsync(layout,limit.Token);
        for (int i = 0; i < Layout.Length; i++)
            Require(BinaryPrimitives.ReadInt32LittleEndian(layout.AsSpan(i * 4)) == Layout[i],"Preview layout");
        await pictures.ReadExactlyAsync(pixels,limit.Token);
        return true;
    }

    // Pull at most one exact capture. A slow peer cannot build a backlog or
    // occupy the observation pipe. Rate changes never accumulate catch-up credits.
    private async Task PumpPreview(CancellationToken stop)
    {
        PreviewFault failure = PreviewFault.None;
        try
        {
            using (var start = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                start.CancelAfter(2500);
                await pictures!.WaitForConnectionAsync(start.Token);
                Require(LocalWorker.Matches(pictures,child),"Preview peer");
            }
            TaskCompletionSource? tick = null;
            using var pacing = new DeadlineWake(_ => Volatile.Read(ref tick)?.TrySetResult());
            long previous = 0, previousView = 0, previousFrame = 0;
            while (true)
            {
                await pictureWake!.WaitAsync(stop);
                PreviewStamp stamp;
                byte[] request, buffer;
                while (true)
                {
                    TimeSpan wait;
                    lock (gate)
                    {
                        if (!Enabled || previous == 0) break;
                        wait = TimeSpan.FromTicks((TimeSpan.TicksPerSecond + options.Fps - 1) / options.Fps)
                            - Stopwatch.GetElapsedTime(previous);
                    }
                    if (wait <= TimeSpan.Zero) break;
                    var pulse = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    Volatile.Write(ref tick,pulse);
                    pacing.Arm(wait);
                    await pulse.Task.WaitAsync(stop);
                }
                lock (gate)
                {
                    if (!Enabled || stream.LastCapture is not { } frame) continue;
                    // For a confirmation, request the exact capture for the accepted
                    // observation. Otherwise preview follows capture, even during slow inference.
                    var candidate = stream.Candidate;
                    var observation = stream.LastInference;
                    if (candidate != null || ObservationOnly)
                    {
                        if (observation == null) continue;
                        frame = observation.Value.Frame;
                    }
                    if (previousView == view && frame.Number <= previousFrame) continue;
                    bool matched = observation?.Frame == frame;
                    if (ObservationOnly && reading?.Frame != frame) continue;
                    stamp = new(frame,view,stream.TargetRevision,options.Mirror,
                        vectors?.Signals.Basis.Area ?? ObservationProfile.Basis.Area,
                        candidate,reading?.Center ?? (matched ? observation!.Value.Scene.Location : null))
                        { Reading = reading };
                    if (!FreshPicture(stamp)) continue;
                    previousFrame = frame.Number;
                    previousView = view;
                    previous = Stopwatch.GetTimestamp();
                    request = Request(stamp,matched ? resultTaken : latestTaken);
                    buffer = spare.Pop();
                }
                bool ok = await ReceivePicture(request,buffer,stop);
                if (ok && ObservationOnly)
                    VerifySyntheticThumbnail(buffer,stamp.Frame.Number,BinaryPrimitives.ReadInt64LittleEndian(request.AsSpan(40)));
                lock (gate)
                {
                    if (!ok || !FreshPicture(stamp))
                    {
                        discardedPictures++;
                        spare.Push(buffer);
                        continue;
                    }
                    if (pendingBytes != null)
                    {
                        replacedPictures++;
                        spare.Push(pendingBytes);
                    }
                    receivedPictures++;
                    queued = stamp;
                    pendingBytes = buffer;
                    if (paintWake.CurrentCount == 0) paintWake.Release();
                }
            }
        }
        catch (OperationCanceledException) { failure = PreviewFault.Timeout; }
        catch (InvalidDataException) { failure = PreviewFault.Protocol; }
        catch (IOException) { failure = PreviewFault.Disconnected; }
        catch (System.ComponentModel.Win32Exception) { failure = PreviewFault.Disconnected; }
        finally
        {
            lock (gate)
            {
                if (stream.Active && !stop.IsCancellationRequested) pictureFault = failure;
                DropPictures();
            }
            pictures!.Dispose();
        }
    }
}
