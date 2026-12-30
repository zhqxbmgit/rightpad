using Rightpad.Face.EyeActions;
using Rightpad.Receiver;
using Tcn = Rightpad.Face.Tcn;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static int checks;
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        checks++;
    }
    private static void Passed(string name) => Console.WriteLine($"ok {checks}  {name}");

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args is ["--source", var pipe, var id, var parent, var scenario])
                return Source(pipe, Guid.ParseExact(id, "N"), int.Parse(parent), scenario).GetAwaiter().GetResult();
            if (args is not ["--check", var path] || !Path.IsPathFullyQualified(path) ||
                !Directory.Exists(path) || File.Exists(Path.Combine(path, "fixture-settings.json")))
                return 2;
            Console.WriteLine("Offline simulation. No camera, saved profile, sockets or HID.");
            Catalog();
            Sessions();
            Recovery();
            Faults();
            Motion();
            PipeChecks().GetAwaiter().GetResult();
            Workspace(path);
            Console.WriteLine($"PASS {checks}");
            return 0;
        }
        catch (Exception failure) { Console.WriteLine(failure); return 1; }
    }

    private static Route Key(string id, BindingKind kind = BindingKind.Keyboard, TriggerMode mode = Hold, int width = 25)
        => new(new(kind, id), mode, width);

    // A fixture clock and a real r20 action session. This feeds synthetic
    // phase decisions at the classifier boundary, never image pixels.
    private sealed class Run : IDisposable
    {
        internal long Now = 1_000_000;
        internal readonly Guid Id = Guid.NewGuid();
        internal readonly SimulatedDesk Desk = new();
        internal readonly Outbox Box = new();
        internal readonly Session Session;
        internal readonly FaceEndpoint End;
        internal Packet? Last;
        internal long Capture, Sequence;

        internal Run(Plan plan)
        {
            End = new(Desk, Id, () => Now);
            Session = new(() => Now);
            Session.EnableContinuity();
            Session.Attach(Box);
            Check(Session.Apply(Session.Read().Version, plan) && Session.Resume(Session.Read().Version), "bind and start");
            Flush();
            Rest(5);
        }
        internal void Flush()
        {
            while (Box.Take(out var message))
            {
                Last = new(Id, ++Sequence, message!);
                Check(End.Receive(Last), $"admit {Last.Sequence} {message} state {End.State}");
            }
        }
        internal void Feed(Tcn.Phase phase, int count = 1, int step = 16_000, Loss fault = Loss.None, double shift = 0)
        {
            for (int i = 0; i < count; i++)
            {
                Now += step;
                var version = Session.Read().Version;
                Session.Pulse(version);
                // Pure synthetic points. Shift the two eyes a little farther than
                // the non-lid landmarks to exercise r20's soft position review.
                double dx = 100 * shift, head = dx * .8;
                Session.Present(new(version, new(1, ++Capture, Now, Capture, 0), 1, Sight.Visible, phase),
                    new(new(800+dx,500), new(900+dx,500)), fault,
                    new(new(770+head,510), new(930+head,510), new(850+head,545), new(850+head,450)));
                Flush();
            }
        }
        internal void Rest(int n = 2) => Feed(Tcn.Phase.Rest, n);
        internal void Press(bool left = true, int n = 3) => Feed(left ? Tcn.Phase.Left : Tcn.Phase.Right, n);
        public void Dispose() { Session.Dispose(); End.Dispose(); Desk.Dispose(); }
    }

    private static Binding Rule(Route choice, int delay = 0) => new(choice.Key, true, choice.Mode, delay, choice.TapMs);
    private static Plan One(Route choice, int delay = 0) => new(Rule(choice, delay), new(), new());
}
