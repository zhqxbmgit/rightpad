using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.EyeActions;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal sealed partial class PairWindow
{
    private readonly StackPanel area=new(){ Margin=new Thickness(36,25,36,20) };
    private Window? window;
    private Run? current;
    private bool closing,used;
    private int generation;
    private TextBlock? timer;
    private static SolidColorBrush Color(string value)=>new((Color)ColorConverter.ConvertFromString(value));
    private void Line(string value,int size,string color,int margin)
    {
        area.Children.Add(new TextBlock { Text=value,FontSize=size,Foreground=Color(color),
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,margin),
            FontWeight=size>24 ? FontWeights.SemiBold:FontWeights.Normal });
    }
    private Button Action(string caption,string fill,Action act)
    {
        var b=new Button { Content=caption,Background=Color(fill),Foreground=Color("#0B1926"),
            FontSize=21,FontWeight=FontWeights.SemiBold,Height=66,BorderThickness=new Thickness(0),
            Margin=new Thickness(0,0,0,10),Focusable=false };
        var stamp=generation;
        b.Click+=(_,_)=>{ if (!closing && stamp==generation) act(); };
        area.Children.Add(b);
        return b;
    }
    private void Page(string title,string text,string note,string? label=null,Action? act=null)
    {
        if(closing) return;
        generation++;
        area.Children.Clear();
        Line("TCN 轻闭方案 B     /     后台验证     ·     CPU     ·     不留图     ·     不接键",17,"#8DCBFF",20);
        Line(title,30,"#F3F8FC",14);
        timer=(TextBlock)area.Children[1];
        Line(text,21,"#D0E4F4",14);
        Line(note,18,"#B4CADB",22);
        if(act!=null) Action(label!,"#66E2BF",act);
        Action(current!=null?"停止并关闭":"仅关闭","#FFAD9F",()=>window?.Close());
    }
    private int left=-1;
    private bool waiting;
    private void Welcome()=>Page($"后台运行 {BackgroundClock.Minutes} 分钟",
        "点开始后只读加载当前轻闭方案 B，开启 Tail 2S。准备和预热后自动计时，到点关闭摄像头。",
        "可以最小化，不用刻意做动作。准备时等待确认满 2.5 秒，或计时中连续 2.5 秒没有有效判定，都会提前结束。",
        $"开始 {BackgroundClock.Minutes} 分钟后台验证",Begin);

    private void Running(bool pending,VersionTag? version)
    {
        waiting=pending;
        if(pending)
        {
            Page("等待确认",
                version==null?"双眼暂时不可用，模拟按键已松开。请自然看向屏幕。":"已重新找到稳定目标。请确认是你本人，再继续识别。",
                left<0?"确认前不触发动作。准备时等待确认满 2.5 秒会自动结束，不用赶着点。":
                    "等待期间不触发动作。连续 2.5 秒没有有效判定会自动结束，不用赶着点。",
                version==null?null:"确认当前目标",version==null?null:()=>current?.Confirm(version.Value));
        }
        else Page("正在准备摄像头和轻闭方案 B",
            "照常使用电脑即可，切换窗口不影响计时。可以从任务栏回到这里查看进度。",
            "结束时会自动关闭摄像头。锁屏或提前关闭将停止本轮，不交回残段。");
        if(left>=0) Remaining(left);
    }

    private void Remaining(int seconds)
    {
        if(closing) return;
        left=seconds;
        string state=waiting?"等待确认":"后台识别中";
        timer!.Text=seconds>0?$"{state}　还剩 {seconds/60:00} 分 {seconds%60:00} 秒":"正在结束并关闭摄像头";
        if(window!=null) window.Title=seconds>0?$"{state} · 剩余 {seconds/60:00}:{seconds%60:00}":"后台验证 · 正在结束";
    }
    private void Problem(string stage)=>Page("本轮已中断，未生成完整结果",stage switch {
        "desktop"=>"桌面暂时不可用或已锁屏。",
        "model"=>"无法只读加载轻闭方案 B，未切换模型。",
        "locator"=>"CPU 定位程序未能正常启动。",
        "camera"=>"未及时取得指定摄像头画面。",
        "eyes"=>"准备期间没有及时取得稳定判定。",
        "watch"=>"识别、摄像头或面板未能持续响应。",
        "sampling"=>"未获得完整的资源记录。",
        "counts"=>"帧数、动作或资源记录核对未通过。",
        "releasing" or "captureEnd" or "locatorEnd"=>"未获得完整的退出确认。",
        _=>"采集、识别或计时过程出现中断。"
    },"本轮不会自动重试。请关闭面板，助手会核对停止情况。");

    private void HandBack(string summary)
    {
        if(window==null || !Claimed || closing) return;
        Console.WriteLine(summary);
        window.Close();
    }
    private void Interrupted(Incomplete interruption)
    {
        var stop=interruption.Stop;
        var why=stop.Kind switch {
            "Setup"=>"准备时等待确认已达 2.5 秒",
            "Gap"=>"连续 2.5 秒没有有效判定",
            _=>"一个时段的有效判定不足"
        };
        Page("本轮提前结束，摄像头已关闭",
            $"已计时 {stop.Elapsed/60_000_000} 分 {stop.Elapsed/1_000_000%60} 秒。{why}，无法完成连续性验证。模拟按键已松开。",
            "不用继续等待，也不会自动重试。点绿色按钮交回中断原因和已有统计，不含画面。",
            "交给助手并关闭",()=>HandBack(interruption.Summary()));
    }

    private void Result(Report r)
    {
        var u=r.Usage;
        var l=r.LeftEye;
        var b=r.RightEye;
        Page($"{r.Seconds/60} 分钟已结束，摄像头已关闭",
            $"有效判定　{r.Hz:F1} 次/秒　　 CPU 平均　{u.AverageLogicalCores:F2} 个逻辑核\n"+
            $"私有内存　{u.PrivateStartMiB:F0} → {u.PrivateEndMiB:F0} MiB　　句柄　{u.HandlesStart} → {u.HandlesEnd}\n"+
            $"亮灯 / 模拟单击　　左眼 {l.Lights} / {l.Clicks}　　 右眼 {b.Lights} / {b.Clicks}",
            (r.Advice switch {
                "Coverage"=>"识别有空档或部分时段覆盖不足。",
                "Review"=>"速度或资源有变化，建议查看分段统计。",
                "Actions"=>"部分亮灯与模拟动作未对应。",
                _=>"双眼动作已释放。"
            })+"点绿色按钮才会交回识别、耗时、资源和模拟动作汇总。",
            "交给助手并关闭",()=>HandBack(r.Summary()));
    }

    private async void Begin()
    {
        if(used || closing || window==null) return;
        used=true;
        current=new();
        Running(false,null);
        try {
            var report=await current.Start(Remaining,Running);
            if(!closing) {
                current=null;
                window.Title="后台验证 · 已结束";
                Result(report);
            }
        }
        catch(Incomplete interruption) {
            if(!closing) {
                current=null;
                window.Title="后台验证 · 已提前结束";
                Interrupted(interruption);
            }
        }
        catch {
            string why=current?.Diagnostic??"closing";
            Console.WriteLine("STOP "+why);
            if(!closing) {
                current=null;
                window.Title="后台验证 · 已中断";
                Problem(why);
            }
        }
        finally {
            current=null;
            if(closing) window.Close();
        }
    }
    private int Show()
    {
        window=new Window { Title=$"面部辅助输入 · {BackgroundClock.Minutes} 分钟后台验证",Width=800,Height=550,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Color("#0B1926"),
            FontFamily=new FontFamily("Microsoft YaHei UI"),Content=new ScrollViewer {
                Content=area,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }};
        window.Closing+=(_,e)=>{
            closing=true;
            if(current!=null) {
                e.Cancel=true;
                current.Stop();
                area.IsEnabled=false;
                timer!.Text="正在停止，请稍候";
            }
        };
        window.ContentRendered+=(_,_)=>Console.WriteLine("READY panel=idle");
        Welcome();
        window.ShowDialog();
        Console.WriteLine("CLOSED");
        return 0;
    }
