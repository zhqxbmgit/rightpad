using System.Diagnostics;
using System.Globalization;

namespace Rightpad.Face.Natural;

// Descriptive statistics only. Retain a running summary per excursion, never a frame history.
internal sealed class EyeMotion
{
    private readonly Histogram left=new(),right=new();
    private readonly Dictionary<string,Segment> segments=new();
    private Segment? current;
    private int baseline;
    private double l0,r0;
    internal void Phase(int index,string? sample)
    {
        current?.Break();
        current=null;
        if(index==1 && baseline>=45)
        {
            l0=left.UpperQuartile;
            r0=right.UpperQuartile;
        }
        if(sample!=null)
        {
            current=new Segment();
            segments.Add(sample,current);
        }
    }
    internal void Break()=>current?.Break();
    internal void Observe(double ms,Reading row,byte[] packet)
    {
        if(packet.Length!=23*8) throw new InvalidDataException("motion packet");
        double Field(int i)=>BitConverter.ToDouble(packet,i*8);
        double a=Field(7),b=Field(14),x=Field(8),y=Field(15);
        bool valid=a>=4 && b>=4 && x>=0 && y>=0 && x<=a && y<=b;
        if(current==null)
        {
            if(valid)
            {
                baseline++;
                left.Add(100*x/a); right.Add(100*y/b);
            }
            return;
        }
        current.Scores.Add(ms,row.Values[0],row.Values[1]);
        if(!valid || l0<=0 || r0<=0)
        {
            current.NoPair++;
            current.Geometry.Break();
            return;
        }
        current.L.Add(x); current.R.Add(y);
        double l=Math.Clamp(100-10000*x/a/l0,0,100);
        double r=Math.Clamp(100-10000*y/b/r0,0,100);
        current.Geometry.Add(ms,l,r);
    }
    internal void Report()
    {
        current?.Break();
        Console.WriteLine(FormattableString.Invariant($"REFERENCE valid={baseline} ratioPct75={l0:F1},{r0:F1} usable={l0>0 && r0>0}"));
        foreach(var (key,s) in segments)
        {
            Console.WriteLine($"GEOMETRY {key} pairs={s.Geometry.Count} excluded={s.NoPair}");
            s.L.Report("gapPxL"); s.R.Report("gapPxR");
            s.Scores.Report(key,"score");
            s.Geometry.Report(key,"gap");
        }
    }
    private sealed class Segment
    {
        internal readonly Histogram L=new(),R=new();
        internal readonly Channel Scores=new(),Geometry=new();
        internal int NoPair;
        internal void Break() { Scores.Break(); Geometry.Break(); }
    }

