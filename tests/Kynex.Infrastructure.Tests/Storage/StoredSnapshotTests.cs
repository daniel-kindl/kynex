using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredSnapshotTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ABuiltInExerciseSnapshotSurvivesARestart()
    {
        ExerciseDefinition plank = BuiltIn("plank");
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = await StartAsync(commands);
        Guid activityId = Guid.NewGuid();

        SessionCommandResult added = await commands.AddActivityAsync(sessionId, activityId, plank.Id, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, added.Outcome);
        SessionActivity activity = Assert.Single((await Commands().FindAsync(sessionId, Cancel))!.Activities);
        Assert.Equal(new ExerciseSnapshot(plank.Id, "plank", "Plank", MeasurementForm.Duration), activity.Exercise);
    }

    [Fact]
    public async Task ASessionWithACustomExerciseSurvivesARestart()
    {
        Guid exerciseId = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = await StartAsync(commands);
        Guid activityId = Guid.NewGuid();
        SetMeasurement measurement = Measurements.Of(MeasurementForm.WeightAndDuration, 80m, repetitions: null, seconds: 30);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, exerciseId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, Cancel)).Outcome);

        SessionActivity activity = Assert.Single((await Commands().FindAsync(sessionId, Cancel))!.Activities);

        Assert.Equal(new ExerciseSnapshot(exerciseId, builtInKey: null, "Sled push", MeasurementForm.WeightAndDuration), activity.Exercise);
        Assert.Equal(measurement, Assert.Single(activity.Sets).Measurement);
    }

    [Fact]
    public async Task AnArchivedCustomExerciseKeepsItsRecordedHistory()
    {
        Guid exerciseId = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = await StartAsync(commands);
        Guid activityId = Guid.NewGuid();
        SetMeasurement measurement = Measurements.Of(MeasurementForm.WeightAndDuration, 80m, repetitions: null, seconds: 30);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, exerciseId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, Cancel)).Outcome);

        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().ArchiveAsync(exerciseId, Cancel)).Outcome);

        SessionActivity activity = Assert.Single((await Commands().FindAsync(sessionId, Cancel))!.Activities);
        Assert.Equal("Sled push", activity.ExerciseName);
        Assert.Equal(MeasurementForm.WeightAndDuration, activity.Form);
        Assert.Equal(measurement, Assert.Single(activity.Sets).Measurement);
    }

    [Fact]
    public async Task HistoryShowsTheSnapshotAfterABuiltInExerciseChanged()
    {
        // An older app version called back-squat "Barbell squat" and recorded it as a reps exercise.
        // The current catalog has another name and form. History must show what the user recorded.
        ExerciseDefinition squat = BuiltIn("back-squat");
        _ = Commands();
        Guid sessionId = Guid.NewGuid();
        Guid activityId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + "INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form, exercise_id, builtin_key) "
            + $"VALUES ('{activityId}', '{sessionId}', 0, 'Barbell squat', 'reps', '{squat.Id}', 'back-squat');"
            + "INSERT INTO working_set (id, activity_id, ordinal, repetitions, completed_utc) "
            + $"VALUES ('{Guid.NewGuid()}', '{activityId}', 0, 15, '{T0.AddMinutes(5):O}');");

        SessionActivity activity = Assert.Single((await Commands().FindAsync(sessionId, Cancel))!.Activities);

        Assert.Equal(new ExerciseSnapshot(squat.Id, "back-squat", "Barbell squat", MeasurementForm.Reps), activity.Exercise);
        Assert.Equal(Measurements.Of(MeasurementForm.Reps, kilograms: null, 15, seconds: null), Assert.Single(activity.Sets).Measurement);
        Assert.False(string.Equals(activity.ExerciseName, squat.Name, StringComparison.Ordinal));
        Assert.NotEqual(activity.Form, squat.Form);
    }

    [Fact]
    public async Task AnUnknownExerciseIsNotAdded()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = await StartAsync(commands);

        SessionCommandResult result = await commands.AddActivityAsync(sessionId, Guid.NewGuid(), Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.UnknownExercise, result.Outcome);
        Assert.Empty((await Commands().FindAsync(sessionId, Cancel))!.Activities);
    }

    [Fact]
    public async Task AnArchivedExerciseIsNotAdded()
    {
        Guid exerciseId = await Exercises.CreateAsync(_database, "Sled push", MeasurementForm.WeightAndDuration);
        Assert.Equal(CatalogCommandOutcome.Applied, (await Catalog().ArchiveAsync(exerciseId, Cancel)).Outcome);
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = await StartAsync(commands);

        SessionCommandResult result = await commands.AddActivityAsync(sessionId, Guid.NewGuid(), exerciseId, Cancel);

        Assert.Equal(SessionCommandOutcome.ArchivedExercise, result.Outcome);
        Assert.Empty((await Commands().FindAsync(sessionId, Cancel))!.Activities);
    }

    [Fact]
    public async Task ASchemaOneActivityHasNoExerciseIdentifier()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [StoreSchema.Migrations[0]]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + $"INSERT INTO session_activity VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'Back squat');");

        SessionActivity activity = Assert.Single((await Commands().FindAsync(sessionId, Cancel))!.Activities);

        Assert.Equal(new ExerciseSnapshot(exerciseId: null, builtInKey: null, "Back squat", MeasurementForm.WeightAndReps), activity.Exercise);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static ExerciseDefinition BuiltIn(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal));
    }

    private static async Task<Guid> StartAsync(WorkoutSessionCommands commands)
    {
        SessionCommandResult result = await commands.StartAsync(Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        return result.Session!.Id;
    }

    private WorkoutSessionCommands Commands()
    {
        return new WorkoutSessionCommands(SqliteWorkoutStore.Open(_database.Path, _logger), _clock);
    }

    private ExerciseCatalogCommands Catalog()
    {
        return new ExerciseCatalogCommands(SqliteWorkoutStore.Open(_database.Path, _logger));
    }
}