#if TCN_GAME_FIXTURE
    private void Snap(string path)
    {
        var root=new Border { Width=780,Height=512,Background=Color("#0B1926"),Child=area };
        root.Measure(new Size(780,512));root.Arrange(new Rect(0,0,780,512));root.UpdateLayout();
        Require(PresentationSource.FromVisual(root)==null && area.Children.OfType<Button>().All(b=>
            b.ActualHeight>=64 && b.TranslatePoint(new Point(0,66),root).Y<=512),"Layout");
        var bitmap=new RenderTargetBitmap(780,512,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=new FileStream(path,FileMode.CreateNew);
        png.Save(stream);
        root.Child=null;
    }
#endif
    private static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string Root=Directory.GetParent(Here)!.Parent!.FullName;
    internal static readonly string Scratch=Path.Combine(Root,"scratch");
    internal static bool Claimed {get; private set;}
    [STAThread]
    private static int Main(string[] args)
    {
        if (!Regex.IsMatch(Root,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z") ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" || !Environment.Is64BitProcess ||
            !Console.IsOutputRedirected || !Console.IsErrorRedirected) return 64;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        var evidence=Path.Combine(Root,"evidence");
        foreach (var path in new[]{Here,Scratch,evidence})
            for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)
                if(!dir.Exists || dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) return 64;
#if TCN_GAME_FIXTURE
#if TCN_SHORT
        if (args is not ["--verify" or "--stop" or "--watch" or "--cutoff" or "--setup"] ||
#else
        if (args is not ["--verify" or "--stop" or "--watch" or "--probe" or "--study" or "--cutoff" or "--setup"] ||
#endif
            Here!=Path.Combine(Root,"candidate","check") ||
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            File.Exists(Path.Combine(Here,"TinyVideo.exe"))) return 64;
        new PairWindow().Verify(evidence,args[0]);
        return 0;
#else
        if(args is not ["--panel"] || Here!=Path.Combine(Root,"candidate","once") ||
            !Environment.UserInteractive || !Desktop.Available() ||
            Environment.GetEnvironmentVariable("RIGHTPAD_ENDURANCE_ONCE")!=BackgroundClock.Grant ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",@"\A[A-Za-z0-9&_%.-]+\z") ||
            !File.Exists(Path.Combine(Here,"TinyVideo.exe")) || !File.Exists(Path.Combine(Here,"locator.py"))) return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_ENDURANCE_ONCE",null);
        using var exclusive=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
        try { if(!exclusive.WaitOne(0)) return 65; } catch (AbandonedMutexException) {}
        try {
            using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
            Claimed=true;
            return new PairWindow().Show();
        }
        finally { Claimed=false; exclusive.ReleaseMutex(); }
#endif
    }
}
