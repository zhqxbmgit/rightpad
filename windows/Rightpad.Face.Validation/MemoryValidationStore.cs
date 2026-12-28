namespace Rightpad.Face.Validation;

internal sealed record StoredTrial(int Schema, long Revision, TrialSettings Settings, CalibrationSet Calibration)
{
    internal const int CurrentSchema = 1;
    internal static readonly StoredTrial Empty = new(CurrentSchema, 0, TrialSettings.Empty, new());

    internal string? Problem => Schema != CurrentSchema ? nameof(Schema) :
        Revision < 0 || Revision == long.MaxValue ? nameof(Revision) :
        Settings == null ? nameof(Settings) : Calibration == null ? nameof(Calibration) : Settings.InvalidField;
}

internal enum SaveResult { Started, Saved, Unchanged, Busy, Conflict, Invalid, NoSpace, Interrupted, Failed, Stale }
internal enum WriteFault { None, Occupied, NoSpace, Interrupted, Failed }

// T05's entire storage boundary. Sharing this object emulates reopening a validation
// window. The only publication point is the replacement of one immutable record.
internal sealed class MemoryValidationStore
{
    private readonly object gate = new();
    private StoredTrial current;
    private PendingSave? writer;
    internal StoredTrial LastGood { get; }

    internal MemoryValidationStore(StoredTrial? current = null, StoredTrial? lastGood = null)
    {
        this.current = current ?? StoredTrial.Empty;
        LastGood = lastGood is { Problem: null } ? lastGood : StoredTrial.Empty;
    }

    internal StoredTrial Read() { lock (gate) return current; }

    internal SaveResult Stage(StoredTrial expected, PendingSave request)
    {
        lock (gate)
        {
            if (writer != null) return SaveResult.Busy;
            if (!ReferenceEquals(expected, current)) return SaveResult.Conflict;
            if (current.Problem != null || request.Image.Problem != null ||
                request.Image.Revision != current.Revision + 1) return SaveResult.Invalid;
            writer = request;
            return SaveResult.Started;
        }
    }

    internal SaveResult Finish(PendingSave request, WriteFault fault, System.Func<bool>? acceptCalibration = null)
    {
        lock (gate)
        {
            if (!ReferenceEquals(writer, request)) return SaveResult.Stale;
            writer = null;
            // Admit inside the publication lock. A session never calls back into
            // storage, and no store wait or I/O is performed under its timer lock.
            if (request.Purpose == SavePurpose.Calibration && acceptCalibration?.Invoke() != true)
                return SaveResult.Stale;
            switch (fault)
            {
                case WriteFault.None:
                    current = request.Image;
                    return SaveResult.Saved;
                case WriteFault.Occupied: return SaveResult.Busy;
                case WriteFault.NoSpace: return SaveResult.NoSpace;
                case WriteFault.Interrupted: return SaveResult.Interrupted;
                default: return SaveResult.Failed;
            }
        }
    }
}

internal enum SavePurpose { Settings, Calibration, Exit }
internal sealed record PendingSave(StoredTrial Image, SavePurpose Purpose, long DraftRevision);
