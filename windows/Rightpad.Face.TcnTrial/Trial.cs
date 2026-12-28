using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.GameCheck;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

internal enum Page { Welcome, Preview, Prepare, Demo, ClosingDemo, Train, Check, Lights, ClosingLights, Done, Stopped, Fault }
internal readonly record struct Screen(Page Page,long Serial,bool Stable,bool Ready,int Seconds,
    int Group,int Step,Intent Lit,bool Missing);

internal sealed partial class Trial : IDisposable
{
    internal delegate Task Stream(Trial trial,bool second,CancellationToken stop);
    private readonly object gate=new();
    private readonly CancellationTokenSource cancel=new();
    private CancellationToken token=>cancel.Token;
    private CancellationTokenSource? stream;
    private readonly Func<long> clock;
    private readonly Stream capture;
    private readonly ReferencePredict? synthetic;
    private readonly Timer? guard;
    private readonly float[] preview=new float[EyeCrop.Pair];
    private readonly Protection control=new(false);
    private Task worker=Task.CompletedTask;
    private bool disposed,clean=true;
    private int stable;
    private long since,began,heartbeat,serial,seen;
    private Page page;
    private Recorder? recorder;
    private Session? lights;
    private View lamp;
    private string? result;
    internal Review Review {get;}=new();
    internal int Left,Right,OldLeft,OldRight;
    internal bool Settled=>worker.IsCompleted;
    internal bool Empty
    {
        get
        {
            lock(gate)return Settled && clean && lights==null && recorder==null && alignment.Empty &&
                recent==null && origin==null && accepted==default && !Vision.Granted &&
                !PairWindow.Training && preview.AsSpan().IndexOfAnyExcept(0f)<0;
        }
    }
    internal bool Allowed(bool second)
    {
        lock(gate)return PairWindow.Claimed && !token.IsCancellationRequested &&
            (second?page==Page.Check && Vision.Granted:page==Page.Preview && !Vision.Granted);
    }
    internal Trial(Stream? source=null,ReferencePredict? reference=null,Func<long>? fixtureClock=null)
    {
        if(PairWindow.Claimed ? source!=null || reference!=null || fixtureClock!=null :
            !PairWindow.Checking || source==null || reference==null)throw new InvalidOperationException("Trial scope");
        clock=fixtureClock??(()=>Time.Now);
        capture=source??Source.Device;
        synthetic=reference;
        if(fixtureClock==null)guard=new Timer(_=>Watch(),null,Timeout.Infinite,Timeout.Infinite);
    }
    private void Move(Page p)
    {
        page=p;
        began=clock();
        serial++;
        if(PairWindow.Claimed)Console.WriteLine("STEP "+p);
    }
    private void StopUnsafe(bool fault)
    {
        if(page is Page.Stopped or Page.Fault)return;
        result=null;
        Move(fault?Page.Fault:Page.Stopped);
        lights?.Stop();
        ClearTracking();
        cancel.Cancel();
    }
    internal void Stop(){lock(gate)StopUnsafe(false);}

    private void Watch()
    {
        lock(gate)
        {
            if(disposed || page is Page.Welcome or Page.Done or Page.Stopped or Page.Fault)return;
            long now=clock();
            if(now-heartbeat>=500_000 || now<seen)StopUnsafe(true);
        }
    }
    private async Task Monitor(CancellationToken stop)
    {
        try
        {
            while(true)
            {
                await Task.Delay(250,stop);
                if(!Desktop.Available())throw new InvalidOperationException();
                control.Poll(true);
            }
        }
        catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        catch{lock(gate)StopUnsafe(true);}
    }
    private async Task Observe(bool second)
    {
        using var part=CancellationTokenSource.CreateLinkedTokenSource(token);
        lock(gate)
        {
            token.ThrowIfCancellationRequested();
            ClearTracking();
            stream=part;
            if(second && !lights!.Start(lights.Read()))throw new InvalidDataException("Preview");
            Move(second?Page.Check:Page.Preview);
        }
        try
        {
            await capture(this,second,part.Token);
            token.ThrowIfCancellationRequested();
            lock(gate)
                if(!part.IsCancellationRequested || page!=(second?Page.ClosingLights:Page.ClosingDemo))
                    throw new InvalidDataException("Early source exit");
        }
        finally
        {
            lock(gate){stream=null;ClearTracking();}
        }
    }

