using System.Diagnostics;
using System.IO.Pipes;
using Rightpad.Face.Core;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

public enum Fixture
{
    Normal, Split, NoConnect, NotReady, Hang, SlowClose, Exit, Disconnect, NoHeartbeat,
    NoCapture, NoInference, Frequency, Origin, Version, Nonce, Pid, Capability, Partial,
    Future, Replay, WrongFrame, WrongStamp, Delayed, BadAck, NoAck, OldStamp, StopDuringReset, HangAfterBye,
    ResultReplay, BeforeDispatch, UnknownKind
}

public readonly record struct WorkerState(bool Active, bool Ready, bool Observing, ExampleFault Fault, long Generation,
    long Acknowledged, long Captures, long Results, long Drained, long Heartbeats, long Replaced);
public sealed record WorkerExit(uint Pid, int Code, bool Forced, bool Closing, bool Acknowledged,
    ExampleFault Fault, string? Detail, double ClockRoundTripMs);

public sealed class WorkerManager
{
    private readonly object gate = new();
    private WorkerRun? current;

    // A failed cleanup is not permission to overlap a second child.
    public WorkerRun StartFixture(string directory, Fixture mode, ExampleLimits limits, TimeSpan shutdown)
        => Start(directory, mode, limits, shutdown, null);

    public WorkerRun StartSynthetic(string directory, SyntheticProbe probe, ExampleLimits limits, TimeSpan shutdown)
        => Start(directory, Fixture.Normal, limits, shutdown, probe ?? throw new ArgumentNullException(nameof(probe)));

    public WorkerRun StartObservation(string directory, ObservationCase scenario, string work,
        ExampleLimits limits, TimeSpan shutdown) =>
        Start(directory, Fixture.Normal, limits, shutdown, new SyntheticProbe(scenario,work));

    public WorkerRun StartVectors(string directory, VectorCase scenario, FacePlan plan, SignalProfile signals,
        ExampleLimits limits, TimeSpan shutdown, bool requireReconfirmation = false) =>
        Start(directory, Fixture.Normal, limits, shutdown, null,
            new(scenario, plan, signals, RequireReconfirmation: requireReconfirmation));

    public WorkerRun StartPreview(string directory, VectorCase scenario, PreviewCase preview, FacePlan plan,
        SignalProfile signals, ExampleLimits limits, TimeSpan shutdown, PreviewOptions? initial = null,
        bool requireReconfirmation = false) =>
        Start(directory, Fixture.Normal, limits, shutdown, null,
            new(scenario, plan, signals, preview, initial, requireReconfirmation));

    private WorkerRun Start(string directory, Fixture mode, ExampleLimits limits, TimeSpan shutdown, SyntheticProbe? probe,
        VectorSource? vectors = null)
    {
        lock (gate)
        {
            if (current != null && !current.Completion.IsCompletedSuccessfully)
                throw new InvalidOperationException("Previous worker has not been reaped");
            return current = new WorkerRun(directory, mode, limits, shutdown, probe, vectors);
        }
    }
}

public sealed partial class WorkerRun : IAsyncDisposable
{
    private readonly object gate = new();
    private readonly StreamSession stream;
    private readonly StreamClock clock = new(Stopwatch.GetTimestamp(), Stopwatch.Frequency);
    private readonly Guid run = Guid.NewGuid();
    private readonly NamedPipeServerStream pipe;
    private readonly OwnedChild child;
    private readonly TimeSpan shutdown;
    private readonly SyntheticProbe? probe;
    private bool ObservationOnly => probe?.Observation != null;
    private ushort ProtocolVersion => ObservationOnly ? (ushort)4 : vectors != null ? (ushort)3 :
        probe == null ? (ushort)1 : (ushort)2;
    private readonly CancellationTokenSource abort = new();
    private readonly SemaphoreSlim wake = new(0);
    private long acknowledged, captures, results, drained, beats, requestedAt, taken, latestTaken;
    private long resetQueued, generationStart, dispatchedAt;
    private bool closing, bye;
    private static readonly TimeSpan ResetLimit = TimeSpan.FromMilliseconds(350);
    private double roundTrip;
    private string? detail;
    private static readonly Scene Empty = new(0, 0, 0, false, default);

