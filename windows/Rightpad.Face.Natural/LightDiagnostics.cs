using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// A display-only experiment. A score excursion is not a labelled user action.
// All aggregates are bounded. No frame history, model updates or output sinks.
internal sealed partial class SensitiveBlink
{
    // Each isolated comparison explicitly chooses its left and right limits.
    internal readonly record struct Limits(int Peak,int Rise,int Lead,int ConfirmUs);
    private static readonly Limits Stock=new(46,18,8,18_000);
    private readonly Limits leftLimits,rightLimits;
    internal SensitiveBlink():this(Stock) { }
    internal SensitiveBlink(Limits leftLimits,int? rightLead=null):
        this(leftLimits,rightLead is int lead?Stock with { Lead=lead }:Stock) { }
    internal SensitiveBlink(Limits leftLimits,Limits rightLimits)
    {
        this.leftLimits=leftLimits;
        this.rightLimits=rightLimits;
    }

    private double openL,openR;
    internal (double L,double R) RestingScores=>(openL,openR);
    internal long LeadStartedAt { get; private set; }
    internal bool InChange=>active;
    private bool armed,active,locked;
    private long start,since;
    private Side candidate,hit,original;
    private int relaxed;
    private bool strong,lead,opposite;
    private string? standardStop;
    private bool sawRest;
    private readonly Dictionary<string,int> totals=new();
    private void Add(string key)=>totals[key]=totals.GetValueOrDefault(key)+1;
    internal int Count(string key)=>totals.GetValueOrDefault(key);
    private void Close(string reason)
    {
        if(!active) return;
        Add(reason);
        Add(hit!=Side.None? "sent":opposite?"reversed":!strong?"weak":!lead?"similar":"brief");
        if(original!=Side.None && hit!=Side.None) Add(original==hit?"agree":"disagree");
        else if(original!=Side.None) Add("originalOnly");
        else if(hit!=Side.None) Add("sensitiveOnly");
        else Add("neither");
        if(original==Side.None) Add("old_"+(standardStop??"noVote"));
        active=false;
    }

    internal Side Step(long us,bool valid,double left,double right,Side old,string? gate,long capturedAt=0)
    {
        if(!valid || !(left is >=0 and <=100 && right is >=0 and <=100))
        {
            Close("interrupted");
            armed=sawRest=false;
            return Side.None;
        }
        if(gate=="Rest") sawRest=true;
        double peak=Math.Max(left,right);
        if(!armed)
        {
            if(peak<41) { openL=left; openR=right; armed=true; }
            else Add("waitingOpenFrames");
            return Side.None;
        }
        double l=left-openL,r=right-openR,rise=Math.Max(l,r);
        bool open=peak<33 || peak<41 && rise<12;
        if(!active)
        {
            if(peak<46 && (rise<12 || peak<33))
            {
                if(open)
                {
                    openL+=(left-openL)*.08;
                    openR+=(right-openR)*.08;
                }
                if(old!=Side.None) Add("oldOutside");
                return Side.None;
            }
            active=true;
            start=us;
            relaxed=0;
            locked=strong=lead=opposite=false;
            hit=original=candidate=Side.None;
            standardStop=null;
            Add("changes");
            if(gate!=null && !sawRest) Add("noStandardRest");
            sawRest=false;
        }
        if(old!=Side.None)
        {
            if(original!=Side.None) Add("extraOld");
            else original=old;
        }
        if(gate!=null && gate!="Rest")
        {
            // Keep the first blocking reason, with a separate count for
            // episodes where evidence started to accumulate but stopped.
            if(gate is "BothClosed" or "Conflict" or "Missing" or "Gap" or "Interrupted"
                or "Expired" or "Reopening" or "Reversal" or "AlreadyReported" or "NoRest")
            {
                if(standardStop is null or "Shallow" or "Natural" or "Accumulating" or "BlinkOverlap" or "SquintOverlap")
                    standardStop=gate;
            }
            else if(standardStop is null or "Shallow" or "Natural") standardStop=gate;
        }
        if(open)
        {
            candidate=Side.None;
            if(++relaxed>=2) Close("recovered");
            return Side.None;
        }
        relaxed=0;
        if(locked || us-start>220_000) return Side.None;
        var side=l>r?Side.Left:Side.Right;
        var limits=side==Side.Left?leftLimits:rightLimits;
        if(peak<limits.Peak || rise<limits.Rise) { candidate=Side.None; return Side.None; }
        strong=true;
        if(Math.Abs(l-r)<limits.Lead) { candidate=Side.None; return Side.None; }
        lead=true;
        if(candidate==Side.None) { candidate=side; since=us; LeadStartedAt=capturedAt; return Side.None; }
        if(candidate!=side) { opposite=locked=true; return Side.None; }
        if(us-since<limits.ConfirmUs) return Side.None;
        locked=true;
        hit=side;
        return side;
    }
    internal void End()=>Close("unfinished");
    internal string Report()=>string.Join(" ",totals.OrderBy(x=>x.Key).Select(x=>$"{x.Key}={x.Value}"));
}

