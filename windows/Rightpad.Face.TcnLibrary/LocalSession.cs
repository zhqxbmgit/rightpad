using System.Diagnostics;
using System.Windows;
using Rightpad.Face.Binocular;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.TcnLibrary;

// The host supplies only synchronously borrowed, already aligned pairs from
// its approved source. The source must drain and release before returning.
// Construct, present and dispose on the same STA thread, one purpose per process.
public sealed class LocalSession : IDisposable
{
    public delegate void Deliver(long capture,long arrivalUs,long source,int slot,
        ReadOnlySpan<float> pair,bool reliable);
    public delegate Task Source(Deliver deliver,CancellationToken stop);
    public readonly record struct Summary(int Left,int Right,int Frames,int Losses,int Checked,int Matched);

    private readonly Host host;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Review review = new();
    private Task<bool>? teaching;
    private Trial? trained;
    private Window? panel;
    private bool disposed;

    private LocalSession(Use mode) => host = new Host(mode);
    public static LocalSession Training(bool offerSave) => new(offerSave ? Use.Train : Use.Memory);
    public static LocalSession Current() => new(Use.Lamps);
    public static LocalSession Management() => new(Use.Manage);
    public const int LeadMs = Prompt.LeadMs, ActionMs = Prompt.ActionMs, RestMs = Prompt.RestMs;
    public static IReadOnlyList<string> Prompts { get; } =
        Array.AsReadOnly(Recorder.Plan.Select(p => p.Message).ToArray());

    public static long NowUs()
    {
#if TCN_FIXTURE
        return Checks.Clock();
#else
        // Same microseconds as r4 tickets, independent of the wall clock.
        long t=Stopwatch.GetTimestamp(), f=Stopwatch.Frequency;
        return checked(t/f*1_000_000 + t%f*1_000_000/f);
#endif
    }

    // Start after preview confirmation and countdown. Only the first two
    // rounds can reach the trainer. A third, held-out round is checked locally.
    public Task<bool> LearnAsync(long beginUs,Source demonstrations,CancellationToken stop)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        ArgumentNullException.ThrowIfNull(demonstrations);
        if (host.Purpose is not (Use.Train or Use.Memory) || teaching != null || beginUs<0)
            throw new InvalidOperationException("Not a fresh training session");
        return teaching=Task.Run(async () =>
        {
            using var cancel=CancellationTokenSource.CreateLinkedTokenSource(stop,lifetime.Token);
            var token=cancel.Token;
            token.ThrowIfCancellationRequested();
            using var recorder=new Recorder(beginUs);
            await demonstrations((n,t,s,slot,pair,reliable)=>
            {
                token.ThrowIfCancellationRequested();
                recorder.Add(new Ticket(1,n,t,s,slot),NowUs(),reliable ? pair : default);
            },token);
            token.ThrowIfCancellationRequested();
            using var examples=recorder.Seal();
            var product=await Teach.Run(examples,review,token);
            if (token.IsCancellationRequested || !examples.Empty || !recorder.Empty)
            {
                product?.Dispose();
                token.ThrowIfCancellationRequested();
                throw new InvalidDataException("Examples not cleared");
            }
            trained=product;
            return trained!=null;
        });
    }

    public string? Insufficient => teaching is { IsCompletedSuccessfully:true, Result:false } ? review.Insight: null;

    internal static Trial.Stream Adapt(Source source) => (session,stop) =>
        source((n,t,s,nSlot,pair,reliable)=>session.Feed(new Ticket(1,n,t,s,nSlot),pair,reliable),stop);

    // Construct the panel without starting the source. No stream is accepted
    // in management mode. Loading a missing or damaged version stops here.
    public Window Panel(Source? lights=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if (panel != null) throw new InvalidOperationException("Panel already used");
        if (host.Purpose==Use.Manage && lights==null)
        {
#if TCN_FIXTURE
            return panel=host.Manage(()=>Checks.Clock()/1000);
#else
            return panel=host.Manage();
#endif
        }
        ArgumentNullException.ThrowIfNull(lights);
        if (host.Purpose==Use.Lamps) return panel=host.OpenCurrent(Adapt(lights));
        if (teaching?.IsCompletedSuccessfully!=true || trained==null) throw new InvalidOperationException();
        return panel=new FitWindow(trained,Adapt(lights));
    }

    public Summary? Shared => panel is FitWindow { Ended:true, Empty:true, Shared:{} s } ?
        new Summary(s.Left,s.Right,s.Frames,s.Losses,s.Checked,s.Matched) : null;

#if TCN_FIXTURE
    internal Trial FixtureTrial => trained ?? throw new InvalidOperationException();
    internal Review FixtureReview => review;
#endif
    public void Dispose()
    {
        if (disposed) return;
        disposed=true;
        try
        {
            lifetime.Cancel();
            try { teaching?.GetAwaiter().GetResult(); } catch { }
            if (panel is FitWindow w) w.Release();
            trained?.Dispose();
        }
        finally { lifetime.Dispose(); host.Dispose(); }
    }
}
