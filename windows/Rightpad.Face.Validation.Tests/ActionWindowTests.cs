using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation.Tests;

internal static partial class Program
{
    private static IEnumerable<Button> Buttons(Panel panel)
    {
        foreach (UIElement child in panel.Children)
        {
            if (child is Button b) yield return b;
            if (child is Border { Child: Panel content })
                foreach (var nested in Buttons(content)) yield return nested;
            if (child is Panel next)
                foreach (var button in Buttons(next)) yield return button;
        }
    }

    private static Button Find(ValidationWindow w, string name, object? key = null, int index = 0)
    {
        w.Surface.UpdateLayout();
        foreach (var b in Buttons(w.DetailArea))
            if (b.Name == name && (key == null || Equals(key, b.CommandParameter)) && index-- == 0)
                return b;
        throw new InvalidOperationException($"missing {name} {key}");
    }

    private static void Click(ValidationWindow w, string name, int index = 0) =>
        Press(Find(w, name, index: index));
    private static FaceBinding Pad(string name) => new(BindingKind.Xbox, name);
    private static void Pick(ValidationWindow w, FaceBinding key) => Press(Find(w, "Key", key));

    private static void KeyPages(string evidence)
    {
        var w = OpenShell();
        try
        {
            var found = new HashSet<FaceBinding>();
            void Visit(BindingKind kind, int page, int total)
            {
                var unbind = Find(w, "Unbind");
                Check(!unbind.IsEnabled, "empty assignment removable");
                foreach (var button in Buttons(w.DetailArea))
                    if (button.CommandParameter is FaceBinding key)
                        Check(key.Kind == kind && key.Valid && found.Add(key) && button.IsEnabled,
                              "duplicate or unavailable key " + key);
                if (total == 1) return;
                Check(Find(w,"Prev").IsEnabled == (page > 0) && Find(w,"Next").IsEnabled == (page < total - 1),
                    "boundary");
            }
            Press(w.BindingButton);
            Visit(BindingKind.Xbox, 0, 2);
            Click(w,"Next");
            Visit(BindingKind.Xbox, 1, 2);
            Click(w,"Prev");
            Click(w,"Mouse");
            Visit(BindingKind.Mouse, 0, 1);
            Click(w,"Keyboard");
            Render(w,evidence,"groups");
            for (int i = 0; i < 12; i++)
            {
                Click(w,"Group" + i);
                Visit(BindingKind.Keyboard, i, 12);
                Click(w,"Groups");
            }
            Check(found.Count == 145 && found.SetEquals(FaceBinding.All), "incomplete key directory");
            Click(w,"Group4");
            Click(w,"Next");
            var ctrl = new FaceBinding(BindingKind.Keyboard, "RightCtrl");
            Pick(w, ctrl);
            Check(w.Trial.LeftEye.Binding == ctrl && !w.Trial.LeftEye.Enabled, "selection enabled");
            Press(w.BindingButton);
            Check(Find(w,"Key",ctrl).Tag as string == "selected", "current key mark");
            Render(w,evidence,"modifier");
            Click(w,"Prev");
            Click(w,"Unbind");
            Check(w.Trial == TrialSettings.Empty, "keyboard unbind");
            Console.WriteLine("  UI directory equals all 145 unique symbols; 12 direct keyboard groups");
        }
        finally { CloseTrial(w); }
    }

