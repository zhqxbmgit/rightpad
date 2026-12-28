using System.Windows;
using System.Windows.Controls;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private TextBlock? guideLine,guideAction,guideHint,guideFoot;
    private Border? guideCard;

    private bool AdvanceCue()
    {
        guideStep=session.Guide();
        if(guideStep.Cue!=Cue.Done) return false;
        Stop();
        return true;
    }

    private bool GuidePage()
    {
        Heading.Text="本次模拟   ·   A 原版";
        Row(Fitted(Text(free==null?"四方案同场对照":"四方案自由对照",font+9,null,true)),compact?48:80);
        guideLine=Text("",font+1,"Muted",true);
        Row(Fitted(guideLine),compact?40:68);
        guideAction=Text("",font*2+2,"Mint",true);
        guideHint=Text("",font+1);
        var stack=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
        stack.Children.Add(Fitted(guideAction));
        var hint=Fitted(guideHint);
        hint.Margin=new Thickness(0,compact?8:22,0,0);
        stack.Children.Add(hint);
        guideCard=new Border {Padding=new Thickness(14),Background=ColorOf("Slate"),
            CornerRadius=new CornerRadius(9),Margin=new Thickness(4),Child=Fitted(stack)};
        Row(guideCard);
        guideFoot=Text("",font,"Muted");
        Row(Fitted(guideFoot),compact?46:78);
        return true;
    }

    private void GuideStatus(View v,bool running)
    {
        if(state is State.Ending or State.Done || guideLine==null || guideAction==null ||
            guideHint==null || guideFoot==null || guideCard==null) return;
        bool ready=state==State.Active && running && v.Target!=0;
        var step=guideStep;
        bool ask=ready && step.Cue is Cue.LeftEye or Cue.RightEye or Cue.Blink;
        if(state==State.Active) DeviceLabel.Text="CPU · 不留图";
        guideLine.Text=ready?$"进度   {step.Number} / {FourWays.Order.Length}       当前还剩 {step.Remaining} 秒":
            "左右眼各 4 次   ·   普通眨眼 3 次   ·   自然观看 2 段";
        (string action,string detail)=state switch {
            State.Idle=>("按提示轻闭一次","每次做完自然放松，没触发也不用补做"),
            State.Opening=>("正在准备","请自然看向屏幕"),
            _ when !running=>("已暂停","摄像头仍开，点下方「继续识别」恢复"),
            _ when v.Confirmation!=null=>("请确认当前目标","点左侧确认，再跟随下一条提示"),
            _ when v.Target==0=>("正在寻找双眼","请自然看向屏幕"),
            _=>step.Cue switch {
                Cue.LeftEye=>("轻闭左眼一次","睁开后自然放松，不用补做"),
                Cue.RightEye=>("轻闭右眼一次","睁开后自然放松，不用补做"),
                Cue.Blink=>("正常眨眼一次","像平时一样，双眼一起眨"),
                Cue.Watch=>("自然看屏幕","正常观看就好，不用做单眼动作"),
                _=>("自然放松","等待下一条提示")
            }
        };
        guideCard.Background=ColorOf(ask?"Tint":"Slate");
        guideAction.Foreground=ColorOf(ask?"Amber":"Mint");
        guideAction.Text=action;
        guideHint.Text=detail;
        guideFoot.Text=state==State.Idle?"约 47 秒，结束自动关闭摄像头":"四种方案同时统计，不用记次数。";
    }

    private void StudyResult(FourWays test)
    {
        Row(Fitted(Text("摄像头已关闭   ·   动作全部松开",font+2,"Mint",true)),compact?35:60);
        string[] names=["A 原版","B 放宽放松","C 容许波动","D 综合"];
        UIElement ScoreRow(int i) {
            WayTotals? w=i<0?null:test.Ways[i];
            string[] cells=w==null?["方案","左眼","右眼","眨眼","静息","错侧 / 重复"]:
                [names[i],$"{w.Hits[0]}/{test.Completed[0]}",$"{w.Hits[1]}/{test.Completed[1]}",
                    w.Blink.ToString(),w.Quiet.ToString(),$"{w.Wrong} / {w.Repeat}"];
            var parts=cells.Select((c,n)=>(Cell:(UIElement)Fitted(Text(c,font-2,
                w==null?"Muted":n>=3 && c!="0" && c!="0 / 0"?"Amber":test.Pick==i+1?"Mint":null,true)),
                Weight:n==0?1.6:n==5?1.5:1.0)).ToArray();
            return Line(parts);
        }
        Row(ScoreRow(-1));
        for(int i=0;i<4;i++) Row(ScoreRow(i));
        Row(Fitted(Text(test.Text,font,"Amber",true)),compact?32:54);
        var baseMiss=test.Ways[0].Miss;
        int[] missing=Enumerable.Range(0,8).Select(i=>baseMiss[0][i]+baseMiss[1][i]).ToArray();
        string[] why=["未认出目标眼","只出现单帧","没有放松证据","仅一帧放松","明确否决",
            "过渡超时","左右冲突","上次触发后尚未恢复"];
        string detail=missing.Sum()==0?"右三列统计提示期间的意外触发":
            $"A 未命中 {missing.Sum()} 段，常见原因是{why[Array.IndexOf(missing,missing.Max())]}";
        Row(Fitted(Text(detail,font-3,"Muted")),compact?27:43);
        Row(Fitted(Text("仅交回计数、时长、未触发原因和建议。",font-3,"Muted")),compact?27:43);
    }
}
