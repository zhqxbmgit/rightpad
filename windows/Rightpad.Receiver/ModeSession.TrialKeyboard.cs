#if FACE_OUTPUT_CHECK
namespace Rightpad.Receiver;

// ReceiverRuntime's one-shot keyboard route. Both phone and face writes use
// this ModeSession's one device, generation, and pessimistic owner table.
internal sealed partial class ModeSession
{
    internal bool TrialOnly { get; init; }
    internal bool PhonesOnly { get; init; }
    private volatile bool keyboardUnconfirmed;
    internal bool KeyboardUnconfirmed { get=>keyboardUnconfirmed; set=>keyboardUnconfirmed=value; }
    private volatile bool awaitingReceipt;
    internal void SettleTrial(bool confirmed)
    {
        if (!confirmed) KeyboardUnconfirmed=true;
        awaitingReceipt=false;
    }
    private readonly object trialWriter = new();
    private readonly HashSet<ModeKey> pendingUps = [];
    private TaskCompletionSource? pendingIo;
    private bool TrialBusy => pendingIo != null;
    private bool attempted, issued, faulted;
    private ModeKey? trialKey;
    private RuntimeSettings? phoneSnapshot;
    private Action? beginTap;
    private Func<bool,bool>? beforeTrialWrite;
    private static bool IsModifier(ModeKey key) => key.VirtualKey is 0x5B or 0x5C or >=0xA0 and <=0xA5;
    private bool PhoneModifierHeld => keyboardOwners.Keys.Any(IsModifier);
    internal Task TrialIdle => Volatile.Read(ref pendingIo)?.Task ?? Task.CompletedTask;

    // The receiver must be running and the local policy must already have
    // checked bindings. No press permission is issued by preparation.
    internal Task<bool> PrepareTrialKeyboard(ModeKey key, RuntimeSettings snapshot, CancellationToken cancel)
    {
        lock (gate)
        {
            if (!TrialOnly || PhonesOnly || attempted || stopped || TrialBusy || KeyboardUnconfirmed || PhoneModifierHeld ||
                key is not { Kind: ModeBindingKind.Keyboard, Id: [>= 'A' and <= 'Z'] } ||
                key.VirtualKey!=key.Id[0] || key.ScanCode!=0 ||
                !ReferenceEquals(snapshot, settings.Current) || cancel.IsCancellationRequested)
                return Task.FromResult(false);
            attempted = true;
            if (keyboard != null)
            {
                trialKey = key;
                phoneSnapshot = snapshot;
                return Task.FromResult(true);
            }
            pendingIo = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        // Serialize opening with ordinary DOWN, but never hold the Mode gate
        // while the device is being created. A cancelled result is not installed.
        return Task.Factory.StartNew(() =>
        {
            IModeKeyboard? candidate = null;
            try
            {
                candidate = keyboardFactory() ?? throw new IOException("键盘未准备好");
                lock (gate)
                {
                    if (stopped || cancel.IsCancellationRequested || !ReferenceEquals(snapshot, settings.Current))
                        return false;
                    keyboard = candidate;
                    candidate = null;
                    trialKey = key;
                    phoneSnapshot = snapshot;
                    return true;
                }
            }
            finally
            {
                try { candidate?.Dispose(); }
                finally { FinishTrialIo(); }
            }
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    internal bool BindTrial(ModeKey key, RuntimeSettings snapshot, Action issue,Func<bool,bool> beforeWrite)
    {
        lock (gate)
        {
            if (PhonesOnly || stopped || faulted || TrialBusy || issued || beginTap != null || PhoneModifierHeld ||
                key != trialKey || keyboard == null || !ReferenceEquals(snapshot, phoneSnapshot) ||
                !ReferenceEquals(snapshot, settings.Current) || keyboardOwners.ContainsKey(key)) return false;
            beginTap = issue;
            beforeTrialWrite = beforeWrite;
            return true;
        }
    }

    // Only an endpoint writer or a release worker may wait on trialWriter.
    // Phone threads take just gate. Never run a device callback under gate.
    private bool WriteTrialKey(ModeKey key, bool down, int expected, Func<bool> current)
    {
        lock (trialWriter)
        {
            // Window and desktop checks may cross into user32. Never do
            // those reads under the phone contact lock.
            if (down && !current()) return false;
            IModeKeyboard device;
            lock (gate)
            {
                if (expected != keyboardGeneration || keyboard == null || key != trialKey ||
                    stopped || TrialBusy || PhonesOnly) return false;
                var owners = keyboardOwners.GetValueOrDefault(key);
                if (!down)
                {
                    if (!owners.HasFlag(KeyboardOwner.Facial)) return true;
                    if (owners != KeyboardOwner.Facial)
                    {
                        keyboardOwners[key] = owners & ~KeyboardOwner.Facial;
                        return true;
                    }
                }
                else
                {
                    if (issued || faulted || PhoneModifierHeld || KeyboardUnconfirmed ||
                        owners != KeyboardOwner.None || beginTap == null ||
                        faceStop?.Reason != FaceStopReason.None || !ReferenceEquals(settings.Current, phoneSnapshot))
                        return false;
                    issued = true;
                    beginTap(); // Arms the one-shot clock BEFORE the first possibly effective write.
                    keyboardOwners[key] = KeyboardOwner.Facial;
                }
                device = keyboard;
                pendingIo = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            bool submitted = false;
            try
            {
                // Recheck after leaving the Mode gate. A pre-emption during
                // timer setup must not leave a valid-looking delayed DOWN.
                if (down && (!ReferenceEquals(settings.Current, phoneSnapshot) || !current())) return false;
                if (!beforeTrialWrite!(down) && down) return false;
                if (down) awaitingReceipt=true;
                if (down && (!ReferenceEquals(settings.Current, phoneSnapshot) || !current())) return false;
                submitted = true;
                device.Set(key, down);
                if (!down) lock (gate) keyboardOwners.Remove(key);
                return true;
            }
            catch
            {
                if (submitted) lock (gate) faulted = KeyboardUnconfirmed = true;
                throw; // Keep the owner on either ambiguous edge. Retry UP only.
            }
            finally
            {
                if (!submitted) lock (gate) keyboardOwners.Remove(key);
                FinishTrialIo();
            }
        }
    }

    private void FinishTrialIo()
    {
        while (true)
        {
            ModeKey release;
            lock (gate)
            {
                if (pendingUps.Count == 0)
                {
                    var done = pendingIo!;
                    try { if (stopped) DisposeKeyboard(); }
                    finally
                    {
                        done.TrySetResult();
                        Volatile.Write(ref pendingIo,null);
                    }
                    return;
                }
                release = pendingUps.First();
                pendingUps.Remove(release);
            }
            try { keyboard!.Set(release, false); }
            catch
            {
                lock (gate)
                {
                    faulted = true;
                    KeyboardUnconfirmed = true;
                    faceStop?.Stop(FaceStopReason.OutputFault);
                    error = "手机键盘释放未确认";
                    // Keep it in the final cleanup set even if the phone has already let go.
                    keyboardOwners[release] = KeyboardOwner.None;
                }
            }
        }
    }
}
#endif
