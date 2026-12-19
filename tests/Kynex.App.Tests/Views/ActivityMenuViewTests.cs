using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The routine editor and Edit workout move and remove an exercise from its ⋮ menu, as the workout sheet does. The row
/// shows no move or remove button until its menu opens, and one menu is open at a time.
/// </summary>
public sealed class ActivityMenuViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheRoutineEditorMovesAndRemovesFromTheMenu(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Guid routineId = Guid.NewGuid();
            Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Bench, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Train).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditRoutineName").Replace("{0}", "Legs", StringComparison.Ordinal))).ConfigureAwait(true);
            _ = Assert.IsType<RoutineEditorViewModel>(navigator.Current);

            await AssertMenuAsync(window, "Back squat", "Bench press").ConfigureAwait(true);
            UiTree.Capture(window, "Routine-menu-320-" + (textScale * 100).ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
        });
    }

    [Fact]
    public Task EditWorkoutMovesAndRemovesFromTheMenu()
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.All<Button>(window).Single(static button => button.DataContext is HistoryItem)).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditWorkout"))).ConfigureAwait(true);
            WorkoutCorrectionViewModel correction = Assert.IsType<WorkoutCorrectionViewModel>(navigator.Current);
            await correction.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            await AssertMenuAsync(window, correction.Activities[0].Name, correction.Activities[1].Name).ConfigureAwait(true);
            UiTree.Capture(window, "Correction-menu-320");
        });
    }

    [Fact]
    public Task EditWorkoutKeepsTheFocusOnTheMovedExercise()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, WorkoutCorrectionViewModel correction) = await OpenCorrectionAsync(1).ConfigureAwait(true);
            string first = correction.Activities[0].Name;
            await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for " + first)).ConfigureAwait(true);
            Button down = UiTree.Find<Button>(window, "Move down " + first);
            _ = down.Focus(NavigationMethod.Tab);

            await UiTree.ClickAsync(down).ConfigureAwait(true);

            Assert.Equal(first, correction.Activities[1].Name);
            // At the end of the list Move down is off, so the focus goes to Move up of the same exercise.
            Assert.Same(UiTree.Find<Button>(window, "Move up " + first), window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task ACorrectedSetHasCancelAndSaveWithRoomForSave(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, WorkoutCorrectionViewModel correction) = await OpenCorrectionAsync(textScale).ConfigureAwait(true);
            await correction.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            await correction.Selected!.Sets[0].EditCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Button save = UiTree.All<Button>(window).Single(button => button.Command == correction.SaveSetCommand);
            Button cancel = UiTree.All<Button>(window).Single(button => button.Command == correction.CancelEditCommand);
            AssertRoomForSave(window, cancel, save);
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AChangedTargetHasCancelAndSaveWithRoomForSave(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(textScale).ConfigureAwait(true);
            editor.Entry.WeightText = "100";
            editor.Entry.RepsText = "5";
            await editor.SaveTargetCommand.ExecuteAsync().ConfigureAwait(true);
            await editor.Targets[0].EditCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Button save = UiTree.All<Button>(window).Single(button => button.Command == editor.SaveTargetCommand);
            Button cancel = UiTree.All<Button>(window).Single(button => button.Command == editor.CancelTargetCommand);
            AssertRoomForSave(window, cancel, save);
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
        });
    }

    /// <summary>Save keeps at least half of the row, so its label never wraps one word to a line next to a long Cancel.</summary>
    /// <param name="window">The window.</param>
    /// <param name="cancel">The Cancel button.</param>
    /// <param name="save">The Save button.</param>
    private static void AssertRoomForSave(Window window, Button cancel, Button save)
    {
        Rect cancelBox = new Rect(cancel.Bounds.Size).TransformToAABB(cancel.TransformToVisual(window)!.Value);
        Rect saveBox = new Rect(save.Bounds.Size).TransformToAABB(save.TransformToVisual(window)!.Value);
        Assert.True(saveBox.Width >= (saveBox.Right - cancelBox.Left) / 2, "Cancel leaves Save less than half of the row.");
    }

    private async Task<(Window Window, WorkoutCorrectionViewModel Correction)> OpenCorrectionAsync(double textScale)
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.All<Button>(window).Single(static button => button.DataContext is HistoryItem)).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditWorkout"))).ConfigureAwait(true);
        WorkoutCorrectionViewModel correction = Assert.IsType<WorkoutCorrectionViewModel>(navigator.Current);
        await correction.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, correction);
    }

    private async Task<(Window Window, RoutineEditorViewModel Editor)> OpenEditorAsync(double textScale)
    {
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 1400, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.Train).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditRoutineName").Replace("{0}", "Legs", StringComparison.Ordinal))).ConfigureAwait(true);
        return (window, Assert.IsType<RoutineEditorViewModel>(navigator.Current));
    }

    private static async Task AssertMenuAsync(Window window, string first, string second)
    {
        Assert.False(UiTree.Has<Button>(window, "Move down " + first));
        Assert.False(UiTree.Has<Button>(window, "Remove " + first));

        await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for " + first)).ConfigureAwait(true);

        Assert.False(UiTree.Find<Button>(window, "Move up " + first).IsEffectivelyEnabled);
        Assert.True(UiTree.Find<Button>(window, "Move down " + first).IsEffectivelyEnabled);
        Assert.Contains("destructive", UiTree.Find<Button>(window, "Remove " + first).Classes, StringComparer.Ordinal);
        Assert.Empty(TargetAudit.Run(window));
        Assert.Empty(TargetAudit.ClippedText(window));
        Assert.Empty(TargetAudit.LabelsNotInName(window));

        await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for " + second)).ConfigureAwait(true);
        Assert.False(UiTree.Has<Button>(window, "Remove " + first));
        Assert.True(UiTree.Has<Button>(window, "Remove " + second));

        await UiTree.ClickAsync(UiTree.Find<Button>(window, "Actions for " + second)).ConfigureAwait(true);
        Assert.False(UiTree.Has<Button>(window, "Remove " + second));
    }
}
