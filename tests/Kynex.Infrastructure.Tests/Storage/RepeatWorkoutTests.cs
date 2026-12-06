using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class RepeatWorkoutTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public RepeatWorkoutTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ARepeatHasTheActivitiesInOrderWithTheRecordedSetsAsTargets()
    {
        WorkoutSession previous = await FinishedWorkoutAsync();
        _clock.Advance(TimeSpan.FromDays(3));

        SessionCommandResult result = await _store.Sessions().RepeatAsync(previous.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(result.Session!.Id, Cancel);
        Assert.NotNull(reopened);
        Assert.NotEqual(previous.Id, reopened.Id);
        Assert.Equal(WorkoutSessionState.Active, reopened.State);
        Assert.Equal(previous.Activities.Select(static activity => activity.Exercise), reopened.Activities.Select(static activity => activity.Exercise));
        Assert.Equal(previous.Activities[0].Sets.Select(static set => set.Measurement), reopened.Activities[0].Targets);
        Assert.Empty(reopened.Activities[1].Targets);
        Assert.All(reopened.Activities, static activity => Assert.Empty(activity.Sets));
        Assert.Empty(reopened.Activities.Select(static activity => activity.Id).Intersect(previous.Activities.Select(static activity => activity.Id)));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ARepeatLeavesOutTheWarmUpSetsSoThatNoWarmUpBecomesAWorkingTarget()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, squat, Guid.NewGuid(), Measurements.Lift(40m, 8), isWarmup: true, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, squat, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await sessions.RepeatAsync(sessionId, Cancel);

        Assert.Equal([Measurements.Lift(100m, 5)], result.Session!.Activities[0].Targets);
    }

    [Fact]
    public async Task ARepeatAndItsEditsLeaveThePreviousWorkoutUnchanged()
    {
        WorkoutSession previous = await FinishedWorkoutAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession repeat = (await sessions.RepeatAsync(previous.Id, Cancel)).Session!;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(repeat.Id, repeat.Activities[0].Id, Guid.NewGuid(), Measurements.Lift(90m, 3), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveActivityAsync(repeat.Id, repeat.Activities[1].Id, Cancel)).Outcome);

        WorkoutSession? stored = await _store.Sessions().FindAsync(previous.Id, Cancel);

        Assert.NotNull(stored);
        Assert.Equal(WorkoutSessionState.Completed, stored.State);
        Assert.Equal(previous.Activities.Select(static activity => activity.Id), stored.Activities.Select(static activity => activity.Id));
        Assert.Equal(previous.Activities[0].Sets, stored.Activities[0].Sets);
    }

    [Fact]
    public async Task AWorkoutWithAnArchivedExerciseIsStillRepeated()
    {
        WorkoutSession previous = await FinishedWorkoutAsync();
        Guid archived = previous.Activities[0].Exercise!.ExerciseId!.Value;
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().ArchiveAsync(archived, Cancel)).Outcome);

        SessionCommandResult result = await _store.Sessions().RepeatAsync(previous.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(previous.Activities[0].Exercise, result.Session!.Activities[0].Exercise);
    }

    [Fact]
    public async Task ARepeatReturnsTheOpenSession()
    {
        WorkoutSession previous = await FinishedWorkoutAsync();
        Guid open = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        SessionCommandResult result = await _store.Sessions().RepeatAsync(previous.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.AlreadyOpen, result.Outcome);
        Assert.Equal(open, result.Session!.Id);
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    [Fact]
    public async Task ARepeatOfAnUnknownWorkoutReportsNotFound()
    {
        SessionCommandResult result = await _store.Sessions().RepeatAsync(Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    [Fact]
    public async Task ADiscardedWorkoutIsNotRepeated()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid discarded = (await sessions.StartAsync(Cancel)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DiscardAsync(discarded, Cancel)).Outcome);

        SessionCommandResult result = await sessions.RepeatAsync(discarded, Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidState, result.Outcome);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>A completed workout: a lift with two sets and a row with no sets.</summary>
    private async Task<WorkoutSession> FinishedWorkoutAsync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps).ConfigureAwait(false), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), await Exercises.CreateAsync(_database, "Row", MeasurementForm.WeightAndReps).ConfigureAwait(false), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, squat, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, squat, Guid.NewGuid(), Measurements.Lift(105m, 3), Cancel).ConfigureAwait(false)).Outcome);
        SessionCommandResult completed = await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, completed.Outcome);
        return completed.Session!;
    }
}
