using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static readonly TimeSpan Age = TimeSpan.FromMilliseconds(500);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is not [var evidence] || !Directory.Exists(evidence)) return 2;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        (string Name, Action Test)[] tests =
        [
            ("One press, sustained hold, one release, expired close ignored", CompleteRun),
            ("Fresh natural state required before the first press", NaturalFirst),
            ("Expired release cannot change a hold, expired close cannot reactivate", Expiry),
            ("Repeated and older messages do not change state", OutOfOrder),
            ("End is idempotent and late inputs cannot reactivate the old attempt", EndAttempt),
            ("Abort at every step, ignore remaining playback, restart cleanly", AbortAtEachStep),
            ("T02: monotonic clock and exact age boundary", ArtificialTime),
            ("T07-6 I03: full obstruction at both grace boundaries and recovery", AcceptanceObstruction),
            ("T07-6 I05: independent simulated mouse deadlines at 1 and 120 seconds", AcceptanceMouse),
            ("T07-6 D01/I02: pause, clear and calibrate across four gesture states", AcceptanceInterruptions),
            ("T07-6 E06/J01: three simultaneous actions and their bindings", () => AcceptanceTriple(evidence)),
            ("T07-6 B06/I10: old pulse, lock and a new check during rapid selection", AcceptancePulse),
            ("T07-6 A03/D06/I01: defaults, neutral checks, browsing and scope invalidation", AcceptanceScope),
            ("T07-6 G06/I08: first example after an early wake, admission and real gap", AcceptanceFirstFrame),
            ("T07-5 R20: normal resize floor and constrained work area recovery", () => NormalWindow(evidence)),
            ("T07-5 H01/H02 J01-J04: two steps, responsive preview, one reversal", () => UndoEye(evidence)),
            ("T07-5 H03: restore only the delay using identical evidence", () => UndoDelay(evidence)),
            ("T07-5 H03/H05: delay undo with intervening action edits and fresh evidence", UndoEditedDelay),
            ("T07-5 H04: manual reversal waits for a new action", () => UndoManual(evidence)),
            ("T07-5 H05/H07: identity, stale edits, save retry, cancellation and locks", UndoGuards),
            ("T07-5 H06: reset, restore item and discard are independent", UndoReset),
            ("T07-5 H07/H09: save failures, return, exit and reopen", UndoExit),
            ("T07-5 H08: calibration receipt after release, new target or deadline", UndoCalibration),
            ("T07-5 J03/J04: live single-page replacement and stale button", UndoPageChange),
            ("T07-5 G06/H02: early wake, capped admission and true gap", UndoFrameBoundary),
            ("T07-5 J04: unavailable rows and four-digit conflict count", () => ReportLimits(evidence)),
            ("T07-4 F01/F07-F08 G01-G04: strength preview and four transitions", () => TrialPairs(evidence)),
            ("T07-4 F02/G05: directed short sample 195/200 to 190", () => TrialTime(evidence)),
            ("T07-4 G06/G08: interruptions, stale edits, cancel and expiry", TrialBoundaries),
            ("T07-4 G07: manual and multiple examples require a new action", TrialManual),
            ("T07-4 G06: live capped WPF trial and fresh evidence", TrialLive),
            ("T07-4 F01/F03/F04/F06/F10: precision, evidence and limits", TrialEvidence),
            ("T07-4 F05/F09 G06: calibration, cap, prior step and other rows", () => TrialCalibrated(evidence)),
            ("T07-4 G09: no toggle copy or reverse, no companion miss", TrialOwnership),
            ("T07-4 F08/G08: limit, new check tie and wrong winner", TrialCompetition),
            ("T07-4 F05/F10: keep time and peak in one attempt, preview and calibration", TrialMixedEvidence),
            ("T07-4 F04: no adjustment for blink, ambiguous eyes, missing partner or empty attempt", TrialUnknown),
            ("T07-3 D01-D04: readiness, unlimited wait, no re-arm and original scope", () => CheckReadiness(evidence)),
            ("T07-3 D05/D06: manual peaks and no evidence", () => CheckManual(evidence)),
            ("T07-3 D03/D07-D10: old hold, cancellation, early end and lock", CheckOldAndCancel),
            ("T07-3 D07/D08: automatic neutral, unchanged prior lock and history", () => CheckAutoRest(evidence)),
            ("T07-3 D07/D11: automatic neutral preserves pulse deadlines", CheckAutoRestTaps),
            ("T07-3 D05/D08/D12: late frames, interruption and delayed actions", CheckAutoRestBoundaries),
            ("T07-3 D03/D06: old gesture and queued example cancellation", CheckStopSource),
            ("T07-3 D11/D12: tap races, unique result and second independent gesture", CheckPulseAndRepeat),
            ("T07-3 E01-E04/E08: opposite sides, exact frame, retry and release", () => CheckWrong(evidence)),
            ("T07-3 E05-E08: tie, retained lock, live summary and next gesture", () => CheckTie(evidence)),
            ("T07-3 D02/D03/E04: compact targets, long keys, near miss and companion", () => CheckCompact(evidence)),
            ("T07-3 D01/D12/R19: invalidation, stale end and target ownership", CheckInterruptions),
            ("T07-2 layout: action spacing and practice hint after resizing", PracticeLayout),
            ("T07-2 polish: stable hold, focus and target sizes", () => PracticeTargets(evidence)),
            ("T07-2 polish: row bindings and unique labels", () => PracticeBindings(evidence)),
            ("T07-2 polish: directory isolation and free history", PracticeCleanDisplay),
            ("T07-2 polish: 155 ms blink and visual feedback", () => PracticeBlinkFeedback(evidence)),
            ("T07-2 polish: tap deadline and visual lifetime", PracticeTapFeedback),
            ("T07-2 polish: longer companions and neutral interval", PracticePacing),
            ("T07-2 polish: winner release, tie and surviving lock", () => PracticeWinnerState(evidence)),
            ("T07-2 polish: prior rules, rebind and compact data", () => PracticeOldData(evidence)),
            ("T07-2 polish: calibrated near miss remains below threshold", PracticeNearMiss),
            ("T07-2 polish: short action reason and effective time", () => PracticeShortReason(evidence)),
            ("T07-2 B01/B03/B06: five live levels, independent peaks and summary", () => PracticeRows(evidence)),
            ("T07-2 B02/B07/C07/C08: blink and companions with mirror and preview", () => PracticePair(evidence)),
            ("T07-2 C03/C06/J01-J04: ten controls, bounds, naming, navigation", () => PracticeDirectory(evidence)),
            ("T07-2 B04/C02: hold and restore with existing lock", () => PracticeKeys(evidence)),
            ("T07-2 C04: calibration, thresholds and actual sample duration", PracticeParameters),
            ("T07-2 C06: faster action, simultaneous qualification and old lock", () => PracticeCompetition(evidence)),
            ("T07-2 C05: two attempts separated by rest, no loop", PracticeTwice),
            ("T07-2 C09/I02: interruption, stale producer and restart", PracticeDisruption),
            ("T07-2 J04: five long keys reachable on compact display", () => PracticeLongKeys(evidence)),
            ("T07-2 B05: independent hold, toggle and artificial phone", PracticeShared),
            ("T07-2 C01/C02: live WPF playback, cap 15 and preview 60", PracticeLive),
            ("T07-2 B03/B07: snapshot details, reconfiguration and new results", () => PracticeOwnership(evidence)),
            ("T07-2 C06/C07: single enabled eye, staggered blink, missing partner", PracticeOneEye),
            ("T07-2 C02/C05/I05: sustained demo and independent protection", PracticeProtection),
            ("T07-2 C04/I08: capped short demo, jitter and preview rates", PracticeRates),
            ("T02: malformed observations cannot advance any watermark", BadObservations),
            ("S09: other runs, versions and late commands have no authority", Versions),
            ("S07: independent startup, process, capture and inference deadlines", Progress),
            ("S07: delayed arrivals and invalid messages do not extend deadlines", Delays),
            ("S09: reconfiguration discards evidence without restarting health checks", ChangeWhileStalled),
            ("S07/S15: latched failures, cleanup and manual restart", Failures),
            ("S08: unchanged signals and no-face inference are real progress", Stillness),
            ("S31/W05: whole image and region must agree for initial confirmation", WholeFrame),
            ("S32/W04: changed, cancelled and stale candidates cannot be confirmed", Confirmation),
            ("S06/S33: no transfer to a passerby or ambiguous track", Continuity),
            ("T03: five actions x hold, toggle and tap, immediate release, no repeats", ActionMatrix),
            ("R01: two thresholds, delayed final check and cancellation, no cooldown", Thresholds),
            ("R04/W06: offset blink, reopening and disabled companion eye", Blinks),
            ("T03: per-side companion limits, parallel clocks and bilateral release", EyeTiming),
            ("T03: opposite eye closure invalidates a pending single-eye gesture in the middle band", EyeReversal),
            ("T03: missing evidence, gaps and invalid numbers cannot complete a gesture", EvidenceBreaks),
            ("T03: processing delay cannot count as expression time, stale final frame rejected", CaptureTime),
            ("T03: bilateral close preserves toggle, ends gesture and refuses handover", EyeLock),
            ("T03: independent brow and jaw evidence, user directions, scope", LocalEvidence),
            ("R02/R07/R17: independent locks, first qualified wins, no handover", Competition),
            ("R08/R13: conflict counted once, no strength or binding tie breaker", Tied),
            ("R03: tap clock starts at admission, no extension, replay or queue", TapLifetime),
            ("R10: closed symbolic key catalog and invalid plans", BindingLimits),
            ("R10: every allowed key is addressable in memory, triggers only 0 or 255", SymbolicKeys),
            ("R14/R15: linked sensitivity, edited gap and clamping", Sensitivity),
            ("T03: precise and coarse steps cannot cross parameter boundaries", AdjustmentSteps),
            ("S09/W07: version, scope, target and fault invalidate action state", ActionReset),
            ("T04: shared safety settings, steps and bounds", SafetySettings),
            ("S04: short loss, returning hold or release and no hidden trigger", Recovery),
            ("S05: necessary local loss, global withdrawal, equality and fresh natural", UnifiedLoss),
            ("S05/S06: obscured target, elapsed capture age, replacement and fault", WholeLoss),
            ("S05/S22: extended obstruction fires once and discards pending candidates", PersistentLoss),
            ("S04/R09: locks survive short occlusion, taps still expire", LossAndTap),
            ("S03/S22: release all cancels holds, locks, taps and pending gestures", AllOff),
            ("S03/S23/P10: pause, calibration, close, stale commands and fault latch", ControlModes),
            ("S10: two artificial phones and face, release in either order", PhoneIsolation),
            ("S11/S21: overlapping holders do not restart mouse deadlines", HolderOverlap),
            ("S18/S20: 0/20/30 s and 0/20/25/50 s, both directions", MouseTimelines),
            ("S14/S18/S22: stationary hold expires, no automatic re-press", PersistentMouse),
            ("S19: other buttons and phones never arm mouse protection", ExcludedKeys),
            ("S23: normal release, replacement and stale deadlines", StaleWake),
            ("S24: simultaneous protection and health failure, strictest recovery", DeadlinePriority),
            ("S17: independent elapsed clock while UI and input producers are idle", IndependentTimers),
            ("S17/S23: pending wakeups cannot undo a new lock or resurrect a disposed session", ScheduledReset),
            ("W22/S01: reopen only settings and confirmed summaries, no simulation", ReopenSettings),
            ("W23/P08: natural and one jaw update preserve other calibration and trial settings", PartialCalibration),
            ("W24: ordinary save, discard and exit never accept calibration candidates", SeparateCommits),
            ("W25/P02: live trial, revert and preview-only changes", LiveTrial),
            ("W26: unchanged exit, edits undone and successful save stay clean", CleanExit),
            ("W27: exit save, discard and return", ExitChoices),
            ("W28/S26: occupied, no space, interrupted and failed writes preserve baseline", FailedSaves),
            ("P04/W28: duplicate writes, simultaneous workspaces and revision conflicts", WriterConflict),
            ("W28: edits during write, stale receipts and save-on-exit", EditDuringSave),
            ("W29: pending exit and store writes cannot block tap or fault cleanup", ExitProtection),
            ("W29: mouse limit expires while the exit question is unanswered", ExitMouseProtection),
            ("W30: closing clears live state and invalidates old receipts", CleanReopen),
            ("W31/P09/R10: unknown schema, corrupt settings and invalid bindings", InvalidSettings),
            ("W31: model, algorithm, capture and per-action compatibility", CalibrationCompatibility),
            ("P10: calibration clears keys, explicit resume and fresh natural required", CalibrationPause),
            ("P11: rejected samples, failure, cancellation and late callbacks", CalibrationFailure),
            ("P11/W23: retry a failed calibration without repeating the gesture", CalibrationRetry),
            ("W32: storage graph contains only validation settings and calibration summaries", StorageBoundary),
            ("W01: inspect compiled assembly references and interop", () => CheckDependencies(evidence)),
            ("W02: WPF initial state, playback, stop, exit and reopen", () => WindowLifecycle(evidence)),
            ("T06-1 A03/A04: empty shell, four pages, small and large layouts", () => ShellLayouts(evidence)),
            ("T06-1 B11: live hold, lock, pause, clear and new evidence", ShellSafety),
            ("T06-1: independent release, calibration, fault and fresh restart", ShellDeadlines),
            ("T06-1: stop, both exit paths, no late playback", ShellExit),
            ("T06-2 B02: 145 distinct UI keys, 12 groups, paging and current key", () => KeyPages(evidence)),
            ("T06-2 B03/B12/B13: disabled reservations, conflict, unbind and discard", () => Reservations(evidence)),
            ("T06-2 B03: validation of incoming settings, edit, save and reopen", BindingRecords),
            ("T06-2 A03/A05/B01/B04: manual confirmation, live scope, rebind and locks", () => ActionFlow(evidence)),
            ("T06-2 B05/B07: sensitivity, parameters, tap and safety pages", () => ParameterFlow(evidence)),
            ("T06-2 A07/A08: signal strength, obstruction, lost target and failed run", () => ExampleFlow(evidence)),
            ("T06-2 A04: compact full-width secondary pages and footer", () => CompactActions(evidence)),
            ("T06-3 D01-D03: four tabs, linked thresholds, request and limit", () => CrossPage(evidence)),
            ("T06-3 D03: restore order, stale row and crop validation", RestoreOrder),
            ("T06-3 D04: unbind, disable and withdraw in one step", () => RestoreBinding(evidence)),
            ("T06-3 D04: reservation and missing binding", RestoreReservation),
            ("T06-3 D05: memory publication, discard and reopen", ReopenReview),
            ("T06-3 D06-D07: failure reasons, retry, conflict and bad records", () => ReviewFailures(evidence)),
            ("T06-3 D08: title close and footer choices", () => ReviewExit(evidence)),
            ("T06-3 D09: deferred receipt, retry exit and newer draft", () => LateReview(evidence)),
            ("T06-3 D10: timeout, tap, fault and close during review", ReviewProtection),
            ("T06-3 D11: small window review, failure and exit", () => SmallReview(evidence)),
            ("T06-4 C01: navigation, held key, cancel and fresh natural", CalibrationEntry),
            ("T06-4 C02: independent stability, zero, missing and mixed bases", NaturalEvidence),
            ("T06-4 C02/D11: partial result and retained old baseline", () => NaturalWindow(evidence)),
            ("T06-4 C03: five actions, rejected third, alternate amplitudes", SampleEvidence),
            ("T06-4 C03/C04: unbound automatic sampling, details and isolated publication", () => ActionCalibration(evidence)),
            ("T06-4 C04/D08: ordinary exit and calibration candidate", ExitDuringCalibration),
            ("T06-4 C05/D11: compact retry without resampling", () => RetryCalibrationWindow(evidence)),
            ("T06-4 C05: cancellation, release, fault and late callbacks", CalibrationCallbacks),
            ("T06-4 C06: malformed, incompatible, missing, overlapping points", () => CalibrationStates(evidence)),
            ("T06-5 C07: virtual device catalog, offline edit and save", () => OfflineDevices(evidence)),
            ("T06-5 C08/C09: letterbox, mirror, frozen points and bounds", FrameGeometry),
            ("T06-5 C08/D11: small window region selection, adjust, reset", () => RegionWindow(evidence)),
            ("T06-5 C09/A05: automatic region, full-image bystander gate", () => WholeImage(evidence)),
            ("T06-5 C10: live success, rollback and disconnect", () => CaptureOutcomes(evidence)),
            ("T06-5 C11/D02/D03: three rates and real cross-page restore", () => ThreeRates(evidence)),
            ("T06-5 C12/A04: preview lifetime independent of simulation", () => PreviewLifetime(evidence)),
            ("T06-5 C13: diagnostics, unknown readings, inactive controls", () => PerformanceReadings(evidence)),
            ("T06-5 C14/C15: latest only, manual pace, follow above 120", FrameAdmission),
            ("T06-5 C14: follow versus fixed, save and reopen", () => FollowWindow(evidence)),
            ("T06-5 C15: step clamping, discard and saved 48 FPS", () => CustomLimits(evidence)),
            ("T06 A04: scaled WPF content, navigation and exit", ScaledContent),
            ("T06 A07/B01: five independent controls, signals and scope", SignalsAndScope),
            ("T06 A08: both interruptions, old observations and draft", RestartExample),
            ("T06 B02/B13: unbind position, six switch and category pairs", UnbindMatrix),
            ("T06 B03: ownership across scope, category and reopen", Ownership),
            ("T06 B04: restore a free key while locked or disabled", RestoreFreeKey),
            ("T06 B12: reassign after unbind or edit, reject restore", Reassign),
            ("T06 D11: compact window from first binding to retry exit", () => CompactJourney(evidence)),
            ("T06 review C10: lower live capture via format, restore and discard", LowerLiveRate),
            ("T06 review B08/C15: low cap with jitter, new evidence and true gaps", SlowEye),
            ("T06 review A05: stale click, visible retry, manual confirmation", () => StaleClick(evidence)),
            ("T06 review A07: no neutral face on missing signals", () => MissingPreview(evidence)),
            ("T06 review B07: tap feedback belongs to one action", TapOwner),
            ("T06 review D07: explicit recovery of unsupported formats", RepairFormat),
            ("T06 review C05: receipt exactly at health expiry before timer wake", DelayedWake),
            ("T06 review A04: visible selection and named controls", () => VisibleControls(evidence)),
            ("T06 B10: 30 seconds without dispatcher or new frames", BlockedDispatcher),
            ("T07-1 A05/I09: accepted vs evaluated frames and stale evidence", FactAdmission),
            ("T07-1 D09/D10: threshold equality, contribution, lock and unlock", FactHolds),
            ("T07-1 B05/D11/I10: shared keys and both orders of tap expiry", FactTaps),
            ("T07-1 D12/I01/I02: single terminal observation, cancellation and scope", FactTermination),
            ("T07-1 E04-E07: same-key identity and full conflict set", FactCompetition),
            ("T07-1 I03-I06: protection wins, unavailable never means relaxed", FactSafety),
            ("T07-1 I06: live timer settles without render, observation or receipt", UnattendedTap),
            ("T07-1 G06: controlled eye trial after calibration and fresh natural", ProbeEye),
            ("T07-1 G06: custom eye gap, delay, companion and saved rule", ProbePersonalRule),
            ("T07-1 F02/G06/I08: filtered brow timing and delayed final sample", ProbeTiming),
            ("T07-1 G06/G09: stale target, normal edit, cap, calibration and lock", ProbeGuards),
            ("T07-1 G08/I09: cancellation, duplicate commands and stale frames", ProbeCancellation),
            ("T07-1 G06/I01/I09: interleaved producers, stale ticks and interruption", ProbeInterruption),
            ("T07-1 D11/G09: pending tap cannot be replayed before release", ProbePendingTap),
            ("T07-1 G06/I08: 100 vs 101 ms across trial and single observation owner", ProbeContinuity),
            ("T07-1 G09/I06: trial cannot renew a stream or bypass due safety", ProbeDeadlines),
            ("Review H03: undo delay after a new below-line example", () => UndoWithoutSpan(evidence)),
            ("Review B03/D10: rearm a maintained manual signal after release", () => ManualRearm(evidence)),
            ("Review D01: check availability after a bystander arrives", () => PracticeCrowd(false,evidence)),
            ("Review C02: denied strength input cannot bypass practice", () => PracticeCrowd(true,evidence)),
            ("Review C02/I09: stale strength click after a new observation", StaleStrengthClick),
            ("Review F04: explain calibrated classification in free practice", () => FreeClassification(evidence)),
            ("Review F01: live calibrated values near a threshold", () => LivePrecision(evidence))
        ];
        int failed = 0;
        foreach (var (name, test) in tests)
        {
            try { test(); Console.WriteLine($"PASS {name}"); }
            catch (Exception error) { failed++; Console.WriteLine($"FAIL {name}\n{error}"); }
        }
        app.Shutdown();
        Console.WriteLine($"{tests.Length - failed}/{tests.Length} passed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    private static void CompleteRun()
    {
        var run = new ExampleRun();
        void Step(ExampleStage stage, bool closed, bool held, int presses, int releases)
        {
            run.Advance();
            Console.WriteLine($"  {run.Stage}: closed={run.EyeClosed} held={run.XboxAHeld} down={run.Presses} up={run.Releases} rejected={run.RejectedExpired}");
            Check(run.Stage == stage && run.EyeClosed == closed && run.XboxAHeld == held &&
                  run.Presses == presses && run.Releases == releases, stage.ToString());
        }
        Step(ExampleStage.Natural, false, false, 0, 0);
        Step(ExampleStage.Closed, true, true, 1, 0);
        Step(ExampleStage.Holding, true, true, 1, 0);
        Step(ExampleStage.Relaxed, false, false, 1, 1);
        Step(ExampleStage.Finished, false, false, 1, 1);
        Check(run.Passed && run.RejectedExpired, "late sample accepted");
    }

    private static HoldChange Send(ExampleSession hold, int captured, bool closed, int? received = null)
    {
        hold.AdvanceTo(Ms((received ?? captured) + 1));
        return hold.Observe(Sample(hold, captured + 1, closed));
    }

    private static void NaturalFirst()
    {
        var hold = Ready();
        Check(Send(hold, 0, false, 501) == HoldChange.Expired, "stale natural state");
        Check(Send(hold, 510, true) == HoldChange.Ignored && !hold.IsHeld, "closed at start");
        Check(Send(hold, 520, false) == HoldChange.None && Send(hold, 530, true) == HoldChange.Pressed, "fresh start");
    }

    private static void Expiry()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Check(Send(hold, 1, true, 500) == HoldChange.Pressed, "within age");
        Check(Send(hold, 510, false, 1010) == HoldChange.Expired && hold.IsHeld, "at expiry");
        Check(Send(hold, 1020, false) == HoldChange.Released, "fresh release");
        Check(Send(hold, 1030, true, 1531) == HoldChange.Expired && !hold.IsHeld, "past expiry");
    }

    private static void OutOfOrder()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Send(hold, 100, true);
        Check(Send(hold, 100, false, 120) == HoldChange.Ignored && hold.IsHeld, "same timestamp");
        Send(hold, 150, false);
        Check(Send(hold, 130, true, 160) == HoldChange.Ignored && !hold.IsHeld, "reordered close");
    }

    private static void EndAttempt()
    {
        var hold = Ready();
        Send(hold, 0, false);
        Send(hold, 20, true);
        Check(hold.End(hold.Version) == HoldChange.Released && !hold.IsHeld, "release on end");
        Check(hold.End(hold.Version) == HoldChange.Ignored && Send(hold, 30, false) == HoldChange.Ignored &&
              Send(hold, 40, true) == HoldChange.Ignored && !hold.IsHeld, "attempt revived");
    }

    private static void AbortAtEachStep()
    {
        for (int count = 1; count <= 4; count++)
        {
            var old = new ExampleRun();
            for (int i = 0; i < count; i++) old.Advance();
            old.Abort();
            old.Abort();
            var next = new ExampleRun();
            next.Advance();
            next.Advance();
            old.Advance();
            Check(!old.XboxAHeld && old.EyeClosed == null && !old.Running && !old.Passed &&
                  old.Releases == old.Presses && next.XboxAHeld && next.Presses == 1, $"abort at {count}");
        }
    }

    private static void CheckDependencies(string evidence)
    {
        foreach (var assembly in new[] { typeof(ExampleSession).Assembly, typeof(MainWindow).Assembly })
        {
            using var file = File.OpenRead(assembly.Location);
            using var pe = new PEReader(file);
            var metadata = pe.GetMetadataReader();
            var references = assembly.GetReferencedAssemblies().Select(a => a.Name).Order().ToArray();
            Console.WriteLine($"  {assembly.GetName().Name} -> {string.Join(", ", references)}");
            // Record equality uses EqualityComparer<T>. The WPF event uses Interlocked.
            string[] allowed = assembly == typeof(ExampleSession).Assembly
                ? ["System.Runtime", "System.Collections"]
                : ["System.Runtime", "System.Threading", "System.Collections", "Rightpad.Face.Core", "WindowsBase",
                   "PresentationCore", "PresentationFramework", "System.Xaml", "System.ComponentModel"];
            foreach (string? name in references)
                Check(allowed.Contains(name), $"Unexpected assembly {name}");
            if (assembly == typeof(MainWindow).Assembly)
            {
                foreach (var handle in metadata.TypeReferences)
                {
                    var type = metadata.GetTypeReference(handle);
                    if (type.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;
                    var source = metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope);
                    var sourceName = metadata.GetString(source.Name);
                    if (sourceName is not ("System.Collections" or "System.ComponentModel")) continue;
                    var name = $"{metadata.GetString(type.Namespace)}.{metadata.GetString(type.Name)}";
                    Check(name == (sourceName == "System.Collections" ? "System.Collections.Generic.EqualityComparer`1"
                        : "System.ComponentModel.CancelEventArgs"), $"Unexpected reference {sourceName}: {name}");
                }
            }
            Check(!metadata.MethodDefinitions.Any(h => metadata.GetMethodDefinition(h).Attributes.HasFlag(MethodAttributes.PinvokeImpl)),
                  "Unexpected native import");
            var types = metadata.TypeReferences.Select(h => metadata.GetTypeReference(h))
                .Select(t => $"{metadata.GetString(t.Namespace)}.{metadata.GetString(t.Name)}").Order().ToArray();
            File.WriteAllLines(Path.Combine(evidence, assembly.GetName().Name + ".types.txt"), types);
            foreach (var type in types)
                Check(!type.StartsWith("System.IO.") && !type.StartsWith("System.Net.") &&
                      !type.StartsWith("System.Diagnostics.Process") && !type.StartsWith("System.Runtime.Loader.") &&
                      !type.StartsWith("System.Runtime.InteropServices.NativeLibrary"), $"Unexpected type {type}");
        }
    }

    private static void WindowLifecycle(string evidence)
    {
        // Click only invokes a WPF routed event on our own object. No system input or automation.
        static void Click(Button button)
        {
            Check(button.IsEnabled, "disabled button " + button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
        }
        static MainWindow Open()
        {
            var w = new MainWindow
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000,
                ShowActivated = false, ShowInTaskbar = false, Opacity = 0
            };
            w.Show();
            Check(w.SourceLabel.Text == "示例数据" && w.SafetyLabel.Text == "仅模拟，不发送按键" &&
                  w.CaptureStatus.Text == "摄像头未使用 · 识别未启动", "missing simulation labels");
            Check(w.Current.Stage == ExampleStage.Ready && w.Current.EyeClosed == null && !w.Current.XboxAHeld &&
                  w.Current.Presses == 0 && w.Current.Releases == 0 && w.LastResult.Text == "暂无" &&
                  w.StartButton.IsEnabled && !w.AbortButton.IsEnabled, "dirty startup");
            return w;
        }
        var window = Open();
        Render(window, evidence, "ready");
        Click(window.StartButton);
        Check(window.Current.Stage == ExampleStage.Natural && !window.StartButton.IsEnabled, "start");
        var first = window.Current;
        window.StartExample();
        Check(ReferenceEquals(first, window.Current), "duplicate start replaced the run");
        WaitFor(() => window.Current.Stage == ExampleStage.Holding);
        Check(window.KeyState.Text == "持续按住" && window.Current.XboxAHeld, "hold display");
        Render(window, evidence, "holding");
        WaitFor(() => window.Current.Stage == ExampleStage.Relaxed);
        string last = window.LastResult.Text;
        Check(last.Contains("已按下并松开"), "missing result on release");
        WaitFor(() => !window.Current.Running);
        Check(window.Current.Passed && window.KeyState.Text == "已松开" && window.LastResult.Text == last &&
              window.LateState.Text == "已忽略" && !window.AbortButton.IsEnabled, "stale display");
        Render(window, evidence, "finished");
        Click(window.StartButton);
        WaitFor(() => window.Current.XboxAHeld);
        Click(window.AbortButton);
        Check(!window.Current.XboxAHeld && window.Current.Stage == ExampleStage.Aborted &&
              window.LastResult.Text == last && window.StartButton.IsEnabled, "abort display");
        Click(window.StartButton);
        WaitFor(() => window.Current.XboxAHeld);
        var interrupted = window.Current;
        Click(window.CloseButton);
        Check(!interrupted.XboxAHeld && window.LastResult.Text == "暂无" && !window.IsVisible, "close while held");
        var reopened = Open();
        var sinceReopen = Stopwatch.StartNew();
        WaitFor(() => sinceReopen.ElapsedMilliseconds >= 2200);
        Check(!reopened.Current.Running && !reopened.Current.XboxAHeld && reopened.LastResult.Text == "暂无", "old tick after reopen");
        Click(reopened.CloseButton);
        Check(Application.Current.Windows.Count == 0, "window remained open");
    }

    private static void WaitFor(Func<bool> ready)
    {
        var elapsed = Stopwatch.StartNew();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        timer.Tick += (_, _) =>
        {
            if (ready() || elapsed.Elapsed >= TimeSpan.FromSeconds(12)) frame.Continue = false;
        };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Check(ready(), "WPF state did not arrive");
    }

    private static void Render(Window window, string evidence, string state)
    {
        var view = (FrameworkElement)window.Content;
        view.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(evidence, $"face-{state}.png"));
        encoder.Save(file);
    }
}