    private async Task Run()
    {
        using var watch=CancellationTokenSource.CreateLinkedTokenSource(token);
        Task monitor=Task.CompletedTask;
        Product? product=null;
        PersonalModel? baseline=null;
        Neural? cpu=null;
        bool success=false;
        try
        {
            if(PairWindow.Claimed)
            {
                if(!Desktop.Available())throw new InvalidOperationException();
                control.Poll(true);
                monitor=Monitor(watch.Token);
            }
            await Observe(false);
            token.ThrowIfCancellationRequested();
            Examples data;
            lock(gate)
            {
                token.ThrowIfCancellationRequested();
                Move(Page.Train);
                data=recorder!.Seal();
                clean&=recorder.Empty;
                recorder=null;
            }
            using(data)
            {
                PairWindow.Training=true;
                try{product=await Teach.Run(data,Review,token);}
                finally{PairWindow.Training=false;}
                token.ThrowIfCancellationRequested();
                if(product!=null)
                {
                    if(PairWindow.Claimed)baseline=Vision.Open();
                    cpu=new Neural(product.Image,product.Time,baseline==null?synthetic:baseline.Predict);
                    Review.Evaluate(data,cpu,token);
                }
            }
            clean&=data.Empty;
            token.ThrowIfCancellationRequested();
            if(product!=null)
            {
                lock(gate)
                {
                    token.ThrowIfCancellationRequested();
                    lights=new Session(cpu!,clock);
                }
                await Observe(true);
                token.ThrowIfCancellationRequested();
                lock(gate)
                {
                    var same=lights.Same;
                    Left=same.Sequence.Left;
                    Right=same.Sequence.Right;
                    OldLeft=same.Frame.Left;
                    OldRight=same.Frame.Right;
                    result=lights.Share(lights.Read())??throw new InvalidDataException("Not sealed");
                }
            }
            else result="TCN0";
            success=true;
        }
        catch(OperationCanceledException)when(token.IsCancellationRequested){}
        catch(Exception e)
        {
            if(PairWindow.Checking)Console.WriteLine(e);
            lock(gate)StopUnsafe(true);
        }
        finally
        {
            watch.Cancel();
            await monitor;
            lock(gate)
            {
                recorder?.Dispose();
                recorder=null;
                lights?.Dispose();
                clean&=lights?.Empty??true;
                lights=null;
                cpu?.Reset();
                clean&=cpu?.Empty??true;
                clean&=baseline?.Cleared??true;
                baseline?.Dispose();
                product?.Dispose();
                if(PairWindow.Claimed)Vision.End();
                ClearTracking();
                if(success && !token.IsCancellationRequested && clean)Move(Page.Done);
                else {result=null;StopUnsafe(!token.IsCancellationRequested || !clean);}
            }
        }
    }

