using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredSetTests : IDisposable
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
    public async Task ASetSavedAgainTakesItsNewValuesAndPosition()
    {
        WorkoutSessionCommands commands = new(Open(), _clock);
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, activityId, await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps), Cancel)).Outcome);
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, firstId, Measurements.Lift(100m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, secondId, Measurements.Lift(102.5m, 5), Cancel)).Outcome);

        _ = await Open().UpdateAsync("edit-set", unit =>
        {
            WorkoutSession stored = unit.Find(sessionId)!;
            SessionActivity activity = stored.Activities.Single();
            WorkingSet changed = activity.Sets[0] with { Measurement = Measurements.Lift(105.25m, 3) };
            unit.Save(WorkoutSession.Restore(
                stored.Id,
                stored.State,
                stored.ActivePeriods,
                [new SessionActivity(activity.Id, activity.Exercise!, [activity.Sets[1], changed])]));
            return true;
        }, Cancel);

        WorkoutSession? reopened = await Open().FindAsync(sessionId, Cancel);

        Assert.NotNull(reopened);
        WorkingSet[] sets = [.. reopened.Activities.Single().Sets];
        Assert.Equal([secondId, firstId], sets.Select(static set => set.Id));
        Assert.Equal(102.5m, sets[0].Measurement.Weight!.Kilograms);
        Assert.Equal(105.25m, sets[1].Measurement.Weight!.Kilograms);
        Assert.Equal(3, sets[1].Measurement.Repetitions!.Count);
        Assert.Equal(0, _database.Scalar($"SELECT ordinal FROM working_set WHERE id = '{secondId}'"));
        Assert.Equal(1, _database.Scalar($"SELECT ordinal FROM working_set WHERE id = '{firstId}'"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ASavedSwapOfTwoActivitiesStoresTheNewOrder()
    {
        (Guid sessionId, Guid squatId, Guid pressId) = await StartWithTwoActivitiesAsync();

        bool saved = await SaveAsync(sessionId, static stored => Reordered(stored, [stored.Activities[1], stored.Activities[0]]));

        Assert.True(saved);
        WorkoutSession? reopened = await Open().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([pressId, squatId], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal([102.5m, 100m], reopened.Activities[0].Sets.Select(static set => set.Measurement.Weight!.Kilograms));
        Assert.Equal([100m, 102.5m], reopened.Activities[1].Sets.Select(static set => set.Measurement.Weight!.Kilograms));
        Assert.Equal(0, _database.Scalar($"SELECT ordinal FROM session_activity WHERE id = '{pressId}'"));
        Assert.Equal(1, _database.Scalar($"SELECT ordinal FROM session_activity WHERE id = '{squatId}'"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AFailedReorderKeepsTheOldOrderAndValues()
    {
        (Guid sessionId, Guid squatId, Guid pressId) = await StartWithTwoActivitiesAsync();
        // The save writes the moved activity first and the 110 kg set last. The trigger stops the save at the
        // 110 kg set, after the save wrote the new positions and the 105 kg value. Only a rollback of the whole
        // save restores them.
        _database.Execute("CREATE TRIGGER fail_set AFTER UPDATE OF weight_kilograms ON working_set WHEN NEW.weight_kilograms = '110' BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => SaveAsync(sessionId, static stored =>
        {
            SessionActivity squat = stored.Activities[0];
            SessionActivity changed = new(
                squat.Id,
                squat.Exercise!,
                [squat.Sets[1] with { Measurement = Measurements.Lift(105m, 5) }, squat.Sets[0] with { Measurement = Measurements.Lift(110m, 3) }]);
            return Reordered(stored, [stored.Activities[1], changed]);
        }));

        _database.Execute("DROP TRIGGER fail_set;");
        WorkoutSession? reopened = await Open().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([squatId, pressId], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal([Measurements.Lift(100m, 5), Measurements.Lift(102.5m, 5)], reopened.Activities.Single(activity => activity.Id == squatId).Sets.Select(static set => set.Measurement));
        Assert.Equal([Measurements.Lift(102.5m, 5), Measurements.Lift(100m, 5)], reopened.Activities.Single(activity => activity.Id == pressId).Sets.Select(static set => set.Measurement));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM session_activity WHERE ordinal < 0"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set WHERE ordinal < 0"));
    }

    [Fact]
    public async Task TheReadReturnsActivitiesAndSetsInPositionOrder()
    {
        Guid sessionId = Guid.NewGuid();
        Guid firstActivity = Guid.NewGuid();
        Guid secondActivity = Guid.NewGuid();
        Guid firstSet = Guid.NewGuid();
        Guid secondSet = Guid.NewGuid();
        _ = Open();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{Text(T0)}', '{Text(T0.AddHours(1))}');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{secondActivity}', '{sessionId}', 1, 'Second', 'weight-and-reps');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{firstActivity}', '{sessionId}', 0, 'First', 'weight-and-reps');"
            + $"INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc) VALUES ('{secondSet}', '{firstActivity}', 1, '60', 8, '{Text(T0.AddMinutes(20))}');"
            + $"INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc) VALUES ('{firstSet}', '{firstActivity}', 0, '50', 10, '{Text(T0.AddMinutes(10))}');");

        WorkoutSession? session = await Open().FindAsync(sessionId, Cancel);

        Assert.NotNull(session);
        Assert.Equal([firstActivity, secondActivity], session.Activities.Select(static activity => activity.Id));
        Assert.Equal([firstSet, secondSet], session.Activities[0].Sets.Select(static set => set.Id));
        Assert.Empty(session.Activities[1].Sets);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static string Text(DateTimeOffset instant)
    {
        return instant.ToString("O", CultureInfo.InvariantCulture);
    }

    private static WorkoutSession Reordered(WorkoutSession stored, SessionActivity[] activities)
    {
        return WorkoutSession.Restore(stored.Id, stored.State, stored.ActivePeriods, activities);
    }

    private Task<bool> SaveAsync(Guid sessionId, Func<WorkoutSession, WorkoutSession> change)
    {
        return Open().UpdateAsync("reorder", unit =>
        {
            unit.Save(change(unit.Find(sessionId)!));
            return true;
        }, Cancel);
    }

    private async Task<(Guid SessionId, Guid SquatId, Guid PressId)> StartWithTwoActivitiesAsync()
    {
        WorkoutSessionCommands commands = new(Open(), _clock);
        Guid sessionId = (await commands.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid squatId = Guid.NewGuid();
        Guid pressId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, squatId, await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps).ConfigureAwait(false), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.AddActivityAsync(sessionId, pressId, await Exercises.CreateAsync(_database, "Press", MeasurementForm.WeightAndReps).ConfigureAwait(false), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, squatId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, squatId, Guid.NewGuid(), Measurements.Lift(102.5m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, pressId, Guid.NewGuid(), Measurements.Lift(102.5m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, pressId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        return (sessionId, squatId, pressId);
    }

    private SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(_database.Path, _logger);
    }
}
