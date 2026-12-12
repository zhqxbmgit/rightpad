package com.rightpad.capture;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetSocketAddress;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;

/** Interactive peer of the Windows fake-device fixture, restricted to IPv4 loopback. */
public final class SharedPhoneLoopback {
    private static void swipe(UdpTouchSender sender, long session, int dx, int dy) throws InterruptedException {
        sender.submit(new TouchSample[] {new TouchSample(100, 100, System.nanoTime(),
                TouchSample.Action.DOWN, 0, session, false)});
        for (int i = 1; i <= 4; i++) {
            Thread.sleep(16);
            sender.submit(new TouchSample[] {new TouchSample(100 + i * dx, 100 + i * dy, System.nanoTime(),
                    TouchSample.Action.MOVE, 0, session, false)});
        }
        Thread.sleep(200);
        sender.submit(new TouchSample[] {new TouchSample(100 + 4 * dx, 100 + 4 * dy, System.nanoTime(),
                TouchSample.Action.UP, 0, session, false)});
        System.out.println("swiped");
    }

    public static void main(String[] args) throws Exception {
        try (DatagramSocket feedback = new DatagramSocket(new InetSocketAddress("127.0.0.1", 0));
             BufferedReader input = new BufferedReader(new InputStreamReader(System.in))) {
            if (args.length == 0) System.out.println(feedback.getLocalPort());
            int port = Integer.parseInt(args.length == 0 ? input.readLine() : args[0]);
            runPhones(new InetSocketAddress("127.0.0.1", port), feedback, input);
        }
    }

