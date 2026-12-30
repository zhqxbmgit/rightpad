using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Demonstration;
using Rightpad.Face.Binocular;
using Rightpad.Face.Natural;
using Rightpad.Face.LoadStudy;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.LocatorPair;

internal static class Checks
{
    private static readonly string Evidence=Path.Combine(Program.Root,"evidence");
    private static byte[][] images=[];
    private static int pose;
    private static void Require(bool ok,string label)
    {
        if(!ok)throw new InvalidDataException(label);
    }
    private static void Snapshot(Panel panel,string name)
    {
        var body=panel.Body;
        var size=new Size(526,366);
        body.Measure(size);body.Arrange(new Rect(size));body.UpdateLayout();
        var bmp=new RenderTargetBitmap(526,366,96,96,PixelFormats.Pbgra32);
        bmp.Render(body);
        var enc=new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var file=File.Open(Path.Combine(Evidence,name+".png"),FileMode.CreateNew);
        enc.Save(file);
    }
    private static void ChecksOnWire()
    {
        long now=Stopwatch.GetTimestamp();
        var key=new Ticket(1,1,Time.Us(now),1,1);
        var request=new byte[40];var reply=new byte[224];var digest=new byte[32];
        Locator.Header(request,1,key,now);
        var both=new byte[452];
        for(int i=0;i<2;i++)
        {
            int offset=i*226;
            request.CopyTo(both,offset);
            BitConverter.TryWriteBytes(both.AsSpan(offset+40),now+10+i*30);
            BitConverter.TryWriteBytes(both.AsSpan(offset+48),now+30+i*30);
            both[offset+224]=(byte)(i+1);
        }
        Both Read()=>Locator.Split(key,1,request,both,reply,digest,now+100);
        Require(Read().Single.Count==0,"zero faces");
        foreach(int offset in new[]{0,40,56,192,224,225,226,226+40,226+192,226+224,226+225})
        {
            both[offset]^=128;
            bool failed=false;
            try {Read();} catch(InvalidDataException){failed=true;}
            both[offset]^=128;
            Require(failed,"bad reply "+offset);
        }
        var schedule=new Schedule();
        schedule.Advance(1_000_000);
        schedule.Advance(11_000_000);
        Require(schedule.At(100)==-1 && schedule.At(10_999_999)==0 && schedule.At(11_000_000)==1 &&
            Schedule.DurationMs.Sum()==Schedule.Total,"attribution at boundary");
        var data=new Measure();
        Located Make(int n,int count,bool reliable)
        {
            var t=new Ticket(1,n,20_000*n,n,0);
            return new(new(t,-22,false,count!=0,reliable,new(new(1010,500),new(1130,500)),
                new(new(800,500),new(915,500))),count,1000);
        }
        data.Add(0,new(Make(1,1,true),Make(1,2,false)),false);
        data.Add(0,new(Make(2,0,false),Make(2,1,true)),false);
        data.Add(0,new(Make(3,0,false),Make(3,0,false)),false);
        data.Add(1,new(Make(4,1,false),Make(4,1,true)),true);
        Require(data.All.One.Gaps==1 && data.All.Two.Gaps==2 && data.All.Two.Multiple==1 &&
            data.All.One.Missing==2 && data.All.Two.Good==2 && data.Parts[1].N==1,"counts");
        Console.WriteLine("SAMPLE "+data.Report("stopped"));
        Console.WriteLine("PASS switched caps, bad ticket, digest, face count, timestamps, gaps and boundaries");
    }
    internal static void Generate(FrameBridge bridge,CancellationToken token)
    {
        long epoch=Time.Now,source=0;
        while(!token.IsCancellationRequested)
        {
            if(Time.Now<epoch+source*16667){Thread.Sleep(1);continue;}
            long at=Stopwatch.GetTimestamp(),now=Time.Us(at);
            long n=bridge.Slots.Published+1;
            long id=Math.Max(source,(now-epoch)/16667);
            var packet=Readings.Pack(new(60,n,now),new FrameInfo(new(3840,2160,60,1,"NV12"),id,default));
            byte[] image=images[Volatile.Read(ref pose)];
            image[0]=(byte)(n&1);
            bridge.Slots.PublishFixture(image,at,slot=>bridge.Slots.Metadata(slot,n,at,id,packet,null));
            source=id+1;
        }
    }
    private static void TwoFaces()
    {
        byte[] small=new byte[FrameBridge.Reduced],combined=new byte[FrameBridge.Reduced];
        PixelKernel.Reduce(images[0],small);
        var kernel=new PixelKernel();
        byte[] picture=kernel.Rotate(small);
        for(int y=0;y<1080;y++)
        {
            var row=picture.AsSpan((y*1920+480)*4,960*4);
            row.CopyTo(combined.AsSpan(y*1920*4));
            row.CopyTo(combined.AsSpan((y*1920+960)*4));
        }
        try
        {
            Task.Run(()=>Locator.Run(@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime",
                Program.Scratch,true,CancellationToken.None,async locator=>
            {
                for(int i=1;i<=8;i++)
                {
                    long at=Stopwatch.GetTimestamp();
                    var r=await locator.Compare(new(1,i,Time.Us(at),i,0),at,combined);
                    Require(r.Single.Eyes.BothReliable && r.Double.Count==2 && !r.Double.Eyes.BothReliable,
                        "two-face veto");
                }
            })).GetAwaiter().GetResult();
        }
        finally
        {
            kernel.Clear();Array.Clear(small);Array.Clear(combined);
            Demonstration.LocalWorker.Forget();
        }
        Console.WriteLine("PASS paired VIDEO, two-face veto and alternating order");
    }

