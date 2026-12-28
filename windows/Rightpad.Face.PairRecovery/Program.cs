namespace Rightpad.Face.PairWatch;

// This assembly has its own permanent, cross-revision control-only claim.
// It cannot start the observer or read, replace or consume its ticket.
internal static class SingleUse
{
    internal static string? Lease;
    internal const string Marker=@"C:\rightpad-artifacts\test-results\20261227-face-pairfront-used";
    internal static bool GuardClaim()
    {
        if(Lease==null || File.Exists(Marker)) return false;
        using var stream=new FileStream(Marker,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(System.Text.Encoding.ASCII.GetBytes(Lease));
        stream.Flush(true);
        return true;
    }
}

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if(args is ["--scheduled",var lease,var mode]) return Independent.Run(lease,mode);
            if(args is ["--fixture"])
            {
                Independent.Exercise();
                Diagnostics.Exercise();
                Foreground.Exercise();
                return 0;
            }
            if(args is not (["--inspect"] or ["--foreground"]) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE"))) return 64;
            bool cycle=args[0]=="--foreground";
            if(cycle && (File.Exists(SingleUse.Marker) ||
                Environment.GetEnvironmentVariable("RIGHTPAD_EXPOSURE_REQUEST")!="foreground-readback")) return 64;
            using var guard=new Independent(cycle?"Foreground":"Inspect");
            Console.WriteLine("ARMED auto face EV=0 ISO=100..6400 preview=off");
            Console.Out.Flush();
            guard.Finish();
            if(cycle) Console.WriteLine("MANUAL shutter=1/60 ISO=6400 preview=off");
            Console.WriteLine("CONFIRMED auto face EV=0 ISO=100..6400 preview=off guardExit=0");
            return 0;
        }
        catch(Exception ex)
        {
            Console.WriteLine("UNCONFIRMED exception="+ex.GetType().Name);
            return 70;
        }
    }
}
