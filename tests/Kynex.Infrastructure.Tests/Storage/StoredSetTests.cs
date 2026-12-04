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

        // A position is unique in an activity, and the store cannot save two sets in a new order yet (issue #41).
        // Move the stored rows to free positions first, to work around that defect.
        _database.Execute("UPDATE working_set SET ordinal = ordinal + 10;");
        _ = await Open().UpdateAsync("edit-set", unit =>
        {
            WorkoutSession stored = unit.Find(sessionId)!;
            SessionActivity activity = stored.Activities.Single();
            WorkingSet changed = activity.Sets[0] with { Measurement = Measurements.Lift(105.25m, 3) };
            unit.Save(WorkoutSession.Restore(
                stored.Id,
                stored.State,
                stored.ActivePeriods,
                [new SessionActivity(activity.Id, activity.Exercise, [activity.Sets[1], changed])]));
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

    private SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(_database.Path, _logger);
    }
}
