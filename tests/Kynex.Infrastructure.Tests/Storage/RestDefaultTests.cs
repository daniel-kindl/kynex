using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class RestDefaultTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public RestDefaultTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheGlobalDefaultIsNinetySecondsUntilTheUserChangesIt()
    {
        Assert.Equal(TimeSpan.FromSeconds(90), await _store.Settings().GetRestDefaultAsync(Cancel));

        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(60), Cancel);

        Assert.Equal(TimeSpan.FromSeconds(60), await _store.Settings().GetRestDefaultAsync(Cancel));
    }

    [Fact]
    public async Task AChangedGlobalDefaultStartsTheRest()
    {
        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(60), Cancel);

        Assert.Equal(TimeSpan.FromSeconds(60), await RestAfterASquatSetAsync());
    }

    [Fact]
    public async Task AnInvalidGlobalDefaultIsRefusedBeforeTheStoreIsUsed()
    {
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(-1), Cancel));

        Assert.Equal(TimeSpan.FromSeconds(90), await _store.Settings().GetRestDefaultAsync(Cancel));
    }

    [Fact]
    public async Task AnExerciseOverrideComesBeforeTheGlobalDefault()
    {
        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(60), Cancel);

        CatalogCommandResult result = await _store.Catalog().SetRestAsync(Squat, TimeSpan.FromSeconds(120), Cancel);

        Assert.Equal(CatalogCommandOutcome.Applied, result.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(120), await RestAfterASquatSetAsync());
    }

    [Fact]
    public async Task ARemovedExerciseOverrideFallsBackToTheGlobalDefault()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().SetRestAsync(Squat, TimeSpan.FromSeconds(120), Cancel)).Outcome);

        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().SetRestAsync(Squat, rest: null, Cancel)).Outcome);

        Assert.Equal(TimeSpan.FromSeconds(90), await RestAfterASquatSetAsync());
    }

    [Fact]
    public async Task ACustomExerciseTakesAnOverride()
    {
        Guid sled = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndReps);
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().SetRestAsync(sled, TimeSpan.FromSeconds(200), Cancel)).Outcome);

        Assert.Equal(TimeSpan.FromSeconds(200), await RestAfterASetAsync(sled));
    }

    [Fact]
    public async Task AnOverrideForAnUnknownExerciseReportsNotFound()
    {
        CatalogCommandResult result = await _store.Catalog().SetRestAsync(Guid.NewGuid(), TimeSpan.FromSeconds(60), Cancel);

        Assert.Equal(CatalogCommandOutcome.NotFound, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM exercise_rest;"));
    }

    [Fact]
    public async Task ARoutineActivityOverrideComesBeforeTheExerciseOverride()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().SetRestAsync(Squat, TimeSpan.FromSeconds(120), Cancel)).Outcome);
        (Guid routineId, Guid activityId) = await RoutineWithSquatAsync();

        RoutineCommandResult set = await _store.Routines().SetActivityRestAsync(routineId, activityId, TimeSpan.FromSeconds(150), Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, set.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(150), (await _store.Routines().FindAsync(routineId, Cancel))!.Activities[0].Rest);
        SessionCommandResult started = await _store.Sessions().StartFromRoutineAsync(routineId, Cancel);
        Guid sessionActivity = started.Session!.Activities[0].Id;
        Assert.Equal(TimeSpan.FromSeconds(150), (await _store.Sessions().FindAsync(started.Session.Id, Cancel))!.Activities[0].RoutineRest);
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(started.Session.Id, sessionActivity)).Outcome);
        Assert.Equal(TimeSpan.FromSeconds(150), (await _store.Sessions().FindAsync(started.Session.Id, Cancel))!.Rest!.Duration);
    }

    [Fact]
    public async Task ARoutineActivityWithoutAnOverrideUsesTheExerciseOverride()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _store.Catalog().SetRestAsync(Squat, TimeSpan.FromSeconds(120), Cancel)).Outcome);
        (Guid routineId, _) = await RoutineWithSquatAsync();
        SessionCommandResult started = await _store.Sessions().StartFromRoutineAsync(routineId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(started.Session!.Id, started.Session.Activities[0].Id)).Outcome);

        Assert.Equal(TimeSpan.FromSeconds(120), (await _store.Sessions().FindAsync(started.Session.Id, Cancel))!.Rest!.Duration);
    }

    [Fact]
    public async Task ARoutineOverrideForAnUnknownActivityReportsUnknownActivity()
    {
        (Guid routineId, _) = await RoutineWithSquatAsync();

        RoutineCommandResult result = await _store.Routines().SetActivityRestAsync(routineId, Guid.NewGuid(), TimeSpan.FromSeconds(60), Cancel);

        Assert.Equal(RoutineCommandOutcome.UnknownActivity, result.Outcome);
    }

    [Fact]
    public async Task AMigrationFromSchemaNineKeepsRoutinesWithoutAnOverride()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(9)]);
        Guid routineId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO routine (id, name) VALUES ('{routineId}', 'Legs');"
            + $"INSERT INTO routine_activity (id, routine_id, ordinal, exercise_name, measurement_form) VALUES ('{Guid.NewGuid()}', '{routineId}', 0, 'Back squat', 'weight-and-reps');");

        Routine? routine = await _store.Routines().FindAsync(routineId, Cancel);

        Assert.Null(Assert.Single(routine!.Activities).Rest);
        Assert.Equal(TimeSpan.FromSeconds(90), await _store.Settings().GetRestDefaultAsync(Cancel));
    }

    private static Guid Squat => BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<SessionCommandResult> RecordSetAsync(Guid sessionId, Guid activityId)
    {
        return _store.Sessions().RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel);
    }

    private Task<TimeSpan> RestAfterASquatSetAsync()
    {
        return RestAfterASetAsync(Squat);
    }

    private async Task<TimeSpan> RestAfterASetAsync(Guid exerciseId)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        SessionCommandResult started = await sessions.StartAsync(Cancel).ConfigureAwait(false);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(started.Session!.Id, activityId, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(started.Session.Id, activityId).ConfigureAwait(false)).Outcome);
        return (await _store.Sessions().FindAsync(started.Session.Id, Cancel).ConfigureAwait(false))!.Rest!.Duration;
    }

    private async Task<(Guid RoutineId, Guid ActivityId)> RoutineWithSquatAsync()
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = Guid.NewGuid();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, "Legs", Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        return (routineId, activityId);
    }
}
