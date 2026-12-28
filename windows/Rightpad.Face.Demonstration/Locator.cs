using System.Diagnostics;
using System.IO.Pipes;
using System.Security.Cryptography;
using Rightpad.Face.Binocular;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Demonstration;

// Exactly one outstanding request. Echoed ticket and ephemeral pixel digest
// bind each reply to the held UHD frame. Nothing on the wire is persisted.
internal sealed class Locator
{
    private readonly NamedPipeServerStream pipe;
    private readonly byte[] request = new byte[40], reply = new byte[224], digest = new byte[32];
    private long sequence;
    private bool idle;
    private Locator(NamedPipeServerStream transport) => pipe = transport;

    private static void Check(bool value)
    {
        if (!value) throw new InvalidDataException("Locator contract");
    }

    internal static void Header(Span<byte> header, long number, Ticket key, long at)
    {
        Check(header.Length == 40 && number > 0 && key.Run == 1 && key.Capture > 0 &&
              key.ArrivalUs == Time.Us(at) && key.Source >= 0 && key.Slot is >= 0 and < 3);
        BitConverter.TryWriteBytes(header, number);
        BitConverter.TryWriteBytes(header[8..], key.Capture);
        BitConverter.TryWriteBytes(header[16..], at);
        BitConverter.TryWriteBytes(header[24..], key.Source);
        BitConverter.TryWriteBytes(header[32..], key.Slot);
        BitConverter.TryWriteBytes(header[36..], FrameBridge.Reduced);
    }

    internal static Mesh Decode(Ticket key, byte[] header, byte[] packet, byte[] proof, long now)
    {
        Check(header.Length == 40 && packet.Length == 224 && proof.Length == 32 &&
              packet.AsSpan(0, 40).SequenceEqual(header) && packet.AsSpan(192).SequenceEqual(proof));
        long at = BitConverter.ToInt64(header, 16);
        long began = BitConverter.ToInt64(packet, 40), ended = BitConverter.ToInt64(packet, 48);
        int status = BitConverter.ToInt32(packet, 56);
        int support = BitConverter.ToInt32(packet, 60);
        Check(BitConverter.ToInt64(header, 8) == key.Capture && Time.Us(at) == key.ArrivalUs &&
              BitConverter.ToInt64(header, 24) == key.Source && BitConverter.ToInt32(header, 32) == key.Slot &&
              began >= at && ended >= began && ended <= now && status is >= 0 and <= 2 &&
              (support == 0 || support == 1 && status == 2));
        if (support == 0) Check(packet.AsSpan(128, 64).IndexOfAnyExcept((byte)0) < 0);
        if (status != 2)
        {
            Check(packet.AsSpan(64, 64).IndexOfAnyExcept((byte)0) < 0);
            return new(new(key, -22, false, status == 1, false, default, default), null);
        }

        Pixel PointAt(int offset)
        {
            Pixel p = new(BitConverter.ToDouble(packet, offset), BitConverter.ToDouble(packet, offset + 8));
            Check(p.X is >= 0 and <= 1919 && p.Y is >= 0 and <= 1079);
            return p;
        }
        var l = new Corners(PointAt(64), PointAt(80));
        var r = new Corners(PointAt(96), PointAt(112));
        Check(r.A.X < r.B.X && r.B.X < l.A.X && l.A.X < l.B.X);
        var eyes = new Location(key, -22, false, true, true, l, r);
        if (support == 0) return new(eyes, null);
        var frame = new Supports(PointAt(128), PointAt(144), PointAt(160), PointAt(176));
        Check(frame.Right.X < frame.Bridge.X && frame.Bridge.X < frame.Left.X && frame.Top.Y < frame.Bridge.Y);
        return new(eyes, frame);
    }

