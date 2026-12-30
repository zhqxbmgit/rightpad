using System.Windows.Controls;
using System.Windows.Threading;

namespace Rightpad.Face.Portable;

internal static partial class Checks
{
    private static string Destination=>Copy("移动硬盘 备份").Root;
    private static string[] Backups()=>Directory.GetDirectories(Destination).Order(StringComparer.Ordinal).ToArray();
    private static string Record(LocalStore s)=>Path.Combine(s.Root,"backup-check.json");

    // Enter at the exact callback used by the folder dialog. Pump WPF until
    // background validation returns to the page, without showing a live picker.
    private static void Choose(ManagementPanel panel,string folder,bool restore,string expected)
    {
        var frame=new DispatcherFrame();
        bool started=false;
        var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
        poll.Tick+=(_,_)=>{if(started && !panel.Busy)frame.Continue=false;};
        panel.Dispatcher.BeginInvoke(new Action(()=>{panel.TestChoice(folder,restore);started=true;}));
        poll.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { poll.Stop(); }
        Demand(panel.Children.OfType<StackPanel>().SelectMany(row=>row.Children.OfType<TextBlock>())
            .Any(text=>text.Text==expected),"Unexpected transfer page");
    }

    private static void BackupCopies()
    {
        Disk.Folder(Destination);
        var first=Only.BackupTo(Destination);
        Demand(!File.Exists(Record(Only)) && first.Found==Only.InspectAll());
        var live=Copy("有新增资料的本机");
        CopyTree(Original.Root,live.Root);
        // The old checklist predates the retained lesson and evaluation.
        File.WriteAllBytes(Record(live),Disk.Encode(first.Found));
        Demand(live.CheckBackup().Backup==BackupStatus.Changed);
        using(var board=new ManagementPanel(live))
        {
            Choose(board,Destination,false,"备份完成");
            Screenshot(board,"08-backup");
            board.ShowInventory(live.CheckBackup());
            Screenshot(board,"09-changed");
        }
        string second=Backups().Last();
        Demand(Backups().SequenceEqual([first.Folder,second]) && Disk.Read<Inventory>(Record(live))==first.Found);
        CheckInventory(LocalStore.Generated(second));
        Reject(()=>live.BackupTo(live.Root),"nested destination");
        Reject(()=>live.BackupTo(first.Folder),"existing backup location");
        Reject(()=>live.BackupTo(Destination,new(true)),"cancel before backup");
        string extra=Path.Combine(live.Root,"outside.txt");
        Disk.New(extra,[7]);
        Reject(()=>live.BackupTo(Destination),"foreign file cannot leak into a backup");
        File.Delete(extra);
        live.BeforeCopyCommit=temp=>File.WriteAllBytes(Path.Combine(temp,"backup-check.json"),[1]);
        Reject(()=>live.BackupTo(Destination),"damaged staging copy");
        using var stop=new CancellationTokenSource();
        live.BeforeCopyCommit=_=>stop.Cancel();
        Reject(()=>live.BackupTo(Destination,stop.Token),"cancel during backup");
        live.BeforeCopyCommit=_=>File.WriteAllBytes(Record(live),File.ReadAllBytes(Path.Combine(second,"backup-check.json")));
        Reject(()=>live.BackupTo(Destination),"source changed during backup");
        var partial=Copy("少一整场");
        CopyTree(Only.Root,partial.Root);
        Disk.New(Record(partial),File.ReadAllBytes(Path.Combine(second,"backup-check.json")));
        Reject(()=>partial.BackupTo(Destination),"missing whole session since last record");
        Demand(Backups().SequenceEqual([first.Folder,second]));
        Console.WriteLine("PASS one-click backup: two independent snapshots, stale source record untouched, cancellation and corruption contained");
    }

