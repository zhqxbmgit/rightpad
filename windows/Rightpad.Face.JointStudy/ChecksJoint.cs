using System.Diagnostics;
using Rightpad.Face.ExposureStudy;
using static Rightpad.Face.JointStudy.Simulation;

namespace Rightpad.Face.JointStudy;

internal static class ChecksJoint
{
    private static void Require(bool valid,string tag)
    {
        if(!valid) throw new InvalidDataException("joint check: "+tag);
    }
    private static void Reject(Action action,string tag)
    {
        try { action(); }
        catch(InvalidDataException) { return; }
        throw new InvalidOperationException("accepted "+tag);
    }
    internal static void Run(byte[] raw)
    {
        SameRatio(raw);
        Coverage(raw);
        Interruptions(raw);
        Timing(raw);
    }

    private static void SameRatio(byte[] raw)
    {
        var a=new EyeSite(2220,1080,200);
        var b=new EyeSite(1620,1080,200);
        var sites=new Sites(new(60,1,Begin),Begin+1_000,a,b,1,0);
        void Compare(int level,int depth,Limit? expected)
        {
            for(int y=-70;y<=70;y++)
            for(int x=-128;x<=128;x++)
            {
                int value=level-(Math.Abs(y)<=16?depth:0);
                void Put(int center,int gray)
                {
                    int p=4*((1080+y)*3840+center+x);
                    raw[p]=raw[p+1]=raw[p+2]=(byte)gray;raw[p+3]=255;
                }
                Put(2220,value);
                Put(1620,2*value);
            }
            var q=EyeMeasure.Read(raw,a,b,1,0);
            var s=Signals.Measure(sites,raw);
            Require(q.Left!.Value.Light*2==q.Right!.Value.Light && s.Right.Band.HasValue &&
                s.Left.Band.HasValue==(expected==null) && s.Left.C.HasValue && s.Right.C.HasValue,
                "same ratio");
            if(expected!=null) Require(Missing.Probe(raw,a,1,0)==expected,"different limiting condition");
        }
        Compare(80,48,null);
        Compare(20,12,Limit.Reference);
        Compare(80,12,Limit.Contrast);
        Console.WriteLine("PASS ideal ratio 1:2, original both vs low reference vs low contrast");
    }

    private static void Coverage(byte[] raw)
    {
        long clock=0;
        var key=new FrameKey(60,1,Begin);
        var ticket=Pattern.Draw(raw,key,Begin+1,0,1);
        EyeReport Observe(int samples,long subtract)
        {
            var eyes=new Eyes(Begin,End,()=>clock);
            try
            {
                for(int i=0;i<samples;i++)
                {
                    long at=Begin+i*100_000L-(i==samples-1?subtract:0);
                    clock=at+100;
                    var k=new FrameKey(60,i+1,at);
                    var s=ticket with {Key=k,ReceivedUs=clock};
                    eyes.Observe(k,new(i+1,s),true,default,raw);
                }
                return eyes.Read();
            }
            finally { eyes.Clear(); }
        }
        var enough=Observe(106,0);
        var insufficient=Observe(106,1);
        Require(enough.Quality.Coverage==70 && enough.Quality.Comparable &&
            enough.Signals.Pair.COnly==106 && enough.Signals.Pair.C.Steps==0 &&
            !insufficient.Quality.Comparable && insufficient.Signals==default &&
            insufficient.Quality.Coverage<70,"coverage and separate movement continuity");
        Console.WriteLine("PASS inclusive 70% coverage, one microsecond less withheld; 100 ms gaps never form steps");
    }

    private static void Interruptions(byte[] raw)
    {
        var mode=Mode with {Numerator=60_000,Denominator=1001};
        var key=new FrameKey(60,1,Begin);
        byte[] first=Frame(key,0,default,mode);
        var last=new FrameKey(60,900,End-15_000);
        byte[] final=Frame(last,149_850_000,default,mode);
        JointStudy Make()=>new(mode,Origin,()=>End);
        Reject(()=>new JointStudy(Mode with{ Numerator=30 },Origin,()=>0),"30 fps");
        using(var x=Make()) Reject(()=>x.Accept(key,Frame(key,0,default),raw,null),"format change");
        using(var x=Make()) Reject(()=>x.Accept(key,first,raw.AsSpan(1),null),"incorrect stride");
        using(var x=Make())
        {
            x.Accept(key,first,raw,null);x.Accept(last,final,raw,null);
            Reject(()=>x.Complete(End,End+1,false),"unclean release");
        }
        using(var x=Make())
        {
            x.Accept(key,first,raw,null);x.Dispose();
            Reject(()=>x.Accept(last,final,raw,null),"frame after cancel");
            Reject(()=>x.Complete(End,End+1,true),"result after cancel");
        }
        using(var x=Make())
        {
            x.Accept(key,first,raw,null);
            x.Accept(last,final,raw,null);
            var r=x.Complete(End,End+1,true);
            Require(r.Rate.Denominator==1001 && r.Steps.Count==0 && r.CaptureBreaks==1 &&
                r.Eyes.Loss.Requests==0 && !r.Eyes.Quality.Comparable,"skipped capture");
        }
        Console.WriteLine("PASS 59.94, wrong rate, wrong raster, jump, unscheduled eyes, cancellation and unclean exit");
    }

    // Time only the joint eye computation. No claim about capture, display,
    // model throughput or elapsed time of a real 4K60 observation.
    private static void Timing(byte[] raw)
    {
        var key=new FrameKey(60,1,Begin);
        var s=Pattern.Draw(raw,key,Begin+14_000,0,1);
        var ticks=new double[300];
        double sum=0;
        for(int i=-64;i<ticks.Length;i++)
        {
            long start=Stopwatch.GetTimestamp();
            var q=EyeMeasure.Read(raw,s.Left,s.Right,s.Dx,s.Dy);
            var pair=Signals.Measure(s,raw);
            var why=Missing.Probe(raw,s.Left!.Value,s.Dx,s.Dy);
            double us=Stopwatch.GetElapsedTime(start).TotalMicroseconds;
            Require(why==Limit.Reference && pair.Left.Band==null,"timed condition");
            sum+=q.Left!.Value.Light+q.Right!.Value.Light+pair.Left.C!.Value+pair.Right.Band!.Value;
            if(i>=0) ticks[i]=us;
            if(i%64==0) Thread.Sleep(1);
        }
        Array.Sort(ticks);
        Console.WriteLine($"OBS 130 px, 300 warm pairs in us: p50={ticks[149]:F1} p95={ticks[284]:F1} p99={ticks[296]:F1} max={ticks[^1]:F1} sum={sum:F2}");
    }
}
