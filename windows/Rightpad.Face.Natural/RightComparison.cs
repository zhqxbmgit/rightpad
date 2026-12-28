using System.Globalization;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Synchronous diagnostics on the same immutable RFJ1 sample as ParallelStudy.
// No per-frame log, task, image queue or output. All times are capture times.
internal sealed class RightComparison(DirectionStudy geometry,EarlyStudy model)
{
    private static readonly RightPlan[] Plans=Enum.GetValues<RightPlan>();
    private readonly RightStudy[] trials=Plans.Select(p=>new RightStudy(geometry,model,p)).ToArray();
    private readonly List<Attempt> attempts=[];
    private readonly int[] left=new int[Plans.Length],right=new int[Plans.Length];
    private int rows,overflow;
    private Attempt? current;
    private bool primed;

    internal IReadOnlyList<Attempt> Attempts=>attempts;
    internal int Rows=>rows;
    internal int Overflow=>overflow;
    internal int RightVotes(RightPlan plan)=>right[(int)plan];
    internal void PrimeRest()
    {
        foreach(var t in trials) t.PrimeRest();
        primed=true;
    }

    private static string Time(long ms)=>ms>=0 ? ms.ToString() : "?";
    private static string Number(double value)=>double.IsFinite(value)
        ? value.ToString("F1",CultureInfo.InvariantCulture) : "?";

    internal sealed class Outcome
    {
        internal Side Vote;
        internal RightPath Path;
        internal long At=-1,StopAt=-1,BranchStopAt=-1,CheckMs,StrongMs;
        internal int Checks;
        internal long BothScore=-1,BothGeometry=-1,LastSeen=-1;
        internal RightDetail Detail;
        internal RightDetail? BeforeLoss;
        internal Gate? PriorGate;
        internal Gate LastGate;
        internal string? Stop;
        internal bool Cut,IncompleteGeometry,HighAtVote;
        internal bool? ClosedAtVote;
        private bool lost;
        private int laterPairs,laterScores;
        internal void Add(Signals s,Pair p,RightStudy t,Side vote,string? interruption)
        {
            long ms=s.Frame.Ms;
            if(At>=0)
            {
                if(vote!=Side.None) throw new InvalidDataException("duplicate right comparison vote");
                if(interruption!=null) Cut=true;
                if(Cut) return;
                LastSeen=ms;
                laterScores++;
                if(BothScore<0 && Math.Min(s.BlinkL,s.BlinkR)>=60) BothScore=ms;
                if(!p.Valid) IncompleteGeometry=true;
                else
                {
                    laterPairs++;
                    if(BothGeometry<0 && Math.Min(p.L.Closure,p.R.Closure)>=90) BothGeometry=ms;
                }
                return;
            }

            LastGate=t.StandardGate;
            Detail=t.Detail;
            BranchStopAt=t.BranchStopMs;
            StrongMs=Math.Max(StrongMs,t.StrongSpan);
            CheckMs=t.CheckSpan;
            Checks=t.ConfirmSamples;
            if(!p.Valid || interruption!=null) lost=true;
            if(!lost) { BeforeLoss=Detail; PriorGate=LastGate; }
            if(Stop==null)
            {
                Stop=interruption ?? (LastGate is Gate.NoRest or Gate.Gap or Gate.Missing or Gate.Conflict
                    or Gate.NoBaseline or Gate.InvalidBlink or Gate.BothClosed or Gate.Reopening or Gate.Expired
                    or Gate.Reversal ? LastGate.ToString() : null);
                if(Stop!=null) StopAt=ms;
            }
            if(vote==Side.None) return;
            Vote=vote;
            Path=t.Path;
            At=ms;
            HighAtVote=Math.Min(s.BlinkL,s.BlinkR)>=60;
            ClosedAtVote=p.Valid ? Math.Min(p.L.Closure,p.R.Closure)>=90 : null;
        }

