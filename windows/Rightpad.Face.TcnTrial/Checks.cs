using Rightpad.Face.PersonalFit;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;
using Rightpad.Face.GameCheck;
using Rightpad.Face.Demonstration;
using Rightpad.Face.ExposureStudy;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.TcnTrial;

internal static class Checks
{
    private static void Shot(FitWindow w,string file)
    {
        Require(!w.IsLoaded && PresentationSource.FromVisual(w.Board)==null,"Detached render only");
        var b=w.Board;
        b.Measure(new Size(1040,700));
        b.Arrange(new Rect(0,0,1040,700));
        b.UpdateLayout();
        Require(b.ActualWidth==1040 && b.ActualHeight==700 && w.ExitButton.ActualHeight>=80 &&
            (w.MainButton.Visibility==Visibility.Collapsed ||
             w.MainButton.ActualWidth>=360 && w.MainButton.ActualHeight>=80) &&
            w.SecondButton.Visibility!=Visibility.Visible,"Original geometry");
        foreach(var label in new[]{w.Privacy,w.Tagline,w.Headline,w.Hint,w.Badge,w.Note,w.ActionText,w.Detail})
            if(label.IsVisible || label.ActualWidth>0)
                Require(label.TranslatePoint(new Point(label.ActualWidth,0),b).X<=1000,"Text overrun "+label.Text);
        var bitmap=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        bitmap.Render(b);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Open(file+".png",FileMode.CreateNew);
        encoder.Save(output);
    }


    private static void WithLocator()
    {
        byte[] drawing=DrawnFace.Create(PairWindow.Scratch,0);
        Task Capture(Trial run,bool second,CancellationToken stop)=>Source.Stream(run,second,async (bridge,ct)=>
        {
            while(!ct.IsCancellationRequested)
            {
                long now=Stopwatch.GetTimestamp(),id=bridge.Slots.Published+1;
                var packet=Readings.Pack(new(60,id,Time.Us(now)),new FrameInfo(new(3840,2160,60,1,"NV12"),id,default));
                bridge.Slots.PublishFixture(drawing,now,slot=>bridge.Slots.Metadata(slot,id,now,id,packet,null));
                await Task.Delay(16);
            }
        },stop);
        using var trial=new Trial(Capture,_=>new(.95,.03,.02,.95));
        var w=new FitWindow(trial);
        w.Press();
        var wait=Stopwatch.StartNew();
        while(!w.Shown.Stable && wait.ElapsedMilliseconds<18000 && w.Shown.Page!=Page.Fault)
        {Thread.Sleep(25);w.Refresh();}
        bool steady=w.Shown.Stable;
        w.LoseFocus();
        while(!trial.Settled && wait.ElapsedMilliseconds<30000){Thread.Sleep(20);w.Refresh();}
        w.Refresh();
        Array.Clear(drawing);
        Require(steady && w.Ended && w.Empty && w.Shared==null && trial.Empty,"4K locator and focus stop");
        Console.WriteLine("PASS generated UHD, locator, alignment, preview, focus cancellation");
    }

