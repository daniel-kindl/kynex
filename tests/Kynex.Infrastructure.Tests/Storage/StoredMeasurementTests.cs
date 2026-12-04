using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredMeasurementTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, "102.5", 5, null)]
    [InlineData(MeasurementForm.Reps, null, 20, null)]
    [InlineData(MeasurementForm.AssistedReps, "22.5", 8, null)]
    [InlineData(MeasurementForm.Duration, null, null, 75)]
    [InlineData(MeasurementForm.WeightAndDuration, "32", null, 45)]
    [InlineData(MeasurementForm.Bodyweight, "0", 10, null)]
    [InlineData(MeasurementForm.Bodyweight, "12.5", 6, null)]
    [InlineData(MeasurementForm.Bodyweight, null, 12, null)]
    public async Task ASetInEachFormSurvivesAReopen(MeasurementForm form, string? kilograms, int? repetitions, int? seconds)
    {
        decimal? weight = kilograms is null ? null : decimal.Parse(kilograms, System.Globalization.CultureInfo.InvariantCulture);
        SetMeasurement measurement = Measurements.Of(form, weight, repetitions, seconds);
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, await Exercises.CreateAsync(_database, "Exercise", form), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, Cancel)).Outcome);

        WorkoutSession reopened = (await Commands().FindAsync(sessionId, Cancel))!;

        SessionActivity activity = Assert.Single(reopened.Activities);
        Assert.Equal(form, activity.Form);
        Assert.Equal(measurement, Assert.Single(activity.Sets).Measurement);
    }

    [Fact]
    public async Task ASetInAnotherFormThanItsActivityIsNotStored()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, await Exercises.CreateAsync(_database, "Plank", MeasurementForm.Duration), Cancel)).Outcome);

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(60m, 8), Cancel);

        Assert.Equal(SessionCommandOutcome.FormMismatch, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set"));
    }

    [Fact]
    public async Task ASchemaOneSetReadsBackInTheWeightAndRepsForm()
    {
        CreateSchemaOneStore();

        WorkoutSession session = (await Commands().FindAsync(SchemaOne.SessionId, Cancel))!;

        SessionActivity activity = Assert.Single(session.Activities);
        Assert.Equal("Back squat", activity.ExerciseName);
        Assert.Equal(MeasurementForm.WeightAndReps, activity.Form);
        WorkingSet set = Assert.Single(activity.Sets);
        Assert.Equal(Measurements.Lift(102.5m, 5), set.Measurement);
        Assert.Equal(T0, set.CompletedAt);
    }

    [Fact]
    public async Task AMigratedSchemaOneStoreHasValidReferences()
    {
        CreateSchemaOneStore();

        _ = await Commands().FindAsync(SchemaOne.SessionId, Cancel);

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM sqlite_master WHERE name LIKE '%_v1' OR sql LIKE '%_v1%'"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM pragma_foreign_key_check"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM pragma_foreign_key_list('working_set') WHERE \"table\" = 'session_activity'"));
    }

    [Fact]
    public void AFailedMigrationKeepsTheSchemaOneSets()
    {
        CreateSchemaOneStore();
        StoreMigration failing = new(2, StoreSchema.Migrations[1].Sql + "\nINSERT INTO missing VALUES (1);");

        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(_database.Path, _logger, [StoreSchema.Migrations[0], failing]));

        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM working_set WHERE weight_kilograms = '102.5' AND repetitions = 5"));
    }

    [Theory]
    [InlineData("0", 5)]
    [InlineData("-1", 5)]
    [InlineData("1000.001", 5)]
    [InlineData("1000.0000000000000001", 5)]
    [InlineData("1500", 3)]
    [InlineData("not a number", 5)]
    [InlineData("1e3", 5)]
    [InlineData("1,000", 5)]
    [InlineData("1.2.3", 5)]
    [InlineData("", 5)]
    [InlineData("60", 0)]
    [InlineData("60", 1001)]
    public void ASchemaOneSetOutsideTheLimitsStopsTheMigrationAndKeepsTheData(string kilograms, int repetitions)
    {
        CreateSchemaOneStore(kilograms, repetitions);

        _ = Assert.Throws<StoreMigrationException>(() => SqliteWorkoutStore.Open(_database.Path, _logger));

        Assert.Equal(1, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM working_set WHERE weight_kilograms = '{kilograms}' AND repetitions = {repetitions.ToString(System.Globalization.CultureInfo.InvariantCulture)}"));
    }

    [Theory]
    [InlineData("0.001", 1)]
    [InlineData("1000", 1000)]
    public async Task ASchemaOneSetAtTheLimitsMigrates(string kilograms, int repetitions)
    {
        CreateSchemaOneStore(kilograms, repetitions);

        WorkoutSession session = (await Commands().FindAsync(SchemaOne.SessionId, Cancel))!;

        decimal weight = decimal.Parse(kilograms, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(Measurements.Lift(weight, repetitions), Assert.Single(Assert.Single(session.Activities).Sets).Measurement);
    }

    [Theory]
    [InlineData("UPDATE working_set SET repetitions = NULL;")]
    [InlineData("UPDATE working_set SET repetitions = 0;")]
    [InlineData("UPDATE working_set SET weight_kilograms = '-1';")]
    [InlineData("UPDATE working_set SET duration_seconds = 30;")]
    public async Task AStoredSetThatItsFormDoesNotAllowIsAStoreFailure(string corruption)
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel)).Outcome);
        _database.Execute(corruption);

        SessionCommandResult result = await commands.PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private WorkoutSessionCommands Commands()
    {
        return new WorkoutSessionCommands(SqliteWorkoutStore.Open(_database.Path, _logger), _clock);
    }

    private void CreateSchemaOneStore()
    {
        CreateSchemaOneStore("102.5", 5);
    }

    private void CreateSchemaOneStore(string kilograms, int repetitions)
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [StoreSchema.Migrations[0]]);
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{SchemaOne.SessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{SchemaOne.SessionId}', 0, '{T0.AddMinutes(-5):O}', '{T0.AddMinutes(5):O}');"
            + $"INSERT INTO session_activity VALUES ('{SchemaOne.ActivityId}', '{SchemaOne.SessionId}', 0, 'Back squat');"
            + $"INSERT INTO working_set VALUES ('{SchemaOne.SetId}', '{SchemaOne.ActivityId}', 0, '{kilograms}', {repetitions.ToString(System.Globalization.CultureInfo.InvariantCulture)}, '{T0:O}');");
    }

    private static class SchemaOne
    {
        public static readonly Guid SessionId = new(0x0193a5f0, 0x0000, 0x7000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01);
        public static readonly Guid ActivityId = new(0x0193a5f0, 0x0000, 0x7000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x02);
        public static readonly Guid SetId = new(0x0193a5f0, 0x0000, 0x7000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x03);
    }
}
