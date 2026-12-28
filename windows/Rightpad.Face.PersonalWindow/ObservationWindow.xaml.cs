using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.Natural;
using static System.Windows.Visibility;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalWindow;

internal enum PageState { Home, Preview, Running, Review, Choice, Result, Library, Detail, Delete, Error }

internal partial class ObservationWindow : Window
{
    private readonly PrivateArea? storage;
    private PrivateArea area=>storage??throw new InvalidOperationException("No storage in observation");
    private readonly bool test;
    private readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromMilliseconds(32) };
    private readonly Stopwatch elapsed=new();
    private static readonly Side[] Tasks=[Side.Right,Side.None,Side.Left,Side.Right,Side.Left,Side.None];
    private ManagedObservation? run;
    private SampleChoice choice;
    private int sample,shown,page;
    private long previous;
    private Guid current;
    private Guid[] list=[];
    private string caption="";
    internal PageState State { get; private set; }
    internal bool Stopped => !timer.IsEnabled && run==null && !tailBusy;
    internal ObservationWindow(PrivateArea? area,bool test=false,ITailObservation? tail=null,
        EyeVault? library=null,Func<EyeVault>? testVault=null)
    {
        if ((area==null?0:1)+(tail==null?0:1)+(library==null?0:1)!=1 ||
            testVault!=null && (!test || tail is not { Guided:true,Fixture:true }))
            throw new InvalidOperationException("Separate demo, observation and library");
        this.library=library;
        this.testVault=testVault;
        storage=area;
        this.tail=tail;
        this.test=test;
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width*.95);
        Height=Math.Min(Height,SystemParameters.WorkArea.Height*.95);
        MinWidth=Math.Min(MinWidth,Width);
        MinHeight=Math.Min(MinHeight,Height);
        timer.Tick+=(_,_)=>{ if (tail==null) Tick(elapsed.ElapsedMilliseconds); else TailTick(); };
        Deactivated+=(_,_)=>LoseFocus();
        StateChanged+=(_,_)=>{ if(tail!=null && WindowState==WindowState.Minimized) LoseFocus(); };
        Closing+=(_,args)=>{
            if(tailBusy) { args.Cancel=true; closeAfterStop=true; EndTail(false); }
            else { Stop();tail?.Clear();pending=null;rightSummary=null;presented.Clear(); }
        };
        PreviewMouseDown+=(_,e)=>{
            if (e.ClickCount>1 && State!=PageState.Running) e.Handled=true;
        };
        if(library!=null)
        {
            Title="rightpad · 我的眼部资料";
            Badge.Text="本机离线对照";
            ListTitle.Text="我的眼部资料";
            Library();
        }
        else if(tail==null) Home(); else TailHome();
    }

    private void Layout(PageState state,string? back,string? go,string hint="",string? extra=null,bool danger=false)
    {
        State=state;
        RasterPanel.Visibility=Collapsed;
        Back.Tag=null;
        HomePanel.Visibility=state==PageState.Home && (tail==null || tail.Guided)?Visible:Collapsed;
        StagePanel.Visibility=state is PageState.Preview or PageState.Running?Visible:Collapsed;
        ListPanel.Visibility=state==PageState.Library?Visible:Collapsed;
        MessagePanel.Visibility=HomePanel.Visibility==Visible || StagePanel.Visibility==Visible ||
            ListPanel.Visibility==Visible ? Collapsed:Visible;
        Answers.Visibility=state==PageState.Review ? Visible:Collapsed;
        void Set(Button button,string? text)
        {
            button.Content=text;
            button.Visibility=text==null?Collapsed:Visible;
        }
        Set(Back,back);
        Set(Go,go);
        Set(Extra,extra);
        Go.Tag=danger?"danger":"primary";
        Hint.Text=hint;
    }
    private void Explain(PageState state,string title,string content,string? back,string? go,
        string label,string hint="",bool danger=false)
    {
        Layout(state,back,go,hint,danger:danger);
        Kicker.Text=label;
        Headline.Text=title;
        Message.Text=content;
    }
    private void Home()
    {
        Stop();
        page=0;
        Entries.Children.Clear();
        Layout(PageState.Home,"本机模拟资料","开始预览","无需做动作");
        Pick(SampleChoice.Once);
    }
    private void Pick(SampleChoice value)
    {
        choice=value;
        bool once=choice==SampleChoice.Once;
        Once.Tag=once?"selected":null;
        Compare.Tag=!once?"selected":null;
        OnceMark.Text=once?"✓  已选":"";
        CompareMark.Text=!once?"✓  已选":"";
        AutomationProperties.SetName(Once,"仅本次"+(once?"，已选":""));
        AutomationProperties.SetName(Compare,"保留数字用于对照"+(!once?"，已选":""));
        if(tail?.Guided==true)
        {
            Badge.Text=tail.Fixture?"构造验证":once?"仅本次":"结束后再确认";
            Info.Text=once?"本次不写入样本文件。停止或切换窗口即丢弃。不会保存画面或声音。\n仅观察，不训练模型，不发按键。":
                "仅存眼部逐帧数字、提示时间和你的回答。7 天后停用，下次打开资料时清理，可提前删除。\n当前 Windows 账户加密　%LOCALAPPDATA%\\Rightpad.Face.Personal\\Personal-v1";
            return;
        }
        Info.Text=once ? "本次不写入样本文件。预览不计入观察，随时停止即丢弃。\n演示只使用程序生成的数字，不采集图像、声音，也不发送按键。" :
            "只保存模拟眼部数字、提示、确认与配对结果。次日到期，再次打开时清理。\n本机位置　%LOCALAPPDATA%\\Rightpad.Face.Personal\\Constructed-v1";
    }
    private void Preview()
    {
        run=new(new FakeFeed(),choice);
        run.Preview();
        Layout(PageState.Preview,"取消","开始模拟观察","预览不计入观察");
        StageTag.Text="预览   /   双眼位置示意";
        EyePicture.Visibility=Visible;
        Cue.FontSize=32;
        Cue.Height=60;
        Cue.Text="屏幕左侧是右眼     ·     右侧是左眼";
        CueNote.Text="仅为方向示意，无需调整相机或姿势。";
        TimeText.Text="共 50 秒";
        Progress.Width=0;
    }
    private void Begin()
    {
        run!.ConfirmView();
        sample=shown=0;
        previous=0;
        Layout(PageState.Running,null,"停止并丢弃","模拟提示，无需做动作",danger:true);
        EyePicture.Visibility=Collapsed;
        Cue.FontSize=68;
        Cue.Height=108;
        Cue.Text="自然看屏幕";
        StageTag.Text="准备中";
        CueNote.Text="放松即可，照常眨眼";
        TimeText.Text="还剩 50 秒";
        elapsed.Restart();
        if (!test) timer.Start();
    }
    private void Stop(ExitCause why=ExitCause.Cancel)
    {
        timer.Stop();
        elapsed.Stop();
        run?.Cancel(why);
        run=null;
    }
    private void Discard(string reason,ExitCause why=ExitCause.Cancel)
    {
        Stop(why);
        Explain(PageState.Result,"本次未保存",reason+"\n本次演示的临时数字已清空。",null,"返回首页","演示已停止");
    }
    internal void LoseFocus()
    {
        if(library!=null) { if(State==PageState.Delete) Guard(Library);return; }
        if(tail!=null)
        {
            if(tailBusy) EndTail(false);
            else if(State is PageState.Review or PageState.Choice) TailDiscard();
            else if(tail.RightOnly && State==PageState.Result)
                Explain(PageState.Result,"观察已结束","窗口切换后已清空本次结果。",null,"关闭","未保存");
            return;
        }
        if (run!=null) Discard("窗口失去焦点，演示已自动结束。",ExitCause.Focus);
        else if (State==PageState.Delete) Home();
    }
    private void Fail()
    {
        Stop(ExitCause.Failure);
        Explain(PageState.Error,"操作未完成","请返回资料列表核对。写入或删除受阻时，可稍后重试。\n程序不会自动重新开始观察。","返回首页","查看模拟资料","已停止");
    }

    // All times here describe a generated stream. The UI records its own cue
    // transitions. A stall aborts instead of silently advancing through cues.
    internal void Tick(long ms)
    {
        if (State!=PageState.Running || run==null) return;
        if (ms<previous || ms-previous>160)
        {
            Discard("演示计时中断。",ExitCause.Timeout);
            return;
        }
        previous=ms;
        try
        {
            while(20L*sample+18<=ms)
                run.Receive(ManagementChecks.ExampleFrame(sample++));
            if (ms>=50000)
            {
                timer.Stop();
                elapsed.Stop();
                run.Complete(T(ms));
                if (run.Phase!=SessionPhase.Review) { Fail(); return; }
                Explain(PageState.Review,"这次按提示完成了吗？",
                    "模拟数据已生成。你可以任选一种回答来体验流程。\n确认只用于标记动作，不会自动保存。","丢弃本次",null,"模拟观察已结束   /   来源已关闭");
                return;
            }
            if (shown<6 && ms>=20000+5000*shown)
            {
                Side task=Tasks[shown++];
                run.Displayed(T(ms),task);
                if (run.Phase!=SessionPhase.Recording) { Discard("测量不足。");return; }
                StageTag.Text=$"模拟提示   {shown} / 6";
                Cue.Text=task switch { Side.Left=>"轻闭左眼",Side.Right=>"轻闭右眼",_=>"自然看屏幕" };
                CueNote.Text=task==Side.None?"照常眨眼即可":"演示动作已自动生成，你无需跟做";
            }
            else if (ms>=3000 && shown==0) StageTag.Text="模拟观察   /   自然观看";
            TimeText.Text=$"还剩 {50-ms/1000} 秒";
            Progress.Width=875*ms/50000d;
        }
        catch (Exception e) when (Recoverable(e)) { Fail(); }
    }

    private void ReviewAnswer(bool followed)
    {
        var matched=run!.Confirm(followed?Review.Followed:Review.Uncertain);
        string summary=followed?$"模拟配对得到 {matched.Count(x=>x.State==PairState.Candidate)} 个候选。":
            "这场的主动动作均保留为不确定。";
        if (!run.CanKeep)
        {
            Stop();
            Explain(PageState.Result,"演示完成，未保存资料",summary+"\n你选择了「仅本次」，临时数字已清空。",null,"返回首页","仅本次");
            return;
        }
        Explain(PageState.Choice,"保留这场模拟数字吗？",summary+
            "\n保留眼部数字、提示、确认与配对结果，只用于本机对照。\n次日到期，再次打开时清理。你也可以提前删除。",
            "丢弃本次","确认保留数字","模拟资料   /   不用于训练");
    }
    private void Save()
    {
        current=area.Keep(run!);
        Stop();
        Explain(PageState.Result,"模拟资料已保留","可在「本机模拟资料」查看或删除。\n不包含照片、声音或视频，也不会用于训练。",
            "本机模拟资料","返回首页","已写入并核对");
    }
    private void Library()
    {
        Stop();
        list=library?.Sweep()??area.Sweep();
        page=Math.Clamp(page,0,Math.Max(0,(list.Length-1)/4));
        Layout(PageState.Library,library==null?"返回首页":"关闭",(page+1)*4<list.Length?"下一页":null,
            list.Length==0?"":$"第 {page+1} / {(list.Length+3)/4} 页",page>0?"上一页":null);
        ListNote.Text=list.Length==0?"尚未保留模拟资料。选择「仅本次」不会新增记录。":
            $"共 {list.Length} 场。仅供本机对照，点击一场查看详情或删除。";
        if(library!=null) ListNote.Text=list.Length==0?"没有保留的眼部资料。":$"共 {list.Length} 场。点击查看离线回放结果或删除。7 天后到期。";
        Entries.Children.Clear();
        int index=page*4;
        foreach(var id in list.Skip(index).Take(4))
        {
            string name=library==null?$"模拟观察   ·   {area.Created(id):MM 月 dd 日   HH:mm:ss}":
                $"个人观察   ·   {library.Created(id):MM 月 dd 日   HH:mm:ss}";
            var content=new DockPanel { LastChildFill=false };
            content.Children.Add(new TextBlock { Text=name });
            var detail=new TextBlock { Text="查看详情   ›",Foreground=(System.Windows.Media.Brush)FindResource("Sky") };
            DockPanel.SetDock(detail,Dock.Right);
            content.Children.Add(detail);
            var row=new Button{ Content=content,Height=72,Margin=new(0,4,0,4),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,Name="Entry"+(index++%4) };
            AutomationProperties.SetName(row,name+" 查看详情");
            row.Click+=(_,_)=>Guard(()=>Detail(id,name));
            Entries.Children.Add(row);
        }
    }
    private void Detail(Guid id,string name)
    {
        current=id;
        caption=name;
        if(library!=null) { TrialDetail(id,name);return; }
        string text;
        try
        {
            var sample=area.Read(id);
            string answer=sample.Labels.Answer==Review.Followed?"模拟完成":"有跳过或不确定";
            text=$"模拟时长 {Ms(sample.Labels.End)/1000:0.#} 秒    ·    {sample.Input.Length} 帧    ·    {answer}\n"+
                $"共 {sample.Labels.Cues.Length} 个提示，{sample.Pairs.Count(x=>x.State==PairState.Candidate)} 个可配对候选。仅用于离线对照。\n"+
                "次日到期，再次打开时清理。\n本机位置　%LOCALAPPDATA%\\Rightpad.Face.Personal\\Constructed-v1";
        }
        catch(Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or FileNotFoundException)
        {
            text="资料到期、损坏或版本不兼容，已禁止读取。仍可删除本场残留文件。";
        }
        Explain(PageState.Detail,name,text,"返回列表","删除这场资料","本机模拟资料",danger:true);
    }
    private void AskDelete()
    {
        int count=area.Store.Inspect(current).Length;
        Explain(PageState.Delete,"确定删除这场模拟资料吗？",
            $"将删除本场的眼部数字、提示与确认、派生配对和索引，现有 {count} 个文件。\n删除后无法恢复。其他场次不受影响。",
            "确认删除","取消",caption);
        Back.Tag="danger";
    }

    private static bool Recoverable(Exception e) => e is IOException or InvalidDataException or
        UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or ArgumentException;
    private void Guard(Action action)
    {
        try { action(); }
        catch(Exception) when(library!=null)
        {
            Explain(PageState.Error,"资料操作未完成","请重新打开资料列表，核对权限和本场是否仍在。",null,"关闭","未确认完成");
        }
        catch(Exception e) when (Recoverable(e)) { Fail(); }
    }
    private void Act(object sender,RoutedEventArgs e) => Guard(()=>{
        Back.Tag=null;
        if (sender==CloseApp) { Close();return; }
        if (library!=null) { LibraryAct(sender);return; }
        if (tail!=null) { TailAct(sender);return; }
        if (sender==Once || sender==Compare) { Pick(sender==Once?SampleChoice.Once:SampleChoice.Comparison);return; }
        if (sender==Followed || sender==Uncertain) { ReviewAnswer(sender==Followed);return; }
        if (sender==Extra) { page--;Library();return; }
        bool back=sender==Back;
        switch(State)
        {
            case PageState.Home: if (back) Library(); else Preview();break;
            case PageState.Preview: if (back) Home(); else Begin();break;
            case PageState.Running: Discard("已停止模拟观察。");break;
            case PageState.Review: Discard("已丢弃本次模拟数字。");break;
            case PageState.Choice: if (back) Discard("已丢弃本次模拟数字。"); else Save();break;
            case PageState.Result: if (back) Library(); else Home();break;
            case PageState.Library: if (back) Home(); else { page++;Library(); } break;
            case PageState.Detail: if (back) Library(); else AskDelete();break;
            case PageState.Delete:
                if (back) { area.Delete(current);Library(); } else Detail(current,caption);
                break;
            case PageState.Error: if (back) Home(); else Library();break;
        }
    });
}
