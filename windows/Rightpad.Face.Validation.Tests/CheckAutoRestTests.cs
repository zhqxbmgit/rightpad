using Rightpad.Face.Core;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void CheckAutoRest(string evidence)
    {
        foreach (bool cancel in new[] {false,true})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { RightEye=Rule("B",Toggle) });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.RightEye.Choose);
                Press(w.Once);
                var previous = FinishDemo(w,c);
                var locked = sim.Snapshot.Facts.RightEye;
                Press(w.LeftEye.Choose);
                var request = CheckStart(w);
                c.Advance(1); Press(w.Simulate);
                c.Tick(w,50); c.Tick(w,50);
                Check(sim.Snapshot.LeftEye.Contributing && sim.Snapshot.RightEye.Contributing,"need both keys");
                foreach (var width in new[] {800,1480})
                {
                    UseDisplay(w,width,width==800 ? 530 : 870);
                    VerifyLayout(w);
                    CheckHit(w,w.EndCheck,w.CancelCheck,w.Relax);
                    if (!cancel) Render(w,evidence,"rest-hold-"+width);
                }
                c.Advance(1); Press(cancel ? w.CancelCheck : w.EndCheck);
                var state = sim.Snapshot;
                VerifyLayout(w);
                Check(state.Observation?.Signals==Neutral && state.Facts.LeftEye is
                    { Active:false,RemovedBy:StopReason.None } && state.Facts.RightEye==locked &&
                    state.RightEye.Contributing && !state.LeftEye.Contributing &&
                    state.Practice is { Check:null,Playing:null } && w.Simulate.IsVisible && !w.Relax.IsVisible &&
                    w.Once.IsEnabled && !sim.EndCheck(request,!cancel),"rest disturbed lock or left an active gesture");
                if (cancel)
                    Check(state.Practice.Last==previous.Last && state.Practice.Left==previous.Left &&
                        w.PracticeHelp.Text.Contains("取消"),"cancel published a result");
                else
                    Check(state.Practice.Last is { Check.Number:1,Round.Result:RoundResult.Completed,
                        Round.Contribution.Active:false,Round.Contribution.RemovedBy:StopReason.None } done &&
                        done.Round.RelaxedAt==state.Observation?.Frame.CapturedAt &&
                        w.OutcomeDetail.Text.Contains("Xbox A 已释放"),"incorrect normal release");
                Render(w,evidence,cancel ? "rest-cancel" : "rest-finish");
                c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==state.Practice.Last && sim.Snapshot.Facts.RightEye==locked,
                    "later frame replaced result");
                Press(w.Release);
                Check(!sim.Snapshot.Held,"explicit release no longer clears lock");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckAutoRestTaps()
    {
        foreach (bool cancel in new[] {false,true})
        foreach (int elapsed in new[] {1,25,40})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Tap) });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Brows.Choose);
                var ticket = CheckStart(w);
                c.Advance(1); Press(w.Simulate);
                var pulse = sim.Snapshot.Facts.Brows!;
                c.Advance(elapsed); Press(cancel ? w.CancelCheck : w.EndCheck);
                Check(sim.Snapshot.Observation?.Signals==Neutral && !sim.EndCheck(ticket,!cancel),"stale termination");
                if (elapsed<25)
                {
                    Check(sim.Snapshot.Held && sim.Snapshot.Facts.Brows==pulse && sim.Snapshot.Practice.Last==null &&
                        (cancel ? sim.Snapshot.Practice.Check==null : !w.EndCheck.IsEnabled && !w.CancelCheck.IsEnabled),
                        "tap shortened or early result");
                    c.Advance(24-elapsed);
                    sim.Heartbeat(sim.Snapshot.Version,sim.Elapsed);
                    Check(sim.Snapshot.Held,"early expiry");
                    c.Advance(1);
                    sim.Heartbeat(sim.Snapshot.Version,sim.Elapsed);
                }
                Check(!sim.Snapshot.Held && sim.Snapshot.Facts.Brows is { Expired:true } finished &&
                    finished.RemovedAt==pulse.Deadline && finished.Frame==pulse.Frame &&
                    (cancel ? sim.Snapshot.Practice.Last==null :
                        sim.Snapshot.Practice.Last is { Round.Result:RoundResult.Completed,Round.Contribution.Expired:true }),
                    "pulse changed on manual end");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckAutoRestBoundaries()
    {
        foreach (string step in new[] {"new frame","release","pause","gap","delay","weak"})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with
            {
                Brows=Rule("Y",Hold,step=="delay" ? 200 : 0) with { Trigger=step=="weak" ? 95 : 70 }
            });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Brows.Choose);
                var ticket = CheckStart(w);
                c.Advance(1); Press(w.Simulate);
                var prior = sim.Snapshot.Observation;
                // No time has elapsed. The duplicate timestamp cannot establish relaxation.
                Press(w.EndCheck);
                Check(sim.Snapshot.Observation==prior && sim.Snapshot.Practice.Check?.Finishing==true &&
                    sim.Snapshot.Practice.Last==null && !sim.EndCheck(ticket,true),"invented natural frame");
                if (step=="release") Press(w.Release);
                if (step=="pause") Press(w.Pause);
                c.Tick(w,step=="gap" ? 101 : 50);
                var state = sim.Snapshot;
                Check(!state.Held && state.Practice.Check==null && state.Practice.Playing==null,"pending finish stuck");
                if (step=="new frame")
                    Check(state.Practice.Last?.Round.Result==RoundResult.Completed,"missing normal release");
                else if (step is "delay" or "weak")
                    Check(state.Practice.Last is { Peak:92,Round.Result:RoundResult.NotTriggered } &&
                        state.Facts.Brows==null,"manufactured trigger");
                else Check(state.Practice.Last==null,"interruption counted as success");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void CheckStopSource()
    {
        foreach (bool cancel in new[] {false,true})
        foreach (string kind in new[] {"old","before first frame","pair","toggle"})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y",kind=="toggle" ? Toggle : Hold) });
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                Press(w.Brows.Choose);
                if (kind=="old") { c.Advance(1); Press(w.Simulate); }
                CheckStart(w);
                if (kind=="before first frame") Press(w.Once);
                if (kind=="pair") { Demo(w,DemoKind.Twice); c.Tick(w,50); }
                if (kind=="toggle") { c.Advance(1); Press(w.Simulate); }
                c.Advance(1); Press(cancel ? w.CancelCheck : w.EndCheck);
                var result = sim.Snapshot.Practice.Last;
                Check(sim.Snapshot.Observation?.Signals==Neutral && sim.Snapshot.Practice.Playing==null &&
                    sim.Snapshot.Held==(kind=="toggle") && (cancel || kind is "old" or "before first frame"
                    ? result==null : result?.Round.Result==RoundResult.Completed),"wrong stop "+kind);
                for(int i=0;i<32;i++) c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==result && sim.Snapshot.Held==(kind=="toggle"),"late replay "+kind);
            }
            finally { CloseTrial(w); }
        }
    }
}
