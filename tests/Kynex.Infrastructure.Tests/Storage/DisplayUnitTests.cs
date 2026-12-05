using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>P-001: the display units are kg and km until the user changes them. The stored values do not change.</summary>
public sealed class DisplayUnitTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public DisplayUnitTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheDisplayUnitsAreKilogramsAndKilometresUntilTheUserChangesThem()
    {
        DisplayUnits units = await _store.Settings().GetDisplayUnitsAsync(Cancel);

        Assert.Equal(new DisplayUnits(WeightUnit.Kilograms, DistanceUnit.Kilometres), units);
        Assert.Equal(DisplayUnits.Default, units);
    }

    [Fact]
    public async Task ChangedDisplayUnitsSurviveARestart()
    {
        await _store.Settings().SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), Cancel);

        TestStore reopened = new(_database, _logger, _clock);

        Assert.Equal(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), await reopened.Settings().GetDisplayUnitsAsync(Cancel));
    }

    [Fact]
    public async Task EachUnitChangesAlone()
    {
        await _store.Settings().SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), Cancel);
        Assert.Equal(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), await _store.Settings().GetDisplayUnitsAsync(Cancel));

        await _store.Settings().SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Kilograms, DistanceUnit.Miles), Cancel);
        Assert.Equal(new DisplayUnits(WeightUnit.Kilograms, DistanceUnit.Miles), await _store.Settings().GetDisplayUnitsAsync(Cancel));
    }

    [Fact]
    public async Task ADisplayUnitChangeDoesNotChangeAStoredWeight()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        SessionCommandResult started = await sessions.StartAsync(Cancel);
        Guid activityId = Guid.NewGuid();
        Guid squat = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(started.Session!.Id, activityId, squat, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(started.Session.Id, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel)).Outcome);

        await _store.Settings().SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), Cancel);

        WorkoutSession session = (await sessions.FindAsync(started.Session.Id, Cancel))!;
        Assert.Equal(100m, Assert.Single(Assert.Single(session.Activities).Sets).Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task AnUndefinedUnitIsRefusedBeforeTheStoreIsUsed()
    {
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _store.Settings().SetDisplayUnitsAsync(new DisplayUnits((WeightUnit)7, DistanceUnit.Miles), Cancel));
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => _store.Settings().SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, (DistanceUnit)7), Cancel));

        Assert.Equal(DisplayUnits.Default, await _store.Settings().GetDisplayUnitsAsync(Cancel));
    }

    [Fact]
    public async Task TheStoreRefusesAnUnknownStoredUnit()
    {
        await _store.Settings().SetDisplayUnitsAsync(DisplayUnits.Default, Cancel);
        _database.Execute("PRAGMA ignore_check_constraints = ON; UPDATE display_setting SET weight_unit = 'stone';");

        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => _store.Settings().GetDisplayUnitsAsync(Cancel));
    }

    [Fact]
    public async Task AMigrationFromSchemaTenKeepsTheRestDefaultAndGivesTheDefaultUnits()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(10)]);
        _database.Execute("INSERT INTO training_setting (id, rest_seconds) VALUES (1, 45);");

        Assert.Equal(TimeSpan.FromSeconds(45), await _store.Settings().GetRestDefaultAsync(Cancel));
        Assert.Equal(DisplayUnits.Default, await _store.Settings().GetDisplayUnitsAsync(Cancel));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
