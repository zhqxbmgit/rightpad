using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace Rightpad.Face.PairWatch;

// Only the interval between two completed worker lifetimes may lend focus.
// The UI also checks the phase, the exact recipient, and its own window state.
internal sealed class FocusTransfer
{
    private long started;
    private nint viewer,settings;
    private int owner;
    private Func<bool>? resumed;
    internal void Bind(nint handle,Func<bool> check) {viewer=handle;resumed=check;}
    internal void Pin()
    {
        var center=new Center();
        settings=center.Handle;
        owner=center.ProcessId;
        if(viewer==0 || !Desktop.Owned(viewer,Environment.ProcessId) ||
           !Desktop.Owned(settings,owner)) throw new InvalidOperationException();
    }

    internal static bool Permitted(Progress status,bool minimized,nint target,nint actual,
        bool sameOwner,TimeSpan elapsed) =>
        status.Leg==2 && status.Phase is NightPhase.Switching or NightPhase.Releasing &&
        !minimized && target!=0 && actual==target && sameOwner &&
        elapsed>=TimeSpan.Zero && elapsed<TimeSpan.FromSeconds(12);

    internal bool Expected(Progress status,bool minimized)
    {
        long at=Volatile.Read(ref started);
        return at!=0 && Permitted(status,minimized,settings,Desktop.GetForegroundWindow(),
            Desktop.Owned(settings,owner),Stopwatch.GetElapsedTime(at));
    }

    internal static void Visit(Action enter,Action action,Action leave,Func<bool> returned,CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        try
        {
            enter();
            stop.ThrowIfCancellationRequested();
            action();
        }
        finally { leave(); }
        stop.ThrowIfCancellationRequested();
        if(!returned()) throw new InvalidOperationException("Viewer did not resume");
    }

    private readonly ExposureTransition simulated=new();
    private bool simulatedAuto=true;
    internal void Simulate(Action operation,CancellationToken stop,bool restore)
    {
        bool atCenter=false;
        Visit(()=>atCenter=true,()=>
        {
            if(!atCenter || simulatedAuto==restore) throw new InvalidOperationException();
            int reads=0;
            simulated.Apply(restore,()=>
            {
                operation();
                simulatedAuto=restore;
            },()=>atCenter && ++reads>=2 && simulatedAuto==restore,()=>{});
        },()=>atCenter=false,()=>!atCenter && simulatedAuto==restore,stop);
    }

    internal bool ViewerInFront=>Desktop.Owned(viewer,Environment.ProcessId) &&
        Desktop.GetForegroundWindow()==viewer && !Desktop.IsIconic(viewer);

    internal void Exchange(Action operation,CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        if(!Desktop.Owned(settings,owner) || !ViewerInFront)
            throw new InvalidOperationException("Viewer lost focus");
        bool minimized=Desktop.IsIconic(settings);
        long start=Stopwatch.GetTimestamp();
        Volatile.Write(ref started,start);
        try
        {
            Visit(()=>
            {
                Desktop.Bring(settings,owner);
                if(Desktop.GetForegroundWindow()!=settings || Desktop.IsIconic(viewer))
                    throw new InvalidOperationException("Interrupted transfer");
            },operation,()=>
            {
                // Do not reactivate over an unrelated app or undo a user minimization.
                try
                {
                    if(Desktop.GetForegroundWindow()==settings && !Desktop.IsIconic(viewer) &&
                       Desktop.Owned(viewer,Environment.ProcessId)) Desktop.SetForegroundWindow(viewer);
                }
                finally
                {
                    if(minimized) Desktop.Minimize(settings,owner);
                }
            },()=>
            {
                Desktop.RequireFront(viewer,Environment.ProcessId);
                return resumed?.Invoke()==true;
            },stop);
            if(Stopwatch.GetElapsedTime(start)>=TimeSpan.FromSeconds(12))
                throw new TimeoutException("Focus transfer");
        }
        finally { Volatile.Write(ref started,0); }
        stop.ThrowIfCancellationRequested();
    }
}

