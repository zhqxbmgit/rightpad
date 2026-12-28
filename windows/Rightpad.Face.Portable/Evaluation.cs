namespace Rightpad.Face.Portable;

public sealed record CheckClip(Guid Session,int Group,Partition Split);
public sealed record SideResults(int Prompts,int Correct,int Missed,int WrongSide,int Unclear);
public sealed record Review(Guid Id,Family Family,Guid Version,DateTime WhenUtc,CheckClip[] Checked,
    SideResults Left,SideResults Right,int Unexpected,int Repeated,int BrokenHolds,
    string Conditions,string? Feedback,bool? Accepted);
public sealed record Inventory(int LegacyVersions,int TcnVersions,int Lessons,int Evaluations,
    int TrainClips,int ComparisonClips,int IndependentClips,int MissingReferences,
    bool LegacySelected,bool TcnSelected,string Hash);
public enum BackupStatus { NoRecord, Matches, Changed, Unreadable }
public sealed record Audit(Inventory Found,BackupStatus Backup);

public sealed partial class LocalStore
{
    private string Evaluations=>Path.Combine(Root,"evaluations");

    private static void CheckReview(Review review,Guid id)
    {
        static bool Valid(SideResults? side)=>side!=null && side.Prompts is >=0 and <=100000 &&
            side.Correct>=0 && side.Missed>=0 && side.WrongSide>=0 && side.Unclear>=0 &&
            side.Prompts==(long)side.Correct+side.Missed+side.WrongSide+side.Unclear;
        Demand(id!=Guid.Empty && review.Id==id && Enum.IsDefined(review.Family) && review.Version!=Guid.Empty &&
            review.WhenUtc.Kind==DateTimeKind.Utc && review.WhenUtc.Ticks>0 && review.Checked.Length<=512 &&
            review.Checked.All(c=>c!=null && c.Session!=Guid.Empty && c.Group is >=0 and <24 &&
                c.Split is Partition.Comparison or Partition.Independent) &&
            review.Checked.Distinct().Count()==review.Checked.Length && Valid(review.Left) && Valid(review.Right) &&
            review.Unexpected>=0 && review.Repeated>=0 && review.BrokenHolds>=0 &&
            review.Conditions.Length<=256 && !review.Conditions.Any(char.IsControl) &&
            (review.Feedback==null || review.Feedback.Length<=512 && !review.Feedback.Any(char.IsControl)),
            "Evaluation fields");
    }

    private static Review ReadReport(string path,Guid id)
    {
        Disk.AllFiles(path,["review.json"]);
        var review=Disk.Read<Review>(Path.Combine(path,"review.json"));
        CheckReview(review,id);
        return review;
    }
    public Review ReadReview(Guid id)=>ReadReport(Name(Evaluations,id),id);
    public Guid[] Reviews()=>Ids(Evaluations).ToArray();

    // Human feedback is optional and never inferred from free-lamp counts.
    // A review does not select a model, acknowledge consent or transmit a result.
    public void SaveReview(Review review,bool confirmed,CancellationToken stop=default)
    {
        Demand(confirmed,"Saving an evaluation is a separate choice");
        stop.ThrowIfCancellationRequested();
        byte[] bytes=Disk.Encode(review);
        var frozen=Disk.Decode<Review>(bytes);
        CheckReview(frozen,frozen.Id);
        using var version=OpenVersion(frozen.Family,frozen.Version);
        foreach(var group in frozen.Checked.GroupBy(c=>c.Session))
        {
            var data=Inspect(group.Key,true,stop);
            foreach(var q in group)
                Demand(data.Clips[q.Group].Count>0 && data.Clips[q.Group].Split==q.Split,"Missing evaluation clip");
        }
        Disk.Publish(Name(Evaluations,frozen.Id),stage=>Disk.New(Path.Combine(stage,"review.json"),bytes),
            stage=>Demand(bytes.AsSpan().SequenceEqual(Disk.Encode(ReadReport(stage,frozen.Id)))),stop);
    }

