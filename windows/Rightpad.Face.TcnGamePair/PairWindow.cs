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
        Line("赛博朋克 2077     /     TCN 轻闭方案 B     ·     固定视角     ·     不接键",17,"#8DCBFF",18);
        Line(title,30,"#F3F8FC",14);
        Line(text,21,"#C6DEEF",12);
        Line(note,18,"#B4CADB",20);
        primary=act==null ? null : Action(label!,"#66E2BF",act);
        Action(controller!=null?"停止并关闭":"仅关闭","#FFAD9F",()=>window?.Close());
    }
    private void Welcome()=>Page("先检查逐帧权限，暂时不用进游戏",
        "点击下方按钮，在 Windows 提示中确认 FrameAccess.exe。预检仅检查追踪能否停止和测试窗口的 120 次提交。",
        "请在能操作安全桌面时点击。预检不启用摄像头。第二段才只读加载轻闭方案 B，使用 Tail 2S 和 CPU，不留图。",
        "申请本次权限并检查",Authorize);
    private void Ready(string? message=null)=>Page(message??"预检通过，现在可以进入游戏",
        "选一个安全、少人车的地点，站定后暂停，切回这里点开始。再切回游戏后有 30 秒从菜单继续。保持角色和视角不动约 3 分钟。",
        "先关闭识别 60 秒，再自动开启 60 秒。准备另计。可以自然眨眼。游戏内无倒计时，测量中切出即停。",
        "开始两段，第二段允许取景",Run);
    private void Wait(string title)=>Page(title,"恢复游戏后保持角色和视角不动。两段自动切换，结束自动停止。",
        "游戏中需要提前停止时，打开菜单后点到游戏外。仅打开菜单可能不会停止。");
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
                Problem("准备已结束","本次助手已退出，没有开始本次对照。");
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
        _ when stage=="control" => "已离开普通桌面，已停止本次对照。",
        _ when stage=="model" => "无法只读加载当前 TCN 轻闭方案 B，未尝试其他版本。",
        _ when stage=="camera" => "未能及时取得 Tail 2S 画面。没有切换摄像头或改变设置。",
        _ when stage=="locator" => "CPU 定位进程没有正常就绪。",
        _ when stage=="lost" => "识别已失去目标，不能在游戏中代为确认。已停止本轮。",
        _ when stage=="captureEnd" => "未能确认取景和缓冲区已正常释放。已放弃本轮结果。",
        _ when stage=="locatorEnd" => "未能确认 CPU 定位进程正常退出。已放弃本轮结果。",
        _ when stage=="balance" => "未能核对模拟动作和释放情况。已放弃本轮结果。",
        _ when stage=="coverage" => "开启识别期间，有效判定不足或出现过长空档。已放弃本轮结果。",
        _ when stage=="counts" => "识别与动作记录的有效帧数不一致。已放弃本轮结果。",
        _ when stage=="closing" => "两段计时已结束，最终核对未通过。已放弃本轮结果。",
        _ when stage=="eyes" && code!=35 => "第二段没有及时获得稳定可用的双眼画面，或准备过程已中断。",
        _ when stage is "onWarm" or "on" && code!=35 => "识别、游戏前台或追踪未能持续确认。已停止本轮，不使用不完整数据。",
        48 => "第一段结束后未能及时完成交接，未开启第二段。",
        49 => "第二段准备超时，未开始计时。",
        50 => "两段游戏的画面提交方式已变化，不能直接比较。",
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
        _ when stage is "onDrain" or "offDrain" => "提交时间、覆盖率或资源统计不完整，放弃本次比较。",
        _ when stage=="armed" => "等待游戏回到前台时中断。",
        _ when stage=="front" => "回到游戏后，倒计时或启动检查时中断。",
        _ => "无法确认目标窗口或取得完整的逐帧时间。"
    };
    private async void Run()
    {
        if(window==null || playing || controller==null) return;
        playing=true;
        try {
            Wait("请切回游戏，再从菜单继续");
            var result=await controller.Compare(Wait);
            if(closing) return;
            if(result==null && controller.Available) { Ready("还没找到唯一的游戏窗口"); return; }
            Require(result!=null,"Report");
            Require(Finish()==0,"Helper exit");
            Feedback(result!);
        }
        catch {
            string stage=controller?.Diagnostic??"closing";
            int exit=Finish();
            Console.WriteLine($"STOP {stage} {exit}");
            if(!closing) Problem("本次对照已中断",Reason(stage,exit)+$"  诊断码 {stage} / {exit}");
        }
        finally {
            playing=false;
            if(closing) window.Close();
        }
    }
    private void Feedback(Report report)
    {
        Page("两段已结束，摄像头和追踪已关闭",
            "准备结束后，两段都在游戏画面中，角色和视角基本没动吗？",
            "开头 30 秒内从菜单继续不算中断。固定视角只比较性能，不评价鼠标或视角手感。",
            "是，一直保持固定视角",()=>Result(report,true,Feel.Unknown,Feel.Unknown));
        var skip=Action("中途移动、转视角、进过菜单或说不准","#ADCCED",()=>Result(report,false,Feel.Unknown,Feel.Unknown));
        area.Children.Remove(skip);
        area.Children.Insert(area.Children.Count-1,skip);
    }
    private void Result(Report report,bool played,Feel mouse,Feel view)
    {
        var decision=report.Compare(played,mouse,view);
        var a=report.Off.Data;
        var b=report.On.Data;
        Page(!played?"场景未确认，本次不作比较":decision.Advice==Advice.NeedFeel?"固定视角下两段性能接近":Study.Title(decision.Advice),
            played?$"每秒提交　{a.Fps:F1} → {b.Fps:F1}　　 1% 低帧　{a.LowOne:F1} → {b.LowOne:F1}\n"+
                $"P99 间隔　{a.P99Ms:F2} → {b.P99Ms:F2} 毫秒　　超过 50 毫秒　{a.Over50} → {b.Over50} 次":
                "两段都已自动结束。不把菜单或不同场景的差别归因于识别。",
            played?$"左关右开。有效判定 {report.Activity.Count/60d:F1} 次/秒，CPU {report.Off.Usage.AverageLogicalCores:F2} → {report.On.Usage.AverageLogicalCores:F2} 核。点击交回帧时间、资源、识别和模拟动作汇总。":
                "点击后仅交回“场景未确认”，不会交回性能数据。",
            "交给助手并关闭",()=>{
                Console.WriteLine(report.Summary(played,mouse,view));
                window?.Close();
            });
    }
    private int Show()
    {
        window=new Window {Title="游戏负载对照 · 赛博朋克 2077",Width=800,Height=550,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=Color("#0B1926"),
            FontFamily=new FontFamily("Microsoft YaHei UI"),Content=new ScrollViewer {
                Content=area,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }};
        window.Closing+=(_,e)=>{
            closing=true;
            if(playing) {
                e.Cancel=true;
                controller?.Halt();
                area.IsEnabled=false;
                return;
            }
            Finish();
        };
        window.ContentRendered+=(_,_)=>Console.WriteLine("READY panel");
        Welcome();
        window.ShowDialog();
        Console.WriteLine("CLOSED");
        return 0;
    }
    private static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string Root=Directory.GetParent(Here)!.Parent!.FullName;
    internal static readonly string Scratch=Path.Combine(Root,"scratch");
    internal static bool Claimed {get; private set;}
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
    private void Verify(string folder)
    {
        void Shot(string name)=>Snap(Path.Combine(folder,name+".png"));
        Welcome(); Shot("01-consent");
        Ready(); Shot("02-ready");
        Wait("已回到游戏　30 秒后自动开始"); Shot("03-countdown");
        Problem("本次对照已中断",Reason("control",36)); Shot("04-block");
        Console.WriteLine("PASS WARP-only test producer required, synthetic source and control");
        byte[] drawing=Demonstration.DrawnFace.Create(Scratch);
        try {
            var report=Task.Run(async ()=>{
                using var controller=new Controller(true);
                await controller.Prepare(_=>{});
                var clock=Stopwatch.StartNew();
                var stages=new List<string>();
                var data=await controller.Compare(_=>stages.Add(controller.Stage),drawing);
                Require(clock.Elapsed.TotalSeconds>=158 && !controller.SawTransition &&
                    stages.Count(s=>s=="front")==30 &&
                    stages.Distinct().SequenceEqual(["armed","front","offWarm","off","preparing","onWarm","on","closing"]) &&
                    controller.Stage=="complete" && data is {Off.Data.Fps:100,On.Data.Fps:100,Activity.Count:>=60},
                    "Pair timing");
                return data!;
            }).GetAwaiter().GetResult();
            Require(report.Off.Data.Slice.Duration==60_000_000 && report.On.Data.Slice.Duration==60_000_000 &&
                report.Off.Usage.LocatorCpuMs==0 && report.On.Usage.LocatorCpuMs>0 &&
                report.Activity is { Released:true,Count:>=60,GapMs:<2500 } &&
                report.Activity.LeftLights==report.Activity.LeftTaps &&
                report.Activity.RightLights==report.Activity.RightTaps &&
                report.Off.Usage.Samples==61 && report.On.Usage.Samples==61 &&
                report.Compare(true,Feel.Same,Feel.Same).Advice==Advice.Close &&
                report.Compare(true,Feel.Worse,Feel.Same).Advice==Advice.ControlFirst &&
                report.Compare(true,Feel.Unknown,Feel.Unknown).Advice==Advice.NeedFeel &&
                report.Compare(false,Feel.Same,Feel.Same).FpsPct==null &&
                report.Summary(false,Feel.Same,Feel.Same)=="RESULT scene=unconfirmed","Invalid feedback");
            Feedback(report); Shot("05-scene");
            Wait("第二段　开启识别　剩余 60 秒"); Shot("06-on");
            Result(report,true,Feel.Unknown,Feel.Unknown); Shot("07-result");
            Result(report,false,Feel.Unknown,Feel.Unknown); Shot("08-discard");
            Console.WriteLine("FIXTURE "+report.Summary(true,Feel.Unknown,Feel.Unknown));
            Console.WriteLine("PASS no cue 30s, off 60s, CPU drawing onset TCN 60s, memory actions, auto release, voluntary feedback");
        }
        finally { Array.Clear(drawing); }
    }