    private static void runPhones(InetSocketAddress endpoint, DatagramSocket feedback, BufferedReader input) throws Exception {
        try (LeftHandSender left = new LeftHandSender();
             UdpTouchSender right = new UdpTouchSender(endpoint, null)) {
            CountDownLatch ready = new CountDownLatch(1);
            var modeState = new java.util.concurrent.atomic.AtomicReference<ModeContactStream.Reply>();
            right.modeGeometry(new ModeFixedRegions.Geometry(1,1200,2670,3,new ControlRect(600,772,264,1881),0,90,1200,2670));
            Thread replies = new Thread(() -> {
                byte[] bytes = new byte[2048];
                try {
                    while (!feedback.isClosed()) {
                        var packet = new DatagramPacket(bytes, bytes.length);
                        feedback.receive(packet);
                        if (!packet.getAddress().equals(endpoint.getAddress())) continue;
                        var query = DrivingContactProtocol.decode(bytes, packet.getLength());
                        if (query != null) { right.drivingQuery(query); continue; }
                        var reply = ModeContactStream.decode(bytes,packet.getLength());
                        if (reply == null || reply.run() != right.getSenderRunId()) continue;
                        right.modeReply(reply);
                        if (reply.version() == 2) modeState.set(reply);
                        if (reply.ready() && reply.purpose() == ModeContactStream.FIRE_AND_AIM && reply.geometry() == 1) ready.countDown();
                    }
                } catch (java.io.IOException ex) {
                    if (!feedback.isClosed()) throw new AssertionError(ex);
                }
            }, "LoopbackModeReplies");
            replies.setDaemon(true);
            replies.start();
            left.setTarget(endpoint);
            right.setForeground(true);
            var controls = new GamepadAggregator(right::submitGamepad);
            var definition = ScreenControlDefinition.rightHand(3).get(0);
            var b = new ScreenControlInstance(definition, (buttons, dwell) -> controls.contribute(definition.id, buttons, dwell)).gesture;
            String command;
            long session = 1;
            while ((command = input.readLine()) != null) {
                switch (command) {
                    case "left-down" -> left.touch(true);
                    case "left-up" -> left.touch(false);
                    case "left-cancel" -> left.cancelContact();
                    case "left-double-tap" -> {
                        left.touch(true);
                        Thread.sleep(40);
                        left.touch(false);
                        Thread.sleep(65);
                        left.touch(true);
                        Thread.sleep(40);
                        left.touch(false);
                        System.out.println("double-tapped");
                    }
                    case "right-x" -> right.submitGamepad(new GamepadState(GamepadState.X));
                    case "right-b" -> right.submitGamepad(new GamepadState(GamepadState.B));
                    case "right-up" -> right.submitGamepad(GamepadState.NEUTRAL);
                    case "b-tap", "b-hold", "b-slide-up", "b-slide-down" -> {
                        long now = System.nanoTime() / 1_000_000L;
                        controls.batch(() -> b.down(100, now, definition.slide));
                        if (command.equals("b-hold")) {
                            Thread.sleep(definition.slide.longPressMs);
                            controls.batch(() -> b.advance(now + definition.slide.longPressMs));
                        } else if (command.equals("b-tap")) {
                            controls.batch(() -> b.up(100, now + 5, now + 5));
                            controls.batch(() -> b.advance(now + 5 + definition.slide.tapHoldMs));
                        } else {
                            float y = command.equals("b-slide-up") ? 60 : 140;
                            controls.batch(() -> b.move(y, now + 10));
                        }
                    }
                    case "b-lift" -> controls.batch(b::cancel);
                    case "drive-switch", "climb-switch" -> {
                        long timeout = System.nanoTime() + TimeUnit.SECONDS.toNanos(4);
                        while (true) {
                            var config = modeState.get();
                            if (config != null && config.ready() && config.purpose() == 0 && config.geometry() == 1 &&
                                    right.modeDown(new TouchSample(850,800,System.nanoTime(),TouchSample.Action.DOWN,0,session,false),true)
                                    == ModeContactStream.Admission.CONTROL) break;
                            if (System.nanoTime() >= timeout) throw new AssertionError("single M not synchronized");
                            Thread.sleep(10);
                        }
                        right.modeUp();
                    }
                    case "steer-down" -> right.submit(new TouchSample[] {new TouchSample(100,100,System.nanoTime(),TouchSample.Action.DOWN,0,++session,false)});
                    case "steer-right" -> right.submit(new TouchSample[] {new TouchSample(142,127,System.nanoTime(),TouchSample.Action.MOVE,0,session,false)});
                    case "steer-left" -> right.submit(new TouchSample[] {new TouchSample(25,121,System.nanoTime(),TouchSample.Action.MOVE,0,session,false)});
                    case "steer-lift" -> right.submit(new TouchSample[] {new TouchSample(25,121,System.nanoTime(),TouchSample.Action.UP,0,session,false)});
                    case "pad-drag-start" -> {
                        long id = ++session;
                        right.submit(new TouchSample[] {new TouchSample(100,100,System.nanoTime(),TouchSample.Action.DOWN,0,id,false)});
                        right.submit(new TouchSample[] {new TouchSample(100,100,System.nanoTime(),TouchSample.Action.UP,0,id,false)});
                        Thread.sleep(50);
                        right.submit(new TouchSample[] {new TouchSample(100,100,System.nanoTime(),TouchSample.Action.DOWN,0,++session,false)});
                    }
                    case "pad-drag-move" -> right.submit(new TouchSample[] {new TouchSample(130,100,System.nanoTime(),TouchSample.Action.MOVE,0,session,false)});
                    case "pad-drag-lift" -> right.submit(new TouchSample[] {new TouchSample(130,100,System.nanoTime(),TouchSample.Action.UP,0,session,false)});
                    case "swipe-up" -> swipe(right, ++session, 0, -12);
                    case "swipe-right" -> swipe(right, ++session, 12, 0);
                    case "mode-ready" -> {
                        // Two consecutive single-key bindings share purpose 0. Wait for the
                        // exact new generation before sending the next physical contact.
                        long expected = Long.parseUnsignedLong(input.readLine());
                        long timeout = System.nanoTime() + TimeUnit.SECONDS.toNanos(4);
                        while (true) {
                            var config = modeState.get();
                            if (config != null && config.ready() && config.generation() == expected
                                    && config.geometry() == 1) break;
                            if (System.nanoTime() >= timeout) throw new AssertionError("Mode generation not synchronized: " + expected);
                            Thread.sleep(10);
                        }
                        System.out.println("mode-ready");
                    }
                    case "climb-exit" -> {
                        right.submitAim(new TouchSample[]{new TouchSample(850,710,System.nanoTime(),TouchSample.Action.MOVE,0,session,false)});
                        right.submitAim(new TouchSample[]{new TouchSample(850,700,System.nanoTime(),TouchSample.Action.UP,0,session,false)});
                    }
                    case "aim-ready" -> {
                        if (!ready.await(5, TimeUnit.SECONDS)) throw new AssertionError("Mode did not synchronize");
                        System.out.println("aim-ready");
                    }
                    case "aim-down" -> {
                        var down = new TouchSample(850,800,System.nanoTime(),TouchSample.Action.DOWN,0,++session,false);
                        if (right.modeDown(down,true) != ModeContactStream.Admission.AIM) throw new AssertionError("aim DOWN rejected");
                    }
                    case "aim-move" -> {
                        for (int i=1; i<=4; i++) {
                            Thread.sleep(16);
                            right.submitAim(new TouchSample[]{new TouchSample(850+12*i,800,System.nanoTime(),TouchSample.Action.MOVE,0,session,false)});
                        }
                    }
                    case "aim-up" -> right.submitAim(new TouchSample[]{new TouchSample(898,800,System.nanoTime(),TouchSample.Action.UP,0,session,false)});
                    case "aim-tap" -> {
                        long id = ++session;
                        if (right.modeDown(new TouchSample(850,800,System.nanoTime(),TouchSample.Action.DOWN,0,id,false),true)
                                != ModeContactStream.Admission.AIM) throw new AssertionError("aim tap rejected");
                        right.submitAim(new TouchSample[]{new TouchSample(850,800,System.nanoTime(),TouchSample.Action.UP,0,id,false)});
                    }
                    case "left-off" -> left.setTarget(null);
                    case "right-tap" -> {
                        long id = ++session;
                        right.submit(new TouchSample[] {new TouchSample(100, 100, System.nanoTime(), TouchSample.Action.DOWN, 0, id, false)});
                        right.submit(new TouchSample[] {new TouchSample(100, 100, System.nanoTime(), TouchSample.Action.UP, 0, id, false)});
                    }
                    default -> throw new IllegalArgumentException(command);
                }
            }
        }
    }
}
