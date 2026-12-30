namespace Rightpad.Face.Output;

internal readonly record struct Transfer(long Decision, long Received, long Submitted, long Until);

// The connection owns its endpoint. Close or a partial frame retires it,
// including while the face producer is still alive. Never wait for the UI.
internal sealed class ReceiverChannel : IDisposable
{
    private readonly Stream stream;
    private readonly FaceEndpoint endpoint;
    private readonly Action<Routes?, Routes?>? publish;
    private (Routes? Saved, Routes? Draft) announced;
    private bool retired;

    internal ReceiverChannel(Stream stream, SimulatedDesk desk, Guid id, Action<Routes?, Routes?>? publish = null)
    {
        this.stream = stream;
        endpoint = new(desk, id);
        this.publish = publish;
    }

    internal async Task<Transfer> Next(CancellationToken stop)
    {
        try
        {
            var packet = await LocalLink.Read<Packet>(stream, stop).ConfigureAwait(false);
            long read = Report.Micros();
            long before = endpoint.Submitted;
            if (!endpoint.Receive(packet))
                throw new InvalidDataException($"Frame {packet.Sequence} rejected. {endpoint.State}");
            long after = endpoint.Submitted;
            var bindings = (endpoint.Current, endpoint.Preview);
            if (bindings != announced)
            {
                announced = bindings;
                publish?.Invoke(bindings.Current, bindings.Preview);
            }
            await LocalLink.Write(stream, new LocalLink.Receipt(packet.Connection, packet.Sequence, endpoint.State), stop)
                .ConfigureAwait(false);
            return new(packet.State.At, read, after == before ? 0 : after, packet.State.Until);
        }
        catch { Dispose(); throw; }
    }

    public void Dispose()
    {
        if (retired) return;
        retired = true;
        endpoint.Dispose();
        publish?.Invoke(null, null);
    }
}
