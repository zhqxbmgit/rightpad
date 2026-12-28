using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.Natural;
using static System.Windows.Visibility;

namespace Rightpad.Face.PersonalWindow;

internal enum LocationStop { None, Opening, NoReturn, Unstable, Position, Scale }

// Only pre-timer aggregate quality counts. A missing face has no eye metrics
// to diagnose. The two band counts can overlap and late frames aren't scored for bands.
internal sealed record OpeningSummary(bool Ready,int WaitMs,int Total,int NoFace,int NoSites,int NoScores,
    int Late,int NoBandL,int NoBandR,int Gaps,int Usable,int Best)
{
    internal const int LimitMs=15000;
    internal string Log=>$"OPENING status={(Ready?"ready":"timeout")} waitMs={WaitMs} results={Total} "+
        $"noFace={NoFace} noSites={NoSites} noScores={NoScores} late={Late} noBandL={NoBandL} "+
        $"noBandR={NoBandR} gaps65={Gaps} good={Usable} best={Best}";
    internal string Detail=>Total==0?"未及时收到定位结果。":
        NoFace==Total?"开场期间没有检测到人脸。":
        NoSites==Total-NoFace?"检测到了人脸，但未取得双眼位置。":
        Late==Total?"开场的测量结果都到得太晚。":
        NoScores==Total-NoFace?"未取得两眼完整的闭合分数。":
        Usable==0 && NoBandL+NoBandR>0?"双眼的局部图像测量未能就绪。":
        $"双眼测量最多连续合格 {Best} 次，未达到 4 次。";
}

// One window, one run. The acquisition bridge cannot write to the library.
// Pull one replaceable 640x360 preview. Never put a native raster on Dispatcher.
internal interface ITailObservation
{
    bool Fixture { get; }
    bool PreviewOnly { get; }
    bool CheckOnly { get; }
    bool LocationOnly { get; }
    bool TrackingOnly { get; }
    bool LocationCue(int index);
    bool Guided { get; }
    bool RightOnly { get; }
    RightStage PollRight();
    RightSummary FinishRight(Side[] order);
    bool Adaptive { get; }
    PaceTick Advance();
    bool Interrupted { get; }
    LocationStop LocationFailure { get; }
    bool ExpireOpening(long now);
    OpeningSummary? ReadOpening();
    PersonalTrial MakeTrial(Notes notes,int skipped);
    bool Damaged(int slot);
    bool CanPrompt(int slot,long at);
    bool CheckPulse();
    string? Summary(long finished);
    bool Lost { get; }
    Task Completion { get; }
    long Now { get; }
    long StartTime { get; }
    long LastAt { get; }
    long LastGoodAt { get; }
    int MeasuredPairs { get; }
    bool HasControl(long at);
    void Start();
    bool Take(byte[] preview);
    bool Confirm(long at);
    void Stop();
    void Clear();
    int Count { get; }
}

