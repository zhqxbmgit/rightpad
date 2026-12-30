using Rightpad.Face.EyeActions;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.LoadStudy
{
    internal sealed class Continuity(Slice window)
    {
        private readonly Times age=new();
        private readonly Times[] blocks=Enumerable.Range(0,6).Select(_=>new Times()).ToArray();
        private readonly long[] taken=new long[6];
        private long prior=window.From,last,stale,worst,gap100,gap250;
        private int closed;
        internal string PartialCounts()=>string.Join(',',taken.Sum(),stale,gap100,gap250);
        private bool sealedReport;
        // Called only under BackgroundClock.gate. A result captured just
        // before a block boundary may arrive in the next block. Do not seal
        // until even that result could no longer be fresh.
        internal Cutoff? CheckCoverage(long now)
        {
            long end=Math.Min(window.Until,now);
            if(end<window.From) return null;
            long gap=end-prior;
            if(gap>=Round.NoFrame)
                return new("Gap",end-window.From,age.Count,gap);
            long length=window.Duration/6;
            while(closed<6 && (end==window.Until ||
                end>=window.From+(closed+1)*length+Ticket.Deadline))
            {
                if(blocks[closed++].Count<length/1_000_000)
                    return new("Block",end-window.From,age.Count,gap);
            }
            return null;
        }
        private void Gap(long duration)
        {
            Require(duration>=0,"Time order");
            worst=Math.Max(worst,duration);
            if(duration>=100_000) gap100++;
            if(duration>=250_000) gap250++;
        }

        internal void Record(Ticket key,long now,bool valid)
        {
            if(key.ArrivalUs<window.From || now>=window.Until) return;
            Require(!sealedReport && key.Capture>last && now>=key.ArrivalUs && now>=prior,"Frame order");
            last=key.Capture;
            int i=(int)((key.ArrivalUs-window.From)*6/window.Duration);
            taken[i]++;
            if(!key.Current(now)) { stale++; return; }
            if(!valid) return;
            Gap(now-prior);
            prior=now;
            age.Add(now-key.ArrivalUs);
            blocks[i].Add(now-key.ArrivalUs);
        }

        internal ReadingsReport Seal(int count)
        {
            Require(!sealedReport && count==age.Count && blocks.Sum(b=>b.Count)==count &&
                taken.Sum()>=count+stale,"Measurement mismatch");
            sealedReport=true;
            Gap(window.Until-prior);
            return new(taken,blocks.Select(b=>b.Count).ToArray(),age.Summary(),stale,worst/1000d,gap100,gap250);
        }
    }
    internal sealed record ReadingsReport(long[] Taken,long[] Fresh,Distribution? Age,long Stale,
        double Worst,long Gap100,long Gap250);
}

namespace Rightpad.Face.GameCheck
{
    internal readonly record struct Group(Counters Host,Counters Locator,Counters Capture)
    {
        private static Counters Sum(Counters x,Counters y)=>new(x.CpuTicks+y.CpuTicks,
            x.Private+y.Private,x.Working+y.Working,x.Handles+y.Handles);
        internal Counters Children=>Sum(Locator,Capture);
        internal Counters All=>Sum(Host,Children);
        private static string Point(Counters x)=>$"{x.Private/1048576d:F1},{x.Handles}";
        internal string Pack()=>$"{Point(Host)},{Point(Locator)},{Point(Capture)}";
    }

