package com.rightpad.capture;

import java.net.DatagramSocket;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.SocketTimeoutException;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.util.Arrays;
import java.util.concurrent.TimeUnit;

import static com.rightpad.capture.UdpTouchSenderTest.check;
import static com.rightpad.capture.UdpTouchSenderTest.receiveRaw;

/** Exercise the production sender and worker on loopback without an Android device. */
public final class ModeSenderLifecycleTests {
    private static final long GENERATION = 123;
    private static final ModeFixedRegions.Geometry GEOMETRY = new ModeFixedRegions.Geometry(
            1, 1200, 2670, 3, new ControlRect(600, 772, 264, 1881), 0, 90, 1200, 2670);

    private static DatagramSocket receiver() throws Exception {
        var socket = new DatagramSocket(0, InetAddress.getLoopbackAddress());
        socket.setSoTimeout(2000);
        return socket;
    }

    private static InetSocketAddress target(DatagramSocket socket) {
        return new InetSocketAddress(socket.getLocalAddress(), socket.getLocalPort());
    }

    private static void reply(UdpTouchSender sender, long run, long generation, long ack, boolean ready) {
        sender.modeReply(new ModeContactStream.Reply(run, generation, ack, ready, 2, 0, 8, 10, 1, GEOMETRY.identity()));
    }

    private static boolean press(UdpTouchSender sender) {
        var down = new TouchSample(850, 800, System.nanoTime(), TouchSample.Action.DOWN, 0, 1, false);
        return sender.modeDown(down, true) == ModeContactStream.Admission.CONTROL;
    }

    private static long generation(byte[] packet) {
        return ByteBuffer.wrap(packet).order(ByteOrder.LITTLE_ENDIAN).getLong(10);
    }

    private static byte[] nextMode(DatagramSocket socket, long run, long generation, int phase) throws Exception {
        long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(2);
        while (System.nanoTime() < deadline) {
            byte[] packet = receiveRaw(socket);
            if (packet[1] != 10) continue;
            if (generation == GENERATION + 1 && generation(packet) == GENERATION &&
                    packet[26] == ModeContactStream.CANCEL && UdpTouchSenderTest.run(packet) == run) continue;
            check(UdpTouchSenderTest.run(packet) == run && generation(packet) == generation, "Mode wire identity");
            if (packet[26] == phase) return packet;
        }
        throw new AssertionError("missing Mode phase " + phase);
    }

    private static long sync(UdpTouchSender sender, DatagramSocket socket, boolean held) throws Exception {
        sender.modeGeometry(GEOMETRY);
        sender.setForeground(true);
        long run = sender.getSenderRunId();
        GamepadSenderTests.next(socket, 4);
        reply(sender, run, GENERATION, 0, false);
        nextMode(socket, run, GENERATION, ModeContactStream.IDLE);
        reply(sender, run, GENERATION, 0, true);
        if (held) {
            check(press(sender), "synchronized M admitted");
            nextMode(socket, run, GENERATION, ModeContactStream.DOWN);
            reply(sender, run, GENERATION, 1, true);
        }
        return run;
    }

    private static void pause(boolean held, boolean measure) throws Exception {
        try (var socket = receiver(); var sender = new UdpTouchSender(target(socket), null)) {
            long run = sync(sender, socket, held);
            sender.setForeground(false);
            sender.modeCancel(); // TouchCaptureView.stopCapture follows the activity pause.
            long start = System.nanoTime();
            int cancels = 0, neutrals = 0;
            byte[] first = null;
            for (int ms : measure ? new int[] {1000, 5000, 30000} : new int[] {400}) {
                long end = start + TimeUnit.MILLISECONDS.toNanos(ms);
                while (true) {
                    long remaining = end - System.nanoTime();
                    if (remaining <= 0) break;
                    socket.setSoTimeout((int) TimeUnit.NANOSECONDS.toMillis(remaining) + 1);
                    byte[] packet;
                    try { packet = receiveRaw(socket); }
                    catch (SocketTimeoutException timeout) { break; }
                    if (packet[1] == 5) {
                        check(Arrays.equals(packet, GamepadProtocol.encode(run, 0, GamepadStateSubmission.safety())),
                                "pause preserves safety neutral");
                        neutrals++;
                    } else if (packet[1] == 10 && packet[26] == ModeContactStream.CANCEL) {
                        check(UdpTouchSenderTest.run(packet) == run && generation(packet) == GENERATION, "cancel identity");
                        if (first == null) first = packet;
                        check(Arrays.equals(first, packet), "same cancellation on every attempt");
                        cancels++;
                    } else check(first == null, "no unrelated traffic after cancellation");
                }
                System.out.printf("pause held=%s elapsedMs=%d cancels=%d neutrals=%d%n", held, ms, cancels, neutrals);
            }
            check(neutrals == 3, "all safety copies sent");
            if (!measure) {
                check(cancels == 1, "one final Mode cancellation during pause");
                checkIdleDeadline(sender);
            }
        }
    }

