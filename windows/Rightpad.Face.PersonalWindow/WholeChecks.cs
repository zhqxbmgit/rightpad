using System.IO;
using System.Security.Cryptography;
using Rightpad.Face.Natural;
using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.PersonalWindow;

internal static class WholeChecks
{
    private static void Need(bool condition,string message)
    {
        if(!condition) throw new InvalidDataException("P3p "+message);
    }
    private static void Reject(Action operation,string name)
    {
        try { operation(); }
        catch(Exception ex) when(ex is InvalidDataException or IOException or CryptographicException) { return; }
        throw new InvalidOperationException("Accepted "+name);
    }

    private static void RejectMutation(Action operation)
    {
        try { operation(); }
        catch(InvalidOperationException) { return; }
        throw new InvalidOperationException("Mutation allowed in inspection mode");
    }

    private static PersonalTrial Trial(bool adaptive,bool confirmed)
    {
        Side[] order=[Side.Right,Side.None,Side.Left,Side.Right,Side.None,Side.Left];
        List<long> edges=[0,T(7000),T(14000)];
        List<Display> cues=[];
        for(int j=0;j<6;j++)
        {
            long delay=adaptive?(j==4?5120:3300+200*j):3300;
            cues.Add(new(edges[^1]+T(delay),order[j]));
            edges.Add(edges[^1]+T(adaptive?(j==4?6320:delay+3200):6000));
        }
        List<TrialFrame> frames=[];
        for(int ms=10;T(ms)<edges[^1];ms+=20)
        {
            long t=T(ms);
            int slot=edges.FindLastIndex(x=>x<=t);
            long start=slot<2?PersonalTrial.PromptAt(slot):cues[slot-2].Shown;
            double d=Ms(t-start);
            bool twin=slot is 2 or 3;
            double x=d is >=350 and <610 || twin && d is >=950 and <1190?1:0;
            bool left=slot is 4 or 7;
            double l=left?x:.45*x,r=left?.45*x:x;
            // Slot 3 is a deliberately indistinguishable natural counterexample.
            EyeData Eye(double a)=>Fixtures.Eye(12+60*a,21-9*a,7*a);
            Supplement Extra(double a)=>new(10+20*a,120,6-9*a,10-6*a,10-8*a);
            var a=Eye(l);
            if(slot==5 && d is >390 and <530) a=a with {BandPct=null,Regions=null};
            var frame=new Sample(frames.Count+1,t,t+T(4),t+T(8),a,Eye(r));
            frames.Add(new(frame,Extra(l),Extra(r),adaptive && slot==7 && d==350?BreakReason.NoFace:BreakReason.None));
        }
        return PersonalTrial.Seal(true,frames.ToArray(),
            new(confirmed?Review.Followed:Review.Uncertain,edges[^1],cues.ToArray()),
            adaptive?64:0,adaptive?edges.ToArray():null);
    }

