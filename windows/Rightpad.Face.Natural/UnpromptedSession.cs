using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal enum WatchPhase { Waiting, Rest, Reference, Measuring, Complete, NoBaseline, Lost, Stopped, Failed }

// The optional near guide keeps cue times separate from the measurement
// stream. Both modes keep frames out of reports and have no input sinks.
internal sealed class UnpromptedSession : IDisposable
{
    internal const int RestSeconds = 3, ReferenceSeconds = 12, MeasureSeconds = 30;
    internal const int TotalSeconds = RestSeconds + ReferenceSeconds + MeasureSeconds;
    private const long RestEnd = RestSeconds*1_000_000L;
    private const long ReferenceEnd = RestEnd + ReferenceSeconds*1_000_000L;
    private const long End = TotalSeconds*1_000_000L;
    private readonly object gate = new();
    private Aperture.Preparation? baseline = new();
    private Aperture.Preparation[]? points = [new(), new(), new()];
    private BlinkReference? blink;
    private ChangeReference? change;
    private UnpromptedStudy? study;
    private long start = -1, lastAt = -1, lastReceived = -1, lastSeq, lastFace = -1, arrivalUs;
    private bool standardReady;
    private int restCount, naturalCount, missingFace, stale, gaps;
    private string? result;
    private NearStudy? comparison;
    private readonly NearGuide? guide;
    private readonly EyeLights? lights;
    private readonly ImmediateBlink? immediate;
    private PersonalComparison? live;
    private readonly OfficialScores? direct;
    internal bool Direct=>direct!=null;
    internal bool Near=>guide!=null || FreePlay;
    internal bool FreePlay=>lights!=null || Direct;
    internal int Duration=>FreePlay ? EyeLights.Seconds : Near ? NearGuide.Seconds : TotalSeconds;
    internal UnpromptedSession(bool near=false,EyeLights? lights=null,OfficialScores? direct=null)
    {
        if(direct!=null && (near || lights!=null)) throw new ArgumentException("Raw scores only");
        this.direct=direct;
        if(Direct) { baseline=null; points=null; }
        if(near && lights!=null) throw new ArgumentException("Cannot combine cues and lights");
        if(near) guide=new();
        this.lights=lights;
        if(lights!=null) immediate=new();
    }
    internal string Instruction(long now)
    {
        lock(gate)
            return guide!=null && start>=0 && Active ? guide.Show(Us(now-start)) : "自然看屏幕，正常眨眼";
    }

    internal WatchPhase Phase { get; private set; } = WatchPhase.Waiting;
    internal bool Released => baseline == null && points == null && blink == null && change == null && study == null && live == null;
    internal bool Active => Phase is WatchPhase.Waiting or WatchPhase.Rest or WatchPhase.Reference or WatchPhase.Measuring;
    internal (WatchPhase Phase, long Start, long LastFace) Status()
    {
        lock (gate) return (Phase, start, lastFace);
    }

    private static long Us(long ticks) => (long)((Int128)ticks*1_000_000/Stopwatch.Frequency);
    private static long Age(long ticks) =>
        (long)(((Int128)ticks*1_000_000 + Stopwatch.Frequency-1)/Stopwatch.Frequency);

    private void AddRest(JointReading j)
    {
        if (j.Left.Inspect().Mask != 7 || j.Right.Inspect().Mask != 7) return;
        baseline!.Add(j.Left, j.Right);
        static Gaps Point(Gaps g, int i) => new(g.Width, g[i], g[i], g[i]);
        for (int i = 0; i < 3; i++) points![i].Add(Point(j.Left,i), Point(j.Right,i));
        restCount++;
    }