        internal void Report(RightPlan plan,long first60)
        {
            long delay=At<0 || first60<0 ? -1 : At-first60;
            Console.WriteLine($"  RIGHT_PLAN {plan} vote={Vote} path={Path} atMs={Time(At)} from60Ms={Time(delay)} baseStop={Stop ?? "-"} stopMs={Time(StopAt)} baseGate={LastGate} lastValidGate={PriorGate?.ToString() ?? "?"} lastValidBranch={BeforeLoss?.ToString() ?? "?"} branch={Detail} branchStopMs={Time(BranchStopAt)} maxStrongMs={StrongMs} checks={Checks} checkMs={CheckMs}");
            if(At>=0)
                Console.WriteLine($"    FOLLOW highAtVote={HighAtVote} closedAtVote={ClosedAtVote?.ToString() ?? "?"} laterScores={laterScores} laterPairs={laterPairs} throughMs={Time(LastSeen)} cut={Cut} incompleteGeometry={IncompleteGeometry} bothScoreMs={Time(BothScore)} bothGeometryMs={Time(BothGeometry)}");
        }
    }

    // Aggregate across the first right projection loss only. Keep signed
    // right-minus-left blink differences. Never replace absent sites with zero.
    internal sealed class Slice
    {
        private double diff,leftScore,leftClosure,leftSquint;
        internal int Scores,FullLeft,Squints;
        internal double MeanDiff=>Scores==0 ? double.NaN : diff/Scores;
        internal void Add(Signals s,Pair p)
        {
            Scores++;
            diff-=s.Blink;
            leftScore+=s.BlinkL;
            if(s.SquintValid) { Squints++; leftSquint+=s.SquintL; }
            if(p.L.Status==Status.Full) { FullLeft++; leftClosure+=p.L.Closure; }
        }
        internal void Report(int lo,int hi)
        {
            if(Scores==0) return;
            Console.WriteLine($"  AFTER_LOSS ms=[{lo},{hi}) n={Scores} meanBlinkRminusL={Number(MeanDiff)} meanBlinkL={Number(leftScore/Scores)} fullL={FullLeft} meanClosureL={Number(leftClosure/FullLeft)} squints={Squints} meanSquintL={Number(leftSquint/Squints)}");
        }
    }

    internal sealed class Attempt(long start)
    {
        internal readonly Outcome[] Methods=Plans.Select(_=>new Outcome()).ToArray();
        internal readonly Slice[] After=[new(),new(),new()];
        internal long Loss=-1,First60=-1,RestAt=-1,Longest,BeforeSpan=-1;
        internal long Left75=-1,Left60=-1,LostLead=-1,LastLoss=-1;
        internal double LeftRate=double.NaN;
        internal string? Cut;
        internal bool LeftMissing;
        private long run=-1,pre=-1,last=-1,preStart=-1;
        private long gR=-1,gL=-1,bR=-1,bL=-1;
        private double preLeft=double.NaN,preScore=double.NaN,preDiff=double.NaN;
        private bool ended;
        private int rightSamples;

        internal void Observe(Signals s,Pair p,RightStudy baseline,string? interruption)
        {
            long ms=s.Frame.Ms;
            if(interruption!=null) { Cut??=interruption; return; }
            if(Cut!=null) return;
            last=ms;
            if(Loss<0)
            {
                if(!p.Valid)
                {
                    var q=p.R.Quality;
                    if(p.R.Status!=Status.Insufficient || !q.Axis || q.Negative==0 || q.Missing!=0 || q.Over!=0)
                    {
                        Cut=$"{p.L.Status}/{p.R.Status}";
                        return;
                    }
                    Loss=ms;
                    if(run>=0) BeforeSpan=pre-run;
                }
                else
                {
                    if(gR<0 && p.R.Low>=35) gR=ms;
                    if(gL<0 && p.L.High>=35) gL=ms;
                    if(bR<0 && s.BlinkR>=35) bR=ms;
                    if(bL<0 && s.BlinkL>=35) bL=ms;
                    if(First60<0 && p.Peak>=60) First60=ms;
                    if(baseline.EvidenceSide==Side.Right &&
                        baseline.StandardGate is Gate.Accumulating or Gate.WeakAverage or Gate.Right)
                    {
                        if(run<0) run=ms;
                        Longest=Math.Max(Longest,ms-run);
                        rightSamples++;
                    }
                    else run=-1;
                    if(preStart<0) preStart=ms;
                    pre=ms;
                    preLeft=p.L.Status==Status.Full ? p.L.Closure : double.NaN;
                    preScore=s.BlinkL;
                    preDiff=-s.Blink;
                    return;
                }
            }
            if(ended) return;
            var quality=p.R.Quality;
            if(p.R.Status!=Status.Insufficient || !quality.Axis || quality.Negative==0 ||
                quality.Missing!=0 || quality.Over!=0 || ms-Loss>=160)
            {
                ended=true;
                return;
            }
            LastLoss=ms;
            long offset=ms-Loss;
            After[offset<40 ? 0 : offset<80 ? 1 : 2].Add(s,p);
            if(Left60<0 && s.BlinkL>=60) Left60=ms;
            if(LostLead<0 && -s.Blink<15) LostLead=ms;
            if(p.L.Status!=Status.Full) LeftMissing=true;
            if(Left75<0 && p.L.Status==Status.Full && p.L.High>=75)
            {
                Left75=ms;
                if(!LeftMissing && pre>=0 && preLeft<75) LeftRate=1000*(p.L.Closure-preLeft)/(ms-pre);
            }
        }

