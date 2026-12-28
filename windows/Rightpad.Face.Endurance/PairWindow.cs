using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal sealed class PairWindow
{
    private readonly StackPanel area=new(){ Margin=new Thickness(36,25,36,20) };
    private Window? window;
    private Session? current;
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
        Line("面部辅助输入     /     后台验证     ·     CPU     ·     不留图     ·     不接键",17,"#8DCBFF",20);
        Line(title,30,"#F3F8FC",14);
        timer=(TextBlock)area.Children[1];
        Line(text,21,"#D0E4F4",14);
        Line(note,18,"#B4CADB",22);
        if(act!=null) Action(label!,"#66E2BF",act);
        Action(current!=null?"停止并关闭":"仅关闭","#FFAD9F",()=>window?.Close());
    }
    private void Welcome()=>Page("后台运行 30 分钟",
        "点击开始后才会打开 Tail 2S，只读使用旧 B。准备好后自动计时，到点自动关闭摄像头。",
        "照常使用电脑即可。可以最小化，不用开游戏或刻意眨眼。结束后由你决定是否交回统计。",
        "开始 30 分钟后台验证",Run);
    private void Running()=>Page("正在准备摄像头和旧 B",
        "请照常使用电脑，切换窗口不影响计时。可以从任务栏回到这里查看进度。",
        "结束后自动关闭摄像头。锁屏、控制连接异常或点击下方按钮都会提前停止，本轮不再重启。");
    private void Remaining(int seconds)
    {
        if(closing) return;
        timer!.Text=seconds>0 ? $"后台识别中　还剩 {seconds/60:00} 分 {seconds%60:00} 秒" : "计时结束，正在关闭摄像头";
        if(window!=null) window.Title=seconds>0 ? $"后台验证 · 剩余 {seconds/60:00}:{seconds%60:00}" : "后台验证 · 正在结束";
    }
    private void Problem(string stage)=>Page("本轮已中断，未生成结果",stage switch {
        "desktop" => "桌面暂时不可用或已锁屏。",
        "control" => "无法持续确认小米连接和鼠标输出正常。",
        "model" => "无法只读加载原来的旧 B，未切换模型。",
        "locator" => "CPU 定位程序未能正常启动。",
        "camera" => "没有及时取得指定摄像头的画面。",
        "eyes" => "准备时没有及时获得可用的双眼画面。",
        "watch" => "长时间没有新画面，或面板未能及时响应。",
        "releasing" => "没有获得完整的退出确认或运行统计。",
        _ => "采集、识别或计时过程出现中断。"
    },"本次不会自动重试。请直接关闭，助手会检查停止情况。");
    private void Result(Report r)
    {
        var u=r.Data;
        Page("30 分钟已结束，摄像头已关闭",
            $"有效识别　每秒 {r.Hz:F1} 次　　 CPU 平均　{u.AverageLogicalCores:F2} 个逻辑核\n"+
            $"合计私有内存　{u.PrivateStartMiB:F0} → {u.PrivateEndMiB:F0} MiB　　峰值 {u.PrivatePeakMiB:F0} MiB",
            (r.Advice switch {
                "Coverage"=>"部分时段可用画面较少，需结合实际情况判断。",
                "Review"=>"运行速度或资源占用有变化，建议查看分段数据。",
                _=>"已完成连续运行。有效识别次数不能代表动作准确率。"
            })+" 只有点击绿色按钮才会交回速度、耗时和资源汇总。",
            "交给助手并关闭",()=>{
                if(window==null || !Claimed) return;
                Console.WriteLine(r.Summary());
                window.Close();
            });
    }
    private async void Run()
    {
        if(used || closing || window==null) return;
        used=true;
        current=new(false);
        Running();
        try {
            var report=await current.Run(Remaining);
            if(!closing) {
                current=null;
                window.Title="后台验证 · 已结束";
                Result(report);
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
        window=new Window { Title="面部辅助输入 · 30 分钟后台验证",Width=800,Height=550,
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
    private static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string Root=Directory.GetParent(Here)!.Parent!.FullName;
    internal static readonly string Scratch=Path.Combine(Root,"scratch");
    internal static bool Claimed {get; private set;}
    private static Report Virtual()
    {
        const long begin=4_000_000, mb=1048576;
        var interval=new Slice(Mode.On,default,0,begin,begin+Session.Length);
        var observations=new Coverage(interval);
        using var data=new Resources(interval,null);
        for(int i=0;i<=1800;i++) {
            long at=begin+i*1_000_000L;
            data.Add(new(at,new(i*10_000_000L,200*mb,210*mb,200),
                new(2L*i*10_000_000,150*mb+i/300*mb,160*mb,130),null));
            if(i==1800) break;
            for(int j=0;j<40;j++) {
                long n=40*i+j+1;
                long now=at+j*25_000+20_000;
                long arrival=now-(n==101 ? 110_000 : 20_000);
                observations.Add(new(1,n,arrival,n,0),now,i<500 || i>=510);
            }
        }
        observations.Add(new(1,72001,interval.Until-10,72001,0),interval.Until,true);
        var report=observations.Finish(data.Summary());
        Require(report.Processed.Sum()==72000 && report.Usable.Sum()==71599 &&
            report.Usable[1]==11600 && report.Pauses==0 && report.Stale==1 && report.Age==20 &&
            report.Data is { AverageLogicalCores:3,SecondHalfDeltaMiB:3,Progress.Length:30 } &&
            report.Summary().Contains("checkpoints=351.0,352.0,353.0,354.0,355.0,356.0") &&
            report.Advice=="Complete" &&
            (report with {Usable=new long[6]}).Advice=="Coverage" &&
            (report with {Data=report.Data with {HandlesEnd=900}}).Advice=="Review","Timing or summary");
        Console.WriteLine("VIRTUAL "+report.Summary());
        return report;
    }
    private static async Task Exercise(byte[] drawing)
    {
        var test=new Session(true);
        var ticks=new List<int>();
        var report=await test.Run(ticks.Add,drawing);
        Require(ticks.SequenceEqual(Enumerable.Range(0,61).Reverse()) && report.Seconds==60 &&
            report.Usable.All(n=>n>0) && report.Data.LocatorCpuMs>0 &&
            report.Data.Samples==61 && !Vision.Granted,"Drawing run");
        Console.WriteLine("DRAWING "+report.Summary());
        bool refused=false;
        try { await test.Run(_=>{},drawing); } catch(InvalidDataException) { refused=true; }
        Require(refused,"Second start");
        foreach(bool stall in new[]{false,true}) {
            var shortRun=new Session(true);
            bool halted=false;
            try {
                await shortRun.Run(left=>{
                    if(left!=60) return;
                    if(stall) Thread.Sleep(850);
                    else shortRun.Stop();
                },drawing);
            }
            catch(InvalidDataException) { halted=shortRun.Diagnostic==(stall?"watch":"cancelled"); }
            Require(halted,"Expected interruption");
        }
    }
    private void Verify(string folder)
    {
        void Shot(string name)=>Snap(Path.Combine(folder,name+".png"));
        Welcome(); Shot("01-ready");
        current=new(true);
        Running(); Remaining(1800); Shot("02-active");
        current=null;
        Problem("control"); Shot("03-stop");
        Result(Virtual()); Shot("04-result");
        Protection.Test();
        PersonalFit.CurrentB.Test();
        Require(!Vision.Granted && !Claimed && Camera.Program.TailCaptureLimit==1850,"Gate");
        byte[] drawing=Demonstration.DrawnFace.Create(Scratch);
        try { Task.Run(()=>Exercise(drawing)).GetAwaiter().GetResult(); }
        finally { Array.Clear(drawing); }
        Console.WriteLine("PASS virtual 1800s, drawing 60s, no reentry, early stop, heartbeat loss, clean exits");
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (!Regex.IsMatch(Root,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-endurance-r[1-9][0-9]*\z") ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" || !Environment.Is64BitProcess) return 64;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        var evidence=Path.Combine(Root,"evidence");
        bool once=Here==Path.Combine(Root,"candidate","once");
        bool fixture=Here==Path.Combine(Root,"candidate","check");
        bool camera=File.Exists(Path.Combine(Here,"TinyVideo.exe"));
        if(args is ["--verify"] && fixture && !camera && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE"))) {
            new PairWindow().Verify(evidence);
            return 0;
        }
        if(args is ["--control"] && fixture && !camera) {
            if(!Desktop.Available()) return 66;
            var guard=new Protection(false);
            guard.Poll(true);
            Thread.Sleep(1100);
            guard.Poll(true);
            Console.WriteLine("PASS receiver read-only control guard");
            return 0;
        }
        if (args is not ["--panel"] || !once || !camera || !Environment.UserInteractive ||
            !Console.IsOutputRedirected || Environment.GetEnvironmentVariable("RIGHTPAD_ENDURANCE_ONCE")!="ENDURANCE" ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",@"\A[A-Za-z0-9&_%.-]+\z") ||
            !Desktop.Available() || File.Exists(Path.Combine(Here,"synthetic.onnx"))) return 64;
        using var exclusive=new Mutex(false,@"Global\Rightpad.EyeModels.v1");
        try { if(!exclusive.WaitOne(0)) return 65; } catch (AbandonedMutexException) {}
        try {
            using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
            Claimed=true;
            return new PairWindow().Show();
        } finally { exclusive.ReleaseMutex(); }
    }
}
