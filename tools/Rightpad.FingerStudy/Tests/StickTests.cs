using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Rightpad.FingerStudy.Tests;

internal static partial class Program
{
    private static Touch Finger(double t, ActionKind kind, int dx=0,int dy=0) =>
        new((long)(1000*t),50000+dx,100000-dy,kind,t);

    private static void TestStick()
    {
        var origin = Finger(0,ActionKind.Down);
        StickPoint Map(int dx,int dy,ActionKind action=ActionKind.Move) =>
            StickPoint.From(Display,origin,Finger(1,action,dx,dy));
        Check(Map(1,0).X>0 && Map(0,500)==new StickPoint(0,.4) &&
            Map(-1000,-1000).X<0 && Map(-1000,-1000).Y<0, "raw axes, tiny movement and no rotation");
        Check(Map(1500,2000)==new StickPoint(.6,.8) && Map(1500,2000,ActionKind.Up)==default,
            "round limit preserves angle, release zeroes output");
        Check(StickRun.Route.Take(8).Distinct().Count()==8 &&
            StickRun.Route.Skip(8).SequenceEqual(new[]{ Lesson.NorthEast,Lesson.NorthWest,Lesson.East,Lesson.SouthEast }),
            "balanced directions and 4 same-contact changes");
        StickRun Start()
        {
            var r = new StickRun(Display,2,true);
            r.Show(0);
            r.Receive(origin);
            r.Receive(Finger(10,ActionKind.Move,500));
            r.Tick(10);
            return r;
        }
        var run = Start();
        run.Receive(Finger(25,ActionKind.Move,0,500));
        run.Receive(Finger(35,ActionKind.Move,500));
        run.Tick(200);
        Check(!run.HoldStart.HasValue,"exit between paints resets entry dwell");
        run.Tick(380);
        run.Receive(Finger(400,ActionKind.Move,0,500));
        for (int i=480;i<=2380;i+=100) run.Tick(i);
        Check(run.HoldStart==380 && run.LiftCueMs==2380 && !run.Inside,
            "unbiased fixed window keeps drift and stationary intervals");
        run.Receive(Finger(2500,ActionKind.Move,600));
        run.Receive(Finger(2600,ActionKind.Up,600));
        Check(run.Finish().Complete && run.Finish().Touches[^2].X==50600 && run.Current==default,
            "pre-release change archived separately");
        run = Start();
        run.Tick(190);
        run.Receive(Finger(210,ActionKind.Up,500));
        Check(run.Finish().Stages is [{Outcome:"early-lift",HoldMs:190}] && !run.Finish().Complete,
            "early lift during observation retained as incomplete");
        run = Start();
        run.Receive(Finger(12,ActionKind.Move,0,500));
        for (int i=100;i<=8000;i+=100) run.Tick(i);
        run.Receive(Finger(8200,ActionKind.Up));
        Check(!run.Finish().Complete && run.TimedOut && run.Finish().LiftCueMs==8000,"miss prompts release without demanding a retry");
        run = Start();
        Reject(()=>run.Tick(350),"long UI gap rejected");
        Reject(()=>run.Receive(origin),"duplicate contact rejected");
        Reject(()=>run.Receive(Finger(2,ActionKind.Up)),"late touch rejected");
        Reject(()=>run.Receive(Finger(400,ActionKind.Move,-70000)),"offscreen report rejected");
        var directions = new[] {Lesson.NorthEast,Lesson.NorthWest,Lesson.East,Lesson.SouthEast};
        Check(StickRun.ComfortRoute.Length==16, "16 comfort trials");
        foreach(var direction in directions)
        {
            var modes = StickRun.ComfortRoute.Where(item=>item.Direction==direction)
                .Select(item=>item.PauseFirst).ToArray();
            Check(modes.Length==4 && modes[0]!=modes[1] && modes[1]==modes[2] && modes[2]!=modes[3],
                "two matched comparisons, order reversed "+direction);
        }
        var stepped = new StickRun(Display,2,true,StickLayout.Comfort);
        stepped.Show(0);
        stepped.Receive(origin);
        stepped.Receive(Finger(10,ActionKind.Move,-177,177));
        for(int t=10;t<=2210;t+=100) stepped.Tick(t);
        Check(stepped.Step==1 && !stepped.LiftCueMs.HasValue && stepped.Current.Radius>.19 &&
            stepped.Current.Radius<.21 && !stepped.HoldStart.HasValue,"near to far keeps original center");
        stepped.Receive(Finger(2460,ActionKind.Move,-280,280));
        stepped.Receive(Finger(2470,ActionKind.Up,-280,280));
        var partial = stepped.Finish();
        Check(partial.Percent is [20,80] && !partial.Complete && partial.LiftCueMs==null &&
            partial.Stages is [{Outcome:"held",EndMs:2210},{Outcome:"early-lift",CueMs:2210,HoldMs:null}]
            && partial.Touches[^2].X==49720,"early release at far target archived with both stages");
        Check(StickRun.ShortRoute.Length==18,"18 short travel items");
        for (int block=0;block<3;block++)
        {
            var actual = new List<double>();
            for (int offset=0;offset<6;offset++)
            {
                var shortRun = new StickRun(Display,1+offset+block*6,true,StickLayout.Short);
                shortRun.Show(0);
                var goal=shortRun.Goal;
                Check(shortRun.Percent.Length==1 && Math.Abs(goal.X+goal.Y)<1e-10 &&
                    Math.Sign(goal.X)==(offset%2==0 ? -1 : 1),"diagonal single goal "+(1+offset+block*6));
                actual.Add(Math.Round(goal.Radius*StickRun.FullPx,6)*Math.Sign(goal.X));
            }
            Check(actual.Order().SequenceEqual(new double[]{-5,-4,-3,4,5.5,7}),"all six exact phone distances "+block);
        }
        var limited = new StickRun(Display,1,true,StickLayout.Short);
        limited.Show(0);
        limited.Receive(origin);
        limited.Receive(Finger(100,ActionKind.Move,-50,50));
        limited.Receive(Finger(200,ActionKind.Up,-50,50));
        Check(limited.Finish() is { Source:"synthetic-stick-short-v1",Complete:false,LiftCueMs:null,
            Stages:[{Outcome:"early-lift",HoldMs:null}],Touches.Length:3 },"short attempt before reaching ring is retained");
        Check(StickRun.FourRoute.Length==24,"two blocks of 12 comfort measurements");
        for(int block=0;block<2;block++)
        {
            var items = Enumerable.Range(block*12+1,12)
                .Select(n=>new StickRun(Display,n,true,StickLayout.FourDirections)).ToArray();
            foreach (var (direction,x,y) in new[]{(Lesson.North,0,1),(Lesson.South,0,-1),
                (Lesson.West,-1,0),(Lesson.SouthWest,-1,-1)})
            {
                var distances = new List<double>();
                foreach(var run4 in items.Where(r=>r.Direction==direction))
                {
                    run4.Show(0);
                    var g=run4.Goal;
                    double scale=g.Radius / double.Hypot(x,y);
                    Check(run4.Percent.Length==1 && Math.Abs(g.X-x*scale)<1e-10 &&
                        Math.Abs(g.Y-y*scale)<1e-10 && g.Radius+StickRun.Tolerance<=1,
                        "correct axis and unclipped four-direction ring "+direction);
                    distances.Add(Math.Round(g.Radius*StickRun.FullPx,8));
                }
                Check(distances.Order().SequenceEqual(direction==Lesson.SouthWest
                    ? new double[]{5,8,11} : new double[]{4,7,10}),$"matched distances {block} {direction}");
            }
        }
    }