internal static class Desktop
{
    [DllImport("user32.dll")] internal static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(nint handle);
    [DllImport("user32.dll")] internal static extern bool IsIconic(nint handle);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint handle);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(nint handle,int command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint handle,out uint id);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Pixel point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint handle,uint flags);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint handle,ref Pixel point);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint handle,uint message,
        nuint wParam,nint lParam,uint flags,uint ms,out nuint result);
    [StructLayout(LayoutKind.Sequential)]
    private struct Pixel { internal int X,Y; }

    internal static bool Owned(nint handle,int pid) => handle!=0 &&
        GetWindowThreadProcessId(handle,out uint id)!=0 && id==pid;

    private static void Require(bool ok)
    {
        if(!ok) throw new InvalidOperationException("Cannot confirm foreground target");
    }

    internal static void RequireFront(nint handle,int pid) =>
        Require(SpinWait.SpinUntil(()=>GetForegroundWindow()==handle && Owned(handle,pid) &&
            IsWindowVisible(handle) && !IsIconic(handle),1300));

    internal static void Bring(nint handle,int pid)
    {
        Require(Owned(handle,pid));
        if(IsIconic(handle))
        {
            Require(ShowWindowAsync(handle,9)); // SW_RESTORE
            Require(SpinWait.SpinUntil(()=>!IsIconic(handle),1200));
        }
        if(GetForegroundWindow()!=handle) SetForegroundWindow(handle);
        RequireFront(handle,pid);
    }

    internal static void Minimize(nint handle,int pid)
    {
        Require(Owned(handle,pid));
        if(!IsIconic(handle))
        {
            Require(ShowWindowAsync(handle,7)); // SW_SHOWMINNOACTIVE
            Require(SpinWait.SpinUntil(()=>IsIconic(handle),1200));
        }
    }

    internal static bool Eligible(bool foreground,bool visible,bool sameProcess,bool sameElement,
        bool idle,bool expectedState) => foreground && visible && sameProcess && sameElement && idle && expectedState;

    // A normal client-area button press/release addressed only to the hit
    // window. No global cursor motion, desktop SendInput or guessed coordinates.
    internal static void Press(nint window,int pid,AutomationElement toggle,bool expectedAuto)
    {
        nint previous=SetThreadDpiAwarenessContext(-4);
        Require(previous!=0);
        try
        {
            var rect=toggle.Current.BoundingRectangle;
            Require(!rect.IsEmpty && rect.Width>=8 && rect.Height>=8 &&
                toggle.Current.AutomationId.Split('.').Last()=="pbAutoExposure");
            var point=new Pixel { X=checked((int)(rect.Left+rect.Width/2)), Y=checked((int)(rect.Top+rect.Height/2)) };
            var hit=WindowFromPoint(point);
            var control=AutomationElement.FromPoint(new Point(point.X,point.Y));
            var state=((TogglePattern)toggle.GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState;
            Require(Eligible(GetForegroundWindow()==window, !toggle.Current.IsOffscreen && toggle.Current.IsEnabled,
                Owned(hit,pid) && GetAncestor(hit,2)==window && control.Current.ProcessId==pid,
                Automation.Compare(toggle,control), (GetAsyncKeyState(1)&0x8000)==0 && (GetAsyncKeyState(2)&0x8000)==0,
                state==(expectedAuto?ToggleState.On:ToggleState.Off)));
            var local=point;
            Require(ScreenToClient(hit,ref local) && local.X is >=0 and <=32767 && local.Y is >=0 and <=32767);
            nint coordinates=local.X | (local.Y<<16);
            Require(GetForegroundWindow()==window && WindowFromPoint(point)==hit && Owned(hit,pid));
            bool down=false,up=false;
            try { down=SendMessageTimeoutW(hit,0x0201,1,coordinates,0x22,600,out _)!=0; }
            finally
            {
                if(Owned(hit,pid)) up=SendMessageTimeoutW(hit,0x0202,0,coordinates,0x22,600,out _)!=0;
            }
            Require(down && up);
        }
        finally { SetThreadDpiAwarenessContext(previous); }
    }
}
