using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Rightpad.Face.Binocular;
#if RETAIN_LESSON
using LocalSession = Rightpad.Face.PersonalFit.CaptureScope;
#else
using Rightpad.Face.TcnLibrary;
#endif
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal enum Lesson { Welcome, Preview, Prepare, Demo, Releasing, Train, Insufficient, Ready, Stopping, Failed }

// No command line path can start capture. A fresh primary press on the welcome
// page is required, then a separate fresh press on the stable eye preview.
internal sealed partial class LessonWindow : Window, IDisposable
{
    private readonly LocalSession session;
    private readonly LiveSource input = new(false);
    private readonly CancellationTokenSource stop = new(), end = new();
    private readonly float[] pixels = new float[EyeCrop.Pair];
    private readonly DispatcherTimer tick = new(DispatcherPriority.Normal) { Interval=TimeSpan.FromMilliseconds(32) };
    private readonly Timer guard;
    private Task? camera;
    private Task<bool>? teaching;
    private long began,beat,version;
    private (Lesson Page,long Version)? press;
    private bool stable,failed;
    internal bool Ended { get; private set; }
    internal bool SharedShort { get; private set; }
    internal Lesson Page { get; private set; }
    internal bool Clean => (camera == null || camera.IsCompleted && input.Empty) &&
#if RETAIN_LESSON
        (saving?.IsCompleted ?? true) &&
#endif
        (teaching?.IsCompleted ?? true) && LeftTile.Clear && RightTile.Clear &&
        pixels.AsSpan().IndexOfAnyExcept(0f)<0;
    private static long Now => LocalSession.NowUs();
    internal LessonWindow(LocalSession scope)
    {
        session=scope;
        InitializeComponent();
        Width=Math.Min(1070,SystemParameters.WorkArea.Width*.96);
        Height=Math.Min(750,SystemParameters.WorkArea.Height*.95);
        Title="rightpad · 双眼辅助 · TCN 三轮示范";
        Privacy.Text="不留眼图   ·   不发键   ·   旧 B 独立保留";
        Instructions.Visibility=Visibility.Collapsed;
        SecondButton.Visibility=Visibility.Collapsed;
#if RETAIN_LESSON
        input.Retention=scope;
        Privacy.Text="仅本人确认后保存   ·   无按键";
        SecondButton.PreviewMouseLeftButtonDown+=(_,_)=>PressOther();
#endif
        guard=new Timer(_=>{
            long previous=Interlocked.Read(ref beat);
            if(Now-previous>=500_000 && previous==Interlocked.Read(ref beat))Cancel();
        },null,Timeout.Infinite,Timeout.Infinite);
        MainButton.PreviewMouseLeftButtonDown+=(_,_)=>Press();
        Deactivated+=(_,_)=>{if(Page!=Lesson.Welcome && !Ended)Abort();};
        StateChanged+=(_,_)=>{if(WindowState==WindowState.Minimized && !Ended)Abort();};
        Closing+=(_,e)=>{if(!Ended){e.Cancel=true;Abort();}};
        Closed+=(_,_)=>tick.Stop();
        tick.Tick+=(_,_)=>Refresh();
        if(Host.Claimed)Loaded+=(_,_)=>tick.Start();
        Move(Lesson.Welcome);
        Refresh();
    }
    private void Move(Lesson next)
    {
        Page=next;
        began=Now;
        press=null;
#if RETAIN_LESSON
        if(Host.Claimed && next!=Lesson.Welcome)
            Console.WriteLine("GUIDE "+(next==Lesson.Train?"Checking":next.ToString()));
#else
        if(Host.Claimed && next!=Lesson.Welcome)Console.WriteLine("GUIDE "+next);
#endif
    }
    private void Cancel(){stop.Cancel();end.Cancel();}
    internal void Abort()
    {
        if(Ended)return;
        if(Page==Lesson.Failed && Clean){Finish();return;}
        Cancel();
        Move(Lesson.Stopping);
        Refresh();
    }
    private void Finish()
    {
        guard.Change(Timeout.Infinite,Timeout.Infinite);
        tick.Stop();
        Ended=true;
        if(Host.Claimed)Dispatcher.BeginInvoke(Close);
    }
    private void Press()
    {
        press=MainButton.IsEnabled && Now-began>=500_000 ? (Page,version) : null;
    }
    private void Primary(object sender,RoutedEventArgs e)
    {
        var p=press;
        press=null;
        if(Ended || p==null || p.Value.Page!=Page || !MainButton.IsEnabled || Host.Claimed && !IsActive ||
            Now-began<500_000 || stop.IsCancellationRequested)return;
        switch(Page)
        {
#if RETAIN_LESSON
            case Lesson.Ready:
                ArchiveAction(false);
                break;
#endif
            case Lesson.Welcome:
                Move(Lesson.Preview);
                Interlocked.Exchange(ref beat,Now);
                if(Host.Claimed)guard.Change(25,25);
                camera=Task.Run(()=>input.Run(end.Token));
                break;
            case Lesson.Preview:
                if(stable && input.Confirm(p.Value.Version))Move(Lesson.Prepare);
                break;
            case Lesson.Insufficient:
                SharedShort=true;
                Finish();
                return;
        }
        Refresh();
    }
    private void Leave(object sender,RoutedEventArgs e)=>Abort();
#if RETAIN_LESSON
    private void Secondary(object sender,RoutedEventArgs e)=>OtherClick();
#else
    private void Secondary(object sender,RoutedEventArgs e){}
#endif
    private async Task Demonstrations(LocalSession.Deliver deliver,CancellationToken cancelled)
    {
        input.Attach(deliver);
        await camera!;
        cancelled.ThrowIfCancellationRequested();
        if(!input.Empty || !end.IsCancellationRequested)throw new InvalidDataException("Demo not released");
    }
    private void Update()
    {
        long now=Now;
        long prev=Interlocked.Exchange(ref beat,now);
        long age=now-began;
        if(Page is Lesson.Stopping or Lesson.Failed or Lesson.Insufficient or Lesson.Ready or Lesson.Welcome)return;
        if(stop.IsCancellationRequested || now-prev>=500_000 || now<prev || age<0)
            throw new TimeoutException("Guide heartbeat");
        if(Page is Lesson.Preview or Lesson.Prepare or Lesson.Demo && camera!.IsCompleted)
            throw new InvalidDataException("Early camera stop");
        if(teaching is {IsFaulted:true} or {IsCanceled:true})teaching.GetAwaiter().GetResult();
        switch(Page)
        {
            case Lesson.Preview:
                if(age>=60_000_000)throw new TimeoutException("Preview");
                stable=input.Preview(pixels,out version);
                break;
            case Lesson.Prepare when age>=2_500_000:
                Move(Lesson.Demo);
#if RETAIN_LESSON
                teaching=session.CollectAsync(began,Demonstrations,stop.Token);
#else
                teaching=session.LearnAsync(began,Demonstrations,stop.Token);
#endif
                break;
            case Lesson.Demo when age>=Recorder.Duration+120_000:
                Move(Lesson.Releasing);
                end.Cancel();
                break;
            case Lesson.Releasing:
                if(age>=25_000_000)throw new TimeoutException("Release");
                if(camera!.IsCompleted)
                {
                    camera.GetAwaiter().GetResult();
                    if(!input.Empty)throw new InvalidOperationException();
                    Move(Lesson.Train);
                }
                break;
            case Lesson.Train:
                if(age>=145_000_000)throw new TimeoutException("Training");
                if(teaching!.IsCompleted)
                {
                    bool success=teaching.GetAwaiter().GetResult();
                    if(!Clean || stop.IsCancellationRequested)throw new InvalidOperationException();
                    guard.Change(Timeout.Infinite,Timeout.Infinite);
                    Move(success?Lesson.Ready:Lesson.Insufficient);
#if !RETAIN_LESSON
                    if(success)Finish();
#endif
                }
                break;
        }
    }
    private void Texts(string heading,string hint,string lead,string action,string detail,string note,
        string primary="",string exit="停止并清空")
    {
        Headline.Text=heading;Hint.Text=hint;Lead.Text=lead;ActionText.Text=action;Detail.Text=detail;
        Note.Text=note;ExitButton.Content=exit;MainButton.Content=primary;
        MainButton.Visibility=primary==""?Visibility.Collapsed:Visibility.Visible;
        MainButton.IsEnabled=Now-began>=500_000 && (Page!=Lesson.Preview || stable);
    }
    internal void Refresh()
    {
        if(Ended)return;
        try { Update(); }
        catch(Exception ex)
        {
#if TCN_FIXTURE
            Console.WriteLine(ex.GetType().Name);
#else
            _=ex;
#endif
            Cancel();failed=true;Move(Lesson.Stopping);
        }
        if(Ended)return;
        bool show=Page==Lesson.Preview && stable;
        Pair.Visibility=show?Visibility.Visible:Visibility.Collapsed;
        Prompt.Visibility=Card.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        Progress.Visibility=Page==Lesson.Demo?Visibility.Visible:Visibility.Collapsed;
        LeftTile.Display("本人左眼",false,show?pixels.AsSpan(0,EyeCrop.Size):default);
        RightTile.Display("本人右眼",false,show?pixels.AsSpan(EyeCrop.Size):default);
        Array.Clear(pixels);
        Tagline.Text=(Host.Claimed?"":"构造示例  ·  ")+"TCN 三轮示范";
        Badge.Text="";
        long elapsed=Now-began;
        ActionText.Foreground=(System.Windows.Media.Brush)Resources["Mint"];
#if RETAIN_LESSON
        if(ArchivePage(elapsed))return;
#endif
        switch(Page)
        {
            case Lesson.Welcome:
                Texts("让程序学习你的连续动作","按平时的习惯轻闭、松开，不用刻意用力。",
                    "共三轮，约 86 秒","跟着提示做","自动训练后先试灯，满意再确认保存。",
                    "只有你点开预览才会取景。切出窗口会停止，新模型不会自动保存。","打开摄像头，先预览","退出");
                break;
            case Lesson.Preview:
                Badge.Text=$"预览  {Math.Ceiling((60_000_000-elapsed)/1e6)} 秒";
                Texts("先看清两只眼睛","按你自己的左右显示。看不清或出现其他人时，请停止。",
                    "保持平时的姿势","正在寻找双眼","不用睁大眼睛，准备好再点开始。",
                    "确认后开始三轮示范，完成后先关闭摄像头，再进行训练。","看清了，开始示范");
                break;
            case Lesson.Prepare:
                Texts("准备开始","每次只看中间的大字。","放松一下","自然看屏幕",
                    $"{Math.Ceiling((2500000-elapsed)/1e6)} 秒后开始","做完后自然看屏幕，等下一个动作。");
                break;
            case Lesson.Demo:
                int g=(int)Math.Min(23,elapsed/Recorder.Span);
                var cue=Recorder.Plan[g];
                long offset=elapsed%Recorder.Span;
                int step=elapsed>=Recorder.Duration?2:offset<600000?0:offset<2900000?1:2;
                Badge.Text=$"约剩 {Math.Ceiling(Math.Max(0,Recorder.Duration-elapsed)/1e6)} 秒";
                Texts($"第 {cue.Pass+1} 轮　·　第 {g%8+1} 项，共 8 项",
                    cue.Check?"这一轮只用来检查，动作和平时一样就好。":"按自己的节奏，做完就放松。",
                    step==0?"准备":step==1?"现在做":"休息",step==1?cue.Message:"自然看屏幕",
                    step==0?"等下一条提示":step==1?"做完后自然松开":"不用保持动作",
                    "程序会自己统计。做漏了也不用补，跟着下一条提示继续。");
                ActionText.Foreground=step==1?(System.Windows.Media.Brush)Resources["Mint"]:System.Windows.Media.Brushes.White;
                Bar.Width=892d*(g+(step+1)/3d)/24;
                break;
            case Lesson.Releasing:
                Texts("示范结束","","请稍候","正在结束取景","等摄像头和定位程序退出。","无需继续做动作。");
                break;
            case Lesson.Train:
                Texts("示范已结束","摄像头已关闭。程序正在整理、训练和检查。","可以休息了","正在学习你的动作",
                    "完成后点击开始预览，再自由试灯。","请保持窗口在前台。只有你确认才会保存。");
                break;
            case Lesson.Insufficient:
                Texts("本次示范结束","没有保存模型。","无需继续做动作","有效示范不足",session.Insufficient??"",
                    "只有你主动交回，才会报告示范不足的原因。","交给助手并关闭","仅关闭");
                break;
            case Lesson.Stopping:
                Texts("已停止","","请稍候","正在清空","","",exit:"正在停止");
                if(Clean){if(failed)Move(Lesson.Failed);else Finish();}
                break;
            case Lesson.Failed:
                Texts("未能完成本次示范","","没有保存模型","本场已停止","无需继续操作。","",exit:"关闭");
                break;
        }
    }
#if TCN_FIXTURE
    internal void Click()
    {
        if(IsLoaded || Host.Claimed)throw new InvalidOperationException();
        Press();Primary(MainButton,new RoutedEventArgs());
    }
#endif
    public void Dispose()
    {
        guard.DisposeAsync().AsTask().GetAwaiter().GetResult();
        tick.Stop();
        Cancel();
        try { camera?.GetAwaiter().GetResult(); } catch { }
        try { teaching?.GetAwaiter().GetResult(); } catch { }
#if RETAIN_LESSON
        try { saving?.GetAwaiter().GetResult(); } catch { }
#endif
        Array.Clear(pixels);
        stop.Dispose();end.Dispose();
    }
}