    internal async Task<Mesh> Ask(Ticket key, long at, byte[] upright)
    {
        Check(idle && upright.Length == FrameBridge.Reduced);
        Header(request, ++sequence, key, at);
        idle = false;
        try
        {
            using var deadline = new CancellationTokenSource(2500);
            var token = deadline.Token;
            await pipe.WriteAsync(request, token);
            await pipe.WriteAsync(upright, token);
            SHA256.HashData(upright, digest);
            await pipe.ReadExactlyAsync(reply, token);
            idle = true;
            return Decode(key, request, reply, digest, Stopwatch.GetTimestamp());
        }
        finally
        {
            Array.Clear(request);
            Array.Clear(reply);
            Array.Clear(digest);
        }
    }

    private async Task Connect(OwnedChild child, bool pattern, CancellationToken stop)
    {
        using var deadline = new CancellationTokenSource(20_000);
        using var soft = stop.Register(() => deadline.CancelAfter(3500));
        var token = deadline.Token;
        await pipe.WaitForConnectionAsync(token);
        Check(LocalWorker.Matches(pipe, child));
        await pipe.ReadExactlyAsync(reply.AsMemory(0, 24), token);
        Check(reply.AsSpan(0, 4).SequenceEqual("RBC3"u8) && BitConverter.ToInt32(reply, 4) == (pattern ? 1 : 2)
            && BitConverter.ToInt64(reply, 8) == Stopwatch.Frequency && BitConverter.ToInt64(reply, 16) == child.Pid);
        if (pattern)
        {
            await pipe.ReadExactlyAsync(reply.AsMemory(0, 128), token);
            int[] known = [1050, 540, 1120, 540, 880, 540, 950, 540, 800, 520, 1200, 520, 1000, 535, 1000, 290];
            for (int i = 0; i < known.Length; i++)
                Check(Math.Abs(BitConverter.ToDouble(reply, i * 8) - known[i]) < 1e-8);
        }
        Array.Clear(reply);
        idle = true;
        Console.WriteLine($"MODEL pid={child.Pid} cpu=1 locator=1");
    }

    private async Task Shutdown()
    {
        using var deadline = new CancellationTokenSource(3500);
        Array.Clear(request);
        await pipe.WriteAsync(request, deadline.Token);
        await pipe.ReadExactlyAsync(reply.AsMemory(0, 4), deadline.Token);
        Check(reply.AsSpan(0, 4).SequenceEqual("DONE"u8));
    }

    internal static async Task Run(string runtime, string work, bool pattern, CancellationToken stop,
        Func<Locator, Task> observe)
    {
        stop.ThrowIfCancellationRequested();
        string name = "rpguide-" + Guid.NewGuid().ToString("N");
        using var pipe = LocalWorker.Server(name);
        using var child = new OwnedChild(Path.Combine(runtime, "python.exe"), work, "-I", "-B", "-S",
            Path.Combine(AppContext.BaseDirectory, "locator.py"), name, Environment.ProcessId.ToString(),
            pattern ? "pattern" : "once");
        var client = new Locator(pipe);
        bool ack = false;
        try
        {
            await client.Connect(child, pattern, stop);
            if (!stop.IsCancellationRequested) await observe(client);
        }
        finally
        {
            try
            {
                if (client.idle)
                {
                    await client.Shutdown();
                    ack = true;
                }
            }
            finally
            {
                pipe.Dispose();
                Array.Clear(client.reply);
                var timer = Stopwatch.StartNew();
                while (ack && !child.Exited && timer.ElapsedMilliseconds < 1500) await Task.Delay(10);
                bool forced = !child.Exited;
                child.CloseJob();
                while (!child.Exited && timer.ElapsedMilliseconds < 5000) await Task.Delay(10);
                Check(child.Exited);
                Console.WriteLine($"MODEL_EXIT pid={child.Pid} ack={ack} forced={forced} code={child.ExitCode}");
                Check(ack && !forced && child.ExitCode == 0);
            }
        }
    }
}

internal static class Time
{
    internal static long Us(long ticks) => ticks <= 0 ? throw new InvalidDataException("Clock") :
        checked(ticks / Stopwatch.Frequency * 1_000_000 + ticks % Stopwatch.Frequency * 1_000_000 / Stopwatch.Frequency);
    internal static long Now => Us(Stopwatch.GetTimestamp());
}
