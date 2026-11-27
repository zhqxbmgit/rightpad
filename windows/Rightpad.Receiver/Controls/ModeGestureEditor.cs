using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;

namespace Rightpad.Receiver;

internal sealed class ModeGestureEditor : Grid
{
    private readonly ModeSettingsViewModel model;
    private readonly Func<ModeGeometry?> capture;
    private readonly Canvas preview = new() { Width = 144, Height = 280, Background = Brushes.Black, ClipToBounds = true };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new(0,6,0,0) };
    private readonly ModeActionPicker[] actions = new ModeActionPicker[3];
    private readonly TextBlock[] widths = new TextBlock[2];
    private readonly Button[] decrease = new Button[2], increase = new Button[2];

    internal ModeGestureEditor(ModeSettingsViewModel model, Func<ModeGeometry?> capture)
    {
        this.model = model;
        this.capture = capture;
        ColumnDefinitions.Add(new() { Width = new(168) });
        ColumnDefinitions.Add(new());
        var image = new StackPanel { Margin = new(0,0,14,0) };
        image.Children.Add(preview);
        image.Children.Add(status);
        var refresh = new Button { Content = "刷新手机布局", Margin = new(0,7,0,0) };
        refresh.Click += (_, _) => Refresh();
        image.Children.Add(refresh);
        Children.Add(image);
        var settings = new StackPanel();
        SetColumn(settings,1);
        Children.Add(settings);
        string[] names = ["原地", "一档", "二档"];
        for (int i = 0; i < names.Length; i++)
        {
            int entry = i;
            var picker = new ModeActionPicker(names[i], mouse: true, menu: i == 2);
            AutomationProperties.SetAutomationId(picker, "ModeGestureEntry" + i);
            picker.Chosen += action => model.GestureAction(entry, action.Kind, action.Key, action.Menu);
            actions[i] = picker;
            settings.Children.Add(new TextBlock { Text = names[i] + "动作", Margin = new(0,5,0,3) });
            settings.Children.Add(picker);
        }
        for (int i = 0; i < 2; i++)
        {
            int entry = i;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0,8,0,0) };
            row.Children.Add(new TextBlock { Text = names[i+1] + "宽度", Width = 85 });
            Button Step(string text, int step)
            {
                var button = new Button { Content = text, Width = 40, Height = 34 };
                AutomationProperties.SetName(button, names[entry+1] + (step < 0 ? "减小宽度" : "增大宽度"));
                button.Click += (_, _) => model.Width(entry, step);
                return button;
            }
            widths[i] = new TextBlock { Width = 68, TextAlignment = TextAlignment.Center };
            row.Children.Add(decrease[i] = Step("−", -1));
            row.Children.Add(widths[i]);
            row.Children.Add(increase[i] = Step("+", 1));
            settings.Children.Add(row);
        }
        settings.Children.Add(new TextBlock { Text = "从 Mode 内落指，向右滑入一档或二档，抬指时执行。离开整个区域会取消本次动作。", TextWrapping = TextWrapping.Wrap, Margin = new(0,8,0,0) });
        Refresh();
    }

    internal void Refresh()
    {
        var g = model.Draft.Gesture;
        for (int i = 0; i < actions.Length; i++) actions[i].ShowAction(g[i]);
        for (int i = 0; i < widths.Length; i++)
        {
            double width = i == 0 ? g.FirstWidthDp : g.SecondWidthDp;
            widths[i].Text = $"{width:0.#} dp";
            decrease[i].IsEnabled = width > 1;
            increase[i].IsEnabled = width < 50;
        }
        preview.Children.Clear();
        var geometry=capture();
        if(geometry is null) {status.Text="手机布局／输入坐标空间未同步，暂时无法预览或保存此用途。";return;}
        double scale=Math.Min(144d/geometry.Width,280d/geometry.Height);
        preview.Width=geometry.Width*scale;preview.Height=geometry.Height*scale;
        void Rect(double x,double y,double w,double h,Brush fill,Brush stroke,double thickness=1) {
            var r=new System.Windows.Shapes.Rectangle {Width=w*scale,Height=h*scale,Fill=fill,Stroke=stroke,StrokeThickness=thickness};
            Canvas.SetLeft(r,x*scale);Canvas.SetTop(r,y*scale);preview.Children.Add(r);
        }
        Rect(geometry.Left,geometry.Top,geometry.Right-geometry.Left,geometry.Bottom-geometry.Top,Brushes.Transparent,Brushes.Gray);
        var m=geometry.Mode;double first=(float)g.FirstWidthDp*geometry.Density,second=(float)g.SecondWidthDp*geometry.Density;
        Rect(m.X,m.Y,m.Width,m.Height,Brushes.DarkGreen,Brushes.White);
        Rect(m.X+m.Width,m.Y,first,m.Height,Brushes.SteelBlue,Brushes.White);
        Rect(m.X+m.Width+first,m.Y,second,m.Height,Brushes.DarkOrange,Brushes.White);
        status.Text=(geometry.Error(g)??"完整三区域位于手机可用输入范围内")+$"\nView {geometry.Width}×{geometry.Height} · density {geometry.Density:0.###}\nMode X {m.X} / Y {m.Y} / 宽 {m.Width} / 高 {m.Height}\n布局身份 {geometry.Identity}";
    }
}
