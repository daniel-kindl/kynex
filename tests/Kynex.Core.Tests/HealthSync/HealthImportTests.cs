using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;
using Xunit;
using static Kynex.Core.Tests.HealthSync.HealthSyncFixture;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>
/// AC-032 and HC-001: the import keeps one read-only projection per origin package, record type and record ID. Two apps
/// with the same times give two projections, and a Kynex workout at the same time does not change. An update replaces
/// its projection. A change log deletion removes one, and so does a complete full read that no longer returns a session
/// of its read window. A missing permission keeps the projections as stale. An expired token runs one full read and
/// limits the history. An interruption keeps the old token.
/// </summary>
public sealed class HealthImportTests : IDisposable
{
    private const string RUNNER = "com.example.runner";
    private const string WATCH = "com.example.watch";

    private readonly HealthSyncFixture _fixture = new();
    private readonly FakeHealthPlatform _platform;
    private readonly MemoryHealthSyncStore _store;
    private readonly HealthConnectSync _sync;

    public HealthImportTests()
    {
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
    public async Task TwoAppsWithTheSameTimesGiveTwoProjectionsAndTheKynexWorkoutStays()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _ = await _sync.RunAsync(force: false, Cancel);
        OwnedHealthRecord exported = _platform.Owned[HealthRecordMapping.SessionKey(workout.Id)];
        ExternalExerciseSession run = FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40));
        ExternalExerciseSession walk = FakeHealthPlatform.Session(WATCH, "w-1", T0, TimeSpan.FromMinutes(40));
        _platform.Write(run);
        _platform.Write(walk);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal([run.ToProjection(), walk.ToProjection()], _store.Imported.OrderBy(static session => session.OriginPackage, StringComparer.Ordinal));
        Assert.Equal(HealthImportState.UpToDate, status.Import);
        Assert.Same(exported, _platform.Owned[HealthRecordMapping.SessionKey(workout.Id)]);
        Assert.Equal(1, workout.Revision);
        Assert.Equal(1, _platform.WriteCalls);
    }

    [Fact]
    public async Task TheFirstImportGetsTheTokenBeforeItReadsTheSessionsOfTheReadWindow()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "old", T0.AddDays(-31), TimeSpan.FromMinutes(30)));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "new", T0.AddDays(-2), TimeSpan.FromMinutes(30)));

        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(["token", "sessions first"], _platform.Calls);
        Assert.Equal(["new"], _store.Imported.Select(static session => session.RecordId), StringComparer.Ordinal);
        Assert.Equal(_platform.CurrentToken, _store.ChangeToken);
        Assert.False(_store.HistoryLimited);
    }

    [Fact]
    public async Task AKynexRecordIsNeverImported()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _ = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.ReplaceNotes("Tired")));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));

        _ = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: true, Cancel);

        Assert.Equal([RUNNER], _store.Imported.Select(static session => session.OriginPackage), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ARecordOfTheKynexPackageIsNotImportedAlsoWithNoMapping()
    {
        // Kynex wrote this record before a reinstall cleared its store.
        _platform.Write(FakeHealthPlatform.Session(FakeHealthPlatform.KYNEX, "k-old", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Write(FakeHealthPlatform.Session(FakeHealthPlatform.KYNEX, "k-new", T0.AddHours(2), TimeSpan.FromMinutes(40)));

        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Empty(_store.Imported);
    }

    [Fact]
    public async Task ARecordInTheOwnershipMappingIsNotImportedFromAnotherPackage()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _ = await _sync.RunAsync(force: false, Cancel);
        string clientRecordId = HealthRecordMapping.SessionKey(workout.Id).ClientRecordId;

        // A build of Kynex with another package wrote this record.
        _platform.Write(FakeHealthPlatform.Session("app.kynex.debug", "k-1", T0, TimeSpan.FromMinutes(40)) with { ClientRecordId = clientRecordId });
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Empty(_store.Imported);
    }

    [Fact]
    public async Task AnUpdateReplacesItsProjectionAndARepeatedImportGivesNoDuplicate()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);

        ExternalExerciseSession updated = FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(55));
        _platform.Write(updated);
        _ = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: true, Cancel);

        Assert.Equal([updated.ToProjection()], _store.Imported);
    }

    [Fact]
    public async Task OnlyAChangeLogDeletionRemovesAProjection()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(WATCH, "w-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);

        _platform.Remove("r-1");
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(["w-1"], _store.Imported.Select(static session => session.RecordId), StringComparer.Ordinal);
        Assert.Equal(1, _fixture.Listener.LastCounts?.Removed);
    }

    [Fact]
    public async Task APermissionLossKeepsTheProjectionsAsStaleAndReadsNothing()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        int reads = _platform.Reads;

        _platform.Granted = HealthPermissions.Export;
        _platform.Remove("r-1");
        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthImportState.Stale, status.Import);
        _ = Assert.Single(_store.Imported);
        Assert.Equal(reads, _platform.Reads);
    }

    [Fact]
    public async Task NoReadPermissionAndNoProjectionMeansTheImportIsOff()
    {
        _platform.Granted = HealthPermissions.Export;

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthImportState.Off, status.Import);
        Assert.Equal(0, _platform.Reads);
    }

    [Theory]
    [InlineData(HealthFailure.PermissionDenied)]
    [InlineData(HealthFailure.Transient)]
    [InlineData(HealthFailure.Unavailable)]
    public async Task AFailedReadDeletesNothingAndKeepsTheToken(HealthFailure failure)
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        string? token = _store.ChangeToken;
        _platform.Remove("r-1");
        _platform.ReadFailures.Enqueue(failure);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        _ = Assert.Single(_store.Imported);
        Assert.Equal(token, _store.ChangeToken);
        Assert.Equal(failure == HealthFailure.PermissionDenied ? HealthImportState.Stale : HealthImportState.Retrying, status.Import);
    }

    [Fact]
    public async Task AFailedReadWaitsForItsNextAttemptTime()
    {
        _platform.ReadFailures.Enqueue(HealthFailure.RateLimited);
        DateTimeOffset start = _fixture.Clock.GetUtcNow();

        HealthSyncStatus failed = await _sync.RunAsync(force: false, Cancel);
        HealthSyncStatus waiting = await _sync.RunAsync(force: false, Cancel);
        int readsBeforeTheNextAttempt = _platform.Reads;
        _fixture.Clock.Advance(TimeSpan.FromSeconds(30));
        HealthSyncStatus done = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(start.AddSeconds(30), failed.NextAttemptAt);
        Assert.Equal(HealthImportState.Retrying, waiting.Import);
        Assert.Equal(1, readsBeforeTheNextAttempt);
        Assert.Equal(HealthImportState.UpToDate, done.Import);
        Assert.Null(done.NextAttemptAt);
        Assert.Contains("import-failed 1 RateLimited 30", _fixture.Listener.Events, StringComparer.Ordinal);
    }

    [Fact]
    public async Task AChangePageWithNoChangeDeletesNothing()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);

        _ = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: false, Cancel);

        _ = Assert.Single(_store.Imported);
        Assert.Equal(0, _fixture.Listener.LastCounts?.Removed);
    }

    [Fact]
    public async Task AnExpiredTokenRunsOneFullReadThatRemovesOnlyTheMissingCopiesOfItsWindowAndLimitsTheHistory()
    {
        DateTimeOffset now = _fixture.Clock.GetUtcNow();
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-2", T0.AddHours(1), TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Write(FakeHealthPlatform.Session(WATCH, "w-old", now.AddDays(-40), TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(3, _store.Imported.Count);
        _ = _platform.ExpiredTokens.Add(_store.ChangeToken!);
        _platform.Remove("r-1");
        _platform.Remove("w-old");
        ExternalExerciseSession added = FakeHealthPlatform.Session(WATCH, "w-1", T0.AddMinutes(90), TimeSpan.FromMinutes(20));
        _platform.Write(added);
        _platform.Calls.Clear();

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);
        int? removed = _fixture.Listener.LastCounts?.Removed;
        HealthSyncStatus next = await _sync.RunAsync(force: false, Cancel);

        // The other app deleted r-1 inside the read window, so the complete full read removes its copy. The full read
        // cannot see w-old, which is older than the read window, so its copy stays, and the history is limited.
        Assert.Equal(["r-2", "w-1", "w-old"], _store.Imported.Select(static session => session.RecordId).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Equal(1, removed);
        Assert.True(status.HistoryLimited);
        Assert.True(next.HistoryLimited);
        Assert.Equal(HealthImportState.UpToDate, status.Import);
        _ = Assert.Single(_fixture.Listener.Events, static text => string.Equals(text, "resync", StringComparison.Ordinal));
        _ = Assert.Single(_platform.Calls, static call => call.StartsWith("sessions", StringComparison.Ordinal));
        Assert.Equal(_platform.CurrentToken, _store.ChangeToken);
    }

    [Fact]
    public async Task AFullReadThatFailsOnALaterPageRemovesNoCopy()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-2", T0.AddHours(1), TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        string expired = _store.ChangeToken!;
        _ = _platform.ExpiredTokens.Add(expired);
        _platform.PageSize = 1;
        _platform.ReadFailures.Enqueue(HealthFailure.None);
        _platform.ReadFailures.Enqueue(HealthFailure.None);
        _platform.ReadFailures.Enqueue(HealthFailure.Transient);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(["r-1", "r-2"], _store.Imported.Select(static session => session.RecordId).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Equal(HealthImportState.Retrying, status.Import);
        Assert.Equal(expired, _store.ChangeToken);
    }

    [Fact]
    public async Task AnInterruptedReadKeepsTheTokenOfTheLastCommittedPage()
    {
        _ = await _sync.RunAsync(force: false, Cancel);
        string start = _store.ChangeToken!;
        _platform.PageSize = 1;
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-2", T0.AddHours(2), TimeSpan.FromMinutes(40)));
        _platform.ReadFailures.Enqueue(HealthFailure.None);
        _platform.ReadFailures.Enqueue(HealthFailure.Transient);

        _ = await _sync.RunAsync(force: false, Cancel);
        string afterFirstPage = _store.ChangeToken!;
        _ = await _sync.RunAsync(force: true, Cancel);

        Assert.NotEqual(start, afterFirstPage, StringComparer.Ordinal);
        Assert.Equal(["r-1", "r-2"], _store.Imported.Select(static session => session.RecordId).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.Equal(_platform.CurrentToken, _store.ChangeToken);
    }

    [Fact]
    public async Task AFailedCommitKeepsTheOldTokenAndTheNextRunReadsTheSameChangesOnce()
    {
        _ = await _sync.RunAsync(force: false, Cancel);
        string start = _store.ChangeToken!;
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _store.FailNextImports = 1;

        HealthSyncStatus failed = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(start, _store.ChangeToken);
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Contains("store-failed WorkoutStoreException", _fixture.Listener.Events, StringComparer.Ordinal);
        Assert.Equal(HealthImportState.UpToDate, failed.Import);
        _ = Assert.Single(_store.Imported);
        Assert.Equal(_platform.CurrentToken, _store.ChangeToken);
    }

    [Fact]
    public async Task KynexWritesAndDeletesOnlyItsOwnKeys()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Remove("r-1");
        _store.Delete(workout.Id);

        _ = await _sync.RunAsync(force: false, Cancel);

        string[] ids = [.. _platform.Calls
            .Where(static call => call.StartsWith("upsert", StringComparison.Ordinal) || call.StartsWith("delete", StringComparison.Ordinal))
            .SelectMany(static call => call.Split(' ').Skip(1))];
        Assert.NotEmpty(ids);
        Assert.All(ids, static id => Assert.StartsWith("kynex-", id, StringComparison.Ordinal));
    }
}
