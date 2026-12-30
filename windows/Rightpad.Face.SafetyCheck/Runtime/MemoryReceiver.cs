using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using Rightpad.Receiver;
using static System.Buffers.Binary.BinaryPrimitives;

namespace Rightpad.Face.Output;

// Only the transport and devices are substitutes. Each submission waits
// until UdpReceiver asks for the NEXT packet, not just a queue receipt.
internal sealed class MemoryReceiver : IMouseOutput, IModeMenuCursor, IVirtualGamepad, IAsyncDisposable
{
    private readonly Channel<(byte[] Bytes, TaskCompletionSource Receipt)> input =
        Channel.CreateBounded<(byte[], TaskCompletionSource)>(1);
    private readonly IReadOnlyDictionary<string,byte[]> frames;
    private TaskCompletionSource? previous;
    internal readonly ReceiverRuntime Runtime;
    internal readonly RuntimeSettingsStore Settings;
    internal ModeSession Mode => Runtime.ModeSession ?? throw new InvalidOperationException("Mode offline");
    internal readonly ConcurrentQueue<(string Key, bool Down)> Edges = new();
    internal readonly ConcurrentQueue<XboxGamepadState> Pads = new();
    internal readonly ConcurrentQueue<bool> Clicks = new();
    internal Action? Open, Closed;
    internal Action<string,bool>? Before, Applied;
    internal Action<XboxGamepadState>? ReportPad;
    internal Action<int,int>? Motion;
    internal Action<bool>? Click;
    internal int Creates, Dx, Dy;
    internal int Abi=2, Extension=1, CreateStatus, DestroyStatus;
    internal bool MissingIdentity, InvalidHandle;
    internal Func<string,bool,int>? Status;
    private readonly ConcurrentDictionary<int,bool> held = new();
    internal short? KeyState(int vk) => held.ContainsKey(vk) ? short.MinValue : (short)0;
    internal static void Receipt(TrialReadback readback,nint hwnd,string key,bool down)
    {
        // Construct a window message in process. Never call a Windows message API.
        int scan=key=="J" ? 0x24 : 0x10;
        int bits=(scan<<16)|1|(down ? 0 : unchecked((int)0xC0000000));
        TrialWindowMessages.Dispatch(readback,hwnd,down ? TrialReadback.Down : TrialReadback.Up,
            key[0],bits,Environment.TickCount,vk=>vk==key[0] && down ? short.MinValue : (short)0);
    }
    internal bool RejectPad;
    private int writers;

    internal MemoryReceiver(IReadOnlyDictionary<string,byte[]> frames, PhoneCheckpoint? resume = null,
        RuntimeSettings? initial = null)
    {
        this.frames = frames;
        Settings = new(initial ?? RuntimeSettings.Default);
        Runtime = new(Settings,TextWriter.Null,MouseBackend.VirtualHid,new(IPAddress.Loopback,0),
            mouseFactory:()=>this, leftMoveCursor:this, modeKeyboardFactory:Create,
            gamepadFactory:()=>this, feedbackPort:0)
            { MemoryReceive=Receive, ResumePhones=resume };
    }

    private async ValueTask<UdpReceiveResult> Receive(CancellationToken token)
    {
        previous?.TrySetResult();
        var request = await input.Reader.ReadAsync(token);
        previous = request.Receipt;
        return new(request.Bytes, new IPEndPoint(IPAddress.Loopback,0));
    }

    internal async Task Start()
    {
        await Runtime.StartAsync().WaitAsync(TimeSpan.FromSeconds(3));
        if (Runtime.CaptureSnapshot().RuntimeState != ReceiverState.Running || Runtime.DiscoveryEndpoint != null ||
            Runtime.LocalEndpoint?.Port != 0 || !Mode.TrialOnly)
            throw new InvalidOperationException("Receiver did not start with the isolated transport");
        await Send("heartbeat","mIdle");
    }

