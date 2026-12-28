using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.PersonalFit;

internal static partial class Checks
{
    private static Scores Example(char c) => c switch
    {
        'N'=>new(.97,.01,.02,.98),'L'=>new(.04,.93,.03,.01),'R'=>new(.03,.03,.94,.03),
        'X'=>new(.94,.03,.03,.01),'?'=>new(.44,.28,.28,.40),
        'a'=>new(.83,.1,.07,.62),'b'=>new(.6,.2,.2,.83),
        'c'=>new(.19,.63,.18,.5),'d'=>new(.13,.2,.67,.5),
        'n'=>new(.66,.18,.16,.66),'p'=>new(.55,.23,.22,.53),
        'm'=>new(.48,.25,.27,.44),'r'=>new(.42,.12,.46,.37),
        'u'=>new(.21,.14,.65,.24),'v'=>new(.21,.65,.14,.24),
        _=>throw new InvalidDataException("Fixture")
    };

    private static void Audit()
    {
        LampStats Feed(ReadOnlySpan<char> seq,int spacing=25_000)
        {
            var oracle=new Signals();
            var observed=new Signals();
            var counter=new LampStats();
            long t=1_000_000,n=0;
            foreach(char c in seq)
            {
                t+=c=='!'?125_000:spacing;
                var key=new Ticket(1,++n,t,n,(int)(n%3));
                var scores=Example(c=='!'?'R':c);
                var e=Decisions.Decide(scores);
                var light=observed.Receive(key,t,e);
                counter.Observe(key,t,scores,e,light,observed.Starts);
                if(n%2==0) counter.Presented(light.Side);
                Require(oracle.Receive(key,t,e)==observed.State && oracle.Starts==observed.Starts,
                    "Lamp changed");
            }
            observed.Stop();
            counter.Seal(t-1_000_000,observed.Starts);
            Require(counter.Valid && counter.Left+counter.Right==oracle.Starts,"Measured rising edges");
            return counter;
        }
        char[] row=new char[8];
        row[0]=row[1]='N';
        foreach(int interval in new[]{16_667,40_000,75_000})
        for(int code=0;code<15_625;code++)
        {
            int k=code;
            for(int j=2;j<8;j++) {row[j]="NX?LR"[k%5];k/=5;}
            Feed(row,interval);
        }
        Console.WriteLine("PASS 375000 original lamp frames, observer neutral");
        var both=Feed("NNLLNNRRNNRRRRNNLL");
        Require(both.Left==2 && both.Right==2 && both.Quick[2][3]==1 && both.Quick[3][3]==1 &&
            both.Quick[1][4]==1,"Quick and hold");
        foreach(var (pattern,reason) in new (string,LampStats.Block)[]{
            ("RR",LampStats.Block.Initial),("NNRR?RR",LampStats.Block.Rearm),
            ("NNLLNRR",LampStats.Block.OneRest),("NN??????????RR",LampStats.Block.Timeout),
            ("NNXRR",LampStats.Block.Veto),("NNLLRR",LampStats.Block.Conflict),
            ("NN!R",LampStats.Block.Gap)})
            Require(Feed(pattern).Blocked[1][(int)reason]==1,"Expected gate "+reason);
        Require(Feed("ab?cd").Unclear.SequenceEqual(new[]{1,1,1,1,1}),"Uncertainty categories");
        Require(Feed("NNR?R").Right==0 && Feed("NNR?RR").Right==1 &&
            Feed("NNLLXRR").Right==0 && Feed("NNRRRRRR").Right==1,"Original rule unchanged");
        var brief=Feed("NNNRRN");
        Require(brief.Right==1 && brief.Seen[1]==0,"One UI frame can miss a real light");
        Console.WriteLine("PASS lamp neutral and interruption audit");
    }

    private static void Shot(FitWindow w,string file)
    {
        Require(PairWindow.Checking && !PairWindow.Claimed && !Vision.Granted &&
            !w.IsLoaded && PresentationSource.FromVisual(w.Board)==null,"Detached render only");
        var b=w.Board;
        b.Measure(new Size(1040,700));
        b.Arrange(new Rect(0,0,1040,700));
        b.UpdateLayout();
        Require(b.ActualWidth==1040 && b.ActualHeight==700 && w.ExitButton.ActualHeight>=80 &&
            w.MainButton.ActualWidth>=360 && w.MainButton.ActualHeight>=80 &&
            w.SecondButton.Visibility!=Visibility.Visible,"Original geometry");
        foreach(var label in new[]{w.Privacy,w.Tagline,w.Headline,w.Hint,w.Badge,w.Note,w.ActionText,w.Detail})
            if(label.Visibility==Visibility.Visible && label.ActualWidth>0)
                Require(label.TranslatePoint(new Point(label.ActualWidth,0),b).X<=1000,"Text overrun "+label.Text);
        var bitmap=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        bitmap.Render(b);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Open(file+".png",FileMode.CreateNew);
        encoder.Save(output);
    }

