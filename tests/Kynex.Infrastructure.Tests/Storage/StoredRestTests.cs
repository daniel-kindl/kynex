using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredRestTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan GlobalDefault = TimeSpan.FromSeconds(90);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public StoredRestTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AnAcknowledgedSetStartsTheRestWithTheGlobalDefault()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal(new RestTimer(squat, T0.AddMinutes(1), GlobalDefault), reopened.Rest);
        Assert.Equal(TimeSpan.FromSeconds(60), reopened.GetRestRemaining(T0.AddMinutes(1).AddSeconds(30)));
    }

    [Fact]
    public async Task ARestCountsDownWithoutAWriteEachSecond()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        CountingRepository counting = new(_store.Open());
        WorkoutSessionCommands sessions = new(counting, _clock);
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(sessions, sessionId, squat)).Outcome);
        int writesAfterTheSet = counting.Updates;
        Assert.Equal(GlobalDefault, (await sessions.FindAsync(sessionId, Cancel))!.Activities[0].Sets[0].InitialRest);

        for (int second = 1; second <= 120; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            WorkoutSession shown = (await sessions.FindAsync(sessionId, Cancel))!;
            Assert.Equal(Positive(GlobalDefault - TimeSpan.FromSeconds(second)), shown.GetRestRemaining(_clock.GetUtcNow()));
        }

        Assert.Equal(writesAfterTheSet, counting.Updates);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM session_rest;"));
    }

    [Fact]
    public async Task APausedRestStaysFrozenAfterARestart()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().PauseAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromHours(3));

        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;

        Assert.Equal(TimeSpan.FromSeconds(60), reopened.GetRestRemaining(_clock.GetUtcNow()));
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().ResumeAsync(sessionId, Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(TimeSpan.FromSeconds(40), (await _store.Sessions().FindAsync(sessionId, Cancel))!.GetRestRemaining(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task ARestartWithTheWallClockMovedBackGivesTheFullRestAndNotMore()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        _clock.MoveWallClock(TimeSpan.FromMinutes(-5));

        Assert.Equal(GlobalDefault, (await _store.Sessions().FindAsync(sessionId, Cancel))!.GetRestRemaining(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task ARestKeepsCountingDownWhenTheWallClockChangesWhileTheAppRuns()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        MonotonicClock process = new(_clock);
        WorkoutSessionCommands sessions = new(_store.Open(), process);
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(sessions, sessionId, squat)).Outcome);

        _clock.MoveWallClock(TimeSpan.FromMinutes(-5));
        _clock.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(TimeSpan.FromSeconds(60), (await sessions.FindAsync(sessionId, Cancel))!.GetRestRemaining(process.GetUtcNow()));

        _clock.MoveWallClock(TimeSpan.FromHours(1));
        _clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(50), (await sessions.FindAsync(sessionId, Cancel))!.GetRestRemaining(process.GetUtcNow()));
    }

    [Fact]
    public async Task AnAdjustmentSurvivesARestart()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        SessionCommandResult adjusted = await _store.Sessions().AdjustRestAsync(sessionId, TimeSpan.FromSeconds(30), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, adjusted.Outcome);
        Assert.Equal(TimeSpan.FromSeconds(120), (await _store.Sessions().FindAsync(sessionId, Cancel))!.Rest!.Duration);
    }

    [Fact]
    public async Task ASkippedRestIsGoneAfterARestart()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        SessionCommandResult skipped = await _store.Sessions().SkipRestAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, skipped.Outcome);
        Assert.Null((await _store.Sessions().FindAsync(sessionId, Cancel))!.Rest);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM session_rest;"));
    }

    [Fact]
    public async Task ASkipWithoutARestReportsNoRest()
    {
        (Guid sessionId, _) = await SessionWithSquatAsync();

        Assert.Equal(SessionCommandOutcome.NoRest, (await _store.Sessions().SkipRestAsync(sessionId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.NoRest, (await _store.Sessions().AdjustRestAsync(sessionId, TimeSpan.FromSeconds(15), Cancel)).Outcome);
    }

    [Fact]
    public async Task AnEarlyNextSetEndsTheRestAndStartsANewOne()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);
        _clock.Advance(TimeSpan.FromSeconds(40));

        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        WorkoutSession reopened = (await _store.Sessions().FindAsync(sessionId, Cancel))!;
        Assert.Equal(new RestTimer(squat, T0.AddSeconds(40), GlobalDefault), reopened.Rest);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM session_rest;"));
    }

    [Fact]
    public async Task ARemovedActivityTakesItsStoredRestWithIt()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().RemoveActivityAsync(sessionId, squat, Cancel)).Outcome);

        Assert.Null((await _store.Sessions().FindAsync(sessionId, Cancel))!.Rest);
    }

    [Fact]
    public async Task ACompletedSessionHasNoStoredRest()
    {
        (Guid sessionId, Guid squat) = await SessionWithSquatAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await RecordSetAsync(_store.Sessions(), sessionId, squat)).Outcome);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().CompleteAsync(sessionId, Cancel)).Outcome);

        Assert.Null((await _store.Sessions().FindAsync(sessionId, Cancel))!.Rest);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM session_rest;"));
    }

    [Fact]
    public async Task AMigrationFromSchemaEightKeepsTheSessions()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(8)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'active');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', NULL);"
            + $"INSERT INTO session_cardio (id, session_id, ordinal, cardio_type) VALUES ('{Guid.NewGuid()}', '{sessionId}', 0, 'walking');");

        WorkoutSession? session = await _store.Sessions().FindAsync(sessionId, Cancel);

        Assert.True(Assert.Single(session!.Activities).IsCardio);
        Assert.Null(session.Rest);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static TimeSpan Positive(TimeSpan value)
    {
        return value > TimeSpan.Zero ? value : TimeSpan.Zero;
    }

    private static Task<SessionCommandResult> RecordSetAsync(WorkoutSessionCommands sessions, Guid sessionId, Guid activityId)
    {
        return sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel);
    }

    private async Task<(Guid SessionId, Guid ActivityId)> SessionWithSquatAsync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        SessionCommandResult started = await sessions.StartAsync(Cancel).ConfigureAwait(false);
        Guid squat = Guid.NewGuid();
        Guid exerciseId = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(started.Session!.Id, squat, exerciseId, Cancel).ConfigureAwait(false)).Outcome);
        return (started.Session.Id, squat);
    }
}
