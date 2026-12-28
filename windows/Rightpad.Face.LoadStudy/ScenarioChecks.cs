using System.Windows;
using System.Windows.Controls.Primitives;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.LoadStudy;

internal static partial class Checks
{
    private sealed class Scenario
    {
        private long now=100;
        internal int Calls;
        internal int Starts;
        internal string? Receipt;
        internal readonly Study Study;
        internal readonly Panel Ui;
        internal Scenario(bool fail=false)
        {
            Study=new(()=>now, text =>
            {
                Calls++;
                if (fail) throw new IOException("No recipient");
                Receipt=text;
                return true;
            });
            Ui=new(Study);
            Ui.Draw();
        }

        internal void Snap(string? name=null) { Ui.Draw(); Ui.Render(name); }

        internal void Begin(bool render=false)
        {
            if (Study.Page==Page.Choose)
            {
                if (render) Snap("01-select");
                Ui.Click("select");
                if (render) Snap("02-confirm");
                Ui.Click("confirm");
                Starts++;
                Require(Study.Page==Page.Switch && Study.Current?.Window==null,"No work before handoff");
                if (render) Snap("03-handoff");
                now+=250_000;
                Study.Pulse(new Safety(null));
                Study.Pulse(Fixtures.Active with { View=GameView.Menu });
                Require(Study.Current!.Phase==Phase.Handoff,"Started inside initial menu");
            }
            else Require(Study.Page==Page.Transition,"Unexpected second start");
            now+=50_000;
            Study.Pulse(Fixtures.Active);
            Require(Study.Current?.Phase==Phase.Starting,"Handoff");
            if (render) Snap();
            Study.Ready();
            for (int i=0;i<Study.WarmSeconds*10;i++)
            {
                now+=100_000;
                Study.Pulse(Fixtures.Active);
                if (i==2 && render && Study.Second) Snap("06-warm");
                if (Study.Second) Study.Work(new(1,i+1,now-25_000,i+1,0),true);
            }
            Require(Study.Current!.Phase==Phase.Measuring && Study.Remaining==60,"Warm boundary");
        }

        internal void Pass(bool slower=false,bool render=false,bool drop=false,bool missingWork=false,
            bool clean=true, bool cancelRelease=false, bool lostAtDeadline=false)
        {
            Begin(render);
            long t=now;
            int n=0;
            while (now<t+Study.MeasureUs)
            {
                Study.Pulse(Fixtures.Active);
                if (now-t==20_000_000)
                    Require(Study.Page==Page.Active && Study.Remaining==40,"Ended at the old cutoff");
                if (Study.Second && n%4==0)
                    Study.Work(new(1,n+100,now-22_000,n+100,1),!missingWork);
                Study.Present(new(Fixtures.Target,1,n+1,now));
                if (render && n==900) Snap(Study.Second ? "07-on" : "04-off");
                now+=slower ? (n%192) switch { 190=>40_000, 191=>60_000, _=>10_000 } : 10_000;
                n++;
            }
            if (lostAtDeadline) Study.Current!.Watch();
            Study.Pulse(lostAtDeadline ? new Safety(null) : Fixtures.Active);
            Require(Study.Page==Page.Saving && !Study.Current!.Usable,"Published before release");
            Study.Close(true);
            Require(Calls==0 && Study.Page==Page.Saving,"Share before release");
            if (render && !Study.Second) Snap("08-release");
            if (cancelRelease) Study.Stop();
            Study.Released(clean,drop);
            Snap();
        }

        internal void Delay(long us) => now+=us;
    }

