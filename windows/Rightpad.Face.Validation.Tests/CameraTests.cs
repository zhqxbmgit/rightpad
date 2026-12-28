using System;
using System.Linq;
using System.Windows;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void Format(ValidationWindow w, int fps, int width = 640, int height = 480)
    {
        Press(w.Formats);
        Press(Find(w,"Format",new CaptureRequest(w.Trial.Capture.Device,width,height,fps)));
    }

    private static void OfflineDevices(string evidence)
    {
        var store = new MemoryValidationStore();
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.CameraTab);
            Check(w.DeviceName.Text.Contains("Windows 默认") && w.ResolvedDevice.Text.Contains("01") &&
                w.Session == null && !w.CameraOff.IsEnabled && !w.Scene.HasImage, "invented hardware");
            Press(w.Devices);
            Click(w,"RefreshDevices");
            Render(w,evidence,"devices");
            Press(Find(w,"Device",2));
            Press(w.Formats);
            Check(Buttons(w.DetailArea).Count(b => b.Name=="Format") == 6, "format list");
            Render(w,evidence,"formats");
            Press(Find(w,"Format",new CaptureRequest(2,1280,720,60)));
            Check(w.Trial.Capture == new CaptureRequest(2,1280,720,60) && w.Workspace.Changes.Length==3 &&
                w.CaptureStatus.Text.Contains("未开启") && w.Session==null, "changed active device");
            Render(w,evidence,"camera-off");
            Press(w.SaveButton);
            WaitFor(()=>w.Workspace.Pending == null);
            Check(store.Read().Settings == w.Trial && w.Session == null && !w.Scene.HasImage, "save started camera");
        }
        finally { CloseTrial(w); }
    }

    private static void FrameGeometry()
    {
        var source = new CaptureRequest(1,1280,720,30);
        var original = new CaptureArea(89,132,987,652);
        foreach (bool mirror in new[] { false,true })
        foreach (var size in new[] { new Size(300,600), new Size(1450,400), new Size(768,432),new Size(1133.5,505.5) })
        {
            var map = new FrameMap(source,size,mirror);
            var r = new RegionDraft(source);
            var top = map.Display(new(mirror ? original.Right : original.Left,original.Top));
            var bottom = map.Display(new(mirror ? original.Left : original.Right,original.Bottom));
            r.Pick(map,new(-1,0));
            Check(r.Error != null && r.Corner==null,"accepted negative");
            if (map.Image.Top>0 || map.Image.Left>0)
                Check(map.Original(new Point(0,0))==null,"accepted letterbox");
            r.Pick(map,top);
            r.Pick(map,top);
            Check(r.Error!=null && r.Box==null,"empty");
            r.Pick(map,new(top.X-1,top.Y-1));
            Check(r.Error!=null && r.Box==null,"reversed");
            r.Pick(map,bottom);
            Check(r.Box == original && r.Corner==null && r.Error==null,"mirror roundtrip");
            var moved = r.Adjusted(10,10,0,0,mirror);
            Check(moved.Left==original.Left+(mirror ? -10:10) && moved.Top==142,"visual direction");
            foreach (int n in new[] { -5000,0,5000 })
            {
                var adjusted = r.Adjusted(0,0,n,n,mirror);
                Check(adjusted.Fits(source) && adjusted.Left+adjusted.Right == original.Left+original.Right &&
                    adjusted.Top+adjusted.Bottom == original.Top+original.Bottom &&
                    r.Adjusted(n,n,0,0,mirror).Fits(source), "invalid bounds or shifted center");
            }
        }
    }

    private static void RegionWindow(string evidence)
    {
        var w = OpenShell();
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            Press(w.CameraTab);
            Press(w.Mirror);
            VerifyLayout(w);
            Render(w,evidence,"small-camera");
            Press(w.ManualArea);
            w.UpdateLayout();
            Check(w.Scene.HasImage && !w.CameraHide.IsEnabled && !Find(w,"ConfirmArea").IsEnabled,"manual preconditions");
            w.PickCorner(w.Scene.Mapping.Display(new(500,40)));
            Click(w,"Reselect");
            Click(w,"Refreeze");
            w.PickCorner(w.Scene.Mapping.Display(new(510,40)));
            w.PickCorner(w.Scene.Mapping.Display(new(550,60)));
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"方向反了") && !Find(w,"ConfirmArea").IsEnabled, "invalid feedback");
            Render(w,evidence,"small-manual");
            double before = w.Scene.Mapping.Image.Height;
            Press(w.Zoom);
            w.UpdateLayout();
            Check(w.Scene.Mapping.Image.Height > before * 1.4 && !w.ZoomAccept.IsEnabled, "zoom only changed margins");
            Check(w.ExitButton.IsEnabled && w.Release.IsVisible && w.Zoom.IsEnabled,"zoom trapped");
            w.PickCorner(w.Scene.Mapping.Display(new(130,430)));
            Check(w.ZoomAccept.IsEnabled && w.ZoomCancel.IsEnabled, "no enlarged confirmation");
            Render(w,evidence,"small-zoom");
            Press(w.Zoom);
            VerifyLayout(w);
            Check(w.Trial.Area == null,"unconfirmed region published");
            Click(w,"ConfirmArea");
            var box = new CaptureArea(130,40,510,430);
            Check(w.Trial.Area==box && w.Session==null && !w.Scene.HasImage, "manual selection");
            Press(w.FineArea);
            Click(w,"Coarse");
            Click(w,"Left");
            Click(w,"Right");
            Click(w,"Down");
            Click(w,"Up");
            Click(w,"Fine");
            Click(w,"Narrow");
            Click(w,"Shorten");
            VerifyLayout(w);
            Render(w,evidence,"small-adjust");
            Click(w,"ConfirmArea");
            Check(w.Trial.Area==new CaptureArea(132,42,508,428),"edit bounds");
            Press(w.FineArea);
            Click(w,"ResetArea");
            Click(w,"CancelArea");
            Check(w.Trial.Area!=null && w.Session==null,"cancel changed draft");
            Press(w.FullArea);
            Click(w,"ConfirmArea");
            Check(w.Trial.Area==null && w.Trial.Mirror,"full image");
        }
        finally { CloseTrial(w); }
    }

    private static void WholeImage(string evidence)
    {
        var w = OpenShell();
        try
        {
            Press(w.CameraTab);
            Press(w.Play);
            WaitFor(()=>w.Confirm.IsEnabled);
            Press(w.AutoArea);
            Click(w,"Suggest");
            VerifyLayout(w);
            Render(w,evidence,"camera-auto");
            Click(w,"ConfirmArea");
            Click(w,"GoCamera");
            var box = w.Trial.Area;
            Check(box!=null && !w.Pause.IsEnabled && w.Session!.Snapshot.Mode==SimulationMode.Paused,"auto-resume");
            Press(w.Scenarios);
            Click(w,"Bystander");
            WaitFor(()=>w.Session!.Snapshot.Observation is { WholeCount:2,RegionCount:1 });
            Check(!w.Confirm.IsEnabled && w.Trial.Area==box,"ignored whole count");
            Render(w,evidence,"camera-two");
            Press(w.Scenarios);
            Click(w,"Bystander");
            WaitFor(()=>w.Confirm.IsEnabled);
            Press(w.Confirm);
            Press(w.Pause);
            Check(w.Session!.Snapshot is { Confirmed:true,Mode:SimulationMode.Running },"cannot resume");
            Press(w.ManualArea);
            var frozen = w.Scene.Pose;
            var start = w.Session.Snapshot.Observation!.Value.Frame.Number;
            WaitFor(()=>w.Session.Snapshot.Observation?.Frame.Number>start+3);
            Check(w.Scene.Pose==frozen && w.Session.Snapshot.Mode==SimulationMode.Paused,"freeze stalled clocks");
            Click(w,"CancelArea");
            Check(w.Trial.Area==box && w.Session.Snapshot.Confirmed && w.CameraHide.IsEnabled,"cancel lost target");
        }
        finally { CloseTrial(w); }
    }

    private static void CaptureOutcomes(string evidence)
    {
        foreach (string outcome in new[] { "Normal","Rollback","DisconnectDevice" })
        {
            var w = OpenShell(ReviewBaseline);
            try
            {
                var sim=ShellHold(w);
                var old = sim.Snapshot.Observation!.Value.Frame;
                Press(w.CameraTab);
                Press(w.Scenarios);
                Click(w,outcome);
                Format(w,60);
                var state=sim.Snapshot;
                bool lost=outcome=="DisconnectDevice";
                Check(!state.Held && !state.Confirmed && !sim.Confirm(old) && state.Active!=lost &&
                    state.Version.Capture > old.Version.Capture && !w.Pause.IsEnabled &&
                    w.Workspace.Saved==ReviewBaseline && w.Trial.Capture.Fps==(outcome=="Normal"?60:30),"trial "+outcome);
                Render(w,evidence,"trial-"+outcome);
                Click(w,"GoCamera");
                if (lost)
                {
                    Check(!w.Scene.HasImage && !w.Play.IsEnabled && !Find(w,"Device",1).IsEnabled &&
                        w.Trial.Capture.Device==0,"silent fallback");
                    Press(Find(w,"Device",2));
                    Check(w.Play.IsEnabled && !sim.Snapshot.Active && w.Trial.Capture.Device==2,"explicit choice");
                    Press(w.Play);
                    Check(w.Session!.Snapshot.Version.Run!=old.Version.Run && !w.Session.Snapshot.Confirmed,"old run");
                    Press(w.Discard);
                    Check(!w.Play.IsEnabled && !w.Scene.HasImage && !w.Session.Snapshot.Active &&
                        w.Trial.Capture.Device==0, "discard revived disconnected default");
                    Press(w.Devices);
                    Click(w,"RefreshDevices");
                    Click(w,"Back");
                    Check(w.Play.IsEnabled && !w.Session.Snapshot.Active, "refresh started playback");
                }
                else
                {
                    Check(state.Mode==SimulationMode.Paused,"trial not paused");
                    WaitFor(()=>w.Confirm.IsEnabled);
                    Press(w.Confirm);
                    Check(w.Pause.IsEnabled && sim.Snapshot.Mode==SimulationMode.Paused,"confirmation resumed");
                    Press(w.Pause);
                    WaitFor(()=>sim.Snapshot.LeftEye.Reason==DecisionReason.Natural);
                    if (outcome=="Normal")
                    {
                        Press(w.Discard);
                        Check(sim.Snapshot.Mode==SimulationMode.Paused && !sim.Snapshot.Confirmed &&
                            w.Trial==ReviewBaseline, "discard reused target");
                    }
                }
            }
            finally { CloseTrial(w); }
        }
    }
}
