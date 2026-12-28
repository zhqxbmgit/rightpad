using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Rightpad.FingerStudy.Tests;

internal static partial class Program
{
    private static void TestPersonalStick()
    {
        var profile = PersonalStick.V1;
        double[] radii = [10,10,7,4,9,10,7,5.5];
        Check(profile.Map(0,0) == default && profile.Map(-.01,0).X < 0,
            "personal neutral center and tiny input without dead zone");
        for (int i=0; i<8; i++)
        {
            double a = i*Math.PI/4;
            double r = radii[i], next = radii[(i+1)%8];
            Check(Math.Abs(profile.FullTravel(a)-r)<1e-12 &&
                Math.Abs(profile.FullTravel(a-1e-6)-r)<1e-9 &&
                Math.Abs(profile.FullTravel(a+1e-6)-r)<1e-9 &&
                Math.Abs(profile.FullTravel(a+Math.PI/8)-(r+next)*.5)<1e-12,
                "personal calibrated radius, smooth joins and midpoint "+i);
            double previous = r;
            for (int j=0; j<=450; j++)
            {
                double angle = a+j*Math.PI/1800;
                double full = profile.FullTravel(angle);
                if (full>Math.Max(r,next)+1e-12 || full<Math.Min(r,next)-1e-12 ||
                    (full-previous)*(next-r)<-1e-12)
                    throw new Exception("profile overshoot or reversal");
                previous = full;
                foreach (double fraction in new[]{.001,.2,.5,.8,1,1.8})
                {
                    var result = profile.Map(Math.Cos(angle)*fraction*full,Math.Sin(angle)*fraction*full);
                    double size = Math.Min(fraction,1);
                    if (!(result.Distance(new(size*Math.Cos(angle),size*Math.Sin(angle)))<1e-12))
                        throw new Exception("incorrect direction or travel");
                }
            }
        }
        Check(true,"3600 angular intervals, linear travel at six amplitudes and radial limit");
        var route = PersonalStick.Route;
        Check(route.Length==24 && route.Chunk(8).All(b=>b.Select(x=>x.Direction).Distinct().Count()==8)
            && route.GroupBy(x=>x.Direction).All(g=>g.Select(x=>x.Percent).Order().SequenceEqual(new[]{20,50,80})),
            "every direction once per group and all three independent levels");
        var second = PersonalStick.RouteB;
        Check(second.Length==route.Length && second.ToHashSet().SetEquals(route) &&
            second.Chunk(8).All(b=>b.Select(x=>x.Direction).Distinct().Count()==8),
            "alternate order has identical targets and eight directions per group");
        for (int i=0;i<second.Length;i++)
        {
            int old = Array.IndexOf(route,second[i]);
            var a = new StickRun(Display,old+1,true,StickLayout.Personal);
            var b = new StickRun(Display,i+1,true,StickLayout.PersonalB);
            a.Show(0);
            b.Show(0);
            Check(i/8!=old/8 && i%8!=old%8 && route[i].Direction!=second[i].Direction &&
                a.Goal==b.Goal && a.Percent.SequenceEqual(b.Percent) && a.Direction==b.Direction,
                "same goal, different block and slot "+(i+1));
        }

        var practice = new StickPractice(Display);
        practice.Receive(Finger(0,ActionKind.Down));
        practice.Receive(Finger(10,ActionKind.Move,500));
        Check(practice.Current==new StickPoint(.5,0) && practice.Offset(510)==(-40,0)
            && practice.Offset(1010)==(-80,0),"free practice keeps moving at constant speed without MOVE");
        practice.Receive(Finger(1010,ActionKind.Move,-450));
        Check(practice.Current==new StickPoint(-.5,0) && practice.Offset(1510)==(-40,0),
            "reversal is immediate, integrates previous direction up to the change");
        practice.Receive(Finger(1510,ActionKind.Move,0,350));
        practice.Receive(Finger(2010,ActionKind.Up,0,350));
        Check(!practice.Down && practice.Current==default && practice.Offset(12010)==(-40,40),
            "up freezes camera in place without inertia");
        practice.Receive(Finger(12011,ActionKind.Down,700,-1800));
        practice.Receive(Finger(12012,ActionKind.Move,420,-1520));
        Check(Math.Abs(practice.Current.Radius-double.Hypot(2.8,2.8)/4)<1e-12 &&
            practice.Current.X<0 && practice.Current.Y>0 && practice.FullPx==4,
            "new origin, actual diagonal sets gain independently of any prompt");
        Reject(()=>practice.Receive(Finger(12013,ActionKind.Down)),"practice duplicate contact rejected");
        Reject(()=>practice.Receive(Finger(12000,ActionKind.Move)),"practice late contact rejected");
        Reject(()=>practice.Receive(Finger(12014,ActionKind.Move,-80000)),"practice outside screen rejected");

        StickRun Start()
        {
            var run = new StickRun(Display,2,true,StickLayout.Personal);
            run.Show(0);
            run.Receive(Finger(0,ActionKind.Down));
            return run;
        }
        var early = Start();
        early.Receive(Finger(10,ActionKind.Move,0,350));
        Check(early.Current==new StickPoint(0,.5),"off-axis sample uses actual vertical travel, not target travel");
        early.Receive(Finger(20,ActionKind.Up));
        Check(early.Finish() is { Source:"synthetic-stick-personal-v1",FullPx:4, Complete:false,
            Personal:{StayedInside:null,MeanPercent:null,Output.Length:3} } && early.Current==default,
            "early release stays incomplete with original reports and no invented averages");
        var drift = Start();
        drift.Receive(Finger(10,ActionKind.Move,-56,56));
        drift.Tick(10); drift.Tick(190);
        for(int t=290;t<=2190;t+=100)
        {
            if(t==690) drift.Receive(Finger(650,ActionKind.Move,-160,160));
            if(t==790) drift.Receive(Finger(750,ActionKind.Move,-56,56));
            drift.Tick(t);
        }
        drift.Receive(Finger(2200,ActionKind.Move,0,350));
        drift.Receive(Finger(2210,ActionKind.Up));
        var observed = drift.Finish();
        double mean = Math.Sqrt(2)*(.95*56+.05*160)/4;
        Check(observed.Complete && observed.Personal is { StayedInside:false,ExitAfterCue:true } stats &&
            Math.Abs(stats.MeanPercent!.Value-mean)<1e-10 && stats.MaxDriftPercent>35 &&
            stats.Output[^1]==default,"actual time-weighted hold, brief exit and post-cue release are distinct");
        var release = Start();
        release.Receive(Finger(10,ActionKind.Move,-56,56));
        for(int t=10;t<=2210;t+=100) release.Tick(t);
        release.Receive(Finger(2300,ActionKind.Move,0,350));
        release.Receive(Finger(2310,ActionKind.Up));
        Check(release.Finish().Personal is { StayedInside:true,MaxDriftPercent:0,ExitAfterCue:true },
            "post-cue departure does not contaminate a quiet hold");
        var timeout = Start();
        for(int t=100;t<=8000;t+=100) timeout.Tick(t);
        timeout.Receive(Finger(8010,ActionKind.Up));
        Check(timeout.TimedOut && timeout.Finish().Personal?.StayedInside==null,"unreached target has no hold result");
    }

