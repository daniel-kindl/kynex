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

    private readonly TestStore _store;

    public StoredActivityEditTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ARemovedActivityAndItsSetsAreGoneAfterAReopen()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 3);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[1], Guid.NewGuid(), Measurements.Lift(80m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[2], Guid.NewGuid(), Measurements.Lift(90m, 5), Cancel)).Outcome);

        SessionCommandResult result = await commands.RemoveActivityAsync(sessionId, ids[1], Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([ids[0], ids[2]], reopened.Activities.Select(static activity => activity.Id));
        Assert.Equal(90m, reopened.Activities[1].Sets.Single().Measurement.Weight!.Kilograms);
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM session_activity"));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ARemoveInOneSessionKeepsTheRowsOfAnotherSession()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid firstSession = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] firstIds = await AddActivitiesAsync(commands, firstSession, 2);
        Guid[] firstSets = await RecordSetsAsync(commands, firstSession, firstIds[0], 2);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.CompleteAsync(firstSession, Cancel)).Outcome);
        Guid secondSession = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] secondIds = await AddActivitiesAsync(commands, secondSession, 2);
        _ = await RecordSetsAsync(commands, secondSession, secondIds[0], 1);

        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RemoveActivityAsync(secondSession, secondIds[0], Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.MoveActivityAsync(secondSession, secondIds[1], 0, Cancel)).Outcome);

        WorkoutSession? first = await _store.Sessions().FindAsync(firstSession, Cancel);
        Assert.Equal(firstIds, first!.Activities.Select(static activity => activity.Id));
        Assert.Equal(firstSets, first.Activities[0].Sets.Select(static set => set.Id));
        Assert.Equal(3, _database.Scalar("SELECT count(*) FROM session_activity"));
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM working_set"));
    }

    [Fact]
    public async Task AMovedActivityKeepsItsNewPositionAfterAReopen()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 3);

        SessionCommandResult result = await commands.MoveActivityAsync(sessionId, ids[2], 0, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.NotNull(reopened);
        Assert.Equal([ids[2], ids[0], ids[1]], reopened.Activities.Select(static activity => activity.Id));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ARejectedMoveReportsItsOutcomeAndChangesNothing()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 2);

        SessionCommandResult result = await commands.MoveActivityAsync(sessionId, ids[0], 2, Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidPosition, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.Equal(ids, reopened!.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public async Task APausedSessionRejectsARemoveAndKeepsTheActivity()
    {
        WorkoutSessionCommands commands = _store.Sessions();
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
        SessionCommandResult result = await _store.Sessions().RemoveActivityAsync(Guid.NewGuid(), Guid.NewGuid(), Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, result.Outcome);
    }

    [Fact]
    public async Task AFailedRemoveKeepsTheActivityAndItsSets()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid[] ids = await AddActivitiesAsync(commands, sessionId, 2);
        Assert.Equal(SessionCommandOutcome.Applied, (await commands.RecordSetAsync(sessionId, ids[0], Guid.NewGuid(), Measurements.Lift(80m, 5), Cancel)).Outcome);
        _database.Execute("CREATE TRIGGER fail_activity BEFORE DELETE ON session_activity BEGIN SELECT RAISE(ABORT, 'test failure'); END;");

        SessionCommandResult result = await commands.RemoveActivityAsync(sessionId, ids[0], Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        _database.Execute("DROP TRIGGER fail_activity;");
        WorkoutSession? reopened = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.Equal(ids, reopened!.Activities.Select(static activity => activity.Id));
        _ = Assert.Single(reopened.Activities[0].Sets);
    }

    [Fact]
    public async Task ACorrectedSetKeepsItsNewValuesAfterAReopen()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = (await AddActivitiesAsync(commands, sessionId, 1))[0];
        Guid[] setIds = await RecordSetsAsync(commands, sessionId, activityId, 2);

        SessionCommandResult result = await commands.CorrectSetAsync(sessionId, setIds[0], Measurements.Lift(105.5m, 3), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkingSet[] sets = [.. (await _store.Sessions().FindAsync(sessionId, Cancel))!.Activities.Single().Sets];
        Assert.Equal(setIds, sets.Select(static set => set.Id));
        Assert.Equal(Measurements.Lift(105.5m, 3), sets[0].Measurement);
        Assert.Equal(T0, sets[0].CompletedAt);
        Assert.Equal(Measurements.Lift(101m, 5), sets[1].Measurement);
    }

    [Fact]
    public async Task ARemovedMiddleSetIsGoneAfterAReopen()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;
        Guid activityId = (await AddActivitiesAsync(commands, sessionId, 1))[0];
        Guid[] setIds = await RecordSetsAsync(commands, sessionId, activityId, 3);

        SessionCommandResult result = await commands.RemoveSetAsync(sessionId, setIds[1], Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        WorkoutSession? reopened = await _store.Sessions().FindAsync(sessionId, Cancel);
        Assert.Equal([setIds[0], setIds[2]], reopened!.Activities.Single().Sets.Select(static set => set.Id));
        Assert.Equal(2, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task ACorrectionOfAnUnknownSetReportsUnknownSet()
    {
        WorkoutSessionCommands commands = _store.Sessions();
        Guid sessionId = (await commands.StartAsync(Cancel)).Session!.Id;

        SessionCommandResult result = await commands.CorrectSetAsync(sessionId, Guid.NewGuid(), Measurements.Lift(50m, 5), Cancel);

        Assert.Equal(SessionCommandOutcome.UnknownSet, result.Outcome);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static async Task<Guid[]> RecordSetsAsync(WorkoutSessionCommands commands, Guid sessionId, Guid activityId, int count)
    {
        Guid[] ids = [.. Enumerable.Range(0, count).Select(static _ => Guid.NewGuid())];
        for (int index = 0; index < count; index++)
        {
            SessionCommandResult result = await commands.RecordSetAsync(sessionId, activityId, ids[index], Measurements.Lift(100m + index, 5), Cancel).ConfigureAwait(false);
            Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        }

        return ids;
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