    // An onset needs a preceding relaxed sample. A missing pair interrupts both
    // eyes of this channel. Never attach a later reopening to an earlier closing.
    private sealed class Channel
    {
        private double last=-1;
        private bool armed;
        private Pulse? moving;
        internal int Count;
        internal readonly List<Pulse> Events=new();
        private int overflows;
        private double diff,largestL=double.NegativeInfinity,largestR=double.NegativeInfinity;
        internal void Break()
        {
            if(moving!=null) Finish(false);
            armed=false; last=-1;
        }
        private void Finish(bool complete)
        {
            var p=moving!;
            if(Math.Max(p.L.Peak,p.R.Peak)>=45)
            {
                p.Complete=complete;
                if(Events.Count<64) Events.Add(p);
                else overflows++;
            }
            moving=null;
        }
        internal void Add(double ms,double l,double r)
        {
            if(last>=0 && ms<=last) throw new InvalidDataException("motion order");
            if(last>=0 && ms-last>100) Break();
            last=ms;
            Count++;
            largestL=Math.Max(largestL,l-r); largestR=Math.Max(largestR,r-l);
            diff+=l-r;
            if(moving==null)
            {
                if(Math.Max(l,r)<30) armed=true;
                if(!armed || Math.Max(l,r)<35) return;
                moving=new Pulse(ms);
                armed=false;
            }
            moving.Add(ms,l,r);
            if(Math.Max(l,r)<30) { Finish(true); armed=true; }
        }
        internal void Report(string key,string channel)
        {
            if(Count==0) return;
            Console.WriteLine(FormattableString.Invariant($"MOTION {key} {channel} n={Count} meanLminusR={diff/Count:F1} maxLeadLR={largestL:F1},{largestR:F1} events={Events.Count} overflow={overflows}"));
            foreach(var pulse in Events) pulse.Report();
        }
    }
    private sealed class Side
    {
        internal double On=-1,High=-1,LastHigh=-1,End=-1,Peak;
        internal void Add(double ms,double v)
        {
            Peak=Math.Max(Peak,v);
            if(v>=35)
            {
                if(On<0) On=ms;
                End=-1;
            }
            if(v>=55)
            {
                if(High<0) High=ms;
                LastHigh=ms;
            }
            if(v<35 && On>=0 && End<0) End=ms;
        }
        internal double Rise=>High>=0 ? High-On : -1;
        internal double Fall=>LastHigh>=0 && End>=0 ? End-LastHigh : -1;
    }
    private sealed class Pulse(double start)
    {
        internal readonly Side L=new(),R=new();
        internal bool Complete;
        private double last=-1,prevDiff,area,maxGap,atL,atR;
        internal void Add(double ms,double l,double r)
        {
            L.Add(ms,l); R.Add(ms,r);
            if(last>=0)
            {
                maxGap=Math.Max(maxGap,ms-last);
                area+=(ms-last)*(prevDiff+l-r)/2;
            }
            if(l+r>atL+atR) { atL=l; atR=r; }
            last=ms; prevDiff=l-r;
        }
        private static string N(double x)=>x.ToString("F0",CultureInfo.InvariantCulture);
        private static string D(double x)=>x<0 ? "?" : N(x);
        internal static string Difference(double a,double b)=>a<0 || b<0 ? "?" : N(a-b);
        internal void Report()
        {
            double span=last-start;
            string mean=span>0 ? (area/span).ToString("F1",CultureInfo.InvariantCulture) : "?";
            Console.WriteLine(FormattableString.Invariant($"PULSE startMs={start:F0} spanMs={span:F0} complete={Complete} maxStepMs={maxGap:F0} peakLR={L.Peak:F1},{R.Peak:F1} pairedLR={atL:F1},{atR:F1} meanLminusR={mean} onLminusR={Difference(L.On,R.On)} releaseLminusR={Difference(L.End,R.End)} riseMs={D(L.Rise)},{D(R.Rise)} fallMs={D(L.Fall)},{D(R.Fall)}"));
        }
    }

    internal static void Test()
    {
        static void Check(bool value) { if(!value) throw new InvalidDataException("motion fixture"); }
        var test=new EyeMotion();
        var data=new byte[23*8];
        void Set(int field,double value)=>BitConverter.TryWriteBytes(data.AsSpan(8*field),value);
        Set(7,50); Set(14,60);
        void Feed(int t,double l,double r)
        {
            Set(8,l); Set(15,r);
            test.Observe(t,new Reading(1,true,[20,20]),data);
        }
        test.Phase(0,null);
        for(int i=0;i<60;i++) Feed(200+i*16,i<12 ? 1 : 10,15);
        test.Phase(1,"natural");
        Check(test.l0==20 && test.r0==25);
        Feed(200,10,15); Feed(220,6,15); Feed(240,3,9); Feed(260,2,6);
        Feed(280,3,12); Feed(300,6,15); Feed(320,10,15);
        var first=test.segments["natural"].Geometry.Events.Single();
        Check(first.Complete && first.L.On==220 && first.R.On==240 && first.L.Rise==20 &&
            first.L.Fall==40 && first.R.Fall==20 && first.L.Peak==80 && first.R.Peak==60);
        Feed(340,10,2); Feed(360,10,-1); Feed(380,10,3); Feed(400,10,15);
        Feed(420,1,2); Feed(540,10,15);
        var events=test.segments["natural"].Geometry.Events;
        Check(events.Count==3 && !events[1].Complete && !events[2].Complete && events[1].L.On<0);
        test.Phase(2,null); test.Phase(3,"left1");
        Feed(200,10,15); Feed(220,10,4); Feed(240,10,15);
        var other=test.segments["left1"].Geometry.Events.Single();
        Check(other.R.Peak>70 && other.L.Peak==0 && Pulse.Difference(other.L.On,other.R.On)=="?");
        var shortTest=new EyeMotion();
        shortTest.Phase(1,"natural");
        shortTest.Observe(200,new Reading(1,true,[10,10]),data);
        Check(shortTest.current!.NoPair==1 && shortTest.current.Geometry.Count==0);
        Console.WriteLine("PASS independent eye baselines, proportional closure, leading eye, recovery, missing geometry, interruption, gaps and absent baseline");
    }
}
