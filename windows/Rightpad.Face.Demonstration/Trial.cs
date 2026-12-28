using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

internal readonly record struct EventLabel(Intent Confirmed, Ticket Source, Ticket? Support);

// One bounded trial. Only one original pair can receive the confirmed label.
internal sealed class Trial(Intent intention, long start) : IDisposable
{
    private const int Limit = 300;
    private readonly List<(Ticket Key, float[] Pair)> frames = [];
    // A brief crop failure can leave the same verified target in view.
    // Mark the boundary without manufacturing a picture or a timestamp.
    private readonly bool[] gapBefore = new bool[Limit];
    private long cue, relax, lastReceived;
    private bool ended, disposed;
    private Disposition? exclusion;
    private Mark? verdict;
    private bool prepared;
    internal int Chosen { get; private set; } = -1;
    internal int Offers => prepared && !verdict.HasValue ? Count : 0;
    internal Intent Intention => intention;
    internal int Count => frames.Count;
    internal Disposition? Exclusion => exclusion;
    internal Issue Problem { get; private set; }
    internal EventLabel? Label { get; private set; }
    internal ReadOnlySpan<float> Selected => !disposed && verdict is { Result: Disposition.Included } m
        ? frames[m.Index].Pair : default;
    internal Ticket? SelectedTicket => !disposed && verdict is { Result: Disposition.Included } m
        ? frames[m.Index].Key : null;

    internal void Cue(long now)
    {
        if (Locked) return;
        if (cue != 0 || now <= start || now < lastReceived) Interrupt();
        else cue = now;
    }

    internal void Relax(long now)
    {
        if (Locked) return;
        if (cue == 0 || relax != 0 || now <= cue || now < lastReceived) Interrupt();
        else relax = now;
    }

    private bool Locked => disposed || ended || exclusion.HasValue || verdict.HasValue;
    internal void Missing()
    {
        if (!Locked && Count < Limit) gapBefore[Count] = true;
    }
    internal void Add(Ticket key, long now, ReadOnlySpan<float> image)
    {
        if (Locked || key.ArrivalUs <= start) return;
        var previous = Count == 0 ? default : frames[^1].Key;
        if (key.Run != 1 || !key.Current(now) || !Contract.ValidImage(image) || Count >= Limit ||
            now < lastReceived || key.ArrivalUs - (Count == 0 ? start : previous.ArrivalUs) >= Ticket.Deadline ||
            (Count > 0 && (key.ArrivalUs <= previous.ArrivalUs || key.Capture <= previous.Capture ||
                           key.Source <= previous.Source)))
        {
            Interrupt();
            return;
        }
        frames.Add((key, image.ToArray()));
        lastReceived = now;
    }

    internal void End(long now)
    {
        if (Locked) return;
        if (relax == 0 || now <= relax || now < lastReceived || Count < 9 || !frames[^1].Key.Current(now))
            Interrupt();
        ended = true;
    }

    internal void Interrupt()
    {
        if (Locked) return;
        exclusion = Disposition.Interrupted;
        Clear();
    }

    internal void Skip()
    {
        if (disposed || verdict.HasValue || exclusion.HasValue) return;
        exclusion = Disposition.Skipped;
        Clear();
    }

    // Only after release. Retain the actual source pairs in display order.
    // Discard preparation, relaxation and every unused intermediate frame.
    internal void Prepare()
    {
        if (intention == Intent.None || prepared || disposed || verdict.HasValue || exclusion.HasValue) return;
        int first = frames.FindIndex(row => row.Key.ArrivalUs >= cue);
        int back = frames.FindIndex(row => row.Key.ArrivalUs >= relax);
        if (!ended || first < 3 || back < first+3 || back > Count-3)
        {
            exclusion = Disposition.Interrupted;
            Clear();
            return;
        }
        int[] indices = CandidatePicker.Rank(frames, gapBefore, first, back, intention);
        if (indices.Length == 0)
        {
            exclusion = Disposition.Unclear;
            Problem = Issue.Still;
            Clear();
            return;
        }
        var keep = indices.Select(i => frames[i]).ToArray();
        for (int i = 0; i < Count; i++)
            if (!indices.Contains(i)) Array.Clear(frames[i].Pair);
        frames.Clear();
        frames.AddRange(keep);
        Array.Clear(gapBefore);
        prepared = true;
    }

    internal bool Copy(int option, Span<float> pixels)
    {
        pixels.Clear();
        if ((uint)option >= Offers || pixels.Length != EyeCrop.Pair) return false;
        frames[option].Pair.CopyTo(pixels);
        return true;
    }

    internal bool Choose(int option)
    {
        if ((uint)option >= Offers) return false;
        Chosen = option;
        return true;
    }

    internal Mark Confirm(bool yes)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (verdict is { } resolved) return resolved;
        Mark result = exclusion.HasValue ? new(exclusion.Value) : !yes ? new(Disposition.Unconfirmed)
            : !ended ? new(Disposition.Interrupted) : Resolve();
        if (result.Result == Disposition.Interrupted) Problem = Issue.Interrupted;
        if (result.Result is Disposition.Unconfirmed or Disposition.Skipped) Problem = Issue.Omitted;
        verdict = result;
        if (result.Result != Disposition.Included) Clear();
        return result;
    }

    private Mark Resolve()
    {
        if (prepared)
        {
            if ((uint)Chosen >= Offers) return new(Disposition.Unconfirmed);
            var key = frames[Chosen].Key;
            if (key.ArrivalUs < cue || key.ArrivalUs >= relax) throw new InvalidDataException("Outside cue");
            Label = new(intention, key, null);
            return new(Disposition.Included, Chosen);
        }
        // Historical automatic single-eye checks only run on generated input.
        if (intention != Intent.None && Entry.Claimed) return new(Disposition.Unconfirmed);
        int first = frames.FindIndex(row => row.Key.ArrivalUs >= cue);
        int back = frames.FindIndex(row => row.Key.ArrivalUs >= relax);
        var choice = EventPicker.Locate(frames,gapBefore,first,back,intention);
        Problem = choice.Issue;
        if (choice.Mark is { Result: Disposition.Included, Index: var selected })
        {
            int neighbour = choice.Neighbour;
            if (selected < first || selected >= back || intention != Intent.None &&
                (neighbour < first || neighbour >= back || Math.Abs(neighbour-selected)!=1 ||
                 gapBefore[Math.Max(neighbour,selected)]))
                throw new InvalidDataException("Invalid event label");
            Label = new(intention, frames[selected].Key, neighbour < 0 ? null : frames[neighbour].Key);
        }
        return choice.Mark;
    }

    private void Clear()
    {
        Chosen = -1;
        prepared = false;
        Label = null;
        foreach (var row in frames) Array.Clear(row.Pair);
        frames.Clear();
        Array.Clear(gapBefore);
        lastReceived = cue = relax = 0;
    }

    public void Dispose()
    {
        Clear();
        verdict = null;
        Problem = Issue.None;
        disposed = true;
    }
}