    internal static void Run(string home,PersonalReviewKind kind)
    {
        var first=Trial(false,false);
        var fixedRun=Trial(false,true);
        var adaptive=Trial(true,true);
        PersonalTrial[] trials=[first,fixedRun,adaptive];
        var p=WholeStudy.Population.Collect(trials);
        Need(p.Active.Length==7 && p.Quiet.Length==11 && p.Skipped==1 && p.Damaged==1 &&
            p.Unconfirmed==4 && p.Active.All(x=>x.Session!=0),"population");
        Need(p.Quiet.Count(s=>s.Data.Slot<2)==6 && p.Active.All(s=>s.Ready),"opening and scheduled controls");
        Need(p.Active.Any(s=>s.Session==2 && s.Start!=PersonalTrial.PromptAt(s.Data.Slot)) &&
            p.Active.All(s=>s.End-s.Start==T(s.Session==2?3200:2700)),"dynamic and fixed boundaries");
        var r=p.Active.First(x=>x.Group==Side.Right);
        var same=p.Quiet.Single(b=>b.Session==r.Session && b.Data.Slot==3);
        var w=r.Read(T(2500));
        Need(w.Value(Measure.Longest,1)==240 && w.Together==T(460) &&
            WindowMeasure.Starts(r.Data,r.Start).Count()==2,"two contractions remain separate");
        Need(w.Covered(Measure.Joint)==T(2480) && w.Value(Measure.Joint,1)>w.Value(Measure.Joint,0) &&
            w.Value(Measure.Lead,1)>0 && w.Value(Measure.Closing,1)>0 && w.Value(Measure.OpeningMotion,1)>0 &&
            w.Value(Measure.ThreeGaps,1)>w.Value(Measure.ThreeGaps,0),"duration, companion and motion");
        var neutral=same.Read(T(2500));
        foreach(var m in Enum.GetValues<Measure>())
            Need(neutral.Value(m,1)==w.Value(m,1),"no label leakage "+m);
        var missing=p.Active.First(b=>b.Data.Slot==5).Read(T(800));
        Need(missing.Covered(Measure.Joint)<T(680) && missing.Value(Measure.Longest,1)<100 &&
            missing.Covered(Measure.Center)<missing.Covered(Measure.GapB),"no interpolation across masks");
        var prefix=r.Read(T(800));
        var tail=fixedRun with {Frames=fixedRun.Frames.Select(f=>
            f.Frame.Received<r.Start+T(800)?f:f with {Frame=f.Frame with {Right=Fixtures.Eye(),Left=Fixtures.Eye()}}).ToArray()};
        var frozen=new WindowMeasure(CurveRun.Read(tail).Blocks[2],r.Start,r.Start+T(800));
        foreach(var m in Enum.GetValues<Measure>())
            Need(prefix.Value(m,1)==frozen.Value(m,1),"future leakage "+m);
        var late=r.Read(T(358));
        Need(late.Value(Measure.Joint,1)==0 && r.Read(T(359)).Value(Measure.Joint,1)>0,"delivery boundary");
        var follow=fixedRun with {Frames=fixedRun.Frames.Select(f=>
            Ms(f.Frame.At-r.Start) is >=350 and <430 or >=550 and <610?
            f with {Frame=f.Frame with {Left=Fixtures.Eye()}}:f).ToArray()};
        var lag=new WindowMeasure(CurveRun.Read(follow).Blocks[2],r.Start,r.Start+T(800));
        Need(lag.Value(Measure.BeforeBoth,1)>0 && lag.Value(Measure.AfterBoth,1)>0 &&
            lag.Value(Measure.BeforeBoth,0)==0 && lag.Value(Measure.AfterBoth,0)==0,"follow and release");
        var mirror=fixedRun with {Frames=fixedRun.Frames.Select(f=>f with {Frame=f.Frame with
            {Left=f.Frame.Right,Right=f.Frame.Left},Left=f.Right,Right=f.Left}).ToArray()};
        var reversed=new WindowMeasure(CurveRun.Read(mirror).Blocks[2],r.Start,r.Start+T(2500));
        foreach(var m in Enum.GetValues<Measure>()) Need(w.Value(m,1)==reversed.Value(m,0),"mirror "+m);
        // Split a plateau interval in two. Extra results must not give it extra weight.
        var dense=fixedRun.Frames.ToList();
        int pos=dense.FindIndex(f=>f.Frame.At==r.Start+T(410));
        var item=dense[pos];
        dense.Insert(pos+1,item with {Frame=item.Frame with {At=item.Frame.At+T(10),Measured=item.Frame.Measured+T(10),
            Received=item.Frame.Received+T(10)}});
        var varied=fixedRun with {Frames=dense.Select((f,i)=>f with {Frame=f.Frame with {Seq=i+1}}).ToArray()};
        var split=new WindowMeasure(CurveRun.Read(varied).Blocks[2],r.Start,r.Start+T(2500));
        Need(Math.Abs(w.Value(Measure.Joint,1)-split.Value(Measure.Joint,1))<1e-9 &&
            w.Value(Measure.Above,1)==split.Value(Measure.Above,1),"time weighting");
        Console.WriteLine("PASS windows delivery, prefix, clock density, masks, twin, symmetry, all channels");
        Reject(()=>WholeStudy.Describe([first,fixedRun,fixedRun]),"wrong version order");
        Reject(()=>WholeStudy.Describe([first,adaptive]),"wrong count");
        Reject(()=>(adaptive with {Bounds=[..adaptive.Bounds![..8],T(50000)]}).Analyze(),"changed bounds");
        var result=WholeStudy.Describe(trials);
        Need(result.Any(s=>s.StartsWith("cue2500 Right n=4 Joint=4/4,+,0/4,0/4,0/4,")) &&
            result.Any(s=>s.StartsWith("rise180 ")) && result.Any(s=>s.StartsWith("full ")),
            "natural tie cannot win even across sessions");
        Console.WriteLine("PASS pooled mixed v2 v2 v3, skipped vs damaged, unknown, same and other controls, strict ties");
        Protected(home,trials,result,PersonalReviewKind.Whole);
        Console.WriteLine("PASS P3p constructed only");
        if(kind==PersonalReviewKind.Whole) return;
        LocalShapeChecks.Run();
        TemporalChecks.Run();
        CandidateChecks.Run(trials);
        Protected(home,trials,CandidateReview.Describe(trials),PersonalReviewKind.Candidates);
        Console.WriteLine("PASS P3q protected aggregate comparison");
        Console.WriteLine("PASS P3q constructed only");
        if(kind==PersonalReviewKind.Candidates) return;
        if(kind!=PersonalReviewKind.Sides) throw new InvalidDataException("Unknown comparison");
        SideChecks.Run(trials);
        Protected(home,trials,SideReview.Describe(trials),PersonalReviewKind.Sides);
        Console.WriteLine("PASS P3r protected aggregate comparison");
        Console.WriteLine("PASS P3r constructed only");
    }

