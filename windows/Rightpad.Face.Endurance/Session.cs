using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

// Shared reader and control guard require just these two helpers.
internal static class Controller
{
    internal static long Us(long ticks)=>Time.Us(ticks);
    internal static void Require(bool ok,string step)
    {
        if(!ok) throw new InvalidDataException(step);
    }
}

internal static class Desktop
{
    [DllImport("user32.dll")]
    private static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(nint obj,int index,StringBuilder name,int bytes,out int used);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(nint desktop);
    internal static bool Available()
    {
        // DESKTOP_READOBJECTS, UOI_NAME. No switching, activation or input.
        var handle=OpenInputDesktop(0,false,1);
        if(handle==0) return false;
        try {
            var name=new StringBuilder(64);
            return GetUserObjectInformation(handle,2,name,128,out _) &&
                string.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseDesktop(handle); }
    }
}

internal sealed class Coverage(Slice interval)
{
    private readonly Times age=new();
    private readonly long[] usable=new long[6], processed=new long[6];
    private long prior=interval.From,worst,gaps,stale,last;
    internal void Add(Ticket key,long now,bool valid)
    {
        if(key.ArrivalUs<interval.From || now>=interval.Until) return;
        Require(key.ArrivalUs<=now && now>=prior && key.Capture>last,"Observation order");
        last=key.Capture;
        int block=(int)(6*(now-interval.From)/interval.Duration);
        processed[block]++;
        if(now-prior>=250_000) gaps++;
        worst=Math.Max(worst,now-prior);
        prior=now;
        if(!key.Current(now)) { stale++; return; }
        if(!valid) return;
        age.Add(now-key.ArrivalUs);
        usable[block]++;
    }
    internal Report Finish(ResourcesReport data)
    {
        var stats=age.Summary();
        double seconds=interval.Duration/1e6;
        long tail=interval.Until-prior;
        Require(processed.All(x=>x>0) && data.Samples==(int)seconds+1 &&
            Math.Abs(data.SpanSeconds-seconds)<.5,"Incomplete timing");
        return new(seconds,processed,usable,stats?.P95Ms,stale,gaps+(tail>=250_000?1:0),
            Math.Max(worst,tail)/1000d,data);
    }
}

internal sealed record Report(double Seconds,long[] Processed,long[] Usable,double? Age,long Stale,long Pauses,
    double Worst,ResourcesReport Data)
{
    internal double Hz=>Usable.Sum()/Seconds;
    internal string Advice=>Usable.Any(n=>n<Seconds/6) ? "Coverage" :
        Data.SecondHalfDeltaMiB>=64 || Data.HandlesEnd-Data.HandlesStart>=100 ||
        Processed[5]<.8*Processed[0] ? "Review" : "Complete";
    // Aggregate numbers only. Excludes moments, positions, expressions and activation counts.
    internal string Summary()
    {
        var r=Data;
        var points=r.Progress.Where(p=>p.Second%300==0).Take(6);
        string memory=string.Join(",",points.Select(p=>$"{p.HostPrivateMiB+p.LocatorPrivateMiB:F1}"));
        return $"RESULT seconds={Seconds:F0} processed={string.Join(",",Processed)} usable={string.Join(",",Usable)}"+
            $" stale={Stale} age95={Age?.ToString("F1")??"NA"} pauses={Pauses} gap={Worst:F1}"+
            $" cores={r.AverageLogicalCores:F3} private={r.PrivateStartMiB:F1},{r.PrivateEndMiB:F1},{r.PrivatePeakMiB:F1},{r.SecondHalfDeltaMiB:F1}"+
            $" checkpoints={memory} handles={r.HandlesStart},{r.HandlesEnd},{r.HandlesPeak} advice={Advice}";
    }
}

internal sealed class Session(bool fixture)
{
    internal const long Length=1_800_000_000L;
    private const long Warm=4_000_000;
    private readonly Protection guard=new(fixture);
    private Vision? active;
    private bool used,stopped;
    private string stage="opening";
    internal string Diagnostic=>stopped?"cancelled":guard.Failed?"control":stage;
    internal void Stop()
    {
        stopped=true;
        active?.Stop();
    }
    private long nextCheck;
    private void Check(bool force=false)
    {
        Require(!stopped,"Ended");
        long now=Time.Now;
        if(!fixture && (force || now>=nextCheck)) {
            nextCheck=now+250_000;
            if(!Desktop.Available()) {
                stage="desktop";
                throw new InvalidDataException("Desktop unavailable");
            }
            guard.Poll(true);
        }
        if(active?.Expired==true) stage="watch";
        active?.Beat();
    }
    private void Mark(string name)
    {
        stage=name;
        Console.WriteLine("STAGE "+name);
    }
    internal async Task<Report> Run(Action<int> remaining,byte[]? drawing=null)
    {
        Require(!used && fixture==(drawing!=null) && fixture!=PairWindow.Claimed,"Wrong source");
        used=true;
        Check(true);
        Mark("starting");
        long due=Time.Now+25_000_000;
        await using var vision=new Vision(drawing);
        active=vision;
        try {
            do {
                await Task.Delay(60);
                stage=vision.Step;
                Check();
                Require(Time.Now<due,"Startup timeout");
            } while(!vision.Ready);
            long start=Time.Now+Warm;
            long duration=fixture?60_000_000:Length;
            // Only the time bounds are used. There is no game target or play state.
            Slice bounds=new(Mode.On,default,0,start,start+duration);
            var coverage=new Coverage(bounds);
            vision.Bind(coverage);
            using var self=Process.GetCurrentProcess();
            using var usage=new Resources(bounds,null);
            Mark("warming");
            long next=start;
            int left=int.MaxValue;
            while(true) {
                await Task.Delay(60);
                Check();
                long now=Time.Now;
                if(now<next) continue;
                Require(now-next<Round.Heartbeat,"Missed reading");
                usage.Add(new(now,Resources.Read(self.SafeHandle),vision.SampleChildren(),null));
                if(now>=bounds.Until) break;
                if(left==int.MaxValue) Mark("running");
                left=(int)((bounds.Until-next)/1_000_000);
                remaining(left);
                next+=1_000_000;
            }
            vision.Stop();
            Mark("releasing");
            remaining(0);
            await vision.Complete();
            active=null;
            Check(true);
            var report=coverage.Finish(usage.Summary());
            if(!fixture) Require(report.Data.Progress.Length==30,"Missing checkpoints");
            Mark("complete");
            return report;
        }
        finally {
            active=null;
            vision.Stop();
        }
    }
}
