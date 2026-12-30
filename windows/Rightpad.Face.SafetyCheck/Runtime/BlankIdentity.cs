using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// A local test-window capability. Do not resolve, title, enumerate or sample
// any other foreground window. Each process checks the input desktop itself.
internal sealed record BlankIdentity(long Handle,int Owner,long Created,uint Thread,int Session,int Marker)
{
    private const string Property = "Rightpad.Face.SafetyCheck.Blank.v1";
    private static readonly WindowsInputEnvironmentSnapshot.Reads desktop = new();
    private static readonly int session = ProcessSession();
    private static int ProcessSession() { using var me=Process.GetCurrentProcess(); return me.SessionId; }
    private nint Hwnd => (nint)Handle;
    internal TrialTarget Target => new(Hwnd,Owner,Created,true,true,true,true);

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetProcessWindowStation();
    [DllImport("user32.dll")] private static extern nint GetThreadDesktop(uint thread);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern bool GetUserObjectInformationW(nint obj,int kind,StringBuilder value,int size,out int needed);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern bool SetPropW(nint hwnd,string name,nint value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern nint GetPropW(nint hwnd,string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    private static extern nint RemovePropW(nint hwnd,string name);

    private static bool Named(nint handle,string expected)
    {
        var name = new StringBuilder(64);
        return handle!=0 && GetUserObjectInformationW(handle,2,name,128,out _) &&
            string.Equals(name.ToString(),expected,StringComparison.OrdinalIgnoreCase);
    }

    private static bool Interactive() => session>0 && desktop.ActiveConsoleSession()==session &&
        Named(GetProcessWindowStation(),"WinSta0") && Named(GetThreadDesktop(GetCurrentThreadId()),"Default") &&
        string.Equals(desktop.InputDesktop(),"Default",StringComparison.OrdinalIgnoreCase);

    internal static void RequireDesktop()
    {
        if (!Environment.UserInteractive || !Interactive() ||
            !desktop.ProcessInfo((uint)Environment.ProcessId).Integrity.StartsWith("Medium (",StringComparison.Ordinal))
            throw new InvalidOperationException("Expected active WinSta0/Default with Medium integrity");
    }

    internal static BlankIdentity Register(nint hwnd)
    {
        using var me=Process.GetCurrentProcess();
        uint thread=GetWindowThreadProcessId(hwnd,out uint pid);
        int marker=Random.Shared.Next(1,int.MaxValue);
        if (hwnd==0 || pid!=me.Id || thread!=GetCurrentThreadId() || !Interactive() ||
            GetPropW(hwnd,Property)!=0 || !SetPropW(hwnd,Property,marker))
            throw new InvalidOperationException("Cannot register this dedicated WPF target");
        return new(hwnd,me.Id,me.StartTime.ToUniversalTime().Ticks,thread,session,marker);
    }

    private bool Matches() => Handle!=0 && Marker>0 && Thread!=0 &&
        GetWindowThreadProcessId(Hwnd,out uint pid)==Thread && pid==Owner && GetPropW(Hwnd,Property)==Marker;

    internal void Invalidate()
    {
        if (Owner==Environment.ProcessId && GetCurrentThreadId()==Thread && Matches()) RemovePropW(Hwnd,Property);
    }

    // Verify the identity once at admission on each side of the private pipe.
    // Subsequent samples require the same live HWND, marker, PID and UI thread.
    internal bool Admit()
    {
        if (!Matches() || Owner<=0 || Created<=0 || Session!=session) return false;
        using var owner=Process.GetProcessById(Owner);
        return owner.StartTime.ToUniversalTime().Ticks==Created && owner.SessionId==session &&
            string.Equals(owner.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase) &&
            !owner.HasExited && Current();
    }

    internal TrialTarget Observe()
    {
        try
        {
            if (!Matches()) return Target with {Open=false};
            if (Session!=session || !Interactive() || !Named(GetThreadDesktop(Thread),"Default"))
                return Target with {OnDesktop=false};
            // Modifiers are exercised only as constructed flags in this rehearsal.
            bool front=GetForegroundWindow()==Hwnd && IsWindowVisible(Hwnd) && !IsIconic(Hwnd);
            return Target with { Open=Matches(), Foreground=front && GetForegroundWindow()==Hwnd };
        }
        catch { return Target with {OnDesktop=false}; }
    }

    internal bool Current() => Observe().Check(Target)==FaceStopReason.None;
}