internal partial class ObservationWindow
{
    private readonly ITailObservation? tail;
    private readonly List<Display> presented=[];
    private int skipped;
    private readonly Side[] order=Tasks.ToArray();
    private WriteableBitmap? bitmap;
    private byte[]? buffer;
    private long started,displayedAt,previousTick,finishedAt;
    private long firstDraw,lastDraw,longestDrawGap;
    internal int PreviewDraws { get; private set; }
    internal bool PreviewConfirmed { get; private set; }
    internal bool PreviewStarted=>started!=0;
    internal bool PreviewReleased { get; private set; }
    internal string? CheckSummary { get; private set; }
    internal OpeningSummary? OpeningResult { get; private set; }
    internal int LocationPrompts { get; private set; }
    private bool tailBusy,ending,normal,closeAfterStop,waitingForEyes;
    internal int CueCount=>presented.Count;
    private void TailHome()
    {
        Badge.Text=tail!.Fixture?"构造验证":"仅本次";
        Device.Text="摄像头已关闭";
        Title="rightpad · 独立面部观察";
        if(tail.RightOnly) { RightHome();return; }
        if(tail.Guided)
        {
            Title="rightpad · 个人动作观察";
            HomeTitle.Text="这次的眼部数字怎么处理？";
            HomeIntro.Text=tail.Adaptive?"约 52～68 秒。照常眨眼，看到左右眼提示时轻闭一次就放松。跳过的不用补做。":
                "约 50 秒。先自然看屏幕，再按大字轻闭一次就放松。自动跳过的片段不用补做。";
            OnceDescription.Text="只在内存中对照。\n结束后清空本次数字。";
            CompareDescription.Text="观察结束后再确认是否保存。\n仅限本机离线对照，不训练模型。";
            Layout(PageState.Home,null,"开始预览","不保存影像或声音   /   不发送按键");
            Pick(SampleChoice.Once);
            if(!tail.Fixture)
            {
                do { Random.Shared.Shuffle(order); }
                while(order[0]==Side.None || order.Zip(order.Skip(1)).Any(pair=>pair.First==pair.Second));
            }
            return;
        }
        if(tail.TrackingOnly)
        {
            Title="rightpad · 眼周跟踪对照";
            Badge.Text=tail.Fixture?"构造验证":"仅技术汇总";
            Explain(PageState.Home,"自然看屏幕 30 秒",
                (tail.Fixture?"程序只使用构造画面。":"点「开始检查」后才会打开 Tail 2S 和本机模型。")+
                "\n保持平时的姿势，照常眨眼。全程无需特意闭眼或移动头部。"+
                "\n程序会对照两种眼部定位方法。只留技术汇总，不保存画面或逐帧数字。"+
                "\n可以随时停止，切换窗口也会结束。",
                null,"开始检查","不训练模型   /   不发送按键");
            return;
        }
        if(tail.LocationOnly)
        {
            Title="rightpad · 双眼定位诊断";
            Badge.Text=tail.Fixture?"构造验证":"仅技术汇总";
            Explain(PageState.Home,"双眼定位检查 · 约 15 秒",
                (tail.Fixture?"只用构造数据，无需跟做。":"点「开始检查」后，Tail 2S 和本机模型会一起启动。")+
                "\n先自然看屏幕。看到大字提示时，按平时习惯轻闭一次就放松。"+
                "\n先右眼，再左眼。另一只眼跟着眯没关系。无需保持或补做。"+
                "\n只记录技术汇总，不保存画面或逐帧数字。切换窗口会停止。",
                null,"开始检查","只检查定位   /   不训练、不发送按键");
            return;
        }
        if(tail.CheckOnly)
        {
            Title="rightpad · 双眼测量检查";
            Badge.Text=tail.Fixture?"构造验证":"仅技术汇总";
            Explain(PageState.Home,"自然看屏幕 20 秒",
                (tail.Fixture?"程序只使用构造数据。":"点击「开始检查」后，Tail 2S 和本机识别模型会一起启动。")+
                "\n保持平时的姿势，照常眨眼。无需特意闭眼、睁大眼睛或移动头部。"+
                "\n仅记录技术汇总，不保存画面或逐帧数据。切换窗口会停止检查。",
                null,"开始检查","无动作提示   /   不发送按键");
            return;
        }
        if(tail.PreviewOnly)
        {
            Title="rightpad · Tail 2S 预览";
            Badge.Text=tail.Fixture?"构造验证":"仅预览";
            Explain(PageState.Home,"检查画面方向和双眼位置",
                (tail.Fixture?"程序会生成彩色图案，摄像头保持关闭。":"点击「开始预览」后才会打开 Tail 2S。保持平时姿势，正常看屏幕即可。")+
                "\n看一下头顶是否朝上、双眼是否都在画面内。无需做闭眼动作。"+
                "\n画面显示 30 秒后自动停止。随时可以停止，切换窗口也会结束。",
                null,"开始预览","仅看画面   /   不识别、不保存");
            return;
        }
        Explain(PageState.Home,"准备预览双眼位置",
            (tail.Fixture?"画面由程序生成，无需跟做。":"点击开始预览后才会打开 Tail 2S。先确认画面方向和双眼位置。")+
            "\n观察约 50 秒。仅在内存中对照，不保存图像、声音或数字。\n随时可以停止。窗口失去焦点时自动结束。",
            null,"开始预览","独立观察   /   不发送按键");
    }
    private void TailAct(object sender)
    {
        if(ending) return;
        if(tail!.RightOnly && !test && (!IsActive || WindowState==WindowState.Minimized))
        {
            LoseFocus();
            return;
        }
        try
        {
            switch(State)
            {
                case PageState.Home:
                    if(tail!.RightOnly && sender!=Go) return;
                    if(tail!.Guided && sender!=Go)
                    {
                        if(sender==Compare || sender==Once) Pick(sender==Compare?SampleChoice.Comparison:SampleChoice.Once);
                        return;
                    }
                    tailBusy=true;
                    started=tail!.Now;
                    if(tail.CheckOnly)
                    {
                        Layout(PageState.Running,null,"停止检查","不保存逐帧数据",danger:true);
                        Device.Text=tail.Fixture?"摄像头已关闭":"正在准备";
                        StageTag.Text="正在准备画面和模型";
                        EyePicture.Visibility=Collapsed;
                        Cue.Text="自然看屏幕";
                        CueNote.Text="照常眨眼即可";
                        TimeText.Text="准备就绪后自动计时";
                        buffer=new byte[640*360*4];
                        tail.Start();
                        if(!test) timer.Start();
                        break;
                    }
                    if(tail.PreviewOnly)
                    {
                        Layout(PageState.Preview,"停止预览","画面正常，结束","不识别、不保存");
                        Back.Tag="danger";
                    }
                    else Layout(PageState.Preview,"停止并丢弃","方向正确，开始");
                    StagePanel.Visibility=Collapsed;
                    RasterPanel.Visibility=Visible;
                    RasterNote.Text="正在等待新画面…";
                    Device.Text=tail.Fixture?"摄像头已关闭":"正在准备取景";
                    Go.IsEnabled=false;
                    bitmap=new(640,360,96,96,PixelFormats.Bgr32,null);
                    buffer=new byte[640*360*4];
                    tail.Start();
                    if(!test) timer.Start();
                    break;
                case PageState.Preview:
                    if(sender==Back) { EndTail(false);return; }
                    if(tail!.RightOnly && sender!=Go) return;
                    long now=tail!.Now;
                    if(tail.RightOnly && now-started>=Clock.T(60000)) { EndTail(false);return; }
                    if(tail.PreviewOnly)
                    {
                        if(sender==Go && Go.IsEnabled && displayedAt>0 && now-displayedAt<Clock.T(250))
                        {
                            PreviewConfirmed=true;
                            EndTail(false);
                        }
                        return;
                    }
                    if(!Go.IsEnabled || !tail.Confirm(now))
                    {
                        Go.IsEnabled=false;
                        RasterNote.Text="请等待新的预览画面";
                        return;
                    }
                    ClearImage();
                    Layout(PageState.Running,null,"停止并丢弃",choice==SampleChoice.Comparison?"结束后再确认保留":"仅本次，不保存",danger:true);
                    EyePicture.Visibility=Collapsed;
                    waitingForEyes=tail.Guided || tail.RightOnly;
                    StageTag.Text=waitingForEyes?"正在定位双眼":"准备中";
                    Cue.Text="自然看屏幕";
                    CueNote.Text=waitingForEyes?"照常眨眼即可，定位就绪后自动开始":"照常眨眼即可";
                    previousTick=now;
                    TimeText.Text=waitingForEyes?"最多等 15 秒":"还剩 50 秒";
                    break;
                case PageState.Running: EndTail(false);break;
                case PageState.Review:
                    if(tail!.RightOnly) { RightAnswer(sender);return; }
                    if(sender==Back) { TailDiscard();return; }
                    if(tail!.Guided)
                    {
                        if(sender==Followed || sender==Uncertain) GuidedAnswer(sender==Followed);
                        return;
                    }
                    var text=sender==Followed?"本次确认已按提示完成。":"本场动作均按不确定处理。";
                    int count=tail!.Count;
                    tail.Clear();
                    presented.Clear();
                    Explain(PageState.Result,"观察结束",text+$"\n收到 {count} 帧数字，已清空本次资料。",null,"关闭","仅本次   /   未保存");
                    break;
                case PageState.Choice:
                    if(sender==Go) SaveTrial(); else TailDiscard();
                    return;
                default: Close();break;
            }
        }
        catch
        {
            if(tailBusy) EndTail(false);
            else
            {
                tail!.Clear();
                pending=null;
                presented.Clear();
                    if(tail.RightOnly)
                    {
                        rightSummary=null;
                        Explain(PageState.Error,"右眼观察中断","临时结果已丢弃，不会重新启动。",null,"关闭","未保存");
                    }
                    else Explain(PageState.Error,"资料核对未完成","已清空临时数字。请在「我的眼部资料」核对保存情况。",null,"关闭","未确认保存");
            }
        }
    }

