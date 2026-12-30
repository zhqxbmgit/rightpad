using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace Rightpad.Face.Output;

// A supervisor starts two separate, pinned apphosts. Peer identity is
// supplied once over the private standard-input handle, never from the peer.
internal sealed class JointPeer : IDisposable
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);
    private readonly Process peer;
    internal readonly Guid Id;
    internal int Pid => peer.Id;
    internal string Pipe => LocalLink.Name(Id);
    internal readonly string Root;
#if DESK_CHECK
    private const string Desk = "Verify", Observer = "ReceiverVerify";
#else
    private const string Desk = "Local", Observer = "ReceiverLocal";
#endif

    internal JointPeer(bool server)
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            !Guid.TryParseExact(Environment.GetEnvironmentVariable("RIGHTPAD_JOINT_ID"), "N", out Id) ||
            Id == Guid.Empty) throw new InvalidDataException("No supervisor");
        Root = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.Parent!.FullName;
        if (!System.Text.RegularExpressions.Regex.IsMatch(Root,
            @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\z"))
            throw new InvalidDataException("Wrong task");
        string App(bool receiver) => Path.Combine(Root, "candidate", receiver ? Observer : Desk,
            receiver ? "Rightpad.Face.JointReceiver.exe" : "Rightpad.Face.JointDesk.exe");
        if (!string.Equals(Environment.ProcessPath, App(server), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Wrong host");
        string[] args = Task.Run(Console.ReadLine).WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult()?.Split(' ')
            ?? throw new EndOfStreamException();
        if (args.Length != 4) throw new InvalidDataException();
        peer = Process.GetProcessById(int.Parse(args[0]));
        using var own = Process.GetCurrentProcess();
        string path = App(!server);
        static bool Matches(string file, string hash)
        {
            using var stream = File.OpenRead(file);
            return Convert.ToHexString(SHA256.HashData(stream)) == hash;
        }
        if (peer.HasExited || peer.SessionId != own.SessionId || peer.SessionId == 0 ||
            peer.StartTime.ToUniversalTime().Ticks != long.Parse(args[1]) ||
            !string.Equals(peer.MainModule?.FileName, path, StringComparison.OrdinalIgnoreCase) ||
            !Matches(path,args[2]) || !Matches(Path.ChangeExtension(path,".dll"),args[3]))
            throw new InvalidDataException("Unexpected process identity");
    }

    internal async Task Accept(NamedPipeServerStream server, CancellationToken stop)
    {
        await server.WaitForConnectionAsync(stop).ConfigureAwait(false);
        if (!GetNamedPipeClientProcessId(server.SafePipeHandle, out var pid) || pid != Pid || peer.HasExited)
            throw new IOException("Unexpected client");
        var hello = new LocalLink.Hello(1, Id);
        await LocalLink.Write(server, hello, stop).ConfigureAwait(false);
        if (await LocalLink.Read<LocalLink.Hello>(server, stop).ConfigureAwait(false) != hello || peer.HasExited)
            throw new InvalidDataException("Handshake");
    }

    internal async Task Connect(NamedPipeClientStream client, CancellationToken stop)
    {
        await LocalLink.Connect(client, Pid, Id, stop).ConfigureAwait(false);
        if (peer.HasExited) throw new IOException();
    }
    public void Dispose() => peer.Dispose();
}