    private static void Reservations(string evidence)
    {
        var initial = TrialSettings.Empty with { LeftEye = Rule("A"), RightEye = Rule("B") with { Enabled = false },
            Brows = Rule("X") };
        var w = OpenShell(initial);
        try
        {
            Press(w.Brows.Choose);
            Press(w.BindingButton);
            Check(Find(w,"Key", Pad("B")).Content is StackPanel label &&
                  ((TextBlock)label.Children[1]).Text.Contains("未启用"), "unmarked reservation");
            Render(w,evidence,"reserved");
            Pick(w,Pad("B"));
            Check(w.Trial == initial && !w.Discard.IsEnabled, "conflict changed draft");
            Render(w,evidence,"conflict");
            Click(w,"Retry");
            Pick(w,Pad("B"));
            Click(w,"Keep");
            Press(w.RightEye.Choose);
            Press(w.BindingButton);
            Click(w,"Mouse");
            Click(w,"Unbind");
            Check(w.Changes.Text == "未保存 1 项" && !w.RightEye.Switch.IsEnabled, "disabled unbind");
            Press(w.Brows.Choose);
            Press(w.BindingButton);
            Pick(w,Pad("B"));
            Check(w.Trial.Brows.Binding == Pad("B") && w.Trial.Brows.Enabled, "reservation not released");
            Press(w.Discard);
            Check(w.Trial == initial, "whole trial restore failed");
            Press(w.LeftEye.Choose);
            Press(w.BindingButton);
            Click(w,"Unbind");
            Check(w.Changes.Text == "未保存 2 项" && !w.Trial.LeftEye.Enabled && w.Trial.LeftEye.Binding == null,
                "enabled unbind not atomic");
            Press(w.BindingButton);
            Click(w,"Keyboard");
            Click(w,"Group0");
            Pick(w,new(BindingKind.Keyboard,"B"));
            Check(w.Trial.LeftEye.Binding?.Kind == BindingKind.Keyboard && !w.Trial.LeftEye.Enabled, "device identity");
            Press(w.LeftEye.Switch);
            Press(w.RightEye.Switch);
            Check(w.Trial.LeftEye.Enabled && w.Trial.RightEye.Enabled && w.Trial.RightEye.Binding == Pad("B"),
                "independent enable");
        }
        finally { CloseTrial(w); }
    }

    private static void BindingRecords()
    {
        var one = TrialSettings.Empty with { Brows = Rule("A") with { Enabled = false } };
        var duplicate = one with { LeftEye = Rule("A") };
        var broken = Initial with { Settings = duplicate };
        var badStore = new MemoryValidationStore(broken);
        using var bad = new ValidationWorkspace(badStore);
        Check(bad.LoadProblem == "DuplicateBinding" && bad.Draft == TrialSettings.Empty &&
            bad.Edit(one) && bad.Save() == SaveResult.Invalid && ReferenceEquals(badStore.Read(),broken), "overwrote conflict");
        var store = new MemoryValidationStore();
        using var w = new ValidationWorkspace(store);
        Check(w.Edit(one) && !w.Edit(duplicate) && !w.Bind(FaceAction.LeftEye,Pad("A")), "conflicting trial");
        Commit(w, w.Save());
        using var reopened = new ValidationWorkspace(store);
        Check(reopened.Saved == one && !reopened.Bind(FaceAction.LeftEye,Pad("A")) && !reopened.Dirty, "lost reservation");
    }

    private static void ConfirmFresh(ValidationWindow w)
    {
        WaitFor(() => w.Confirm.IsEnabled);
        Press(w.Confirm);
        WaitFor(() => w.Session!.Snapshot is { Confirmed: true, LeftEye.Reason: DecisionReason.Natural });
    }

