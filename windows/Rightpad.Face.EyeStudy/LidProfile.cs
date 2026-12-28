namespace Rightpad.Face.EyeStudy;

// C and E are signed changes per 80 ms, not directions or probabilities.
// The two differences come from the SAME aligned, per-site calibrated frame.
internal readonly record struct LidSlope(double C,double E,long Capture,long Arrival,int Count);
internal readonly record struct LidPrefix(double? FirstC,double? LastC,int Count,long Span,LidSlope? Live);
internal sealed record LidStop(string State,long Capture,long Arrival,LidPrefix Before);

internal sealed class LidChange(long start)
{
    internal long Start { get; }=start;
    private PersonalWindow.Integral middle,ends;
    private long last=start;
    private double? firstC,lastC;
    private int count;
    private readonly LidStop?[] stops=new LidStop?[Enum.GetValues<StudyMethod>().Length];
    internal LidStop? Stop(StudyMethod m)=>stops[(int)m];
    internal LidSlope? Live { get; private set; }
    internal LidSlope? Captured { get; private set; }
    internal LidSlope? AtScore { get; private set; }
    internal string? Barrier { get; private set; }
    internal LidPrefix Prefix=>new(firstC,lastC,count,last-Start,Live);

    internal void Add(PersonalReference reference,PersonalFrame f,StudyTick tick)
    {
        // Freeze BEFORE ingesting the first terminal frame of each path.
        for(int i=0;i<stops.Length;i++)
        {
            var r=tick.Readings[i];
            if(stops[i]==null && (r.Terminal || r.State is "Waiting" or "Locked" or "NoRest" or "Rest"))
                stops[i]=new(r.State,f.Us,f.ArrivalUs,Prefix);
        }
        if(Barrier==null)
        {
            var frame=new Frame(0,f.Left,f.Right);
            var p=reference.Geometry.Read(frame,true);
            if(f.Us-Start>80_000) Barrier="Window";
            else if(tick[StudyMethod.LinearLocal].State=="Interrupted") Barrier="Interrupted";
            else if(!p.Valid) Barrier=p.L.Status==Status.Disagreement || p.R.Status==Status.Disagreement
                ? "Conflict" : "Missing";
            else if(p.L.Status!=Status.Full || p.R.Status!=Status.Full) Barrier="Partial";
            else if(!f.Blink.Valid || !f.Squint.Valid) Barrier="Scores";
            else if(p.Relaxed) Barrier="Relaxed";
            else
            {
                var (a,b)=reference.Contrasts(frame);
                double c=(b-a)/2, e=(a+b)/2;
                double t=(f.Us-Start)/1000d, dt=(f.Us-last)/1000d;
                middle.Add(t,dt,c);
                ends.Add(t,dt,e);
                firstC??=c;
                lastC=c;
                last=f.Us;
                if(++count>=3 && f.Us-Start>=50_000)
                {
                    Captured=new(middle.Slope(t)*80,ends.Slope(t)*80,f.Us,f.ArrivalUs,count);
                    if(f.ArrivalUs-Start<=80_000) Live=Captured;
                }
            }
        }
        // Supplement only at the actual score, never at recovery.
        if(tick.Features!=null) AtScore=Captured;
    }
}

internal sealed class LidProfile(PersonalReference reference)
{
    private long seq,us=-1,arrival=-1;
    internal LidChange? Current { get; private set; }
    internal bool Closed { get; private set; }

    internal LidChange? Observe(PersonalFrame f,StudyTick tick)
    {
        if(Closed) throw new InvalidOperationException("Profile closed");
        try
        {
            if(f.Seq!=tick.Seq || f.Us!=tick.Us || f.ArrivalUs!=tick.ArrivalUs ||
                f.Seq<=seq || f.Us<=us || f.AgeUs<0 || f.ArrivalUs<arrival)
                throw new InvalidDataException("Profile receipt");
            (seq,us,arrival)=(f.Seq,f.Us,f.ArrivalUs);
            if(tick.Recovered) return Take();
            if(tick.OnsetUs is not long start) return null;
            if((Current==null && start!=us) || (Current!=null && start!=Current.Start))
                throw new InvalidDataException("Profile onset");
            Current??=new(start);
            Current.Add(reference,f,tick);
            return null;
        }
        catch { Cancel(); throw; }
    }

    private LidChange? Take()
    {
        var result=Current;
        Current=null;
        return result;
    }
    internal LidChange? Complete() { Closed=true; return Take(); }
    internal void Cancel() { Closed=true; Current=null; }
}
