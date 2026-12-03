using System.Buffers.Binary;

namespace Rightpad.Receiver;

internal readonly record struct DrivingContactReport(ulong Run, ulong Cookie, long Stamp, byte Phase,
    uint Sequence, uint Session, float Density);

internal static class DrivingContactProtocol
{
    public const byte Type = 13;

    public static byte[] Query(ulong run, ulong cookie, long stamp)
    {
        byte[] data = new byte[32];
        "RPDQ"u8.CopyTo(data);
        data[4] = 1;
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(8), run);
        BinaryPrimitives.WriteUInt64LittleEndian(data.AsSpan(16), cookie);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(24), stamp);
        return data;
    }

    public static bool Decode(ReadOnlySpan<byte> data, out DrivingContactReport report)
    {
        report = default;
        if (data.Length != 40 || data[0] != 2 || data[1] != Type || data[26] > 2 || data[27] != 0) return false;
        report = new(BinaryPrimitives.ReadUInt64LittleEndian(data[2..]), BinaryPrimitives.ReadUInt64LittleEndian(data[10..]),
            BinaryPrimitives.ReadInt64LittleEndian(data[18..]), data[26], BinaryPrimitives.ReadUInt32LittleEndian(data[28..]),
            BinaryPrimitives.ReadUInt32LittleEndian(data[32..]), BinaryPrimitives.ReadSingleLittleEndian(data[36..]));
        return report.Cookie != 0 && report.Stamp > 0 && float.IsFinite(report.Density) && report.Density is > 0 and <= 16 &&
            (report.Phase != 0 || report.Sequence == 0 && report.Session == 0);
    }
}
