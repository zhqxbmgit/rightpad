using System.Diagnostics;
using System.Text;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal enum ScoreStudy { Simple, Left, Right, Hold }

// A1..A3 operate on the same two raw Face Landmarker scores as A4.
// Bits 1 and 2 refer to the user's left and right. A1 may emit both.
internal sealed partial class SimpleComparison
{
    private const double Threshold=.60, Difference=.10;
    private readonly SensitiveBlink high=new();
    private static readonly SensitiveBlink.Limits L3=new(42,15,5,12_000);
    private readonly SensitiveBlink[]? methods;
    private readonly Pairing[] pairs;
    private readonly ScoreStudy study;
    private readonly BlinkDurationStudy? duration;
    internal SimpleComparison(ScoreStudy study=ScoreStudy.Simple)
    {
        this.study=study;
        if(study==ScoreStudy.Hold)
        {
            rows=[new(),new(),new()];
            pairs=[];
            duration=new BlinkDurationStudy(rows);
            return;
        }
        if(study==ScoreStudy.Right)
        {
            methods=[new(L3),new(L3,rightLead:7),new(L3,rightLead:6)];
            pairs=[new(0,1),new(0,2),new(1,2)];
        }
        else if(study==ScoreStudy.Left)
        {
            methods=[high,new(new(46,18,6,18_000)),new(new(42,15,6,18_000)),new(L3)];
            pairs=[new(0,1),new(0,2),new(0,3)];
        }
        else pairs=[new(0,1),new(0,2),new(0,3),new(1,2),new(1,3),new(2,3)];
        rows=Enumerable.Range(0,methods?.Length??4).Select(_=>new Row()).ToArray();
    }
    private int prior=3,pending,recovery;
    private bool rawArmed,confirmedArmed;
    private long since,first=-1;
    private int frames,invalid;
    private readonly object gate=new();

    private int Confirm(long us,double peak,int direction)
    {
        if(peak<.45)
        {
            if(++recovery>=2) confirmedArmed=true;
        }
        else recovery=0;
        if(!confirmedArmed || direction==0) { pending=0; return 0; }
        if(pending!=direction) { pending=direction; since=us; return 0; }
        if(us-since<25_000) return 0;
        confirmedArmed=false;
        pending=0;
        return direction;
    }

    // These boundaries are for reporting only. No method is armed or reset by them.
    private sealed class Row
    {
        internal int Left,Right,Mask,First,Reports,Segments,Both,Repeats,OffsetL,OffsetR;
        internal long LeftAt=-1,RightAt=-1;
        internal readonly Histogram Delay=new();
        internal void Add(int vote,long received,long start)
        {
            if(vote==0) return;
            if(First==0)
            {
                First=vote;
                Delay.Add(Stopwatch.GetElapsedTime(start,received).TotalMilliseconds);
            }
            Mask|=vote;
            if((vote&1)!=0) { Left++; LeftAt=received; Reports++; }
            if((vote&2)!=0) { Right++; RightAt=received; Reports++; }
        }
        internal void Close()
        {
            if(Mask!=0) Segments++;
            if(Mask==3) Both++;
            if(Reports>0) Repeats+=Reports-(Mask==3?2:1);
            Mask=First=Reports=0;
        }
    }

    private sealed class Pairing(int i,int j)
    {
        private int same,opposite,mixed,onlyI,onlyJ;
        private readonly int[,] bySide=new int[4,4];
        internal void Close(Row[] rows)
        {
            int a=rows[i].Mask,b=rows[j].Mask;
            if(a==0 && b==0) return;
            bySide[a,b]++;
            if(a==0) onlyJ++;
            else if(b==0) onlyI++;
            else if(a==3 || b==3) mixed++;
            else if(a==b) same++;
            else opposite++;
        }
        public override string ToString()=>
            $"A{i+1}_A{j+1} same={same} opposite={opposite} mixed={mixed} onlyFirst={onlyI} onlySecond={onlyJ}";
        internal string CompareSides(ScoreStudy study)=>
            (study==ScoreStudy.Left?$"A4_vs_L{j}":i==0?$"L3_vs_R{j}":$"R{i}_vs_R{j}")+
            $" sameL={bySide[1,1]} sameR={bySide[2,2]} addL={bySide[0,1]} addR={bySide[0,2]} "+
            $"missL={bySide[1,0]} missR={bySide[2,0]} RtoL={bySide[2,1]} LtoR={bySide[1,2]} "+
            $"mixed={mixed+bySide[0,3]+bySide[3,0]}";
    }

