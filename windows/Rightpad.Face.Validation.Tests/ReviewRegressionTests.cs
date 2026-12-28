using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    // Move elapsed time without dispatching a wake. Commands must settle expired
    // deadlines themselves. The existing live-timer tests exercise the other order.
    private sealed class ManualClock : TimeProvider
    {
        private long ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => ticks;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan due, TimeSpan period)
            => new DormantTimer();
        private sealed class DormantTimer : ITimer
        {
            public bool Change(TimeSpan due, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => default;
        }
        public void Advance(int ms) => ticks += Ms(ms).Ticks;
        public void Tick(ValidationWindow w, int ms)
        {
            Advance(ms);
            w.SupplyPeriodicFrame();
        }
        public ValidationWindow Open(TrialSettings settings) =>
            OpenReviewWindow(new(Initial with { Settings = settings }), clock:this);
    }

    private static void LowerLiveRate()
    {
        foreach (var route in new[] { "direct", "restore", "discard" })
        {
            var clock = new ManualClock();
            var w = clock.Open(ReviewBaseline);
            try
            {
                Press(w.CameraTab);
                Format(w,60);
                Press(w.Play);
                var sim = w.Session!;
                Press(w.Confirm);
                for (int i=0;i<10;i++) clock.Tick(w,1000);
                var old = sim.Snapshot.Observation!.Value;
                if (route=="direct") { Format(w,30); Click(w,"GoCamera"); }
                else if (route=="discard") Press(w.Discard);
                else { Press(w.ViewChanges); Click(w,"Restore"); Click(w,"Return"); }
                Check(w.Trial.Capture.Fps==30 && !sim.Confirm(old.Frame), "old candidate");
                for (int i=0;i<45;i++) clock.Tick(w,50);
                var live = sim.Snapshot;
                Check(live is { Active:true, Confirmed:false, Held:false, Mode:SimulationMode.Paused } &&
                    live.Observation?.Frame.CapturedAt==Ms(12250) && live.Version.Capture>old.Frame.Version.Capture &&
                    !w.Pause.IsEnabled && w.Confirm.IsEnabled, $"{route}: {live.Fault} after decrease");
                Press(w.Confirm);
                Check(sim.Snapshot.Mode==SimulationMode.Paused,"automatic resume");
                Press(w.Pause);
                clock.Tick(w,50);
                Check(sim.Snapshot.LeftEye.Reason==DecisionReason.Natural,"fresh natural missing");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void SlowEye()
    {
        foreach (int? rate in new int?[] {15,16,19,20,90,null})
        foreach (int preview in new[] {15,60})
        {
            var c = new ManualClock();
            var w = c.Open(ReviewBaseline with { RecognitionLimit=rate, PreviewFps=preview });
            try
            {
                Press(w.Play);
                Press(w.Confirm);
                int step = (int)w.PlaybackInterval.TotalMilliseconds + 1;
                c.Tick(w,step);
                c.Tick(w,step);
                Check(w.Session!.Snapshot.LeftEye.Reason==DecisionReason.Natural,"missing rest");
                c.Advance(1);
                Press(w.Simulate);
                c.Tick(w,step-1);
                c.Tick(w,step);
                Check(w.Session.Snapshot.LeftEye.Contributing, $"eye missed at {rate}/{preview}, tick {step}");
                c.Advance(1);
                Press(w.Relax);
                Check(!w.Session.Snapshot.Held,"not released");
                c.Advance(1);
                Press(w.Simulate);
                c.Tick(w,101);
                c.Tick(w,step);
                Check(!w.Session.Snapshot.Held,"bridged a real gap");
                if (rate==90)
                {
                    Press(w.PerformanceTab);
                    Limit(w,15);
                    Check(w.PlaybackInterval==Ms(67) && w.Trial.PreviewFps==preview, "live low cap");
                    Press(w.Discard);
                    Check(w.PlaybackInterval==Ms(50) && w.Trial.RecognitionLimit==90,"stale cadence");
                }
            }
            finally { CloseTrial(w); }
        }
    }

    private static void StaleClick(string evidence)
    {
        var c = new ManualClock();
        var w = c.Open(ReviewBaseline);
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            Press(w.Play);
            w.PinCandidate();
            c.Tick(w,500);
            Press(w.Confirm);
            c.Tick(w,50);
            Check(!w.Session!.Snapshot.Confirmed && w.Confirm.IsEnabled &&
                w.Confirm.Content.ToString()!.Contains("再确认"), "lost retry prompt");
            CheckHit(w,w.Confirm);
            VerifyLayout(w);
            Render(w,evidence,"retry-target");
            w.PinCandidate();
            c.Advance(10);
            Press(w.Confirm);
            Check(w.Session.Snapshot.Confirmed && !w.Session.Snapshot.Held, "retry failed");
            Press(w.Play);
            Press(w.Play);
            Check(!w.Confirm.Content.ToString()!.Contains("再确认"),"notice survived restart");
        }
        finally { CloseTrial(w); }
    }

    private static void MissingPreview(string evidence)
    {
        foreach (var kind in new[] { "Lost", "Covered" })
        {
            var c = new ManualClock();
            var w = c.Open(ReviewBaseline with { PreviewFps=5 });
            try
            {
                Press(w.Play);
                Press(w.Confirm);
                c.Advance(1);
                Press(w.FaultTab);
                Click(w,kind);
                Press(w.CameraTab);
                string reason = kind=="Lost" ? "目标丢失" : "暂时遮挡";
                Check(!w.Scene.HasImage && w.EmptyScene.Text.Contains(reason) &&
                    w.CompactLeft.Text.Contains("—") && !w.ManualArea.IsEnabled, "missing looks natural");
                Press(w.Zoom);
                c.Tick(w,300);
                Check(!w.Scene.HasImage && w.FrameLabel.Text.Contains(reason),"zoom lost status");
                Render(w,evidence,"missing-"+kind);
                Press(w.Zoom);
                Press(w.ActionsTab);
                c.Advance(10);
                Press(w.FaultTab);
                Click(w,"Recover");
                Press(w.CameraTab);
                c.Tick(w,250);
                Check(w.Scene.HasImage && w.ManualArea.IsEnabled &&
                    w.Session!.Snapshot.Confirmed==(kind=="Covered"), "bad recovery");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void TapOwner()
    {
        var c = new ManualClock();
        var w = c.Open(Fixture(TriggerMode.Tap));
        try
        {
            Press(w.Joint);
            Press(w.Play);
            Press(w.Confirm);
            c.Tick(w,50);
            c.Advance(1);
            Press(w.Simulate);
            c.Tick(w,70);
            c.Tick(w,50);
            Check(w.RunState.Text=="已单击" && !w.Session!.Snapshot.Held,"tap timing");
            Press(w.RightEye.Choose);
            Check(w.RunState.Text=="未启用","other action inherited tap");
            Press(w.Release);
            Press(w.LeftEye.Choose);
            Check(w.RunState.Text!="已单击","release left stale feedback");
        }
        finally { CloseTrial(w); }
    }

    private static void RepairFormat()
    {
        foreach (var request in new[] { new CaptureRequest(1,640,480,31), new CaptureRequest(1,641,480,30) })
        {
            var record = Initial with { Settings=ReviewBaseline with { Capture=request } };
            var store = new MemoryValidationStore(record);
            var w = OpenReviewWindow(store);
            try
            {
                Press(w.CameraTab);
                Check(!w.Play.IsEnabled && w.ResolvedDevice.Text.Contains("规格"),"format mistaken for device");
                Press(w.Mirror);
                Check(!w.SaveButton.IsEnabled && w.Workspace.Save()==SaveResult.Invalid &&
                    store.Read()==record, "republished bad record");
                Press(w.ExitButton);
                Check(!Find(w,"Commit").IsEnabled,"exit offered invalid write");
                Click(w,"Return");
                Press(w.Devices);
                Press(Find(w,"Device",2));
                Check(w.Trial.Capture==request && w.Session==null,"silent device switch");
                Press(Find(w,"Format",new CaptureRequest(2,640,480,60)));
                Check(w.Trial.Capture==new CaptureRequest(2,640,480,60) && store.Read()==record,"alternate selection");
                Press(w.Discard);
                Format(w,30);
                Check(w.Play.IsEnabled && w.Session==null && w.Trial.Capture.Device==1 &&
                    w.SaveButton.IsEnabled && store.Read()==record, "explicit selection failed");
                Press(w.Discard);
                Check(!w.Play.IsEnabled && !w.Workspace.Dirty,"discard replaced original");
                Format(w,60);
                Press(w.SaveButton);
                WaitFor(()=>w.Workspace.Pending==null);
                Check(store.Read().Settings.Capture==new CaptureRequest(1,640,480,60),"repair not saved");
            }
            finally { CloseTrial(w); }
        }
    }

    private static void DelayedWake()
    {
        foreach (bool running in new[] { false, true })
        foreach (int delta in new[] {-1,0,1})
        {
            var c = new ManualClock();
            var store = new MemoryValidationStore(Initial);
            using var w = new ValidationWorkspace(store);
            var limit = Ms(2000);
            var sim = w.StartExample(running ? new(Age,limit,limit,limit,limit) : Limits, clock:c);
            if (running)
            {
                var frame = new ExampleFrame(sim.Snapshot.Version,1,TimeSpan.Zero);
                Check(sim.Heartbeat(frame.Version,frame.CapturedAt) &&
                    sim.Observe(new(frame,TimeSpan.Zero,1,1,1,true,Neutral))==HoldChange.None &&
                    sim.Confirm(frame),"missing live target");
            }
            OfferSample(w,Summary(w.Basis));
            Check(w.ConfirmCalibration()==SaveResult.Started,"not staged");
            var receipt=w.Pending!;
            int elapsed=(running?2000:800)+delta;
            c.Advance(elapsed);
            var status=w.Complete(receipt);
            Check(delta<0 ? status==SaveResult.Saved && store.Read()!=Initial :
                status==SaveResult.Stale && store.Read()==Initial && !sim.Snapshot.Active,
                $"receipt at {elapsed}: {status}");
            Check(w.Complete(receipt)==SaveResult.Stale && w.Candidate==null,"late duplicate");
        }
    }

    // Exercise WPF hit testing within the non-activating window. Raising Click
    // alone would also pass for a button covered by a transparent overlay.
    private static void CheckHit(ValidationWindow w, params Button[] buttons)
    {
        w.Surface.UpdateLayout();
        foreach (var button in buttons)
        {
            var bounds=button.TransformToAncestor(w.Surface).TransformBounds(new Rect(button.RenderSize));
            var point=new Point(bounds.Left+bounds.Width/2,bounds.Top+bounds.Height/2);
            Check(button.IsEnabled && button.IsVisible && new Rect(w.Surface.RenderSize).Contains(bounds) &&
                w.Surface.InputHitTest(point) is DependencyObject hit && (hit==button || button.IsAncestorOf(hit)),
                $"blocked {button.Name} at {point}, bounds {bounds}");
        }
    }

    private static void VisibleControls(string evidence)
    {
        var w=OpenShell(ReviewBaseline);
        try
        {
            foreach (var width in new[] {800,1600})
            {
                UseDisplay(w,width,width==800 ? 530 : 900);
                w.UpdateLayout();
                Press(w.Single);
                Press(w.HoldButton);
                CheckHit(w,w.Single,w.Joint,w.HoldButton,w.ToggleButton,w.TapButton,
                    w.LeftEye.Choose,w.LeftEye.Switch,w.BindingButton);
                Check(w.Single.Content.ToString()!.Contains("✓") && w.HoldButton.Content.ToString()!.Contains("✓") &&
                    AutomationProperties.GetName(w.LeftEye.Choose).Contains("左眼") &&
                    AutomationProperties.GetName(w.LeftEye.Switch).Contains("左眼") &&
                    AutomationProperties.GetName(w.BindingButton).Contains("左眼"),"unnamed or color-only");
                Press(w.Joint);
                Press(w.ToggleButton);
                Check(w.Joint.Content.ToString()!.Contains("✓") && !w.Single.Content.ToString()!.Contains("✓") &&
                    w.ToggleButton.Content.ToString()!.Contains("✓"), "stale selection");
                VerifyLayout(w);
                Render(w,evidence,"selection-"+width);
            }
        }
        finally { CloseTrial(w); }
    }
}
