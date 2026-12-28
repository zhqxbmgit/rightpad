using System.Text;

namespace Rightpad.Face.Natural;

internal static partial class ManagementChecks
{
    private static void Storage(Observation[] input,ConstructedStore store)
    {
        var feed=new FakeFeed();
        List<Outputs> before=[];
        using var run=Play(input,feed,result:before);
        var paired=run.Confirm(Review.Followed);
        Need(run.CanKeep && store.Empty,"explicit choice required");
        var id=run.Keep(store);
        Need(run.Phase==SessionPhase.Saved && run.Count==0 && !run.CanKeep,"publish once");
        Reject<InvalidOperationException>(()=>run.Keep(store),"duplicate keep");
        string[] files=store.Inspect(id);
        Need(files.SequenceEqual(new[]{"index.json","measurements.json","notes.json","pairs.json"}),"deletion scope");
        string PathOf(string name)=>Path.Combine(store.Saved(id),name);
        var hashes=files.Select(f=>Samples.Hash(File.ReadAllBytes(PathOf(f)))).ToArray();
        void Preserved()
        {
            Need(files.Select(f=>Samples.Hash(File.ReadAllBytes(PathOf(f)))).SequenceEqual(hashes),"prior bundle altered");
        }
        var saved=store.Read(id);
        var replay=new NumericFanout();
        Need(saved.Input.SequenceEqual(input) && saved.Pairs.SequenceEqual(paired) &&
            saved.Labels.Cues.SequenceEqual(Schedule) && saved.Input.Select(replay.Step).SequenceEqual(before),
            "same input, timing, original and both study branches");
        Need(!File.ReadAllText(PathOf("measurements.json")).Contains("Prompt",StringComparison.OrdinalIgnoreCase) &&
            !File.ReadAllText(PathOf("notes.json")).Contains("BandPct",StringComparison.OrdinalIgnoreCase),
            "separate channels");

        using(var collision=Play(input,new()))
        {
            collision.Confirm(Review.Followed);
            store.NextId=id;
            Reject<IOException>(()=>collision.Keep(store),"overwrite");
            Preserved();
        }
        foreach(var failure in new[]{WriteFault.Full,WriteFault.Corrupt,WriteFault.BeforePublish,
            WriteFault.Interrupted,WriteFault.CleanupBlocked})
        {
            using var attempt=Play(input,new());
            attempt.Confirm(Review.Followed);
            store.Fault=failure;
            var other=Guid.NewGuid();
            store.NextId=other;
            if (failure==WriteFault.Corrupt)
                Reject<InvalidDataException>(()=>attempt.Keep(store),"corrupt staged file");
            else Reject<IOException>(()=>attempt.Keep(store),"fault "+failure);
            store.Fault=WriteFault.None;
            Need(attempt.Count==0 && attempt.Phase==SessionPhase.Failed && !Directory.Exists(store.Saved(other)),
                "no failed publish");
            bool residue=failure is WriteFault.Interrupted or WriteFault.CleanupBlocked;
            Need(store.Pending(other)==residue,"pending state "+failure);
            store.Recover();
            Need(!store.Pending(other),"pending cleanup "+failure);
            Preserved();
        }

        using(var uncertain=Play(input,new()))
        {
            uncertain.Confirm(Review.Uncertain);
            var extra=uncertain.Keep(store);
            Need(extra!=id && store.Read(extra).Pairs.All(p=>p.ConfirmedSide==null),"uncertain labels stay withheld");
            store.Delete(extra);
            store.Delete(extra);
            Preserved();
        }
        byte[] original=File.ReadAllBytes(PathOf("index.json"));
        var index=Samples.Decode<ConstructedIndex>(original);
        void RejectIndex(ConstructedIndex bad)
        {
            File.WriteAllBytes(PathOf("index.json"),Samples.Encode(bad));
            try { Reject<InvalidDataException>(()=>store.Read(id),"incompatible metadata"); }
            finally { File.WriteAllBytes(PathOf("index.json"),original); }
        }
        RejectIndex(index with {Version=2});
        RejectIndex(index with {Id=Guid.NewGuid()});
        RejectIndex(index with {Purpose="training"});
        RejectIndex(index with {Source="other"});
        RejectIndex(index with {Units="wrong"});
        RejectIndex(index with {Frequency=1});
        RejectIndex(index with {Layout="mirror"});
        RejectIndex(index with {Algorithm="unknown"});
        RejectIndex(index with {Rule="future"});
        RejectIndex(index with {Count=1});
        RejectIndex(index with {Expires=10});
        foreach(string file in files.Skip(1))
        {
            byte[] bytes=File.ReadAllBytes(PathOf(file));
            File.WriteAllBytes(PathOf(file),bytes[..^1]);
            try { Reject<InvalidDataException>(()=>store.Read(id),"truncated "+file); }
            finally { File.WriteAllBytes(PathOf(file),bytes); }
        }
        var notes=Samples.Encode(Confirmed with { Answer=Review.Uncertain });
        File.WriteAllBytes(PathOf("notes.json"),notes);
        try { RejectIndex(index with { Labels=Samples.Hash(notes) }); }
        finally { File.WriteAllBytes(PathOf("notes.json"),Samples.Encode(Confirmed)); }
        Preserved();

        // Lock a real synthetic file on Windows. A failed deletion is not
        // acknowledged as complete. A retry removes only this trial.
        using var lockTrial=Play(input,new());
        lockTrial.Confirm(Review.Followed);
        Reject<InvalidOperationException>(()=>store.Commit(lockTrial),"no explicit save request");
        var temp=lockTrial.Keep(store);
        using(var locked=File.Open(Path.Combine(store.Saved(temp),"notes.json"),FileMode.Open,FileAccess.Read,FileShare.None))
            Reject<IOException>(()=>store.Delete(temp),"locked deletion");
        store.Delete(temp);
        store.Recover();
        Need(!Directory.Exists(store.Saved(temp)),"retry");
        Preserved();
        Reject<InvalidDataException>(()=>store.PurgeExpired(id),"early expiration");
        Preserved();
        store.Day=index.Expires;
        Reject<InvalidDataException>(()=>store.Read(id),"expiry");
        store.PurgeExpired(id);
        Need(store.Empty,"remove expired raw, notes, derived and index");
        Console.WriteLine("PASS storage roundtrip, prior intact, five staged faults, expiry, collision, corrupt input, actual lock and retry, no residue");
    }

