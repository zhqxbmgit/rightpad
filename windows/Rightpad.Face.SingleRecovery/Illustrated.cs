using System.Diagnostics;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.EyeActions.Checks;
using Step=Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

internal static class Illustrated
{
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    // Only procedural images. Raw BGRA is reduced and rotated exactly once.
    private static byte[] Picture(byte[] raw)
    {
        var kernel=new PixelKernel();
        var small=new byte[FrameBridge.Reduced];
        try { PixelKernel.Reduce(raw,small);return kernel.Rotate(small); }
        finally { Array.Clear(small); }
    }

    // Move two copies of the source drawing 480 upright pixels each way.
    // The locator and cropper must see the same raster, not fabricated eyes.
    private static byte[] PairOfDrawings(byte[] raw)
    {
        int w=EyeCrop.RawWidth,h=EyeCrop.RawHeight;
        var pair=new byte[raw.Length];
        var (sin,cos)=Math.SinCos(-EyeCrop.Angle*Math.PI/180);
        int dx=(int)Math.Round(cos*960),dy=(int)Math.Round(sin*960);
        for(int y=0;y<h;y++)
        {
            int mid=(int)Math.Round(w/2-(y-h/2)*sin/cos);
            if(y+dy<h)raw.AsSpan(((y+dy)*w+dx)*4,mid*4).CopyTo(pair.AsSpan(y*w*4));
            if(y>=dy)raw.AsSpan(((y-dy)*w+mid-dx)*4,(w-mid)*4).CopyTo(pair.AsSpan((y*w+mid)*4));
        }
        return pair;
    }

    internal static void Verify(string root)
    {
        var raw=Enumerable.Range(0,4).Select(i=>DrawnFace.Create(Path.Combine(root,"evidence"),i)).ToArray();
        raw=[..raw,PairOfDrawings(raw[0])];
        var images=raw.Select(Picture).ToArray();
        var blank=new byte[FrameBridge.Reduced];
        for(int i=3;i<blank.Length;i+=4)blank[i]=255;
        try
        {
            Task.Run(()=>Locator.Run(Runtime,Path.Combine(root,"scratch"),true,CancellationToken.None,async locator=>
            {
                // First replay the old eye-offset regression, using cap=1 throughout.
                long n=await BlinkStream.Verify(locator,raw,images);
                var session=new Session(()=>Time.Now);
                Step next=Step.Rest;
                int predictions=0;
                using var lane=new SingleRecovery(session,(_,_)=>{predictions++;return next;},()=>{},()=>Time.Now);
                var plan=new Plan(Plan.DefaultTaps.LeftEye with {Mode=Hold},Plan.DefaultTaps.RightEye with {Mode=Hold},new());
                Assert(session.Apply(session.Read().Version,plan) && session.Resume(session.Read().Version),"CPU session");
                var notice=new ConfirmationNotice();
                int completed=0;
                Mesh pattern=default;
                async Task Send(int pose,Step phase)
                {
                    await Task.Delay(13);
                    session.Pulse(session.Read().Version);
                    var job=lane.Begin();
                    long at=Stopwatch.GetTimestamp();
                    var k=new Ticket(1,++n,Time.Us(at),n,0);
                    var mesh=await locator.Ask(k,at,pose<0?blank:images[pose]);
                    next=phase;
                    int prior=predictions;
                    var loss=lane.Complete(job,new HeldFrame(k,pose<0?[]:raw[pose],false),true,mesh);
                    var v=session.Read();
                    Assert(!notice.Refresh(v) && !notice.Visible && lane.Empty,"unexpected confirmation or pixels");
                    if(pose<0)
                        Assert(loss==Loss.NoFace && predictions==prior && !v.Any && v.Target==0,"real blank release");
                    else Assert(loss==Loss.None,"single locator "+loss);
                    if(pose==0 && mesh.Support!=null && pattern==default)pattern=mesh;
                    completed++;
                }
                for(int i=0;i<8;i++)await Send(0,Step.Rest);
                foreach(int p in new[]{3,3,3,0,0,0,1,0,2,0,0,0})
                    await Send(p,p==0?Step.Rest:Step.Block);
                Assert(session.Read().Changes==0 && session.ContinuityReport().Episodes==0,"natural motion");
                for(int i=0;i<4;i++)
                {
                    int eye=i%2+1;
                    for(int j=0;j<4;j++)await Send(eye,eye==1?Step.Left:Step.Right);
                    Assert(session.Read().Owned(eye==1?Left:Right)!=null,"active hold");
                    await Send(-1,Step.Uncertain);
                    for(int j=0;j<4;j++)await Send(3,Step.Block);
                    Assert(!session.Read().Any && session.Read().Target==0,"no neutral while closed");
                    for(int j=0;j<8;j++)await Send(0,Step.Rest);
                    Assert(session.Read().Target!=0 && session.Read().Changes==2*(i+1) && !session.Read().Any,
                        "neutral returns without replay");
                }
                var info=session.ContinuityReport();
                Assert(info is {Automatic:4,Manual:0,Requests:0,Episodes:4,Failures:4} &&
                    session.Summary() is {Complete:true,L.Holds:2,R.Holds:2},"four incident summary");
                Assert(pattern.Support!=null,"missing drawing supports");
                Console.WriteLine($"PASS SINGLE CPU cap=1 {completed} frames, four real blanks, four releases, four auto, no prompts, no early stop");
                // A second person in the image does not imply an ambiguity
                // flag under cap=1. Reacquiring at either side of the old
                // central target must block recovery before prediction.
                for(int i=0;i<4;i++)await Send(1,Step.Left);
                Assert(session.Read().Any,"hold before scene change");
                await Send(-1,Step.Uncertain);
                int before=predictions,rejected=0;
                for(int i=0;i<8;i++)
                {
                    await Task.Delay(10);
                    session.Pulse(session.Read().Version);
                    var work=lane.Begin();
                    long at=Stopwatch.GetTimestamp();
                    var key=new Ticket(1,++n,Time.Us(at),n,0);
                    var result=await locator.Ask(key,at,images[4]);
                    var loss=lane.Complete(work,new HeldFrame(key,raw[4],false),true,result);
                    if(result.Eyes.BothReliable && loss==Loss.Jump)rejected++;
                    Assert(loss!=Loss.None && predictions==before && !session.Read().Any &&
                        session.Read().Target==0,"untrusted shifted subject");
                }
                Assert(rejected>0 && session.ContinuityReport() is {Manual:1,Automatic:4},
                    "single-cap move must veto recovery");
                // The original central drawing may return, but not silently.
                for(int i=0;i<8;i++)
                {
                    await Task.Delay(10);
                    session.Pulse(session.Read().Version);
                    var work=lane.Begin();
                    long at=Stopwatch.GetTimestamp();
                    var key=new Ticket(1,++n,Time.Us(at),n,0);
                    var result=await locator.Ask(key,at,images[0]);
                    lane.Complete(work,new HeldFrame(key,raw[0],false),true,result);
                    notice.Refresh(session.Read());
                }
                Assert(notice.Visible && session.Read().Confirmation!=null && !session.Read().Any &&
                    session.ContinuityReport().Automatic==4,"return is still manual");
                Console.WriteLine($"PASS SINGLE shifted drawing, two visible faces and one reported; {rejected} jump vetoes, manual required on return");
                lane.Dispose();
                SingleChecks.VerifyLane(raw[0],pattern);
            })).GetAwaiter().GetResult();
        }
        finally
        {
            foreach(var p in raw.Concat(images))Array.Clear(p);
            Array.Clear(blank);
        }
    }
}
