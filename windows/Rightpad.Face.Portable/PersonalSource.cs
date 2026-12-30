#if PORTABLE_TEST
#error Never include a personal source in the verification application.
#endif
namespace Rightpad.Face.Portable;

internal sealed partial class ProtectedSource
{
    private const string SourceRole="local";
    private static string SourceDirectory(Family family)
    {
        string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Demand(Path.IsPathFullyQualified(root));
        return Path.Combine(root,family==Family.Tcn ? "Rightpad.EyeTcn" : "Rightpad.EyeModels");
    }
}

public sealed partial class LocalStore
{
    internal const string DefaultFolder=@"C:\rightpad-personal\face";
    internal bool IsHome=>Root.Equals(DefaultFolder,StringComparison.OrdinalIgnoreCase);
    private static LocalStore BackupLocation(string path)=>
        OpenLocation(path,@"C:\rightpad",@"C:\rightpad-artifacts",true);

    // These roots must be supplied by the host, not by the imported document.
    // No auto-discovery or access to either protected library on construction.
    public static LocalStore Open(string path, string projectRoot, string artifactRoot)=>
        OpenLocation(path,projectRoot,artifactRoot,false);

    private static LocalStore OpenLocation(string path,string projectRoot,string artifactRoot,bool backup)
    {
        var full = Local(path);
        Outside(full,projectRoot,artifactRoot,@"C:\rightpad",@"C:\rightpad-artifacts");
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Outside(full,Path.Combine(local,"Rightpad.EyeTcn"),Path.Combine(local,"Rightpad.EyeModels"));
        foreach(var key in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"})
            if(Environment.GetEnvironmentVariable(key) is {Length:>0} sync) Outside(full,sync);
        var drive=new DriveInfo(full[..3]).DriveType;
        Demand(drive==DriveType.Fixed || (backup && drive==DriveType.Removable), "Use a local disk");
        NoLinks(full);
        for (var p = new DirectoryInfo(full); p != null; p=p.Parent)
            Demand(!Path.Exists(Path.Combine(p.FullName,".git")), "Repository directory");
        return new(full);
    }
}
