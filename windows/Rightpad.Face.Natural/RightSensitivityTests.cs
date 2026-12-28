using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal sealed partial class SimpleComparison
{
    private static void TestRightStudy()
    {
        static long T(int ms)=>(long)((Int128)ms*Stopwatch.Frequency/1000);
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0)
        {
            if(!ok) throw new InvalidDataException($"right comparison line {line}");
        }

        // Reach each right lead at the same peak, then isolate peak, rise and time.
        foreach(var (rest,l,r,ms,votes) in new[]{
            (.10,.42,.50,18,"RRR"), (.10,.43,.50,18,"-RR"),
            (.10,.44,.50,18,"--R"), (.10,.445,.50,20,"---"),
            (.10,.35,.45,20,"---"), (.33,.40,.50,20,"---"),
            (.10,.36,.50,17,"---"), (.10,.84,.84,40,"---"),
            (.10,.44,.38,12,"LLL"), (.10,.44,.38,11,"---"),
            (.10,.50,.445,20,"LLL"), (.10,.50,.46,20,"---") })
        {
            var run=new SimpleComparison(ScoreStudy.Right);
            using var session=new UnpromptedSession(direct:new OfficialScores(run));
            long n=0;
            void Publish(int at,double a,double b)=>
                Check(session.Record(new(T(at),true,[a,b,-1,-1,-1]),[],++n,T(at+5)));
            Publish(0,rest,rest);
            Publish(20,l,r);
            Publish(20+ms,l,r);
            var results=run.Snapshot(T(70));
            Check(results.Length==3);
            for(int i=0;i<3;i++)
            {
                var expected=votes[i] switch {
                    'L'=>new Counts(1,0,true,false),'R'=>new Counts(0,1,false,true),_=>default };
                if(results[i]!=expected) throw new InvalidDataException($"right case {l}/{r} dt={ms} row={i} {results[i]}");
            }
            Check(session.TakeSummary()==null);
        }

        // Compare the reference against the actual L3 in the previous four-row viewer.
        var old=new SimpleComparison(ScoreStudy.Left);
        var current=new SimpleComparison(ScoreStudy.Right);
        int t=0;
        void Feed(double l,double r,bool gap=false)
        {
            var reading=new Reading(T(t),true,[l,r]);
            old.Observe(reading,T(t+5),gap);
            current.Observe(reading,T(t+5),gap);
            Check(old.Snapshot(T(t+6))[3]==current.Snapshot(T(t+6))[0]);
            t+=20;
        }
        void Rest() { Feed(.1,.1); Feed(.1,.1); }
        void Hold(double l,double r) { Feed(l,r); Feed(l,r); }
        Rest(); Hold(.44,.37);
        Rest(); Hold(.43,.50);
        Rest(); Hold(.44,.50);
        // All three must have voted before testing that a display reset
        // and a single quiet frame cannot rearm any of them.
        Rest(); Hold(.4,.7);
        old.Reset(T(t-1)); current.Reset(T(t-1));
        Feed(.1,.1); Hold(.4,.7);
        Check(current.Snapshot(T(t)).All(x=>x==default));
        // One right-leading frame can lock out a later left. Two can preempt it.
        Rest(); Feed(.44,.50); Hold(.7,.4);
        Rest(); Hold(.44,.50); Hold(.7,.4);
        Rest(); Feed(.43,.50); Feed(.43,.50,true); Hold(.43,.50);
        Rest();
        var report=current.Finish();
        Check(report.StartsWith("RIGHT v=1") && report.Contains("invalid=1 resets=1"));
        Check(report.Contains("L3 L=3 R=1") && report.Contains("R1 L=3 R=2") && report.Contains("R2 L=1 R=4"));
        Check(report.Contains("L3_vs_R1 sameL=3 sameR=1 addL=0 addR=1 missL=0 missR=0 RtoL=0 LtoR=0 mixed=0"));
        Check(report.Contains("L3_vs_R2 sameL=1 sameR=1 addL=0 addR=2 missL=1 missR=0 RtoL=0 LtoR=1 mixed=0"));
        Check(report.Contains("R1_vs_R2 sameL=1 sameR=2 addL=0 addR=1") && report==current.Finish());
        Console.WriteLine("PASS L3 R1 R2 offline");
    }
}
