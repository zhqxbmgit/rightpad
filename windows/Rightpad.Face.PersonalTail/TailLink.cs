extern alias capture;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.Natural;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using E=capture::Rightpad.Face.EyeStudy;

namespace Rightpad.Face.PersonalTail;

// In-memory only, deliberately not a P3a constructed recording. Neither
// identity continuity nor a gaze measurement is provided by this receipt.
internal readonly record struct LocalEvidence(double? Squint,double? JointWidth,
    double? A,double? B,double? C,double NativeX,double NativeY,double Luma,double Contrast,double Sharpness);
internal sealed record Entry(long Capture,Sample Frame,LocalEvidence L,LocalEvidence R,Tick Compared,
    BreakReason Gap=BreakReason.None);

internal sealed partial class TailLink : ITailObservation
{
    private readonly object gate=new();
    private readonly CancellationTokenSource stop=new();
    private readonly Func<N.PersonalIngress,CancellationToken,Task> driver;
    private readonly Func<long> clock;
    private Replay? replay;
    private Coverage? coverage;
    private LocationStudy? study;
    private TrackingStudy? tracking;
    private readonly List<Entry> rows=[];
    private readonly N.PersonalIngress ingress;
    private long start,last,lastGood,control;
    private long confirmed,excluded,priorOpening;
    private LocationStudy.MeasurementCounts? openingCounts;
    private int bestOpening,readyMs;
    private long brokenSince;
    private N.TailMotion.Site anchorL,anchorR;
    private int damaged;
    public LocationStop LocationFailure { get; private set; }
    private int steady;
    private bool opened,ending,cleared;
    private Task? worker;
    public bool Fixture { get; }
    public bool PreviewOnly { get; }
    public bool CheckOnly { get; }
    public bool LocationOnly { get; }
    public bool TrackingOnly { get; }
    public bool Guided { get; }
    private readonly AdaptivePace? pace;
    public bool Adaptive=>pace!=null;
    private int Part(long at)=>pace?.Slot(at)??PersonalTrial.Slot(at);
    public PaceTick Advance()
    {
        lock(gate)
        {
            if(ending || start==0 || pace==null) throw new InvalidOperationException("No running trial");
            long delta=Now-start;
            return pace.Poll(delta,Interrupted || Damaged(Part(delta)),since=>rows
                .Where(r=>r.Frame.At>=since).Select(r=>r.Frame).ToArray());
        }
    }
    public bool Lost=>ingress.Lost || LocationFailure!=LocationStop.None;
    public bool Interrupted=>Interlocked.Read(ref brokenSince)!=0;
    public long Now=>clock();
    public long StartTime=>Interlocked.Read(ref start);
    public long LastAt=>Interlocked.Read(ref last);
    public long LastGoodAt=>Interlocked.Read(ref lastGood);
    public int MeasuredPairs { get { lock(gate) return rows.Count(row=>Good(row.Frame)); } }
    public Task Completion=>worker??Task.CompletedTask;
    public int Count { get { lock(gate) return rows.Count; } }
    internal Entry LatestFixture
    {
        get { lock(gate) return Fixture?rows[^1]:throw new InvalidOperationException(); }
    }
    internal bool RepeatMeasurement(N.PersonalReading sample) =>
        Fixture ? Add(sample) : throw new InvalidOperationException("fixture only");

