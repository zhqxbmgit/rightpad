using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal sealed partial class SimulatedDesk
{
    // Borrow the actual receiver's ModeSession. The restricted runtime
    // route accepts a single keyboard tap only. Never make a shadow Mode
    // session or synthesize a phone presence on behalf of that receiver.
    internal SimulatedDesk(ModeSession running)
    {
        if (!running.TrialOnly || running.PhonesOnly) throw new InvalidOperationException("No trial on recovery");
        Mode = running;
        Buttons = new(this);
    }

    // Endpoint retirement and out-of-band device cleanup may finish in
    // either order. Reserve this desk until both have joined. Even a caller
    // holding an old connection ID cannot obtain a second endpoint.
    private readonly object ownerLock = new();
    private Guid protectedRun;
    private bool issued;
    internal bool ReserveDesk(Guid run)
    {
        lock (ownerLock)
        {
            if (run == Guid.Empty || protectedRun != Guid.Empty || Volatile.Read(ref linked)!=0) return false;
            protectedRun = run;
            issued = false;
            return true;
        }
    }

    internal void AcquireFor(Guid run)
    {
        lock (ownerLock)
        {
            if (protectedRun!=Guid.Empty && (run!=protectedRun || issued))
                throw new InvalidOperationException("Prior protection has not retired");
            Acquire();
            issued = true;
        }
    }

    internal void FinishProtection(Guid run,bool clean)
    {
        lock (ownerLock)
        {
            if (protectedRun != run) throw new InvalidOperationException("Wrong protected desk");
            WithdrawPad = null;
            if (!clean) Retire(true);
            protectedRun = Guid.Empty;
        }
    }

    // Faults before a write and ambiguous faults after a write exercise different
    // recovery paths. Only the memory test device has these injection points.
    private int failedBefore;
    internal readonly List<XboxGamepadState> PadHistory = [];
    internal Action<GamepadSource>? BeforeGate { get; set; }
    internal Action<GamepadSource>? AfterPadWrite { get; set; }
    internal Action<string,bool>? AfterEdge { get; set; }
    internal Action<int,int>? AfterMove { get; set; }
    internal Func<bool>? WithdrawPad { get; set; }
    private XboxGamepadState MergeCurrent(GamepadSource source,XboxGamepadState state,short? axis)
    {
        // A phone may win the device lock ahead of cleanup after a jam.
        // Never let its new report carry the withdrawn facial contribution.
        if (source != GamepadSource.Facial && WithdrawPad?.Invoke() == true)
            pad.Update(GamepadSource.Facial,default);
        return pad.Update(source,state,axis);
    }
    internal void FailBefore(int count) => failedBefore = count;
    private void BeforeSubmission()
    {
        if (failedBefore <= 0) return;
        failedBefore--;
        throw new IOException("Simulated failure before write");
    }
}

internal sealed partial class FaceEndpoint
{
    // A synchronous write may still own the endpoint. Do not tie a pool
    // callback to that device. Its writer settles on return, and GuardedFace
    // has its own independent clock and monitor thread.
    private void Wake()
    {
        if (Permit == null) { Tick(); return; }
        if (!Monitor.TryEnter(gate)) return;
        try { Tick(); } finally { Monitor.Exit(gate); }
    }

    // Evaluated again under the KEYBOARD, MOUSE or PAD gate, including commands
    // that had already passed packet validation when the stop signal arrived.
    internal Func<long,bool>? Permit { private get; init; }
    private sealed class RevokedBeforeWrite : Exception;
    private bool Permitted(long at)
    {
        if (Permit == null) return !retiring;
        // A stop during contention is known to precede submission. It requires
        // cleanup of prior contributions but is not an unknown device result.
        if (retiring || !Permit(at)) throw new RevokedBeforeWrite();
        return true;
    }

    internal void RetireInput() => retiring = true;

    // Stop() already made the immediate attempts. Retry only this generation's
    // face owners, never the entire HID or shared pad. A failed keyboard UP is
    // still listed in keyboardOwners. A failed mouse UP retains its device bit.
    // An uncertain pad needs a fresh merge even if its source was already reset.
    internal bool FinishReleases()
    {
        Dispose();
        lock (gate)
        {
            if (state != LinkState.OutputUnknown) return true;
            if (routes == null) return false;
            bool ok = true, pad = false;
            for (int i = 0; i < 2; i++)
            {
                if (routes[i] is not {} rule) continue;
                var key = KeyMap.Get(rule.Key);
                if (key.Kind == ModeBindingKind.Gamepad) pad = true;
                else ok &= Retry(() => Write(key, false));
            }
            if (pad) ok &= Retry(() => desk.Pad(GamepadSource.Facial, default));
            // Never clear the desk's quarantine after a write with unknown outcome.
            return ok;
        }

        static bool Retry(Action release)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try { release(); return true; }
                catch { /* No implicit DOWN and no full-device reset. */ }
            }
            return false;
        }
    }
}
