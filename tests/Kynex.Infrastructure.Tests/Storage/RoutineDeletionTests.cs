using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// The delete of a routine: it removes the routine with its activities and targets in one transaction. A workout that
/// started from the routine does not change. The weekly schedule is separate, so a planned routine stays until the user
/// removes it from the schedule.
/// </summary>
public sealed class RoutineDeletionTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public RoutineDeletionTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ADeleteRemovesTheRoutineWithItsActivitiesAndTargets()
    {
        Guid routineId = await RoutineWithTargetsAsync("Push day");
        Guid otherId = await RoutineWithTargetsAsync("Pull day");

        RoutineCommandResult result = await _store.Routines().DeleteAsync(routineId, Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        Assert.Null(await _store.Routines().FindAsync(routineId, Cancel));
        Routine other = Assert.Single(await _store.Routines().ListAsync(Cancel));
        Assert.Equal(otherId, other.Id);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine_activity"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine_target"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ADeleteRemovesTheCardioActivitiesOfTheRoutine()
    {
        Guid routineId = await RoutineWithTargetsAsync("Push day");
        Guid otherId = await RoutineWithTargetsAsync("Pull day");
        foreach (Guid id in new[] { routineId, otherId })
        {
            Assert.Equal(RoutineCommandOutcome.Applied, (await _store.Routines().AddCardioActivityAsync(id, Guid.NewGuid(), CardioType.Running, Cancel)).Outcome);
        }

        RoutineCommandResult result = await _store.Routines().DeleteAsync(routineId, Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        Assert.Null(await _store.Routines().FindAsync(routineId, Cancel));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine_cardio"));
        Assert.Equal(2, (await _store.Routines().FindAsync(otherId, Cancel))!.Activities.Count);
    }

    [Fact]
    public async Task ADeleteLeavesAWorkoutFromTheRoutineUnchanged()
    {
        Guid routineId = await RoutineWithTargetsAsync("Push day");
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession started = (await sessions.StartFromRoutineAsync(routineId, Cancel)).Session!;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(started.Id, Cancel)).Outcome);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        Assert.Equal(RoutineCommandOutcome.Applied, (await _store.Routines().DeleteAsync(routineId, Cancel)).Outcome);

        string[] changes = StoreRows.Changes(before, StoreRows.Read(_database));
        Assert.All(changes, static change => Assert.Contains(" routine", change, StringComparison.Ordinal));
        WorkoutSession? stored = await _store.Sessions().FindAsync(started.Id, Cancel);
        Assert.Equal([Measurements.Lift(80m, 8)], stored!.Activities[0].Targets);
    }

    [Fact]
    public async Task APlannedRoutineIsNotDeleted()
    {
        Guid routineId = await RoutineWithTargetsAsync("Push day");
        ScheduleCommands schedule = _store.Schedule();
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.AssignAsync(Guid.NewGuid(), routineId, DayOfWeek.Monday, Cancel));
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        RoutineCommandResult result = await _store.Routines().DeleteAsync(routineId, Cancel);

        Assert.Equal(RoutineCommandOutcome.Scheduled, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task AnUnknownRoutineIsNotFound()
    {
        _ = await RoutineWithTargetsAsync("Push day");
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        RoutineCommandResult result = await _store.Routines().DeleteAsync(Guid.NewGuid(), Cancel);

        Assert.Equal(RoutineCommandOutcome.NotFound, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task AFailedDeleteLeavesTheRoutine()
    {
        Guid routineId = await RoutineWithTargetsAsync("Push day");
        _database.Execute("CREATE TRIGGER fail_delete BEFORE DELETE ON routine BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        RoutineCommandResult result = await _store.Routines().DeleteAsync(routineId, Cancel);

        Assert.Equal(RoutineCommandOutcome.StoreFailed, result.Outcome);
        Routine? stored = await _store.Routines().FindAsync(routineId, Cancel);
        Assert.Equal([Measurements.Lift(80m, 8)], stored!.Activities[0].Targets);
        _ = Assert.Single(_logger.Entries);
    }

    private async Task<Guid> RoutineWithTargetsAsync(string name)
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, name, Cancel).ConfigureAwait(false)).Outcome);
        Guid activityId = Guid.NewGuid();
        Guid exerciseId = await Exercises.CreateAsync(_database, name + " press", MeasurementForm.WeightAndReps).ConfigureAwait(false);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, activityId, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, activityId, [Measurements.Lift(80m, 8)], Cancel).ConfigureAwait(false)).Outcome);
        return routineId;
    }
}
