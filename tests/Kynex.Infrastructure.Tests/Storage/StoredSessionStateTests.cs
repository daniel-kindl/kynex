using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredSessionStateTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft, "draft")]
    [InlineData(WorkoutSessionState.Active, "active")]
    [InlineData(WorkoutSessionState.Paused, "paused")]
    [InlineData(WorkoutSessionState.Completed, "completed")]
    [InlineData(WorkoutSessionState.Discarded, "discarded")]
    public async Task EachStateIsSavedAsItsTextAndReadBack(WorkoutSessionState state, string storedText)
    {
        WorkoutSession session = SessionIn(state);
        _ = await Open().UpdateAsync("save", unit =>
        {
            unit.Save(session);
            return true;
        }, Cancel);

        WorkoutSession? reopened = await Open().FindAsync(session.Id, Cancel);

        Assert.NotNull(reopened);
        Assert.Equal(state, reopened.State);
        Assert.Equal(session.ActivePeriods, reopened.ActivePeriods);
        Assert.Equal(1, _database.Scalar($"SELECT count(*) FROM workout_session WHERE state = '{storedText}'"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AStoredStateThatTheBuildDoesNotKnowIsAStoreFailure()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Completed);
        SqliteWorkoutStore store = Open();
        _ = await store.UpdateAsync("save", unit =>
        {
            unit.Save(session);
            return true;
        }, Cancel);
        _database.Execute("PRAGMA ignore_check_constraints = ON; UPDATE workout_session SET state = 'archived';");

        WorkoutStoreException failure = await Assert.ThrowsAsync<WorkoutStoreException>(() => store.FindAsync(session.Id, Cancel));

        InvalidDataException cause = Assert.IsType<InvalidDataException>(failure.InnerException);
        Assert.Equal("The store has a session state that this build does not know.", cause.Message);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "read"), entry.Fields);
        Assert.Contains(new KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
        Assert.DoesNotContain("archived", entry.AllText, StringComparison.Ordinal);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static WorkoutSession SessionIn(WorkoutSessionState state)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        SessionChange change = state switch
        {
            WorkoutSessionState.Draft => SessionChange.Applied,
            WorkoutSessionState.Active => session.Start(T0),
            WorkoutSessionState.Paused => Then(session.Start(T0), () => session.Pause(T0.AddMinutes(10))),
            WorkoutSessionState.Completed => Then(session.Start(T0), () => session.Complete(T0.AddMinutes(30))),
            WorkoutSessionState.Discarded => session.Discard(T0),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, message: null),
        };
        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(state, session.State);
        return session;
    }

    private static SessionChange Then(SessionChange first, Func<SessionChange> next)
    {
        Assert.Equal(SessionChange.Applied, first);
        return next();
    }

    private SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(_database.Path, _logger);
    }
}
