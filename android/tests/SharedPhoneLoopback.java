package com.rightpad.capture;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.net.InetSocketAddress;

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
        InetSocketAddress endpoint = new InetSocketAddress("127.0.0.1", Integer.parseInt(args[0]));
        try (LeftHandSender left = new LeftHandSender();
             UdpTouchSender right = new UdpTouchSender(endpoint, null);
             BufferedReader input = new BufferedReader(new InputStreamReader(System.in))) {
            left.setTarget(endpoint);
            right.setForeground(true);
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
                    case "swipe-up" -> swipe(right, ++session, 0, -12);
                    case "swipe-right" -> swipe(right, ++session, 12, 0);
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
