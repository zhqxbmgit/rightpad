using System.Buffers.Binary;
using System.Security.Cryptography;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;

namespace Rightpad.Face.TcnTrial;

// A pair has one owner and one lifetime. Neither graph has a file name,
// independent selection or import path. The digest covers order AND lengths.
internal sealed class Frozen : IDisposable
{
    internal const string ContractId = "tcn-v1|rp-tcn-memory-1|ORT-CPU-1.32.0|" + EyeCrop.Version +
        "|eyes-2x64x128-feature28|history26x15-phase7|causal15-1-2-4-dt-valid-v1" +
        "|rest,left,right,block,release-left,release-right,moving|r4-SEL3|parity0.0003";
    private const int Header = 40;
    internal const int Maximum = Header + 2 * 512000;
    private readonly byte[] payload;
    private bool disposed;
    internal bool Cleared => disposed && payload.AsSpan().IndexOfAnyExcept((byte)0) < 0;
    private Frozen(byte[] bytes) => payload = bytes;

    // Called only after the trainer has exited and both graphs have passed the
    // same forward check against its reference stream. No examples or logits.
    internal static Frozen FromCheckedPair(byte[] image, byte[] time)
    {
        if (!ValidSize(image.Length) || !ValidSize(time.Length)) throw new InvalidDataException();
        var bytes = new byte[Header + image.Length + time.Length];
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(32), image.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(36), time.Length);
        image.CopyTo(bytes, Header);
        time.CopyTo(bytes, Header + image.Length);
        SHA256.HashData(bytes.AsSpan(32), bytes.AsSpan(0,32));
        return new Frozen(bytes);
    }

    private static bool ValidSize(int n) => n is >= 1024 and <= 512000;
    private static int Verify(byte[] bytes)
    {
        if (bytes.Length is < Header or > Maximum ||
            !CryptographicOperations.FixedTimeEquals(bytes.AsSpan(0,32), SHA256.HashData(bytes.AsSpan(32))))
            throw new InvalidDataException("TCN pair");
        int a = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(32));
        int b = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(36));
        if (!ValidSize(a) || !ValidSize(b) || Header + a + b != bytes.Length)
            throw new InvalidDataException("TCN sizes");
        return a;
    }

    internal byte[] Seal(Func<byte[],byte[]> protect)
    {
        // A watchdog cancellation may arrive while the storage worker seals.
        lock (payload)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            Verify(payload);
            return protect(payload);
        }
    }

    internal static Network Restore(byte[] bytes)
    {
        int length = Verify(bytes);
        var image = bytes[Header..(Header + length)];
        var time = bytes[(Header + length)..];
        try { return new Network(image, time); }
        finally { CryptographicOperations.ZeroMemory(image); CryptographicOperations.ZeroMemory(time); }
    }

    public void Dispose()
    {
        lock (payload)
        {
            CryptographicOperations.ZeroMemory(payload);
            disposed = true;
        }
    }
}

internal sealed class Network : IDisposable
{
    private readonly Graph image, time;
    internal Neural Cpu { get; }
    internal Network(byte[] visual, byte[] temporal)
    {
        static Graph Create(byte[] bytes, bool vision) =>
            new(bytes, Convert.ToHexString(SHA256.HashData(bytes)), vision);
        image = Create(visual, true);
        try { time = Create(temporal, false); }
        catch { image.Dispose(); throw; }
        Cpu = new Neural(image, time);
    }

    // Exercise a full non-empty history. The graph loader also verifies all
    // shapes, types, roles, preprocessing and the CPU runtime before inference.
    internal void Probe()
    {
        var pair = new float[EyeCrop.Pair];
        try
        {
            for (int n = 1; n <= 16; n++)
            {
                for (int i = 0; i < pair.Length; i++) pair[i] = ((i + n) % 17 - 8) * .12f;
                _ = Cpu.Predict(pair, n * 25_000L);
            }
        }
        finally { Cpu.Reset(); Array.Clear(pair); }
        if (!Cpu.Empty) throw new InvalidDataException("TCN reset");
    }
#if TCN_FIXTURE
    internal (Graph Image, Graph Time) FixtureGraphs => (image, time);
#endif
    public void Dispose()
    {
        Cpu.Reset();
        time.Dispose();
        image.Dispose();
    }
}