    // Reserved for the future approved launcher. Construction alone cannot
    // start either worker. The separate preview cannot select this driver.
    internal static ObservationWindow PrepareObservation(string runtime,string work)
    {
        var link=new TailLink((source,token)=>Task.Run(()=>N.Session.ObservePersonal(runtime,work,source,token)),
            Stopwatch.GetTimestamp,false);
        return new(null,tail:link);
    }
    internal static TailLink Constructed(Func<N.PersonalIngress,CancellationToken,Task> run,Func<long> clock) =>
        new(run,clock,true);
    internal static TailLink Preview(bool synthetic) =>
        new((source,token)=>Task.Run(()=>PreviewFeed.Run(source.Preview,synthetic,token)),
            Stopwatch.GetTimestamp,synthetic,previewOnly:true);
    internal static TailLink Check(string runtime,string work,bool synthetic,bool location=false,bool track=false) =>
        new((source,token)=>Task.Run(()=>synthetic
            ? N.Session.TestPersonalPipeline(runtime,work,source,token)
            : N.Session.ObservePersonal(runtime,work,source,token)),Stopwatch.GetTimestamp,synthetic,checkOnly:true,location:location,track:track);
    internal static TailLink CheckFixture(Func<N.PersonalIngress,CancellationToken,Task> run,Func<long> clock,bool location=false,bool track=false) =>
        new(run,clock,true,checkOnly:true,location:location,track:track);
    internal static TailLink GuidedSession(string runtime,string work,bool synthetic) =>
        new((source,token)=>Task.Run(()=>synthetic
            ? N.Session.TestPersonalPipeline(runtime,work,source,token)
            : N.Session.ObservePersonal(runtime,work,source,token)),Stopwatch.GetTimestamp,synthetic,guided:true,adaptive:true);
    internal static TailLink GuidedFixture(Func<N.PersonalIngress,CancellationToken,Task> run,Func<long> clock,bool adaptive=false) =>
        new(run,clock,true,guided:true,adaptive:adaptive);
    private TailLink(Func<N.PersonalIngress,CancellationToken,Task> run,Func<long> clock,bool fixture,bool previewOnly=false,bool checkOnly=false,bool guided=false,bool location=false,bool track=false,bool adaptive=false,bool rightOnly=false)
    {
        driver=run;
        this.clock=clock;
        Fixture=fixture;
        PreviewOnly=previewOnly;
        CheckOnly=checkOnly;
        Guided=guided;
        RightOnly=rightOnly;
        if(rightOnly && (previewOnly || checkOnly || guided || location || track || adaptive))
            throw new InvalidOperationException("Right observation has no recorder");
        if(adaptive) pace=new();
        if(guided || rightOnly) openingCounts=new();
        LocationOnly=location;
        TrackingOnly=track;
        if(track && (!checkOnly || previewOnly || guided || location)) throw new InvalidOperationException();
        if(rightOnly) rightCourse=new();
        else if(track) tracking=new(clock);
        else if(location) study=new();
        else if(checkOnly) coverage=new();
        else if(!previewOnly) replay=new();
        ingress=new(Add,markGaps:guided || rightOnly || location || track,diagnoseSites:guided || rightOnly || location || track,observer:track?Track:null);
    }
    public void Start()
    {
        lock(gate)
        {
            if(opened || ending) throw new InvalidOperationException("single run");
            opened=true;
            if(PreviewOnly || CheckOnly || Guided || RightOnly) stop.CancelAfter(2000);
            worker=driver(ingress,stop.Token);
        }
    }
    public bool CheckPulse()
    {
        lock(gate)
        {
            if(!(CheckOnly || Guided || RightOnly) || !opened || ending || stop.IsCancellationRequested) return false;
            stop.CancelAfter(2000);
            return true;
        }
    }
    public string? Summary(long finished)
    {
        lock(gate)
        {
            if(!CheckOnly || !ending || cleared || !Completion.IsCompletedSuccessfully || Lost || rows.Count!=0) return null;
            if(LocationOnly) return study!.Report(finished);
            if(TrackingOnly) return tracking!.Report(finished);
            if(start==0 || finished-start<Clock.T(20000) || finished-start>Clock.T(20500)) return null;
            return coverage!.Report(start,finished);
        }
    }
    public bool LocationCue(int index)
    {
        lock(gate) return LocationOnly && !ending && !cleared && study!.Cue(index,Now);
    }
    public bool Take(byte[] preview)
    {
        lock(gate)
        {
            if(!opened || ending || confirmed!=0 || stop.IsCancellationRequested) return false;
            if(PreviewOnly) stop.CancelAfter(2000);
            return ingress.Preview.Take(preview);
        }
    }
    public bool Confirm(long now)
    {
        lock(gate)
        {
            if(PreviewOnly || !opened || ending || stop.IsCancellationRequested || start!=0 || !ingress.Preview.Confirm(now)) return false;
            confirmed=now;
            if(!Guided && !RightOnly && !LocationOnly && !TrackingOnly) Interlocked.Exchange(ref start,now);
            return true;
        }
    }
    // Apply one receipt deadline on both the UI clock and the worker. The UI
    // also stops a silent source. Never time out an already accepted fourth pair.
    public bool ExpireOpening(long now)
    {
        lock(gate)
        {
            if(!(Guided || RightOnly) || start!=0 || confirmed==0 || ending || now-confirmed<Clock.T(OpeningSummary.LimitMs))
                return false;
            LocationFailure=LocationStop.Opening;
            return true;
        }
    }
    public OpeningSummary? ReadOpening()
    {
        lock(gate)
        {
            if(openingCounts is not {} c || !ending || !Completion.IsCompletedSuccessfully ||
                start==0 && LocationFailure!=LocationStop.Opening) return null;
            return new(start!=0,start!=0?readyMs:OpeningSummary.LimitMs,c.Total,c.NoFace,c.NoSites,
                c.NoScores,c.Late,c.NoLeftBand,c.NoRightBand,c.LongStep,c.Usable,bestOpening);
        }
    }
    private bool Opening(N.PersonalReading p,long now,bool usable)
    {
        if(!(Guided || RightOnly) || !opened || ending || stop.IsCancellationRequested || start!=0 ||
            confirmed==0 || p.At<=confirmed || p.At<=priorOpening || p.Number!=excluded+1 || ExpireOpening(now))
            return false;
        long step=priorOpening==0?0:p.At-priorOpening;
        openingCounts!.Count(p,now-p.At,step);
        steady=NextSteady(steady,usable,step);
        bestOpening=Math.Max(bestOpening,steady);
        priorOpening=p.At;
        excluded=p.Number;
        if(steady>=4)
        {
            readyMs=(int)Clock.Ms(now-confirmed);
            (anchorL,anchorR)=(p.L.Site,p.R.Site);
            Interlocked.Exchange(ref start,p.At);
        }
        return true;
    }
    // A miss breaks the current block immediately, never borrow a tracker site.
    private bool Gap(N.PersonalReading p,long now)
    {
        var empty=PersonalTrial.Empty;
        var frame=new Sample(p.Number,p.At-start,p.Measured-start,now-start,empty,empty);
        Samples.ValidateFrame(frame,rows.Count==0?null:rows[^1].Frame);
        rows.Add(new(p.Capture,frame,default,default,replay!.Step(frame),
            p.Missing?BreakReason.NoFace:p.NoSites?BreakReason.NoSites:BreakReason.Reacquiring));
        Interlocked.Exchange(ref last,p.At);
        return true;
    }
    internal static int NextSteady(int count,bool usable,long gap)=>usable?(gap<=Clock.T(65)?count+1:1):0;
    internal static bool Usable(N.PersonalReading p,long now)=>!p.Missing && !p.NoSites &&
        p.Left>=0 && p.Right>=0 && p.L.Band.HasValue && p.R.Band.HasValue && now-p.At<Clock.T(100);
    internal static LocationStop CompareSite(N.TailMotion.Site a,N.TailMotion.Site b)=>
        !a.Valid || !b.Valid || Math.Abs(b.Width-a.Width)>a.Width*.25 ? LocationStop.Scale :
        Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y))>a.Width*.45 ? LocationStop.Position : LocationStop.None;
    internal bool MissFixture(long number,long at)=>Fixture &&
        Add(new(number,number*2,at,at,-1,-1,default,default,default,Missing:true));
    public bool HasControl(long at)
    {
        lock(gate) return !ending && !Interrupted && control>=Clock.T(1000) && lastGood!=0 &&
            lastGood<=at && at-lastGood<Clock.T(100);
    }
    public bool Damaged(int slot) { lock(gate) return (damaged & (1<<slot))!=0; }
    public bool CanPrompt(int slot,long at)
    {
        lock(gate) return Guided && !ending && !Interrupted && !Damaged(slot) && lastGood!=0 &&
            at-lastGood>=0 && at-lastGood<Clock.T(100) &&
            PersonalTrial.Reference(rows.Select(r=>r.Frame).Where(f=>PersonalTrial.Slot(f.At)==slot),slot);
    }

    private static EyeData Basic(double score,N.MeasuredEye eye)
    {
        static TailMotion.Edges Edge(N.TailMotion.Edges e)=>new(e.Top,e.Bottom);
        TailMotion.Profile? profile=eye.Regions is {} p ?
            new(Edge(p.Inner),Edge(p.Center),Edge(p.Outer),p.Mask):null;
        return new(score<0?null:score,eye.Site.Width,eye.Band,profile);
    }
    private static LocalEvidence Extra(double squint,E.Gaps gaps,N.MeasuredEye eye)
    {
        double? Gap(double value)=>gaps.Width>=4 && double.IsFinite(value)?value:null;
        return new(squint<0?null:squint,gaps.Width>=4?gaps.Width:null,
            Gap(gaps.A),Gap(gaps.B),Gap(gaps.C),eye.Site.X,eye.Site.Y,eye.Luma,eye.Contrast,eye.Sharpness);
    }
    private static bool Good(Sample f)=>f.Left.Score.HasValue && f.Right.Score.HasValue &&
        f.Left.BandPct.HasValue && f.Right.BandPct.HasValue && f.Received-f.At<Clock.T(100);
    internal bool TrackFixture(N.PersonalReading p,N.UhdSlots slots,ReadOnlySpan<byte> raw)=>
        Fixture && Track(p,slots,raw);
    private bool Track(N.PersonalReading p,N.UhdSlots slots,ReadOnlySpan<byte> raw)
    {
        lock(gate)
        {
            if(!TrackingOnly || !opened || confirmed==0 || ending || stop.IsCancellationRequested ||
                !tracking!.Frame(p,slots,raw,confirmed)) return false;
            Interlocked.Exchange(ref last,p.At);
            Interlocked.Exchange(ref lastGood,tracking.LastGood);
            if(start==0 && tracking.Start!=0) Interlocked.Exchange(ref start,tracking.Start);
            return true;
        }
    }
    private bool Add(N.PersonalReading p)
    {
        lock(gate)
        {
            if(PreviewOnly || TrackingOnly || ending || LocationFailure!=LocationStop.None || stop.IsCancellationRequested) return false;
            if(LocationOnly)
            {
                if(!opened || confirmed==0 || !study!.Track(p,confirmed,Now)) return false;
                Interlocked.Exchange(ref last,p.At);
                Interlocked.Exchange(ref lastGood,study.LastGood);
                if(start==0 && study.Start!=0) Interlocked.Exchange(ref start,study.Start);
                return true;
            }
            if(CheckOnly)
            {
                if(!opened || start==0 || p.At<=start || p.At-start>Clock.T(20500)) return false;
                if(p.At-start>Clock.T(20000)) return true;
                if(!coverage!.Track(p,Now)) return false;
                Interlocked.Exchange(ref last,p.At);
                return true;
            }
            long now=Now;
            bool usable=Usable(p,now);
            if((Guided || RightOnly) && start==0) return Opening(p,now,usable);
            if(RightOnly) return ReceiveRight(p,now,usable);
            if(Guided) p=p with { Number=p.Number-excluded };
            if(!opened || start==0 || p.At<=start || rows.Count>=4096 || p.Number!=rows.Count+1 ||
                p.At-start>Clock.T(Adaptive?69000:55000) || p.Capture<=0 ||
                rows.Count>0 && (p.Capture<=rows[^1].Capture || p.At-last>Clock.T(250)))
                throw new InvalidDataException("personal continuity");
            if(Guided)
            {
                int slot=Part(p.At-start);
                if(rows.Count==0 || Part(last-start)!=slot) replay=new();
                bool located=!p.Missing && !p.NoSites && p.Left>=0 && p.Right>=0 && now-p.At<Clock.T(100) &&
                    CompareSite(anchorL,p.L.Site)==LocationStop.None && CompareSite(anchorR,p.R.Site)==LocationStop.None;
                if(!located || Interrupted || p.At-(last==0?start:last)>Clock.T(65))
                {
                    if(!Interrupted)
                    {
                        steady=0;
                        Interlocked.Exchange(ref brokenSince,p.At);
                    }
                    // Freeze both sites through any number of missing or mismatched frames.
                    steady=NextSteady(steady,located && usable,p.At-last);
                    if(steady<4)
                    {
                        damaged|=1<<slot;
                        return Gap(p,now);
                    }
                    Interlocked.Exchange(ref brokenSince,0);
                }
            }
            var frame=new Sample(p.Number,p.At-start,p.Measured-start,now-start,Basic(p.Left,p.L),Basic(p.Right,p.R));
            Sample? prior=rows.Count==0?null:rows[^1].Frame;
            Samples.ValidateFrame(frame,prior);
            var l=Extra(p.Joint.SquintL,p.Joint.Left,p.L);
            var r=Extra(p.Joint.SquintR,p.Joint.Right,p.R);
            if (prior!=null)
            {
                static bool Moved(LocalEvidence a,LocalEvidence b,double w) =>
                    Math.Max(Math.Abs(a.NativeX-b.NativeX),Math.Abs(a.NativeY-b.NativeY))>w*.45;
                if (!Guided && rows[^1].Gap==BreakReason.None &&
                    (Moved(l,rows[^1].L,p.L.Site.Width) || Moved(r,rows[^1].R,p.R.Site.Width)))
                    throw new InvalidDataException("position discontinuity");
                if(prior.At>=Clock.T(15000) && frame.At<=Clock.T(20000) &&
                    frame.At-prior.At<=Clock.T(50) && Good(prior) && Good(frame))
                    control+=frame.At-prior.At;
            }
            // Run the three original methods exactly once. P2's simulated gaze
            // and track generation cannot be substituted for missing signals.
            rows.Add(new(p.Capture,frame,l,r,replay!.Step(frame)));
            if(Guided) (anchorL,anchorR)=(p.L.Site,p.R.Site);
            if(Good(frame)) Interlocked.Exchange(ref lastGood,p.At);
            Interlocked.Exchange(ref last,p.At);
            return true;
        }
    }

    public PersonalTrial MakeTrial(Notes notes,int skipped)
    {
        lock(gate)
        {
            if(!Guided || !ending || cleared || !Completion.IsCompletedSuccessfully || Lost)
                throw new InvalidOperationException("Trial unavailable");
            static Supplement Keep(LocalEvidence eye)=>new(eye.Squint,eye.JointWidth,eye.A,eye.B,eye.C);
            var bounds=pace?.Completed();
            var frames=rows.TakeWhile(r=>r.Frame.Received<=notes.End && r.Frame.At<(bounds?[^1]??Clock.T(50000)))
                .Select(r=>new TrialFrame(r.Frame,Keep(r.L),Keep(r.R),r.Gap)).ToArray();
            var trial=PersonalTrial.Seal(Fixture,frames,notes,skipped,bounds);
            var result=trial.Analyze();
            if(!result.Trace.SequenceEqual(rows.Take(frames.Length)
                .Where(r=>result.Included(trial.Part(r.Frame.At))).Select(r=>r.Compared)))
                throw new InvalidDataException("Replay disagrees with observation");
            return trial;
        }
    }

    public void Stop()
    {
        lock(gate)
        {
            if(ending) return;
            ending=true;
        }
        stop.Cancel();
    }
    public void Clear()
    {
        lock(gate)
        {
            if(cleared) return;
            if(!Completion.IsCompleted) throw new InvalidOperationException("release pending");
            ending=cleared=true;
            rows.Clear();
            start=last=lastGood=control=confirmed=excluded=priorOpening=0;
            brokenSince=0;
            anchorL=anchorR=default;
            steady=damaged=0;
            openingCounts=null;
            bestOpening=readyMs=0;
            replay=null;
            rightCourse=null;
            priorRight=null;
            rightCapture=0;
            coverage=null;
            study=null;
            tracking?.Dispose();
            tracking=null;
            ingress.Preview.Clear();
            stop.Dispose();
        }
    }
}
