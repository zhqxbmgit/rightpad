extern alias capture;
using Rightpad.Face.Natural;
using N=capture::Rightpad.Face.Natural;
using E=capture::Rightpad.Face.EyeStudy;

namespace Rightpad.Face.PersonalTail;

// Numeric coverage only. No frame list, action evaluation, labels or training.
// Keep two transient position references for drift and discontinuity checks.
// None of the coordinates, clock stamps or individual readings are reported.
internal sealed class Coverage
{
    private sealed class Eye
    {
        private int blink,squint,band,threeGaps,validGaps,edges,two;
        private readonly N.Histogram width=new();
        internal void Update(N.MeasuredEye e,double score,double squeeze,E.Gaps gaps)
        {
            width.Add(e.Site.Width);
            if(score>=0) blink++;
            if(squeeze>=0) squint++;
            if(e.Band.HasValue) band++;
            if(Signed(gaps)) threeGaps++;
            if(gaps.Inspect().Mask==7) validGaps++;
            if(e.Regions?.Mask==7) edges++;
            if(Enough(e.Regions?.Mask??0)) two++;
        }
        internal string Report(string side) =>
            $"EYE {side} blink={blink} squint={squint} band={band} signed3={threeGaps} nonnegative3={validGaps} edges2plus={two} edges3={edges}"+
            Environment.NewLine+width.SummaryText(side+"ProjectedWidthPx");
    }
    private readonly Eye left=new(),right=new();
    private readonly N.Histogram age=new(),interval=new();
    private long first,last,capture;
    private int count,late,basePairs,all,strict,gapsOver50;
    private N.TailMotion.Site previousL,previousR;
    private double originX,originY,originWidth,drift;
    private bool invalid;
    private static bool Signed(E.Gaps gaps)=>gaps.Inspect() is { Axis:true,Missing:0 };
    private static bool Enough(int mask)=>mask is 3 or 5 or 6 or 7;
    private static bool Jump(N.TailMotion.Site a,N.TailMotion.Site b)=>
        Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y))>b.Width*.45;

    internal bool Track(N.PersonalReading p,long now)
    {
        var l=p.L.Site;
        var r=p.R.Site;
        if(invalid || p.Number!=count+1 || p.Capture<=capture || p.At<=last || p.Measured<p.At || now<p.Measured ||
            !l.Valid || !r.Valid || (count>0 && (p.At-last>Clock.T(250) || Jump(previousL,l) || Jump(previousR,r))))
        {
            invalid=true;
            return false;
        }
        double x=(l.X+r.X)*.5,y=(l.Y+r.Y)*.5;
        if(count==0)
        {
            first=p.At;
            originX=x; originY=y; originWidth=(l.Width+r.Width)*.5;
        }
        else
        {
            interval.Add(Clock.Ms(p.At-last));
            if(p.At-last>Clock.T(50)) gapsOver50++;
            drift=Math.Max(drift,100*Math.Sqrt(Math.Pow(x-originX,2)+Math.Pow(y-originY,2))/originWidth);
        }
        count++;
        (last,capture,previousL,previousR)=(p.At,p.Capture,l,r);
        age.Add(Clock.Ms(now-p.At));
        left.Update(p.L,p.Left,p.Joint.SquintL,p.Joint.Left);
        right.Update(p.R,p.Right,p.Joint.SquintR,p.Joint.Right);
        if(now-p.At>=Clock.T(100)) late++;
        else if(p.Left>=0 && p.Right>=0 && p.L.Band.HasValue && p.R.Band.HasValue)
        {
            basePairs++;
            int common=(p.L.Regions?.Mask??0)&(p.R.Regions?.Mask??0);
            if(p.Joint.HasSquint && Signed(p.Joint.Left) && Signed(p.Joint.Right) && Enough(common))
            {
                all++;
                if(common==7) strict++;
            }
        }
        return true;
    }
    internal string? Report(long start,long finished)
    {
        if(invalid || count<2 || first<=start || first-start>Clock.T(500) || last>finished || finished-last>Clock.T(500) ||
            last-first<Clock.T(19000)) return null;
        double span=Clock.Ms(last-first)/1000;
        return string.Join(Environment.NewLine,
            FormattableString.Invariant($"COVERAGE seconds={span:F3} results={count} hz={(count-1)/span:F2} age100plus={late} gapsOver50={gapsOver50} maxCenterShiftPctEyeWidth={drift:F1}"),
            $"PAIRS freshBlinkBand={basePairs} freshAllCommon2plus={all} freshAll3={strict}",
            age.SummaryText("measuredAgeMs"),interval.SummaryText("captureIntervalMs"),
            left.Report("left"),right.Report("right"));
    }
}