    private static void Rehearse(string log,int expectedReason,bool weak=false)
    {
        bool empty=expectedReason!=0;
        int pass=0;
        long t=1_000_000,n=0;
        async Task Feed(Trial _,bool second,CancellationToken ct)
        {
            Interlocked.Increment(ref pass);
            try{await Task.Delay(Timeout.Infinite,ct);}catch(OperationCanceledException)when(ct.IsCancellationRequested){}
        }
        int references=0;
        using var run=new Trial(Feed,_=>{references++;return new(.98,.01,.01,.98);},()=>Interlocked.Read(ref t));
        var w=new FitWindow(run);
        void Save(string name){if(!empty && !weak)Shot(w,Path.Combine(log,name));}
        void Wait(Func<bool> ok,string msg)
        {
            var watch=Stopwatch.StartNew();
            while(!ok() && w.Shown.Page!=Page.Fault && watch.ElapsedMilliseconds<135000)
            {
                Thread.Sleep(15);
                w.Refresh();
            }
            Require(ok(),msg+" "+w.Shown.Page);
        }
        var file=Path.Combine(AppContext.BaseDirectory,"drawings.bin");
        var bytes=File.ReadAllBytes(file);
        Require(bytes.Length==24*144*8192,"Procedural source only");
        var pair=new float[EyeCrop.Pair];
        void Send(long when,int group,int i)
        {
            t=when;
            var data=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,short>(
                bytes.AsSpan((group*144+i)*8192,8192));
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                int at=y*256+x*2;
                pair[at]=pair[at+1]=pair[at+128]=pair[at+129]=data[y*64+x]/8192f;
            }
            var key=new Ticket(1,++n,t,n,(int)(n%3));
            var site=new Location(key,EyeCrop.Angle,false,true,true,new(new(1050,540),new(1120,540)),
                new(new(880,540),new(950,540)));
            run.Receive(key,site,pair);
            w.Refresh();
        }
        void Preview()
        {
            for(int j=0;j<14;j++)Send(t+25000,0,j);
            Require(w.Shown.Stable,"Stable pair");
        }
        Save("01-open");
        w.Press();
        Wait(()=>Volatile.Read(ref pass)==1,"Preview stream");
        Preview();
        Save("02-preview");
        var previous=w.Shown;
        w.Press();
        w.Press(down:previous);
        Require(w.Shown.Page==Page.Prepare && w.Empty && references==0,"No preview carry");
        for(int i=0;i<25;i++){t+=100000;w.Refresh();}
        long start=t;
        Require(w.Shown.Page==Page.Demo,"Prompt countdown");
        for(int g=0;g<24;g++)
        for(int j=0;j<144;j++)
        {
            // Include an irregularly paced rest clip. In the weak case
            // use moving gaze, no identifiable blinks or LR examples in
            // training. The withheld blink and both orders stay intact.
            if(g==0 && j%7==3)continue;
            bool blank=expectedReason==1 || g<16 && (expectedReason==2 && Recorder.Plan[g].Cue==Cue.Blink ||
                weak && Recorder.Plan[g].Cue==Cue.LR);
            int group=weak && g==3 ? 0 : weak && g==10 ? 15 : g;
            Send(start+g*Recorder.Span+12500+j*25000,blank?0:group,blank?0:j);
            if(j==39 && g==1)Save("03-hold");
            if(j==39 && g==7)Save("04-alternate");
        }
        t+=150000;
        w.Refresh();
        Require(references==0,"No old B during teaching");
        Wait(()=>w.Shown.Page==Page.Train,"Training start");
        Save("05-teach");
        Wait(()=>w.Shown.Page is Page.Check or Page.Done,"Learning");
        if(!empty)
        {
            Require(w.Shown.Page==Page.Check && run.Review.Reason==0 && references==8*144 &&
                run.Review.Accepted.Take(4).SequenceEqual(new[]{2,weak?2:1,2,2}) &&
                run.Review.Weak==(weak?2:0) && (!weak || run.Review.Accepted[(int)Cue.LR]==0) &&
                run.Review.NewClean>=6 && run.Review.New[0]==1 && run.Review.New[1]==1,
                $"Held-out check {references} {run.Review.Note}");
            Preview();
            Save("06-confirm");
            w.Press();
            Require(w.Shown.Page==Page.Lights && w.Empty,"Free lighting");
            bool left=false,right=false;
            for(int j=0;j<144;j++)
            {
                Send(t+25000,21,j);
                if(j==18)Save("07-rest");
                if(!left && w.LeftTile.Lit){Save("08-left");left=true;}
                if(!right && w.RightTile.Lit){Save("09-right");right=true;}
            }
            Require(left && right && references==9*144,"Same frames free lights");
            w.Press();
            t+=250000;w.Refresh();t+=300000;w.Refresh();
            Wait(()=>w.Shown.Page==Page.Done,"Clean finish");
            Require(run.Left==1 && run.Right==1 && run.OldRight==0 && run.OldLeft==0,"Independent old lane");
        }
        else
        {
            Require(pass==1 && w.Shown.Page==Page.Done && references==0 && run.Review.Reason==expectedReason,"Insufficient");
            if(expectedReason==2)Require(run.Review.Accepted.Take(4).SequenceEqual(new[]{2,0,2,2}) &&
                run.Review.Insight.Contains("眨眼") && run.Review.CheckClips==8 &&
                run.Review.OldClean==0 && run.Review.NewClean==0,"Negative control gate");
        }
        Wait(()=>run.Settled,"Reaped");
        t+=550000;w.Refresh();
        Save("10-result");
        Require(w.Empty && run.Empty && w.Shared==null && w.Shown.Ready,"No automatic share");
        w.Press(down:previous);
        Require(w.Shared==null,"Old click");
        if(empty)Shot(w,Path.Combine(log,expectedReason==1?"11-short":"12-blink"));
        if(weak)Shot(w,Path.Combine(log,"13-whole"));
        w.Press();
        Require(w.Ended && w.Shared!=null && w.Shared.StartsWith(empty?"TCN0 ":"TCN1 ") &&
            run.Take(w.Shown)==null,"One opt-in");
        Console.WriteLine("DRAWN "+w.Shared);
        if(weak)Console.WriteLine("PASS whole control training, missing LR, independent blink and watch");
        Array.Clear(pair);
        Array.Clear(bytes);
        Console.WriteLine(empty?"PASS insufficient, no second stream or reference":"PASS guided, isolated training, held-out, paired CPU trial, opt-in only");
    }

    internal static void Verify(string log)
    {
        Require(!PairWindow.Claimed && PairWindow.Checking && !Vision.Granted,"Offline only");
        WithLocator();
        Rehearse(log,0);
        Rehearse(log,1);
        Rehearse(log,2);
        Rehearse(log,0,true);
        Require(!Vision.Granted && !PairWindow.Training,"Closed gates");
    }
}
