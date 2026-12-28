using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalWindow;

// Both stores use the same ACL and independent per-directory leases.
// Each implementation can enumerate only its own leaf.
internal abstract class RestrictedHome : IDisposable
{
    private readonly SecurityIdentifier user;
    protected readonly DirectoryInfo folder;
    private readonly FileStream? lease;
    private static void Local(FileSystemInfo item)
    {
        item.Refresh();
        if (!item.Exists || (item.Attributes&FileAttributes.ReparsePoint)!=0)
            throw new IOException("Unexpected path");
    }

    protected void Verify(FileSystemInfo item,bool boundary)
    {
        Local(item);
        const AccessControlSections sections=AccessControlSections.Access|AccessControlSections.Owner;
        FileSystemSecurity acl=item is DirectoryInfo d ? d.GetAccessControl(sections) :
            ((FileInfo)item).GetAccessControl(sections);
        var rules=acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
        if (boundary && (!acl.AreAccessRulesProtected || !user.Equals(acl.GetOwner(typeof(SecurityIdentifier)))) ||
            rules.Length==0 || rules.Any(r=>!r.IdentityReference.Equals(user) || r.AccessControlType!=AccessControlType.Allow) ||
            !rules.Any(r=>(r.FileSystemRights&FileSystemRights.FullControl)==FileSystemRights.FullControl &&
                (!boundary || r.InheritanceFlags==(InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit))))
            throw new UnauthorizedAccessException("Private access required");
    }

    protected DirectoryInfo Restricted(DirectoryInfo parent,string name)
    {
        Local(parent);
        var child=new DirectoryInfo(Path.Combine(parent.FullName,name));
        if (!child.Exists)
        {
            var security=new DirectorySecurity();
            security.SetOwner(user);
            security.SetAccessRuleProtection(true,false);
            security.AddAccessRule(new FileSystemAccessRule(user,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
            child.Create(security);
        }
        Verify(child,true); // never repair or broaden a pre-existing ACL
        return child;
    }

    protected RestrictedHome(string home,string leaf,bool existingOnly=false,bool lockFilesInstead=false)
    {
        if (!Path.IsPathFullyQualified(home) || home.StartsWith(@"\\",StringComparison.Ordinal) ||
            new DriveInfo(Path.GetPathRoot(home)!).DriveType!=DriveType.Fixed)
            throw new IOException("Local profile required");
        using var current=WindowsIdentity.GetCurrent();
        user=current.User??throw new UnauthorizedAccessException();
        if(existingOnly)
        {
            Local(new DirectoryInfo(home));
            folder=new DirectoryInfo(Path.Combine(home,"Rightpad.Face.Personal",leaf));
            Verify(folder.Parent!,true);
            Verify(folder,true);
            // The headless reader holds the selected ciphertexts exclusively.
            // Never create or remove session.lock during that comparison.
            if(lockFilesInstead) return;
        }
        else
        {
            var root=Restricted(new DirectoryInfo(home),"Rightpad.Face.Personal");
            folder=Restricted(root,leaf);
        }
        string file=Path.Combine(folder.FullName,"session.lock");
        if (File.Exists(file)) Verify(new FileInfo(file),false);
        lease=new FileStream(file,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
    }
    public void Dispose() => lease?.Dispose();
}

internal sealed class PrivateArea : RestrictedHome
{
    private readonly Func<int> day;
    internal readonly ConstructedStore Store;
    internal string PathText => folder.FullName;
    internal DirectoryInfo TestPersonalBoundary()
    {
        if (!folder.Parent!.Parent!.FullName.EndsWith(Path.Combine("evidence","window","profile"),StringComparison.Ordinal))
            throw new InvalidOperationException();
        return Restricted(folder.Parent,"Personal-v1");
    }
    internal bool RefusesInheritedBoundary()
    {
        var test=TestPersonalBoundary().CreateSubdirectory("unprotected-test");
        try
        {
            Restricted(test.Parent!,test.Name);
            return false;
        }
        catch(UnauthorizedAccessException) { return true; }
        finally { test.Delete(false); }
    }
    internal static PrivateArea Demo() =>
        new(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            ()=>DateOnly.FromDateTime(DateTime.Now).DayNumber);
    internal static PrivateArea Isolated(string home,Func<int> day)
    {
        if (!home.EndsWith(Path.Combine("evidence","window","profile"),StringComparison.Ordinal))
            throw new IOException("Expected an isolated test home");
        return new(home,day);
    }

    private PrivateArea(string home,Func<int> day):base(home,"Constructed-v1")
    {
        this.day=day;
        try
        {
            Store=new(folder,day());
            Sweep();
        }
        catch { Dispose(); throw; }
    }

    private void CheckBundle(DirectoryInfo bundle)
    {
        Verify(bundle,false);
        foreach(var item in bundle.GetFileSystemInfos())
        {
            if (item is not FileInfo) throw new IOException("Unexpected nested entry");
            Verify(item,false);
        }
    }

    // Never enumerate the personal sibling. Refuse unknown entries or links.
    internal Guid[] Sweep()
    {
        Verify(folder.Parent!,true);
        Verify(folder,true);
        foreach(var item in folder.GetFileSystemInfos())
        {
            if (item is DirectoryInfo dir) CheckBundle(dir);
            else if (item.Name!="session.lock") throw new IOException("Unexpected entry");
        }
        Store.Day=day();
        Store.Recover();
        List<Guid> ids=[];
        foreach(var bundle in folder.GetDirectories("saved-*"))
        {
            var id=Guid.ParseExact(bundle.Name[6..],"N");
            try
            {
                var meta=Index(id);
                if (meta.Expires<=Store.Day)
                {
                    Store.PurgeExpired(id);
                    continue;
                }
            }
            catch(Exception e) when (e is InvalidDataException or System.Text.Json.JsonException or FileNotFoundException)
            {
                // A damaged session stays visible for explicit removal, never replayed.
            }
            ids.Add(id);
        }
        return ids.OrderByDescending(Created).ThenBy(id=>id).ToArray();
    }

    internal DateTime Created(Guid id) => Directory.GetCreationTime(Store.Saved(id));

    private ConstructedIndex Index(Guid id) =>
        Samples.Decode<ConstructedIndex>(Samples.Read(Store.Saved(id),"index.json",4096));
    internal StoredTrial Read(Guid id)
    {
        CheckBundle(new DirectoryInfo(Store.Saved(id)));
        Store.Day=day();
        return Store.Read(id);
    }
    internal Guid Keep(ManagedObservation run)
    {
        Sweep();
        var id=run.Keep(Store);
        CheckBundle(new DirectoryInfo(Store.Saved(id)));
        return id;
    }
    internal void Delete(Guid id)
    {
        if (Directory.Exists(Store.Saved(id))) CheckBundle(new DirectoryInfo(Store.Saved(id)));
        Store.Delete(id);
    }
}
