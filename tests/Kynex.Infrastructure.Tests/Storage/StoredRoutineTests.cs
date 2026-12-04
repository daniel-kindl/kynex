using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredRoutineTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    private readonly TestStore _store;

    public StoredRoutineTests()
    {
        _store = new TestStore(_database, _logger, TimeProvider.System);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ARoutineKeepsItsNameActivitiesAndTargetsAfterAReopen()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        Guid benchExercise = await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps);
        Guid plankExercise = await Exercises.CreateAsync(_database, "Plank", MeasurementForm.Duration);
        Guid bench = await AddAsync(routines, routineId, benchExercise);
        Guid plank = await AddAsync(routines, routineId, plankExercise);
        SetMeasurement hold = Measurements.Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds: 60);

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, bench, [Measurements.Lift(80m, 8), Measurements.Lift(82.5m, 6)], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, plank, [hold], Cancel)).Outcome);

        Routine? reopened = await _store.Routines().FindAsync(routineId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal("Push day", reopened.Name);
        Assert.Equal([bench, plank], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal(new ExerciseSnapshot(benchExercise, builtInKey: null, "Bench press", MeasurementForm.WeightAndReps), reopened.Activities[0].Exercise);
        Assert.Equal([Measurements.Lift(80m, 8), Measurements.Lift(82.5m, 6)], reopened.Activities[0].Targets);
        Assert.Equal([hold], reopened.Activities[1].Targets);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ABuiltInExerciseKeepsItsKeyInTheRoutine()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Legs");
        ExerciseDefinition squat = BuiltInExercises.All.First(static exercise => exercise.Form == MeasurementForm.WeightAndReps);

        _ = await AddAsync(routines, routineId, squat.Id);

        Routine? reopened = await _store.Routines().FindAsync(routineId, Cancel);
        Assert.Equal(ExerciseSnapshot.Of(squat), Assert.Single(reopened!.Activities).Exercise);
    }

    [Fact]
    public async Task EditsOfARoutineAreStored()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        Guid exerciseId = await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps);
        Guid[] ids = [await AddAsync(routines, routineId, exerciseId), await AddAsync(routines, routineId, exerciseId), await AddAsync(routines, routineId, exerciseId)];
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, ids[0], [Measurements.Lift(80m, 8), Measurements.Lift(80m, 8)], Cancel)).Outcome);

        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RenameAsync(routineId, "Upper body", Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.RemoveActivityAsync(routineId, ids[1], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.MoveActivityAsync(routineId, ids[2], 0, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, ids[0], [Measurements.Lift(85m, 5)], Cancel)).Outcome);

        Routine? reopened = await _store.Routines().FindAsync(routineId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal("Upper body", reopened.Name);
        Assert.Equal([ids[2], ids[0]], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal([Measurements.Lift(85m, 5)], reopened.Activities[1].Targets);
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM routine_activity"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM routine_target"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ARoutineWithAnExistingIdIsRejected()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");

        RoutineCommandResult result = await routines.CreateAsync(routineId, "Pull day", Cancel);

        Assert.Equal(RoutineCommandOutcome.DuplicateIdentifier, result.Outcome);
        Assert.Equal("Push day", (await _store.Routines().FindAsync(routineId, Cancel))!.Name);
    }

    [Fact]
    public async Task AnUnknownOrArchivedExerciseIsNotAdded()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        Guid archived = await Exercises.CreateAsync(_database, "Old press", MeasurementForm.WeightAndReps);
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().ArchiveAsync(archived, Cancel)).Outcome);

        RoutineCommandResult unknown = await routines.AddActivityAsync(routineId, Guid.NewGuid(), Guid.NewGuid(), Cancel);
        RoutineCommandResult refused = await routines.AddActivityAsync(routineId, Guid.NewGuid(), archived, Cancel);

        Assert.Equal(RoutineCommandOutcome.UnknownExercise, unknown.Outcome);
        Assert.Equal(RoutineCommandOutcome.ArchivedExercise, refused.Outcome);
        Assert.Empty((await _store.Routines().FindAsync(routineId, Cancel))!.Activities);
    }

    [Fact]
    public async Task ARejectedChangeReportsItsOutcome()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        Guid activityId = await AddAsync(routines, routineId, await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps));
        SetMeasurement reps = Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null);

        Assert.Equal(RoutineCommandOutcome.FormMismatch, (await routines.SetTargetsAsync(routineId, activityId, [reps], Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.InvalidPosition, (await routines.MoveActivityAsync(routineId, activityId, 1, Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.UnknownActivity, (await routines.RemoveActivityAsync(routineId, Guid.NewGuid(), Cancel)).Outcome);
        Assert.Equal(RoutineCommandOutcome.NotFound, (await routines.RenameAsync(Guid.NewGuid(), "Legs", Cancel)).Outcome);
        Assert.Null(await routines.FindAsync(Guid.NewGuid(), Cancel));
    }

    [Fact]
    public async Task ARoutineReadIsAReadAndReportsUnreadableData()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        _database.Execute("UPDATE routine SET name = '';");

        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => routines.FindAsync(routineId, Cancel));

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Operation", "read"), entry.Fields);
    }

    [Fact]
    public async Task ARoutineReadDoesNotWaitForAWriteThatIsInProgress()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        await using SqliteConnection writer = StartRoutineWrite();

        Routine? found = await routines.FindAsync(routineId, Cancel).WaitAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal("Push day", found!.Name);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AFailedRoutineWriteLeavesTheOldRoutine()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Push day");
        Guid activityId = await AddAsync(routines, routineId, await Exercises.CreateAsync(_database, "Bench press", MeasurementForm.WeightAndReps));
        _database.Execute("CREATE TRIGGER fail_target AFTER INSERT ON routine_target BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        RoutineCommandResult result = await routines.SetTargetsAsync(routineId, activityId, [Measurements.Lift(80m, 8)], Cancel);

        Assert.Equal(RoutineCommandOutcome.StoreFailed, result.Outcome);
        Assert.Empty((await _store.Routines().FindAsync(routineId, Cancel))!.Activities.Single().Targets);
        _ = Assert.Single(_logger.Entries);
    }

    [Fact]
    public async Task AMigrationFromSchemaFiveKeepsTheWorkoutsAndAddsRoutines()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(5)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'Back squat', 'weight-and-reps');");

        RoutineCommands routines = _store.Routines();
        Guid routineId = await CreateAsync(routines, "Legs");

        WorkoutSession? session = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.Equal("Back squat", Assert.Single(session!.Activities).ExerciseName);
        Assert.Equal("Legs", (await routines.FindAsync(routineId, Cancel))!.Name);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Starts a write transaction that renames the routine and does not commit while the connection is open.</summary>
    private SqliteConnection StartRoutineWrite()
    {
        SqliteConnection connection = _database.OpenRaw();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "BEGIN IMMEDIATE; UPDATE routine SET name = 'Pull day';";
        _ = command.ExecuteNonQuery();
        return connection;
    }

    private static async Task<Guid> CreateAsync(RoutineCommands routines, string name)
    {
        Guid id = Guid.NewGuid();
        RoutineCommandResult result = await routines.CreateAsync(id, name, Cancel).ConfigureAwait(false);
        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        return id;
    }

    private static async Task<Guid> AddAsync(RoutineCommands routines, Guid routineId, Guid exerciseId)
    {
        Guid id = Guid.NewGuid();
        RoutineCommandResult result = await routines.AddActivityAsync(routineId, id, exerciseId, Cancel).ConfigureAwait(false);
        Assert.Equal(RoutineCommandOutcome.Applied, result.Outcome);
        return id;
    }
}
