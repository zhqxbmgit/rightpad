using Rightpad.Face.Portable;

namespace Rightpad.Face.PersonalFit;

internal enum Use { Train, Manage, Lamps }

#if SOURCE_B
internal sealed class VerifiedGraph(byte[] bytes, byte[] hash) : IDisposable
{
    internal byte[] Bytes => bytes;
    internal byte[] Hash => hash;
    public void Dispose() => CryptographicOperations.ZeroMemory(bytes);
}
#endif

// The writer has no path parameter. Vault.Fixture() and the synthetic TCN scope
// use distinct directories and distinct "generated" DPAPI purposes.
internal static class FixtureWriter
{
    private static int Main(string[] args)
    {
        if (args is not ["--generate"]) return 64;
        string dir = Path.Combine(Scratch, "graphs");
        NoLinks(dir);
        byte[] Read(string name)
        {
            string path = Path.Combine(dir,name + ".onnx");
            NoLinks(path);
            Demand(new FileInfo(path).Length is >= 1024 and <= 512000);
            return File.ReadAllBytes(path);
        }
#if SOURCE_B
        var vault = Vault.Fixture();
        string file = vault.FixturePath;
#else
        var vault = new Vault();
        string file = Path.Combine(Host.Store,"tcn.rpt");
#endif
        Demand(!Path.Exists(file));
        for (int i=1; i<=2; i++)
        {
#if SOURCE_B
            byte[] bytes = Read("legacy" + i);
            using var model = new VerifiedGraph(bytes,SHA256.HashData(bytes));
            vault.Save(model);
#else
            using var model = Frozen.FromCheckedPair(Read("image" + i),Read("time" + i));
            _ = vault.PreviewSave();
            _ = vault.Save(model,default);
#endif
        }
        Host.Current.Purpose = Use.Manage;
        var versions = vault.List();
        Demand(versions.Length == 2 && versions[0].Current && !versions[1].Current);
        Console.WriteLine("PASS original writer: two generated versions, current and fallback");
        return 0;
    }
}
