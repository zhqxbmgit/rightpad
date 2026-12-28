using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

// Keep the drawing engine dependency out of the shared control flow.
internal sealed partial class Study
{
    internal void Timed(Round owner, GameFrames samples, BenchResult run)
    {
        if (owner!=Current || Page!=Page.Active || owner.Phase!=Phase.Finished || !run.Released ||
            run.Mode!=owner.Window?.Mode)
            throw new InvalidOperationException("Wrong timed round");
        Accept(owner,samples.Seal(owner),run.Flow is { Fresh: >0, MaxGapMs: <2500, Classifier: not null });
    }
}

// Fixed drawing test. Real elapsed time and real CPU cost, fictional game
// timelines. Never derive a game frame rate from inference or wall-clock ticks.
internal static class AutomaticTrial
{
    internal static async Task Run(byte[][] drawings)
    {
        var study=new Study(()=>Time.Now,_=>throw new InvalidOperationException("Unexpected submission"));
        study.Select(Fixtures.Target,1,1);
        study.Confirm();
        study.Pulse(Fixtures.Active with { View=GameView.Menu });
        Require(study.Current!.Phase==Phase.Handoff,"Menu handoff");
        study.Pulse(Fixtures.Active);

        var runs=new List<BenchResult>();
        var display=new List<Pacing>();
        while (study.Page==Page.Active)
        {
            Require(runs.Count<2,"Unrequested restart");
            var owner=study.Current!;
            var mode=study.Second ? Mode.On : Mode.Off;
            var measure=new Bench(mode,Study.MeasureSeconds,mode==Mode.Off ? [] : drawings,owner);
            BenchResult load=await measure.Run();
            runs.Add(load);
            var slice=owner.Window!.Value;
            // Replay two independent artificial streams against the exact
            // measured boundaries. These are arithmetic controls only.
            var submits=new GameFrames(slice,1);
            var shown=new GameFrames(slice,1);
            for (int i=0; i<Study.MeasureSeconds*200; i++)
            {
                long at=slice.From+i*5000L;
                bool generated=i%2!=0;
                if (!generated)
                    Require(submits.Add(new(slice.Target,1,i/2+1,at,Timeline.Submitted)),"Submit replay");
                Require(shown.Add(new(slice.Target,1,i+1,at,Timeline.Displayed,generated)),"Display replay");
            }
            display.Add(shown.Seal(owner) ?? throw new InvalidDataException("Incomplete display replay"));
            study.Timed(owner,submits,load);
            if (study.Page==Page.Transition) study.Pulse(Fixtures.Active);
        }

        Require(study.Page==Page.Feedback && study.Current!.Usable && runs.Count==2 &&
            runs[0] is { Mode: Mode.Off, Flow:null, Classifier:null, Resources.LocatorCpuMs:0 } &&
            runs[1] is { Mode: Mode.On, Flow.Fresh:>0, Flow.Classifier.N:>0 } &&
            runs.All(x=>x is { Seconds:60, WarmSeconds:4, Released:true }) &&
            display.All(x=>x is { Fps:200, GeneratedFrames:6000, Intervals:11999 }) &&
            study.Before is { Fps:100, GeneratedFrames:0 } && study.After is { Fps:100, GeneratedFrames:0 } &&
            study.Result.Advice==Advice.NeedFeel,"Invalid automatic sequence");
        long excluded=study.After!.Slice.From-study.Before!.Slice.Until;
        Require(excluded>=Study.WarmUs,"Included model startup");
        Host.Save("automatic.json",new
        {
            Scope="赛博朋克 2077 构造演练。没有游戏、摄像头或个人模型。只测本机绘图负载。",
            MeasuredDrawingRuns=runs, BetweenWindowsMs=excluded/1000d,
            SyntheticOnly=new { Submitted=new[]{study.Before,study.After}, Displayed=display },
            RealGameFps=(double?)null, UserExperience=(string?)null, UserReportSent=false
        });
        Console.WriteLine($"PASS one start, automatic Off -> On -> released, {Study.MeasureSeconds}s each, excluded {excluded/1000d:F1} ms, "+
            $"drawing hz={runs[1].Flow!.EffectiveHz:F2}, no game measured");
    }
}