    // Explicit offline audit only. A portable model can operate without any of
    // the optional material. Comparing two inventories also detects whole missing
    // folders that could not be discovered from a model-only copy on its own.
    public Inventory InspectAll(CancellationToken stop=default)
    {
        stop.ThrowIfCancellationRequested();
        // Never label a full copy complete while an unpublished change remains.
        // Opening a known, healthy individual model is still independent.
        foreach(var dir in new[]{ Root,Models(Family.LegacyB),Models(Family.Tcn),Samples,Evaluations })
        {
            NoLinks(dir);
            if(Directory.Exists(dir))
                Demand(!Directory.EnumerateFileSystemEntries(dir,"*.pending").Any(),"Unfinished change");
        }
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int oldB=0,tcn=0,missing=0,train=0,test=0,comparison=0;
        bool legacySelected=false,tcnSelected=false;
        var lessons=new Dictionary<Guid,LessonInfo>();
        var versions=new HashSet<(Family,Guid)>();
        foreach(var id in Sessions().Order())
        {
            stop.ThrowIfCancellationRequested();
            var lesson=Inspect(id,true,stop);
            lessons.Add(id,lesson);
            hash.AppendData(Disk.Encode(lesson));
            foreach(var clip in lesson.Clips.Where(c=>c.Count>0))
            {
                if(clip.Split==Partition.Train) train++;
                else if(clip.Split==Partition.Independent) test++;
                else comparison++;
            }
        }
        foreach(var f in new[]{ Family.LegacyB,Family.Tcn })
        {
            foreach(var id in Ids(Models(f)).Order())
            {
                stop.ThrowIfCancellationRequested();
                using var cpu=OpenVersion(f,id);
                versions.Add((f,id));
                if(f==Family.Tcn)tcn++;else oldB++;
                hash.AppendData(Disk.Encode(cpu.Info));
                if(cpu.Info.Parent is Guid previous && !Directory.Exists(Name(Models(f),previous))) missing++;
                foreach(var session in cpu.Info.TrainingSessions)
                {
                    if(!lessons.TryGetValue(session,out var lesson)){ missing++;continue; }
                    Demand(lesson.Clips.Any(c=>c.Count>0 && c.Split==Partition.Train),"Training partition");
                }
            }
            NoLinks(Selection(f));
            if(Path.Exists(Selection(f)))
            {
                var selection=ReadChoice(f);
                using var current=OpenCurrent(f);
                Demand(selection.Id==current.Info.Id && selection==ReadChoice(f));
                hash.AppendData(Disk.Encode(selection));
                if(f==Family.Tcn)tcnSelected=true;else legacySelected=true;
            }
        }
        Guid[] reviews=Reviews();
        foreach(var id in reviews.Order())
        {
            stop.ThrowIfCancellationRequested();
            var evaluation=ReadReview(id);
            hash.AppendData(Disk.Encode(evaluation));
            if(!versions.Contains((evaluation.Family,evaluation.Version)))missing++;
            foreach(var q in evaluation.Checked)
            {
                if(!lessons.TryGetValue(q.Session,out var lesson)){missing++;continue;}
                Demand(lesson.Clips[q.Group].Count>0 && lesson.Clips[q.Group].Split==q.Split,"Review partition");
            }
        }
        Demand(versions.Count>0 || lessons.Count>0 || reviews.Length>0,"Empty data directory");
        return new(oldB,tcn,lessons.Count,reviews.Length,train,comparison,test,missing,legacySelected,tcnSelected,
            Convert.ToHexString(hash.GetHashAndReset()));
    }

    // The optional snapshot travels inside a full copy. It never grants consent
    // to save samples, creates a backup, or controls which version may run.
    private string BackupFile=>Path.Combine(Root,"backup-check.json");
    public Audit CheckBackup(CancellationToken stop=default)
    {
        var now=InspectAll(stop);
        try
        {
            NoLinks(BackupFile);
            if(!Path.Exists(BackupFile)) return new(now,BackupStatus.NoRecord);
            var recorded=Disk.Read<Inventory>(BackupFile);
            return new(now,recorded==now ? BackupStatus.Matches : BackupStatus.Changed);
        }
        catch(Exception ex) when(Recoverable(ex)) { return new(now,BackupStatus.Unreadable); }
    }

    // Called after showing what was found. No repairing/replacing an unreadable
    // record or silently acknowledging a changed directory during the prompt.
    public void RecordForBackup(Audit approved,bool confirmed,CancellationToken stop=default)
    {
        Demand(confirmed && approved.Backup!=BackupStatus.Unreadable &&
            approved.Found.MissingReferences==0,"Check the source before preparing a full copy");
        string before=Stamp(BackupFile);
        Demand(CheckBackup(stop)==approved,"Changed since inspection");
        var temp=Path.Combine(Root,Guid.NewGuid().ToString("N")+".pending");
        try
        {
            Disk.New(temp,Disk.Encode(approved.Found));
            Demand(Disk.Read<Inventory>(temp)==approved.Found && Stamp(BackupFile)==before);
            stop.ThrowIfCancellationRequested();
            File.Move(temp,BackupFile,before.Length>0);
        }
        finally { if(File.Exists(temp)) File.Delete(temp); }
    }
}
