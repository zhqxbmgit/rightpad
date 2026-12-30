using System.IO.Pipes;
using Rightpad.Face.Output;

namespace Rightpad.Face.EyeActions;

internal sealed class LinkedPanel : IDisposable
{
    private readonly JointPeer peer = new(false);
    private readonly NamedPipeClientStream client;
    private readonly Outbox queue = new();
    private readonly CancellationTokenSource stop = new();
    private Task? pump;
    internal static LinkedPanel? Current { get; private set; }

    internal LinkedPanel()
    {
        client = LocalLink.Client(peer.Id);
        using var timeout = new CancellationTokenSource(25_000);
        Task.Run(() => peer.Connect(client, timeout.Token)).GetAwaiter().GetResult();
        Current = this;
    }

    internal void Attach(Session session, ActionSettings file)
    {
        if (pump != null || file.Saved is not {} plan || !plan.Valid) throw new InvalidDataException("Action settings");
#if DESK_LIVE
        if (!file.HasFile) throw new InvalidDataException("Saved actions required");
#endif
        var routes = new Routes(Route.From(plan.LeftEye), Route.From(plan.RightEye), plan.Safety.MouseSeconds);
        if (!routes.Valid) throw new InvalidDataException();
        // An exact echo of the approved keys is required before the panel can open.
        using var timeout = new CancellationTokenSource(15_000);
        Task.Run(async () =>
        {
            await LocalLink.Write(client, routes, timeout.Token);
            if (await LocalLink.Read<Routes>(client, timeout.Token) != routes)
                throw new InvalidDataException("Route disagreement");
        }).GetAwaiter().GetResult();
        session.Attach(queue);
        if (!session.PreviewBindings(session.Read().Version, null)) throw new InvalidOperationException();
        pump = Task.Run(async () =>
        {
            try { await LocalLink.Send(client, queue, peer.Id, stop.Token); }
            catch
            {
                client.Dispose();
                session.Interrupt(Cause.Channel);
                throw;
            }
        });
    }

    public void Dispose()
    {
        Current = null;
        queue.Complete();
        try { pump?.WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult(); }
        finally { stop.Cancel(); client.Dispose(); peer.Dispose(); stop.Dispose(); }
    }
}
