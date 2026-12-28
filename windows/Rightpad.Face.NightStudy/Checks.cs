using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

internal static class Checks
{
    private static void Need(bool pass,string name)
    {
        if(!pass) throw new InvalidDataException("night scenario "+name);
    }

    private static void Reject(Action invalid)
    {
        try { invalid(); }
        catch(InvalidDataException) { return; }
        catch(InvalidOperationException) { return; }
        throw new InvalidDataException("invalid timeline accepted");
    }

    private static void Timelines(byte[] raw)
    {
        var mode=new StreamMode(3840,2160,60,1,"NV12");
        var k=new FrameKey(60,1,1_000_000);
        byte[] Packet(FrameKey key)=>Readings.Pack(key,new FrameInfo(mode,key.Number,default));
        var sites=Fixtures.Paint(raw,new(60,1,1_000_001),0,Example.SideLight);
        void Patch(EyeSite eye,int max)
        {
            int cx=(int)Math.Round(eye.X),cy=(int)Math.Round(eye.Y);
            for(int y=-80;y<=80;y++)
            for(int x=-96;x<=96;x++)
                Need(raw[4*((cy+y)*3840+cx+x)]<=max,"background overwrote patch");
        }
        Patch(sites.Left!.Value,22);
        Patch(sites.Right!.Value,70);
        void Broken(Action<Survey> action)
        {
            using var s=new Survey();
            s.Begin(60,mode,0);
            Reject(()=>action(s));
            Reject(()=>s.Begin(60,mode,0));
            Reject(()=>s.Complete());
        }

        Broken(s=>s.Begin(50,mode,1));
        Broken(s=>s.Accept(k,Packet(k with {Number=3}),raw,null));
        Broken(s=>s.Accept(k,Packet(k),raw.AsSpan(4),null));
        Broken(s=>s.Accept(k,Packet(k),raw,new(sites,1_030_000)));
        Broken(s=>s.Accept(k,Packet(k),raw,new(sites with {Key=k},1_000_001)));
        Broken(s=>s.Poll(Readings.Pack(new PollResult(50,1,2,default))));
        Broken(s=>s.Complete());
        Broken(s=>s.End(5_000_000,5_100_000,false));
        Broken(s=>s.End(4_999_999,5_100_000,true));

        // Exactly 100 ms is too late. The last return can legitimately
        // complete at release, but cannot be counted outside the interval.
        Results Clock(long finalAt,long pollAt)
        {
            using var s=new Survey();
            for(int j=0;j<3;j++)
            {
                int fps=new[]{60,50,30}[j];
                long start=6_000_000L*j;
                var format=mode with {Numerator=(uint)fps};
                s.Begin(fps,format,start);
                void Frame(int n,long us,long finish)
                {
                    var key=new FrameKey(fps,n,start+us);
                    var pos=sites with { Key=key,ReceivedUs=key.ArrivalUs+100 };
                    s.Accept(key,Readings.Pack(key,new FrameInfo(format,n*1000,default)),raw,new(pos,start+finish));
                }
                Frame(1,1_000_000,1_099_999);
                Frame(2,1_300_000,1_400_000);
                Frame(3,4_980_000,finalAt);
                s.Poll(Readings.Pack(new PollResult(fps,start+4_980_000,start+pollAt,default)));
                s.End(start+5_000_000,start+5_020_000,true);
            }
            var values=s.Complete();
            Reject(()=>s.Complete());
            return values;
        }
        var atEnd=Clock(5_000_000,5_000_000);
        var before=Clock(4_999_999,4_999_999);
        var atRelease=Clock(5_020_000,5_020_000);
        Need(atEnd.Fast is {Eyes.Count:1,Polls:0} && atRelease.Middle is {Eyes.Count:1,Polls:0} &&
            before.Slow is {Eyes.Count:2,Polls:1} && before.Fast.Methods==default,"completion and cutoff");
        Reject(()=>Clock(5_020_001,5_000_000));
        Reject(()=>Clock(5_000_000,5_020_001));

        using var wrong=new Survey();
        Reject(()=>wrong.Begin(50,mode,0));
        using var substitute=new Survey();
        Reject(()=>substitute.Begin(60,mode with {Numerator=30},0));
        Console.WriteLine("PASS synthetic pixels, stage identity, delivery and completion deadlines, release and cancellation");
        Array.Clear(raw);
    }