    private bool Advance(long us)
    {
        if(us>=Duration*1_000_000L) return Finish(WatchPhase.Complete);
        if (Phase == WatchPhase.Rest && (FreePlay ? restCount>=45 : us>=RestEnd))
        {
            // Zero reference at even one site precludes reliable full geometry.
            var candidate = new BlinkReference(baseline!);
            var test = new Gaps(50,0,0,0);
            if (restCount < 45 || !candidate.Geometry.Read(new Frame(0,test,test), false).Valid)
                return Finish(WatchPhase.NoBaseline);
            blink = candidate;
            baseline = null;
            change = new ChangeReference();
            Phase = WatchPhase.Reference;
        }
        if (Phase == WatchPhase.Reference && (FreePlay ? blink!.HasSupport : us>=ReferenceEnd))
        {
            blink!.Freeze();
            var center = change!.Freeze();
            naturalCount = change.Count;
            standardReady = blink.Ready;
            var sites = points!.Select(p => (p.Build(0),p.Build(1))).ToArray();
            var reference = new PersonalReference(blink.Geometry, blink.Early, standardReady, center, sites);
            if(lights!=null)
            {
                if(!standardReady) return Finish(WatchPhase.NoBaseline);
                live=new PersonalComparison(reference);
            }
            else
            {
                study = new UnpromptedStudy(reference);
                if(Near) comparison=new NearStudy(reference);
            }
            points = null;
            blink = null;
            change = null;
            Phase = WatchPhase.Measuring;
        }
        return true;
    }

    // Match the RFJ1 ticket to the verified receipt before taking the delivery
    // timestamp. Only the synthetic caller supplies a deterministic clock.
    internal bool Record(Reading r, byte[] trailer, long sequence, long? syntheticDelivery = null)
    {
        lock (gate)
        {
            if (!Active) return false;
            try
            {
                var j = direct==null ? JointReading.Decode(trailer,sequence,r.At,r.Found) : default;
                long received = syntheticDelivery ?? Stopwatch.GetTimestamp();
                if (sequence <= lastSeq || r.At <= lastAt || received < r.At || received < lastReceived)
                    throw new InvalidDataException("Observation clock or sequence");
                if(direct!=null)
                {
                    if(trailer.Length!=0) throw new InvalidDataException("Unexpected extra scores");
                    bool interrupted=lastAt>=0 && (Age(r.At-lastAt)>50_000 || sequence!=lastSeq+1);
                    lastAt=r.At; lastSeq=sequence; lastReceived=received;
                    if(lastFace>=0 && Us(received-lastFace)>=1_500_000) return Finish(WatchPhase.Lost);
                    if(start>=0 && Us(r.At-start)>=Duration*1_000_000L) return Finish(WatchPhase.Complete);
                    if(r.Found)
                    {
                        if(start<0) start=r.At;
                        lastFace=r.At;
                        Phase=WatchPhase.Measuring;
                    }
                    direct.Publish(r,received,interrupted);
                    return true;
                }
                bool wide = lastAt >= 0 && Age(r.At-lastAt) > 50_000;
                bool gap = wide || lastAt >= 0 && sequence != lastSeq+1;
                long age = Age(received-r.At);
                bool fresh = age <= 100_000;
                bool pair = EyeStudy.Pair(r);
                bool found = fresh && pair && j.Left.Inspect().Axis && j.Right.Inspect().Axis;
                if (lastFace >= 0 && Us(received-lastFace) >= 1_500_000) return Finish(WatchPhase.Lost);
                if (!r.Found) missingFace++;
                if (!fresh) stale++;
                if (gap) gaps++;
                lastAt = r.At;
                lastReceived = received;
                lastSeq = sequence;
                if (found) lastFace = r.At;
                if (start < 0)
                {
                    if (!found) return true;
                    start = r.At;
                    Phase = WatchPhase.Rest;
                }

                long us = Us(r.At-start);
                if (!Advance(us)) return false;
                if (immediate!=null && live==null)
                {
                    var vote=immediate.Step(us,found && !gap,r.Values[0],r.Values[1]);
                    lights!.Observe(us,r.At,received,found,gap,!fresh,r.Values[0],r.Values[1],vote,null);
                }
                if (Phase == WatchPhase.Rest)
                {
                    if (us >= 150_000 && found && !gap && j.HasSquint && Math.Max(r.Values[0],r.Values[1]) < 30)
                        AddRest(j);
                    return true;
                }

                // Maintain monotone arrival time after converting QPC to
                // microseconds. Never round age down at the stale boundary.
                long ageUs = Math.Max(age, arrivalUs-us);
                arrivalUs = us + ageUs;
                var input = new PersonalFrame(sequence, us, ageUs,
                    pair ? j.Left : default, pair ? j.Right : default,
                    pair ? new(r.Values[0],r.Values[1]) : new(-1,-1),
                    pair ? new(j.SquintL,j.SquintR) : new(-1,-1)) { CaptureGap = wide };
                if (Phase == WatchPhase.Reference)
                {
                    var s = input.SignalsAt(us/1000);
                    var p = blink!.Geometry.Read(s.Frame,true);
                    string? reject = !fresh ? "age" : !pair ? "face" : gap ? "gap" : null;
                    // Never admit a detected one-sided action as a natural blink.
                    if(immediate?.Exclude==true) reject="action";
                    blink.Observe(s,p,reject);
                    change!.Observe(new(sequence,us,ageUs,p,input.Blink,Squint:input.Squint),gap || !fresh || !pair);
                }
                else if(live!=null)
                {
                    var report=live.Step(input)[StudyMethod.Standard70];
                    var vote=found && !gap && report.Available ? report.Vote : Side.None;
                    lights!.Observe(us,r.At,received,found,gap,!fresh,r.Values[0],r.Values[1],vote,report.State);
                }
                else
                {
                    var change=study!.Step(input,out var tick);
                    comparison?.Step(input,tick,change);
                }
                return true;
            }
            catch
            {
                Finish(WatchPhase.Failed);
                throw;
            }
        }
    }

