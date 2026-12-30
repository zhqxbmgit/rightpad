using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static int DesktopCheck(string task)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(task,@"\A[0-9]{8}-face-safety-r[1-9][0-9]*\z") ||
            !string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                $@"C:\rightpad-artifacts\builds\windows\{task}\Rightpad.Face.SafetyCheck\bin\Release\net10.0-windows",
                StringComparison.OrdinalIgnoreCase)) return 2;
        BlankIdentity.RequireDesktop();
        var frames=ReadFrames($@"C:\rightpad-artifacts\test-results\{task}\evidence");
        Console.WriteLine("Desktop preflight OK: interactive console WinSta0/Default Medium, memory devices, no keyboard listener");
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var suite=new DesktopSuite();
        app.Startup += async (_,_) =>
        {
            int exit=1;
            try { await suite.Run(frames); exit=0; }
            catch (Exception ex) { Console.WriteLine("STOP "+ex); }
            finally { suite.Finish(); app.Shutdown(exit); }
        };
        return app.Run();
    }

    private sealed class DesktopSuite
    {
        private readonly CancellationTokenSource life=new(TimeSpan.FromSeconds(16));
        private readonly TrialPanel panel=new("Q","正在核对测试窗口","只在内存中演练，不发送真实按键。");
        private readonly Window window=BlankWindow();
        private BlankIdentity id=null!;
        private TrialReadback? active;
        private Window? alternate;
        private bool switching, closing, closed;
        private static Window BlankWindow() => new()
        {
            Title="rightpad · 面部输入安全演练", SizeToContent=SizeToContent.WidthAndHeight,
            ResizeMode=ResizeMode.NoResize, WindowStartupLocation=WindowStartupLocation.CenterScreen,
            ShowInTaskbar=true, Topmost=false
        };

        private void Content(Window target,TrialPanel content)
        {
            content.Width=520;
            content.Height=258;
            content.Stop.Click+=(_,_)=>life.Cancel();
            target.Content=content;
        }

        internal async Task Run(Dictionary<string,byte[]> frames)
        {
            Content(window,panel);
            window.SourceInitialized+=(_,_)=>id=BlankIdentity.Register(new WindowInteropHelper(window).Handle);
            window.Closing+=(_,_) =>
            {
                id?.Invalidate();
                if (id!=null) Volatile.Read(ref active)?.Update(id.Target with {Open=false});
                if (!closing) life.Cancel();
            };
            window.Closed+=(_,_)=>closed=true;
            window.Deactivated+=(_,_) =>
            {
                Volatile.Read(ref active)?.Update(id.Target with {Foreground=false});
                if (!switching && !closing) life.Cancel();
            };
            using var stop=life.Token.Register(()=>window.Dispatcher.BeginInvoke(FinishWindow));
            var elapsed=Stopwatch.StartNew();
            window.Show();
            if (!window.IsActive) window.Activate();
            await Task.Run(async () =>
            {
                await Until(()=>id.Current() || life.IsCancellationRequested,"dedicated window could not obtain foreground");
                life.Token.ThrowIfCancellationRequested();
                Check(id.Admit() && !(id with { Created=id.Created+1 }).Admit() &&
                    !(id with { Marker=0 }).Admit() && !(id with { Owner=0 }).Admit() &&
                    !(id with { Session=-1 }).Admit(),"identity, PID, creation time, marker and session");
                Console.WriteLine($"Verified dedicated target pid={id.Owner} thread={id.Thread} session={id.Session}, invalid identities refused");
                await Scenario(frames,"tap","核对单次模拟按键");
                await Scenario(frames,"expiry","核对限时停止");
                await Scenario(frames,"guard","核对保护进程退出");
                await Status("演练双手机控制恢复","正在验证模拟移动、单击和手柄输入。");
                await RuntimeLoss(frames,true,id);
                life.Token.ThrowIfCancellationRequested();
                await RuntimeLoss(frames,false,id);
                await Scenario(frames,"focus","核对窗口失焦");
                await Scenario(frames,"close","核对关闭后停止");
            });
            Check(closed && !id.Current() && !life.IsCancellationRequested,"target retired");
            Console.WriteLine($"PASS interactive desktop {checks} assertions, window closed after {elapsed.ElapsedMilliseconds} ms");
        }

        private Task Status(string title,string detail="全程使用模拟设备，不发送真实按键。")
        {
            life.Token.ThrowIfCancellationRequested();
            if (!id.Current()) throw new InvalidOperationException("Dedicated target lost");
            return window.Dispatcher.InvokeAsync(()=>panel.ShowState(title,detail)).Task;
        }

        // A second, same-title HWND of this test alone. Never activate an
        // outside application or force our way back after user deactivation.
        private void PrepareAlternate()
        {
            alternate=BlankWindow();
            alternate.ShowInTaskbar=false;
            alternate.Owner=window;
            alternate.WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Content(alternate,new("Q","已切换到另一个测试窗口","原窗口的许可已取消。"));
            alternate.Closing+=(_,_)=>{ if (!switching && !closing) life.Cancel(); };
            new WindowInteropHelper(alternate).EnsureHandle();
        }

        private async Task Scenario(Dictionary<string,byte[]> frames,string test,string title)
        {
            await Status(title);
            if (test=="focus") await window.Dispatcher.InvokeAsync(PrepareAlternate);
            using var receiver=new LocalRole("receiver");
            using var guard=new LocalRole("guard");
            await using var live=new MemoryReceiver(frames);
            await live.Start();
            var readback=new TrialReadback(id.Target,"Q",live.KeyState);
            Volatile.Write(ref active,readback);
            var routes=Single(Key("Q",mode:Tap));
            var trial=new FirstTap(routes,live.Settings.Current,id.Target,()=>id.Target,id,
                test=="expiry" ? 300_000 : FirstTap.DurationUs,readback);
            await using var host=new ProtectedOutput(new(live.Mode),receiver,guard);
            Check(await host.Start(routes,trial) && live.Edges.IsEmpty && guard.Child.Pid!=Environment.ProcessId &&
                guard.Child.Pid!=receiver.Child.Pid,"desktop guard before arm " + test + " " + host.Fault);
            life.Token.ThrowIfCancellationRequested();
            if (test=="guard")
            {
                guard.TerminateFixture();
                Check(await host.Revoked.WaitAsync(life.Token)==Trip.GuardLost &&
                    !await host.Submit(Work.Hold) && live.Edges.IsEmpty,"independent guard loss");
                await PhoneControl(live);
            }
            else if (test=="close")
            {
                await window.Dispatcher.InvokeAsync(FinishWindow);
                Check(await host.Revoked.WaitAsync(life.Token)==Trip.TargetLost &&
                    id.Observe().Check(id.Target)==FaceStopReason.TargetClosed &&
                    !await host.Submit(Work.Hold) && live.Edges.IsEmpty,"closed HWND not eligible");
            }
            else if (test=="expiry")
            {
                while (host.Face.Reason==FaceStopReason.None && await host.Submit(Work.Rest))
                    await Task.Delay(12,life.Token);
                Check(host.Face.Reason==FaceStopReason.TimeLimit && !await host.Submit(Work.Hold) && live.Edges.IsEmpty,
                    "shortened deadline " + host.Face.Reason);
            }
            else await TapOrSwitch(live,host,trial,readback,test=="focus");
            if (test=="focus")
            {
                await Until(()=>host.Face.Result==ReleaseResult.Released,"scoped cleanup");
                Check(host.Result==ReleaseResult.Unconfirmed && live.Mode.KeyboardUnconfirmed,
                    "lost target cannot acknowledge release");
            }
            else await WaitRelease(host,test);
            Check(!await host.Submit(Work.Hold),"terminal even on a new request");
            Volatile.Write(ref active,null);
            Console.WriteLine($"desktop {test} guard={host.Fault} local={host.Face.Reason} release={host.Result} memoryEdges={live.Edges.Count} committed={host.TapCommitted}");
        }

        private async Task TapOrSwitch(MemoryReceiver live,ProtectedOutput host,FirstTap trial,
            TrialReadback readback,bool transfer)
        {
            using var resume=new ManualResetEventSlim();
            var switched=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var observed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            live.Applied=(key,down)=>
            {
                // Dispatcher messages are private memory receipts only. No
                // synthetic WM_KEY messages and no subscription to user keys.
                window.Dispatcher.BeginInvoke(() =>
                {
                    MemoryReceiver.Receipt(readback,id.Target.Window,key,down);
                    if (!down) observed.TrySetResult();
                    if (!transfer || !down || life.IsCancellationRequested || !id.Current()) return;
                    switching=true;
                    alternate!.Show();
                    switched.TrySetResult();
                });
                if (transfer && down && !resume.Wait(1500)) throw new TimeoutException("Blocked memory write");
            };
            Check(await host.Submit(Work.Rest),"fresh idle before tap");
            var submit=host.Submit(Work.Hold);
            if (transfer)
            {
                try
                {
                    await switched.Task.WaitAsync(TimeSpan.FromSeconds(2));
                    var loss=await host.Revoked.WaitAsync(life.Token);
                    Check(loss==Trip.TargetLost && !id.Current() &&
                        await window.Dispatcher.InvokeAsync(()=>alternate!.IsActive &&
                            new WindowInteropHelper(alternate).Handle!=id.Target.Window) &&
                        host.Result==ReleaseResult.Unconfirmed,"same-title focus change while DOWN pending " + loss);
                }
                finally { resume.Set(); }
            }
            Check(await submit.WaitAsync(life.Token)==!transfer,"tap acknowledgement " + host.Fault);
            await observed.Task.WaitAsync(TimeSpan.FromSeconds(2));
            Check(live.Edges.SequenceEqual([("Q",true),("Q",false)]) &&
                readback.Confirm(trial,host)==!transfer,"one memory pair and independent window receipt");
            if (transfer)
            {
                await window.Dispatcher.InvokeAsync(() =>
                {
                    if (!alternate!.IsActive) throw new InvalidOperationException("External focus change");
                    alternate.Close();
                    alternate=null;
                    switching=false;
                });
                await Until(id.Current,"owner foreground after test child close");
                Check(!await host.Submit(Work.Hold) && readback.Observe().Check(id.Target)==FaceStopReason.FocusLost &&
                    live.Edges.Count==2,"no resume on reactivation");
            }
            else await Status("按下与松开各一次","测试窗口已收到两条模拟回执。");
        }

        private void FinishWindow()
        {
            closing=true;
            if (!closed) window.Close();
        }

        internal void Finish()
        {
            FinishWindow();
            life.Dispose();
        }
    }
}
