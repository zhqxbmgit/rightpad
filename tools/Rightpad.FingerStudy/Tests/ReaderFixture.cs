using System.Diagnostics;

namespace Rightpad.FingerStudy.Tests;

// Stand in for the entire console process, including long-lived stdout and
// cancellation. This executable never looks up or launches adb.
internal static class ReaderFixture
{
    public static int Reply(string[] args)
    {
        switch (string.Join(" ", args))
        {
            case "devices -l":
                Console.WriteLine("List of devices attached\nleft device model:SM_test transport_id:4\nright device product:houji device:houji transport_id:23");
                break;
            case "-t 23 shell getprop ro.product.device":
                Console.WriteLine("houji");
                break;
            case "-t 23 shell dumpsys activity activities":
                Console.WriteLine("  topResumedActivity=ActivityRecord{abc u0 com.rightpad.capture/.MainActivity t5}");
                break;
            case "-t 23 shell wm size":
                Console.WriteLine("Physical size: 1200x2670");
                break;
            case "-t 23 shell getevent -lp":
                Console.WriteLine("add device 1: /dev/input/event25\n  name: \"synaptics_tcm_touch\"\n" +
                    "    ABS_MT_POSITION_X : value 0, min 0, max 119999, fuzz 0\n" +
                    "    ABS_MT_POSITION_Y : value 0, min 0, max 266999, fuzz 0\n" +
                    "    ABS_MT_TRACKING_ID : value -1, min 0, max 65535\n");
                break;
            case "-t 23 shell -tt getevent -lt /dev/input/event25":
                string prefix = $"[ {Environment.ProcessId}.000001] ";
                Console.WriteLine(prefix + "EV_ABS ABS_MT_TRACKING_ID 00001011");
                Console.WriteLine(prefix + "EV_ABS ABS_MT_POSITION_X 00017cf0");
                Console.WriteLine(prefix + "EV_ABS ABS_MT_POSITION_Y 0002d136");
                Console.WriteLine(prefix + "EV_SYN SYN_REPORT 00000000");
                Console.Out.Flush();
                Thread.Sleep(12000);
                break;
            default: return 2;
        }
        return 0;
    }

    public static async Task CheckBoundary(Action<bool, string> check)
    {
        var reader = new AdbReader(Environment.ProcessPath!);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var surface = await reader.Prepare(cancel.Token);
        check(surface.Path == "/dev/input/event25" && surface.Screen.Width == 1200, "fake child verifies fixed read commands and chosen transport");
        var first = new TaskCompletionSource<Touch>(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = reader.Stream(surface, p => first.TrySetResult(p), cancel.Token);
        try
        {
            var down = await first.Task.WaitAsync(TimeSpan.FromSeconds(5));
            check(down.Action == ActionKind.Down && down.X == 0x17cf0 && down.Y == 0x2d136, "live parser receives synthetic stdout before child exit");
            using var child = Process.GetProcessById((int)(down.TimeUs / 1000000));
            cancel.Cancel();
            try { await task.WaitAsync(TimeSpan.FromSeconds(3)); }
            catch (OperationCanceledException) { }
            check(child.WaitForExit(2000) && task.IsCompleted, "cancel while stationary closes the owned reader process");
        }
        finally { cancel.Cancel(); }
    }
}
