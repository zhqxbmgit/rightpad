using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private enum RegionMode { Auto, Manual, Adjust, Full }
    private RegionMode regionMode;
    private RegionDraft? region;
    private bool coarse, regionWasLive;
    private FaceSignals frozenPose;
    private bool Frozen => region != null && regionMode == RegionMode.Manual;

    private void AreaClicked(object sender, RoutedEventArgs e)
    {
        if (sender == ZoomAccept) { ConfirmArea(); return; }
        if (sender == ZoomCancel) { CancelArea(); return; }
        if (sender == ZoomAgain) { region?.Reset(); DrawRegion(); Refresh(); return; }
        bool stayLarge = sender == ZoomManual;
        if (sender == ZoomManual) sender = ManualArea;
        if (sender == ZoomAuto) sender = AutoArea;
        if (sender == ZoomFull) sender = FullArea;
        SetZoom(false);
        if (sender == AutoArea && bystander)
        {
            AutoUnavailable();
            return;
        }
        regionWasLive = Running;
        if (Session is { } sim && regionWasLive) sim.Pause(sim.Snapshot.Version);
        region = new(Trial.Capture);
        coarse = false;
        if (sender == AutoArea) { regionMode = RegionMode.Auto; region.Suggest(); }
        else if (sender == ManualArea) { regionMode = RegionMode.Manual; frozenPose = previewSignals; }
        else if (sender == FullArea) { regionMode = RegionMode.Full; region.Reset(region.Full); }
        else { regionMode = RegionMode.Adjust; region.Reset(Trial.Area ?? region.Full); }
        RightPane.IsEnabled = false;
        DrawRegion();
        if (stayLarge) SetZoom(true);
        Refresh();
    }

    private void AutoUnavailable()
    {
        Layout(AutoUnavailable,Auto,Star);
        Header("不能自动选框");
        Put(1,Caption("全画面有两人，请先移除第二人。",true));
    }

    private void SelectPoint(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        PickCorner(e.GetPosition(Scene));
        e.Handled = true;
    }

    internal void PickCorner(Point click)
    {
        if (!Frozen || !Scene.HasImage || review != ReviewKind.None) return;
        region!.Pick(Scene.Mapping,click);
        DrawRegion();
        Refresh();
    }

    private void CancelArea()
    {
        SetZoom(false);
        region = null;
        CloseDetail();
        RefreshPage();
        Refresh();
    }

    private void ConfirmArea()
    {
        if (region?.Box is not { } b || !b.Fits(Trial.Capture)) return;
        var request = Trial with { Area = b == region.Full ? null : b };
        SetZoom(false);
        region = null;
        ApplyCapture(request);
    }

    private void DrawRegion()
    {
        if (region is not { } area) return;
        bool fine = regionMode == RegionMode.Adjust;
        Layout(DrawRegion,Auto,Star,Star,Star,Star,Auto,Auto);
        if (zoom) Detail.Visibility = Visibility.Collapsed;
        string title = regionMode switch
        {
            RegionMode.Auto => "自动选框 · 确认后范围固定",
            RegionMode.Manual => "手动选框 · 画面已冻结",
            RegionMode.Full => "重置为全画面",
            _ => "微调区域 · 围绕中心调整"
        };
        Put(0,Caption(title,true));
        void ChangeMode(RegionMode mode)
        {
            regionMode = mode;
            DrawRegion();
            Refresh();
        }
        if (fine)
        {
            int step = Math.Max(1,Trial.Capture.Height / (coarse ? 30 : 240));
            Button Adjust(string id,string label,int x,int y,int w,int h)
            {
                var next = area.Adjusted(x*step,y*step,w*step,h*step,Trial.Mirror);
                return Command(id,label,() => { area.Reset(next); DrawRegion(); Refresh(); },next!=area.Box);
            }
            Put(1,Line((Command("Fine","精细",()=>{coarse=false; DrawRegion();},true,!coarse),1),
                (Command("Coarse","快速",()=>{coarse=true; DrawRegion();},true,coarse),1),
                (Command("ResetArea","全画面",()=>{area.Reset(area.Full);DrawRegion();Refresh();}),1)));
            Put(2,Line((Adjust("Left","← 左",-1,0,0,0),1),(Adjust("Right","右 →",1,0,0,0),1),
                (Adjust("Up","↑ 上",0,-1,0,0),1),(Adjust("Down","↓ 下",0,1,0,0),1)));
            Put(3,Line((Adjust("Narrow","−  减小宽度",0,0,-1,0),1),(Adjust("Widen","＋  增大宽度",0,0,1,0),1)));
            Put(4,Line((Adjust("Shorten","−  减小高度",0,0,0,-1),1),(Adjust("Lengthen","＋  增大高度",0,0,0,1),1)));
        }
        else
        {
            string message = regionMode switch
            {
                RegionMode.Manual when area.Box == null => area.Corner == null ?
                    "第 1 步　请点画面左上角" : "第 2 步　请点画面右下角",
                RegionMode.Full => "取消固定范围，使用完整画面。",
                _ => "请检查范围是否包含眉毛、双眼和下巴。"
            };
            Put(1,Caption(message,true));
            Put(2,Caption(area.Error ?? (Frozen ? "只需单击，无需拖动。" : "仍会检查全画面人数。"),area.Error != null));
            if (Frozen)
            {
                Put(3,Line((Command("Reselect","重新选择",()=>{area.Reset();DrawRegion();Refresh();}),1),
                    (Command("Refreeze","重新取景",()=>
                    {
                        frozenPose = Session?.Snapshot.Observation?.Signals ?? default;
                        area.Reset(); DrawRegion(); Refresh();
                    }),1)));
            }
            else if (regionMode == RegionMode.Auto)
                Put(3,Command("Suggest","重新自动选框",()=>{area.Suggest(); DrawRegion();Refresh();}));
            Put(4,Command("Adjust","微调区域",()=>ChangeMode(RegionMode.Adjust),area.Box!=null));
        }
        var hint = Caption(Running ? "模拟已暂停并清键。范围改变后需重新确认目标。" : "离线示意。确认后只修改待用范围。");
        hint.FontSize = Surface.ActualWidth < 1060 ? 15 : 18;
        Put(5,hint);
        Put(6,Line((Command("CancelArea","取消",CancelArea),1),
            (Command("ConfirmArea","确认区域",ConfirmArea,area.Box!=null,true),1.3)));
    }
}
