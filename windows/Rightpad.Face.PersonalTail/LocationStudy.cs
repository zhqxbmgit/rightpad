extern alias capture;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalTail;

// Counts only. The two current site references are overwritten when tracking
// is healthy and frozen during a break. No frame history or output evaluator.
internal sealed class LocationStudy
{
    internal class MeasurementCounts
    {
        internal int Total,NoFace,NoSites,NoScores,Late,NoLeftBand,NoRightBand,Usable,NoBox,NearEdge,LongStep;

        internal void Count(N.PersonalReading p,long age,long step)
        {
            Total++;
            if(step>T(65)) LongStep++;
            if(age>=T(100)) Late++;
            if(p.Missing) { NoFace++;return; }
            if(p.Box==N.BoxCheck.Unavailable) NoBox++;
            if(p.Box==N.BoxCheck.NearEdge) NearEdge++;
            if(p.Left<0 || p.Right<0) NoScores++;
            if(p.NoSites) { NoSites++;return; }
            if(age>=T(100)) return;
            if(p.L.Band==null) NoLeftBand++;
            if(p.R.Band==null) NoRightBand++;
            if(p.Left>=0 && p.Right>=0 && p.L.Band!=null && p.R.Band!=null) Usable++;
        }
    }

    private sealed class Totals(string phase) : MeasurementCounts
    {
        internal int Losses,Returns,Stable,Passed,Position,Scale,EmptyRuns;
        internal long WorstReturn,WorstStable,LongestMissing;
        internal string FirstBlock="none";
        internal string Line()=>
            $"LOCATE {phase} results={Total} noFace={NoFace} noSites={NoSites} noScores={NoScores} "+
            $"late={Late} noBandL={NoLeftBand} noBandR={NoRightBand} good={Usable} gaps65={LongStep} "+
            $"noOval={NoBox} nearEdge={NearEdge} emptyRuns={EmptyRuns} breaks={Losses} returned={Returns} stable={Stable} "+
            $"passed={Passed} firstBlock={FirstBlock} positionMismatch={Position} scaleMismatch={Scale} "+
            $"maxAbsentMs={Ms(LongestMissing):F0} maxReturnMs={Ms(WorstReturn):F0} maxStableMs={Ms(WorstStable):F0}";
    }

    private readonly Totals opening=new("opening"),rest=new("natural"),right=new("rightPrompt"),left=new("leftPrompt");
    private N.TailMotion.Site anchorL,anchorR;
    private long initial,last,capture,number,rightAt,leftAt,loss;
    private int steady;
    private Totals? interrupted;
    private Totals? emptyGroup;
    private long emptyAt;
    private bool returned,blocked,invalid;
    internal long Start { get; private set; }
    internal long LastGood { get; private set; }

    internal bool Cue(int index,long now)
    {
        if(Start==0 || interrupted!=null || now-LastGood>=T(250) || now<LastGood ||
            now-Start<T(index*5000) || now-Start>T(index*5000+500)) return false;
        if(index==1 && rightAt==0) rightAt=now;
        else if(index==2 && rightAt!=0 && leftAt==0) leftAt=now;
        else return false;
        return true;
    }

    internal bool Track(N.PersonalReading p,long confirmed,long now)
    {
        if(invalid || p.Number!=number+1 || p.At<=last || p.At<=confirmed || p.Capture<=capture ||
            p.Measured<p.At || now<p.Measured || (last!=0 && p.At-last>T(500)) ||
            !p.Missing && !p.NoSites && (!p.L.Site.Valid || !p.R.Site.Valid))
        {
            invalid=true;
            return false;
        }
        long step=last==0?0:p.At-last;
        (initial,last,capture,number)=(confirmed,p.At,p.Capture,p.Number);
        bool good=TailLink.Usable(p,now);
        if(Start!=0 && p.At-Start>=T(15000)) return true;
        // Use capture time, including measurements delivered across a UI change.
        var current=Start==0?opening:leftAt!=0 && p.At>=leftAt?left:rightAt!=0 && p.At>=rightAt?right:rest;
        current.Count(p,now-p.At,step);
        if(emptyGroup==null && p.Missing)
        {
            emptyGroup=current;
            current.EmptyRuns++;
            emptyAt=p.At;
        }
        if(emptyGroup!=null)
        {
            emptyGroup.LongestMissing=Math.Max(emptyGroup.LongestMissing,p.At-emptyAt);
            if(!p.Missing) emptyGroup=null;
        }
        if(Start==0)
        {
            steady=TailLink.NextSteady(steady,good,step);
            if(steady>=4 && now-confirmed<T(5000))
            {
                Start=LastGood=p.At;
                (anchorL,anchorR)=(p.L.Site,p.R.Site);
            }
            return true;
        }
        if(good) LastGood=p.At;
        if(interrupted==null && (p.Missing || p.NoSites))
        {
            interrupted=current;
            current.Losses++;
            returned=blocked=false;
            steady=0;
            loss=p.At;
        }
        if(interrupted is {} stats)
        {
            void Block(string reason)
            {
                if(stats.FirstBlock=="none") stats.FirstBlock=reason;
                blocked=true;
            }
            // Shadow the guided session's cutoff. After a rejection this
            // diagnostic can still time recovery, but cannot join a movement.
            if(now-loss>=T(750)) Block(returned?"Unstable":"NoReturn");
            if(!returned && !p.Missing)
            {
                returned=true;
                stats.Returns++;
                stats.WorstReturn=Math.Max(stats.WorstReturn,now-loss);
            }
            if(p.NoSites) Block("NoSites");
            if(!p.Missing && !p.NoSites)
            {
                var a=TailLink.CompareSite(anchorL,p.L.Site);
                var b=TailLink.CompareSite(anchorR,p.R.Site);
                if(a==LocationStop.Position || b==LocationStop.Position) stats.Position++;
                if(a==LocationStop.Scale || b==LocationStop.Scale) stats.Scale++;
                if(a!=LocationStop.None || b!=LocationStop.None) Block((a!=LocationStop.None?a:b).ToString());
            }
            steady=TailLink.NextSteady(steady,good,step);
            if(steady<4) return true;
            stats.Stable++;
            stats.WorstStable=Math.Max(stats.WorstStable,now-loss);
            if(!blocked) stats.Passed++;
            interrupted=null;
        }
        (anchorL,anchorR)=(p.L.Site,p.R.Site);
        return true;
    }

    internal string? Report(long end)
    {
        if(invalid || initial==0 || last==0 || end-last>T(500) || end<initial || end-initial>T(21000)) return null;
        bool complete=Start!=0 && end-Start>=T(15000) && leftAt!=0;
        if(Start==0 && end-initial<T(5000)) return null;
        string status=complete?"complete":Start==0?"opening":"incomplete";
        return string.Join(Environment.NewLine,
            $"LOCATION status={status} prompts={(leftAt!=0?2:rightAt!=0?1:0)} openMs={Ms((Start==0?end:Start)-initial):F0} "+
            $"timedMs={Ms(Start==0?0:end-Start):F0} rightAtMs={Ms(rightAt==0?0:rightAt-Start):F0} "+
            $"leftAtMs={Ms(leftAt==0?0:leftAt-Start):F0} pending={interrupted!=null} rows=0",
            opening.Line(),rest.Line(),right.Line(),left.Line());
    }
}
