extern alias capture;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;
using static Rightpad.Face.Natural.Clock;
using static Rightpad.Face.PersonalWindow.WindowChecks;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static void TestTracking(string dir)
    {
        var a=N.TailEyeTracker.Checks.Fixture(0);
        var b=N.TailEyeTracker.Checks.Fixture(5);
        var blank=new byte[N.UhdSlots.Bytes];
        foreach(string mode in new[]{"complete","clear","lost","focus","cancel","fault"})
        {
            long now=Stopwatch.GetTimestamp();
            var done=new TaskCompletionSource();
            N.PersonalIngress? source=null;
            var link=TailLink.CheckFixture((s,token)=>{source=s;return done.Task;},()=>now,track:true);
            using var slots=new N.UhdSlots();
            var w=new ObservationWindow(null,true,link);
            Need(source==null && w.State==PageState.Home && w.Stopped && !link.Guided && !link.LocationOnly,"tracking idle");
            if(mode=="complete") Capture(w,dir,"home");
            Click(w,w.Go);
            now=Stopwatch.GetTimestamp();
            source!.Preview.Measuring(now,-22,new byte[1920*1080*4],new byte[640*360*4]);
            now=Stopwatch.GetTimestamp();
            w.TailTick();
            long initial=now;
            for(int n=1;n<=604;n++)
            {
                int i=n-4;
                now=initial+T(n*50);
                long at=now-T(10);
                var s=i%3==1?b:a;
                bool absent=mode=="complete" && i is >=5 and <=21 or 25 or 28 || mode=="lost" && i>=2;
                bool noSites=mode=="complete" && i==31;
                var sites=s.Pair;
                if(mode=="complete" && i==29) sites=sites with { Left=sites.Left with { X=sites.Left.X+40 } };
                slots.PublishFixture(mode=="complete" && i==25?blank:s.Raw,at);
                Need(slots.Take(out var held,out var stamp) && stamp==at,"tracking held");
                using(var lease=new N.UhdLease(slots,at))
                {
                    var p=absent || noSites ?
                        new N.PersonalReading(n,n,at,at+T(5),-1,-1,default,default,default,absent,noSites) :
                        new N.PersonalReading(n,n,at,at+T(5),6,9,new(sites.Left,17,null,100,30,20),
                            new(sites.Right,16,null,100,30,20),default);
                    Need(link.TrackFixture(p,slots,held.Span),"tracking frame");
                }
                w.TailTick();
                Need((link.StartTime!=0)==(n>=4) && w.CueCount==0 && link.Count==0 &&
                    w.LocationPrompts==0 && w.Raster.Source==null && w.CheckSummary==null,"no early result or prompt");
                if(mode=="complete" && i==300) Capture(w,dir,"running");
                if(mode=="lost" && i==61) break;
                if(i==12 && mode is "focus" or "cancel" or "fault")
                {
                    if(mode=="cancel") Click(w,w.Go);
                    else if(mode=="focus") w.LoseFocus();
                    break;
                }
            }
            Need(!w.Stopped,"tracking release barrier");
            if(mode=="fault") { done.SetException(new IOException("fixture")); w.TailTick(); }
            else done.SetResult();
            Drain();
            Need(w.Stopped && w.PreviewReleased==(mode!="fault") && w.SavedSummary==null &&
                link.Count==0 && w.CueCount==0,"tracking cleanup");
            if(mode is "focus" or "cancel" or "fault") Need(w.CheckSummary==null,"discard tracking");
            else
            {
                var summary=w.CheckSummary??throw new InvalidDataException("no tracking result");
                if(mode=="lost")
                {
                    Need(summary.StartsWith("TRACKING status=incomplete ") && summary.Contains("pending=True"),"bounded loss");
                    Capture(w,dir,"early");
                }
                else
                {
                    Need(summary.StartsWith("TRACKING status=complete warm=4 timedMs=30010 results=599 ") &&
                        !summary.Contains("pairErrorPx n=0") && !summary.Contains("after750=0 "),"independent comparison");
                    if(mode=="complete")
                    {
                        Need(summary.Contains("noSites=1 late=0 rows=0") &&
                            summary.Contains("MISS frames=19 tracked=18 runs=3 returned=3 pending=False longestMs=850 fullyTrackedReturned=2 checkedClose=1 conflict=1"),
                            "separate loss coverage and return agreement "+summary);
                        Capture(w,dir,"complete");
                    }
                    else Need(summary.Contains("MISS frames=0 tracked=0 runs=0") &&
                        summary.Contains("BLIND attempts=569 compared=569 close=569 "),"no real miss");
                }
            }
            w.Close();
            Console.WriteLine($"PASS tracking {mode} rows=0 prompts=0");
        }
    }
}
