using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class WorkoutSessionPersistenceTests : IDisposable
{
    private const string MARKER_EXERCISE = "marker-exercise-5d1e";
    private const decimal MARKER_WEIGHT = 987.654m;

    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AllAcknowledgedSetsSurviveAnInterruption()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid squatId = await AddActivityAsync(commands, sessionId, "Back squat");
        Guid pressId = await AddActivityAsync(commands, sessionId, "Overhead press");
        WorkingSet[] squatSets =
        [
            await RecordSetAsync(commands, sessionId, squatId, 100m, 5),
            await RecordSetAsync(commands, sessionId, squatId, 102.5m, 5),
        ];
        WorkingSet[] pressSets =
        [
            await RecordSetAsync(commands, sessionId, pressId, 40.25m, 8),
            await RecordSetAsync(commands, sessionId, pressId, 42.5m, 6),
            await RecordSetAsync(commands, sessionId, pressId, 42.5m, 5),
        ];

        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();
        WorkoutSession? reopened = await Commands(interrupted).FindOpenAsync(Cancel);

        Assert.NotNull(reopened);
        Assert.Equal(sessionId, reopened.Id);
        Assert.Equal(["Back squat", "Overhead press"], reopened.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(squatSets, reopened.Activities[0].Sets);
        Assert.Equal(pressSets, reopened.Activities[1].Sets);
    }

    [Fact]
    public async Task ASetThatIsNotCommittedIsAbsentAfterAnInterruption()
    {
        SqliteWorkoutStore store = Open(_database);
        WorkoutSessionCommands commands = new(store, _clock);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Bench press");
        TemporaryDatabase? interrupted = null;

        _ = await store.UpdateAsync(
            "record-set",
            unit =>
            {
                WorkoutSession session = unit.Find(sessionId)!;
                _ = session.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), Measurements.Lift(80m, 8), T0));
                unit.Save(session);
                _ = Assert.Single(unit.Find(sessionId)!.Activities.Single().Sets);
                interrupted = _database.CopyAsInterrupted();
                return true;
            },
            Cancel);

        Assert.NotNull(interrupted);
        using TemporaryDatabase copy = interrupted;
        WorkoutSession? reopened = await Commands(copy).FindOpenAsync(Cancel);
        Assert.NotNull(reopened);
        Assert.Empty(reopened.Activities.Single().Sets);
        WorkoutSession? committed = await commands.FindOpenAsync(Cancel);
        Assert.NotNull(committed);
        _ = Assert.Single(committed.Activities.Single().Sets);
    }

    [Fact]
    public async Task ParallelStartsCreateOneSession()
    {
        WorkoutSessionCommands[] callers = [.. Enumerable.Range(0, 6).Select(_ => Commands(_database))];

        SessionCommandResult[] results = await Task.WhenAll(callers.Select(caller => caller.StartAsync(Cancel)));

        _ = Assert.Single(results, static result => result.Outcome == SessionCommandOutcome.Applied);
        Assert.All(results, static result => Assert.Contains(result.Outcome, new[] { SessionCommandOutcome.Applied, SessionCommandOutcome.AlreadyOpen }));
        _ = Assert.Single(results.Select(static result => result.Session!.Id).Distinct());
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM workout_session"));
    }

    [Fact]
    public async Task AStartWhileASessionIsPausedReturnsThePausedSession()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await commands.StartAsync(Cancel);

        Assert.Equal(SessionCommandOutcome.AlreadyOpen, result.Outcome);
        Assert.Equal(sessionId, result.Session!.Id);
        Assert.Equal(WorkoutSessionState.Paused, result.Session.State);
    }

    [Fact]
    public async Task AfterAnInterruptionTheStoreHoldsOneOpenSessionAndRefusesASecond()
    {
        Guid sessionId = await StartAsync(Commands(_database));
        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();

        WorkoutSession? reopened = await Commands(interrupted).FindOpenAsync(Cancel);

        Assert.NotNull(reopened);
        Assert.Equal(sessionId, reopened.Id);
        Assert.Equal(1, interrupted.Scalar("SELECT count(*) FROM workout_session WHERE state IN ('active', 'paused')"));
        SqliteException active = Assert.Throws<SqliteException>(() => interrupted.Execute(
            "INSERT INTO workout_session (id, state) VALUES ('second', 'active');"));
        SqliteException paused = Assert.Throws<SqliteException>(() => interrupted.Execute(
            "INSERT INTO workout_session (id, state) VALUES ('second', 'paused');"));
        Assert.Equal(19, active.SqliteErrorCode);
        Assert.Equal(19, paused.SqliteErrorCode);
    }

    [Fact]
    public async Task AnInterruptedCopyKeepsTheOpenSessionWhenPoolsClearMidCopy()
    {
        Guid sessionId = await StartAsync(Commands(_database));
        using TemporaryDatabase interrupted = _database.CopyAsInterrupted(SqliteConnection.ClearAllPools);

        WorkoutSession? reopened = await Commands(interrupted).FindOpenAsync(Cancel);

        Assert.NotNull(reopened);
        Assert.Equal(sessionId, reopened.Id);
    }

    [Fact]
    public async Task APausedSessionReopensPausedWithItsActiveTime()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(50));

        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();
        WorkoutSession? reopened = await Commands(interrupted).FindAsync(sessionId, Cancel);

        Assert.Equal(WorkoutSessionState.Paused, reopened!.State);
        Assert.Equal(TimeSpan.FromMinutes(10), reopened.GetActiveDuration(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task ACompletedSessionIsNoLongerOpen()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);

        Assert.Equal(SessionCommandOutcome.Applied, (await commands.CompleteAsync(sessionId, Cancel)).Outcome);

        Assert.Null(await commands.FindOpenAsync(Cancel));
        Assert.Equal(WorkoutSessionState.Completed, (await commands.FindAsync(sessionId, Cancel))!.State);
        SessionCommandResult next = await commands.StartAsync(Cancel);
        Assert.Equal(SessionCommandOutcome.Applied, next.Outcome);
        Assert.NotEqual(sessionId, next.Session!.Id);
    }

    [Fact]
    public async Task AResumedSessionIsStoredActiveWithANewActivePeriod()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(5));

        SessionCommandResult result = await commands.ResumeAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(WorkoutSessionState.Active, result.Session!.State);
        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();
        WorkoutSession? reopened = await Commands(interrupted).FindOpenAsync(Cancel);
        Assert.NotNull(reopened);
        Assert.Equal(sessionId, reopened.Id);
        Assert.Equal(WorkoutSessionState.Active, reopened.State);
        Assert.Equal(2, reopened.ActivePeriods.Count);
        Assert.Equal(T0.AddMinutes(15), reopened.ActivePeriods[1].Start);
        Assert.Null(reopened.ActivePeriods[1].End);
        _clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(TimeSpan.FromMinutes(30), reopened.GetActiveDuration(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task ADiscardedSessionIsStoredDiscardedAndIsNoLongerOpen()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _ = await AddActivityAsync(commands, sessionId, "Squat");

        SessionCommandResult result = await commands.DiscardAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(WorkoutSessionState.Discarded, result.Session!.State);
        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();
        WorkoutSessionCommands reopened = Commands(interrupted);
        Assert.Null(await reopened.FindOpenAsync(Cancel));
        Assert.Equal(WorkoutSessionState.Discarded, (await reopened.FindAsync(sessionId, Cancel))!.State);
        Assert.Equal(1, interrupted.Scalar("SELECT count(*) FROM workout_session WHERE state = 'discarded'"));
    }

    [Fact]
    public async Task APausedSessionRejectsASetAndStoresNothing()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Row");
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(40m, 10), Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidState, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set"));
    }

    [Fact]
    public async Task ACommandForAnUnknownSessionReportsNotFound()
    {
        SessionCommandResult result = await Commands(_database).PauseAsync(Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, result.Outcome);
        Assert.Null(result.Session);
    }

    [Fact]
    public async Task AFailedSetWriteLeavesNoPartialRows()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Deadlift");
        _database.Execute("CREATE TRIGGER fail_set AFTER INSERT ON working_set BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(140m, 3), Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM working_set"));
        WorkoutSession? stored = await commands.FindAsync(sessionId, Cancel);
        Assert.Equal(WorkoutSessionState.Active, stored!.State);
        Assert.Empty(stored.Activities.Single().Sets);
    }

    [Fact]
    public async Task AFailedPauseLeavesTheSessionActive()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _database.Execute("CREATE TRIGGER fail_period AFTER UPDATE ON session_active_period BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        SessionCommandResult result = await commands.PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        WorkoutSession? stored = await commands.FindAsync(sessionId, Cancel);
        Assert.Equal(WorkoutSessionState.Active, stored!.State);
        Assert.Null(stored.ActivePeriods.Single().End);
    }

    [Fact]
    public async Task StoredDataThatCannotBeReadIsAStoreFailureLoggedOnce()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, MARKER_EXERCISE);
        _ = await RecordSetAsync(commands, sessionId, activityId, 50m, 5);
        _database.Execute("UPDATE working_set SET weight_kilograms = 'not-a-number';");

        SessionCommandResult result = await commands.PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => commands.FindAsync(sessionId, Cancel));
        Assert.Equal(2, _logger.Entries.Count);
        Assert.All(_logger.Entries, static entry => Assert.Equal(LogLevel.Error, entry.Level));
        Assert.Equal(["pause", "read"], _logger.Entries.Select(static entry => entry.Fields.Single(static field => string.Equals(field.Key, "Operation", StringComparison.Ordinal)).Value));
        Assert.All(_logger.Entries, static entry => Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields));
        Assert.All(_logger.Entries, static entry => Assert.DoesNotContain("not-a-number", entry.AllText, StringComparison.Ordinal));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM workout_session WHERE state = 'active'"));
    }

    [Fact]
    public async Task ARetriedSetIsRejectedAndStoredOnce()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Row");
        Guid setId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, activityId, setId, Measurements.Lift(60m, 8), Cancel)).Outcome);

        SessionCommandResult retry = await commands.RecordSetAsync(sessionId, activityId, setId, Measurements.Lift(60m, 8), Cancel);

        Assert.Equal(SessionCommandOutcome.DuplicateIdentifier, retry.Outcome);
        _ = Assert.Single(retry.Session!.Activities.Single().Sets);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM working_set"));
    }

    [Fact]
    public async Task ASetIdFromAnotherSessionIsRefusedAndChangesNothing()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid firstSession = await StartAsync(commands);
        Guid firstActivity = await AddActivityAsync(commands, firstSession, "Squat");
        Guid setId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(firstSession, firstActivity, setId, Measurements.Lift(100m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.CompleteAsync(firstSession, Cancel)).Outcome);
        Guid secondSession = await StartAsync(commands);
        Guid secondActivity = await AddActivityAsync(commands, secondSession, "Squat");

        SessionCommandResult result = await commands.RecordSetAsync(secondSession, secondActivity, setId, Measurements.Lift(50m, 5), Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        Assert.Equal(100m, (await commands.FindAsync(firstSession, Cancel))!.Activities.Single().Sets.Single().Measurement.Weight!.Kilograms);
        Assert.Empty((await commands.FindAsync(secondSession, Cancel))!.Activities.Single().Sets);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "constraint failed"), entry.Fields);
    }

    [Fact]
    public async Task AnActivityIdFromAnotherSessionIsRefusedAndChangesNothing()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid firstSession = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, firstSession, "Squat");
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.CompleteAsync(firstSession, Cancel)).Outcome);
        Guid secondSession = await StartAsync(commands);

        SessionCommandResult result = await commands.AddActivityAsync(secondSession, activityId, await Exercises.CreateAsync(_database, "Lunge", MeasurementForm.WeightAndReps), Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        Assert.Equal("Squat", (await commands.FindAsync(firstSession, Cancel))!.Activities.Single().ExerciseName);
        Assert.Empty((await commands.FindAsync(secondSession, Cancel))!.Activities);
    }

    [Fact]
    public async Task AStoredStateThatDoesNotMatchItsPeriodsIsAStoreFailure()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _database.Execute("UPDATE session_active_period SET ended_utc = started_utc;");

        SessionCommandResult result = await commands.PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
    }

    [Fact]
    public async Task AStoredActivityWithoutAnExerciseNameIsAStoreFailure()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        _ = await AddActivityAsync(commands, sessionId, "Squat");
        _database.Execute("UPDATE session_activity SET exercise_name = '';");

        SessionCommandResult result = await commands.PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
    }

    [Fact]
    public async Task AFailedWriteLogsOneErrorWithOperationAndOutcomeOnly()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, MARKER_EXERCISE);
        _database.Execute("CREATE TRIGGER fail_set AFTER INSERT ON working_set BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        _ = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(MARKER_WEIGHT, 3), Cancel);

        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("StoreOperationFailed", entry.EventId.Name);
        Assert.Equal(["Operation", "Outcome"], entry.FieldNames);
        Assert.Contains(new System.Collections.Generic.KeyValuePair<string, object?>("Operation", "record-set"), entry.Fields);
        Assert.DoesNotContain(MARKER_EXERCISE, entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain("987", entry.AllText, StringComparison.Ordinal);
        Assert.DoesNotContain(sessionId.ToString(), entry.AllText, StringComparison.OrdinalIgnoreCase);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private SqliteWorkoutStore Open(TemporaryDatabase database)
    {
        return SqliteWorkoutStore.Open(database.Path, _logger);
    }

    private WorkoutSessionCommands Commands(TemporaryDatabase database)
    {
        return new WorkoutSessionCommands(Open(database), _clock);
    }

    private static async Task<Guid> StartAsync(WorkoutSessionCommands commands)
    {
        SessionCommandResult result = await commands.StartAsync(Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        return result.Session!.Id;
    }

    private async Task<WorkingSet> RecordSetAsync(WorkoutSessionCommands commands, Guid sessionId, Guid activityId, decimal weight, int repetitions)
    {
        _clock.Advance(TimeSpan.FromMinutes(2));
        Guid setId = Guid.NewGuid();
        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, setId, Measurements.Lift(weight, repetitions), Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        return new WorkingSet(setId, Measurements.Lift(weight, repetitions), _clock.GetUtcNow()) { InitialRest = TrainingSettingsCommands.ShippedRestDefault };
    }

    private async Task<Guid> AddActivityAsync(WorkoutSessionCommands commands, Guid sessionId, string exerciseName)
    {
        Guid activityId = Guid.NewGuid();
        Guid exerciseId = await Exercises.CreateAsync(_database, exerciseName, MeasurementForm.WeightAndReps).ConfigureAwait(false);
        SessionCommandResult result = await commands.AddActivityAsync(sessionId, activityId, exerciseId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        return activityId;
    }
}