    private static void Panel(string folder)
    {
        foreach(int path in Enumerable.Range(0,7))
        {
            long now=1_000_000,n=0;
            var pair=new float[EyeCrop.Pair];
            for(int i=0;i<pair.Length;i++) pair[i]=(i%32-16)*.075f;
            Scores next=default;
            int calls=0;
            using var run=new FitRun((_,lighting,stop)=>Task.Delay(Timeout.Infinite,stop),
                _=>{ calls++;return next; },()=>now);
            var w=new FitWindow(run);
            void Save(string name) => Shot(w,Path.Combine(folder,name));
            void Settled()
            {
                Require(SpinWait.SpinUntil(()=>run.Settled,5000),"Fixture worker exit");
                w.Refresh();
            }
            void Frame(char c,bool valid=true,int shift=0)
            {
                now+=32_000;
                var key=new Ticket(1,++n,now-2500,n,(int)(n%3));
                var loc=new Location(key,EyeCrop.Angle,false,true,true,
                    new(new(1050+shift,540),new(1120+shift,540)),new(new(880+shift,540),new(950+shift,540)));
                next=Example(c);
                run.Receive(key,valid?loc:default,valid?pair:default);
                w.Refresh();
            }
            void Many(string series) { foreach(char c in series) Frame(c); }
            void Tick(int ms) {now+=ms*1000L;w.Refresh();}
            Require(w.Shown.Stage==Stage.Welcome && !Vision.Granted,"Initial state");
            if(path==0) Save("01-open");
            w.TestClick(-2);
            Require(w.Shown.Stage==Stage.LampPreview && !w.MainButton.IsEnabled,"No early confirmation");
            if(path==1)
            {
                Tick(500);Settled();
                Require(run.Clear && w.Shown.Stage==Stage.Stopped && !run.Stats.Valid,"Stall");
                continue;
            }
            if(path==2)
            {
                for(int i=0;i<150;i++) Tick(400);
                Settled();
                Require(run.Clear && w.Shown.Stage==Stage.Stopped && !run.Stats.Valid,"Preview timeout");
                continue;
            }
            Many("NNNNNNNN");
            Require(!w.Shown.Stable && calls==8 && run.Stats.Classes.Sum()==0,"Do not skip 250 ms");
            Frame('N');
            Require(w.Shown.Stable && !w.Empty && calls==9 && run.Comparison.Reference.Candidates==9,"Preview only");
            var old=w.Shown;
            Frame('N',false);
            Require(!w.Shown.Stable && w.Empty && run.Comparison.Reference.Empty,"Lost preview wiped");
            Many("NNNNNNNNN");
            w.TestClick(-2,old);
            Require(w.Shown.Stage==Stage.LampPreview && w.Shown.Stable,"Stale confirmation");
            if(path==0) Save("02-preview");
            if(path==3)
            {
                w.LoseFocus();Settled();
                Require(w.Ended && w.Empty && run.Clear && w.Shared==null,"Focus loss in preview");
                continue;
            }
            w.TestClick(-2);
            Require(w.Shown.Stage==Stage.Lighting && w.Empty && calls==18 &&
                run.Comparison.Reference is {Adapted:true,Frozen:true,Frames:9} && run.Stats.Classes.Sum()==0,
                "Clear confirmed preview");
            w.TestClick(-2,old);
            if(path==0) Save("03-rest");
            Many("NNLL");
            Require(w.LeftTile.Lit && !w.RightTile.Lit && calls==22,"Left");
            if(path==0) Save("04-left");
            Many("LLLLNNRR");
            Require(!w.LeftTile.Lit && w.RightTile.Lit,"Right");
            if(path==0) Save("05-right");
            Frame('N',shift:300);
            Require(!w.LeftTile.Lit && !w.RightTile.Lit && calls==30,"Anchor loss");
            Many("RRNNR?RNNXRRNNLLNN");
            Require(!w.LeftTile.Lit && !w.RightTile.Lit,"Original release");
            Many("XnnnnnRR");
            Require(w.RightTile.Lit && run.Stats.Right==1 && run.Comparison.Full.Counts.Right==2,
                "Recovery, not the original, drives tiles");
            Many("mmmmmRR");
            Require(w.RightTile.Lit && run.Comparison.Adapt.Counts.Right==2 &&
                run.Comparison.Full.Counts.Right==3 && run.Stats.Right==1,"Same image, three outcomes");
            if(path==4 || path==5)
            {
                if(path==4) w.LoseFocus();else w.TestClick(-1);
                Settled();
                Require(w.Ended && w.Empty && w.Shared==null && run.Clear && !run.Stats.Valid,
                    "Early stop suppresses return");
                continue;
            }
            var prior=w.Shown;
            w.TestClick(-2);
            Settled();
            Require(w.Shown.Stage==Stage.Done && w.Empty && run.Reportable && w.Shared==null &&
                run.Stats is {Left:2,Right:1,Valid:true} && !w.MainButton.IsEnabled,"Complete and clear");
            Tick(540);
            Require(w.MainButton.IsEnabled && (string)w.MainButton.Content=="交给助手并关闭" &&
                run.Stats.Result().Contains(" starts=2,1 seen=2,1 losses=1,0,0 "),"Share gate");
            if(path==0) Save("06-done");
            w.TestClick(-2,prior);
            Require(!w.Ended && w.Shared==null,"No implicit submission");
            w.TestClick(path==0?-2:-1);
            Require(w.Ended && w.Empty && w.Shared==null && run.Clear && !run.Begin(),"No reuse");
        }
        Console.WriteLine("PASS original preview and tiles, fixed size, preview only adapts, visible recovery");
        Console.WriteLine("PASS lamp timeout, focus, stop, opt-in only");
    }

