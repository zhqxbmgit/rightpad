using Rightpad.Face.Binocular;
using Rightpad.Face.PersonalFit;
using System.Diagnostics;

namespace Rightpad.Face.Tcn;

internal static partial class Checks
{
    private sealed class Fake : IRecognizer
    {
        internal Phase Next;
        internal int Calls;
        internal Action? During;
        public bool Empty {get;private set;}=true;
        public void Reset()=>Empty=true;
        public Prediction Predict(ReadOnlySpan<float> pair,long at)
        {
            Empty=false;
            Calls++;
            During?.Invoke();
            Scores scores=Next switch
            {
                Phase.Left=>new(.01,.98,.01,.01),Phase.Right=>new(.01,.01,.98,.01),
                Phase.Rest=>new(.98,.01,.01,.98),_=>new(.8,.1,.1,.10)
            };
            return new(scores,Next);
        }
    }

    private static void FlowChecks(Fixtures f)
    {
        float[] pair=new float[EyeCrop.Pair];
        f.Clips[0].Frames[0].Expand(pair);
        for(int mode=0;mode<18;mode++)
        {
            var fake=new Fake();
            long t=1_000_000,n=0;
            using var run=new Session(fake,()=>t);
            var w=new FitWindow(run);
            void Push(char ch,long dt=22000)
            {
                t+=dt;
                fake.Next=Parse(ch);
                n++;
                run.Feed(new(1,n,t,n,(int)(n%3)),pair);
                w.Refresh();
            }
            w.Press();
            for(int i=0;i<13;i++)Push('L');
            var shown=w.Shown;
            Require(shown.Stable && fake.Calls==0,"Preview is separate");
            if(mode==0)
            {
                t+=Ticket.Deadline;
                w.Press(shown);
                Require(run.Read().Stage==Stage.Preview && !run.Read().Stable,"Expired preview");
                w.Press(cancel:true);
                Require(w.Ended && run.Empty,"Cancelled preview");
                continue;
            }
            if(mode==1)
            {
                for(int i=0;i<600;i++){t+=100_000;w.Refresh();}
                Require(w.Shown.Stage==Stage.Stopped && run.Empty && w.Shared==null,"Preview timeout");
                continue;
            }
            w.Press();
            run.Feed(new(1,n+1,t-1,n+1,0),pair);
            Require(fake.Calls==0,"Old confirmation fence");
            foreach(char ch in "NNLLL")Push(ch);
            Require(w.LeftTile.Lit && run.Same.Sequence.Total==1,"Visible cycle");
            if(mode is >=2 and <=9)
            {
                t+=22_000;
                switch(mode)
                {
                    case 2:run.Feed(new(1,n,t,n+1,1),pair);break;
                    case 3:run.Feed(new(1,n+1,t,n,1),pair);break;
                    case 4:run.Feed(new(1,n+1,t+1,n+1,1),pair);break;
                    case 5:run.Feed(new(1,n+1,t,n+1,1),pair,false);break;
                    case 6:run.Feed(new(1,n+1,t,n+1,1),ReadOnlySpan<float>.Empty);break;
                    case 7:run.Feed(new(2,n+1,t,n+1,1),pair);break;
                    case 8:t+=100_000;break;
                    case 9:run.Feed(new(1,n+1,t,n+1,3),pair);break;
                }
                w.Refresh();
                Require(w.Shown.Missing && run.Empty && !w.LeftTile.Lit && fake.Calls==5,"Gap clears "+mode);
                n+=2;
                foreach(char ch in "LLLNNRRR")Push(ch);
                Require(w.RightTile.Lit && run.Same.Sequence.Total==2 && run.Same.Balanced,"Re-arm after gap");
            }
            else if(mode==10)
            {
                t+=500_000;
                w.Refresh();
                Require(w.Shown.Stage==Stage.Stopped && run.Empty,"Heartbeat stop");
            }
            else if(mode==11)
            {
                t-=1;
                w.Refresh();
                Require(w.Shown.Stage==Stage.Stopped && run.Empty,"Clock rollback");
            }
            else if(mode==12)
            {
                fake.During=()=>t+=100_000;
                Push('L');
                Require(w.Shown.Missing && run.Empty,"Late result");
            }
            else if(mode==13)
            {
                using var busy=new ManualResetEventSlim();
                using var proceed=new ManualResetEventSlim();
                fake.During=()=>{busy.Set();Require(proceed.Wait(5000),"Resume worker");};
                t+=20000;
                var job=Task.Run(()=>run.Feed(new(1,n+1,t,n+1,0),pair));
                try
                {
                    Require(busy.Wait(5000),"Prediction started");
                    w.Stop();
                    Require(!run.Empty && w.Empty && w.Shared==null,"Stop during prediction");
                }
                finally{proceed.Set();job.GetAwaiter().GetResult();}
                Require(run.Empty && run.Same.Sequence.Total==1,"Delayed prediction discarded");
            }
            else if(mode==14)
            {
                fake.During=()=>throw new InvalidDataException("Fixture fault");
                try{Push('N');throw new InvalidOperationException("Prediction fault missed");}
                catch(InvalidDataException fault)when(fault.Message=="Fixture fault"){}
                w.Refresh();
                Require(run.Empty && w.Shown.Stage==Stage.Stopped,"Fault stop");
            }
            else if(mode==15)
            {
                for(int i=0;i<600;i++){t+=100_000;w.Refresh();}
                Require(w.Shown.Stage==Stage.Done && w.Shared==null && run.Empty,"Trial timeout");
            }
            else if(mode==16)
            {
                for(int i=0;i<20;i++)Push('N');
                w.Press();
                Require(run.Empty && w.Shown.Stage==Stage.Done,"Early finish");
                t+=600000;
                w.Refresh();
                w.Press(cancel:true);
            }
            else if(mode==17)
            {
                float old=pair[1];
                pair[1]=float.NaN;
                Push('L');
                pair[1]=old;
                Require(run.Empty && fake.Calls==5,"Bad pixels");
            }
            w.Stop();
            Require(w.Shared==null && run.Empty && w.Empty,"No opt-in on cancel");
        }
        int calls=0;
        var independent=new Neural(f.Image,f.Time,p=>
        {
            calls++;
            Require(p.SequenceEqual(pair),"Unchanged pair to reference");
            return calls<=3?new(.99,.005,.005,.99):new(.01,.98,.01,.01);
        });
        var comparison=new Comparison();
        for(int i=1;i<=8;i++)
        {
            long at=i*23000;
            var r=comparison.Add(new(1,i,at,i,i%3),at,independent.Predict(pair,at));
            Require(r.Temporal.Light==Intent.None,"Baseline isolation");
        }
        Require(calls==8 && comparison.Frame.Left==1 && comparison.Sequence.Total==0 && comparison.Balanced,
            "Independent reference");
        comparison.Stop();
        independent.Reset();
        Require(independent.Empty,"Clear feature buffer");
        Array.Clear(pair);
        Console.WriteLine("PASS 18 interruption, timeout, late inference, stale click, no-share and independent control cases");
    }

