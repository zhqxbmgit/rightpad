namespace Rightpad.Face.PairWatch;

// No native windows, desktop input, device discovery, or model.
internal static class ForegroundChecks
{
    internal const string Receipt="PASS foreground recipient, phases, cancellation, return, hit tests and one press per mode";
    private static void Need(bool ok)
    {
        if(!ok) throw new InvalidDataException("foreground fixture");
    }
    private static void Reject(Action action)
    {
        try { action(); }
        catch(Exception ex) when(ex is InvalidOperationException or InvalidDataException or OperationCanceledException) { return; }
        throw new InvalidDataException("accepted unsafe transfer");
    }

    internal static void Run()
    {
        foreach(var phase in Enum.GetValues<NightPhase>())
        foreach(int leg in new[]{1,2})
        {
            var status=new Progress(phase,leg,0);
            bool allows=leg==2 && (phase==NightPhase.Switching || phase==NightPhase.Releasing);
            Need(FocusTransfer.Permitted(status,false,9,9,true,TimeSpan.Zero)==allows);
            Need(!FocusTransfer.Permitted(status,true,9,9,true,TimeSpan.Zero));
            Need(!FocusTransfer.Permitted(status,false,9,7,true,TimeSpan.Zero));
            Need(!FocusTransfer.Permitted(status,false,0,0,true,TimeSpan.Zero));
            Need(!FocusTransfer.Permitted(status,false,9,9,false,TimeSpan.Zero));
            Need(!FocusTransfer.Permitted(status,false,9,9,true,TimeSpan.FromSeconds(12)));
        }
        for(int mask=0;mask<64;mask++)
            Need(Desktop.Eligible((mask&1)!=0,(mask&2)!=0,(mask&4)!=0,(mask&8)!=0,
                (mask&16)!=0,(mask&32)!=0)==(mask==63));

        foreach(string fault in new[]{"none","before","during","wrong","throw","return"})
        {
            using var stop=new CancellationTokenSource();
            if(fault=="before") stop.Cancel();
            int opens=0,clicks=0,returns=0;
            void Run()=>FocusTransfer.Visit(()=>
            {
                opens++;
                if(fault=="during") stop.Cancel();
                if(fault=="wrong") throw new InvalidOperationException();
            },()=>
            {
                clicks++;
                if(fault=="throw") throw new InvalidDataException();
            },()=>returns++,()=>fault!="return",stop.Token);
            if(fault=="none") Run();else Reject(Run);
            Need(opens==returns && opens==(fault=="before"?0:1) &&
                clicks==(fault is "before" or "during" or "wrong"?0:1));
        }

        Need(ExposureTransition.Numeric("1/60",60,true) && ExposureTransition.Numeric("60.00",60,true) &&
            ExposureTransition.Numeric("6400",6400,false) && !ExposureTransition.Numeric("1/600",60,true) &&
            !ExposureTransition.Numeric("1/6400",6400,false) && !ExposureTransition.Numeric("60 s",60,true));
        foreach(bool missing in new[]{false,true})
        {
            int presses=0,reads=0;
            var transition=new ExposureTransition();
            void Manual()=>transition.Apply(false,()=>presses++,()=>
            {
                reads++;
                if(reads==2) throw new InvalidDataException();
                return !missing && reads!=3;
            },()=>{});
            if(missing) Reject(Manual);else Manual();
            Need(presses==1 && reads==(missing?12:5));
            Reject(Manual);
            void Restore()=>transition.Apply(true,()=>presses++,()=>true,()=>{});
            Restore();Reject(Restore);Reject(Manual);
            Need(presses==2);
        }
        Console.WriteLine(Receipt);
    }
}