    internal WorkerRun(string folder, Fixture mode, ExampleLimits limits, TimeSpan shutdown, SyntheticProbe? probe,
        VectorSource? vectors)
    {
        if (!Enum.IsDefined(mode) || shutdown <= TimeSpan.Zero || shutdown > TimeSpan.FromSeconds(30))
            throw new ArgumentOutOfRangeException();
        this.shutdown = shutdown;
        this.probe = probe;
        probe?.Bind();
        this.vectors = vectors;
        if (vectors != null && (!Enum.IsDefined(vectors.Scenario) || probe != null ||
            (vectors.Preview is { } pc && !Enum.IsDefined(pc)) || vectors.Initial is { Valid:false } ||
            vectors.Signals?.Basis is not { Model: 1, Algorithm: 1, Source: 1, Width: 640, Height: 480, Fps: 50 }))
            throw new ArgumentException("Wrong numerical fixture or basis");
        stream = vectors == null ? new StreamSession(limits, limits.Age, FacePlan.Demo) :
            new StreamSession(limits, limits.Age, vectors.Plan, vectors.Signals, vectors.RequireReconfirmation);
        pipe = LocalWorker.Server(PipeName);
        try
        {
            if (vectors != null) deadline = new DeadlineWake(WakeDeadline);
            if (vectors?.Preview != null || ObservationOnly)
            {
                options = vectors?.Initial ?? new PreviewOptions();
                pictures = LocalWorker.Server(PictureName);
                pictureWake = new(0,1);
                for (int i = 0; i < 3; i++) spare.Push(new byte[PreviewStamp.Bytes]);
            }
            string role = vectors != null ? "Vector:" + vectors.Scenario : probe?.Case.ToString() ?? mode.ToString();
            if (ObservationOnly) role = "Observe:" + probe!.Observation + ":" + PictureName;
            else if (pictures != null) role += ":" + PictureName + ":" + vectors!.Preview;
            child = new OwnedChild(Path.Combine(folder, "python.exe"), probe?.Work ?? folder,
                "-I", "-B", "-S", Path.Combine(folder, probe == null ? "fixture.py" : "synthetic.py"), PipeName,
                Environment.ProcessId.ToString(), role);
        }
        catch { pictureWake?.Dispose(); pictures?.Dispose(); deadline?.Dispose(); pipe.Dispose(); throw; }
        Completion = Task.Run(Supervise);
    }

    public uint Pid => child.Pid;
    internal string PipeName { get; } = "rpadface-" + Guid.NewGuid().ToString("N");
    public Task<WorkerExit> Completion { get; }
    public WorkerState State
    {
        get
        {
            lock (gate)
                return new(stream.Active, stream.LastHeartbeat != null, stream.LastInference != null,
                    stream.Fault, stream.Version.Capture,
                    acknowledged, captures, results, drained, beats, stream.Replaced);
        }
    }

    private TimeSpan Elapsed(long stamp) =>
        clock.TryElapsed(stamp, clock.Frequency, out var elapsed) ? elapsed :
            throw new InvalidDataException("Clock mismatch");

    private void Advance()
    {
        if (!stream.Active) return;
        stream.AdvanceTo(Elapsed(Stopwatch.GetTimestamp()));
        if (!stream.Active) { DropPictures(); abort.Cancel(); }
        else if (resetQueued != 0 && Stopwatch.GetElapsedTime(resetQueued) >= ResetLimit)
        {
            detail = "Reset acknowledgement timeout";
            End(ExampleFault.IncompatibleProtocol);
        }
    }

    // Under gate. Always revoke locally before any asynchronous shutdown.
    private void End(ExampleFault fault)
    {
        if (!stream.Stop(stream.Version.Run, fault)) return;
        DropPictures();
        if (fault == ExampleFault.None && acknowledged > 0)
        {
            abort.CancelAfter(shutdown);
            wake.Release();
        }
        else abort.Cancel();
    }

    public void Stop()
    {
        lock (gate)
        {
            Advance();
            End(ExampleFault.None);
        }
    }

    public bool ResetCapture(long expectedGeneration)
    {
        lock (gate)
        {
            Advance();
            // A VIDEO graph owns tracking history. Start a new run for a new source.
            if (probe != null || vectors != null || !stream.Active || acknowledged == 0 || acknowledged != expectedGeneration ||
                stream.Version.Capture != expectedGeneration) return false;
            stream.Reconfigure(stream.Version, true, stream.Plan);
            resetQueued = Stopwatch.GetTimestamp();
            wake.Release();
            return true;
        }
    }

