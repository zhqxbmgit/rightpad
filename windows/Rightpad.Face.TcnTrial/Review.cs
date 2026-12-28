using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

// Per-prompt comparison only. No guessed exact frame or personal accuracy.
internal sealed class Review
{
    internal int Complete,CheckClips,Reason,Weak;
    internal readonly int[] Accepted=new int[8];
    // Expected ordered actions for each withheld prompt. Both controls are
    // valid even with many ordinary blinks and must produce no starts.
    private static string Expected(Cue c)=>c switch
    {
        Cue.Watch or Cue.Blink=>"",Cue.HoldLeft=>"L",Cue.HoldRight=>"R",_=>c.ToString()
    };
    // 0 absent, 1 matches prompt, 2 short, 3 wrong order/side,
    // 4 extra/repeated, 5 outside action period or in control.
    internal readonly int[] Old=new int[8],New=new int[8];
    internal int OldClean=>Old.Count(v=>v==1);
    internal int NewClean=>New.Count(v=>v==1);
    private static int Grade(Cue cue,string seen,bool outside)
    {
        string target=Expected(cue);
        if(outside || target.Length==0 && seen.Length!=0)return 5;
        if(target==seen)return 1;
        if(seen.Length>target.Length)return 4;
        return seen.Length<target.Length && target.Contains(seen,StringComparison.Ordinal)?2:3;
    }

    internal void Evaluate(Examples set,Neural cpu,CancellationToken stop)
    {
        try
        {
            for(int g=16;g<24;g++)
            {
                var rows=set.Groups[g];
                if(rows.Count==0)continue;
                var cue=Recorder.Plan[g].Cue;
                var lane=new Comparison();
                string a="",b="";
                bool earlyA=false,earlyB=false;
                long n=0;
                foreach(var row in rows)
                {
                    stop.ThrowIfCancellationRequested();
                    n++;
                    var v=lane.Add(new(1,n,row.Time,n,(int)(n%3)),row.Time,cpu.Predict(row.Pair,row.Time));
                    bool outside=row.Time<600_000 || row.Time>=2_900_000;
                    if(v.Control.Start!=Intent.None)
                    {a+=v.Control.Start==Intent.Left?'L':'R';earlyA|=outside;}
                    if(v.Temporal.Start!=Intent.None)
                    {b+=v.Temporal.Start==Intent.Left?'L':'R';earlyB|=outside;}
                }
                lane.Stop();
                if(!lane.Balanced)throw new InvalidDataException("Comparison");
                Old[(int)cue]=Grade(cue,a,earlyA);
                New[(int)cue]=Grade(cue,b,earlyB);
                cpu.Reset();
            }
        }
        finally{cpu.Reset();}
    }
    internal string Insight=>Reason switch
    {
        1=>"左右眼保持示范未能提供稳定的参考。",
        2 when Accepted[(int)Cue.Blink]==0=>"缺少有效的眨眼示范片段，本次未训练。",
        2 when Accepted[(int)Cue.Watch]==0=>"自然观看的有效片段不足。",
        2=>"左眼保持示范的有效片段不足。",
        3=>"右眼保持示范的有效片段不足。",
        4 when Accepted[(int)Cue.LL]+Accepted[(int)Cue.RR]==0=>"连续轻闭的有效片段不足。",
        4=>"左右换眼的有效片段不足。",
        5=>"能用于本次训练的完整动作不够。",
        _ when New[(int)Cue.Blink]==5 || New[(int)Cue.Watch]==5=>"观看或眨眼时有亮灯，请留意误触。",
        _ when Weak>0=>"按整段学习了不亮灯，请先试试普通眨眼。",
        _ when CheckClips<8=>"部分检查片段不完整，请以实际手感为准。",
        _ when New.Any(v=>v>=3)=>"时序版有额外亮灯或方向不符，请留意。",
        _ when NewClean>OldClean=>"时序版符合更多提示，仍以实际手感为准。",
        _=>"暂时保留旧 B。请按实际手感判断。"
    };
    internal string Note=>$"teach={Reason},{Complete},{CheckClips},{string.Join(",",Accepted)}"+
        $" weak={Weak} old={string.Join(",",Old)} new={string.Join(",",New)}";
}
