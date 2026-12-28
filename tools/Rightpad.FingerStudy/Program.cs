using System.Windows;
using System.Windows.Controls;

namespace Rightpad.FingerStudy;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var app = new Application();
        if (args is ["--stick" or "--stick-comfort" or "--stick-short" or "--stick-four"
            or "--stick-personal" or "--stick-personal-b" or "--stick-personal-v2a" or "--stick-personal-v2a-order-a"])
        {
            var layout = args[0] switch
            {
                "--stick-personal-v2a-order-a" => StickLayout.PersonalV2AOrderA,
                "--stick-personal-v2a" => StickLayout.PersonalV2A,
                "--stick-personal-b" => StickLayout.PersonalB,
                "--stick-personal" => StickLayout.Personal,
                "--stick-four" => StickLayout.FourDirections,
                "--stick-short" => StickLayout.Short,
                "--stick-comfort" => StickLayout.Comfort,
                _ => StickLayout.Standard
            };
            var stick = new StickView(layout);
            var test = new Window
            {
                Title = stick.Title.Text + " · rightpad",
                Content = new Viewbox { Child = stick }, Background = stick.Background,
                Width = 1140, Height = 720, MinWidth = 780, MinHeight = 520,
                WindowState = WindowState.Maximized,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            test.Deactivated += (_, _) => stick.Stop("窗口失去焦点，已暂停。");
            test.Closing += (_, _) => stick.Stop("已关闭。");
            app.Run(test);
            return;
        }
        if (args is ["--targets" or "--targets-b" or "--targets-diagonal" or "--targets-distance" or "--targets-precision"])
        {
            var targets = new TargetView(args[0] switch
            {
                "--targets-precision" => TargetLayout.Precision,
                "--targets-distance" => TargetLayout.Distance,
                "--targets-diagonal" => TargetLayout.Diagonal,
                "--targets-b" => TargetLayout.Equal,
                _ => TargetLayout.Original
            });
            var study = new Window
            {
                Title = "日常鼠标移动测量 · rightpad", Content = targets,
                Width = 1120, Height = 760, MinWidth = 780, MinHeight = 560,
                WindowState = WindowState.Maximized,
                WindowStartupLocation = WindowStartupLocation.CenterScreen
            };
            study.Deactivated += (_, _) => targets.Stop("窗口失去焦点，已暂停。");
            study.Closing += (_, _) => targets.Stop("已关闭。");
            study.LocationChanged += (_, _) => targets.Stop("窗口位置变化，已暂停。");
            study.SizeChanged += (_, _) => targets.Stop("窗口大小变化，已暂停。");
            app.Run(study);
            return;
        }
        var view = new StudyView();
        var window = new Window
        {
            Title = "右手单指运动测量 · rightpad",
            Content = new Viewbox { Child = view },
            Background = view.Background,
            Width = 1138, Height = 715, MinWidth = 760, MinHeight = 485,
            WindowState = WindowState.Maximized,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        window.Deactivated += (_, _) => view.Stop("窗口已失去焦点，测量暂停。");
        window.Closing += (_, _) => view.Stop("已关闭。");
        app.Run(window);
    }
}
