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
        Line("赛博朋克 2077     /     固定视角复测     ·     不留图     ·     不接键",17,"#8DCBFF",18);
        Line(title,30,"#F3F8FC",14);
        Line(text,21,"#C6DEEF",12);
        Line(note,18,"#B4CADB",20);
        primary=act==null ? null : Action(label!,"#66E2BF",act);
        Action(controller!=null?"停止并关闭":"仅关闭","#FFAD9F",()=>window?.Close());
    }
    private void Welcome()=>Page("先检查逐帧权限，游戏可保持暂停",
        "点击后请核对 Windows 提示中的 FrameAccess.exe。这里只检查停止保护和测试窗口，不会打开摄像头。",
        "仅在能操作安全桌面时点击。请先在游戏中找个安全、少人车的地方站定，选好视角再暂停。第二段才用 Tail 2S 和旧 B。",
        "申请本次权限并检查",Authorize);
    private void Ready(string? message=null)=>Page(message??"预检通过，先选好固定视角再暂停",
        "点击后有 3 分钟切回游戏，回到前台后有 30 秒从菜单继续。恢复游戏后让角色站定，约 3 分钟不移动、不转视角。你本人可以自然活动。",
        "先关闭识别 60 秒，再自动用 Tail 2S 和旧 B 识别 60 秒。准备时间另算。游戏内无倒计时，切出即停。",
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
        _ when stage=="control" => "无法持续确认小米连接或鼠标输出正常，已停止对照。",
        _ when stage=="model" => "无法确认当前启用的是旧 B，或无法只读加载它。未换用其他版本。",
        _ when stage=="camera" => "未能及时取得 Tail 2S 画面。没有切换摄像头或改变设置。",
        _ when stage=="locator" => "CPU 定位进程没有正常就绪。",
        _ when stage=="eyes" && code!=35 => "第二段没有及时获得稳定可用的双眼画面，或准备过程已中断。",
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
            played?"左边为关闭，右边为开启。只统计游戏提交。点击后交回帧时间、资源和识别速度汇总，本次手感留空。":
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
    private void Verify(string folder)
    {
        void Shot(string name)=>Snap(Path.Combine(folder,name+".png"));
        Welcome(); Shot("01-consent");
        Ready(); Shot("02-ready");
        Wait("已回到游戏　30 秒后自动开始"); Shot("03-countdown");
        Problem("本次对照已中断",Reason("control",36)); Shot("04-block");
        Protection.Test();
        PersonalFit.CurrentB.Test();
        Console.WriteLine("PASS control changes, stale snapshots, baseline bounds, no offline vault access");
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
            Console.WriteLine("PASS no cue 30s, off 60s, real CPU drawing 60s, auto release, voluntary feedback");
        }
        finally { Array.Clear(drawing); }
    }

    [STAThread]
    private static int Main(string[] args)
    {
        if (!Regex.IsMatch(Root,@"\AC:\\rightpad-artifacts\\test-results\\20261228-face-gamepair-r[1-9][0-9]*\z") ||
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
            var guard=new Protection(false);
            guard.Poll(true);
            Thread.Sleep(1100);
            guard.Poll(true);
            Console.WriteLine("PASS receiver read-only control guard");
            return 0;
        }
        if (args is not ["--panel"] || !once || !camera || !Environment.UserInteractive ||
            !Console.IsOutputRedirected || Environment.GetEnvironmentVariable("RIGHTPAD_GAME_ONCE")!="PAIR" ||
            !Regex.IsMatch(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"",@"\A[A-Za-z0-9&_%.-]+\z") ||
            File.Exists(Path.Combine(Here,"FrameSimulation.exe")) || File.Exists(Path.Combine(Here,"synthetic.onnx"))) return 64;
        using var exclusive=new Mutex(false,@"Global\Rightpad.EyeModels.v1");
        try { if(!exclusive.WaitOne(0)) return 65; } catch (AbandonedMutexException) {}
        try {
            using var locked=File.Open(Path.Combine(Here,"FrameAccess.exe"),FileMode.Open,FileAccess.Read,FileShare.Read);
            if(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(locked))!=
                Environment.GetEnvironmentVariable("RIGHTPAD_GAME_FRAME_HASH")) return 64;
            using(File.Open(Path.Combine(evidence,"claimed"),FileMode.CreateNew)) {}
            Claimed=true;
            return new PairWindow().Show();
        } finally { exclusive.ReleaseMutex(); }
    }
}