    private void ClearImage()
    {
        Raster.Source=null;
        if(buffer!=null)
        {
            Array.Clear(buffer);
            bitmap?.WritePixels(new Int32Rect(0,0,640,360),buffer,640*4,0);
        }
        buffer=null;
        bitmap=null;
    }

    private void LocationTick(long now)
    {
        long origin=tail!.StartTime;
        if(now<previousTick || now-previousTick>Clock.T(250)) { EndTail(false);return; }
        previousTick=now;
        if(origin==0)
        {
            if(now-searchAt>=Clock.T(5000)) { finishedAt=now;EndTail(true); }
            return;
        }
        long elapsed=now-origin;
        if(tail.LastAt==0 || now-tail.LastAt>=Clock.T(500)) { EndTail(false);return; }
        // Never prompt a second action while the first loss is unresolved.
        // A diagnostic timeout may publish counts, never a sample or a label.
        if(elapsed>=Clock.T(tail.TrackingOnly?30000:15000) || now-tail.LastGoodAt>=Clock.T(3000))
        {
            finishedAt=now;
            EndTail(true);
            return;
        }
        if(tail.TrackingOnly)
        {
            StageTag.Text="眼周跟踪对照";
            TimeText.Text=$"还剩 {Math.Ceiling(30-Clock.Ms(elapsed)/1000)} 秒";
            Progress.Width=875*Clock.Ms(elapsed)/30000;
            return;
        }
        if(LocationPrompts==0) StageTag.Text="自然观看";
        if(LocationPrompts<2 && elapsed>=Clock.T((LocationPrompts+1)*5000))
        {
            if(!tail.LocationCue(LocationPrompts+1))
            {
                if(elapsed>=Clock.T((LocationPrompts+1)*5000+500)) { finishedAt=now;EndTail(true); }
                return;
            }
            LocationPrompts++;
            StageTag.Text=$"定位检查   {LocationPrompts} / 2";
            Cue.Text=LocationPrompts==1?"轻闭右眼":"轻闭左眼";
            CueNote.Text=tail.Fixture?"构造验证，无需跟做":"轻闭一次就放松，另一只眼可以跟着眯";
        }
        if(LocationPrompts!=0 && elapsed>=Clock.T(LocationPrompts*5000+3000))
        {
            Cue.Text="自然看屏幕";
            CueNote.Text="照常眨眼，无需补做";
        }
        TimeText.Text=$"还剩 {Math.Ceiling(15-Clock.Ms(elapsed)/1000)} 秒";
        Progress.Width=875*Clock.Ms(elapsed)/15000;
    }
    private long searchAt;

