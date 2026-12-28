using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Observation only. Cue labels partition the measurements, never select a side.
// A delayed model reply belongs to the cue shown at acquisition.
internal sealed class TailCues(bool sustained)
{
    private static readonly int[] durations=[5,4,2,4,2,4,2,4,2];
    private static readonly string[] names=["rest","left1","relax1","right1","relax2","left2","relax3","right2","finish"];
    internal static readonly int Seconds=durations.Sum();
    private const int TransitionMs=150;
    private readonly long[] starts=new long[names.Length];
    private readonly Period[] periods=names.Select(_=>new Period()).ToArray();
    private readonly object gate=new();
    private readonly TailLamps shadow=new(sustained);
    private TailLamps.Trace previous;
    private int current=-1;
    internal int Advance(long now)
    {
        lock(gate)
        {
            if(current<0 || current<names.Length-1 && Stopwatch.GetElapsedTime(starts[current],now).TotalSeconds>=durations[current])
                starts[++current]=now;
            return current;
        }
    }
    internal bool Complete(long at)
    {
        lock(gate) return current==names.Length-1 && Stopwatch.GetElapsedTime(starts[^1],at).TotalSeconds>=durations[^1];
    }
    private readonly record struct Pair(double L,double R,double LeftPct,double RightPct)
    {
        internal double Score=>L-R;
        internal double Band=>RightPct-LeftPct;
    }
    private readonly record struct Peak(double Ms,Pair Mean)
    {
        internal string Format(string label)=>FormattableString.Invariant(
            $"{label} endMs={Ms:F0} blink={Mean.L:F1},{Mean.R:F1} height={Mean.LeftPct:F1},{Mean.RightPct:F1} diff={Mean.Score:F1},{Mean.Band:F1}");
    }
    // One maximum continuous span per side. Use each eye's own open reference,
    // independently of the lamp score threshold, lock and partial re-opening.
    private sealed class Evidence
    {
        private double start=-1,sum,lockLead;
        private int n;
        internal double Longest=-1;
        private double mean,end;
        internal int Locks,Lights,Faded;
        private string first="none";

