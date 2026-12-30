using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// The only composition root. No ReceiverRuntime.Start, sockets, native devices,
// cursor, feedback, startup registration, audio, camera or settings reads.
internal sealed class SimulatedDesk : IMouseOutput, IModeMenuCursor
{
    private readonly object padGate = new();
    private readonly object recorder = new();
    private readonly GamepadStateMerger pad = new();
    private readonly HashSet<ModeKey> keyboard = [];
    private readonly HashSet<ModeMouseButton> mouse = [];
    private readonly List<(string Key, bool Down, long Time)> events = [];
    private XboxGamepadState padState;
    private int linked;
    private int failCount;
    internal int SubmittedPads { get; private set; }
    internal long Dx, Dy;
    internal ModeSession Mode { get; }
    internal MouseButtonMerge Buttons { get; }
    internal SimulatedDesk(RuntimeSettings? initial = null)
    {
        Buttons = new(this);
        Mode = new(new(initial ?? RuntimeSettings.Default), s => Pad(GamepadSource.Mode, s),
            (_,_) => throw new InvalidOperationException("No phone traffic"), keyboardFactory: () => new MemoryKeyboard(this),
            menuCursor: this, mouse: (b,d) => Buttons.Set(MouseButtonSource.Mode,b,d),
            leftGamepad: s => Pad(GamepadSource.LeftBinding,s),
            leftMouse: (b,d) => Buttons.Set(MouseButtonSource.Left,b,d),
            steeringAxis: x => Pad(GamepadSource.Driving, default, x));
    }

    internal void Acquire()
    {
        if (Interlocked.CompareExchange(ref linked, 1, 0) != 0) throw new InvalidOperationException("Retire previous session");
    }
    internal void Retire(bool unknown) => Volatile.Write(ref linked, unknown ? -1 : 0);
    internal void FailNext(int count = 1) => Volatile.Write(ref failCount, count);
    private void AfterSubmission()
    {
        if (failCount > 0 && Interlocked.Decrement(ref failCount) >= 0) throw new IOException("Simulated ambiguous write");
    }

    internal bool Pad(GamepadSource source, XboxGamepadState state, short? axis = null, Func<bool>? guard = null)
    {
        lock (padGate)
        {
            if (guard != null && !guard()) throw new IOException("Expired while waiting for pad");
            padState = pad.Update(source, state, axis);
            SubmittedPads++;
            AfterSubmission();
            return true;
        }
    }
    internal XboxGamepadState PadState { get { lock (padGate) return padState; } }
    internal bool Key(string id) { lock (recorder) return keyboard.Any(k => k.Id == id); }
    internal bool Mouse(ModeMouseButton b) { lock (recorder) return mouse.Contains(b); }
    internal (string Key, bool Down, long Time)[] Edges { get { lock (recorder) return events.ToArray(); } }
    internal bool Empty
    {
        get { bool empty; lock (recorder) empty = keyboard.Count == 0 && mouse.Count == 0; return empty && PadState == default; }
    }
    private sealed class MemoryKeyboard(SimulatedDesk owner) : IModeKeyboard
    {
        public void Set(ModeKey key, bool down) => owner.SetKey(key, down);
        public void Dispose() { lock (owner.recorder) owner.keyboard.Clear(); }
    }
    private void SetKey(ModeKey key, bool down)
    {
        lock (recorder)
        {
            if (down) keyboard.Add(key); else keyboard.Remove(key);
            events.Add((key.Id, down, Report.Micros()));
            AfterSubmission();
        }
    }
    public string BackendName => "memory";
    public MouseOutputStats Stats => default;
    public string ButtonSupport => "left,right,middle,x1,x2";
    public void Move(int dx, int dy) { lock (recorder) { Dx += dx; Dy += dy; } }
    public void SetButton(ModeMouseButton button, bool down)
    {
        lock (recorder)
        {
            if (down) mouse.Add(button); else mouse.Remove(button);
            events.Add((button.ToString(), down, Report.Micros()));
            AfterSubmission();
        }
    }
    MenuPlacement IModeMenuCursor.Capture(int size) => throw new NotSupportedException();
    System.Windows.Point IModeMenuCursor.Read(MenuPlacement placement) => throw new NotSupportedException();
    public void Dispose() => Mode.Dispose();
}
