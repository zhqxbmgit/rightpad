using System.Diagnostics;
using Rightpad.Face.Camera;

namespace Rightpad.Face.Natural;

// Only local lamp feedback and its guided comparison use the lamp logic. No input output.
// Preview rotation never primes VIDEO tracking or the histograms.
internal sealed class TailFraming(bool synthetic,bool detail=false,int scale=0,bool transfer=false,bool pixels=false,bool cued=false,bool lamps=false,bool trio=false)
{
    internal TailPixels? Pixels { get; }=pixels ? new(cued,lamps,trio) : null;
    internal TailTrio? Trio=>Pixels?.Trio;
    internal TailLamps? Lamps=>Pixels?.Lamps;
    internal TailCues? Cues=>Pixels?.Cues;
    internal bool Transfer=>transfer;
    private string? baseline;
    private readonly Histogram pickup=new();
    private long warmStart;
    internal bool Warm(long at)
    {
        if(!transfer) return true;
        if(warmStart==0) warmStart=at;
        return Stopwatch.GetElapsedTime(warmStart,at).TotalMilliseconds>=500;
    }
    internal TailFraming NextTransfer(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if(!transfer || !Done || secondPart!=null || scale!=2 || (!Synthetic && Summary==null))
            throw new InvalidDataException("incomplete pipe baseline");
        baseline=Summary;
        Done=false;
        Summary=null;
        Result="第二段未完成，未保留统计。";
        var next=new TailFraming(Synthetic,scale:2,transfer:true) { angle=Angle,confirmed=Stopwatch.GetTimestamp() };
        secondPart=next;
        return next;
    }
    internal void TransferStopped(TailFraming part)
    {
        if(part==secondPart && !Done) Result=part.Result;
    }
    internal void FinishTransfer(TailFraming part)
    {
        if(!transfer || part!=secondPart || !part.Done || part.first<=last || part.Angle!=Angle)
            throw new InvalidDataException("incomplete shared result");
        if(!Synthetic)
        {
            if(baseline==null || part.Summary==null) throw new InvalidDataException("missing transfer result");
            Summary="TRANSFER pipe"+Environment.NewLine+baseline+Environment.NewLine+
                "TRANSFER shared"+Environment.NewLine+part.Summary;
            Result=$"4K 对照完成\n原方式每秒 {(count-1)/Stopwatch.GetElapsedTime(first,last).TotalSeconds:F1} 次结果"+
                $"    新方式每秒 {(part.count-1)/Stopwatch.GetElapsedTime(part.first,part.last).TotalSeconds:F1} 次结果";
        }
        Done=true;
    }
    internal bool Synthetic => synthetic;
    internal TailEyeFeed? Viewer { get; }=detail ? new() : null;
    internal TailResolution? Resolution { get; }=scale==0 ? null : new(scale);
    internal int Seconds => Lamps!=null ? TailLamps.Seconds : Cues!=null ? TailCues.Seconds : Pixels!=null ? 12 : Resolution!=null ? 8 : Viewer==null ? 12 : 30;
    internal int TimeoutSeconds => Resolution==null || Pixels!=null ? Seconds+10 : 42;
    private volatile TailFraming? secondPart;
    internal bool InUhd => secondPart!=null;
    internal string Progress()
    {
        var part=secondPart ?? this;
        var start=Interlocked.Read(ref part.first);
        var stage=part==this ? "第一段   1080p" : "第二段   4K";
        if(transfer) stage=part==this ? "第一段   4K 原方式" : "第二段   4K 新方式";
        return start==0 ? stage+"\n正在准备画面" :
            stage+"\n"+Math.Max(0,Math.Ceiling(Seconds-Stopwatch.GetElapsedTime(start).TotalSeconds))+" 秒";
    }
    internal async Task Compare(Func<TailFraming,CancellationToken,Task> run,CancellationToken token)
    {
        if(scale!=1 || detail || secondPart!=null) throw new InvalidDataException("resolution entry");
        await run(this,token);
        if(!Done || token.IsCancellationRequested) { Done=false; Summary=null; return; }
        var prior=Summary;
        Done=false;
        Summary=null;
        var part=new TailFraming(Synthetic,scale:2) { angle=Angle,confirmed=Stopwatch.GetTimestamp() };
        secondPart=part;
        token.ThrowIfCancellationRequested();
        Console.WriteLine("TAIL second format after release");
        await run(part,token);
        if(!part.Done || token.IsCancellationRequested) { Result=part.Result; return; }
        if(!Synthetic)
        {
            if(prior==null || part.Summary==null) throw new InvalidDataException("resolution report");
            Summary=prior+Environment.NewLine+part.Summary;
            Result=$"两段对照已完成\n1080p 每秒 {(count-1)/Stopwatch.GetElapsedTime(first,last).TotalSeconds:F1} 次结果"+
                $"    4K 每秒 {(part.count-1)/Stopwatch.GetElapsedTime(part.first,part.last).TotalSeconds:F1} 次结果";
        }
        Done=true;
    }
    internal static void CheckTransition()
    {
        var transferTest=new TailFraming(true,scale:2,transfer:true);
        try { transferTest.NextTransfer(default); throw new InvalidOperationException(); }
        catch(InvalidDataException) { }
        transferTest.Done=true;
        try { transferTest.NextTransfer(new CancellationToken(true)); throw new InvalidOperationException(); }
        catch(OperationCanceledException) { }
        if(transferTest.InUhd) throw new InvalidDataException("switch after stop");
        var partial=transferTest.NextTransfer(default);
        if(transferTest.Done || transferTest.Summary!=null) throw new InvalidDataException("partial transfer");
        try { transferTest.FinishTransfer(partial); throw new InvalidOperationException(); }
        catch(InvalidDataException) { }
        foreach(bool cancelled in new[]{false,true})
        {
            using var stop=new CancellationTokenSource();
            var test=new TailFraming(true,scale:1);
            int starts=0;
            test.Compare((part,ct)=>{
                starts++;
                if(cancelled) { part.Done=true; stop.Cancel(); }
                return Task.CompletedTask;
            },stop.Token).GetAwaiter().GetResult();
            if(starts!=1 || test.InUhd || test.Done || test.Summary!=null)
                throw new InvalidDataException("unexpected resolution restart");
        }
        Console.WriteLine("PASS no second stream on cancellation or incomplete baseline");
    }
    private readonly object gate=new();
    private readonly DisplaySlot slot=new(360);
    // Tail 2S at the current mount, confirmed in r4. Software preview only until confirmed again.
    private int angle=-22;
    private long confirmed,displayed,first,last,lastPair,initialCount;
    private int count,pairs,stale,gaps;
    private double longest;
    private readonly Histogram ages=new();
    internal int Angle { get { lock(gate) return angle; } }
    internal long Displayed { get { lock(gate) return displayed; } }
    internal long Confirmed => Interlocked.Read(ref confirmed);
    internal bool Done { get; private set; }
    internal string? Summary { get; private set; }
    internal string Result { get; private set; }="未取得完整结果";

