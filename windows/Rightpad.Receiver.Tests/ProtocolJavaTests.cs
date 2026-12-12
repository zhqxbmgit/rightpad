using System.Diagnostics;
using System.Globalization;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static class ProtocolJavaTests
{
    private const ulong Run = 0xfedcba9876543210, Epoch = 0x8000000000000001, Rev = ulong.MaxValue;
    private const uint Session = 0x81020304, Seq = 0xfffffffe;
    private static readonly byte[] Id = Convert.FromHexString("00112233445566778899AABBCCDDEEFF");

    public static async Task RunAsync(string java, string classes)
    {
        var layout = RemoteLayoutProtocol.Encode(new(RemoteLayoutProtocol.Try, 0, 0, Run, Epoch, Rev,
            71, 1, 2, 3, 4, 0, 1200, 2600, [
                new(ControlDefinitions.All.Single(d => d.Behavior == ControlBehavior.Slide).Id, "", 0, new(100, 100, 80, 80)),
                new(RemoteLayoutClient.ModeId, "模式", 0, new(600, 720, 260, 1200))]));
        byte[] invalidLabel = [.. layout];
        invalidLabel[^1] = 0xff;
        Check(RemoteLayoutProtocol.Decode(invalidLabel) is null, "Windows rejects malformed UTF-8 label");
        var cancel = new TouchCancellation(Run, Session, Seq, Seq + 1);
        var outbound = new Dictionary<string, byte[]>
        {
            ["offer"] = DiscoveryCodec.Offer(Epoch, Id, DiscoveryCodec.LeftLabelCapability | DiscoveryCodec.BatteryStatusCapability),
            ["label"] = DiscoveryCodec.LeftLabelReply(Epoch, Id, "跳跃 A"),
            ["config"] = ControlConfigProtocol.Encode(Run, Epoch, Rev,
                new() { B = new(.1, 50, 1, 2000), X = new(50, .1, 12.3, 200, 50) }),
            ["defaults"] = ControlConfigProtocol.Encode(Run, Epoch, Rev, VirtualControlsSettings.Default),
            ["status"] = StatusProtocol.Encode(new(Run, Epoch, Rev, ReceiverState.Running,
                StatusFlags.MouseInputHealthy | StatusFlags.GamepadFailurePresent)),
            ["layout"] = layout,
            ["invalidLabel"] = invalidLabel,
            ["click"] = HapticFeedbackCodec.Encode(new(Run, Session, Seq)),
            ["ack"] = TouchCancellationProtocol.Acknowledge(cancel),
            ["driving"] = DrivingContactProtocol.Query(Run, Epoch, 12345),
            ["legacy"] = ModeProtocol.Reply(Run, Epoch, 0, true),
            ["climb"] = ModeGestureProtocol.Reply(Run, Epoch, 0, true, new ModeBinding
                { Purpose = ModePurpose.Climb, Gesture = new() { FirstWidthDp = 1.5, SecondWidthDp = 50 } }, Rev, 71)
        };
        var frames = await Exchange(java, classes, outbound);
        Check(DiscoveryCodec.TryDiscover(frames["discover"], out ulong nonce) && nonce == Epoch, "discovery nonce");
        Check(DiscoveryCodec.TryLeftLabelRequest(frames["labelRequest"], out nonce) && nonce == Epoch, "label request");
        Check(DiscoveryCodec.TryBatteryStatus(frames["battery"], Id, out var battery) &&
            battery == new PhoneBatteryReport(Epoch, 2, true, 73), "Samsung battery and role");
        Check(ControlConfigProtocol.TryDecodeRequest(frames["request"], out var request) &&
            request == new ControlConfigRequest(Run, Epoch, Rev), "RPCT acknowledgement");
        Check(frames["layout"].SequenceEqual(layout), "Try with empty and Chinese labels round trips byte for byte");
        Check(DrivingContactProtocol.Decode(frames["driving"], out var report) &&
            report == new DrivingContactReport(Run, Epoch, 12345, 2, Seq, Session, 2.75f), "driving report");
        Check(TouchCancellationProtocol.TryDecode(frames["cancel"], out var received) && received == cancel, "cancel identity");
        Check(PacketDecoder.TryDecode(frames["heartbeat"], out var heartbeat, out _) &&
            heartbeat!.Header == new PacketHeader(2, TouchEventType.Heartbeat, 0, 0, 0, Run), "heartbeat");
        Check(PacketDecoder.TryDecode(frames["move"], out var move, out _) &&
            move!.Header == new PacketHeader(2, TouchEventType.Move, 2, Session, Seq, Run) &&
            move.Samples.SequenceEqual(new TouchSample[] { new(Epoch, -3.5f, 7.25f), new(Epoch + 1, 1, -2) }),
            "historical MOVE timestamps and coordinates");
        Check(PacketDecoder.TryDecodeMotionProfile(frames["profile"], out var profile) &&
            profile == new MotionProfilePacket(Run, Seq, MotionProfile.Cinematic), "motion profile");
        var pad = new XboxGamepadState(XboxGamepadButtons.B | XboxGamepadButtons.DpadRight,
            255, 17, short.MinValue, short.MaxValue, -2, 3);
        Check(PacketDecoder.TryDecodeGamepad(frames["pad"], out var down, out _) &&
            down == new GamepadStatePacket(Run, Seq, pad, 200), "pad buttons, axes, triggers, dwell");
        Check(PacketDecoder.TryDecodeGamepad(frames["neutral"], out var neutral, out _) &&
            neutral == new GamepadStatePacket(Run, Seq + 1, default, 0, true), "pad safety neutral");
        Check(ModeProtocol.TryDecode(frames["legacy"], out var legacy) &&
            legacy == new ModeContact(Run, Epoch, 1, 1, ModeContactPhase.Down), "legacy Mode DOWN");
        var geometry = new ModeGeometry(71, 1200, 2600, 3, new(600, 720, 260, 1200), 0, 90, 1200, 2600);
        Check(ModeGestureProtocol.TryDecode(frames["idle"], out var idle) &&
            idle == new ModeContact(Run, Epoch, 0, 0, ModeContactPhase.Idle, Rev, 0, geometry), "extended Mode geometry");
        Check(ModeAimPacket.TryDecode(frames["aim"], out var aim) &&
            aim is { Generation: Epoch, Transition: 1, Contact: 1, Revision: Rev, Geometry: 71 } &&
            aim.Touch.Header == new PacketHeader(2, TouchEventType.Down, 1, Session, Seq, Run) &&
            aim.Touch.Samples.Single() == new TouchSample(9876, 650, 800), "climb raw M envelope");
        Console.WriteLine($"JAVA PASS production codecs: {outbound.Count} Windows to Java, {frames.Count} Java to Windows");
    }

    private static async Task<Dictionary<string, byte[]>> Exchange(string java, string classes,
        Dictionary<string, byte[]> outbound)
    {
        var start = new ProcessStartInfo(java)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true,
            ArgumentList = { "-cp", classes, "com.rightpad.capture.ProtocolPeer" }
        };
        foreach (long value in new long[] { DiscoveryCodec.Port, HapticFeedbackCodec.Port,
            ModeSession.Lease.Ticks * 100, GamepadSessionProcessor.Lease.Ticks * 100,
            UdpReceiver.PresenceTimeout.Ticks * 100, StatusProtocol.RefreshInterval.Ticks * 100 })
            start.ArgumentList.Add(value.ToString(CultureInfo.InvariantCulture));

        using var process = Process.Start(start)!;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(deadline.Token);
            foreach (var (name, bytes) in outbound)
                await process.StandardInput.WriteLineAsync($"{name} {Convert.ToHexString(bytes)}".AsMemory(), deadline.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(deadline.Token);
            Equal(0, process.ExitCode, "Java codec checks");
            return (await output).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Split(' ', 2)).ToDictionary(parts => parts[0], parts => Convert.FromHexString(parts[1]));
        }
        finally
        {
            if (!process.HasExited) process.Kill();
        }
    }
}
