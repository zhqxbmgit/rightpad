using System;
using System.Linq;
using System.Reflection;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Rightpad.Face.Core;
using static Rightpad.Face.Stream.Admission;

namespace Rightpad.Face.Stream.Tests;

internal static partial class Program
{
    private static void Startup()
    {
        var s = new StreamSession(Limits, Ms(500), FacePlan.Demo);
        Check(!s.Heartbeat(s.Version, s.Now) && !s.Capture(new(s.Version, 1, s.Now)));
        s.AdvanceTo(Ms(2000) - Tick);
        Check(s.Active && !s.Ready(s.Version, TimeSpan.Zero) && !s.Ready(s.Version, Ms(2000)));
        s.AdvanceTo(Ms(2000));
        Check(!s.Ready(s.Version, s.Now) && s.Fault == ExampleFault.StartupTimeout);
        s = Open();
        Check(!s.Ready(s.Version, s.Now));
        Check(!s.Heartbeat(s.Version, s.Now) && !s.Heartbeat(s.Version, Ms(1)));
    }

    private static void Heartbeat()
    {
        var s = Open(Limits with { Heartbeat = Ms(50) });
        Feed(s, 49, Person);
        Check(s.NextDeadline == Ms(50));
        s.AdvanceTo(Ms(50));
        Check(s.Fault == ExampleFault.HeartbeatTimeout && !s.Heartbeat(s.Version, s.Now));
    }

    private static void Capture()
    {
        var s = Open(Limits with { Capture = Ms(100) });
        s.AdvanceTo(Ms(90));
        Check(s.Capture(new(s.Version, 1, Ms(10))));
        var work = s.StartLatest()!;
        Check(s.Complete(work, s.Now, s.Now, Person) == Observed && s.NextDeadline == Ms(110));
        s.AdvanceTo(Ms(110));
        Check(s.Fault == ExampleFault.CaptureTimeout);
    }

    private static void InferenceStall()
    {
        var s = Open(Limits with { Inference = Ms(100) });
        var work = Start(s, 10);
        s.AdvanceTo(Ms(99));
        Check(s.Capture(new(s.Version, 2, s.Now)) && s.Heartbeat(s.Version, s.Now));
        s.AdvanceTo(Ms(100));
        Check(s.Fault == ExampleFault.InferenceTimeout && s.Waiting == null);
        Check(s.Complete(work, s.Now, s.Now, Person) == Ignored);
    }

    private static void Deadlines()
    {
        var s = Open(Limits with { Capture = Ms(500), Inference = Ms(500) });
        Check(s.Confirm(Show(s)));
        s.AdvanceTo(Ms(10000));
        Check(!s.Active && !s.Confirmed && s.Fault == ExampleFault.CaptureTimeout);
    }

    private static void NoRenewal()
    {
        var s = Open(Limits with { Inference = Ms(100) });
        var work = Start(s, 1);
        s.AdvanceTo(Ms(90));
        Check(s.Complete(work, Ms(8), Ms(85), Nobody) == Observed);
        Check(s.Reconfigure(s.Version, true, s.Plan) && s.ReleaseAll(s.Version));
        Check(s.NextDeadline == Ms(108));
        s.AdvanceTo(Ms(108));
        Check(s.Fault == ExampleFault.InferenceTimeout);
    }

    private static void Empty()
    {
        var s = Open();
        for (int i = 1; i <= 60; i++)
        {
            Feed(s, i * 100, Nobody);
            Check(s.Heartbeat(s.Version, s.Now));
        }
        Check(s.Active && s.LastInference?.Frame.Number == 60 && s.LastApplied == null);
        Check(s.Candidate == null && !s.HasFreshRest(FaceAction.Brows));
    }

    private static void InvalidScenes()
    {
        foreach (var invalid in new[] {
            Person with { Whole = -1 }, Person with { Whole = 3 }, Person with { Inside = 2 },
            Person with { Inside = 0 }, Person with { Association = -1 }, Person with { Obscured = true },
            Person with { Signals = new(double.NaN, 2, 3, 4, 5) }, Person with { Signals = new(0, 101, 3, 4, 5) },
            Person with { Signals = new(1, 2, 3, double.PositiveInfinity, 5) },
            Nobody with { Signals = FaceSignals.Natural }, Nobody with { Continuous = true } })
        {
            var s = Confirmed();
            var last = s.LastInference;
            Feed(s, 20, invalid, Invalid);
            Check(!s.Confirmed && s.LastInference == last && s.LastApplied == null);
        }
    }

    private static void InvalidTimes()
    {
        foreach (var (done, received) in new[] { (9, 20), (15, 14), (21, 21), (14, 21) })
        {
            var s = Open();
            var work = Start(s, 10);
            s.AdvanceTo(Ms(20));
            Check(s.Complete(work, Ms(done), Ms(received), Person) == Invalid);
            Check(s.Running == null && s.Candidate == null && s.LastInference == null);
            Check(s.Complete(work, Ms(15), Ms(20), Person) == Ignored);
        }
    }

    private static void Dependencies()
    {
        var assembly = typeof(StreamSession).Assembly;
        foreach (var reference in assembly.GetReferencedAssemblies())
            Check(reference.Name is "System.Runtime" or "Rightpad.Face.Core" or "System.Collections");
        using var file = File.OpenRead(assembly.Location);
        using var pe = new PEReader(file);
        var metadata = pe.GetMetadataReader();
        foreach (var handle in metadata.TypeReferences)
        {
            var type = metadata.GetTypeReference(handle);
            if (type.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
            var source = metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope);
            var name = $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";
            // Record struct equality uses EqualityComparer<T>.
            if (metadata.GetString(source.Name) == "System.Collections")
            {
                Console.WriteLine($"  System.Collections -> {name}");
                Check(name == "System.Collections.Generic.EqualityComparer`1");
            }
            Check(!name.StartsWith("System.IO.") && !name.StartsWith("System.Net.") &&
                !name.StartsWith("System.Diagnostics.Process") && !name.StartsWith("System.Runtime.InteropServices."));
        }
        foreach (var type in assembly.GetTypes())
            Check(!type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .Any(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl)));
    }
}
