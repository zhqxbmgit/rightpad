using Rightpad.Receiver;
using System.Reflection;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static async Task KeyboardChecks(Dictionary<string,byte[]> frames)
    {
        Check(!typeof(NativeModeKeyboard).GetMethods(BindingFlags.NonPublic|BindingFlags.Static)
            .Any(m=>m.Attributes.HasFlag(MethodAttributes.PinvokeImpl)),"no native keyboard exports in simulation");
        Check(Refused(()=>new NativeModeKeyboard()),"default backend cannot open in isolated build");
        foreach (var fault in new[]{"abi","version","create","identity","handle","close","ok"})
        {
            await using var live=new MemoryReceiver(frames);
            int closed=0;
            live.Closed=()=>closed++;
            if (fault=="abi") live.Abi=1;
            if (fault=="version") live.Extension=2;
            if (fault=="create") live.CreateStatus=3;
            if (fault=="handle") live.InvalidHandle=true;
            if (fault=="identity") live.MissingIdentity=true;
            if (fault=="close") live.DestroyStatus=5;
            await live.Start();
            var key=KeyMap.Get(BlankTap.Left!.Key);
            bool ok=false;
            try { ok=await live.Mode.PrepareTrialKeyboard(key,live.Settings.Current,CancellationToken.None); }
            catch (IOException) { }
            Check(ok==(fault is "ok" or "close") && live.Edges.IsEmpty &&
                live.Creates==(fault is "abi" or "version" ? 0 : 1),"keyboard preflight "+fault);
            if (ok)
            {
                Check(live.Mode.SetMoveKeyboard(new(LeftThumbY:short.MaxValue),live.Mode.KeyboardGeneration) &&
                    live.Mode.SetMoveKeyboard(default,live.Mode.KeyboardGeneration) &&
                    live.Edges.SequenceEqual([("W",true),("W",false)]) && live.Creates==1,
                    "shared native wrapper across phone and trial preparation");
            }
            var mode=live.Mode;
            await live.Runtime.StopAsync();
            Check(mode.KeyboardUnconfirmed==(fault=="close"),"ambiguous close retained "+fault);
            Check(closed==(fault is "identity" or "close" or "ok" ? 1 : 0),"single valid-handle close "+fault);
        }
        Passed("NativeModeKeyboard managed boundary: ABI, extension, identity, handle, status, shared handle and destruction");
    }

    private static void WindowChecks()
    {
        TrialReadback New(Func<int,short?>? read=null)
        {
            var w=new TrialReadback(Blank,"J",read??(_=>0));
            _=new FirstTap(BlankTap,RuntimeSettings.Default,Blank,()=>Blank,window:w);
            return w;
        }
        const int make=0x00240001,brk=unchecked((int)0xC0240001);
        foreach (var vk in new[]{0xA0,0xA1,0xA2,0xA3,0xA4,0xA5,0x5B,0x5C})
        {
            var w=New(key=>key==vk ? short.MinValue : (short)0);
            Check(!w.BeforeWrite(true) && !w.Observe().ModifiersClear,"async modifier "+vk);
            w=New();
            w.BeforeWrite(true);
            TrialWindowMessages.Dispatch(w,Blank.Window,TrialReadback.Down,'J',make,Environment.TickCount,
                key=>key==vk || key=='J' ? short.MinValue : (short)0);
            Check(!w.Observe().ModifiersClear,"queued modifier "+vk);
        }
        Check(!New(_=>null).BeforeWrite(true) && !New(_=>throw new IOException()).BeforeWrite(true),
            "unknown key state is unsafe");
        var once=New();
        Check(Refused(()=>_ = new FirstTap(BlankTap,RuntimeSettings.Default,Blank,()=>Blank,window:once)) &&
            Refused(()=>_ = new FirstTap(BlankTap,RuntimeSettings.Default,Blank,()=>Blank,
                window:new(Blank,"K",_=>0))),"no cross-window or cross-key reuse");
        foreach (string fault in new[]{"none","wrong-window","premature","stale","wrong-key","repeat",
            "again","extended","alt","system","zero-scan","before-up","wrong-scan","wrong-up","double-up","closed",
            "queue-missed-down","queue-still-down","queue-error"})
        {
            var w=New();
            short? Pressed(int key) => fault=="queue-error" ? throw new IOException() :
                key=='J' && fault!="queue-missed-down" ? short.MinValue : (short)0;
            short? Released(int key) => key=='J' && fault=="queue-still-down" ? short.MinValue : (short)0;
            if (fault=="premature") w.Message(Blank.Window,TrialReadback.Down,'J',make,Environment.TickCount,Pressed);
            w.BeforeWrite(true);
            int data=fault switch
            {
                "repeat"=>make+1, "again"=>make|1<<30, "extended"=>make|1<<24,
                "alt"=>make|1<<29,"zero-scan"=>1,_=>make
            };
            w.Message(fault=="wrong-window" ? 12 : Blank.Window,
                fault=="system" ? TrialReadback.SysDown : TrialReadback.Down,
                fault=="wrong-key" ? 'K' : 'J',data,unchecked(Environment.TickCount-(fault=="stale" ? 1000 : 0)),Pressed);
            if (fault=="closed") w.Update(Blank with {Open=false});
            if (fault!="before-up") w.BeforeWrite(false);
            w.Message(Blank.Window,TrialReadback.Up,'J',
                fault=="wrong-scan" ? brk+65536 : fault=="wrong-up" ? make : brk,Environment.TickCount,Released);
            if (fault=="double-up") w.Message(Blank.Window,TrialReadback.Up,'J',brk,Environment.TickCount,Released);
            Check(w.Released()==(fault=="none"),"window sequence "+fault);
        }
        var id=Guid.NewGuid();
        var reserve=new Progress(id,2,Stage.Reserve,100,100_100,Press:true);
        foreach (bool confirm in new[]{false,true})
        {
            var watch=new WatchPolicy(id,100,true);
            Check(watch.Step(reserve,100).Trip==Trip.None &&
                (watch.Step(reserve with {Stage=Stage.Commit,WindowConfirmed=confirm},200).Trip==Trip.None)==confirm &&
                watch.Step(reserve with {Number=3,Arrival=201},201).Trip!=Trip.None,
                "one-shot guard receipt required "+confirm);
        }
        Passed("dedicated window DOWN/UP, eight modifiers, rejected messages and guard receipt");
    }
}
