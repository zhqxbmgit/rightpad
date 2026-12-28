using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;

namespace Rightpad.Face.ExposurePair;

internal static class Checks
{
    internal static void Require(bool condition,string why)
    {
        if(!condition) throw new InvalidDataException(why);
    }
    private static void Reject(Action bad)
    {
        try { bad(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("Expected refusal");
    }

    internal static void SceneCheck(Comparison pair,Scene scene)
    {
        var a=pair.Auto;var m=pair.Manual;
        Require(!pair.Closed && a.Profile.Auto && !m.Profile.Auto && a.Data.Mode==m.Data.Mode,"pair order");
        foreach(var result in new[]{a,m})
        {
            var q=result.Quality;
            var r=result.Data;
            Require(r.Frame.Polls==4 && r.Rate.FreshFrames==240 && r.Rate.RequestedFps==60 &&
                r.Frame.BothReported==(scene==Scene.Equal?240:0) && r.CaptureBreaks==0,"clock and metadata");
            if(scene==Scene.Lost && !result.Profile.Auto)
            {
                Require(!q.Comparable && q.Count==27 && result.Paths==default && result.Image==null,"unpublished");
                continue;
            }
            Require(q.Comparable && q.Count==117 && q.Coverage>95 && result.Image!=null,"coverage");
            var s=result.Paths;
            Require(s.Pair.Count==s.Left.Count && s.Pair.Count==s.Right.Count && s.Pair.Count==117,"common denominator");
            foreach(var path in new[]{(s.Left.Band,s.Right.Band,s.Pair.Band),(s.Left.C,s.Right.C,s.Pair.C)})
                Summary.Counts(path.Item1.Count,path.Item2.Count,path.Item3.Count,q.Count);
        }
        var line=Summary.Encode(pair);
        Require(line.Contains("ms=na iso=na paired=0")==(scene!=Scene.Equal) && !line.Contains("System.") &&
            line.Contains("eyes=insufficient")==(scene==Scene.Lost) && line.Length<1100,"summary fields");
        if(scene==Scene.Lift)
        {
            Require(a.Quality.Left!.Value.Light.Median<m.Quality.Left!.Value.Light.Median &&
                a.Quality.Right==m.Quality.Right && a.Image!.Right.SequenceEqual(m.Image!.Right) &&
                !a.Image.Left.SequenceEqual(m.Image.Left) && a.Paths.Left.Band.Count==0 &&
                a.Paths.Right.Band.Count==117 && a.Paths.Pair.Band.Count==0,"left loss");
        }
        if(scene==Scene.Dim)
            Require(a.Quality.Right!.Value.Light.Median>m.Quality.Right!.Value.Light.Median &&
                a.Quality.Left==m.Quality.Left && m.Paths.Right.Band.Count==0 &&
                m.Paths.Left.Band.Count==117,"right loss");
        if(scene==Scene.Glare)
            Require(m.Quality.Right!.Value.White>a.Quality.Right!.Value.White,"highlight");
        if(scene==Scene.Equal)
            Require(a.Quality==m.Quality && a.Paths==m.Paths && a.Data.Frame.Iso.Median!=m.Data.Frame.Iso.Median,
                "equal optical inputs");
    }

    private static void Recovery()
    {
        var baseline=VirtualDevice.Example;
        foreach(bool auto in new[]{true,false})
        {
            var d=new VirtualDevice{Current=baseline with {Auto=auto,Face=false,EvThirds=2,Iso=1250,ShutterTicks=100000}};
            var before=d.Current;
            var g=new Protection(d);
            Require(g.Begin(false)==before && d.Writes==0,"first unchanged");
            Reject(()=>g.Begin(false));
            Require(g.Begin(true).Auto!=auto,"switch");
            Reject(()=>g.Begin(true));
            d.IgnoreWrites=1;
            Require(g.Restore() && g.Restore() && d.Writes==3 && d.Current==before,"retry and verify");
            Reject(()=>g.Begin(true));
        }
        foreach(var d in new[]{ new VirtualDevice{Readable=false},new VirtualDevice{CanRestore=false},
            new VirtualDevice{Identity=2},new VirtualDevice{Current=baseline with {ManualIsoFixed=false}},
            new VirtualDevice{Current=baseline with {ShutterTicks=166668}} })
        {
            Reject(()=>new Protection(d));Require(d.Writes==0,"preflight");
        }
        var device=new VirtualDevice{CorruptNext=true};
        var guard=new Protection(device);
        guard.Begin(false);Reject(()=>guard.Begin(true));
        Require(guard.Restore() && device.Current==baseline,"side effect");
        device=new();guard=new(device);guard.Begin(false);guard.Begin(true);
        device.Identity=2;
        Require(!guard.Restore() && guard.Pending && device.Writes==1,"no wrong target");
        device.Identity=1;
        Require(guard.Restore() && device.Current==baseline,"exact reconnect");
        var manual=baseline with {Auto=false};
        var c=Simulated.Control(manual);
        manual.Verify(c);baseline.Verify(Simulated.Control(baseline) with {IsoAuto=false});
        foreach(var bad in new[]{default(ControlExposure),c with {RawAuto=true},c with {Auto=true},
            c with {IsoAuto=true},c with {Iso=null},c with {ExposureMs=null},c with {Iso=1600},c with {ExposureMs=double.NaN}})
            Reject(()=>manual.Verify(bad));
        Console.WriteLine("PASS snapshot, both starting modes, switch, conflict, retry, identity, restoration");
    }

    private static void FailurePaths()
    {
        var raw=new byte[3840*2160*4];
        var mode=Simulated.Uhd;
        var original=VirtualDevice.Example;
        var c=Simulated.Control(original);
        Reject(()=>new Interval(mode with {Numerator=50},original,0,()=>0));
        using var rational=new Interval(mode with {Numerator=60000,Denominator=1001},original,0,()=>0);
        using var missing=new Interval(mode,original,0,()=>0);
        Reject(()=>missing.End(5000000,5001000,true));
        using var cross=new Interval(mode,original,0,()=>0);
        Reject(()=>cross.Poll(new(60,1999999,2000001,c)));
        using var reversed=new Interval(mode,original,0,()=>0);
        reversed.Poll(new(60,0,1500,c));
        Reject(()=>reversed.Feed(new(60,1,1000),new(mode,10,default),raw,null));
        using var changed=new Interval(mode,original,0,()=>0);
        Reject(()=>changed.Feed(new(60,1,10),new(mode with {Subtype="MJPG"},4,default),raw,null));
        using var gap=new Interval(mode,original,0,()=>0);
        Reject(()=>gap.Feed(new(60,1,250001),new(mode,10,default),raw,null));
        var key=new FrameKey(60,1,0);
        Require(Detail.Extract(raw,new(key,10,new(3800,45,120),new(40,45,120),1,0))==null,"edge bounds");
        foreach(int kind in new[]{0,1,2,3})
        {
            var device=new VirtualDevice();
            var g=new Protection(device);
            using var cancel=new CancellationTokenSource();
            var held=new List<Result>();
            Result Stage(Settings p)
            {
                if(!p.Auto && kind==0) throw new InvalidDataException("simulated source failure");
                var value=Simulated.Measure(raw,Scene.Equal,p,g,cancel.Token,
                    !p.Auto && kind==1?mode with {Subtype="MJPG"}:mode);
                held.Add(value);
                if(!p.Auto && kind==2) device.IgnoreWrites=3;
                if(!p.Auto && kind==3) cancel.Cancel();
                return value;
            }
            try
            {
                using var unexpected=Comparison.Run(g,Stage,cancel.Token);
                throw new Exception("Partial result published");
            }
            catch(OperationCanceledException) when(kind==3) {}
            catch(InvalidDataException) when(kind!=3) {}
            Require(held.Count==(kind==0?1:2) && held.All(v=>v.Image!.Left.All(b=>b==0) &&
                v.Image.Right.All(b=>b==0)) && g.Pending==(kind==2),"failure disposal");
            Require(g.Restore() && device.Current==original,"guard remains armed");
        }
        Array.Clear(raw);
        Console.WriteLine("PASS UHD60 timing, poll boundaries, changed route, failure, cancellation, blocked release, erased crops");
    }

    private static void Consent()
    {
        Reject(()=>Summary.Counts(25,23,20,26));
        Reject(()=>Summary.Counts(2,23,3,26));
        for(int i=0;i<8;i++)
        {
            using var pair=Simulated.Run(Scene.Lift,false);
            Require(!pair.AutoFirst,"reverse order");
            string expected=Summary.Encode(pair);
            using var handoff=new Handoff(pair,20);
            if(i!=0) handoff.Click(i==1?300020:25,i!=2);
            if(i==3) handoff.Click(26,true);
            string[] lines=i switch { 4=>[expected,expected],5=>[expected+"\nextra"],_=>[expected] };
            var result=handoff.Take(i!=6,lines);
            Require(result==(i==7?expected:null) && handoff.Take(true,expected)==null,"consent gate");
        }
        Console.WriteLine("PASS single local delivery, no consent, timeout, focus, duplicate, malformed, failed exit, impossible counts");
    }

    internal static void Run()
    {
        Recovery();FailurePaths();Consent();
    }
}