    private static void ActionFlow(string evidence)
    {
        var w = OpenShell();
        try
        {
            Press(w.BindingButton);
            Pick(w,Pad("A"));
            Press(w.LeftEye.Switch);
            Press(w.Play);
            ConfirmFresh(w);
            Press(w.Simulate);
            var sim = w.Session!;
            WaitFor(() => sim.Snapshot.Held);
            Render(w,evidence,"holding-action");
            var old = sim.Snapshot.Observation!.Value.Frame;
            Press(w.BindingButton);
            Pick(w,Pad("B"));
            Check(!sim.Snapshot.Held && !sim.Snapshot.Confirmed && !sim.Confirm(old) &&
                  sim.Snapshot.Plan.Only == FaceAction.LeftEye, "rebind kept permission");
            WaitFor(() => w.Confirm.IsEnabled);
            Press(w.Confirm);
            WaitFor(() => sim.Snapshot.LeftEye.Reason == DecisionReason.NeedNatural &&
                sim.Snapshot.Observation?.Frame.Number >= old.Number + 5);
            Check(!sim.Snapshot.Held, "pressed replacement on prior signal");
            Press(w.Relax);
            Press(w.Simulate);
            WaitFor(() => sim.Snapshot.Held);
            Press(w.Joint);
            Check(!sim.Snapshot.Confirmed && !sim.Snapshot.Held && sim.Snapshot.Plan.Only == null, "joint scope");
            Press(w.Brows.Choose);
            Press(w.BindingButton);
            Pick(w,Pad("X"));
            Press(w.Brows.Switch);
            Press(w.ToggleButton);
            Press(w.Single);
            Check(sim.Snapshot.Plan.Only == FaceAction.Brows && w.Trial.LeftEye.Enabled && w.Trial.Brows.Enabled,
                  "scope changed enabled list");
            Press(w.Joint);
            WaitFor(() => w.Confirm.IsEnabled);
            Press(w.Confirm);
            WaitFor(() => sim.Snapshot.Confirmed && sim.Snapshot.Observation?.Signals.LeftEye > 70);
            Check(!sim.Snapshot.Held, "scope accepted a maintained expression");
            Press(w.Relax);
            WaitFor(() => sim.Snapshot.LeftEye.Reason == DecisionReason.Natural);
            Press(w.Simulate);
            Press(w.Relax);
            Check(sim.Snapshot.Brows.Contributing, "natural cleared lock");
            Press(w.LeftEye.Choose);
            Check(sim.Snapshot.Brows.Contributing && sim.Snapshot.Confirmed, "joint focus reset lock");
            Press(w.Simulate);
            WaitFor(() => sim.Snapshot.LeftEye.Contributing);
            Check(sim.Snapshot.Brows.Contributing, "second action cleared prior lock");
            Render(w,evidence,"joint");
            Press(w.Release);
            Check(!sim.Snapshot.Held, "manual release failed");
            Check(!w.Relax.IsVisible, "release still offers recovery");
            WaitFor(() => w.Simulate.IsEnabled);
            Press(w.Simulate);
            WaitFor(() => sim.Snapshot.LeftEye.Contributing);
            Press(w.BindingButton);
            Click(w, "Unbind");
            Check(!sim.Snapshot.Held && !sim.Snapshot.Confirmed && w.Trial.LeftEye.Binding == null &&
                  !w.Trial.LeftEye.Enabled && w.Trial.Brows.Enabled, "unbind while held");
        }
        finally { CloseTrial(w); }
    }

    private static void ParameterFlow(string evidence)
    {
        var w = OpenShell();
        try
        {
            foreach (FaceAction action in Enum.GetValues<FaceAction>())
                Check(w.Trial.Plan[action] is { Trigger: 70, Release: 55 }, $"default thresholds {action}");
            Press(w.Easier);
            Check(w.Trial.LeftEye is { Trigger: 65, Release: 50 } && w.Changes.Text == "未保存 1 项", "linked thresholds");
            Press(w.ResetSensitivity);
            Press(w.TapButton);
            Press(w.Advanced);
            Click(w,"MoreLarge",0);
            Click(w,"Less",1);
            Click(w,"MoreLarge",2);
            Click(w,"LessLarge",3);
            Check(w.Trial.LeftEye is { Trigger: 75, Release: 54, DelayMs: 10, TapMs: 15 }, "parameter steps");
            Render(w,evidence,"tap-settings");
            Click(w,"Back");
            Press(w.Protection);
            Click(w,"LessLarge");
            Click(w,"More",1);
            Check(w.Trial.Safety == new FaceSafety(200,31), "safety steps");
            Click(w,"Back");
            Press(w.BindingButton);
            Pick(w, Pad("A"));
            Press(w.LeftEye.Switch);
            Press(w.Play);
            ConfirmFresh(w);
            Press(w.Simulate);
            WaitFor(() => w.RunState.Text == "已单击");
            Check(!w.Session!.Snapshot.Held, "tap remained held");
        }
        finally { CloseTrial(w); }
    }

