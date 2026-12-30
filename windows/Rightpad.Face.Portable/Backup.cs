using System.Globalization;

namespace Rightpad.Face.Portable;

internal sealed record CopyResult(string Folder, Inventory Found, string? Previous=null,
    bool Same=false, bool PreviousReady=true);

public sealed partial class LocalStore
{
    private const string Prefix="rightpad-双眼备份-";
    private const string ClockFormat="yyyyMMdd-HHmmss-fff";
    private static string TimeName()=>DateTime.Now.ToString(ClockFormat,CultureInfo.InvariantCulture);
    internal bool HasData=>Directory.Exists(Path.Combine(Root,"models")) ||
        Directory.Exists(Samples) || Directory.Exists(Evaluations);

    // Traverse only the published data format. Never mirror an arbitrary folder,
    // program, unfinished write, extra user file or link into a personal backup.
    private IEnumerable<string> DataFiles()
    {
        static bool Id(string name)=>Guid.TryParseExact(name,"N",out var id) && id!=Guid.Empty && Key(id)==name;
        IEnumerable<string> Read(string dir,string level)
        {
            NoLinks(dir);
            foreach(var item in new DirectoryInfo(dir).EnumerateFileSystemInfos())
            {
                Demand(!item.Attributes.HasFlag(FileAttributes.ReparsePoint));
                string n=item.Name;
                if(item is DirectoryInfo)
                {
                    string next=level switch
                    {
                        "root" when n is "models" or "samples" or "evaluations"=>n,
                        "models" when n is "legacy-b" or "tcn"=>"family",
                        "family" when Id(n)=>"version",
                        "samples" when Id(n)=>"lesson",
                        "evaluations" when Id(n)=>"review",
                        _=>throw new InvalidDataException("Unexpected directory")
                    };
                    foreach(var path in Read(item.FullName,next))yield return path;
                    continue;
                }
                if(level=="root" && n=="backup-check.json")continue;
                Demand(level switch
                {
                    "family"=>n=="current.json",
                    "version"=>n is "weights.rpm" or "model.json",
                    "lesson"=>n=="lesson.json" || Schedule.Any(p=>ClipFile(p.Group)==n),
                    "review"=>n=="review.json",
                    _=>false
                },"Unexpected file");
                yield return Path.GetRelativePath(Root,item.FullName);
            }
        }
        return Read(Root,"root");
    }

    private Audit Complete(bool restoring,CancellationToken stop)
    {
        var audit=CheckBackup(stop);
        var i=audit.Found;
        Demand(i.MissingReferences==0 && audit.Backup!=BackupStatus.Unreadable,"Incomplete source");
        if(restoring) Demand(audit.Backup==BackupStatus.Matches,"Backup record required");
        else if(audit.Backup==BackupStatus.Changed)
        {
            // Extra lessons and newer versions are normal. Do not bless a
            // partial copy that lost a whole family, selection or session.
            var old=Disk.Read<Inventory>(BackupFile);
            Demand(i.LegacyVersions>=old.LegacyVersions && i.TcnVersions>=old.TcnVersions &&
                i.Lessons>=old.Lessons && i.Evaluations>=old.Evaluations &&
                i.TrainClips>=old.TrainClips && i.IndependentClips>=old.IndependentClips &&
                i.ComparisonClips>=old.ComparisonClips && (!old.LegacySelected || i.LegacySelected) &&
                (!old.TcnSelected || i.TcnSelected),"Source is smaller than the last record");
        }
        return audit;
    }

    private static LocalStore PickBackup(string parent)
    {
        static bool Snapshot(string path)
        {
            string name=Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            return name.StartsWith(Prefix,StringComparison.Ordinal) &&
                DateTime.TryParseExact(name[Prefix.Length..],ClockFormat,CultureInfo.InvariantCulture,
                    DateTimeStyles.None,out _);
        }
        // Validate even a drive-root selection before looking at any children.
        _=BackupLocation(Path.Combine(parent,Prefix));
        if(File.Exists(Path.Combine(parent,"backup-check.json")) || Snapshot(parent))
            return BackupLocation(parent);
        var latest=Directory.EnumerateDirectories(parent,Prefix+"*")
            .Where(Snapshot)
            .OrderDescending(StringComparer.Ordinal).FirstOrDefault();
        // Do not fall back to an older backup if the newest one is damaged.
        return BackupLocation(latest ?? throw new InvalidDataException("No backup found"));
    }

    internal CopyResult BackupTo(string parent,CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        var target=BackupLocation(Path.Combine(parent,Prefix+TimeName()));
        Outside(target.Root,Root);
        Demand(Directory.Exists(parent) && !Path.Exists(target.Root) &&
            !File.Exists(Path.Combine(parent,"backup-check.json")),"Choose a backup location");
        return TransferTo(target,false,stop);
    }

    internal CopyResult RestoreFrom(string selected,CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        Demand(IsHome,"Only restore to the local home");
        var source=PickBackup(selected);
        Outside(source.Root,Root);
        return source.TransferTo(this,true,stop);
    }