    private static void ScreenChecks()
    {
        var good=new Scenario();
        good.Pass(render:true);
        Require(good.Study.Page==Page.Transition && good.Study.Before?.Intervals==5999,"Baseline intervals");
        good.Snap("05-auto");
        good.Pass(render:true);
        Require(good.Starts==1 && good.Study.Second && good.Calls==0,"One start/no automatic return");
        good.Snap("09-feel");
        good.Ui.Click("same");
        good.Snap("10-close");
        Require(good.Study.Result.Advice==Advice.Close && good.Study.Result.FpsPct==0 &&
            good.Study.Before!.LowOne==100 && good.Calls==0,"Equal conditions");
        good.Ui.Click("exit");
        Require(good.Calls==0 && good.Study.Page==Page.Closed,"Unrequested share");

        var worse=new Scenario();
        worse.Pass();
        worse.Pass(true);
        worse.Ui.Click("same");
        worse.Snap("11-slower");
        var result=worse.Study.Result;
        Require(result.Advice==Advice.CheckLoad && worse.Study.After?.Over50==29 &&
            worse.Study.After.Over33==59 && worse.Study.After.P99Ms==40 &&
            worse.Study.After.LowOne==20,"Tail mean or stalled frames");
        Host.Save("game-fixtures.json",new {
            Origin="合成时间戳，未连接真实游戏",Equal=good.Study.Result,Before=worse.Study.Before,
            Slower=worse.Study.After,Delta=result
        });
        var stale=worse.Ui.Find("share");
        worse.Ui.Click("share");
        stale.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Require(worse.Calls==1 && worse.Receipt!.StartsWith("构造演练") &&
            !worse.Receipt.Contains("Pid") && worse.Study.Page==Page.Closed,"Single share");

        foreach (var id in new[] {"mouse","view","both","unsure"})
        {
            var test=new Scenario();
            test.Pass();
            test.Pass();
            test.Ui.Click(id);
            Require(test.Study.Result.Advice==(id=="unsure" ? Advice.NeedFeel : Advice.ControlFirst),
                "Feel priority");
            if (id=="view") test.Snap("12-control");
        }

        var incomplete=new Scenario();
        incomplete.Pass();
        incomplete.Pass(missingWork:true);
        incomplete.Ui.Click("same");
        Require(incomplete.Study.Result.Advice==Advice.Incomplete && incomplete.Study.Result.FpsPct==null,
            "No valid decisions");
        incomplete.Snap("13-insufficient");

        var failed=new Scenario(true);
        failed.Pass();
        failed.Pass();
        failed.Ui.Click("same");
        failed.Ui.Click("share");
        failed.Snap("14-return");
        failed.Study.Close(true);
        Require(failed.Calls==1 && failed.Study.DeliveryFailed,"No hidden retry");
        failed.Ui.Click("exit");

        foreach (var style in new[] { "click","hidden","connection","focus","fault","close" })
        {
            var interrupted=new Scenario();
            interrupted.Begin();
            interrupted.Snap();
            var study=interrupted.Study;
            switch (style)
            {
                case "click": interrupted.Ui.Click("stop"); break;
                case "hidden": study.Pulse(Fixtures.Active with { Reachable=false }); break;
                case "connection": study.Pulse(Fixtures.Active with { Connected=false }); break;
                case "focus": study.Pulse(new Safety(null)); break;
                case "fault": study.Current!.Fault(); break;
                default: study.Close(false); break;
            }
            study.Released(true);
            Require(study.Page==Page.Stopped && !study.Current!.Usable,"Interrupted result");
            interrupted.Snap(style=="focus" ? "15-stopped" : null);
            interrupted.Ui.Click("exit");
            Require(interrupted.Calls==0,"Abort shared");
        }
        var lost=new Scenario();
        lost.Pass(drop:true);
        Require(lost.Study.Page==Page.Stopped,"Lost events");
        EntryChecks();
        AutomaticChecks();
        Console.WriteLine("PASS paired workflow, 18 detached panels, interruption, feel priority, opt-in and close");
    }

