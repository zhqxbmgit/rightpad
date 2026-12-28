using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private bool zoom, bystander;
    private CaptureOutcome nextCapture;
    private bool Running => Session?.Snapshot.Active == true;
    private bool CanPlay => ExampleDevices.Supports(Trial.Capture) && workspace.Available(Trial.Capture.Device);
    private bool TargetInside => Trial.Area is not { } box ||
        (box.Left <= Trial.Capture.Width/2 && box.Right > Trial.Capture.Width/2 &&
         box.Top <= Trial.Capture.Height/2 && box.Bottom > Trial.Capture.Height/2);
    private string CaptureWarning => Running ? "切换会暂停并松键。请重新确认目标，再手动恢复。" :
        "仅更改待用设置。不会启动采集。";

    private void CameraLayout()
    {
        bool camera = currentPage == CameraTab;
        CameraView.Visibility = Show(camera);
        Tools.Visibility = Show(!camera);
        if (camera) Preview.Visibility = SignalList.Visibility = SignalHeading.Visibility = Visibility.Collapsed;
        else ArrangePreview();
        bool small = Surface.ActualHeight < 620;
        SceneTools.Height = small && !zoom ? 40 : 52;
        CompactLevels.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, Surface.ActualWidth < 1100 ? 15d : 19d);
        CameraHome.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, Surface.ActualWidth < 1000 ? 16d : FontSize);
        SetZoom(camera && zoom);
    }

    private void CameraOverview()
    {
        var request = Trial.Capture;
        DeviceName.Text = ExampleDevices.Device(request.Device) + "  ›";
        int id = ExampleDevices.Resolved(request.Device);
        ResolvedDevice.Text = !workspace.Available(request.Device) ? $"示例相机 {id:00} 不可用" :
            !CanPlay ? "当前规格不支持，请重新选择" : $"对应示例相机 {id:00}";
        FormatName.Text = (Running ? "示例规格  " : "待用规格  ") + ExampleDevices.Format(request) + "  ›";
        System.Windows.Automation.AutomationProperties.SetName(Devices, DeviceName.Text + "，" + ResolvedDevice.Text);
        System.Windows.Automation.AutomationProperties.SetName(Formats, "选择采集规格，" + ExampleDevices.Format(request));
        CaptureStatus.FontSize = Surface.ActualWidth < 1100 ? 15 : 18;
        CaptureStatus.Text = $"已保存 {ExampleDevices.Format(workspace.Saved.Capture)}　实际采集未开启";
        Mark(FullArea,Trial.Area == null);
        Mark(FineArea,Trial.Area != null);
        Mirror.Content = Trial.Mirror ? "镜像已开" : "镜像预览";
        Mark(Mirror,Trial.Mirror);
        Mark(Scenarios,bystander || nextCapture != CaptureOutcome.Success || workspace.HasDisconnected);
        FullArea.IsEnabled = Trial.Area != null;
    }

    private static string? MissingTarget(SimulationSnapshot? state) => state?.Observation switch
    {
        { Obscured:true } => "暂时遮挡",
        { WholeCount:0 } => "目标丢失",
        _ => null
    };

    private void CameraStatus(SimulationSnapshot? state)
    {
        if (region != null && regionWasLive && state is { Active:false }) { CancelArea(); return; }
        bool active = state is { Active:true };
        var missing = MissingTarget(state);
        AutoArea.IsEnabled = ManualArea.IsEnabled = FineArea.IsEnabled =
            ZoomAuto.IsEnabled = ZoomManual.IsEnabled = ZoomAdjust.IsEnabled =
            Trial.Preview && !hidden && CanPlay && missing == null;
        Play.IsEnabled = region == null && workspace.Exit == ExitState.Open && CanPlay;
        Simulate.IsEnabled &= region == null;
        Relax.IsEnabled &= region == null;
        Confirm.IsEnabled &= region == null;
        FrameLabel.Text = Frozen ? "画面已冻结" : hidden ? "预览已隐藏" : !PreviewVisible ? "预览已关闭" :
            missing != null ? missing : bystander ? "全画面 2 人" : region != null ? "区域待确认" :
            !active ? "相机未开启" : !TargetInside ? "目标在框外" :
            Trial.Area == null ? "示例 · 全画面" : "示例 · 固定区域";
        West.Text = Trial.Mirror ? "本人左侧" : "本人右侧";
        East.Text = Trial.Mirror ? "本人右侧" : "本人左侧";
        var plan = state?.Plan ?? Trial.Plan;
        string Level(FaceAction part) => Frozen ? "冻结" :
            Advice.LiveLevel(state?.Observation?.Signals[part], plan[part]);
        CompactLeft.Text = "左眼\n" + Level(FaceAction.LeftEye);
        CompactRight.Text = "右眼\n" + Level(FaceAction.RightEye);
        CompactBrows.Text = "双眉\n" + Level(FaceAction.Brows);
        CompactJawLeft.Text = "下巴左移\n" + Level(FaceAction.JawLeft);
        CompactJawRight.Text = "下巴右移\n" + Level(FaceAction.JawRight);
        CameraHide.IsEnabled = region == null;
        if (zoom && region != null)
        {
            ZoomAccept.IsEnabled = region.Box != null;
            FrameLabel.Text = region.Error ?? (region.Box != null ? "区域待确认" :
                region.Corner == null ? "第 1 步 · 请点左上角" : "第 2 步 · 请点右下角");
        }
        Zoom.Content = zoom ? "返回设置" : "放大预览";
        Zoom.IsEnabled = !zoom ? PreviewVisible && (region != null || active) && (detailPage == null || region != null) : true;
    }

    private void PresentScene(SimulationSnapshot? state, FaceSignals signals, bool available)
    {
        bool offline = region != null && !regionWasLive;
        bool show = currentPage == CameraTab && PreviewVisible && (available || offline || Frozen && state?.Active == true);
        var box = region == null ? Trial.Area : region.Box;
        Scene.Present(Trial.Capture, Trial.Mirror, show, Frozen ? frozenPose : signals, box, region?.Corner, bystander);
        EmptyScene.Text = show ? "" : !workspace.Available(Trial.Capture.Device) ? "原设备不可用，请选择示例设备" :
            !CanPlay ? "请重新选择支持的采集规格" :
            !Trial.Preview ? "预览已关闭" : hidden ? "预览已隐藏" :
            MissingTarget(state) is string reason ? reason + "\n可在“动作调试 → 异常模拟”中恢复正常" :
            state is { Active:false } ? "示例采集已停止，旧画面已清除" :
            state == null ? "相机未开启\n可修改设置，或播放虚构示例" : "等待新示例画面";
    }

    private void SetZoom(bool value)
    {
        zoom = value;
        Grid.SetColumnSpan(LeftPane,value ? 3 : 1);
        SceneTools.Height = Surface.ActualHeight < 620 && !zoom ? 40 : 52;
        InputControls.Visibility = CompactLevels.Visibility = CameraHide.Visibility = Show(!value);
        ZoomAuto.Visibility = ZoomManual.Visibility = ZoomAdjust.Visibility = ZoomFull.Visibility = Show(value && region == null);
        ZoomFull.IsEnabled = Trial.Area != null;
        ZoomAgain.Visibility = Show(value && Frozen);
        ZoomAccept.Visibility = ZoomCancel.Visibility = Show(value && region != null);
        RightPane.Visibility = Show(!value);
        if (region != null) Detail.Visibility = Show(!value);
        Zoom.Content = value ? "返回设置" : "放大预览";
    }

    private void ZoomClicked(object sender, RoutedEventArgs e)
    {
        if (!zoom && detailPage != null && region == null) return;
        SetZoom(!zoom);
        Refresh();
    }

    private void MirrorClicked(object sender, RoutedEventArgs e)
    {
        workspace.Edit(Trial with { Mirror = !Trial.Mirror });
        RefreshPage();
        Refresh();
    }

    private void DevicesClicked(object sender, RoutedEventArgs e) => DevicesPage();
    private void DevicesPage()
    {
        Layout(DevicesPage,Auto,Star,Star,Star,Star,Star);
        Header("选择摄像头");
        for (int i=0;i<3;i++)
        {
            int id = i;
            bool missing = !workspace.Available(id);
            string name = ExampleDevices.Device(id) + (id == 0 ? "  ·  示例相机 01" : "");
            if (missing) name += "（已断开）";
            var pick = Command("Device", name, () =>
            {
                var request = Trial.Capture with { Device=id };
                if (ExampleDevices.Supports(request)) ApplyCapture(Trial with { Capture=request });
                else FormatsPage(id);
            }, !missing,Trial.Capture.Device == id);
            pick.CommandParameter = id;
            Put(i+1,pick);
        }
        Put(4, Caption("仅虚构设备，断开不自动切换。" + CaptureWarning));
        Put(5,Command("RefreshDevices",workspace.HasDisconnected ? "模拟重连并刷新设备列表" : "刷新示例设备列表", () =>
        {
            workspace.ReconnectExamples();
            CameraOverview();
            Refresh();
            DevicesPage();
        }));
    }

    private void FormatsClicked(object sender, RoutedEventArgs e) => FormatsPage();
    private void FormatsPage() => FormatsPage(Trial.Capture.Device);
    private void FormatsPage(int device)
    {
        Layout(() => FormatsPage(device),Auto,Star,Auto);
        Header("采集规格 · " + ExampleDevices.Device(ExampleDevices.Resolved(device)));
        var options = new UniformGrid { Columns=2, Rows=3 };
        foreach (var c in ExampleDevices.Formats(device))
        {
            var pick = Command("Format",ExampleDevices.Format(c), () => ApplyCapture(Trial with { Capture=c }),
                workspace.Available(c.Device) && ExampleDevices.Supports(c),c==Trial.Capture);
            pick.CommandParameter = c;
            options.Children.Add(pick);
        }
        Put(1,options);
        Put(2,Caption(CaptureWarning,true));
    }

    private void ScenariosClicked(object sender, RoutedEventArgs e) => CameraScenarios();
    private void CameraScenarios()
    {
        Layout(CameraScenarios,Auto,Star,Star,Star,Star,Star);
        Header("示例采集 · 异常模拟");
        void Next(CaptureOutcome outcome)
        {
            nextCapture = outcome;
            CloseDetail();
            CameraOverview();
        }
        Put(1,Caption("下一次运行中更换设备、规格或区域时生效。"));
        Put(2,Command("Normal","正常试用",()=>Next(CaptureOutcome.Success),true,nextCapture==CaptureOutcome.Success));
        Put(3,Command("Rollback","试用失败，恢复原规格",()=>Next(CaptureOutcome.Rollback),true,nextCapture==CaptureOutcome.Rollback));
        Put(4,Command("DisconnectDevice","试用失败，原设备断开",()=>Next(CaptureOutcome.Disconnected),true,nextCapture==CaptureOutcome.Disconnected));
        Put(5,Command("Bystander",bystander ? "移除第二人" : "在画面边缘增加一人",() =>
        {
            bystander = !bystander;
            CloseDetail();
            CameraOverview();
            SendNow();
        }, true,bystander));
    }

    private void ApplyCapture(TrialSettings next)
    {
        if (next == Trial) { CloseDetail(); RefreshPage(); Refresh(); return; }
        if (next.InvalidField != null)
        {
            Layout(FormatsPage,Auto,Star,Star);
            Header("规格与区域不兼容",FormatsPage);
            Put(1,Caption("固定区域超出新画面，请先重置为全画面。原设置已保留。",true));
            Put(2,Command("GoCamera","返回摄像头设置",CloseDetail));
            return;
        }
        bool live = Running;
        var before = Trial;
        var outcome = live ? nextCapture : CaptureOutcome.Success;
        if (live) nextCapture = CaptureOutcome.Success;
        bool changed = workspace.TryCapture(next,outcome);
        CloseDetail();
        RefreshPage();
        Refresh();
        if (live)
        {
            void Result()
            {
                Layout(Result,Auto,Star,Star,Star,Star,Star);
                bool lost = outcome == CaptureOutcome.Disconnected;
                Put(0,Caption(changed ? "已切换示例设置 · 模拟仍暂停" : lost ?
                    "试用失败，原设备已断开" : "试用失败，已恢复原规格",true));
                string Describe(TrialSettings item) => next.Area != before.Area ?
                    (item.Area is { } a ? $"({a.Left}, {a.Top}) ～ ({a.Right}, {a.Bottom})" : "全画面") :
                    next.Capture.Device != before.Capture.Device ? ExampleDevices.Device(item.Capture.Device) : ExampleDevices.Format(item.Capture);
                Put(1,Caption("已保存    " + Describe(workspace.Saved)));
                Put(2,Caption("试用请求    " + Describe(next),true));
                Put(3,Caption("当前示例    " + (lost ? "已停止，未切换设备" : Describe(Trial))));
                Put(4,Caption(lost ? "旧画面和按键已清除。请重新选择设备后手动播放。" :
                    "实际相机未开启。请确认目标，再手动恢复模拟并先放松。"));
                Put(5,Command("GoCamera",lost ? "重新选择设备" : "返回摄像头设置",lost ? DevicesPage : CloseDetail));
            }
            Result();
        }
    }
}
