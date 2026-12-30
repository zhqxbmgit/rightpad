using System.Windows;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

internal sealed partial class LessonWindow
{
    internal enum SaveStep { Offer,Confirm,Writing,Done,Failed }
    internal SaveStep SavePage {get;private set;}
    private bool withReview;
    private Task? saving;
    private long otherDown=-1;
    internal bool Shared {get;private set;}
    private void ShowSave(SaveStep phase)
    {
        SavePage=phase;
        began=Now;
        press=null;
        otherDown=-1;
    }

    private void PressOther()
    {
        otherDown=Page==Lesson.Ready && SecondButton.IsEnabled &&
            SecondButton.Visibility==Visibility.Visible && Now-began>=500_000 ? began : -1;
    }
    private void OtherClick()
    {
        long down=otherDown;
        otherDown=-1;
        if(Ended || Page!=Lesson.Ready || down!=began || Now-began<500_000 ||
            stop.IsCancellationRequested || Host.Claimed && !IsActive)return;
        ArchiveAction(true);
        Refresh();
    }
    private void ArchiveAction(bool secondary)
    {
        if(SavePage is SaveStep.Offer or SaveStep.Confirm && Now-began>=120_000_000){Abort();return;}
        switch(SavePage)
        {
            case SaveStep.Offer:
                withReview=!secondary && session.CanReview;
                ShowSave(SaveStep.Confirm);
                break;
            case SaveStep.Confirm:
                if(secondary){ShowSave(SaveStep.Offer);return;}
                ShowSave(SaveStep.Writing);
                saving=Task.Run(()=>session.Commit(withReview,stop.Token));
                break;
            case SaveStep.Done when !secondary && Clean:
                Shared=true;
                Finish();
                break;
        }
    }

    private bool ArchivePage(long age)
    {
        SecondButton.Visibility=Visibility.Collapsed;
        Tagline.Text=(Host.Claimed?"":"构造示例  ·  ")+"保留示范";
        switch(Page)
        {
            case Lesson.Welcome:
                Texts("留下这次示范，方便以后改善","按平时的习惯轻闭、松开，三轮各八项。只做示范和检查。",
                    "共约 86 秒","跟着提示做","结束取景后，你再决定是否保留双眼小图。",
                    "本次不训练、不换模型。预览画面和整张画面都不保存。","打开摄像头，先预览","退出");
                return true;
            case Lesson.Preview:
                Badge.Text=$"预览  {Math.Ceiling((60_000_000-age)/1e6)} 秒";
                Texts("先看清两只眼睛","按你自己的左右显示。看不清或出现其他人时，请停止。",
                    "保持平时的姿势","正在寻找双眼","不用睁大眼睛，准备好再点开始。",
                    "只保留你确认的示范。第三轮单独检查，本次不训练。","看清了，开始示范");
                return true;
            case Lesson.Train:
                Texts("取景已关闭","正在核对有效片段。只用第三轮检查当前 TCN。","请稍候","整理示范",
                    "不需要继续做动作。","没有确认前只在内存中处理。");
                return true;
            case Lesson.Insufficient:
                Texts("本次示范结束","摄像头已关闭。","无需继续做动作","有效示范不足",session.Insufficient,
                    "交回只报告有效示范不足。","交给助手并关闭","仅关闭");
                return true;
            case Lesson.Failed:
                Texts("示范未完成","本次没有保存示范。","","已停止","无需继续操作。","",exit:"关闭");
                return true;
            case Lesson.Ready: break;
            default:return false;
        }
        Privacy.Text=session.Saved?"示范已保存   ·   无按键":"仅本人确认后保存   ·   无按键";
        if(SavePage is SaveStep.Offer or SaveStep.Confirm && age>=120_000_000)
        {Abort();return true;}
        if(SavePage==SaveStep.Writing && saving!.IsCompleted)
        {
            try{saving.GetAwaiter().GetResult();ShowSave(SaveStep.Done);}
            catch{ShowSave(SaveStep.Failed);}
        }
        string counts=$"学习用 {session.FitCount} 段   ·   独立检查 {session.CheckCount} 段";
        void Other(string text)
        {
            SecondButton.Content=text;
            SecondButton.IsEnabled=Now-began>=500_000;
            SecondButton.Visibility=Visibility.Visible;
        }
        switch(SavePage)
        {
            case SaveStep.Offer:
                Texts("是否保留这次示范","摄像头已关闭。只保留完整片段的双眼小图、时间和提示。",counts,
                    "由你决定",session.CanReview?"检查结果可以和示范分开选择。":"本次可单独保存示范，没有可保存的检查结果。",
                    "资料只放在本机。选「不保存」会清除本次示范。",session.CanReview?"示范和检查结果":"保留示范","不保存");
                if(session.CanReview)Other("仅保留示范");
                break;
            case SaveStep.Confirm:
                Texts("请确认保存范围","已跳过不完整的片段。不会修改已有模型。",counts,
                    withReview?"示范和检查结果":"仅保留示范","保存在本机的个人资料目录。",
                    "保存与交给助手分开，备份由你自己保管。","确认保存","不保存");
                Other("返回");
                break;
            case SaveStep.Writing:
                Texts("正在写入并重新读取","请稍候。",counts,"正在核对","核对完成以后再退出。",
                    "写入中的片段不会用于识别。",exit:"停止并关闭");
                break;
            case SaveStep.Done:
                Texts("本机资料已保存",session.Assessed?"示范和独立检查结果均已保留。":"已按选择仅保留示范。",counts,
                    "已核对","原有模型保持不变。","交回只报告保留段数和保存状态，不含眼图。","交给助手并关闭","仅关闭");
                break;
            case SaveStep.Failed:
                Texts("保存未全部完成","请保留原目录，稍后检查本机资料。","",session.Saved?"示范已保存":"示范未保存",
                    session.Saved?"检查结果未能另存。":"旧资料仍保留。","本次不会自动重试。",exit:"关闭");
                break;
        }
        return true;
    }
#if ARCHIVE_CHECK
    internal void OtherFixture()
    {
        if(IsLoaded || Host.Claimed)throw new InvalidOperationException();
        PressOther();OtherClick();
    }
#endif
}
