using Rightpad.Face.Binocular;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit
{
    internal enum Use { Train, Memory }
    internal static class Host
    {
        internal static readonly string Here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        internal static readonly string TaskFolder=Directory.GetParent(Here)!.Parent!.FullName;
        internal static string Scratch=>Path.Combine(TaskFolder,"scratch");
        internal static bool Claimed {get;set;}
        internal static Use Mode=>Use.Memory;
    }

    // The shared r4 source needs a delivery delegate and clock. It cannot
    // retain a new demonstration or open a second capture in this project.
    internal sealed class CaptureScope
    {
        internal delegate void Deliver(long capture,long arrivalUs,long source,int slot,
            ReadOnlySpan<float> pair,bool reliable);
        internal static long NowUs()=>
#if ARCHIVE_CHECK
            Checks.Clock;
#else
            Rightpad.Face.Demonstration.Time.Now;
#endif
        internal void Observe(scoped HeldFrame frame,Location site,ReadOnlySpan<float> pixels)=>
            throw new InvalidOperationException("No lesson capture");
    }

    internal static class Onset
    {
        internal static Trial Fit(Examples set,CancellationToken token)
        {
            using(set)
            {
                if(set.FitCount!=16 || set.CheckCount!=0 ||
                    set.Groups.Take(16).Any(g=>g.Count is <72 or >256))
                    throw new InvalidDataException("Training partition");
                var review=new Review();
                Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE","onset");
                try
                {
                    var trial=Teach.Run(set,review,token).GetAwaiter().GetResult();
                    if(trial==null)throw new InvalidDataException("Selection");
                    if(!set.Empty || !review.Verified || token.IsCancellationRequested)
                    {
                        trial.Dispose();
                        throw new InvalidDataException("Training cleanup");
                    }
                    return trial;
                }
                finally {Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE",null);}
            }
        }
    }

    internal sealed partial class FitWindow
    {
        internal static FitWindow OpenOnset(Trial trial,LiveSource input)
        {
            var page=new FitWindow(trial,(lights,stop)=>input.Lights(
                (n,t,s,slot,pair,valid)=>lights.Feed(new Ticket(1,n,t,s,slot),pair,valid),stop));
            page.Title="rightpad · 双眼辅助 · TCN 轻闭试灯";
            page.Tagline.Text=(Host.Claimed?"":"构造示例  ·  ")+"TCN 轻闭试灯  ·  方案 B";
            page.MainButton.Click+=(_,_)=>{
                if(trial.Page==Step.Lights)input.Confirm(0);
            };
            return page;
        }
    }
}

namespace Rightpad.Face.TcnTrial
{
    // Callback occurs only after worker exit and r4 GPU/CPU parity on
    // every accepted training frame. No independent or current model access.
    internal sealed class Review
    {
        internal int Complete,CheckClips,Reason,Weak;
        internal readonly int[] Accepted=new int[8];
        internal bool Verified {get;private set;}
        internal void Evaluate(Examples set,Neural cpu,CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            if(Complete!=16 || CheckClips!=0 || set.FitCount!=16 || set.CheckCount!=0 ||
                Reason!=0 || !cpu.Empty || cpu.LargestError>.0003f || Accepted.Sum()<8)
                throw new InvalidDataException("Parity");
            Verified=true;
        }
    }

    internal sealed partial class Trial
    {
        private readonly bool startedLive=Host.Claimed;
        private bool Active=>startedLive==Host.Claimed;
        private readonly IDisposable network;
        internal readonly record struct Selection(string Caption);
        internal Selection? Current=>null;
        internal Selection? Saved=>null;
        internal bool Loaded=>false;
        internal bool Clean=>released && lamps.Empty && (source?.IsCompleted??true);
        internal string CheckText=>"已保留原有版本，本次没有保存新模型。";
        internal string Notice=>"已用之前的示范完成训练，无需再做三轮。";

        internal Trial(Network model,Frozen? keep,Review review)
            :this(model,model.Cpu,keep==null && review.Verified) {}

        private Trial(IDisposable owner,IRecognizer cpu,bool verified)
        {
            if(!verified || !cpu.Empty)throw new InvalidDataException("Wrong candidate");
            network=owner;
            now=CaptureScope.NowUs;
            lamps=new Session(cpu,now);
            began=heartbeat=now();
            if(startedLive)watchdog=new Timer(_=>Watch(),null,Timeout.Infinite,Timeout.Infinite);
        }
    }
}
