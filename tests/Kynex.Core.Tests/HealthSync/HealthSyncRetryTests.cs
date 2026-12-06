using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;
using Xunit;
using static Kynex.Core.Tests.HealthSync.HealthSyncFixture;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// AC-033 and invariant 8: a revoked permission blocks the export, keeps the queue and counts no attempt. A grant
/// resolves the queue once. A failed attempt stays in the persisted queue with its next attempt time, also after a
/// restart. A refused change becomes terminal, and the other changes go on.
/// </summary>
public sealed class HealthSyncRetryTests : IDisposable
{
    private readonly HealthSyncFixture _fixture = new();
    private readonly ManualTimeProvider _clock;
    private readonly FakeHealthPlatform _platform;
    private readonly MemoryHealthSyncStore _store;
    private readonly RecordingHealthListener _listener;
    private readonly HealthConnectSync _sync;

    public HealthSyncRetryTests()
    {
        _clock = _fixture.Clock;
        _platform = _fixture.Platform;
        _store = _fixture.Store;
        _listener = _fixture.Listener;
        _sync = _fixture.Sync;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _fixture.Dispose();
    }

    [Fact]
    public async Task ARevokedPermissionBlocksTheExportKeepsTheQueueAndCountsNoAttempt()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Granted = HealthPermissions.ExerciseRead;
        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.ReplaceNotes("Tired")));

        HealthSyncStatus blocked = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.PermissionNeeded, blocked.Export);
        Assert.Equal(1, blocked.Pending);
        Assert.Equal(1, _platform.WriteCalls);
        Assert.Equal(HealthQueueEntry.New(workout.Id, HealthQueueOperation.Upsert, 2), _store.Queue[workout.Id]);
    }

    [Fact]
    public async Task AGrantAfterARevocationResolvesTheQueueOnce()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Granted = HealthPermissions.None;
        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.ReplaceNotes("Tired")));
        _ = await _sync.RunAsync(force: false, Cancel);

        _platform.Granted = HealthPermissions.All;
        HealthSyncStatus recovered = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.UpToDate, recovered.Export);
        Assert.Equal(2, _platform.WriteCalls);
        Assert.Equal(2, _platform.Owned[HealthRecordMapping.SessionKey(workout.Id)].Version);
        Assert.Empty(_store.Queue);
    }

    [Fact]
    public async Task APermissionThatHealthConnectRefusesDuringAWriteBlocksAndCountsNoAttempt()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.PermissionDenied);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.PermissionNeeded, status.Export);
        Assert.Equal(0, _store.Queue[workout.Id].Attempts);
        Assert.DoesNotContain(_listener.Events, text => text.StartsWith("attempt-failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoGrantedPermissionAndNoEarlierConnectionMeansOffWithNoQueue()
    {
        _ = _fixture.Add(Workout(1));
        _platform.Granted = HealthPermissions.None;

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Off, status.Export);
        Assert.Empty(_store.Queue);
        Assert.Null(_store.ConnectedAt);
        Assert.Equal(0, _platform.WriteCalls);
    }

    [Fact]
    public async Task AGrantedPermissionMarksTheConnection()
    {
        _platform.Granted = HealthPermissions.ExerciseRead;

        _ = await _sync.RunAsync(force: false, Cancel);
        _clock.Advance(TimeSpan.FromHours(1));
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(_clock.GetUtcNow().AddHours(-1), _store.ConnectedAt);
    }

    [Fact]
    public async Task HealthConnectThatIsNotAvailableGivesUnavailableAndNoCall()
    {
        _ = _fixture.Add(Workout(1));
        _platform.IsAvailable = false;

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Unavailable, status.Export);
        Assert.Equal(0, _platform.WriteCalls);
        Assert.Empty(_store.Queue);
    }

    [Fact]
    public async Task ATransientFailureKeepsTheEntryWithTheNextAttemptTime()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Unavailable);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Retrying, status.Export);
        Assert.Equal(_clock.GetUtcNow().AddSeconds(30), status.NextAttemptAt);
        Assert.Equal(HealthFailure.Unavailable, status.LastFailure);
        Assert.Equal(
            new HealthQueueEntry(workout.Id, HealthQueueOperation.Upsert, 1, 1, _clock.GetUtcNow().AddSeconds(30), HealthFailure.Unavailable, IsTerminal: false),
            _store.Queue[workout.Id]);
        Assert.Contains("attempt-failed Upsert 1 Unavailable 30", _listener.Events, StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnEntryWaitsForItsNextAttemptTimeThenASuccessResolvesItOnce()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _ = await _sync.RunAsync(force: false, Cancel);

        _clock.Advance(TimeSpan.FromSeconds(29));
        _ = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(1, _platform.WriteCalls);

        _clock.Advance(TimeSpan.FromSeconds(1));
        HealthSyncStatus done = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.UpToDate, done.Export);
        Assert.Equal(2, _platform.WriteCalls);
        Assert.Empty(_store.Queue);
        Assert.Equal(1, _store.Mappings[workout.Id].ExportedRevision);
        Assert.Equal("retry-succeeded Upsert 1", Assert.Single(_listener.Events, static text => text.StartsWith("retry-succeeded", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AManualRetryDoesNotWaitForTheNextAttemptTime()
    {
        _ = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.RateLimited);
        _ = await _sync.RunAsync(force: false, Cancel);

        HealthSyncStatus status = await _sync.RunAsync(force: true, Cancel);

        Assert.Equal(HealthExportState.UpToDate, status.Export);
        Assert.Equal(2, _platform.WriteCalls);
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(3, 120)]
    [InlineData(7, 1920)]
    [InlineData(8, 3600)]
    [InlineData(30, 3600)]
    public void TheWaitDoublesForEachAttemptUpToOneHour(int attempts, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), HealthRetry.Delay(attempts));
    }

    [Fact]
    public async Task TheQueueSurvivesARestart()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.UpsertFailures.Enqueue(HealthFailure.Transient);

        using HealthConnectSync restarted = _fixture.NewSync();
        HealthSyncStatus waiting = await restarted.RunAsync(force: false, Cancel);
        _clock.Advance(TimeSpan.FromSeconds(30));
        HealthSyncStatus second = await restarted.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Retrying, waiting.Export);
        Assert.Equal(1, waiting.Pending);
        Assert.Equal(2, _platform.WriteCalls);
        Assert.Equal(2, _store.Queue[workout.Id].Attempts);
        Assert.Equal(_clock.GetUtcNow().AddSeconds(60), second.NextAttemptAt);
    }

    [Fact]
    public async Task ARejectedChangeStopsAtATerminalFailureAndTheOthersGoOn()
    {
        WorkoutSession rejected = _fixture.Add(Workout(1));
        WorkoutSession other = _fixture.Add(Workout(2));
        _platform.UpsertFailures.Enqueue(HealthFailure.Rejected);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);
        _clock.Advance(TimeSpan.FromDays(1));
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Failed, status.Export);
        Assert.Equal(1, status.Failed);
        Assert.Equal(0, status.Pending);
        Assert.True(_store.Queue[rejected.Id].IsTerminal);
        Assert.Equal(1, _store.Mappings[other.Id].ExportedRevision);
        Assert.Equal(2, _platform.WriteCalls);
        Assert.Equal("terminal Upsert 1 Rejected", Assert.Single(_listener.Events, static text => text.StartsWith("terminal", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task ACorrectionOrAManualRetryTriesARejectedChangeAgain()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _platform.UpsertFailures.Enqueue(HealthFailure.Rejected);
        _platform.UpsertFailures.Enqueue(HealthFailure.Rejected);
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.ReplaceNotes("Fixed")));
        HealthSyncStatus corrected = await _sync.RunAsync(force: false, Cancel);
        HealthSyncStatus retried = await _sync.RunAsync(force: true, Cancel);

        Assert.Equal(HealthExportState.Failed, corrected.Export);
        Assert.Equal(HealthExportState.UpToDate, retried.Export);
        Assert.Equal(3, _platform.WriteCalls);
        Assert.Equal(2, _store.Mappings[workout.Id].ExportedRevision);
    }

    [Fact]
    public async Task AFailedDeleteStaysInTheQueueAndALaterTryRemovesTheRecords()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));
        _ = await _sync.RunAsync(force: false, Cancel);
        _store.Delete(workout.Id);
        _platform.DeleteFailures.Enqueue(HealthFailure.Transient);

        HealthSyncStatus failed = await _sync.RunAsync(force: false, Cancel);
        _clock.Advance(TimeSpan.FromSeconds(30));
        HealthSyncStatus done = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Retrying, failed.Export);
        Assert.Equal(HealthExportState.UpToDate, done.Export);
        Assert.Empty(_platform.Owned);
        Assert.Contains("retry-succeeded Delete 1", _listener.Events, StringComparer.Ordinal);
    }
}