    private bool Finish(WatchPhase phase)
    {
        Phase = phase;
        var tail=study?.Stop();
        result=null;
        if (phase == WatchPhase.Complete && study is { Frames: > 0 } s)
        {
            static string P(double? value) => value?.ToString("F3",System.Globalization.CultureInfo.InvariantCulture) ?? "-";
            var methods = UnpromptedStudy.Methods.Select(m =>
            {
                var n = s.Counts[(int)m];
                return $"{m}={n.AvailableUs}/{n.Left}/{n.Right}/{n.Repeats}/{n.CommonChanges}/{n.Delivered80}";
            });
            result = $"W_SUMMARY rest={restCount} cycles={naturalCount} standard={standardReady} center={s.HasCenter} " +
                $"faceMissing={missingFace} stale={stale} gaps={gaps} frames={s.Frames} spanUs={s.SpanUs} rawUs={s.RawUs} commonUs={s.CommonUs} " +
                $"staleEval={s.Stale} skippedEval={s.Skips} wideEval={s.Gaps} " +
                $"interruptions={s.Interruptions} partial={s.Partial} missing={s.MissingPair} missingScores={s.MissingScores} " +
                $"changes={s.Changes} recovered={s.Recovered} armed={s.Armed} common={s.CommonChanges} cuts={s.InterruptedChanges} " +
                $"conflicts={s.Conflicts} conflictChanges={s.ConflictChanges} afterScore={s.ConflictAfterScore} " +
                $"background={s.Background.Count}/{P(s.Background.P95)} early={s.Early.Count}/{P(s.Early.P95)} " +
                $"scores={s.Scored.Count}/{P(s.Scored.P95)} paired={s.PairedOrders} reversals={s.SignReversals} " +
                string.Join(' ',methods);
            if(comparison!=null)
            {
                try { result+=Environment.NewLine+comparison.Finish(tail,guide!); }
                catch { result=null; study=null; Phase=WatchPhase.Failed; throw; }
                finally { comparison.Clear(); comparison=null; }
            }
        }
        else if (phase == WatchPhase.Complete && !FreePlay) Phase = WatchPhase.Failed;
        live?.Stop();
        live=null;
        comparison?.Clear();
        comparison=null;
        baseline = null;
        points = null;
        blink = null;
        change = null;
        study = null;
        return false;
    }

    internal string? TakeSummary()
    {
        lock (gate)
        {
            var text = result;
            result = null;
            return text;
        }
    }

    internal void Cancel(WatchPhase reason = WatchPhase.Stopped)
    {
        lock (gate)
        {
            result = null;
            if (Active) Finish(reason);
        }
    }

    public void Dispose() => Cancel();
}
