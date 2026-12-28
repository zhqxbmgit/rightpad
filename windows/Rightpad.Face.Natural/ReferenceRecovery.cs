using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Parallel observation only. The strict learners see every sample unchanged.
// A negative projection invalidates their pending cycle. Only such cycles can
// be added here, once, after two full relaxed readings. No interpolation.
internal sealed class ReferenceRecovery(DirectionStudy geometry,EarlyStudy early)
{
    private const int MaxStep=50, MaxReturnAfterLoss=150, MaxCycle=500;
    private readonly EarlyStudy.Envelope[] prefix=[new(),new()];
    private readonly int[] full=new int[2], partial=new int[2];
    private readonly int[] added=new int[2], fromPairs=new int[2];
    private long last=-1,start=-1,loss=-1;
    private bool armed,interrupted,falling,confirm;
    private int good,mask;
    private double peakL,peakR;
    private int rejected,recovered;

    internal int Added(int band)=>added[band];
    internal bool Ready=>Enumerable.Range(0,2).All(i=>geometry.Cycles(i)>=DirectionStudy.MinimumCycles
        && early.Support(i)>=DirectionStudy.MinimumCycles);

    private void Reset(bool rest=false)
    {
        if(start>=0)
        {
            for(int i=0;i<2;i++)
            {
                if(full[i]+partial[i]>0) prefix[i]=new();
                full[i]=partial[i]=0;
            }
        }
        start=loss=-1;
        good=mask=0;
        peakL=peakR=0;
        falling=interrupted=confirm=false;
        armed=rest;
    }

    private void Reject(bool rest=false)
    {
        if(interrupted) rejected++;
        Reset(rest);
    }

    private void Commit()
    {
        bool any=false;
        for(int i=0;i<2;i++)
        {
            // A single partial reading cannot establish support for a new band.
            if(full[i]==0 && partial[i]<2) continue;
            var e=prefix[i];
            geometry.IncludeCycle(i,e.MinGap,e.MaxGap);
            early.IncludeCycle(i,e);
            added[i]++;
            if(partial[i]>0) fromPairs[i]++;
            any=true;
        }
        if(any) recovered++;
        else rejected++;
        Reset(true);
    }

    private static bool Usable(Measurement m)=>m.Quality.Axis && m.Quality.Over==0 &&
        m.Quality.Missing==0 && (m.Valid || (m.Status==Status.Insufficient && m.Quality.Negative!=0));

    internal void Observe(Signals s,Pair p)
    {
        long ms=s.Frame.Ms;
        if(ms<=last) throw new InvalidDataException("reference order");
        bool gap=last>=0 && ms-last>MaxStep;
        last=ms;
        if(!s.BlinkValid || !s.SquintValid || !Usable(p.L) || !Usable(p.R))
        {
            Reject();
            return;
        }
        bool complete=p.L.Status==Status.Full && p.R.Status==Status.Full;
        bool rest=complete && p.Relaxed;
        // A full geometric rest ends the strict cycle. Do not bridge it
        // if the blink scores still indicate a strong closure.
        if(rest && Math.Max(s.BlinkL,s.BlinkR)>=60) { Reject(); return; }
        if(gap || (start>=0 && ms-start>MaxCycle) ||
            (!confirm && loss>=0 && ms-loss>MaxReturnAfterLoss))
        {
            Reject(rest);
            return;
        }
        if(confirm)
        {
            if(rest) Commit();
            else Reject();
            return;
        }
        if(rest)
        {
            if(!interrupted) Reset(true);
            else if(good>=2 && full[0]+full[1]>0) confirm=true;
            else Reject(true);
            return;
        }
        if(!armed) return;
        if(start<0) start=ms;
        if(!complete)
        {
            interrupted=true;
            // Require an observed strong, full prefix, not just a long loss.
            if(good==0 || p.Relaxed) { Reject(); return; }
        }
        if(!p.Valid)
        {
            if(loss<0) loss=ms;
            falling=true;
            return;
        }
        // After a loss, a later measurement can confirm return only. Neither
        // band may collect more evidence on the far side of a missing sample.
        if(loss>=0) return;
        peakL=Math.Max(peakL,p.L.Closure);
        peakR=Math.Max(peakR,p.R.Closure);
        if(peakL-p.L.Closure>5 || peakR-p.R.Closure>5) falling=true;
        if(falling || p.Peak<60) return;
        if(!complete)
        {
            int sites=p.L.Quality.Mask | (p.R.Quality.Mask<<3);
            if(mask!=0 && mask!=sites) { Reject(); return; }
            mask=sites;
        }
        good++;
        for(int i=0;i<2;i++)
        {
            if(!DirectionStudy.InBand(i,p.Peak)) continue;
            prefix[i].Include(p,s);
            if(complete) full[i]++;
            else partial[i]++;
        }
    }

    internal void Finish(bool controlOnly)
    {
        Reject();
        Console.WriteLine($"REFERENCE strictOriginal={geometry.Cycles(0)-added[0]},{geometry.Cycles(1)-added[1]} strictEarly={early.Support(0)-added[0]},{early.Support(1)-added[1]} added={string.Join(',',added)} withPair={string.Join(',',fromPairs)} recovered={recovered} rejected={rejected} ready={Ready} controlOnly={controlOnly}");
    }
}
