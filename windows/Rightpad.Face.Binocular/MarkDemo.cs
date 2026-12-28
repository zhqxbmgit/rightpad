namespace Rightpad.Face.Binocular;

// This player owns synthetic frames only. Preview never calls Segment.Add.
// The user reviews the whole set once. No labels, pixels or timings are saved.
internal sealed class MarkDemo : IDisposable
{
    internal const long FrameUs = 150_000;
    private readonly Example[] examples;
    private readonly Segment[] trials = [new(Intent.None, 1), new(Intent.Right, 2), new(Intent.Left, 3)];
    private long began, last;
    private int sequence;
    private bool closed;
    internal int Index { get; private set; } = -1;
    internal int Count => trials.Sum(t => t.Count);
    internal Disposition?[] Pending => trials.Select(t => t.Exclusion).ToArray();
    internal bool Complete => Index == trials.Length;
    internal bool Cued { get; private set; }
    internal bool Released => closed && Count == 0 && examples.All(e =>
        e.Open.AsSpan().IndexOfAnyExcept(0f) < 0 && e.Target.AsSpan().IndexOfAnyExcept(0f) < 0 &&
        e.Moving.AsSpan().IndexOfAnyExcept(0f) < 0);
    internal float[]? Image { get; private set; }

    internal MarkDemo()
    {
        using var fixture = new Patterns();
        var scene = Scene.Make(431);
        examples = [new(fixture, scene, Lids.Blink), new(fixture, scene, new(.59, .03)),
                    new(fixture, scene, new(.02, .67))];
        Image = examples[0].Open;
    }

    internal void Begin(long now)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (Index != -1 || now <= 0) throw new InvalidOperationException("Already begun");
        Advance(now);
    }

    private void Advance(long now)
    {
        Index++;
        began = now;
        sequence = 0;
        Cued = false;
        Image = Complete ? null : examples[Index].Open;
    }

    internal void Skip(long now)
    {
        if (closed || Complete || Index < 0) return;
        trials[Index].Skip();
        Advance(now);
    }

    internal void Tick(long now)
    {
        if (closed || Complete || Index < 0) return;
        if (now < began || now < last || now - (sequence == 0 ? began : last) >= 500_000)
            throw new InvalidOperationException("Playback clock interrupted");
        if (sequence > 0 && now - last < 25_000) return;
        int frame = (int)((now - began) / FrameUs);
        var trial = trials[Index];
        if (frame >= Example.Length)
        {
            if (now - last > 65_000) trial.Interrupt();
            Advance(now);
            return;
        }
        if (!Cued && frame >= Example.CueFrame)
        {
            trial.Cue(now);
            Cued = true;
        }
        Image = Index == 0 ? frame == 12 ? examples[0].Target : examples[0].Open : examples[Index].At(frame);
        sequence++;
        trial.Add(new(Index + 1, sequence, now, sequence, sequence % 3), now, Image);
        last = now;
    }

    internal Disposition[] Confirm(bool yes)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        if (!Complete) throw new InvalidOperationException("Still playing");
        var result = trials.Select(t => t.Confirm(yes).Result).ToArray();
        Dispose();
        return result;
    }

    public void Dispose()
    {
        if (closed) return;
        foreach (var trial in trials) trial.Dispose();
        foreach (var example in examples) example.Dispose();
        Image = null;
        closed = true;
    }
}
