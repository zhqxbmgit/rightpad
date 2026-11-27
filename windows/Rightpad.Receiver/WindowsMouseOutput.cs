using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Receiver;

internal sealed class WindowsMouseOutput : IMouseOutput
{
    public string BackendName => "SendInput";
    public MouseOutputStats Stats => new(SuccessfulEvents, FailedCalls, LeftDownSuccess, LeftUpSuccess,
        LeftButtonFailures, SuccessfulCalls, AllFailedCalls, LastSuccessfulAtTicks, LastFailedAtTicks,
        IntendedRelativeDxTotal, IntendedRelativeDyTotal, IntendedAbsDxTotal, IntendedAbsDyTotal);
    // LeftButtonController owns SendInput button release; this backend has no native lifetime.
    public void Dispose() { }
    internal const uint InputMouse = 0;
    internal const uint MouseMove = 0x0001;
    internal const uint MouseLeftDown = 0x0002;
    internal const uint MouseLeftUp = 0x0004;
    internal const uint MouseRightDown = 0x0008;
    internal const uint MouseRightUp = 0x0010;
    internal const uint MouseMiddleDown = 0x0020;
    internal const uint MouseMiddleUp = 0x0040;
    internal const uint MouseXDown = 0x0080;
    internal const uint MouseXUp = 0x0100;

    [StructLayout(LayoutKind.Sequential)]
    internal struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    // MOUSEINPUT is the largest member of Win32 INPUT's native union.
    [StructLayout(LayoutKind.Explicit)]
    internal struct InputUnion
    {
        [FieldOffset(0)] public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeInput
    {
        public uint Type;
        public InputUnion Data;
    }

    [DllImport("user32.dll", EntryPoint = "SendInput", ExactSpelling = true, SetLastError = true)]
    private static extern uint SendInput(uint count, ref NativeInput input, int size);

    internal delegate uint SendInputCall(uint count, ref NativeInput input, int size);
    private readonly SendInputCall send;
    private readonly Func<int> getError;
    private static readonly int InputSize = Marshal.SizeOf<NativeInput>();

    private long successfulEvents, failedCalls, successfulCalls, allFailedCalls, lastSuccessfulAtTicks, lastFailedAtTicks;
    public long SuccessfulEvents => Interlocked.Read(ref successfulEvents);
    public long FailedCalls => Interlocked.Read(ref failedCalls);
    public long SuccessfulCalls => Interlocked.Read(ref successfulCalls);
    public long AllFailedCalls => Interlocked.Read(ref allFailedCalls);
    public long LastSuccessfulAtTicks => Interlocked.Read(ref lastSuccessfulAtTicks);
    public long LastFailedAtTicks => Interlocked.Read(ref lastFailedAtTicks);
    private long intendedRelativeDxTotal, intendedRelativeDyTotal, intendedAbsDxTotal, intendedAbsDyTotal;
    public long IntendedRelativeDxTotal => Interlocked.Read(ref intendedRelativeDxTotal);
    public long IntendedRelativeDyTotal => Interlocked.Read(ref intendedRelativeDyTotal);
    public long IntendedAbsDxTotal => Interlocked.Read(ref intendedAbsDxTotal);
    public long IntendedAbsDyTotal => Interlocked.Read(ref intendedAbsDyTotal);
    private readonly Func<long> monotonicNow;
    private readonly FlightRecorder? flightRecorder;
    private readonly HitchTraceRecorder? hitchTrace;
    private readonly long runtimeRun;
    private long leftDownSuccess, leftUpSuccess, leftButtonFailures;
    public long LeftDownSuccess => Interlocked.Read(ref leftDownSuccess);
    public long LeftUpSuccess => Interlocked.Read(ref leftUpSuccess);
    public long LeftButtonFailures => Interlocked.Read(ref leftButtonFailures);

    public void LeftDown() => Button(MouseLeftDown);
    public void LeftUp() => Button(MouseLeftUp);
    public string ButtonSupport => "left,right,middle,x1,x2";
    public void SetButton(ModeMouseButton button, bool down) => Button(button switch
    {
        ModeMouseButton.Left => down ? MouseLeftDown : MouseLeftUp,
        ModeMouseButton.Right => down ? MouseRightDown : MouseRightUp,
        ModeMouseButton.Middle => down ? MouseMiddleDown : MouseMiddleUp,
        ModeMouseButton.X1 or ModeMouseButton.X2 => down ? MouseXDown : MouseXUp,
        _ => throw new ArgumentOutOfRangeException(nameof(button))
    }, button switch { ModeMouseButton.X1 => 1u, ModeMouseButton.X2 => 2u, _ => 0u });

