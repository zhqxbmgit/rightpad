using System.Runtime.InteropServices;
using System.Windows.Interop;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Prepared for a separately authorized run. Neither --check nor
// --desktop-check attaches this adapter. No global listener or message send.
internal sealed class TrialWindowMessages : IDisposable
{
    private readonly HwndSource source;
    private readonly BlankIdentity window;
    internal readonly TrialReadback Readback;
    internal readonly FirstTap Trial;

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern short GetKeyState(int key);
    [DllImport("user32.dll")] private static extern int GetMessageTime();

    internal TrialWindowMessages(BlankIdentity window,Routes approved,RuntimeSettings phone)
    {
        if (window.Owner!=Environment.ProcessId || !window.Admit()) throw new InvalidOperationException();
        this.window=window;
        source=HwndSource.FromHwnd(window.Target.Window) ?? throw new InvalidOperationException();
        source.Dispatcher.VerifyAccess();
        var route=approved.Left ?? approved.Right ?? throw new InvalidOperationException();
        Readback=new(window.Target,KeyMap.Get(route.Key).Id,vk=>window.Current() ? GetAsyncKeyState(vk) : null);
        Trial=new(approved,phone,window.Target,()=>window.Target,window,window:Readback);
        source.AddHook(Receive);
    }

    private nint Receive(nint hwnd,int msg,nint vk,nint data,ref bool handled)
    {
        if (hwnd!=window.Target.Window) return 0;
        if (msg is 0x0008 or 0x0010 or 0x0082) // KILLFOCUS, CLOSE, NCDESTROY
            Readback.Update(window.Target with { Foreground=false });
        if (msg is TrialReadback.Down or TrialReadback.Up or TrialReadback.SysDown or TrialReadback.SysUp)
        {
            try
            {
                var state=window.Observe();
                Readback.Update(state);
                if (state.Check(window.Target)==FaceStopReason.None)
                    Dispatch(Readback,hwnd,msg,vk,data,GetMessageTime(),key=>GetKeyState(key));
            }
            catch { Readback.Update(window.Target with { Open=false }); }
        }
        return 0; // Observe only. Never suppress a user's message.
    }

    internal static void Dispatch(TrialReadback readback,nint hwnd,int msg,nint vk,nint data,
        int queued,Func<int,short?> queueState)
    {
        // Reject a modifier in the UI thread's queued state even if it has
        // already been released by the time the asynchronous sample is taken.
        readback.Message(hwnd,msg,vk,data,queued,queueState);
    }

    public void Dispose()
    {
        Readback.Cancel();
        if (!source.IsDisposed) source.RemoveHook(Receive);
    }
}