    internal sealed class Sampler(Slice run):IDisposable
    {
        private readonly Resources usage=new(run,null);
        private readonly List<Group> points=[];
        private readonly List<double> cpu=[];
        private int number;
        private long previousAt,previousTicks;
        private int Seconds=>(int)(run.Duration/1_000_000);
        internal void Add(long now,Group sample)
        {
            long lag=now-(run.From+number*1_000_000L);
            Require(lag>=0 && lag<Round.Heartbeat && number<=Seconds,"Resource sample missed");
            usage.Add(new(now,sample.Host,sample.Children,null));
            // Extra startup point at 6 s in the short trial, 60 s in the long one.
            if(number==Seconds/30) points.Add(sample);
            if(number%(Seconds/6)==0)
            {
                if(number>0) cpu.Add((sample.All.CpuTicks-previousTicks)/((now-previousAt)*10d));
                previousTicks=sample.All.CpuTicks;
                previousAt=now;
                points.Add(sample);
            }
            number++;
        }
        internal string PartialUsage()
        {
            if(number<2) return "none";
            var r=usage.Summary();
            return $"{r.Samples},{r.SpanSeconds:F3},{r.AverageLogicalCores:F3},"+
                $"{r.PrivateStartMiB:F1},{r.PrivateEndMiB:F1},{r.PrivatePeakMiB:F1},{r.WorkingSetPeakSumMiB:F1},"+
                $"{r.HandlesStart},{r.HandlesEnd},{r.HandlesPeak}";
        }
        internal Report Seal(BackgroundClock owner,OnsetStream path)
        {
            Require(owner.Reason==End.Complete && owner.Window==run && path.Clean,"Incomplete run");
            var usageReport=usage.Summary();
            Require(usageReport.Samples==Seconds+1 && usageReport.Progress.Length==Seconds/60 &&
                points.Count==8 && cpu.Count==6 && Math.Abs(usageReport.SpanSeconds-Seconds)<.5,
                "Resource coverage");
            var warm=path.Warm??throw new InvalidDataException("Missing warm boundary");
            var all=path.Totals;
            var end=path.AtCutoff??all;
            Require(all.Complete && all.Balanced && !path.State.Any && path.State.Light==None,
                "Unbalanced actions");
            var frames=owner.Stats!.Seal(end.Frames-warm.Frames);
            var waiting=owner.Waiting;
            return new(Seconds,frames,usageReport,points.ToArray(),cpu.ToArray(),
                Eye.Of(end.L,warm.L,all.L),Eye.Of(end.R,warm.R,all.R),waiting.Losses,waiting.WaitingUs/1e6);
        }
        public void Dispose()=>usage.Dispose();
    }

    // Window starts, followed by whole-session counts for the release audit.
    internal sealed record Eye(int Lights,int Clicks,int Protected,int Missed,int Extra,int Pressed,int Released)
    {
        internal static Eye Of(SideTotals end,SideTotals warm,SideTotals all)=>
            new(end.Lights-warm.Lights,end.Taps-warm.Taps,end.Skipped-warm.Skipped,
                all.Missed,all.Extra,all.Presses,all.Released);
        internal string Pack()=>string.Join(",",Lights,Clicks,Protected,Missed,Extra,Pressed,Released);
        internal bool Balanced=>Missed==0 && Extra==0 && Pressed==Released && Lights==Clicks+Protected;
    }

    internal sealed record Report(int Seconds,ReadingsReport Frames,ResourcesReport Usage,
        Group[] Points,double[] Cpu,Eye LeftEye,Eye RightEye,int Losses,double Waiting)
    {
        internal string Diagnostics {get;init;}="";
        internal double Hz=>Frames.Fresh.Sum()/(double)Seconds;
        internal string Advice=>!LeftEye.Balanced || !RightEye.Balanced ? "Actions" :
            Frames.Fresh.Any(n=>n<Seconds/6) || Frames.Worst>=2500 ? "Coverage" :
            Usage.SecondHalfDeltaMiB>=64 || Usage.HandlesEnd-Usage.HandlesStart>=100 ||
            Frames.Taken[5]<.8*Frames.Taken[0] || Frames.Fresh[5]<.8*Frames.Fresh[0] ||
            Waiting>0 || Losses>0 ? "Review" : "Complete";

        internal string Summary()
        {
            var r=Usage;
            var f=Frames;
            var p=f.Age;
            return $"RESULT seconds={Seconds} taken={string.Join(',',f.Taken)} valid={string.Join(',',f.Fresh)}"+
                $" flow={f.Stale},{f.Gap100},{f.Gap250},{f.Worst:F2},{p?.P95Ms??0:F1},{p?.P99Ms??0:F1},{Losses},{Waiting:F3}"+
                $" cpu={r.AverageLogicalCores:F3},{string.Join(',',Cpu.Select(x=>x.ToString("F3")))}"+
                $" memory={r.PrivatePeakMiB:F1},{r.SecondHalfDeltaMiB:F1},{r.WorkingSetPeakSumMiB:F1},{r.HandlesPeak}"+
                $" points={string.Join('/',Points.Select(x=>x.Pack()))}"+
                $" left={LeftEye.Pack()} right={RightEye.Pack()} advice={Advice}"+Diagnostics;
        }
    }
}
