using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class DiscoveryTests
{
    private sealed class MemoryStorage : IFlightRecordStorage
    {
        public readonly System.Collections.Concurrent.ConcurrentQueue<string> Lines = new();
        public void WriteLine(string line) => Lines.Enqueue(line);
        public void Dispose() { }
    }
    private static readonly byte[] Id = Enumerable.Range(0, 16).Select(i => (byte)i).ToArray();
    public static async Task BatteryLevels()
    {
        var levels = new PhoneBatteryLevels();
        using var server = new DiscoveryResponder(new(IPAddress.Loopback, 0), Id, TextWriter.Null, batteries: levels);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var loop = server.RunAsync(cancel.Token);
        using var phone = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        try
        {
            async Task<uint> Probe(ulong nonce)
            {
                await phone.SendAsync(DiscoveryCodec.Discover(nonce), server.LocalEndpoint);
                var offer = (await phone.ReceiveAsync(cancel.Token)).Buffer;
                return BinaryPrimitives.ReadUInt32LittleEndian(offer.AsSpan(36));
            }
            Equal(0u, await Probe(70), "ordinary discovery in the tray does not ask for a battery packet");
            levels.SetOverviewActive(true);
            Equal(DiscoveryCodec.BatteryStatusCapability, await Probe(71), "viewing the overview requests a sample");
            var packet = Convert.FromHexString("52504144010600004700000000000000000102030405060708090a0b0c0d0e0f01024d00");
            foreach (var (offset, value) in new (int, byte)[] { (0, 0), (4, 2), (5, 5), (6, 1), (16, 99), (32, 3), (33, 0), (34, 101), (35, 1) })
            {
                var bad = (byte[])packet.Clone(); bad[offset] = value;
                Check(!DiscoveryCodec.TryBatteryStatus(bad, Id, out _), "invalid report at " + offset);
            }
            Check(!DiscoveryCodec.TryBatteryStatus(packet[..35], Id, out _) && !DiscoveryCodec.TryBatteryStatus([..packet, 0], Id, out _), "strict length");
            await phone.SendAsync(packet, server.LocalEndpoint);
            while (levels.Read(System.Diagnostics.Stopwatch.GetTimestamp()).Right?.Percent != 77)
                await Task.Delay(10, cancel.Token);
            Equal(0u, await Probe(72), "a successful sample silences the next offer");
            levels.SetOverviewActive(true, refresh: true);
            Equal(DiscoveryCodec.BatteryStatusCapability, await Probe(73), "manual refresh requests a new sample");
            levels.SetOverviewActive(false);
            Equal(0u, await Probe(74), "leaving the overview immediately stops requests");
            packet[34] = 255;
            Check(DiscoveryCodec.TryBatteryStatus(packet, Id, out var unknown) && unknown.Percent is null, "unknown is distinct from zero");
        }
        finally { cancel.Cancel(); await loop; }

    }

    public static void BatteryDemand()
    {
        var clocked = new PhoneBatteryLevels();
        var samsung = new IPEndPoint(IPAddress.Loopback, 1234);
        var xiaomi = new IPEndPoint(IPAddress.Loopback, 2345);
        long second = System.Diagnostics.Stopwatch.Frequency;
        clocked.SetOverviewActive(true);
        Check(clocked.ShouldRequest(samsung, 1, second) && clocked.ShouldRequest(xiaomi, 2, second), "one request per phone");
        clocked.Receive(samsung, new(2, 1, false, 77), second);
        Check(clocked.Read(second) == default, "different phone or older nonce cannot assign a reading");
        clocked.Receive(samsung, new(1, 2, true, 0), second);
        clocked.Receive(xiaomi, new(2, 1, true, 100), second);
        var both = clocked.Read(second);
        Check(both.Left?.Percent == 0 && both.Right?.Percent == 100, "physical handsets keep their cards across role changes");
        Check(!clocked.ShouldRequest(samsung, 1, 2 * second), "duplicate discovery is quiet");
        clocked.Receive(samsung, new(1, 2, true, 28), 2 * second);
        Check(clocked.Read(2 * second).Left?.Percent == 0, "duplicate cannot overwrite or renew a reading");
        for (int i = 2; i <= 3602; i++)
            Check(!clocked.ShouldRequest(xiaomi, (ulong)i + 10, i * second), "an hour on the overview needs no more samples");
        long now = 3602 * second;
        clocked.Receive(xiaomi, new(3, 1, false, 14), now);
        both = clocked.Read(now);
        Check(both.Left is null && both.Right?.Percent == 100, "discovery liveness expires only the silent phone");
        Check(clocked.ShouldRequest(samsung, 4, now), "reconnection while viewing reads the returning phone once");
        clocked.SetOverviewActive(false);
        clocked.Receive(samsung, new(4, 2, true, 28), now);
        Check(clocked.Read(now) == default && !clocked.ShouldRequest(samsung, 5, now), "off-page traffic cannot set a sample");
        clocked.SetOverviewActive(true);
        Check(!clocked.ShouldRequest(samsung, 4, now), "a duplicate from the previous viewing cannot reopen the old offer");
        Check(clocked.ShouldRequest(samsung, 6, now) && clocked.ShouldRequest(xiaomi, 7, now), "both phones are sampled on the next viewing");
        clocked.Receive(xiaomi, new(7, 1, false, null), now);
        Check(clocked.Read(now).Right is { Percent: null } && !clocked.ShouldRequest(xiaomi, 8, now), "unknown percentage is a completed response");
        Check(clocked.ShouldRequest(samsung, 9, now + second) && clocked.ShouldRequest(samsung, 10, now + 2 * second)
            && !clocked.ShouldRequest(samsung, 11, now + 3 * second), "missing packets have a bounded retry budget");
        clocked.Receive(samsung, new(10, 2, true, 42), now + 5 * second);
        Check(clocked.Read(now + 5 * second).Left == null, "expired requests are ignored");
        clocked.SetOverviewActive(true, refresh: true);
        Check(clocked.ShouldRequest(samsung, 12, now + 5 * second), "manual refresh retries a missing reading");
    }

    public static async Task BatteryViewLifecycle()
    {
        var store = new RuntimeSettingsStore();
        var runtime = new ReceiverRuntime(store, TextWriter.Null, MouseBackend.SendInput, new(IPAddress.Loopback, 0), rawMouse: false);
        var model = new MainViewModel(runtime, new(store, new(Path.Combine(Path.GetTempPath(), "battery-view-unused.json"))), null!);
        var phone = new IPEndPoint(IPAddress.Loopback, 1234);
        try
        {
            model.SetWindowForeground(true);
            await model.StartAsync();
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            var first = runtime.PhoneBatteries!;
            Check(model.CanRefreshBatteries && first.ShouldRequest(phone, 1, now), "foreground overview also applies on receiver startup");
            first.Receive(phone, new(1, 2, true, 63), now);
            model.Refresh();
            Check(model.LeftBatteryPercent == 63 && !first.ShouldRequest(phone, 2, now), "UI ticks reuse the sample");
            model.CurrentPage = ReceiverPage.LeftHand;
            Check(!model.CanRefreshBatteries && !first.ShouldRequest(phone, 3, now), "other pages suspend requests");
            model.CurrentPage = ReceiverPage.Overview;
            Check(first.ShouldRequest(phone, 4, now), "return to overview requests anew");
            model.SetWindowForeground(false);
            Check(!first.ShouldRequest(phone, 5, now), "inactive windows do not request");
            model.SetWindowForeground(true);
            Check(first.ShouldRequest(phone, 6, now), "restoring the receiver requests once");
            await runtime.StopAsync();
            await model.StartAsync();
            Check(runtime.PhoneBatteries != first && runtime.PhoneBatteries!.ShouldRequest(phone, 7, now)
                && !first.ShouldRequest(phone, 7, now), "restarted receiver uses its own viewing session");
        }
        finally { await runtime.StopAsync(); }
    }

    public static async Task LeftLabel()
    {
        var saved = new RuntimeSettingsStore(RuntimeSettings.Default with { LeftFaceButton = XboxGamepadButtons.B });
        using var server = new DiscoveryResponder(new(IPAddress.Loopback, 0), Id, TextWriter.Null,
            leftLabel: () => saved.Current.LeftBeaconLabel);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var loop = server.RunAsync(cancel.Token);
        using var phone = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        try
        {
            var request = DiscoveryCodec.Discover(71);
            await phone.SendAsync(request, server.LocalEndpoint);
            var offer = (await phone.ReceiveAsync(cancel.Token)).Buffer;
            Check(DiscoveryCodec.TryOffer(offer, 71, out var id) && id.SequenceEqual(Id) &&
                BinaryPrimitives.ReadUInt32LittleEndian(offer.AsSpan(36)) == DiscoveryCodec.LeftLabelCapability,
                "legacy offer remains valid and advertises optional left label");
            request[5] = 3;
            async Task Verify(string expected)
            {
                await phone.SendAsync(request, server.LocalEndpoint);
                byte[] reply = (await phone.ReceiveAsync(cancel.Token)).Buffer;
                Equal("52504144010400004700000000000000000102030405060708090A0B0C0D0E0F", Convert.ToHexString(reply.AsSpan(0, 32)), "label identity and query nonce");
                Equal(expected, System.Text.Encoding.UTF8.GetString(reply.AsSpan(32)), "actual committed label");
            }
            var move = saved.Current with { LeftMoveEnabled = true };
            await Verify("当前按键 B");
            saved.Publish(move);
            await Verify("MOVE · Xbox 360 左摇杆");
            saved.Publish(move with { LeftMoveOutput = LeftMoveOutputMode.KeyboardWasd });
            await Verify("MOVE · 键盘 WASD");
            foreach (var key in ModeKeys.LeftButtons)
            {
                var custom = RuntimeSettings.Default with { LeftCustomEnabled = true, LeftCustomBinding = new(key.Kind, key.Id) };
                Equal(custom.LeftCustomBinding.DisplayName, custom.LeftBeaconLabel, "custom catalog name");
                Check(DiscoveryCodec.LeftLabelReply(71, Id, custom.LeftBeaconLabel).Length <= 160, "custom label fits wire limit");
            }
            var mouse = ModeKeys.LeftButtons.First(k => k.Kind == ModeBindingKind.Mouse);
            var binding = new LeftButtonBinding(mouse.Kind, mouse.Id);
            saved.Publish(RuntimeSettings.Default with { LeftCustomEnabled = true, LeftCustomBinding = binding });
            await Verify(binding.DisplayName);
            foreach (var button in new[] { XboxGamepadButtons.A, XboxGamepadButtons.B, XboxGamepadButtons.X, XboxGamepadButtons.Y })
                Equal("当前按键 " + button, (RuntimeSettings.Default with { LeftFaceButton = button }).LeftBeaconLabel, "face button");
            Equal(1L, server.OffersSent, "display queries are independent of discovery offers");
        }
        finally { cancel.Cancel(); await loop; }
    }

    public static void Codec()
    {
        const ulong nonce = 0xFEDCBA9876543210;
        byte[] discover = DiscoveryCodec.Discover(nonce), offer = DiscoveryCodec.Offer(nonce, Id);
        Equal(16, discover.Length, "DISCOVER exact size");
        Equal(40, offer.Length, "OFFER exact size");
        Equal("52504144010100001032547698BADCFE", Convert.ToHexString(discover), "golden LE request");
        Check(DiscoveryCodec.TryDiscover(discover, out ulong decoded) && decoded == nonce, "nonce round trip");
        Check(DiscoveryCodec.TryOffer(offer, nonce, out var id) && id.SequenceEqual(Id), "opaque ID, port, protocol round trip");
        Equal((ushort)50000, BinaryPrimitives.ReadUInt16LittleEndian(offer.AsSpan(32)), "touch port");
        Check(!DiscoveryCodec.TryOffer(offer, nonce + 1, out _), "nonce mismatch");
        for (int size = 0; size <= 80; size++)
        {
            if (size != 16) Check(!DiscoveryCodec.TryDiscover(discover.Concat(new byte[80]).Take(size).ToArray(), out _), "bad request size");
            if (size != 40) Check(!DiscoveryCodec.TryOffer(offer.Concat(new byte[80]).Take(size).ToArray(), nonce, out _), "bad offer size");
        }
        foreach (int offset in new[] { 0, 1, 2, 3, 4, 5, 6, 7 })
        {
            var invalid = (byte[])discover.Clone(); invalid[offset] ^= 0x80;
            Check(!DiscoveryCodec.TryDiscover(invalid, out _), "invalid request field " + offset);
        }
        foreach (int offset in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 32, 33, 34, 35 })
        {
            var invalid = (byte[])offer.Clone(); invalid[offset] ^= 0x80;
            Check(!DiscoveryCodec.TryOffer(invalid, nonce, out _), "invalid offer field " + offset);
        }
        offer[39] = 128;
        Check(DiscoveryCodec.TryOffer(offer, nonce, out _), "unknown capabilities informational");
    }
    public static async Task Identity()
    {
        string directory = Path.Combine(Path.GetTempPath(), "rightpad-discovery-tests-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "receiver-id");
        var diagnostics = new List<string>();
        try
        {
            var first = ReceiverIdentityStore.Load(path, diagnostics.Add);
            Equal(16, first.Length, "first create");
            Equal(32, File.ReadAllText(path).Length, "exact file format");
            Check(first.SequenceEqual(ReceiverIdentityStore.Load(path, diagnostics.Add)), "restart persistence");
            File.WriteAllText(path, Convert.ToHexString(Id).ToLowerInvariant());
            Check(Id.SequenceEqual(ReceiverIdentityStore.Load(path, diagnostics.Add)), "valid exact reload");
            File.WriteAllText(path, "bad identity");
            var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => ReceiverIdentityStore.Load(path, _ => { }))));
            Check(results.All(value => value.SequenceEqual(results[0])), "atomic race repair");
            File.WriteAllText(path, new string('z', 32));
            ReceiverIdentityStore.Load(path, diagnostics.Add);
            Check(diagnostics.Contains("receiver_id_corrupt_replaced"), "diagnostic repair");
            File.Delete(path);
            results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => ReceiverIdentityStore.Load(path, _ => { }))));
            Check(results.All(value => value.SequenceEqual(results[0])), "atomic race first create");
            Equal(1, Directory.GetFiles(directory).Length, "no temp remnants");
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
    }
    public static async Task Responder()
    {
        var storage = new MemoryStorage();
        using var recorder = new FlightRecorder(storage);
        using var responder = new DiscoveryResponder(new(IPAddress.Loopback, 0), Id, TextWriter.Null, recorder);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var task = responder.RunAsync(cancel.Token);
        using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        await client.SendAsync(new byte[100], responder.LocalEndpoint);
        await RuntimeTests.Until(() => responder.InvalidPackets == 1);
        for (ulong nonce = 0; nonce < 5; nonce++)
        {
            await client.SendAsync(DiscoveryCodec.Discover(nonce), responder.LocalEndpoint);
            var received = await client.ReceiveAsync(cancel.Token);
            Check(DiscoveryCodec.TryOffer(received.Buffer, nonce, out var id) && id.SequenceEqual(Id), "valid response / nonce / stable identity");
            Equal(responder.LocalEndpoint, received.RemoteEndPoint, "unicast source");
        }
        Equal(5L, responder.OffersSent, "invalid request ignored");
        using (var transient = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            await transient.SendAsync(DiscoveryCodec.Discover(900), responder.LocalEndpoint);
        await Task.Delay(100); // The phone may close its reply port on pause before an OFFER arrives.
        await client.SendAsync(DiscoveryCodec.Discover(901), responder.LocalEndpoint);
        var afterClosedClient = await client.ReceiveAsync(cancel.Token);
        Check(DiscoveryCodec.TryOffer(afterClosedClient.Buffer, 901, out _), "closed probe source does not stop responder");
        cancel.Cancel();
        await task;
        using var rebound = new UdpClient(responder.LocalEndpoint);
        await RuntimeTests.Until(() => storage.Lines.Any(line => line.Contains("discovery_stopped")));
        foreach (string name in new[] { "discovery_started", "discovery_offer_sent", "invalid_discovery_packet", "discovery_stopped" })
            Check(storage.Lines.Any(line => line.Contains(name)), "production Flight Recorder event " + name);
        Equal(1, storage.Lines.Count(line => line.Contains("discovery_offer_sent")), "normal probes are rate-limited in production diagnostics");
    }
    public static async Task DeadRequesterRecovery()
    {
        using var log = new UdpReceiverTests.ObservedOutput();
        using var responder = new DiscoveryResponder(new(IPAddress.Loopback, 0), Id, log);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        // Queue a real DISCOVER before running the loop; its reply port is already closed when OFFER is sent.
        using (var dead = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            await dead.SendAsync(DiscoveryCodec.Discover(100), responder.LocalEndpoint);
        var loop = responder.RunAsync(cancel.Token);
        try
        {
            await log.WaitFor(s => s.StartsWith("discovery_receive_connection_reset:"));
            Check(!loop.IsCompleted && !cancel.IsCancellationRequested, "real receive loop survives kernel ConnectionReset");
            using var second = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            await second.SendAsync(DiscoveryCodec.Discover(101), responder.LocalEndpoint);
            var offer = await second.ReceiveAsync(cancel.Token);
            Check(DiscoveryCodec.TryOffer(offer.Buffer, 101, out var id) && id.SequenceEqual(Id), "new client gets correct OFFER");
            Equal(responder.LocalEndpoint, offer.RemoteEndPoint, "same responder socket remains bound and serves new client");
            Equal(2L, responder.OffersSent, "dead requester did not kill shared responder");
        }
        finally { cancel.Cancel(); await loop; }
        using var rebound = new UdpClient(responder.LocalEndpoint);
        Equal(1, log.Lines.Count(s => s.StartsWith("discovery_receive_connection_reset:")), "minimal diagnostic");
    }

    public static async Task NonResetReceiveFailure()
    {
        using var responder = new DiscoveryResponder(new(IPAddress.Loopback, 0), Id, TextWriter.Null);
        // A real, controllable receive-side SocketException; no production wrapper or injection hook.
        var socket = (UdpClient)typeof(DiscoveryResponder).GetField("socket",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(responder)!;
        socket.Client.Shutdown(SocketShutdown.Receive);
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try { await responder.RunAsync(cancel.Token); throw new InvalidOperationException("non-reset receive error was swallowed"); }
        catch (SocketException e)
        {
            Equal(SocketError.Shutdown, e.SocketErrorCode, "only ConnectionReset is recoverable; Shutdown propagates");
            Check(!cancel.IsCancellationRequested, "failure propagates without waiting for stop");
        }
        using var rebound = new UdpClient(responder.LocalEndpoint);
    }

    public static async Task RuntimeLifecycle()
    {
        using var reserve = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var discoveryEndpoint = (IPEndPoint)reserve.Client.LocalEndPoint!;
        reserve.Dispose();
        var runtime = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.SendInput, new(IPAddress.Loopback, 0), rawMouse: false,
            discoveryEndpoint: discoveryEndpoint, identityFactory: () => Id);
        Check(runtime.DiscoveryEndpoint is null, "not advertised before startup");
        using (var before = new UdpClient(discoveryEndpoint)) { }
        try
        {
            await runtime.StartAsync();
            Equal(ReceiverState.Running, runtime.CaptureSnapshot().RuntimeState, "ready");
            using var client = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            using var deadline = new CancellationTokenSource(3000);
            await client.SendAsync(DiscoveryCodec.Discover(42), runtime.DiscoveryEndpoint!);
            var offer = await client.ReceiveAsync(deadline.Token);
            Check(DiscoveryCodec.TryOffer(offer.Buffer, 42, out _), "advertised only with touch bound");
            await client.SendAsync(PresenceTests.Heartbeat(22), runtime.LocalEndpoint!);
            await RuntimeTests.Until(() => runtime.CaptureSnapshot().HeartbeatPackets == 1);
            Equal(0L, runtime.CaptureSnapshot().InvalidCount, "discovery does not enter touch decoder");
            var touchEndpoint = runtime.LocalEndpoint!;
            await runtime.StopAsync();
            using var touchRebound = new UdpClient(touchEndpoint);
            using var discoveryRebound = new UdpClient(discoveryEndpoint);
        }
        finally { await runtime.StopAsync(); }
        // Failed touch bind must never acquire the discovery port.
        using var occupied = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var failed = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.SendInput, (IPEndPoint)occupied.Client.LocalEndPoint!, rawMouse: false,
            discoveryEndpoint: discoveryEndpoint, identityFactory: () => Id);
        await failed.StartAsync();
        Equal(ReceiverState.Error, failed.CaptureSnapshot().RuntimeState, "touch bind fails");
        Check(failed.DiscoveryEndpoint is null, "no advertising on failed touch bind");
        using var free = new UdpClient(discoveryEndpoint);
        // Failed discovery bind must also release touch and leave a truthful Error.
        var discoveryFailed = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.SendInput, new(IPAddress.Loopback, 0), rawMouse: false,
            discoveryEndpoint: discoveryEndpoint, identityFactory: () => Id);
        await discoveryFailed.StartAsync();
        Equal(ReceiverState.Error, discoveryFailed.CaptureSnapshot().RuntimeState, "discovery bind error");
        using var released = new UdpClient(discoveryFailed.LocalEndpoint!);
    }

    public static async Task RuntimeErrorCleanup()
    {
        var runtime = new ReceiverRuntime(new(), TextWriter.Null, MouseBackend.SendInput, new(IPAddress.Loopback, 0),
            mouseFactory: () => new WindowsMouseOutput((uint count, ref WindowsMouseOutput.NativeInput input, int size) => 0, () => 5),
            discoveryEndpoint: new(IPAddress.Loopback, 0), identityFactory: () => Id);
        try
        {
            await runtime.StartAsync();
            var touch = runtime.LocalEndpoint!;
            var discovery = runtime.DiscoveryEndpoint!;
            using var sender = new UdpClient();
            await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Down, 1, 0, new TouchSample(0, 0, 0)), touch);
            await sender.SendAsync(PacketDecoderTests.Encode(TouchEventType.Move, 1, 1, new TouchSample(1, 1, 0)), touch);
            await RuntimeTests.Until(() => runtime.Completion.IsCompleted);
            Equal(ReceiverState.Error, runtime.CaptureSnapshot().RuntimeState, "output failure is Runtime Error");
            using var touchReleased = new UdpClient(touch);
            using var discoveryReleased = new UdpClient(discovery);
        }
        finally { await runtime.StopAsync(); }
    }
}
