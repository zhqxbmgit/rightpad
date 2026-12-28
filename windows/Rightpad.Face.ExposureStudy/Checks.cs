namespace Rightpad.Face.ExposureStudy;

internal static class Checks
{
    internal static void Require(bool ok,string name)
    {
        if (!ok) throw new InvalidDataException(name);
    }
    private static void Refuse(Action<Comparison> run)
    {
        using var study=new Comparison();
        bool failed=false;
        try { run(study); }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException) { failed=true; }
        Require(failed && study.Complete().Length==0,"rejected batch cannot publish");
    }

    internal static void Timeline(StudyRow[] full,StudyRow[] missing)
    {
        Require(full.Length==3 && missing.Length==3,"three stages");
        foreach (var row in full)
        {
            var rate=row.Rate;
            int frames=4*rate.RequestedFps;
            Require(rate.Frames==frames && rate.FreshFrames==frames && rate.Delivery.Gaps==0 &&
                row.Light.Count==frames && row.Steps.Count==frames-1 && row.Light.Median==97 &&
                row.Light.Swing==12 && row.Exposure.TimeMs.Median==8 && row.Exposure.TimeMs.Swing==1.5 &&
                row.Exposure.Analog.Median==2 && row.Exposure.Digital.Median==1 &&
                row.Exposure.Iso.Median==800 && row.Polls.Length==4 && row.Polls.All(p=>p.Iso==900),
                "timebase, warmup, light, controls and exposure");
            Require(row.Eyes is { Comparable:true, Direction:-1, Coverage:>95, Count:100 } &&
                row.Eyes.Difference is >18.9 and <19.1,"same pair and coverage");
            Console.WriteLine($"PATTERN 4K{rate.RequestedFps} frames={frames} pairs={row.Eyes.Count} swing={row.Light.Swing} step95={row.Steps.P95:F1}");
        }
        Require(missing[0].Exposure==default && missing[0].Polls[0].ExposureMs==8 &&
            missing[1].Exposure.Iso==default && missing[1].Exposure.TimeMs.Count==197 &&
            missing[1].Rate.Delivery.Gaps==1 && missing[1].Steps.Count==195 && missing[1].Eyes.Coverage<98 &&
            missing[2].Polls.All(p=>p==default) && missing[2].Rate is {RepeatedSource:1, MissingSource:1} &&
            missing[2].Light.Count==118 && !missing[2].Eyes.Comparable && missing[2].Eyes.Difference==null,
            "gaps and no control fallback");

        var f=Examples.Format(60);
        var boundary=new RateStudy(60,3840,2160,60,1,1_000_000);
        boundary.Seed(42);
        Require(!boundary.Add(null,1) && !boundary.Add(42,2) && boundary.Add(43,3) &&
            boundary.Finish() is { FreshFrames:1,RepeatedSource:1 }, "no warmup duplicates");
        Refuse(c=>c.Start(50,Examples.Format(50),0));
        Refuse(c=>c.Start(60,Examples.Format(30),0));
        Refuse(c=>c.Start(60,f with { Subtype="?" },0));
        Refuse(c=>{c.Start(60,f,0);c.Poll(new(50,1_000_000,1_000_500,default));});
        Refuse(c=>{c.Start(60,f,0);c.Poll(new(60,1_000_001,1_000_000,default));});
        Refuse(c=>{
            c.Start(60,f,0);
            c.Poll(new(60,1_000_000,1_100_000,default));
            c.Poll(new(60,1_999_999,2_000_010,default));
        });
        Refuse(c=>{ c.Start(60,f,0);c.Start(50,Examples.Format(50),1); });
        Refuse(c=>{ c.Start(60,f,0);c.End(5_000_000,5_000_000,true); });
        Refuse(c=>{ c.Start(60,f,0);c.Dispose();c.Start(60,f,1); });
        var raw=new byte[Interval.Bytes];
        try
        {
            FrameKey key=new(60,1,1_000_000);
            FrameInfo info=new(f,1,new FrameExposure(25,null,null,null));
            Sites pos=new(key,1_000_001,new(2200,1080,80),new(1600,1080,80),1,0);
            void Good(Comparison c)
            {
                c.Start(60,f,0);
                for (int i=0;i<240;i++)
                {
                    long now=1_000_000+i*1_000_000L/60;
                    c.Accept(new(60,i+1,now),info with {SourceTicks=10*now},raw,null);
                }
            }
            Refuse(c=>{Good(c);c.End(5_000_000,5_100_000,false);});
            Refuse(c=>{Good(c);c.End(4_999_999,5_100_000,true);});
            Refuse(c=>{Good(c);c.End(5_500_000,5_500_000,true);});
            Refuse(c=>{Good(c);c.End(5_000_000,5_100_000,true);c.Start(50,Examples.Format(50),5_000_000);});
            Refuse(c=>{Good(c);c.End(5_000_000,5_100_000,true);c.Start(50,f,5_200_000);});
            using var partial=new Comparison();
            Good(partial);partial.End(5_000_000,5_100_000,true);
            Require(partial.Complete().Length==0,"no partial output");
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info with {Mode=Examples.Format(50)},raw,null);});
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info,raw.AsSpan(4),null);});
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info with { SourceTicks=-1 },raw,null);});
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info,raw,pos with { Key=key with { Stage=50 } });});
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info,raw,pos);c.Accept(key,info,raw,pos);});
            Refuse(c=>{c.Start(60,f,0);c.Accept(key,info,raw,pos);c.End(5_000_000,5_000_000,true);});

            var mapped=Sites.Upright(key,1_000_001,new(1100,540,50),new(820,540,50),-22);
            using (var sparse=new Interval(60,f,0))
            {
                sparse.Poll(new(60,990_000,1_110_000,default));
                sparse.Poll(new(60,4_995_000,5_000_000,default));
                sparse.Accept(key,info with { Metadata=new(25,6400,null,null) },raw,null);
                sparse.Accept(key with { Number=2, ArrivalUs=4_980_000 },new(f,null,default),raw,null);
                var sample=sparse.Finish(5_000_000);
                Require(sample.Exposure is { At6400:1,BeyondPeriod:1,TimeMs.Swing:null } &&
                    sample.Polls.Length==0 && sample.Light.Swing==null && sample.Rate.Delivery.Gaps==1,
                    "overrun, clipped control window and single reading cannot establish swing");
            }
            using (var unavailable=new Interval(60,f,0))
            {
                for (int i=0;i<240;i++)
                    unavailable.Accept(new(60,i+1,1_000_000+i*1_000_000L/60),
                        info with {SourceTicks=null},raw,null);
                var result=unavailable.Finish(5_000_000);
                Require(result.Rate is { FreshFrames:0,MissingSource:240,Source.Hz:null } &&
                    result.Exposure==default && !result.Eyes.Comparable && result.Light==default,
                    "missing source clock never creates a measurement");
            }
            Require(mapped.Left is {Width:100} l && mapped.Right is {} r && l.X>r.X && l.Y>r.Y &&
                Math.Abs(mapped.Dy-Math.Sin(22*Math.PI/180))<1e-8 &&
                Sites.Upright(key,1_000_001,new(820,540,50),new(1100,540,50),-22).Left==null,"inverse rotation");
            var meter=new PairMeter(1_000_000,5_000_000);
            for (int i=0;i<=28;i++)
            {
                var k=key with {Number=i+1, ArrivalUs=1_000_000+i*100_000L};
                meter.Add(k,pos with {Key=k,ReceivedUs=k.ArrivalUs+1},raw);
                if (i==27) Require(!meter.Read().Comparable,"under threshold");
            }
            Require(meter.Read() is { Comparable:true,Coverage:70,GapMs:1200,Direction:0,Difference:0 },
                "exact threshold, trailing hole, measured black is valid");
            var next=key with {Number=30,ArrivalUs=3_900_000};
            meter.Add(next,pos with {Key=next,ReceivedUs=4_000_000},raw);
            next=next with {Number=31,ArrivalUs=4_950_000};
            meter.Add(next,pos with {Key=next,ReceivedUs=5_000_000},raw);
            Require(meter.Read().Count==29,"late or post-window eye data");
            meter.Clear();
        }
        finally { Array.Clear(raw); }
    }
}
