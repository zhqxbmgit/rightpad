namespace Rightpad.Face.Portable;

internal static partial class Checks
{
    private static int rejections;
    private static void Reject(Action action, string what)
    {
        try { action(); }
        catch(Exception e) when(LocalStore.Recoverable(e) || e is OperationCanceledException)
        {
            rejections++;
            Console.WriteLine("REJECT "+what+" ("+e.GetType().Name+")");
            return;
        }
        throw new InvalidDataException("Unexpected acceptance: "+what);
    }

    private static void Faults()
    {
        var store=Copy("faults");
        CopyTree(Only.Root,store.Root);
        var interrupted=Copy("interrupted");
        CopyTree(Only.Root,interrupted.Root);
        Disk.Folder(Path.Combine(interrupted.Models(Family.Tcn),Guid.NewGuid().ToString("N")+".pending"));
        Reject(()=>interrupted.CheckBackup(),"incomplete stage in backup");
        VerifyModels(interrupted);
        var empty=Copy("empty");
        Reject(()=>empty.InspectAll(),"empty root");
        Reject(()=>empty.OpenCurrent(Family.Tcn).Dispose(),"no current");
        Demand(!Directory.Exists(empty.Root));
        Reject(()=>LocalStore.Generated(Path.Combine(Scratch,"copies",@"..\excluded")),"dot segment escape");
        Reject(()=>LocalStore.Generated(@"C:\rightpad\personal"),"project directory");
        Reject(()=>LocalStore.Outside(@"C:\rightpad\personal",@"C:\rightpad"),"repository descendant");
        Reject(()=>LocalStore.Outside(@"C:\rightpad-artifacts\test-results",@"C:\rightpad-artifacts"),"artifact descendant");
        Reject(()=>LocalStore.Generated(@"\\invalid.example\share\not-local"),"network path");
        var source=LocalStore.PreviewOriginal(Family.Tcn);
        var ids=source.Versions.Select(x=>x.Id).ToArray();
        Reject(()=>store.Export([(source,ids)]),"existing destination");
        Reject(()=>empty.Export([(source,[Guid.NewGuid()])]),"unknown version");
        Reject(()=>empty.Export([(source,ids)],new(true)),"cancel before export");
        Reject(()=>empty.Export([(source,ids),(source,ids)]),"repeated source");
        var otherSource=LocalStore.PreviewOriginal(Family.LegacyB);
        using(var held=File.Open(Path.Combine(Scratch,"generated-vault","models.rpe"),FileMode.Open,FileAccess.Read,FileShare.None))
            Reject(()=>empty.Export([(source,ids),(otherSource,otherSource.Versions.Select(v=>v.Id).ToArray())]),
                "second source locked after first family staged");
        Demand(!Directory.EnumerateDirectories(Path.GetDirectoryName(empty.Root)!,"*.pending").Any());
        Demand(!Path.Exists(empty.Root));
        var selected=Copy("one inactive");
        var old=source.Versions.Single(x=>!x.Current).Id;
        selected.Export([(source,[old])]);
        Demand(selected.List(Family.Tcn) is [{Current:false,Usable:true}]);
        Reject(()=>selected.OpenCurrent(Family.Tcn).Dispose(),"no implicit promotion");
        selected.PreviewChange(Family.Tcn,old).Confirm();
        using(var loaded=selected.OpenCurrent(Family.Tcn)) Demand(loaded.Info.Id==old);

        foreach(var family in Families)
        {
            var versions=store.List(family);
            var current=versions.Single(x=>x.Current).Id;
            var alt=versions.Single(x=>!x.Current).Id;
            var root=store.Models(family);
            var choice=Path.Combine(root,"current.json");
            var version=Path.Combine(root,current.ToString("N"));
            var weights=Path.Combine(version,"weights.rpm");
            var fields=Path.Combine(version,"model.json");
            byte[] saved=Disk.Read(choice);
            void Unchanged()
            {
                Demand(Disk.Read(choice).AsSpan().SequenceEqual(saved));
                Demand(!Directory.EnumerateFiles(root,"*.pending").Any());
            }
            using(var block=File.Open(choice,FileMode.Open,FileAccess.Read,FileShare.Read))
                Reject(()=>store.PreviewChange(family,alt).Confirm(),"Windows blocks replacement");
            Unchanged();
            store.BeforePublish=path=>File.WriteAllBytes(path,[0,1]);
            Reject(()=>store.PreviewChange(family,alt).Confirm(),"stage corruption");
            Unchanged();
            using var cancellation=new CancellationTokenSource();
            store.BeforePublish=_=>cancellation.Cancel();
            Reject(()=>store.PreviewChange(family,alt).Confirm(cancellation.Token),"late cancel");
            Unchanged();
            store.BeforePublish=null;

            File.WriteAllBytes(choice,saved[..^1]);
            Reject(()=>store.OpenCurrent(family).Dispose(),"truncated pointer");
            Demand(store.List(family).All(v=>!v.Current));
            var pending=store.PreviewChange(family,alt);
            File.WriteAllBytes(choice,[]);
            Reject(()=>pending.Confirm(),"pointer changed after confirmation screen");
            Reject(()=>store.OpenCurrent(family).Dispose(),"empty pointer");
            store.PreviewChange(family,current).Confirm();
            Unchanged();
            var meta=Disk.Read<ModelInfo>(fields);
            var data=Disk.Read(weights,1_100_000);
            Reject(()=>store.AddModel(meta,data,default),"duplicate version");
            File.WriteAllBytes(fields,Disk.Encode(meta with {Contract="wrong-order"}));
            Reject(()=>store.OpenVersion(family,current).Dispose(),"incompatible contract");
            // Valid checksum in a different namespace, not just a bad checksum.
            var content=System.Text.Json.JsonDocument.Parse(Disk.Encode(meta)).RootElement
                .GetProperty("Content").GetRawText().Replace("constructed-only","unknown-origin");
            var wrongOrigin="{\"Content\":"+content+",\"Sha256\":\""+Disk.Digest(System.Text.Encoding.UTF8.GetBytes(content))+"\"}";
            File.WriteAllText(fields,wrongOrigin);
            Reject(()=>store.OpenVersion(family,current).Dispose(),"wrong origin");
            File.WriteAllBytes(fields,Disk.Encode(meta));
            var damaged=data.ToArray();
            damaged[^1]^=1;
            File.WriteAllBytes(weights,damaged);
            Reject(()=>store.OpenCurrent(family).Dispose(),"invalid payload digest");
            Demand(store.List(family).Count(x=>x.Usable)==1);
            store.PreviewChange(family,alt).Confirm();
            using(var restored=store.OpenCurrent(family))Demand(restored.Info.Id==alt);
            File.WriteAllBytes(weights,data);
            store.PreviewChange(family,current).Confirm();
            Unchanged();
            if(family==Family.Tcn)
            {
                var img=Disk.Read(Path.Combine(Scratch,"graphs","image1.onnx"));
                var time=Disk.Read(Path.Combine(Scratch,"graphs","time1.onnx"));
                using var swapped=Frozen.FromCheckedPair(time,img);
                var swappedBytes=swapped.Seal(x=>x.ToArray());
                Reject(()=>new CpuReplay(meta with {PayloadSha256=Disk.Digest(swappedBytes)},swappedBytes).Dispose(),
                    "network role mismatch");
                // Partial replacement of one graph without a new validated pair.
                var mixed=data.ToArray();
                time.CopyTo(mixed,mixed.Length-time.Length);
                Demand(!mixed.AsSpan().SequenceEqual(data),"Expected a different temporal graph");
                Reject(()=>new CpuReplay(meta with {PayloadSha256=Disk.Digest(mixed)},mixed).Dispose(),"pair coupling");
            }
        }
        VerifyModels(store);
        var partial=Copy("whole series missing");
        CopyTree(Path.Combine(Only.Root,"models"),Path.Combine(partial.Root,"models"));
        var record=Path.Combine(partial.Root,"backup-check.json");
        File.Copy(Path.Combine(Original.Root,"backup-check.json"),record,false);
        Demand(partial.CheckBackup() is { Backup:BackupStatus.Changed,Found.Lessons:0 });
        VerifyModels(partial);
        File.WriteAllBytes(record,[0,1]);
        var invalid=partial.CheckBackup();
        Demand(invalid.Backup==BackupStatus.Unreadable);
        Reject(()=>partial.RecordForBackup(invalid,true),"overwrite unreadable record");
        Demand(new FileInfo(record).Length==2);
        var owner=Copy("clip tests");
        void InvalidLesson(IEnumerable<ClipInput> rows,string what)
        {
            Reject(()=>owner.PreviewSamples(Lesson).Confirm(Day,"generated",Partition.Train,rows),what);
            Demand(!owner.Sessions().Any());
        }
        InvalidLesson([new(0,Omission.None,Frames(0).Take(20))],"too short");
        InvalidLesson([new(0,Omission.None,Frames(0).Reverse())],"clock reversal");
        InvalidLesson([new(0,Omission.None,Frames(0).Where((_,i)=>i is <20 or >25))],"excess gap");
        InvalidLesson([new(0,Omission.Uncertain,Frames(0))],"excluded with retained pixels");
        InvalidLesson([new(0,Omission.None,Frames(0)),new(0,Omission.None,Frames(1))],"duplicate group");
        InvalidLesson([new(2,Omission.Quality,[])],"all omitted");
        Reject(()=>EyeFrame.Aligned(1000,new double[EyeCrop.Pair]),"blank grayscale");
        Reject(()=>EyeFrame.Normalized(1000,Enumerable.Repeat(float.NaN,EyeCrop.Pair).ToArray()),"invalid float");
        Reject(()=>Original.LoadClip(Lesson,16,Partition.Train),"round 3 as train");
        Reject(()=>Original.LoadClip(TestDay,0,Partition.Train),"held out day as train");
        Reject(()=>Original.LoadClip(TestDay,1,Partition.Independent),"interrupted group");
        var report=Original.ReadReview(Report);
        Reject(()=>Original.SaveReview(report with {Id=Guid.NewGuid(),Checked=[new(Lesson,1,Partition.Independent)]},true),
            "training clip as independent");
        Reject(()=>Original.SaveReview(report with {Id=Guid.NewGuid(),Version=Guid.NewGuid()},true),"orphan evaluation");
        Reject(()=>Original.SaveReview(report,true),"duplicate evaluation");
        Reject(()=>Original.SaveReview(report with {Id=Guid.NewGuid(),Left=new(1,2,0,0,0)},true),"inconsistent counts");
        owner.PreviewSamples(Lesson).Confirm(Day,"comparison",Partition.Comparison,[new(2,Omission.None,Frames(2))]);
        var lesson=owner.Inspect(Lesson);
        string dir=Path.Combine(owner.Root,"samples",Lesson.ToString("N"));
        string path=Path.Combine(dir,"clip-02.gz");
        var good=Disk.Read(path,18_000_000);
        File.WriteAllBytes(path,good[..^4]);
        Reject(()=>owner.LoadClip(Lesson,2,Partition.Comparison),"truncated sequence");
        File.WriteAllBytes(path,good);
        var changed=lesson.Clips.ToArray();
        changed[2]=changed[2] with {Cue="RR"};
        File.WriteAllBytes(Path.Combine(dir,"lesson.json"),Disk.Encode(lesson with {Clips=changed}));
        Reject(()=>owner.InspectAll(),"mislabelled cue");
        File.WriteAllBytes(Path.Combine(dir,"lesson.json"),Disk.Encode(lesson));
        File.Move(path,path+".missing");
        Reject(()=>owner.InspectAll(),"missing clip");
        NewCandidate();
        Demand(rejections>=44);
        Console.WriteLine($"PASS fault cases rejected={rejections}, no original writes or automatic promotion");
    }

