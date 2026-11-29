package com.rightpad.capture;

import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.CharacterCodingException;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;

final class DiscoveryProtocol {
    static final int PORT = 50001, DISCOVER_SIZE = 16, OFFER_SIZE = 40;
    static final int MAX_LABEL_REPLY = 32 + 128;
    static byte[] discover(long nonce) {
        return request(nonce, 1);
    }
    static byte[] leftLabelRequest(long nonce) {
        return request(nonce, 3);
    }
    private static byte[] request(long nonce, int type) {
        return ByteBuffer.allocate(DISCOVER_SIZE).order(ByteOrder.LITTLE_ENDIAN)
                .put(new byte[] {'R', 'P', 'A', 'D', 1, (byte)type, 0, 0}).putLong(nonce).array();
    }
    static final class Offer {
        final byte[] receiverId;
        final int touchPort;
        final boolean hasLeftLabel, hasBatteryStatus;
        Offer(byte[] id, int port, int capabilities) {
            receiverId = id; touchPort = port;
            hasLeftLabel = (capabilities & 1) != 0;
            hasBatteryStatus = (capabilities & 4) != 0;
        }
        String identity() {
            StringBuilder value = new StringBuilder(32);
            for (byte b : receiverId) value.append(String.format(java.util.Locale.ROOT, "%02x", b & 255));
            return value.toString();
        }
    }
    static Offer offer(byte[] data, int length, long nonce) {
        if (length != OFFER_SIZE || data.length < length || data[0] != 'R' || data[1] != 'P'
                || data[2] != 'A' || data[3] != 'D' || data[4] != 1 || data[5] != 2
                || data[6] != 0 || data[7] != 0 || data[35] != 0 || data[34] != 2) return null;
        ByteBuffer bytes = ByteBuffer.wrap(data).order(ByteOrder.LITTLE_ENDIAN);
        if (bytes.getLong(8) != nonce || Short.toUnsignedInt(bytes.getShort(32)) != 50000) return null;
        return new Offer(Arrays.copyOfRange(data, 16, 32), 50000, bytes.getInt(36));
    }

    static byte[] batteryStatus(long nonce, byte[] receiverId, int model, boolean left, int percent) {
        return ByteBuffer.allocate(36).order(ByteOrder.LITTLE_ENDIAN)
                .put(request(nonce, 6)).put(receiverId)
                .put((byte)model).put((byte)(left ? 1 : 2))
                .put((byte)percent).put((byte)0).array();
    }

    // Keep each known handset's reading with its own overview card when its role changes.
    static int phoneModel(String model) {
        if ("23127PN0CC".equalsIgnoreCase(model)) return 1;
        if ("SM-G9910".equalsIgnoreCase(model)) return 2;
        return 0;
    }

    static String leftLabel(byte[] data, int length, long nonce, byte[] receiverId) {
        if (length <= 32 || length > MAX_LABEL_REPLY || data.length < length || receiverId.length != 16 ||
                data[0] != 'R' || data[1] != 'P' || data[2] != 'A' || data[3] != 'D' ||
                data[4] != 1 || data[5] != 4 || data[6] != 0 || data[7] != 0 ||
                ByteBuffer.wrap(data).order(ByteOrder.LITTLE_ENDIAN).getLong(8) != nonce) return null;
        for (int i = 0; i < receiverId.length; i++) if (data[16 + i] != receiverId[i]) return null;
        try {
            String label = StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(data, 32, length - 32)).toString();
            if (label.trim().isEmpty()) return null;
            for (int i = 0; i < label.length(); i++) {
                char c = label.charAt(i);
                if (Character.isISOControl(c) || c == '\u2028' || c == '\u2029') return null;
            }
            return label;
        } catch (CharacterCodingException invalid) { return null; }
    }
}
