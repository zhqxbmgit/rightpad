package com.rightpad.capture;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;
import java.util.HashMap;
import java.util.HexFormat;
import java.util.Map;

// One bounded batch over stdin/stdout. Only production codecs handle the datagrams.
public final class ProtocolPeer {
    private static final long RUN = 0xfedcba9876543210L, EPOCH = 0x8000000000000001L, REV = -1L;
    private static final long SESSION = 0x81020304L, SEQ = 0xfffffffeL;
    private static final Map<String,byte[]> frames = new HashMap<>();

    private static void check(boolean ok, String name) {
        if (!ok) throw new AssertionError(name);
    }
    private static byte[] get(String name) {
        return java.util.Objects.requireNonNull(frames.get(name), name);
    }
    private static void send(String name, byte[] data) {
        System.out.println(name + " " + HexFormat.of().formatHex(data));
    }
    private static byte[] shortBuffer(byte[] data) { return Arrays.copyOf(data, data.length - 1); }

    public static void main(String[] args) throws Exception {
        var input = new BufferedReader(new InputStreamReader(System.in, StandardCharsets.US_ASCII));
        for (String line; (line = input.readLine()) != null;) {
            var pair = line.split(" ", 2);
            frames.put(pair[0], HexFormat.of().parseHex(pair[1]));
        }
        check(DiscoveryProtocol.PORT == Integer.parseInt(args[0]) && HapticFeedbackProtocol.PORT == Integer.parseInt(args[1]),
                "discovery and feedback ports");
        check(ModeContactStream.LEASE_NS == Long.parseLong(args[2]) &&
                GamepadSendState.REFRESH_NS < Long.parseLong(args[3]) &&
                HeartbeatSchedule.INTERVAL_NS < Long.parseLong(args[4]) &&
                InputHealthTracker.STALE_NS > Long.parseLong(args[5]), "lease and refresh intervals");
        discovery();
        config();
        touch();
        modes();
    }

    private static void discovery() {
        byte[] b = get("offer");
        var offer = DiscoveryProtocol.offer(b, b.length, EPOCH);
        check(offer != null && offer.hasLeftLabel && offer.hasBatteryStatus &&
                offer.identity().equals("00112233445566778899aabbccddeeff"), "offer and opaque ID");
        byte[] label = get("label");
        check("跳跃 A".equals(DiscoveryProtocol.leftLabel(label, label.length, EPOCH, offer.receiverId)), "left label");
        send("discover", DiscoveryProtocol.discover(EPOCH));
        send("labelRequest", DiscoveryProtocol.leftLabelRequest(EPOCH));
        send("battery", DiscoveryProtocol.batteryStatus(EPOCH, offer.receiverId,
                DiscoveryProtocol.phoneModel("SM-G9910"), true, 73));
    }

    private static void config() {
        byte[] b = get("config");
        var c = ControlConfigProtocol.decode(b, b.length);
        check(c != null && c.version() == 2 && c.runId() == RUN && c.epoch() == EPOCH && c.revision() == REV &&
                new ControlConfigProtocol.Slide(1,500,1,2000).equals(c.records().get(ControlConfigProtocol.B_ID)) &&
                new ControlConfigProtocol.SlideLR(500,1,123,200,50).equals(c.lrRecords().get(ControlConfigProtocol.X_ID)),
                "config ID, range endpoints and tenths of dp");
        send("request", ControlConfigProtocol.request(c.runId(), c.epoch(), c.revision()));
        byte[] defaults = get("defaults");
        var slide = ControlConfigProtocol.decode(defaults, defaults.length).records().get(ControlConfigProtocol.B_ID).gesture(3);
        var local = SlideControlGesture.Config.phaseOne(3);
        check(slide.upThresholdPx == local.upThresholdPx && slide.downThresholdPx == local.downThresholdPx &&
                slide.tapHoldMs == local.tapHoldMs && slide.longPressMs == local.longPressMs, "B fallback defaults");
        byte[] status = get("status");
        check(new StatusProtocol.Snapshot(RUN, EPOCH, REV, StatusProtocol.RUNNING,
                StatusProtocol.MOUSE_HEALTHY | StatusProtocol.GAMEPAD_FAILURE).equals(StatusProtocol.decode(status, status.length)),
                "receiver state and flags");
        var defs = ScreenControlDefinition.rightHand(3);
        byte[] layout = get("layout");
        var decoded = RemoteLayoutProtocol.decode(layout, layout.length);
        check(decoded != null && decoded.kind() == RemoteLayoutProtocol.TRY &&
                decoded.items().get(0).id().equals(defs.get(0).id) && defs.get(0).protocolId == ControlConfigProtocol.B_ID &&
                decoded.items().get(1).id().equals(ScreenControlRouter.MODE_ID) &&
                decoded.items().get(1).label().equals("模式") && decoded.items().get(0).label().isEmpty(), "stable layout IDs");
        send("layout", RemoteLayoutProtocol.encode(decoded));
        byte[] invalid = get("invalidLabel");
        check(RemoteLayoutProtocol.decode(invalid, invalid.length) == null, "malformed UTF-8 label");
    }