    private void Button(uint flags, uint mouseData = 0)
    {
        var input = new NativeInput
        {
            Type = InputMouse,
            Data = new InputUnion { Mouse = new MouseInput { Flags = flags, MouseData = mouseData } }
        };
        uint inserted = send(1, ref input, InputSize);
        if (inserted != 1)
        {
            int error = getError();
            Interlocked.Increment(ref leftButtonFailures);
            RecordFailure("button", inserted, error);
            throw new Win32Exception(error,
                $"SendInput button={ButtonName(flags)} inserted={inserted} expected=1 win32Error={error}. Cause may not be reported by Windows (including UIPI).");
        }
        RecordSuccess();
        if (flags == MouseLeftDown) Interlocked.Increment(ref leftDownSuccess);
        else if (flags == MouseLeftUp) Interlocked.Increment(ref leftUpSuccess);
    }

    private static string ButtonName(uint flags) => flags switch
    {
        MouseLeftDown => "LEFT_DOWN", MouseLeftUp => "LEFT_UP",
        MouseRightDown => "RIGHT_DOWN", MouseRightUp => "RIGHT_UP",
        MouseMiddleDown => "MIDDLE_DOWN", MouseMiddleUp => "MIDDLE_UP",
        MouseXDown => "X_DOWN", MouseXUp => "X_UP",
        _ => flags.ToString()
    };

    public WindowsMouseOutput(FlightRecorder? flightRecorder = null, HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0)
        : this(SendInput, Marshal.GetLastPInvokeError, null, flightRecorder, hitchTrace, runtimeRun) { }

    // Small native-call seam for verifying failure handling without injecting input.
    internal WindowsMouseOutput(SendInputCall send, Func<int> getError, Func<long>? monotonicNow = null, FlightRecorder? flightRecorder = null,
        HitchTraceRecorder? hitchTrace = null, long runtimeRun = 0)
    {
        this.send = send;
        this.getError = getError;
        this.monotonicNow = monotonicNow ?? Stopwatch.GetTimestamp;
        this.flightRecorder = flightRecorder;
        this.hitchTrace = hitchTrace;
        this.runtimeRun = runtimeRun;
    }

    public void Move(int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        var input = new NativeInput
        {
            Type = InputMouse,
            Data = new InputUnion { Mouse = new MouseInput { Dx = dx, Dy = dy, Flags = MouseMove } }
        };
        // Count attempted relative input, including failed calls; never query Windows state here.
        Interlocked.Add(ref intendedRelativeDxTotal, dx);
        Interlocked.Add(ref intendedRelativeDyTotal, dy);
        Interlocked.Add(ref intendedAbsDxTotal, Math.Abs((long)dx));
        Interlocked.Add(ref intendedAbsDyTotal, Math.Abs((long)dy));
        long submitAt = hitchTrace is null ? 0 : Stopwatch.GetTimestamp();
        uint inserted = send(1, ref input, InputSize);
        // Preserve the native last-error value before diagnostics makes any managed calls.
        int submitError = inserted != 1 ? getError() : 0;
        hitchTrace?.Write(new(HitchKind.NativeSubmit, submitAt, End: Stopwatch.GetTimestamp(),
            RuntimeRun: runtimeRun, Dx: dx, Dy: dy, Status: inserted == 1 ? HitchStatus.Success : HitchStatus.Failure));
        if (inserted != 1)
        {
            int error = submitError;
            Interlocked.Increment(ref failedCalls);
            RecordFailure("move", inserted, error);
            throw new Win32Exception(error,
                $"SendInput inserted={inserted} expected=1 win32Error={error}. Cause may not be reported by Windows (including UIPI).");
        }
        Interlocked.Increment(ref successfulEvents);
        RecordSuccess();
    }
    private void RecordSuccess() { Interlocked.Increment(ref successfulCalls); Interlocked.Exchange(ref lastSuccessfulAtTicks, monotonicNow()); }
    private void RecordFailure(string kind, uint inserted, int error)
    {
        Interlocked.Increment(ref allFailedCalls); Interlocked.Exchange(ref lastFailedAtTicks, monotonicNow());
        flightRecorder?.Event("send_input_failure", ("kind", kind), ("inserted", inserted), ("win32Error", error));
    }
}
