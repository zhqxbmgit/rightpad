using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Rightpad.Face.Manager;

namespace Rightpad.Face.Preview.Tests;

internal static partial class Program
{
    private static string Marker => Path.Combine(evidence,"preview-child.txt");

    private static int Nested()
    {
        var run = Start();
        try
        {
            Read(run);
            Until(() => run.Simulation?.Held == true && run.Preview?.Replaced > 0);
            File.WriteAllText(Marker+".tmp",run.Pid.ToString());
            File.Move(Marker+".tmp",Marker);
            Thread.Sleep(8000);
            return 2;
        }
        finally { Finish(run); }
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool TerminateProcess(SafeProcessHandle process, int exitCode);

    private static void Orphan()
    {
        string exe = Path.Combine(AppContext.BaseDirectory,"Rightpad.Face.Preview.Tests.exe");
        using var manager = new OwnedChild(exe,evidence,folder,evidence,"--preview-child");
        Until(() => manager.Exited || File.Exists(Marker));
        Check(!manager.Exited && File.Exists(Marker),"child not ready");
        using var worker = Process.GetProcessById(int.Parse(File.ReadAllText(Marker)));
        Check(manager.Contains(worker.SafeHandle) && !worker.HasExited,"test job mismatch");
        // Only terminate this nested test apphost by the original process handle.
        var time = Stopwatch.StartNew();
        Check(TerminateProcess(manager.Handle,73),"test manager still running");
        Until(() => manager.Exited && worker.HasExited);
        Check(manager.ExitCode == 73,"manager failure code");
        Console.WriteLine($"  manager={manager.Pid}, fixture={worker.Id}, both exited after {time.ElapsedMilliseconds}ms");
    }
}
