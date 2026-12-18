using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>R24 (`IT`): the lead-in, the end mode of each exercise and the marker of a running timed set are in the store.</summary>
public sealed class TimedSetStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public TimedSetStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static Guid Plank => BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "plank", StringComparison.Ordinal)).Id;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheLeadInIsThreeSecondsUntilTheUserSetsAnother()
    {
        Assert.Equal(TimeSpan.FromSeconds(3), await _store.Settings().GetLeadInAsync(Cancel));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task TheLeadInSurvivesARestart(int seconds)
    {
        await _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(seconds), Cancel);

        Assert.Equal(TimeSpan.FromSeconds(seconds), await _store.Settings().GetLeadInAsync(Cancel));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(11)]
    [InlineData(-3)]
    public async Task ALeadInOutsideTheChoicesIsRefused(int seconds)
    {
        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(seconds), Cancel));
    }

    [Fact]
    public async Task TheLeadInAndTheRestDefaultDoNotChangeEachOther()
    {
        await _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.Equal(TrainingSettingsCommands.ShippedRestDefault, await _store.Settings().GetRestDefaultAsync(Cancel));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM training_setting WHERE rest_seconds IS NOT NULL"));

        await _store.Settings().SetRestDefaultAsync(TimeSpan.FromSeconds(45), Cancel);
        await _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(10), Cancel);

        Assert.Equal(TimeSpan.FromSeconds(45), await _store.Settings().GetRestDefaultAsync(Cancel));
        Assert.Equal(TimeSpan.FromSeconds(10), await _store.Settings().GetLeadInAsync(Cancel));
    }

    [Fact]
    public async Task AnExerciseCountsOnOnlyWhenItsFlagIsOn()
    {
        TimedSetCommands timed = new(_store.Open());
        Assert.False(await timed.GetOvertimeAsync(Plank, Cancel));

        Assert.True(await timed.SetOvertimeAsync(Plank, countsOn: true, Cancel));
        Assert.True(await new TimedSetCommands(_store.Open()).GetOvertimeAsync(Plank, Cancel));
        Assert.False(await timed.GetOvertimeAsync(BuiltInExercises.All[0].Id, Cancel));

        Assert.True(await timed.SetOvertimeAsync(Plank, countsOn: false, Cancel));
        Assert.False(await timed.GetOvertimeAsync(Plank, Cancel));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM exercise_timer WHERE overtime = 0"));
    }

    [Fact]
    public async Task AnUnknownExerciseGetsNoFlag()
    {
        TimedSetCommands timed = new(_store.Open());

        Assert.False(await timed.SetOvertimeAsync(Guid.NewGuid(), countsOn: true, Cancel));

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM exercise_timer"));
    }

    [Fact]
    public async Task BeginWritesTheMarkerAndReadsTheStartSettings()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        await _store.Settings().SetLeadInAsync(TimeSpan.FromSeconds(5), Cancel);
        _ = await new TimedSetCommands(_store.Open()).SetOvertimeAsync(Plank, countsOn: true, Cancel);
        TimedSetCommands timed = new(_store.Open());

        TimedSetStart start = await timed.BeginAsync(new TimedSetMarker(sessionId, activityId, 2), Plank, Cancel);

        Assert.Equal(new TimedSetStart(TimeSpan.FromSeconds(5), CountsOnPastTarget: true), start);
        Assert.Equal(new TimedSetMarker(sessionId, activityId, 2), await new TimedSetCommands(_store.Open()).FindMarkerAsync(sessionId, Cancel));
    }

    [Fact]
    public async Task BeginWithNothingSetGivesTheShippedValues()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();

        TimedSetStart start = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);

        Assert.Equal(new TimedSetStart(TimeSpan.FromSeconds(3), CountsOnPastTarget: false), start);
    }

    [Fact]
    public async Task ANewMarkerReplacesTheOldOneOfTheSession()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        TimedSetCommands timed = new(_store.Open());
        _ = await timed.BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);

        _ = await timed.BeginAsync(new TimedSetMarker(sessionId, activityId, 2), Plank, Cancel);

        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
        Assert.Equal(2, (await timed.FindMarkerAsync(sessionId, Cancel))!.SetNumber);
    }

    [Fact]
    public async Task ASetNumberBelowOneIsRefused()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();

        _ = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 0), Plank, Cancel));
    }

    [Fact]
    public async Task EndRemovesTheMarker()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        TimedSetCommands timed = new(_store.Open());
        _ = await timed.BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);

        await timed.EndAsync(sessionId, Cancel);

        Assert.Null(await timed.FindMarkerAsync(sessionId, Cancel));
    }

    [Fact]
    public async Task ARecordedSetRemovesTheMarkerInTheSameTransaction()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);

        SessionCommandResult result = await _store.Sessions().RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Hold(60), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }

    [Fact]
    public async Task ARefusedSetKeepsTheMarker()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().PauseAsync(sessionId, Cancel)).Outcome);

        SessionCommandResult result = await _store.Sessions().RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Hold(60), Cancel);

        Assert.NotEqual(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }

    [Fact]
    public async Task FinishAndDiscardRemoveTheMarker()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DiscardAsync(sessionId, Cancel)).Outcome);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM timed_set_marker"));

        (Guid second, Guid secondActivity) = await SessionWithPlankAsync();
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(second, secondActivity, 1), Plank, Cancel);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().CompleteAsync(second, Cancel)).Outcome);

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }

    [Fact]
    public async Task ARemovedActivityDoesNotBlockTheMarker()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 1), Plank, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().RemoveActivityAsync(sessionId, activityId, Cancel)).Outcome);

        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }

    [Fact]
    public async Task TheDeletionOfAWorkoutTakesItsMarkerWithIt()
    {
        (Guid sessionId, Guid activityId) = await SessionWithPlankAsync();
        _ = await _store.Sessions().RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Hold(60), Cancel);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().CompleteAsync(sessionId, Cancel)).Outcome);
        _ = await new TimedSetCommands(_store.Open()).BeginAsync(new TimedSetMarker(sessionId, activityId, 2), Plank, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(sessionId, Cancel)).Outcome);

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM timed_set_marker"));
    }

    private async Task<(Guid SessionId, Guid ActivityId)> SessionWithPlankAsync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        SessionCommandResult started = await sessions.StartAsync(Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        Guid plank = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(started.Session!.Id, plank, Plank, Cancel).ConfigureAwait(false)).Outcome);
        return (started.Session.Id, plank);
    }
}
