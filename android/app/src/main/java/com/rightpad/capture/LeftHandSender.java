package com.rightpad.capture;

import android.util.Log;
import java.io.Closeable;
import java.io.IOException;
import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetSocketAddress;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.security.SecureRandom;
import java.util.ArrayDeque;
import java.util.Objects;

/** One foreground left-hand route. A hold refresh can renew only its original DOWN. */
final class LeftHandSender implements Closeable {
    static final int IDLE = 0, DOWN = 1, HELD = 2, END = 3, UP = 4;
    private record Packet(InetSocketAddress target, byte[] bytes, int copies) {}
    private final ArrayDeque<Packet> edges = new ArrayDeque<>();
    // A receiver can outlive the app process and still remember its retired routes.
    private final SecureRandom routeIds = new SecureRandom();
    private final Thread worker;
    private InetSocketAddress target;
    private long run, refreshAt;
    private int sequence, contact;
    private boolean held, closed;
    private Packet retirement;

    LeftHandSender() {
        worker = new Thread(this::sendLoop, "RightpadLeftSender");
        worker.start();
    }

    synchronized void setTarget(InetSocketAddress next) {
        if (closed || Objects.equals(next, target)) return;
        replaceRoute(next);
    }

    private void replaceRoute(InetSocketAddress next) {
        edges.clear();
        if (target != null) retirement = packet(END, 3);
        target = next;
        if (next != null) run = routeIds.nextLong();
        sequence = contact = 0;
        held = false;
        if (next != null) edges.add(packet(IDLE, 3));
        refreshAt = System.nanoTime();
        notifyAll();
    }

    synchronized void touch(boolean down) {
        if (closed || target == null || held == down) return;
        if (edges.size() + (down ? 1 : 2) > 32) {
            replaceRoute(target);
            return;
        }
        held = down;
        refreshAt = System.nanoTime();
        if (down) contact++;
        if (!down) edges.add(packet(UP, 3));
        edges.add(packet(down ? DOWN : IDLE, 3)); // Immediate idle also releases older face-only receivers.
        notifyAll();
    }

    synchronized void cancelContact() {
        if (!closed && target != null && held) resetContactRoute();
    }

    synchronized void resetContactRoute() {
        if (!closed && target != null) replaceRoute(target);
    }

    private Packet packet(int phase, int copies) {
        byte[] bytes = ByteBuffer.allocate(19).order(ByteOrder.LITTLE_ENDIAN)
                .put((byte)2).put((byte)11).putLong(run).putInt(sequence++)
                .putInt(contact).put((byte)phase).array();
        return new Packet(target, bytes, copies);
    }

    private synchronized Packet nextPacket() throws InterruptedException {
        while (true) {
            if (retirement != null) {
                Packet last = retirement;
                retirement = null;
                return last;
            }
            if (closed) return null;
            if (!edges.isEmpty()) return edges.removeFirst();
            if (target == null) { wait(); continue; }
            long now = System.nanoTime();
            if (now >= refreshAt) {
                refreshAt = now + (held ? 100_000_000L : 500_000_000L);
                return packet(held ? HELD : IDLE, 1);
            }
            wait(Math.max(1, (refreshAt - now) / 1_000_000L));
        }
    }

    private void sendLoop() {
        try (DatagramSocket socket = new DatagramSocket()) {
            Packet frame;
            while ((frame = nextPacket()) != null) {
                DatagramPacket datagram = new DatagramPacket(frame.bytes(), frame.bytes().length, frame.target());
                try {
                    for (int i = 0; i < frame.copies(); i++) socket.send(datagram);
                    if (frame.bytes()[18] == DOWN) {
                        ByteBuffer header = ByteBuffer.wrap(frame.bytes()).order(ByteOrder.LITTLE_ENDIAN);
                        Log.i("RightpadLeft", "down_sent run=" + Long.toHexString(header.getLong(2))
                                + " contact=" + Integer.toUnsignedString(header.getInt(14)) + " target=" + frame.target());
                    }
                } catch (IOException failure) { Log.w("RightpadLeft", "send_failed"); }
            }
        } catch (IOException failure) { Log.e("RightpadLeft", "socket_failed", failure); }
        catch (InterruptedException interrupted) { Thread.currentThread().interrupt(); }
    }

    @Override public synchronized void close() {
        if (closed) return;
        replaceRoute(null);
        closed = true;
    }
}
