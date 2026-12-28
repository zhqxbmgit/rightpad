using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// All decisions here are retrospective *replays* of prefix-only rules. A pulse
// is an offline diagnostic, with no route to an input or feedback backend.
internal enum Candidate
{
    A4, L3, V5, Duration, Envelope, Shape, Aperture, Agreement,
    LeftRelative, RightLead, LeftSwap, Split, Guarded, Confirmed
}
internal readonly record struct ObservationPulse(int Index,Side Side,long? Origin);
internal sealed record CandidateStream(bool[] Observed,bool[] Available,ObservationPulse[] Reports);
internal sealed record ScanResult(CandidateStream[] Streams,int Changes,int Held,int Broken,int Unarmed,int FellBeforeHold)
{
    internal CandidateStream this[Candidate id]=>Streams[(int)id];
}

internal static class CandidateScan
{
    private static readonly Candidate[] NewRows=[Candidate.Duration,Candidate.Envelope,Candidate.Shape,
        Candidate.Aperture,Candidate.Agreement];

    internal readonly record struct Size(double Rise,double Drop)
    {
        internal double Level=>Math.Min(Rise,Drop);
        internal bool Relaxed=>Math.Max(Rise,Drop)<=.65;
    }

    private static Size? Current(EyeCurves b,OpeningEye rest,int i,int e)
    {
        if(b.Line(Signal.Score,e).Raw[i] is not {} score || b.Line(Signal.Band,e).Raw[i] is not {} band)
            return null;
        return new((score-rest.Score)/rest.Rise,(rest.Band-band)/rest.Drop);
    }

    // Central signed separation and the mean of the other two projections.
    // The latter's model order isn't anatomically mirrored between the eyes.
    // Use each eye's own baseline in percentage points of eye width.
    internal static double? Aperture(EyeCurves b,int i)
    {
        double? Difference(Signal s)=>b.Line(s,0).Delta(i) is {} l && b.Line(s,1).Delta(i) is {} r?
            Math.Max(0,l)-Math.Max(0,r):null;
        var center=Difference(Signal.GapB);
        var sides=(Difference(Signal.GapA)+Difference(Signal.GapC))/2;
        if(center==null || sides==null) return null;
        if(Math.Sign(center.Value)!=Math.Sign(sides.Value)) return 0;
        return Math.Sign(center.Value)*Math.Min(Math.Abs(center.Value),Math.Abs(sides.Value));
    }

    internal sealed class Support
    {
        private int sign,mask;
        private long since;
        internal int Vote(double? value,long now,int regions=1)
        {
            int next=value is >=1?1:value is <=-1?-1:0;
            mask&=regions;
            if(next!=sign || mask==0) { since=now;sign=next;mask=regions; }
            return now-since>=T(25)?sign:0;
        }
    }

    internal static int Agree(int temporal,int spatial,int aperture)
    {
        if(temporal*spatial<0 || temporal*aperture<0 || spatial*aperture<0) return 0;
        int sum=temporal+spatial+aperture;
        return Math.Abs(sum)>=2?Math.Sign(sum):0;
    }

    private sealed class Episode(long start,bool compareSides)
    {
        private readonly Support shape=new(),gaps=new();
        private readonly long?[] since=[null,null];
        private readonly double[] strongest=[0,0];
        internal long Start=>start;
        internal SideDecision? Decision { get; }=compareSides?new(start):null;
        internal bool LiveLeft,LiveRight;
        internal bool Held;
        internal bool Returning;
        internal int Sent;

        // Only evaluate while the same eye has sustained both signals. The
        // directions accumulate in parallel with the hold; never wait twice.
        internal int[] Votes(long at,Size left,Size right,double? temporal,double? spatial,int regions,double? aperture)
        {
            long Time(int e,Size value)
            {
                // Never acquire a direction just because the companion
                // reopened first, even if both geometric signals agree.
                if(since[e]!=null && (value.Level<1 || value.Level<strongest[e]*.65))
                    Returning=true;
                if(value.Level<1) return 0;
                since[e]??=at;
                strongest[e]=Math.Max(strongest[e],value.Level);
                return at-since[e]!.Value;
            }
            long l=Time(0,left),r=Time(1,right);
            if(Returning) return [0,0,0,0,0];
            bool liveL=l>=T(90),liveR=r>=T(90);
            LiveLeft=liveL;
            LiveRight=liveR;
            Held|=liveL || liveR;
            int duration=l-r>=T(60)?1:r-l>=T(60)?-1:0;
            int envelope=temporal is >=.5?1:temporal is <=-.5?-1:0;
            int local=shape.Vote(spatial,at,regions),gap=gaps.Vote(aperture,at);
            int Allow(int side)=>side switch
            {
                1 when liveL=>1,
                -1 when liveR=>-1,
                _=>0
            };
            return [Allow(duration),Allow(envelope),Allow(local),Allow(gap),Allow(Agree(envelope,local,gap))];
        }
    }

