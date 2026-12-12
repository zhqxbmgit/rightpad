using System.Buffers.Binary;

namespace Rightpad.Receiver.Tests;

// Stand-in phone for Windows-only tests. ProtocolJavaTests also exercises the real phone codecs.
internal static class PhonePackets
{
    public static byte[] Discover(ulong nonce)
    {
        var data = new byte[DiscoveryCodec.DiscoverSize];
        "RPAD"u8.CopyTo(data);
        data[4] = data[5] = 1;
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(8), nonce);
        return data;
    }

    public static bool TryOffer(ReadOnlySpan<byte> data, ulong nonce, out byte[] receiverId)
    {
        receiverId = [];
        if (data.Length != DiscoveryCodec.OfferSize || !data[..4].SequenceEqual("RPAD"u8) ||
            data[4] != 1 || data[5] != 2 || data[6] != 0 || data[7] != 0 || data[35] != 0 || data[34] != 2 ||
            BinaryPrimitives.ReadUInt16LittleEndian(data[32..]) != UdpReceiver.Port ||
            BinaryPrimitives.ReadUInt64LittleEndian(data[8..]) != nonce) return false;
        receiverId = data.Slice(16, 16).ToArray();
        return true; // Capabilities are informational; unknown bits do not change v1 behavior.
    }

    public static bool TryClick(ReadOnlySpan<byte> bytes, out ClickFeedback click)
    {
        click = default;
        if (bytes.Length != HapticFeedbackCodec.Size || !bytes[..4].SequenceEqual("RPHF"u8) ||
            bytes[4] != 1 || bytes[5] != 1 || bytes[6] != 0 || bytes[7] != 0) return false;
        click = new(BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]), BinaryPrimitives.ReadUInt32LittleEndian(bytes[20..]));
        return true;
    }

    public static bool TryStatus(ReadOnlySpan<byte> bytes, out StatusSnapshot value)
    {
        value = default;
        if (bytes.Length != StatusProtocol.Size || !bytes[..4].SequenceEqual("RPST"u8) || bytes[4] != 1 || bytes[5] != 1
            || bytes[6] != 0 || bytes[7] != 0 || bytes[34] != 0 || bytes[35] != 0
            || bytes[32] > 4 || (bytes[33] & 0xE0) != 0) return false;
        ulong epoch = BinaryPrimitives.ReadUInt64LittleEndian(bytes[16..]);
        ulong revision = BinaryPrimitives.ReadUInt64LittleEndian(bytes[24..]);
        if (epoch == 0 || revision == 0) return false;
        value = new(BinaryPrimitives.ReadUInt64LittleEndian(bytes[8..]), epoch, revision,
            (ReceiverState)bytes[32], (StatusFlags)bytes[33]);
        return true;
    }
}