    private async Task Watch(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(10));
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                lock (gate)
                {
                    Advance();
                    if (!stream.Active) return;
                    if (child.Exited) End(ExampleFault.WorkerExited);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error)
        {
            lock (gate) { detail = error.Message; End(ExampleFault.ChannelLost); }
        }
    }

    private ValueTask Send(Packet packet) => pipe.WriteAsync(packet.Encode(run, ProtocolVersion), abort.Token);

    private async Task<Packet> Read()
    {
        var message = await Packet.ReadAsync(pipe, run, abort.Token, ProtocolVersion).ConfigureAwait(false);
        Require(message.At >= clock.Origin && message.At <= Stopwatch.GetTimestamp(), "Remote time");
        if (probe != null && message.Kind == Kind.Error)
        {
            lock (gate)
            {
                detail = $"Synthetic worker failure {message.Value}";
                End(message.Value == 1 ? ExampleFault.InvalidModel : ExampleFault.IncompatibleProtocol);
            }
            throw new InvalidDataException(detail);
        }
        return message;
    }

    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidDataException(reason);
    }

    private async Task Connect()
    {
        await pipe.WaitForConnectionAsync(abort.Token).ConfigureAwait(false);
        Require(LocalWorker.Matches(pipe, child), "Unexpected pipe client");
        long sent = Stopwatch.GetTimestamp();
        await Send(new(Kind.Hello, Environment.ProcessId, sent, clock.Frequency, 1));
        var peer = await Read();
        roundTrip = Stopwatch.GetElapsedTime(sent).TotalMilliseconds;
        Require(peer.Kind == Kind.Peer && peer.Generation == 1 && peer.Sequence == child.Pid &&
            peer.Value == clock.Frequency && peer.At >= sent, "Handshake or QPC mismatch");
        if (probe != null) await Send(new(Kind.Origin, 0, clock.Origin, probe.Capability, 1));
        var ready = await Read();
        Require(ready.Kind == Kind.Ready && ready.Generation == 1 && ready.Sequence == 0 &&
            ready.Value == (vectors != null ? 4 : probe?.Capability ?? 1) && ready.At >= peer.At, "Worker capability");
        lock (gate)
        {
            Advance();
            if (!stream.Active) return;
            Require(stream.Ready(stream.Version, Elapsed(ready.At)), "Stale readiness");
            acknowledged = 1;
            generationStart = ready.At;
            Schedule();
        }
    }

    private Packet? Accept(Packet packet, long received)
    {
        Advance();
        if (!stream.Active) return null;
        var version = stream.Version;
        var at = Elapsed(packet.At);
        if (probe != null && packet.Kind is Kind.Timing or Kind.Proof)
        {
            probe.Verify(packet);
            return null;
        }
        if (packet.Kind == Kind.Ack)
        {
            Require(acknowledged < version.Capture && requestedAt != 0 && packet.At >= requestedAt &&
                packet.Generation == version.Capture && packet.Sequence == version.Capture &&
                packet.Value == 0, "Stale reset acknowledgement");
            acknowledged = version.Capture;
            generationStart = packet.At;
            resetQueued = requestedAt = 0;
            return null;
        }

        if (packet.Kind == (ObservationOnly ? Kind.ObservationResult : vectors == null ? Kind.Empty : Kind.SingleResult))
        {
            // The exact dispatch owns its version, even across an acknowledged reset.
            var job = stream.Running ?? throw new InvalidDataException("Unsolicited result");
            Require(packet.Generation == job.Frame.Version.Capture && packet.Sequence == job.Frame.Number &&
                packet.Value == taken && packet.At >= dispatchedAt && at >= job.Started, "Wrong inference ticket");
            probe?.ValidateCompletion(packet);
            // V4 never feeds single-person evidence into a simulation. The
            // clock-only stream has no evaluator and sees no claimable target.
            if (ObservationOnly)
                Require(probe!.Observation == ObservationCase.Constructed ||
                    packet.Face!.Value.State == Sight.Absent, "Unexpected face in synthetic model probe");
            var outcome = vectors == null ? stream.Complete(job, at, Elapsed(received), Empty) :
                stream.CompleteSingle(job, at, Elapsed(received), packet.Face!.Value);
            if (job.Frame.Version != version && outcome is Admission.Ignored or Admission.TargetLost) drained++;
            else
            {
                Require(outcome == Admission.Observed || (vectors != null &&
                    outcome is Admission.Applied or Admission.Obscured or Admission.TargetLost), "Invalid observation");
                probe?.Record(packet, received, stream.Now, clock);
                if (ObservationOnly) Observe(job.Frame,packet.Face!.Value,at,Elapsed(received));
                results++;
                resultTaken = taken;
                if (!ObservationOnly && results == probe?.Limit)
                {
                    End(ExampleFault.None);
                    return null;
                }
            }
        }
        else
        {
            Require(packet.Generation == acknowledged &&
                (probe != null && packet.Kind == Kind.Frame ? packet.Value is >= 0 and <= uint.MaxValue : packet.Value == 0) &&
                packet.Kind is Kind.Beat or Kind.Frame, "Unexpected message");
            // Already queued before reset. Never relabel or renew health.
            if (acknowledged != version.Capture) return null;
            Require(packet.At >= generationStart, "Before generation acknowledgement");
            if (vectors != null && stream.BehindDecision(at)) return null;
            if (packet.Kind == Kind.Beat)
            {
                Require(packet.Sequence > beats && stream.Heartbeat(version, at), "Heartbeat order");
                beats = packet.Sequence;
                return new(Kind.Pulse, beats, Stopwatch.GetTimestamp(), 0, acknowledged);
            }
            Require(stream.Capture(new(version, packet.Sequence, at)), "Capture order or age");
            captures++;
            latestTaken = packet.At;
            probe?.Offer(packet);
        }

        if (acknowledged == version.Capture && stream.StartLatest() is { } next)
        {
            taken = latestTaken;
            dispatchedAt = Stopwatch.GetTimestamp();
            probe?.Dispatch(next, taken, dispatchedAt);
            return new(Kind.Evaluate, next.Frame.Number, dispatchedAt, taken, version.Capture);
        }
        if (probe != null && packet.Kind == Kind.Frame)
            return new(Kind.Waiting, packet.Sequence, Stopwatch.GetTimestamp(), packet.At, packet.Generation);
        return null;
    }

    private async Task Pump()
    {
        await Connect();
        abort.Token.ThrowIfCancellationRequested();
        var read = Read();
        var command = wake.WaitAsync(abort.Token);
        bool stopping = false;
        try
        {
            while (true)
            {
                abort.Token.ThrowIfCancellationRequested();
                if (!stopping)
                {
                    await Task.WhenAny(command, read);
                    if (command.IsCompleted)
                    {
                        await command;
                        Packet control;
                        lock (gate)
                        {
                            stopping = !stream.Active;
                            var generation = stream.Version.Capture;
                            requestedAt = Stopwatch.GetTimestamp();
                            control = new(stopping ? Kind.Stop : Kind.Reset, generation, requestedAt, 0, generation);
                        }
                        await Send(control);
                        command = wake.WaitAsync(abort.Token);
                        continue;
                    }
                }

                var packet = await read;
                var received = Stopwatch.GetTimestamp();
                if (stopping)
                {
                    if (packet.Kind is Kind.Closing or Kind.Bye)
                    {
                        Require(packet.Sequence == stream.Version.Capture && packet.Generation == packet.Sequence &&
                            packet.Value == 0 && packet.At >= requestedAt, "Stop acknowledgement");
                        Require((packet.Kind == Kind.Bye) == closing, "Stop order");
                        if (closing)
                        {
                            bye = true;
                            return;
                        }
                        closing = true;
                    }
                }
                else
                {
                    Packet? next;
                    lock (gate)
                    {
                        next = Accept(packet, received);
                        if (ObservationOnly ? packet.Kind == Kind.ObservationResult :
                            packet.Kind is Kind.Frame or Kind.SingleResult) SignalPreview();
                        Schedule();
                    }
                    if (next.HasValue) await Send(next.Value);
                }
                read = Read();
            }
        }
        finally
        {
            // Keep at most one outstanding read. Observe a pending read even on send failure.
            if (!read.IsCompleted) abort.Cancel();
            try { await read; } catch (Exception) { /* original failure is handled by the supervisor */ }
        }
    }

    private async Task<WorkerExit> Supervise()
    {
        using var watchStop = new CancellationTokenSource();
        var watch = Watch(watchStop.Token);
        var preview = pictures == null ? Task.CompletedTask : PumpPreview(watchStop.Token);
        try
        {
            try { await Pump(); }
            catch (OperationCanceledException) when (abort.IsCancellationRequested) { }
            catch (Exception error)
            {
                lock (gate)
                {
                    detail = error.Message;
                    End(error is InvalidDataException ? ExampleFault.IncompatibleProtocol :
                        child.Exited ? ExampleFault.WorkerExited : ExampleFault.ChannelLost);
                }
            }
            lock (gate) End(ExampleFault.ChannelLost);
            watchStop.Cancel();
            await watch;
            pipe.Dispose();

            // A slow close may spend only the remaining grace period. No UI or lock waits.
            while (!child.Exited && !abort.IsCancellationRequested)
                await Task.Delay(5);
            bool forced = !child.Exited;
            child.CloseJob();
            long since = Stopwatch.GetTimestamp();
            while (!child.Exited)
            {
                if (Stopwatch.GetElapsedTime(since).TotalSeconds >= 3)
                    throw new TimeoutException("Worker exit not verified");
                await Task.Delay(5);
            }
            return new(child.Pid, child.ExitCode, forced, closing, bye, stream.Fault, detail, roundTrip);
        }
        finally
        {
            watchStop.Cancel();
            await watch;
            lock (gate) End(ExampleFault.ChannelLost);
            abort.Cancel();
            pipe.Dispose();
            await preview;
            pictures?.Dispose();
            pictureWake?.Dispose();
            deadline?.Dispose();
            child.Dispose();
            wake.Dispose();
            abort.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        await Completion.ConfigureAwait(false);
    }
}
