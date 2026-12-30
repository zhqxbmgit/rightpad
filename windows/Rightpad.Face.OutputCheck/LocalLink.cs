using System.Buffers.Binary;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Output;

// One scoped, versioned channel to an owned fixture process. The production
// receiver neither advertises a pipe nor accepts a client in this experiment.
internal static class LocalLink
{
    private const int MaxBytes = 1536;
    private static readonly JsonSerializerOptions options = new()
    {
        MaxDepth = 8, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };
    internal sealed record Hello(int Protocol, Guid Connection);
    internal sealed record Receipt(Guid Connection, long Sequence, LinkState State);
    internal static string Name(Guid id) => "rightpad-face-check-" + id.ToString("N");

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint pid);

    internal static async Task Write<T>(Stream stream, T value, CancellationToken stop)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(value, options);
        if (payload.Length > MaxBytes) throw new InvalidDataException("Oversize");
        byte[] frame = new byte[payload.Length + 4];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length);
        payload.CopyTo(frame, 4);
        await stream.WriteAsync(frame, stop).ConfigureAwait(false);
    }

    internal static async Task<T> Read<T>(Stream stream, CancellationToken stop)
    {
        var prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, stop).ConfigureAwait(false);
        int size = BinaryPrimitives.ReadInt32LittleEndian(prefix);
        if (size is <= 0 or > MaxBytes) throw new InvalidDataException("Invalid size");
        var bytes = new byte[size];
        await stream.ReadExactlyAsync(bytes, stop).ConfigureAwait(false);
        return JsonSerializer.Deserialize<T>(bytes, options) ?? throw new InvalidDataException("Empty message");
    }

    internal static async Task Connect(NamedPipeClientStream pipe, int parent, Guid id, CancellationToken stop)
    {
        await pipe.ConnectAsync(stop).ConfigureAwait(false);
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint actual) || actual != parent ||
            await Read<Hello>(pipe, stop) != new Hello(1, id)) throw new IOException("Unexpected server");
        await Write(pipe, new Hello(1, id), stop);
    }

    internal static async Task Accept(NamedPipeServerStream pipe, OwnedChild child, Guid id, CancellationToken stop)
    {
        await pipe.WaitForConnectionAsync(stop).ConfigureAwait(false);
        if (!LocalWorker.Matches(pipe, child)) throw new IOException("Unexpected client");
        await Write(pipe, new Hello(1, id), stop);
        if (await Read<Hello>(pipe, stop) != new Hello(1, id)) throw new IOException("Incompatible client");
    }

    // Bounded in-flight receipts. Recognition never waits for an acknowledgement.
    internal static async Task Send(Stream pipe, Outbox queue, Guid id, CancellationToken stop)
    {
        long written = 0, acknowledged = 0;
        using var quit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        async Task ReadReceipts()
        {
            try
            {
                while (true)
                {
                    var ack = await Read<Receipt>(pipe, quit.Token).ConfigureAwait(false);
                    if (ack.Connection != id || ack.Sequence != acknowledged + 1 ||
                        ack.Sequence > Volatile.Read(ref written) || ack.State != LinkState.Ready)
                        throw new InvalidDataException("Unconfirmed output");
                    Interlocked.Increment(ref acknowledged);
                }
            }
            finally { quit.Cancel(); }
        }
        var feedback = ReadReceipts();
        try
        {
            while (await queue.ReadAsync(quit.Token).ConfigureAwait(false) is {} message)
            {
                if (written - Volatile.Read(ref acknowledged) >= 32) throw new IOException("Receiver stalled");
                await Write(pipe, new Packet(id, Interlocked.Increment(ref written), message), quit.Token).ConfigureAwait(false);
            }
            while (Volatile.Read(ref acknowledged) < written) await Task.Delay(1, quit.Token);
        }
        finally
        {
            quit.Cancel();
            try { await feedback; } catch (OperationCanceledException) when (quit.IsCancellationRequested) { }
        }
    }

    internal static NamedPipeClientStream Client(Guid id) => new(".", Name(id), PipeDirection.InOut,
        PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
}
