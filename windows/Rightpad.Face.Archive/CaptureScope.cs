using Rightpad.Face.Binocular;
using Rightpad.Face.Portable;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

// Owns the pending eye crops for ONE demonstration. The trainer, model writer,
// live key output and both original libraries are absent from this workflow.
internal sealed class CaptureScope(LocalStore destination) : IDisposable
{
    internal delegate void Deliver(long capture,long arrivalUs,long source,int slot,
        ReadOnlySpan<float> pair,bool reliable);
    internal delegate Task Source(Deliver deliver,CancellationToken stop);
    private readonly Guid identity=Guid.NewGuid();
    private readonly RawCrop crop=new();
    private readonly List<EyeFrame>[] frames=Recorder.Plan.Select(_=>new List<EyeFrame>()).ToArray();
    private readonly Omission[] excluded=new Omission[24];
    private DateTime captured;
    private long start;
    private int started,approved;
    private bool collecting,disposed;
    private Review? check;
    internal bool Saved {get;private set;}
    internal bool Assessed {get;private set;}
    internal bool CanReview=>check!=null;
    internal string Insufficient=>"没有完整的片段，未保存示范。";
    internal int FitCount {get;private set;}
    internal int CheckCount {get;private set;}
    internal bool Empty=>frames.All(list=>list.Count==0) && !collecting;
    internal static long NowUs()=>
#if ARCHIVE_CHECK
        Checks.Clock;
#else
        Rightpad.Face.Demonstration.Time.Now;
#endif

    private int Group(long at)
    {
        long elapsed=at-start;
        return elapsed<=0 || elapsed>=Recorder.Duration || elapsed%Recorder.Span==0
            ? -1 : (int)(elapsed/Recorder.Span);
    }

    private void Drop(int group,Omission reason)
    {
        foreach(var frame in frames[group])frame.Dispose();
        frames[group].Clear();
        excluded[group]=reason;
    }

    // Called under the same per-source lock as Crop. Deliver follows before
    // releasing the held frame. Rejected or stale tickets invalidate the group.
    internal void Observe(scoped HeldFrame frame,Location site,ReadOnlySpan<float> pair)
    {
        int g=Group(frame.Key.ArrivalUs);
        if(!collecting || g<0 || excluded[g]!=Omission.None)return;
        if(frames[g].Count>=256){Drop(g,Omission.Interrupted);return;}
        try
        {
            frames[g].Add(crop.Read(frame,site,frame.Key.ArrivalUs-start-g*Recorder.Span,pair));
        }
        catch(InvalidDataException){Drop(g,Omission.Quality);}
    }

    internal Task<bool> CollectAsync(long begin,Source source,CancellationToken stop)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(Interlocked.Exchange(ref started,1)!=0 || begin<=0)throw new InvalidOperationException();
        start=begin;
        captured=DateTime.UtcNow;
        return Task.Run(async ()=>{
            using var recorder=new Recorder(begin);
            try
            {
                collecting=true;
                await source((n,t,s,slot,pair,valid)=>{
                    stop.ThrowIfCancellationRequested();
                    int g=Group(t);
                    if(g<0)return;
                    if(!valid)Drop(g,Omission.Quality);
                    recorder.Add(new Ticket(1,n,t,s,slot),NowUs(),valid ? pair : default);
                },stop);
                // Demonstrations has awaited camera, locator and source cleanup.
                collecting=false;
                stop.ThrowIfCancellationRequested();
                using var sealedClips=recorder.Seal();
                var verify=new float[EyeCrop.Pair];
                try
                {
                    foreach(var prompt in Recorder.Plan)
                    {
                        int g=prompt.Group;
                        var rows=sealedClips.Groups[g];
                        if(excluded[g]!=Omission.None)continue;
                        if(rows.Count==0 || frames[g].Count!=rows.Count)
                        { Drop(g,Omission.Interrupted);continue; }
                        for(int i=0;i<rows.Count;i++)
                        {
                            stop.ThrowIfCancellationRequested();
                            var raw=frames[g][i];
                            raw.ToNetwork(verify);
                            if(raw.RelativeUs!=rows[i].Time || !verify.AsSpan().SequenceEqual(rows[i].Pair))
                                throw new InvalidDataException("Demonstration replay changed");
                        }
                        if(prompt.Check)CheckCount++;else FitCount++;
                    }
                }
                finally { Array.Clear(verify); }
                if(CheckCount>0)check=Assessment.TryRun(destination,identity,frames,stop);
                stop.ThrowIfCancellationRequested();
                return FitCount+CheckCount>0;
            }
            catch { Clear();throw; }
            finally { collecting=false; }
        });
    }

    // Separate affirmative choices for the lesson and optional automatic
    // assessment. A later failure cannot undo a successfully saved lesson.
    internal void Commit(bool includeCheck,CancellationToken stop)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(collecting || FitCount+CheckCount==0 || includeCheck && check==null ||
            Interlocked.Exchange(ref approved,1)!=0)throw new InvalidOperationException();
        try
        {
            stop.ThrowIfCancellationRequested();
            var clips=Recorder.Plan.Select(p=>new ClipInput(p.Group,excluded[p.Group],frames[p.Group]));
            destination.PreviewSamples(identity).Confirm(captured,"Tail 2S UHD, r4 aligned eyes",Partition.Train,clips,stop);
            Saved=true;
            if(includeCheck)
            {
                destination.SaveReview(check!,true,stop);
                Assessed=true;
            }
        }
        finally { Clear(); }
    }

    private void Clear()
    {
        for(int g=0;g<24;g++)Drop(g,Omission.NotRequested);
        check=null;
        crop.Dispose();
    }

    public void Dispose()
    {
        if(disposed)return;
        Clear();
        disposed=true;
    }
}