    private readonly Row[] rows;
    private long begin=-1,reset=-1;
    private int quiet,segments,cuts,resets,unchosen;
    private void Close(bool cut)
    {
        if(begin<0) return;
        segments++;
        if(cut) cuts++;
        if(rows.All(x=>x.Mask==0)) unchosen++;
        foreach(var p in pairs) p.Close(rows);
        foreach(var row in rows) row.Close();
        begin=-1;
        quiet=0;
    }

    internal void Observe(Reading r,long received,bool gap)
    {
        lock(gate)
        {
            frames++;
            if(first<0) first=r.At;
            long us=(long)((Int128)(r.At-first)*1_000_000/Stopwatch.Frequency);
            double l=r.Values[0],v=r.Values[1];
            bool valid=r.Found && !gap && (Int128)(received-r.At)*10<=Stopwatch.Frequency &&
                l is >=0 and <=1 && v is >=0 and <=1;
            if(duration!=null)
            {
                if(!valid) invalid++;
                duration.Observe(us,r.At,received,valid,l*100,v*100);
                if(r.At<=reset) ClearVisible();
                return;
            }
            double peak=Math.Max(l,v);
            if(methods!=null)
            {
                // A light closure can qualify below .46. Use one reporting
                // interval for all methods, including the reference.
                if(valid && begin<0 && 100*peak>=42) begin=r.At;
                for(int i=0;i<methods.Length;i++)
                {
                    var side=methods[i].Step(us,valid,100*l,100*v,Side.None,null);
                    if(begin>=0) rows[i].Add(Vote(side),received,begin);
                }
            }
            else
            {
                var side=high.Step(us,valid,100*l,100*v,Side.None,null);
                if(valid) ObserveSimple(r.At,received,us,l,v,peak,Vote(side));
            }
            if(!valid)
            {
                invalid++;
                prior=3; pending=recovery=0;
                rawArmed=confirmedArmed=false;
                Close(true);
                return;
            }
            if(begin<0) return;
            if(r.At<=reset) ClearVisible();
            if(peak>=.41) quiet=0;
            else if(++quiet>=2) Close(false);
        }
    }
    private static int Vote(Side side)=>side==Side.Left?1:side==Side.Right?2:0;
    private void ObserveSimple(long at,long received,long us,double l,double v,double peak,int a4)
    {
        int above=(l>=Threshold?1:0)|(v>=Threshold?2:0);
        int a1=above & ~prior;
        prior=above;
        int direction=peak>=Threshold && peak>=Math.Min(l,v)+Difference ? (l>v?1:2) : 0;
        if(above==0) rawArmed=true;
        int a2=rawArmed?direction:0;
        if(a2!=0) rawArmed=false;
        int a3=Confirm(us,peak,direction);
        if(begin<0 && peak>=.46) begin=at;
        if(begin<0) return;
        rows[0].Add(a1,received,begin);
        rows[1].Add(a2,received,begin);
        rows[2].Add(a3,received,begin);
        rows[3].Add(a4,received,begin);
    }

