using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.ExposurePair;

// Virtual controls only. Include inactive settings to detect a mode switch
// which silently changes the next manual exposure or resets the auto profile.
internal readonly record struct Settings(bool Auto,bool Face,int EvThirds,uint Floor,uint Ceiling,
    int ShutterTicks,uint Iso,bool ManualIsoFixed)
{
    internal bool Complete=>EvThirds is >=-9 and <=9 && Floor>0 && Ceiling>=Floor &&
        ShutterTicks is >0 and <=166667 && Iso>0 && ManualIsoFixed;

    internal void Verify(ControlExposure c)
    {
        if((c.Auto??c.RawAuto)!=Auto || c.RawAuto is bool raw && raw!=Auto ||
            c.Auto is bool extended && extended!=Auto ||
            !Auto && (c.IsoAuto!=false || c.Iso!=Iso || c.ExposureMs is not double ms ||
                !double.IsFinite(ms) || Math.Abs(ms-ShutterTicks/10000d)>.0001))
            throw new InvalidDataException("Exposure control did not confirm the requested profile");
    }
}

internal sealed class VirtualDevice
{
    internal static readonly Settings Example=new(true,true,0,100,6400,166667,6400,true);
    internal Settings Current=Example;
    internal int Identity=1, Writes, IgnoreWrites;
    internal bool Readable=true, CanRestore=true, CorruptNext;
    internal Settings Read(int expected)
    {
        if(!Readable || expected!=Identity) throw new InvalidDataException("Unverified virtual device");
        return Current;
    }
    internal void Set(int expected,Settings target)
    {
        if(!CanRestore || expected!=Identity) throw new InvalidDataException("Target changed");
        Writes++;
        if(IgnoreWrites>0) { IgnoreWrites--;return; }
        Current=CorruptNext?target with { Face=!target.Face }:target;
        CorruptNext=false;
    }
}

// One writer owns both the snapshot and restoration. Disconnect, timeout and
// explicit stop converge here. No observation result can release the guard.
internal sealed class Protection
{
    private readonly VirtualDevice device;
    private readonly int identity;
    private readonly Settings saved;
    private bool changed,started,closed;
    internal bool Verified {get;private set;}
    internal bool Pending=>closed && !Verified;
    internal Settings Expected=>changed?saved with {Auto=!saved.Auto}:saved;

    internal Protection(VirtualDevice target)
    {
        device=target;
        identity=device.Identity;
        saved=device.Read(identity);
        if(identity!=1 || !device.CanRestore || !saved.Complete || device.Read(identity)!=saved)
            throw new InvalidDataException("No complete restorable snapshot");
    }

    internal void Check()
    {
        if(closed || device.Read(identity)!=Expected || !device.CanRestore)
            throw new InvalidDataException("Profile changed or protection lost");
    }

    internal Settings Begin(bool priorReleased)
    {
        Check();
        if(!started) { started=true; return Expected; }
        if(!priorReleased || changed) throw new InvalidDataException("Unreleased or duplicate leg");
        changed=true;
        device.Set(identity,Expected);
        Check();
        return Expected;
    }

    internal bool Restore()
    {
        closed=true;
        if(Verified) return true;
        for(int attempt=0;attempt<3;attempt++)
        {
            try
            {
                if(device.Read(identity)!=saved) device.Set(identity,saved);
                if(device.Read(identity)==saved && device.Read(identity)==saved)
                    return Verified=true;
            }
            catch(InvalidDataException) { /* identity, access or capability unavailable */ }
        }
        return false;
    }

    // A separate test process holds a simulated profile. Its input can be
    // closed or stalled by the harness after switch. Only fixed tokens cross.
    internal static int ExerciseHost()
    {
        var target=new VirtualDevice();
        var guard=new Protection(target);
        string reason="invalid";
        try
        {
            guard.Begin(false);
            Console.WriteLine("ARMED");
            if(!Wait("switch",5000,out reason)) return 2;
            guard.Begin(true);
            Console.WriteLine("SWITCHED");
            Wait("finish",1500,out reason);
        }
        finally
        {
            if(!guard.Restore() || target.Current!=VirtualDevice.Example || target.Writes!=2)
                throw new InvalidDataException("Virtual restoration");
            Console.WriteLine("RESTORED "+reason);
        }
        return reason=="invalid"?2:0;

        static bool Wait(string expected,int milliseconds,out string outcome)
        {
            // Console.In may perform 'async' reads synchronously.
            var input=Task.Run(Console.ReadLine);
            if(!input.Wait(milliseconds)) { outcome="deadline";return false; }
            outcome=input.Result==expected?"ok":input.Result==null?"disconnect":"invalid";
            return outcome=="ok";
        }
    }
}
