using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal sealed partial class SimpleComparison
{
    private static void TestDurationStudy()
    {
        static void Check(bool ok,[System.Runtime.CompilerServices.CallerLineNumber]int line=0)
        {
            if(!ok) throw new InvalidDataException($"duration comparison line {line}");
        }
        static long T(int ms)=>(long)((Int128)ms*Stopwatch.Frequency/1000);
        foreach(bool mirror in new[]{false,true})
        {
            var run=new SimpleComparison(ScoreStudy.Hold);
            using var session=new UnpromptedSession(direct:new OfficialScores(run));
            long n=0;
            void Feed(int ms,double a=.64,double b=.62)
            {
                if(mirror) (a,b)=(b,a);
                Check(session.Record(new(T(ms),true,[a,b,-1,-1,-1]),[],++n,T(ms+10)));
            }
            void Verify(int ms,int fired,bool held=true)
            {
                var rows=run.Snapshot(T(ms+10));
                Check(rows.Length==3);
                for(int i=0;i<rows.Length;i++)
                {
                    int hits=i<fired?1:0;
                    Check(rows[i].L==(mirror?0:hits) && rows[i].R==(mirror?hits:0));
                    Check(rows[i].LitL==(!mirror && held && hits==1) && rows[i].LitR==(mirror && held && hits==1));
                }
            }
            Feed(0,.1,.1);
            // .055 lead qualifies with symmetric L3. Later the other eye
            // follows to within .02. Delivery time cannot advance a deadline.
            Feed(20,.50,.445); Feed(32,.50,.445); Feed(70);
            Feed(99); Verify(99,0); Feed(100); Verify(100,1);
            Feed(139); Verify(139,1); Feed(140); Verify(140,2);
            Feed(180); Feed(199); Verify(199,2); Feed(200); Verify(200,3);
            for(int t=240;t<=520;t+=40) Feed(t);
            Verify(520,3);
            Feed(540,.1,.1); Verify(540,3,false);
            Feed(560,.7,.5); Feed(580,.7,.5); Verify(580,3,false);
            Feed(600,.1,.1); Feed(620,.1,.1);
            Feed(640,.7,.5); Feed(660,.7,.5); Feed(700,.7,.5);
            Feed(720,.1,.1); Verify(720,3,false); // release on boundary
            Feed(740,.1,.1);
            run.Reset(T(750));
            Feed(760,.83,.83); Feed(800,.83,.83); Feed(840,.83,.83);
            Feed(860,.1,.1); Feed(880,.1,.1);
            Verify(880,0);
            string report=run.Finish();
            Check(report.Contains(mirror?"Immediate L=0 R=2":"Immediate L=2 R=0"));
            Check(report.Contains("B1_stops Released=1 Both=0 Reversed=0 Interrupted=0 End=0 releasedBefore=0"));
            Check(report.Contains("B2_stops Released=1 Both=0 Reversed=0 Interrupted=0 End=0 releasedBefore=1"));
            Check(report==run.Finish() && session.TakeSummary()==null);
        }

        foreach(string reason in new[]{"Both","Reversed","Released","Gap","Stale","Missing","End","Band"})
        {
            var run=new SimpleComparison(ScoreStudy.Hold);
            void Feed(int ms,double l=.7,double r=.5)=>
                run.Observe(new(T(ms),l>=0,[l,r]),T(ms+5),false);
            Feed(0,.1,.1); Feed(20); Feed(40); Feed(80); Feed(100);
            if(reason=="Band")
            {
                Feed(140,.39,.32);
                Check(run.Snapshot(T(150))[1].L==0);
                Feed(160); Check(run.Snapshot(T(170))[1].L==1);
                run.Reset(T(170)); Feed(180);
                Check(run.Snapshot(T(190)).All(x=>x==default));
                Feed(200); Check(run.Snapshot(T(210))[2].L==1);
                continue;
            }
            switch(reason)
            {
                case "Both": Feed(120,.95,.94); break;
                case "Reversed": Feed(120,.57,.70); break;
                case "Released": Feed(120,.2,.2); break;
                case "Gap": run.Observe(new(T(155),true,[.7,.5]),T(160),true); break;
                case "Stale": run.Observe(new(T(120),true,[.7,.5]),T(221),false); break;
                case "Missing": Feed(120,-1,-1); break;
            }
            if(reason!="End")
            {
                Check(!run.Snapshot(T(165))[0].LitL);
                for(int t=170;t<=330;t+=40) Feed(t);
            }
            string why=reason is "Gap" or "Stale" or "Missing"?"Interrupted":reason;
            var report=run.Finish();
            Check(report.Contains("B1 ms=80 L=1 R=0") && report.Contains("B2 ms=120 L=0 R=0 filteredL=1"));
            Check(report.Split('\n').Count(x=>x.Contains("_stops") && x.Contains(why+"=1"))==2);
        }
        var late=new SimpleComparison(ScoreStudy.Hold);
        for(int ms=0;ms<=400;ms+=20)
        {
            double l=ms==0?.1:ms<180?.55:.7;
            late.Observe(new(T(ms),true,[l,ms==0?.1:.55]),T(ms+5),false);
        }
        Check(late.Snapshot(T(410)).All(x=>x.L==1 && x.R==0));
        Console.WriteLine("PASS B1 B2 B3 offline");
    }
}
