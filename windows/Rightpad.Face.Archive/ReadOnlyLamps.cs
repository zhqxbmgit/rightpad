using Rightpad.Face.Binocular;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Portable;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.TcnTrial
{
    // Reuse the r4 session, trial lifetime and two-lamp UI. The read-only
    // constructor accepts no candidate, trainer, sample sink or DPAPI vault.
    internal sealed partial class Trial
    {
        private sealed class Reader(CpuReplay.TcnStream network) : IRecognizer
        {
            public bool Empty=>network.Empty;
            public void Reset()=>network.Reset();
            public Prediction Predict(ReadOnlySpan<float> pixels,long at)
            {
                var p=network.Observe(pixels,at);
                return new(new(p.None,p.Left,p.Right,p.Relax),(Phase)p.Phase);
            }
        }

        private readonly bool startedLive=Host.Claimed;
        private readonly CpuReplay.TcnStream network;
        private bool Active=>startedLive==Host.Claimed;
        internal readonly record struct Selection(Guid Id,string Caption);
        internal Selection? Current {get;}
        internal Selection? Saved=>null;
        internal bool Loaded=>true;
        internal bool Clean=>released && lamps.Empty && (source?.IsCompleted??true);
        internal string CheckText=>"只读使用资料目录中的当前 TCN。不会训练或保存示范。";
        internal string Notice=>CheckText;

        // Match the label written by Keep, from the same checked pair as the
        // live stream. Do not open the parent, a lesson, or another vault.
        internal const string OnsetPurpose="TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
        internal bool OnsetOnly { get; }
        internal Trial(LocalStore store,bool onsetOnly=false)
        {
            network=store.OpenTcnStream();
            try
            {
                var m=network.Info;
                if(m.Family!=Family.Tcn || !network.Empty)throw new InvalidDataException();
                if(onsetOnly && (m.Purpose!=OnsetPurpose || !m.Parent.HasValue ||
                    m.Parent==m.Id || m.TrainingSessions.Length!=1))
                    throw new InvalidDataException("Current TCN is not the saved onset version");
                OnsetOnly=onsetOnly;
                Current=new(m.Id,$"{m.CreatedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}   ·   {m.Id.ToString("N")[..8]}");
                now=CaptureScope.NowUs;
                lamps=new Session(new Reader(network),now);
                began=heartbeat=now();
                if(startedLive)watchdog=new Timer(_=>Watch(),null,Timeout.Infinite,Timeout.Infinite);
            }
            catch{network.Dispose();throw;}
        }
    }
}

namespace Rightpad.Face.PersonalFit
{
    internal sealed partial class FitWindow
    {
        internal static FitWindow OpenPortable(Trial trial,LiveSource input)
        {
            var page=new FitWindow(trial,(lights,stop)=>input.Lights(
                (n,t,s,slot,pair,valid)=>lights.Feed(new Ticket(1,n,t,s,slot),pair,valid),stop));
            if(trial.OnsetOnly)
            {
                page.Title="rightpad · 双眼辅助 · TCN 轻闭方案 B · 只读试灯";
                page.Tagline.Text=(Host.Claimed?"":"构造示例  ·  ")+"TCN 轻闭方案 B  ·  只读试灯";
            }
            page.MainButton.Click+=(_,_)=>{
                if(trial.Page==Step.Lights)input.Confirm(0);
            };
            return page;
        }
    }
}
