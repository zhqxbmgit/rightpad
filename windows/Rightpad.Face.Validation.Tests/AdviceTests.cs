using System;
using System.Linq;
using System.Windows.Automation;
using Rightpad.Face.Core;
using static Rightpad.Face.Core.FaceAction;
using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static PracticeResult TrialSource(ValidationWindow w, ManualClock c, int strength,
        DemoKind kind = DemoKind.Normal, int step = 50)
    {
        PracticeReady(w,c);
        Press(w.Brows.Choose);
        CheckStart(w);
        var sim = w.Session!;
        var s = sim.Snapshot;
        Check(sim.StartPractice(s.Version,s.TargetRevision,Brows,kind,strength),"source blocked");
        var prior = FinishDemo(w,c,step).Last!;
        Check(prior is { CompleteExample:true } && prior.Round.Action==Brows && prior.Comparison==null,
            "source not reproducible");
        Press(w.Why);
        return prior;
    }

    private static void TrialPairs(string evidence)
    {
        foreach (int strength in new[] {66,74,75,85,62,70})
        {
            var c = new ManualClock();
            var settings = PracticeDefaults with { Brows=Rule("Y",strength==66 ? Tap : Hold) };
            var w = c.Open(settings);
            try
            {
                var prior = TrialSource(w,c,strength);
                var sim = w.Session!;
                var original = sim.Snapshot;
                bool fired = strength>=70;
                var next = settings.Brows.AdjustSensitivity(!fired);
                bool now = strength>=next.Trigger;
                foreach (var width in new[] {1600,1120,800})
                {
                    UseDisplay(w,width,width==800 ? 530 : width==1120 ? 680 : 900);
                    VerifyLayout(w);
                    var button = Find(w,"ApplyAdvice");
                    CheckHit(w,button,w.Once,w.Release);
                    Check(AutomationProperties.GetName(button).Contains("双眉抬起") &&
                        HasText(w.DetailArea, next.Trigger+"%") && HasText(w.DetailArea,next.Release+"%") &&
                        HasText(w.DetailArea,fired ? strength>=75 ? "仍可能触发" : "达不到" :
                            $"差 {70-strength} 个百分点") && w.Trial==settings &&
                        sim.Snapshot==original,"preview changed settings or incorrect strength "+strength);
                    if (width!=1120 && strength is 66 or 74) Render(w,evidence,$"advice-{strength}-{width}");
                }
                Click(w,"ApplyAdvice");
                VerifyLayout(w);
                Check(w.CheckHeading.Text.Contains("正在复测") && !w.EndCheck.IsVisible &&
                    w.Brows.Verdict.Text=="原参数" && w.OutcomeDetail.Text.Contains("原参数") &&
                    w.Workspace.Dirty && w.Workspace.Saved==settings && w.Trial==settings.WithRule(Brows,next) &&
                    sim.Snapshot.Confirmed && sim.Snapshot.Observation==null &&
                    !w.Workspace.ApplyAdvice(prior),"bad publication");
                CheckHit(w,w.CancelCheck,w.Release,w.Pause);
                if (strength==66) Render(w,evidence,"retesting");
                c.Tick(w,50);
                Check(sim.Snapshot.Observation?.Signals==Neutral && sim.Snapshot.Practice.Playing!=null,
                    "did not wait for rest");
                var done = FinishDemo(w,c).Last!;
                string arrow = (fired ? "已触发" : "未触发")+" → "+(now ? "已触发" : "未触发");
                Check(done.Comparison?.Before==settings.Brows && done.Round.Id.Number==prior.Round.Id.Number+1 &&
                    done.Round.Id.TargetRevision==prior.Round.Id.TargetRevision &&
                    done.Round.Id.Version.Decision==prior.Round.Id.Version.Decision+1 &&
                    done.Source.AfterFrame>original.Observation!.Value.Frame.Number && done.Peak==prior.Peak &&
                    (done.Round.Contribution!=null)==now && !sim.Snapshot.Held &&
                    w.OutcomeDetail.Text.Contains(arrow) && w.OutcomeTitle.Text.Contains("复测完成") &&
                    w.OutcomeTitle.Foreground == w.FindResource("CheckBlue") &&
                    w.Outcome.Foreground == w.FindResource(now ? "Mint" : "Miss") &&
                    !w.Workspace.ApplyAdvice(prior),"incorrect comparison "+strength);
                if (!now) Check(HasText(w.DetailArea,$"差 {next.Trigger-strength} 个百分点"),"remaining gap");
                if (strength==66) Check(done.Round.Contribution!.Expired,"missing pulse expiration");
                VerifyLayout(w);
                if (strength is 66 or 74) Render(w,evidence,$"comparison-{strength}-800");
                var baseline = sim.Snapshot;
                Check(!Buttons(w.DetailArea).Any(b=>b.Name=="ResultData") &&
                    HasText(w.DetailArea,"参数变化") && HasText(w.DetailArea,"实际结果") &&
                    HasText(w.DetailArea,"70%") && HasText(w.DetailArea,next.Trigger+"%"),"missing table");
                UseDisplay(w,1600,900); VerifyLayout(w);
                if (strength is 66 or 74 or 85 or 62) Render(w,evidence,$"comparison-{strength}-1600");
                Check(sim.Snapshot==baseline,"view mutated state");
                Click(w,"Back");
                for (int i=0;i<15;i++) c.Tick(w,50);
                Check(sim.Snapshot.Practice.Last==done && sim.Snapshot.Practice.Playing==null &&
                    w.Trial==settings.WithRule(Brows,next),"automatic loop");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TrialTime(string evidence)
    {
        var c = new ManualClock();
        var settings = PracticeDefaults with { Brows=Rule("Y",Tap,200) };
        var w = c.Open(settings);
        try
        {
            UseDisplay(w,800,530); w.UpdateLayout();
            var prior = TrialSource(w,c,92,DemoKind.Short);
            VerifyLayout(w);
            Check(prior.Round.SpanAtLine==Ms(195) && prior.Round.Contribution==null &&
                HasText(w.DetailArea,"195 毫秒") && HasText(w.DetailArea,"差 5 毫秒") &&
                HasText(w.DetailArea,"190 毫秒"),"delay preview");
            var ruleText=w.DetailArea.Children.OfType<System.Windows.Controls.TextBlock>()
                .Single(t=>t.Text.Contains("单击 25 毫秒"));
            Check(ruleText.Text.Contains("触发 70%") && ruleText.ActualHeight>=2*ruleText.FontSize,
                "delay details clipped");
            Render(w,evidence,"delay-800");
            Click(w,"ApplyAdvice");
            c.Tick(w,50);
            var done=FinishDemo(w,c).Last!;
            Check(done.Comparison?.Span==Ms(195) && done.Round.SpanAtLine==Ms(195) &&
                done.Round.Contribution?.Expired==true &&
                w.Trial==settings.WithRule(Brows,settings.Brows with { DelayMs=190 }),"wrong timing");
            VerifyLayout(w);
            UseDisplay(w,1600,900); VerifyLayout(w);
            Render(w,evidence,"delay-1600");
        }
        finally { CloseTrial(w); }
    }

    private static void TrialBoundaries()
    {
        foreach (string op in new[] {"pause","release","gap","lost","cancel","early","expiry","edit","saved","prior","rate"})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults);
            try
            {
                var prior = TrialSource(w,c,66);
                var sim = w.Session!;
                if (op is "expiry" or "edit" or "saved" or "prior" or "rate")
                {
                    if (op=="expiry") c.Advance(2000);
                    if (op=="edit") w.Workspace.Edit(w.Trial with { Brows=Rule("Y",Toggle) });
                    if (op=="rate")
                    {
                        w.Workspace.Edit(w.Trial with { RecognitionLimit=15 });
                        w.Workspace.Edit(PracticeDefaults);
                    }
                    if (op=="saved")
                    {
                        w.Workspace.Edit(w.Trial with { Preview=false });
                        w.Workspace.Save();
                        w.Workspace.Complete(w.Workspace.Pending!);
                    }
                    if (op=="prior") Press(w.Release);
                    var before = w.Trial;
                    Check(!w.Workspace.ApplyAdvice(prior) && w.Trial==before && w.Workspace.LatestStep==null,
                        "stale draft "+op);
                    continue;
                }
                Click(w,"ApplyAdvice");
                var request = sim.Snapshot.Practice.Check!.Request;
                if (op!="early")
                {
                    c.Tick(w,50); c.Tick(w,50);
                    Check(sim.Snapshot.Held,"need press");
                }
                switch(op)
                {
                    case "cancel": case "early": c.Advance(1); Press(w.CancelCheck); break;
                    case "gap": c.Tick(w,101); break;
                    case "pause": Press(w.Pause); break;
                    case "release": Press(w.Release); break;
                    case "lost": c.Advance(1); Press(w.FaultTab); Click(w,"Lost"); break;
                }
                for (int i=0;i<14;i++) c.Tick(w,50);
                Check(sim.Snapshot.Practice is { Check:null,Playing:null } &&
                    sim.Snapshot.Practice.Last==prior && !sim.Snapshot.Held && w.Trial.Brows.Trigger==65 &&
                    !sim.EndCheck(request,true) && !w.Workspace.ApplyAdvice(prior) &&
                    !w.OutcomeTitle.Text.Contains("复测完成"),"false completion "+op);
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TrialManual()
    {
        foreach (var kind in new[] { DemoKind.Hold,DemoKind.Twice })
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults);
            try
            {
                PracticeReady(w,c);
                Press(w.Brows.Choose);
                CheckStart(w);
                c.Advance(1); Demo(w,kind);
                if (kind==DemoKind.Hold) { c.Advance(10); Press(w.EndCheck); }
                else FinishDemo(w,c);
                Press(w.Why);
                Check(Find(w,"ApplyAdvice").Content.ToString()!.Contains("重新检查"),"manual replay");
                Click(w,"ApplyAdvice"); c.Tick(w,50);
                for (int i=0;i<20;i++) c.Tick(w,50);
                Check(w.Session!.Snapshot.Practice is { Playing:null,Check.WaitingForRest:false } &&
                    !w.Session.Snapshot.Held && w.Trial.Brows.Trigger==75,"not waiting");
                Press(w.Once);
                Check(FinishDemo(w,c).Last is { Check:not null, Comparison:null } &&
                    w.OutcomeTitle.Text.Contains("检查完成"),"manual marked as replay");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TrialEvidence()
    {
        foreach (var (trigger,release,easier,t,r) in new[] {
            (78,51,true,73,46),(78,51,false,83,56),(98,71,false,100,73),(22,2,true,20,0),
            (100,80,false,100,80),(21,0,true,21,0) })
        {
            var rule = Rule("A") with { Trigger=trigger,Release=release };
            Check(rule.AdjustSensitivity(easier)==(rule with { Trigger=t,Release=r }),"personal gap");
        }
        foreach (var ms in new[] {0,5,1000})
            Check(Rule("Y",Hold,ms).Adjust(RuleParameter.DelayMs,false,true).DelayMs==Math.Max(0,ms-10),"delay step");
        Check(Advice.Level(69.8,70)=="69.8%" && Advice.Level(69.9999,70)=="<70%" &&
            Advice.Amount(0.0001).Contains("不足") && Advice.Duration(199.999,200)=="<200","false equality");
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults);
        try
        {
            PracticeReady(w,c);
            CheckStart(w);
            c.Advance(1); Press(w.Simulate);
            c.Advance(15); Press(w.EndCheck);
            Press(w.Why);
            var early = w.Session!.Snapshot.Practice.Last!;
            Check(early.Round.Reason==DecisionReason.ObservingEyes &&
                HasText(w.DetailArea,"双眼观察时间不足") && !Buttons(w.DetailArea).Any(b=>b.Name=="ApplyAdvice"),
                "observation misreported as delay");
            foreach (var reason in new[] {DecisionReason.FinalCheck,DecisionReason.BothEyes,DecisionReason.Ambiguous,
                DecisionReason.Suppressed,DecisionReason.Unavailable})
                Check(Advice.For(early with { Round=early.Round with { Reason=reason }}).Next==null,"false advice "+reason);
            var low = early with { Peak=69.8, Round=early.Round with { Reason=DecisionReason.BelowTrigger } };
            Check(Advice.For(low).Reason.Contains("差 0.2 个百分点") && Advice.For(low).Next?.Trigger==65,"precision");
            var plan = low.Round.Plan with { LeftEye=Rule("A") with { Release=0 }};
            Check(Advice.For(low with { Round=low.Round with { Plan=plan } }).Next==null,"empty trial");
        }
        finally { CloseTrial(w); }
    }

    private static void TrialCalibrated(string evidence)
    {
        var c = new ManualClock();
        var basis = new CalibrationBasis(1,1,new());
        var calibration = new CalibrationSet(new(LeftEye:new(basis,6)),LeftEye:new(basis,92));
        var settings = PracticeDefaults with { RecognitionLimit=15,
            LeftEye=new(true,new(BindingKind.Keyboard,"Print Screen")) };
        var w = OpenReviewWindow(new(Initial with { Settings=settings,Calibration=calibration }),clock:c);
        try
        {
            UseDisplay(w,800,530); w.UpdateLayout();
            PracticeReady(w,c);
            Press(w.Brows.Choose); Press(w.Once); FinishDemo(w,c,67);
            Press(w.LeftEye.Choose); CheckStart(w);
            Demo(w,DemoKind.Light);
            var prior = FinishDemo(w,c,67).Last!;
            Press(w.Why); VerifyLayout(w);
            Check(HasText(w.DetailArea,"69.77%") && HasText(w.DetailArea,"差 0.23"),"bad calibration");
            Click(w,"ApplyAdvice");
            Check(w.Brows.Verdict.Text=="已触发" && w.LeftEye.Verdict.Text=="原参数","unrelated row lost");
            c.Tick(w,67);
            var next = FinishDemo(w,c,67).Last!;
            VerifyLayout(w);
            Check(next.Comparison!=null && next.Peak==prior.Peak && next.Round.Decision!.Signals.LeftEye==prior.Peak &&
                next.Round.RelaxedAt-next.Round.Since==Ms(469) && w.Workspace.Confirmed==calibration &&
                HasText(w.DetailArea,"撤销预告") && !Buttons(w.DetailArea).Any(b=>b.Name=="ApplyAdvice"),
                "wrong scaled replay or reverse adjustment");
            Render(w,evidence,"calibrated-800");
            Check(HasText(w.DetailArea,"Print Screen") && HasText(w.DetailArea,"实际结果"),"long key missing");
            Render(w,evidence,"long-table-800");
            Click(w,"Back");
            Press(w.Brows.Choose);
            Check(!w.Workspace.RecentlyEasier(Brows),"wrong row");
            Press(w.LeftEye.Choose); Press(w.Advanced); Click(w,"Easy");
            Check(!w.Workspace.RecentlyEasier(LeftEye) && !w.Workspace.ApplyAdvice(next),"stale suggestion");
        }
        finally { CloseTrial(w); }
    }

    private static void TrialOwnership()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Toggle), LeftEye=ActionRule.Off });
        try
        {
            PracticeReady(w,c);
            Press(w.Brows.Choose);
            Press(w.Once); var locked = FinishDemo(w,c).Last!;
            Check(!w.Workspace.ApplyAdvice(locked) && w.Session!.Snapshot.Held,"silent unlock");
            Press(w.Once); var unlocked = FinishDemo(w,c).Last!;
            Check(!w.Workspace.ApplyAdvice(unlocked) && !w.Session!.Snapshot.Held,"incomparable toggle start");
            Press(w.RightEye.Choose);
            CheckStart(w);
            Demo(w,DemoKind.LeftWithRight);
            var final=FinishDemo(w,c);
            Check(final.Check==null && final.Last==unlocked && final.Right==null && !w.Workspace.Dirty,
                "companion interpreted as independent failure");
            Press(w.Brows.Choose);
            Demo(w,DemoKind.Light);
            FinishDemo(w,c); Press(w.Why); Click(w,"ApplyAdvice");
            c.Tick(w,50);
            var result = FinishDemo(w,c).Last!;
            Check(result.Comparison!=null && result.Round.Contribution?.Change==Activation.Lock &&
                w.Session!.Snapshot.Held && !w.Workspace.ApplyAdvice(result),"new lock not retained");
        }
        finally { CloseTrial(w); }
    }

    private static void TrialMixedEvidence()
    {
        var c = new ManualClock();
        var w = c.Open(PracticeDefaults with { Brows=Rule("Y",Hold,200) });
        try
        {
            PracticeReady(w,c);
            var sim = w.Session!;
            Press(w.Brows.Choose); CheckStart(w);
            c.Advance(1); Press(w.Simulate);
            c.Tick(w,50); c.Tick(w,50); c.Tick(w,50);
            c.Advance(45); Press(w.Relax);
            // The release time is not a qualifying sample. The second
            // example has a lower peak and cannot be joined to the first.
            Check(sim.Snapshot.Practice.Check?.Best?.Round.SpanAtLine==Ms(150),"release counted");
            Demo(w,DemoKind.Light);
            var prior=FinishDemo(w,c).Last!;
            Check(prior is { Peak:92,Check.Recent:66,CompleteExample:false } &&
                prior.Round.SpanAtLine==Ms(150),"merged attempts");
            Press(w.Why);
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"差 50 毫秒") && HasText(w.DetailArea,"最近一次 66%") &&
                Find(w,"ApplyAdvice").Content.ToString()!.Contains("重新检查"),"mixed reason");
            Click(w,"Back");
            Press(w.HidePreview); Press(w.Why);
            Check(HasText(w.DetailArea,"差 50 毫秒") && sim.Snapshot.Practice.Last==prior,
                "preview changed evidence");
            Click(w,"Back");
            OfferSample(w.Workspace,Summary(w.Workspace.Basis));
            Commit(w.Workspace,w.Workspace.ConfirmCalibration());
            c.Tick(w,50);
            Press(w.Why);
            Check(HasText(w.DetailArea,"原参数") && HasText(w.DetailArea,"校准") &&
                !Buttons(w.DetailArea).Any(b=>b.Name=="ApplyAdvice") &&
                !w.Workspace.ApplyAdvice(prior),"old calibration applied");
        }
        finally { CloseTrial(w); }
    }

    private static void TrialUnknown()
    {
        foreach (string cause in new[] { "眨眼","分类保护","信号失效","无明确动作" })
        {
            var c = new ManualClock();
            var basis = new CalibrationBasis(1,1,new());
            var calibration = cause=="分类保护" ? new CalibrationSet(RightEye:new(basis,75)) : new CalibrationSet();
            var w = OpenReviewWindow(new(Initial with { Settings=PracticeDefaults,Calibration=calibration }),clock:c);
            try
            {
                PracticeReady(w,c);
                var sim = w.Session!;
                CheckStart(w);
                if (cause=="无明确动作") Press(w.EndCheck);
                else if (cause=="信号失效")
                {
                    c.Advance(1);
                    var frame = new ExampleFrame(sim.Snapshot.Version,sim.Snapshot.Observation!.Value.Frame.Number+1,sim.Elapsed);
                    sim.Observe(new(frame,sim.Elapsed,1,1,1,true,Neutral with { RightEye=null }));
                    Press(w.ActionsTab);
                }
                else
                {
                    Demo(w,cause=="眨眼" ? DemoKind.Blink : DemoKind.LeftWithRight);
                    FinishDemo(w,c);
                }
                Check(sim.Snapshot.Practice is { Last:null,Check:null } && !w.Why.IsEnabled &&
                    w.RunState.Text.Contains(cause) && !w.Workspace.Dirty,
                    $"unreliable evidence {cause}: {w.RunState.Text}");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TrialCompetition()
    {
        foreach (var kind in new[] {DemoKind.First,DemoKind.Together,DemoKind.Normal})
        {
            var c = new ManualClock();
            var w = c.Open(PracticeDefaults with { Brows=Rule("Y") with { Trigger=kind==DemoKind.Normal ? 100 : 70 } });
            try
            {
                if (kind==DemoKind.Normal)
                {
                    TrialSource(w,c,100);
                    Check(HasText(w.DetailArea,"上限") && !Buttons(w.DetailArea).Any(b=>b.Name=="ApplyAdvice"),
                        "empty harder step");
                    continue;
                }
                PracticeReady(w,c);
                Press(w.Brows.Choose); CheckStart(w);
                Demo(w,DemoKind.Light);
                var original = FinishDemo(w,c).Last!;
                var replay = new PracticeTrial(original,w.Session!.Elapsed);
                Check(replay.Replay && replay.Report(original with { Peak=85 },original.Conditions)==null,
                    "changed single source appeared comparable");
                CheckStart(w);
                c.Advance(1); Press(w.Simulate);
                c.Advance(1); Press(w.EndCheck);
                Press(w.Why); Click(w,"ApplyAdvice"); c.Tick(w,50);
                Demo(w,kind);
                var result = FinishDemo(w,c).Last!;
                Check(ReferenceEquals(replay.Report(result,result.Conditions),result) &&
                    result.Comparison==null && result.Round.Result==(kind==DemoKind.First ?
                    RoundResult.WrongAction : RoundResult.Conflict) && !w.OutcomeTitle.Text.Contains("复测完成"),
                    "non-binary result hidden");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TrialLive()
    {
        for (int i=0;i<3;i++) TrialLiveOnce();
    }

    private static void TrialLiveOnce()
    {
        var w=OpenShell(PracticeDefaults with { RecognitionLimit=15 });
        try
        {
            Press(w.Play); ConfirmFresh(w);
            var sim = w.Session!;
            Demo(w,DemoKind.Light);
            var start = sim.Snapshot.Observation!.Value.Frame.CapturedAt;
            WaitFor(() => sim.Snapshot.Practice.Playing==null);
            Check(w.Why.IsEnabled,$"no live result: {sim.Snapshot.Facts.LastStop}, {sim.Snapshot.Practice.Notice}, " +
                $"frame {sim.Snapshot.Observation?.Frame.Number}, start {sim.Snapshot.Practice.AfterFrame}, " +
                $"elapsed {(sim.Snapshot.Observation?.Frame.CapturedAt-start)?.TotalMilliseconds} ms");
            Press(w.Why);
            Click(w,"ApplyAdvice");
            WaitFor(() => sim.Snapshot.Practice.Check==null);
            Check(sim.Snapshot.Practice.Last is { Comparison:not null,Peak:66,Round.Result:RoundResult.Completed }
                && !sim.Snapshot.Held && w.Trial.LeftEye.Trigger==65,$"live trial {sim.Snapshot.Practice.Notice}, " +
                $"frame {sim.Snapshot.Observation?.Frame.Number}, start {sim.Snapshot.Practice.AfterFrame}, stop {sim.Snapshot.Facts.LastStop}");
        }
        finally { CloseTrial(w); }
    }
}
