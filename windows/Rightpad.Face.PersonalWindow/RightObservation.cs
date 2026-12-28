using System.Windows;
using System.Windows.Media;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.Natural;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.PersonalWindow;

internal partial class ObservationWindow
{
    private readonly Side[] rightOrder=[Side.Right,Side.None,Side.Left,Side.Right];
    private RightSummary? rightSummary;
    internal bool RightFinished { get; private set; }

    private void RightHome()
    {
        Title="rightpad · 右眼信号观察";
        if(!tail!.Fixture)
            do { Random.Shared.Shuffle(rightOrder); }
            while(rightOrder.Zip(rightOrder.Skip(1)).Any(x=>x.First==x.Second));
        Explain(PageState.Home,"看一看右眼信号  ·  38 秒",
            (tail.Fixture?"本次只用构造数据，无需跟做。":"点「开始预览」后才打开 Tail 2S 和本机模型。")+
            "\n照常眨眼。看到大字提示时，轻闭指定的眼睛一次就放松，另一只眼可以跟着眯。"+
            "\n右眼有信号时会亮灯。左眼提示用来观察误报。没亮也不用再做。"+
            "\n随时可以停止，切换窗口会结束。结果只在这里显示，不保存。",
            null,"开始预览","只观察右眼信号","不训练   /   不发送按键");
    }

    private void RightTick()
    {
        var s=tail!.PollRight();
        if(s.Done) { EndTail(true);return; }
        bool active=s.Cue!=0 && !s.Skip && s.Elapsed-s.Cue<T(2200);
        Side cue=active?rightOrder[s.Slot-1]:Side.None;
        string stage=s.Skip?"本段跳过":cue!=Side.None?"动作提示":"自然观看";
        StageTag.Text=$"第 {s.Slot+1} / 5 段   ·   {stage}";
        Cue.Text=cue switch { Side.Left=>"轻闭左眼",Side.Right=>"轻闭右眼",_=>"自然看屏幕" };
        CueNote.Text=s.Skip?"正常看屏幕即可，不用补做":tail.Fixture?"构造验证，无需跟做":
            cue==Side.None?"放松，照常眨眼":"轻闭一次就放松，另一只眼可以跟着眯";
        RightSignal.Visibility=Visibility.Visible;
        RightSignal.Background=(Brush)FindResource(s.Flash?"Gold":"Slate");
        SignalText.Foreground=SignalDot.Fill=(Brush)FindResource(s.Flash?"Ink":"Muted");
        SignalText.Text=s.Flash?"检测到右眼信号":s.Skip?"本段暂停":!s.Ready?"正在建立参考":
            !s.Fresh?"等待双眼测量":"右眼信号灯";
        TimeText.Text=$"还剩 {Math.Ceiling((RightCourse.DurationMs-Ms(s.Elapsed))/1000)} 秒";
        Progress.Width=875*Ms(s.Elapsed)/RightCourse.DurationMs;
    }

    private bool FinishRight(bool released)
    {
        PreviewReleased=released;
        RightSignal.Visibility=Visibility.Collapsed;
        try
        {
            if(released && normal && !tail!.Lost && !closeAfterStop && (test || IsActive && WindowState!=WindowState.Minimized))
                rightSummary=tail.FinishRight(rightOrder);
        }
        catch(InvalidOperationException) { rightSummary=null; }
        finally { tail!.Clear(); }
        RightFinished=rightSummary!=null;
        if(!released)
            Explain(PageState.Error,"未确认正常退出","已丢弃本次结果。请关闭窗口，程序不会自动重试。",
                null,"关闭","未保存");
        else if(rightSummary is not {} s)
            Explain(PageState.Result,"观察已停止",tail.LocationFailure==LocationStop.Opening?
                "未能及时定位双眼，没有开始计时。":"本次已丢弃，无需补做。",null,"关闭","未保存");
        else if(s.RightWindows+s.LeftWindows==0)
            RightResult(false);
        else
            Explain(PageState.Review,"显示的轻闭提示都做了吗？",
                "只算屏幕上出现过的动作。另一只眼跟着眯也算完成。灯有没有亮都不影响回答。"+
                "\n记不清就选「有跳过或不确定」。回答和结果都不保存。",
                "丢弃本次",null,"观察结束   /   摄像头和模型已关闭");
        return closeAfterStop;
    }

    private void RightAnswer(object sender)
    {
        if(sender==Back) { TailDiscard();return; }
        if((sender==Followed || sender==Uncertain) && PreviewReleased && normal && Stopped && rightSummary!=null)
            RightResult(sender==Followed);
    }

    private void RightResult(bool followed)
    {
        var s=rightSummary!;
        rightSummary=null;
        static string Rate(int count,int n)=>n==0?"无可比段":$"{count} / {n} 段";
        string left=s.LeftWindows==0?"无可比段":$"{s.Lead.Left} 次";
        string active=followed?
            $"右眼提示后只报一次    {Rate(s.Lead.Sole,s.RightWindows)}    ·    多报 {s.Lead.Multiple} 段\n"+
            (s.Lead.Sole==0?"":$"其中有 {s.Lead.Early} 段在检测到收窄后 180 毫秒内收到了判向所需的测量。\n")+
            $"左眼提示后报右眼    {left}    ·    提示前或超过时限 {s.Lead.Outside} 次":
            s.RightWindows+s.LeftWindows==0?"没有足够的动作测量。":"动作不确定，不评判左右眼提示。";
        string natural=s.NaturalWindows==0?"自然观看没有足够的测量。":
            s.LeadTime==0?$"自然观看    无可判断时长，收到 {s.Lead.Natural} 次信号。":
            $"自然观看    {s.Lead.Natural} 次信号    ·    可判断 {Ms(s.LeadTime)/1000:F1} 秒，共 {Ms(s.NaturalTime)/1000:F1} 秒";
        string old=followed?$"原方法对照    右眼只报一次 {Rate(s.Original.Sole,s.RightWindows)}"+
            (s.NaturalWindows==0?"":s.OriginalTime==0?"    ·    自然观看无可判断时长":
                $"    ·    自然观看 {s.Original.Natural} 次，可判断 {Ms(s.OriginalTime)/1000:F1} 秒")+"\n":"";
        string omissions=$"跳过 {s.Skipped} 段    ·    中断 {s.Broken} 段    ·    测量不足 {s.Incomplete} 段"+
            (s.AlertsOutsideComparison==0?"":$"    ·    这些段内有 {s.AlertsOutsideComparison} 次信号");
        Explain(PageState.Result,"右眼信号观察结束",active+"\n"+natural+"\n"+old+omissions,
            null,"关闭","本次提示与信号的对照   /   未保存","没有发送按键");
    }
}
