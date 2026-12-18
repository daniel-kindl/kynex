using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R5, R8 (UI): the set log of a strength exercise. The planned sets are a plan and never a record. A done set opens in place.
/// A set shows as saved only after the store commits it. After the last planned set, a button leads to the next activity.
/// </summary>
public sealed class ActiveSetLogTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private Navigator? _navigator;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task PlannedSetsAreTheTargetsAfterTheCurrentSetAndNeverRecorded()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(3);

        Assert.Equal(["Set 2", "Set 3"], active.PlannedSets.Select(static planned => planned.Number), StringComparer.Ordinal);
        Assert.Equal(["100 kg × 5", "100 kg × 5"], active.PlannedSets.Select(static planned => planned.Values), StringComparer.Ordinal);
        Assert.Equal(["Set 2, planned, 100 kg × 5", "Set 3, planned, 100 kg × 5"], active.PlannedSets.Select(static planned => planned.Name), StringComparer.Ordinal);
        Assert.True(active.HasPlannedSets);
        Assert.Empty(active.Selected!.Sets);
        Assert.Empty(Assert.Single((await SessionAsync(active)).Activities).Sets);

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Equal(["Set 3"], active.PlannedSets.Select(static planned => planned.Number), StringComparer.Ordinal);
        Assert.Equal("Set 2", active.EntryTitle);
        _ = Assert.Single(active.Selected!.Sets);
    }

    [Fact]
    public async Task NoPlannedSetsShowWhenTheExerciseHasNoTargetsOrAllAreDone()
    {
        ActiveWorkoutViewModel none = await StartWithAsync(TestWorkspace.Bench);
        Assert.False(none.HasPlannedSets);
        Assert.Empty(none.PlannedSets);

        ActiveWorkoutViewModel done = await StartWithTargetsAsync(2);
        await done.CompleteSetCommand.ExecuteAsync();
        await done.CompleteSetCommand.ExecuteAsync();

        Assert.False(done.HasPlannedSets);
        Assert.Empty(done.PlannedSets);
    }

    [Fact]
    public async Task TheSubtitleHasThePositionOfTheExercise()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);
        Assert.Equal("Exercise 1 of 2", active.PositionText);

        await active.Activities[1].SelectCommand.ExecuteAsync();

        Assert.Equal("Exercise 2 of 2", active.PositionText);
    }

    [Fact]
    public async Task ATapOnADoneSetOpensItInPlaceAndASecondTapClosesIt()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "105", "4");

        await active.Selected!.Sets[1].EditCommand.ExecuteAsync();

        Assert.True(active.HasOpenSet);
        Assert.Same(active.Selected.Sets[1], active.OpenSet);
        Assert.True(active.Selected.Sets[1].IsOpen);
        Assert.False(active.Selected.Sets[0].IsOpen);
        Assert.Equal("105", active.Editor.WeightText);
        Assert.Equal("4", active.Editor.RepsText);
        Assert.Equal("Edit Set 2, 105 kg × 4", active.Selected.Sets[1].EditName);

        await active.Selected.Sets[1].EditCommand.ExecuteAsync();

        Assert.False(active.HasOpenSet);
        Assert.False(active.Selected.Sets[1].IsOpen);
    }

    [Fact]
    public async Task OnlyOneDoneSetIsOpenAtATime()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "105", "4");

        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        await active.Selected.Sets[1].EditCommand.ExecuteAsync();

        Assert.Equal([false, true], active.Selected.Sets.Select(static set => set.IsOpen));
        Assert.Equal("105", active.Editor.WeightText);
    }

    [Fact]
    public async Task SaveWritesACorrectionKeepsTheSetsPlaceAndLeavesTheCurrentSetAlone()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "100", "5");
        active.Entry.WeightText = "120";
        SetItem first = active.Selected!.Sets[0];
        await first.EditCommand.ExecuteAsync();
        active.Editor.WeightText = "105";

        await active.Selected.Sets[0].SaveCommand!.ExecuteAsync();

        Assert.False(active.HasOpenSet);
        WorkingSet[] sets = [.. Assert.Single((await SessionAsync(active)).Activities).Sets];
        Assert.Equal(first.SetId, sets[0].Id);
        Assert.Equal(105m, sets[0].Measurement.Weight!.Kilograms);
        Assert.Equal(100m, sets[1].Measurement.Weight!.Kilograms);
        Assert.Equal("120", active.Entry.WeightText);
        Assert.Equal("Save set 1", first.SaveLabel);
    }

    [Fact]
    public async Task AnInvalidValueKeepsTheSetOpenAndShowsTheInputStatus()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "heavy";

        await active.Selected.Sets[0].SaveCommand!.ExecuteAsync();

        Assert.True(active.HasOpenSet);
        Assert.True(active.HasInputStatus);
        Assert.Equal(100m, Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets).Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task CancelClosesTheOpenSetAndChangesNothing()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "500";

        await active.CloseOpenSetCommand.ExecuteAsync();

        Assert.False(active.HasOpenSet);
        Assert.Equal(100m, Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets).Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task DeleteStillAsksFirstAndClosesTheOpenSet()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();

        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        Confirmation question = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.True(question.IsDestructive);
        await question.CancelCommand.ExecuteAsync();
        Assert.True(active.HasOpenSet);
        _ = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);

        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.False(active.HasOpenSet);
        Assert.Empty(active.Selected!.Sets);
    }

    [Fact]
    public async Task BackClosesTheOpenSetFirst()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        Assert.False(active.HasOverlay);
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        Assert.True(active.HasOverlay);

        Assert.True(active.TryCloseOverlay());

        Assert.False(active.HasOpenSet);
        Assert.False(active.HasOverlay);
        Assert.False(active.TryCloseOverlay());
    }

    [Fact]
    public async Task WhileADoneSetIsOpenTheCurrentSetIsOneLineAndCompleteSetIsOff()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        Assert.True(active.ShowsCurrentSet);
        Assert.False(active.ShowsCollapsedSet);
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));

        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();

        Assert.False(active.ShowsCurrentSet);
        Assert.True(active.ShowsCollapsedSet);
        Assert.Equal("Set 2 · in progress", active.CollapsedSetText);
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        await active.CompleteSetCommand.ExecuteAsync();
        _ = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);

        await active.CloseOpenSetCommand.ExecuteAsync();
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TheOpenSetStaysOpenAfterAReloadAndClosesWhenTheExerciseChanges()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "110";

        await active.AddRestCommand.ExecuteAsync();

        Assert.True(active.HasOpenSet);
        Assert.True(active.Selected!.Sets[0].IsOpen);
        Assert.Equal("110", active.Editor.WeightText);

        await active.Activities[1].SelectCommand.ExecuteAsync();

        Assert.False(active.HasOpenSet);
    }

    [Fact]
    public async Task WhileTheStoreCommitsASetTheButtonSaysSavingAndTheSetHasNoRowYet()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;
        Assert.Equal("Complete set", active.CompleteSetLabel);

        Task saving = active.CompleteSetCommand.ExecuteAsync();

        Assert.True(active.IsSaving);
        Assert.Equal("Saving set 1", active.CompleteSetLabel);
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.Empty(active.Selected!.Sets);
        Assert.False(active.HasDoneSets);

        gate.SetResult();
        await saving.ConfigureAwait(true);

        Assert.False(active.IsSaving);
        Assert.Equal("Complete set", active.CompleteSetLabel);
        _ = Assert.Single(active.Selected!.Sets);
        Assert.True(active.HasDoneSets);
    }

    [Fact]
    public async Task AFailedCommitEndsTheSavingStateAndRecordsNothing()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        _workspace.Sessions.FailUpdates = true;

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.False(active.IsSaving);
        Assert.True(active.HasStatus);
        Assert.Empty(active.Selected!.Sets);
    }

    [Fact]
    public async Task AfterTheLastPlannedSetNextSelectsTheNextActivityAndTheCurrentSetStays()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(2);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.False(active.ShowsNextStep);

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.True(active.ShowsNextStep);
        Assert.Equal("Next: Bench press", active.NextStepLabel);
        Assert.True(active.ShowsCurrentSet);
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.Equal("100", active.Entry.WeightText);
        Assert.Equal("5", active.Entry.RepsText);

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.False(active.ShowsNextStep);
    }

    [Fact]
    public async Task OnTheLastActivityTheButtonIsFinishWorkoutAndAsksFirst()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(1);
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.True(active.ShowsNextStep);
        Assert.Equal("[Finish]", active.NextStepLabel);

        await active.NextStepCommand.ExecuteAsync();

        Confirmation question = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.False(question.IsDestructive);
    }

    [Fact]
    public async Task AnExerciseWithoutTargetsHasNoNextButton()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);
        await CompleteAsync(active, "100", "5");

        Assert.False(active.ShowsNextStep);
        Assert.False(active.IsAheadVisible);
    }

    [Fact]
    public async Task TheSheetShowsProgressWhenTheActivityHasTargets()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(3);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();

        Assert.Equal("0 of 3 sets", active.Activities[0].Detail);
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.Equal("1 of 3 sets", active.Activities[0].Detail);
        Assert.Equal(3, active.Activities[0].TargetCount);
        Assert.Equal("0", active.Activities[1].Detail);
        Assert.Equal(0, active.Activities[1].TargetCount);
    }

    [Fact]
    public async Task TheSheetProgressUsesTheSingularForOneTarget()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(1);

        Assert.Equal("0 of 1 set", active.Activities[0].Detail);
    }

    [Fact]
    public async Task WhileASaveRunsNoDoneSetOpensAndCompleteSetAndNextAreOffAndTheDraftSurvives()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(2);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "105";
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task saving = active.Selected.Sets[0].SaveCommand!.ExecuteAsync();

        Assert.False(active.Selected.Sets[1].EditCommand.CanExecute(parameter: null));
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.False(active.NextStepCommand.CanExecute(parameter: null));
        await active.Selected.Sets[1].EditCommand.ExecuteAsync();
        Assert.Same(active.Selected.Sets[0], active.OpenSet);
        Assert.Equal("105", active.Editor.WeightText);

        gate.SetResult();
        await saving.ConfigureAwait(true);

        Assert.False(active.HasOpenSet);
        Assert.Equal(105m, Assert.Single((await SessionAsync(active)).Activities, static activity => activity.Sets.Count == 2).Sets[0].Measurement.Weight!.Kilograms);
        Assert.True(active.Selected!.Sets[1].EditCommand.CanExecute(parameter: null));
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.True(active.NextStepCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task WhileADeleteRunsNoOtherDoneSetOpens()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "105", "4");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task deleting = active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.False(active.Selected.Sets[1].EditCommand.CanExecute(parameter: null));
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        gate.SetResult();
        await deleting.ConfigureAwait(true);
        Assert.False(active.HasOpenSet);
        Assert.Equal(["105 kg × 4"], active.Selected!.Sets.Select(static set => set.Values), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AFailedDeleteKeepsTheEditorOpenWithItsValuesAndARetryDuringRestDeletes()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        Assert.True(active.IsRestRunning);
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "111";
        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.True(active.HasStatus);
        Assert.True(active.HasOpenSet);
        Assert.True(active.Selected!.Sets[0].IsOpen);
        Assert.Equal("111", active.Editor.WeightText);
        _ = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);

        _workspace.Sessions.FailUpdates = false;
        Assert.True(active.IsRestRunning);
        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.False(active.HasOpenSet);
        Assert.Empty(active.Selected!.Sets);
        Assert.Empty(Assert.Single((await SessionAsync(active)).Activities).Sets);
    }

    [Fact]
    public async Task WarmUpTurnsOffWhenTheExerciseChangesThroughNextAndThroughTheSheet()
    {
        ActiveWorkoutViewModel active = await StartWithTargetsAsync(1);
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await CompleteAsync(active, "100", "5");
        active.IsWarmup = true;

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.False(active.IsWarmup);

        active.IsWarmup = true;
        await active.Activities[0].SelectCommand.ExecuteAsync();

        Assert.False(active.IsWarmup);
        active.IsWarmup = true;
        await active.AddRestCommand.ExecuteAsync();
        Assert.True(active.IsWarmup);
    }

    [Fact]
    public async Task BackIsConsumedWhileACorrectionWritesSoAFailedWriteKeepsTheDraft()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "105";
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task saving = active.Selected.Sets[0].SaveCommand!.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        Assert.True(active.TryCloseOverlay());
        Assert.False(active.CloseOpenSetCommand.CanExecute(parameter: null));
        await active.CloseOpenSetCommand.ExecuteAsync();
        Assert.True(active.HasOpenSet);

        gate.SetResult();
        await saving.ConfigureAwait(true);

        Assert.True(active.HasStatus);
        Assert.True(active.HasOpenSet);
        Assert.Equal("105", active.Editor.WeightText);
        Assert.True(active.CloseOpenSetCommand.CanExecute(parameter: null));
        Assert.True(active.TryCloseOverlay());
        Assert.False(active.HasOpenSet);
    }

    [Fact]
    public async Task BackIsConsumedWhileADeleteWritesAndTheInputsOfBothSetsAreLocked()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Editor.WeightText = "111";
        await active.Selected.Sets[0].RemoveCommand.ExecuteAsync();
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task deleting = active.Confirmation!.ConfirmCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        Assert.True(active.TryCloseOverlay());
        Assert.True(active.HasOpenSet);
        Assert.True(active.Entry.IsLocked);
        Assert.True(active.Editor.IsLocked);

        gate.SetResult();
        await deleting.ConfigureAwait(true);

        Assert.True(active.HasOpenSet);
        Assert.Equal("111", active.Editor.WeightText);
        Assert.False(active.Entry.IsLocked);
        Assert.False(active.Editor.IsLocked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BackDuringANewSetSaveStaysOnTheScreenAndKeepsTheDraft(bool fails)
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "123";
        active.Entry.RepsText = "4";
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task saving = active.CompleteSetCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = fails;

        Assert.True(await _navigator!.GoBackAsync());
        Assert.Same(active, _navigator.Current);
        Assert.Equal("123", active.Entry.WeightText);

        gate.SetResult();
        await saving.ConfigureAwait(true);

        Assert.Same(active, _navigator.Current);
        Assert.Equal(fails, active.HasStatus);
        Assert.Equal("123", active.Entry.WeightText);
        Assert.Equal(fails ? 0 : 1, active.Selected!.Sets.Count);
    }

    [Fact]
    public async Task ASuccessfulDeleteKeepsTheUnsavedValuesOfTheCurrentSet()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "100", "5");
        active.Entry.WeightText = "777";
        active.Entry.RepsText = "9";
        await active.Selected!.Sets[0].RemoveCommand.ExecuteAsync();

        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        _ = Assert.Single(active.Selected!.Sets);
        Assert.Equal("777", active.Entry.WeightText);
        Assert.Equal("9", active.Entry.RepsText);
        Assert.Equal("Set 2", active.EntryTitle);
    }

    private static async Task CompleteAsync(ActiveWorkoutViewModel active, string weight, string reps)
    {
        active.Entry.WeightText = weight;
        active.Entry.RepsText = reps;
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
        Assert.False(active.HasStatus, active.Status);
    }

    private async Task<WorkoutSession> SessionAsync(ActiveWorkoutViewModel active)
    {
        return (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }

    /// <summary>Starts a workout with back squat after a finished workout with this many sets, so the squat has that many targets.</summary>
    /// <param name="targets">The number of sets of the finished workout.</param>
    /// <returns>The active workout.</returns>
    private async Task<ActiveWorkoutViewModel> StartWithTargetsAsync(int targets)
    {
        _ = await _workspace.FinishedWorkoutAsync(targets).ConfigureAwait(false);
        return await StartWithAsync(TestWorkspace.Squat).ConfigureAwait(false);
    }

    private async Task<ActiveWorkoutViewModel> StartWithAsync(params Guid[] exercises)
    {
        Navigator navigator = new();
        _navigator = navigator;
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        foreach (Guid exercise in exercises)
        {
            await active.AddExerciseAsync(exercise).ConfigureAwait(false);
        }

        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(false);
        return active;
    }
}