        private static string Lag(long left,long right)=>left<0 || right<0 ? "?" : (left-right).ToString();
        internal void Report(int index)
        {
            Console.WriteLine($"RIGHT_ATTEMPT {index} startMs={start} first60Ms={Time(First60)} gapLeadMs={Lag(gL,gR)} blinkLeadMs={Lag(bL,bR)} rightEvidenceN={rightSamples} longestRightMs={Longest} cut={Cut ?? "-"} lastMs={Time(last)} restMs={Time(RestAt)}");
            if(Loss>=0)
            {
                Console.WriteLine($"  RIGHT_LOSS atMs={Loss} preMs={Time(pre)} validSpanMs={Lag(pre,preStart)} priorRightRunMs={Time(BeforeSpan)} preClosureL={Number(preLeft)} preBlinkL={Number(preScore)} preBlinkRminusL={Number(preDiff)} throughMs={Time(LastLoss)} leftMissing={LeftMissing} left75Ms={Time(Left75)} leftRatePctPerSec={Number(LeftRate)} leftBlink60Ms={Time(Left60)} diffBelow15Ms={Time(LostLead)}");
                After[0].Report(0,40); After[1].Report(40,80); After[2].Report(80,160);
            }
            for(int i=0;i<Plans.Length;i++) Methods[i].Report(Plans[i],First60);
        }
    }

    internal void Record(Signals s,Pair p,Decision prior,bool gap,string? rejected)
    {
        rows++;
        string? interruption=rejected ?? (gap ? "gap" : !s.BlinkValid ? "blink" : null);
        Span<Side> votes=stackalloc Side[Plans.Length];
        for(int i=0;i<trials.Length;i++)
        {
            var t=trials[i];
            votes[i]=t.Step(s);
            if(t.Steps!=rows || t.StandardGate!=prior.Reason ||
                (i==0 && votes[i]!=prior.Candidate) || (votes[i]==Side.Left && prior.Candidate!=Side.Left))
                throw new InvalidDataException("right comparison alignment");
            if(votes[i]==Side.Right) right[i]++;
            if(votes[i]==Side.Left) left[i]++;
        }
        if(p.Relaxed)
        {
            if(current!=null)
            {
                current.RestAt=s.Frame.Ms;
                if(interruption!=null)
                {
                    current.Cut??=interruption;
                    foreach(var m in current.Methods) if(m.At>=0) m.Cut=true;
                }
            }
            current=null;
            return;
        }
        if(current==null)
        {
            current=new(s.Frame.Ms);
            if(attempts.Count<64) attempts.Add(current);
            else overflow++;
        }
        current.Observe(s,p,trials[0],interruption);
        for(int i=0;i<trials.Length;i++)
            current.Methods[i].Add(s,p,trials[i],votes[i],interruption);
    }

    internal void Report(string key,int count,int kept,int dropped)
    {
        if(rows!=count || kept!=attempts.Count || dropped!=overflow)
            throw new InvalidDataException("right comparison count");
        Console.WriteLine($"RIGHT_BLOCK {key} rowsEach={rows} priorRest={primed} attempts={attempts.Count} overflow={overflow} order=Standard70,Short,Joint,Confirm left={string.Join(',',left)} right={string.Join(',',right)}");
        for(int i=0;i<attempts.Count;i++) attempts[i].Report(i+1);
    }
}
