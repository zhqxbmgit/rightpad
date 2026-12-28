using System.Diagnostics;
using System.Runtime.InteropServices;
using Rightpad.Face.Camera;

namespace Rightpad.Face.Natural;

// T10-3X/Y. No devices or image files. Exercise the same mailbox, worker,
// receipt validation and unprompted session as the observation host.
internal sealed class UnpromptedPattern(bool pendingStop)
{
    internal bool Native { get; init; }
    private readonly TaskCompletionSource pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly HashSet<string> digests = [];
    private readonly Histogram inference = new(), delivery = new();
    private int sent, replies, accepted;
    private bool released;
    internal bool Acknowledged { get; set; }

    private static void Require(bool ok,string name)
    {
        if (!ok) throw new InvalidDataException("pattern " + name);
    }

    private static void Draw(byte[] bytes,int n)
    {
        // Moving bars and corner markers in BGRA, prior to the usual rotation.
        var pixels=MemoryMarshal.Cast<byte,uint>(bytes.AsSpan());
        pixels.Fill(0xff28394au);
        int row=40+(n*31)%900;
        pixels.Slice(1920*row,1920*64).Fill(0xff94cfc2u);
        pixels[0]=0xff0080ffu;
        pixels[^1]=0xffff0000u;
        Frames.Rotate180(bytes);
    }

    internal async Task Produce(Frames mailbox,CancellationToken stop)
    {
        Require(mailbox.Columns==1920 && mailbox.Rows==1080,"format");
        var bytes=new byte[mailbox.Length];
        try
        {
            // 5 Hz keeps the test light. This is not a camera throughput test.
            for (int n=0;n<80 && !stop.IsCancellationRequested;n++)
            {
                Draw(bytes,n);
                mailbox.Publish(bytes,Stopwatch.GetTimestamp());
                await Task.Delay(200,stop);
            }
            Require(stop.IsCancellationRequested,"source deadline");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        finally { Array.Clear(bytes); released=true; }
    }

    internal async Task AfterWrite(long number,CancellationToken stop,CancellationToken timeout)
    {
        Require(++sent==number,"send order");
        if (!pendingStop || number!=4) return;
        // Stop after sending the full request but before consuming its reply.
        // The worker may already have finished inference by the time we stop.
        var cancelled=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration=stop.Register(()=>cancelled.TrySetResult());
        pending.SetResult();
        await cancelled.Task.WaitAsync(timeout);
    }

    internal void CheckEmpty(long number,Reading reading,byte[] digest,byte[] optics,byte[] trailer,double ms,bool direct=false)
    {
        inference.Add(ms);
        delivery.Add(Stopwatch.GetElapsedTime(reading.At).TotalMilliseconds);
        bool unique=digests.Add(Convert.ToHexString(digest));
        Require(++replies==number && number==sent && unique==(!Native || number==1),"receipt order or repeat");
        Require(!reading.Found && reading.Values.All(value=>value==(direct?-1:-100)),"empty receipt");
        if(direct)
        {
            Require(optics.Length==0 && trailer.Length==0,"unexpected processing");
            return;
        }
        Require(optics.Length==23*sizeof(double),"optical size");
        foreach (double x in MemoryMarshal.Cast<byte,double>(optics)) Require(x==-1,"empty optical data");
        // Validate even the discarded reply. No result may masquerade as
        // fully open eyes, zero squint or a measurable eye axis.
        var detail=JointReading.Decode(trailer,number,reading.At,false);
        Require(detail.SquintL==-1 && detail.SquintR==-1 && detail.Left==default && detail.Right==default,
            "empty RFJ1");
    }

    internal void Accepted(UnpromptedSession session)
    {
        var (_,start,face)=session.Status();
        Require(start==-1 && face==-1,"false start");
        accepted++;
    }

    private void Trial(Func<UnpromptedPattern,UnpromptedSession,CancellationToken,Task> observe,bool near=false,bool direct=false)
    {
        using var run=new UnpromptedRun((session,token)=>observe(this,session,token),near,direct:direct?new OfficialScores():null);
        long start=Stopwatch.GetTimestamp();
        run.Start(start);
        while (!run.Drained && !run.Stopped)
        {
            if (pending.Task.IsCompleted) run.Stop();
            else run.Tick(Stopwatch.GetTimestamp());
            if (!run.Stopped) Thread.Sleep(25);
        }
        double stopMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        var reason=run.Session.Status().Phase;
        bool requested=run.Stopped;
        var summary=run.Join();
        double drainedMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds-stopMs;
        Require(requested && Acknowledged && (Native || released) && run.Drained && run.Session.Released,"teardown");
        Require(summary==null && run.Session.TakeSummary()==null && replies==sent,"publication or incomplete reply");
        if (pendingStop)
            Require(pending.Task.IsCompleted && reason==WatchPhase.Stopped && sent==4 && accepted==3,"pending stop");
        else
            Require(reason==WatchPhase.Lost && stopMs>=12000 && replies>=8 && replies-accepted is 0 or 1,"no target");
        inference.Report("emptyInferenceMs");
        delivery.Report("patternToReplyMs");
        Console.WriteLine(FormattableString.Invariant($"PATTERN reason={reason} sent={sent} empty={replies} accepted={accepted} discarded={replies-accepted} summary=0 released=True stopMs={stopMs:F0} drainMs={drainedMs:F0}"));
    }

    internal static int Run(Func<UnpromptedPattern,UnpromptedSession,CancellationToken,Task> observe,bool native,bool near=false,bool direct=false)
    {
        if (native)
        {
            new UnpromptedPattern(true) { Native=true }.Trial(observe,near,direct);
            Console.WriteLine("PASS unprompted pipeline offline");
            return 0;
        }
        Require(!File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe")),"unexpected capture worker");
        new UnpromptedPattern(true).Trial(observe);
        new UnpromptedPattern(false).Trial(observe);
        Console.WriteLine("PASS unprompted model offline");
        return 0;
    }
}
