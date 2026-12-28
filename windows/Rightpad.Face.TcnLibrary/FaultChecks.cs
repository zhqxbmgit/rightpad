using System.Security.Cryptography;
using Rightpad.Face.TcnTrial;
using Rightpad.Face.TcnLibrary;

namespace Rightpad.Face.PersonalFit;

// Only compiled into the generated-data executable. No caller-supplied paths.
internal sealed partial class Vault
{
    internal static string FixtureFile => Path.Combine(Host.Store,FileName);
    internal static byte[] Snapshot() => File.Exists(FixtureFile) ? File.ReadAllBytes(FixtureFile) : [];
    internal static Action<string>? BeforePublish { get; set; }
    private static byte[] Unwrap(Entry item) => Open(item.Cipher,Binding(item.Id));

    internal static void CheckBinding()
    {
        var s = new Vault().Read();
        Check(s.Items.Count == 2);
        var one = s.Items[0];
        var two = s.Items[1];
        Checks.Reject(() => Load(one with { Id=two.Id }).Dispose(),"cross-version ciphertext");
        Checks.Reject(() => Open(one.Cipher,"different-contract"),"contract");
        Checks.Reject(() => ProtectedData.Unprotect(one.Cipher,
            System.Text.Encoding.UTF8.GetBytes("Rightpad.TCN.1|local|" + Binding(one.Id)),
            DataProtectionScope.CurrentUser),"personal purpose");
        var first = Unwrap(one);
        var second = Unwrap(two);
        try
        {
            Check(Snapshot().AsSpan().IndexOf(first.AsSpan(40,96))<0);
            int a=40+BitConverter.ToInt32(first,32);
            int b=40+BitConverter.ToInt32(second,32);
            Check(first.Length-a==second.Length-b && !first.AsSpan(a).SequenceEqual(second.AsSpan(b)));
            var mixed=first.ToArray();
            second.AsSpan(b).CopyTo(mixed.AsSpan(a));
            Checks.Reject(()=>Frozen.Restore(mixed).Dispose(),"mixed time head");
            Array.Clear(mixed);
            Checks.Reject(()=>Frozen.Restore(first[..^1]).Dispose(),"missing weight");
            void Incompatible(byte[] left,byte[] right)
            {
                using var wrong=Frozen.FromCheckedPair(left,right);
                Checks.Reject(()=>Load(Pack(wrong)).Dispose(),"role/format");
            }
            Incompatible(first[a..],first[40..a]);
            foreach (var token in new[] { "rp-tcn-memory-1","anatomical-LR","causal15-1-2-4-dt-valid-v1","release-right" })
            {
                var image=first[40..a];
                int start=image.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(token));
                Check(start>=0);
                image[start]^=1;
                Incompatible(image,first[a..]);
            }
            var bad=first.ToArray();
            BitConverter.GetBytes(int.MaxValue).CopyTo(bad,32);
            SHA256.HashData(bad.AsSpan(32),bad.AsSpan(0,32));
            Checks.Reject(()=>Frozen.Restore(bad).Dispose(),"oversize");
            Console.WriteLine("PASS sealed pair, identity, use, lengths, two roles, mixed graphs, format, LR, history, states");
        }
        finally { Array.Clear(first); Array.Clear(second); }
    }

    internal byte[] FixturePair() => Unwrap(Read().Items[0]);
    internal void Fill(Frozen pair)
    {
        var state=Read();
        while (state.Items.Count<Limit) state.Items.Add(Pack(pair));
        Commit(state,state.Current);
    }
}

internal static partial class Checks
{
    private static Trial Copy(byte[] pair,bool memory=false)
    {
        int split=40+BitConverter.ToInt32(pair,32);
        return new Trial(Frozen.Restore(pair),memory ? null :
            Frozen.FromCheckedPair(pair[40..split],pair[split..]),new Review());
    }

