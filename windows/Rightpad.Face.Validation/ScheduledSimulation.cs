using System;
using System.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Drives the same artificial observations as the manual harness, using elapsed local time.
// Never call the UI or user code under the lock. A wakeup only rechecks live deadlines.
internal sealed class ScheduledSimulation : IDisposable
{
    private readonly object gate = new();
    private readonly ExampleSession session;
    private readonly TimeProvider clock = TimeProvider.System;
    private readonly long origin;
    private readonly ITimer timer;
    private bool disposed;

    internal ScheduledSimulation(ExampleLimits limits, FacePlan plan)
    {
        session = new(limits, plan);
        origin = clock.GetTimestamp();
        timer = clock.CreateTimer(Wake, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        lock (gate) Schedule();
    }

    internal TimeSpan Elapsed => clock.GetElapsedTime(origin);

    // Reading a snapshot never advances the clock. Expiry must work without a reader.
    internal (ExampleVersion Version, bool Active, bool Held, ExampleFault Fault, TimeSpan Now, TimeSpan? Next,
        SimulationMode Mode, bool Confirmed, int Conflicts) Snapshot
    {
        get
        {
            lock (gate) return (session.Version, session.Active, session.IsHeld, session.Fault,
                session.Now, session.NextDeadline, session.Mode, session.Confirmed, session.Conflicts);
        }
    }

    private void Schedule()
    {
        var wait = session.NextDeadline is { } due
            ? TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling((due - Elapsed).TotalMilliseconds), 1, int.MaxValue))
            : Timeout.InfiniteTimeSpan;
        timer.Change(wait, Timeout.InfiniteTimeSpan);
    }

    private void Wake(object? state)
    {
        lock (gate)
        {
            if (disposed) return;
            session.AdvanceTo(Elapsed);
            Schedule();
        }
    }

    private T Apply<T>(Func<ExampleSession, T> command)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            session.AdvanceTo(Elapsed);
            var result = command(session);
            Schedule();
            return result;
        }
    }

    internal bool Heartbeat(ExampleVersion version, TimeSpan at) => Apply(s => s.Heartbeat(version, at));
    internal bool Capture(ExampleFrame frame) => Apply(s => s.Capture(frame));
    internal HoldChange Observe(ExampleObservation observation) => Apply(s => s.Observe(observation));
    internal bool Confirm(ExampleFrame frame) => Apply(s => s.ConfirmExample(frame));
    internal HoldChange ReleaseAll(ExampleVersion version) => Apply(s => s.ReleaseAll(version));
    internal HoldChange Pause(ExampleVersion version) => Apply(s => s.Pause(version));
    internal HoldChange Resume(ExampleVersion version) => Apply(s => s.Resume(version));
    internal HoldChange Reconfigure(ExampleVersion version, bool captureChanged, FacePlan plan) =>
        Apply(s => s.Reconfigure(version, captureChanged, plan));
    internal HoldChange BeginCalibration(ExampleVersion version) => Apply(s => s.BeginCalibration(version));
    internal HoldChange FinishCalibration(ExampleVersion version) => Apply(s => s.FinishCalibration(version));
    internal HoldChange Fail(ExampleVersion version, ExampleFault reason) => Apply(s => s.Fail(version, reason));

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            session.End(session.Version);
            timer.Dispose();
        }
    }
}
