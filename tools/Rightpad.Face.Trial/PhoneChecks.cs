using System.Diagnostics;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Rightpad.Receiver.Tests;

internal static class PhoneChecks
{
    private static int passed;
    static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        Console.WriteLine("PASS "+name);
        passed++;
    }

    public static async Task<int> Main(string[] args)
    {
        if (args.Length!=0) return 2;
        int native=0;
        NativeLibrary.SetDllImportResolver(typeof(PhoneEntry).Assembly,(name,_,_)=>{
            if (!name.Contains("VirtualHid",StringComparison.OrdinalIgnoreCase)) return 0;
            Interlocked.Increment(ref native);
            throw new InvalidOperationException("Native bridge forbidden");
        });
        Check(typeof(PhoneEntry).Assembly.EntryPoint?.DeclaringType==typeof(PhoneEntry),"restricted entry");
        Check(PhoneEntry.Main([])==2 && PhoneEntry.Main(["--diagnostics"])==2 &&
            PhoneEntry.Main(["--dev-settings-path","trial-settings.json"])==2,"ordinary launches denied");
        const string root=@"C:\rightpad-artifacts\test-results\20000101-face-session-r1";
        const string exe=@"C:\rightpad-artifacts\test-results\20000101-face-phone-r1\candidate\Release\Rightpad.Receiver.exe";
        var key=Guid.NewGuid().ToString("N");
        JsonElement Plan(bool live=true,bool face=false,string purpose=PhoneEntry.Purpose) =>
            JsonSerializer.SerializeToElement(new { live, faceOutput=face, key, root, testExe=exe, purpose, session=1 });
        Check(PhoneEntry.Allowed(Plan(),key,root,exe,1),"synthetic phone plan");
        Check(!PhoneEntry.Allowed(Plan(false),key,root,exe,1),"inspection refused");
        Check(!PhoneEntry.Allowed(Plan(face:true),key,root,exe,1),"face permission refused");
        Check(!PhoneEntry.Allowed(Plan(purpose:"daily"),key,root,exe,1),"unrelated purpose refused");
        Check(!PhoneEntry.Allowed(Plan(),Guid.NewGuid().ToString("N"),root,exe,1),"wrong ticket");
        Check(!PhoneEntry.Allowed(Plan(),key,root,exe,2),"wrong session");
        Check(!PhoneEntry.Allowed(Plan(),key,root+"2",exe,1) &&
              !PhoneEntry.Allowed(Plan(),key,root,exe.Replace("phone","core"),1),"redirected paths");
        var time=DateTime.UtcNow;
        Check(PhoneEntry.Fresh(time,time.AddSeconds(-1)) && !PhoneEntry.Fresh(time,time.AddSeconds(-5)) &&
            !PhoneEntry.Fresh(time,time.AddSeconds(1)),"stale and future reserve");
        foreach (var fault in new[]{"hold","expiry","disconnect","cancel"})
        {
            long now=Stopwatch.GetTimestamp();
            var store=new RuntimeSettingsStore(RuntimeSettings.Default with {ModeControl=new(ModeBindingKind.Mouse,"left")});
            var edges=new List<bool>();
            int opens=0;
            using var signal=new FaceStopSignal();
            using var mode=new ModeSession(store,_=>true,(_,_)=>{},()=>{opens++;throw new Exception();},
                clock:()=>now,mouse:(_,down)=>edges.Add(down)){ TrialOnly=true,PhonesOnly=true };
            var letter=ModeKeys.All.Single(k=>k.Kind==ModeBindingKind.Keyboard && k.Id=="J");
            mode.UpdatePresence(new(7,now,true,"127.0.0.1"));
            Check(!mode.ObserveStopOnly(signal,now),fault+" needs sync");
            void Packet(uint seq,ModeContactPhase phase) =>
                mode.Process(new(7,mode.Generation,seq,seq==0 ? 0u : 1u,phase),IPAddress.Loopback,now);
            Packet(0,ModeContactPhase.Idle);
            Check(!await mode.PrepareTrialKeyboard(letter,store.Current,CancellationToken.None) &&
                !mode.BindTrial(letter,store.Current,()=>{},_=>true) && !mode.WatchFace(signal,now) &&
                !mode.SetFaceKeyboard(letter,true,mode.KeyboardGeneration,()=>true) && opens==0,fault+" blocked face route");
            Check(mode.ObserveStopOnly(signal,now) && !mode.ObserveStopOnly(signal,now),fault+" single observer");
            Packet(1,ModeContactPhase.Down);
            if (fault=="hold")
            {
                for(int i=0;i<99;i++){now+=Stopwatch.Frequency/10;Packet(1,ModeContactPhase.Down);}
                Check(signal.Ready(now) && mode.StopContactActive && edges.SequenceEqual([true]),"9.9 seconds preserves M");
                now+=Stopwatch.Frequency/10;
                Packet(1,ModeContactPhase.Down);
                Check(signal.Reason==FaceStopReason.ModeHold && mode.StopContactActive && edges.SequenceEqual([true]),"10 seconds, binding still held");
                Packet(2,ModeContactPhase.Up);
                Check(!signal.Ready(now) && signal.Reason==FaceStopReason.ModeHold,"lift cannot reactivate");
            }
            else
            {
                if(fault=="expiry") {now+=Stopwatch.Frequency;mode.Tick(now);}
                if(fault=="disconnect") mode.UpdatePresence(new(7,now,false,"127.0.0.1"));
                if(fault=="cancel") Packet(2,ModeContactPhase.Cancel);
                Check(signal.Reason==FaceStopReason.ModeUnavailable,fault+" revokes observation");
            }
            Check(!mode.StopContactActive && edges.SequenceEqual([true,false]) && opens==0,fault+" releases original owner once");
        }
        foreach(var test in ModeBindingTests.Cases.Concat(ModeMouseButtonTests.Cases).Concat(ModeGestureTests.Cases))
        {
            if (test.Name.Contains("WPF") || test.Name.Contains("picker") || test.Name.Contains("UDP")) continue;
            await test.Run();
            Check(true,test.Name);
        }
        foreach(var test in GamepadStateMergerTests.Cases){test.Run();Check(true,test.Name);}
        Check(native==0,"zero virtual HID calls");
        Console.WriteLine($"PASS phone preflight {passed}");
        return 0;
    }
}