#if !PERSONAL_REPLAY
internal sealed partial class EyeLights
{
    private sealed class Interval
    {
        internal readonly SensitiveBlink Algorithm=new();
        internal int Frames,Invalid,Gaps,Stale,Left,Right,OldLeft,OldRight;
        internal readonly Dictionary<string,int> Gates=new();
        private long first=-1,last;
        private int peakL,peakR,highL,highR;
        internal Side Step(long us,bool found,bool gap,bool stale,double l,double r,Side old,string? state)
        {
            if(first<0) first=us;
            last=us; Frames++;
            if(!found) Invalid++;
            if(gap) Gaps++;
            if(stale) Stale++;
            if(found && !gap)
            {
                peakL=Math.Max(peakL,(int)Math.Round(l)); peakR=Math.Max(peakR,(int)Math.Round(r));
                if(l>=60) highL++;
                if(r>=60) highR++;
            }
            if(state!=null) Gates[state]=Gates.GetValueOrDefault(state)+1;
            if(old==Side.Left) OldLeft++;
            if(old==Side.Right) OldRight++;
            var side=Algorithm.Step(us,found && !gap,l,r,old,state);
            if(side==Side.Left) Left++;
            if(side==Side.Right) Right++;
            return side;
        }
        internal string Report(string name)
        {
            Algorithm.End();
            return $"{name} frames={Frames} spanMs={(last-first)/1000} invalid={Invalid} gaps={Gaps} stale={Stale} "+
                $"peakL={peakL} peakR={peakR} highL={highL} highR={highR} oldL={OldLeft} oldR={OldRight} fastL={Left} fastR={Right}"+
                Environment.NewLine+$"{name}_CHANGES "+Algorithm.Report()+Environment.NewLine+
                $"{name}_FRAMES "+string.Join(" ",Gates.OrderBy(x=>x.Key).Select(x=>$"{x.Key}={x.Value}"));
        }
    }
    private readonly Interval early=new(),standard=new();
    private int fastLeft,fastRight;
    private long fastAt;
    private Side fastLast;
    private int scoreLeft=-1,scoreRight=-1,resets;
    private int oldPublished,fastPublished,oldShown,fastShown,oldAcknowledged,fastAcknowledged;
    private bool switched;
    internal void Observe(long us,long capture,long received,bool found,bool gap,bool stale,
        double l,double r,Side old,string? state)
    {
        lock(gate)
        {
            if(state!=null && !switched)
            {
                early.Algorithm.End();
                switched=true;
            }
            var period=switched?standard:early;
            scoreLeft=found && !gap?(int)Math.Round(l):-1;
            scoreRight=found && !gap?(int)Math.Round(r):-1;
            var fast=period.Step(us,found,gap,stale,l,r,old,state);
            if(capture<=reset) return;
            if(old!=Side.None) Pulse(old,capture,received);
            if(fast==Side.None) return;
            if(fast==Side.Left) fastLeft++; else fastRight++;
            fastLast=fast; fastAt=received;
            fastPublished++;
        }
    }

    internal readonly record struct Snapshot(int L,int R,Side Old,int FastL,int FastR,Side Fast,int ScoreL,int ScoreR,
        int OldId,int FastId);
    internal Snapshot SnapshotAt(long now)
    {
        lock(gate)
            return new(left,right,Read(now).Lit,fastLeft,fastRight,
                Stopwatch.GetElapsedTime(fastAt,now).TotalMilliseconds<1200?fastLast:Side.None,
                scoreLeft,scoreRight,oldPublished,fastPublished);
    }
    // UI applied the indicator state. This cannot prove physical visibility.
    internal void Applied(Snapshot view)
    {
        lock(gate)
        {
            if(view.Old!=Side.None && view.OldId>oldAcknowledged) { oldShown++; oldAcknowledged=view.OldId; }
            if(view.Fast!=Side.None && view.FastId>fastAcknowledged) { fastShown++; fastAcknowledged=view.FastId; }
        }
    }
    internal string Report()
    {
        lock(gate)
            return $"LIGHTS_COMPARE v=1 resets={resets} oldPublished={oldPublished} oldApplied={oldShown} fastPublished={fastPublished} fastApplied={fastShown}"+
                Environment.NewLine+early.Report("IMMEDIATE")+Environment.NewLine+standard.Report("STANDARD70");
    }
}
#endif
