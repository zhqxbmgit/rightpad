using System;
using System.IO;
using System.Security.Cryptography;

namespace Rightpad.Face.ExposureStudy;

internal static class ProjectionChecks
{
    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("accepted invalid projection");
    }

    internal static void Run()
    {
        var source=new StreamMode(3840,2160,60000,1001,"NV12");
        var delivered=source with {Numerator=120000,Denominator=2002,Subtype="BGRA8"};
        var key=new FrameKey(60,25,1_005_000);
        var metadata=new FrameExposure(16.6543,3200,2,1.5);
        var info=FrameInfo.From(source,delivered,900000,metadata);
        var sample=new PollResult(60,1_001_200,1_012_345,new(true,-6,null,16.67,false,1200,-.3));
        byte[] frame=Readings.Pack(key,info),poll=Readings.Pack(sample);
        if (info.Mode!=source || Readings.Unpack(key,frame)!=info || Readings.UnpackPoll(poll)!=sample ||
            Readings.UnpackPoll(Readings.Pack(default(PollResult)))!=default ||
            Readings.Unpack(key,Readings.Pack(key,new(source,null,default)))!=new FrameInfo(source,null,default))
            throw new InvalidDataException("projection roundtrip");
        Reject(()=>FrameInfo.From(source,delivered with {Width=1920},null,default));
        Reject(()=>FrameInfo.From(source,delivered with {Numerator=60000},null,default));
        Reject(()=>FrameInfo.From(source,delivered with {Denominator=0},null,default));
        Reject(()=>Readings.Unpack(key with {Stage=50},frame));
        Reject(()=>Readings.Unpack(key with {Number=26},frame));
        Reject(()=>Readings.Unpack(key with {ArrivalUs=1_005_001},frame));
        Reject(()=>Readings.Unpack(key,poll));
        Reject(()=>Readings.UnpackPoll(frame));
        using var sha=SHA256.Create();
        Console.WriteLine("PASS value layout "+BitConverter.ToString(sha.ComputeHash(frame))+" "+BitConverter.ToString(sha.ComputeHash(poll)));
        frame[49]=2;
        poll[24]=8;
        Reject(()=>Readings.Unpack(key,frame));
        Reject(()=>Readings.UnpackPoll(poll));
    }

#if PROJECTION_FIXTURE
    // The Framework host can only exercise generated metadata and fake controls.
    private static int Main(string[] args)
    {
        if (args.Length!=1 || args[0]!="--fixture") return 64;
        try
        {
            ExposureChecks.Run();
            Run();
            Console.WriteLine("PASS Framework generated fields only");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e);return 1; }
    }
#endif
}