    internal static ScanResult Run(EyeCurves b,SideScan? sides=null)
    {
        int n=b.Ticks.Length;
        var rows=Enumerable.Range(0,1+(int)Candidate.Agreement);
        var observed=rows.Select(_=>new bool[n]).ToArray();
        var available=rows.Select(_=>new bool[n]).ToArray();
        var reports=rows.Select(_=>new List<ObservationPulse>()).ToArray();
        var spatial=LocalShapeEvidence.Extract(b,out var masks);
        var temporal=TemporalEvidence.Extract(b);
        if(spatial.Length!=n || temporal.Length!=n) throw new InvalidDataException("Evidence clock");
        long gate=b.Begin+T(3000);
        var rest=b.Reviewed.Scan.Rest;
        int changes=0,held=0,broken=0,unarmed=0,fell=0;
        long? calm=null;
        bool ready=false,high=false;
        Episode? episode=null;
        for(int i=0;i<n;i++)
        {
            var t=b.Ticks[i];
            if(t.At<gate) continue;
            for(int row=0;row<3;row++)
            {
                var state=t.Row(row);
                observed[row][i]=available[row][i]=state.Probe.Available;
                if(state.Report!=Side.None) reports[row].Add(new(i,state.Report,null));
            }
            if(rest==null) continue;
            if(t.Delivered-t.At>=T(100) || t.Delivered<t.At ||
                i>0 && (t.At-b.Ticks[i-1].At>T(65) || t.Seq!=b.Ticks[i-1].Seq+1) ||
                Current(b,rest.Left,i,0) is not {} l || Current(b,rest.Right,i,1) is not {} r)
            {
                if(episode!=null) broken++;
                episode=null;
                ready=high=false;
                calm=null;
                continue;
            }
            if(l.Relaxed && r.Relaxed)
            {
                calm??=t.At;
                if(t.At-calm>=T(80))
                {
                    ready=true;
                    episode=null;
                }
            }
            else calm=null;
            bool crossing=Math.Max(l.Level,r.Level)>=1;
            if(crossing && !high)
            {
                if(ready)
                {
                    episode=new(t.At,sides!=null);
                    changes++;
                    ready=false;
                }
                else unarmed++;
            }
            high=crossing;
            double? shape=spatial[i],time=temporal[i],gap=Aperture(b,i);
            int sources=(shape.HasValue?1:0)+(time.HasValue?1:0)+(gap.HasValue?1:0);
            bool prior=episode?.Held??false;
            bool inTime=episode is {Returning:false} && t.At-episode.Start<=T(240);
            var votes=inTime?episode!.Votes(t.At,l,r,time,shape,masks[i],gap):null;
            if(inTime && episode!.Returning)
            {
                if(!prior) fell++;
                inTime=false;
            }
            if(!prior && episode?.Held==true) held++;
            sides?.Step(i,t.At,l,r,gap,ready,inTime?episode!.Decision:null,
                episode?.LiveLeft==true,episode?.LiveRight==true);
            for(int j=0;j<NewRows.Length;j++)
            {
                var method=NewRows[j];
                int row=(int)method;
                bool visible=method switch
                {
                    Candidate.Shape=>shape!=null,
                    Candidate.Envelope=>time!=null,
                    Candidate.Aperture=>gap!=null,
                    Candidate.Agreement=>sources>=2,
                    _=>true
                };
                observed[row][i]=visible;
                bool sent=episode!=null && (episode.Sent&(1<<row))!=0;
                available[row][i]=visible && (ready || inTime && !sent);
                if(!visible || sent || votes==null || votes[j]==0) continue;
                reports[row].Add(new(i,votes[j]>0?Side.Left:Side.Right,episode!.Start));
                episode.Sent|=1<<row;
            }
        }
        return new(rows.Select(i=>new CandidateStream(observed[i],available[i],reports[i].ToArray()))
            .Concat(sides?.Streams()??[]).ToArray(),
            changes,held,broken,unarmed,fell);
    }
}
