using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class RoutineCardioTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 6, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public RoutineCardioTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AMixedRoutineKeepsTheOrderAndTheCardioTypesAfterAReopen()
    {
        (Guid routineId, Guid[] ids) = await MixedRoutineAsync();

        Routine reopened = (await _store.Routines().FindAsync(routineId, Cancel))!;

        Assert.Equal(ids, reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal([CardioType.IndoorCycling, null, CardioType.Running], reopened.Activities.Select(static activity => activity.CardioType));
        Assert.Equal("Back squat", reopened.Activities[1].Exercise?.Name);
        Assert.Equal([Measurements.Lift(100m, 5)], reopened.Activities[1].Targets);
        Assert.Null(reopened.Activities[0].Exercise);
        Assert.Null(reopened.Activities[2].Exercise);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AMovedAndARemovedCardioActivityAreStoredInTheNewOrder()
    {
        (Guid routineId, Guid[] ids) = await MixedRoutineAsync();
        RoutineCommands routines = _store.Routines();

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routineId, ids[2], 0, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routineId, ids[0], 2, Cancel)).Outcome);

        Routine moved = (await _store.Routines().FindAsync(routineId, Cancel))!;
        Assert.Equal([ids[2], ids[1], ids[0]], moved.Activities.Select(static activity => activity.Id));
        Assert.Equal([CardioType.Running, null, CardioType.IndoorCycling], moved.Activities.Select(static activity => activity.CardioType));

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routineId, ids[2], Cancel)).Outcome);

        Routine removed = (await _store.Routines().FindAsync(routineId, Cancel))!;
        Assert.Equal([ids[1], ids[0]], removed.Activities.Select(static activity => activity.Id));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine_cardio;"));
    }

    [Fact]
    public async Task ARefusedChangeToACardioActivityLeavesTheRoutineAsItWas()
    {
        (Guid routineId, Guid[] ids) = await MixedRoutineAsync();
        RoutineCommands routines = _store.Routines();

        Assert.Equal(RoutineCommandOutcome.FormMismatch, (await routines.SetTargetsAsync(routineId, ids[0], [Measurements.Lift(60m, 8)], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.FormMismatch, (await routines.SetActivityRestAsync(routineId, ids[0], TimeSpan.FromSeconds(30), Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.DuplicateIdentifier, (await routines.AddCardioActivityAsync(routineId, ids[0], CardioType.Walking, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.NotFound, (await routines.AddCardioActivityAsync(Guid.NewGuid(), Guid.NewGuid(), CardioType.Walking, Cancel)).Outcome);
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => routines.AddCardioActivityAsync(routineId, Guid.NewGuid(), (CardioType)99, Cancel));

        Routine reopened = (await _store.Routines().FindAsync(routineId, Cancel))!;
        Assert.Equal(ids, reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal(CardioType.IndoorCycling, reopened.Activities[0].CardioType);
    }

    [Fact]
    public async Task AWorkoutFromAMixedRoutineHasTheSameOrderAndCardioTypesWithNoValuesAndNoStart()
    {
        (Guid routineId, Guid[] ids) = await MixedRoutineAsync();

        SessionCommandResult started = await _store.Sessions().StartFromRoutineAsync(routineId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        WorkoutSession session = (await _store.Sessions().FindAsync(started.Session!.Id, Cancel))!;
        Assert.Equal(3, session.Activities.Count);
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, distance: null, resistance: null), session.Activities[0].Cardio);
        Assert.Null(session.Activities[0].CardioPeriod);
        Assert.Equal("Back squat", session.Activities[1].ExerciseName);
        Assert.Equal([Measurements.Lift(100m, 5)], session.Activities[1].Targets);
        Assert.Equal(new CardioEntry(CardioType.Running, distance: null, resistance: null), session.Activities[2].Cardio);
        Assert.Empty(session.Activities.Select(static activity => activity.Id).Intersect(ids));
    }

    [Fact]
    public async Task ACardioActivityOfAWorkoutFromARoutineStartsOnceAndTheRoutineStaysTheSame()
    {
        (Guid routineId, _) = await MixedRoutineAsync();
        WorkoutSessionCommands sessions = _store.Sessions();
        WorkoutSession session = (await sessions.StartFromRoutineAsync(routineId, Cancel)).Session!;

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartCardioAsync(session.Id, session.Activities[0].Id, Cancel)).Outcome);

        Assert.Equal(CardioType.IndoorCycling, (await _store.Routines().FindAsync(routineId, Cancel))!.Activities[0].CardioType);
        Assert.Equal(3, (await _store.Routines().FindAsync(routineId, Cancel))!.Activities.Count);
    }

    [Fact]
    public async Task AMigrationFromSchemaSeventeenKeepsTheRoutinesTheirTargetsAndTheWorkouts()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(17)]);
        Guid routineId = Guid.NewGuid();
        Guid squat = Guid.NewGuid();
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO routine (id, name) VALUES ('{routineId}', 'Legs');"
            + $"INSERT INTO routine_activity (id, routine_id, ordinal, exercise_name, measurement_form) VALUES ('{squat}', '{routineId}', 0, 'Back squat', 'weight-and-reps');"
            + $"INSERT INTO routine_target (activity_id, ordinal, weight_kilograms, repetitions) VALUES ('{squat}', 0, '100', 5);"
            + $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');");

        Routine routine = (await _store.Routines().FindAsync(routineId, Cancel))!;

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(18, StoreSchema.Migrations[^1].Version);
        RoutineActivity activity = Assert.Single(routine.Activities);
        Assert.False(activity.IsCardio);
        Assert.Equal([Measurements.Lift(100m, 5)], activity.Targets);
        Assert.Equal(WorkoutSessionState.Completed, (await _store.Sessions().FindAsync(sessionId, Cancel))!.State);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().StartFromRoutineAsync(routineId, Cancel)).Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM routine_cardio;"));
    }

    [Fact]
    public async Task AStrengthAndACardioActivityAtTheSamePlaceOfARoutineAreReportedAsUnreadable()
    {
        (Guid routineId, Guid[] ids) = await MixedRoutineAsync();
        _database.Execute($"UPDATE routine_cardio SET ordinal = 1 WHERE id = '{ids[0]}';");

        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => _store.Routines().FindAsync(routineId, Cancel));

        _ = Assert.Single(_logger.Entries);
    }

    [Fact]
    public void ARoutineRowWithAnUnknownCardioTypeIsRefused()
    {
        _ = _store.Open();
        _database.Execute("INSERT INTO routine (id, name) VALUES ('r', 'Run');");

        _ = Assert.ThrowsAny<Exception>(() => _database.Execute("INSERT INTO routine_cardio (id, routine_id, ordinal, cardio_type) VALUES ('c', 'r', 0, 'swimming');"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM routine_cardio;"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static Guid BuiltIn(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)).Id;
    }

    /// <summary>Makes a routine with a bike, a squat with a target, and a run, in this order.</summary>
    private async Task<(Guid RoutineId, Guid[] ActivityIds)> MixedRoutineAsync()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = Guid.NewGuid();
        Guid[] ids = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, "Leg day", Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddCardioActivityAsync(routineId, ids[0], CardioType.IndoorCycling, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, ids[1], BuiltIn("back-squat"), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, ids[1], [Measurements.Lift(100m, 5)], Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddCardioActivityAsync(routineId, ids[2], CardioType.Running, Cancel).ConfigureAwait(false)).Outcome);
        return (routineId, ids);
    }
}
