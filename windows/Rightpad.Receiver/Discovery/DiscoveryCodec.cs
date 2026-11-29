using System.Buffers.Binary;
using System.Text;

namespace Rightpad.Receiver;

internal static class DiscoveryCodec
{
    public const int Port = 50001, DiscoverSize = 16, OfferSize = 40;
    internal const uint LeftLabelCapability = 1;
    internal const uint BatteryStatusCapability = 4;
    internal const int MaxLeftLabelBytes = 128;
    private static bool Header(ReadOnlySpan<byte> data, int size, byte type) =>
        data.Length == size && data[..4].SequenceEqual("RPAD"u8) &&
        data[4] == 1 && data[5] == type && data[6] == 0 && data[7] == 0;

    public static bool TryDiscover(ReadOnlySpan<byte> data, out ulong nonce) => TryRequest(data, 1, out nonce);
    public static bool TryLeftLabelRequest(ReadOnlySpan<byte> data, out ulong nonce) => TryRequest(data, 3, out nonce);
    public static bool TryBatteryStatus(ReadOnlySpan<byte> data, ReadOnlySpan<byte> receiverId, out PhoneBatteryReport report)
    {
        report = default;
        if (!Header(data, 36, 6) || !data[16..32].SequenceEqual(receiverId) ||
            data[32] > 2 || data[33] is not (1 or 2) || data[34] is > 100 and not 255 || data[35] != 0) return false;
        report = new(BinaryPrimitives.ReadUInt64LittleEndian(data[8..]), data[32], data[33] == 1,
            data[34] == 255 ? null : data[34]);
        return true;
    }
    private static bool TryRequest(ReadOnlySpan<byte> data, byte type, out ulong nonce)
    {
        nonce = 0;
        if (!Header(data, DiscoverSize, type)) return false;
        nonce = BinaryPrimitives.ReadUInt64LittleEndian(data[8..]);
        return true;
    }

    public static byte[] Discover(ulong nonce)
    {
        var data = new byte[DiscoverSize];
        WriteHeader(data, 1, nonce);
        return data;
    }

    public static byte[] Offer(ulong nonce, ReadOnlySpan<byte> receiverId, uint capabilities = 0)
    {
        if (receiverId.Length != 16) throw new ArgumentException("Identity must be 16 opaque bytes.");
        var data = new byte[OfferSize];
        WriteHeader(data, 2, nonce);
        receiverId.CopyTo(data.AsSpan(16));
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(32), UdpReceiver.Port);
        data[34] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(36), capabilities);
        return data;
    }

    public static byte[] LeftLabelReply(ulong nonce, ReadOnlySpan<byte> receiverId, string label)
    {
        int bytes = Encoding.UTF8.GetByteCount(label);
        if (receiverId.Length != 16 || bytes is < 1 or > MaxLeftLabelBytes)
            throw new ArgumentException("Invalid receiver identity or left binding label.");
        var data = new byte[32 + bytes];
        WriteHeader(data, 4, nonce);
        receiverId.CopyTo(data.AsSpan(16));
        Encoding.UTF8.GetBytes(label, data.AsSpan(32));
        return data;
    }

    public static bool TryOffer(ReadOnlySpan<byte> data, ulong nonce, out byte[] receiverId)
    {
        receiverId = [];
        if (!Header(data, OfferSize, 2) || data[35] != 0 || data[34] != 2 ||
            BinaryPrimitives.ReadUInt16LittleEndian(data[32..]) != UdpReceiver.Port ||
            BinaryPrimitives.ReadUInt64LittleEndian(data[8..]) != nonce) return false;
        receiverId = data.Slice(16, 16).ToArray();
        return true; // Capabilities are informational; unknown bits do not change v1 behavior.
    }

    private static void WriteHeader(Span<byte> data, byte type, ulong nonce)
    {
        "RPAD"u8.CopyTo(data);
        data[4] = 1;
        data[5] = type;
        BinaryPrimitives.WriteUInt64LittleEndian(data[8..], nonce);
    }
}