    private static void Safeguards(Trial original)
    {
        Require(!Path.Exists(Host.Store),"Empty TCN store");
        Reject(()=>new Vault().Current(),"Trainer cannot load");
        var bytes=original.FixtureCandidate!.Seal(data=>data.ToArray());
        // These are parallel hypothetical lifetimes, not time spent in the
        // waiting original trial. Advance only their simulated clock.
        long paused=clock;
        try
        {
            foreach (var path in new[]{"decline","close","timeout","heartbeat","release-fault","abort"})
            {
                using var trial=Copy(bytes);
                var w=Light(trial,sourceFailure:path=="release-fault");
                if (path=="decline")
                {
                    w.Click(w.SecondButton);
                    Require(trial.Page==Step.Done && trial.Clean && w.Shared==null,"Decline");
                    Advance(w);
                    w.Click(w.MainButton);
                    Require(w.Shared.HasValue && w.Ended,"Opt in without saving");
                }
                else if (path=="release-fault")
                    Require(trial.Page==Step.Failed,"Release failure");
                else
                {
                    w.Click(w.MainButton);
                    Require(trial.Page==Step.Confirm,"Offer");
                    switch(path)
                    {
                        case "close": w.Click(w.ExitButton); break;
                        case "abort": w.RequestClose(); break;
                        case "timeout": Advance(w,120100); break;
                        case "heartbeat": clock+=500000; w.Refresh(); break;
                    }
                    Require(trial.Page==Step.Stopped && w.Shared==null,"Close/timeout clears");
                }
                Require(trial.Clean && w.Empty && !Path.Exists(Host.Store),"No write on "+path);
            }
        }
        finally { clock=paused; Array.Clear(bytes); }
        Console.WriteLine("PASS decline, opt-in without save, close, timeout, heartbeat, resource failure, cancellation, no directory");
    }

