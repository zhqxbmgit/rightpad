using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Study=Rightpad.Face.JointStudy.JointStudy;

namespace Rightpad.Face.ExposurePair;

internal sealed class Comparison : IDisposable
{
    internal Result Auto {get;}
    internal Result Manual {get;}
    internal bool AutoFirst {get;}
    internal bool Suitable=>Auto.Quality.Comparable && Manual.Quality.Comparable;
    internal bool Closed {get;private set;}

    private Comparison(Result first,Result second)
    {
        AutoFirst=first.Profile.Auto;
        (Auto,Manual)=AutoFirst?(first,second):(second,first);
        if(Auto.Data.Mode!=Manual.Data.Mode || !Auto.Profile.Auto || Manual.Profile.Auto ||
            Auto.Profile!=(Manual.Profile with {Auto=true}))
            throw new InvalidDataException("Mismatched pair");
    }

    internal static Comparison Run(Protection guard,Func<Settings,Result> measure,CancellationToken stop)
    {
        Result? a=null,b=null;
        try
        {
            try
            {
                stop.ThrowIfCancellationRequested();
                var first=guard.Begin(false);
                a=measure(first);
                guard.Check();
                if(a.Profile!=first) throw new InvalidDataException("First leg changed");
                stop.ThrowIfCancellationRequested();
                // measure returns only after the release check in Interval.End.
                var second=guard.Begin(true);
                b=measure(second);
                guard.Check();
                if(b.Profile!=second) throw new InvalidDataException("Second leg changed");
            }
            finally
            {
                if(!guard.Restore()) throw new InvalidDataException("Restoration pending, report blocked");
            }
            stop.ThrowIfCancellationRequested();
            var pair=new Comparison(a,b);
            a=b=null;
            return pair;
        }
        finally { a?.Dispose();b?.Dispose(); }
    }

    public void Dispose()
    {
        Closed=true;
        Auto.Dispose();Manual.Dispose();
    }
}

internal enum Scene { Lift,Dim,Glare,Lost,Equal }
internal static class Simulated
{
    internal static readonly StreamMode Uhd=new(3840,2160,60,1,"NV12");

    internal static Comparison Run(Scene scene,bool autoFirst=true,CancellationToken token=default)
    {
        var device=new VirtualDevice{Current=VirtualDevice.Example with {Auto=autoFirst}};
        var guard=new Protection(device);
        var raw=new byte[Study.Bytes];
        try
        {
            return Comparison.Run(guard,settings=>Measure(raw,scene,settings,guard,token),token);
        }
        finally { Array.Clear(raw); }
    }

    internal static ControlExposure Control(Settings p)=>new(p.Auto,null,p.Auto,
        p.Auto?null:p.ShutterTicks/10000d,p.Auto,p.Auto?null:p.Iso,p.EvThirds/3d);

    internal static Result Measure(byte[] raw,Scene scene,Settings settings,Protection guard,
        CancellationToken token,StreamMode? format=null)
    {
        long now=0;
        var mode=format??Uhd;
        using var leg=new Interval(mode,settings,0,()=>now);
        bool auto=settings.Auto;
        int pattern=scene switch
        {
            Scene.Lift=>auto?1:0,
            Scene.Dim=>auto?0:2,
            Scene.Glare=>auto?0:6,
            _=>0
        };
        int request=0;
        for(int i=0;i<300;i++)
        {
            token.ThrowIfCancellationRequested();
            long at=i*1000000L/60;
            if(i%60==0)
            {
                guard.Check();
                leg.Poll(new(60,at,at+500,Control(settings)));
            }
            var key=new FrameKey(60,i+1,at+1000);
            now=key.ArrivalUs+3000;
            Request? eye=null;
            if(i>=60 && (i&1)==0)
            {
                var sites=Pattern.Draw(raw,key,now-1000,i/2,pattern);
                if(scene==Scene.Lost && !auto && i>=120)
                    eye=new(++request,sites with {Left=null,Right=null},false);
                else eye=new(++request,sites);
            }
            FrameExposure meta=scene==Scene.Equal
                ?new(auto?10:settings.ShutterTicks/10000d,auto?1600u:settings.Iso,null,null):default;
            leg.Feed(key,new(mode,at*10,meta),raw,eye);
        }
        return leg.End(5000000,5000100,true);
    }
}
