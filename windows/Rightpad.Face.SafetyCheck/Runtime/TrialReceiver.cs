namespace Rightpad.Face.Output;

internal static partial class Program
{
    // Use the same receiver DLL and Android frames as the isolated regression.
    // No daily mutex, GUI, settings, native keyboard, socket or startup switch.
    private static async Task<int> TrialReceiver(string[] args)
    {
        if (args is not ["--trial-receiver",var task] ||
            !System.Text.RegularExpressions.Regex.IsMatch(task,@"\A[0-9]{8}-face-guard-r[1-9][0-9]*\z") ||
            !string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                $@"C:\rightpad-artifacts\test-results\{task}\candidate",StringComparison.OrdinalIgnoreCase) ||
            !Console.IsInputRedirected || !Console.IsOutputRedirected ||
            !Guid.TryParseExact(Environment.GetEnvironmentVariable("RIGHTPAD_FACE_DRILL"),"N",out var ticket) ||
            ticket==Guid.Empty) return 2;
        BlankIdentity.RequireDesktop();
        var command=Task.Run(Console.ReadLine);
        var deadline=Task.Delay(TimeSpan.FromSeconds(8));
        string outcome;
        await using (var live=new MemoryReceiver(ReadFrames(AppContext.BaseDirectory),new Rightpad.Receiver.PhoneCheckpoint()))
        {
            await live.Start();
            await PhoneControl(live);
            if (!live.Mode.PhonesOnly || !live.Mode.TrialOnly || live.Creates!=0 || !live.Edges.IsEmpty ||
                command.IsCompleted || deadline.IsCompleted) return 3;
            Console.WriteLine($"READY {ticket:N} {Environment.ProcessId} memory movement click M keyboard=0");
            Console.Out.Flush();
            outcome=await Task.WhenAny(command,deadline)==deadline ? "timeout" :
                (await command) switch { null=>"owner-lost",var text when text==$"stop {ticket:N}"=>"stop",_=>"refused" };
        }
        Console.WriteLine($"CLOSED {ticket:N} {outcome}");
        return outcome=="refused" ? 4 : 0;
    }
}