    private static void ReportManagement(string dir)
    {
        using var file=new FileStream(Path.Combine(dir,"summary.md"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
        using var md=new StreamWriter(file,new UTF8Encoding(true));
        md.WriteLine("# P3a 独立样本管理验证");
        md.WriteLine();
        md.WriteLine("全部使用假来源和构造数字。50 秒为模拟时钟，2500 帧、6 个提示、2 段自然观看。预览排除，完整回放与实时逐帧输入的原三路及两份参考副本一致。");
        md.WriteLine();
        md.WriteLine("| 检查 | 结果 |");
        md.WriteLine("|---|---|");
        md.WriteLine("| 仅本次、取消、失焦、丢失、超时、准备测量不足、停止故障、容量越界 | 未登记样本，释放假来源，清空序列 |");
        md.WriteLine("| 先确认动作，再决定保留 | 确认本身不写盘，未经预先选择不能补存 |");
        md.WriteLine("| 区间配对 | 明确构造例有 4 个候选、4 段无指令。打乱方向不改变任何判定，多解、跨界、缺失和不确定不获明确方向 |");
        md.WriteLine("| 保存和读回 | 数字、提示与确认、派生配对、索引分开。截断、不兼容、到期及派生配对矛盾被拒绝 |");
        md.WriteLine("| 保存故障 | 模拟空间不足、校验失败、发布失败、突然中断、清理受阻。旧场次未变，未完成目录未发布，恢复后清理 |");
        md.WriteLine("| 删除 | 检查涉及的 4 个文件，实际文件占用时报告失败，重试及到期清理成功。测试样本已全部删除 |");
        md.WriteLine();
        md.WriteLine("未测试真实取景、设备退出、窗口、系统断电或真人存储权限。没有个人资料、模型训练、按键或摄像头访问。详见项目 docs/T10_PERSONAL_MANAGEMENT_P3A.md。");
    }
}
