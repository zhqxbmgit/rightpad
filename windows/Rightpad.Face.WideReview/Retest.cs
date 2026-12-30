namespace Rightpad.Face.EyeActions;

// Observation on the panel's UI timer. Only two possible effects: when to
// present the next cue, or an ordinary Stop. Never supplies a Session vote.
internal enum Early { None, Repeated, Manual, Waiting, Unstable, Preparing }
internal sealed class Retest
{
    internal const long Intro=10_000_000;
    private readonly Queue<long> losses=new(),manuals=new();
    private int lossCount,manualCount;
    private long lastTick,stable,waiting,elapsed,high;
    private bool tracking,resuming;
    internal bool Passed {get;private set;}
    internal long Accepted {get;private set;}
    internal int PeakLosses {get;private set;}
    internal int PeakManual {get;private set;}

    internal Early Tick(long now,bool running,bool foreground,bool locked,int episodes,int manual)
    {
        long dt=lastTick==0?0:Math.Clamp(now-lastTick,0,100_000);
        lastTick=now;
        bool changed=episodes!=lossCount || manual!=manualCount;
        if(!running)
        {
            resuming=true;
            tracking=false;
            stable=waiting=0;
            losses.Clear();manuals.Clear();
            lossCount=episodes;manualCount=manual;
            return Early.None;
        }
        if(locked) resuming=false;
        while(losses.TryPeek(out long at) && now-at>Intro) losses.Dequeue();
        while(manuals.TryPeek(out long when) && now-when>Intro) manuals.Dequeue();
        while(lossCount<episodes) {losses.Enqueue(now);lossCount++;}
        while(manualCount<manual) {manuals.Enqueue(now);manualCount++;}
        PeakLosses=Math.Max(PeakLosses,losses.Count);
        PeakManual=Math.Max(PeakManual,manuals.Count);
        if(manuals.Count>=2) return Early.Manual;
        if(losses.Count>=4) return Early.Repeated;
        if(locked || resuming) waiting=0;
        else if(waiting==0)waiting=now;
        else
        {
            high=Math.Max(high,now-waiting);
            if(now-waiting>=4_000_000)return Early.Waiting;
        }
        if(!Passed)
        {
            if(foreground && !resuming)elapsed+=dt;
            if(foreground && locked)
            {
                long good=tracking && !changed?dt:0;
                Accepted+=good;
                stable=good==0?0:stable+good;
            }
            else stable=0;
            tracking=foreground && locked;
            if(Accepted>=Intro && stable>=2_000_000)Passed=true;
            else if(elapsed>=20_000_000)return Early.Unstable;
        }
        return Early.None;
    }
    internal object Report(Early reason)=>new {
        reason=reason.ToString(),passed=Passed,activeMs=Accepted/1000,elapsedMs=elapsed/1000,
        stableMs=stable/1000,waitingMs=high/1000,peakLosses=PeakLosses,peakManual=PeakManual
    };
}
