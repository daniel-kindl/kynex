using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R24 (view): the routine editor offers "Count on past the target" only for an exercise measured in time, and saves the choice at once.</summary>
public sealed class RoutineEditorTimerViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TheSettingShowsForATimedExerciseAndSavesWhenChecked()
    {
        return Ui.RunAsync(async () =>
        {
            Guid plank = BuiltInIds.Of("plank");
            (Window window, _) = await OpenEditorAsync(plank).ConfigureAwait(true);

            CheckBox box = UiTree.Find<CheckBox>(window, UiTree.Text("CountOnPastTarget"));
            Assert.True(box.IsEffectivelyVisible);
            Assert.False(box.IsChecked);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("TimerTitle"));

            box.IsChecked = true;
            await UiTree.WaitAsync().ConfigureAwait(true);

            // The store write runs apart from the UI thread, so wait for it.
            bool stored = false;
            for (int attempt = 0; attempt < 200 && !stored; attempt++)
            {
                stored = await _workspace.Services.TimedSets.GetOvertimeAsync(plank, TestWorkspace.Cancel).ConfigureAwait(true);
                if (!stored)
                {
                    await Task.Delay(25, TestWorkspace.Cancel).ConfigureAwait(true);
                }
            }

            Assert.True(stored);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Routine-timer-320x640-100");
        });
    }

    [Fact]
    public Task TheSettingShowsTheStoredChoice()
    {
        return Ui.RunAsync(async () =>
        {
            Guid carry = BuiltInIds.Of("farmers-carry");
            _ = await _workspace.Services.TimedSets.SetOvertimeAsync(carry, countsOn: true, TestWorkspace.Cancel).ConfigureAwait(true);

            (Window window, _) = await OpenEditorAsync(carry).ConfigureAwait(true);

            Assert.True(UiTree.Find<CheckBox>(window, UiTree.Text("CountOnPastTarget")).IsChecked);
        });
    }

    [Fact]
    public Task TheSettingIsHiddenForAnExerciseMeasuredInReps()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await OpenEditorAsync(TestWorkspace.Squat).ConfigureAwait(true);

            Assert.DoesNotContain(UiTree.All<CheckBox>(window), static box => box.IsEffectivelyVisible);
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("TimerTitle")));
        });
    }

    private async Task<(Window Window, RoutineEditorViewModel Editor)> OpenEditorAsync(Guid exerciseId)
    {
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, "Core", TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), exerciseId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.Train).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditRoutineName").Replace("{0}", "Core", StringComparison.Ordinal))).ConfigureAwait(true);
        RoutineEditorViewModel editor = Assert.IsType<RoutineEditorViewModel>(navigator.Current);
        Assert.Equal(routineId, editor.RoutineId);
        return (window, editor);
    }
}
