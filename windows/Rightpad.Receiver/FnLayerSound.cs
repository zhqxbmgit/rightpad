using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;

namespace Rightpad.Receiver;

internal sealed class FnLayerSound(Action<string>? log = null, Func<bool, bool>? play = null) : IDisposable
{
    private readonly object gate = new();
    private readonly Func<bool, bool> playCue = play ?? FnLayerWaves.Play;
    private Task? worker;
    private bool disposed, nextIsFn;
    private long pending;

    internal void Switched(bool active)
    {
        lock (gate)
        {
            if (disposed) return;
            // Manual switches alternate until a reset. Remembering the first direction and
            // the count preserves every switch in order without queuing on the input thread.
            if (pending == 0) nextIsFn = active;
            pending++;
            worker ??= Task.Run(PlayPending);
        }
    }

    internal void Reset()
    {
        lock (gate) pending = 0;
    }

    internal Task WhenIdle { get { lock (gate) return worker ?? Task.CompletedTask; } }

    private void PlayPending()
    {
        while (true)
        {
            bool active;
            lock (gate)
            {
                if (pending == 0) { worker = null; return; }
                active = nextIsFn;
                nextIsFn = !active;
                pending--;
            }

            try
            {
                string direction = active ? "enter" : "exit";
                bool submitted = playCue(active);
                log?.Invoke($"fn_sound: {direction} submitted={submitted}");
            }
            catch (Exception e)
            {
                try { log?.Invoke($"fn_sound_error: {e.Message}"); } catch { /* Audio diagnostics are best effort. */ }
            }
        }
    }

    public void Dispose()
    {
        lock (gate) { disposed = true; pending = 0; }
    }
}

internal static class FnLayerWaves
{
    internal const string EnterFile = "mode-on-complete135.wav";
    internal const string ExitFile = "mode-off-minus7-complete170.wav";
    internal const string ResourcePrefix = "Rightpad.FnLayerSound.";
    private const int VolumePercent = 30;
    private const uint SoundAsync = 1, SoundNoDefault = 2, SoundMemory = 4;
    // WinMM reads these buffers after PlaySoundW returns. Both pinned arrays stay rooted
    // for the process lifetime, including across Receiver stop/start cycles.
    private static readonly Lazy<byte[]> enter = new(() => LoadWave(EnterFile));
    private static readonly Lazy<byte[]> exit = new(() => LoadWave(ExitFile));

    internal static bool Play(bool active)
    {
        byte[] wave = WaveFor(active);
        return PlaySoundW(Marshal.UnsafeAddrOfPinnedArrayElement(wave, 0), 0, SoundMemory | SoundAsync | SoundNoDefault);
    }

    internal static byte[] WaveFor(bool active) => (active ? enter : exit).Value;

    private static byte[] LoadWave(string file)
    {
        using var stream = typeof(FnLayerWaves).Assembly.GetManifestResourceStream(ResourcePrefix + file)
            ?? throw new InvalidDataException("Missing FN sound: " + file);
        var wave = GC.AllocateArray<byte>(checked((int)stream.Length), pinned: true);
        stream.ReadExactly(wave);
        // Both selected recordings use a 44-byte PCM header and 16-bit stereo samples.
        if (wave.Length < 44 || (wave.Length - 44) % 4 != 0 || !wave.AsSpan(0, 4).SequenceEqual("RIFF"u8) ||
            !wave.AsSpan(8, 8).SequenceEqual("WAVEfmt "u8) || BinaryPrimitives.ReadUInt32LittleEndian(wave.AsSpan(16)) != 16 ||
            BinaryPrimitives.ReadUInt16LittleEndian(wave.AsSpan(20)) != 1 || BinaryPrimitives.ReadUInt16LittleEndian(wave.AsSpan(22)) != 2 ||
            BinaryPrimitives.ReadUInt32LittleEndian(wave.AsSpan(24)) != 48_000 || BinaryPrimitives.ReadUInt16LittleEndian(wave.AsSpan(34)) != 16 ||
            !wave.AsSpan(36, 4).SequenceEqual("data"u8) || BinaryPrimitives.ReadUInt32LittleEndian(wave.AsSpan(40)) != wave.Length - 44)
            throw new InvalidDataException("Unexpected FN sound format: " + file);

        for (int offset = 44; offset < wave.Length; offset += sizeof(short))
        {
            Span<byte> sample = wave.AsSpan(offset, sizeof(short));
            short value = BinaryPrimitives.ReadInt16LittleEndian(sample);
            BinaryPrimitives.WriteInt16LittleEndian(sample, (short)(value * VolumePercent / 100));
        }
        return wave;
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PlaySoundW(nint wave, nint module, uint flags);
}
