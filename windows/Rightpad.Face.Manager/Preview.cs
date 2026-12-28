using System.Diagnostics;
using System.IO.Pipes;
using Rightpad.Face.Stream;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Rightpad.Face.Preview.Tests")]

namespace Rightpad.Face.Manager;

public enum PreviewCase
{
    Normal, Split, Delayed, Slow, Broken, Stalled, Partial, NoConnect,
    WrongSize, WrongStride, Huge, WrongSource, WrongRun, Replay, Frame, Stamp, Capture, Decision, View, Format
}
public enum PreviewFault { None, Disconnected, Timeout, Protocol }
public readonly record struct PreviewOptions(bool Enabled = true, bool Visible = true, bool Mirror = false, int Fps = 30)
{
    public PreviewOptions() : this(true, true, false, 30) { }
    public bool Valid => Fps is 5 or 10 or 15 or 30 or 60;
}

public readonly record struct PreviewState(PreviewOptions Options, long Revision, PreviewFault Fault,
    long Requests, long Received, long Replaced, long Discarded, long Presented, bool Pending);

// A stamp is minted locally for ONE original source frame. Public consumers cannot
// attach an arbitrary candidate or a new decision version to yesterday's picture.
public sealed class PreviewStamp
{
    public const int Width = 320, Height = 240, Stride = Width * 4, Bytes = Stride * Height;
    internal PreviewStamp(CaptureStamp frame, long view, long revision, bool mirror, Region area,
        Candidate? candidate, Anchor? anchor)
    {
        Frame = frame;
        View = view;
        TargetRevision = revision;
        Mirror = mirror;
        Area = area;
        Candidate = candidate;
        Anchor = anchor;
    }
    public CaptureStamp Frame { get; }
    public long View { get; }
    public long TargetRevision { get; }
    public bool Mirror { get; }
    public Region Area { get; }
    public Anchor? Anchor { get; }
    public ObservationReading? Reading { get; internal init; }
    internal Candidate? Candidate { get; }
    public bool CanConfirm => Candidate != null;
}

public sealed partial class WorkerRun
{
    private readonly NamedPipeServerStream? pictures;
    internal string PictureName { get; } = "rpadview-" + Guid.NewGuid().ToString("N");
    private readonly SemaphoreSlim? pictureWake;
    // One coalesced signal for the view. Time out to clear an expired image
    // even if the worker and preview transport have both stopped.
    private readonly SemaphoreSlim paintWake = new(0,1);
    public Task WaitForPreviewAsync(CancellationToken token) => paintWake.WaitAsync(100,token);
    private readonly Stack<byte[]> spare = new(3);
    private PreviewOptions options = new();
    private PreviewFault pictureFault;
    private long view = 1, resultTaken, requests, receivedPictures, replacedPictures, discardedPictures, presented;
    private PreviewStamp? queued, copied, displayed;
    private byte[]? pendingBytes;
    private bool copying;
    private TimeSpan? viewStart;
    private static readonly TimeSpan PictureAge = TimeSpan.FromMilliseconds(250);

    public PreviewState? Preview
    {
        get
        {
            lock (gate) return pictures == null ? null : new(options, view, pictureFault,
                requests, receivedPictures, replacedPictures, discardedPictures, presented,
                queued != null && FreshPicture(queued));
        }
    }

    private bool Enabled => pictures != null && stream.Active && options.Enabled && options.Visible &&
        pictureFault == PreviewFault.None;

    private void SignalPreview()
    {
        if (Enabled && pictureWake!.CurrentCount == 0) pictureWake.Release();
    }

    private void DropPictures()
    {
        if (!stream.Active) reading = null;
        if (pendingBytes != null) spare.Push(pendingBytes);
        pendingBytes = null;
        queued = copied = displayed = pressedOnDisplay = null;
    }

    public bool SetPreview(long expectedView, PreviewOptions next)
    {
        lock (gate)
        {
            if (pictures == null || !stream.Active || view != expectedView || !next.Valid) return false;
            if (options == next) return true;
            viewStart = Elapsed(Stopwatch.GetTimestamp());
            options = next;
            view++;
            DropPictures();
            SignalPreview();
            return true;
        }
    }

    private bool FreshPicture(PreviewStamp stamp)
    {
        if (!Enabled || stamp.Frame.Taken <= viewStart || stamp.View != view || stamp.Frame.Version != stream.Version ||
            stamp.TargetRevision != stream.TargetRevision ||
            stamp.Candidate != stream.Candidate) return false;
        var age = Elapsed(Stopwatch.GetTimestamp()) - stamp.Frame.Taken;
        return age >= TimeSpan.Zero && age < PictureAge;
    }

    // At most one reader, one pending frame and one receive buffer. Pixel copying
    // and WPF rendering never own the gate protecting actions and release timers.
    public PreviewStamp? CopyPreview(byte[] destination)
    {
        if (destination.Length != PreviewStamp.Bytes) throw new ArgumentException("Wrong bitmap size");
        PreviewStamp stamp;
        byte[] pixels;
        lock (gate)
        {
            if (copying || queued == null || !FreshPicture(queued)) return null;
            copying = true;
            stamp = queued;
            pixels = pendingBytes!;
            queued = null;
            pendingBytes = null;
        }
        try { pixels.CopyTo(destination, 0); }
        finally
        {
            lock (gate)
            {
                spare.Push(pixels);
                copying = false;
            }
        }
        lock (gate)
        {
            if (!FreshPicture(stamp) || (copied != null && copied.Frame.Number >= stamp.Frame.Number)) return null;
            return copied = stamp;
        }
    }

    public bool Present(PreviewStamp stamp)
    {
        lock (gate)
        {
            if (stamp == null || stamp != copied || !FreshPicture(stamp)) return false;
            // A fresh replacement cannot repair a gap in visible evidence.
            // Continuous redraws may span an arbitrarily slow click.
            if (pressedOnDisplay != null && (displayed == null || !FreshPicture(displayed)))
                pressedOnDisplay = null;
            if (displayed != stamp) presented++;
            displayed = stamp;
            return true;
        }
    }

    public bool Showing(PreviewStamp stamp)
    {
        lock (gate) return stamp != null && stamp == displayed && FreshPicture(stamp);
    }

    public void ClearPresentation()
    {
        lock (gate) displayed = pressedOnDisplay = null;
    }

    public bool ConfirmPreview(PreviewStamp pressed)
    {
        lock (gate)
        {
            if (ObservationOnly || pressed == null || pressed.Candidate == null || displayed == null || !stream.Active) return false;
            Advance();
            // Do not require a fast click. The latest painted frame and the
            // continuously tracked candidate must still agree with pointer-down.
            var saved = pressedOnDisplay;
            pressedOnDisplay = null;
            if (pressed != saved || pressed.View != view || pressed.Frame.Version != stream.Version ||
                pressed.TargetRevision != stream.TargetRevision || !FreshPicture(displayed) ||
                displayed.Candidate != pressed.Candidate) return false;
            return stream.Confirm(pressed.Candidate);
        }
    }

    private PreviewStamp? pressedOnDisplay;
    public bool PressPreview(PreviewStamp stamp)
    {
        lock (gate)
        {
            pressedOnDisplay = !ObservationOnly && Showing(stamp) && stamp.CanConfirm ? stamp : null;
            return pressedOnDisplay != null;
        }
    }
}
