using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// P3a has only an in-process test double. No camera, worker process or UI.
internal sealed class FakeFeed
{
    internal bool Source { get; private set; }
    internal bool Worker { get; private set; }
    internal bool FailSourceOnce, FailWorkerOnce;
    internal int Releases { get; private set; }
    internal bool Closed => !Source && !Worker;
    internal void Open() => Source=Worker=true;
    internal bool Release()
    {
        Releases++;
        if (!FailSourceOnce) Source=false;
        if (!FailWorkerOnce) Worker=false;
        FailSourceOnce=FailWorkerOnce=false;
        return Closed;
    }
}

internal enum SampleChoice { Once, Comparison }
internal enum Review { Unknown, Followed, Uncertain }
internal enum SessionPhase { Waiting, Preview, Recording, Review, Choice, Saving, Discarded, Failed, Saved }
internal enum ExitCause { Cancel, Focus, Timeout, Lost, NoSignal, Failure }
internal readonly record struct Display(long Shown,Side Task);
internal sealed record Notes(Review Answer,long End,Display[] Cues);
internal readonly record struct Outputs(Tick Original,ObservationResult Fixed,ObservationResult Slow);

// One copy of each measurement, even if all methods abstain. No cue channel.
internal sealed class NumericFanout
{
    private readonly Replay original=new();
    private readonly ReferenceStudy fixedStudy=new(false),slow=new(true);
    internal Outputs Step(Observation o) => new(original.Step(o.Frame),fixedStudy.Step(o),slow.Step(o));
}

// Single serialized owner. Ticks are relative to confirmation of the view.
// Nothing in preview, including the clock or numeric engines, enters a run.
internal sealed class ManagedObservation(FakeFeed feed,SampleChoice choice) : IDisposable
{
    private readonly List<Observation> rows=[];
    private readonly List<Display> cues=[];
    private NumericFanout? methods;
    private Notes? notes;
    private long end;
    internal SessionPhase Phase { get; private set; }
    internal int Count => rows.Count;
    internal bool CanKeep => Phase==SessionPhase.Choice && choice==SampleChoice.Comparison && feed.Closed;
    internal ExitCause? Aborted { get; private set; }

    private void Expect(SessionPhase phase)
    {
        if (Phase!=phase) throw new InvalidOperationException("Wrong observation phase");
    }
    internal void Preview()
    {
        Expect(SessionPhase.Waiting);
        feed.Open();
        Phase=SessionPhase.Preview;
    }
    internal void ConfirmView()
    {
        Expect(SessionPhase.Preview);
        methods=new();
        Phase=SessionPhase.Recording;
    }
    internal void Displayed(long shown,Side task)
    {
        Expect(SessionPhase.Recording);
        if (cues.Count==6 || shown<Clock.T(20000) || shown>=Clock.T(55000) ||
            cues.Count!=0 && shown<=cues[^1].Shown || !Enum.IsDefined(task) ||
            rows.Count!=0 && shown<rows[^1].Frame.Received)
        {
            Cancel(ExitCause.Failure);
            throw new InvalidDataException("Display order");
        }
        if (cues.Count==0 && !Pairing.HasControl(rows,shown))
        {
            Cancel(ExitCause.NoSignal);
            return;
        }
        cues.Add(new(shown,task));
    }

    internal Outputs? Receive(Observation o)
    {
        // Late deliveries after any stop are inert.
        if (Phase!=SessionPhase.Recording) return null;
        try
        {
            if (rows.Count>=4096 || o.Frame.Received>Clock.T(55000))
                throw new InvalidDataException("Session limit");
            Samples.ValidateFrame(o.Frame,rows.Count==0 ? null : rows[^1].Frame);
            if (o.Scene.Track<=0 || rows.Count>0 && o.Scene.Track!=rows[0].Scene.Track)
            {
                Cancel(ExitCause.Lost);
                return null;
            }
            var result=methods!.Step(o);
            rows.Add(o);
            return result;
        }
        catch
        {
            Cancel(ExitCause.Failure);
            throw;
        }
    }

    private void Clear()
    {
        rows.Clear();
        cues.Clear();
        notes=null;
        methods=null;
    }
    internal void Cancel(ExitCause why)
    {
        if (Phase is SessionPhase.Discarded or SessionPhase.Saved or SessionPhase.Failed) return;
        Aborted=why;
        Clear();
        Phase=why==ExitCause.Failure ? SessionPhase.Failed : SessionPhase.Discarded;
        if (!feed.Closed && !feed.Release())
        {
            Phase=SessionPhase.Failed;
            feed.Release(); // independent second request, never reinstates a failed session
        }
    }
    internal void Complete(long stopped)
    {
        Expect(SessionPhase.Recording);
        methods=null;
        if (!feed.Release())
        {
            Cancel(ExitCause.Failure);
            return;
        }
        try
        {
            Pairing.Validate(rows,new(Review.Unknown,stopped,cues.ToArray()),pending:true);
            end=stopped;
            Phase=SessionPhase.Review;
        }
        catch
        {
            Cancel(ExitCause.Failure);
            throw;
        }
    }
    internal Pair[] Confirm(Review answer)
    {
        Expect(SessionPhase.Review);
        if (answer is not (Review.Followed or Review.Uncertain)) throw new InvalidDataException("No review");
        notes=new(answer,end,cues.ToArray());
        var pairs=Pairing.Match(Pairing.Scan(rows),notes);
        Phase=SessionPhase.Choice;
        if (choice!=SampleChoice.Comparison) Cancel(ExitCause.Cancel);
        return pairs;
    }
    internal Guid Keep(ConstructedStore store)
    {
        if (!CanKeep) throw new InvalidOperationException("Retention unavailable");
        Phase=SessionPhase.Saving;
        try
        {
            var id=store.Commit(this);
            Phase=SessionPhase.Saved;
            return id;
        }
        catch
        {
            Phase=SessionPhase.Failed;
            throw;
        }
        finally { Clear(); }
    }
    internal (Observation[] Input,Notes Labels) TakeForStorage()
    {
        Expect(SessionPhase.Saving);
        if (notes==null || choice!=SampleChoice.Comparison || !feed.Closed)
            throw new InvalidOperationException("No reviewed retention request");
        var result=(rows.ToArray(),notes);
        Clear();
        return result;
    }
    public void Dispose() => Cancel(ExitCause.Cancel);
}
