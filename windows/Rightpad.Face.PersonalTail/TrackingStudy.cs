extern alias capture;
using System.Diagnostics;
using N=capture::Rightpad.Face.Natural;
using Tracker=capture::Rightpad.Face.Natural.TailEyeTracker;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalTail;

// Counts only. A fresh pair seeds a bounded experiment. On every subsequent
// frame the tracker sees pixels alone. No estimate ever enters PersonalTrial.
internal sealed class TrackingStudy(Func<long> clock) : IDisposable
{
    private Tracker? tracker;
    private readonly N.Histogram error=new(),width=new(),frozen=new(),cost=new(),seedCost=new();
    private readonly int[] rejected=new int[Enum.GetValues<Tracker.State>().Length];
    private long request,capture,initial,last,anchor,loss,longestLoss,longestTrack;
    private int warm,steady,total,missing,noSites,late,fresh,attempts,seeds,steps,local;
    private int covered,runs,returned,full,verified,failedReturn,masked,compared,within;
    private int after750,after750Close;
    private Tracker.Eyes origin;
    private bool invalid,allLocal;
    internal long Start { get; private set; }
    internal long LastGood { get; private set; }

    internal bool Frame(N.PersonalReading p,N.UhdSlots slots,ReadOnlySpan<byte> raw,long confirmed)
    {
        long now=clock(),step=p.At-last;
        if(invalid || p.At<=confirmed || p.At<=last || p.Measured<p.At || now<p.Measured ||
            p.Number!=request+1 || p.Capture<=capture || p.Capture!=slots.HeldNumber(p.At,raw) ||
            last!=0 && step>T(500))
        {
            invalid=true;
            return false;
        }
        (request,capture,last,initial)=(p.Number,p.Capture,p.At,confirmed);
        var pair=new Tracker.Eyes(p.L.Site,p.R.Site);
        bool suitable=!p.Missing && !p.NoSites && pair.Valid && now-p.At<T(100);
        if(Start==0)
        {
            warm++;
            steady=TailLink.NextSteady(steady,suitable && TailLink.Usable(p,now),step);
            if(steady>=4 && now-confirmed<T(5000)) Start=LastGood=p.At;
            return true;
        }
        if(p.At-Start>=T(30000)) return true;
        total++;
        if(now-p.At>=T(100)) late++;
        if(suitable) { fresh++;LastGood=p.At; }
        else if(p.Missing) missing++;
        else if(p.NoSites || !pair.Valid) noSites++;

        tracker??=new(slots,clock);
        // Refresh only on a usable external frame, after a complete second.
        // Preserve an active reference through a genuine miss and its return.
        if(anchor!=0 && p.At-anchor>=T(1000) && suitable && loss==0)
            Reset();
        bool starting=anchor==0;
        bool actualReturn=loss!=0 && !p.Missing;
        bool comparable=suitable && !starting && !actualReturn;
        if(comparable) masked++;
        Tracker.Result result=default;
        if(!starting || suitable)
        {
            var guide=starting?new Tracker.Guide(p.Capture,p.At,pair):(Tracker.Guide?)null;
            long began=Stopwatch.GetTimestamp();
            result=tracker.Observe(p.At,raw,guide);
            (starting?seedCost:cost).Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
            if(starting) attempts++; else steps++;
            if(result.Status==Tracker.State.Seeded)
            {
                anchor=p.At;
                origin=pair;
                seeds++;
            }
            else if(result.Estimate==null)
            {
                rejected[(int)result.Status]++;
                Reset();
            }
        }
        bool have=result.Estimate!=null;
        bool agree=false;
        if(result.Estimate is {} estimate)
        {
            local++;
            long age=p.At-anchor;
            longestTrack=Math.Max(longestTrack,age);
            if(suitable)
            {
                agree=Tracker.Close(estimate.Left,pair.Left) && Tracker.Close(estimate.Right,pair.Right);
                if(comparable)
                {
                    compared++;
                    if(agree) within++;
                    if(age>=T(750)) { after750++;if(agree) after750Close++; }
                    error.Add(Distance(estimate,pair));
                    frozen.Add(Distance(origin,pair));
                    width.Add(Math.Max(Math.Abs(estimate.Left.Width/pair.Left.Width-1),
                        Math.Abs(estimate.Right.Width/pair.Right.Width-1))*100);
                }
                if(!agree) Reset();
            }
            else if(!p.Missing) Reset();
        }

        if(p.Missing)
        {
            if(loss==0) { runs++;loss=p.At;allLocal=true; }
            if(have) covered++;
            allLocal&=have;
            longestLoss=Math.Max(longestLoss,p.At-loss);
        }
        else if(actualReturn)
        {
            returned++;
            longestLoss=Math.Max(longestLoss,p.At-loss);
            if(allLocal)
            {
                full++;
                if(have && suitable)
                {
                    if(agree) verified++; else failedReturn++;
                }
            }
            loss=0;
        }
        return true;
    }

    private static double Distance(Tracker.Eyes a,Tracker.Eyes b)
    {
        static double Delta(N.TailMotion.Site p,N.TailMotion.Site q)=>
            Math.Sqrt((p.X-q.X)*(p.X-q.X)+(p.Y-q.Y)*(p.Y-q.Y));
        return Math.Max(Delta(a.Left,b.Left),Delta(a.Right,b.Right));
    }

    private void Reset()
    {
        tracker!.Clear();
        origin=default;
        anchor=0;
    }

    public void Dispose()
    {
        tracker?.Dispose();
        tracker=null;
        origin=default;
    }

    internal string? Report(long end)
    {
        if(invalid || initial==0 || last==0 || end-last>T(500) || end<initial ||
            end-initial>T(36000) || Start==0 && end-initial<T(5000)) return null;
        string status=Start==0?"opening":end-Start>=T(30000)?"complete":"incomplete";
        var reasons=string.Join(" ",Enum.GetValues<Tracker.State>()
            .Where(s=>rejected[(int)s]>0).Select(s=>$"{s}={rejected[(int)s]}"));
        return string.Join(Environment.NewLine,
            $"TRACKING status={status} warm={warm} timedMs={Ms(Start==0?0:end-Start):F0} results={total} freshSites={fresh} noSites={noSites} late={late} rows=0",
            $"MISS frames={missing} tracked={covered} runs={runs} returned={returned} pending={loss!=0} longestMs={Ms(longestLoss):F0} fullyTrackedReturned={full} checkedClose={verified} conflict={failedReturn}",
            $"BLIND attempts={masked} compared={compared} close={within} after750={after750} after750Close={after750Close}",
            $"LOCAL_TRACK seedAttempts={attempts} seeded={seeds} steps={steps} local={local} maxTrackMs={Ms(longestTrack):F0} "+reasons,
            error.SummaryText("pairErrorPx"),frozen.SummaryText("frozenErrorPx"),width.SummaryText("widthErrorPct"),
            cost.SummaryText("trackingMs"),seedCost.SummaryText("seedMs"));
    }
}
