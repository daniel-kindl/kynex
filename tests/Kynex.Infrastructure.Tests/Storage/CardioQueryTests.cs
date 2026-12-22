using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>R11: the cardio page reads each completed workout with a cardio activity of its type, the oldest first.</summary>
public sealed class CardioQueryTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);

    private readonly TestStore _store;

    public CardioQueryTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheCompletedWorkoutsOfTheTypeComeInOrderWithTheirValues()
    {
        Guid first = await StartAsync(CardioType.Running, 5000);
        await new HeartRateStore(_store.Open()).AppendAsync(first, HeartRateEntry.Sample(s_strap, 150, SensorContact.Detected, new HeartRateReceipt(T0.AddMinutes(1), TimeSpan.FromMinutes(1))), Cancel);
        await CompleteAsync(first);
        await CompleteAsync(await StartAsync(CardioType.Walking, 1000));
        _clock.Advance(T0.AddDays(2) - _clock.GetUtcNow());
        Guid second = await StartAsync(CardioType.Running, 6000);
        await CompleteAsync(second);

        IReadOnlyList<CardioWorkout> workouts = await ReadAsync(CardioType.Running);

        // 30 min = 1,800 s over 5 km and over 6 km.
        Assert.Equal([(first, T0, 360m), (second, T0.AddDays(2), 300m)], workouts.Select(static workout => (workout.SessionId, workout.StartedAt, workout.SecondsPerKilometre!.Value)));
        Assert.Equal([150m, null], workouts.Select(static workout => workout.AverageHeartRate));
        Assert.Equal((await _store.Sessions().FindAsync(first, Cancel))!.UtcOffset, workouts[0].UtcOffset);
    }

    [Fact]
    public async Task AWorkoutWithTwoActivitiesOfTheTypeComesOnce()
    {
        Guid sessionId = await StartAsync(CardioType.Running, 5000);
        _ = await _store.Sessions().AddCardioActivityAsync(sessionId, Guid.NewGuid(), CardioType.Running, Cancel);
        await CompleteAsync(sessionId);

        _ = Assert.Single(await ReadAsync(CardioType.Running));
    }

    [Fact]
    public async Task AnOpenADiscardedAndADeletedWorkoutDoNotCount()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid deleted = await StartAsync(CardioType.Running, 5000);
        await CompleteAsync(deleted);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DeleteAsync(deleted, Cancel)).Outcome);
        Guid discarded = await StartAsync(CardioType.Running, 5000);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.DiscardAsync(discarded, Cancel)).Outcome);
        _ = await StartAsync(CardioType.Running, 5000);

        Assert.Empty(await ReadAsync(CardioType.Running));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private Task<IReadOnlyList<CardioWorkout>> ReadAsync(CardioType type)
    {
        return _store.Sessions().Progress.ReadCardioAsync(type, Cancel);
    }

    /// <summary>Starts a workout with a cardio activity of 30 min. The workout stays open.</summary>
    /// <param name="type">The type of the activity.</param>
    /// <param name="metres">The distance.</param>
    /// <returns>The workout.</returns>
    private async Task<Guid> StartAsync(CardioType type, int metres)
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        _ = await sessions.AddCardioActivityAsync(sessionId, activityId, type, Cancel).ConfigureAwait(false);
        _ = await sessions.StartCardioAsync(sessionId, activityId, Cancel).ConfigureAwait(false);
        _clock.Advance(TimeSpan.FromMinutes(30));
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));
        _ = await sessions.StopCardioAsync(sessionId, activityId, Cancel).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordCardioAsync(sessionId, activityId, distance, resistance: null, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }

    private async Task CompleteAsync(Guid sessionId)
    {
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
    }
}
