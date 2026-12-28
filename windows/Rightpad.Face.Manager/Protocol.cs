using System.Buffers.Binary;
using System.IO.Pipes;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

internal enum Kind : ushort
{
    Hello = 1, Peer, Ready, Beat, Frame, Evaluate, Empty, Reset, Ack, Stop, Bye, Pulse, Closing,
    Origin, Waiting, Timing, Proof, Error, SingleResult, ObservationResult
}

// V1 transports only synthetic no-face observations. Fixed size, little-endian,
// no variable allocations from untrusted lengths. No keys, images or face IDs.
internal readonly record struct Packet(Kind Kind, long Sequence, long At, long Value, long Generation)
{
    internal SingleFace? Face { get; init; }
    internal const int Size = 56;
    private const uint Magic = 0x46505252;
    internal byte[] Encode(Guid run, ushort version = 1)
    {
        byte[] data = new byte[Size];
        BinaryPrimitives.WriteUInt32LittleEndian(data, Magic);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), version);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(6), (ushort)Kind);
        run.TryWriteBytes(data.AsSpan(8, 16));
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(24), Sequence);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(32), At);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(40), Value);
        BinaryPrimitives.WriteInt64LittleEndian(data.AsSpan(48), Generation);
        return data;
    }

    internal static async Task<Packet> ReadAsync(NamedPipeServerStream pipe, Guid run, CancellationToken token, ushort version = 1)
    {
        byte[] data = new byte[Size];
        await pipe.ReadExactlyAsync(data, token).ConfigureAwait(false);
        if (BinaryPrimitives.ReadUInt32LittleEndian(data) != Magic ||
            BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(4)) != version ||
            new Guid(data.AsSpan(8, 16)) != run)
            throw new InvalidDataException("Wrong protocol or session");
        var packet = new Packet((Kind)BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(6)),
            BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(24)),
            BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(32)),
            BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(40)),
            BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(48)));
        if (packet.Kind is not (Kind.SingleResult or Kind.ObservationResult)) return packet;
        if (version != (packet.Kind == Kind.SingleResult ? 3 : 4))
            throw new InvalidDataException("Unexpected face payload");
        var body = new byte[96];
        await pipe.ReadExactlyAsync(body, token).ConfigureAwait(false);
        return packet with { Face = Decode(body) };
    }

    // Fixed payload: sight, availability/quality mask, unmirrored anchor and eight scalar slots.
    private static SingleFace Decode(byte[] body)
    {
        var sight = (Sight)BinaryPrimitives.ReadInt32LittleEndian(body);
        int mask = BinaryPrimitives.ReadInt32LittleEndian(body.AsSpan(4));
        double Value(int index) => BinaryPrimitives.ReadDoubleLittleEndian(body.AsSpan(8 + index * 8));
        double? Signal(int index)
        {
            double value = Value(3 + index);
            if ((mask & (1 << index)) != 0) return value;
            if (value != 0) throw new InvalidDataException("Invalid missing field");
            return null;
        }
        if ((mask & ~2047) != 0) throw new InvalidDataException("Unknown signal flags");
        var face = new SingleFace(sight, new(Value(0),Value(1),Value(2)),
            new(Signal(0),Signal(1),Signal(2),Signal(3),Signal(4),Signal(5),Signal(6),Signal(7),
                (mask & 256) != 0, (mask & 512) != 0, (mask & 1024) != 0));
        if (!face.Valid) throw new InvalidDataException("Invalid synthetic face");
        return face;
    }
}
