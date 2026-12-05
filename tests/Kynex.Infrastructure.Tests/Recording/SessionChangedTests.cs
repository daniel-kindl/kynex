using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Recording;

/// <summary>
/// AC-019: the UI and the recording service use the same session commands. Each committed change is reported, so a
/// pause from the notification shows in the app and a pause in the app shows in the notification.
/// </summary>
public sealed class SessionChangedTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task EachCommittedLifecycleCommandReportsTheSessionAfterTheCommit()
    {
        WorkoutSessionCommands sessions = new TestStore(_database, _logger, _clock).Sessions();
        List<WorkoutSessionState> reported = [];
        sessions.Changed += (_, change) => reported.Add(change.Session.State);

        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        _ = await sessions.PauseAsync(sessionId, Cancel);
        _ = await sessions.ResumeAsync(sessionId, Cancel);
        _ = await sessions.CompleteAsync(sessionId, Cancel);
        Guid second = (await sessions.StartAsync(Cancel)).Session!.Id;
        _ = await sessions.DiscardAsync(second, Cancel);

        Assert.Equal(
            [
                WorkoutSessionState.Active,
                WorkoutSessionState.Paused,
                WorkoutSessionState.Active,
                WorkoutSessionState.Completed,
                WorkoutSessionState.Active,
                WorkoutSessionState.Discarded,
            ],
            reported);
    }

    [Fact]
    public async Task ARefusedCommandAndAStartThatFindsTheOpenSessionReportNothing()
    {
        WorkoutSessionCommands sessions = new TestStore(_database, _logger, _clock).Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        int reported = 0;
        sessions.Changed += (_, _) => reported++;

        Assert.Equal(SessionCommandOutcome.InvalidState, (await sessions.ResumeAsync(sessionId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.NotFound, (await sessions.PauseAsync(Guid.NewGuid(), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.AlreadyOpen, (await sessions.StartAsync(Cancel)).Outcome);

        Assert.Equal(0, reported);
    }

    [Fact]
    public async Task ACommandThatTheStoreDoesNotCommitReportsNothing()
    {
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(_database.Path, _logger);
        WorkoutSessionCommands sessions = new(store, _clock);
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        int reported = 0;
        sessions.Changed += (_, _) => reported++;
        _database.Execute("CREATE TRIGGER refuse_pause BEFORE UPDATE ON workout_session BEGIN SELECT RAISE(ABORT, 'refused'); END;");

        Assert.Equal(SessionCommandOutcome.StoreFailed, (await sessions.PauseAsync(sessionId, Cancel)).Outcome);

        Assert.Equal(0, reported);
        Assert.Equal(WorkoutSessionState.Active, (await sessions.FindAsync(sessionId, Cancel))!.State);
    }

    [Fact]
    public async Task ARecordedSetIsReportedTooSoTheOtherSurfaceShowsTheSameSession()
    {
        WorkoutSessionCommands sessions = new TestStore(_database, _logger, _clock).Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        List<int> activities = [];
        sessions.Changed += (_, change) => activities.Add(change.Session.Activities.Count);

        Guid exercise = BuiltInExercises.All[0].Id;
        _ = await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), exercise, Cancel);

        Assert.Equal([1], activities);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}
