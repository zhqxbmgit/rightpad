namespace Rightpad.Face.ExposureStudy;

// All output in this executable comes from this generator. The two cases use
// invented timings and pixels; they model neither an OBSBOT camera nor a person.
internal static class Examples
{
    internal static StreamMode Format(int fps)=>new(3840,2160,(uint)fps,1,"NV12");
    private static readonly int[] order=[60,50,30];

    private static void Paint(Span<byte> raw,int center,int level,int noise)
    {
        for (int y=-36;y<=36;y++)
        for (int x=-66;x<=66;x++)
        {
            int value=level+(Math.Abs(y)<10 && x*x<2304?-23:4)+((x+y)%2==0?noise:-noise);
            int p=((1080+y)*3840+(center+x))*4;
            raw[p]=raw[p+1]=raw[p+2]=(byte)Math.Clamp(value,0,255);
            raw[p+3]=255;
        }
    }

    internal static StudyRow[] Generate(bool gaps)
    {
        var raw=new byte[Interval.Bytes];
        using var test=new Comparison();
        try
        {
            long origin=1;
            foreach (int fps in order)
            {
                var mode=Format(fps);
                test.Start(fps,mode,origin);
                var reader=new ExposureReader();
                // A sparse field and changing textured bars. Same optical stimulus across rates.
                int step=0;
                for (int i=-fps;i<4*fps;i++)
                {
                    long offset=i*1_000_000L/fps;
                    long now=origin+Interval.Warmup+offset;
                    if (gaps && fps==50 && i is >=40 and <43) continue;
                    var key=new FrameKey(fps,i+fps+1,now);
                    int wave=(int)Math.Round(6*Math.Sin(2*Math.PI*3*offset/1_000_000d));
                    int light=i<0?210:97+wave;
                    for (int y=30;y<2160;y+=60)
                    for (int x=30;x<3840;x+=60)
                    {
                        int p=(y*3840+x)*4;
                        raw[p]=raw[p+1]=raw[p+2]=(byte)light;
                        raw[p+3]=255;
                    }
                    Paint(raw,2260,light-15,2);
                    Paint(raw,1580,light+4,1);
                    long? source=(i+fps)*TimeSpan.TicksPerSecond/fps;
                    if (gaps && fps==30 && i==20) source=(i+fps-1)*TimeSpan.TicksPerSecond/fps;
                    if (gaps && fps==30 && i==45) source=null;
                    if (i>=0 && i%fps==0)
                    {
                        ControlExposure c=new(true,-7,true,8,true,900,0);
                        if (reader.TryReadControls(gaps && fps==30?default(ControlExposure):c,now,out var value))
                            test.Poll(Readings.UnpackPoll(Readings.Pack(new PollResult(fps,now,now+1500,value))));
                    }
                    var data=gaps && fps==60 ? default :
                        new FrameExposure(8+wave*.125,gaps && fps==50?null:800u,2,1);
                    Sites? positions=null;
                    // Some model frames are skipped intentionally; these are not camera drops.
                    if (i>=0 && offset>=step*40_000L)
                    {
                        step++;
                        bool lost=gaps && fps==30 && offset is >=1_000_000 and <3_000_000;
                        positions=new(key,now+15_000,lost?null:new EyeSite(2260,1080,96),
                            new EyeSite(1580,1080,96),1,0);
                    }
                    var info=FrameInfo.From(mode,mode with {Subtype="BGRA8"},source,data);
                    test.Accept(key,Readings.Unpack(key,Readings.Pack(key,info)),raw,positions);
                }
                long stop=origin+Interval.Warmup+Interval.Duration;
                test.End(stop,stop+45_000,true);
                origin=stop+100_000;
            }
            return test.Complete();
        }
        finally { Array.Clear(raw); }
    }
}
