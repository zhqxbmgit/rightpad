using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private bool smallTools;
    private bool PracticePanel => detailPage == DirectoryPage || detailPage == OutcomePage || detailPage == KeyPage;
    private Brush Ink(string key) => (Brush)FindResource(key);
    private static readonly string[] DemoNames =
    [
        "正常动作", "轻微动作", "短暂动作", "连续两次动作", "持续保持动作",
        "普通眨眼", "左眼闭合，右眼伴随", "右眼闭合，左眼伴随", "其他动作抢先", "两个动作同时达标"
    ];

    private void ArrangePractice(Size size, bool large)
    {
        bool tight = size.Width < 1080;
        smallTools = tight || size.Height < 615;
        bool low = size.Height < 575;
        bool top = Tools.Parent == Mast;
        if (top != smallTools)
        {
            ((Grid)Tools.Parent).Children.Remove(Tools);
            (smallTools ? Mast : LeftPane).Children.Add(Tools);
        }
        Grid.SetColumnSpan(Tools,smallTools ? 2 : 1);
        Tools.HorizontalAlignment = smallTools ? HorizontalAlignment.Right : HorizontalAlignment.Stretch;
        Tools.Width = smallTools ? (tight ? 342 : 410) : double.NaN;
        Tools.Height = smallTools ? 40 : 52;
        TextElement.SetFontSize(Tools,smallTools ? 16 : FontSize);
        CompactMore.Visibility = Show(smallTools);
        MoreColumn.Width = smallTools ? new GridLength(0) : Star;
        StrengthTab.Content = smallTools ? "强度" : "模拟强度";
        FaultTab.Content = smallTools ? "异常" : "异常模拟";
        Mast.Margin = smallTools ? new Thickness(8,2,8,1) : new Thickness(16,8,16,8);
        Grid.SetColumn(Indicators, smallTools ? 0 : 1);
        Grid.SetColumnSpan(Indicators, smallTools ? 2 : 1);
        Grid.SetRow(Indicators, smallTools ? 1 : 0);
        Wordmark.MinHeight = smallTools ? 40 : 0;
        TextElement.SetFontSize(Indicators,smallTools ? 16 : FontSize-2);
        TextElement.SetFontSize(Wordmark,smallTools ? 16 : FontSize);
        Brand.FontSize = smallTools ? 23 : FontSize+8;
        WarningBadge.Padding = smallTools ? new Thickness(6,3,6,3) : new Thickness(14,5,14,5);
        WarningBadge.Margin = new Thickness(smallTools ? 8 : 22,0,0,0);
        Footer.Margin = low ? new Thickness(6,5,6,5) : new Thickness(10);
        SignalHeading.Height = low ? 21 : large ? 35 : 27;
        TextElement.SetFontSize(SignalHeading,tight ? 15 : FontSize-3);
        NameColumn.Width = tight ? 94 : large ? 158 : 124;
        HistoryColumn.Width = tight ? 124 : large ? 202 : 160;
        SwitchColumn.Width = tight ? 90 : large ? 146 : 122;
        LiveColumn.Text = tight ? "当前" : "当前强度";
        HistoryColumn.Text = tight ? "最近结果 / 峰值" : "最近结果    ·    峰值";
        bool shortRows = low || size.Height is >= 715 and < 830;
        double available = (size.Width - Body.Margin.Left - Body.Margin.Right - Body.ColumnDefinitions[1].Width.Value)
            * .48 - NameColumn.Width - HistoryColumn.Width - SwitchColumn.Width;
        foreach (var row in rows)
            row.ArrangeReadout(tight,shortRows,available < 120,tight ? 17 : FontSize,
                NameColumn.Width,HistoryColumn.Width,SwitchColumn.Width);
        TextElement.SetFontSize(InputControls,tight ? 17 : FontSize);
        TextElement.SetFontSize(PracticeHint,tight ? 16 : FontSize-1);
        StatusBar.Height = low ? 30 : large ? 46 : 36;
        Summary.Height = low ? 50 : large ? 78 : 60;
        TextElement.SetFontSize(StatusBar,tight ? 16 : FontSize-1);
        TextElement.SetFontSize(Summary,tight ? 16 : FontSize);
        OutcomeDetail.FontSize = tight ? 16 : FontSize-2;
        Why.Width = tight ? 92 : large ? 154 : 122;
    }

    private void OnceClicked(object sender, RoutedEventArgs e) => StartDemo(DemoKind.Normal);
    private void MoreClicked(object sender, RoutedEventArgs e)
    {
        if (region != null || closed) return;
        bool open = detailPage == DirectoryPage;
        CloseDetail();
        if (!open) DirectoryPage();
    }

    private void StartDemo(DemoKind kind, bool fromDirectory = false)
    {
        if (closed || region != null || gesture != null || interruption != Interruption.None ||
            Session is not { } sim) return;
        var state = sim.Snapshot;
        // Opening the example directory may span an entire capture interval.
        // Admit one due, current observation before arming a new generated
        // source. No old candidate, hold or queued gesture may cross a gap.
        if (kind != DemoKind.Hold && state is { PracticeReady:true, Practice.Playing:null,
            Observation:{ } observation } && sim.Elapsed - observation.Frame.CapturedAt >= ExampleInterval)
        {
            SupplyPeriodicFrame();
            var fresh = sim.Snapshot;
            if (fresh.Version != state.Version || fresh.TargetRevision != state.TargetRevision ||
                fresh.Practice.Check?.Request != state.Practice.Check?.Request) return;
            state = fresh;
        }
        if (!sim.StartPractice(state.Version,state.TargetRevision,selected,kind,strengths[(int)selected],fromDirectory))
        {
            Refresh();
            return;
        }
        if (PracticePanel) CloseDetail();
        manual = true;
        if (kind == DemoKind.Hold)
        {
            gesture = selected;
            SendNow();
        }
        else Refresh();
    }

    private readonly Button[] demos = new Button[10];
    private TextBlock? directoryHint;
    private void DirectoryPage()
    {
        Layout(DirectoryPage,Auto,Auto,Auto,Star,Star,Star,Star,Star);
        Mark(MoreExamples,true);
        Mark(CompactMore,true);
        bool small = Surface.ActualWidth < 1080 || Surface.ActualHeight < 590;
        var back = Command("Back","‹ 返回",CloseDetail);
        back.Margin = new Thickness(2);
        var mode = Caption(joint ? "联合调试" : "单项调试");
        Put(0,Line((back,1.1),(Caption("更多示例",true),2),(mode,1.55)));
        directoryHint = Caption("");
        directoryHint.FontSize = small ? 16 : FontSize-2;
        directoryHint.Margin = new Thickness(2,small ? 1 : 10,2,small ? 1 : 10);
        Put(1,directoryHint);
        var title = Caption("模拟"+ActionTitleText);
        title.Foreground = new SolidColorBrush(Color.FromRgb(100,205,255));
        var peer = Caption("伴随与干扰模拟");
        title.FontWeight = peer.FontWeight = FontWeights.SemiBold;
        Put(2,Line((title,42),(peer,58)));
        for (int i=0; i<demos.Length; i++)
        {
            var kind = (DemoKind)i;
            var button = demos[i] = Command("Demo"+i,DemoNames[i],() => StartDemo(kind,true));
            button.Margin = new Thickness(small ? 2 : 4);
            button.MinHeight = small ? 36 : 48;
            button.FontSize = small ? 17 : FontSize;
            AutomationProperties.SetName(button,i < 5 ? ActionTitleText+"，"+DemoNames[i] : DemoNames[i]);
        }
        for (int i=0; i<5; i++)
            Put(i+3,Line((demos[i],42),(demos[i+5],58)));
        UpdateDirectory(Session?.Snapshot);
    }

    private bool CanTry(SimulationSnapshot? state) =>
        state is { PracticeReady:true, Practice.Playing:null } live && live.Practice.Check?.WaitingForRest != true && live[selected].TapUntil == null &&
        gesture == null && interruption == Interruption.None && region == null;

    private void UpdateDirectory(SimulationSnapshot? state)
    {
        if (directoryHint == null || detailPage != DirectoryPage) return;
        bool ready = CanTry(state);
        var plan = state?.Plan ?? (Trial.Plan with { Only = Only });
        bool first = DemoSource.Peer(plan,selected,false) != null;
        bool tie = DemoSource.Peer(plan,selected,true) != null;
        string hint = state is not { Active:true } ? "请先播放示例并确认目标" :
            !state.Value.Confirmed ? "请先确认示例目标" :
            state.Value.Mode != SimulationMode.Running ? "请先恢复模拟" :
            state.Value.Observation is { WholeCount: > 1 } ? CrowdHint :
            !ready ? "请先恢复自然，等待本次动作结束" :
            !joint ? "抢先和并列需联合调试并启用两项" :
            !first ? "请启用当前动作和另一项动作" :
            !tie ? "相反方向不能并列，请另启用一项" : "使用示例数据，无需本人做表情";
        directoryHint.Text = hint;
        for (int i=0; i<demos.Length; i++)
        {
            var b = demos[i];
            b.IsEnabled = ready && (i != 8 || first) && (i != 9 || tie);
            if (!b.IsEnabled && AutomationProperties.GetHelpText(b) != hint) AutomationProperties.SetHelpText(b,hint);
            if (b.IsEnabled && AutomationProperties.GetHelpText(b) != "") AutomationProperties.SetHelpText(b,"");
        }
    }

    private void DisplayPractice(SimulationSnapshot? state, PracticeConditions conditions)
    {
        if (state is { Practice.Playing:null, Facts.LastStop: StopReason.MouseTimeout or StopReason.LossTimeout
            or StopReason.Calibration or StopReason.TargetLost or StopReason.Fault }) gesture = null;
        var active = state?.Practice.Playing;
        bool holding = gesture != null;
        bool can = CanTry(state);
        Once.IsEnabled = Simulate.IsEnabled = can;
        bool choosing = Confirm.Visibility == Visibility.Visible;
        Once.Visibility = Show(!choosing);
        MoreExamples.Visibility = Show(!choosing && !smallTools);
        Simulate.Visibility = Show(!choosing && !holding);
        Relax.Visibility = Show(!choosing && holding);
        Relax.IsEnabled = holding && !choosing && state is { Active:true, Confirmed:true } &&
            interruption == Interruption.None && active is null or { Kind:DemoKind.Hold };
        Relax.Tag = Relax.IsEnabled ? "primary" : null;
        Once.Tag = can ? "primary" : null;
        Play.Tag = state is {Active:true} ? null : "primary";
        Confirm.Tag = Confirm.IsEnabled ? "primary" : null;
        MoreExamples.IsEnabled = CompactMore.IsEnabled = region == null && active == null && !holding;
        if (active != null && state is { Mode:SimulationMode.Running, Observation: { } observation }
            && RunState.Text is not ("已单击" or "未启用"))
        {
            var signals = observation.Signals;
            RunState.Text = signals == FaceSignals.Natural ? "面部已放松" :
                active.Kind == DemoKind.Blink ? "普通眨眼" :
                active.Other is { } peer && signals[peer] > 0 ?
                    signals[active.Action] > 0 ? "多项动作中" : Names[(int)peer]+"中" :
                Names[(int)active.Action]+"中";
        }
        if (active == null && state is { Confirmed:true,Mode:SimulationMode.Running } live &&
            interruption == Interruption.None && live.Practice.Notice is { } notice)
            RunState.Text = notice.StartsWith("试用保留") ? "复测中断 · 试用保留" :
                notice.StartsWith("已撤销") && notice.Length > 13 ? "已撤销 · 请重新检查" : notice;
        if (state?.Practice.Check?.Trial is { Replay:true }) RunState.Text = "正在复测";
        DescribeKeys(state);
        DisplayCheck(state,conditions);
        UpdateOutcome(state,conditions);
        if (detailPage == KeyPage) UpdateKeyPage(state);
        UpdateDirectory(state);
    }

    private string? measuredKeys;
    private double measuredSize, measuredWidth;
    private void DescribeKeys(SimulationSnapshot? state)
    {
        bool held = state?.Held == true;
        Keys.Foreground = held ? Ink("Amber") : Foreground;
        KeyList.IsEnabled = held && region == null;
        if (!held)
        {
            if (AutomationProperties.GetName(KeyList) != Keys.Text) AutomationProperties.SetName(KeyList,Keys.Text);
            return;
        }
        string text = "";
        bool allPad = true;
        for (int i=0; i<5; i++)
        {
            var action = (FaceAction)i;
            var live = state!.Value;
            if (live[action].ActiveBinding is not { } binding) continue;
            bool locked = live.Plan[action].Mode == TriggerMode.Toggle;
            allPad &= binding.Kind == BindingKind.Xbox;
            string label = KeyDirectory.Full(binding);
            if (text != "") text += "   ";
            text += label + (locked ? " 已锁定" : " 已按下");
        }
        if (currentPage == CameraTab && !text.Contains("按下")) text = "按下并锁定 · " + text;
        if (AutomationProperties.GetName(KeyList) != text) AutomationProperties.SetName(KeyList,text);
        // Share the device prefix only for a homogeneous set. Keep full accessible names.
        if (allPad && Surface.ActualWidth < 1080) text = text.Replace("   Xbox ","  ");
        var room = Math.Max(195,Surface.ActualWidth*.46 - 190);
        if (measuredKeys != text || measuredSize != Keys.FontSize)
        {
            measuredKeys = text;
            measuredSize = Keys.FontSize;
            measuredWidth = new FormattedText(text,System.Globalization.CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,new Typeface(Keys.FontFamily,Keys.FontStyle,Keys.FontWeight,Keys.FontStretch),
                Keys.FontSize,Keys.Foreground,VisualTreeHelper.GetDpi(this).PixelsPerDip).Width;
        }
        Keys.Text = measuredWidth <= room ? text+" ›" : "查看全部按键 ›";
    }

    private readonly TextBlock[] keyLines = new TextBlock[5];
    private void KeysClicked(object sender, RoutedEventArgs e)
    {
        CloseDetail();
        KeyPage();
    }
    private void KeyPage()
    {
        Layout(KeyPage,Auto,Star,Star,Star,Star,Star);
        Header("当前模拟键");
        for (int i=0; i<5; i++) Put(i+1,keyLines[i]=Caption(""));
        UpdateKeyPage(Session?.Snapshot);
    }
    private void UpdateKeyPage(SimulationSnapshot? state)
    {
        for (int i=0; i<5; i++)
        {
            var action = (FaceAction)i;
            var key = state?[action].ActiveBinding;
            keyLines[i].Foreground = Ink(key == null ? "Muted" : "Amber");
            keyLines[i].Text = Names[i]+"   "+(key == null ? "—" : KeyDirectory.Full(key)+
                (state!.Value.Plan[action].Mode == TriggerMode.Toggle ? " 已锁定" : " 已按下"));
        }
    }

}