    private static void NewCandidate()
    {
        var store=Copy("future model");
        CopyTree(Path.Combine(Only.Root,"models"),Path.Combine(store.Root,"models"));
        using var generated=Frozen.FromCheckedPair(Disk.Read(Path.Combine(Scratch,"graphs","image1.onnx")),
            Disk.Read(Path.Combine(Scratch,"graphs","time1.onnx")));
        byte[] pair=generated.Seal(x=>x.ToArray());
        Guid Save(Guid? parent,Guid[] lessons,bool confirmed)=>
            store.SaveCheckedTcn(pair,Day,parent,lessons,"generated only",confirmed);
        var old=OriginalId(Family.Tcn);
        Reject(()=>Save(old,[],false),"unconfirmed model");
        Reject(()=>Save(Guid.NewGuid(),[],true),"changed parent");
        Reject(()=>Save(old,[Lesson],true),"missing source lesson");
        var prior=store.CheckBackup();
        store.RecordForBackup(prior,true);
        var snapshot=store.CheckBackup();
        store.PreviewSamples(TestDay).Confirm(Day,"hold out",Partition.Independent,[new(0,Omission.None,Frames(0))]);
        Reject(()=>Save(old,[TestDay],true),"held-out only as training source");
        Reject(()=>store.RecordForBackup(snapshot,true),"changed since backup preview");
        store.PreviewSamples(Lesson).Confirm(Day,"retained training",Partition.Train,[new(0,Omission.None,Frames(0))]);
        Guid added=Save(old,[Lesson],true);
        using(var current=store.OpenCurrent(Family.Tcn))Demand(current.Info.Id==old);
        using(var loaded=store.OpenVersion(Family.Tcn,added))
            Demand(loaded.Info.Parent==old && loaded.Info.TrainingSessions.SequenceEqual([Lesson]));
        var updated=store.CheckBackup();
        Demand(updated is {Backup:BackupStatus.Changed,Found.TcnVersions:3,Found.MissingReferences:0});
        store.RecordForBackup(updated,true);
        Demand(store.CheckBackup().Backup==BackupStatus.Matches);
        store.PreviewChange(Family.Tcn,added).Confirm();
        Demand(store.CheckBackup().Backup==BackupStatus.Changed);
        var light=Copy("future model only");
        CopyTree(Path.Combine(store.Root,"models"),Path.Combine(light.Root,"models"));
        using(var current=light.OpenCurrent(Family.Tcn)) Demand(current.Info.Id==added);
        Demand(light.InspectAll() is {MissingReferences:1,Lessons:0,TcnSelected:true});
        store.PreviewChange(Family.Tcn,old).Confirm();
        Demand(store.CheckBackup().Backup==BackupStatus.Matches);
        Console.WriteLine("PASS optional session linkage, no auto-switch, missing training material reported, backup comparison");
    }
}