    internal static void Run(byte[] raw)
    {
        LimitChecks.Run();
        MethodChecks.Run(raw);
        Timelines(raw);
    }

    internal static void Verify(Results[] examples)
    {
        var (normal,missing,trade)=(examples[0],examples[1],examples[2]);
        for(int j=0;j<3;j++)
        for(int i=0;i<3;i++)
        {
            var s=examples[j][i];
            int fps=new[]{60,50,30}[i];
            Need(s.Fps==fps && s.Rate.Frames==4*fps && s.Polls==4 && s.LastControl.Iso==900 &&
                s.Light.Count==s.Rate.FreshFrames && Math.Abs(s.Rate.Delivery.Hz!.Value-fps)<.01,"timeline");
            Need(s.Eyes.Comparable==(j!=1 || i!=1),"coverage");
            if(s.Eyes.Comparable)
                Need(s.Eyes.Direction==-1 && s.Methods.Count==s.Eyes.Count,"independent denominator");
            else Need(s.Methods==default && s.Eyes.Left==null && s.Eyes.Right==null,"withhold");
            string counts=s.Eyes.Comparable?$"original={s.Methods.Original.Both} C={s.Methods.C.Both} F={s.Methods.F.Both}":"methods=withheld";
            Console.WriteLine($"GENERATED {(Example)j} {fps} fps fresh={s.Rate.FreshFrames} paired={s.Limit.Paired} high={s.Limit.BothHigh} valid={s.Eyes.Count} coverage={s.Eyes.Coverage:F2} {counts}");
        }
        Need(normal.Fast.Limit is {BothHigh:240,Paired:240,OverPeriod:0,Mode:"自动"} &&
            normal.Middle.Limit is {NearPeriod:200,BothHigh:0} && normal.Slow.Limit.NearPeriod==0 &&
            normal.Fast.Exposure.TimeMs.Median==16 && normal.Middle.Exposure.Iso.Median==5000 &&
            normal.Slow.Exposure.TimeMs.Median==22 && normal.Fast.Methods.Count==120 &&
            normal.Middle.Methods.Count==100 && normal.Slow.Methods.Count==120,"per-frame metadata");
        Need(normal.Fast.Methods.C.Both>normal.Fast.Methods.Original.Both &&
            normal.Slow.Methods.Original.Both>normal.Fast.Methods.Original.Both &&
            Analysis.Explain(normal).Exposure.Contains("6400"),"availability and limits");
        Need(missing.Fast.Limit.Paired==0 && missing.Fast.Exposure.Iso.Count==120 &&
            missing.Fast.Exposure.TimeMs.Count==120 && missing.Middle.Eyes.Count==60 &&
            missing.Slow.Rate is {RepeatedSource:1,MissingSource:1,FreshFrames:118} &&
            missing.Slow.Limit is {Mode:"冲突",OverPeriod:1} &&
            Analysis.Explain(missing).Headline.Contains("不足"),"omissions");
        Need(trade.Slow.Rate.RepeatedSource==10 && trade.Slow.Methods.Count==110 &&
            Analysis.Explain(trade).Headline.Contains("对比度低于") && Analysis.Explain(trade).Eyes.Contains("时序异常"),
            "brighter with less contrast and timestamp repeats");
        var flipped=normal with {Middle=normal.Middle with { Eyes=normal.Middle.Eyes with {Direction=1} }};
        Need(Analysis.Explain(flipped).Headline.Contains("未出现一致"),"inconsistent side");
        var manual=normal with {Middle=normal.Middle with {Limit=normal.Middle.Limit with {Mode="手动"}}};
        Need(Analysis.Explain(manual).Exposure.Contains("模式"),"inconsistent exposure mode");
        var changed=normal.Fast.Methods with { F=normal.Fast.Methods.Original };
        var independent=normal with {Fast=normal.Fast with { Methods=changed }};
        Need(Analysis.Explain(independent).Signals.Contains("比 C 少") &&
            Analysis.Explain(normal).Signals.Contains("次数相同"),"independent F comparison");
        Console.WriteLine("PASS three 4K segments per scenario, fresh-only denominators, incomplete controls and tradeoffs");
    }
}