    private static void ExampleFlow(string evidence)
    {
        var w = OpenShell(Fixture(TriggerMode.Hold));
        try
        {
            Press(w.Play);
            ConfirmFresh(w);
            Press(w.StrengthTab);
            Click(w,"MoreLarge");
            Check(w.Session!.Snapshot.Observation?.Signals.LeftEye == 100 && !w.Discard.IsEnabled, "strength changed settings");
            Click(w,"Less");
            Click(w,"DefaultStrength");
            Render(w,evidence,"strength");
            Click(w,"Back");
            var sim = w.Session!;
            WaitFor(() => sim.Snapshot.Held);
            Press(w.FaultTab);
            Click(w,"Covered");
            WaitFor(() => !sim.Snapshot.Held);
            Check(sim.Snapshot.Confirmed, "obstruction lost identity");
            Press(w.FaultTab);
            Click(w,"Recover");
            Press(w.FaultTab);
            Click(w,"Lost");
            Check(!sim.Snapshot.Confirmed && !w.Confirm.IsEnabled, "target retained");
            Press(w.FaultTab);
            Click(w,"Recover");
            Press(w.Harder);
            var draft = w.Trial;
            Press(w.FaultTab);
            Click(w,"Disconnect");
            Check(!sim.Snapshot.Active && w.LeftEye.Strength.Text == "—", "failed stream visible");
            Press(w.FaultTab);
            Click(w,"Recover");
            Check(w.Trial == draft && w.Session!.Snapshot.Version.Run != sim.Snapshot.Version.Run &&
                !w.Session.Snapshot.Confirmed, "restart discarded draft or reused identity");
        }
        finally { CloseTrial(w); }
    }

    private static void CompactActions(string evidence)
    {
        var w = OpenShell();
        try
        {
            UseDisplay(w,800,530);
            w.UpdateLayout();
            VerifyLayout(w);
            Press(w.PreviewTab);
            Check(w.Preview.IsVisible && !w.SignalList.IsVisible, "compact preview unavailable");
            Press(w.HidePreview);
            Press(w.HidePreview);
            Press(w.PreviewTab);
            Check(!w.Preview.IsVisible && w.SignalList.IsVisible, "compact list unavailable");
            Press(w.JawRight.Choose);
            Press(w.BindingButton);
            VerifyLayout(w);
            Render(w,evidence,"compact-pad");
            Click(w,"Keyboard");
            Click(w,"Group3");
            Pick(w, new(BindingKind.Keyboard,"Print Screen"));
            Press(w.JawRight.Switch);
            Press(w.TapButton);
            Render(w,evidence,"compact-action");
            Press(w.Advanced);
            VerifyLayout(w);
            Render(w,evidence,"compact-parameters");
            Click(w,"Back");
            Press(w.Play);
            WaitFor(() => w.Confirm.IsEnabled);
            System.Threading.Thread.Sleep(540);
            Press(w.Confirm);
            Check(!w.Session!.Snapshot.Confirmed, "accepted expired displayed frame");
            WaitFor(() => w.Confirm.IsEnabled);
            Press(w.Confirm);
            WaitFor(() => w.Session!.Snapshot.JawRight.Reason == DecisionReason.Natural);
            Press(w.PreviewTab);
            VerifyLayout(w);
            Check(w.JawShape.Stroke == w.FindResource("Amber") && w.EyeOpen.Stroke != w.JawShape.Stroke,
                  "stale left eye highlight in jaw preview");
            Render(w,evidence,"compact-preview");
            Press(w.PreviewTab);
            Press(w.Simulate);
            Press(w.Release);
            Press(w.BindingButton);
            Click(w,"Unbind");
            Check(w.Trial.JawRight.Binding == null && !w.Trial.JawRight.Enabled, "compact unbind");
        }
        finally { CloseTrial(w); }
    }
}
