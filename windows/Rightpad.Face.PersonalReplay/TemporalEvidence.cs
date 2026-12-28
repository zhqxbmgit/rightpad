using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// P3q. A causal bilateral contrast in P3n threshold units, available at
// Delivered, never retroactively at the beginning of a movement.
internal static class TemporalEvidence
{
    // Experimental lag tolerance. It is not a physiological blink cutoff.
    private static readonly long Span=T(80);

    private readonly record struct Change(double Rise,double Drop)
    {
        internal bool High=>Rise>=1 && Drop>=1;
        internal bool Calm=>Rise<=.65 && Drop<=.65;
        internal Change Peak(Change other)=>new(Math.Max(Rise,other.Rise),Math.Max(Drop,other.Drop));
        internal Change Floor(Change other)=>new(Math.Min(Rise,other.Rise),Math.Min(Drop,other.Drop));
        internal double Lead(Change other)=>Math.Max(0,Math.Min(Rise-other.Rise,Drop-other.Drop));
        internal bool Holding(Change peak)=>High && peak.Rise-Rise<.65 && peak.Drop-Drop<.65;
    }

    // The two channels have different units. Compare each with its own
    // counterpart across eyes. Extra opening cannot increase the other lead.
    private static Change? Read(EyeCurves b,int i,int eye,OpeningEye basis)
    {
        if(b.Line(Signal.Score,eye).Raw[i] is not {} score ||
           b.Line(Signal.Band,eye).Raw[i] is not {} band) return null;
        return new Change(Math.Max(0,(score-basis.Score)/basis.Rise),
            Math.Max(0,(basis.Band-band)/basis.Drop));
    }

    private sealed class Episode
    {
        private readonly List<(long At,Change L,Change R)> samples=[];
        private Change peakL,peakR;
        private bool holdingL=true,holdingR=true;
        private int direction;

        internal double Add(long at,Change l,Change r)
        {
            peakL=peakL.Peak(l);
            peakR=peakR.Peak(r);
            // Only an eye over both lines at onset can lead. A fall in
            // either channel by .65 or a lost crossing ends its eligibility
            // until bilateral recovery. No new direction on the return limb.
            holdingL &= l.Holding(peakL);
            holdingR &= r.Holding(peakR);
            if(!holdingL && !holdingR) return 0;

            samples.Add((at,l,r));
            if(at-samples[0].At<Span) return 0;
            // Include the point on or immediately before the time boundary.
            // No interpolation, counting frames or assuming future catch-up.
            Change floorL=l,floorR=r;
            for(int j=samples.Count-2;j>=0;j--)
            {
                var p=samples[j];
                floorL=floorL.Floor(p.L);
                floorR=floorR.Floor(p.R);
                if(at-p.At>=Span) break;
            }

            // Compare against all opposing peaks since onset, including
            // peaks outside the moving window. Equal delayed closures
            // cannot become a lead solely because the other eye reopened.
            double value=(holdingL?floorL.Lead(peakR):0)-(holdingR?floorR.Lead(peakL):0);
            if(direction==0) direction=Math.Sign(value);
            return Math.Sign(value)==direction?value:0;
        }
    }

    // Positive = subject left, negative = subject right, zero = observed
    // but no sustained lead, null = opening, invalid or awaiting fresh rest.
    internal static double?[] Extract(EyeCurves b)
    {
        var result=new double?[b.Ticks.Length];
        // Opening.Fit uses only measurements delivered in the first 3 s.
        // No span, review result, prompt, report, slot or end time is used.
        if(b.Reviewed.Scan.Rest is not {} rest) return result;
        long gate=b.Begin+T(3000);
        long? quiet=null;
        bool ready=false;
        Episode? active=null;
        Tick? prior=null;
        for(int i=0;i<b.Ticks.Length;i++)
        {
            var t=b.Ticks[i];
            if(t.At<gate) continue;
            bool gap=prior is {} p && (t.Seq!=p.Seq+1 || t.At-p.At>T(65));
            prior=t;
            var left=Read(b,i,0,rest.Left);
            var right=Read(b,i,1,rest.Right);
            bool invalid=t.Delivered-t.At>=T(100) || left==null || right==null;
            if(gap || invalid)
            {
                ready=false;
                active=null;
                quiet=null;
                if(invalid) continue;
            }
            var l=left!.Value;
            var r=right!.Value;
            if(l.Calm && r.Calm)
            {
                quiet??=t.At;
                if(t.At-quiet.Value>=T(80))
                {
                    ready=true;
                    active=null;
                }
            }
            else quiet=null;
            if(!ready) continue;
            if(l.High || r.High) active??=new Episode();
            result[i]=active?.Add(t.At,l,r)??0;
        }
        return result;
    }
}
