namespace Rightpad.Face.EyeActions;

internal enum FreePhase { Preparing, Watch, Blink, Settle, Play }
internal enum SequenceKind { Separate, LL, RR, LR, RL, Fragment }
internal readonly record struct FreeStep(FreePhase Phase,int Seconds,int LeftCount,int RightCount);

// All policies consume the same admitted classifications. The analysis windows
// below label evidence only. They never change the detector or action timing.
internal sealed class FreeWay(string name,bool oneRest,bool allowGap)
{
    internal readonly string Name=name;
    internal readonly TrialRule Rule=new(oneRest,allowGap);
    internal int Watch,Blink,Settle,Joined,Groups,Added,Lost,AddedClean,NewTight;
    internal readonly int[] Starts=new int[2],Hits=new int[6],Both=new int[6],Tight=new int[4];
    internal readonly int[][] Raw=[new int[8],new int[8]];
    internal readonly int[][] StrongDenied=[new int[8],new int[8]];
    internal readonly int[][] Denied=[new int[8],new int[8],new int[8],new int[8]];
    internal readonly int[] Recovered=new int[8];
    internal int Near=>Tight.Sum();
    internal int Same=>Hits[1]+Hits[2];
    internal int Switch=>Hits[3]+Hits[4];
    internal int Controls=>Watch+Blink+Settle;
    internal bool RawFired,Fired,Previous;
    internal Block First,Why;

    internal void Record(SequenceKind kind,int rests,long gap,bool baseline,bool oldTight,Block oldWhy)
    {
        int k=(int)kind;
        int cat=k switch {1 or 2=>1,3 or 4=>2,5=>3,_=>0};
        bool tight=Fired && Previous && cat==1 && gap<=FreeStudy.CloseUs;
        if(Fired) {
            Hits[k]++;
            Groups++;
            if(Previous && k!=0) Both[k]++;
            if(tight) {
                Tight[Math.Min(3,rests)]++;
                if(!oldTight) NewTight++;
            }
            if(!baseline) {
                Added++;
                Recovered[(int)oldWhy]++;
                if(!tight && cat is 1 or 2 && Previous) AddedClean++;
            }
        } else {
            Denied[cat][(int)Why]++;
            if(baseline) Lost++;
        }
        Previous=Fired;
    }

    internal bool Valid(FreeStudy trial)
    {
        if(Groups!=Hits.Sum() || Added!=Recovered.Sum() || Groups!=trial.Ways[0].Groups+Added-Lost ||
            AddedClean>Added || NewTight>Near || Near>Both[1]+Both[2]) return false;
        for(int i=0;i<6;i++) if(Hits[i]>trial.Groups[i] || Both[i]>Hits[i]) return false;
        for(int i=0;i<2;i++) {
            int strong=StrongDenied[i].Sum();
            if(Raw[i].Sum()+Starts[i]!=trial.Runs[i] || strong>trial.Pairs[i] ||
                trial.Pairs[i]-strong>Starts[i] || StrongDenied[i].Where((n,j)=>n>Raw[i][j]).Any()) return false;
        }
        var count=trial.Groups;
        return Denied[0].Sum()+Hits[0]==count[0] && Denied[1].Sum()+Same==count[1]+count[2] &&
            Denied[2].Sum()+Switch==count[3]+count[4] && Denied[3].Sum()+Hits[5]==count[5];
    }

    // Fixed size. No samples, timestamps, scored frames or event stream.
    internal string Numbers()=>string.Join(",",new[]{Starts[0],Starts[1],Watch,Blink,Settle,Joined,
        Groups,Added,Lost,AddedClean,NewTight}.Concat(Hits).Concat(Both).Concat(Tight)
        .Concat(Raw[0]).Concat(Raw[1]).Concat(Denied.SelectMany(d=>d)).Concat(Recovered)
        .Concat(StrongDenied[0]).Concat(StrongDenied[1]));
}

