namespace Rightpad.Face.Portable;

// Exactly one current model from each source. An explicit backup of older
// versions is a different operation. No paths, model IDs or scores in stdout.
internal static class CurrentPair
{
    internal static void CheckCopy(LocalStore copy)
    {
        var result=copy.CheckBackup();
        Demand(result is { Backup:BackupStatus.Matches, Found:
            { LegacyVersions:1,TcnVersions:1,LegacySelected:true,TcnSelected:true,
              MissingReferences:0,Lessons:0,Evaluations:0 } },"Incomplete current pair");
        foreach (var family in new[]{Family.LegacyB,Family.Tcn})
        {
            using var loaded=copy.OpenCurrent(family);
            using var again=copy.OpenVersion(family,loaded.Info.Id);
            LocalStore.EqualPredictions(loaded,again);
        }
    }

    internal static void Run(LocalStore destination,string mode)
    {
        // A recovery check cannot fall back to the original account's stores.
        if(mode=="cold-copy")
        {
            CheckCopy(destination);
            return;
        }
        Demand(mode is "source-check" or "write-current" or "compare-current");
        if(mode=="write-current")
        {
            NoLinks(destination.Root);
            if(Path.Exists(destination.Root))throw new IOException("Existing copy");
        }

        // The two read-only handles keep the selection fixed until both outputs
        // pass verification. Only the selected chunks are decrypted.
        using var legacy=new ProtectedSource(Family.LegacyB);
        using var tcn=new ProtectedSource(Family.Tcn);
        var jobs=new List<(LocalStore.ExportSelection Source,Guid[] Versions)>();
        void Select(ProtectedSource source,Family family)
        {
            var selected=source.Versions.Single(v=>v.Current);
            var snapshot=LocalStore.PreviewOriginal(family);
            Demand(source.Stamp==snapshot.Stamp);
            source.WithVersion(selected.Id,(info,bytes)=>
            {
                Demand(info.Id==selected.Id && info.Family==family);
                using var probe=new CpuReplay(info,bytes);
            });
            jobs.Add((snapshot,[selected.Id]));
        }
        Select(legacy,Family.LegacyB);
        Select(tcn,Family.Tcn);
        if(mode=="source-check")return;
        if(mode=="write-current")
        {
            string parent=Path.GetDirectoryName(destination.Root)!;
            if(!Directory.Exists(parent)) LocalStore.CreatePrivate(parent);
            destination.WriteExport(jobs,true,default);
        }
        LocalStore.CheckPrivate(destination.Root);
        CheckCopy(destination);
        foreach(var job in jobs)destination.VerifyOriginal(job.Source,job.Versions);
    }
}
