using System.Diagnostics;

namespace Rightpad.Face.PairWatch;

// The independent task watches one external off/on pair. It never commands
// the off transition. Loss of the parent cannot cancel the recovery deadline.
internal static class Foreground
{
    internal static int Serve()
    {
        if(!SingleUse.GuardClaim()) return 64;
        var device=new Center();
        if(!device.ReadAuto()) return 65;
        Thread.Sleep(100);
        if(!device.ReadAuto()) return 65;
        Console.WriteLine("ARMED");
        var elapsed=Stopwatch.StartNew();
        int result=Monitor(device.Sample,()=>device.Change(true),()=>elapsed.ElapsedMilliseconds,
            ()=>Thread.Sleep(160),90000,60000);
        Diagnostics.Note("foreground result="+result);
        Console.WriteLine(result==0?"RESTORED":"INCOMPLETE");
        return result;
    }

    private static int Monitor(Func<(bool Auto,bool Ready)> read,Action recover,Func<long> now,
        Action delay,long startLimit,long manualLimit)
    {
        long deadline=now()+startLimit;
        bool off=false,emergency=false;
        int stable=0,manual=0,restored=0;
        try
        {
            while(now()<deadline)
            {
                try
                {
                    var state=read();
                    if(!state.Auto)
                    {
                        if(!off) { off=true;deadline=now()+manualLimit; }
                        restored=0;
                        stable=state.Ready?stable+1:0;
                        manual=Math.Max(manual,stable);
                    }
                    else if(off)
                    {
                        stable=0;
                        if(++restored>=2) break;
                    }
                }
                catch(Exception ex)
                {
                    restored=stable=0;
                    Diagnostics.Note("incomplete sample="+ex.GetType().Name);
                }
                delay();
            }
        }
        finally
        {
            // The actual recovery action always rechecks identity and position.
            // Confirm both automatic settings and the preview state afterwards.
            if(restored<2)
            {
                Diagnostics.Note("deadline verification");
                for(int i=0;i<14 && restored<2;i++)
                {
                    try
                    {
                        var state=read();
                        if(state.Auto) restored++;
                        else if(!emergency) { restored=0;recover();emergency=true; }
                        else restored=0;
                    }
                    catch(Exception) { restored=0; }
                    delay();
                }
            }
        }
        return restored<2?74:!off?71:manual<2?72:emergency?73:0;
    }

    internal static void Exercise()
    {
        static void Case((bool Auto,bool Ready)[] steps,int code,int writes,bool stuck=false)
        {
            int t=0,requests=0;
            var end=steps[^1];
            int result=Monitor(()=>t<steps.Length?steps[t]:end,
                ()=>{if(++requests==1 && !stuck) end=(true,true);},()=>t,()=>t++,5,6);
            if(result!=code || requests!=writes) throw new InvalidDataException("Foreground fixture");
        }
        var auto=(true,true);
        var manual=(false,true);
        var pending=(false,false);
        Case([auto,pending,manual,manual,auto,auto],0,0);
        Case([auto,manual,auto,auto],72,0);
        Case([auto,pending,pending,auto,auto],72,0);
        Case([auto],71,0);
        Case([auto,manual,manual],73,1);
        Case([auto,manual,manual],74,1,true);
        Console.WriteLine("PASS foreground readback, incomplete readings, no click, deadline and failed recovery");
    }
}