    // Only the old live directory may be damaged. A known but incomplete
    // tree is set aside verbatim. Foreign files, links, pending operations
    // and inaccessible directories still stop the restore before publication.
    private Audit? BeforeRestore(CancellationToken stop)
    {
        _=DataFiles().ToArray();
        try { return Complete(false,stop); }
        catch(Exception ex) when(ex is InvalidDataException or FileNotFoundException or
            DirectoryNotFoundException or System.Text.Json.JsonException or EndOfStreamException or
            Microsoft.ML.OnnxRuntime.OnnxRuntimeException)
        { return null; }
    }

#if PORTABLE_TEST
    internal Action<string>? BeforeCopyCommit;
#endif

    private CopyResult TransferTo(LocalStore target,bool restore,CancellationToken stop)
    {
        NoLinks(Root);
        NoLinks(target.Root);
        string[] files=DataFiles().Order(StringComparer.Ordinal).ToArray();
        var source=Complete(restore,stop);
        bool existed=Directory.Exists(target.Root);
        Audit? previous=null;
        bool empty=existed && !Directory.EnumerateFileSystemEntries(target.Root).Any();
        if(existed)
        {
            Demand(restore);
            if(!empty)
            {
                previous=target.BeforeRestore(stop);
                if(previous?.Found==source.Found)return new(Root,source.Found,Same:true);
            }
        }
        string parent=Path.GetDirectoryName(target.Root)!;
        Disk.Folder(parent);
        string temp=Path.Combine(parent,Guid.NewGuid().ToString("N")+".pending");
        var stage=new LocalStore(temp);
        var created=new List<string>();
        var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Demand(!Path.Exists(temp));
        if(restore)CreatePrivate(temp);
        else Disk.Folder(temp); // Inherit the user's backup location, including removable media.
        bool published=false;
        try
        {
            foreach(string rel in files)
            {
                stop.ThrowIfCancellationRequested();
                string from=Path.Combine(Root,rel),to=Path.Combine(temp,rel);
                NoLinks(from);
                NoLinks(to);
                string dir=Path.GetDirectoryName(to)!;
                Disk.Folder(dir);
                for(string? d=dir;d!=null && d!=temp;d=Path.GetDirectoryName(d))folders.Add(d);
                using var input=File.Open(from,FileMode.Open,FileAccess.Read,FileShare.Read);
                using var output=File.Open(to,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                created.Add(to);
                input.CopyTo(output);
                output.Flush(true);
            }
            created.Add(stage.BackupFile);
            Disk.New(stage.BackupFile,Disk.Encode(source.Found));
#if PORTABLE_TEST
            BeforeCopyCommit?.Invoke(temp);
#endif
            // CheckBackup reads and validates model payloads, all compressed
            // clips, both selections, metadata and references from the copy.
            Demand(stage.Complete(true,stop).Found==source.Found &&
                stage.DataFiles().Order(StringComparer.Ordinal).SequenceEqual(files) &&
                Complete(restore,stop)==source &&
                DataFiles().Order(StringComparer.Ordinal).SequenceEqual(files),"Data changed during copy");
            NoLinks(target.Root);
            NoLinks(temp);
            LocalStore? saved=null;
            if(existed)
            {
                if(empty)Demand(!Directory.EnumerateFileSystemEntries(target.Root).Any());
                else Demand(target.BeforeRestore(stop)==previous,"Local data changed");
                saved=new(Path.Combine(parent,"rightpad-恢复前-"+TimeName()));
                NoLinks(saved.Root);
                Demand(!Path.Exists(saved.Root));
            }
            stop.ThrowIfCancellationRequested();
            // No cancellation point between the two same-volume renames.
            if(saved!=null)Directory.Move(target.Root,saved.Root);
            try
            {
#if PORTABLE_TEST
                target.AfterSavePrevious?.Invoke();
#endif
                Directory.Move(temp,target.Root);
                published=true;
            }
            catch
            {
                if(saved!=null && !Path.Exists(target.Root))Directory.Move(saved.Root,target.Root);
                throw;
            }
            if(saved!=null && !empty && previous==null)
                return new(Root,source.Found,saved.Root,PreviousReady:false);
            if(previous!=null && previous.Backup!=BackupStatus.Matches)
            {
                // The prior live folder may have grown since the last backup.
                // Only its saved copy needs an updated record for one-click undo.
                try { saved!.RecordForBackup(previous,true); }
                catch(Exception ex) when(Recoverable(ex))
                { return new(Root,source.Found,saved!.Root,PreviousReady:false); }
            }
            return new(restore ? Root : target.Root,source.Found,previous==null ? null : saved!.Root);
        }
        finally
        {
            if(!published)
            {
                // Only remove known output from this invocation. Never recursively
                // delete a chosen directory or touch a partially restored original.
                try
                {
                    NoLinks(temp);
                    foreach(string f in created){NoLinks(f);File.Delete(f);}
                    foreach(string d in folders.OrderByDescending(d=>d.Length)){NoLinks(d);Directory.Delete(d);}
                    Directory.Delete(temp);
                }
                catch(Exception ex) when(Recoverable(ex)){} // a .pending folder is never offered for restore
            }
        }
    }
#if PORTABLE_TEST
    internal Action? AfterSavePrevious;
#endif
}
