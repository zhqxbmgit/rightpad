using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static void NaturalEvidence()
    {
        var basis = new CalibrationBasis(1, 1, new());
        var other = basis with { Model = 2 };
        var sample = new CalibrationSamples(null);
        for (int i = 0; i < 10; i++)
        {
            sample.Accept(new(i < 3 ? 0 : null, i >= 3 && i < 6 ? 8 : null, i >= 6 ? 7 : null,
                i % 2 == 0 ? 6 : 13, null));
        }
        var patch = sample.Summary(basis)!;
        Check(sample.Count == 3 && patch.Natural is { LeftEye.Value: 0, RightEye.Value: 8, Brows.Value: 7,
            JawLeft: null, JawRight: null }, "zero, stability or retained evidence");
        foreach (var previous in new ActionLevel?[] { null, new(basis, 6), new(other, 9) })
        {
            var level = new ActionLevel(basis, 77);
            var original = new CalibrationSet(new(JawLeft: previous, JawRight: previous), JawRight: level);
            var store = new MemoryValidationStore(Initial with { Settings = TrialSettings.Empty, Calibration = original });
            using var w = new ValidationWorkspace(store);
            w.StartExample(Limits);
            OfferSample(w,patch);
            Commit(w,w.ConfirmCalibration());
            using var reopened = new ValidationWorkspace(store);
            Check(reopened.Confirmed.Natural!.JawLeft == previous && reopened.Confirmed.Natural.JawRight == previous &&
                reopened.Confirmed.JawRight == level && reopened.UsableCalibration.Natural!.LeftEye?.Value == 0 &&
                reopened.UsableCalibration.Natural.JawLeft == (previous?.Basis == basis ? previous : null), "lost old basis");
        }
        var all = new CalibrationExample(null, false, false);
        for (int i = 0; i < 10; i++) { all.Next(Ms(500*i)); all.Admit(Ms(500*i)); }
        Check(all.Samples.Count == 5 && all.Samples.Summary(basis)!.NaturalState(basis) == CalibrationState.Compatible,
            "complete baseline");
        var none = new CalibrationSamples(null);
        for (int i = 0; i < 10; i++) none.Accept(default);
        Check(none.Finished && none.Summary(basis) == null, "missing stored as zero");
    }

    private static void SampleEvidence()
    {
        var basis = new CalibrationBasis(1,1,new());
        foreach (FaceAction part in Enum.GetValues<FaceAction>())
        {
            var source = new CalibrationExample(part,false,true);
            for (int i = 0; i < 9; i++)
            {
                var at = Ms(600*i);
                source.Next(at);
                Check(source.Admit(at) && !source.Admit(at), "duplicate observation");
                if (i == 6) Check(source.Samples is { Count: 2, Repeating: true, Finished: false }, "lost first two");
            }
            var samples = source.Samples;
            var patch = samples.Summary(basis)!;
            Check(samples is { Count: 3, Rejected: 1, Spread: 8 } && patch[part]?.Value == samples.Comfort &&
                patch.Natural == null && patch.Scale(samples.Readings[3])[part] == 100, "wrong scale or summary");
            foreach (FaceAction other in Enum.GetValues<FaceAction>())
                if (other != part) Check(patch[other] == null, "companion saved");
        }
        var alternate = new CalibrationSamples(FaceAction.Brows);
        alternate.Accept(Neutral);
        foreach (int n in new[] { 51, 68, 58 }) { alternate.Accept(Raised(n)); alternate.Accept(Neutral); }
        Check(alternate.Comfort == 58 && alternate.Spread == 17, "fixed comfort value");
        var calibrated = alternate.Summary(basis)! with { Natural = new(Brows: new(basis,8)) };
        Check(calibrated.Scale(Raised(33)).Brows == 50 && calibrated.Scale(Raised(88)).Brows == 100 &&
            calibrated.Scale(Neutral).Brows == 0 && calibrated.Scale(default).Brows == null, "invalid normalization");
    }

    private static void CalibrationStates(string evidence)
    {
        var basis = new CalibrationBasis(1,1,new());
        var wrong = basis with { Algorithm = 2 };
        var natural = new NaturalLevels(new(basis,20), new(wrong,8), new(basis,-1), null, new(basis,4));
        var levels = new CalibrationSet(natural, new(basis,20), new(wrong,80), new(basis,75), new(basis,120), null);
        var record = Initial with { Settings = TrialSettings.Empty, Calibration = levels };
        var store = new MemoryValidationStore(record);
        var w = OpenReviewWindow(store);
        try
        {
            Press(w.CalibrationTab);
            var filtered = w.Workspace.UsableCalibration;
            Check(filtered.LeftEye == null && filtered.RightEye == null && filtered.Brows == levels.Brows &&
                filtered.JawLeft == null && filtered.Natural is { RightEye: null, Brows: null, JawRight.Value: 4 },
                "bad point contaminated others");
            w.Surface.UpdateLayout();
            foreach (var caption in new[] { "与自然重叠", "数据无效", "条件不符", "未校准", "已校准" })
                Check(HasText(w.CalibrationRows,caption), "status missing " + caption);
            Render(w,evidence,"calibration-states");
            Press(System.Linq.Enumerable.Single(Buttons(w.CalibrationRows), b => b.Name == "NaturalReport"));
            VerifyLayout(w);
            Check(HasText(w.DetailArea,"条件不符") && HasText(w.DetailArea,"数据无效") &&
                HasText(w.DetailArea,"无原值") && w.Session == null, "natural report");
            Render(w,evidence,"natural-report");
            Click(w,"CancelCalibration");
            Check(ReferenceEquals(store.Read(),record), "rewrote bad record");
        }
        finally { CloseTrial(w); }
    }
}
