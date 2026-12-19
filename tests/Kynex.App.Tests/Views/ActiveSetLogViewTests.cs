using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R5, R8 (UI): the set log of a strength exercise in a headless window: done rows, the current card, the planned rows and the way on.</summary>
public sealed class ActiveSetLogViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(914, UiTree.WIDE, 1)]
    public Task TheLogHasTheDoneSetsTheCurrentCardAndTheGhostsWithTheTargetRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 4).ConfigureAwait(true);
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(width, height, textScale).ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);

            Button row = UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5");
            Assert.True(row.Bounds.Height >= 48);
            Assert.True(UiTree.HasIcon(window, "IconDone"));
            Assert.False(UiTree.HasIcon(window, "IconEdit"));
            Assert.False(UiTree.HasIcon(window, "IconDelete"));
            Assert.False(UiTree.Has<Button>(window, "Delete Set 1"));
            Assert.False(UiTree.All<CheckBox>(window).Any());
            _ = UiTree.Find<TextBlock>(window, "Set 2");
            _ = UiTree.Find<TextBlock>(window, "Set 3, planned, 100 kg × 5");
            _ = UiTree.Find<TextBlock>(window, "Set 4, planned, 100 kg × 5");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-setlog-" + Size(width, height, textScale));
        });
    }

    [Fact]
    public Task AChangedValueIsOutlinedWithAHelpTextUntilTheSaveAndThePlannedRowsFollow()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            TextBox weight = UiTree.Find<TextBox>(window, "Weight (kg)");
            TextBox reps = UiTree.Find<TextBox>(window, UiTree.Text("LabelReps"));
            Assert.False(HasClass(weight, "changed"));
            Assert.Equal(string.Empty, AutomationProperties.GetHelpText(weight));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("IncreaseWeight"))).ConfigureAwait(true);

            Assert.Equal("102.5", weight.Text);
            Assert.True(HasClass(weight, "changed"));
            Assert.False(HasClass(reps, "changed"));
            Assert.Equal("Changed from 100 kg", AutomationProperties.GetHelpText(weight));
            Assert.Equal(string.Empty, AutomationProperties.GetHelpText(reps));
            Assert.Equal(2, weight.BorderThickness.Left);
            Assert.Equal(1, reps.BorderThickness.Left);
            _ = UiTree.Find<TextBlock>(window, "Set 2, planned, 102.5 kg × 5");
            _ = UiTree.Find<TextBlock>(window, "Set 3, planned, 102.5 kg × 5");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-carry-320x640-100");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal("102.5", weight.Text);
            Assert.False(HasClass(weight, "changed"));
            Assert.Equal(string.Empty, AutomationProperties.GetHelpText(weight));
            Assert.Equal(1, weight.BorderThickness.Left);
            _ = UiTree.Find<TextBlock>(window, "Set 3, planned, 102.5 kg × 5");
            Assert.False(UiTree.Has<TextBlock>(window, "Set 2, planned, 102.5 kg × 5"));
            Assert.Equal("Set 2", active.EntryTitle);
        });
    }

    [Fact]
    public Task APlannedSetIsNeverCheckedOrAControl()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);

            TextBlock ghost = UiTree.Find<TextBlock>(window, "Set 3, planned, 100 kg × 5");
            Border row = Assert.IsType<Border>(ghost.FindAncestorOfType<Border>());

            Assert.True(HasClass(row, "planned"));
            Assert.Empty(row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>());
            Assert.Null(ghost.FindAncestorOfType<Button>());
            Assert.Null(ghost.FindAncestorOfType<ToggleButton>());
            Assert.False(row.Focusable);
        });
    }

    [Fact]
    public Task NoGhostRowsShowWhenTheExerciseHasNoTargets()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);

            Assert.DoesNotContain(UiTree.All<TextBlock>(window), static block => AutomationProperties.GetName(block)?.Contains("planned", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(UiTree.All<StackPanel>(window), static panel => string.Equals(panel.Name, "AheadSets", StringComparison.Ordinal));
        });
    }

    [Fact]
    public Task TheWarmUpToggleShowsItsStateWithACheckMarkAndNotWithColorOnly()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            ToggleButton toggle = Assert.Single(UiTree.All<ToggleButton>(window), static button => string.Equals(AutomationProperties.GetName(button), UiTree.Text("WarmUpSet"), StringComparison.Ordinal));
            Assert.True(toggle.Bounds.Height >= 48 && toggle.Bounds.Width >= 48);
            Assert.False(UiTree.All<Avalonia.Controls.Shapes.Path>(toggle).Any());

            toggle.IsChecked = true;
            UiTree.Settle();

            Assert.True(active.IsWarmup);
            _ = Assert.Single(UiTree.All<Avalonia.Controls.Shapes.Path>(toggle));
            Assert.Empty(TargetAudit.Run(window));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(914, UiTree.WIDE, 1)]
    public Task ATapOnADoneRowOpensItWithStepperSaveCancelAndARedDelete(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(width, height, textScale).ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);

            Button delete = UiTree.Find<Button>(window, "Delete Set 1");
            Assert.True(HasClass(delete, "destructive"));
            Assert.False(HasClass(delete, "danger"));
            Assert.True(UiTree.HasIcon(window, "IconDelete"));
            Button save = UiTree.Find<Button>(window, "Save set 1");
            _ = UiTree.Find<Button>(window, UiTree.Text("Cancel"));
            Assert.Equal(2, UiTree.All<TextBox>(window).Count());
            _ = UiTree.Find<TextBlock>(window, "Set 2 · in progress");
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("CompleteSet")).IsEffectivelyEnabled);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-setedit-" + Size(width, height, textScale));

            active.Editor.WeightText = "105";
            await UiTree.ClickAsync(save).ConfigureAwait(true);

            Assert.False(active.HasOpenSet);
            _ = UiTree.Find<Button>(window, "Edit Set 1, 105 kg × 5");
            Assert.True(UiTree.Find<Button>(window, UiTree.Text("CompleteSet")).IsEffectivelyEnabled);
        });
    }

    [Fact]
    public Task AnOpenRowClosesWithTheHeaderAndWithCancel()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await CompleteAsync(window, active).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);

            Assert.False(UiTree.Has<Button>(window, "Edit Set 1, 100 kg × 5"));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Close Set 1")).ConfigureAwait(true);
            Assert.False(active.HasOpenSet);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5")).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Cancel"))).ConfigureAwait(true);
            Assert.False(active.HasOpenSet);
        });
    }

    [Fact]
    public Task WhileTheStoreCommitsTheButtonShowsASpinnerAndSavingSetAndCannotBeTapped()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            active.Entry.WeightText = "100";
            active.Entry.RepsText = "5";
            TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _workspace.Sessions.UpdateGate = gate.Task;

            Task saving = active.CompleteSetCommand.ExecuteAsync();
            UiTree.Settle();

            Button primary = UiTree.Find<Button>(window, "Saving set 1");
            Assert.False(primary.IsEffectivelyEnabled);
            Assert.True(UiTree.HasIcon(window, "IconLoader"));
            Assert.False(UiTree.Has<Button>(window, "Edit Set 1, 100 kg × 5"));
            UiTree.Capture(window, "Active-saving-320x640-100");

            gate.SetResult();
            await saving.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.False(UiTree.HasIcon(window, "IconLoader"));
            _ = UiTree.Find<Button>(window, "Edit Set 1, 100 kg × 5");
            _ = UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(914, UiTree.WIDE, 1)]
    public Task AfterTheLastPlannedSetANextButtonLeadsOnAndCompleteSetStaysThePrimary(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(width, height, textScale).ConfigureAwait(true);
            await active.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, "Next: Bench press"));

            await CompleteAsync(window, active).ConfigureAwait(true);

            Button next = UiTree.Find<Button>(window, "Next: Bench press");
            Button complete = UiTree.Find<Button>(window, UiTree.Text("CompleteSet"));
            Assert.True(HasClass(complete, "primary"));
            Assert.False(HasClass(next, "primary"));
            Assert.False(HasClass(next, "danger"));
            Assert.True(next.Bounds.Height >= 56);
            Assert.True(next.Bounds.Width >= (window.Bounds.Width / 2) - 32);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-next-" + Size(width, height, textScale));
            UiTree.All<ScrollViewer>(window).First().ScrollToEnd();
            UiTree.Settle();
            UiTree.Capture(window, "Active-next-end-" + Size(width, height, textScale));

            await UiTree.ClickAsync(next).ConfigureAwait(true);

            Assert.Equal("Bench press", active.Selected!.Name);
        });
    }

    [Fact]
    public Task OnTheLastExerciseTheButtonIsFinishWorkoutAndNotRed()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
            (Window window, ActiveWorkoutViewModel active) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("Finish")));

            await CompleteAsync(window, active).ConfigureAwait(true);

            Button finish = UiTree.Find<Button>(window, UiTree.Text("Finish"));
            Assert.False(HasClass(finish, "destructive"));
            Assert.False(HasClass(finish, "danger"));
            await UiTree.ClickAsync(finish).ConfigureAwait(true);
            Assert.True(active.HasConfirmation);
        });
    }

    [Fact]
    public Task TheSubtitleHasThePositionAndLastTimeUnderTheTitle()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, _) = await ShowWorkoutAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);

            TextBlock position = UiTree.Find<TextBlock>(window, "Exercise 1 of 1");
            TextBlock last = UiTree.All<TextBlock>(window).Single(static block => block.Text?.StartsWith("Last time", StringComparison.Ordinal) == true);
            Assert.True(position.TranslatePoint(default, window)!.Value.Y < last.TranslatePoint(default, window)!.Value.Y);
        });
    }

    private static bool HasClass(Control control, string name)
    {
        return control.Classes.Contains(name);
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }

    private static async Task CompleteAsync(Window window, ActiveWorkoutViewModel active)
    {
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CompleteSet"))).ConfigureAwait(true);
    }

    private async Task<(Window Window, ActiveWorkoutViewModel Active)> ShowWorkoutAsync(double width, double height, double textScale)
    {
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, active);
    }
}
