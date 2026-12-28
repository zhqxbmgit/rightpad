using System.Text;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal static class ReferenceReport
{
    private static readonly string[] Names=["V5","GuardedFixed","GuardedSlow"];
    private static readonly string[] Titles=["原第五版","质量保护＋固定","质量保护＋慢更新"];

    private sealed record Episode(Mark Label,int Method,Comparison[] Frames)
    {
        internal Comparison[] Reports => Frames.Where(t=>t.Pulse(Method)!=Side.None).ToArray();
        internal int Missing => Frames.Count(t=>!t.Ready(Method));
        internal string Outcome => Reports.Length==0 ?
            Missing>0 ? "Incomplete" : Label.Intent==Side.None ? "Quiet" : "Miss" :
            Label.Intent==Side.None ? "Uncommanded" :
            Reports[0].Pulse(Method)!=Label.Intent ? "Wrong" : Reports.Length>1 ? "Repeated" : "SameSide";
        internal double? FirstReady => Frames.FirstOrDefault(t=>t.Ready(Method)) is {} r ?
            Clock.Ms(r.F.At-Frames[0].F.At) : null;
        internal double? Delay => Reports.FirstOrDefault() is {} r ? Clock.Ms(r.F.At-Frames[0].F.At) : null;
        internal string Csv() => $"{Label.Session},{Label.Name},{Label.Intent},{Names[Method]},{Label.First},{Label.Last},"+
            $"{Frames.Length},{Missing},{FirstReady},{Reports.Length},{Reports.FirstOrDefault()?.Pulse(Method)},"+
            $"{Reports.FirstOrDefault()?.F.Seq},{Delay},{Outcome}";
    }

    private static string Values(Rest? r) => r==null ? ",,," :
        $"{r.Value.L},{r.Value.R},{r.Value.BandL},{r.Value.BandR}";
    private static string Fields(ObservationResult a) =>
        $"{a.Ready},{a.Report},{a.Decision},{a.Reason},{a.Active},{Values(a.Before)},{Values(a.After)}";
    private static string Columns(string method) =>
        string.Join(",",new[]{"Ready","Pulse","Decision","Reason","Active","BeforeL","BeforeR","BeforeBandL",
            "BeforeBandR","AfterL","AfterR","AfterBandL","AfterBandR"}.Select(name=>method+name));

    private static StreamWriter Create(string dir,string file) =>
        new(new FileStream(Path.Combine(dir,file),FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(true));

    internal static void Write(string dir,Dictionary<int,Comparison[]> all, Mark[] labels,
        Dictionary<string,Comparison[]> parts)
    {
        using var trace=Create(dir,"reference.csv");
        trace.WriteLine("session,seq,atMs,deliveredMs,track,angle,centerX,widthL,widthR,meanL,meanR,contrastL,sharpL,gaze,"+
            "scoreL,scoreR,bandL,bandR,v5Ready,v5Report,v5Decision,v5BaseL,v5BaseR,"+Columns("fixed")+","+Columns("slow"));
        foreach(var (id,rows) in all)
        foreach(var c in rows)
        {
            var f=c.F;
            var v=c.Input.Scene;
            var p=c.Original.Probe;
            trace.WriteLine($"{id},{f.Seq},{Clock.Ms(f.At)},{Clock.Ms(f.Received)},{v.Track},{v.Angle:F3},"+
                $"{(v.L.X+v.R.X)/2:F2},{v.L.Width},{v.R.Width},{v.Left.Mean},{v.Right.Mean},"+
                $"{v.Left.Contrast},{v.Left.Sharpness},{v.Gaze},{f.Left.Score},{f.Right.Score},{f.Left.BandPct},{f.Right.BandPct},"+
                $"{p.Available},{c.Original.Report},{p.State},{p.BaseL},{p.BaseR},{Fields(c.Fixed)},{Fields(c.Adaptive)}");
        }
        using var events=Create(dir,"episodes.csv");
        events.WriteLine("session,name,expected,method,firstSeq,lastSeq,frames,unavailable,firstReadyMs,reports,side,firstReportSeq,delayMs,outcome");
        var episodes=labels.SelectMany(l=>Enumerable.Range(0,3).Select(m=>new Episode(l,m,parts[l.Name]))).ToArray();
        foreach(var e in episodes) events.WriteLine(e.Csv());
        using var md=Create(dir,"summary.md");
        md.WriteLine("# P2 构造数据 · 自然参考与环境变化");
        md.WriteLine();
        md.WriteLine($"{all.Count} 场、{all.Values.Sum(g=>g.Length)} 帧、{labels.Length} 段。仅构造数字和内存灰度条。未用真人、模型、相机或按键。以同任务 reference.log 末行 PASS 为完成标志。");
        md.WriteLine();
        md.WriteLine("| 方法 | 左同向/漏/不完整 | 右同向/漏/不完整 | 无指令有报告/无报告但不完整 | 反向/重复段 | 可用秒 | 不可用秒 |");
        md.WriteLine("|---|---|---|---|---|---|---|");
        double common=0;
        foreach(var scene in all.Values)
        for(int i=1;i<scene.Length;i++)
        {
            double dt=Clock.Ms(scene[i].F.At-scene[i-1].F.At);
            if(dt<=50 && Enumerable.Range(0,3).All(scene[i-1].Ready)) common+=dt;
        }
        for(int m=0;m<3;m++)
        {
            var subset=episodes.Where(e=>e.Method==m).ToArray();
            int Count(string outcome,Side? side=null) =>
                subset.Count(e=>e.Outcome==outcome && (side==null || e.Label.Intent==side));
            string Totals(Side side) => $"{Count("SameSide",side)}/{Count("Miss",side)}/{Count("Incomplete",side)}";
            double on=0,off=0;
            foreach(var scene in all.Values)
            for(int i=1;i<scene.Length;i++)
            {
                double dt=Clock.Ms(scene[i].F.At-scene[i-1].F.At);
                if(dt<=50 && scene[i-1].Ready(m)) on+=dt; else off+=dt;
            }
            md.WriteLine($"| {Titles[m]} | {Totals(Side.Left)} | {Totals(Side.Right)} | {Count("Uncommanded")}/{Count("Incomplete",Side.None)} | "+
                $"{Count("Wrong")}/{Count("Repeated")} | {on/1000:F3} | {off/1000:F3} |");
        }
        md.WriteLine();
        md.WriteLine($"按区间计数。有报告优先记方向，部分不可用且无报告单列。可用时长按前帧就绪到下帧，超过 50 ms 的整段间隔统一记为缺口。三路共同可用 {common/1000:F3} 秒。含准备和故障注入。不能换算本人准确率。");
        var paired=labels.Where(l=>parts[l.Name].All(c=>c.Ready(0)&&c.Ready(1)&&c.Ready(2))).ToArray();
        md.WriteLine();
        md.WriteLine($"以下只比较三路全段就绪的 {paired.Length} 段。顺序为原第五版、保护固定、保护慢更新。");
        foreach(var side in new[]{Side.Left,Side.Right,Side.None})
        {
            var subset=paired.Where(l=>l.Intent==side).ToArray();
            string name=side==Side.None ? "无指令有报告" : side==Side.Left ? "左同向" : "右同向";
            var counts=Enumerable.Range(0,3).Select(m=>subset.Count(l=>parts[l.Name].Any(c=>c.Pulse(m)!=Side.None) &&
                (side==Side.None || parts[l.Name].First(c=>c.Pulse(m)!=Side.None).Pulse(m)==side)));
            md.WriteLine($"* {name} {string.Join("、",counts)} 段，对应构造区间共 {subset.Length} 段。");
        }
        md.WriteLine();
        md.WriteLine("| 构造段 | 原第五版 | 保护固定 | 保护慢更新 |");
        md.WriteLine("|---|---|---|---|");
        foreach(string key in new[]{"before-drift","right-after","same-start","weaker","sync","band-sensitive",
            "band-impostor","axis","held-light","relax-light","reported-hold","after-hold","again","cold-ambiguous",
            "subtle-light","after-subtle","periodic-loss","after-loss"})
        {
            string Cell(Episode e) => e.Reports.Length>0 ? $"{e.Reports[0].Pulse(e.Method)} +{e.Delay} ms" :
                e.Missing==0 ? "无报告" : e.FirstReady is >0 ? $"就绪 +{e.FirstReady} ms" :
                e.FirstReady==null ? "全段未就绪" : "中断";
            md.WriteLine($"| {key} | "+string.Join(" | ",episodes.Where(e=>e.Label.Name==key).Select(Cell))+" |");
        }
        md.WriteLine();
        md.WriteLine("时间从各构造段首帧算起。right-after 与 same-start 前六帧相同。band-sensitive 和 band-impostor 整段相同。cold-ambiguous 只有静态相容证据，不能证明确实放松。");
        md.WriteLine("periodic-loss 每秒静息时单帧丢一侧暗带，持续 6 秒。每次重做准备将全程不可用。短复核每次 380 ms 恢复，合计可用 3.72 秒。恢复时出现动作、再次缺测、转动或目标改变均撤销短复核。");
        md.WriteLine("episodes.csv 对应独立区间，reference.csv 列出逐帧输入摘要、参考前后值、判定和冻结原因。详细条件见项目 docs/T10_PERSONAL_REFERENCE_P2.md。");
    }
}