    private static void EntryChecks()
    {
        var menu=Fixtures.Active with { View=GameView.Menu };
        foreach (string kind in new[]{"timeout","cancel","focus","disconnect","heartbeat"})
        {
            var s=new Scenario();
            var study=s.Study;
            s.Ui.Click("select");
            s.Ui.Click("confirm");
            for(int i=1;i<=1500;i++)
            {
                s.Delay(100_000);
                study.Pulse(i<=900 ? new Safety(null) : menu);
            }
            var round=study.Current!;
            Require(study.Page==Page.Switch && round.EntrySecondsLeft==30 &&
                round.Window==null && study.Before==null,"Waiting started a measurement or reset the deadline");
            if(kind=="timeout") s.Snap("17-entry-menu");
            switch(kind)
            {
                case "timeout":
                    for(int i=0;i<299;i++) { s.Delay(100_000); study.Pulse(menu); }
                    Require(round.EntrySecondsLeft==1,"Last second");
                    s.Delay(100_000);
                    study.Pulse(Fixtures.Active);
                    break;
                case "cancel": s.Ui.Click("stop"); break;
                case "focus": study.Pulse(new Safety(null)); break;
                case "disconnect": study.Pulse(menu with { Connected=false }); break;
                case "heartbeat": s.Delay(Round.Heartbeat); study.Pulse(menu); break;
            }
            study.Released(true);
            study.Pulse(Fixtures.Active);
            study.Confirm();
            End expected=kind switch {
                "timeout"=>End.EntryTimeout, "cancel"=>End.User, "focus"=>End.Target,
                "disconnect"=>End.Control, _=>End.Heartbeat
            };
            Require(study.Page==Page.Stopped && study.Failure==expected && !study.Second &&
                round.EntrySecondsLeft==0 && round.Window==null && s.Calls==0,"Entry guard "+kind);
            if(kind=="timeout") s.Snap("18-entry-end");
        }
        Console.WriteLine("PASS 180s shared entry wait, controller to menu, exact deadline, no restart, cancel, focus, connection and heartbeat");
    }

    private static void AutomaticChecks()
    {
        var play=Fixtures.Active;
        var deadline=new Scenario();
        deadline.Pass(lostAtDeadline:true);
        deadline.Study.Pulse(play);
        Require(deadline.Study.Failure==End.Target && !deadline.Study.Second,"Focus lost at deadline");
        var unknown=new Scenario();
        unknown.Begin();
        unknown.Study.Pulse(new Safety(Fixtures.Target));
        unknown.Study.Released(true);
        Require(unknown.Study.Failure==End.Unknown,"Unknown play state accepted");
        foreach (var unsafeState in new[] { new Safety(null),play with { Foreground=Fixtures.Target with { Created=999 } },
            play with { View=GameView.Menu },play with { View=GameView.Unknown },play with { Connected=false },
            play with { Healthy=false },play with { Minimized=true },play with { Reachable=false },
            play with { Responsive=false } })
        {
            var transition=new Scenario();
            transition.Pass();
            transition.Study.Pulse(unsafeState);
            transition.Study.Pulse(play);
            Require(transition.Study.Page==Page.Stopped && !transition.Study.Second,"Unsafe advance");

            var live=new Scenario();
            live.Pass();
            live.Begin();
            live.Study.Pulse(unsafeState);
            live.Study.Released(true);
            live.Study.Pulse(play);
            Require(live.Study.Page==Page.Stopped && live.Study.After==null,"Unsafe second round");
        }
        foreach (string test in new[]{"stop","close","timeout","release","cancel"})
        {
            var s=new Scenario();
            s.Pass(clean:test!="release",cancelRelease:test=="cancel");
            if (test=="stop") s.Ui.Click("stop");
            if (test=="close") s.Study.Close(false);
            if (test=="timeout") s.Delay(Round.Heartbeat);
            s.Study.Pulse(play);
            Require(s.Study.Page==Page.Stopped && !s.Study.Second && s.Calls==0,"Restart after "+test);
        }
        var menu=new Scenario();
        menu.Begin();
        menu.Study.Pulse(play with { View=GameView.Menu });
        menu.Study.Released(true);
        Require(menu.Study.Failure==End.Menu,"Menu during play");
        menu.Snap("16-menu-stop");
        var completed=new Scenario();
        completed.Pass();
        completed.Pass();
        completed.Delay(600_000_000);
        completed.Study.Pulse(play);
        completed.Study.Confirm();
        Require(completed.Study.Page==Page.Feedback && completed.Calls==0 &&
            completed.Study.Current!.Usable,"Delayed feedback must not restart");
        Console.WriteLine("PASS single confirmation, guarded auto-transition, menu, stop during release, delayed review");
    }

