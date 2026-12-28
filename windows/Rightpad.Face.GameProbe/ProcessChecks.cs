using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Face.GameProbe;

internal static partial class Fixtures
{
    private enum ActionCode : uint { Arm, Bind, Pulse, Tick, Exited, Closed }

    [DllImport("ProbeFixture.dll",ExactSpelling=true)]
    private static extern int StepGuard(ActionCode action,ulong milliseconds,out uint stops);

    // Finite fake producer. No target arguments, discovery, files or OS sampling.
    // Even if its parent disappears it will leave on its own.
    private static int FixtureWorker(string kind)
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) return 64;
        try
        {
            Console.WriteLine("READY");
            var acknowledged=Console.In.ReadLineAsync();
            if (!acknowledged.Wait(2500) || acknowledged.Result!="ARMED") return 65;
            Console.WriteLine("BOUND");
            Console.WriteLine("PULSE");
            if (kind=="exit") return 23;
            if (kind=="silence") Thread.Sleep(1400);
            else Console.WriteLine("CLOSED");
            return 0;
        }
        catch (IOException) { return 66; }
    }

    private static Dictionary<string,object> ProcessChecks()
    {
        const string runtime=@"C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe";
        var info=new ProcessStartInfo(runtime) {
            UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden,
            RedirectStandardOutput=true, RedirectStandardError=true, RedirectStandardInput=true,
            WorkingDirectory=AppContext.BaseDirectory
        };
        info.ArgumentList.Add(typeof(Fixtures).Assembly.Location);
        info.ArgumentList.Add("--fixture-worker");
        var reports=new Dictionary<string,object>();
        foreach(string kind in new[]{"close","exit","silence"})
        {
            info.ArgumentList.Add(kind);
            using var child=Process.Start(info) ?? throw new IOException("Fixture launch");
            try
            {
                var errors=child.StandardError.ReadToEndAsync();
                var hello=child.StandardOutput.ReadLineAsync();
                Need(hello.Wait(3000) && hello.Result=="READY","No worker");
                var clock=Stopwatch.StartNew();
                uint stops=0;
                ReleaseProof Step(ActionCode code)=>
                    (ReleaseProof)StepGuard(code,(ulong)clock.ElapsedMilliseconds,out stops);
                Need(Step(ActionCode.Arm)==ReleaseProof.Active,"Not guarded");
                child.StandardInput.WriteLine("ARMED");
                child.StandardInput.Close();
                foreach (string expected in new[]{"BOUND","PULSE"})
                {
                    var msg=child.StandardOutput.ReadLineAsync();
                    Need(msg.Wait(450) && msg.Result==expected &&
                        Step(expected=="BOUND" ? ActionCode.Bind : ActionCode.Pulse)==ReleaseProof.Active,
                        "Invalid worker sequence");
                }
                long last=clock.ElapsedMilliseconds;
                var line=child.StandardOutput.ReadLineAsync();
                var proof=ReleaseProof.Active;
                while (proof==ReleaseProof.Active && clock.ElapsedMilliseconds<3200)
                {
                    if (!line.Wait(20)) proof=Step(ActionCode.Tick);
                    else if (line.Result=="CLOSED") proof=Step(ActionCode.Closed);
                    else if (line.Result==null && child.WaitForExit(200)) proof=Step(ActionCode.Exited);
                    else throw new InvalidDataException("Unexpected reply");
                }
                long delay=clock.ElapsedMilliseconds-last;
                bool stillAlive=!child.HasExited;
                Need(proof==(kind=="close" ? ReleaseProof.Released : ReleaseProof.Recovered) &&
                    stops==(kind=="close" ? 0 : 1),"Wrong disposition");
                if (kind=="silence") Need(stillAlive && delay>=499 && delay<1400,"Missed independent stop");
                if (kind=="exit") Need(!stillAlive,"Still running");
                Need(child.WaitForExit(3000) && errors.Result.Length==0 &&
                    child.ExitCode==(kind=="exit" ? 23 : 0),"Fixture exit");
                cases.Add("Process-"+kind,proof.ToString());
                reports.Add(kind,new { Pid=child.Id, Code=child.ExitCode, Proof=proof,
                    SimulatedStops=stops, StillAliveAtStop=stillAlive, DelayMs=delay, Exited=child.HasExited });
            }
            finally
            {
                if (!child.HasExited && !child.WaitForExit(3000)) { child.Kill(); child.WaitForExit(); }
            }
            info.ArgumentList.RemoveAt(info.ArgumentList.Count-1);
        }
        Console.WriteLine("PASS independent synthetic worker, normal close, unacknowledged exit and stale heartbeat");
        return reports;
    }
}
