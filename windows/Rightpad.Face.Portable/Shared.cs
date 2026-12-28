global using System.IO;
global using System.Security.Cryptography;
global using Rightpad.Face.Binocular;
global using Rightpad.Face.PersonalFit;
global using Rightpad.Face.Tcn;
global using Rightpad.Face.TcnTrial;
global using static Rightpad.Face.Portable.Guard;

namespace Rightpad.Face.Portable
{
    public enum Family { LegacyB = 1, Tcn = 2 }

    internal static class Guard
    {
        internal static void Demand(bool valid, string message = "Invalid portable data")
        {
            if (!valid) throw new InvalidDataException(message);
        }

        internal static void NoLinks(string fileOrDirectory)
        {
            // Also reject a dangling junction. File.Exists alone cannot do this.
            for (string? path = fileOrDirectory; path != null; path = Path.GetDirectoryName(path))
            {
                try { Demand((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0, "Redirected path"); }
                catch (FileNotFoundException) { }
                catch (DirectoryNotFoundException) { }
            }
        }

#if PORTABLE_TEST
        internal const string Origin = "constructed-only";
        internal static string Scratch
        {
            get
            {
                var here = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
                Demand(System.Text.RegularExpressions.Regex.IsMatch(here,
                    @"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-portable-r[1-9][0-9]*\\candidate\\(check|Verify|OldTcn)\z"));
                var root = Path.Combine(Directory.GetParent(here)!.Parent!.FullName, "scratch");
                NoLinks(here);
                NoLinks(root);
                Demand(Directory.Exists(root) && Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") == "-1");
                return root;
            }
        }
#else
        internal const string Origin = "personal-local";
#endif
    }
}

namespace Rightpad.Face.PersonalFit
{
    // PersonalModel uses this flag only to prohibit profiling in personal mode.
    internal sealed class Host
    {
#if PORTABLE_TEST
        internal static bool Claimed => false;
#else
        internal static bool Claimed => true;
#endif
#if SOURCE_B || SOURCE_TCN
        internal static string Here => Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        internal static string TaskPath => Directory.GetParent(Scratch)!.FullName;
        internal static string Store => Path.Combine(Scratch,"generated-tcn");
        internal static bool AllowSave => false;
        internal static Use Mode => Current.Purpose;
        internal static Host Current { get; } = new();
        internal Use Purpose { get; set; } = Use.Train;
#endif
    }
}
