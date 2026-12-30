#if DESK_CHECK == DESK_LIVE
#error Specify the isolated build
#endif
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Text.Json;
using Rightpad.Face.Manager;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static class JointReceiver
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not ["--paired"] || !Environment.Is64BitProcess) return 64;
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        try
        {
            using var peer = new JointPeer(true);
            var app = new App();
            app.InitializeComponent();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += async (_,_) =>
            {
                int result = 1;
                try { await Run(peer); result = 0; }
                catch (Exception ex)
                {
#if DESK_CHECK
                    Console.Error.WriteLine(ex);
#else
                    Console.Error.WriteLine("Receiver stopped " + ex.GetType().Name);
#endif
                }
                app.Shutdown(result);
            };
            return app.Run();
        }
        catch (Exception ex) { Console.Error.WriteLine("Identity stopped " + ex.GetType().Name); return 65; }
    }

    private static async Task Run(JointPeer peer)
    {
        using var pipe = LocalWorker.Server(peer.Pipe);
        using var timeout = new CancellationTokenSource(25_000);
        await peer.Accept(pipe, timeout.Token);
        var plan = await LocalLink.Read<Routes>(pipe,timeout.Token);
        if (!plan.Valid) throw new InvalidDataException();
        var settings = BindingsOnly.Load(peer.Root);
        var duplicates = BindingReview.Find(settings,plan);
        using var desk = new SimulatedDesk();
        using var panel = new JointWindow(settings,plan,desk,Path.Combine(peer.Root,"scratch"));
        using var channel = new ReceiverChannel(pipe,desk,peer.Id,panel.Show);
        await LocalLink.Write(pipe,plan,timeout.Token);
        int frames = 0, fences = 0;
        bool released = false;
        await Task.Run(async () =>
        {
            try
            {
                while (true)
                {
                    var next = await channel.Next(CancellationToken.None);
                    released = next.Until == 0 && desk.Empty;
                    if (released) fences++; else frames++;
                }
            }
            catch (EndOfStreamException) { }
            finally { channel.Dispose(); }
        });
        var (down,up) = desk.Counts();
        if (!released || !desk.Empty || down != up || fences == 0) throw new InvalidDataException("Incomplete release");
#if DESK_CHECK
        if (down != 2 || frames == 0 || fences < 4 || duplicates.Length != 2)
            throw new InvalidDataException($"Isolated counters {down} {up} {frames} {fences} {duplicates.Length}");
#endif
        // The supervisor discards this in-memory report unless the person explicitly shares.
        Console.WriteLine(JsonSerializer.Serialize(new { Down=down, Up=up, Frames=frames, Fences=fences,
            Duplicates=duplicates.Select(d=>new { d.Key, d.Positions, d.Conditional }) }));
    }
}