    private void ClearVisible()
    {
        foreach(var row in rows)
        {
            row.OffsetL=row.Left; row.OffsetR=row.Right;
            row.LeftAt=row.RightAt=-1;
        }
    }
    internal void Reset(long now)
    {
        lock(gate) { resets++; reset=now; ClearVisible(); }
    }
    internal readonly record struct Counts(int L,int R,bool LitL,bool LitR,bool RecentL=false,bool RecentR=false);
    internal Counts[] Snapshot(long now)
    {
        bool Lit(long t)=>t>=0 && Stopwatch.GetElapsedTime(t,now).TotalMilliseconds<1200;
        lock(gate)
            return rows.Select(x=>duration==null
                ?new Counts(x.Left-x.OffsetL,x.Right-x.OffsetR,Lit(x.LeftAt),Lit(x.RightAt))
                :new Counts(x.Left-x.OffsetL,x.Right-x.OffsetR,
                    x.LeftAt>=0 && duration.Held(x,1,now),x.RightAt>=0 && duration.Held(x,2,now),
                    Lit(x.LeftAt),Lit(x.RightAt))).ToArray();
    }
    internal string Finish()
    {
        lock(gate)
        {
            if(duration!=null) return duration.Finish(frames,invalid,resets);
            Close(true);
            if(methods==null) high.End();
            else foreach(var method in methods) method.End();
            var output=new StringBuilder();
            string mode=study.ToString().ToUpperInvariant();
            output.AppendLine($"{mode} v=1 frames={frames} invalid={invalid} resets={resets} segments={segments} cut={cuts} none={unchosen}");
            for(int i=0;i<rows.Length;i++)
            {
                var row=rows[i];
                string label=study switch {
                    ScoreStudy.Right=>i==0?"L3":$"R{i}",
                    ScoreStudy.Left=>i==0?"A4":$"A4-L{i}",
                    _=>$"A{i+1}" };
                output.AppendLine($"{label} L={row.Left} R={row.Right} segments={row.Segments} both={row.Both} repeated={row.Repeats} "+
                    row.Delay.SummaryText("firstDeliveryMs"));
            }
            foreach(var p in pairs) output.AppendLine(methods==null?p.ToString():p.CompareSides(study));
            return output.ToString();
        }
    }

#if !PERSONAL_REPLAY
    internal static void Test()
    {
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0)
        {
            if(!ok) throw new InvalidDataException($"same frame comparison line {line}");
        }
        static long T(int ms)=>(long)((Int128)ms*Stopwatch.Frequency/1000);
        foreach(bool mirror in new[]{false,true})
        {
            var compare=new SimpleComparison();
            var direct=new OfficialScores(compare);
            using var session=new UnpromptedSession(direct:direct);
            long n=0;
            void Feed(int ms,double a,double b)
            {
                if(mirror) (a,b)=(b,a);
                Check(session.Record(new(T(ms),true,[a,b,-1,-1,-1]),[],++n,T(ms+9)));
            }
            void CountsAt(int ms,params int[] expected)
            {
                var rows=compare.Snapshot(T(ms+9));
                for(int i=0;i<4;i++)
                {
                    var row=rows[i];
                    int value=mirror?row.R:row.L;
                    if(value!=expected[i]) throw new InvalidDataException($"mirror={mirror} t={ms} A{i+1} count={value} expected={expected[i]}");
                }
            }
            Feed(0,.1,.1); Feed(20,.1,.1);
            Feed(40,.60,.50); CountsAt(40,1,1,0,0);
            Feed(64,.76,.52); CountsAt(64,1,1,0,1);
            Feed(65,.76,.52); CountsAt(65,1,1,1,1);
            Feed(85,.76,.52); CountsAt(85,1,1,1,1);
            compare.Reset(T(95));
            Feed(105,.76,.52); CountsAt(105,0,0,0,0);
            Feed(125,.1,.1); Feed(145,.1,.1);
            Feed(165,.84,.84); Feed(205,.84,.84); CountsAt(205,1,0,0,0);
            Check(compare.Snapshot(T(214))[0]==new Counts(1,1,true,true));
            Feed(225,.1,.1); Feed(245,.1,.1);
            Feed(265,.55,.38); Feed(285,.55,.38); CountsAt(285,1,0,0,1);
            Feed(305,.1,.1); Feed(325,.1,.1);
            Feed(345,.81,.57); Feed(365,.1,.1); Feed(385,.1,.1); CountsAt(385,2,1,0,1);
            Feed(460,.8,.4); Feed(480,.8,.4); Feed(500,.8,.4); CountsAt(500,2,1,0,1);
            var report=compare.Finish();
            // The elevated scores after the gap are an incomplete fifth
            // segment. They must be counted, but cannot rearm or vote.
            Check(report.Contains("invalid=1 resets=1 segments=5 cut=1 none=1") && report.Contains("both=1") &&
                report.Contains("A2_A3 same=1 opposite=0 mixed=0 onlyFirst=1 onlySecond=0") && report==compare.Finish());
        }
        var bad=new SimpleComparison();
        bad.Observe(new(T(20),true,[0,0]),T(21),false);
        bad.Observe(new(T(40),true,[.9,.2]),T(141),false);
        bad.Observe(new(T(160),false,[-1,-1]),T(161),false);
        Check(bad.Snapshot(T(200)).All(x=>x==default) && bad.Finish().Contains("invalid=2"));
        Console.WriteLine("PASS A1 A2 A3 A4 offline");
        TestLeftStudy();
        TestRightStudy();
        TestDurationStudy();
    }
#endif
}
