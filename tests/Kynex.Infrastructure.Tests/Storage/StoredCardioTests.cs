using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredCardioTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public StoredCardioTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ACardioActivityWithAllValuesAbsentSurvivesARestart()
    {
        Guid sessionId = await StartAsync();
        Guid activityId = Guid.NewGuid();

        SessionCommandResult added = await _store.Sessions().AddCardioActivityAsync(sessionId, activityId, CardioType.Walking, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, added.Outcome);
        SessionActivity activity = Assert.Single((await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities);
        Assert.Equal(activityId, activity.Id);
        Assert.Equal(new CardioEntry(CardioType.Walking, distance: null, resistance: null), activity.Cardio);
        Assert.Null(activity.Exercise);
    }

    [Fact]
    public async Task AbsentCardioValuesAreStoredAsNullAndNotAsZero()
    {
        Guid sessionId = await StartAsync();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddCardioActivityAsync(sessionId, activityId, CardioType.Running, Cancel)).Outcome);

        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM session_cardio WHERE id = '{activityId}' AND distance_metres IS NULL AND resistance_level IS NULL "
            + "AND average_heart_rate_bpm IS NULL AND peak_heart_rate_bpm IS NULL;"));
    }

    [Fact]
    public async Task RecordedCardioValuesSurviveARestart()
    {
        Guid sessionId = await StartAsync();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddCardioActivityAsync(sessionId, activityId, CardioType.IndoorCycling, Cancel)).Outcome);

        SessionCommandResult recorded = await _store.Sessions().RecordCardioAsync(sessionId, activityId, Metres(21_500), Level(9), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, recorded.Outcome);
        SessionActivity activity = Assert.Single((await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities);
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, Metres(21_500), Level(9)), activity.Cardio);
    }

    [Fact]
    public async Task ARecordedHeartRateSurvivesARestartAndAnAbsentOneStaysNull()
    {
        Guid sessionId = await StartAsync();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddCardioActivityAsync(sessionId, activityId, CardioType.Running, Cancel)).Outcome);

        SessionCommandResult recorded = await _store.Sessions().RecordCardioAsync(sessionId, activityId, distance: null, resistance: null, Bpm(148), peakHeartRate: null, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, recorded.Outcome);
        CardioEntry entry = Assert.Single((await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities).Cardio!;
        Assert.Equal(Bpm(148), entry.AverageHeartRate);
        Assert.Null(entry.PeakHeartRate);
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM session_cardio WHERE id = '{activityId}' AND average_heart_rate_bpm = 148 AND peak_heart_rate_bpm IS NULL;"));
    }

    [Fact]
    public async Task TheStoreRefusesAHeartRateOutsideTheRange()
    {
        Guid sessionId = await StartAsync();

        _ = Assert.Throws<SqliteException>(() => _database.Execute(
            "INSERT INTO session_cardio (id, session_id, ordinal, cardio_type, peak_heart_rate_bpm) "
            + $"VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'running', 301);"));
    }

    [Fact]
    public async Task AStrengthAndACardioActivityWithTheSameOrdinalAreAStoreFailure()
    {
        Guid sessionId = await StartAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddActivityAsync(sessionId, Guid.NewGuid(), BuiltIn("back-squat"), Cancel)).Outcome);
        _database.Execute(
            "INSERT INTO session_cardio (id, session_id, ordinal, cardio_type) "
            + $"VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'running');");

        WorkoutStoreException failure = await Assert.ThrowsAsync<WorkoutStoreException>(() => _store.Open().FindAsync(sessionId, Cancel));

        _ = Assert.IsType<InvalidDataException>(failure.InnerException);
    }

    [Fact]
    public async Task AValueRecordedAsAbsentIsAbsentAfterARestart()
    {
        Guid sessionId = await StartAsync();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddCardioActivityAsync(sessionId, activityId, CardioType.Running, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().RecordCardioAsync(sessionId, activityId, Metres(5_000), Level(3), Cancel)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().RecordCardioAsync(sessionId, activityId, distance: null, Level(3), Cancel)).Outcome);

        CardioEntry entry = Assert.Single((await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities).Cardio!;
        Assert.Null(entry.Distance);
        Assert.Equal(Level(3), entry.Resistance);
    }

    [Fact]
    public async Task AHybridSessionKeepsTheOrderOfStrengthAndCardioActivitiesAfterAMove()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid squat = Guid.NewGuid();
        Guid bike = Guid.NewGuid();
        Guid row = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, BuiltIn("back-squat"), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, row, BuiltIn("barbell-row"), Cancel)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.MoveActivityAsync(sessionId, bike, 2, Cancel)).Outcome);

        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal([squat, row, bike], reopened.Activities.Select(static activity => activity.Id));
        Assert.True(reopened.Activities[2].IsCardio);
    }

    [Fact]
    public async Task TwoSwappedCardioActivitiesKeepTheirNewOrderAfterARestart()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid bike = Guid.NewGuid();
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, run, CardioType.Running, Cancel)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.MoveActivityAsync(sessionId, run, 0, Cancel)).Outcome);

        Assert.Equal([run, bike], (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public async Task ARemovedCardioActivityIsGoneAfterARestart()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid bike = Guid.NewGuid();
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, BuiltIn("back-squat"), Cancel)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveActivityAsync(sessionId, bike, Cancel)).Outcome);

        Assert.Equal([squat], (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities.Select(static activity => activity.Id));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM session_cardio;"));
    }

    [Fact]
    public async Task ACardioWorkoutCompletesWithNoSensorAndNoValues()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, Guid.NewGuid(), CardioType.GenericCardio, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(30));

        SessionCommandResult completed = await sessions.CompleteAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, completed.Outcome);
        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal(WorkoutSessionState.Completed, reopened.State);
        Assert.Equal(new CardioEntry(CardioType.GenericCardio, distance: null, resistance: null), Assert.Single(reopened.Activities).Cardio);
    }

    [Fact]
    public async Task CardioValuesForAStrengthActivityReportAFormMismatchAndChangeNothing()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, BuiltIn("back-squat"), Cancel)).Outcome);

        SessionCommandResult result = await sessions.RecordCardioAsync(sessionId, squat, Metres(1_000), resistance: null, Cancel);

        Assert.Equal(SessionCommandOutcome.FormMismatch, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM session_cardio;"));
    }

    [Fact]
    public async Task ARepeatCopiesTheCardioActivityWithItsTypeAndNoValues()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid squat = Guid.NewGuid();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, squat, BuiltIn("back-squat"), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordCardioAsync(sessionId, bike, Metres(10_000), Level(5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult repeated = await sessions.RepeatAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, repeated.Outcome);
        WorkoutSession reopened = (await _store.Sessions().FindAsync(repeated.Session!.Id, Cancel))!;
        Assert.Equal(2, reopened.Activities.Count);
        Assert.False(reopened.Activities[0].IsCardio);
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, distance: null, resistance: null), reopened.Activities[1].Cardio);
        Assert.NotEqual(bike, reopened.Activities[1].Id);
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, Metres(10_000), Level(5)), (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities[1].Cardio);
    }

    [Fact]
    public async Task ASavedRoutineLeavesTheCardioActivityOut()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, Guid.NewGuid(), CardioType.Running, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), BuiltIn("back-squat"), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        RoutineCommandResult saved = await _store.Routines().SaveSessionAsRoutineAsync(sessionId, Guid.NewGuid(), "Leg day", Cancel);

        Assert.Equal(RoutineCommandOutcome.Applied, saved.Outcome);
        Assert.Equal("Back squat", Assert.Single(saved.Routine!.Activities).Exercise?.Name);
    }

    [Fact]
    public async Task ARunningCardioActivityKeepsCountingAfterARestart()
    {
        Guid sessionId = await StartAsync();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(2));

        SessionCommandResult started = await _store.Sessions().StartCardioAsync(sessionId, bike, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal(new ActivePeriod(T0.AddMinutes(2), End: null), reopened.Activities[0].CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(25), reopened.GetCardioActiveDuration(bike, T0.AddMinutes(27)));
    }

    [Fact]
    public async Task AStoppedCardioActivityKeepsItsTimesAfterARestart()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, run, CardioType.Running, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartCardioAsync(sessionId, run, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.PauseAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(4));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.ResumeAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(6));

        SessionCommandResult stopped = await sessions.StopCardioAsync(sessionId, run, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, stopped.Outcome);
        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal(new ActivePeriod(T0, T0.AddMinutes(20)), reopened.Activities[0].CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(20), reopened.GetCardioElapsed(run, T0.AddHours(5)));
        Assert.Equal(TimeSpan.FromMinutes(16), reopened.GetCardioActiveDuration(run, T0.AddHours(5)));
    }

    [Fact]
    public async Task ACardioActivityThatStartedTwiceReportsTheActivityStateAndKeepsItsStart()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid walk = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, walk, CardioType.Walking, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartCardioAsync(sessionId, walk, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(3));

        SessionCommandResult again = await sessions.StartCardioAsync(sessionId, walk, Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidActivityState, again.Outcome);
        Assert.Equal(new ActivePeriod(T0, End: null), (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities[0].CardioPeriod);
    }

    [Fact]
    public async Task ACompletedSessionStoresTheStopOfARunningCardioActivity()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = await StartAsync();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, bike, CardioType.IndoorCycling, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartCardioAsync(sessionId, bike, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(45));

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        Assert.Equal(new ActivePeriod(T0, T0.AddMinutes(45)), (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities[0].CardioPeriod);
    }

    [Fact]
    public async Task AMigrationFromSchemaSevenKeepsTheSessionsAndSets()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(7)]);
        Guid sessionId = Guid.NewGuid();
        Guid activityId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');"
            + $"INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form) VALUES ('{activityId}', '{sessionId}', 0, 'Back squat', 'weight-and-reps');"
            + $"INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc) VALUES ('{Guid.NewGuid()}', '{activityId}', 0, '100', 5, '{T0.AddMinutes(5):O}');");

        WorkoutSession? session = await _store.Sessions().FindAsync(sessionId, Cancel);

        SessionActivity activity = Assert.Single(session!.Activities);
        Assert.Equal("Back squat", activity.ExerciseName);
        _ = Assert.Single(activity.Sets);
        Assert.Null(activity.Cardio);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static Guid BuiltIn(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)).Id;
    }

    private static Distance Metres(int metres)
    {
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));
        return distance;
    }

    private static HeartRateBpm Bpm(int beatsPerMinute)
    {
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(beatsPerMinute, out HeartRateBpm? heartRate));
        return heartRate;
    }

    private static Resistance Level(int level)
    {
        Assert.True(Resistance.TryFromLevel(level, out Resistance? resistance));
        return resistance;
    }

    private async Task<Guid> StartAsync()
    {
        SessionCommandResult started = await _store.Sessions().StartAsync(Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        return started.Session!.Id;
    }
}
