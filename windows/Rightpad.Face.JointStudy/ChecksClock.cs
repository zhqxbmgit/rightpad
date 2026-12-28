using Rightpad.Face.ExposureStudy;
using static Rightpad.Face.JointStudy.Simulation;

namespace Rightpad.Face.JointStudy;

// Reuse the caller's synthetic raster. All timestamps are supplied here.
internal static class ChecksClock
{
    private static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException("clock check: "+reason);
    }

    private static void Reject(Action attempt,string reason)
    {
        try { attempt(); }
        catch(InvalidDataException) { return; }
        throw new InvalidOperationException("accepted "+reason);
    }

    private static Request Ticket(FrameKey key,long number,long delay=1_000)=>
        new(number,new Sites(key,key.ArrivalUs+delay,new EyeSite(2260,1080,96),
            new EyeSite(1580,1080,96),1,0));

    internal static void Run(byte[] raw)
    {
        Check(raw.Length==JointStudy.Bytes,"fixture size");
        Tickets(raw);
        Age(raw);
        Release(raw);
    }

    private static void Tickets(byte[] raw)
    {
        var a=new FrameKey(60,1,Begin);
        var b=new FrameKey(60,2,Begin+20_000);
        var c=new FrameKey(60,3,Begin+40_000);
        byte[] first=Frame(a,100,default);
        void BadFrame(FrameKey key,long ticks,string reason)
        {
            using var study=new JointStudy(Mode,Origin,()=>End);
            study.Accept(a,first,raw,null);
            byte[] packet=Frame(key,ticks,default);
            Reject(()=>study.Accept(key,packet,raw,null),reason);
        }
        BadFrame(b with { Number=1 },200,"duplicate frame");
        BadFrame(b with { ArrivalUs=Begin },200,"duplicate delivery");
        BadFrame(b,99,"reversed source time");
        using(var study=new JointStudy(Mode,Origin,()=>End))
            Reject(()=>study.Accept(b,first,raw,null),"metadata from another frame");
        var warm=a with { ArrivalUs=Begin-1 };
        using(var study=new JointStudy(Mode,Origin,()=>End))
            Reject(()=>study.Accept(warm,Frame(warm,0,default),raw,Ticket(warm,1)),"warmup request");

        long now=Begin+30_000;
        var eyes=new Eyes(Begin,End,()=>now);
        void Observe(FrameKey key,Request ticket)=>eyes.Observe(key,ticket,true,default,raw);
        Reject(()=>Observe(a,Ticket(b,1)),"sites from another frame");
        Reject(()=>Observe(a,Ticket(a,1,-1)),"receipt before arrival");
        Reject(()=>Observe(a,Ticket(a,1) with { Found=false }),"sites without a face");
        Observe(a,Ticket(a,1));
        Reject(()=>Observe(b,Ticket(b,1,12_000)),"reused request");
        Reject(()=>Observe(b,Ticket(b,2)),"receipt before prior completion");
        now=b.ArrivalUs+12_000;
        Observe(b,Ticket(b,10,12_000));
        now=c.ArrivalUs+2_000;
        Observe(c,Ticket(c,11));
        var r=eyes.Read();
        Check(r.Loss.Requests==3 && r.Loss.Skipped==1 && r.Quality.Count==3 &&
            Math.Abs(r.Quality.Coverage-100d*20_000/JointStudy.Duration)<1e-9,
            "request jump must split coverage");
        eyes.Clear();
    }

    private static void Age(byte[] raw)
    {
        var key=new FrameKey(60,1,Begin);
        EyeReport Measure(long receipt,long start,long finish,int expectedReads)
        {
            int reads=0;
            var eyes=new Eyes(Begin,End,()=>Begin+(reads++==0?start:finish));
            try
            {
                eyes.Observe(key,Ticket(key,1,receipt),true,default,raw);
                Check(reads==expectedReads,"age gate");
                return eyes.Read();
            }
            finally { eyes.Clear(); }
        }
        Reject(()=>Measure(1000,999,2000,2),"start before receipt");
        Reject(()=>Measure(1000,2000,1999,2),"reversed calculation");
        Check(Measure(1000,2000,99_999,2).Quality.Count==1,"just below age limit");
        Check(Measure(100_000,100_000,100_000,0).Loss.Age==1,"expired on receipt");
        Check(Measure(1000,100_000,100_000,1).Loss.Age==1,"expired before calculation");
        var stale=Measure(1000,99_999,100_000,2);
        Check(stale.Loss.Age==1 && stale.Quality.Count==0 && stale.Quality.Coverage==0,
            "expired during calculation");
    }

    private static void Release(byte[] raw)
    {
        var first=new FrameKey(60,1,Begin);
        var last=new FrameKey(60,2,End-16_667);
        byte[] head=Frame(first,0,default),tail=Frame(last,149_833_330,default);
        var normal=Ticket(last,1);
        void Finish(Request? ticket,long released,bool valid,string reason,bool poll=false)
        {
            int reads=0;
            using var study=new JointStudy(Mode,Origin,()=>reads++==0?End-10_000:End+1);
            if(poll) study.Poll(Readings.Pack(new PollResult(60,Begin,End+1,default)));
            study.Accept(first,head,raw,null);
            study.Accept(last,tail,raw,ticket);
            if(valid)
            {
                var report=study.Complete(End,released,true);
                Check(report.Eyes.Loss.Age==1 && report.Eyes.Quality.Count==0,reason);
            }
            else Reject(()=>study.Complete(End,released,true),reason);
            Reject(()=>study.Complete(End,End+2,true),"repeat completion");
        }
        Finish(null,End-1,false,"release before stop");
        Finish(null,End,false,"release before control return",true);
        Finish(Ticket(last,1,16_668),End,false,"release before receipt");
        Finish(normal,End,false,"release during calculation");
        var edge=normal with { Sites=normal.Sites with { Right=new EyeSite(1,1080,96) } };
        Finish(edge,End,false,"release during bounds rejection");
        Finish(normal,End+1,true,"released at completion, outside observation interval");
    }
}