    private void AdaptiveTick()
    {
        var tick=tail!.Advance();
        int slot=tick.Slot;
        if(tick.Step==PaceStep.Done)
        {
            finishedAt=tail.StartTime+tick.Elapsed;
            EndTail(presented.Count==6);
            return;
        }
        if(tick.Step is PaceStep.Present or PaceStep.Skip)
        {
            if(presented.Count!=slot-2) throw new InvalidOperationException();
            if(tick.Step==PaceStep.Skip) skipped|=1<<slot;
            presented.Add(new(tick.Cue,order[slot-2]));
        }
        bool skip=(skipped & (1<<slot))!=0 || tail.Damaged(slot);
        bool shown=slot>=2 && !skip && tick.Cue!=0;
        var side=shown && tick.Elapsed-tick.Cue<Clock.T(2200)?order[slot-2]:Side.None;
        bool relaxing=shown && order[slot-2]!=Side.None && side==Side.None;
        StageTag.Text=$"第 {slot+1} / 8 段   ·   "+(skip?"本段已跳过":side==Side.None?"自然观看":"动作提示");
        Cue.Text=side switch { Side.Left=>"轻闭左眼",Side.Right=>"轻闭右眼",_=>"自然看屏幕" };
        CueNote.Text=skip?"请继续自然观看，不用补做":tail.Fixture?"构造验证，无需跟做":
            relaxing?"自然放松即可，不用重复":side==Side.None?"照常眨眼，程序会自动等待":"轻闭一次就放松，另一只眼可以跟着眯";
        TimeText.Text=$"已观察 {(int)(Clock.Ms(tick.Elapsed)/1000)} 秒";
        Progress.Width=875*Clock.Ms(tick.Elapsed)/AdaptivePace.LimitMs;
    }

