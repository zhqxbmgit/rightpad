using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// A descriptor, never a decision. All pairs use the same valid time for both
// eyes. The caller associates the instruction only after computing both sides.
internal enum Measure
{
    Joint, Above, Longest, Lead, Score, Band, Closing, OpeningMotion, Center,
    Upper, Lower, Inner, Outer, Squint, GapB, ThreeGaps, BeforeBoth, AfterBoth
}

internal sealed class WindowMeasure
{
    private readonly double[,] area=new double[Enum.GetValues<Measure>().Length,2];
    private readonly long[] valid=new long[Enum.GetValues<Measure>().Length];
    private readonly long[] longest=new long[2];
    internal long Duration { get; }
    internal long Together { get; private set; }
    internal long Covered(Measure m)=>valid[(int)m];
    internal double Coverage(Measure m)=>(double)Covered(m)/Duration;
    internal double Value(Measure m,int eye)
    {
        if(Covered(m)==0) throw new InvalidOperationException("No paired observations");
        return m==Measure.Longest ? Ms(longest[eye]) : area[(int)m,eye]/Covered(m);
    }

    private readonly record struct Point(double Rise,double Drop)
    {
        internal double Joint=>Math.Max(0,Math.Min(Rise,Drop));
        internal bool High=>Joint>=1;
        internal bool Ahead(Point other)=>High && Rise>other.Rise && Drop>other.Drop;
    }

    private static Point? Read(EyeCurves b,int i,int eye)
    {
        var rest=b.Reviewed.Scan.Rest;
        if(rest==null || b.Line(Signal.Score,eye).Raw[i] is not {} s ||
            b.Line(Signal.Band,eye).Raw[i] is not {} a) return null;
        var basis=eye==0?rest.Left:rest.Right;
        return new Point((s-basis.Score)/basis.Rise,(basis.Band-a)/basis.Drop);
    }

    // Every new crossing in either eye, including short ones and repeats.
    // No requirement of a future peak, a report, or eventual recovery.
    internal static IEnumerable<long> Starts(EyeCurves b,long from)
    {
        bool? last=null;
        long prior=0;
        for(int i=0;i<b.Ticks.Length;i++)
        {
            var t=b.Ticks[i];
            if(t.At<from || t.Delivered>=b.Window.End) continue;
            if(t.At-prior>T(65)) last=null;
            if(Read(b,i,0) is {} l && Read(b,i,1) is {} r)
            {
                if(last==false && (l.High || r.High)) yield return t.At;
                last=l.High || r.High;
            }
            else last=null;
            prior=t.At;
        }
    }

    // Half-open capture interval. Do not use results still in flight at its end.
    // Continuous quantities use trapezoids. Binary durations require both ends.
    internal WindowMeasure(EyeCurves b,long from,long to)
    {
        if(from<b.Begin || from>=to || to>b.Window.End) throw new InvalidDataException("Window bounds");
        Duration=to-from;
        long[] run=[0,0];
        bool bothSeen=false;
        for(int i=1;i<b.Ticks.Length;i++)
        {
            var before=b.Ticks[i-1];
            var after=b.Ticks[i];
            if(before.At<from) continue;
            if(after.Delivered>=to) break;
            long dt=after.At-before.At;
            if(dt>T(65) || after.Seq!=before.Seq+1)
            {
                run[0]=run[1]=0;
                bothSeen=false;
                continue;
            }
            void Add(Measure m,double left,double right)
            {
                valid[(int)m]+=dt;
                area[(int)m,0]+=dt*left;
                area[(int)m,1]+=dt*right;
            }
            if(Read(b,i-1,0) is {} l0 && Read(b,i-1,1) is {} r0 &&
               Read(b,i,0) is {} l1 && Read(b,i,1) is {} r1)
            {
                bool l=l0.High && l1.High,r=r0.High && r1.High;
                // Count unilateral time before co-closure separately from
                // unilateral time on the way out. No future confirmation.
                if(!l0.High && !r0.High) bothSeen=false;
                if(l0.High && r0.High) bothSeen=true;
                bool leftOnly=l && !r0.High && !r1.High;
                bool rightOnly=r && !l0.High && !l1.High;
                Add(Measure.BeforeBoth,!bothSeen && leftOnly?1:0,!bothSeen && rightOnly?1:0);
                Add(Measure.AfterBoth,bothSeen && leftOnly?1:0,bothSeen && rightOnly?1:0);
                if(l && r) Together+=dt;
                run[0]=l?run[0]+dt:0;
                run[1]=r?run[1]+dt:0;
                for(int e=0;e<2;e++) longest[e]=Math.Max(longest[e],run[e]);
                Add(Measure.Longest,0,0);
                Add(Measure.Above,l?1:0,r?1:0);
                Add(Measure.Lead,l0.Ahead(r0) && l1.Ahead(r1)?1:0,r0.Ahead(l0) && r1.Ahead(l1)?1:0);
                Add(Measure.Joint,(l0.Joint+l1.Joint)/2,(r0.Joint+r1.Joint)/2);
                Add(Measure.Score,(l0.Rise+l1.Rise)/2,(r0.Rise+r1.Rise)/2);
                Add(Measure.Band,(l0.Drop+l1.Drop)/2,(r0.Drop+r1.Drop)/2);
            }
            else { run[0]=run[1]=0;bothSeen=false; }

            double? Mean(Signal s,int e)
            {
                var line=b.Line(s,e);
                return (line.Delta(i-1)+line.Delta(i))/2;
            }
            void Pair(Measure m,Signal s)
            {
                if(Mean(s,0) is {} a && Mean(s,1) is {} c) Add(m,a,c);
            }
            Pair(Measure.Center,Signal.Center);
            Pair(Measure.Upper,Signal.Upper);
            Pair(Measure.Lower,Signal.Lower);
            Pair(Measure.Inner,Signal.Inner);
            Pair(Measure.Outer,Signal.Outer);
            Pair(Measure.Squint,Signal.Squint);
            Pair(Measure.GapB,Signal.GapB);
            // A/C refer to the model's order, so use only their symmetric combination.
            double? Gaps(int e)=>(Mean(Signal.GapA,e)+Mean(Signal.GapB,e)+Mean(Signal.GapC,e))/3;
            if(Gaps(0) is {} gl && Gaps(1) is {} gr) Add(Measure.ThreeGaps,gl,gr);
            if(before.Motion is {} a0 && after.Motion is {} a1)
            {
                static double Positive(double a,double b)=>(Math.Max(0,a)+Math.Max(0,b))/2;
                var x=a0.Left.Travel.Net;
                var y=a0.Right.Travel.Net;
                var u=a1.Left.Travel.Net;
                var v=a1.Right.Travel.Net;
                Add(Measure.Closing,Positive(x,u),Positive(y,v));
                Add(Measure.OpeningMotion,Positive(-x,-u),Positive(-y,-v));
            }
        }
    }
}
