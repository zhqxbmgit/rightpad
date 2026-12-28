using Rightpad.Face.Binocular;

namespace Rightpad.Face.LoadStudy;

internal enum Page { Choose, Confirm, Switch, Active, Saving, Transition, Feedback, Summary, Stopped, Closed }

// The panel and fixtures go through the same workflow. The collector owns
// the window and release acknowledgement. One confirmation covers exactly
// Off then On. Only a new, safe sample can advance across the release barrier.
internal sealed partial class Study(Func<long> now, Func<string,bool> deliver)
{
    internal const int WarmSeconds=4, MeasureSeconds=60;
    internal const long WarmUs=WarmSeconds*1_000_000L, MeasureUs=MeasureSeconds*1_000_000L;
    private Target target;
    private int scene;
    private GameFrames? collector;
    private Pacing? before, after;
    private long fresh, previous, lastCapture, lastArrival, lastSource;
    private bool worked, interrupted, sent, cancelled;
    private long boundary;
    internal End Failure { get; private set; }
    private int stream;
    private Feel cursor, view;
    internal Round? Current { get; private set; }
    internal Page Page { get; private set; }
    internal bool Second { get; private set; }
    internal bool DeliveryFailed { get; private set; }
    internal Difference Result => Difference.Compare(before,after,cursor,view,worked);
    internal Pacing? Before => before;
    internal Pacing? After => after;
    internal long Remaining => Current?.Window is Slice s ?
        Math.Max(0,((Current.Phase==Phase.Warming ? s.From : s.Until)-now()+999_999)/1_000_000) : 0;

    internal void Select(Target selected, int sceneId, int streamId)
    {
        if (Page != Page.Choose || !selected.Valid || sceneId < 1 || streamId < 1) return;
        target=selected;
        scene=sceneId;
        stream=streamId;
        Page=Page.Confirm;
    }

    internal void Confirm()
    {
        if (Page!=Page.Confirm) return;
        Current=new(target,scene,Mode.Off,WarmUs,MeasureUs,now);
        Page=Page.Switch;
    }

    private void Abort(End reason)
    {
        cancelled=true;
        if (Failure==End.None) Failure=reason;
        Page=Page.Stopped;
    }

    internal void Pulse(Safety sample)
    {
        if (Page is Page.Saving or Page.Transition)
        {
            var status=sample.CheckTarget(target,false);
            if (Page==Page.Saving)
            {
                if (status!=End.None) { cancelled=true; Failure=status; }
                return;
            }
            long at=now();
            if (status!=End.None) { Abort(status); return; }
            if (at<boundary || at-boundary>=Round.Heartbeat) { Abort(End.Heartbeat); return; }
            Second=true;
            Current=new(target,scene,Mode.On,WarmUs,MeasureUs,now);
            Page=Page.Switch;
        }
        if (Page is not (Page.Switch or Page.Active)) return;
        Current!.Observe(sample);
        if (Current.Ending) Page=Page.Saving;
        else if (Current.Phase==Phase.Starting) Page=Page.Active;
    }

    internal void Ready()
    {
        if (Page!=Page.Active || Current!.Phase!=Phase.Starting) return;
        Current.Ready();
        if (Current.Window is not Slice window) { Page=Page.Saving; return; }
        collector=new(window,stream);
        previous=window.From;
    }

    internal void Present(Present sample)
    {
        if (Page!=Page.Active || Current!.Phase!=Phase.Measuring || collector==null) return;
        if (Second && (before!.Basis!=sample.Basis || before.Conditions!=sample.Conditions) ||
            !collector.Add(sample))
        {
            Current.Fault();
            Page=Page.Saving;
        }
    }

    internal void Work(Ticket key, bool available)
    {
        if (Page!=Page.Active || !Second) return;
        var end = Current!.FinishFrame(key,available ? Evidence.Reject : Evidence.Missing);
        if (!end.Count || !available || !key.Current(end.Now)) return;
        if (key.Run!=1) { interrupted=true; return; }
        if (key.Capture<=lastCapture || key.Source<=lastSource || key.ArrivalUs<=lastArrival)
        {
            interrupted=true;
            return;
        }
        lastCapture=key.Capture;
        lastSource=key.Source;
        lastArrival=key.ArrivalUs;
        if (end.Now-previous>=Round.NoFrame) interrupted=true;
        previous=end.Now;
        fresh++;
    }

