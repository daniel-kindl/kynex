using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

public sealed class StoredActivityEditTests : IDisposable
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
    public async Task ARemovedActivityAndItsSetsAreGoneAfterAReopen()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 3);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[1], Guid.NewGuid(), Measurements.Lift(80m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[2], Guid.NewGuid(), Measurements.Lift(90m, 5), Cancel)).Outcome);

        SessionCommandResult result = await commands.RemoveActivityAsync(sessionId, ids[1], Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await Commands().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([ids[0], ids[2]], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal(90m, reopened.Activities[1].Sets.Single().Measurement.Weight!.Kilograms);
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM session_activity"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AMovedActivityKeepsItsNewPositionAfterAReopen()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 3);

        SessionCommandResult result = await commands.MoveActivityAsync(sessionId, ids[2], 0, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await Commands().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([ids[2], ids[0], ids[1]], reopened.Activities.Select(static activity => activity.Id));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ARejectedMoveReportsItsOutcomeAndChangesNothing()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 2);

        SessionCommandResult result = await commands.MoveActivityAsync(sessionId, ids[0], 2, Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidPosition, result.Outcome);
        WorkoutSession? reopened = await Commands().FindAsync(sessionId, Cancel);
        Assert.Equal(ids, reopened!.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public async Task APausedSessionRejectsARemoveAndKeepsTheActivity()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 1);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.PauseAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await commands.RemoveActivityAsync(sessionId, ids[0], Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidState, result.Outcome);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM session_activity"));
    }

    [Fact]
    public async Task ARemoveForAnUnknownSessionReportsNotFound()
    {
        SessionCommandResult result = await Commands().RemoveActivityAsync(Guid.NewGuid(), Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task AFailedRemoveKeepsTheActivityAndItsSets()
    {
        WorkoutSessionCommands commands = Commands();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 2);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[0], Guid.NewGuid(), Measurements.Lift(80m, 5), Cancel)).Outcome);
        _database.Execute("CREATE TRIGGER fail_activity BEFORE DELETE ON session_activity BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        SessionCommandResult result = await commands.RemoveActivityAsync(sessionId, ids[0], Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        _database.Execute("DROP TRIGGER fail_activity;");
        WorkoutSession? reopened = await Commands().FindAsync(sessionId, Cancel);
        Assert.Equal(ids, reopened!.Activities.Select(static activity => activity.Id));
        _ = Assert.Single(reopened.Activities[0].Sets);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private WorkoutSessionCommands Commands()
    {
        return new WorkoutSessionCommands(SqliteWorkoutStore.Open(_database.Path, _logger), _clock);
    }

    private async Task<Guid[]> AddActivitiesAsync(WorkoutSessionCommands commands, Guid sessionId, int count)
    {
        Guid exerciseId = await Exercises.CreateAsync(_database, "Squat", MeasurementForm.WeightAndReps).ConfigureAwait(false);
        Guid[] ids = [.. Enumerable.Range(0, count).Select(static _ => Guid.NewGuid())];
        foreach (Guid id in ids)
        {
            SessionCommandResult result = await commands.AddActivityAsync(sessionId, id, exerciseId, Cancel).ConfigureAwait(false);
            Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        }

        return ids;
    }
}