#endif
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
        if (args is not ["--verify" or "--interrupt"] || Here!=Path.Combine(Root,"candidate","check") ||
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            File.Exists(Path.Combine(Here,"FrameAccess.exe")) || File.Exists(Path.Combine(Here,"TinyVideo.exe"))) return 64;
        if(args[0]=="--interrupt")
        {
            Vision.CheckBoundary();
            var pixels=Demonstration.DrawnFace.Create(Directory.CreateDirectory(Path.Combine(Scratch,"interrupt")).FullName);
            try { Task.Run(()=>Vision.CheckInterruption(pixels)).GetAwaiter().GetResult(); }
            finally { Array.Clear(pixels); }
        }
        else new PairWindow().Verify(evidence);
        return 0;
#else
        if (args is not ["--panel"] || Here!=Path.Combine(Root,"candidate","once") ||
            !Environment.UserInteractive || !Desktop.Available() ||
            Environment.GetEnvironmentVariable("RIGHTPAD_GAME_ONCE")!="OnsetFixedView" ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",@"\A[A-Za-z0-9&_%.-]+\z") ||
            !File.Exists(Path.Combine(Here,"TinyVideo.exe")) || File.Exists(Path.Combine(Here,"FrameSimulation.exe")))
            return 64;
        Environment.SetEnvironmentVariable("RIGHTPAD_GAME_ONCE",null);
        using var exclusive=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
        try { if(!exclusive.WaitOne(0)) return 65; } catch (AbandonedMutexException) {}
        try {
            using var locked=File.Open(Path.Combine(Here,"FrameAccess.exe"),FileMode.Open,FileAccess.Read,FileShare.Read);
            using var test=File.Open(Path.Combine(Here,"CheckFrames.exe"),FileMode.Open,FileAccess.Read,FileShare.Read);
            if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(locked))!=
                Environment.GetEnvironmentVariable("RIGHTPAD_GAME_FRAME_HASH") ||
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(test))!=
                Environment.GetEnvironmentVariable("RIGHTPAD_GAME_CHECK_HASH")) return 64;
            using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
            Claimed=true;
            return new PairWindow().Show();
        }
        finally { Claimed=false; exclusive.ReleaseMutex(); }
#endif
    }
}
