package com.rightpad.capture;

import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.util.Arrays;

// Worker-owned deterministic selection; times are monotonic milliseconds.
final class DiscoverySelection {
    static final long STALE_MS = 2500;
    DiscoveryProtocol.Offer current;
    InetSocketAddress target;
    private long expiryDeadline;
    String leftLabel;
    private long labelDeadline;
    boolean accept(DiscoveryProtocol.Offer offer, InetAddress source, long now) {
        if (!(source instanceof Inet4Address) || source.isAnyLocalAddress()
                || source.isLoopbackAddress() || source.isMulticastAddress()) return false;
        if (current != null && !Arrays.equals(current.receiverId, offer.receiverId)) return false;
        InetSocketAddress next = new InetSocketAddress(source, offer.touchPort);
        if (!next.equals(target) || !offer.hasLeftLabel) leftLabel = null;
        current = offer;
        target = next;
        expiryDeadline = now + STALE_MS;
        return true;
    }
    boolean expire(long now) {
        if (current == null || now < expiryDeadline) return false;
        clear();
        return true;
    }
    boolean acceptLeftLabel(byte[] data, int length, long nonce, InetAddress source, long now) {
        if (current == null || !current.hasLeftLabel || !source.equals(target.getAddress()) || now >= expiryDeadline)
            return false;
        String label = DiscoveryProtocol.leftLabel(data, length, nonce, current.receiverId);
        if (label == null) return false;
        leftLabel = label;
        labelDeadline = now + STALE_MS;
        return true;
    }
    boolean expireLeftLabel(long now) {
        if (leftLabel == null || now < labelDeadline) return false;
        leftLabel = null;
        return true;
    }
    void clear() { current = null; target = null; leftLabel = null; }
    // Pause suspends probing, not sender identity. Input remains disabled until a real OFFER.
    void awaitResumeConfirmation(long now) {
        leftLabel = null;
        if (current != null) expiryDeadline = now + STALE_MS;
    }
}
