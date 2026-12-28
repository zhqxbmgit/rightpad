global using System.IO;
using System.Text.RegularExpressions;

namespace Rightpad.Face.Binocular;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
                args = ["--demo", new DirectoryInfo(AppContext.BaseDirectory).Parent?.Name ?? ""];
            if (args.Length != 2 || !Regex.IsMatch(args[1], @"\A[0-9]{8}-face-binocular-r[1-9][0-9]*\z"))
                throw new ArgumentException("Synthetic task name required");
            string task = Path.Combine(@"C:\rightpad-artifacts\test-results", args[1]);
            string evidence = Path.Combine(task, "evidence"), candidate = Path.Combine(task, "candidate");
            foreach (string path in new[] { task, evidence, candidate })
                if (!Directory.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidDataException("Missing or redirected task");
            if (args[0] is "--demo" or "--offscreen" or "--timed")
            {
                if (!string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
                    candidate, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Use the isolated candidate");
                System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            }
            switch (args[0])
            {
                case "--demo":
                    return new System.Windows.Application().Run(new DemoWindow(candidate));
                case "--offscreen":
                    DemoWindow.VerifyOffscreen(candidate, evidence);
                    break;
                case "--timed":
                    DemoWindow.VerifyTimed(candidate, evidence);
                    break;
                case "--generate":
                    Examples.Generate(evidence);
                    break;
                case "--verify":
                    Checks.Verify(evidence, candidate);
                    break;
                default:
                    throw new ArgumentException("Unsupported mode");
            }
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
