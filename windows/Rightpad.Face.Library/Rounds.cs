namespace Rightpad.Face.PersonalFit;

internal sealed partial class FitRun
{
    // A round is committed to RAM only; no camera is opened by this action.
    internal void MoreSamples(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Review || token != shown || now-began < 500_000 ||
                !work.IsCompletedSuccessfully || !CanExtend || !lesson.Complete) return;
            try
            {
                lesson.AppendTo(pooled!);
                lesson = new();
                Round++;
                Move(Stage.Between,now);
            }
            catch { StopAt(now,true); }
        }
    }

    internal void Resume(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Between || token != shown || now-began < 500_000 ||
                !work.IsCompletedSuccessfully || Standalone || Round > RoundLimit) return;
            start = now;
            ResetPreview(now,"");
            BeginWorker(false);
        }
    }

    internal void AskToSave(long shown)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.Done || token != shown || now-began < 500_000 ||
                !Settled || !CanSave || candidate == null || product != null || predicting ||
                signals.State.Side != Rightpad.Face.Binocular.Intent.None) return;
            Move(Stage.ConfirmSave,now);
        }
    }

    internal void ConfirmSave(long shown, bool keep)
    {
        lock (gate)
        {
            long now = Check();
            if (page != Stage.ConfirmSave || token != shown || now-began < 500_000 ||
                !Settled || library == null || candidate == null || product != null || predicting) return;
            try
            {
                if (keep)
                {
                    library.Save(candidate);
                    Saved = true;
                }
            }
            catch { Saved = false; }
            finally
            {
                candidate.Dispose();
                candidate = null;
                Move(Stage.Done,clock());
            }
        }
    }
}