internal sealed class FreeStudy
{
    internal const long FastUs=600_000, CloseUs=120_000;
    internal readonly FreeWay[] Ways=[new("A",false,false),new("B",true,false),
        new("C",false,true),new("D",true,true)];
    internal readonly int[] Runs=new int[2],Pairs=new int[2],Groups=new int[6];
    internal readonly int[] ClassCounts=new int[5],Singles=new int[6],SingleEnd=new int[5];
    // For each quick transition: no natural frame, one, two, three or more.
    internal readonly int[][] Rests=[new int[4],new int[4],new int[4]];
    internal int Different,Interruptions,WatchFrames,BlinkFrames,PlayFrames,Pick;
    internal bool Finished {get;private set;}
    internal bool Complete=>!brokenControl && WatchFrames>=12 && BlinkFrames>=12 && PlayFrames>0;
    internal int Same=>Groups[1]+Groups[2];
    internal int Switch=>Groups[3]+Groups[4];
    private readonly Verdict[] results=new Verdict[4];
    private FreePhase current,prior;
    private long phaseAt;
    private bool brokenControl,restartPhase;
    private Intent raw,group,previous;
    private long firstAt,lastAt,previousAt;
    private int runSize,size,rests;
    private bool gap;

    // Only a short negative control is prompted. Spend all remaining time in
    // self-paced use. An in-flight result keeps its exposure's original phase.
    internal FreeStep Advance(long now)
    {
        long duration=current switch {
            FreePhase.Watch or FreePhase.Blink=>3_000_000,
            FreePhase.Settle=>1_200_000, FreePhase.Play=>long.MaxValue, _=>0
        };
        if(restartPhase) {
            prior=current;
            phaseAt=now;
            restartPhase=false;
        } else if(!Finished && current!=FreePhase.Play && now-phaseAt>=duration) {
            prior=current;
            current++;
            phaseAt=now;
            duration=current switch {FreePhase.Play=>0,FreePhase.Settle=>1_200_000,_=>3_000_000};
        }
        int seconds=current==FreePhase.Play?0:(int)Math.Max(0,(phaseAt+duration-now+999_999)/1_000_000);
        return new(current,seconds,Ways[0].Starts[0],Ways[0].Starts[1]);
    }

    internal void Sample(Ticket key,Evidence e,Intent light,Intent press)
    {
        if(Finished) return;
        long t=key.ArrivalUs;
        FreePhase phase=t<phaseAt?prior:current;
        for(int i=0;i<4;i++) {
            var way=Ways[i];
            var v=results[i]=way.Rule.Next(t,e);
            if(i==0 && (light!=v.Light || press!=v.Start)) Different++;
            if(v.Start==None) continue;
            if(phase==FreePhase.Watch) way.Watch++;
            else if(phase==FreePhase.Blink) way.Blink++;
            else if(phase!=FreePhase.Play) way.Settle++;
        }
        if(phase==FreePhase.Watch) WatchFrames++;
        if(phase==FreePhase.Blink) BlinkFrames++;
        if(phase!=FreePhase.Play) return;
        PlayFrames++;
        ClassCounts[e switch {Evidence.Rest=>0,Evidence.Reject=>1,Evidence.Veto=>2,Evidence.Left=>3,
            Evidence.Right=>4,_=>throw new InvalidDataException("Non-visible evidence")}]++;
        var side=e switch {Evidence.Left=>Left,Evidence.Right=>Right,_=>None};
        if(raw!=side) EndRaw(e);
        if(side==None) {
            if(e==Evidence.Reject && group!=None && !gap && t-lastAt<80_000) gap=true;
            else EndGroup();
            if(e==Evidence.Rest) rests=Math.Min(3,rests+1);
            return;
        }

        if(group!=side || gap && t-lastAt>80_000) EndGroup();
        if(group==None) {group=side;firstAt=t;}
        int eye=side==Left?0:1;
        if(raw==None) {raw=side;Runs[eye]++;}
        if(++runSize==2) Pairs[eye]++;
        size++;
        lastAt=t;
        for(int i=0;i<4;i++) {
            var way=Ways[i];
            var v=results[i];
            if(runSize==1) {
                way.First=v.Why;
                if(size==1 || way.Why==Block.Single && v.Why!=Block.Single) way.Why=v.Why;
            }
            if(v.Start==None) continue;
            way.Starts[eye]++;
            if(gap) way.Joined++;
            way.RawFired=way.Fired=true;
        }
        gap=false;
    }