    internal void Turn(int? delta)
    {
        lock(gate)
        {
            if(confirmed!=0) return;
            angle=delta.HasValue ? VideoRotation.Normalize(angle+delta.Value) : 0;
            displayed=0;
            slot.Clear();
        }
    }

    internal bool Take(byte[] preview)
    {
        lock(gate)
        {
            if(slot.Take(preview) is not {} frame) return false;
            displayed=frame.At;
            return true;
        }
    }

    internal bool Confirm(long now)
    {
        lock(gate)
        {
            if(confirmed!=0 || displayed==0 || now<displayed ||
                Stopwatch.GetElapsedTime(displayed,now).TotalMilliseconds>=250) return false;
            Cues?.Advance(now);
            Interlocked.Exchange(ref confirmed,now);
            slot.Clear();
            return true;
        }
    }

    internal void Clear() => slot.Clear();

    internal bool Measuring(long at,int applied,byte[] pixels,byte[] preview)
    {
        lock(gate)
        {
            if(applied!=angle) return false;
            if(confirmed!=0) return at>confirmed;
            Session.SamplePreview(pixels,preview,1080);
            slot.Post(preview,new Reading(at,false,[]));
            return false;
        }
    }

    internal bool Record(Reading reading,JointReading eyes,Optics optics,long captured,long picked=0)
    {
        long at=reading.At;
        if(Done || Confirmed==0 || at<=Confirmed || at<=last) throw new InvalidDataException("tail clock");
        optics.Record(reading);
        if(transfer) pickup.Add(Stopwatch.GetElapsedTime(at,picked).TotalMilliseconds);
        double age=Stopwatch.GetElapsedTime(at).TotalMilliseconds;
        ages.Add(age);
        if(count++==0) { Interlocked.Exchange(ref first,at); lastPair=at; initialCount=captured; }
        else
        {
            double gap=Stopwatch.GetElapsedTime(last,at).TotalMilliseconds;
            if(gap>50) gaps++;
            longest=Math.Max(longest,gap);
        }
        last=at;
        if(age>100) stale++;
        if(reading.Found && reading.Values[0]>=0 && reading.Values[1]>=0 &&
            eyes.Left.Inspect().Axis && eyes.Right.Inspect().Axis)
        {
            if(age<=100) pairs++;
            if(age<=100 || Resolution!=null && age<250) lastPair=at;
        }
        if(Synthetic)
        {
            if(reading.Found || eyes.Left!=default || eyes.Right!=default || pairs!=0)
                throw new InvalidDataException("synthetic face");
            if(count<6 || Cues?.Complete(at)==false ||
                (transfer || Pixels!=null) && Stopwatch.GetElapsedTime(first,last).TotalSeconds<Seconds) return true;
            if(Pixels!=null && !Pixels.Empty(count))
                throw new InvalidDataException("synthetic pixel observations");
            if(Lamps!=null && Lamps.Read(Stopwatch.GetTimestamp())!=default)
                throw new InvalidDataException("synthetic lamp");
            if(Trio!=null)
            {
                var board=Trio.Read(Stopwatch.GetTimestamp());
                if(!board.Started || board.Ready || board.Fresh || board.Rows.Any(row=>row!=default) ||
                    !Trio.Report().Contains("scoreUsable=0 v5Usable=0")) throw new InvalidDataException("synthetic trio");
                Console.WriteLine("PASS Tail trio empty, all six lamps off");
            }
            optics.Report(true);
            Done=true;
            return false;
        }
        if(Stopwatch.GetElapsedTime(lastPair,at).TotalSeconds>=2)
        {
            Result="未持续看清双眼，请检查取景方向和脸部位置。";
            return false;
        }
        double span=Stopwatch.GetElapsedTime(first,last).TotalSeconds;
        if(span<Seconds || Cues?.Complete(at)==false) return true;
        Done=true;
        var w=optics.EyeWidths;
        Result=$"左眼宽 {w.Left}    右眼宽 {w.Right}    有效双眼 {pairs} / {count} 帧";
        if(Pixels!=null) Result=Pixels.Result;
        if(Cues!=null) Result=Cues.Result;
        if(Trio!=null) Result=Trio.Result;
        else if(Lamps!=null)
        {
            var s=Lamps.Read(Stopwatch.GetTimestamp());
            Result=s.Ready ? $"左眼亮灯 {s.Left} 次     右眼亮灯 {s.Right} 次\n只记录亮灯次数，请按实际体验判断。" :
                "本次未取得稳定的自然睁眼参考，未启用亮灯。";
        }
        Summary=(Resolution?.Report()??"")+FormattableString.Invariant($"TAIL clockwise={Angle} mirrorApplied=False zoom=unknown seconds={span:F3} capturesHz={(captured-initialCount)/span:F2} repliesHz={(count-1)/span:F2} replies={count} freshPairs={pairs} ageOver100={stale} gapsOver50={gaps} maxGapMs={longest:F1}")+
            Environment.NewLine+ages.SummaryText("evalAgeMs")+Environment.NewLine+
            (transfer ? pickup.SummaryText("pickupMs")+Environment.NewLine : "")+optics.NearSummary()+
            (Viewer==null && Pixels==null ? "" : Environment.NewLine+optics.EyeDetailSummary())+
            (Pixels==null ? "" : Environment.NewLine+Pixels.Report());
        return false;
    }
}
