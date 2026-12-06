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
/// AC-030, AC-031 and invariants 7 to 9: the sync writes each Kynex workout to Health Connect once per revision, with
/// stable keys. A correction writes the next version under the same keys. A deletion removes only the records of that
/// workout. A crash between the write and the mapping commit writes no duplicate.
/// </summary>
public sealed class HealthExportTests : IDisposable
{
    private readonly HealthSyncFixture _fixture = new();
    private readonly FakeHealthPlatform _platform;
    private readonly MemoryHealthSyncStore _store;
    private readonly HealthConnectSync _sync;

    public HealthExportTests()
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
    public async Task ARepeatedSyncWritesEachRecordOncePerRevision()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100), Sample(60, 110));

        HealthSyncStatus first = await _sync.RunAsync(force: false, Cancel);
        HealthSyncStatus second = await _sync.RunAsync(force: false, Cancel);
        HealthSyncStatus forced = await _sync.RunAsync(force: true, Cancel);

        Assert.Equal(Ids(workout.Id, heartRateRecords: 1).Order(StringComparer.Ordinal), _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Equal(2, _platform.Writes);
        Assert.Equal(1, _platform.WriteCalls);
        Assert.All([first, second, forced], status => Assert.Equal(HealthExportState.UpToDate, status.Export));
        Assert.Empty(_store.Queue);
        Assert.Equal(new HealthExportMapping(workout.Id, 1, 1, Deleted: false), _store.Mappings[workout.Id]);
    }

    [Fact]
    public async Task TheRecordsInHealthConnectAreTheRecordsOfTheMapping()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));

        _ = await _sync.RunAsync(force: false, Cancel);

        WorkoutExport expected = HealthRecordMapping.Map(workout, [Sample(0, 100)]);
        Assert.Equal(expected.Session, _platform.Owned[expected.Session.Key]);
        Assert.Equal(expected.HeartRate[0], _platform.Owned[expected.HeartRate[0].Key]);
    }

    [Fact]
    public async Task ACorrectionWritesTheNextVersionUnderTheSameKeys()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));
        _ = await _sync.RunAsync(force: false, Cancel);
        string[] keys = _platform.OwnedIds();

        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.MoveTimes(T0.AddMinutes(-5), T0.AddMinutes(30))));
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(keys, _platform.OwnedIds(), StringComparer.Ordinal);
        ExerciseSessionExport session = Assert.IsType<ExerciseSessionExport>(_platform.Owned[HealthRecordMapping.SessionKey(workout.Id)]);
        Assert.Equal(2, session.Version);
        Assert.Equal(T0.AddMinutes(-5), session.Start);
        Assert.All(_platform.Owned.Values, record => Assert.Equal(2, record.Version));
        Assert.Equal(2, _store.Mappings[workout.Id].ExportedRevision);
    }

    [Fact]
    public async Task ACorrectionThatNeedsFewerHeartRateRecordsDeletesTheRest()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Samples(1100));
        WorkoutSession other = _fixture.Add(Workout(2), Sample(0, 90));
        _ = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(3, _store.Mappings[workout.Id].HeartRateRecords);

        // The new start leaves 400 samples in the window: one record.
        Assert.Equal(SessionChange.Applied, workout.Correct(edit => edit.MoveTimes(T0.AddSeconds(700), T0.AddSeconds(2800))));
        _ = await _sync.RunAsync(force: false, Cancel);

        string[] expected = [.. Ids(workout.Id, 1).Concat(Ids(other.Id, 1)).Order(StringComparer.Ordinal)];
        Assert.Equal(expected, _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Equal(new HealthExportMapping(workout.Id, 2, 1, Deleted: false), _store.Mappings[workout.Id]);
    }

    [Fact]
    public async Task ATombstoneDeletesTheSessionAndEachHeartRateRecordAndNothingElse()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Samples(600));
        WorkoutSession other = _fixture.Add(Workout(2), Sample(0, 90));
        _ = await _sync.RunAsync(force: false, Cancel);

        _store.Delete(workout.Id);
        _ = await _sync.RunAsync(force: false, Cancel);
        int callsAfterDelete = _platform.WriteCalls;
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(Ids(other.Id, 1).Order(StringComparer.Ordinal), _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Contains("delete " + string.Join(' ', Ids(workout.Id, 2)), _platform.Calls, StringComparer.Ordinal);
        Assert.Equal(new HealthExportMapping(workout.Id, 2, 0, Deleted: true), _store.Mappings[workout.Id]);
        Assert.Equal(callsAfterDelete, _platform.WriteCalls);
        Assert.Empty(_store.Queue);
    }

    [Fact]
    public async Task AWorkoutThatWasDeletedBeforeItsFirstWriteNeedsNoCall()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));
        _store.Delete(workout.Id);

        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(0, _platform.WriteCalls);
        Assert.Empty(_store.Queue);
        Assert.Equal(HealthExportState.UpToDate, status.Export);
    }

    [Fact]
    public async Task ACrashAfterTheWriteAndBeforeTheMappingCommitWritesNoDuplicate()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Sample(0, 100));
        _store.FailNextCompletes = 1;

        _ = await _sync.RunAsync(force: false, Cancel);
        string[] afterCrash = _platform.OwnedIds();
        HealthSyncStatus status = await _sync.RunAsync(force: false, Cancel);

        Assert.Contains("store-failed WorkoutStoreException", _fixture.Listener.Events, StringComparer.Ordinal);
        Assert.Equal(afterCrash, _platform.OwnedIds(), StringComparer.Ordinal);
        Assert.Equal(2, _platform.Writes);
        Assert.Equal(HealthExportState.UpToDate, status.Export);
        Assert.Equal(1, _store.Mappings[workout.Id].ExportedRevision);
    }

    [Fact]
    public async Task ADeleteAfterACrashFindsEachHeartRateRecordOfTheReservedCount()
    {
        WorkoutSession workout = _fixture.Add(Workout(1), Samples(1100));
        _store.FailNextCompletes = 1;
        _ = await _sync.RunAsync(force: false, Cancel);
        Assert.Equal(new HealthExportMapping(workout.Id, 0, 3, Deleted: false), _store.Mappings[workout.Id]);

        _store.Delete(workout.Id);
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.Empty(_platform.Owned);
        Assert.True(_store.Mappings[workout.Id].Deleted);
    }

    [Fact]
    public async Task AStoreFailureStopsTheRunAndTheNextRunGoesOn()
    {
        WorkoutSession workout = _fixture.Add(Workout(1));
        _store.FailNextCompletes = 1;

        HealthSyncStatus failed = await _sync.RunAsync(force: false, Cancel);
        HealthSyncStatus next = await _sync.RunAsync(force: false, Cancel);

        Assert.Equal(HealthExportState.Waiting, failed.Export);
        Assert.Equal(HealthExportState.UpToDate, next.Export);
        Assert.Equal(1, _store.Mappings[workout.Id].ExportedRevision);
    }

    [Fact]
    public async Task TheStatusEventFollowsEachRunAndTheAccessEventOnlyAChange()
    {
        _ = _fixture.Add(Workout(1));
        int changes = 0;
        _sync.StatusChanged += (_, _) => changes++;

        _ = await _sync.RunAsync(force: false, Cancel);
        _ = await _sync.RunAsync(force: false, Cancel);
        _platform.Granted = HealthPermissions.ExerciseRead;
        _ = await _sync.RunAsync(force: false, Cancel);

        Assert.True(changes >= 3);
        Assert.Equal(
            ["access True All", "access True ExerciseRead"],
            _fixture.Listener.Events.Where(static text => text.StartsWith("access", StringComparison.Ordinal)),
            StringComparer.Ordinal);
        Assert.Equal(new HealthRunCounts(Exported: 0, Deleted: 0, Imported: 0, Removed: 0), _fixture.Listener.LastCounts);
        Assert.Equal(HealthExportState.PermissionNeeded, _sync.Status.Export);
    }
}
