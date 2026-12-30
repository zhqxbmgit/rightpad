using System.Diagnostics;
using Rightpad.Face.Demonstration;
using static Rightpad.Face.EyeActions.Checks;
using Step=Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

// One CPU locator; two action sessions read its identical replies. Neither
// session has a TCN model. All phase values here are explicit fixture inputs.
internal static class BlinkStream
{
    private sealed class Lane : IDisposable
    {
        internal readonly Session S;
        internal readonly TrackedCrop Crop;
        internal readonly float[] Pair=new float[EyeCrop.Pair];
        private readonly Tracking stream;
        private long now;
        private Step next;
        internal int Predictions;
        internal Lane(bool guard,long at)
        {
            now=at;
            S=new Session(()=>now);
            S.EnableContinuity();
            var plan=new Plan(Plan.DefaultTaps.LeftEye with {Mode=Hold},
                Plan.DefaultTaps.RightEye with {Mode=Hold},new());
            Assert(S.Apply(S.Read().Version,plan) && S.Resume(S.Read().Version),"stream setup");
            Crop=new TrackedCrop{Guard=guard?new BlinkGuard(S):null};
            stream=new Tracking(S,(_,_)=>{Predictions++;return next;},()=>{},()=>now);
        }

        internal Loss Send(Ticket k,byte[] raw,Mesh mesh,Step phase)
        {
            now=k.ArrivalUs;
            S.Pulse(S.Read().Version);
            var work=stream.Begin();
            next=phase;
            int before=Predictions;
            var loss=Crop.Read(new HeldFrame(k,raw,false),true,mesh,Pair,out var spot);
            stream.End(work,k,spot,loss,Pair);
            if(loss!=Loss.None)
                Assert(Pair.AsSpan().IndexOfAnyExcept(0f)<0 && Predictions==before && !S.Read().Any,
                    "rejected pixels or action leaked");
            return loss;
        }
        public void Dispose()
        {
            stream.Dispose();
            Crop.Clear();
            Array.Clear(Pair);
        }
    }

    // Deliberately disturb only the measured eye pair, after the real
    // locator, not its image, other landmarks, identity or frame ticket.
    private static Mesh Offset(Mesh mesh)
    {
        var e=mesh.Eyes;
        double dy=(e.Left.B.X-e.Right.A.X)*.22;
        Corners Move(Corners p)=>new(new(p.A.X,p.A.Y+dy),new(p.B.X,p.B.Y+dy));
        return mesh with {Eyes=e with {Left=Move(e.Left),Right=Move(e.Right)}};
    }

    internal static async Task<long> Verify(Locator locator,byte[][] raw,byte[][] scenes)
    {
        var blank=new byte[FrameBridge.Reduced];
        for(int i=3;i<blank.Length;i+=4)blank[i]=255;
        long n=0;
        async Task<(Ticket,Mesh)> Find(byte[] image)
        {
            long ticks=Stopwatch.GetTimestamp();
            var key=new Ticket(1,++n,Time.Us(ticks),n,0);
            return (key,await locator.Ask(key,ticks,image));
        }
        await Find(scenes[0]);
        long now=Time.Now;
        using var prior=new Lane(false,now);
        using var current=new Lane(true,now);
        int matched=0;
        async Task Send(int pose,Step phase,bool jitter=false)
        {
            await Task.Delay(9);
            var (k,mesh)=await Find(pose<0?blank:scenes[pose]);
            var source=pose<0?Array.Empty<byte>():raw[pose];
            if(jitter)mesh=Offset(mesh);
            var old=prior.Send(k,source,mesh,phase);
            var fresh=current.Send(k,source,mesh,phase);
            if(pose<0) Assert(old==Loss.NoFace && fresh==Loss.NoFace,"actual blank");
            else if(jitter)Assert(old==Loss.None && fresh==Loss.Crop &&
                current.Crop.Guard!.Returning==1,"discard damaged return");
            else
            {
                Assert(old==Loss.None && fresh==Loss.None && prior.Pair.AsSpan().SequenceEqual(current.Pair),
                    "ordinary frame differed "+old+" "+fresh);
                matched++;
            }
        }

        for(int i=0;i<8;i++)await Send(0,Step.Rest);
        foreach(int pose in new[]{3,3,3,0,0,0,1,0,2,0,0,0})
            await Send(pose,pose==0?Step.Rest:Step.Block);
        Assert(current.S.ContinuityReport().Episodes==0 && current.S.Read().Changes==0,"ordinary blink");
        for(int i=0;i<4;i++)await Send(0,Step.Left);
        Assert(current.S.Read().LeftOwner!=null && prior.S.Read().LeftOwner!=null,"before occlusion");
        await Send(-1,Step.Left);
        Assert(!current.S.Read().Any && current.S.Read().Target==0,"release without image");
        await Send(0,Step.Right,true);
        for(int i=0;i<4;i++)await Send(3,Step.Block);
        Assert(current.S.Read() is {Target:0,Any:false,Confirmation:null},"wait for relaxation");
        for(int i=0;i<8;i++)await Send(0,Step.Rest);
        Assert(prior.S.Read().Confirmation!=null && prior.S.ContinuityReport().Manual==1 &&
            current.S.ContinuityReport() is {Episodes:1,Automatic:1,Manual:0,Requests:0} &&
            current.S.Read() is {Target:1,Any:false,Changes:2},"paired recovery");
        for(int i=0;i<4;i++)await Send(0,Step.Right);
        Assert(current.S.Read().RightOwner!=null && !prior.S.Read().Any,"only a new action");
        current.S.Dispose();
        Assert(!current.S.Read().Any && current.S.Summary() is {Complete:true,L.Holds:1,R.Holds:1},"cleanup");
        Console.WriteLine($"PASS BLINK real CPU mesh + injected landmark offset, {matched} identical crops, blank releases, old manual, new auto, fresh action only");
        return n;
    }
}
