using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal sealed partial class SimpleComparison
{
    private static void TestLeftStudy()
    {
        static long T(int ms)=>(long)((Int128)ms*Stopwatch.Frequency/1000);
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0)
        {
            if(!ok) throw new InvalidDataException($"left comparison line {line}");
        }
        static void Feed(SimpleComparison run,int ms,double l,double r,bool gap=false)=>
            run.Observe(new(T(ms),true,[l,r]),T(ms+5),gap);

        // Expected votes in display order. Mirror every isolated pulse to
        // ensure the right side still uses all four original requirements.
        foreach(var (rest,l,r,dt,votes) in new[]{
            (.10,.62,.51,18,"1111"), (.10,.62,.55,20,"0111"),
            (.10,.44,.37,20,"0011"), (.33,.49,.38,20,"0011"),
            (.33,.47,.36,20,"0000"), (.10,.50,.445,20,"0001"),
            (.10,.62,.51,12,"0001"), (.10,.62,.51,11,"0000"),
            (.10,.41,.25,20,"0000"), (.10,.84,.84,40,"0000"),
            (.10,.84,.80,40,"0000") })
        foreach(bool mirror in new[]{false,true})
        {
            var run=new SimpleComparison(ScoreStudy.Left);
            using var session=new UnpromptedSession(direct:new OfficialScores(run));
            long n=0;
            void Publish(int ms,double a,double b)
            {
                if(mirror) (a,b)=(b,a);
                Check(session.Record(new(T(ms),true,[a,b,-1,-1,-1]),[],++n,T(ms+5)));
            }
            Publish(0,rest,rest);
            Publish(20,l,r);
            Publish(20+dt,l,r);
            var rows=run.Snapshot(T(70));
            for(int i=0;i<4;i++)
            {
                bool vote=votes[mirror?0:i]=='1';
                var expected=!vote?default(Counts):mirror?new Counts(0,1,false,true):new Counts(1,0,true,false);
                if(rows[i]!=expected) throw new InvalidDataException($"left case {l}/{r} dt={dt} mirror={mirror} row={i} {rows[i]}");
            }
            Check(session.TakeSummary()==null);
        }

        var sample=new SimpleComparison(ScoreStudy.Left);
        Feed(sample,0,.1,.1);
        Feed(sample,20,.44,.37); Feed(sample,40,.44,.37);
        Feed(sample,60,.1,.1); Feed(sample,80,.1,.1);
        Feed(sample,100,.4,.7); Feed(sample,120,.4,.7);
        sample.Reset(T(130));
        Feed(sample,140,.1,.1); Feed(sample,160,.4,.7); Feed(sample,180,.4,.7);
        Check(sample.Snapshot(T(190)).All(x=>x==default)); // one quiet frame cannot rearm
        Feed(sample,200,.1,.1); Feed(sample,220,.1,.1);
        // A weak left lead immediately followed by a strong right can lock
        // out the original right vote, or preempt it. Report each separately.
        Feed(sample,240,.62,.55); Feed(sample,260,.4,.7); Feed(sample,280,.4,.7);
        Feed(sample,300,.1,.1); Feed(sample,320,.1,.1);
        Feed(sample,340,.62,.55); Feed(sample,360,.62,.55);
        Feed(sample,380,.4,.7); Feed(sample,400,.4,.7);
        Feed(sample,420,.1,.1); Feed(sample,440,.1,.1);
        var report=sample.Finish();
        Check(report.Contains("A4 L=0 R=3") && report.Contains("A4-L1 L=1 R=1") &&
            report.Contains("A4-L2 L=2 R=1") && report.Contains("A4-L3 L=2 R=1"));
        Check(report.Contains("A4_vs_L2 sameL=0 sameR=1 addL=1 addR=0 missL=0 missR=1 RtoL=1 LtoR=0 mixed=0"));
        Check(report==sample.Finish());

        var interrupted=new SimpleComparison(ScoreStudy.Left);
        Feed(interrupted,0,.1,.1); Feed(interrupted,20,.75,.4);
        Feed(interrupted,90,.75,.4,true); Feed(interrupted,110,.75,.4); Feed(interrupted,130,.75,.4);
        Feed(interrupted,150,.1,.1); Feed(interrupted,170,.1,.1);
        for(int t=190;t<=410;t+=20) Feed(interrupted,t,.6,.6);
        Feed(interrupted,430,.75,.4); Feed(interrupted,450,.75,.4);
        Check(interrupted.Snapshot(T(460)).All(x=>x==default) && interrupted.Finish().Contains("invalid=1"));
        Console.WriteLine("PASS A4 L1 L2 L3 offline");
    }
}
