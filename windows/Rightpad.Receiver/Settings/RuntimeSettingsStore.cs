namespace Rightpad.Receiver;

internal sealed class RuntimeSettingsStore
{
    private RuntimeSettings current;
    private readonly object motionGate = new();
    private SmoothBrakeConfiguration requestedSmooth;
    public event Action? SmoothBrakePublished;
    public (MotionProfile Profile, SmoothBrakeConfiguration Smooth) RequestedMotion
    {
        get { lock (motionGate) return (TouchModes.Profile(current.TouchMode), requestedSmooth); }
    }
    private Cz1Parameters requestedCz1;
    // Process-local only: defaults to 250 Hz on each Receiver launch and is never written to settings.json.
    private int requestedCz1Cadence = (int)Cz1Cadences.Default;
    public Cz1Parameters RequestedCz1 => Volatile.Read(ref requestedCz1);
    public Cz1Cadence RequestedCz1Cadence => (Cz1Cadence)Volatile.Read(ref requestedCz1Cadence);
    public event Action? Cz1Published;
    public event Action? Cz1CadencePublished;
    public LiveSensitivity Sensitivity { get; }
    public event Action? Published;
    public RuntimeSettingsStore(RuntimeSettings? initial = null)
    {
        current = initial ?? RuntimeSettings.Default;
        current.ValidateCore();
        requestedSmooth = new(current.SmoothBrake, Cz1Cadences.Default);
        requestedCz1 = current.Cz1;
        Sensitivity = new(current.SensitivityX, current.SensitivityY);
        Sensitivity.Publish(current);
    }
    public RuntimeSettings Current => Volatile.Read(ref current);
    public void Publish(RuntimeSettings settings, bool commitSmoothBrake = false)
    {
        settings.ValidateCore();
        RuntimeSettings previous;
        lock (motionGate)
        {
            previous = current;
            // Explicitly saving the old permanent value also ends a temporary
            // override. A mode or sensitivity save must leave that override alone.
            if (commitSmoothBrake || previous.SmoothBrake != settings.SmoothBrake)
                requestedSmooth = requestedSmooth with { Parameters = settings.SmoothBrake };
            Volatile.Write(ref current, settings);
            Sensitivity.Publish(settings);
        }
        // An unrelated Save must not undo a memory-only C Apply.
        if (previous.Cz1 != settings.Cz1) ApplyCz1(settings.Cz1);
        Published?.Invoke();
    }
    public void ApplySmoothBrake(SmoothBrakeParameters parameters)
    {
        parameters.Validate();
        lock (motionGate) requestedSmooth = requestedSmooth with { Parameters = parameters };
        SmoothBrakePublished?.Invoke();
    }
    public void RequestSmoothBrakeCadence(Cz1Cadence cadence)
    {
        if (!Cz1Cadences.IsValid(cadence)) throw new ArgumentOutOfRangeException(nameof(cadence));
        lock (motionGate) requestedSmooth = requestedSmooth with { Cadence = cadence };
        SmoothBrakePublished?.Invoke();
    }
    public void ApplyCz1(Cz1Parameters parameters)
    {
        parameters.Validate();
        Interlocked.Exchange(ref requestedCz1, parameters);
        Cz1Published?.Invoke();
    }
    public void RequestCz1Cadence(Cz1Cadence cadence)
    {
        Cz1Cadences.Validate(cadence);
        Interlocked.Exchange(ref requestedCz1Cadence, (int)cadence);
        Cz1CadencePublished?.Invoke();
    }
}