    internal void Stop()
    {
        if (Page==Page.Transition) { Abort(End.User); return; }
        if (Page==Page.Saving) { cancelled=true; Failure=End.User; return; }
        if (Page is not (Page.Switch or Page.Active)) return;
        cancelled=true;
        Current!.Stop();
        Page=Page.Saving;
    }

    internal void Released(bool clean, bool dropped=false)
    {
        if (Page is not (Page.Active or Page.Switch or Page.Saving) || !Current!.Ending) return;
        Current.Released(clean);
        Drained(Current,collector?.Seal(Current,dropped));
    }

    // A deferred source can deliver earlier events after the deadline. It
    // must seal its own window and finish cleanup before this handoff.
    internal void Drained(Round owner,Pacing? data)
    {
        if (owner!=Current || owner.Phase!=Phase.Finished ||
            Page is not (Page.Active or Page.Switch or Page.Saving))
            throw new InvalidOperationException("Unexpected release");
        collector=null;
        if (data!=null && (data.Slice!=owner.Window || data.Stream!=stream ||
            Second && (before!.Basis!=data.Basis || before.Conditions!=data.Conditions)))
            data=null;
        bool valid=!interrupted && fresh>0 && data!=null && data.Slice.Until-previous<Round.NoFrame;
        Accept(owner,data,valid);
    }

    private void Accept(Round owner,Pacing? data,bool valid)
    {
        if (cancelled || !owner.Usable || data==null)
        {
            Abort(owner.Reason==End.Complete ? (cancelled ? End.User : End.Fault) : owner.Reason);
            return;
        }
        if (!Second)
        {
            before=data;
            boundary=data.Slice.Until;
            Page=Page.Transition;
            return;
        }
        after=data;
        worked=valid;
        Page=Page.Feedback;
    }

    internal void Feedback(Feel mouse, Feel camera)
    {
        if (Page!=Page.Feedback) return;
        (cursor,view)=(mouse,camera);
        Page=Page.Summary;
    }

    internal string Brief()
    {
        if (Page!=Page.Summary) throw new InvalidOperationException("Unconfirmed summary");
        static string Describe(Feel feel) => feel switch
        {
            Feel.Same => "差不多", Feel.Worse => "变差", _ => "说不准"
        };
        var result=Result;
        string diff=result.FpsPct.HasValue ?
            $"平均帧率变化 {result.FpsPct:+0.0;-0.0;0}%，低帧变化 {result.LowPct:+0.0;-0.0;0}%，"+
            $"P99 变化 {result.P99Ms:+0.0;-0.0;0} ms，超过 50 ms 的帧数 {before!.Over50} → {after!.Over50}" :
            "有效数据不足";
        string basis=before!.Basis==Timeline.Submitted ? "游戏提交" : "显示帧";
        return $"构造演练，非游戏实测。《赛博朋克 2077》{basis}。{diff}。鼠标{Describe(cursor)}，视角{Describe(view)}。{Title(result.Advice)}。";
    }

    internal static string Title(Advice result) => result switch
    {
        Advice.ControlFirst => "操作变差，先停用识别",
        Advice.Incomplete => "数据不足，暂不比较",
        Advice.CheckLoad => "慢帧增多或帧率下降，建议查负载",
        Advice.Variation => "第二段更快，不能据此判断原因",
        Advice.NeedFeel => "数字接近，手感待确认",
        _ => "两段表现接近"
    };

    internal void Close(bool share)
    {
        if (Page is Page.Switch or Page.Active or Page.Saving or Page.Transition)
        {
            if (!share) Stop();
            return;
        }
        if (Page==Page.Closed) return;
        if (share)
        {
            if (Page!=Page.Summary || sent) return;
            sent=true;
            try { DeliveryFailed=!deliver(Brief()); }
            catch { DeliveryFailed=true; }
            if (DeliveryFailed) return;
        }
        Page=Page.Closed;
    }
}
