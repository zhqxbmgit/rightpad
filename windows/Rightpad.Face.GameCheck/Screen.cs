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

internal sealed class Screen
{
    private readonly StackPanel area=new(){ Margin=new Thickness(36,25,36,20) };
    private Window? window;
    private Controller? controller;
    private bool closing,used;
    private int generation;
    private Button? primary;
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
        if (closing) return;
        generation++;
        area.Children.Clear();
        Line("赛博朋克 2077     /     仅游戏端检查     ·     不取景     ·     不接键",17,"#8DCBFF",18);
        Line(title,30,"#F3F8FC",14);
        Line(text,21,"#C6DEEF",12);
        Line(note,18,"#B4CADB",20);
        primary=act==null ? null : Action(label!,"#66E2BF",act);
        Action(controller!=null?"停止并关闭":"仅关闭","#FFAD9F",()=>window?.Close());
    }
    private void Welcome() => Page("游戏可以保持暂停，先验证逐帧权限",
        "点击后请在 Windows 提示中核对 FrameAccess.exe。确认后会自动检查停止保护和测试窗口的 120 次提交。",
        "提示可能切到安全桌面。只有能在安全桌面确认或取消时才点击。不会改系统设置。",
        "申请本次权限并检查",Authorize);
    private void Ready(string? message=null) => Page(message??"预检通过，请把游戏停在暂停菜单",
        "点开始后有 3 分钟切回游戏。回到游戏前台才开始倒数 30 秒，这时从菜单继续。随后自动预热 1 秒、检查 10 秒。",
        "游戏里不显示倒计时。保持游戏在前台约 45 秒即可。即使仍在菜单也会检查，只验证逐帧时间。",
        "开始一次检查",Run);
    private void Wait(string title)=>Page(title,"请保留此窗口。检查结束会自动停止，不会切换窗口。",
        "游戏里不显示倒计时。回到游戏后有 30 秒继续，保持前台约 45 秒即可。需提前停止时，打开菜单后点到游戏外。");
    private void Problem(string title,string reason)=>Page(title,reason,
        "本次不会自动重试。无需为此更改游戏设置或日常输入。");
    private int Finish()
    {
        controller?.Dispose();
        int exit=controller?.ExitCode??-1;
        controller=null;
        return exit;
    }
    private async void Authorize()
    {
        if (used || window==null) return;
        used=true;
        Wait("等待 Windows 确认");
        try {
            controller=new(false);
            await controller.Prepare(Wait);
            if (closing) return;
            Console.WriteLine("READY guard=closed frames=120");
            Ready();
            var current=controller;
            while(!closing && controller==current && current.Available)
                await Task.Delay(1000);
            if (!closing && controller==current && primary!=null && !current.Available && !playing) {
                int exit=Finish();
                Console.WriteLine($"STOP ready {exit}");
                Problem("准备已结束","本次助手已退出，没有开始游戏检查。");
            }
        }
        catch (Exception e) {
            int exit=Finish();
            if (!closing) {
                Console.WriteLine($"BLOCK preflight {exit}");
                Problem("预检未通过，未开始游戏检查",e is System.ComponentModel.Win32Exception { NativeErrorCode:1223 }
                    ? "Windows 权限请求已取消。":"没有确认逐帧时间或停止保护，未开始读取游戏。");
            }
        }
    }
    private bool playing;
    private static string Reason(string stage,int code)=>code switch {
        28 => "无法确认所选游戏进程或本次会话。",
        29 => "等待 3 分钟后，仍未检测到选定的游戏窗口回到前台。",
        31 => "等待或倒计时期间，游戏窗口已变化、最小化或离开前台。",
        33 => "倒计时已完成，启动逐帧追踪或确认目标时失败。",
        34 => "逐帧检查超过了时间限制。",
        35 => "游戏窗口在检查期间离开前台，或无法再次核实窗口身份。",
        30 or 32 or 36 => "检查程序没有及时收到对方的信号。",
        37 or 47 => "追踪停止或读取结束时没有获得完整确认。",
        38 => "未收到可用的游戏提交时间，或传送未完成。",
        40 or 41 => "逐帧事件没有按顺序配对，或出现了重叠提交。",
        42 => "存在提交失败、重新开始或超出记录上限的情况。",
        43 => "出现多条提交流，无法安全地分辨主画面。",
        44 => "提交标志或同步设置在检查期间发生变化。",
        45 => "逐帧事件无法解析、发生丢失或读取中断。",
        _ when stage=="released" => "已停止追踪，但逐帧数据未完整覆盖 10 秒。",
        _ when stage=="drain" => "正在核对提交时间时发现数据不完整。",
        _ when stage=="armed" => "等待游戏回到前台时中断。",
        _ when stage=="front" => "回到游戏后，倒计时或启动检查时中断。",
        _ => "无法确认目标窗口或取得完整的逐帧时间。"
    };
    private async void Run()
    {
        if (window==null || playing || controller==null) return;
        playing=true;
        try {
            Wait("请切回游戏，再从菜单继续");
            var result=await controller.Play(Wait);
            if (closing) return;
            if (result==null && controller.Available) {Ready("还没找到唯一的游戏窗口");return;}
            Require(result!=null,"Invalid result");
            bool signal=controller.SawTransition;
            Finish();
            Done(result!,signal);
        }
        catch {
            if (closing) return;
            string stage=controller?.Stage??"select";
            int exit=Finish();
            Console.WriteLine($"STOP {stage} {exit}");
            Problem("本次检查已中断",Reason(stage,exit)+$"  诊断码 {stage} / {exit}");
        }
        finally { playing=false; }
    }
    private void Done(Pacing data,bool signal)
    {
        Page("检查完成，已停止逐帧追踪",
            $"前台窗口 10 秒内取得 {data.Intervals} 个提交间隔。平均每秒 {data.Fps:F1} 次，P99 为 {data.P99Ms:F2} 毫秒。",
            (signal?"观察到疑似离开菜单的光标变化。":"未从光标确认是否离开菜单。")+
            "只验证提交时间，不作游玩或识别负载评分。点击下方按钮才交回汇总。",
            "交给助手并关闭",()=>{
                Console.WriteLine(FormattableString.Invariant($"RESULT intervals={data.Intervals} rate={data.Fps:F2} p99ms={data.P99Ms:F3} cue={(signal?1:0)}"));
                window?.Close();
            });
    }

    private int Show()
    {
        window=new Window {Title="逐帧预检 · 赛博朋克 2077",Width=800,Height=550,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Color("#0B1926"),
            FontFamily=new FontFamily("Microsoft YaHei UI"),Content=new ScrollViewer {
                Content=area,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }};
        window.Closing+=(_,_)=>{
            closing=true;
            string? stage=controller?.Stage;
            int exit=Finish();
            if (playing && stage!=null) Console.WriteLine($"STOP {stage} {exit}");
        };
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
    private void Verify(string folder)
    {
        Welcome(); Snap(Path.Combine(folder,"01-consent.png"));
        Ready(); Snap(Path.Combine(folder,"02-ready.png"));
        Wait("请切回游戏　还剩 180 秒"); Snap(Path.Combine(folder,"03-wait.png"));
        Problem("本次检查已中断",Reason("front",31)+"  诊断码 front / 31"); Snap(Path.Combine(folder,"04-block.png"));
        long now=0;
        var target=new Target(20,30,40,1);
        var round=new Round(target,1,Mode.Off,1_000_000,10_000_000,()=>now);
        round.Observe(new(target,View:GameView.Playing));
        round.Ready();
        while(!round.Ending) {now+=100_000;round.Observe(new(target,View:GameView.Playing));}
        round.Released(true);
        var times=Enumerable.Range(0,1100).Select(i=>(long)i*Stopwatch.Frequency/100).ToArray();
        var result=Calculate(round,times);
        Require(result is { Intervals:999,Fps:100,P99Ms:10 } && Calculate(round,times[..660])==null,"Coverage");
        Done(result!,false); Snap(Path.Combine(folder,"05-result-fixture.png"));
        Wait("已回到游戏　30 秒后自动开始"); Snap(Path.Combine(folder,"06-front.png"));
        Console.WriteLine("PASS detached views, warm-up exclusion, incomplete coverage and submission times");
    }
    [STAThread]
    private static int Main(string[] args)
    {
        string dir=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if (!Regex.IsMatch(dir,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-gamecheck-r[1-9][0-9]*\\candidate\\check\z")) return 64;
        string evidence=Path.Combine(Directory.GetParent(dir)!.Parent!.FullName,"evidence");
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        if (args is ["--verify"]) {
            new Screen().Verify(evidence);
            Task.Run(async ()=>{
                using var control=new Controller(true);
                await control.Prepare(_=>{});
                var phases=new List<string>();
                var watch=Stopwatch.StartNew();
                var tested=await control.Play(_=>phases.Add(control.Stage));
                Require(watch.Elapsed.TotalSeconds>=41 && !control.SawTransition &&
                    phases.Count(p=>p=="front")==30 && control.Stage=="complete" &&
                    phases.Distinct().SequenceEqual(["armed","front","warm","recording","drain"]),
                    "Foreground-only countdown");
                Console.WriteLine("PASS 180s entry edge, 30s real countdown with no cursor cue, then auto-start");
                Require(tested is { Fps:100, Intervals:999, P99Ms:10 },
                    "Simulated 10s game window");
                Console.WriteLine("PASS 1s warm-up and 10s real clock, synthetic timestamps, normal independent release");
                Console.WriteLine("PASS unprivileged mock guard and pipe, 120 real test calls, simulated events only");
            }).GetAwaiter().GetResult();
            return 0;
        }
        if (args is not ["--panel"] || !Environment.UserInteractive ||
            Environment.GetEnvironmentVariable("RIGHTPAD_GAME_ONCE")!="PANEL" ||
            !Console.IsOutputRedirected) return 64;
        using var locked=File.Open(Path.Combine(dir,"FrameAccess.exe"),FileMode.Open,FileAccess.Read,FileShare.Read);
        if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(locked))!=
            Environment.GetEnvironmentVariable("RIGHTPAD_GAME_FRAME_HASH")) return 64;
        using (File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
        return new Screen().Show();
    }
}