    private static void FailPublication(byte[] pair,byte[] before)
    {
        using var host=new Host(Use.Train);
        using var trial=Copy(pair);
        var w=Light(trial);
        w.Click(w.MainButton);
        Advance(w);
        bool staged=false;
        Vault.BeforePublish=next=>{
            staged=File.Exists(next) && Vault.Snapshot().SequenceEqual(before);
            throw new IOException("Fixture interruption before rename");
        };
        try
        {
            w.Click(w.MainButton);
            Wait(w,()=>trial.Page!=Step.Saving,"Failed write acknowledged");
            Require(staged && trial.Page==Step.Failed && trial.Clean && w.Shared==null && trial.Saved==null,
                "Write failure clears the candidate");
            Shot(w.Board,"11-failed-save");
        }
        finally { Vault.BeforePublish=null; }
        var v=new Vault();
        using var source=Copy(pair);
        var frozen=source.FixtureCandidate!;
        Reject(()=>v.Save(frozen,default),"no preview");
        using var cancel=new CancellationTokenSource();
        v.PreviewSave();
        Vault.BeforePublish=_=>cancel.Cancel();
        try { Reject(()=>v.Save(frozen,cancel.Token),"cancelled before rename"); }
        finally { Vault.BeforePublish=null; }
        Reject(()=>v.Save(frozen,default),"stale save after failure");
        v.PreviewSave();
        Vault.BeforePublish=next=>{
            using var file=File.OpenWrite(next);
            file.SetLength(file.Length-1);
        };
        try { Reject(()=>v.Save(frozen,default),"changed staging after CPU probe"); }
        finally { Vault.BeforePublish=null; }
        // Exercise a genuine Windows replacement failure as well as injected
        // errors. The read handle permits verification but denies replacement.
        v.PreviewSave();
        staged=false;
        using (File.Open(Vault.FixtureFile,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            Vault.BeforePublish=_=>staged=true;
            try
            {
                bool refused=false;
                try { v.Save(frozen,default); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { refused=true; }
                Require(staged && refused,"Locked destination refused publication");
            }
            finally { Vault.BeforePublish=null; }
        }
        Require(Vault.Snapshot().SequenceEqual(before) && Directory.GetFiles(Host.Store).Length==1,
            "No partial files");
        Console.WriteLine("PASS interruption, cancellation, changed staging, Windows locked destination, exact previous bytes, no staging file");
    }

    private static void Faults()
    {
        string file=Vault.FixtureFile;
        var original=Vault.Snapshot();
        Require(original.Length>10000,"Existing fixtures");
        byte[] pair;
        using (var host=new Host(Use.Manage))
        {
            Reject(()=>Trial.Load().Dispose(),"manage cannot load for use");
            Vault.CheckBinding();
            pair=new Vault().FixturePair();
        }
        try
        {
            using (var host=LocalSession.Training(false))
            {
                Reject(()=>new Vault(),"memory-only storage");
                Reject(()=>host.Panel((_,_)=>Task.CompletedTask),"trial before training");
                Reject(()=>LocalSession.Current().Dispose(),"concurrent purpose");
                Reject(()=>host.LearnAsync(clock,(_,_)=>Task.CompletedTask,new CancellationToken(true))
                    .GetAwaiter().GetResult(),"cancel before training");
                Reject(()=>host.LearnAsync(clock,(_,_)=>Task.CompletedTask,default),"second training");
                using var t=Copy(pair,true);
                var w=Light(t);
                Require(t.Clean && t.Page==Step.Done && t.FixtureCandidate==null && w.Shared==null,"Memory only");
                w.RequestClose();
            }
            FailPublication(pair,original);
            var pending=Path.Combine(Host.Store,Guid.NewGuid().ToString("N")+".pending");
            File.WriteAllBytes(pending,original);
            using (var host=new Host(Use.Lamps))
            {
                using var trial=Trial.Load();
                Require(File.Exists(pending),"Read-only pending untouched");
            }

            void Damage(int pos)
            {
                var copy=Vault.Snapshot();
                copy[pos]^=1;
                File.WriteAllBytes(file,copy);
            }
            foreach (int n in new[]{0,4,12,8+BitConverter.ToInt32(original,4),-1})
            {
                if (n>=0) Damage(n); else File.WriteAllBytes(file,original[..^1]);
                byte[] broken=Vault.Snapshot();
                using (var host=new Host(Use.Lamps)) Reject(()=>Trial.Load().Dispose(),"unreadable current at "+n);
                using (var host=new Host(Use.Train)) Reject(()=>new Vault().PreviewSave(),"never overwrite unreadable index");
                Require(Vault.Snapshot().SequenceEqual(broken),"No silent repair");
                File.WriteAllBytes(file,original);
            }
            // Rollback selected the older (last) version. Corrupt just its ciphertext.
            Damage(original.Length-1);
            using (var host=LocalSession.Current())
            {
                Reject(()=>Trial.Load().Dispose(),"no automatic fallback");
                var inactive=host.Panel((_,_)=>throw new InvalidOperationException("No source"));
                Require(inactive is VersionWindow,"Inactive window");
                Shot(((VersionWindow)inactive).Board,"05-disabled");
            }
            using (var host=new Host(Use.Manage))
            {
                var v=new Vault();
                var list=v.List();
                Require(list[1].Current,"No automatic selection");
                v.Choose(list[0].Id);
                Require(!File.Exists(pending),"Mutation discards interrupted encrypted staging");
                var before=Vault.Snapshot();
                v.List();
                Reject(()=>v.Choose(list[1].Id),"cannot select broken target");
                Require(Vault.Snapshot().SequenceEqual(before),"Atomic rollback failure");
            }
            using (var host=new Host(Use.Lamps)) using (var model=Trial.Load())
                Require(Trace(model.FixtureModel)==File.ReadAllText(Proof("second.sha256")),"Recovered intact version");
            Console.WriteLine("PASS read-only pending, damaged magic/index, truncation, fail closed, explicit recovery, damaged target");
            File.WriteAllBytes(file,original);
            using (var host=new Host(Use.Manage))
            {
                var old=new Vault();
                var list=old.List();
                var v=new Vault();
                v.List();
                v.Choose(list[0].Id);
                Reject(()=>old.Delete(list[0].Id),"stale management view");
                var window=host.Manage(()=>clock/1000);
                clock+=550000;
                window.TestClick("删除");
                Shot(window.Board,"12-delete");
                clock+=550000;
                window.TestClick("取消，返回");
                Require(v.List().Length==2,"Cancel delete");
                clock+=550000;
                window.TestClick("删除");
                clock+=550000;
                window.TestClick("确认删除这版");
                Require(v.List() is [{ Current:false }],"Delete active disables loading");
            }
            using (var host=new Host(Use.Lamps)) Reject(()=>Trial.Load().Dispose(),"disabled");
            using (var host=new Host(Use.Manage))
            {
                var v=new Vault();
                var keep=v.List().Single();
                v.Choose(keep.Id);
                using var frozen=Frozen.FromCheckedPair(pair[40..(40+BitConverter.ToInt32(pair,32))],
                    pair[(40+BitConverter.ToInt32(pair,32))..]);
                v.Fill(frozen);
                Require(v.List().Length==64,"Full");
                var window=host.Manage(()=>clock/1000);
                clock+=550000;
                window.TestClick("下一页");
                Shot(window.Board,"13-paging");
                clock+=550000;
                window.TestClick("上一页");
            }
            using (var host=new Host(Use.Train)) Reject(()=>new Vault().PreviewSave(),"no eviction at capacity");
            File.WriteAllBytes(file,original);
            using (var host=new Host(Use.Manage))
            {
                var v=new Vault();
                var list=v.List();
                v.Delete(list[0].Id);
                Require(v.List().Single().Current,"Delete retained keeps current");
                v.Delete(list[1].Id);
                Require(v.List().Length==0,"Delete last");
            }
            Console.WriteLine("PASS stale selection, cancel and confirm delete, disabled after delete, paging, limit 64, no eviction");
        }
        finally
        {
            Array.Clear(pair);
            File.WriteAllBytes(file,original);
        }
    }
}