    internal static void Verify()
    {
        UhdSlots.Check();
        ChecksOnWire();
        using var panel=new Panel();
        Snapshot(panel,"01-ready");
        panel.Prompt(0,9500,500);Snapshot(panel,"02-natural");
        panel.Prompt(1,2600,10900);Snapshot(panel,"03-left");
        panel.Prompt(3,2500,16000);Snapshot(panel,"04-right");
        panel.Prompt(4,1500,18500);Snapshot(panel,"05-rest");
        images=[..Enumerable.Range(0,4).Select(i=>DrawnFace.Create(Evidence,i)),new byte[EyeCrop.Bytes]];
        try
        {
            TwoFaces();
            using var run=new Session();
            while(!run.Work.IsCompleted)
            {
                run.Pulse();
                if(run.Started)
                {
                    long now=Time.Now;
                    run.Cues.Advance(now);
                    int index=run.Cues.Index;
                    if(index==Schedule.Cue.Length)run.Finish("complete");
                    else
                    {
                        int t=run.Cues.Elapsed(now);
                        Volatile.Write(ref pose,t is >=900 and <1150 or >=2000 and <2300 or >=5200 and <5500 or >=8000 and <8250?4:
                            index==0 && t%2500<140?3:index%2==1 && run.Cues.Remaining(now) is >1800 and <2300?
                            index%4==1?1:2:0);
                    }
                }
                Thread.Sleep(12);
            }
            run.Work.GetAwaiter().GetResult();
            var r=run.Results;
            Console.WriteLine("FIXTURE "+r.Report(run.Ended));
            Require(run.Ended=="complete" && r.Parts.All(b=>b.N>8) && r.All.N>300 &&
                r.All.One.Gaps>=4 && r.All.Two.Gaps>=4 && r.All.One.Good>270 && r.All.Two.Good>270,
                "real clock coverage");
            panel.Summary(r,run.Ended);
            Snapshot(panel,"06-result");
            Console.WriteLine($"PASS 30 seconds, nine cues, {r.All.N} pairs, no early stop on losses");
            using var early=new Session();
            while(!early.Started && !early.Work.IsCompleted){early.Pulse();Thread.Sleep(10);}
            early.Finish("stopped");
            early.Work.GetAwaiter().GetResult();
            Require(early.Ended=="stopped","early cancellation");
            Console.WriteLine("PASS voluntary stop and clean teardown");
        }
        finally {foreach(var x in images)Array.Clear(x);}
    }
}