    private void SegmentTick(long now,long delta)
    {
        int slot=PersonalTrial.Slot(delta);
        bool missed=tail!.Damaged(slot);
        if(slot>=2 && presented.Count==slot-2 && delta>=PersonalTrial.PromptAt(slot))
        {
            if(!tail.CanPrompt(slot,now)) skipped|=1<<slot;
            // A skipped slot records the planned side and decision time only.
            presented.Add(new(delta,order[slot-2]));
        }
        bool skip=missed || (skipped & (1<<slot))!=0;
        bool shown=slot>=2 && presented.Count==slot-1 && !skip;
        var side=shown?order[slot-2]:Side.None;
        StageTag.Text=$"第 {slot+1} / 8 段   ·   "+(skip?"本段已跳过":side==Side.None?"自然观看":"动作提示");
        Cue.Text=side switch { Side.Left=>"轻闭左眼",Side.Right=>"轻闭右眼",_=>"自然看屏幕" };
        CueNote.Text=skip?"请继续自然观看，不用补做":tail.Fixture?"构造验证，无需跟做":
            side==Side.None?"照常眨眼即可":"轻闭一次就放松，另一只眼可以跟着眯";
    }

    internal void TailTick()
    {
        if(!tailBusy || ending || tail==null) return;
        try
        {
            long now=tail.Now;
            if(tail.Completion.IsCompleted) { EndTail(false);return; }
            if((tail.Guided || tail.RightOnly) && ((!test && !IsActive) || !tail.CheckPulse())) { EndTail(false);return; }
            if(tail.CheckOnly)
            {
                if((!test && !IsActive) || !tail.CheckPulse()) { EndTail(false);return; }
                if(buffer!=null)
                {
                    if(now-started>=Clock.T(35000)) { EndTail(false);return; }
                    if(!tail.Take(buffer!)) return;
                    Array.Clear(buffer!);
                    // Explicit single start on the home page. No image is drawn.
                    // Gate on a fresh input and discard this warmup frame.
                    if(!tail.Confirm(tail.Now)) return;
                    buffer=null;
                    Device.Text=tail.Fixture?"摄像头已关闭":"Tail 2S 检查中";
                    if(tail.LocationOnly || tail.TrackingOnly)
                    {
                        searchAt=previousTick=tail.Now;
                        StageTag.Text="正在定位双眼";
                        return;
                    }
                    StageTag.Text="双眼测量检查";
                    TimeText.Text="还剩 20 秒";
                    Console.WriteLine("CHECK fresh input, timing started");
                    return;
                }
                if(tail.LocationOnly || tail.TrackingOnly) { LocationTick(now);return; }
                long elapsed=now-tail.StartTime;
                if(elapsed>=Clock.T(2500) && (tail.LastAt==0 || now-tail.LastAt>Clock.T(500)))
                { EndTail(false);return; }
                if(elapsed>=Clock.T(20000))
                {
                    finishedAt=now;
                    EndTail(true);
                    return;
                }
                TimeText.Text=$"还剩 {Math.Ceiling(20-Clock.Ms(elapsed)/1000)} 秒";
                Progress.Width=875*Clock.Ms(elapsed)/20000;
                return;
            }
            if(State==PageState.Preview)
            {
                if(tail.PreviewOnly && ((!test && !IsActive) ||
                    (firstDraw==0 ? now-started>=Clock.T(16000) :
                        now-firstDraw>=Clock.T(30000) || now-lastDraw>=Clock.T(2000))))
                { EndTail(false);return; }
                if(now-started>=Clock.T(60000)) { EndTail(false);return; }
                if(tail.Take(buffer!))
                {
                    bitmap!.WritePixels(new Int32Rect(0,0,640,360),buffer!,640*4,0);
                    Raster.Source=bitmap;
                    Array.Clear(buffer!);
                    displayedAt=now;
                    Device.Text=tail.Fixture?"摄像头已关闭":"Tail 2S 预览中";
                    if(tail.PreviewOnly)
                    {
                        if(firstDraw==0)
                        {
                            firstDraw=now;
                            Console.WriteLine("PREVIEW first frame displayed");
                        }
                        else longestDrawGap=Math.Max(longestDrawGap,now-lastDraw);
                        lastDraw=now;
                        PreviewDraws++;
                        RasterNote.Text=$"头顶朝上，双眼都在画面内即可     ·     {Math.Ceiling(30-Clock.Ms(now-firstDraw)/1000)} 秒后停止";
                    }
                    else RasterNote.Text="画面左边是你的右眼，右边是左眼。预览不计入观察。";
                    Go.IsEnabled=true;
                }
                if(displayedAt!=0 && now-displayedAt>=Clock.T(250))
                {
                    Go.IsEnabled=false;
                    Raster.Source=null;
                    Array.Clear(buffer!);
                    bitmap!.WritePixels(new Int32Rect(0,0,640,360),buffer!,640*4,0);
                    displayedAt=0;
                    RasterNote.Text="画面已过时，等待新画面";
                }
                return;
            }
            if(tail.PreviewOnly) { EndTail(false);return; }
            if((tail.Guided || tail.RightOnly) && tail.StartTime==0)
            {
                if(tail.ExpireOpening(now)) { EndTail(false);return; }
                var remaining=Math.Ceiling((OpeningSummary.LimitMs-Clock.Ms(now-previousTick))/1000);
                TimeText.Text=$"最多等 {Math.Max(1,remaining)} 秒";
                return;
            }
            if(waitingForEyes)
            {
                waitingForEyes=false;
                StageTag.Text="自然观看";
                previousTick=tail.StartTime;
                // The callback accepting the fourth pair can run between
                // reading the UI clock and acquiring the pulse lock.
                if(tail.RightOnly) now=tail.Now;
                if(!tail.RightOnly) Console.WriteLine("SAMPLE ready, opening excluded");
            }
            long delta=now-tail.StartTime;
            if(now<previousTick || now-previousTick>Clock.T(160) ||
                delta>Clock.T(2500) && (tail.LastAt==0 || now-tail.LastAt>Clock.T(500) ||
                    !tail.Guided && !tail.RightOnly && (tail.LastGoodAt==0 || now-tail.LastGoodAt>Clock.T(2000))))
            { EndTail(false);return; }
            previousTick=now;
            if(tail.RightOnly) { RightTick();return; }
            if(tail.Adaptive) { AdaptiveTick();return; }
            if(delta>=Clock.T(50000))
            {
                finishedAt=now;
                EndTail(presented.Count==6 && (tail.Guided ||
                    !tail.Interrupted && now-tail.LastAt<Clock.T(100) && now-tail.LastGoodAt<Clock.T(100)));
                return;
            }
            if(tail.Guided) SegmentTick(now,delta);
            else if(presented.Count<6 && delta>=Clock.T(20000+5000*presented.Count))
            {
                if(presented.Count==0 && !tail.HasControl(now)) { EndTail(false);return; }
                var side=order[presented.Count];
                Cue.Text=side switch { Side.Left=>"轻闭左眼",Side.Right=>"轻闭右眼",_=>"自然看屏幕" };
                CueNote.Text=tail.Fixture?"构造验证，无需跟做":side==Side.None?"照常眨眼即可":"按平时习惯轻闭一次，随后放松";
                presented.Add(new(delta,side));
                StageTag.Text=$"动作提示   {presented.Count} / 6";
            }
            else if(delta>=Clock.T(3000) && presented.Count==0) StageTag.Text="自然观看";
            TimeText.Text=$"还剩 {Math.Ceiling(50-Clock.Ms(delta)/1000)} 秒";
            Progress.Width=875*Clock.Ms(delta)/50000;
        }
        catch { EndTail(false); }
    }
    private void TailDiscard()
    {
        rightSummary=null;
        var reason=tail!.LocationFailure;
        if(waitingForEyes && tail.StartTime==0 && tail.Lost) reason=LocationStop.Opening;
        if(tail.Guided && reason!=LocationStop.None) Console.WriteLine("LOCATION_STOP "+reason);
        pending=null;
        tail.Clear();
        presented.Clear();
        var detail=reason switch
        {
            LocationStop.Opening=>(OpeningResult?.Detail??"双眼定位尚未就绪。")+"\n未开始计时。",
            LocationStop.NoReturn=>"定位中断后，等待时间内没有重新检测到人脸。",
            LocationStop.Unstable=>"重新检测到了人脸，但双眼测量未能及时稳定下来。",
            LocationStop.Position=>"重新检测到了人脸，但眼睛位置与中断前相差较大。",
            LocationStop.Scale=>"重新检测到了人脸，但测到的眼宽与中断前相差较大。",
            _=>tail.Lost?"未检测到人脸。":""
        };
        Explain(PageState.Result,"观察已停止",detail+"已丢弃本次资料。",null,"关闭","未保存");
    }

