using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-039: Progress reads only the workouts of its period and of the selected exercise. A choice that needs other
/// workouts reads again. A failed read shows a status, and when two choices come fast, the last one shows.
/// </summary>
public sealed class ProgressReadTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task OpeningProgressReadsThePeriodAndTheWorkoutsOfTheSelectedExerciseButNotAllWorkouts()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2);

        _workspace.Sessions.Reads.Clear();
        ProgressViewModel progress = await ShowProgressAsync();

        Assert.False(progress.IsEmpty);
        Assert.NotEmpty(progress.Records);
        Assert.Contains("list-progress-period", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.Contains("list-progress-exercise", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.DoesNotContain("list-progress", _workspace.Sessions.Reads, StringComparer.Ordinal);
        Assert.DoesNotContain("list-completed", _workspace.Sessions.Reads, StringComparer.Ordinal);
    }

    [Fact]
    public async Task AFailedReadOfAPeriodShowsTheReadStatusAndKeepsTheShownPeriod()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ProgressViewModel progress = await ShowProgressAsync();
        _ = _workspace.Sessions.FailedReads.Add("list-progress");

        await progress.Periods[2].SelectCommand.ExecuteAsync();

        Assert.True(progress.HasStatus);
        Assert.False(progress.IsEmpty);
        Assert.True(progress.Periods[0].IsSelected);
        Assert.False(progress.Periods[2].IsSelected);
    }

    [Fact]
    public async Task AFailedReadOfTheRecordsShowsTheReadStatusAndNoRecord()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _ = _workspace.Sessions.FailedReads.Add("list-progress-exercise");

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.HasStatus);
        Assert.Empty(progress.Records);
        Assert.False(progress.IsEmpty);
    }

    [Fact]
    public async Task WhenAnOlderReadEndsAfterANewerOneTheNewerChoiceStays()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(60));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.StartsWith("1 ", progress.SummaryText, StringComparison.Ordinal);
        TaskCompletionSource release = new();
        _workspace.Sessions.HeldReads.Add("list-progress", release.Task);

        Task all = progress.Periods[2].SelectCommand.ExecuteAsync();
        await progress.Periods[1].SelectCommand.ExecuteAsync();
        Assert.StartsWith("2 ", progress.SummaryText, StringComparison.Ordinal);
        release.SetResult();
        await all.ConfigureAwait(true);

        Assert.True(progress.Periods[1].IsSelected);
        Assert.False(progress.Periods[2].IsSelected);
        Assert.StartsWith("2 ", progress.SummaryText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhenAnOlderRecordsReadEndsAfterANewerOneTheRecordsOfTheNewerExerciseStay()
    {
        await RecordLiftAsync(TestWorkspace.Squat, 100m).ConfigureAwait(true);
        await RecordLiftAsync(TestWorkspace.Bench, 80m).ConfigureAwait(true);
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.Equal(["Back squat", "Bench press"], progress.Exercises.Select(static exercise => exercise.Label), StringComparer.Ordinal);
        TaskCompletionSource release = new();
        _workspace.Sessions.HeldReads.Add("list-progress-exercise", release.Task);

        Task squat = progress.Exercises[0].SelectCommand.ExecuteAsync();
        await progress.Exercises[1].SelectCommand.ExecuteAsync();
        release.SetResult();
        await squat.ConfigureAwait(true);

        Assert.True(progress.Exercises[1].IsSelected);
        DetailLine record = Assert.Single(progress.Records);
        Assert.StartsWith("80 kg × 5", record.Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WhileTheRecordsOfANewExerciseLoadTheRecordsOfTheOldExerciseDoNotShow()
    {
        await RecordLiftAsync(TestWorkspace.Squat, 100m).ConfigureAwait(true);
        await RecordLiftAsync(TestWorkspace.Bench, 80m).ConfigureAwait(true);
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.True(progress.Exercises[1].IsSelected);
        Assert.StartsWith("80 kg × 5", Assert.Single(progress.Records).Value, StringComparison.Ordinal);
        TaskCompletionSource release = new();
        _workspace.Sessions.HeldReads.Add("list-progress-exercise", release.Task);

        Task squat = progress.Exercises[0].SelectCommand.ExecuteAsync();

        Assert.True(progress.Exercises[0].IsSelected);
        Assert.Empty(progress.Records);
        release.SetResult();
        await squat.ConfigureAwait(true);
        Assert.StartsWith("100 kg × 5", Assert.Single(progress.Records).Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChoosingTheSameExerciseAgainKeepsItsRecordsDuringTheRead()
    {
        await RecordLiftAsync(TestWorkspace.Bench, 80m).ConfigureAwait(true);
        ProgressViewModel progress = await ShowProgressAsync();
        TaskCompletionSource release = new();
        _workspace.Sessions.HeldReads.Add("list-progress-exercise", release.Task);

        Task bench = progress.Exercises[0].SelectCommand.ExecuteAsync();

        Assert.StartsWith("80 kg × 5", Assert.Single(progress.Records).Value, StringComparison.Ordinal);
        release.SetResult();
        await bench.ConfigureAwait(true);
        Assert.StartsWith("80 kg × 5", Assert.Single(progress.Records).Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASuccessfulRecordsReadAfterAFailedOneTakesAwayTheReadStatus()
    {
        await RecordLiftAsync(TestWorkspace.Squat, 100m).ConfigureAwait(true);
        await RecordLiftAsync(TestWorkspace.Bench, 80m).ConfigureAwait(true);
        _ = _workspace.Sessions.FailedReads.Add("list-progress-exercise");
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.True(progress.HasStatus);

        _ = _workspace.Sessions.FailedReads.Remove("list-progress-exercise");
        await progress.Exercises[0].SelectCommand.ExecuteAsync();

        Assert.False(progress.HasStatus);
        Assert.NotEmpty(progress.Records);
    }

    private async Task RecordLiftAsync(Guid exerciseId, decimal kilograms)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, exerciseId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.True(Weight.TryFromKilograms(kilograms, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, isWarmup: false, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromHours(1));
    }

    private async Task<ProgressViewModel> ShowProgressAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(false);
        return Assert.IsType<ProgressViewModel>(_navigator.Current);
    }
}
