using Rightpad.Face.Binocular;

namespace Rightpad.Face.Tcn;

internal enum Stage { Welcome, Preview, Lighting, Done, Stopped }
internal readonly record struct View(Stage Stage,long Token,bool Stable,bool Ready,int Seconds,Intent Light,bool Missing);

// The caller supplies matched, aligned pairs only. No capture/device dependency.
// A heartbeat or focus cancellation can invalidate a prediction already in progress.
internal sealed class Session(IRecognizer recognizer,Func<long> clock) : IDisposable
{
    private readonly object gate=new();
    private readonly float[] preview=new float[EyeCrop.Pair];
    private const long Limit=60_000_000;
    private long token,began,heartbeat,now,stableSince,duration,capture,source=-1,arrival;
    private Ticket last;
    private int stable;
    private bool busy,disposed,missing;
    private Stage stage;
    private Intent lit;
    internal readonly Comparison Same=new();
    internal bool Empty
    {
        get { lock(gate)return !busy && recognizer.Empty && last==default && lit==Intent.None &&
            preview.AsSpan().IndexOfAnyExcept(0f)<0 && Same.Clear; }
    }
    private bool Live=>stage is Stage.Preview or Stage.Lighting;
    private bool Stable=>stage==Stage.Preview && stable>=3 && last.ArrivalUs-stableSince>=250_000;
    private void Move(Stage next)
    {
        token++;
        stage=next;
        began=heartbeat=now;
    }
    private void Clear()
    {
        last=default;
        stable=0;
        stableSince=0;
        lit=Intent.None;
        Array.Clear(preview);
        if(!busy)recognizer.Reset();
    }
    private void Lost()
    {
        token++;
        if(stage==Stage.Lighting)Same.Break(now);
        Clear();
        missing=true;
    }
    private void End(bool completed)
    {
        if(stage==Stage.Stopped)return;
        duration=Math.Clamp(now-began,0,Limit);
        Same.Stop();
        Clear();
        Move(completed && duration>=500_000 && Same.Balanced ?Stage.Done:Stage.Stopped);
    }
    private void Check()
    {
        long next=clock();
        if(next<now || Live && next-heartbeat>=500_000){End(false);return;}
        now=next;
        if(!Live)return;
        if(now-began>=Limit)End(stage==Stage.Lighting);
        else if(last!=default && !last.Current(now))Lost();
    }

    internal View Read(Span<float> display=default,bool refresh=false)
    {
        lock(gate)
        {
            Check();
            display.Clear();
            if(refresh)
            {
                heartbeat=now;
                if(Stable && !display.IsEmpty)preview.CopyTo(display);
                if(stage==Stage.Lighting)Same.Present();
            }
            return new(stage,token,Stable,now-began>=500_000 && !busy,
                (int)Math.Ceiling(Math.Max(0,Limit-(now-began))/1e6),lit,missing);
        }
    }
    internal bool Start(View shown)
    {
        lock(gate)
        {
            Check();
            if(disposed || stage!=Stage.Welcome || shown.Token!=token)return false;
            Move(Stage.Preview);
            return true;
        }
    }
    internal bool Confirm(View shown)
    {
        lock(gate)
        {
            Check();
            if(!shown.Stable || shown.Token!=token || !Stable || busy)return false;
            Clear();
            missing=false;
            Move(Stage.Lighting);
            return true;
        }
    }
    internal FrameResult Feed(Ticket key,ReadOnlySpan<float> pair,bool reliable=true)
    {
        long stamp;
        lock(gate)
        {
            Check();
            if(!Live || key.ArrivalUs<=began && key.ArrivalUs>0)return default;
            bool ordered=key.Run==1 && key.Capture>capture && key.Source>source && key.ArrivalUs>arrival;
            if(key.Run==1)
            {
                capture=Math.Max(key.Capture,capture);
                source=Math.Max(key.Source,source);
                if(key.ArrivalUs<=now)arrival=Math.Max(key.ArrivalUs,arrival);
            }
            if(!ordered || !key.Current(now) || !reliable || busy || !Contract.ValidImage(pair))
            {Lost();return default;}
            if(stage==Stage.Preview)
            {
                last=key;
                if(stable++==0)stableSince=key.ArrivalUs;
                pair.CopyTo(preview);
                missing=false;
                return default;
            }
            stamp=token;
            busy=true;
        }
        try
        {
            var next=recognizer.Predict(pair,key.ArrivalUs);
            lock(gate)
            {
                Check();
                if(stage!=Stage.Lighting || stamp!=token)return default;
                if(!key.Current(now)){Lost();return default;}
                last=key;
                missing=false;
                var result=Same.Add(key,now,next);
                lit=result.Temporal.Light;
                return result;
            }
        }
        catch
        {
            lock(gate)End(false);
            throw;
        }
        finally
        {
            lock(gate)
            {
                busy=false;
                if(stamp!=token || !Live)recognizer.Reset();
            }
        }
    }
    internal void Finish(View shown)
    {
        lock(gate)
        {
            Check();
            if(stage==Stage.Lighting && shown.Token==token && shown.Ready && now-began>=500_000 && !busy)
                End(true);
        }
    }
    internal string? Share(View shown)
    {
        lock(gate)
        {
            Check();
            if(stage!=Stage.Done || shown.Token!=token || !shown.Ready || now-began<500_000 || !Empty)
                return null;
            string result=Same.Summary(duration);
            End(false);
            return result;
        }
    }
    internal void Stop() {lock(gate)End(false);}
    public void Dispose(){lock(gate){disposed=true;End(false);}}
}
