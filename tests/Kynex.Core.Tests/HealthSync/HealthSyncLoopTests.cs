using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Xunit;
using static Kynex.Core.Tests.HealthSync.HealthSyncFixture;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// R-033 and plan decisions D7 and D8: a blocked export waits for a change of the permission and starts no retry timer.
/// A store that fails waits longer after each failure, from the time of the failure. Neither one runs the sync again at once.
/// </summary>
public sealed class HealthSyncLoopTests : IDisposable
{
    private readonly HealthSyncFixture _fixture = new();
    private readonly ManualTimeProvider _clock;
    private readonly FakeHealthPlatform _platform;
    private readonly MemoryHealthSyncStore _store;
    private readonly HealthConnectSync _sync;

    public HealthSyncLoopTests()
    {
        _clock = _fixture.Clock;
        _platform = _fixture.Platform;
        _store = _fixture.Store;
        _sync = _fixture.Sync;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _fixture.Dispose();
    }

    [Fact]
    public async Task ABlockedExportWithAPastAttemptTimeStartsNoTimer()
    {
        _ = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _sync.RequestSync();
        await _sync.WhenIdleAsync();
        Assert.Equal(1, _clock.ActiveTimers);

        _platform.Granted = HealthPermissions.ExerciseRead;
        _clock.Advance(TimeSpan.FromSeconds(31));
        await _sync.WhenIdleAsync();

        Assert.Equal(HealthExportState.PermissionNeeded, _sync.Status.Export);
        Assert.Null(_sync.Status.NextAttemptAt);
        Assert.Equal(0, _clock.ActiveTimers);
    }

    [Fact]
    public async Task ABlockedExportDoesNotRunAgainAndAgainOnARealClock()
    {
        Guid sessionId = _fixture.Add(Workout(1)).Id;
        await _store.MarkConnectedAsync(T0, Cancel);
        await _store.SaveQueueAsync([new HealthQueueEntry(sessionId, HealthQueueOperation.Upsert, 1, Attempts: 1, T0, HealthFailure.Transient, IsTerminal: false)], Cancel);
        _platform.Granted = HealthPermissions.ExerciseRead;
        RecordingHealthListener listener = new();
        using HealthConnectSync sync = new(_platform, _store, TimeProvider.System, listener);

        sync.RequestSync();
        await Task.Delay(TimeSpan.FromMilliseconds(300), TimeProvider.System, Cancel);

        Assert.InRange(Runs(listener), 1, 2);
        Assert.Equal(HealthExportState.PermissionNeeded, sync.Status.Export);
    }

    [Fact]
    public async Task AnAttemptTimeInThePastWaitsAtLeastOneSecond()
    {
        Guid first = _fixture.Add(Workout(1)).Id;
        Guid second = _fixture.Add(Workout(2)).Id;
        await _store.MarkConnectedAsync(T0, Cancel);
        await _store.SaveQueueAsync(
            [
                new HealthQueueEntry(first, HealthQueueOperation.Upsert, 1, Attempts: 1, T0, HealthFailure.Transient, IsTerminal: false),
                new HealthQueueEntry(second, HealthQueueOperation.Upsert, 1, Attempts: 1, T0, HealthFailure.Transient, IsTerminal: false),
            ],
            Cancel);
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);

        // The first change fails again and stops the run, so the second change keeps its attempt time in the past.
        _sync.RequestSync();
        await _sync.WhenIdleAsync();
        Assert.Equal(T0, _sync.Status.NextAttemptAt);
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        await _sync.WhenIdleAsync();
        Assert.Equal(1, Runs(_fixture.Listener));

        _clock.Advance(TimeSpan.FromMilliseconds(500));
        await _sync.WhenIdleAsync();
        Assert.Equal(2, Runs(_fixture.Listener));
        Assert.DoesNotContain(second, _store.Queue.Keys);
    }

    [Fact]
    public async Task AFailingStoreWaitsLongerAfterEachFailureFromTheTimeOfTheFailure()
    {
        _ = _fixture.Add(Workout(1));
        _store.FailReads = true;

        _sync.RequestSync();
        await _sync.WhenIdleAsync();
        Assert.Equal(_clock.GetUtcNow().AddSeconds(30), _sync.Status.NextAttemptAt);
        Assert.Equal(1, _clock.ActiveTimers);

        _clock.Advance(TimeSpan.FromSeconds(30));
        await _sync.WhenIdleAsync();
        Assert.Equal(_clock.GetUtcNow().AddSeconds(60), _sync.Status.NextAttemptAt);

        _store.FailReads = false;
        _clock.Advance(TimeSpan.FromSeconds(60));
        await _sync.WhenIdleAsync();
        Assert.Equal(HealthExportState.UpToDate, _sync.Status.Export);
        Assert.Null(_sync.Status.NextAttemptAt);
        Assert.Equal(0, _clock.ActiveTimers);

        // A run that succeeds starts the count again.
        _store.FailReads = true;
        _sync.RequestSync();
        await _sync.WhenIdleAsync();
        Assert.Equal(_clock.GetUtcNow().AddSeconds(30), _sync.Status.NextAttemptAt);
    }

    private static int Runs(RecordingHealthListener listener)
    {
        return listener.Events.Count(static text => text.StartsWith("finished", StringComparison.Ordinal));
    }
}