    private static async Task PersonalIntegration(StickLayout layout = StickLayout.Personal)
    {
        bool v2a = layout is StickLayout.PersonalV2A or StickLayout.PersonalV2AOrderA;
        bool orderB = layout is StickLayout.PersonalV2A or StickLayout.PersonalB;
        var route = orderB ? PersonalStick.RouteB : PersonalStick.Route;
        string prefix = v2a ? (orderB ? "personal-v2a" : "personal-v2a-order-a") : orderB ? "personal-b" : "personal";
        var root = Path.Combine(output,"fake-"+prefix);
        Fake input = new();
        var page = new StickView(root,()=>input,true,layout);
        Draw(page,prefix+"-home");
        Check(page.Title.Text.Contains("V2-A")==v2a && page.Header.Text.Contains("顺序 B")==orderB &&
            page.Header.Text.Contains("顺序 A")== (v2a && !orderB),
            "entry identifies curve and measurement order "+prefix);
        Check(page.Practice.Visibility==Visibility.Visible && page.Start.Content.Equals("分档测量") &&
            input.Send==null && !Directory.Exists(root),"personal start screen does not open the reader");

        async Task Tick(double dt)
        {
            input.Now += dt;
            await page.Sample();
        }
        async Task Send(ActionKind action,int x=0,int y=0)
        {
            input.Now += 10;
            input.Send!(Finger(input.Now,action,x,y));
            await Dispatcher.Yield(DispatcherPriority.Background);
            await Tick(5);
        }
        async Task<Task> Begin(bool practice=false)
        {
            input = new Fake();
            Task task = page.Run(practice);
            await Until(()=>input.Send!=null);
            await Tick(1200);
            return task;
        }
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Task session = await Begin(true);
        Check(page.Preview.Visibility==Visibility.Visible && page.Target.Visibility==Visibility.Collapsed &&
            page.Skip.Visibility==Visibility.Collapsed && page.Pause.Content.Equals("结束练习"),
            "free practice shows only stick, camera and exit");
        await Send(ActionKind.Down);
        await Send(ActionKind.Move,-140,140);
        await Tick(125);
        Draw(page,prefix+"-practice");
        Check(page.GridShift.X>0 && page.GridShift.Y>0 && page.Arm.X2<240 && page.Arm.Y2<240 &&
            page.Travel.Text.Contains("4.00"),"left-up moves the scene opposite the stick");
        double before = page.GridShift.X;
        await Tick(17);
        await Tick(34);
        double component = v2a ? 1.30*.35-.18/Math.Sqrt(2) : .35;
        Check(Math.Abs(page.GridShift.X-before-component*StickPractice.UnitsPerSecond*.051)<1e-10,
            "uneven paint intervals and no MOVE keep the preview speed time-based");
        await Send(ActionKind.Up);
        var stopped = (page.GridShift.X,page.GridShift.Y);
        await Tick(1000);
        Check(page.Arm.X2==240 && page.Arm.Y2==240 && stopped==(page.GridShift.X,page.GridShift.Y),
            "preview stops and holds on release");
        await Send(ActionKind.Down,390,810);
        await Send(ActionKind.Move,890,810);
        Check(Math.Abs(page.Arm.X2-(240+218*(v2a ? .47 : .50)))<1e-10 && page.Arm.Y2==240,
            "new practice contact resets center at new location");
        Click(page.Pause);
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && page.Arm.X2==240 && page.Start.Content.Equals("分档测量")
            && !Directory.Exists(root),"end practice closes reader, resets and writes nothing");
        session = await Begin(true);
        await Send(ActionKind.Down);
        input.Disconnected.TrySetException(new IOException("小米断开"));
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && page.Message.Text.Contains("断开") && !Directory.Exists(root),
            "practice disconnect returns to home");
        session = await Begin(true);
        await Send(ActionKind.Down);
        await Send(ActionKind.Move,0,350);
        await Tick(301);
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && page.Message.Text.Contains("画面更新中断") && page.Arm.Y2==240
            && !Directory.Exists(root),"practice stops on a long frame stall without a catch-up jump");
        session = await Begin();
        await Send(ActionKind.Down);
        input.InForeground = false;
        await Send(ActionKind.Up);
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && !Directory.Exists(root),"personal foreground loss prevents write");
        session = await Begin();
        for(int i=1;i<=24;i++)
        {
            var (direction,pct) = route[i-1];
            var angle = Plan.For(direction).TargetDegrees!.Value * Math.PI/180;
            var full = PersonalStick.V1.FullTravel(direction);
            double top = Canvas.GetTop(page.Target), cue = Canvas.GetTop(page.Cue);
            Check(page.Field.Visibility==Visibility.Visible && page.Measurement.Visibility==Visibility.Visible &&
                page.Target.Visibility==Visibility.Visible && page.Status.Text.Contains($"第 {i} 项") &&
                page.Amount.Text.Contains($"目标   {pct}%") && page.Step.Text.Contains(Plan.For(direction).Name) &&
                (top+page.Target.Height<cue || top>cue+page.Cue.Height),
                "single guided target, unobscured cue and right direction "+i);
            if(i==(orderB ? 1 : 2)) Draw(page,prefix+"-small");
            if(i==(orderB ? 9 : 8)) Draw(page,prefix+"-up");
            await Send(ActionKind.Down);
            await Send(ActionKind.Move,(int)Math.Round(full*pct*Math.Cos(angle)),
                (int)Math.Round(full*pct*Math.Sin(angle)));
            for(int j=0;j<22;j++)
            {
                await Tick(100);
                if(i==(orderB ? 15 : 22) && j==10) Draw(page,prefix+"-hold");
            }
            Check(page.CueText.Text=="可以抬手","personal no-MOVE hold "+i);
            await Send(ActionKind.Up);
            if (i==2)
            {
                page.Stop("窗口失去焦点");
                await session.WaitAsync(TimeSpan.FromSeconds(2));
                session = await Begin(true);
                await Send(ActionKind.Down);
                await Send(ActionKind.Up);
                Click(page.Pause);
                await session.WaitAsync(TimeSpan.FromSeconds(2));
                Check(page.Detail.Text.Contains("第 3 项") && page.Start.Content.Equals("继续测量"),
                    "practice between guided attempts preserves progress");
                session = await Begin();
            }
            else if(i==8 || i==16)
            {
                await Tick(1200);
                Check(page.Title.Text.Contains("休息") && page.Field.Visibility==Visibility.Collapsed,"group break "+i);
                await Tick(1900);
            }
            else if(i<24) await Tick(1100);
        }
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Draw(page,prefix+"-done");
        var files = Directory.GetFiles(root,"*.json",SearchOption.AllDirectories);
        Check(files.Length==24 && input.Closed && page.Detail.Text.Contains("全程留在圈内 24 项"),
            "all 24 saved and inside throughout");
        foreach(string file in files)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var data = doc.RootElement;
            var personal = data.GetProperty("Personal");
            var mapped = personal.GetProperty("Output");
            var n = data.GetProperty("Number").GetInt32();
            var (dir,level) = route[n-1];
            // Same simulated finger positions as V1. Only the response changes.
            int expected = v2a ? level switch {20 => 17, 50 => 47, _ => level} : level;
            var profile = personal.GetProperty("Profile");
            Check(profile.GetProperty("Mapping").GetString()=="angular-smoothstep-v1" &&
                (v2a ? profile.GetProperty("Response").GetString()=="v2a" : !profile.TryGetProperty("Response",out _)),
                "saved angular and radial mapping identity "+prefix+" "+n);
            Check(data.GetProperty("Source").GetString()=="synthetic-stick-"+prefix+"-v1" &&
                data.GetProperty("FullPx").GetDouble()==PersonalStick.V1.FullTravel(dir) &&
                personal.GetProperty("Profile").GetProperty("SouthEast").GetDouble()==5.5 &&
                personal.GetProperty("StayedInside").GetBoolean() && !personal.GetProperty("ExitAfterCue").GetBoolean() &&
                Math.Abs(personal.GetProperty("MeanPercent").GetDouble()-expected)<.2 &&
                Math.Abs(mapped[1].GetProperty("Radius").GetDouble()*100-expected)<.2 &&
                mapped.GetArrayLength()==data.GetProperty("Touches").GetArrayLength() &&
                mapped[2].GetProperty("Radius").GetDouble()==0,"saved reproducible personal trace "+n);
        }
        session = await Begin();
        Click(page.Skip);
        await Tick(1100);
        Check(page.Status.Text.Contains("第 2 项") && Directory.GetFiles(root,"*.json",SearchOption.AllDirectories).Length==24,
            "new guided round and skip preserve previous data");
        page.Stop("结束");
        await session.WaitAsync(TimeSpan.FromSeconds(2));
    }
}
