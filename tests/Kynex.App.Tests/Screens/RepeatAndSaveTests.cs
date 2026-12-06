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
/// AC-006 and UC-02 (`UI`): a finished workout starts again as a repeat, from the summary, from the detail and from
/// Workouts, and it becomes a routine with a name. The finished workout does not change. The name sheet closes with back
/// and Cancel, and an empty name stores nothing.
/// </summary>
public sealed class RepeatAndSaveTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task RepeatOnTheSummaryStartsAWorkoutWithTheRecordedSetsAsTargets()
    {
        WorkoutDetailViewModel summary = await FinishFreeWorkoutAsync();
        WorkoutSession finished = await FindAsync(summary.SessionId);

        await summary.RepeatCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
        WorkoutSession repeat = await FindAsync(active.SessionId);
        Assert.NotEqual(finished.Id, repeat.Id);
        Assert.Equal(finished.Activities.Select(static activity => activity.ExerciseName), repeat.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(finished.Activities[0].Sets.Select(static set => set.Measurement), repeat.Activities[0].Targets);
        Assert.Empty(repeat.Activities[0].Sets);
        await AssertUnchangedAsync(finished);
    }

    [Fact]
    public async Task RepeatOnTheDetailStartsAWorkoutAndBackDoesNotEndIt()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutDetailViewModel detail = await OpenDetailAsync();

        await detail.RepeatCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
        Assert.NotEqual(sessionId, active.SessionId);
        Assert.True(await _navigator.GoBackAsync());
        _ = Assert.IsType<HomeViewModel>(_navigator.Current);
        Assert.Equal(active.SessionId, (await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel))!.Id);
    }

    [Fact]
    public async Task RepeatWhileAWorkoutIsOpenOpensTheOpenWorkout()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        Guid open = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        WorkoutDetailViewModel detail = await OpenDetailAsync();

        await detail.RepeatCommand.ExecuteAsync();

        Assert.Equal(open, Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current).SessionId);
    }

    [Fact]
    public async Task WorkoutsOffersARepeatOfTheNewestFinishedWorkout()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromHours(2));
        Guid newest = await _workspace.FinishedWorkoutAsync(sets: 3);
        await _navigator.StartAsync(_workspace.Context(_navigator));
        await _navigator.ShowTabAsync(Tab.Workouts);
        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(_navigator.Current);

        Assert.True(workouts.HasLastWorkout);
        Assert.Equal("[LastWorkout]", workouts.LastWorkoutText);
        await workouts.RepeatLastCommand.ExecuteAsync();

        WorkoutSession repeat = await FindAsync(Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current).SessionId);
        WorkoutSession source = await FindAsync(newest);
        Assert.Equal(source.Activities[0].Sets.Select(static set => set.Measurement), repeat.Activities[0].Targets);
    }

    [Fact]
    public async Task WorkoutsHasNoRepeatBeforeTheFirstFinishedWorkout()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator));
        await _navigator.ShowTabAsync(Tab.Workouts);
        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(_navigator.Current);

        Assert.False(workouts.HasLastWorkout);
        Assert.False(workouts.RepeatLastCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task WorkoutsReadsOnlyTheNewestFinishedWorkoutAndNotTheHistory()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        await _navigator.StartAsync(_workspace.Context(_navigator));
        _workspace.Sessions.Reads.Clear();

        await _navigator.ShowTabAsync(Tab.Workouts);

        Assert.True(Assert.IsType<WorkoutsViewModel>(_navigator.Current).HasLastWorkout);
        Assert.Contains("find-newest-completed", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.DoesNotContain("list-completed", _workspace.Sessions.Reads, StringComparer.Ordinal);
    }

    [Fact]
    public async Task AFailedReadOfTheLastWorkoutKeepsTheRoutineList()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(Guid.NewGuid(), "Legs", TestWorkspace.Cancel)).Outcome);
        _ = _workspace.Sessions.FailedReads.Add("find-newest-completed");
        _ = _workspace.Sessions.FailedReads.Add("list-completed");
        await _navigator.StartAsync(_workspace.Context(_navigator));

        await _navigator.ShowTabAsync(Tab.Workouts);

        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(_navigator.Current);
        Assert.Equal("Legs", Assert.Single(workouts.Routines).Name);
        Assert.False(workouts.HasLastWorkout);
        Assert.Equal("[StatusReadFailed]", workouts.Status);
    }

    [Fact]
    public async Task SaveAsRoutineStoresARoutineWithTheActivitiesAndTargetsAndStartsAfterARestart()
    {
        WorkoutDetailViewModel summary = await FinishFreeWorkoutAsync();
        WorkoutSession finished = await FindAsync(summary.SessionId);

        await summary.SaveAsRoutineCommand.ExecuteAsync();
        Assert.True(summary.NameSheet.IsOpen);
        Assert.True(summary.HasOverlay);
        Assert.False(summary.ShowsDetail);
        summary.NameSheet.NameText = "  Leg day  ";
        await summary.NameSheet.SaveCommand.ExecuteAsync();

        Assert.False(summary.NameSheet.IsOpen);
        Assert.True(summary.ShowsDetail);
        Assert.True(summary.HasSavedText);
        Assert.Equal("[RoutineSaved]", summary.SavedText);
        Routine routine = Assert.Single(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel));
        Assert.Equal("Leg day", routine.Name);
        Assert.Equal(finished.Activities[0].Sets.Select(static set => set.Measurement), routine.Activities[0].Targets);
        await AssertUnchangedAsync(finished);

        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await navigator.ShowTabAsync(Tab.Workouts);
        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(navigator.Current);
        await Assert.Single(workouts.Routines).StartCommand.ExecuteAsync();
        WorkoutSession started = (await _workspace.Services.Sessions.FindAsync(Assert.IsType<ActiveWorkoutViewModel>(navigator.Current).SessionId, TestWorkspace.Cancel))!;
        Assert.Equal(routine.Activities[0].Targets, started.Activities[0].Targets);
    }

    [Fact]
    public async Task SaveAsRoutineOnTheDetailStoresTheRoutine()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutDetailViewModel detail = await OpenDetailAsync();

        await detail.SaveAsRoutineCommand.ExecuteAsync();
        detail.NameSheet.NameText = "Squats";
        await detail.NameSheet.SaveCommand.ExecuteAsync();

        Assert.Equal("Squats", Assert.Single(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel)).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnEmptyNameShowsAnErrorAndStoresNothing(string name)
    {
        WorkoutDetailViewModel summary = await FinishFreeWorkoutAsync();
        await summary.SaveAsRoutineCommand.ExecuteAsync();
        summary.NameSheet.NameText = name;

        await summary.NameSheet.SaveCommand.ExecuteAsync();

        Assert.True(summary.NameSheet.IsOpen);
        Assert.Equal("[RoutineNameRequired]", summary.NameSheet.NameError);
        Assert.Empty(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel));
        summary.NameSheet.NameText = "Legs";
        Assert.False(summary.NameSheet.HasNameError);
    }

    [Fact]
    public async Task BackAndCloseShutTheNameSheetAndStoreNothing()
    {
        WorkoutDetailViewModel summary = await FinishFreeWorkoutAsync();
        await summary.SaveAsRoutineCommand.ExecuteAsync();
        summary.NameSheet.NameText = "Legs";

        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(summary, _navigator.Current);
        Assert.False(summary.NameSheet.IsOpen);
        await summary.SaveAsRoutineCommand.ExecuteAsync();
        Assert.Equal(string.Empty, summary.NameSheet.NameText);
        summary.NameSheet.CloseCommand.Execute(parameter: null);
        Assert.False(summary.HasOverlay);
        Assert.Empty(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel));
    }

    [Fact]
    public async Task AFailedSaveKeepsTheSheetAndTheName()
    {
        WorkoutDetailViewModel summary = await FinishFreeWorkoutAsync();
        await summary.SaveAsRoutineCommand.ExecuteAsync();
        summary.NameSheet.NameText = "Legs";
        _workspace.Sessions.FailUpdates = true;

        await summary.NameSheet.SaveCommand.ExecuteAsync();

        Assert.True(summary.NameSheet.IsOpen);
        Assert.Equal("Legs", summary.NameSheet.NameText);
        Assert.Equal("[StatusSaveFailed]", summary.NameSheet.NameError);
        Assert.False(summary.HasSavedText);
    }

    private async Task<WorkoutDetailViewModel> FinishFreeWorkoutAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await Assert.IsType<HomeViewModel>(_navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(false);
        foreach ((string weight, string reps) in new[] { ("100", "5"), ("105", "3") })
        {
            active.Entry.WeightText = weight;
            active.Entry.RepsText = reps;
            await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
            _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        }

        await active.AddExerciseAsync(TestWorkspace.PullUp).ConfigureAwait(false);
        await active.FinishCommand.ExecuteAsync().ConfigureAwait(false);
        await active.Confirmation!.ConfirmCommand.ExecuteAsync().ConfigureAwait(false);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    private async Task<WorkoutDetailViewModel> OpenDetailAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        HistoryViewModel history = Assert.IsType<HistoryViewModel>(_navigator.Current);
        await history.Workouts()[0].OpenCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    private async Task<WorkoutSession> FindAsync(Guid sessionId)
    {
        WorkoutSession? session = await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false);
        return Assert.IsType<WorkoutSession>(session);
    }

    private async Task AssertUnchangedAsync(WorkoutSession before)
    {
        WorkoutSession after = await FindAsync(before.Id).ConfigureAwait(false);
        Assert.Equal(WorkoutSessionState.Completed, after.State);
        Assert.Equal(before.Revision, after.Revision);
        Assert.Equal(before.ActivePeriods, after.ActivePeriods);
        Assert.Equal(before.Activities.Select(static activity => activity.Id), after.Activities.Select(static activity => activity.Id));
        IEnumerable<WorkingSet> beforeSets = before.Activities.SelectMany(static activity => activity.Sets);
        Assert.Equal(beforeSets, after.Activities.SelectMany(static activity => activity.Sets));
    }
}
