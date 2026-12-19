using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R5: an exercise that the user adds starts from the working sets of the last completed workout that has it. The inputs
/// show the first values, a "Last time" line shows the sets, and Kynex records no set until the user confirms it.
/// </summary>
public sealed class LastTimeScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AnAddedExerciseStartsFromLastTimeAndRecordsNoSet()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2);
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("100", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);
        Assert.True(active.LastTime.HasText);
        Assert.Equal("Last time · 5 Dec\n2 sets of 100 kg × 5", active.LastTime.Text);
        Assert.Empty(active.Selected!.Sets);
        SessionActivity stored = Assert.Single((await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!.Activities);
        Assert.Equal(2, stored.Targets.Count);
        Assert.Empty(stored.Sets);
    }

    [Fact]
    public async Task TheValuesOfTheFirstSetCarryOnAfterTheUserConfirmsIt()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2);
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);

        await active.CompleteSetCommand.ExecuteAsync();

        _ = Assert.Single(active.Selected!.Sets);
        Assert.Equal("100", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);
    }

    [Fact]
    public async Task NothingShowsWhenNoCompletedWorkoutHasTheExercise()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Bench);

        Assert.False(active.LastTime.HasText);
        Assert.Equal(string.Empty, active.LastTime.Text);
        Assert.Equal(string.Empty, active.Entry.WeightText);
    }

    [Fact]
    public async Task EqualSetsInARowAreOneGroupInSetOrder()
    {
        _ = await _workspace.FinishedWorkoutAsync([100m, 100m, 105m, 100m]);
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Last time · 5 Dec\n2 sets of 100 kg × 5\n1 set of 105 kg × 5\n1 set of 100 kg × 5", active.LastTime.Text);
    }

    [Fact]
    public async Task TheLineShowsThreeGroupsAndCountsTheRestOfTheSets()
    {
        _ = await _workspace.FinishedWorkoutAsync([100m, 100m, 102.5m, 105m, 107.5m, 110m]);
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Last time · 5 Dec\n2 sets of 100 kg × 5\n1 set of 102.5 kg × 5\n1 set of 105 kg × 5\n+2 more", active.LastTime.Text);
    }

    [Fact]
    public async Task AWorkoutOfAnEarlierYearShowsTheYear()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Last time · 5 Dec 2026\n1 set of 100 kg × 5", active.LastTime.Text);
    }

    [Fact]
    public async Task TheLineUsesTheDisplayUnit()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), TestWorkspace.Cancel);
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Last time · 5 Dec\n1 set of 220.46 lb × 5", active.LastTime.Text);
    }

    [Fact]
    public async Task TheLineStaysWhenAnotherActivityIsSelectedAndComesBack()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        Assert.False(active.LastTime.HasText);

        await active.Activities.Single(static item => string.Equals(item.Name, "Back squat", StringComparison.Ordinal)).SelectCommand.ExecuteAsync();

        Assert.Equal("Last time · 5 Dec\n1 set of 100 kg × 5", active.LastTime.Text);
    }

    [Fact]
    public async Task ASlowerEarlierReadDoesNotOverwriteTheLineOfTheLaterSelection()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        IReadOnlyList<SessionActivity> activities = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!.Activities;
        SessionActivity squat = activities.Single(static item => string.Equals(item.Exercise!.Name, "Back squat", StringComparison.Ordinal));
        SessionActivity bench = activities.Single(static item => !string.Equals(item.Exercise!.Name, "Back squat", StringComparison.Ordinal));
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["find-last-time"] = release.Task;
        Navigator navigator = new();
        LastTimePanel panel = new(_workspace.Context(navigator));

        Task slower = panel.ShowAsync(squat, WeightUnit.Kilograms);
        await panel.ShowAsync(bench, WeightUnit.Kilograms).ConfigureAwait(true);
        release.SetResult();
        await slower.ConfigureAwait(true);

        Assert.Equal(string.Empty, panel.Text);
    }

    private async Task<ActiveWorkoutViewModel> StartFreeAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
    }
}