    private static void GameChecks()
    {
        long now=1;
        var round=new Round(Fixtures.Target,1,Mode.Off,0,10_000_000,()=>now);
        round.Observe(Fixtures.Active);
        round.Ready();
        for(int j=0;j<100;j++) { now+=100_000; round.Observe(Fixtures.Active); }
        round.Released(true);
        var slice=round.Window!.Value;
        Pacing? Replay(string fault)
        {
            var samples=new GameFrames(slice,3);
            for(int j=0;j<=1000;j++)
            {
                var frame=new Present(Fixtures.Target,3,j+1,1+j*10_000);
                if (j==500) frame=fault switch
                {
                    "clock"=>frame with { Us=frame.Us-11_000 },
                    "repeat"=>frame with { Us=frame.Us-10_000 },
                    "sequence"=>frame with { Sequence=5011 },
                    "owner"=>frame with { Owner=Fixtures.Target with { Window=10 } },
                    "basis"=>frame with { Basis=Timeline.Displayed },
                    "generated"=>frame with { Generated=true },
                    "unknown"=>frame with { Basis=Timeline.Unknown },
                    "conditions"=>frame with { Conditions=9 },
                    "stream"=>frame with { Stream=4 }, _=>frame
                };
                if (fault=="start" && j<20 || fault=="tail" && j>980) continue;
                if (fault=="outside" && j==1000) frame=frame with { Us=frame.Us+1 };
                samples.Add(frame);
            }
            return samples.Seal(round,fault=="dropped");
        }
        foreach (var fault in new[]{"clock","repeat","owner","stream","sequence","start","tail","outside","dropped",
            "basis","generated","unknown","conditions"})
            Require(Replay(fault)==null,"Accepted "+fault);
        var a=Replay("")!;
        Require(a.Intervals==1000 && a.Fps==100 && a.P99Ms==10 && a.Coverage==1,"Known sequence");
        var b=a with { Slice=slice with { Mode=Mode.On,From=slice.Until,Until=slice.Until+slice.Duration } };
        foreach (var bad in new[] { a,b with { Stream=2 },b with { Slice=b.Slice with { Scene=2 }},
            b with { Basis=Timeline.Displayed },b with { Conditions=2 },
            b with { Slice=b.Slice with { Target=Fixtures.Target with { Created=2 }}},
            b with { Slice=b.Slice with { Until=b.Slice.Until+1 }},
            b with { Slice=slice with { Mode=Mode.On } } })
            Require(Difference.Compare(a,bad,Feel.Same,Feel.Same,true).Advice==Advice.Incomplete,"False pair");
        Require(Difference.Compare(a,b with { P99Ms=15 },Feel.Same,Feel.Same,true).Advice==Advice.CheckLoad,
            "Slow tail");
        Require(Difference.Compare(a,b with { Fps=150 },Feel.Same,Feel.Same,true).Advice==Advice.Variation,
            "Large improvement is not equality");
        var screen=new GameFrames(slice,3);
        for (int j=0;j<=2000;j++)
            Require(screen.Add(new(Fixtures.Target,3,j+1,1+j*5000,Timeline.Displayed,j%2==1)),"Display data");
        Require(screen.Seal(round) is { Fps:200, GeneratedFrames:1000, Basis:Timeline.Displayed } &&
            a is { Fps:100, GeneratedFrames:0, Basis:Timeline.Submitted },"Do not combine timelines");
        Console.WriteLine("PASS timing, coverage, stream continuity, matching target, scene, duration and order");
    }
}