    private static void RestoreCopies()
    {
        string[] folders=Backups();
        Demand(folders.Length==2);
        var pc=Copy(@"新电脑\face");
        using(var board=new ManagementPanel(pc))
        {
            Screenshot(board,"10-new-pc");
            Demand(!Directory.Exists(pc.Root));
            Choose(board,Destination,true,"恢复完成");
            Screenshot(board,"11-restored");
        }
        LocalStore.CheckPrivate(pc.Root);
        CheckInventory(pc);
        Demand(pc.RestoreFrom(folders[1]).Same);
        Reject(()=>pc.RestoreFrom(pc.Root),"restore onto self");
        Reject(()=>pc.RestoreFrom(Only.Root),"restore without a manifest");
        Reject(()=>pc.RestoreFrom(folders[0],new(true)),"cancel before restore");
        pc.AfterSavePrevious=()=>throw new IOException("simulated interrupted final rename");
        Reject(()=>pc.RestoreFrom(folders[0]),"automatic rollback after interrupted restore");
        pc.AfterSavePrevious=null;
        CheckInventory(pc);
        var prev=pc.RestoreFrom(folders[0]);
        Demand(prev.Previous!=null && prev.PreviousReady && !prev.Same);
        CheckInventory(LocalStore.Generated(prev.Previous!));
        Demand(pc.CheckBackup().Backup==BackupStatus.Matches && pc.InspectAll().Lessons==0);
        using(var board=new ManagementPanel(pc))
        {
            board.PreviewCopy(prev,true);
            Screenshot(board,"12-previous");
        }
        // A changed selection in the live copy must be retained for undo.
        var alternate=pc.List(Family.Tcn).Single(x=>!x.Current).Id;
        pc.PreviewChange(Family.Tcn,alternate).Confirm();
        var undo=pc.RestoreFrom(prev.Previous!);
        Demand(undo.Previous!=null && undo.PreviousReady);
        var prior=LocalStore.Generated(undo.Previous!);
        Demand(prior.CheckBackup().Backup==BackupStatus.Matches &&
            prior.List(Family.Tcn).Single(x=>x.Current).Id==alternate);
        CheckInventory(pc);
        var empty=Copy("预建空目录");
        Disk.Folder(empty.Root);
        empty.RestoreFrom(folders[0]);
        VerifyModels(empty);
        var broken=Copy("受损的本机");
        CopyTree(empty.Root,broken.Root);
        var selectedFile=Path.Combine("models","tcn","current.json");
        File.WriteAllBytes(Path.Combine(broken.Root,selectedFile),[9]);
        var repair=broken.RestoreFrom(folders[0]);
        Demand(repair.Previous!=null && !repair.PreviousReady &&
            File.ReadAllBytes(Path.Combine(repair.Previous,selectedFile)).SequenceEqual(new byte[]{9}));
        VerifyModels(broken);
        Console.WriteLine("PASS damaged local selection preserved verbatim while healthy data restored");
        var unrelated=Copy("不能替换的目录");
        Disk.Folder(unrelated.Root);
        var marker=Path.Combine(unrelated.Root,"keep.txt");
        Disk.New(marker,[33]);
        Reject(()=>unrelated.RestoreFrom(folders[0]),"preserve unrelated local files");
        Demand(File.ReadAllBytes(marker)[0]==33);
        var damaged=LocalStore.Generated(folders[1]);
        File.WriteAllBytes(Record(damaged),Disk.Encode(empty.InspectAll()));
        Reject(()=>pc.RestoreFrom(Destination),"no silent fallback when newest backup is incomplete");
        using(var board=new ManagementPanel(pc))
        {
            Choose(board,Destination,true,"本次操作未完成");
            Screenshot(board,"13-refused");
        }
        File.WriteAllBytes(Record(damaged),Disk.Encode(pc.InspectAll()));
        var lesson=Path.Combine(damaged.Root,"samples",Lesson.ToString("N"),"clip-00.gz");
        File.WriteAllBytes(lesson,[1]);
        Reject(()=>pc.RestoreFrom(folders[1]),"damaged clip in backup");
        CheckInventory(pc);
        Demand(!Directory.EnumerateDirectories(Path.GetDirectoryName(pc.Root)!,"*.pending").Any());
        Console.WriteLine("PASS one-click restore: new PC, exact or latest folder, same data, prior folder retained, undo, failure rollback, damaged backup refused");
    }
}
