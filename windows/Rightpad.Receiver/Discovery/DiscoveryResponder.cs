using System.IO;
using System.Net;
using System.Net.Sockets;

namespace Rightpad.Receiver;

internal sealed class DiscoveryResponder : IDisposable
{
    private readonly UdpClient socket;
    private readonly byte[] identity;
    private readonly TextWriter output;
    private readonly FlightRecorder? flightRecorder;
    private readonly Func<string>? leftLabel;
    private readonly PhoneBatteryLevels? batteries;
    private long invalid, offers;
    public long InvalidPackets => Interlocked.Read(ref invalid);
    public long OffersSent => Interlocked.Read(ref offers);
    public IPEndPoint LocalEndpoint { get; }

    public DiscoveryResponder(IPEndPoint endpoint, byte[] identity, TextWriter output, FlightRecorder? flightRecorder = null,
        Func<string>? leftLabel = null, PhoneBatteryLevels? batteries = null)
    {
        if (identity.Length != 16) throw new ArgumentException("Invalid receiver identity.");
        this.identity = (byte[])identity.Clone();
        this.output = output;
        this.flightRecorder = flightRecorder;
        this.leftLabel = leftLabel;
        this.batteries = batteries;
        socket = new UdpClient(endpoint);
        LocalEndpoint = (IPEndPoint)socket.Client.LocalEndPoint!;
    }

    public async Task RunAsync(CancellationToken token, long runtimeRun = 0)
    {
        output.WriteLine($"discovery_started: endpoint={LocalEndpoint} receiverId={Convert.ToHexString(identity)}");
        flightRecorder?.Event("discovery_started", ("endpoint", LocalEndpoint.ToString()), ("receiverId", Convert.ToHexString(identity)));
        try
        {
            bool resetReported = false;
            bool labelFailureReported = false;
            while (!token.IsCancellationRequested)
            {
                UdpReceiveResult request;
                try { request = await socket.ReceiveAsync(token).ConfigureAwait(false); }
                catch (SocketException e) when (e.SocketErrorCode == SocketError.ConnectionReset && !token.IsCancellationRequested)
                {
                    // A prior OFFER to a closed reply port can produce an ICMP reset; the shared socket remains usable.
                    if (!resetReported)
                    {
                        output.WriteLine("discovery_receive_connection_reset: continuing=true");
                        resetReported = true;
                    }
                    continue;
                }
                catch (Exception e) when (e is not OperationCanceledException || !token.IsCancellationRequested)
                {
                    RuntimeFailureDiagnostics.Report(flightRecorder, output, runtimeRun,
                        "discovery_receive", e, token.IsCancellationRequested);
                    throw;
                }
                if (leftLabel is not null && DiscoveryCodec.TryLeftLabelRequest(request.Buffer, out ulong query))
                {
                    try
                    {
                        var reply = DiscoveryCodec.LeftLabelReply(query, identity, leftLabel());
                        await socket.SendAsync(reply, request.RemoteEndPoint, token).ConfigureAwait(false);
                    }
                    catch (Exception e) when (!token.IsCancellationRequested)
                    {
                        if (!labelFailureReported) output.WriteLine($"left_label_unavailable: {e.Message}");
                        labelFailureReported = true;
                    }
                    continue;
                }
                if (batteries is not null && DiscoveryCodec.TryBatteryStatus(request.Buffer, identity, out var report))
                {
                    batteries.Receive(request.RemoteEndPoint, report, System.Diagnostics.Stopwatch.GetTimestamp());
                    continue;
                }
                if (!DiscoveryCodec.TryDiscover(request.Buffer, out ulong nonce))
                {
                    long count = Interlocked.Increment(ref invalid);
                    if (count == 1 || count % 1024 == 0)
                    {
                        output.WriteLine($"invalid_discovery_packet: count={count}");
                        flightRecorder?.Event("invalid_discovery_packet", ("count", count));
                    }
                    continue;
                }
                token.ThrowIfCancellationRequested();
                uint capabilities = leftLabel is null ? 0 : DiscoveryCodec.LeftLabelCapability;
                if (batteries?.ShouldRequest(request.RemoteEndPoint, nonce, System.Diagnostics.Stopwatch.GetTimestamp()) == true)
                    capabilities |= DiscoveryCodec.BatteryStatusCapability;
                try { await socket.SendAsync(DiscoveryCodec.Offer(nonce, identity, capabilities), request.RemoteEndPoint, token).ConfigureAwait(false); }
                catch (Exception e) when (e is not OperationCanceledException || !token.IsCancellationRequested)
                {
                    RuntimeFailureDiagnostics.Report(flightRecorder, output, runtimeRun,
                        "discovery_send", e, token.IsCancellationRequested);
                    throw;
                }
                long sent = Interlocked.Increment(ref offers);
                if (sent == 1 || sent % 60 == 0)
                {
                    output.WriteLine($"discovery_offer_sent: count={sent} remote={request.RemoteEndPoint} receiverId={Convert.ToHexString(identity)}");
                    flightRecorder?.Event("discovery_offer_sent", ("count", sent), ("remote", request.RemoteEndPoint.ToString()),
                        ("receiverId", Convert.ToHexString(identity)));
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception e)
        {
            RuntimeFailureDiagnostics.Report(flightRecorder, output, runtimeRun,
                "discovery_loop_before_cleanup", e, token.IsCancellationRequested);
            throw;
        }
        finally
        {
            socket.Dispose();
            output.WriteLine($"discovery_stopped: offers={OffersSent} invalid_discovery_packet={InvalidPackets}");
            flightRecorder?.Event("discovery_stopped", ("offers", OffersSent), ("invalidDiscoveryPackets", InvalidPackets));
        }
    }
    public void Dispose() => socket.Dispose();
}
