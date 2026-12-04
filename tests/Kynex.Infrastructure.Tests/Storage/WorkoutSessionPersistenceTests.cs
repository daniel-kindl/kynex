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
    public async Task AnAcknowledgedSetSurvivesAnInterruption()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Back squat");
        Guid setId = Guid.NewGuid();
        _clock.Advance(TimeSpan.FromMinutes(3));

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, setId, 102.5m, 5, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        using TemporaryDatabase interrupted = _database.CopyAsInterrupted();
        WorkoutSession? reopened = await Commands(interrupted).FindOpenAsync(Cancel);
        Assert.NotNull(reopened);
        Assert.Equal(sessionId, reopened.Id);
        SessionActivity activity = Assert.Single(reopened.Activities);
        Assert.Equal("Back squat", activity.ExerciseName);
        Assert.Equal(new WorkingSet(setId, 102.5m, 5, T0.AddMinutes(3)), Assert.Single(activity.Sets));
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
                _ = session.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), 80m, 8, T0));
                unit.Save(session);
                interrupted = _database.CopyAsInterrupted();
                return true;
            },
            Cancel);

        using TemporaryDatabase copy = interrupted!;
        WorkoutSession? reopened = await Commands(copy).FindOpenAsync(Cancel);
        Assert.Empty(reopened!.Activities.Single().Sets);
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
    public async Task AfterAReopenTheStoreHoldsOneOpenSessionAndRefusesASecond()
    {
        Guid sessionId = await StartAsync(Commands(_database));
        SqliteConnection.ClearAllPools();

        WorkoutSession? reopened = await Commands(_database).FindOpenAsync(Cancel);

        Assert.Equal(sessionId, reopened!.Id);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM workout_session WHERE state IN ('active', 'paused')"));
        SqliteException active = Assert.Throws<SqliteException>(() => _database.Execute(
            "INSERT INTO workout_session (id, state) VALUES ('second', 'active');"));
        SqliteException paused = Assert.Throws<SqliteException>(() => _database.Execute(
            "INSERT INTO workout_session (id, state) VALUES ('second', 'paused');"));
        Assert.Equal(19, active.SqliteErrorCode);
        Assert.Equal(19, paused.SqliteErrorCode);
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
    public async Task APausedSessionRejectsASetAndStoresNothing()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, "Row");
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), 40m, 10, Cancel);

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

        SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), 140m, 3, Cancel);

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
    public async Task AFailedWriteLogsOneErrorWithOperationAndOutcomeOnly()
    {
        WorkoutSessionCommands commands = Commands(_database);
        Guid sessionId = await StartAsync(commands);
        Guid activityId = await AddActivityAsync(commands, sessionId, MARKER_EXERCISE);
        _database.Execute("CREATE TRIGGER fail_set AFTER INSERT ON working_set BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        _ = await commands.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), MARKER_WEIGHT, 3, Cancel);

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

    private static async Task<Guid> AddActivityAsync(WorkoutSessionCommands commands, Guid sessionId, string exerciseName)
    {
        Guid activityId = Guid.NewGuid();
        SessionCommandResult result = await commands.AddActivityAsync(sessionId, activityId, exerciseName, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        return activityId;
    }
}
