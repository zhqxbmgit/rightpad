using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Summary of one cue, selected without knowing which eye the cue names.
// Consecutive overlapping windows describe motion, not independent actions.
internal sealed class TailMotionPeriod
{
    private sealed class Run
    {
        private int samples;
        private double start,peakAt;
        private TailMotion.Result peak;
        private Side lamp;
        internal int Windows,Longest;
        internal double Span;
        internal void End()=>samples=0;
        internal void Add(double ms,TailMotion.Result value,Side lit)
        {
            Windows++;
            if(samples++==0) { start=ms; peak=default; }
            if(Math.Abs(value.MeanLead)>Math.Abs(peak.MeanLead))
            {
                peak=value;
                peakAt=ms;
                lamp=lit;
            }
            if(samples==1) runs++;
            double span=ms-start;
            if(Longest!=0 && (span<Span || span==Span && Math.Abs(peak.MeanLead)<=Math.Abs(best.MeanLead))) return;
            Span=span;
            Longest=samples;
            best=peak;
            bestPeakAt=peakAt;
            bestLamp=lamp;
        }
        private int runs;
        private TailMotion.Result best;
        private double bestPeakAt;
        private Side bestLamp;
        private static string Detail(TailMotion.Motion m)
        {
            var v=m.Mean;
            return FormattableString.Invariant($"{v.Inner.Down:F2},{v.Inner.Up:F2},{v.Center.Down:F2},{v.Center.Up:F2},{v.Outer.Down:F2},{v.Outer.Up:F2}");
        }
        internal string Report(string side)
        {
            if(Longest==0) return $"flow{side} windows=0";
            var l=best.Left;
            var r=best.Right;
            return FormattableString.Invariant($"flow{side} windows={Windows} runs={runs} longest={Longest} spanMs={Span:F0} peakMs={bestPeakAt:F0} historyMs={best.SpanMs:F0} lead={best.MeanLead:F2} net={l.Travel.Net:F2},{r.Travel.Net:F2} speed={l.Speed:F1},{r.Speed:F1} onsetMs={l.OnsetMs??-1:F0},{r.OnsetMs??-1:F0} v4Lit={bestLamp} meanL={Detail(l)} meanR={Detail(r)}");
        }
    }
    private readonly Run left=new(),right=new();
    internal int Measured,Paired;
    private int available;
    private double last;
    internal void Add(double ms,TailMotion.Result? result,bool paired,Side lamp)
    {
        available++;
        if(result==null || ms-last>50) { left.End(); right.End(); }
        last=ms;
        if(result is not {} value) return;
        Measured++;
        if(paired) Paired++;
        if(value.Leading==Side.Left) left.Add(ms,value,lamp); else left.End();
        if(value.Leading==Side.Right) right.Add(ms,value,lamp); else right.End();
    }
    internal string Report(string name)=>string.Join(Environment.NewLine,
        $"FLOW {name} eligible={available} measured={Measured} pairedV4={Paired}",
        left.Report("Left"),right.Report("Right"));
}