    internal async Task Packet(string name, ulong? generation)
    {
        var frame = frames[name].ToArray();
        if (frame[1] == ModeGestureProtocol.Type)
        {
            // Replace the deterministic generation in the Java RPMD exchange
            // with the generation actually issued by this ModeSession.
            if (ReadUInt64LittleEndian(frame.AsSpan(10)) != 101) throw new InvalidDataException();
            WriteUInt64LittleEndian(frame.AsSpan(10),generation ?? Mode.Generation);
        }
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var limit = new CancellationTokenSource(1500);
        await input.Writer.WriteAsync((frame,done),limit.Token);
        await done.Task.WaitAsync(limit.Token);
    }

    internal async Task Send(params string[] names)
    {
        foreach (var name in names) await Packet(name,null);
    }

    private IModeKeyboard Create() => new NativeModeKeyboard(new Keys(this));

    // Exercise the receiver's actual managed keyboard including handle lifetime,
    // version checks, VK/scan conversion and error handling. No native library.
    private sealed class Keys(MemoryReceiver parent) : NativeModeKeyboard.IKeyboardFixture
    {
        private nint token;
        public int Abi => parent.Abi;
        public int Version() => parent.Extension;
        public int Create(out nint handle,StringBuilder identity,int identitySize,StringBuilder error,int size)
        {
            int id=Interlocked.Increment(ref parent.Creates);
            parent.Open?.Invoke();
            handle=token=parent.InvalidHandle || parent.CreateStatus!=0 ? 0 : id;
            if (!parent.MissingIdentity) identity.Append("memory");
            return parent.CreateStatus;
        }
        public int SetNative(nint handle,ushort vk,ushort scan,int state,StringBuilder error,int size)
        {
            if (handle==0 || handle!=token || state is not (0 or 1)) return -1;
            var key=ModeKeys.LeftButtons.Single(k=>k.Kind==ModeBindingKind.Keyboard &&
                k.VirtualKey==vk && k.ScanCode==scan);
            bool down=state==1;
            if (Interlocked.Increment(ref parent.writers) != 1)
                throw new InvalidOperationException("Concurrent device submission");
            try
            {
                parent.Before?.Invoke(key.Id,down);
                if (down) parent.held[vk]=true;
                else parent.held.TryRemove(vk,out _);
                parent.Edges.Enqueue((key.Id,down));
                parent.Applied?.Invoke(key.Id,down);
                return parent.Status?.Invoke(key.Id,down) ?? 0;
            }
            finally { Interlocked.Decrement(ref parent.writers); }
        }
        public int Destroy(nint handle,StringBuilder? error,int size)
        {
            if (handle==0 || handle!=token) return -1;
            token=0;
            parent.Closed?.Invoke();
            return parent.DestroyStatus;
        }
    }

    public string BackendName => "memory";
    public string DeviceIdentity => "fixture";
    // A backend that returns false without updating its diagnostics.
    public string? LastError => null;
    public bool Available => true;
    MouseOutputStats IMouseOutput.Stats => default;
    GamepadOutputStats IVirtualGamepad.Stats => default;
    public bool SetState(XboxGamepadState state)
    {
        if (RejectPad) return false;
        Pads.Enqueue(state);
        ReportPad?.Invoke(state);
        return true;
    }
    public void SetButton(ModeMouseButton button, bool down)
    {
        if (button != ModeMouseButton.Left) throw new InvalidOperationException("Unexpected mouse binding");
        Clicks.Enqueue(down);
        Click?.Invoke(down);
    }
    public void Move(int x, int y)
    {
        Interlocked.Add(ref Dx,x);
        Interlocked.Add(ref Dy,y);
        Motion?.Invoke(x,y);
    }
    public MenuPlacement Capture(int size) => throw new NotSupportedException();
    public System.Windows.Point Read(MenuPlacement placement) => throw new NotSupportedException();
    public void Dispose() { }
    public async ValueTask DisposeAsync() => await Runtime.StopAsync().WaitAsync(TimeSpan.FromSeconds(3));
}