    private async void EndTail(bool complete)
    {
        normal=complete && !ending;
        if(ending || !tailBusy) return;
        ending=true;
        timer.Stop();
        Go.IsEnabled=true;
        ClearImage();
        if(tail?.PreviewOnly==true) Explain(PageState.Result,"正在停止预览","正在关闭视频采集。",null,null,"仅预览");
        else Explain(PageState.Result,"正在停止","等待采集与识别端退出。",null,null,"不再接收样本");
        bool released=false;
        try
        {
            tail!.Stop();
            await tail.Completion.ConfigureAwait(false);
            released=true;
        }
        catch { released=false; }
        // Offscreen tests can start without a DispatcherSynchronizationContext.
        // Only the window thread may update the controls or honor a pending close.
        if(await Dispatcher.InvokeAsync(()=>FinishTail(released)))
            await Dispatcher.InvokeAsync(Close);
    }

    private bool FinishTail(bool released)
    {
        tailBusy=false;
        ending=false;
        Device.Text=released?"摄像头已关闭":"释放未确认";
        if(tail!.RightOnly) return FinishRight(released);
        if(tail!.Guided)
        {
            PreviewReleased=released;
            if(released && (normal || tail.LocationFailure==LocationStop.Opening))
            {
                OpeningResult=tail.ReadOpening();
                if(OpeningResult!=null) Console.WriteLine(OpeningResult.Log);
            }
        }
        if(tail!.CheckOnly)
        {
            PreviewReleased=released;
            if(released && normal && !tail.Lost) CheckSummary=tail.Summary(finishedAt);
            tail.Clear();
            if(!released)
                Explain(PageState.Error,"检查未正常结束","请关闭窗口，程序不会自动重试。",null,"关闭","未形成测量汇总");
            else if(tail.TrackingOnly && CheckSummary!=null)
            {
                bool complete=CheckSummary.StartsWith("TRACKING status=complete ");
                Explain(PageState.Result,complete?"眼周跟踪对照结束":"眼周跟踪对照提前结束",
                    (complete?"已完成 30 秒自然观看。":"未能及时取得稳定的双眼定位，无需补做。")+
                    "\n摄像头和模型已关闭。只保留技术汇总，没有保存画面或逐帧数字。",
                    null,"关闭","仅技术汇总");
            }
            else if(tail.LocationOnly && CheckSummary!=null)
            {
                bool complete=CheckSummary.StartsWith("LOCATION status=complete ");
                Explain(PageState.Result,complete?"定位检查结束":"定位检查提前结束",
                    (complete?"两次提示已显示。":"未能及时取得稳定的双眼测量，不用补做。")+
                    "\n摄像头和模型已关闭。只记录了技术汇总，没有保存画面或逐帧数字。",
                    null,"关闭","仅技术汇总");
            }
            else if(CheckSummary!=null)
                Explain(PageState.Result,"检查完成","摄像头和识别模型已关闭。没有保存画面或逐帧数据。",null,"关闭","仅技术汇总");
            else
                Explain(PageState.Result,"检查已停止",tail.Lost?"未检测到人脸，本次检查已结束。":"本次检查提前结束。",null,"关闭","未形成测量汇总");
            return closeAfterStop;
        }
        if(tail!.PreviewOnly)
        {
            PreviewReleased=released;
            tail.Clear();
            Console.WriteLine(FormattableString.Invariant($"PREVIEW draws={PreviewDraws} spanMs={Clock.Ms(lastDraw-firstDraw):F0} maxGapMs={Clock.Ms(longestDrawGap):F1} confirmed={PreviewConfirmed} released={released}"));
            if(released)
                Explain(PageState.Result,PreviewDraws>0?"预览已结束":"未显示画面，预览已停止",
                    "摄像头已关闭，没有保存画面。",null,"关闭","仅预览");
            else
                Explain(PageState.Error,"预览未正常完成","未能确认采集正常结束。请关闭窗口，程序不会自动重试。",null,"关闭","未保存");
            return closeAfterStop;
        }
        if(!released)
        {
            tail!.Clear();
            presented.Clear();
            Explain(PageState.Error,"观察中断，未保存","采集或识别端未能正常结束。请核对退出状态。",null,"关闭","观察异常");
        }
        else if(normal && !tail!.Lost && tail.Guided)
        {
            try { ReviewSegments(); }
            catch
            {
                pending=null;
                tail.Clear();
                presented.Clear();
                Explain(PageState.Error,"分段核对未通过","临时数字已丢弃。",null,"关闭","未保存");
            }
        }
        else if(normal && !tail!.Lost && !tail.Interrupted && tail.LastAt<=finishedAt && finishedAt-tail.LastAt<Clock.T(100))
        {
            Explain(PageState.Review,"这次按提示完成了吗？",
                $"共 {tail.Count} 帧，其中 {tail.MeasuredPairs} 帧可及时测到双眼分数和暗带。\n这只反映测量情况。关闭时清空全部临时数字。",
                "丢弃本次",null,"来源已关闭   /   仅本次");
        }
        else TailDiscard();
        return closeAfterStop && released;
    }
}
