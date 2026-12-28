using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

// There is no public data source. Only generated rasters and fictitious clocks.
// --demo and --fixture both run this exact interval, including normal release.
internal static class Simulation
{
    internal static readonly StreamMode Mode=new(3840,2160,60,1,"NV12");
    internal const long Origin=10_000_000,Begin=Origin+JointStudy.Warmup,End=Begin+JointStudy.Duration;

    internal static byte[] Frame(FrameKey key,long? ticks,FrameExposure meta,StreamMode? source=null)
    {
        var mode=source??Mode;
        var info=FrameInfo.From(mode,mode with {Subtype="BGRA8"},ticks,meta);
        return Readings.Pack(key,info);
    }

    private static FrameExposure Example(int variant)
    {
        // Deliberately vary the numeric fields independently from camera controls.
        bool dim=variant is 1 or 2;
        byte[] gains=[0,0,(byte)(dim?128:0),64,0,0,160,63];
        var metadata=new Dictionary<Guid,object>
        {
            [new Guid("16B9AE99CD844063879DA28C7633729E")]=dim?150_000UL:80_000UL,
            [new Guid("05802AC90E1D41C7A8C87E7369F84E1E")]=gains
        };
        if(variant!=4) metadata[new Guid("E528A68FB2E344FE8B6507BF4B5A13FF")]=dim?2000u:800u;
        return ExposureReader.ReadMetadata(new Dictionary<Guid,object>
        {
            [new Guid("2EBE23A8FAF5444AA6A2EB810880AB5D")]=metadata
        });
    }

    internal static Report Run(bool limited)
    {
        byte[] raw=new byte[JointStudy.Bytes];
        var reader=new ExposureReader();
        long clock=Origin;
        using var study=new JointStudy(Mode,Origin,()=>clock+=500);
        try
        {
            long request=0;
            for(int i=-60;i<900;i++)
            {
                var key=new FrameKey(60,i+61,Begin+i*1_000_000L/60);
                int step=i<0?0:i/2;
                int variant=step switch { <100=>0,<320=>1,<345=>2,<390=>3,<420=>4,_=>6 };
                long at=key.ArrivalUs;
                if(i>=0 && i%60==0)
                {
                    ControlExposure c=new(true,-7,true,8,true,900,0);
                    if(!reader.TryReadControls(c,at,out var value)) throw new InvalidDataException("poll");
                    study.Poll(Readings.Pack(new PollResult(60,at,at+1200,value)));
                }
                var s=Pattern.Draw(raw,key,at+12_000,step,variant);
                Request? req=null;
                if(i>=0 && i%2==0)
                {
                    bool found=!limited || i is <120 or >=300;
                    if(!found) s=s with {Left=null,Right=null};
                    else if(limited && i is >=300 and <480) s=s with {Left=null};
                    clock=s.ReceivedUs;
                    req=new(++request,s,found);
                }
                long? t=(i+60)*TimeSpan.TicksPerSecond/60;
                if(limited && i==40) t=(i+59)*TimeSpan.TicksPerSecond/60;
                if(limited && i==41) t=null;
                var packed=Frame(key,t,limited?ExposureReader.ReadMetadata(null):Example(variant));
                study.Accept(key,packed,raw,req);
                if(i%60==0) Thread.Sleep(1);
            }
            return study.Complete(End,End+20_000,true);
        }
        finally { Array.Clear(raw); }
    }
}
