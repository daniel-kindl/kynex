using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>The lists that Home, Workouts and History show (AC-058).</summary>
public sealed class ListQueryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public ListQueryTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AnEmptyStoreHasNoRoutinesAndNoFinishedWorkouts()
    {
        Assert.Empty(await _store.Routines().ListAsync(Cancel));
        Assert.Empty(await _store.Sessions().ListCompletedAsync(Cancel));
    }

    [Fact]
    public async Task TheListsAndTheDisplayUnitsAreReadsThatStartNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());

        _ = await new WorkoutSessionCommands(counting, _clock).ListCompletedAsync(Cancel);
        _ = await new RoutineCommands(counting).ListAsync(Cancel);
        _ = await new TrainingSettingsCommands(counting).GetDisplayUnitsAsync(Cancel);

        Assert.Equal(0, counting.Updates);
        Assert.Equal(3, counting.Reads);
    }

    [Fact]
    public async Task RoutinesAreInNameOrderWithoutRegardToCase()
    {
        RoutineCommands routines = _store.Routines();
        Guid legs = Guid.NewGuid();
        Guid arms = Guid.NewGuid();
        Guid back = Guid.NewGuid();
        _ = await routines.CreateAsync(legs, "Legs", Cancel);
        _ = await routines.CreateAsync(arms, "arms", Cancel);
        _ = await routines.CreateAsync(back, "Back", Cancel);
        _ = await routines.AddActivityAsync(arms, Guid.NewGuid(), Squat, Cancel);

        IReadOnlyList<Routine> listed = await _store.Routines().ListAsync(Cancel);

        Assert.Equal([arms, back, legs], listed.Select(static routine => routine.Id));
        _ = Assert.Single(listed[0].Activities);
    }

    [Fact]
    public async Task FinishedWorkoutsAreNewestFirstWithTheirActivitiesAndSets()
    {
        Guid older = await FinishedWorkoutAsync(sets: 1);
        _clock.Advance(TimeSpan.FromDays(1));
        Guid newer = await FinishedWorkoutAsync(sets: 2);

        IReadOnlyList<WorkoutSession> listed = await _store.Sessions().ListCompletedAsync(Cancel);

        Assert.Equal([newer, older], listed.Select(static session => session.Id));
        Assert.Equal(2, Assert.Single(listed[0].Activities).Sets.Count);
        Assert.All(listed, static session => Assert.Equal(WorkoutSessionState.Completed, session.State));
    }

    [Fact]
    public async Task AnOpenOrDiscardedWorkoutIsNotFinished()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid discarded = (await sessions.StartAsync(Cancel)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DiscardAsync(discarded, Cancel)).Outcome);
        _ = await sessions.StartAsync(Cancel);

        Assert.Empty(await _store.Sessions().ListCompletedAsync(Cancel));
    }

    [Fact]
    public async Task TheNewestFinishedWorkoutIsTheFirstOfTheListWithItsSets()
    {
        Assert.Null(await _store.Sessions().FindNewestCompletedAsync(Cancel));
        _ = await FinishedWorkoutAsync(sets: 1);
        _clock.Advance(TimeSpan.FromDays(1));
        Guid newer = await FinishedWorkoutAsync(sets: 2);
        _ = await _store.Sessions().StartAsync(Cancel);

        WorkoutSession? newest = await _store.Sessions().FindNewestCompletedAsync(Cancel);

        Assert.Equal(newer, newest?.Id);
        Assert.Equal(2, Assert.Single(newest!.Activities).Sets.Count);
    }

    [Fact]
    public async Task TheNewestFinishedWorkoutIsAReadThatStartsNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());

        _ = await new WorkoutSessionCommands(counting, _clock).FindNewestCompletedAsync(Cancel);

        Assert.Equal(0, counting.Updates);
        Assert.Equal(1, counting.Reads);
    }

    private static Guid Squat => BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<Guid> FinishedWorkoutAsync(int sets)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        for (int index = 0; index < sets; index++)
        {
            _clock.Advance(TimeSpan.FromMinutes(2));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }
}