    private static void Minute()
    {
        var art=Enumerable.Range(0,4).Select(k=>DrawnFace.Create(PairWindow.Scratch,k)).ToArray();
        using var cpu=CpuModel.Open(AppContext.BaseDirectory);
        int starts=0,ends=0;
        async Task Observe(FitRun run,bool lighting,CancellationToken stop)
        {
            Require(Interlocked.Increment(ref starts)==1 && lighting,"One lamp stream");
            await Source.Stream(run,true,async (bridge,ct)=>
            {
                while(!ct.IsCancellationRequested)
                {
                    var view=run.Snapshot;
                    int pose=view.Stage!=Stage.Lighting?0:((view.Now-view.Began)%8_000_000) switch {
                        >=1_200_000 and <2_500_000=>2, >=3_450_000 and <3_750_000=>3,
                        >=4_700_000 and <6_000_000=>1, >=7_050_000 and <7_350_000=>3, _=>0 };
                    long at=Stopwatch.GetTimestamp(),index=bridge.Slots.Published+1;
                    byte[] packet=Readings.Pack(new(60,index,Time.Us(at)),
                        new FrameInfo(new(3840,2160,60,1,"NV12"),index,default));
                    bridge.Slots.PublishFixture(art[pose],at,slot=>bridge.Slots.Metadata(slot,index,at,index,packet,null));
                    await Task.Delay(16);
                }
            },stop);
            Interlocked.Increment(ref ends);
        }
        try
        {
            using var run=new FitRun(Observe,cpu.Predict);
            var w=new FitWindow(run);
            var wait=new DispatcherFrame();
            var timer=new DispatcherTimer(DispatcherPriority.Normal) {Interval=TimeSpan.FromMilliseconds(32)};
            long start=Time.Now,confirmed=0;
            timer.Tick+=(_,_)=>{
                w.Refresh();
                if(w.Shown.Stage==Stage.LampPreview && w.Shown.Stable) {
                    w.TestClick(-2);
                    if(w.Shown.Stage==Stage.Lighting) confirmed=w.Shown.Began;
                }
                if(w.Shown.Ended && run.Settled || Time.Now-start>100_000_000) wait.Continue=false;
            };
            w.TestClick(-2);
            timer.Start();
            try {Dispatcher.PushFrame(wait);} finally {timer.Stop();}
            w.Refresh();
            Require(w.Shown.Stage==Stage.Done && confirmed>0 && w.Shown.Now-confirmed>=60_000_000 &&
                w.Shown.Now-confirmed<80_000_000 && run.Reportable && w.Empty && run.Comparison.Empty &&
                run.Stats.Classes.Sum()>100 && starts==1 && ends==1 && cpu.Cleared && !Vision.Granted,
                "Timed real dispatcher and synthetic CPU");
            w.TestClick(-1);
            Require(w.Ended && w.Shared==null && !Vision.Granted,"No automatic reporting");
            Console.WriteLine("PASS one minute drawing with CPU and locator, no camera or personal data, cleared");
        }
        finally { foreach(var pixels in art) Array.Clear(pixels); }
    }

    internal static void Verify(string evidence)
    {
        Require(PairWindow.Checking && !PairWindow.Claimed && !Vision.Granted &&
            !File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe")),"No physical source");
        try {using var blocked=Vision.Open();throw new InvalidDataException("Read gate");}
        catch(InvalidOperationException) {}
        Audit();
        RecoveryChecks();
        LatePreview();
        Panel(evidence);
        Minute();
    }
}
