using Rightpad.Face.ExposureStudy;
using Bag=System.Collections.Generic.IReadOnlyDictionary<System.Guid,object>;

namespace Rightpad.Face.ExposureCheck;

internal enum Example { AutoEmpty, Manual, Late, Split, Conflict, Changed, Unknown, Rejections }

internal static class Examples
{
    internal static readonly Route Path=new(StreamKind.VideoRecord,new(3840,2160,60,1,"NV12"),"BGRA8");
    internal const long Origin=17_200_000;

    internal static Bag Map(object? time,object? iso)
    {
        var inner=new Dictionary<Guid,object>();
        if(time!=null) inner.Add(FrameProbe.Time,time);
        if(iso!=null) inner.Add(FrameProbe.Iso,iso);
        return new Dictionary<Guid,object> { [FrameProbe.Capture]=inner };
    }

    internal static readonly Bag Empty=new Dictionary<Guid,object>();
    internal static readonly Bag Full=Map(82_500UL,950u);
    private static readonly Bag Time=Map(82_500u,null),Iso=Map(null,950u);
    private static readonly Bag Invalid=Map(0UL,uint.MaxValue),Wrong=Map(82_500L,950UL);
    private static readonly Bag WrongTable=new Dictionary<Guid,object>{ [FrameProbe.Capture]=1u };

    private static Bag? Fields(Example example,int n)=>example switch
    {
        Example.AutoEmpty=>Empty,
        Example.Late when n<300=>Empty,
        Example.Split=>n%2==0?Time:Iso,
        Example.Rejections=>(n%6) switch
        {
            0=>null,1=>throw new NotSupportedException(),2=>WrongTable,3=>Wrong,4=>Invalid,_=>Empty
        },
        _=>Full
    };

    internal static ControlExposure Setting(bool? raw,bool? extended,bool? autoIso=true)=>
        new(raw,-6,extended,15.625,autoIso,1350,0);

    private static ControlExposure Control(Example example,int n)=>example switch
    {
        Example.Manual=>Setting(false,false),
        Example.Changed=>Setting(n<300,n<300),
        Example.Unknown=>Setting(null,null),
        Example.Conflict=>Setting(true,false),
        Example.Split=>Setting(null,true),
        Example.AutoEmpty=>Setting(true,true,false),
        _=>Setting(true,true)
    };

    internal static Report Run(Example example)
    {
        var path=example==Example.Manual ? Path with {Kind=StreamKind.VideoPreview}:Path;
        using var run=new ExposureRun(path,Origin);
        var reader=new ExposureReader();
        for(int n=0;n<960;n++)
        {
            long at=Origin+n*ExposureRun.Second/60;
            PollResult? poll=reader.TryReadControls(Control(example,n),at,out var current)?
                new(60,at,at+100,current):null;
            run.Frame(path,new(60,n+33,at),n*TimeSpan.TicksPerSecond/60,()=>Fields(example,n),poll);
        }
        long end=Origin+ExposureRun.End;
        return run.Complete(end,end+1000,true);
    }
}
