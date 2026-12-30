using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.EyeActions;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal static class Controller
{
    internal static void Require(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException(reason);
    }
}

internal sealed partial class Vision
{
#if TCN_GAME_FIXTURE
    internal static bool ExerciseFirstLoss;
    internal static bool ExerciseCutoff;
    internal static int DrawingSeconds=60;
#endif
    internal readonly Timing Timing=new();
    internal readonly BackgroundClock Owner=new(()=>Time.Now);
    internal Vision(byte[]? drawing)
    {
        Require((drawing==null)==PairWindow.Claimed && Interlocked.CompareExchange(ref claimed,1,0)==0,
            "Single use");
        this.drawing=drawing;
        pulse=Time.Now;
        deadline=pulse+BackgroundClock.Seconds*1_000_000L+35_000_000;
        watch=new Thread(Watch){ IsBackground=true };
        watch.Start();
        worker=Task.Run(Operate);
    }

    internal View? Beat()
    {
        long now=Time.Now;
        Require(!worker.IsCompleted && !end.IsCancellationRequested &&
            now-Interlocked.Read(ref pulse)<Round.Heartbeat && now<deadline,"Heartbeat");
        Interlocked.Exchange(ref pulse,now);
        var path=Volatile.Read(ref input);
        var desktop=new Safety(null);
        if(path==null) Owner.Observe(desktop);
        else path.Guard(desktop);
        Require(!Owner.Ending || Owner.Releasing,"No progress");
        return path?.State;
    }
    internal void Confirm(VersionTag shown)=>Volatile.Read(ref input)?.Confirm(shown);
    internal Group Sample(Process self)
    {
        var host=Resources.Read(self.SafeHandle);
        var locator=Resources.Read(Demonstration.LocalWorker.Peer.Handle);
#if TCN_GAME_FIXTURE
        return new(host,locator,default);
#else
        return new(host,locator,Resources.Read(Camera.LocalWorker.Peer.Handle));
#endif
    }
    internal async Task<OnsetStream> Finish()
    {
        Owner.Watch();
        Stop();
        await worker;
        Require(Owner.Releasing && Step=="stopped" && input is {Clean:true} &&
            input.Totals.Balanced && (input.Totals.Complete ||
            Owner.CutShort?.Kind=="Setup" && input.Totals is {Frames:0,L.Complete:true,R.Complete:true}),"Release");
        return input!;
    }
}

internal sealed class Incomplete(Cutoff stop,DeadlinePair? edge,string details="") : Exception("Insufficient coverage")
{
    internal Cutoff Stop=>stop;
    internal string Summary()=>stop.Summary(edge)+details;
}

internal sealed class Run
{
    private Vision? active;
    private bool used,cancelled;
#if !TCN_GAME_FIXTURE
    private long nextCheck;
#endif
    private string stage="opening";
    internal string Diagnostic=>cancelled?"cancelled":stage;
    internal void Stop()
    {
        cancelled=true;
        active?.Stop();
    }
    internal void Confirm(VersionTag shown)
    {
#if TCN_GAME_FIXTURE
        if(!cancelled && !PairWindow.Claimed) active?.Confirm(shown);
#else
        if(!cancelled && active!=null && Desktop.Available()) active.Confirm(shown);
#endif
    }

    private void Check(bool force=false)
    {
        Require(!cancelled,"User stop");
#if !TCN_GAME_FIXTURE
        long now=Time.Now;
        if(force || now>=nextCheck)
        {
            if(!Desktop.Available()) { stage="desktop"; throw new InvalidDataException("Desktop"); }
            nextCheck=now+250_000;
        }
#endif
    }
    private void Mark(string name)
    {
        stage=name;
        Console.WriteLine("STAGE "+name);
    }
    internal async Task<Report> Start(Action<int> remaining,Action<bool,VersionTag?> target,byte[]? drawing=null)
    {
        Require(!used && PairWindow.Claimed==(drawing==null),"No re-entry");
        used=true;
        Check(true);
#if TCN_GAME_FIXTURE
        int seconds=Vision.DrawingSeconds;
#else
        const int seconds=BackgroundClock.Seconds;
        Require(Camera.Program.TailCaptureLimit==BackgroundClock.CaptureLimit,"Capture deadline");
#endif
        Mark("starting");
        await using var vision=new Vision(drawing);
        active=vision;
        bool waiting=false;
        VersionTag? shown=null;
        Incomplete Interrupted(Cutoff cutoff,OnsetStream path,Sampler? partial)
        {
            var all=path.Totals;
            var warm=path.Warm??all;
            var left=Eye.Of(all.L,warm.L,all.L);
            var right=Eye.Of(all.R,warm.R,all.R);
            var stats=vision.Owner.Stats;
            var gap=stats==null ? (Losses:1,WaitingUs:cutoff.Gap) : vision.Owner.Waiting;
            string details=$" counts={stats?.PartialCounts()??"0,0,0,0"},{gap.Losses},{gap.WaitingUs}"+
                $" usage={partial?.PartialUsage()??"none"} left={left.Pack()} right={right.Pack()}"+
                vision.Timing.Summary();
            Mark("incomplete");
            return new(cutoff,vision.Timing.LastLoss,details);
        }
        void Pulse()
        {
            Check();
            stage="watch";
            var v=vision.Beat();
            if(v is not { Phase:EyeActions.Phase.Running } a) return;
            VersionTag? show=a.Confirmation==null?null:a.Version;
            if(waiting==a.NeedConfirmation && show==shown) return;
            if(waiting!=a.NeedConfirmation) Console.WriteLine(!a.NeedConfirmation?"STATE resumed":
                a.Reason==Cause.Expired?"STATE waiting expired":"STATE waiting target");
            waiting=a.NeedConfirmation;
            shown=show;
            target(waiting,shown);
        }
        try
        {
            do {
                await Task.Delay(45);
                Pulse();
                if(vision.Owner.CutShort is Cutoff startup)
                {
                    Mark("releasing");
                    remaining(0);
                    var closed=await vision.Finish();
                    Check(true);
                    throw Interrupted(startup,closed,null);
                }
            } while(!vision.Ready);
            var bounds=vision.Owner.Begin(seconds);
            vision.Timing.Begin(bounds);
            using var self=Process.GetCurrentProcess();
            using var sampler=new Sampler(bounds);
            Mark("warming");
            int n=0;
            while(true)
            {
                await Task.Delay(45);
                Pulse();
                if(vision.Owner.CutShort!=null) break;
                long now=Time.Now;
                if(now<bounds.From+n*1_000_000L) continue;
                stage="sampling";
                var group=vision.Sample(self);
                sampler.Add(now,group);
                if(n==seconds) break;
                if(n==0) Mark("running");
                else if(n%(seconds/6)==0) Console.WriteLine($"BLOCK {n/(seconds/6)}");
                remaining(seconds-n);
                n++;
            }
            Mark("releasing");
            remaining(0);
            var input=await vision.Finish();
            Check(true);
            if(vision.Owner.CutShort is Cutoff stop)
                throw Interrupted(stop,input,sampler);
            stage="counts";
            var report=sampler.Seal(vision.Owner,input);
            report=report with {Diagnostics=vision.Timing.Summary()};
            Mark("complete");
            return report;
        }
        finally
        {
            if(stage=="watch" && !vision.Ready && vision.Step is "opening" or "model" or "locator" or "camera")
                stage=vision.Step;
            else if(vision.Owner.Reason==End.Timeout && vision.Owner.CutShort==null) stage="eyes";
            active=null;
            vision.Stop();
        }
    }
}