    private static void touch() {
        byte[] ack = get("ack"), click = get("click"), query = get("driving");
        var cancel = new TouchCancellation(RUN, SESSION, SEQ, SEQ + 1, 0);
        check(cancel.matches(TouchCancellation.decode(ack, ack.length)) &&
                TouchCancellation.decode(shortBuffer(ack), ack.length) == null, "cancel ACK and buffer bound");
        var feedback = HapticFeedbackProtocol.decode(click, click.length);
        check(feedback != null && feedback.runId == RUN && feedback.sessionId == SESSION && feedback.upSequence == SEQ, "click");
        var q = DrivingContactProtocol.decode(query, query.length);
        check(q != null && q.run() == RUN && q.cookie() == EPOCH && q.stamp() == 12345 &&
                DrivingContactProtocol.decode(shortBuffer(query), query.length) == null, "driving query and buffer bound");
        send("driving", DrivingContactProtocol.report(q, new DrivingContactProtocol.Edge(2, SEQ, SESSION), 2.75f));
        send("cancel", cancel.claim(0));
        send("heartbeat", ProtocolV2Encoder.heartbeat(RUN));
        send("move", ProtocolV2Encoder.encode(new TouchSample[] {
                new TouchSample(-3.5f, 7.25f, EPOCH, TouchSample.Action.MOVE, 0, SESSION, true),
                new TouchSample(1, -2, EPOCH+1, TouchSample.Action.MOVE, 0, SESSION, false)
        }, SEQ, RUN));
        send("profile", MotionProfileProtocol.encode(RUN, SEQ, 1));
        var pad = new GamepadState(GamepadState.B | GamepadState.DPAD_RIGHT, 255, 17,
                Short.MIN_VALUE, Short.MAX_VALUE, (short)-2, (short)3);
        send("pad", GamepadProtocol.encode(RUN, SEQ, new GamepadStateSubmission(pad, 200, false)));
        send("neutral", GamepadProtocol.encode(RUN, SEQ + 1, GamepadStateSubmission.safety()));
    }

    private static void modes() {
        byte[] legacy = get("legacy"), climb = get("climb");
        var mode = new ModeContactStream();
        mode.reply(ModeContactStream.decode(legacy, legacy.length), 0);
        check(mode.down(1), "legacy mode");
        send("legacy", mode.claim(RUN, 2));
        var reply = ModeContactStream.decode(climb, climb.length);
        check(reply != null && reply.run() == RUN && reply.purpose() == ModeContactStream.FIRE_AND_AIM &&
                reply.firstDp() == 1.5f && reply.secondDp() == 50 && reply.revision() == REV &&
                ModeContactStream.decode(shortBuffer(climb), climb.length) == null, "climb compatibility and buffer bound");
        var stream = new ModeContactStream();
        stream.geometry(new ModeFixedRegions.Geometry(71, 1200, 2600, 3, new ControlRect(600, 720, 260, 1200), 0, 90, 1200, 2600));
        stream.reply(reply, 0);
        send("idle", stream.claim(RUN, 1));
        var down = new TouchSample(650, 800, 9876, TouchSample.Action.DOWN, 0, SESSION, false);
        var frame = ProtocolV2Encoder.encode(new TouchSample[]{down}, SEQ, RUN, ModeContactStream.AIM_HEADER);
        check(stream.aimDown(2, 650, 800, frame), "climb accepts raw M");
        send("aim", stream.claim(RUN, 3));
    }
}
