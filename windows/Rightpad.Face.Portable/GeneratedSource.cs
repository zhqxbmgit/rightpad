#if !PORTABLE_TEST
#error Constructed sources can only be built in an isolated test.
#endif
namespace Rightpad.Face.Portable;

internal sealed partial class ProtectedSource
{
    private const string SourceRole="generated";
    private static string SourceDirectory(Family family)
    {
        var folder=Path.Combine(Scratch,family==Family.Tcn ? "generated-tcn" : "generated-vault");
        Demand(LocalStore.Under(folder,Scratch));
        NoLinks(folder);
        return folder;
    }
}

public sealed partial class LocalStore
{
    internal bool IsHome=>true;
    private static LocalStore BackupLocation(string path)=>Generated(path);

    public static LocalStore Generated(string path)
    {
        var full = Local(path);
        Demand(Under(full,Path.Combine(Scratch,"copies")), "Fixture workspace only");
        NoLinks(full);
        return new(full);
    }
}