        internal void Measure(double ms,double own,double other,bool gap)
        {
            double lead=own-other;
            if(gap) start=-1;
            if(own<18 || lead<5) { start=-1; return; }
            if(start<0) { start=ms; sum=0; n=0; }
            sum+=lead;
            n++;
            if(ms-start<=Longest) return;
            Longest=ms-start;
            mean=sum/n;
            end=ms;
        }
        internal void Observe(double ms,double lead,bool locked,bool lit)
        {
            if(locked) { Locks++; lockLead=lead; }
            if(!lit) return;
            if(lead<5) Faded++;
            if(++Lights==1) first=FormattableString.Invariant($"{ms:F0},{lockLead:F1},{lead:F1}");
        }
        internal string Report(string side)
        {
            string span=Longest<0 ? "none" : FormattableString.Invariant($"{Longest:F0},{mean:F1},{end:F0}");
            return $"{side} spanMsMeanEnd={span} locks={Locks} lights={Lights} faded={Faded} firstMsLockLeadLitLead={first}";
        }
    }
    private sealed class Period
    {
        private readonly Queue<Pair> recent=new(5);
        private long last;
        private int total,valid,starts;
        internal int Excluded;
        internal int Compared;
        internal readonly TailMotionPeriod Flow=new();
        internal readonly Evidence Left=new(),Right=new();
        internal Peak? Score,Band,Both;
        internal void Add(long at,long began,Pair? sample,TailLamps.Trace t,TailLamps.Trace prior,TailMotion.Result? motion)
        {
            double ms=Stopwatch.GetElapsedTime(began,at).TotalMilliseconds;
            total++;
            bool gap=last!=0 && Stopwatch.GetElapsedTime(last,at).TotalMilliseconds>50;
            bool carry=t.Start!=0 && Stopwatch.GetElapsedTime(began,t.Start).TotalMilliseconds<TransitionMs;
            if(ms<TransitionMs || carry) sample=null;
            // The full history must fit after the transition. Missing bands
            // and the lamp's own rearm state must not gate the new method.
            if(ms>=TransitionMs+120) Flow.Add(ms,motion,sample!=null && t.Ready,t.Lit);
            if(sample==null || gap) recent.Clear();
            last=at;
            // A held light counts only at its rising edge. Never credit a new
            // prompt for an action already in progress at the transition.
            bool lit=t.Lit!=Side.None && prior.Lit==Side.None;
            if(t.Start!=0 && !carry)
            {
                if(t.Start!=prior.Start) starts++;
                bool locked=t.Locked!=Side.None && prior.Locked==Side.None;
                Left.Observe(ms,t.Lead,locked && t.Locked==Side.Left,lit && t.Lit==Side.Left);
                Right.Observe(ms,-t.Lead,locked && t.Locked==Side.Right,lit && t.Lit==Side.Right);
            }
            else if(lit) Excluded++;
            double left=0,right=0;
            if(sample is {} pair && t.Ready)
            {
                Compared++;
                left=100*(1-pair.LeftPct/t.WideL);
                right=100*(1-pair.RightPct/t.WideR);
            }
            Left.Measure(ms,left,right,gap);
            Right.Measure(ms,right,left,gap);
            if(sample is not {} value) return;
            valid++;
            recent.Enqueue(value);
            if(recent.Count<5) return;
            double l=0,r=0,a=0,b=0;
            foreach(var p in recent) { l+=p.L; r+=p.R; a+=p.LeftPct; b+=p.RightPct; }
            recent.Dequeue();
            var mean=new Pair(l/5,r/5,a/5,b/5);
            var peak=new Peak(ms,mean);
            if(Score==null || Math.Abs(mean.Score)>Math.Abs(Score.Value.Mean.Score)) Score=peak;
            if(Band==null || Math.Abs(mean.Band)>Math.Abs(Band.Value.Mean.Band)) Band=peak;
            if(Both==null || Math.Min(mean.L,mean.R)>Math.Min(Both.Value.Mean.L,Both.Value.Mean.R)) Both=peak;
        }
        internal string Report(string name)=>string.Join(Environment.NewLine,
            $"CUE {name} results={total} valid={valid}",
            $"REVIEW {name} compared={Compared} starts={starts} excludedLights={Excluded}",
            Flow.Report(name),
            Left.Report("leadLeft"),Right.Report("leadRight"),Score?.Format("scorePeak")??"scorePeak missing",
            Band?.Format("bandPeak")??"bandPeak missing",Both?.Format("bothPeak")??"bothPeak missing");
    }
    internal void Add(long at,double l,double r,double? left,double? right,long now,TailMotion.Result? motion=null)
    {
        lock(gate)
        {
            shadow.Add(at,l,r,left,right,now);
            var trace=shadow.Inspect();
            int i=current;
            while(i>=0 && at<starts[i]) i--;
            if(i>=0) periods[i].Add(at,starts[i],trace.Valid && left is double a && right is double b ?
                new Pair(l,r,a,b) : null,trace,previous,motion);
            previous=trace;
        }
    }
    internal string Result=>!previous.Ready ? "未取得稳定的睁眼参考，无法完整对照第四版。" :
        periods.Any(p=>p.Flow.Paired==0) ? "部分时段缺少两种方法共同可用的读数，已结束对照。" :
        "眼部运动对照已完成\n已分别统计放松、左眼和右眼提示时的变化。";
    internal bool Empty=>periods.All(p=>p.Compared==0 && p.Flow.Measured==0 && p.Left.Lights+p.Right.Lights+p.Excluded==0);
    internal string Report()=>"SHADOW "+shadow.Report()+Environment.NewLine+
        string.Join(Environment.NewLine,periods.Select((p,i)=>p.Report(names[i])));
    internal static void Check()
    {
        static void Require(bool ok) { if(!ok) throw new InvalidDataException("eye cue fixture"); }
        var c=new TailCues(sustained:false);
        long Ms(int ms)=>Stopwatch.Frequency*ms/1000;
        void Send(int at,int count,double l=16,double r=13,double? a=20,double? b=20,int age=30)
        {
            for(int i=0;i<count;i++,at+=25) c.Add(Ms(at),l,r,a,b,Ms(at+age));
        }
        Require(Seconds==29 && c.Advance(Ms(1000))==0 && c.Advance(Ms(5999))==0);
        Send(1000,199);
        Require(c.Advance(Ms(6000))==1);
        Send(5995,1); // Reply delivered after the prompt changed.
        Send(6300,4,85,40,10,19);
        Send(6400,1,85,40,null,19);
        Send(6425,1,85,40,10,19);
        Require(c.periods[1].Score==null && c.Report().Contains("CUE rest results=200 valid=194"));
        // Opposite of the prompt, with the other eye following. Do not flip it.
        Send(6675,1);
        Send(6700,9,60,85,16,10);
        Require(c.periods[1].Score?.Mean.Score==-25 && c.periods[1].Band?.Mean.Band==-6);
        Require(c.periods[1].Right is { Longest:200, Locks:1, Lights:1, Faded:0 } && c.periods[1].Left.Lights==0);
        Require(c.Advance(Ms(10000))==2);
        // V3 can remain on its early side when both eyes later narrow equally.
        Send(10200,2);
        Send(10250,2,75,78,9,14);
        Send(10300,8,80,82,9,9);
        Require(c.periods[2].Left is { Longest:25, Locks:1, Lights:1, Faded:1 });
        Require(c.Advance(Ms(12000))==3);
        Send(12200,1);
        Send(12225,9,84,54,10,15);
        Require(c.periods[3].Score?.Mean.Score==30 && c.periods[3].Band?.Mean.Band==5);
        Require(c.periods[3].Left.Lights==1 && c.periods[3].Right.Lights==0);
        Require(c.Advance(Ms(16000))==4);
        Send(17925,1);
        Send(17950,2,84,54,10,15);
        Require(c.Advance(Ms(18000))==5);
        Send(18000,8,84,54,10,15);
        Require(c.periods[5].Excluded==1 && c.periods[5].Left.Lights==0);
        // Pixel evidence alone, broken by stale / missing samples and a gap.
        Send(18300,2);
        Send(18350,3,20,21,11,16);
        Send(18425,1,20,21,11,16,100);
        Send(18450,3,20,21,11,16);
        Send(18525,1,20,21,11,null);
        Send(18550,3,20,21,11,16);
        Send(18675,3,20,21,11,16);
        Require(c.periods[5].Left is { Longest:50, Locks:0, Lights:0 });
        Require(c.Advance(Ms(22000))==6 && c.Advance(Ms(24000))==7 && c.Advance(Ms(28000))==8);
        Require(!c.Complete(Ms(29999)) && c.Complete(Ms(30000)));
        Require(c.Result.Contains("缺少") && c.Report().StartsWith("SHADOW LAMPS v=3 ready=True"));
        Console.WriteLine("PASS eye cues, delayed frame, missing pair, gap, independent directions, complete timing");
        Console.WriteLine("PASS personal comparison, opposite sides, fading lead, carryover, stale, independent spans");
        c=new TailCues(sustained:true);
        c.Advance(Ms(1000));
        Send(1000,199);
        c.Advance(Ms(6000));
        var edge=new TailMotion.Travel(1,1);
        var change=new TailMotion.Change(edge,edge,edge);
        var moving=new TailMotion.Motion(change,change,20,25);
        var flow=new TailMotion.Result(100,default,moving);
        // A delayed reply remains in rest. The next one overlaps the cue transition.
        c.Add(Ms(5990),16,13,20,20,Ms(6020),flow);
        c.Add(Ms(6240),16,13,20,20,Ms(6270),flow);
        Require(c.periods[0].Flow.Measured==1 && c.periods[1].Flow.Measured==0);
        Send(6300,1);
        // Intentionally disagree with both the cue and v4. Missing legacy
        // bands cannot erase a valid local measurement.
        for(int i=6325;i<=6500;i+=25) c.Add(Ms(i),84,54,10,15,Ms(i+30),flow);
        c.Add(Ms(6525),84,54,null,15,Ms(6555),flow);
        var p=c.periods[1];
        Require(p.Left.Lights==1 && p.Right.Lights==0 && p.Flow is {Measured:9,Paired:8});
        Require(p.Flow.Report("left1").Contains("flowRight windows=9 runs=1 longest=9 spanMs=200"));
        Require(c.Report().StartsWith("SHADOW LAMPS v=4 ready=True"));
        Console.WriteLine("PASS guided motion, delayed, transition, opposite v4, independent missing signal");
    }
}