    private static void Protected(string home,PersonalTrial[] trials,string[] expected,PersonalReviewKind kind)
    {
        var clock=DateTime.UtcNow;
        var directory=Path.Combine(home,"Rightpad.Face.Personal","SampleFixture-v1");
        List<ObservationPeriod> periods=[];
        List<string> paths=[];
        using(var store=EyeVault.Isolated(home,()=>clock))
        {
            foreach(var trial in trials)
            {
                clock=DateTime.UtcNow;
                var id=store.Save(trial);
                string path=Path.Combine(directory,id.ToString("N")+".rpe");
                paths.Add(path);
                periods.Add(new(clock.AddMilliseconds(-10),DateTime.UtcNow.AddMilliseconds(10)));
                Thread.Sleep(60);
            }
        }
        clock=DateTime.UtcNow;
        var bounds=periods.ToArray();
        string[] Read()=>EyeVault.CompareFixtures(home,bounds,()=>clock,kind);
        byte[] original=File.ReadAllBytes(paths[0]);
        var sidecar=Path.ChangeExtension(paths[0],".tmp");
        File.WriteAllBytes(sidecar,[1]);
        var outside=Path.Combine(directory,Guid.NewGuid().ToString("N")+".rpe");
        File.WriteAllBytes(outside,[2]);
        Need(expected.SequenceEqual(Read()) && File.Exists(outside) && File.Exists(sidecar) &&
            File.ReadAllBytes(paths[0]).SequenceEqual(original) && !File.Exists(Path.Combine(directory,"session.lock")),
            "round trip and no sweep");
        Reject(()=>EyeVault.CompareFixtures(home,[bounds[0],bounds[0],bounds[2]],()=>clock,kind),"overlap");
        Reject(()=>EyeVault.CompareFixtures(home,[bounds[0] with {Begin=clock.AddHours(-1)},bounds[1],bounds[2]],()=>clock,kind),
            "wide interval");
        var t=clock;
        clock=periods[0].Begin.AddDays(7);
        Reject(()=>Read(),"expired");
        clock=t;
        using(var busy=File.OpenRead(paths[2])) Reject(()=>Read(),"file already in use");
        using(var store=EyeVault.Isolated(home,()=>clock,true))
        {
            Reject(()=>Read(),"active management lock");
            RejectMutation(()=>store.Save(trials[0]));
            RejectMutation(()=>store.Delete(Guid.Empty));
            RejectMutation(()=>store.Sweep());
        }
        File.SetCreationTimeUtc(outside,File.GetCreationTimeUtc(paths[0]));
        Reject(()=>Read(),"duplicate");
        File.Delete(outside);
        var stamp=File.GetLastWriteTimeUtc(paths[0]);
        void Replace(byte[] bytes)
        {
            File.WriteAllBytes(paths[0],bytes);
            File.SetLastWriteTimeUtc(paths[0],stamp);
        }
        var edited=original.ToArray();
        edited[^1]^=1;
        Replace(edited);
        Reject(()=>Read(),"tampered");
        var env=Samples.Decode<TrialEnvelope>(ProtectedData.Unprotect(original,null,DataProtectionScope.CurrentUser));
        foreach(var bad in new[]{env.Header with {Source="unknown"},env.Header with {Frequency=1},
            env.Header with {Units="pixels"},env.Header with {Created=t,Expires=t.AddDays(7)}})
        {
            Replace(ProtectedData.Protect(Samples.Encode(env with {Header=bad}),null,DataProtectionScope.CurrentUser));
            Reject(()=>Read(),"header");
        }
        Replace(original);
        Need(expected.SequenceEqual(Read()),"restored fixture");
        File.Delete(paths[1]);
        Reject(()=>Read(),"deleted or missing");
        foreach(var path in paths.Where(File.Exists)) File.Delete(path);
        File.Delete(sidecar);
        Console.WriteLine("PASS protected periods, exclusive read, DPAPI, units, source, expiry, missing, tamper, no changes");
    }
}