    private static void Minute(Fixtures f)
    {
        var watch=Stopwatch.StartNew();
        long Now()=>1_000_000+watch.ElapsedTicks*1_000_000/Stopwatch.Frequency;
        var cpu=new Neural(f.Image,f.Time);
        using var run=new Session(cpu,Now);
        var pixels=new float[EyeCrop.Pair];
        long serial=0;
        void Feed(Drawing d)
        {
            d.Expand(pixels);
            long t=Now();
            serial++;
            run.Feed(new(1,serial,t,serial,(int)(serial%3)),pixels);
        }
        Require(run.Start(run.Read()),"Timed preview");
        while(!run.Read(refresh:true).Stable)
        {
            Require(watch.ElapsedMilliseconds<3500,"Preview stalled");
            Thread.Sleep(20);
            Feed(f.Clips[0].Frames[0]);
        }
        Require(run.Confirm(run.Read()),"Timed confirmation");
        int j=0;
        while(run.Read(refresh:true).Stage==Stage.Lighting)
        {
            Thread.Sleep(20);
            Feed(f.Clips[(j/60)%80].Frames[j%60]);
            j++;
        }
        Array.Clear(pixels);
        var v=run.Read();
        Require(v.Stage==Stage.Done && run.Empty && run.Same.Balanced && run.Same.Frames>=1800 &&
            run.Same.Sequence.Total>0 && run.Same.Sequence.Close==0,"Timed run");
        Console.WriteLine($"PASS 60s real clock CPU drawing replay frames={run.Same.Frames} gaps={run.Same.Losses}"+
            $" lit={run.Same.Sequence.Total} present={run.Same.Sequence.ShownLeft+run.Same.Sequence.ShownRight} cleared");
    }
}
