using System.Text;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal static class Report
{
    private static readonly string[] Names=["A4","LeftL3_RightA4","TailV5"];
    private sealed record Event(Mark Label,int Row,Tick[] Frames)
    {
        internal Tick? First(Func<Status,bool> match) => Frames.FirstOrDefault(t=>match(t.Row(Row)));
        internal Tick[] Pulses => Frames.Where(t=>t.Row(Row).Report!=Side.None).ToArray();
        internal int Valid => Frames.Count(t=>t.Row(Row).Probe.Available);
        // For a miss, later neutral frames must not extend evidence across a
        // broken attempt. On a report, use only data from its own episode.
        internal Tick? Report => Pulses.FirstOrDefault();
        internal Tick Stop => Report ?? First(s=>s.End || s.Reset || !s.Probe.Available) ?? Frames[^1];
        internal Tick? Evidence
        {
            get
            {
                var cutoff=Stop.Seq;
                return Frames.LastOrDefault(t=>t.Seq<=cutoff && t.Row(Row).Probe.Available && !t.Row(Row).Reset);
            }
        }
        internal string Outcome => Pulses.Length==0 ?
            Valid!=Frames.Length ? "Incomplete" : Label.Intent==Side.None ? "Quiet" : "NoReport" :
            Label.Intent==Side.None ? "Uncommanded" : Pulses[0].Row(Row).Report!=Label.Intent ? "Wrong" :
            Pulses.Length>1 ? "Repeated" : "SameSide";

        internal string Csv()
        {
            var first=Report;
            var direction=First(s=>s.Probe.Direction!=Side.None);
            long cutoff=Stop.Seq;
            var block=Frames.TakeWhile(t=>t.Seq<=cutoff).FirstOrDefault(t=>t.Row(Row).Reset ||
                !t.Row(Row).Probe.Available || t.Row(Row).Probe.State is
                "ReverseLocked" or "PeakOrRise" or "NoLead" or "NoSupport" or "NoNewVote" or "WaitOpen");
            // A transient gate is an observation, not necessarily why a whole
            // action was missed. Never infer an output hold from the bright UI.
            var split=Frames.FirstOrDefault(t=>t.Split);
            var signal=Frames.FirstOrDefault(t=>t.SignalSplit);
            var last=Evidence;
            var end=First(s=>s.End);
            var ready=Frames.FirstOrDefault(t=>t.Row(Row).Rearmed && (end==null || t.Seq>=end.Seq));
            var gate=block?.Row(Row).Probe.State;
            if (block?.Row(Row).Reset==true && gate=="Ready") gate="Gap65";
            string reason=first!=null ? "" : gate is "SequenceGap" or "Gap50" or "Gap65" or "NoBands" or "NoScores"
                or "Late" or "Reference" or "WaitOpen" or "ReverseLocked" ? gate : "Unknown";
            return string.Join(',', Samples.Methods,Label.Session,Label.Name,Label.Intent,Names[Row],Outcome,
                Label.First,Label.Last,Valid,Frames.Count(t=>t.Common),Frames.Length,direction?.Seq,
                direction?.Row(Row).Probe.Direction,direction?.At,first?.Seq,first?.Row(Row).Report,first?.At,first?.Delivered,
                last?.Seq,last?.At,block?.Seq,gate,reason,end?.Seq,end?.At,ready?.Seq,ready?.At,
                signal?.Seq,signal?.At,split?.Seq,split?.At,Pulses.Length,string.Join('|',Pulses.Select(t=>$"{t.Seq}/{t.Row(Row).Report}")));
        }
    }

    internal static void CheckAccounting(Dictionary<int,Tick[]> runs,Mark[] labels,Mark[] changed)
    {
        Event Row(string name,int row,bool shifted=false)
        {
            var original=labels.Single(m=>m.Name==name);
            var label=shifted ? changed.Single(m=>m.Session==original.Session && m.First==original.First) : original;
            return new(label,row,runs[label.Session].Where(t=>t.Seq>=label.First && t.Seq<=label.Last).ToArray());
        }
        var actual=Row("right-follow",0);
        var swapped=Row("right-follow",0,true);
        ReplayChecks.Require(actual.Report==swapped.Report && actual.Outcome=="SameSide" &&
            swapped.Outcome!="SameSide","labels can change only accounting");
        ReplayChecks.Require(Row("right-no-band",2).Evidence==null,"missing observation cannot borrow later rest");
        foreach(int i in new[]{0,1,2})
        {
            var failed=Row("missing-eye",i);
            ReplayChecks.Require(failed.Evidence?.Seq==failed.Label.First &&
                failed.Stop.Seq==failed.Label.First+1,"first invalid frame bounds evidence");
        }
        var light=Row("light-left",1);
        ReplayChecks.Require(light.Frames.First(t=>t.SignalSplit).Seq==light.Label.First &&
            light.Frames.First(t=>t.Split).Seq==light.Label.First+1,"signal versus report split");
        Console.WriteLine("PASS accounting labels change outcomes only, first stop bounds evidence, signal versus report split");
    }

    internal static void Write(string dir,Index meta,Dictionary<int,Tick[]> runs,Mark[] labels,List<double> times)
    {
        StreamWriter Open(string name) => new(new FileStream(Path.Combine(dir,name),FileMode.CreateNew,
            FileAccess.Write,FileShare.None),new UTF8Encoding(true));
        var events = labels.SelectMany(m=>Enumerable.Range(0,3).Select(i=>new Event(m,i,
            runs[m.Session].Where(t=>t.Seq>=m.First && t.Seq<=m.Last).ToArray()))).ToArray();
        using var timeline=Open("timeline.csv");
        timeline.WriteLine("Session,Seq,CaptureTick,DeliveryTick,Started,Common,SignalSplit,Split,Method,Available,Active,Direction,Gate,Report,LeftCount,RightCount,End,Reset,Rearmed,BaseL,BaseR,Votes,AssistedCount,WindowMs,Mask,Strict,NetL,NetR,MeanL,MeanR,Leading");
        foreach(var (id,trace) in runs.OrderBy(pair=>pair.Key))
        foreach(var t in trace)
        for(int row=0;row<3;row++)
        {
            var s=t.Row(row);
            var p=s.Probe;
            var flow=t.Motion;
            timeline.WriteLine(string.Join(',',id,t.Seq,t.At,t.Delivered,t.Started,t.Common,t.SignalSplit,t.Split,Names[row],
                p.Available,p.Active,p.Direction,p.State,s.Report,s.Left,s.Right,s.End,s.Reset,s.Rearmed,
                p.BaseL,p.BaseR,p.Votes,p.Assisted,flow?.SpanMs,flow?.Left.Travel.Mask,flow?.StrictAvailable,
                flow?.Left.Travel.Net,flow?.Right.Travel.Net,flow?.Left.Mean.Net,flow?.Right.Mean.Net,flow?.Leading));
        }
        using var csv=Open("events.csv");
        csv.WriteLine("Version,Session,Event,Intent,Method,Outcome,FirstSeq,LastSeq,Available,Common,Frames,DirectionSeq,Direction,DirectionTick,ReportSeq,ReportSide,CaptureTick,DeliveryTick,EvidenceSeq,EvidenceTick,FirstGateSeq,FirstGate,StopObserved,EndSeq,EndTick,RearmedSeq,RearmedTick,SignalSplitSeq,SignalSplitTick,SplitSeq,SplitTick,Reports,Edges");
        foreach(var e in events) csv.WriteLine(e.Csv());

        var all=runs.Values.SelectMany(x=>x).Where(t=>t.Started).ToArray();
        using var md=Open("summary.md");
        md.WriteLine("# P1 三路离线回放 · 仅构造数字");
        md.WriteLine();
        md.WriteLine($"共 {meta.Sessions} 场、{meta.Frames} 帧、{labels.Length} 段。个人模型未运行，未取景、未发键。");
        md.WriteLine("直接输入与两次重新读取逐帧一致。以下次数只描述构造场景，不能推算本人表现。");
        md.WriteLine();
        md.WriteLine("| 方法 | 左指令同侧首报 / 段 | 右指令同侧首报 / 段 | 无指令有报告 / 段 | 有缺测或未就绪且无报告的段 | 准备期后可用帧 | 全部报告左 / 右 | 共同可用帧报告左 / 右 |");
        md.WriteLine("|---|---|---|---|---|---|---|---|");
        for(int i=0;i<3;i++)
        {
            var rows=events.Where(e=>e.Row==i).ToArray();
            string Ratio(Side side)
            {
                var group=rows.Where(e=>e.Label.Intent==side).ToArray();
                return $"{group.Count(e=>e.Pulses.Length>0 && (side==Side.None || e.Pulses[0].Row(i).Report==side))} / {group.Length}";
            }
            string Counts(IEnumerable<Tick> ticks) =>
                $"{ticks.Count(t=>t.Row(i).Report==Side.Left)} / {ticks.Count(t=>t.Row(i).Report==Side.Right)}";
            md.WriteLine($"| {Names[i]} | {Ratio(Side.Left)} | {Ratio(Side.Right)} | {Ratio(Side.None)} | {rows.Count(e=>e.Outcome=="Incomplete")} | {all.Count(t=>t.Row(i).Probe.Available)} / {all.Length} | {Counts(all)} | {Counts(all.Where(t=>t.Common))} |");
        }
        md.WriteLine();
        md.WriteLine($"三路共同可用 {all.Count(t=>t.Common)} 帧。左、右和无指令的分母都保留缺测段。");
        md.WriteLine();
        md.WriteLine("## 每段首次报告和首次分歧");
        md.WriteLine();
        md.WriteLine("数值为从构造段首帧取帧到首次报告送达的毫秒数。信号分歧比较可用性、中断和候选方向。报告分歧比较当帧新增报告，含仅时刻不同。");
        md.WriteLine("“缺”表示本段无报告且存在不可评估帧，“—”表示本段可评估但无报告。");
        md.WriteLine();
        md.WriteLine("| 场 / 段 | 指令 | A4 | 左 L3 右 A4 | 第五版 | 首次信号分歧帧 | 首次报告分歧帧 |");
        md.WriteLine("|---|---|---|---|---|---|---|");
        string SideText(Side s) => s==Side.Left?"左":s==Side.Right?"右":"无";
        foreach(var group in events.Chunk(3))
        {
            var m=group[0].Label;
            var first=group[0].Frames.FirstOrDefault(t=>t.Split);
            var signal=group[0].Frames.FirstOrDefault(t=>t.SignalSplit);
            string Result(Event e) => e.Pulses.FirstOrDefault() is {} t ?
                $"{SideText(t.Row(e.Row).Report)} {Clock.Ms(t.Delivered-e.Frames[0].At):F1}" :
                e.Outcome=="Incomplete" ? "缺" : "—";
            md.WriteLine($"| {m.Session} / {m.Name} | {SideText(m.Intent)} | {Result(group[0])} | {Result(group[1])} | {Result(group[2])} | {signal?.Seq.ToString()??"—"} | {first?.Seq.ToString()??"—"} |");
        }
        md.WriteLine();
        md.WriteLine($"每秒 {meta.Frequency} 个时钟刻度。1 倍与 64 倍虚拟调度下，三路数字回放循环分别实耗 {times[0]:F2} 和 {times[1]:F2} ms，含生成诊断，不含读写、相机或模型。");
        md.WriteLine("详见 [逐事件结果](events.csv) 和 [逐帧状态](timeline.csv)。结束和再就绪仅表示内部变化，真实按住与松开未知。");
    }
}