    private static async Task StickIntegration(StickLayout layout=StickLayout.Standard)
    {
        bool comfort = layout==StickLayout.Comfort;
        bool single = layout==StickLayout.Short;
        bool four = layout==StickLayout.FourDirections;
        var prefix = four ? "four" : single ? "short" : comfort ? "comfort" : "stick";
        var root = Path.Combine(output,"fake-"+prefix);
        var input = new Fake();
        var page = new StickView(root,()=>input,true,layout);
        var count = four ? 24 : single ? 18 : comfort ? 16 : 12;
        Draw(page,prefix+"-ready");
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
        async Task<Task> Begin()
        {
            input = new Fake();
            Task task = page.Run();
            await Until(()=>input.Send!=null);
            await Tick(1200);
            return task;
        }
        var session = await Begin();
        await Send(ActionKind.Down);
        page.Stop("失焦");
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && !Directory.Exists(root),"stick paused mid-contact discards partial item");
        session = await Begin();
        input.Disconnected.TrySetException(new IOException("小米断开"));
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && page.Message.Text.Contains("断开"),"stick disconnect stops capture");
        session = await Begin();
        await Send(ActionKind.Down);
        input.InForeground = false;
        await Send(ActionKind.Up);
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        Check(input.Closed && !Directory.Exists(root),"stick wrong foreground prevents save");
        session = await Begin();
        for(int i=1;i<=count;i++)
        {
            if (i==1) Draw(page,prefix+"-first");
            Check(page.Status.Text.Contains($"第 {i} 项"),"ready for stick item "+i);
            await Send(ActionKind.Down);
            var run = new StickRun(Display,i,true,layout);
            if (four)
            {
                double ringTop=System.Windows.Controls.Canvas.GetTop(page.Target);
                double cueTop=System.Windows.Controls.Canvas.GetTop(page.Cue);
                Check((ringTop+page.Target.Height<cueTop || ringTop>cueTop+page.Cue.Height)
                    && page.Step.Text.Contains($"第 {(i-1)/12+1} / 2 组") &&
                    page.Amount.Text.Contains($"圈心距离   {StickRun.FourRoute[i-1].Pixels} 像素"),
                    "cue clear of ring, correct group and pixel label "+i);
                if (i is 3 or 12) Draw(page,"four-goal-"+i);
            }
            if (single)
                Check(page.CueText.Text=="直接推向绿圈" && page.Amount.Text.Contains("圈心距离")
                    && page.Step.Text.Contains($"第 {(i-1)/6+1} / 3 组"),"short cue and distance "+i);
            if (comfort)
                Check(run.Percent is [80] or [20,80] && page.CueText.Text==(run.Percent.Length==1?"直接推向绿圈":"先到黄圈"),
                    "distinct near and far start cue "+i);
            double a = Plan.For(run.Direction).TargetDegrees!.Value*Math.PI/180;
            foreach (var pct in run.Percent)
            {
                int x = (int)Math.Round(12.5*pct*Math.Cos(a));
                int y = (int)Math.Round(12.5*pct*Math.Sin(a));
                await Send(ActionKind.Move,x,y);
                for (int j=0;j<22;j++)
                {
                    await Tick(100);
                    if (j==10 && i==10 && (pct==80 || single || four)) Draw(page,prefix+"-hold");
                    if (comfort && i==2 && pct==20 && j==10) Draw(page,"comfort-near");
                }
                if (comfort && pct==20)
                    Check(page.CueText.Text=="继续推向绿圈" && page.Prompt.Text=="继续往外推","same contact explicit second cue");
                if (comfort && i==2 && pct==20) Draw(page,"comfort-change");
            }
            Check(page.Prompt.Text=="可以抬手","no MOVE still holds "+i);
            await Send(ActionKind.Up);
            if(i==3)
            {
                page.Stop("暂停");
                await session.WaitAsync(TimeSpan.FromSeconds(2));
                session = await Begin();
            }
            else if(four && i==12)
            {
                await Tick(1100);
                Check(page.Field.Visibility==Visibility.Collapsed && page.Title.Text.Contains("休息"),"four-direction break before group two");
                await Tick(2100);
            }
            else if(i<count) await Tick(1100);
        }
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        var files = Directory.GetFiles(root,"*.json",SearchOption.AllDirectories);
        string marker = four ? "synthetic-stick-four-v1" : single ? "synthetic-stick-short-v1" :
            comfort ? "synthetic-stick-comfort-v1" : "synthetic-stick-v1";
        Check(input.Closed && files.Length==count && files.All(f=>File.ReadAllText(f).Contains(marker)) &&
            page.Detail.Text.Contains($"走完整段观察 {count} 项"),$"all {count} synthetic items saved across resume, closed");
        Draw(page,prefix+"-finished");
        session = await Begin();
        page.Skip.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        await Tick(1100);
        Check(page.Status.Text.Contains("第 2 项"),"fresh run skip without overwrite");
        page.Stop("结束");
        await session.WaitAsync(TimeSpan.FromSeconds(2));
        if (layout==StickLayout.Standard)
        {
            await StickIntegration(StickLayout.Comfort);
            await StickIntegration(StickLayout.Short);
            await StickIntegration(StickLayout.FourDirections);
        }
    }
}
