using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private LatestFrame periodic = new(), previewPacer = new();
    private FaceSignals previewSignals;
    private bool previewAvailable;
    private int detailIndex;
    internal static bool WantsPreview(bool visible, WindowState state, bool temporaryHide, bool enabled) =>
        visible && state != WindowState.Minimized && !temporaryHide && enabled;
    internal bool PreviewVisible => WantsPreview(IsVisible,WindowState,hidden,Trial.Preview);
    internal long PreviewUpdates { get; private set; }

    private void PreviewVisibilityChanged()
    {
        if (closed || currentPage == null) return;
        previewPacer = new();
        Refresh();
    }

    private void UpdatePreview(SimulationSnapshot? state, FaceSignals signals)
    {
        var toggle = hidden || !Trial.Preview ? "显示预览" : "隐藏预览";
        HidePreview.Content = CameraHide.Content = toggle;
        bool fault = state is { Active:false };
        var missing = MissingTarget(state);
        bool available = PreviewVisible && state is { Active:true, Observation:not null } && missing == null;
        if (!available)
        {
            previewAvailable = false;
            previewSignals = default;
            Diagram.Visibility = Visibility.Collapsed;
            PreviewLabel.Text = fault ? "示例已停止" : !Trial.Preview ? "预览已关闭" : hidden ? "预览已隐藏" :
                missing ?? "等待示例";
            previewPacer = new();
        }
        else if (!Frozen && state?.Observation is { } obs &&
            previewPacer.Take(obs.Frame.Number,obs.Frame.CapturedAt,Trial.PreviewFps))
        {
            PreviewUpdates++;
            previewAvailable = true;
            previewSignals = signals;
            DisplayPreview(signals,false);
        }
        if (currentPage == CameraTab || Scene.HasImage)
            PresentScene(state,previewSignals,previewAvailable);
    }

    private string PreviewReading => !Trial.Preview ? "已关闭" : hidden ? "已隐藏" :
        !IsVisible || WindowState == WindowState.Minimized ? "已暂停" : "未测";

    private void PerformanceOverview()
    {
        PageHeading.Text = "运行状态";
        PageBadge.Text = "尚未实测";
        string limit = TrialChange.RecognitionText(Trial.RecognitionLimit);
        string preview = Trial.Preview ? $"{Trial.PreviewFps} FPS" : "关闭预览";
        if (Value1.Text != limit)
        {
            Value1.Text = limit;
            System.Windows.Automation.AutomationProperties.SetName(LimitButton, "识别帧率上限，" + limit);
        }
        if (Value2.Text != preview)
        {
            Value2.Text = preview;
            System.Windows.Automation.AutomationProperties.SetName(PreviewRate, "预览刷新率，" + preview);
        }
        ActualPreview.Text = PreviewReading;
    }

    private void ApplyPerformance(TrialSettings next)
    {
        if (!workspace.Edit(next)) return;
        CloseDetail();
        RefreshPage();
        Refresh();
    }

    private void LimitClicked(object sender, RoutedEventArgs e) => LimitPage();

    private void LimitPage()
    {
        Layout(LimitPage,Auto,Star,Auto);
        Header("识别帧率上限");
        var grid = new UniformGrid { Rows = 3, Columns = 3 };
        foreach (int? rate in new int?[] {15,20,30,45,60,90,120,null})
        {
            var label = TrialChange.RecognitionText(rate);
            bool selectedRate = Trial.RecognitionLimit == rate;
            var button = Command(rate.HasValue ? "Rate" : "Follow", (selectedRate ? "✓  " : "") + label,
                () => ApplyPerformance(Trial with { RecognitionLimit = rate }),true,selectedRate);
            button.CommandParameter = rate;
            grid.Children.Add(button);
        }
        bool custom = Trial.RecognitionLimit is not (null or 15 or 20 or 30 or 45 or 60 or 90 or 120);
        grid.Children.Add(Command("Custom",custom ? $"✓  自定义 {Trial.RecognitionLimit}" : "自定义  ›", CustomPage,true,custom));
        Put(1,grid);
        Put(2,Caption("跟随采集不额外限帧。只处理最新有效画面，不补算跳过的帧。"));
    }

    private void CustomPage()
    {
        Layout(CustomPage,Auto,Star,Star,Star,Star);
        Header("自定义识别上限 · 15～120 FPS",LimitPage);
        int value = Trial.RecognitionLimit ?? Math.Clamp(Trial.Capture.Fps,15,120);
        string edge = value == 15 ? " · 最小值" : value == 120 ? " · 最大值" : "";
        Put(1,Caption($"{(Trial.RecognitionLimit == null ? "调整起点" : "当前上限")}    {value} FPS{edge}",true));
        Put(2,Caption("已保存    " + TrialChange.RecognitionText(workspace.Saved.RecognitionLimit)));
        Put(3,Steps(value,10,n => Math.Clamp(value+n,15,120), next =>
        {
            if (workspace.Edit(Trial with { RecognitionLimit = next })) { RefreshPage(); CustomPage(); }
        }));
        Put(4,Caption("单击调整，返回保留试用值。不会改变采集和预览帧率。"));
    }

    private void PreviewRateClicked(object sender, RoutedEventArgs e) => PreviewRates();

    private void PreviewRates()
    {
        Layout(PreviewRates,Auto,Star,Auto,Auto);
        Header("预览刷新率");
        var grid = new UniformGrid { Rows = 2, Columns = 3 };
        foreach (int rate in new[] { 5,10,15,30,60,0 })
        {
            bool chosen = rate == 0 ? !Trial.Preview : Trial.Preview && rate == Trial.PreviewFps;
            var button = Command("PreviewOption",(chosen ? "✓  " : "") + (rate == 0 ? "关闭预览" : $"{rate} FPS"),() =>
            {
                hidden = false;
                previewPacer = new();
                ApplyPerformance(Trial with { Preview = rate != 0, PreviewFps = rate == 0 ? Trial.PreviewFps : rate });
            },true,chosen);
            button.CommandParameter = rate;
            grid.Children.Add(button);
        }
        Put(1,grid);
        Put(2,Caption("关闭预览不停止示例识别。最小化时暂停绘制，恢复时沿用原设置。"));
        Put(3,Caption("手动关闭的预览保持关闭。"));
    }

    private void PerformanceClicked(object sender, RoutedEventArgs e)
    {
        if (sender == PerformanceAdvanced) ProcessorPage();
        else { detailIndex = 0; ReadingsPage(); }
    }

    private void ProcessorPage()
    {
        Layout(ProcessorPage,Auto,Star,Star,Star,Star);
        Header("高级性能设置");
        Put(1, Line((Caption("处理器"),1),(Caption("CPU 优先",true),1),(Command("Gpu","GPU · 尚未接入",()=>{},false),1.6)));
        Put(2, Caption("示例不启动识别引擎，不随游戏负载切换处理器。"));
        Put(3, Line((Caption("CPU 线程数"),1),(Caption("默认策略",true),1),(Command("Threads","手动指定 · 暂不可用",()=>{},false),1.6)));
        Put(4, Caption("接入识别引擎后，才可确认是否支持手动指定线程数。"));
    }

    private void ReadingsPage()
    {
        Layout(ReadingsPage,Auto,Auto,Star,Auto);
        Header("详细性能数据 · 尚未实测");
        var tabs = new UniformGrid { Rows=1 };
        string[] groups = ["帧率与延迟","资源占用","稳定性"];
        for (int i=0;i<groups.Length;i++)
        {
            int index = i;
            tabs.Children.Add(Command("Group",groups[i],()=> { detailIndex=index; ReadingsPage(); },true,index==detailIndex));
        }
        Put(1,tabs);
        string[][] fields = [
            ["实际采集帧率","实际识别帧率","实际预览帧率","距上次有效信号","模型推理耗时","取帧后判定耗时","最长信号间隔","限帧等待时间"],
            ["CPU 占用","内存占用","GPU 占用","显存占用","识别处理器","实际线程数"],
            ["采集异常","异常丢帧","主动限帧跳过","处理积压跳过","过期信号","识别停滞","安全释放","当前异常"]
        ];
        var list = new UniformGrid { Columns = 2 };
        foreach (string label in fields[detailIndex])
        {
            var left = Caption(label);
            left.HorizontalAlignment = HorizontalAlignment.Left;
            var right = Caption(label == "实际预览帧率" ? PreviewReading : "未测");
            right.HorizontalAlignment = HorizontalAlignment.Right;
            list.Children.Add(new Border { Margin = new Thickness(3), Background = (Brush)FindResource("BackgroundRow"),
                Child = Line((left,2.3),(right,1)) });
        }
        Put(2,list);
        Put(3, Caption(detailIndex switch
        {
            0 => "取帧后判定耗时包含推理，不包含相机曝光和按键输出。",
            1 => "未测表示没有读数，不能当作零占用。",
            _ => "主动限帧与积压跳过分别统计，均不计作异常丢帧。"
        }));
    }
}
