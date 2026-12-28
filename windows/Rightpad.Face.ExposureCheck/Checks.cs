using Rightpad.Face.ExposureStudy;
using Bag=System.Collections.Generic.IReadOnlyDictionary<System.Guid,object>;

namespace Rightpad.Face.ExposureCheck;

internal static class Checks
{
    internal static void Require(bool pass,string name)
    {
        if(!pass) throw new InvalidDataException(name);
    }
    private static void Reject(Action action)
    {
        try {action();}
        catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or EndOfStreamException) {return;}
        throw new InvalidDataException("unexpected success");
    }

    // Throw on any second lookup. Verify every attempted key after each call,
    // including calls whose exceptions the input contract translates to missing.
    private sealed class Once(Guid fault=default) : Dictionary<Guid,object>,Bag
    {
        internal readonly List<Guid> Queries=[];
        bool Bag.TryGetValue(Guid key,out object value)
        {
            Queries.Add(key);
            if(Queries.Count(k=>k==key)>1 || key==fault) throw new NotSupportedException();
            return base.TryGetValue(key,out value!);
        }
    }
    private static void Probe()
    {
        var p=new FrameProbe();
        foreach(var fault in new[]{Guid.Empty,FrameProbe.Capture,FrameProbe.Time,FrameProbe.Iso})
        {
            int reads=0;
            var inner=new Once(fault){[FrameProbe.Time]=82_500u,[FrameProbe.Iso]=950u};
            var outer=new Once(fault){[FrameProbe.Capture]=inner};
            var r=p.Read(()=>{reads++;return outer;});
            Require(reads==1 && outer.Queries.SequenceEqual([FrameProbe.Capture]),"one root access");
            if(fault==FrameProbe.Capture)
            {
                Require(inner.Queries.Count==0 && r.Capture==CaptureState.Error && r.Frame==default,"sub-map failure");
                continue;
            }
            Require(inner.Queries.SequenceEqual([FrameProbe.Time,FrameProbe.Iso]),"only required keys, once");
            Require(r.Time==(fault==FrameProbe.Time?FieldState.Error:FieldState.UInt32) &&
                r.Iso==(fault==FrameProbe.Iso?FieldState.Error:FieldState.UInt32) &&
                r.Frame.ExposureMs==(fault==FrameProbe.Time?null:8.25) &&
                r.Frame.Iso==(fault==FrameProbe.Iso?null:950u),"independent lookup");
        }
        Require(p.Read(()=>null).Capture==CaptureState.NoProperties &&
            p.Read(()=>throw new ObjectDisposedException("fake")).Capture==CaptureState.PropertiesError,"getter");
        object?[] times=[null,1u,82_500UL,0u,10_000_000UL,10_000_001u,ulong.MaxValue,82_500L,1d,"1"];
        object?[] iso=[null,1u,950u,0u,uint.MaxValue,uint.MaxValue-1,950UL,950,1f];
        foreach(var t in times)
        foreach(var i in iso)
        {
            var r=p.Read(()=>Examples.Map(t,i));
            Require(r.Frame==ExposureReader.ReadMetadata(Examples.Map(t,i)),"scalar parity");
            Require((r.Time is FieldState.UInt32 or FieldState.UInt64)==r.Frame.ExposureMs.HasValue &&
                (r.Iso==FieldState.UInt32)==r.Frame.Iso.HasValue,"type attribution");
        }
        Console.WriteLine("PASS single access, getter, sub-map and field faults, 90 scalar combinations");
    }

    private static void Modes()
    {
        Switches From(bool? basic,bool? extended,bool? iso=true)=>new Switches().Add(Examples.Setting(basic,extended,iso));
        Require(From(true,null,false).State==Mode.On && From(null,true,false).State==Mode.On &&
            From(false,null).State==Mode.Off && From(null,false).State==Mode.Off &&
            From(null,null).State==Mode.Unknown && From(null,null,false).State==Mode.Unknown &&
            From(false,true).State==Mode.Conflict && (From(true,null)+From(null,false)).State==Mode.Conflict &&
            (From(true,true)+From(false,false)).State==Mode.Changed &&
            (From(true,true)+From(false,false)+From(false,true)).State==Mode.Conflict &&
            (From(true,null)+From(null,null)).Known==1 && default(Switches).State==Mode.Unknown,"switch evidence");
        Console.WriteLine("PASS basic and extended flags, independent ISO, sparse, missing, change and conflict");
    }

    internal static void ExamplesCheck(Report[] reports)
    {
        Mode[] expected=[Mode.On,Mode.Off,Mode.On,Mode.On,Mode.Conflict,Mode.Changed,Mode.Unknown,Mode.On];
        foreach(var test in Enum.GetValues<Example>())
        {
            var report=reports[(int)test];
            Require(report.Observed.State==expected[(int)test] && report.Observed.Polls==15,"mode "+test);
            for(int j=0;j<3;j++)
            {
                var s=report.Parts[j];
                int n=new[]{60,240,660}[j];
                var want=test switch
                {
                    Example.AutoEmpty or Example.Rejections=>default,
                    Example.Late when j<2=>default,
                    Example.Split=>new Totals(n/2,n/2,0),
                    _=>new Totals(n,n,n)
                };
                Require(s.Fresh==n && s.Valid==want && s.Before==want && s.Controls.Polls==n/60,"period "+test);
                if(test==Example.Rejections)
                    Require(s.Root[CaptureState.NoProperties]==n/6 && s.Root[CaptureState.PropertiesError]==n/6 &&
                        s.Root[CaptureState.WrongType]==n/6 && s.Root[CaptureState.Missing]==n/6 &&
                        s.Time[FieldState.WrongType]==n/6 && s.Iso[FieldState.Invalid]==n/6,"rejection counts");
            }
        }
        Console.WriteLine("PASS 8 examples x 960 frames, 24 periods, raw and filtered counts");
    }

    private static void Boundaries()
    {
        var path=Examples.Path with {Source=Examples.Path.Source with {Numerator=60000,Denominator=1001}};
        using var run=new ExposureRun(path,0);
        long[] edges=[999_999,1_000_000,4_999_999,5_000_000,15_999_999];
        long[] points=Enumerable.Range(0,160).Select(n=>n*100_000L).Union(edges).Order().ToArray();
        long sequence=0,previous=0;
        foreach(long at in points)
        {
            long? stamp=at switch {1_000_000=>previous,5_000_000=>null,_=>at};
            if(stamp.HasValue) previous=stamp.Value;
            PollResult? poll=at switch
            {
                0=>new(60,0,10,Examples.Setting(true,true)),
                4_999_999=>new(60,at,at+1,Examples.Setting(false,false)),
                15_999_999=>new(60,at,at+1,Examples.Setting(true,true)),
                _=>null
            };
            run.Frame(path,new(60,++sequence,at),stamp,()=>edges.Contains(at)?Examples.Full:Examples.Empty,poll);
        }
        var data=run.Complete(16_000_000,16_010_000,true);
        Require(data.Warm.Valid.Paired==1 && data.Early.Before.Paired==2 && data.Early.Valid.Paired==1 &&
            data.Late.Before.Paired==2 && data.Late.Valid.Paired==1 && data.Early.Repeated==1 &&
            data.Late.Unstamped==1 && data.Warm.Controls.State==Mode.On && data.Observed.State==Mode.Unknown &&
            data.Early.Crossing==1 && data.Late.Crossing==1,"warm-up and split boundaries");
        Reject(()=>run.Complete(16_000_000,16_010_000,true));
        Console.WriteLine("PASS fractional 60, exact boundaries, missing and duplicate source clocks, straddled polls");
    }

    private static void Guard()
    {
        var path=Examples.Path;
        var key=new FrameKey(60,1,0);
        void Feed(ExposureRun run,FrameKey k,long stamp=1,PollResult? poll=null)=>run.Frame(path,k,stamp,()=>Examples.Full,poll);
        Reject(()=>new ExposureRun(path with {Delivered="NV12"},0));
        Reject(()=>new ExposureRun(path with {Source=path.Source with {Numerator=30}},0));
        foreach(int id in Enumerable.Range(0,8))
        {
            using var bad=new ExposureRun(path,0);
            Feed(bad,key,1,new(60,0,1,Examples.Setting(true,true)));
            var next=key with {Number=2,ArrivalUs=17_000};
            Reject(()=>
            {
                switch(id)
                {
                    case 0:Feed(bad,next with {ArrivalUs=16_000_000});break;
                    case 1:Feed(bad,next with {Stage=50});break;
                    case 2:Feed(bad,next with {Number=3});break;
                    case 3:Feed(bad,next,0);break;
                    case 4:Feed(bad,next,2,new(60,17_100,17_200,Examples.Setting(true,true)));break;
                    case 5:bad.Frame(path with {Kind=StreamKind.VideoPreview},next,2,()=>Examples.Full);break;
                    case 6:Feed(bad,next with {ArrivalUs=260_000});break;
                    case 7:Feed(bad,next with {ArrivalUs=0});break;
                }
            });
            Reject(()=>Feed(bad,next));
        }
        byte[]? wire=null;
        using(var altered=new ExposureRun(path,0,(k,f)=>wire=Readings.Pack(k,f with {Metadata=default})))
        {
            Reject(()=>Feed(altered,key));
            Require(wire!=null && wire.All(b=>b==0),"changed packet cleared");
        }
        foreach(int id in Enumerable.Range(0,5))
        {
            using var run=new ExposureRun(path,0);
            for(int n=0;n<80;n++) Feed(run,new(60,n+1,200_000L*n),n);
            if(id==0) run.Dispose();
            Reject(()=>run.Complete(id switch {1=>15_999_999,2=>16_500_000,_=>16_000_000},
                id==3?15_999_999:17_000_000,id!=4));
            Reject(()=>run.Complete(16_000_000,16_010_000,true));
        }
        Console.WriteLine("PASS format, ticket, time, altered payload, cancellation, release and no second result");
    }

    internal static void Run()
    {
        Probe();Modes();Boundaries();Guard();
    }
}