    internal Screen Read(Span<float> display=default)
    {
        lock(gate)
        {
            long now=clock();
            display.Clear();
            if(page is not (Page.Welcome or Page.Done or Page.Stopped or Page.Fault) &&
               (now<seen || now-heartbeat>=500_000))StopUnsafe(true);
            seen=heartbeat=now;
            long elapsed=Math.Max(0,now-began);
            int seconds=0,group=0,step=0;
            bool steady=false,ready=elapsed>=500_000;
            Intent lit=Intent.None;
            bool missing=false;
            switch(page)
            {
                case Page.Preview:
                    if(elapsed>=60_000_000){StopUnsafe(false);break;}
                    seconds=(int)Math.Ceiling((60_000_000-elapsed)/1e6);
                    if(accepted!=default && !accepted.Current(now))
                    {
                        ClearTracking();
                        serial++;
                    }
                    steady=stable>=3 && accepted.ArrivalUs-since>=250_000 && accepted.Current(now);
                    if(steady && display.Length==EyeCrop.Pair)preview.CopyTo(display);
                    break;
                case Page.Prepare:
                    seconds=(int)Math.Ceiling((2_500_000-elapsed)/1e6);
                    if(elapsed>=2_500_000)
                    {
                        Move(Page.Demo);
                        recorder=new Recorder(began);
                    }
                    break;
                case Page.Demo:
                    group=(int)Math.Min(23,elapsed/Recorder.Span);
                    long offset=elapsed%Recorder.Span;
                    step=elapsed>=Recorder.Duration?2:offset<600_000?0:offset<2_900_000?1:2;
                    seconds=(int)Math.Ceiling(Math.Max(0,Recorder.Duration-elapsed)/1e6);
                    if(elapsed>=Recorder.Duration+120_000)
                    {
                        Move(Page.ClosingDemo);
                        stream!.Cancel();
                    }
                    break;
                case Page.Train:
                    if(elapsed>=145_000_000)StopUnsafe(true);
                    break;
                case Page.Check:
                case Page.Lights:
                    lamp=lights!.Read(display,true);
                    if(lamp.Stage==Stage.Stopped){StopUnsafe(false);break;}
                    if(lamp.Stage==Stage.Done)
                    {
                        // Wait until its safety interval has elapsed and the
                        // in-flight predictor has returned before sealing.
                        if(lamp.Ready && lights.Empty)
                        {
                            Move(Page.ClosingLights);
                            stream!.Cancel();
                        }
                        ready=false;
                        break;
                    }
                    steady=lamp.Stable;
                    ready=lamp.Ready;
                    seconds=lamp.Seconds;
                    lit=lamp.Light;
                    missing=lamp.Missing;
                    break;
                case Page.ClosingDemo:
                case Page.ClosingLights:
                    if(elapsed>=25_000_000)StopUnsafe(true);
                    break;
                case Page.Done:
                    ready&=Empty && result!=null;
                    break;
            }
            return new(page,serial,steady,ready,seconds,group,step,lit,missing);
        }
    }

    internal void Click(Screen down)
    {
        lock(gate)
        {
            if(disposed || down.Serial!=serial || page!=down.Page || token.IsCancellationRequested)return;
            switch(page)
            {
                case Page.Welcome:
                    if(worker!=Task.CompletedTask || serial!=0)return;
                    seen=heartbeat=clock();
                    Move(Page.Preview);
                    guard?.Change(25,25);
                    worker=Task.Run(Run);
                    break;
                case Page.Preview:
                    if(!down.Stable || stable<3 || accepted.ArrivalUs-since<250_000 || !accepted.Current(clock()))return;
                    origin=recent;
                    Array.Clear(preview);
                    alignment.Reset();
                    Move(Page.Prepare);
                    break;
                case Page.Check:
                    if(!down.Stable || !lights!.Confirm(lamp))return;
                    origin=recent;
                    alignment.Reset();
                    Move(Page.Lights);
                    break;
                case Page.Lights:
                    if(down.Ready)lights!.Finish(lamp);
                    break;
            }
        }
    }
    internal string? Take(Screen down)
    {
        lock(gate)
        {
            if(page!=Page.Done || !down.Ready || down.Serial!=serial || down.Page!=page || !Empty ||
                result==null || clock()-began<500_000)return null;
            var safe=result+" "+Review.Note;
            result=null;
            return safe;
        }
    }
    public void Dispose()
    {
        lock(gate)
        {
            if(disposed)return;
            disposed=true;
            StopUnsafe(false);
        }
        guard?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        worker.GetAwaiter().GetResult();
        cancel.Dispose();
    }
}
