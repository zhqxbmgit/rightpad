using System;
using System.Windows;
using System.Windows.Controls;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal partial class ValidationWindow
{
    private void CompetitionPage(OutcomeView view)
    {
        var round = view.Round;
        var decision = round.Decision!;
        var report = view.Result.Check!;
        bool small = Surface.ActualHeight < 590 || Surface.ActualWidth < 1080;
        string Key(FaceAction a) => KeyDirectory.Full(round.Plan[a].Binding);
        var live = Session!.Snapshot;
        var retry = new CheckRequest(live.Version,live.TargetRevision,live.Practice.CheckNumber+1,
            round.Action,view.Current);
        var again = Command("CheckAgain",view.Crowd ? CrowdHint : "重新检查"+Names[(int)round.Action],() =>
        {
            if (Session is not { } sim || !ReferenceEquals(sim.Snapshot.Practice.Last,view.Result) ||
                !sim.StartCheck(retry)) return;
            SelectAction(round.Action);
        },!view.Crowd && live is { Confirmed:true, Mode:SimulationMode.Running, Practice.Check:null } && live.Facts.Evaluated != null);
        again.BorderBrush = again.Foreground = Ink("Amber");
        if (view.Wrong)
        {
            Layout(OutcomePage,Auto,Star,Star,Star,Star,Star,Auto,Auto);
            Header("动作误认");
            var left = round.Action < view.Actual ? round.Action : view.Actual;
            var right = left == round.Action ? view.Actual : round.Action;
            TextBlock Role(FaceAction action, string text)
            {
                var cell = Caption(text,true);
                cell.Foreground = Ink(action == round.Action ? "CheckBlue" : "Amber");
                return cell;
            }
            TextBlock Label(FaceAction a) =>
                Role(a,Names[(int)a]+(a == round.Action ? " · 检查目标" : " · 实际触发"));
            TextBlock Value(FaceAction a) =>
                Role(a,$"触发时 {decision.Signals[a]:0.##}%");
            TextBlock Threshold(FaceAction a) => Caption($"触发线 {round.Plan[a].Trigger}%");
            Put(1,Line((Label(left),1),(Label(right),1)));
            Put(2,Line((Value(left),1),(Value(right),1)));
            Put(3,Line((Threshold(left),1),(Threshold(right),1)));
            Put(4,Line((Caption(Key(left)),1),(Caption(Key(right)),1)));
            Put(5,Caption($"{Key(view.Actual)} {view.KeyState} · 建议保留参数重新检查"));
            Put(6,again);
            Button Edit(FaceAction action) => Command("Adjust"+action,"调整"+Names[(int)action],
                () => SelectAction(action));
            Put(7,Line((Edit(left),1),(Edit(right),1)));
            return;
        }

        string[] lines = [];
        for (int i=0;i<5;i++)
        {
            var action = (FaceAction)i;
            if (decision.Includes(action))
                lines = [.. lines,Names[i]+" · "+Key(action)+" 未按下"];
        }
        if (report.HeldMask == 0) lines = [.. lines,"当时无模拟键"];
        for (int i=0;i<5;i++)
        {
            if ((report.HeldMask & (1 << i)) == 0) continue;
            var action = (FaceAction)i;
            lines = [.. lines,"当时 "+Key(action)+(round.Plan[action].Mode == TriggerMode.Toggle ?
                " 仍然锁定" : " 仍然按下")];
        }
        var heights = new GridLength[lines.Length+4];
        Array.Fill(heights,Star);
        heights[0] = heights[^1] = Auto;
        Layout(OutcomePage,heights);
        Header("动作冲突");
        Put(1,Caption("同时达标，本次未新增按键",true));
        int row = 2;
        foreach (string line in lines)
        {
            var text = Caption(line);
            if (small) text.FontSize = 17;
            if (line.Contains("仍然")) text.Foreground = Ink("Amber");
            Put(row++,text);
        }
        Put(row++,Caption($"本次播放累计冲突 {view.Conflicts} 次"));
        Put(row,again);
    }
}
