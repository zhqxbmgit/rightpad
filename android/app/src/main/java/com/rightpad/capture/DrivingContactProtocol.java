package com.rightpad.capture;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;

/** On-demand observation of ordinary touch. Reports never create input or advance its sequence. */
final class DrivingContactProtocol {
    static final int TYPE = 13;
    record Query(long run, long cookie, long stamp) { }
    record Edge(int phase, long sequence, long session) { }
    static final Edge EMPTY = new Edge(0, 0, 0);

    static boolean matches(byte[] data, int length) {
        return length >= 4 && length <= data.length && data[0] == 'R' && data[1] == 'P' && data[2] == 'D' && data[3] == 'Q';
    }

    static Query decode(byte[] data, int length) {
        if (length != 32 || !matches(data, length)) return null;
        var b = ByteBuffer.wrap(data).order(ByteOrder.LITTLE_ENDIAN);
        if (b.getInt(4) != 1) return null;
        var query = new Query(b.getLong(8), b.getLong(16), b.getLong(24));
        return query.cookie() != 0 && query.stamp() > 0 ? query : null;
    }

    static byte[] report(Query query, Edge edge, float density) {
        return ByteBuffer.allocate(40).order(ByteOrder.LITTLE_ENDIAN)
                .put((byte) 2).put((byte) TYPE).putLong(query.run()).putLong(query.cookie()).putLong(query.stamp())
                .put((byte) edge.phase()).put((byte) 0).putInt((int) edge.sequence()).putInt((int) edge.session())
                .putFloat(density).array();
    }
}