    private void EndRaw(Evidence end=Evidence.Missing)
    {
        if(raw==None) return;
        int i=raw==Left?0:1;
        if(runSize==1) SingleEnd[end switch {Evidence.Rest=>0,Evidence.Reject=>1,Evidence.Veto=>2,
            Evidence.Left or Evidence.Right=>3,_=>4}]++;
        foreach(var way in Ways) {
            if(!way.RawFired) {
                way.Raw[i][(int)way.First]++;
                if(runSize>=2) way.StrongDenied[i][(int)way.First]++;
            }
            way.RawFired=false;
        }
        raw=None;
        runSize=0;
    }

    private void EndGroup()
    {
        if(group==None) return;
        long us=firstAt-previousAt;
        var kind=previous==None || us>FastUs?SequenceKind.Separate:
            previous!=group?previous==Left?SequenceKind.LR:SequenceKind.RL:
            rests==0?SequenceKind.Fragment:group==Left?SequenceKind.LL:SequenceKind.RR;
        // A stray frame cannot turn the next pair into an apparent reversal.
        if(size==1) Singles[(int)kind]++;
        else {
            Groups[(int)kind]++;
            if(kind!=SequenceKind.Separate) {
                int k=kind switch {SequenceKind.LR=>1,SequenceKind.RL=>2,_=>0};
                Rests[k][rests]++;
            }
            var baseline=Ways[0];
            bool tight=baseline.Fired && baseline.Previous && us<=CloseUs &&
                kind is SequenceKind.LL or SequenceKind.RR;
            foreach(var way in Ways) way.Record(kind,rests,us,baseline.Fired,tight,baseline.Why);
            previous=group;
            previousAt=lastAt;
            rests=0;
        }
        foreach(var way in Ways) way.Fired=false;
        group=None;
        size=0;
        gap=false;
    }

    private void Flush()
    {
        EndRaw();
        EndGroup();
        previous=None;
        previousAt=0;
        rests=0;
        foreach(var way in Ways) {
            way.Previous=false;
            way.Rule.Reset();
        }
    }

    internal void Break()
    {
        if(Finished) return;
        if(current!=FreePhase.Preparing) {
            Interruptions++;
            if(current!=FreePhase.Play) brokenControl=restartPhase=true;
        }
        Flush();
    }

    internal void Finish()
    {
        if(Finished) return;
        Flush();
        Finished=true;
        Pick=Suggest();
    }

    // A label-free comparison can prioritize another trial, never certify
    // detection accuracy. More raw starts alone do not qualify a candidate.
    private int Suggest()
    {
        if(Different!=0 || !Complete || Same+Switch<3) return 0;
        int pick=0,best=1;
        for(int i=1;i<4;i++) {
            var w=Ways[i];
            if(w.Controls!=0 || w.NewTight!=0 || w.Lost!=0 || w.AddedClean<=best ||
                w.Hits[5]>Ways[0].Hits[5]) continue;
            best=w.AddedClean;
            pick=i+1;
        }
        return pick;
    }

    internal bool Valid=>Finished && ClassCounts.Sum()==PlayFrames && Ways.All(w=>w.Valid(this)) &&
        SingleEnd.Sum()==Runs.Sum()-Pairs.Sum() && Singles.Sum()<=SingleEnd.Sum() &&
        Rests[0].Sum()==Same+Groups[5] && Rests[1].Sum()==Groups[3] && Rests[2].Sum()==Groups[4];
    internal string Note=>Different!=0?"基准核对有差异，暂不推荐":
        !Complete?"检查未完成，保留已统计的片段":
        Same+Switch<3?"连续或交替片段较少，暂不推荐切换":
        Pick==0?"暂不建议切换，保留 A":$"可优先试用 {Ways[Pick-1].Name}，本次未切换";

    internal string Totals()=>" free="+string.Join(",",new[]{WatchFrames,BlinkFrames,PlayFrames,Interruptions,
        Different,Complete?1:0,Pick}.Concat(Runs).Concat(Pairs).Concat(Groups).Concat(Rests.SelectMany(r=>r))
        .Concat(ClassCounts).Concat(Singles).Concat(SingleEnd))+
        string.Concat(Ways.Select(w=>" "+w.Name+"="+w.Numbers()));
}
