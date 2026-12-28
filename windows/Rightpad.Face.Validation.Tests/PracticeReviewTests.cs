using System.Windows.Automation;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void UndoWithoutSpan(string evidence)
    {
        var c = new ManualClock();
        var settings = PracticeDefaults with { Brows = Rule("Y", Hold, 200) };
        var w = c.Open(settings);
        try
        {
            TrialSource(w,c,92,DemoKind.Short);
            Check(ApplyAndFinish(w,c).Round.Contribution != null && w.Trial.Brows.DelayMs == 190,"delay setup");
            Click(w,"Back");
            Demo(w,DemoKind.Light);
            var weak = FinishDemo(w,c).Last!;
            Check(weak is { Peak:66, Round.SpanAtLine:null } && CurrentUndo(w).Replay,"fresh weak example");
            Press(w.Why);
            var result = ApplyAndFinish(w,c,"UndoAdvice");
            Check(result is { Comparison.Undo:true, Comparison.Span:null, Peak:66, Round.Contribution:null } &&
                w.Trial == settings && !w.Workspace.Dirty && w.Workspace.LatestStep == null &&
                HasText(w.DetailArea,"未达触发线") && HasText(w.DetailArea,"差 4 个百分点") &&
                !HasText(w.DetailArea,"原达线"),"invalid time comparison");
            VerifyLayout(w);
            CheckHit(w,w.Release,w.Pause,w.ExitButton,Find(w,"Back"));
            Render(w,evidence,"review-delay");
            UseDisplay(w,800,530);
            VerifyLayout(w);
        }
        finally { CloseTrial(w); }
    }

    private static void ManualRearm(string evidence)
    {
        foreach (var mode in new[] { Toggle, Hold, Tap })
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows = Rule("Y",mode) });
            try
            {
                PracticeReady(w,c);
                Press(w.Brows.Choose);
                CheckStart(w);
                var sim = w.Session!;
                c.Advance(1); Press(w.Simulate);
                Press(w.StrengthTab);
                void Change(string name) { c.Advance(1); Click(w,name); }
                c.Tick(w,50);
                for (int i=0;i<3;i++) Change("LessLarge");
                Check(sim.Snapshot.Practice.Last == null,"62% ended the first attempt");
                Change("LessLarge");
                var first = sim.Snapshot.Practice.Last!;
                Check(first is { Check.Number:1, Peak:92 } && sim.Snapshot.Held == (mode == Toggle),"first release");
                c.Tick(w,50);
                Change("MoreLarge"); Change("MoreLarge");
                c.Tick(w,50);
                Click(w,"Back"); c.Advance(1); Press(w.Relax);
                var last = sim.Snapshot.Practice.Last!;
                Check(!sim.Snapshot.Held && last is { Check:null, Peak:72, Round.Result:RoundResult.Completed } &&
                    last.Round.Id.Number == first.Round.Id.Number + 1 && sim.Snapshot.Practice.CheckNumber == 1 &&
                    (mode != Toggle || last.Round.Contribution?.Change == Activation.Unlock && w.Outcome.Text.Contains("已解锁")),
                    $"missing independent {mode} result, held={sim.Snapshot.Held}, peak={last.Peak}, {w.Outcome.Text}");
                if (mode == Toggle)
                {
                    VerifyLayout(w);
                    CheckHit(w,w.Why,w.Once,w.Release,w.ExitButton);
                    Render(w,evidence,"review-unlock");
                }
            }
            finally { CloseTrial(w); }
        }
    }

    private static void PracticeCrowd(bool strength, string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { RightEye = Rule("B",Toggle) });
        try
        {
            PracticeReady(w,c);
            Press(w.RightEye.Choose); Press(w.Once);
            var prior = FinishDemo(w,c).Last;
            Press(w.Brows.Choose);
            var sim = w.Session!;
            void ChangeCrowd()
            {
                Press(w.CameraTab); Press(w.Scenarios); c.Advance(1); Click(w,"Bystander");
                c.Tick(w,50); Press(w.ActionsTab);
            }
            ChangeCrowd();
            Check(sim.Snapshot is { Confirmed:true, Observation.WholeCount:2, RightEye.Contributing:true },"lost original");
            if (strength)
            {
                Press(w.StrengthTab);
                Check(!Find(w,"LessLarge").IsEnabled && !Find(w,"DefaultStrength").IsEnabled &&
                    HasText(w.DetailArea,"多人"), "blocked strength controls");
                Click(w,"Back");
                c.Tick(w,50);
                Check(!sim.Snapshot.Brows.Contributing && !w.Relax.IsVisible && sim.Snapshot.Observation?.Signals == Neutral,
                    "rejected practice emitted a manual signal");
            }
            else
            {
                Check(!w.CheckOnce.IsEnabled && w.PracticeHelp.Text.Contains("多人") &&
                    AutomationProperties.GetHelpText(w.CheckOnce).Contains("多人"),"missing bystander feedback");
                VerifyLayout(w);
                Render(w,evidence,"review-crowd");
                UseDisplay(w,800,530); VerifyLayout(w);
                UseDisplay(w,1480,870); VerifyLayout(w);
            }
            ChangeCrowd();
            Check(sim.Snapshot.RightEye.Contributing && sim.Snapshot.Practice.Last == prior && w.Once.IsEnabled,
                "bystander changed history or lock");
            CheckStart(w);
            Press(w.Once);
            Check(FinishDemo(w,c).Last is { Round.Action:Brows, Check.Number:1 } && sim.Snapshot.RightEye.Contributing,
                "no recovery");
        }
        finally { CloseTrial(w); }
    }

    private static void StaleStrengthClick()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            Press(w.Brows.Choose); Press(w.StrengthTab);
            var sim = w.Session!;
            var state = sim.Snapshot;
            var button = Find(w,"LessLarge");
            c.Advance(1);
            var frame = new ExampleFrame(state.Version,state.Observation!.Value.Frame.Number+1,sim.Elapsed);
            sim.Observe(new(frame,sim.Elapsed,2,2,1,true,Neutral));
            // An old, still enabled button must recheck admission on click.
            c.Advance(1); Press(button);
            c.Tick(w,50); c.Tick(w,50);
            Check(sim.Snapshot is { Confirmed:true, Held:false, Practice.Playing:null, Practice.Last:null } &&
                sim.Snapshot.Observation?.Signals == Neutral && !w.Relax.IsVisible,"stale strength click leaked");
        }
        finally { CloseTrial(w); }
    }

    private static void FreeClassification(string evidence)
    {
        var c = new ManualClock();
        var basis = new CalibrationBasis(1,1,new());
        var calibration = new CalibrationSet(new(RightEye:new(basis,8)),RightEye:new(basis,81));
        var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults, Calibration=calibration }),clock:c);
        try
        {
            PracticeReady(w,c);
            Press(w.Once);
            var prior = FinishDemo(w,c).Last;
            Demo(w,DemoKind.LeftWithRight);
            FinishDemo(w,c);
            for (int i=0;i<10;i++) c.Tick(w,50);
            Check(w.Session!.Snapshot is { Held:false, Facts.LastStop:StopReason.Classification } &&
                w.Session.Snapshot.Practice.Last == prior && !w.Workspace.Dirty,"classification produced a verdict");
            Check(w.OutcomeDetail.Text.Contains("双眼") && !w.Why.IsEnabled,"no explanation: "+w.OutcomeDetail.Text);
            VerifyLayout(w);
            Render(w,evidence,"review-classification");
            UseDisplay(w,800,530); VerifyLayout(w);
            Press(w.Once);
            Check(FinishDemo(w,c).Last != prior && !w.OutcomeDetail.Text.Contains("双眼"),"stale explanation");
        }
        finally { CloseTrial(w); }
    }

    private static void LivePrecision(string evidence)
    {
        var rule = PracticeDefaults.Brows;
        Check(Advice.LiveLevel(70,rule) == "70%" && Advice.LiveLevel(55,rule) == "55%" &&
            Advice.LiveLevel(55.01,rule) == ">55%" && Advice.LiveLevel(null,rule) == "—" &&
            Advice.LiveLevel(69.5,rule) == "<70%", "threshold boundary text");
        var c = new ManualClock();
        var basis = new CalibrationBasis(1,1,new());
        var calibration = new CalibrationSet(new(Brows:new(basis,7)));
        var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults, Calibration=calibration }),clock:c);
        try
        {
            PracticeReady(w,c); Press(w.Brows.Choose);
            Press(w.StrengthTab);
            c.Advance(1); Click(w,"LessLarge");
            c.Advance(1); Click(w,"LessLarge");
            Click(w,"Back"); c.Advance(1); Press(w.Relax);
            c.Advance(1); Press(w.Simulate);
            var sim = w.Session!;
            Check(!sim.Snapshot.Held && sim.Snapshot.Observation?.Signals.Brows is > 69.89 and < 70 &&
                w.Brows.Strength.Text == "<70%" && AutomationProperties.GetHelpText(w.Brows.Choose).Contains("<70%"),
                "false equality: "+w.Brows.Strength.Text);
            VerifyLayout(w);
            Render(w,evidence,"review-precision");
            Press(w.CameraTab);
            Check(w.CompactBrows.Text.Contains("<70%"),"camera rounded up");
            Press(w.ActionsTab); c.Advance(1); Press(w.Relax);
            Check(w.Brows.Peak.Text == "<70%" && w.Brows.Strength.Text == "0%","peak lost");
        }
        finally { CloseTrial(w); }
    }
}
