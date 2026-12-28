using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;
using Size=Rightpad.Face.Natural.CandidateScan.Size;

namespace Rightpad.Face.Natural;

// One object per shared crossing. Both branches run in every window. The
// prompt, session number and participant's answer never enter this class.
internal sealed class SideDecision(long start)
{
    private readonly CandidateScan.Support relative=new(),lead=new(),swap=new(),combined=new();
    private int first,previous,sent;
    private long? pending;
    private double peakL,peakR;
    private bool incomplete,expired;
    internal long Start=>start;
    internal bool Conflict { get; private set; }
    internal bool LeftThenRight { get; private set; }
    internal bool RightThenLeft { get; private set; }
    internal bool Reopening { get; private set; }
    internal bool Late { get; private set; }
    internal bool Lost { get; private set; }
    internal bool Blocked=>incomplete || expired || Conflict || LeftThenRight || RightThenLeft || Reopening || Late;

    internal bool Sent(Candidate row)=>(sent&(1<<(int)row))!=0;
    internal void Mark(Candidate row)=>sent|=1<<(int)row;

    internal readonly record struct Votes(int Left,int Right,int LeftSwap,int Split,int Guarded,int Confirmed);
    internal Votes Step(long at,double l,double r,bool liveL,bool liveR,double? contrast,double? margin,
        double? aperture=null)
    {
        int a=relative.Vote(contrast/10,at);
        int b=lead.Vote(margin,at);
        int left=a==1 && liveL?1:0;
        int right=b==-1 && liveR?-1:0;
        bool proposeL=contrast>=10 && l>=1,proposeR=margin<=-1 && r>=1;
        bool clash=proposeL && proposeR;
        bool both=contrast!=null && margin!=null;
        int direction=(!both || clash)?0:proposeL?1:proposeR?-1:0;
        int supported=combined.Vote(direction,at);
        int split=supported==1?left:supported==-1?right:0;
        // Change the left rule alone, keeping the original right evidence.
        // The same observation must be available to arbitrate both sides.
        bool rawRight=aperture<=-1 && r>=1;
        int original=contrast==null || aperture==null || proposeL==rawRight?0:proposeL?1:-1;
        int baseline=swap.Vote(original,at);
        int leftSwap=baseline==1?left:baseline==-1 && liveR?-1:0;

        // Do not wait out an inconvenient direction or a missing value. No
        // new direction just because the other eye has started to reopen.
        incomplete|=!both;
        Conflict|=clash;
        LeftThenRight|=first==1 && proposeR;
        RightThenLeft|=first==-1 && proposeL;
        // A single flash before bilateral catch-up must not license a
        // second run of the same sign that appears only on reopening.
        if(direction!=0 && previous!=direction)
        {
            Late|=at-start>T(90);
            Reopening|=direction==1?peakR>=1 && r<peakR && l<=peakL:
                peakL>=1 && l<peakL && r<=peakR;
            if(first==0) first=direction;
        }
        expired|=direction==0 && at-start>=T(90);
        previous=direction;
        peakL=Math.Max(l,peakL);
        peakR=Math.Max(r,peakR);
        int guarded=Blocked || split!=first?0:split;
        // The extra short confirmation starts only once. Future recovery
        // cannot replace a rejected pulse with another peak or another side.
        if(pending!=null && !Sent(Candidate.Confirmed) && guarded==0) Lost=true;
        if(guarded!=0) pending??=at;
        int confirmed=!Lost && pending is {} since && at-since>=T(25)?guarded:0;
        return new(left,right,leftSwap,split,guarded,confirmed);
    }
}

internal sealed class SideScan(EyeCurves block)
{
    private sealed class Output(int n)
    {
        internal readonly bool[] Seen=new bool[n],Available=new bool[n];
        internal readonly List<ObservationPulse> Reports=[];
        internal CandidateStream Finish()=>new(Seen,Available,Reports.ToArray());
    }

    private readonly double?[] contrast=LeftContrast.Extract(block),margin=RightConfirm.Extract(block);
    private readonly Output[] rows=Enum.GetValues<Candidate>().Where(x=>x>=Candidate.LeftRelative)
        .Select(_=>new Output(block.Ticks.Length)).ToArray();
    internal readonly List<SideDecision> Decisions=[];
    internal IEnumerable<CandidateStream> Streams()=>rows.Select(x=>x.Finish());

    internal void Step(int i,long at,Size l,Size r,double? gap,bool ready,SideDecision? current,bool liveL,bool liveR)
    {
        if(current!=null && current.Start==at) Decisions.Add(current);
        var votes=current?.Step(at,l.Level,r.Level,liveL,liveR,contrast[i],margin[i],gap)??default;
        void Add(Candidate id,bool visible,bool blocked,int vote)
        {
            var output=rows[(int)id-(int)Candidate.LeftRelative];
            output.Seen[i]=visible;
            bool can=visible && !blocked && (ready || current!=null && !current.Sent(id));
            output.Available[i]=can;
            if(!can || vote==0 || current==null) return;
            output.Reports.Add(new(i,vote>0?Side.Left:Side.Right,current.Start));
            current.Mark(id);
        }
        // Observation coverage is based on current measurements. History
        // lost in a gap affects decision opportunity, not measurement time.
        bool both=contrast[i]!=null && gap!=null;
        bool blocked=margin[i]==null || current?.Blocked==true;
        Add(Candidate.LeftRelative,contrast[i]!=null,false,votes.Left);
        Add(Candidate.RightLead,gap!=null,margin[i]==null,votes.Right);
        Add(Candidate.LeftSwap,both,false,votes.LeftSwap);
        Add(Candidate.Split,both,margin[i]==null,votes.Split);
        Add(Candidate.Guarded,both,blocked,votes.Guarded);
        Add(Candidate.Confirmed,both,blocked || current?.Lost==true,votes.Confirmed);
    }
}
