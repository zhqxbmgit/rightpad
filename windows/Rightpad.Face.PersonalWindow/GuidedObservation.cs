using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

internal partial class ObservationWindow
{
    private readonly EyeVault? library;
    private readonly Func<EyeVault>? testVault;
    private PersonalTrial? pending;
    internal string? SavedSummary { get; private set; }
    private static string ObservationSummary(PersonalTrial trial,Analysis result)
    {
        if(trial.Bounds==null) return result.Summary;
        var blocks=CurveRun.Read(trial).Blocks;
        int prompted=blocks.Count(b=>b.Window.Prompt!=Rightpad.Face.EyeStudy.Side.None);
        int unique=blocks.Count(b=>b.Reviewed.Status==MatchStatus.Candidate);
        return $"完整 {result.Segments} / 8 段   ·   完整轻闭提示 {prompted} 段   ·   单段候选 {unique} 个";
    }

    private void ReviewSegments()
    {
        pending=tail!.MakeTrial(new(Review.Uncertain,finishedAt-tail.StartTime,presented.ToArray()),skipped);
        tail.Clear();
        presented.Clear();
        var result=pending.Analyze();
        if(result.Segments==0)
        {
            pending=null;
            Explain(PageState.Result,"这次没有完整片段","临时数字已清空，不用补做。",null,"关闭","未保存");
            return;
        }
        if(!result.Windows.Where((w,i)=>result.Included(i)).Any(w=>w.Prompt!=Rightpad.Face.EyeStudy.Side.None))
        {
            GuidedAnswer(false);
            return;
        }
        Explain(PageState.Review,"显示的轻闭提示都完成了吗？",
            $"共 {result.Segments} / 8 段完整。程序跳过的不用算，另一只眼跟着眯也算完成。\n记不清时选「有跳过或不确定」。回答不会保存资料。",
            "丢弃本次",null,"观察结束   /   摄像头和模型已关闭");
    }

    private void GuidedAnswer(bool followed)
    {
        if(!PreviewReleased || !normal || tail is not { Guided:true } || !Stopped || pending==null)
            throw new InvalidOperationException();
        var trial=pending with {Labels=pending.Labels with {Answer=followed?Review.Followed:Review.Uncertain}};
        pending=null;
        var result=trial.Analyze();
        string text=ObservationSummary(trial,result)+(followed?"":"（动作不确定）");
        if(result.Segments<8) text+="\n跳过的片段仅留时间和缺测标记，不保留眼部数值。";
        if(choice==SampleChoice.Once)
        {
            Explain(PageState.Result,"观察结束，未保存",text+"\n三套旧算法已在内存中回放。临时数字已清空。",null,"关闭","仅本次");
            return;
        }
        pending=trial;
        Explain(PageState.Choice,"要保留这场眼部数字吗？",text+
            "\n用当前账户加密保存逐帧眼部测量、提示时间和回答，仅供本机离线对照。"+
            "\n7 天后停止使用，再次打开资料时清理。也可以提前删除。"+
            "\n不会保留画面或声音，无法从数字重新裁图。","丢弃本次","确认保留数字","尚未保存   /   不用于训练");
    }

    private void SaveTrial()
    {
        if(choice!=SampleChoice.Comparison || pending==null || !PreviewReleased || !normal ||
            tail is not { Guided:true } || !Stopped || pending.Fixture!=tail.Fixture || (!test && !IsActive))
            throw new InvalidOperationException();
        var result=pending.Analyze();
        var summary=ObservationSummary(pending,result);
        var adaptive=pending.Bounds==null?null:CurveRun.Read(pending);
        var states=string.Join(",",result.Windows.Select((p,i)=>
            (pending.Skipped!.Value & (1<<i))!=0?"Skipped":!result.Included(i)?"Excluded":$"{p.Prompt}-{p.State}-{p.Changes}"));
        var local=$"answer={pending.Labels.Answer} frames={result.Trace.Length} legacyCandidates={result.Candidates} "+
            $"segments={result.Segments} missing={pending.Missing} recovering={pending.Recovering} "+
            $"windows={states} all={result.Totals(false)} uncommanded={result.Totals(true)}";
        if(adaptive!=null)
        {
            var desc=adaptive.Blocks.Select(b=>
                $"{b.Slot+1}-{b.Window.Prompt}-{b.Reviewed.Status}-lag{Clock.Ms(b.Window.Start-b.Begin):F0}-post{Clock.Ms(b.Window.End-b.Window.Start):F0}");
            local+=$" adaptive={string.Join(",",desc)}";
        }
        using var store=tail.Fixture?testVault!():EyeVault.Personal();
        store.Save(pending);
        SavedSummary=local;
        pending=null;
        Badge.Text="已加密";
        Explain(PageState.Result,"本场数字已保留",summary+
            "\n已核对加密文件和三套旧算法的逐帧回放。候选数不代表正确次数。"+
            "\n可在「我的眼部资料」查看或删除。",null,"关闭","仅本机离线对照   /   不用于训练");
    }

    private void TrialDetail(Guid id,string name)
    {
        string text;
        try
        {
            var bundle=library!.Read(id);
            var result=bundle.Trial.Analyze();
            string answer=bundle.Trial.Labels.Answer==Review.Followed?"按提示完成":"有跳过或不确定";
            text=$"{answer}   ·   {ObservationSummary(bundle.Trial,result)}\n"+
                $"未定位 {bundle.Trial.Missing} 帧，重新定位中 {bundle.Trial.Recovering} 帧，均不用于判定。\n"+
                $"按 A4、左 L3 右 A4、第五版排列，回放报告次数为 {result.Totals(false)}。\n"+
                $"其中，自然观看对照内分别为 {(result.Quiet.Any()?result.Totals(true):"无完整对照")}。次数不能当作准确率。\n"+
                $"到期时间　{bundle.Header.Expires.ToLocalTime():yyyy-MM-dd HH:mm}　到期后再次打开资料时清理。";
        }
        catch(Exception ex) when(EyeVault.Damaged(ex))
        {
            text="本场已过期、损坏或版本不兼容，无法回放。仍可删除这场资料。";
        }
        Explain(PageState.Detail,name,text,"返回列表","删除这场资料","本机离线回放   /   不用于训练",danger:true);
    }

    private void LibraryAct(object sender)
    {
        switch(State)
        {
            case PageState.Library:
                if(sender==Back) { Close();return; }
                page+=sender==Extra?-1:1;
                Library();
                break;
            case PageState.Detail:
                if(sender==Back) { Library();return; }
                Explain(PageState.Delete,"确定删除这场眼部资料吗？",
                    "将删除本场加密文件，包括逐帧数字、提示时间和回答。删除后无法恢复。\n未生成模型或备份。其他场次不受影响。","确认删除","取消",caption);
                Back.Tag="danger";
                break;
            case PageState.Delete:
                if(sender==Back) { library!.Delete(current);Library(); }
                else Detail(current,caption);
                break;
            default: Close();break;
        }
    }
}
