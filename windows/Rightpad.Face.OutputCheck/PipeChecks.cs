using Rightpad.Face.EyeActions;
using Rightpad.Face.Manager;
using Rightpad.Receiver;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static async Task<int> Source(string pipeName, Guid id, int parent, string scenario)
    {
        if (pipeName != LocalLink.Name(id) || scenario is not ("normal" or "exit" or "stall" or "tap" or "bindings")) return 2;
        using var limit = new CancellationTokenSource(15_000);
        using var pipe = LocalLink.Client(id);
        await LocalLink.Connect(pipe, parent, id, limit.Token);
        var output = new Outbox();
        var pump = LocalLink.Send(pipe, output, id, limit.Token);
        using var s = new Session();
        s.Attach(output);
        var binding = scenario == "bindings" ? Key("A", BindingKind.Xbox, Tap) : Key("Q", mode: scenario == "tap" ? Tap : Hold);
        s.Apply(s.Read().Version, new(Rule(binding), Rule(Key("E")), new()));
        if (scenario == "bindings")
        {
            // A saved plan must be sufficient to review assignments before recognition.
            output.Complete();
            await pump;
            return 0;
        }
        // Warm the transport on a paused, empty state. No action can start here.
        await Task.Delay(90, limit.Token);
        if (pump.IsCompleted) await pump;
        if (!s.Resume(s.Read().Version)) return 3;
        long count = 0;
        void Feed(Step phase, int n)
        {
            for (int i = 0; i < n; i++)
            {
                long at = Report.Micros();
                while (Report.Micros() == at) Thread.SpinWait(4);
                var version = s.Read().Version;
                s.Pulse(version);
                s.Submit(new(version, new(1, ++count, Report.Micros(), count, 0), 1, Sight.Visible, phase));
            }
        }
        Feed(Step.Rest, 5);
        int total = scenario == "normal" ? 144 : 1;
        for (int i = 0; i < total; i++)
        {
            if (pump.IsCompleted) await pump;
            Feed(i % 2 == 0 ? Step.Left : Step.Right, 3);
            if (scenario != "normal")
            {
                // Stop all new evidence. The parent either terminates this
                // fixture's private job or verifies an independent deadline.
                await Task.Delay(5000, limit.Token);
                return 4;
            }
            await Task.Delay(3, limit.Token);
            Feed(Step.Rest, 2);
        }
        s.Dispose();
        output.Complete();
        await pump;
        return 0;
    }

    private static string Summary(IEnumerable<long> sample)
    {
        var sorted = sample.Order().ToArray();
        long P(double p) => sorted[(int)Math.Ceiling(p * sorted.Length) - 1];
        return $"n={sorted.Length} p50={P(.5)} p95={P(.95)} p99={P(.99)} max={sorted[^1]} us";
    }

    private static async Task PipeChecks()
    {
        foreach (var bad in new byte[][] { [0,0,0,0], [1,6,0,0], [10,0,0,0,1], [1,0,0,0,0] })
        {
            bool rejected = false;
            try { await LocalLink.Read<Packet>(new MemoryStream(bad), default); }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException or System.Text.Json.JsonException)
                { rejected = true; }
            Check(rejected, "bounded malformed stream");
        }
        foreach (var scenario in new[]{"normal", "tap", "stall", "exit"})
        {
            using var limit = new CancellationTokenSource(12_000);
            var id = Guid.NewGuid();
            string name = LocalLink.Name(id);
            using var server = LocalWorker.Server(name);
            using var child = new OwnedChild(Environment.ProcessPath!, Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                "--source", name, id.ToString("N"), Environment.ProcessId.ToString(), scenario);
            using var desk = new SimulatedDesk();
            desk.Pad(GamepadSource.Left, new(XboxGamepadButtons.X));
            desk.Buttons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
            using var channel = new ReceiverChannel(server, desk, id);
            var transport = new List<long>();
            var merge = new List<long>();
            var total = new List<long>();
            long deadline = 0;
            bool killed = false;
            try
            {
                await LocalLink.Accept(server, child, id, limit.Token);
                while (true)
                {
                    var (decision,read,after,until) = await channel.Next(limit.Token);
                    if (after == 0) continue;
                    transport.Add(read - decision);
                    merge.Add(after - read);
                    total.Add(after - decision);
                    deadline = until;
                    if (scenario == "normal") continue;
                    if (scenario is "stall" or "tap")
                    {
                        // No incoming read or UI tick can be responsible for this release.
                        while (desk.Key("Q")) await Task.Delay(2, limit.Token);
                        long released = desk.Edges.Last(e => e.Key == "Q" && !e.Down).Time;
                        long due = scenario == "tap" ? after + 25_000 : deadline;
                        Check(released >= due, "no early timer");
                        Console.WriteLine($"pipe {scenario} independent release late={released - due} us held={released - after} us");
                    }
                    killed = true;
                    child.CloseJob();
                }
            }
            catch (IOException) when (killed || child.Exited || scenario == "normal") { }
            finally { channel.Dispose(); }
            while (!child.Exited) await Task.Delay(2, limit.Token);
            if (scenario == "normal")
            {
                Check(child.ExitCode == 0 && total.Count == 144, $"normal child exit {child.ExitCode}, presses {total.Count}");
                Console.WriteLine("decision -> pipe read   " + Summary(transport));
                Console.WriteLine("pipe read -> memory     " + Summary(merge));
                Console.WriteLine("decision -> memory      " + Summary(total));
            }
            else
            {
                Check(killed && total.Count == 1, "child was active");
                if (scenario == "exit")
                    Console.WriteLine($"child exit -> cleanup before lease by {deadline - desk.Edges.Last().Time} us");
            }
            Check(desk.Edges.Count(e => e.Key is "Q" or "E") == total.Count * 2 &&
                !desk.Key("Q") && !desk.Key("E") && desk.Mouse(ModeMouseButton.Left) &&
                desk.PadState.Buttons == XboxGamepadButtons.X, "pipe close keeps phone owners");
        }
        Passed("owned child, duplex local pipe, independent tap, evidence timeout, forced source exit");
    }
}
