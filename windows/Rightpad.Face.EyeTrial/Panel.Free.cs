using System.Windows;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private void FreeStatus(View v,bool running)
    {
        if(state is State.Ending or State.Done || guideLine==null || guideAction==null ||
            guideHint==null || guideFoot==null || guideCard==null) return;
        var step=freeStep;
        bool ready=state==State.Active && running && v.Target!=0;
        bool play=ready && step.Phase==FreePhase.Play;
        guideLine.Text=play?$"A 原版     左眼 {step.LeftCount} 次     ·     右眼 {step.RightCount} 次":
            ready && step.Seconds>0?$"开始前的检查    ·    还剩 {step.Seconds} 秒":
            "先自然看屏幕和眨眼，再按自己的节奏尝试";
        (string action,string detail)=state switch {
            State.Idle=>("自由操作","可以连续轻闭同一只眼，也可以左右快速交替"),
            State.Opening=>("正在准备","请自然看向屏幕"),
            _ when !running=>("已暂停","摄像头仍开，点「继续识别」恢复"),
            _ when v.Confirmation!=null=>("请确认当前目标","点左侧「确认当前目标」后继续"),
            _ when v.Target==0=>("正在寻找双眼","请自然看向屏幕"),
            _=>step.Phase switch {
                FreePhase.Watch=>("自然看屏幕","先不用做单眼动作"),
                FreePhase.Blink=>("正常眨眼","双眼一起眨，像平时一样就好"),
                FreePhase.Play=>("自由操作","可以连续轻闭同一只眼，也可以左右快速交替"),
                _=>("自然放松","稍后就可以自由操作")
            }
        };
        guideCard.Background=ColorOf(play?"Tint":"Slate");
        guideAction.Foreground=ColorOf(play?"Mint":ready?"Amber":"Mint");
        guideAction.Text=action;
        guideHint.Text=detail;
        guideFoot.Text=state==State.Idle?"四种方案自动统计，不用记次数，最长 5 分钟":
            play?"随时点「关闭识别」看结果，不用等满 5 分钟":"点「关闭识别」结束本次体验";
    }

    private void FreeResult(FreeStudy test)
    {
        Row(Fitted(Text("摄像头已关闭   ·   动作全部松开",font+2,"Mint",true)),compact?35:60);
        string[] names=["A 原版","B 放宽放松","C 容许波动","D 综合"];
        string Pair(int both,int total)=>total==0?"—":$"{both}/{total}";
        UIElement ScoreRow(int i) {
            FreeWay? w=i<0?null:test.Ways[i];
            string[] cells=w==null?["方案","左 / 右","同眼连续","快速换眼","紧邻双触发","检查触发"]:
                [names[i],$"{w.Starts[0]} / {w.Starts[1]}",Pair(w.Both[1]+w.Both[2],test.Same),
                    Pair(w.Both[3]+w.Both[4],test.Switch),w.Near.ToString(),w.Controls.ToString()];
            return Line(cells.Select((c,n)=>(Cell:(UIElement)Fitted(Text(c,font-2,
                w==null?"Muted":n>=4 && c!="0"?"Amber":test.Pick==i+1?"Mint":null,true)),
                Weight:n==0?1.4:n==4?1.3:1.1)).ToArray());
        }
        Row(ScoreRow(-1));
        for(int i=0;i<4;i++) Row(ScoreRow(i));
        Row(Fitted(Text(test.Note,font,"Amber",true)),compact?32:54);
        Row(Fitted(Text("连续和换眼显示两段都触发的组数 / 检出的信号组数",font-3,"Muted")),compact?27:43);
        Row(Fitted(Text("紧邻双触发可能是连点或重复。仅交回汇总数字。",font-3,"Muted")),compact?27:43);
    }
}
