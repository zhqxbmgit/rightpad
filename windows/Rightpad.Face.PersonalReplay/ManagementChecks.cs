using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal static partial class ManagementChecks
{
    private static void Need(bool ok,string reason)
    {
        if (!ok) throw new InvalidDataException("P3a assertion: "+reason);
    }
    private static void Reject<T>(Action run,string reason) where T:Exception
    {
        try { run(); }
        catch(T) { return; }
        throw new InvalidDataException("Accepted "+reason);
    }

    private static readonly Display[] Schedule=[
        new(T(20070),Side.Right),new(T(25030),Side.None),new(T(30050),Side.Left),
        new(T(35010),Side.Right),new(T(40090),Side.Left),new(T(45010),Side.None)
    ];
    private static readonly Notes Confirmed=new(Review.Followed,T(50000),Schedule);
    private static readonly View Camera=ReferenceFixtures.Pose();
    private static readonly EyeData Rest=Fixtures.Eye(12),Deep=Fixtures.Eye(70,11,7),Follow=Fixtures.Eye(38,17,2);
    private static Observation Frame(int index,long ms,EyeData? left=null,EyeData? right=null) =>
        new(new(index+1,T(ms),T(ms+6),T(ms+8),left??Rest,right??Rest),Camera);

    // Schedule and stream are generated independently, including changes not
    // reported by any detector. 50 seconds at 20 ms with non-nominal displays.
    private static Observation[] Make() => Enumerable.Range(0,2500).Select(ExampleFrame).ToArray();
    internal static Observation ExampleFrame(int i)
    {
        long ms=i*20+10;
        return ms switch
        {
            >=7000 and <7140 or >=16500 and <16640 or >=26000 and <26140 => Frame(i,ms,Deep,Deep),
            >=20470 and <20630 or >=35410 and <35570 => Frame(i,ms,Follow,Deep),
            >=30650 and <30810 => Frame(i,ms,Deep,Follow),
            // One short left change. No classifier win is required to keep it.
            40510 => Frame(i,ms,Fixtures.Eye(36,16),Rest),
            _ => Frame(i,ms)
        };
    }

    private static ManagedObservation Start(FakeFeed feed,SampleChoice choice=SampleChoice.Comparison)
    {
        var run=new ManagedObservation(feed,choice);
        Need(feed.Closed && run.Phase==SessionPhase.Waiting,"no implicit start");
        run.Preview();
        Need(!feed.Closed && run.Receive(Frame(0,10,Deep,Deep))==null && run.Count==0,"preview excluded");
        run.ConfirmView();
        return run;
    }
    private static ManagedObservation Play(Observation[] input,FakeFeed feed,SampleChoice choice=SampleChoice.Comparison,
        Display[]? schedule=null,List<Outputs>? result=null)
    {
        var run=Start(feed,choice);
        var prompts=schedule??Schedule;
        int k=0;
        foreach(var o in input)
        {
            while(k<prompts.Length && prompts[k].Shown<=o.Frame.Received)
            {
                var cue=prompts[k++];
                run.Displayed(cue.Shown,cue.Task);
            }
            var output=run.Receive(o);
            Need(output.HasValue,"single fanout per frame");
            result?.Add(output!.Value);
        }
        run.Complete(Confirmed.End);
        return run;
    }

    private static void Lifecycle(Observation[] input,ConstructedStore store)
    {
        void NoSave(ManagedObservation run)
        {
            Reject<InvalidOperationException>(()=>run.Keep(store),"unauthorised keep");
            Need(run.Count==0 && !run.CanKeep && store.Empty,"discard must leave nothing");
        }
        var waiting=new FakeFeed();
        using(var run=new ManagedObservation(waiting,SampleChoice.Once))
        {
            run.Cancel(ExitCause.Cancel);
            NoSave(run);
            Need(waiting.Closed && waiting.Releases==0,"cancel before start");
        }
        var preview=new FakeFeed();
        using(var run=new ManagedObservation(preview,SampleChoice.Comparison))
        {
            run.Preview();
            run.Cancel(ExitCause.Focus);
            Need(preview.Closed,"preview cleanup");
            NoSave(run);
        }
        foreach(var why in Enum.GetValues<ExitCause>())
        {
            var feed=new FakeFeed();
            using var run=Start(feed);
            foreach(var o in input.Take(41)) run.Receive(o);
            if (why==ExitCause.Lost)
                run.Receive(input[41] with { Scene=Camera with { Track=2 } });
            else run.Cancel(why);
            run.Cancel(ExitCause.Cancel);
            Need(run.Aborted==why && feed.Closed && feed.Releases==1 &&
                run.Receive(input[42])==null,"stop, duplicate and late "+why);
            Reject<InvalidOperationException>(()=>run.Preview(),"reopen");
            NoSave(run);
        }
        foreach(string failure in new[]{"order","limit","time","truncated","schedule","invalid"})
        {
            var feed=new FakeFeed();
            using var run=Start(feed);
            run.Receive(input[0]);
            Reject<InvalidDataException>(()=>{
                switch(failure)
                {
                    case "order": run.Receive(input[0]);break;
                    case "limit": for(int i=1;i<=4096;i++) run.Receive(Frame(i,10+i*10));break;
                    case "time": run.Receive(Frame(1,55000));break;
                    case "truncated": run.Complete(T(50000));break;
                    case "schedule": run.Displayed(T(150),Side.Left);break;
                    case "invalid": run.Receive(Frame(1,30,Fixtures.Eye(101)));break;
                }
            },failure);
            Need(feed.Closed && run.Phase==SessionPhase.Failed,"stop on "+failure);
            NoSave(run);
        }
        foreach(bool source in new[]{false,true})
        {
            var feed=new FakeFeed{ FailSourceOnce=source, FailWorkerOnce=!source };
            using var run=Play(input,feed);
            Need(feed.Closed && feed.Releases==2 && run.Phase==SessionPhase.Failed,"release failure");
            NoSave(run);
        }
        foreach(bool late in new[]{false,true})
        {
            var feed=new FakeFeed();
            using var run=Start(feed);
            foreach(var o in input.TakeWhile(o=>o.Frame.Received<Schedule[0].Shown))
                run.Receive(!late || o.Frame.At>T(19800) ?
                    o with { Frame=o.Frame with { Right=Fixtures.Eye(null) } } : o);
            run.Displayed(Schedule[0].Shown,Side.Right);
            Need(feed.Closed && run.Aborted==ExitCause.NoSignal,"failed or stale control");
            NoSave(run);
        }
        using(var run=Play(input,new(),SampleChoice.Once))
        {
            Need(run.Confirm(Review.Followed).Length==8,"memory-only summary");
            NoSave(run);
        }
        foreach(bool reviewed in new[]{false,true})
        {
            var feed=new FakeFeed();
            using var run=Play(input,feed);
            Need(feed.Closed && run.Phase==SessionPhase.Review && !run.CanKeep,"release before review");
            Need(run.Receive(input[^1])==null && run.Count==input.Length,"ignore late arrival after release");
            Reject<InvalidOperationException>(()=>store.Commit(run),"direct unconfirmed write");
            Reject<InvalidOperationException>(()=>run.Keep(store),"save before review");
            if (reviewed) run.Confirm(Review.Uncertain);
            Need(store.Empty,"review does not save");
            run.Cancel(ExitCause.Cancel);
            NoSave(run);
        }
        Console.WriteLine("PASS lifecycle preview, memory only, cancel, focus, loss, timeout, failure, limits, missing or stale control, delayed frames, release faults");
    }

    private static void Labels(Observation[] input,ConstructedStore store)
    {
        List<Outputs> direct=[],permuted=[];
        using var normal=Play(input,new(),result:direct);
        var pairs=normal.Confirm(Review.Followed);
        Need(pairs.Length==8 && pairs.Count(p=>p.State==PairState.Candidate)==4 &&
            pairs.Count(p=>p.State==PairState.Uncommanded)==4 &&
            pairs[1].Changes==1 && pairs[1].ConfirmedSide==null,"honest no-command segments");
        Need(pairs[2].UniqueOnset==T(20470) && pairs[2].Start==T(20070),"actual shown time");
        Need(direct.Where(t=>t.Original.At>=T(40090) && t.Original.At<T(45010))
            .All(t=>Enumerable.Range(0,3).All(m=>t.Original.Row(m).Report==Side.None)) &&
            pairs[6].ConfirmedSide==Side.Left,"retain unreported change");
        var shuffled=Schedule.Select(d=>d with {Task=d.Task switch {
            Side.Left=>Side.Right,Side.Right=>Side.Left,_=>Side.None }}).ToArray();
        using var other=Play(input,new(),schedule:shuffled,result:permuted);
        var changed=other.Confirm(Review.Followed);
        Need(changed[2].ConfirmedSide!=pairs[2].ConfirmedSide && direct.SequenceEqual(permuted),
            "display directions leaked");
        using var maybe=Play(input,new());
        var unsure=maybe.Confirm(Review.Uncertain);
        Need(unsure.Count(p=>p.State==PairState.Unconfirmed)==4 && unsure.All(p=>p.ConfirmedSide==null) &&
            store.Empty,"whole active set withheld");
        var spans=Pairing.Scan(input);
        long shown=Schedule[0].Shown;
        foreach(long delta in new[]{T(200)-1,T(200),T(200)+1,T(2000)-1,T(2000),T(2000)+1})
        {
            var trial=Pairing.Match([new(shown+delta,shown+delta+T(160),false)],Confirmed)[2];
            Need(trial.State==(delta>=T(200)&&delta<=T(2000)?PairState.Candidate:PairState.Outside),"reaction ticks");
        }
        var second=input.Select(o=>o.Frame.At>=T(21170) && o.Frame.At<T(21310) ?
            o with {Frame=o.Frame with {Left=Deep,Right=Deep}}:o).ToArray();
        var two=Pairing.Match(Pairing.Scan(second),Confirmed)[2];
        Need(two.State==PairState.Multiple && two.Changes==2 && two.ConfirmedSide==null,"ambiguous starts");
        var interrupted=input.Select(o=>o.Frame.At==T(20510) ?
            o with {Frame=o.Frame with {Right=Fixtures.Eye(null)}}:o).ToArray();
        Need(Pairing.Match(Pairing.Scan(interrupted),Confirmed)[2].State==PairState.Interrupted,"missing within event");
        var crossing=Pairing.Match([new(shown-T(20),shown+T(100),false)],Confirmed);
        Need(crossing[1].State==PairState.Crossing && crossing[2].State==PairState.Crossing &&
            crossing[4].State==PairState.Missing,"crossing, no invented event");
        Need(Pairing.Match(spans,Confirmed).SequenceEqual(pairs),"reconstruct");
        Console.WriteLine("PASS pairing 2500 frames, eight windows, shuffled directions, missing, ambiguous, cross-boundary, exact reaction ticks, unreported change");
    }

    internal static void Run(string dir)
    {
        var store=new ConstructedStore(dir);
        var input=Make();
        Lifecycle(input,store);
        Labels(input,store);
        Storage(input,store);
        Need(store.Empty,"leftover synthetic data");
        store.Finish();
        ReportManagement(dir);
        Console.WriteLine("PASS P3a synthetic management");
    }
}
