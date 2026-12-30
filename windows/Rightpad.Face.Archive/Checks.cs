using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;
using Rightpad.Face.Portable;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.PersonalFit.Checks;

namespace Rightpad.Face.PersonalFit;

internal static class Host
{
    internal static bool Claimed=>false;
}

internal static class Live
{
    [STAThread]
    private static int Main(string[] args)
    {
        if(args is not ["--verify" or "--cold"] ||
            Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
            !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")))return 64;
        try
        {
            RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Run(args[0]=="--cold");
            app.Shutdown();
            return 0;
        }
        catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}

internal static class Checks
{
    private static readonly string Root=Directory.GetParent(Path.TrimEndingDirectorySeparator(
        AppContext.BaseDirectory))!.Parent!.FullName;
    private static LocalStore Store(string name)=>LocalStore.Generated(Path.Combine(Root,"scratch","copies",name));
    internal static long Clock=1_000_000;
    private static volatile LiveSource? active;
    private static readonly byte[] raster=new byte[EyeCrop.Bytes];
    private static readonly float[] pair=new float[EyeCrop.Pair];
    private static long serial;
    private static void Expect(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException(message);
    }
    internal static async Task Capture(LiveSource source,bool lighting,CancellationToken stop)
    {
        Expect(active==null && !Host.Claimed,"Generated source only");
        active=source;
        try{ await Task.Delay(Timeout.Infinite,stop); }
        catch(OperationCanceledException)when(stop.IsCancellationRequested){}
        finally{active=null;}
    }
    private static void WaitFor(LessonWindow page,Func<bool> ready)
    {
        var t=Stopwatch.StartNew();
        while(!ready() && t.ElapsedMilliseconds<60000)
        {
            Thread.Sleep(5);
            page.Refresh();
            if(page.Page==Lesson.Failed || page.SavePage==LessonWindow.SaveStep.Failed)throw new InvalidDataException("UI "+page.ActionText.Text);
        }
        Expect(ready(),"Timed out "+page.Page);
    }
    private static void WaitClick(LessonWindow page,bool second=false)
    {
        for(int i=0;i<6;i++) {Clock+=100000;page.Refresh();}
        if(second)page.OtherFixture();else page.Click();
    }

    private static void Shot(LessonWindow w,string leaf)=>Shot(w,w.Board,leaf);
    private static void Shot(Window w,Grid board,string leaf)
    {
        Expect(!w.IsLoaded && PresentationSource.FromVisual(board)==null,"Detached render only");
        board.Measure(new Size(1040,700));
        board.Arrange(new Rect(0,0,1040,700));
        board.UpdateLayout();
        void Visit(DependencyObject obj)
        {
            if(obj is UIElement element && element.Visibility!=Visibility.Visible)return;
            if(obj is Button or TextBlock)
            {
                var e=(FrameworkElement)obj;
                var p=e.TranslatePoint(new(0,0),board);
                Expect(p.X>=0 && p.Y>=0 && p.X+e.ActualWidth<=1040 && p.Y+e.ActualHeight<=700,"Outside "+leaf);
                if(e is Button b)Expect(b.ActualWidth>=190 && b.ActualHeight>=60,"Button size");
            }
            for(int j=0;j<VisualTreeHelper.GetChildrenCount(obj);j++)Visit(VisualTreeHelper.GetChild(obj,j));
        }
        Visit(board);
        var bitmap=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        bitmap.Render(board);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Open(Path.Combine(Root,"evidence",leaf+".png"),FileMode.CreateNew);
        png.Save(file);
    }

    private static void Draw()
    {
        for(int y=780;y<1370;y++)
        for(int x=1490;x<2400;x++)
        {
            int offset=(y*EyeCrop.RawWidth+x)*4;
            byte level=(byte)(x>1920 ? ((x/17+y/32)%2==0?208:83) : ((x/40+y/21)%2==0?170:48));
            raster[offset]=raster[offset+2]=level;
            raster[offset+1]=(byte)(level/2+25);
            raster[offset+3]=255;
        }
    }
    private static Location Geometry(Ticket key,int frame)
    {
        double x=(frame%6)*.125;
        return new(key,EyeCrop.Angle,false,true,true,
            new(new(1050+x,539.25),new(1120+x,541.5)),new(new(880+x,541),new(950+x,540.25)));
    }
    private static void VarySites()
    {
        using var crop=new RawCrop();
        var restored=new float[EyeCrop.Pair];
        var key=new Ticket(1,1,Clock,1,0);
        var input=new HeldFrame(key,raster,false);
        for(int n=0;n<60;n++)
        {
            double slope=(n%15-7)*.035;
            double x=959.5+(n%5-2)*12.125,y=539.5+(n%4-2)*7.25;
            Corners Eye(double offset,double w)
            {
                Pixel At(double d)=>new(x+d,y+d*slope);
                var a=At(offset-w/2);
                var b=At(offset+w/2);
                return n%2==0?new(a,b):new(b,a);
            }
            var eyes=new Location(key,EyeCrop.Angle,false,true,true,Eye(83.75,52+n%39),Eye(-83.75,85-n%37));
            Expect(EyeCrop.TryPair(input,eyes,Clock,pair),"Tilted reference");
            using var saved=crop.Read(input,eyes,22000,pair);
            saved.ToNetwork(restored);
            Expect(pair.AsSpan().SequenceEqual(restored),"Tilted reconstruction");
        }
        var valid=Geometry(key,0);
        Expect(EyeCrop.TryPair(input,valid,Clock,pair),"Reference for invalid samples");
        foreach(var invalid in new[]{valid with {BothReliable=false},valid with{Key=default},
            valid with{MirroredPreview=true},valid with {Right=valid.Left},
            valid with {Left=new(new(double.NaN,530),new(900,530))}})
        {
            try { using var row=crop.Read(input,invalid,22000,pair); }
            catch(InvalidDataException){continue;}
            throw new InvalidDataException("Accepted invalid gray pair");
        }
        Array.Clear(pair);
        Array.Clear(restored);
        Console.WriteLine("PASS 60 tilted, translated and scaled eye pairs with both corner orders, 5 invalid rejected");
    }
    private static void AssessCues()
    {
        var stats=new Assessment();
        stats.Add(Cue.Watch,"R",1);
        stats.Add(Cue.Blink,"L",0);
        stats.Add(Cue.HoldLeft,"LL",0);
        stats.Add(Cue.HoldRight,"",0);
        stats.Add(Cue.LL,"LR",0);
        stats.Add(Cue.RR,"RR",0);
        stats.Add(Cue.LR,"L",0);
        stats.Add(Cue.RL,"LR",0);
        var review=stats.Report(Guid.NewGuid(),[]);
        Expect(review.Left==new SideResults(5,2,0,2,1) && review.Right==new SideResults(5,2,1,1,1) &&
            review is {Unexpected:3,Repeated:1,BrokenHolds:1,Feedback:null,Accepted:null},"Cue accounting");
        Console.WriteLine("PASS watch, blink, missed hold, repeated hold, mixed and ambiguous cues");
    }
    private static long Relative(int i)=>22000L+45000L*i+(i%5)*313;
    private static void Send(int frame,long now,bool lose=false)
    {
        Clock=now;
        var key=new Ticket(1,++serial,now,serial,(int)(serial%3));
        var location=Geometry(key,frame);
        var source=active!;
        if(lose){ source.Receive(key,default,default);return; }
        Expect(source.Crop(new HeldFrame(key,raster,false),new Mesh(location,null),pair,out var final),"4K crop");
        source.Receive(key,final,pair);
        Array.Clear(pair);
    }
    private static void Start(LessonWindow w,bool shot)
    {
        w.Click();
        Expect(w.Page==Lesson.Welcome,"Reject immediate activation");
        if(shot){Clock+=550000;w.Refresh();Shot(w,"01-welcome");w.Click();}
        else WaitClick(w);
        WaitFor(w,()=>active!=null);
        for(int i=0;i<28;i++){Send(i,Clock+25000);w.Refresh();}
        Expect(w.Page==Lesson.Preview && w.MainButton.IsEnabled,"Stable preview");
        if(shot)Shot(w,"02-preview");
        w.Click();
        for(int i=0;i<25;i++){Clock+=100000;w.Refresh();}
        WaitFor(w,()=>active?.Attached==true);
        Expect(w.Page==Lesson.Demo,"Demonstration");
    }
    private static void Record(LessonWindow w,bool all)
    {
        long begin=Clock;
        for(int g=0;g<24;g++)
        for(int i=0;i<80;i++)
        {
            if(!all && g is not (0 or 16))
            {
                if(i%5==0){Clock=begin+g*Recorder.Span+Relative(i);w.Refresh();}
                continue;
            }
            Send(i,begin+g*Recorder.Span+Relative(i),all && g==5 && i==25);
            w.Refresh();
            if(all && g==19 && i==34)Shot(w,"03-independent");
        }
        Clock=begin+Recorder.Duration+135000;
        w.Refresh();
        WaitFor(w,()=>w.Page==Lesson.Ready);
        Expect(w.Clean && active==null,"Source released before approval");
    }

    private static void StopCases()
    {
        var empty=Store("declined");
        foreach(var mode in new[]{"early","confirm","expired"})
        {
            using var session=new CaptureScope(empty);
            using(var w=new LessonWindow(session))
            {
                Start(w,false);
                if(mode!="early")
                {
                    Record(w,false);
                    Expect(!session.CanReview,"Missing model is not fatal");
                    WaitClick(w);
                    Expect(w.SavePage==LessonWindow.SaveStep.Confirm,"No automatic approval");
                    if(mode=="expired"){Clock+=121000000;w.Refresh();}
                }
                if(mode!="expired")w.Abort();
                WaitFor(w,()=>w.Ended);
                Expect(!w.Shared && w.Clean && !session.Saved && !Directory.Exists(empty.Root),"Decline wrote data");
            }
            session.Dispose();
            Expect(session.Empty,"Clear on abort");
        }
        Console.WriteLine("PASS early abort, cancellation at confirmation, inactivity, absent model, no disk writes");
    }

    private static void SaveCases(LocalStore store)
    {
        using(var scope=new CaptureScope(store))
        using(var w=new LessonWindow(scope))
        {
            Start(w,true);
            Record(w,true);
            Expect(scope.FitCount==15 && scope.CheckCount==8 && scope.CanReview &&
                store.Sessions().Length==0,"Only good clips, no advance write");
            Clock+=550000;w.Refresh();
            Shot(w,"04-offer");
            w.OtherFixture();
            Expect(w.SavePage==LessonWindow.SaveStep.Confirm && w.ActionText.Text=="仅保留示范","Only lesson");
            w.Click();
            Expect(!scope.Saved,"No duplicate press");
            WaitClick(w,true);
            WaitClick(w);
            Clock+=550000;w.Refresh();
            Shot(w,"05-confirm");
            w.Click();
            WaitFor(w,()=>w.SavePage==LessonWindow.SaveStep.Done);
            Expect(scope.Saved && scope.Assessed && scope.Empty && !w.Shared,"Explicit save without share");
            Clock+=550000;w.Refresh();
            Shot(w,"06-done");
            w.Click();
            Expect(w.Shared && w.Ended && w.Clean,"Share gesture");
        }

        var only=Store("only");
        using var single=new CaptureScope(only);
        using var other=new LessonWindow(single);
        Start(other,false);
        Record(other,false);
        WaitClick(other,true);
        WaitClick(other);
        WaitFor(other,()=>other.SavePage==LessonWindow.SaveStep.Done);
        other.Abort();
        Expect(other.Ended && !other.Shared && single.Empty && single.Saved && !single.Assessed &&
            only.Sessions().Length==1 && only.Reviews().Length==0,"Samples only without share");
        Console.WriteLine("PASS original r4 preview and 3 rounds, 1 invalid omitted, 15 train and 8 check, six detached panels");
        Console.WriteLine("PASS separate consent for samples, report and return; repeated press rejected");
    }

    // Construct a separately selected version with the same metadata contract
    // as Keep. Only the current pointer and the pair travel to the cold run.
    private static void PrepareOnset(LocalStore store)
    {
        using var current=store.OpenCurrent(Family.Tcn);
        string family=Path.Combine(store.Root,"models","tcn");
        string selected=Path.Combine(family,"current.json");
        byte[] original=File.ReadAllBytes(selected);
        bool refused=false;
        try { using var wrong=new Trial(store,true); }
        catch(InvalidDataException){refused=true;}
        Expect(refused && active==null && original.AsSpan().SequenceEqual(File.ReadAllBytes(selected)),
            "Reject original TCN before preview");
        var bytes=File.ReadAllBytes(Path.Combine(family,current.Info.Id.ToString("N"),"weights.rpm"));
        Guid next;
        try
        {
            next=store.SaveCheckedTcn(bytes,new DateTime(2025,6,2,0,0,0,DateTimeKind.Utc),current.Info.Id,
                [store.Sessions().Single()],Trial.OnsetPurpose,true);
        }
        finally { Array.Clear(bytes); }
        store.PreviewChange(Family.Tcn,next).Confirm();
        try
        {
            string dest=Path.Combine(Store("onset").Root,"models","tcn");
            string key=next.ToString("N");
            Directory.CreateDirectory(Path.Combine(dest,key));
            File.Copy(selected,Path.Combine(dest,"current.json"));
            foreach(string file in new[]{"model.json","weights.rpm"})
                File.Copy(Path.Combine(family,key,file),Path.Combine(dest,key,file));
        }
        finally {store.PreviewChange(Family.Tcn,current.Info.Id).Confirm();}
        Expect(original.AsSpan().SequenceEqual(File.ReadAllBytes(selected)),"Original generated selection");
        Console.WriteLine("PASS original TCN rejected before preview; generated onset current-only pair prepared for a new process");
    }

    private static void LampCases(LocalStore store,bool onset=false)
    {
        var before=store.InspectAll();
        try{using var bad=new Trial(Store("declined"));throw new InvalidOperationException("Missing TCN accepted");}
        catch(DirectoryNotFoundException){}
        foreach(var mode in new[]{"close","cancel","return"})
        {
            using var trial=new Trial(store,onset);
            using var copy=store.OpenCurrent(Family.Tcn);
            var input=new LiveSource(true);
            var w=FitWindow.OpenPortable(trial,input);
            void Wait(Func<bool> done)
            {
                var timer=Stopwatch.StartNew();
                while(!done() && timer.ElapsedMilliseconds<5000)
                {
                    Thread.Sleep(5);
                    w.Refresh();
                }
                Expect(done(),"Lamp timeout "+trial.Page);
            }
            try
            {
                Expect(trial.Loaded && trial.Current?.Id==copy.Info.Id && trial.Saved==null && active==null &&
                    trial.OnsetOnly==onset && w.Tagline.Text.Contains("轻闭方案 B")==onset,"Portable version");
                Clock+=600000;w.Refresh();
                if(mode=="close")
                {
                    Shot(w,w.Board,onset?"11-onset-loaded":"07-loaded");
                    w.RequestClose();
                    Expect(w.Ended && w.Empty && w.Shared==null && trial.Clean && active==null,"Close before preview");
                    continue;
                }
                w.Click(w.MainButton,true);
                Expect(trial.Page==Step.Ready,"Stale primary press");
                w.Click(w.MainButton);
                Wait(()=>active==input && input.Attached);
                for(int i=0;i<28;i++){Send(i,Clock+25000);w.Refresh();}
                Expect(trial.Page==Step.Preview && w.MainButton.IsEnabled,"Lamps preview stable");
                w.Click(w.MainButton);
                Expect(trial.Page==Step.Lights,"Confirm preview");
                for(int i=0;i<80;i++)
                {
                    Clock+=25000;
                    var key=new Ticket(1,++serial,Clock,serial,(int)(serial%3));
                    for(int j=0;j<pair.Length;j++)pair[j]=((i+j)%19-9)*.125f;
                    pair[0]=i is >=12 and <22 ? 1:-1;
                    pair[EyeCrop.Size]=i is >=42 and <53 ? 1:-1;
                    var expected=copy.Replay(pair,Clock);
                    input.Receive(key,Geometry(key,i),pair);
                    Array.Clear(pair);
                    w.Refresh();
                    Expect(w.LeftTile.Lit==(expected.Light==1) && w.RightTile.Lit==(expected.Light==2),"Lamp or orientation mismatch");
                    if(mode=="cancel" && i==19)
                    {
                        Expect(w.LeftTile.Lit,"Interrupt an active light");
                        w.RequestClose();
                        Wait(()=>w.Ended);
                        Expect(w.Shared==null && trial.Clean && input.Empty && w.Empty,"Loss cleanup");
                        break;
                    }
                    if(i==19)Shot(w,w.Board,onset?"12-onset-left":"08-left");
                    if(i==49)Shot(w,w.Board,onset?"13-onset-right":"09-right");
                }
                if(mode=="cancel")continue;
                w.Click(w.MainButton);
                for(int i=0;i<6;i++){Clock+=100000;w.Refresh();}
                Wait(()=>trial.Page==Step.Done);
                Expect(w.Shared==null && trial.Saved==null && trial.Clean && w.Empty && input.Empty && active==null,"No echo, storage or source");
                Clock+=550000;w.Refresh();Shot(w,w.Board,onset?"14-onset-finished":"10-finished");
                w.Click(w.MainButton);
                Expect(w.Ended && w.Shared is {Left:1,Right:1,Frames:80,Losses:0,Checked:0,Matched:0},"Share only on click");
            }
            finally{w.Release();}
        }
        Expect(store.InspectAll()==before,"Lamps changed the store");
        if(onset)Expect(before is {TcnVersions:1,LegacyVersions:0,Lessons:0,Evaluations:0,TcnSelected:true} &&
            Directory.EnumerateFiles(store.Root,"*",SearchOption.AllDirectories).Count()==3,"Only a saved pair");
        Console.WriteLine("PASS model-only TCN, close before preview, stop during left, 80 matched r4 frames, L=1 R=1, no writes");
    }
    private static void Cold(LocalStore store)
    {
        var inventory=store.InspectAll();
        Expect(inventory is {TrainClips:15,IndependentClips:8,MissingReferences:0,Evaluations:1},"Inventory");
        var lesson=store.Inspect(store.Sessions().Single());
        Expect(lesson.Clips[5].Excluded==Omission.Quality && lesson.Clips[5].Count==0,"No bad frames");
        var frames=Recorder.Plan.Select(_=>new List<EyeFrame>()).ToArray();
        int total=0;
        var restored=new float[EyeCrop.Pair];
        foreach(var p in Recorder.Plan)
        {
            if(p.Group==5)continue;
            var group=store.LoadClip(lesson.Id,p.Group,p.Check?Partition.Independent:Partition.Train);
            Expect(group.Length==80,"Frame count");
            for(int i=0;i<80;i++)
            {
                var key=new Ticket(1,i+1,Relative(i),i+1,0);
                Expect(EyeCrop.TryPair(new HeldFrame(key,raster,false),Geometry(key,i),key.ArrivalUs,pair),"Reference");
                group[i].ToNetwork(restored);
                Expect(group[i].Encoding==Pixels.AlignedGrayFloat && group[i].RelativeUs==Relative(i) &&
                    pair.AsSpan().SequenceEqual(restored),"Reconstruction");
                total++;
            }
            frames[p.Group].AddRange(group);
        }
        var rerun=Assessment.TryRun(store,lesson.Id,frames,default)!;
        var saved=store.ReadReview(store.Reviews().Single());
        Expect(rerun.Version==saved.Version && rerun.Checked.SequenceEqual(saved.Checked) &&
            rerun.Left==saved.Left && rerun.Right==saved.Right && rerun.Unexpected==saved.Unexpected &&
            rerun.Repeated==saved.Repeated && rerun.BrokenHolds==saved.BrokenHolds &&
            saved.Checked.All(x=>x.Group>=16) && saved.Checked.Length==8 && saved.Feedback==null && saved.Accepted==null,"Report");
        foreach(var rows in frames)foreach(var row in rows)row.Dispose();
        Expect(total==1840,"Saved count");
        Console.WriteLine("PASS cold 1840 gray pairs exact at original times, third round CPU reports identical, no feedback inferred");
    }
    internal static void Run(bool cold)
    {
        var store=Store("archive");
        Draw();
        if(cold){Cold(store);LampCases(Store("onset"),true);}
        else {VarySites();AssessCues();StopCases();LampCases(Store("only"));SaveCases(store);PrepareOnset(store);}
        Array.Clear(raster);
        Array.Clear(pair);
    }
}