    private static void checkIdleDeadline(UdpTouchSender sender) throws Exception {
        var gate = UdpTouchSender.class.getDeclaredField("sendGate");
        gate.setAccessible(true);
        var wait = UdpTouchSender.class.getDeclaredMethod("nextWaitNanosLocked", long.class, boolean.class);
        wait.setAccessible(true);
        synchronized (gate.get(sender)) {
            check((long) wait.invoke(sender, System.nanoTime(), false) == Long.MAX_VALUE,
                    "paused Mode does not schedule retries after final releases");
        }
    }

    private static void resumeAfterLostCancel() throws Exception {
        try (var socket = receiver(); var sender = new UdpTouchSender(target(socket), null)) {
            long run = sync(sender, socket, true);
            sender.setForeground(false);
            byte[] cancel = nextMode(socket, run, GENERATION, ModeContactStream.CANCEL);
            sender.modeCancel();
            reply(sender, run, GENERATION + 1, 0, true); // Listener is inactive while paused.
            check(!press(sender), "no input in background");
            sender.setForeground(true);
            reply(sender, run, GENERATION, 1, true);
            check(!press(sender), "stale ready cannot reopen the cancelled generation");
            for (int i = 0; i < 2; i++)
                check(Arrays.equals(cancel, nextMode(socket, run, GENERATION, ModeContactStream.CANCEL)),
                        "foreground retransmits the same cancellation until resynchronized");
            reply(sender, run, GENERATION + 1, 0, false);
            nextMode(socket, run, GENERATION + 1, ModeContactStream.IDLE);
            check(!press(sender), "new generation requires readiness");
            reply(sender, run, GENERATION + 1, 0, true);
            check(press(sender), "fresh M after resume");
            nextMode(socket, run, GENERATION + 1, ModeContactStream.DOWN);
        }
    }

    private static void switchAndClose() throws Exception {
        try (var old = receiver(); var current = receiver(); var sender = new UdpTouchSender(target(old), null)) {
            long run = sync(sender, old, true);
            sender.setTarget(target(current));
            nextMode(old, run, GENERATION, ModeContactStream.CANCEL);
            long fresh = sender.getSenderRunId();
            check(run != fresh, "target switch rotates run");
            reply(sender, run, GENERATION, 1, true);
            check(!press(sender), "retired reply cannot unlock new route");
            reply(sender, fresh, GENERATION, 0, false);
            nextMode(current, fresh, GENERATION, ModeContactStream.IDLE);
            reply(sender, fresh, GENERATION, 0, true);
            check(press(sender), "new target admits M");
            nextMode(current, fresh, GENERATION, ModeContactStream.DOWN);
            sender.close();
            nextMode(current, fresh, GENERATION, ModeContactStream.CANCEL);
        }
    }

    public static void main(String[] args) throws Exception {
        boolean measure = args.length == 1 && args[0].equals("--measure");
        pause(false, measure);
        pause(true, measure);
        if (!measure) {
            resumeAfterLostCancel();
            switchAndClose();
            System.out.println("PASS Mode sender pause, deadline, lost cancel, resume, switch and close");
        }
    }
}
