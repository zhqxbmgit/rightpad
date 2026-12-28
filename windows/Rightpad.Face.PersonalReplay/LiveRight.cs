using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Right-only pulses, available on receipt of this measurement. Origin is
// capture time of the common crossing, not the time the pulse was available.
internal readonly record struct LiveRightResult(bool Ready,bool Available,bool Lead,bool Original,
    bool Relaxed,bool OriginalAvailable,long? Origin);

// One instance per uninterrupted observation clock. No cues, votes from a
// different classifier, retrospective replay or output dependencies.
internal sealed class LiveRight(long begin)
{
    // Same finite input budget as the offline trial, applied separately to
    // preparation and to each short decision window, not to the entire stream.
    private const int MaxFrames=4096;
    private readonly long gate=begin+T(3000);
    private List<TrialFrame>? preparing=[];
    private Opening? rest;
    private Gaps baseL,baseR;
    private long previousAt,previousSeq,previousReceipt;
    private bool seen,armed;
    private long? calm;
    private Episode? current;

    private readonly record struct Gaps(double A,double B,double C)
    {
        private static double? Percent(Supplement d,int axis)
        {
            if(d.Width is not (>=4 and <=2204)) return null;
            double? value=axis==0?d.A:axis==1?d.B:d.C;
            return value is >=-2204 and <=2204?100*value/d.Width:null;
        }

        // EyeCurves computes each projection's median independently over
        // complete frames delivered before the gate. Never drop all three
        // projections just because one was missing at preparation time.
        internal static Gaps? Reference(TrialFrame[] rows,bool left)
        {
            double? Median(int axis)
            {
                var x=rows.Select(f=>Percent(left?f.Left:f.Right,axis)).OfType<double>().ToArray();
                return x.Length<20?null:PersonalTrial.Level.Fit(x,0).Median;
            }
            if(Median(0) is not {} a || Median(1) is not {} b || Median(2) is not {} c) return null;
            return new Gaps(a,b,c);
        }

        internal Gaps? Delta(Supplement d)
        {
            if(Percent(d,0) is not {} a || Percent(d,1) is not {} b || Percent(d,2) is not {} c) return null;
            return new Gaps(Math.Max(0,A-a),Math.Max(0,B-b),Math.Max(0,C-c));
        }

        // Keep subtraction before addition, as in CandidateScan.Aperture.
        internal double Difference(Gaps right)
        {
            double center=B-right.B,sides=((A-right.A)+(C-right.C))/2;
            return Math.Sign(center)!=Math.Sign(sides)?0:
                Math.Sign(center)*Math.Min(Math.Abs(center),Math.Abs(sides));
        }

        internal RightConfirm.Depth Depth(double joint)=>new(B,(A+C)/2,Math.Max(0,joint));
    }

    private void Freeze(List<TrialFrame> rows)
    {
        preparing=null;
        var basis=Opening.Fit(rows.Select(x=>x.Frame).ToArray(),begin);
        if(basis==null) return;
        var good=rows.Where(x=>PersonalTrial.Complete(x.Frame)).ToArray();
        if(Gaps.Reference(good,true) is not {} left || Gaps.Reference(good,false) is not {} right) return;
        baseL=left;
        baseR=right;
        rest=basis;
    }

    private struct Hold
    {
        private long? since;
        private double peak;
        internal bool Update(long at,double depth,out bool live)
        {
            live=false;
            if(since!=null && (depth<1 || depth<peak*.65)) return false;
            if(depth<1) return true;
            since??=at;
            peak=Math.Max(peak,depth);
            live=at-since.Value>=T(90);
            return true;
        }
    }

    private sealed class Episode(long start)
    {
        private readonly CandidateScan.Support lead=new(),original=new();
        private readonly RightConfirm.Episode history=new();
        private Hold left,right;
        private int count;
        private bool lost,sentLead,sentOriginal;

        // A null result ends the whole decision window until fresh rest.
        internal LiveRightResult? Step(long at,double l,double r,Gaps? a,Gaps? b)
        {
            if(at-start>T(240) || ++count>MaxFrames || !left.Update(at,l,out bool liveL) ||
                !right.Update(at,r,out bool liveR)) return null;
            double? aperture=a is {} x && b is {} y?x.Difference(y):null;
            lost|=aperture==null;
            // Availability is measured before a pulse consumes the opportunity.
            bool available=!lost && !sentLead;
            bool oldAvailable=aperture!=null && !sentOriginal;
            bool hit=false,oldHit=false;
            if(available)
            {
                double margin=history.Add(at,a!.Value.Depth(l),b!.Value.Depth(r),aperture!.Value);
                hit=lead.Vote(margin,at)==-1 && liveR;
                sentLead=hit;
            }
            if(!sentOriginal)
            {
                // A missing geometry point restarts only the old 25 ms vote.
                // Either old direction consumes its one report for this window.
                int vote=original.Vote(aperture,at);
                oldHit=vote==-1 && liveR;
                sentOriginal=oldHit || vote==1 && liveL;
            }
            return new LiveRightResult(true,available,hit,oldHit,false,oldAvailable,hit || oldHit?start:null);
        }
    }

    internal LiveRightResult Step(TrialFrame f)
    {
        var s=f.Frame;
        bool broken=seen && (s.Seq!=previousSeq+1 || s.At<=previousAt || s.At-previousAt>T(65) ||
            s.Received<previousReceipt);
        seen=true;
        previousAt=s.At;
        previousSeq=s.Seq;
        previousReceipt=s.Received;
        bool absent=f.Gap!=BreakReason.None || s.Received<s.At ||
            s.Left.Score is not (>=0 and <=100) || s.Right.Score is not (>=0 and <=100) ||
            s.Left.BandPct is not (>0 and <=40) || s.Right.BandPct is not (>0 and <=40);
        if(s.At<gate)
        {
            if(s.At>=begin && s.Received<gate && preparing is {} rows)
            {
                if(rows.Count>=MaxFrames) preparing=null;
                else rows.Add(absent?new TrialFrame(s with {Left=PersonalTrial.Empty,Right=PersonalTrial.Empty},
                    default,default,BreakReason.Excluded):f);
            }
            if(rest==null) return default;
            // A clock returning to the already frozen preparation interval.
            broken=true;
        }
        if(preparing is {} prefix) Freeze(prefix);
        if(rest==null) return default;
        if(broken || absent || s.Received-s.At>=T(100))
        {
            armed=false;
            calm=null;
            current=null;
            return new(true,false,false,false,false,false,null);
        }

        var l=rest.Left.Size(s.Left);
        var r=rest.Right.Size(s.Right);
        bool quiet=Math.Max(l.Any,r.Any)<=.65;
        if(quiet)
        {
            calm??=s.At;
            if(s.At-calm.Value>=T(80))
            {
                armed=true;
                current=null;
            }
        }
        else calm=null;
        // Arming only occurs below both lines, so the first high after
        // arming is exactly the shared rising edge in CandidateScan.
        if(armed && Math.Max(l.Joint,r.Joint)>=1)
        {
            armed=false;
            current=new Episode(s.At);
        }
        var a=baseL.Delta(f.Left);
        var b=baseR.Delta(f.Right);
        if(current!=null)
        {
            if(current.Step(s.At,l.Joint,r.Joint,a,b) is {} result) return result;
            current=null;
        }
        bool visible=a!=null && b!=null;
        return new(true,visible && armed,false,false,visible && quiet,visible && armed,null);
    }
}
